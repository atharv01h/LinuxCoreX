using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace CoreX {
    internal sealed class PracticeLab : Form {
        sealed class Incident {
            public string Id, Priority, Summary, Hint, Walkthrough;
            public int SlaMinutes;
        }

        static readonly Incident[] Incidents = {
            new Incident{Id="permissions",Priority="P2",SlaMinutes=5,Summary="Service user cannot read health.txt (mode 000). Restore 0600 access.",Hint="Inspect with `ls -la health.txt` and `stat -c %a health.txt`. Repair with `chmod`.",Walkthrough="chmod 600 health.txt && cat health.txt"},
            new Incident{Id="symlink",Priority="P1",SlaMinutes=5,Summary="current/version fails after deployment because `current` points to releases/v0.",Hint="Inspect with `ls -l current` and `readlink -f current`. Update the symlink atomically.",Walkthrough="ln -sfn releases/v1 current && cat current/version"},
            new Incident{Id="script",Priority="P2",SlaMinutes=5,Summary="Health probe check.sh outputs `health: down` and exits 3 instead of `health: up` / exit 0.",Hint="Read check.sh with `cat check.sh` and test `./check.sh; echo $?`.",Walkthrough="printf '#!/bin/sh\\nprintf \"health: up\\\\n\"\\n' > check.sh && ./check.sh"},
            new Incident{Id="env-config",Priority="P1",SlaMinutes=5,Summary="Service refuses startup because app.env sets APP_PORT=invalid.",Hint="Check app.env with `cat app.env` and fix APP_PORT=8080 using sed or printf.",Walkthrough="sed -i 's/APP_PORT=invalid/APP_PORT=8080/' app.env"},
            new Incident{Id="log-triage",Priority="P2",SlaMinutes=8,Summary="Identify the ERROR code inside var/log/app.log and record it in rca.txt.",Hint="Filter logs with `grep ERROR var/log/app.log`.",Walkthrough="grep ERROR var/log/app.log | awk '{print $3}' > rca.txt"},
            new Incident{Id="cron-syntax",Priority="P3",SlaMinutes=6,Summary="cron.job is missing the 5th schedule field and fails crontab validation.",Hint="Standard cron format is `min hour dom month dow command`. Check `cat cron.job`.",Walkthrough="printf '*/5 * * * * /usr/local/bin/rotate.sh\\n' > cron.job"},
            new Incident{Id="path-override",Priority="P2",SlaMinutes=5,Summary="bin/worker fails with Permission denied.",Hint="Check permissions with `ls -l bin/worker` and grant execute permission.",Walkthrough="chmod 755 bin/worker && ./bin/worker"},
            new Incident{Id="disk-cleanup",Priority="P1",SlaMinutes=6,Summary="Temporary cache budget exceeded due to stale file in var/cache/.",Hint="Inspect sizes with `du -sh var/cache/*` and remove only stale.tmp.",Walkthrough="rm -f var/cache/stale.tmp"},
            new Incident{Id="hosts-config",Priority="P2",SlaMinutes=6,Summary="proxy.conf routes traffic to port 9999 instead of UPSTREAM_PORT in service.conf.",Hint="Compare `cat service.conf` and `cat proxy.conf`, then align the port.",Walkthrough="sed -i 's/9999/8080/' proxy.conf"},
            new Incident{Id="pid-lock",Priority="P1",SlaMinutes=8,Summary="start.sh aborts due to stale service.pid lock.",Hint="Check running processes with `ps -ef` to confirm PID 999999 is dead, remove service.pid, run `./start.sh`.",Walkthrough="ps -ef && rm -f service.pid && ./start.sh"}
        };

        readonly string distro, practiceScript;
        readonly bool dark;
        readonly ListBox list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
        readonly ComboBox modeBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
        readonly ComboBox stateBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 130 };
        readonly Label slaLabel = new Label { AutoSize = true, Font = new Font("Segoe UI Semibold", 10) };
        readonly TextBox details = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical };
        readonly TextBox rca = new TextBox { Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical };
        readonly TextBox history = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical };
        readonly Timer slaTimer = new Timer { Interval = 1000 };
        DateTime? startedUtc;
        int slaSeconds;

        string LogPath { get { return Path.Combine(Platform.DataDir, "tickets.log"); } }

        public PracticeLab(string distro, string practiceScript, bool dark) {
            this.distro = distro; this.practiceScript = practiceScript; this.dark = dark;
            Text = "Support Engineer Practice Lab | " + distro;
            Size = new Size(980, 650); MinimumSize = new Size(780, 520); StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9.5f);

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(12) };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 26)); left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.Controls.Add(new Label { Text = "Isolated incidents (10)", AutoSize = true, Font = new Font(Font, FontStyle.Bold) }, 0, 0);
            left.Controls.Add(list, 0, 1);

            var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7, Padding = new Padding(10, 0, 0, 0) };
            foreach (int h in new[] { 38, 175, 24, 95, 38, 24 }) right.RowStyles.Add(new RowStyle(SizeType.Absolute, h));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var topBar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
            modeBox.Items.AddRange(new object[] { "Guided learning", "Timed interview" }); modeBox.SelectedIndex = 0;
            stateBox.Items.AddRange(new object[] { "Open", "Escalated", "Resolved" }); stateBox.SelectedIndex = 0;
            var launchBtn = MakeBtn("Launch isolated container", LaunchIncident);
            var startTimerBtn = MakeBtn("Start SLA timer", StartSla);
            topBar.Controls.AddRange(new Control[] { modeBox, launchBtn, startTimerBtn, slaLabel });

            var rcaBar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
            var saveBtn = MakeBtn("Save ticket && RCA", SaveTicket);
            rcaBar.Controls.Add(new Label { Text = "Status:", AutoSize = true, Margin = new Padding(0, 7, 4, 0) });
            rcaBar.Controls.Add(stateBox);
            rcaBar.Controls.Add(saveBtn);

            right.Controls.Add(topBar, 0, 0);
            right.Controls.Add(details, 0, 1);
            right.Controls.Add(new Label { Text = "Root cause analysis && incident notes", AutoSize = true, Font = new Font(Font, FontStyle.Bold) }, 0, 2);
            right.Controls.Add(rca, 0, 3);
            right.Controls.Add(rcaBar, 0, 4);
            right.Controls.Add(new Label { Text = "Recorded ticket log", AutoSize = true, Font = new Font(Font, FontStyle.Bold) }, 0, 5);
            right.Controls.Add(history, 0, 6);

            root.Controls.Add(left, 0, 0); root.Controls.Add(right, 1, 0);
            Controls.Add(root);

            foreach (var inc in Incidents) list.Items.Add(inc.Priority + "  " + inc.Id);
            list.SelectedIndexChanged += (s, e) => ShowSelected();
            modeBox.SelectedIndexChanged += (s, e) => ShowSelected();
            slaTimer.Tick += (s, e) => UpdateSla();
            FormClosing += (s, e) => slaTimer.Dispose();

            ApplyColors();
            list.SelectedIndex = 0;
            LoadLog();
        }

        Button MakeBtn(string label, Action fn) {
            var b = new Button { Text = label, AutoSize = true, Height = 30, Margin = new Padding(6, 2, 6, 2), UseVisualStyleBackColor = true, ForeColor = Color.FromArgb(20, 35, 40) };
            b.Click += (s, e) => fn();
            return b;
        }

        void ApplyColors() {
            Color bg = dark ? Color.FromArgb(25, 30, 36) : Color.FromArgb(248, 249, 249);
            Color fg = dark ? Color.WhiteSmoke : Color.FromArgb(24, 34, 40);
            Color boxBg = dark ? Color.FromArgb(14, 19, 24) : Color.White;
            BackColor = bg; ForeColor = fg;
            foreach (Control c in new Control[] { list, details, rca, history }) { c.BackColor = boxBg; c.ForeColor = fg; }
        }

        Incident CurrentIncident() { return Incidents[Math.Max(0, list.SelectedIndex)]; }

        void ShowSelected() {
            var inc = CurrentIncident();
            bool guided = modeBox.SelectedIndex == 0;
            var lines = new List<string> {
                "Ticket: " + inc.Id + "   |   Priority: " + inc.Priority + "   |   SLA target: " + inc.SlaMinutes + " min",
                "Environment: Disposable rootless Alpine Podman container (--network=none, --read-only, uid 65534)",
                "",
                "Problem: " + inc.Summary
            };
            if (guided) {
                lines.Add("");
                lines.Add("Diagnostic hint: " + inc.Hint);
                lines.Add("Walkthrough: " + inc.Walkthrough);
            } else {
                lines.Add("");
                lines.Add("Interview mode active: hints and solution walkthrough hidden.");
            }
            details.Text = String.Join("\r\n", lines);
            slaLabel.Text = "SLA: " + inc.SlaMinutes + "m (not started)";
        }

        void StartSla() {
            var inc = CurrentIncident();
            startedUtc = DateTime.UtcNow;
            slaSeconds = inc.SlaMinutes * 60;
            slaTimer.Start();
            UpdateSla();
        }

        void UpdateSla() {
            if (!startedUtc.HasValue) return;
            int elapsed = (int)(DateTime.UtcNow - startedUtc.Value).TotalSeconds;
            int rem = slaSeconds - elapsed;
            slaLabel.Text = rem >= 0
                ? String.Format("SLA remaining: {0:D2}:{1:D2}", rem / 60, rem % 60)
                : String.Format("SLA BREACHED by {0:D2}:{1:D2}", (-rem) / 60, (-rem) % 60);
        }

        void LaunchIncident() {
            if (!startedUtc.HasValue) StartSla();
            var inc = CurrentIncident();
            Platform.ConsoleSession("LinuxCore X Lab | " + inc.Id,
                "exec", distro, "podman", "run", "--rm", "-it", "--pull=never", "--network=none", "--read-only",
                "--cap-drop=all", "--security-opt=no-new-privileges", "--pids-limit=64", "--memory=96m",
                "--user=65534:65534", "--tmpfs=/tmp:rw,nosuid,nodev,size=8m,mode=1777",
                "docker.io/library/alpine:3.22", "sh", "-c", practiceScript, "practice", inc.Id);
        }

        void SaveTicket() {
            var inc = CurrentIncident();
            Directory.CreateDirectory(Platform.DataDir);
            string elapsed = startedUtc.HasValue ? ((int)(DateTime.UtcNow - startedUtc.Value).TotalSeconds) + "s" : "n/a";
            string note = rca.Text.Replace("\r", " ").Replace("\n", " ").Trim();
            string entry = String.Format("{0:yyyy-MM-dd HH:mm:ss}Z | {1} | {2} | {3} | {4} | elapsed={5} | RCA: {6}",
                DateTime.UtcNow, distro, inc.Id, inc.Priority, stateBox.SelectedItem, elapsed, note);
            File.AppendAllText(LogPath, entry + Environment.NewLine);
            slaTimer.Stop();
            startedUtc = null;
            LoadLog();
        }

        void LoadLog() {
            if (!File.Exists(LogPath)) { history.Text = "No recorded tickets yet."; return; }
            var lines = File.ReadAllLines(LogPath);
            history.Text = String.Join("\r\n", lines.Reverse().Take(40));
        }
    }
}

