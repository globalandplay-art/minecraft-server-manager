using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Msl.Desktop.Models;

public sealed record InstanceItem(
    string Id,
    string Name,
    string Provider,
    string Version,
    int JavaMajor,
    int Port,
    int MemoryMiB,
    string State,
    bool EulaAccepted,
    string ServerIp,
    string RunningAddress,
    string PlayersText,
    string TunnelProvider,
    string TunnelId,
    string TunnelRemote,
    string LevelName = "world"
)
{
    public bool IsActive => State is "RUNNING" or "STARTING" or "STOPPING";

    public string ProviderLabel => Provider switch
    {
        "vanilla" => "Vanilla 原版",
        "fabric" => "Fabric",
        "paper" => "Paper",
        "forge" => "Forge",
        "neoforge" => "NeoForge",
        _ => "自定义"
    };

    public string ProviderIconGlyph => Provider switch
    {
        "vanilla" => "\uE774",
        "fabric" => "\uE8F1",
        "paper" => "\uE8A5",
        "forge" => "\uE90F",
        "neoforge" => "\uE945",
        _ => "\uE7B8"
    };

    public string StateLabel => State switch
    {
        "RUNNING" => "运行中",
        "STARTING" => "启动中",
        "STOPPING" => "停止中",
        "STOPPED" => "已停止",
        "CRASHED" => "异常退出",
        "DEGRADED" => "需恢复",
        "NOT_INSTALLED" => "未安装",
        _ => State
    };

    public string DisplayAddress => TunnelProvider == "SakuraFrp" && !string.IsNullOrWhiteSpace(TunnelRemote)
        ? TunnelRemote
        : ServerIp switch
        {
            "127.0.0.1" => $"127.0.0.1:{Port}",
            "all" => $"0.0.0.0 / [::]:{Port}",
            _ when ServerIp.Contains(':') => $"[{ServerIp}]:{Port}",
            _ => $"{ServerIp}:{Port}"
        };

    public string OnlineSample { get; init; } = "";

    public static InstanceItem FromJson(JsonNode node)
    {
        var inst = node["instance"];
        var st = node["status"];
        var game = st?["game"];
        string players = "";
        if (game?["players"] is JsonObject pObj)
        {
            players = $"{pObj["online"]?.GetValue<int>() ?? 0}/{pObj["max"]?.GetValue<int>() ?? 0}";
        }
        var tunnel = node["tunnel"];
        return new InstanceItem(
            inst?["id"]?.GetValue<string>() ?? "",
            inst?["name"]?.GetValue<string>() ?? "Unnamed",
            inst?["provider"]?.GetValue<string>() ?? "vanilla",
            inst?["version"]?.GetValue<string>() ?? "",
            inst?["javaMajor"]?.GetValue<int>() ?? 21,
            inst?["port"]?.GetValue<int>() ?? 25565,
            inst?["memoryMiB"]?.GetValue<int>() ?? 2048,
            st?["state"]?.GetValue<string>() ?? "STOPPED",
            node["eula"]?.GetValue<bool>() ?? false,
            node["serverIp"]?.GetValue<string>() ?? "127.0.0.1",
            st?["address"]?.GetValue<string>() ?? "",
            players,
            tunnel?["provider"]?.GetValue<string>() ?? "",
            tunnel?["id"]?.GetValue<string>() ?? "",
            tunnel?["remote"]?.GetValue<string>() ?? "",
            node["levelName"]?.GetValue<string>() ?? "world"
        )
        {
            OnlineSample = game?["players"]?["sample"] is JsonArray sample
                ? string.Join(",", sample.OfType<JsonObject>().Select(p => p["name"]?.ToString() ?? "")
                    .Where(name => System.Text.RegularExpressions.Regex.IsMatch(name, @"^[a-zA-Z0-9_]{1,16}$"))
                    .Distinct().Order(StringComparer.Ordinal)) : ""
        };
    }
}

