using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Msl.Desktop.Services;

public sealed record RpcEndpoint(
    [property: JsonPropertyName("identity")] string Identity,
    [property: JsonPropertyName("port")] int Port,
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("pid")] long Pid,
    [property: JsonPropertyName("started")] string Started
);

public sealed record RpcRequest(
    [property: JsonPropertyName("identity")] string Identity,
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("args")] IReadOnlyList<string> Args
);

public sealed record RpcResponse(
    [property: JsonPropertyName("result")] JsonNode? Result,
    [property: JsonPropertyName("error")] string? Error
);

public sealed class LocalRpcException : IOException
{
    public LocalRpcException(string message) : base(message) { }
}

public interface IRpcClient
{
    string DataDirectory { get; }
    Task<JsonNode?> CallAsync(IReadOnlyList<string> args, int timeoutMs = 60_000, CancellationToken ct = default);
}

public sealed class LocalRpcClient : IRpcClient
{
    private const int MaxMessage = 1024 * 1024;
    private readonly string _dataDir;
    private readonly string? _jarPath;
    private readonly string? _javaPath;
    private readonly SemaphoreSlim _bootLock = new(1, 1);
    private readonly object _endpointCacheLock = new();
    private RpcEndpoint? _cachedEndpoint;
    private DateTime _cachedEndpointWriteUtc;
    private long _cachedPidVerifiedTick;

    private sealed class EndpointUnavailableException : IOException
    {
        public EndpointUnavailableException(string message, Exception? inner = null) : base(message, inner) { }
    }

    public string DataDirectory => _dataDir;

    public LocalRpcClient(string dataDir, string? jarPath, string? javaPath)
    {
        _dataDir = Path.GetFullPath(dataDir);
        _jarPath = jarPath;
        _javaPath = javaPath;
    }

    public string DaemonIdentity => "daemon:" + _dataDir;
    public string EndpointPath => Path.Combine(_dataDir, "daemon.control");

    public async Task<JsonNode?> CallAsync(IReadOnlyList<string> args, int timeoutMs = 60_000, CancellationToken ct = default)
    {
        if (args.Count == 0) throw new ArgumentException("RPC args cannot be empty");
        int effectiveTimeout = timeoutMs == 60_000 ? DefaultTimeoutMs(args[0]) : timeoutMs;
        bool isShutdown = args[0] == "shutdown";

        try
        {
            var fastEndpoint = await GetOrReadEndpointAsync(ct).ConfigureAwait(false);
            return await SendAsync(fastEndpoint, args, effectiveTimeout, ct).ConfigureAwait(false);
        }
        catch (EndpointUnavailableException)
        {
            InvalidateEndpointCache();
            await EnsureDaemonAsync(isShutdown, ct).ConfigureAwait(false);
            var endpoint = await GetOrReadEndpointAsync(ct).ConfigureAwait(false);
            return await SendAsync(endpoint, args, effectiveTimeout, ct).ConfigureAwait(false);
        }
    }

    public static int DefaultTimeoutMs(string command) => command switch
    {
        "install" or "install-fabric" or "install-paper" or "install-forge" or "install-neoforge"
            or "import-copy" or "import-mrpack" or "switch-version"
            or "backup-create" or "backup-restore"
            or "resources-install" or "resources-update" => 20 * 60_000,
        "shutdown" or "start-all" or "stop-all" => 30 * 60_000,
        "stop" or "restart" => 150_000,
        _ => 60_000
    };

