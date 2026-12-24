using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security;
using System.Text.Json;
using Msl.Updater.Security;
using Org.BouncyCastle.Crypto.Parameters;

namespace Msl.Desktop.Services;

public enum UpdateStatus
{
    Idle,
    Checking,
    UpToDate,
    UpdateAvailable,
    Downloading,
    Paused,
    Verifying,
    ReadyToInstall,
    WaitingForServerStop,
    Installing,
    Failed
}

public sealed record UpdateSnapshot(
    UpdateStatus Status,
    string CurrentVersion,
    long CurrentBuildNumber,
    string Channel,
    string? AvailableVersion,
    long? AvailableBuildNumber,
    string? ReleaseNotes,
    string? LastCheckUtc,
    long BytesReceived,
    long TotalBytes,
    double BytesPerSecond,
    TimeSpan? EstimatedRemaining,
    string? DownloadedArtifactPath,
    string? StatusMessage,
    string? ErrorMessage
)
{
    public double ProgressPercent => TotalBytes > 0 ? Math.Clamp(BytesReceived * 100.0 / TotalBytes, 0, 100) : 0;
}

/// <summary>
/// Centralized MSL remote update service (DIST-005).
/// Polls GitHub Releases (with ETag caching & backoff), verifies Ed25519 trust + manifest BEFORE trusting
/// download metadata, downloads in background with Range resume / pause / cancel, and hands off verified
/// bundles to the standalone MSL.Updater.exe.
/// </summary>
public sealed class UpdateService : IDisposable
{
    public const string DefaultReleasesApiUrl = "https://api.github.com/repos/globalandplay-art/minecraft-server-manager/releases?per_page=30";
    private static readonly TimeSpan PeriodicInterval = TimeSpan.FromMinutes(60);

    private readonly string _installDir;
    private readonly string _cacheRoot;
    private readonly UpdateStateStore _stateStore;
    private readonly Ed25519PublicKeyParameters _pinnedRootKey;
    private readonly UpdateEnvironment _environment;
    private readonly string _releasesApiUrl;
    private readonly HttpClient _http;
    private readonly object _gate = new();

    private CancellationTokenSource? _downloadCts;
    private System.Threading.Timer? _periodicTimer;
    private bool _disposed;
    private int _consecutiveFailures;
    private string? _lastEtag;

    private string _channel = "stable";
    private bool _autoCheck = true;
    private bool _autoDownload = true;

    private UpdateStatus _status = UpdateStatus.Idle;
    private string _currentVersion;
    private long _currentBuildNumber;
    private string _lastCheckUtc = "";

    private UpdateManifest? _pendingManifest;
    private byte[]? _pendingManifestRaw;
    private byte[]? _pendingManifestSig;
    private byte[]? _pendingTrustRaw;
    private byte[]? _pendingTrustSig;
    private string? _pendingDownloadUrl;
    private string? _pendingReleaseNotes;
    private string? _pendingArtifactPath;
    private string? _pendingBundleDir;

    private long _bytesReceived;
    private long _totalBytes;
    private double _bytesPerSecond;
    private TimeSpan? _eta;
    private string? _statusMessage;
    private string? _errorMessage;

    public event Action<UpdateSnapshot>? StateChanged;
    public event Action<UpdateSnapshot>? UpdateDiscovered;
    public event Action<UpdateSnapshot>? UpdateReadyToInstall;

