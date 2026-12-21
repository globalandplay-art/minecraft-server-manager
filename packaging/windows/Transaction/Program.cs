using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

internal static class Program
{
    const string Index = "MSL.files";
    const string Reg = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\MSL";
    static readonly StringComparer Win = StringComparer.OrdinalIgnoreCase;
    static bool isolated;
    static string root = "", journal = "", phase = "启动安装器";
    static string Hash(string file)
    {
        using var stream = File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    static void Require(bool value)
    {
        if (!value) throw new InvalidOperationException();
    }

    static bool Inside(string parent, string child) =>
        Win.Equals(parent, child) || child.StartsWith(parent.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);

    static void Safe(string path)
    {
        for (string? p = path; p != null; p = Path.GetDirectoryName(p))
        {
            try { Require((File.GetAttributes(p) & FileAttributes.ReparsePoint) == 0); }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        }
    }

    static string At(string dir, string name)
    {
        var path = Path.GetFullPath(Path.Combine(dir, name));
        Require(Inside(dir, path) && !Win.Equals(dir, path));
        Safe(path);
        return path;
    }

    static Dictionary<string,string> Read(string file, Dictionary<string,long>? sizes = null)
    {
        var result = new Dictionary<string,string>(Win);
        var stage = phase;
        int row = 0;
        foreach (var line in File.ReadLines(file))
        {
            phase = $"{stage} row={++row}";
            var fields = line.Split('\t');
            Require(fields.Length == 3 && Regex.IsMatch(fields[0], "^[A-F0-9]{64}$"));
            var name = fields[2].Replace('/', '\\');
            phase += " " + new string(name.Take(200).Where(c => !char.IsControl(c)).ToArray());
            Require(long.TryParse(fields[1],System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out long size));
            sizes?.Add(name,size);
            Require(name is "MSL.Desktop.exe" or "MSL.Updater.exe" or "MSL.jar" or "msl.cmd" or "trust.json" or "trust.json.sig"
                or "Uninstall.exe" or "MSL.version" or Index || name.StartsWith("runtime\\") || name.StartsWith("licenses\\"));
            Require(name.Split('\\').All(p => p.Length > 0 && !p.EndsWith('.') && !p.EndsWith(' ')
                && p.IndexOfAny(Path.GetInvalidFileNameChars()) < 0));
            result.Add(name, fields[0]);
        }
        phase = stage;
        return result;
    }

    static void ValidateLocation(string arg)
    {
        phase = "请选择独立的本地安装目录，避开数据目录和链接";
        Require(Regex.IsMatch(arg, @"^[a-zA-Z]:\\") && arg.Length <= 150);
        root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(arg));
        Require(!Inside(root,AppContext.BaseDirectory) && root.Length > 3 && new DriveInfo(root[..3]).DriveType == DriveType.Fixed);
        Require(root[3..].Split('\\').All(x => x.Length > 0 && !x.EndsWith(' ') && !x.EndsWith('.')
            && x.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && !x.Contains('~')));
        Safe(root);
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var pointer = Path.Combine(local, "MSL", "data-dir.txt");
        var data = new List<string> { Path.Combine(local,"MSL-Data"), Path.GetDirectoryName(pointer)! };
        phase = $"读取数据目录配置 {pointer}";
        if (Present(pointer,false))
        {
            var custom = File.ReadAllText(pointer).Trim().TrimStart('\uFEFF').Trim();
            if (custom.Length > 0) data.Add(Path.GetFullPath(custom));
        }
        journal = root + ".msl-transaction";
        phase = $"检查安装事务目录 {journal}";
        Safe(journal);
        foreach (var path in data)
        {
            phase = $"校验数据目录边界 {path}";
            Safe(path);
            foreach (var target in new[] {root,journal})
                Require(!Inside(target,path) && !Inside(path,target));
        }
        foreach (var path in data.Distinct(Win)) CheckData(path);
        phase = "枚举 MSL.Desktop 进程";
        foreach (var process in Process.GetProcessesByName("MSL.Desktop"))
            using (process)
            {
                phase = $"检查 MSL.Desktop PID {process.Id}，请完成任务、停服并安全退出";
                Require(process.HasExited);
            }
        if (isolated) return;
        phase = "当前用户没有安装登记权限";
        using var registration = Registry.CurrentUser.OpenSubKey(Reg);
        using var writable = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall",true);
        Require(writable != null);
        phase = "已有安装，请使用原安装路径";
        if (registration?.GetValue("InstallLocation") is string location)
            Require(Win.Equals(Path.TrimEndingDirectorySeparator(location), root));
    }

