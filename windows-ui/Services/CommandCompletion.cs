using System.Text.Json.Nodes;

namespace Msl.Desktop.Services;

// The reports come from vanilla data generators, not the server's stdin.
internal sealed class CommandCompletion
{
    internal record Match(int Start, int End, string[] Values);
    private static readonly Dictionary<string, JsonNode> Reports = new();
    private readonly JsonNode? _root;
    private readonly JsonNode? _resources;
    private readonly bool _modern;
    private readonly string[] _players;

    public CommandCompletion(string version, string provider, string[] players)
    {
        _players = players;
        var game = version.Split('+', '@')[0];
        _modern = Version.TryParse(game, out var v) && v >= new Version(1,13);
        if (game is not ("26.2" or "26.3") ||
            provider.ToLowerInvariant() is not ("vanilla" or "paper" or "fabric" or "forge" or "neoforge")) return;
        if (!Reports.TryGetValue(game, out var report))
        {
            var assembly = typeof(CommandCompletion).Assembly;
            var key = assembly.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith($".Commands.{game}.json"));
            if (key == null) return;
            using var stream = assembly.GetManifestResourceStream(key)!;
            Reports[game] = report = JsonNode.Parse(stream)!;
        }
        _root = report["tree"];
        _resources = report["resources"];
    }

    public static string? Normalize(string text)
    {
        if (text.Any(char.IsControl)) return null;
        var value = text.Trim();
        if (value.StartsWith('/')) value = value[1..].TrimStart();
        return value.Length is > 0 and <= 4096 ? value : null;
    }

    // Keep quoted values, selector filters, item components and SNBT intact.
    private static IEnumerable<(int Start,int End)> Words(string s)
    {
        int start = 1, depth = 0;
        char quote = '\0';
        for (int i = 1; i < s.Length; i++)
        {
            char c = s[i];
            if (quote != '\0')
            {
                if (c == '\\') i++;
                else if (c == quote) quote = '\0';
            }
            else if (c is '"' or '\'') quote = c;
            else if (c is '[' or '{' or '(') depth++;
            else if (c is ']' or '}' or ')') depth = Math.Max(0, depth-1);
            else if (depth == 0 && char.IsWhiteSpace(c))
            {
                if (start < i) yield return (start,i);
                start = i+1;
            }
        }
        if (start < s.Length) yield return (start,s.Length);
    }

    public Match? Suggest(string text, int caret)
    {
        if (!text.StartsWith('/') || caret < 1 || caret > text.Length) return null;
        var before = new List<string>();
        int start = caret, end = caret;
        foreach (var word in Words(text))
        {
            if (word.End < caret) before.Add(text[word.Start..word.End]);
            else
            {
                if (word.Start <= caret) (start,end) = word;
                break;
            }
        }
        if (before.Count > 0 && before[0].StartsWith("minecraft:")) before[0] = before[0][10..];
        string prefix = text[start..caret];
        bool qualified = prefix.StartsWith("minecraft:",StringComparison.OrdinalIgnoreCase);
        if (qualified) prefix = prefix[10..];
        var options = _root == null ? Basic(before) : Walk(before);
        var result = options.Where(x => !qualified || before.Count == 0 || before[^1] == "run" || x.StartsWith("minecraft:"))
            .Select(x => x.StartsWith("minecraft:") ? x[10..] : x)
            .Where(x => x.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.Ordinal).OrderByDescending(x => x.Equals(prefix,StringComparison.OrdinalIgnoreCase))
            .ThenBy(x => x,StringComparer.Ordinal).Select(x => qualified ? "minecraft:"+x : x).ToArray();
        return result.Length == 0 ? null : new(start,end,result);
    }

    private IEnumerable<string> Walk(List<string> words)
    {
        var node = _root!;
        for (int i = 0; i < words.Count; i++)
        {
            if (node["c"] is not JsonObject children) yield break;
            var token = words[i];
            if (ReferenceEquals(node, _root) && token.StartsWith("minecraft:", StringComparison.Ordinal))
                token = token[10..];
            if (token == "run" && ReferenceEquals(node, _root!["c"]?["execute"]) && children.ContainsKey(token))
            {
                node = _root!;
                continue;
            }
            var child = children[token];
            if (child == null || child["p"] != null)
            {
                child = children.Select(x => x.Value).FirstOrDefault(x => x?["p"]?.ToString() switch
                {
                    null => false,
                    "minecraft:gamemode" => Modes.Contains(token),
                    "brigadier:bool" => token is "true" or "false",
                    _ => true
                });
                if (child == null) yield break;
                i += child["p"]?.ToString() switch
                {
                    "minecraft:block_pos" or "minecraft:vec3" => 2,
                    "minecraft:vec2" or "minecraft:column_pos" or "minecraft:rotation" => 1,
                    _ => 0
                };
                if (i >= words.Count) yield break;
            }
            node = child;
            if (node["d"] is JsonArray path)
            {
                node = _root!;
                foreach (var segment in path)
                {
                    if (node["c"]?[segment!.ToString()] is not {} next) yield break;
                    node = next;
                }
            }
        }
        if (node["c"] is not JsonObject branches) yield break;
        foreach (var (name, arg) in branches)
        {
            if (arg?["p"] == null) { yield return name; continue; }
            var parser = arg["p"]!.ToString();
            var registry = parser switch
            {
                "minecraft:item_stack" or "minecraft:item_predicate" => "minecraft:item",
                "minecraft:block_state" or "minecraft:block_predicate" => "minecraft:block",
                _ => arg["r"]?.ToString()
            };
            if (registry != null && _resources?[registry] is JsonArray entries)
            {
                foreach (var value in entries)
                    if (value!.ToString() is not ("minecraft:player" or "minecraft:fishing_bobber")) yield return value.ToString();
                continue;
            }
            IEnumerable<string> values = parser switch
            {
                "minecraft:gamemode" => Modes,
                "minecraft:entity" => Targets(arg["t"]?.ToString() != "players"),
                "minecraft:game_profile" => _players,
                "brigadier:bool" => ["true","false"],
                "minecraft:resource_location" when name == "timemarker" => ["minecraft:day","minecraft:noon","minecraft:night","minecraft:midnight"],
                "minecraft:dimension" => ["minecraft:overworld","minecraft:the_nether","minecraft:the_end"],
                _ => []
            };
            foreach (var value in values) yield return value;
        }
    }

    private static readonly string[] Modes = ["creative","survival","adventure","spectator"];
    private IEnumerable<string> Targets(bool entities = false) =>
        _players.Concat(entities ? ["@a","@p","@r","@s","@e"] : new[]{"@a","@p","@r","@s"});

    private IEnumerable<string> Basic(List<string> words) => words switch
    {
        [] when !_modern => ["help","list","say","stop","save-all"],
        [] => ["help","list","say","stop","save-all","gamemode","gamerule","give","time","weather",
               "difficulty","tp","teleport","effect","enchant","setblock","summon","whitelist","kick","op","deop","ban","pardon","tell","tellraw","title","execute","seed","reload","clear"],
        ["gamemode"] when _modern => Modes,
        ["gamemode",var mode] when _modern && Modes.Contains(mode) => Targets(),
        ["give" or "enchant" or "kick" or "tp" or "teleport" or "tell" or "tellraw"] when _modern => Targets(),
        ["weather"] when _modern => ["clear","rain","thunder"],
        ["difficulty"] when _modern => ["peaceful","easy","normal","hard"],
        ["time"] when _modern => ["set","add","query"],
        ["time","set"] when _modern => ["day","night","noon","midnight"],
        ["whitelist"] when _modern => ["add","remove","list","on","off","reload"],
        _ => []
    };
}