    public UpdateService(
        string? installDir = null,
        string? cacheRoot = null,
        string? stateFilePath = null,
        string? releasesApiUrl = null,
        string? pinnedRootPem = null,
        UpdateEnvironment environment = UpdateEnvironment.Production,
        HttpMessageHandler? httpHandler = null)
    {
        _installDir = string.IsNullOrWhiteSpace(installDir) ? AppContext.BaseDirectory : Path.GetFullPath(installDir);
        string localRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MSL");
        _cacheRoot = string.IsNullOrWhiteSpace(cacheRoot) ? Path.Combine(localRoot, "updates") : Path.GetFullPath(cacheRoot);
        string resolvedStatePath = string.IsNullOrWhiteSpace(stateFilePath)
            ? Path.Combine(localRoot, "update-state.json")
            : Path.GetFullPath(stateFilePath);
        _stateStore = new UpdateStateStore(resolvedStatePath);
        _pinnedRootKey = UpdateSignatureVerifier.ParsePublicKeyPem(
            string.IsNullOrWhiteSpace(pinnedRootPem) ? MslPinnedKeys.RootPublicKeyPem : pinnedRootPem);
        _environment = environment;
        _releasesApiUrl = string.IsNullOrWhiteSpace(releasesApiUrl) ? DefaultReleasesApiUrl : releasesApiUrl;

        var handler = httpHandler ?? new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
            UseProxy = true
        };
        _http = new HttpClient(handler, disposeHandler: httpHandler == null)
        {
            Timeout = TimeSpan.FromSeconds(30)
        };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("MSL-Desktop-Updater/1.0");
        _http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