    private async Task EnsureDaemonAsync(bool isShutdown, CancellationToken ct)
    {
        if (await TryPingAsync(ct).ConfigureAwait(false)) return;
        if (isShutdown) throw new LocalRpcException("后台守护进程未运行");

        await _bootLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (await TryPingAsync(ct).ConfigureAwait(false)) return;
            SpawnDaemon();
            var deadline = DateTime.UtcNow.AddSeconds(12);
            while (DateTime.UtcNow < deadline)
            {
                ct.ThrowIfCancellationRequested();
                if (await TryPingAsync(ct).ConfigureAwait(false)) return;
                await Task.Delay(120, ct).ConfigureAwait(false);
            }
            throw new LocalRpcException("无法连接本地后台守护进程，请检查 daemon.log");
        }
        finally
        {
            _bootLock.Release();
        }
    }

    private async Task<bool> TryPingAsync(CancellationToken ct)
    {
        try
        {
            InvalidateEndpointCache();
            var endpoint = await GetOrReadEndpointAsync(ct).ConfigureAwait(false);
            await SendAsync(endpoint, new[] { "ping" }, 2000, ct).ConfigureAwait(false);
            return true;
        }
        catch
        {
            InvalidateEndpointCache();
            return false;
        }
    }

    private void InvalidateEndpointCache()
    {
        lock (_endpointCacheLock)
        {
            _cachedEndpoint = null;
            _cachedEndpointWriteUtc = default;
            _cachedPidVerifiedTick = 0;
        }
    }

    private async Task<RpcEndpoint> GetOrReadEndpointAsync(CancellationToken ct)
    {
        var fi = new FileInfo(EndpointPath);
        if (!fi.Exists)
        {
            InvalidateEndpointCache();
            throw new EndpointUnavailableException("Endpoint not found");
        }

        DateTime writeUtc = fi.LastWriteTimeUtc;
        RpcEndpoint? candidate = null;
        long verifiedTick = 0;
        lock (_endpointCacheLock)
        {
            if (_cachedEndpoint != null && _cachedEndpointWriteUtc == writeUtc)
            {
                candidate = _cachedEndpoint;
                verifiedTick = _cachedPidVerifiedTick;
            }
        }

        long nowTick = Environment.TickCount64;
        if (candidate != null)
        {
            if (nowTick - verifiedTick < 10_000) return candidate;
            if (ProcessMatches(candidate.Pid, candidate.Started))
            {
                lock (_endpointCacheLock)
                {
                    if (ReferenceEquals(_cachedEndpoint, candidate)) _cachedPidVerifiedTick = nowTick;
                }
                return candidate;
            }
            InvalidateEndpointCache();
            throw new EndpointUnavailableException("Local process is no longer active");
        }

        var fresh = await ReadEndpointAsync(EndpointPath, DaemonIdentity, ct).ConfigureAwait(false);
        lock (_endpointCacheLock)
        {
            _cachedEndpoint = fresh;
            _cachedEndpointWriteUtc = writeUtc;
            _cachedPidVerifiedTick = Environment.TickCount64;
        }
        return fresh;
    }

    internal RuntimeAlias? ProbeAlias { get; private set; }
    internal bool TrackProbe { get; init; }
    internal Process? ProbeProcess { get; private set; }

    private void SpawnDaemon()
    {
        string jar = ResolveJarPath();
        string java = ResolveJavaPath();

        var psi = new ProcessStartInfo
        {
            FileName = java,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = Path.GetDirectoryName(jar) ?? AppContext.BaseDirectory
        };
        psi.ArgumentList.Add("-jar");
        // WorkingDirectory is the JAR directory. Avoid passing a non-ACP installation path to java.exe.
        psi.ArgumentList.Add(Path.GetFileName(jar));
        psi.ArgumentList.Add("--data");
        psi.ArgumentList.Add(_dataDir);
        psi.ArgumentList.Add("daemon");

        var alias = RuntimeAlias.TryCreate(java);
        if (alias != null) psi.FileName = alias.Executable;
        Process proc;
        try { proc = Process.Start(psi) ?? throw new LocalRpcException("启动后台守护进程失败"); }
        catch { alias?.Dispose(); throw; }
        if (TrackProbe) ProbeProcess = proc;
        if (alias != null)
        {
            if (TrackProbe) ProbeAlias = alias;
            else _ = proc.WaitForExitAsync().ContinueWith(_ => alias.Dispose(), TaskScheduler.Default);
        }
        _ = Task.Run(async () =>
        {
            try
            {
                // Wait briefly for Java Daemon to create & secure _dataDir before appending daemon.log
                await Task.Delay(300).ConfigureAwait(false);
                if (Directory.Exists(_dataDir))
                {
                    string logFile = Path.Combine(_dataDir, "daemon.log");
                    await using var fs = new FileStream(logFile, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
                    await using var writer = new StreamWriter(fs, new UTF8Encoding(false));
                    var t1 = PumpStreamAsync(proc.StandardOutput, writer);
                    var t2 = PumpStreamAsync(proc.StandardError, writer);
                    await Task.WhenAll(t1, t2);
                }
                else
                {
                    await Task.WhenAll(
                        proc.StandardOutput.ReadToEndAsync(),
                        proc.StandardError.ReadToEndAsync()
                    );
                }
            }
            catch { }
        });
    }

    private static async Task PumpStreamAsync(StreamReader reader, StreamWriter writer)
    {
        while (await reader.ReadLineAsync().ConfigureAwait(false) is { } line)
        {
            lock (writer)
            {
                writer.WriteLine(line);
                writer.Flush();
            }
        }
    }

    internal string ResolveJarPath() => ResolveJarPathFrom(AppContext.BaseDirectory, Environment.CurrentDirectory, _jarPath);

    internal static string ResolveJarPathFrom(string baseDir, string currentDir, string? explicitJar)
    {
        if (!string.IsNullOrWhiteSpace(explicitJar))
        {
            string full = Path.GetFullPath(explicitJar);
            if (File.Exists(full)) return full;
            throw new LocalRpcException($"指定的 MSL.jar 不存在：{full}");
        }

        var candidates = new List<string>();
        AddJarAncestors(candidates, baseDir, 6);
        AddJarAncestors(candidates, currentDir, 4);

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in candidates)
        {
            string norm;
            try { norm = Path.GetFullPath(c); }
            catch { continue; }
            if (seen.Add(norm) && File.Exists(norm)) return norm;
        }
        throw new LocalRpcException("未找到 MSL.jar，请将其置于程序同目录、或通过 --jar 指定路径");
    }

    private static void AddJarAncestors(List<string> candidates, string startDir, int maxDepth)
    {
        if (string.IsNullOrWhiteSpace(startDir)) return;
        try
        {
            var dir = new DirectoryInfo(Path.GetFullPath(startDir));
            for (int depth = 0; depth <= maxDepth && dir != null; depth++, dir = dir.Parent)
            {
                candidates.Add(Path.Combine(dir.FullName, "MSL.jar"));
                candidates.Add(Path.Combine(dir.FullName, "app", "build", "libs", "MSL.jar"));
            }
        }
        catch { }
    }

    internal string ResolveJavaPath() => ResolveJavaPathFrom(AppContext.BaseDirectory, _dataDir, _javaPath);

    internal static string ResolveJavaPathFrom(string baseDir, string dataDir, string? explicitJava)
    {
        if (!string.IsNullOrWhiteSpace(explicitJava))
        {
            string full = Path.GetFullPath(explicitJava);
            if (File.Exists(full)) return full;
            throw new LocalRpcException($"指定的 Java 可执行文件不存在：{full}");
        }

        var preferred = new List<string>();
        var fallback = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void ConsiderJava(string? javaExe)
        {
            if (string.IsNullOrWhiteSpace(javaExe)) return;
            string full;
            try { full = Path.GetFullPath(javaExe); }
            catch { return; }
            if (!seen.Add(full) || !File.Exists(full)) return;

            int major = TryReadJavaMajorVersion(full);
            if (major >= 21 || major == 0) preferred.Add(full);
            else fallback.Add(full);
        }

        // 1. Bundled runtime / jre / jdk adjacent to executable (portable single-folder package)
        if (!string.IsNullOrWhiteSpace(baseDir))
        {
            ConsiderJava(Path.Combine(baseDir, "runtime", "bin", "java.exe"));
            ConsiderJava(Path.Combine(baseDir, "jre", "bin", "java.exe"));
            ConsiderJava(Path.Combine(baseDir, "jdk", "bin", "java.exe"));
        }

        // 2. Runtimes cached by MSL inside data directory
        if (!string.IsNullOrWhiteSpace(dataDir))
        {
            ScanJavaSubdirs(Path.Combine(dataDir, "runtimes"), ConsiderJava);
        }

        // 3. JAVA_HOME
        var envJavaHome = Environment.GetEnvironmentVariable("JAVA_HOME");
        if (!string.IsNullOrWhiteSpace(envJavaHome))
        {
            ConsiderJava(Path.Combine(envJavaHome, "bin", "java.exe"));
        }

        // 4. Common Windows JDK installations (prefer newer / Java 21+)
        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string[] vendorRoots =
        [
            Path.Combine(programFiles, "Eclipse Adoptium"),
            Path.Combine(programFiles, "Java"),
            Path.Combine(programFiles, "Microsoft"),
            Path.Combine(programFiles, "Amazon Corretto"),
            Path.Combine(programFiles, "Zulu"),
            Path.Combine(programFiles, "BellSoft"),
            Path.Combine(localAppData, "Programs", "Eclipse Adoptium")
        ];
        foreach (var root in vendorRoots)
        {
            ScanJavaSubdirs(root, ConsiderJava);
        }

        // 5. PATH entries
        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrWhiteSpace(pathEnv))
        {
            foreach (var segment in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                ConsiderJava(Path.Combine(segment.Trim('"'), "java.exe"));
            }
        }

        if (preferred.Count > 0) return preferred[0];
        if (fallback.Count > 0) return fallback[0];
        throw new LocalRpcException("未找到可用的 Java 21 运行时（已检查同目录 runtime/jre、JAVA_HOME 与常见安装目录）。请携带 runtime 目录或安装 Java 21。");
    }

    private static void ScanJavaSubdirs(string rootDir, Action<string?> consider)
    {
        try
        {
            if (!Directory.Exists(rootDir)) return;
            var dirs = Directory.GetDirectories(rootDir)
                .OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase);
            foreach (var sub in dirs)
            {
                consider(Path.Combine(sub, "bin", "java.exe"));
            }
        }
        catch { }
    }

    private static int TryReadJavaMajorVersion(string javaExePath)
    {
        try
        {
            string? binDir = Path.GetDirectoryName(javaExePath);
            string? homeDir = binDir != null ? Path.GetDirectoryName(binDir) : null;
            if (homeDir != null)
            {
                string releaseFile = Path.Combine(homeDir, "release");
                if (File.Exists(releaseFile))
                {
                    foreach (var line in File.ReadLines(releaseFile))
                    {
                        if (!line.StartsWith("JAVA_VERSION=", StringComparison.Ordinal)) continue;
                        string raw = line["JAVA_VERSION=".Length..].Trim().Trim('"');
                        string[] parts = raw.Split('.');
                        if (parts.Length > 0 && int.TryParse(parts[0], out int first))
                        {
                            if (first == 1 && parts.Length > 1 && int.TryParse(parts[1], out int legacy)) return legacy;
                            return first;
                        }
                    }
                }
            }
        }
        catch { }
        return 0;
    }

    private static async Task<RpcEndpoint> ReadEndpointAsync(string path, string expectedIdentity, CancellationToken ct)
    {
        if (!File.Exists(path)) throw new EndpointUnavailableException("Endpoint not found");
        byte[] bytes;
        try
        {
            bytes = await File.ReadAllBytesAsync(path, ct).ConfigureAwait(false);
        }
        catch (IOException ex)
        {
            throw new EndpointUnavailableException("Failed to read endpoint", ex);
        }
        var endpoint = JsonSerializer.Deserialize<RpcEndpoint>(bytes)
            ?? throw new EndpointUnavailableException("Invalid endpoint JSON");
        if (!string.Equals(endpoint.Identity, expectedIdentity, StringComparison.Ordinal))
            throw new EndpointUnavailableException("Local process identity mismatch");
        if (!ProcessMatches(endpoint.Pid, endpoint.Started))
            throw new EndpointUnavailableException("Local process is no longer active");
        return endpoint;
    }

    private static bool ProcessMatches(long pid, string started)
    {
        try
        {
            using var proc = Process.GetProcessById((int)pid);
            if (proc.HasExited) return false;
            if (!DateTimeOffset.TryParse(started, out var expected)) return false;
            var actual = proc.StartTime.ToUniversalTime();
            return Math.Abs((actual - expected.UtcDateTime).TotalSeconds) < 2.0;
        }
        catch
        {
            return false;
        }
    }

    private static async Task<JsonNode?> SendAsync(RpcEndpoint endpoint, IReadOnlyList<string> args, int timeoutMs, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeoutMs);

        try
        {
            using var tcp = new TcpClient { NoDelay = true };
            try
            {
                await tcp.ConnectAsync(IPAddress.Loopback, endpoint.Port, cts.Token).ConfigureAwait(false);
            }
            catch (SocketException sockEx)
            {
                throw new EndpointUnavailableException("Daemon socket unreachable", sockEx);
            }
            tcp.NoDelay = true;
            tcp.ReceiveTimeout = timeoutMs;
            tcp.SendTimeout = timeoutMs;

            await using var stream = tcp.GetStream();
            var reqBytes = JsonSerializer.SerializeToUtf8Bytes(new RpcRequest(endpoint.Identity, endpoint.Key, args));
            if (reqBytes.Length > MaxMessage) throw new LocalRpcException("控制消息过大");

            byte[] frame = new byte[4 + reqBytes.Length];
            BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(0, 4), reqBytes.Length);
            Buffer.BlockCopy(reqBytes, 0, frame, 4, reqBytes.Length);
            await stream.WriteAsync(frame, cts.Token).ConfigureAwait(false);

            byte[] lenBuf = new byte[4];
            await ReadExactAsync(stream, lenBuf, cts.Token).ConfigureAwait(false);
            int respLen = BinaryPrimitives.ReadInt32BigEndian(lenBuf);
            if (respLen < 1 || respLen > MaxMessage) throw new IOException("Invalid control message length");

            byte[] respBytes = new byte[respLen];
            await ReadExactAsync(stream, respBytes, cts.Token).ConfigureAwait(false);
            var resp = JsonSerializer.Deserialize<RpcResponse>(respBytes)
                ?? throw new IOException("Empty RPC response");
            if (!string.IsNullOrEmpty(resp.Error)) throw new LocalRpcException(resp.Error);
            return resp.Result;
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException($"本地 RPC 调用超时（命令：{args[0]}，时限 {Math.Max(1, timeoutMs / 1000)} 秒）", ex);
        }
    }

    private static async Task ReadExactAsync(NetworkStream stream, byte[] buffer, CancellationToken ct)
    {
        int offset = 0;
        while (offset < buffer.Length)
        {
            int n = await stream.ReadAsync(buffer.AsMemory(offset, buffer.Length - offset), ct).ConfigureAwait(false);
            if (n <= 0) throw new EndOfStreamException();
            offset += n;
        }
    }
}
