using System;
using System.Drawing;
using System.Windows.Forms;

namespace CoreX {
    internal sealed class TerminalHost : UserControl {
        readonly TabControl tabs = new TabControl { Dock = DockStyle.Fill };
        readonly FlowLayoutPanel bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 38, Padding = new Padding(4, 3, 4, 3), WrapContents = false, AutoScroll = true };
        readonly Func<string> getDistro;
        bool dark;

        public TerminalHost(Func<string> getDistro, bool dark) {
            this.getDistro = getDistro;
            this.dark = dark;
            Dock = DockStyle.Fill;

            AddBtn("+ Shell", () => OpenShell(SafeDistro()));
            AddBtn("+ Root", () => {
                string d = SafeDistro();
                if (MessageBox.Show(this, "Open a root shell inside " + d + "?", "Root shell", MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.OK)
                    OpenSession("root@" + d, "exec", d, "sh", "-c", "if [ \"$(id -u)\" = 0 ]; then exec \"${SHELL:-/bin/bash}\" -l; else exec su - root; fi");
            });
            AddBtn("Split pane", SplitActive);
            AddBtn("Copy", () => { var t = ActiveTerminal(); if (t != null) t.CopySelection(); });
            AddBtn("Paste", () => { var t = ActiveTerminal(); if (t != null) t.PasteClipboard(); });
            AddBtn("Clear", () => { var t = ActiveTerminal(); if (t != null) t.ClearScreen(); });
            AddBtn("Find", FindInTerminal);
            AddBtn("Close tab", CloseActiveTab);
            AddBtn("Pop out", PopOutShell);

            tabs.SelectedIndexChanged += (s, e) => { var t = ActiveTerminal(); if (t != null) t.Focus(); };
            Controls.Add(tabs);
            Controls.Add(bar);
            SetTheme(dark);
        }

        string SafeDistro() {
            string d = getDistro();
            if (String.IsNullOrEmpty(d)) throw new InvalidOperationException("Select or install a WSL 2 distribution first.");
            return d;
        }

        void AddBtn(string text, Action fn) {
            var b = new Button { Text = text, AutoSize = true, Height = 30, Margin = new Padding(0, 0, 6, 0), UseVisualStyleBackColor = true, ForeColor = Color.FromArgb(20, 35, 40) };
            b.Click += (s, e) => { try { fn(); } catch (Exception ex) { MessageBox.Show(this, ex.Message, "Terminal"); } };
            bar.Controls.Add(b);
        }

        public TerminalControl ActiveTerminal() {
            if (tabs.SelectedTab == null) return null;
            var split = tabs.SelectedTab.Controls[0] as SplitContainer;
            if (split != null) {
                var t1 = split.Panel1.Controls[0] as TerminalControl;
                var t2 = split.Panel2.Controls.Count > 0 ? split.Panel2.Controls[0] as TerminalControl : null;
                if (t2 != null && t2.Focused) return t2;
                return t1;
            }
            return tabs.SelectedTab.Controls[0] as TerminalControl;
        }

        public TerminalControl OpenSession(string title, params string[] args) {
            var term = new TerminalControl(dark) { Dock = DockStyle.Fill };
            string label = String.IsNullOrWhiteSpace(title) ? "Terminal" : title;
            if (label.StartsWith("LinuxCore X | ")) label = label.Substring("LinuxCore X | ".Length);
            var page = new TabPage(label) { Tag = args };
            page.Controls.Add(term);
            tabs.TabPages.Add(page);
            tabs.SelectedTab = page;
            term.TitleChanged += t => { if (!IsDisposed && !String.IsNullOrWhiteSpace(t) && t.IndexOf("linuxcore.exe", StringComparison.OrdinalIgnoreCase) < 0) page.Text = t.Length > 28 ? t.Substring(0, 28) : t; };
            term.Start(Platform.Core, Platform.PrepareProcessArgs(args));
            term.Focus();
            return term;
        }

        static string[] InteractiveShellArgs(string distro) {
            return new[] { "exec", distro, "sh", "-c", "if command -v bash >/dev/null 2>&1; then exec bash -l; else exec sh -l; fi" };
        }

        public TerminalControl OpenShell(string distro) {
            return OpenSession(distro, InteractiveShellArgs(distro));
        }

        public void EnsureDefaultShell(string distro) {
            if (tabs.TabPages.Count == 0 && !String.IsNullOrEmpty(distro)) {
                OpenShell(distro);
            }
        }

        void SplitActive() {
            string d = SafeDistro();
            if (tabs.SelectedTab == null) { OpenShell(d); return; }
            if (tabs.SelectedTab.Controls[0] is SplitContainer) {
                OpenShell(d);
                return;
            }
            var left = tabs.SelectedTab.Controls[0] as TerminalControl;
            var right = new TerminalControl(dark) { Dock = DockStyle.Fill };
            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical };
            tabs.SelectedTab.Controls.Clear();
            split.Panel1.Controls.Add(left);
            split.Panel2.Controls.Add(right);
            tabs.SelectedTab.Controls.Add(split);
            split.SplitterDistance = Math.Max(150, tabs.SelectedTab.ClientSize.Width / 2);
            right.Start(Platform.Core, InteractiveShellArgs(d));
            right.Focus();
        }

        void FindInTerminal() {
            var t = ActiveTerminal(); if (t == null) return;
            string needle = Dialogs.Input(this, "Find in terminal", "Text to find in visible buffer", "");
            if (String.IsNullOrEmpty(needle)) return;
            string visible = t.GetVisibleText();
            int count = 0, idx = 0;
            while ((idx = visible.IndexOf(needle, idx, StringComparison.OrdinalIgnoreCase)) >= 0) { count++; idx += needle.Length; }
            MessageBox.Show(this, count > 0 ? "Found " + count + " match(es) on screen." : "No match on visible screen.", "Find");
        }

        void CloseActiveTab() {
            if (tabs.SelectedTab == null) return;
            var page = tabs.SelectedTab;
            tabs.TabPages.Remove(page);
            page.Dispose();
        }

        void PopOutShell() {
            string d = SafeDistro();
            Platform.OpenExternalConsole(InteractiveShellArgs(d));
        }

        public void SetTheme(bool darkTheme) {
            dark = darkTheme;
            BackColor = bar.BackColor = dark ? Color.FromArgb(25, 30, 36) : Color.FromArgb(248, 249, 249);
            foreach (TabPage page in tabs.TabPages) {
                var split = page.Controls[0] as SplitContainer;
                if (split != null) {
                    var t1 = split.Panel1.Controls[0] as TerminalControl; if (t1 != null) t1.SetTheme(dark);
                    var t2 = split.Panel2.Controls.Count > 0 ? split.Panel2.Controls[0] as TerminalControl : null; if (t2 != null) t2.SetTheme(dark);
                } else {
                    var t = page.Controls[0] as TerminalControl; if (t != null) t.SetTheme(dark);
                }
            }
        }
    }
}