        (_currentVersion, _currentBuildNumber) = ReadInstalledVersion(_installDir, _stateStore);
    }

    public string CurrentVersion => _currentVersion;
    public long CurrentBuildNumber => _currentBuildNumber;
    public string CacheRoot => _cacheRoot;
    public string? PendingBundleDir => _pendingBundleDir;
    public string? PendingArtifactPath => _pendingArtifactPath;
    public UpdateManifest? PendingManifest => _pendingManifest;

    public void Configure(bool autoCheck, bool autoDownload, string channel, string lastCheckUtc = "")
    {
        string nextChannel = NormalizeChannel(channel);
        lock (_gate)
        {
            bool channelChanged = !string.Equals(_channel, nextChannel, StringComparison.Ordinal);
            _autoCheck = autoCheck;
            _autoDownload = autoDownload;
            _channel = nextChannel;
            if (!string.IsNullOrWhiteSpace(lastCheckUtc)) _lastCheckUtc = lastCheckUtc;

            if (channelChanged)
            {
                _lastEtag = null;
                _consecutiveFailures = 0;
                if (_status != UpdateStatus.Installing && _status != UpdateStatus.WaitingForServerStop)
                {
                    _downloadCts?.Cancel();
                    _pendingManifest = null;
                    _pendingManifestRaw = null;
                    _pendingManifestSig = null;
                    _pendingTrustRaw = null;
                    _pendingTrustSig = null;
                    _pendingDownloadUrl = null;
                    _pendingReleaseNotes = null;
                    _pendingArtifactPath = null;
                    _pendingBundleDir = null;
                    _bytesReceived = 0;
                    _totalBytes = 0;
                    _bytesPerSecond = 0;
                    _eta = null;
                    _errorMessage = null;
                    _status = UpdateStatus.Idle;
                    _statusMessage = $"已切换至 {_channel} 更新通道，请检查更新";
                }
            }
        }
        EmitState();
    }

    public void StartBackgroundSchedule()
    {
        if (_disposed) return;
        _periodicTimer?.Dispose();
        _periodicTimer = new System.Threading.Timer(_ =>
        {
            if (_disposed || !_autoCheck) return;
            _ = CheckForUpdatesAsync(manual: false);
        }, null, TimeSpan.FromSeconds(4), PeriodicInterval);
    }

    public UpdateSnapshot GetSnapshot()
    {
        lock (_gate)
        {
            return new UpdateSnapshot(
                _status,
                _currentVersion,
                _currentBuildNumber,
                _channel,
                _pendingManifest?.Version,
                _pendingManifest?.BuildNumber,
                _pendingReleaseNotes,
                _lastCheckUtc,
                _bytesReceived,
                _totalBytes,
                _bytesPerSecond,
                _eta,
                _pendingArtifactPath,
                _statusMessage,
                _errorMessage
            );
        }
    }

    public async Task<UpdateSnapshot> CheckForUpdatesAsync(bool manual = false, CancellationToken ct = default)
    {
        lock (_gate)
        {
            if (_status is UpdateStatus.Checking or UpdateStatus.Downloading or UpdateStatus.Verifying or UpdateStatus.Installing)
                return GetSnapshot();
            _status = UpdateStatus.Checking;
            _errorMessage = null;
            _statusMessage = "正在检查新版本…";
        }
        EmitState();

        try
        {
            if (!manual && _consecutiveFailures > 0)
            {
                int backoffSec = Math.Min(300, (int)Math.Pow(2, Math.Min(8, _consecutiveFailures)) * 5);
                if (DateTimeOffset.TryParse(_lastCheckUtc, out var last) && DateTimeOffset.UtcNow - last < TimeSpan.FromSeconds(backoffSec))
                {
                    lock (_gate)
                    {
                        _status = UpdateStatus.Idle;
                        _statusMessage = "等待退避重试窗口";
                    }
                    return EmitState();
                }
            }

            string channel;
            lock (_gate) { channel = _channel; }
            var persisted = _stateStore.Load(defaultMinTrustVersion: 1, defaultBuildNumber: _currentBuildNumber);
            long effectiveMinBuild = Math.Max(_currentBuildNumber, persisted.LastAcceptedBuildNumber);

            using var req = new HttpRequestMessage(HttpMethod.Get, _releasesApiUrl);
            if (!manual && !string.IsNullOrWhiteSpace(_lastEtag))
                req.Headers.IfNoneMatch.Add(new EntityTagHeaderValue(_lastEtag));

            using var resp = await _http.SendAsync(req, ct).ConfigureAwait(false);
            string nowUtcStr = DateTimeOffset.UtcNow.ToString("O");

            if (resp.StatusCode == HttpStatusCode.NotModified)
            {
                _consecutiveFailures = 0;
                lock (_gate)
                {
                    if (!string.Equals(_channel, channel, StringComparison.Ordinal))
                        return GetSnapshot();
                    _lastCheckUtc = nowUtcStr;
                    _status = _pendingManifest != null ? UpdateStatus.UpdateAvailable : UpdateStatus.UpToDate;
                    _statusMessage = _pendingManifest != null
                        ? $"发现新版本 {_pendingManifest.Version} (Build #{_pendingManifest.BuildNumber})"
                        : "当前已是最新版本";
                }
                return EmitState();
            }

            resp.EnsureSuccessStatusCode();
            if (resp.Headers.ETag != null) _lastEtag = resp.Headers.ETag.Tag;

            string json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var candidate = await FindVerifiedReleaseAsync(json, channel, persisted.MinTrustVersion, effectiveMinBuild, ct).ConfigureAwait(false);

            _consecutiveFailures = 0;
            if (candidate == null)
            {
                lock (_gate)
                {
                    if (!string.Equals(_channel, channel, StringComparison.Ordinal))
                        return GetSnapshot();
                    _lastCheckUtc = nowUtcStr;
                    _pendingManifest = null;
                    _status = UpdateStatus.UpToDate;
                    _statusMessage = "当前已是最新版本";
                    _errorMessage = null;
                }
                return EmitState();
            }

            bool shouldAutoDownload;
            UpdateSnapshot snap;
            lock (_gate)
            {
                if (!string.Equals(_channel, channel, StringComparison.Ordinal))
                    return GetSnapshot();
                _lastCheckUtc = nowUtcStr;
                _pendingManifest = candidate.Manifest;
                _pendingManifestRaw = candidate.ManifestRaw;
                _pendingManifestSig = candidate.ManifestSig;
                _pendingTrustRaw = candidate.TrustRaw;
                _pendingTrustSig = candidate.TrustSig;
                _pendingDownloadUrl = candidate.DownloadUrl;
                _pendingReleaseNotes = candidate.ReleaseNotes;
                _totalBytes = candidate.Manifest.FileSize;
                _bytesReceived = 0;
                _bytesPerSecond = 0;
                _eta = null;
                _status = UpdateStatus.UpdateAvailable;
                _statusMessage = $"发现新版本 {candidate.Manifest.Version} (Build #{candidate.Manifest.BuildNumber})";
                _errorMessage = null;
                shouldAutoDownload = _autoDownload;
                snap = GetSnapshot();
            }
            StateChanged?.Invoke(snap);
            UpdateDiscovered?.Invoke(snap);

            if (shouldAutoDownload)
            {
                return await StartOrResumeDownloadAsync(ct).ConfigureAwait(false);
            }
            return snap;
        }
        catch (OperationCanceledException)
        {
            lock (_gate)
            {
                _status = UpdateStatus.Idle;
                _statusMessage = "已取消检查更新";
            }
            return EmitState();
        }
        catch (Exception ex)
        {
            _consecutiveFailures++;
            lock (_gate)
            {
                _lastCheckUtc = DateTimeOffset.UtcNow.ToString("O");
                _status = UpdateStatus.Failed;
                _errorMessage = ex.Message;
                _statusMessage = "检查更新失败";
            }
            return EmitState();
        }
    }

    public async Task<UpdateSnapshot> StartOrResumeDownloadAsync(CancellationToken externalCt = default)
    {
        UpdateManifest manifest;
        string downloadUrl;
        byte[] manifestRaw, manifestSig, trustRaw, trustSig;

        lock (_gate)
        {
            if (_pendingManifest == null || string.IsNullOrWhiteSpace(_pendingDownloadUrl)
                || _pendingManifestRaw == null || _pendingManifestSig == null
                || _pendingTrustRaw == null || _pendingTrustSig == null)
            {
                _status = UpdateStatus.Failed;
                _errorMessage = "当前没有可下载的已验证更新清单";
                return EmitState();
            }
            if (_status == UpdateStatus.Downloading) return GetSnapshot();

            manifest = _pendingManifest;
            downloadUrl = _pendingDownloadUrl;
            manifestRaw = _pendingManifestRaw;
            manifestSig = _pendingManifestSig;
            trustRaw = _pendingTrustRaw;
            trustSig = _pendingTrustSig;

            _downloadCts?.Cancel();
            _downloadCts?.Dispose();
            _downloadCts = CancellationTokenSource.CreateLinkedTokenSource(externalCt);
            _status = UpdateStatus.Downloading;
            _errorMessage = null;
            _statusMessage = $"正在下载 {manifest.Version}…";
        }
        EmitState();

        var ct = _downloadCts!.Token;
        string bundleDir = Path.Combine(_cacheRoot, SanitizeSegment(manifest.Version) + "-b" + manifest.BuildNumber);
        Directory.CreateDirectory(bundleDir);
        string targetPath = Path.Combine(bundleDir, manifest.FileName);
        string partPath = targetPath + ".part";
        string etagPath = targetPath + ".etag";

        try
        {
            // If already downloaded & verified on disk, reuse it immediately
            if (File.Exists(targetPath) && new FileInfo(targetPath).Length == manifest.FileSize)
            {
                if (TryVerifyCompletedBundle(bundleDir, targetPath, trustRaw, trustSig, manifestRaw, manifestSig, out _))
                {
                    lock (_gate)
                    {
                        _bytesReceived = manifest.FileSize;
                        _totalBytes = manifest.FileSize;
                        _pendingBundleDir = bundleDir;
                        _pendingArtifactPath = targetPath;
                        _status = UpdateStatus.ReadyToInstall;
                        _statusMessage = $"新版本 {manifest.Version} 已就绪并完成安全验证";
                    }
                    var readySnap = EmitState();
                    UpdateReadyToInstall?.Invoke(readySnap);
                    return readySnap;
                }
                File.Delete(targetPath);
            }

            long existingBytes = File.Exists(partPath) ? new FileInfo(partPath).Length : 0;
            if (existingBytes > manifest.FileSize)
            {
                File.Delete(partPath);
                existingBytes = 0;
            }
            string? savedEtag = File.Exists(etagPath) ? File.ReadAllText(etagPath).Trim() : null;

            using var req = new HttpRequestMessage(HttpMethod.Get, downloadUrl);
            if (existingBytes > 0)
            {
                req.Headers.Range = new RangeHeaderValue(existingBytes, null);
                if (!string.IsNullOrWhiteSpace(savedEtag))
                    req.Headers.TryAddWithoutValidation("If-Range", savedEtag);
            }

            using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();

            bool isResume = resp.StatusCode == HttpStatusCode.PartialContent && existingBytes > 0;
            long startOffset = isResume ? existingBytes : 0;
            if (!isResume && File.Exists(partPath)) File.Delete(partPath);

            if (resp.Headers.ETag != null)
                File.WriteAllText(etagPath, resp.Headers.ETag.Tag);

            await using var remoteStream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            await using (var fs = new FileStream(partPath, isResume ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                byte[] buffer = new byte[81920];
                long received = startOffset;
                var sw = Stopwatch.StartNew();
                long lastReportBytes = received;
                long lastReportMs = 0;

                int read;
                while ((read = await remoteStream.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
                {
                    await fs.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                    received += read;

                    long elapsedMs = sw.ElapsedMilliseconds;
                    if (elapsedMs - lastReportMs >= 250 || received >= manifest.FileSize)
                    {
                        double dtSec = Math.Max(0.05, (elapsedMs - lastReportMs) / 1000.0);
                        double bps = (received - lastReportBytes) / dtSec;
                        long remaining = Math.Max(0, manifest.FileSize - received);
                        TimeSpan? eta = bps > 1 ? TimeSpan.FromSeconds(remaining / bps) : null;
                        lock (_gate)
                        {
                            _bytesReceived = received;
                            _totalBytes = manifest.FileSize;
                            _bytesPerSecond = bps;
                            _eta = eta;
                        }
                        EmitState();
                        lastReportBytes = received;
                        lastReportMs = elapsedMs;
                    }
                }
            }

            // Atomic move .part -> final filename, then verify
            File.Move(partPath, targetPath, overwrite: true);
            if (File.Exists(etagPath)) try { File.Delete(etagPath); } catch { }

            lock (_gate)
            {
                _status = UpdateStatus.Verifying;
                _bytesReceived = manifest.FileSize;
                _bytesPerSecond = 0;
                _eta = TimeSpan.Zero;
                _statusMessage = "正在校验数字签名与文件完整性…";
            }
            EmitState();

            if (!TryVerifyCompletedBundle(bundleDir, targetPath, trustRaw, trustSig, manifestRaw, manifestSig, out string? verifyError))
            {
                try { File.Delete(targetPath); } catch { }
                throw new SecurityException(verifyError ?? "更新包安全验证失败");
            }

            // Persist verified metadata files alongside the artifact for standalone MSL.Updater.exe
            File.WriteAllBytes(Path.Combine(bundleDir, "trust.json"), trustRaw);
            File.WriteAllBytes(Path.Combine(bundleDir, "trust.json.sig"), trustSig);
            File.WriteAllBytes(Path.Combine(bundleDir, "update.json"), manifestRaw);
            File.WriteAllBytes(Path.Combine(bundleDir, "update.json.sig"), manifestSig);

            lock (_gate)
            {
                _pendingBundleDir = bundleDir;
                _pendingArtifactPath = targetPath;
                _status = UpdateStatus.ReadyToInstall;
                _statusMessage = $"新版本 {manifest.Version} 已下载并完成安全验证";
                _errorMessage = null;
            }
            var ready = EmitState();
            UpdateReadyToInstall?.Invoke(ready);
            return ready;
        }
        catch (OperationCanceledException)
        {
            lock (_gate)
            {
                if (_status != UpdateStatus.Paused)
                {
                    if (_pendingManifest != null)
                    {
                        _status = UpdateStatus.UpdateAvailable;
                        _statusMessage = "已取消下载";
                    }
                    else
                    {
                        _status = UpdateStatus.Idle;
                    }
                }
            }
            return EmitState();
        }
        catch (Exception ex)
        {
            lock (_gate)
            {
                _status = UpdateStatus.Failed;
                _errorMessage = ex.Message;
                _statusMessage = "下载或校验失败";
            }
            return EmitState();
        }
    }

    public void PauseDownload()
    {
        lock (_gate)
        {
            if (_status != UpdateStatus.Downloading) return;
            _status = UpdateStatus.Paused;
            _bytesPerSecond = 0;
            _eta = null;
            _statusMessage = "下载已暂停";
            _downloadCts?.Cancel();
        }
        EmitState();
    }

    public void CancelDownload()
    {
        lock (_gate)
        {
            _downloadCts?.Cancel();
            _status = _pendingManifest != null ? UpdateStatus.UpdateAvailable : UpdateStatus.Idle;
            _bytesReceived = 0;
            _bytesPerSecond = 0;
            _eta = null;
            _statusMessage = "已取消下载";
        }
        EmitState();
    }

    public void SetWaitingForServerStop(bool waiting)
    {
        lock (_gate)
        {
            _status = waiting ? UpdateStatus.WaitingForServerStop : UpdateStatus.ReadyToInstall;
            _statusMessage = waiting ? "正在等待 Minecraft 服务器安全停止…" : $"新版本 {_pendingManifest?.Version} 已就绪";
        }
        EmitState();
    }

    /// <summary>
    /// Stages MSL.Updater.exe into an isolated temp directory (so it does not lock installDir),
    /// re-verifies the downloaded bundle, and launches MSL.Updater.exe to perform the transactional upgrade.
    /// </summary>
    public Process LaunchIndependentUpdater(int waitPid, string? updaterSourcePath = null)
    {
        string bundleDir, artifactPath, channel;
        byte[] trustRaw, trustSig, manifestRaw, manifestSig;
        lock (_gate)
        {
            if (_status != UpdateStatus.ReadyToInstall && _status != UpdateStatus.WaitingForServerStop)
                throw new InvalidOperationException("更新包尚未准备就绪");
            bundleDir = _pendingBundleDir ?? throw new InvalidOperationException("缺少已验证更新目录");
            artifactPath = _pendingArtifactPath ?? throw new InvalidOperationException("缺少已验证更新包");
            trustRaw = _pendingTrustRaw ?? throw new InvalidOperationException("缺少信任元数据");
            trustSig = _pendingTrustSig ?? throw new InvalidOperationException("缺少信任签名");
            manifestRaw = _pendingManifestRaw ?? throw new InvalidOperationException("缺少更新清单");
            manifestSig = _pendingManifestSig ?? throw new InvalidOperationException("缺少清单签名");
            channel = _channel;
        }

        if (!TryVerifyCompletedBundle(bundleDir, artifactPath, trustRaw, trustSig, manifestRaw, manifestSig, out string? err))
            throw new SecurityException(err ?? "安装前二次安全校验失败");

        string updaterExe = string.IsNullOrWhiteSpace(updaterSourcePath)
            ? Path.Combine(_installDir, "MSL.Updater.exe")
            : Path.GetFullPath(updaterSourcePath);
        if (!File.Exists(updaterExe))
            throw new FileNotFoundException("未找到独立更新器 MSL.Updater.exe", updaterExe);

        string stagingUpdaterDir = Path.Combine(_cacheRoot, "runner-" + Guid.NewGuid().ToString("N")[..10]);
        Directory.CreateDirectory(stagingUpdaterDir);
        string stagedUpdater = Path.Combine(stagingUpdaterDir, "MSL.Updater.exe");
        File.Copy(updaterExe, stagedUpdater, overwrite: true);

        string stateFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MSL", "update-state.json");

        var psi = new ProcessStartInfo
        {
            FileName = stagedUpdater,
            UseShellExecute = false,
            WorkingDirectory = stagingUpdaterDir
        };
        psi.ArgumentList.Add("apply");
        psi.ArgumentList.Add("--install-dir");
        psi.ArgumentList.Add(_installDir);
        psi.ArgumentList.Add("--bundle-dir");
        psi.ArgumentList.Add(bundleDir);
        psi.ArgumentList.Add("--channel");
        psi.ArgumentList.Add(channel);
        psi.ArgumentList.Add("--wait-pid");
        psi.ArgumentList.Add(waitPid.ToString());
        psi.ArgumentList.Add("--state-file");
        psi.ArgumentList.Add(stateFile);

        lock (_gate)
        {
            _status = UpdateStatus.Installing;
            _statusMessage = "正在启动独立更新器…";
        }
        EmitState();

        return Process.Start(psi) ?? throw new InvalidOperationException("无法启动 MSL.Updater.exe");
    }

    private bool TryVerifyCompletedBundle(
        string bundleDir,
        string artifactPath,
        byte[] trustRaw,
        byte[] trustSig,
        byte[] manifestRaw,
        byte[] manifestSig,
        out string? error)
    {
        try
        {
            var persisted = _stateStore.Load(defaultMinTrustVersion: 1, defaultBuildNumber: _currentBuildNumber);
            long minBuild = Math.Max(_currentBuildNumber, persisted.LastAcceptedBuildNumber);
            var now = DateTimeOffset.UtcNow;
            var trust = UpdateSignatureVerifier.VerifyTrustMetadata(trustRaw, trustSig, _pinnedRootKey, persisted.MinTrustVersion, now);
            UpdateSignatureVerifier.VerifyManifestWithTrust(
                trust, manifestRaw, manifestSig, _environment, _channel, "windows", "x64", minBuild, artifactPath, now);
            error = null;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private sealed record VerifiedCandidate(
        UpdateManifest Manifest,
        byte[] ManifestRaw,
        byte[] ManifestSig,
        byte[] TrustRaw,
        byte[] TrustSig,
        string DownloadUrl,
        string ReleaseNotes
    );

    private async Task<VerifiedCandidate?> FindVerifiedReleaseAsync(
        string releasesJson,
        string channel,
        long minTrustVersion,
        long currentBuildNumber,
        CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(releasesJson);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return null;

        VerifiedCandidate? best = null;
        var now = DateTimeOffset.UtcNow;

        foreach (var rel in doc.RootElement.EnumerateArray())
        {
            if (rel.TryGetProperty("draft", out var draftEl) && draftEl.ValueKind == JsonValueKind.True) continue;
            bool isPre = rel.TryGetProperty("prerelease", out var preEl) && preEl.ValueKind == JsonValueKind.True;
            if (channel == "stable" && isPre) continue;

            if (!rel.TryGetProperty("assets", out var assetsEl) || assetsEl.ValueKind != JsonValueKind.Array) continue;
            var assetMap = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var asset in assetsEl.EnumerateArray())
            {
                string? name = asset.TryGetProperty("name", out var nEl) ? nEl.GetString() : null;
                string? url = asset.TryGetProperty("browser_download_url", out var uEl) ? uEl.GetString() : null;
                if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(url))
                    assetMap[name] = url;
            }

            if (!assetMap.TryGetValue("update.json", out string? manifestUrl)
                || !assetMap.TryGetValue("update.json.sig", out string? manifestSigUrl))
                continue;

            byte[] trustRaw, trustSig;
            if (assetMap.TryGetValue("trust.json", out string? trustUrl)
                && assetMap.TryGetValue("trust.json.sig", out string? trustSigUrl))
            {
                trustRaw = await _http.GetByteArrayAsync(trustUrl, ct).ConfigureAwait(false);
                trustSig = await _http.GetByteArrayAsync(trustSigUrl, ct).ConfigureAwait(false);
            }
            else
            {
                string localTrust = Path.Combine(_installDir, "trust.json");
                string localTrustSig = Path.Combine(_installDir, "trust.json.sig");
                if (!File.Exists(localTrust) || !File.Exists(localTrustSig)) continue;
                trustRaw = await File.ReadAllBytesAsync(localTrust, ct).ConfigureAwait(false);
                trustSig = await File.ReadAllBytesAsync(localTrustSig, ct).ConfigureAwait(false);
            }

            byte[] manifestRaw = await _http.GetByteArrayAsync(manifestUrl, ct).ConfigureAwait(false);
            byte[] manifestSig = await _http.GetByteArrayAsync(manifestSigUrl, ct).ConfigureAwait(false);

            try
            {
                var trust = UpdateSignatureVerifier.VerifyTrustMetadata(trustRaw, trustSig, _pinnedRootKey, minTrustVersion, now);
                var manifest = UpdateSignatureVerifier.VerifyManifestMetadataOnly(
                    trust, manifestRaw, manifestSig, _environment, channel, "windows", "x64", currentBuildNumber, now);

                if (!assetMap.TryGetValue(manifest.FileName, out string? artifactUrl)) continue;
                string notes = rel.TryGetProperty("body", out var bodyEl) ? (bodyEl.GetString() ?? "") : "";

                if (best == null || manifest.BuildNumber > best.Manifest.BuildNumber)
                {
                    best = new VerifiedCandidate(manifest, manifestRaw, manifestSig, trustRaw, trustSig, artifactUrl, notes);
                }
            }
            catch (SecurityException)
            {
                // Skip releases that fail signature/channel/downgrade verification
                continue;
            }
        }

        return best;
    }

    private static (string Version, long BuildNumber) ReadInstalledVersion(string installDir, UpdateStateStore store)
    {
        string version = "dev-local";
        long build = 0;
        try
        {
            string verFile = Path.Combine(installDir, "MSL.version");
            if (File.Exists(verFile))
            {
                string text = File.ReadAllText(verFile).Trim();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    // Supports "2026-12-18_16-30" or "2026-12-18_16-30|105"
                    var parts = text.Split('|', 2, StringSplitOptions.TrimEntries);
                    version = parts[0];
                    if (parts.Length == 2 && long.TryParse(parts[1], out long parsedBuild) && parsedBuild > 0)
                        build = parsedBuild;
                }
            }
        }
        catch { }

        try
        {
            var state = store.Load();
            if (state.LastAcceptedBuildNumber > build)
            {
                build = state.LastAcceptedBuildNumber;
                if (version == "dev-local" && !string.IsNullOrWhiteSpace(state.LastAcceptedVersion))
                    version = state.LastAcceptedVersion;
            }
        }
        catch { }

        return (version, build);
    }

    private static string NormalizeChannel(string? ch) => ch?.Trim().ToLowerInvariant() switch
    {
        "beta" => "beta",
        "dev" => "dev",
        _ => "stable"
    };

    private static string SanitizeSegment(string value)
    {
        var chars = value.Select(c => char.IsLetterOrDigit(c) || c is '.' or '_' or '-' ? c : '_').ToArray();
        return new string(chars);
    }

    private UpdateSnapshot EmitState()
    {
        var snap = GetSnapshot();
        StateChanged?.Invoke(snap);
        return snap;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _periodicTimer?.Dispose();
        _downloadCts?.Cancel();
        _downloadCts?.Dispose();
        _http.Dispose();
    }
}