    static bool Present(string path, bool directory)
    {
        Safe(path);
        try
        {
            var attr = File.GetAttributes(path);
            Require((attr & FileAttributes.ReparsePoint) == 0 && attr.HasFlag(FileAttributes.Directory) == directory);
            return true;
        }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
    }

    static void CheckData(string path)
    {
        phase = $"检查数据目录 {path}";
        if (!Present(path,true)) return;
        CheckLock(Path.Combine(path,"daemon.lock"));
        var instances = Path.Combine(path,"instances");
        phase = $"枚举实例目录 {instances}";
        if (!Present(instances,true)) return;
        foreach (var dir in Directory.GetDirectories(instances))
        {
            phase = $"检查实例 {dir}";
            Safe(dir);
            var state = Path.Combine(dir,"active.json");
            phase = $"检查运行记录 {state}";
            var active = Present(state,false);
            try { CheckLock(Path.Combine(dir,"supervisor.lock")); }
            catch (IOException e) when (active && Busy(e))
            {
                var locked = phase;
                phase = $"检查运行记录 {state}";
                phase = locked + "，同时存在运行记录，" + Describe(state);
                throw;
            }
            phase = $"复核运行记录 {state}";
            if (active || Present(state,false))
            {
                phase = $"检查运行记录 {state}，监管锁空闲，";
                phase += Describe(state) + "。请在 MSL 中核实实例并安全恢复";
                throw new InvalidOperationException();
            }
        }
    }

