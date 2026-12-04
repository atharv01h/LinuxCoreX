using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CoreX {
    internal sealed class FileManager : Form {
        readonly string distro;
        readonly bool dark;
        readonly TextBox winPath = new TextBox { Dock = DockStyle.Fill };
        readonly TextBox linPath = new TextBox { Dock = DockStyle.Fill };
        readonly ListView winList = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false };
        readonly ListView linList = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false, AllowDrop = true };
        readonly ToolStripStatusLabel status = new ToolStripStatusLabel { Text = "Ready" };
        bool focusLinux;

        public FileManager(string distro, bool dark) {
            this.distro = distro;
            this.dark = dark;
            Text = "Dual-Pane File Manager | " + distro;
            Size = new Size(1080, 660);
            MinimumSize = new Size(820, 480);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9.5f);

            var split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 520 };
            split.Panel1.Controls.Add(BuildPane("Windows Host", winPath, winList, false));
            split.Panel2.Controls.Add(BuildPane("Linux Guest (" + distro + ")", linPath, linList, true));

            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 42, Padding = new Padding(8, 5, 8, 5), AutoScroll = true };
            AddTool(bar, "Win -> Linux", () => CopyAcross(true));
            AddTool(bar, "Linux -> Win", () => CopyAcross(false));
            AddTool(bar, "New folder", MakeDir);
            AddTool(bar, "Rename", RenameSelected);
            AddTool(bar, "Delete", DeleteSelected);
            AddTool(bar, "Chmod", ChmodSelected);
            AddTool(bar, "Search", SearchActive);
            AddTool(bar, "Edit script", EditSelected);
            AddTool(bar, "Terminal here", TerminalHere);
            AddTool(bar, "Explorer", OpenInExplorer);

            var statusStrip = new StatusStrip();
            statusStrip.Items.Add(status);

            Controls.Add(split);
            Controls.Add(bar);
            Controls.Add(statusStrip);

            winList.Columns.Add("Name", 220); winList.Columns.Add("Type", 75); winList.Columns.Add("Size", 90); winList.Columns.Add("Modified", 125);
            linList.Columns.Add("Name", 200); linList.Columns.Add("Mode", 70); linList.Columns.Add("Size", 85); linList.Columns.Add("Modified", 145);

            winList.Enter += (s, e) => focusLinux = false;
            linList.Enter += (s, e) => focusLinux = true;
            winList.DoubleClick += (s, e) => ActivateItem(false);
            linList.DoubleClick += (s, e) => ActivateItem(true);

            linList.DragEnter += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            linList.DragDrop += async (s, e) => {
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null && files.Length > 0) await CopyWindowsFilesToLinux(files);
            };

            ApplyColors(bar, statusStrip);
            winPath.Text = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            linPath.Text = "/";
            Shown += async (s, e) => {
                split.SplitterDistance = Math.Max(260, split.ClientSize.Width / 2);
                LoadWin();
                await LoadLinux();
            };
        }

        Control BuildPane(string caption, TextBox box, ListView list, bool isLinux) {
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(6) };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var nav = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
            nav.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            nav.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 54));
            nav.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 54));
            var go = new Button { Text = "Go", Dock = DockStyle.Fill };
            var up = new Button { Text = "Up", Dock = DockStyle.Fill };
            go.Click += async (s, e) => { if (isLinux) await LoadLinux(); else LoadWin(); };
            up.Click += async (s, e) => {
                if (isLinux) { linPath.Text = ParentLinuxPath(linPath.Text); await LoadLinux(); }
                else { var p = Directory.GetParent(winPath.Text); if (p != null) { winPath.Text = p.FullName; LoadWin(); } }
            };
            box.KeyDown += async (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; if (isLinux) await LoadLinux(); else LoadWin(); } };
            nav.Controls.Add(box, 0, 0); nav.Controls.Add(go, 1, 0); nav.Controls.Add(up, 2, 0);
            root.Controls.Add(new Label { Text = caption, Dock = DockStyle.Fill, Font = new Font(Font, FontStyle.Bold) }, 0, 0);
            root.Controls.Add(nav, 0, 1);
            root.Controls.Add(list, 0, 2);
            return root;
        }

        void AddTool(FlowLayoutPanel bar, string text, Func<Task> fn) {
            var b = new Button { Text = text, AutoSize = true, Height = 30, Margin = new Padding(0, 0, 6, 0), UseVisualStyleBackColor = true, ForeColor = Color.FromArgb(20, 35, 40) };
            b.Click += async (s, e) => { try { await fn(); } catch (Exception ex) { status.Text = ex.Message; MessageBox.Show(this, ex.Message, Text); } };
            bar.Controls.Add(b);
        }

        void ApplyColors(FlowLayoutPanel bar, StatusStrip strip) {
            Color bg = dark ? Color.FromArgb(25, 30, 36) : Color.FromArgb(248, 249, 249);
            Color fg = dark ? Color.WhiteSmoke : Color.FromArgb(24, 34, 40);
            Color listBg = dark ? Color.FromArgb(14, 19, 24) : Color.White;
            BackColor = bar.BackColor = strip.BackColor = bg;
            ForeColor = strip.ForeColor = fg;
            foreach (var lv in new[] { winList, linList }) { lv.BackColor = listBg; lv.ForeColor = fg; }
            foreach (var tb in new[] { winPath, linPath }) { tb.BackColor = listBg; tb.ForeColor = fg; }
        }

        static string ParentLinuxPath(string path) {
            if (String.IsNullOrWhiteSpace(path) || path == "/") return "/";
            string trimmed = path.TrimEnd('/');
            int idx = trimmed.LastIndexOf('/');
            return idx <= 0 ? "/" : trimmed.Substring(0, idx);
        }

        static string JoinLinux(string dir, string name) {
            return dir == "/" ? "/" + name : dir.TrimEnd('/') + "/" + name;
        }

        void LoadWin() {
            string path = winPath.Text.Trim();
            if (!Directory.Exists(path)) { status.Text = "Windows folder not found: " + path; return; }
            winList.BeginUpdate();
            winList.Items.Clear();
            try {
                var di = new DirectoryInfo(path);
                foreach (var d in di.GetDirectories().OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)) {
                    var item = new ListViewItem(new[] { d.Name, "dir", "", d.LastWriteTime.ToString("yyyy-MM-dd HH:mm") }) { Tag = "dir" };
                    winList.Items.Add(item);
                }
                foreach (var f in di.GetFiles().OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)) {
                    var item = new ListViewItem(new[] { f.Name, "file", f.Length.ToString(), f.LastWriteTime.ToString("yyyy-MM-dd HH:mm") }) { Tag = "file" };
                    winList.Items.Add(item);
                }
                status.Text = "Windows: " + di.FullName + " (" + winList.Items.Count + " items)";
            } catch (Exception ex) { status.Text = ex.Message; }
            finally { winList.EndUpdate(); }
        }

        async Task LoadLinux() {
            string path = String.IsNullOrWhiteSpace(linPath.Text) ? "/" : linPath.Text.Trim();
            if (!path.StartsWith("/")) throw new InvalidOperationException("Enter an absolute Linux path starting with /.");
            linPath.Text = path;
            status.Text = "Listing " + distro + ":" + path + "...";
            const string script = "cd \"$1\" || exit 1; for f in .* *; do [ \"$f\" = . ] && continue; [ \"$f\" = .. ] && continue; [ -e \"$f\" ] || [ -L \"$f\" ] || continue; stat -c '%F|%a|%s|%y|%n' -- \"$f\" 2>/dev/null || printf 'entry|?|0||%s\\n' \"$f\"; done";
            var rep = await Platform.Capture("exec", distro, "sh", "-c", script, "fm", path);
            if (rep.Code != 0) { status.Text = rep.Error.Trim(); return; }
            linList.BeginUpdate();
            linList.Items.Clear();
            var rows = new List<ListViewItem>();
            foreach (string line in rep.Output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)) {
                var parts = line.Split(new[] { '|' }, 5);
                if (parts.Length < 5) continue;
                string kind = parts[0].Contains("directory") ? "dir" : parts[0].Contains("symbolic") ? "link" : "file";
                string stamp = parts[3].Length >= 16 ? parts[3].Substring(0, 16) : parts[3];
                string size = kind == "dir" ? "<dir>" : parts[2];
                rows.Add(new ListViewItem(new[] { parts[4], parts[1] + " " + kind, size, stamp }) { Tag = kind });
            }
            linList.Items.AddRange(rows.OrderBy(i => (string)i.Tag != "dir").ThenBy(i => i.Text, StringComparer.OrdinalIgnoreCase).ToArray());
            linList.EndUpdate();
            status.Text = distro + ": " + path + " (" + linList.Items.Count + " items)";
        }

        async void ActivateItem(bool isLinux) {
            var lv = isLinux ? linList : winList;
            if (lv.SelectedItems.Count == 0) return;
            var sel = lv.SelectedItems[0];
            if ((string)sel.Tag == "dir") {
                if (isLinux) { linPath.Text = JoinLinux(linPath.Text, sel.Text); await LoadLinux(); }
                else { winPath.Text = Path.Combine(winPath.Text, sel.Text); LoadWin(); }
            }
        }

        async Task CopyWindowsFilesToLinux(string[] paths) {
            string dest = linPath.Text.Trim();
            foreach (string src in paths) {
                var r = await Platform.Capture("exec", distro, "sh", "-c", "cp -a -- \"$(wslpath -u \"$1\")\" \"$2/\"", "cp", src, dest);
                if (r.Code != 0) throw new IOException(r.Error + r.Output);
            }
            await LoadLinux();
            status.Text = "Copied " + paths.Length + " item(s) to " + distro + ":" + dest;
        }

        async Task CopyAcross(bool winToLinux) {
            if (winToLinux) {
                if (winList.SelectedItems.Count == 0) throw new InvalidOperationException("Select a Windows file or folder on the left.");
                string src = Path.Combine(winPath.Text, winList.SelectedItems[0].Text);
                await CopyWindowsFilesToLinux(new[] { src });
            } else {
                if (linList.SelectedItems.Count == 0) throw new InvalidOperationException("Select a Linux file or folder on the right.");
                string src = JoinLinux(linPath.Text, linList.SelectedItems[0].Text);
                var r = await Platform.Capture("exec", distro, "sh", "-c", "cp -a -- \"$1\" \"$(wslpath -u \"$2\")/\"", "cp", src, winPath.Text);
                if (r.Code != 0) throw new IOException(r.Error + r.Output);
                LoadWin();
                status.Text = "Copied " + linList.SelectedItems[0].Text + " to " + winPath.Text;
            }
        }

        async Task MakeDir() {
            string name = Dialogs.Input(this, "New folder", "Folder name", "new-folder");
            if (String.IsNullOrWhiteSpace(name) || name.IndexOfAny(new[] { '/', '\\' }) >= 0) return;
            if (focusLinux) {
                var r = await Platform.Capture("exec", distro, "mkdir", "-p", "--", JoinLinux(linPath.Text, name));
                if (r.Code != 0) throw new IOException(r.Error);
                await LoadLinux();
            } else {
                Directory.CreateDirectory(Path.Combine(winPath.Text, name));
                LoadWin();
            }
        }

        async Task RenameSelected() {
            var lv = focusLinux ? linList : winList;
            if (lv.SelectedItems.Count == 0) throw new InvalidOperationException("Select an item to rename.");
            string oldName = lv.SelectedItems[0].Text;
            string next = Dialogs.Input(this, "Rename", "New name", oldName);
            if (String.IsNullOrWhiteSpace(next) || next == oldName || next.IndexOfAny(new[] { '/', '\\' }) >= 0) return;
            if (focusLinux) {
                var r = await Platform.Capture("exec", distro, "mv", "-n", "--", JoinLinux(linPath.Text, oldName), JoinLinux(linPath.Text, next));
                if (r.Code != 0) throw new IOException(r.Error);
                await LoadLinux();
            } else {
                string src = Path.Combine(winPath.Text, oldName), dst = Path.Combine(winPath.Text, next);
                if (Directory.Exists(src)) Directory.Move(src, dst); else File.Move(src, dst);
                LoadWin();
            }
        }

        async Task DeleteSelected() {
            var lv = focusLinux ? linList : winList;
            if (lv.SelectedItems.Count == 0) throw new InvalidOperationException("Select an item to delete.");
            string name = lv.SelectedItems[0].Text;
            if (MessageBox.Show(this, "Delete \"" + name + "\" from " + (focusLinux ? distro : "Windows") + "?", "Confirm delete", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
            if (focusLinux) {
                var r = await Platform.Capture("exec", distro, "rm", "-rf", "--", JoinLinux(linPath.Text, name));
                if (r.Code != 0) throw new IOException(r.Error);
                await LoadLinux();
            } else {
                string target = Path.Combine(winPath.Text, name);
                if (Directory.Exists(target)) Directory.Delete(target, true); else File.Delete(target);
                LoadWin();
            }
        }

        async Task ChmodSelected() {
            if (linList.SelectedItems.Count == 0) throw new InvalidOperationException("Select a Linux item on the right pane.");
            string target = JoinLinux(linPath.Text, linList.SelectedItems[0].Text);
            string mode = Dialogs.Input(this, "Linux permissions", "Octal permissions (e.g. 755 or 644)", "644");
            if (String.IsNullOrWhiteSpace(mode) || !mode.All(c => c >= '0' && c <= '7') || mode.Length > 4) return;
            var r = await Platform.Capture("exec", distro, "chmod", mode, "--", target);
            if (r.Code != 0) throw new IOException(r.Error);
            await LoadLinux();
        }

        async Task SearchActive() {
            string pattern = Dialogs.Input(this, "Search", "Filename pattern (case-insensitive substring)", "");
            if (String.IsNullOrWhiteSpace(pattern)) return;
            if (focusLinux) {
                var r = await Platform.Capture("exec", distro, "find", linPath.Text, "-maxdepth", "4", "-iname", "*" + pattern + "*");
                MessageBox.Show(this, String.IsNullOrWhiteSpace(r.Output) ? "No matches." : r.Output, "Linux search results");
            } else {
                var hits = Directory.EnumerateFileSystemEntries(winPath.Text, "*" + pattern + "*", SearchOption.TopDirectoryOnly).Take(100);
                MessageBox.Show(this, String.Join("\r\n", hits.DefaultIfEmpty("No matches.")), "Windows search results");
            }
        }

        Task EditSelected() {
            string target = null;
            if (focusLinux && linList.SelectedItems.Count > 0) {
                string p = JoinLinux(linPath.Text, linList.SelectedItems[0].Text).TrimStart('/').Replace('/', '\\');
                target = @"\\wsl.localhost\" + distro + @"\" + p;
            } else if (!focusLinux && winList.SelectedItems.Count > 0) {
                target = Path.Combine(winPath.Text, winList.SelectedItems[0].Text);
            }
            if (target == null || Directory.Exists(target)) throw new InvalidOperationException("Select a file to edit.");
            var pad = new ScriptPad(distro, dark);
            pad.OpenPath(target);
            pad.Show(this);
            return Task.CompletedTask;
        }

        Task TerminalHere() {
            if (focusLinux) Platform.ConsoleSession("LinuxCore X | " + distro, "exec", distro, "sh", "-c", "cd \"$1\" && exec \"${SHELL:-/bin/sh}\" -l", "fm", linPath.Text);
            else Platform.ConsoleSession("LinuxCore X | " + distro, "exec", distro, "sh", "-c", "cd \"$(wslpath -u \"$1\")\" && exec \"${SHELL:-/bin/sh}\" -l", "fm", winPath.Text);
            return Task.CompletedTask;
        }

        Task OpenInExplorer() {
            string target = focusLinux
                ? @"\\wsl.localhost\" + distro + @"\" + linPath.Text.TrimStart('/').Replace('/', '\\')
                : winPath.Text;
            Process.Start(Platform.StartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), new[] { target })).Dispose();
            return Task.CompletedTask;
        }
    }
}

