using System.Security;
using System.Text;
using System.Text.Json;

namespace Msl.Updater.Security;

public sealed record PersistedUpdateState(
    int SchemaVersion,
    long MinTrustVersion,
    long LastAcceptedBuildNumber,
    string LastAcceptedVersion,
    string UpdatedAtUtc
);

/// <summary>
/// Atomic, monotonic persistent state store for trust metadata version and accepted build number.
/// Ensures anti-rollback and anti-downgrade guarantees survive application restarts.
/// </summary>
public sealed class UpdateStateStore
{
    private readonly string _stateFilePath;
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    public UpdateStateStore(string stateFilePath)
    {
        if (string.IsNullOrWhiteSpace(stateFilePath))
            throw new ArgumentException("State file path is required", nameof(stateFilePath));
        _stateFilePath = stateFilePath;
    }

    public PersistedUpdateState Load(long defaultMinTrustVersion = 1, long defaultBuildNumber = 0)
    {
        if (!File.Exists(_stateFilePath))
        {
            return new PersistedUpdateState(1, Math.Max(1, defaultMinTrustVersion), Math.Max(0, defaultBuildNumber), "", DateTimeOffset.UtcNow.ToString("O"));
        }
        var raw = File.ReadAllBytes(_stateFilePath);
        var state = JsonSerializer.Deserialize<PersistedUpdateState>(raw, JsonOpts)
            ?? throw new SecurityException("Corrupted update state file");
        if (state.SchemaVersion != 1 || state.MinTrustVersion < 1 || state.LastAcceptedBuildNumber < 0)
            throw new SecurityException("Invalid persisted update state");
        return state with
        {
            MinTrustVersion = Math.Max(state.MinTrustVersion, Math.Max(1, defaultMinTrustVersion)),
            LastAcceptedBuildNumber = Math.Max(state.LastAcceptedBuildNumber, Math.Max(0, defaultBuildNumber))
        };
    }

    public PersistedUpdateState RecordAccepted(long trustVersion, long buildNumber, string version)
    {
        var current = Load();
        if (trustVersion < current.MinTrustVersion)
            throw new SecurityException($"Cannot persist lower trustVersion {trustVersion} < {current.MinTrustVersion}");
        if (buildNumber < current.LastAcceptedBuildNumber)
            throw new SecurityException($"Cannot persist lower buildNumber {buildNumber} < {current.LastAcceptedBuildNumber}");

        var next = new PersistedUpdateState(
            1,
            trustVersion,
            buildNumber,
            version ?? "",
            DateTimeOffset.UtcNow.ToString("O"));

        string? dir = Path.GetDirectoryName(_stateFilePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        string tmp = _stateFilePath + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllText(tmp, JsonSerializer.Serialize(next, JsonOpts), new UTF8Encoding(false));
            File.Move(tmp, _stateFilePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tmp)) try { File.Delete(tmp); } catch { }
        }
        return next;
    }
}
