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
            Require(name is "MSL.Desktop.exe" or "MSL.jar" or "msl.cmd" or "trust.json" or "trust.json.sig"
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
        if (File.Exists(pointer))
        {
            var custom = File.ReadAllText(pointer).Trim().TrimStart('\uFEFF').Trim();
            if (custom.Length > 0) data.Add(Path.GetFullPath(custom));
        }
        journal = root + ".msl-transaction";
        Safe(journal);
        foreach (var path in data)
        {
            Safe(path);
            foreach (var target in new[] {root,journal})
                Require(!Inside(target,path) && !Inside(path,target));
        }
        phase = "请先在 MSL 中完成任务、停服并安全退出";
        foreach (var path in data.Where(Directory.Exists))
        {
            CheckLock(Path.Combine(path,"daemon.lock"));
            var instances = Path.Combine(path,"instances");
            Safe(instances);
            if (Directory.Exists(instances))
                foreach (var dir in Directory.EnumerateDirectories(instances))
                {
                    Safe(dir);
                    CheckLock(Path.Combine(dir,"supervisor.lock"));
                    Require(!File.Exists(Path.Combine(dir,"active.json")));
                }
        }
        foreach (var process in Process.GetProcessesByName("MSL.Desktop"))
            using (process) Require(process.HasExited);
        if (isolated) return;
        phase = "当前用户没有安装登记权限";
        using var registration = Registry.CurrentUser.OpenSubKey(Reg);
        using var writable = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall",true);
        Require(writable != null);
        phase = "已有安装，请使用原安装路径";
        if (registration?.GetValue("InstallLocation") is string location)
            Require(Win.Equals(Path.TrimEndingDirectorySeparator(location), root));
    }

    static void CheckLock(string file)
    {
        Safe(file);
        if (!File.Exists(file)) return;
        using var handle = File.Open(file,FileMode.Open,FileAccess.Read,FileShare.None);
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
                reg.SetValue("DisplayVersion",File.ReadAllText(At(root,"MSL.version")).Trim());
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
            using var registration = Registry.CurrentUser.OpenSubKey(Reg);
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
            if (Hash(dest)!=digest)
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
            try { File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"error.txt"),phase + " (" + error.GetType().Name + ")",Encoding.Unicode); } catch { }
            return 1;
        }
    }
}
