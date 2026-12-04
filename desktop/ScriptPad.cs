using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace CoreX {
    internal sealed class ScriptPad : Form {
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref POINT lParam);
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        const int WM_SETREDRAW = 0x000B, EM_GETSCROLLPOS = 0x04DD, EM_SETSCROLLPOS = 0x04DE;

        sealed class GutterPanel : Panel {
            public GutterPanel() { DoubleBuffered = true; Width = 48; Dock = DockStyle.Left; }
        }
        sealed class Document {
            public string Path, Original, Newline = "\n", EnvVars = "";
            public bool Bom, Dirty, Styling;
            public RichTextBox Text;
            public GutterPanel Gutter;
        }

        static readonly string[] Completions = {
            "#!/usr/bin/env bash","#!/usr/bin/env python3","#!/bin/sh","set -euo pipefail",
            "if","then","elif","else","fi","for","while","do","done","case","esac","function","return","exit",
            "echo","printf","export","local","readonly","chmod","chown","mkdir","grep","awk","sed","find","curl","systemctl",
            "def","class","import","from","try","except","finally","with","as","yield","async","await","print","subprocess",
            "const","let","var","require","process","console.log"
        };

        readonly string distro;
        readonly bool dark;
        readonly TabControl tabs = new TabControl { Dock = DockStyle.Fill };
        readonly ToolStripStatusLabel status = new ToolStripStatusLabel();
        readonly MenuStrip menu = new MenuStrip();
        readonly ListBox popup = new ListBox { Visible = false, Width = 220, Height = 150 };
        readonly Timer styleTimer = new Timer { Interval = 220 };
        Document Current { get { return (Document)tabs.SelectedTab.Tag; } }

        public ScriptPad(string d, bool dark = true) {
            distro = d; this.dark = dark;
            Text = "Script editor | " + d; Size = new Size(900, 620); StartPosition = FormStartPosition.CenterParent;
            var bar = new StatusStrip(); bar.Items.Add(status);
            Controls.Add(popup); Controls.Add(tabs); Controls.Add(menu); Controls.Add(bar); MainMenuStrip = menu;
            Item("New", Keys.Control | Keys.N, () => AddDoc(null));
            Item("Open", Keys.Control | Keys.O, Open);
            Item("Save", Keys.Control | Keys.S, () => Save());
            Item("Find", Keys.Control | Keys.F, Find);
            Item("Replace", Keys.Control | Keys.H, Replace);
            Item("Env vars", Keys.None, EditEnv);
            Item("Chmod +x", Keys.None, MakeExecutable);
            Item("Complete", Keys.Control | Keys.Space, ShowComplete);
            Item("Run", Keys.F5, () => Execute(false));
            Item("Debug", Keys.F9, () => Execute(true));

            popup.DoubleClick += (s, e) => AcceptComplete();
            popup.KeyDown += (s, e) => {
                if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Tab) { e.SuppressKeyPress = true; AcceptComplete(); }
                else if (e.KeyCode == Keys.Escape) { popup.Visible = false; Current.Text.Focus(); }
            };
            styleTimer.Tick += (s, e) => { styleTimer.Stop(); if (tabs.SelectedTab != null) Highlight(Current); };
            tabs.SelectedIndexChanged += (s, e) => { popup.Visible = false; LocationInfo(); };
            AddDoc(null);
            FormClosing += (s, e) => {
                styleTimer.Dispose();
                if (tabs.TabPages.Cast<TabPage>().Any(p => ((Document)p.Tag).Dirty) &&
                    MessageBox.Show(this, "Discard unsaved script edits?", "Close editor", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                    e.Cancel = true;
            };
        }

        public void OpenPath(string path) { AddDoc(path); }

        void Item(string label, Keys keys, Action fn) {
            var item = new ToolStripMenuItem(label) { ShortcutKeys = keys };
            item.Click += (s, e) => { try { fn(); } catch (Exception ex) { MessageBox.Show(this, ex.Message, Text); } };
            menu.Items.Add(item);
        }

        static string LoadText(string path, out bool bom) {
            var data = File.ReadAllBytes(path); bom = data.Length >= 3 && data[0] == 239 && data[1] == 187 && data[2] == 191;
            var value = new UTF8Encoding(false, true).GetString(data, bom ? 3 : 0, data.Length - (bom ? 3 : 0));
            if (value.IndexOf('\0') >= 0) throw new IOException("Choose a UTF-8 text file.");
            return value;
        }

        void AddDoc(string path) {
            var box = new RichTextBox {
                Dock = DockStyle.Fill, AcceptsTab = true, Font = new Font("Consolas", 11),
                WordWrap = false, DetectUrls = false, HideSelection = false, BorderStyle = BorderStyle.None,
                BackColor = dark ? Color.FromArgb(18, 23, 29) : Color.White,
                ForeColor = dark ? Color.Gainsboro : Color.FromArgb(24, 34, 40)
            };
            var gutter = new GutterPanel { BackColor = dark ? Color.FromArgb(24, 30, 38) : Color.FromArgb(236, 240, 242) };
            var d = new Document { Path = path, Text = box, Gutter = gutter };
            if (path != null) { d.Original = LoadText(path, out d.Bom); d.Newline = d.Original.Contains("\r\n") ? "\r\n" : "\n"; box.Text = d.Original; }

            var host = new Panel { Dock = DockStyle.Fill };
            host.Controls.Add(box); host.Controls.Add(gutter);
            var t = new TabPage(path == null ? "Untitled" : Path.GetFileName(path)) { Tag = d };
            t.Controls.Add(host); tabs.TabPages.Add(t); tabs.SelectedTab = t;

            gutter.Paint += (s, e) => PaintGutter(d, e.Graphics);
            box.VScroll += (s, e) => gutter.Invalidate();
            box.Resize += (s, e) => gutter.Invalidate();
            box.TextChanged += (s, e) => {
                gutter.Invalidate();
                if (d.Styling) return;
                d.Dirty = true;
                t.Text = (d.Path == null ? "Untitled" : Path.GetFileName(d.Path)) + " *";
                styleTimer.Stop(); styleTimer.Start();
            };
            box.SelectionChanged += (s, e) => { LocationInfo(); gutter.Invalidate(); };
            box.KeyDown += (s, e) => {
                if (popup.Visible && (e.KeyCode == Keys.Down || e.KeyCode == Keys.Up)) { popup.Focus(); e.Handled = true; }
                else if (popup.Visible && e.KeyCode == Keys.Escape) { popup.Visible = false; e.SuppressKeyPress = true; }
            };
            Highlight(d);
            box.Focus(); LocationInfo();
        }

        void PaintGutter(Document d, Graphics g) {
            var box = d.Text;
            int firstIndex = box.GetCharIndexFromPosition(new Point(0, 2));
            int firstLine = box.GetLineFromCharIndex(firstIndex);
            int maxLine = box.Lines.Length;
            Color numColor = dark ? Color.FromArgb(120, 145, 160) : Color.FromArgb(110, 125, 135);
            using (var brush = new SolidBrush(numColor)) {
                for (int line = firstLine; line <= maxLine; line++) {
                    int charIdx = box.GetFirstCharIndexFromLine(line);
                    if (charIdx < 0) break;
                    int y = box.GetPositionFromCharIndex(charIdx).Y;
                    if (y > d.Gutter.Height) break;
                    g.DrawString((line + 1).ToString(), box.Font, brush, 4, y);
                }
            }
        }

        void LocationInfo() {
            if (tabs.SelectedTab == null) return;
            var d = Current; int pos = d.Text.SelectionStart, line = d.Text.GetLineFromCharIndex(pos);
            string envTag = String.IsNullOrWhiteSpace(d.EnvVars) ? "" : "   |   Env set";
            status.Text = String.Format("{0}   |   Line {1}, column {2}{3}   |   {4}", distro, line + 1, pos - d.Text.GetFirstCharIndexFromLine(line) + 1, envTag, d.Path ?? "Unsaved script");
        }

        void Open() {
            using (var f = new OpenFileDialog { Multiselect = true, Filter = "Scripts and text|*.sh;*.bash;*.zsh;*.py;*.js;*.pl;*.rb;*.lua;*.awk;*.php;*.ps1;*.txt|All files|*.*" })
                if (f.ShowDialog(this) == DialogResult.OK) foreach (var path in f.FileNames) AddDoc(path);
        }

        bool Save() {
            var d = Current; string target = d.Path;
            if (target == null) { using (var f = new SaveFileDialog { FileName = "script.sh", Filter = "Scripts|*.sh;*.py;*.js;*.pl;*.rb;*.lua;*.ps1|All files|*.*" }) { if (f.ShowDialog(this) != DialogResult.OK) return false; target = f.FileName; } }
            if (d.Path != null) { bool bom; if (!File.Exists(target) || LoadText(target, out bom) != d.Original || bom != d.Bom) throw new IOException("The file changed on disk. Reopen it to resolve your edits."); }
            string text = d.Text.Text.Replace("\r\n", "\n").Replace("\n", d.Newline);
            string temp = Path.Combine(Path.GetDirectoryName(target), ".linuxcore-" + Guid.NewGuid().ToString("N") + ".tmp");
            try { File.WriteAllText(temp, text, new UTF8Encoding(d.Bom)); if (File.Exists(target)) File.Replace(temp, target, null); else File.Move(temp, target); }
            finally { if (File.Exists(temp)) File.Delete(temp); }
            d.Original = text; d.Dirty = false; d.Path = target; tabs.SelectedTab.Text = Path.GetFileName(target); LocationInfo(); return true;
        }

        void Find() {
            string needle = Dialogs.Input(this, "Find", "Find text", Current.Text.SelectedText); if (String.IsNullOrEmpty(needle)) return;
            var box = Current.Text; int start = box.SelectionStart + box.SelectionLength; int index = box.Text.IndexOf(needle, start, StringComparison.Ordinal);
            if (index < 0) index = box.Text.IndexOf(needle, StringComparison.Ordinal); if (index < 0) { status.Text = "No matching text"; return; }
            box.Select(index, needle.Length); box.Focus(); box.ScrollToCaret();
        }

        void Replace() {
            string old = Dialogs.Input(this, "Replace all", "Find text", Current.Text.SelectedText); if (String.IsNullOrEmpty(old)) return;
            string value = Dialogs.Input(this, "Replace all", "Replacement text", ""); if (value != null) Current.Text.Text = Current.Text.Text.Replace(old, value);
        }

        void EditEnv() {
            var d = Current;
            string next = Dialogs.Input(this, "Environment variables", "Space-separated KEY=VALUE entries for script execution", d.EnvVars);
            if (next != null) { d.EnvVars = next; LocationInfo(); }
        }

        async void MakeExecutable() {
            var d = Current;
            if ((d.Dirty || d.Path == null) && !Save()) return;
            string path = ResolveLinuxPath(d.Path);
            string cmd = path == null ? "chmod +x \"$(wslpath -u \"$1\")\"" : "chmod +x \"$1\"";
            var rep = await Platform.Capture("exec", distro, "sh", "-c", cmd, "chmod", path ?? d.Path);
            status.Text = rep.Code == 0 ? "Set +x on " + (path ?? d.Path) : rep.Error.Trim();
        }

        void ShowComplete() {
            var box = Current.Text;
            int pos = box.SelectionStart;
            int start = pos;
            while (start > 0 && (Char.IsLetterOrDigit(box.Text[start - 1]) || box.Text[start - 1] == '_' || box.Text[start - 1] == '-')) start--;
            string prefix = box.Text.Substring(start, pos - start);
            var matches = Completions.Where(c => c.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (matches.Length == 0) return;
            popup.Items.Clear(); popup.Items.AddRange(matches); popup.SelectedIndex = 0;
            Point pt = box.GetPositionFromCharIndex(pos);
            Point screen = box.PointToScreen(new Point(pt.X, pt.Y + 20));
            Point client = PointToClient(screen);
            popup.Location = new Point(Math.Min(client.X, ClientSize.Width - popup.Width - 10), Math.Min(client.Y, ClientSize.Height - popup.Height - 30));
            popup.Tag = start;
            popup.Visible = true; popup.BringToFront(); popup.Focus();
        }

        void AcceptComplete() {
            if (popup.SelectedItem == null) { popup.Visible = false; return; }
            var box = Current.Text;
            int start = (int)popup.Tag;
            int len = box.SelectionStart - start;
            box.Select(start, len);
            box.SelectedText = popup.SelectedItem.ToString();
            popup.Visible = false; box.Focus();
        }

        void Highlight(Document d) {
            var box = d.Text;
            if (box.TextLength > 65536) return;
            int start = box.SelectionStart, length = box.SelectionLength;
            var scroll = new POINT();
            d.Styling = true;
            SendMessage(box.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
            SendMessage(box.Handle, EM_GETSCROLLPOS, IntPtr.Zero, ref scroll);
            try {
                box.SelectAll();
                box.SelectionColor = dark ? Color.Gainsboro : Color.FromArgb(24, 34, 40);
                Color commentColor = dark ? Color.FromArgb(120, 195, 130) : Color.ForestGreen;
                Color keywordColor = dark ? Color.FromArgb(115, 185, 255) : Color.DarkBlue;
                Color stringColor = dark ? Color.FromArgb(240, 165, 125) : Color.Brown;
                foreach (Match m in Regex.Matches(box.Text, @"(?m)#[^\n]*|""(?:\\.|[^""\\])*""|'(?:[^'\\]|\\.)*'|\b(if|then|elif|else|fi|for|while|do|done|case|esac|def|import|from|return|function|class|var|let|const|try|except|with|local|export|exec|exit)\b")) {
                    box.Select(m.Index, m.Length);
                    box.SelectionColor = m.Value.StartsWith("#") ? commentColor : (m.Value.StartsWith("\"") || m.Value.StartsWith("'")) ? stringColor : keywordColor;
                }
                box.Select(start, length);
            } finally {
                SendMessage(box.Handle, EM_SETSCROLLPOS, IntPtr.Zero, ref scroll);
                SendMessage(box.Handle, WM_SETREDRAW, new IntPtr(1), IntPtr.Zero);
                box.Invalidate();
                d.Styling = false;
            }
        }

        string ResolveLinuxPath(string file) {
            foreach (string prefix in new[] { @"\\wsl.localhost\", @"\\wsl$\" }) {
                if (file.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) {
                    var tail = file.Substring(prefix.Length).Split(new[] { '\\' }, 2);
                    if (tail.Length != 2 || !tail[0].Equals(distro, StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Open this script from the selected distribution.");
                    return "/" + tail[1].Replace('\\', '/');
                }
            }
            return null;
        }

        void Execute(bool debug) {
            var d = Current; if ((d.Dirty || d.Path == null) && !Save()) return;
            string file = d.Path, linuxPath = ResolveLinuxPath(file);
            var envArgs = new List<string>();
            if (!String.IsNullOrWhiteSpace(d.EnvVars)) {
                foreach (string pair in d.EnvVars.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) {
                    int eq = pair.IndexOf('=');
                    if (eq <= 0) throw new InvalidOperationException("Environment entries must use KEY=VALUE.");
                    string key = pair.Substring(0, eq);
                    if (!key.All(c => Char.IsLetterOrDigit(c) || c == '_')) throw new InvalidOperationException("Invalid environment variable name: " + key);
                    envArgs.Add(pair);
                }
            }
            string runner;
            switch (Path.GetExtension(file).ToLowerInvariant()) {
                case ".py": runner = debug ? "python3 -m pdb" : "python3"; break;
                case ".sh": case ".bash": runner = debug ? "bash -x" : "bash"; break;
                case ".zsh": runner = debug ? "zsh -x" : "zsh"; break;
                case ".js": runner = debug ? "node inspect" : "node"; break;
                case ".rb": runner = "ruby"; break;
                case ".pl": runner = debug ? "perl -d" : "perl"; break;
                case ".lua": runner = "lua"; break;
                case ".awk": runner = "awk -f"; break;
                case ".php": runner = "php"; break;
                case ".ps1": runner = "pwsh -File"; break;
                default: runner = null; break;
            }
            if (debug && (runner == null || runner == "ruby" || runner == "lua" || runner == "awk -f" || runner == "php" || runner == "pwsh -File"))
                throw new InvalidOperationException("Choose a Bash, Zsh, Python, Perl or JavaScript file for this debugger.");
            string convert = linuxPath == null ? "p=$(wslpath -u \"$1\") || exit; " : "p=$1; ";
            string runCmd = debug
                ? runner + " \"$p\""
                : "if [ -x \"$p\" ] && [ \"$(head -c 2 \"$p\")\" = '#!' ]; then \"$p\"; else " + (runner == null ? "\"$p\"" : runner + " \"$p\"") + "; fi";
            string script = convert + "cd \"$(dirname \"$p\")\" || exit; " + runCmd + "; rc=$?; printf '\\n[Exit code: %s] Press Enter to close...' \"$rc\"; read -r _; exit \"$rc\"";
            var argv = new List<string> { "exec", distro };
            if (envArgs.Count > 0) { argv.Add("env"); argv.AddRange(envArgs); }
            argv.AddRange(new[] { "sh", "-c", script, "editor", linuxPath ?? file });
            Platform.ConsoleSession("LinuxCore X | " + distro, argv.ToArray());
        }
    }
}
