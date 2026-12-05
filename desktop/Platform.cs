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
        public static void EnsureStorageDirs(string root = null) {
            string path = root ?? StorageRoot;
            foreach (string sub in new[] { "", "wsl", "vm", "backups", "sessions" }) Directory.CreateDirectory(String.IsNullOrEmpty(sub) ? path : Path.Combine(path, sub));
        }
        public static void SetStorageRoot(string path) {
            if (String.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path)) throw new InvalidOperationException("Choose an absolute storage folder.");
            EnsureStorageDirs(path);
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
        static async Task<byte[]> ReadBytesBounded(Stream stream, bool[] clipped) {
            const int limit = 2 * 1024 * 1024;
            using (var ms = new MemoryStream()) {
                var buf = new byte[4096];
                int n;
                while ((n = await stream.ReadAsync(buf, 0, buf.Length).ConfigureAwait(false)) != 0) {
                    int room = limit - (int)ms.Length;
                    if (room > 0) ms.Write(buf, 0, Math.Min(n, room));
                    if (n > room) clipped[0] = true;
                }
                return ms.ToArray();
            }
        }
        public static string DecodeOutput(byte[] bytes) {
            if (bytes == null || bytes.Length == 0) return "";
            bool hasLeBom = bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE;
            bool hasBeBom = bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF;
            bool looksLe = hasLeBom;
            if (!hasBeBom && !looksLe) {
                int pairs = Math.Min(bytes.Length / 2, 32);
                int oddNuls = 0;
                for (int i = 0; i < pairs; i++) {
                    if (bytes[i * 2] != 0 && bytes[i * 2 + 1] == 0) oddNuls++;
                }
                looksLe = pairs >= 2 && oddNuls * 2 >= pairs;
            }
            string text;
            if (hasBeBom) text = Encoding.BigEndianUnicode.GetString(bytes, 2, (bytes.Length - 2) & ~1);
            else if (looksLe) {
                int start = hasLeBom ? 2 : 0;
                text = Encoding.Unicode.GetString(bytes, start, (bytes.Length - start) & ~1);
            } else {
                int start = (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) ? 3 : 0;
                text = Encoding.UTF8.GetString(bytes, start, bytes.Length - start);
            }
            return text.TrimStart('\uFEFF').Replace("\0", "");
        }
        static int DefaultTimeout(string[] args) {
            bool longOp = args.Length > 0 && (args[0] == "install" || args[0] == "move" || args[0] == "backup" || args[0] == "restore" || args[0] == "clone" || args[0] == "compact" || args[0] == "vm-compact");
            return longOp ? 600000 : 30000;
        }
        public static Task<Report> Capture(params string[] args) {
            return CaptureExeTimeout(Core, DefaultTimeout(args), PrepareProcessArgs(args));
        }
        public static Task<Report> CaptureTimeout(int timeoutMs, params string[] args) {
            return CaptureExeTimeout(Core, timeoutMs, PrepareProcessArgs(args));
        }
        public static Task<Report> CaptureExe(string exe, params string[] args) {
            return CaptureExeTimeout(exe, DefaultTimeout(args), args);
        }
        public static async Task<Report> CaptureExeTimeout(string exe, int timeoutMs, params string[] args) {
            var start=StartInfo(exe,args);
            start.RedirectStandardOutput=true; start.RedirectStandardError=true;
            start.CreateNoWindow=true;
            using (var proc=Process.Start(start)) {
                var outClip = new bool[1];
                var errClip = new bool[1];
                var output = ReadBytesBounded(proc.StandardOutput.BaseStream, outClip);
                var error = ReadBytesBounded(proc.StandardError.BaseStream, errClip);
                var all = Task.WhenAll(output,error);
                if (await Task.WhenAny(all, Task.Delay(timeoutMs)).ConfigureAwait(false) != all) {
                    try { if (!proc.HasExited) proc.Kill(); } catch {}
                    return new Report { Code = -1, Output = "", Error = "Command timed out after " + (timeoutMs / 1000) + " s." };
                }
                proc.WaitForExit();
                string outText = DecodeOutput(output.Result) + (outClip[0] ? "\r\n[Display limited to 2 MiB]" : "");
                string errText = DecodeOutput(error.Result) + (errClip[0] ? "\r\n[Display limited to 2 MiB]" : "");
                return new Report {Code=proc.ExitCode,Output=outText,Error=errText};
            }
        }
        public static int RunElevated(string exe, string arguments) {
            var info = new ProcessStartInfo(exe, arguments) {
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory
            };
            using (var p = Process.Start(info)) {
                p.WaitForExit();
                return p.ExitCode;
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
        public static string WmiValue(string query, string field) {
            try {
                using (var s = new ManagementObjectSearcher(query))
                using (var rows = s.Get())
                    foreach (ManagementObject row in rows) using (row)
                        return Convert.ToString(row[field]);
            } catch {}
            return "Unknown";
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