    static string Describe(string file)
    {
        // Observation only. Never authorize installation based on a PID or a stale record.
        try
        {
            using var stream = File.OpenRead(file);
            if (stream.Length > 65536) return "记录过大，无法判断运行状态";
            using var doc = System.Text.Json.JsonDocument.Parse(stream);
            var obj = doc.RootElement;
            if (obj.ValueKind != System.Text.Json.JsonValueKind.Object ||
                !obj.TryGetProperty("pid",out var id) || id.ValueKind != System.Text.Json.JsonValueKind.Number ||
                !id.TryGetInt32(out var pid) || pid <= 0 ||
                !obj.TryGetProperty("started",out var start) || start.ValueKind != System.Text.Json.JsonValueKind.String ||
                !start.TryGetDateTimeOffset(out var time)) return "记录缺少有效进程身份";
            Process process;
            try { process = Process.GetProcessById(pid); }
            catch (ArgumentException) { return $"PID {pid} 已不存在，疑似残留记录"; }
            using (process)
            {
                if (process.HasExited) return $"PID {pid} 已退出，疑似残留记录";
                return new DateTimeOffset(process.StartTime).ToUnixTimeMilliseconds() == time.ToUnixTimeMilliseconds()
                    ? $"服务器进程 PID {pid} 与启动时间匹配，请先安全停服"
                    : $"PID {pid} 启动时间不符，疑似进程号复用或残留记录";
            }
        }
        catch (System.Text.Json.JsonException) { return "记录格式无效，无法确认停服"; }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception)
        { return $"无法核实进程身份 ({e.GetType().Name})"; }
    }

    static bool Busy(Exception e) => (e.HResult & 65535) is 32 or 33;

    // Only the old updater's exact UTF-8 version|build representation can
    // replace version+LF. Never use the untrusted suffix as a build floor.
    static bool LegacyMarker(string path, string expected, string observed)
    {
        if (new FileInfo(path).Length > 128) return false;
        var bytes = File.ReadAllBytes(path);
        var text = Encoding.UTF8.GetString(bytes);
        var parts = text.Split('|');
        if (parts.Length != 2 || !Regex.IsMatch(parts[1], @"\A[1-9][0-9]{0,18}\z") ||
            !long.TryParse(parts[1], out _) ||
            !bytes.SequenceEqual(Encoding.UTF8.GetBytes(text))) return false;
        return Convert.ToHexString(SHA256.HashData(bytes)) == observed &&
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(parts[0] + "\n"))) == expected;
    }

    static void CheckLock(string file)
    {
        phase = $"检查独占访问 {file}";
        if (!Present(file,false)) return;
        using var handle = File.Open(file,FileMode.Open,FileAccess.Read,FileShare.None);
    }

    static string Failure(Exception e)
    {
        var reason = e switch
        {
            UnauthorizedAccessException => "权限不足，访问被拒绝，无法完成安全检查。请核对当前账户和路径权限",
            IOException when Busy(e) => "文件正被占用，请完成任务、停服并退出 MSL 后重试",
            System.ComponentModel.Win32Exception w => w.Message,
            IOException => e.Message,
            _ => ""
        };
        return $"{phase} {reason} ({e.GetType().Name}, 0x{e.HResult:X8})".Replace('\r',' ').Replace('\n',' ');
    }

    static void Move(string from, string to)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        File.Move(from,to);
    }

    static void Save(string path, string text)
    {
        using var f = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        f.Write(Encoding.UTF8.GetBytes(text));
        f.Flush(true);
    }

    static void RemoveEmpty(string dir, IEnumerable<string> files)
    {
        var dirs = new HashSet<string>(Win);
        foreach (var file in files)
            for (var p = Path.GetDirectoryName(At(dir,file)); p != null && !Win.Equals(p,dir); p = Path.GetDirectoryName(p))
                dirs.Add(p);
        foreach (var p in dirs.OrderByDescending(x=>x.Length))
            if (Directory.Exists(p) && !Directory.EnumerateFileSystemEntries(p).Any()) Directory.Delete(p);
    }

    // Only touched files are moved. The presence of a staged or saved file makes rollback repeatable.
    static void Recover()
    {
        if (!Directory.Exists(journal)) return;
        phase = "恢复上次安装，请勿移动事务目录";
        var plan = At(journal,"plan");
        var state = At(journal,"state");
        var complete = At(journal,"committed");
        Require(File.Exists(plan) && File.ReadAllText(At(journal,"owner")) == "MSL/003:" + Hash(plan));
        var names = Read(plan);
        var backup = At(journal,"old");
        var staging = At(journal,"new");
        bool committed = File.Exists(complete);
        bool applying = File.Exists(state);
        foreach (var (name,digest) in names.Reverse())
        {
            string live = At(root,name), old = At(backup,name), next = At(staging,name);
            if (applying && !committed)
            {
                if (!File.Exists(next) && File.Exists(live) && digest != new string('0',64))
                {
                    Require(Hash(live)==digest);
                    Move(live,next);
                }
                if (File.Exists(old)) Move(old,live);
            }
        }
        if (committed && File.Exists(At(root,Index)))
        {
            var receipt = Hash(At(root,Index));
            if (isolated) File.WriteAllText(At(root,"MSL.receipt"),receipt);
            else
            {
                using var reg = Registry.CurrentUser.CreateSubKey(Reg);
                reg.SetValue("InstallLocation",root);
                reg.SetValue("ManifestHash",receipt);
                reg.SetValue("UninstallString","\"" + At(root,"Uninstall.exe") + "\"");
                reg.SetValue("DisplayName","MSL");
                reg.SetValue("DisplayVersion",File.ReadAllText(At(root,"MSL.version")).Trim().Split('|')[0]);
                reg.Flush();
            }
        }
        if (applying) File.Delete(state);
        foreach (var dir in new[]{staging,backup})
        {
            foreach (var name in names.Keys)
            {
                var path=At(dir,name);
                if (File.Exists(path)) File.Delete(path);
            }
            RemoveEmpty(dir,names.Keys);
            if (Directory.Exists(dir)) Directory.Delete(dir);
        }
        RemoveEmpty(root,names.Keys);
        File.Delete(complete);
        File.Delete(At(journal,"owner"));
        File.Delete(plan);
        Directory.Delete(journal);
    }

    static void Execute(string source, bool uninstall, string expected)
    {
        Recover();
        phase = "目标目录非空或安装清单不匹配";
        var index = At(root,Index);
        if (!isolated) Require(!File.Exists(At(root,"MSL.receipt")));
        var previous = new Dictionary<string,string>(Win);
        if (File.Exists(index))
        {
            using var registration = isolated ? null : Registry.CurrentUser.OpenSubKey(Reg);
            var receipt = isolated ? File.ReadAllText(At(root,"MSL.receipt")) : registration?.GetValue("ManifestHash") as string;
            Require(receipt == Hash(index));
            previous = Read(index);
            previous.Add(Index,receipt!);
        }
        else Require(!uninstall && (!Directory.Exists(root) || !Directory.EnumerateFileSystemEntries(root).Any()));
        var next = new Dictionary<string,string>(Win);
        if (!uninstall)
        {
            phase = "01 安装源路径";
            Require(Path.IsPathFullyQualified(source));
            Safe(source);
            // NSIS may pass TEMP using a DOS short name. Compare canonical paths on both sides.
            source = Path.TrimEndingDirectorySeparator(Path.GetFullPath(source));
            Safe(source);
            Require(Directory.Exists(source) && !Inside(root,source) && !Inside(source,root));
            phase = "02 MSL.files 缺失";
            var manifest = At(source,Index);
            Require(File.Exists(manifest));
            phase = "03 MSL.files SHA256";
            var actual = Hash(manifest);
            if (actual != expected) {
                phase += $" expected={expected} actual={actual}";
                throw new InvalidDataException();
            }
            phase = "04 MSL.files 解析";
            var sizes = new Dictionary<string,long>(Win);
            next = Read(manifest,sizes);
            Require(!next.ContainsKey(Index) && !next.ContainsKey("Uninstall.exe"));
            foreach (var name in new[]{"MSL.Desktop.exe","MSL.jar",@"runtime\bin\java.exe","trust.json","trust.json.sig","MSL.version"})
            {
                phase = "05 必要文件 " + name;
                Require(next.ContainsKey(name) && File.Exists(At(source,name)));
            }
            // Walk actual NSIS output without following junctions. The compiled digest
            // binds this comparison to the original build payload, before augmentation.
            var seen = new HashSet<string>(Win);
            var dirs = new Stack<string>();
            dirs.Push(source);
            while (dirs.TryPop(out var dir))
            {
                foreach (var path in Directory.EnumerateFileSystemEntries(dir))
                {
                    var name = Path.GetRelativePath(source,path);
                    phase = "06 解压路径 " + name;
                    Safe(path);
                    if (Directory.Exists(path)) { dirs.Push(path); continue; }
                    if (name is Index or "Uninstall.exe") continue;
                    phase = "06 多余或重复文件 " + name;
                    Require(seen.Add(name) && next.ContainsKey(name));
                    phase = "06 SHA256 " + name;
                    var length = new FileInfo(path).Length;
                    actual = Hash(path);
                    if (actual != next[name] || length != sizes[name]) {
                        phase += $" expected={next[name]}/{sizes[name]} actual={actual}/{length}";
                        throw new InvalidDataException();
                    }
                }
            }
            foreach (var name in next.Keys) {
                phase = "06 缺少文件 " + name;
                Require(seen.Contains(name));
            }
            phase = "07 Uninstall.exe";
            var un = At(source,"Uninstall.exe");
            using (var stream = File.OpenRead(un))
                Require(stream.Length > 0 && (isolated || (stream.ReadByte() == 'M' && stream.ReadByte() == 'Z')));
            phase = "08 追加并重新解析 MSL.files";
            var unHash = Hash(un);
            File.AppendAllText(manifest,unHash+"\t"+new FileInfo(un).Length+"\tUninstall.exe\n");
            var updated = Read(manifest);
            Require(updated.Count == next.Count+1 && updated["Uninstall.exe"] == unHash &&
                next.All(pair => updated.TryGetValue(pair.Key,out var hash) && hash == pair.Value));
            next = updated;
            next.Add(Index,Hash(manifest));
        }

        var files = next.Keys.Union(previous.Keys,Win).ToList();
        phase = "文件正被占用或已修改，请退出程序并检查安装目录";
        foreach (var name in files.ToArray())
        {
            phase = "09 目标路径和所有权 " + name;
            var dest=At(root,name);
            Require(!Directory.Exists(dest));
            if (!File.Exists(dest)) continue;
            Require(previous.TryGetValue(name,out var digest));
            phase = "09 文件占用或已修改：" + name;
            CheckLock(dest);
            phase = "09 文件校验失败 " + name;
            var observed = Hash(dest);
            if (observed != digest && !uninstall && name == "MSL.version" &&
                LegacyMarker(dest, digest!, observed))
            {
                // Pin the checked bytes for the second check before moving.
                // The journal retains the actual old marker on rollback.
                previous[name] = observed;
                continue;
            }
            if (observed != digest)
            {
                Require(!next.ContainsKey(name));
                files.Remove(name); // preserve modified files on removal
            }
        }
        phase = "磁盘空间不足或没有写入权限";
        Require(new DriveInfo(root[..3]).AvailableFreeSpace >
            next.Keys.Sum(n=>new FileInfo(At(source,n)).Length) + 32L*1024*1024);
        Directory.CreateDirectory(root);
        Directory.CreateDirectory(journal);
        Save(At(journal,"plan"),string.Concat(files.Select(n=>next.GetValueOrDefault(n,new string('0',64))+"\t0\t"+n+"\n")));
        Save(At(journal,"owner"),"MSL/003:" + Hash(At(journal,"plan")));
        var staging = At(journal,"new");
        var backup = At(journal,"old");
        try
        {
            foreach (var (name,digest) in next)
            {
                var path = At(staging,name);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.Copy(At(source,name),path);
                Require(Hash(path)==digest);
            }
            phase = "切换程序文件失败，请检查占用";
            Save(At(journal,"state"), uninstall ? "removing" : "applying");
            foreach (var name in files)
            {
                var dest=At(root,name);
                if (File.Exists(dest))
                {
                    Require(previous.TryGetValue(name,out var digest) && Hash(dest)==digest);
                    Move(dest,At(backup,name));
                }
                if (next.ContainsKey(name)) Move(At(staging,name),dest);
            }
            if (!uninstall)
            {
                phase = "桌面端或内置 Java 后台启动验证失败";
                using var probe = Process.Start(new ProcessStartInfo(At(root,"MSL.Desktop.exe"),"--installer-probe")
                    { UseShellExecute=false,WorkingDirectory=root })!;
                Require(probe.WaitForExit(60000) && probe.ExitCode==0);
                // RPC shutdown acknowledges before the JVM releases its JAR and DLLs.
                var timer = Stopwatch.StartNew();
                while (true)
                {
                    try
                    {
                        CheckLock(At(root,"MSL.jar"));
                        CheckLock(At(root,@"runtime\bin\server\jvm.dll"));
                        break;
                    }
                    catch (IOException) when (timer.Elapsed < TimeSpan.FromSeconds(15))
                    {
                        Thread.Sleep(150);
                    }
                }

            }
            Save(At(journal,"committed"),"verified");
            if (isolated && uninstall) File.Delete(At(root,"MSL.receipt"));
        }
        finally
        {
            string failure=phase;
            Recover();
            phase=failure;
        }
    }

    static int Main(string[] args)
    {
        try
        {
            using var mutex = new Mutex(true,@"Local\MSL-Offline-Installer",out bool acquired);
            isolated = args.Length == 5 && args[4] == "isolated";
            Require(acquired && (args.Length==4 || isolated) && args[0] is "install" or "remove");
            ValidateLocation(args[1]);
            Execute(args[2],args[0]=="remove",args[3]);
            return 0;
        }
        catch (Exception error)
        {
            try { File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"error.txt"),Failure(error),Encoding.Unicode); } catch { }
            return 1;
        }
    }
}
