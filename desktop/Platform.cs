using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace CoreX {
    internal sealed class Report {
        public int Code;
        public string Output, Error;
        public override string ToString() {
            return Output.TrimEnd() + (String.IsNullOrWhiteSpace(Error) ? "" : "\r\n\r\n[stderr]\r\n" + Error.TrimEnd()) + "\r\n\r\nExit code " + Code;
        }
    }

    internal static class Platform {
        public static readonly string Core = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "linuxcore.exe");
        public static readonly string SystemDir = Environment.SystemDirectory;
        public static readonly string TerminalAlias = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps\wt.exe");

        public static string DefaultStorageRoot() {
            string localData = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data");
            try {
                Directory.CreateDirectory(localData);
                string probe = Path.Combine(localData, ".write-check-" + Process.GetCurrentProcess().Id);
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return localData;
            } catch {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LinuxCoreX");
            }
        }
        public static string StorageRoot {
            get {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\LinuxCoreX")) {
                    string val = key == null ? null : key.GetValue("StorageRoot") as string;
                    if (!String.IsNullOrWhiteSpace(val) && Path.IsPathRooted(val)) return val;
                }
                return DefaultStorageRoot();
            }
        }
        public static string DataDir { get { return StorageRoot; } }
        public static string WslDir { get { return Path.Combine(StorageRoot, "wsl"); } }
        public static string VmDir { get { return Path.Combine(StorageRoot, "vm"); } }
        public static string BackupDir { get { return Path.Combine(StorageRoot, "backups"); } }
        public static void SetStorageRoot(string path) {
            if (String.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path)) throw new InvalidOperationException("Choose an absolute storage folder.");
            foreach (string sub in new[] { "", "wsl", "vm", "backups", "sessions" }) Directory.CreateDirectory(String.IsNullOrEmpty(sub) ? path : Path.Combine(path, sub));
            using (var key = Registry.CurrentUser.CreateSubKey(@"Software\LinuxCoreX")) key.SetValue("StorageRoot", path);
        }
        public static void ResetStorageRoot() {
            using (var key = Registry.CurrentUser.CreateSubKey(@"Software\LinuxCoreX")) key.DeleteValue("StorageRoot", false);
            SetStorageRoot(DefaultStorageRoot());
        }
        public static string QemuTool(string name) {
            string local = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "qemu", name);
            if (File.Exists(local)) return local;
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "qemu", name);
        }

        public static string Quote(string s) {
            if (s.Length > 0 && !s.Any(c => Char.IsWhiteSpace(c) || c == '"')) return s;
            var text = new StringBuilder("\"");
            int slashes = 0;
            foreach (char c in s) {
                if (c == '\\') { slashes++; continue; }
                text.Append('\\', c == '"' ? slashes * 2 + 1 : slashes).Append(c);
                slashes = 0;
            }
            return text.Append('\\', slashes * 2).Append('"').ToString();
        }
        public static string Join(IEnumerable<string> args) { return String.Join(" ", args.Select(Quote)); }
        public static ProcessStartInfo StartInfo(string exe, IEnumerable<string> args) {
            return new ProcessStartInfo(exe, Join(args)) {UseShellExecute=false, WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory};
        }
        static async Task<string> ReadBounded(StreamReader reader) {
            const int limit = 1024 * 1024;
            var result = new StringBuilder();
            var buf = new char[4096];
            bool clipped = false;
            int n;
            while ((n = await reader.ReadAsync(buf,0,buf.Length).ConfigureAwait(false)) != 0) {
                int take = Math.Min(n,limit-result.Length);
                result.Append(buf,0,take);
                if (take<n) clipped=true;
            }
            return result.ToString() + (clipped ? "\r\n[Display limited to 1 MiB]" : "");
        }
        public static Task<Report> Capture(params string[] args) {
            return CaptureExe(Core, args);
        }
        public static async Task<Report> CaptureExe(string exe, params string[] args) {
            var start=StartInfo(exe,args);
            start.RedirectStandardOutput=true; start.RedirectStandardError=true;
            start.StandardOutputEncoding=Encoding.UTF8; start.StandardErrorEncoding=Encoding.UTF8;
            start.CreateNoWindow=true;
            bool longOp = args.Length > 0 && (args[0] == "install" || args[0] == "move" || args[0] == "backup" || args[0] == "restore" || args[0] == "clone" || args[0] == "compact" || args[0] == "vm-compact");
            int timeoutMs = longOp ? 600000 : 30000;
            using (var proc=Process.Start(start)) {
                var output=ReadBounded(proc.StandardOutput);
                var error=ReadBounded(proc.StandardError);
                var all = Task.WhenAll(output,error);
                if (await Task.WhenAny(all, Task.Delay(timeoutMs)).ConfigureAwait(false) != all) {
                    try { if (!proc.HasExited) proc.Kill(); } catch {}
                    return new Report { Code = -1, Output = "", Error = "Command timed out after " + (timeoutMs / 1000) + " s." };
                }
                proc.WaitForExit();
                return new Report {Code=proc.ExitCode,Output=output.Result,Error=error.Result};
            }
        }
        public static Action<string, string[]> TerminalLauncher;

        public static string[] PrepareProcessArgs(string[] args) {
            if (!args.Any(s => s.IndexOfAny(new[]{'\n','\r'}) >= 0) && Join(args).Length < 8000) return args;
            string dir = Path.Combine(DataDir, "sessions");
            Directory.CreateDirectory(dir);
            foreach (string old in Directory.GetFiles(dir, "run-*.args")) {
                try { if (File.GetLastWriteTimeUtc(old) < DateTime.UtcNow.AddHours(-1)) File.Delete(old); } catch {}
            }
            string file = Path.Combine(dir, "run-" + Guid.NewGuid().ToString("N") + ".args");
            File.WriteAllText(file, String.Join("\0", args) + "\0", new UTF8Encoding(false));
            return new[] {"@" + file};
        }
        public static void OpenExternalConsole(params string[] args) {
            var forwarded = PrepareProcessArgs(args);
            var info = new ProcessStartInfo(Core, Join(forwarded)) {
                UseShellExecute = true,
                WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory
            };
            Process.Start(info).Dispose();
        }
        public static void ConsoleSession(string title, params string[] args) {
            if (TerminalLauncher != null) { TerminalLauncher(title, args); return; }
            OpenExternalConsole(args);
        }
        public static SortedDictionary<string,int> Distributions() {
            var items = new SortedDictionary<string,int>(StringComparer.OrdinalIgnoreCase);
            using (var root=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Lxss")) {
                if (root!=null) foreach(string child in root.GetSubKeyNames()) using(var d=root.OpenSubKey(child)) {
                    if(d==null) continue;
                    var name=d.GetValue("DistributionName") as string;
                    var version=d.GetValue("Version");
                    if (!String.IsNullOrEmpty(name) && version is int) items[name]=(int)version;
                }
            }
            return items;
        }
        public static string MicrophonePrivacyStatus() {
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone")) {
                if (key == null) return "Unknown (Windows privacy key missing)";
                return Convert.ToString(key.GetValue("Value")) ?? "Unknown";
            }
        }
        public static string HostReport(string title, params string[] queries) {
            var text=new StringBuilder(title+"\r\n");
            foreach(var query in queries) {
                text.AppendLine().AppendLine(query);
                try {
                    using(var search=new ManagementObjectSearcher(query))
                    using(var rows=search.Get()) {
                        int count=0;
                        foreach(ManagementObject row in rows) using(row) {
                            count++;
                            foreach(var p in row.Properties) {
                                var array=p.Value as Array;
                                text.AppendLine(p.Name+"    "+(array==null ? Convert.ToString(p.Value) : String.Join(", ",array.Cast<object>())));
                            }
                            text.AppendLine();
                        }
                        if(count==0) text.AppendLine("(No devices reported)");
                    }
                } catch(ManagementException ex) {text.AppendLine(ex.Message);}
            }
            return text.ToString();
        }
    }
}