public sealed record TaskItem(
    string Id,
    string Type,
    string Title,
    string State,
    double Progress,
    string Stage,
    string Error
)
{
    public bool IsActive => State is "QUEUED" or "RUNNING" or "CANCELLING";

    public long Revision { get; init; }
    public DateTimeOffset? Created { get; init; }
    public DateTimeOffset? Updated { get; init; }

    public static TaskItem FromJson(JsonNode n) => new(
        n["id"]?.GetValue<string>() ?? "",
        n["type"]?.GetValue<string>() ?? "",
        n["title"]?.GetValue<string>() ?? "",
        n["state"]?.GetValue<string>() ?? "",
        n["progress"]?.GetValue<double>() ?? -1,
        n["stage"]?.GetValue<string>() ?? "",
        n["error"]?.GetValue<string>() ?? ""
    )
    {
        Revision = n["revision"]?.GetValue<long>() ?? 0,
        Created = DateTimeOffset.TryParse(n["createdAt"]?.ToString(), out var start) ? start : null,
        Updated = DateTimeOffset.TryParse(n["updatedAt"]?.ToString(), out var update) ? update : null
    };
}

public enum ThemeModePreference
{
    System,
    Light,
    Dark
}

public enum AccentSchemeId
{
    TotoroBlue = 0,
    SkyBlue = 0,
    Emerald = 1,
    TwilightPurple = 2,
    AmberOrange = 3,
    CinnabarRed = 4
}


public sealed class UiSettings
{
    public ThemeModePreference ThemeMode { get; set; } = ThemeModePreference.System;
    public AccentSchemeId AccentScheme { get; set; } = AccentSchemeId.TotoroBlue;
    public bool AutoCheckUpdates { get; set; } = true;
    public bool AutoDownloadUpdates { get; set; } = true;
    public string UpdateChannel { get; set; } = "stable";
    public string LastUpdateCheckUtc { get; set; } = "";

    public static string ConfigPointerPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MSL", "data-dir.txt");

    public static string ResolveDefaultDataDirectory()
    {
        try
        {
            string pointer = ConfigPointerPath;
            if (File.Exists(pointer))
            {
                string saved = File.ReadAllText(pointer, System.Text.Encoding.UTF8).Trim().TrimStart('\uFEFF').Trim();
                if (!string.IsNullOrWhiteSpace(saved)) return Path.GetFullPath(saved);
            }
        }
        catch { }
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return string.IsNullOrWhiteSpace(localAppData)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "MSL-Data")
            : Path.Combine(localAppData, "MSL-Data");
    }

    public static void SaveDefaultDataDirectory(string path)
    {
        string pointer = ConfigPointerPath;
        Directory.CreateDirectory(Path.GetDirectoryName(pointer)!);
        File.WriteAllText(pointer, Path.GetFullPath(path), new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    public static UiSettings Load(string dataDir)
    {
        try
        {
            string path = Path.Combine(dataDir, "ui-settings.json");
            if (!File.Exists(path)) return new UiSettings();
            string json = File.ReadAllText(path);
            var opts = new JsonSerializerOptions();
            opts.Converters.Add(new JsonStringEnumConverter());
            var loaded = JsonSerializer.Deserialize<UiSettings>(json, opts) ?? new UiSettings();
            if (!Enum.IsDefined(loaded.AccentScheme)) loaded.AccentScheme = AccentSchemeId.SkyBlue;
            if (!Enum.IsDefined(loaded.ThemeMode)) loaded.ThemeMode = ThemeModePreference.System;
            return loaded;
        }
        catch
        {
            return new UiSettings();
        }
    }

    public void Save(string dataDir)
    {
        try
        {
            Directory.CreateDirectory(dataDir);
            string path = Path.Combine(dataDir, "ui-settings.json");
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(tmp, path, overwrite: true);
        }
        catch { }
    }
}
