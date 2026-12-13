using System.Diagnostics;
using System.IO;

namespace Msl.Desktop.Services;

// The Java 21 Windows launcher probes java.dll using the system ANSI code page.
// Only the bundled JRE gets a temporary alias, never a server or user-selected JRE.
internal sealed class RuntimeAlias : IDisposable
{
    private readonly string parent;
    private readonly string link;
    private readonly string target;
    public string Executable => Path.Combine(link, "bin", "java.exe");

    private RuntimeAlias(string directory)
    {
        target = directory;
        parent = Directory.CreateTempSubdirectory("msl-jre-").FullName;
        link = Path.Combine(parent, "jre");
    }

    public static RuntimeAlias? TryCreate(string java)
    {
        string home = Path.Combine(AppContext.BaseDirectory, "runtime");
        if (java.All(c => c < 128) || !string.Equals(java, Path.Combine(home, "bin", "java.exe"),
            StringComparison.OrdinalIgnoreCase)) return null;
        RuntimeAlias? alias = null;
        try
        {
            if (new DirectoryInfo(home).Attributes.HasFlag(FileAttributes.ReparsePoint)) return null;
            alias = new RuntimeAlias(home);
            // No path is interpolated into the command. Use a private, fresh temp directory.
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"cmd.exe"),
                "/d /v:off /c mklink /J jre \"%MSL_BUNDLED_JRE%\"")
            {
                UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = alias.parent,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            start.Environment["MSL_BUNDLED_JRE"] = home;
            using var proc = Process.Start(start);
            if (proc != null && proc.WaitForExit(5000) && proc.ExitCode == 0 && alias.IsOurs() && File.Exists(alias.Executable))
                return alias;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { }
        alias?.Dispose();
        return null;
    }

    private bool IsOurs() => string.Equals(Directory.ResolveLinkTarget(link, false)?.FullName,
        target, StringComparison.OrdinalIgnoreCase);

    public void Dispose()
    {
        try
        {
            if (IsOurs()) Directory.Delete(link, recursive:false);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        // ResolveLinkTarget can throw when mklink failed. Only remove an empty parent.
        try { Directory.Delete(parent, recursive:false); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
