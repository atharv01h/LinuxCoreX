using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CoreX {
    internal static class FormDialogs {
        public static string[] AskVmLaunch(IWin32Window parent) {
            using (var f = new Form {
                Text = "Start WHPX Virtual Machine", StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false,
                ClientSize = new Size(520, 320), Font = new Font("Segoe UI", 9.5f)
            }) {
                var disk = new TextBox { Left = 140, Top = 18, Width = 275 };
                var browse = new Button { Left = 422, Top = 16, Width = 80, Text = "Browse..." };
                browse.Click += (s, e) => { Directory.CreateDirectory(Platform.VmDir); using (var d = new OpenFileDialog { InitialDirectory = Platform.VmDir, Filter = "Linux QCOW2 guest|*.qcow2" }) if (d.ShowDialog(f) == DialogResult.OK) disk.Text = d.FileName; };
                var ram = new TextBox { Left = 140, Top = 56, Width = 120, Text = "512" };
                var cpu = new TextBox { Left = 382, Top = 56, Width = 120, Text = "2" };
                var net = new ComboBox { Left = 140, Top = 94, Width = 140, DropDownStyle = ComboBoxStyle.DropDownList };
                net.Items.AddRange(new object[] { "isolated", "nat" }); net.SelectedIndex = 0;
                var mode = new ComboBox { Left = 362, Top = 94, Width = 140, DropDownStyle = ComboBoxStyle.DropDownList };
                mode.Items.AddRange(new object[] { "temporary", "persistent" }); mode.SelectedIndex = 0;
                var display = new ComboBox { Left = 140, Top = 132, Width = 362, DropDownStyle = ComboBoxStyle.DropDownList };
                display.Items.AddRange(new object[] { "serial", "graphics", "multimedia" }); display.SelectedIndex = 0;
                var fwd = new TextBox { Left = 140, Top = 170, Width = 362, Text = "", Enabled = false };
                net.SelectedIndexChanged += (s, e) => { fwd.Enabled = Convert.ToString(net.SelectedItem) == "nat"; };
                var hint = new Label { Left = 18, Top = 205, Width = 484, Height = 45, Text = "Temporary mode discards disk writes (-snapshot). NAT port forwards (e.g. 2222:22) bind strictly to 127.0.0.1. Multimedia enables GTK display + DirectSound audio." };
                var ok = new Button { Left = 310, Top = 266, Width = 92, Text = "Start VM", DialogResult = DialogResult.OK };
                var cancel = new Button { Left = 410, Top = 266, Width = 92, Text = "Cancel", DialogResult = DialogResult.Cancel };
                ok.Click += (s, e) => { if (!File.Exists(disk.Text)) { MessageBox.Show(f, "Choose an existing .qcow2 file.", f.Text); f.DialogResult = DialogResult.None; } };

                f.Controls.AddRange(new Control[] {
                    new Label { Left = 18, Top = 21, Width = 115, Text = "QCOW2 image:" }, disk, browse,
                    new Label { Left = 18, Top = 59, Width = 115, Text = "RAM (MiB):" }, ram,
                    new Label { Left = 290, Top = 59, Width = 85, Text = "vCPUs:" }, cpu,
                    new Label { Left = 18, Top = 97, Width = 115, Text = "Networking:" }, net,
                    new Label { Left = 295, Top = 97, Width = 62, Text = "Writes:" }, mode,
                    new Label { Left = 18, Top = 135, Width = 115, Text = "Console:" }, display,
                    new Label { Left = 18, Top = 173, Width = 115, Text = "NAT hostfwd:" }, fwd,
                    hint, ok, cancel
                });
                f.AcceptButton = ok; f.CancelButton = cancel;
                if (f.ShowDialog(parent) != DialogResult.OK) return null;
                var args = new List<string> { "vm", disk.Text.Trim(), ram.Text.Trim(), cpu.Text.Trim(), Convert.ToString(net.SelectedItem), Convert.ToString(mode.SelectedItem), Convert.ToString(display.SelectedItem) };
                if (fwd.Enabled) foreach (var p in fwd.Text.Split(new[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries)) args.Add(p);
                return args.ToArray();
            }
        }

        public static string[] AskCustomProfile(IWin32Window parent) {
            using (var f = new Form {
                Text = "Custom WSL 2 Resource Profile", StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false,
                ClientSize = new Size(420, 225), Font = new Font("Segoe UI", 9.5f)
            }) {
                var ram = new TextBox { Left = 160, Top = 18, Width = 235, Text = "1024" };
                var cpu = new TextBox { Left = 160, Top = 54, Width = 235, Text = "4" };
                var swap = new TextBox { Left = 160, Top = 90, Width = 235, Text = "1024" };
                var net = new ComboBox { Left = 160, Top = 126, Width = 235, DropDownStyle = ComboBoxStyle.DropDownList };
                net.Items.AddRange(new object[] { "nat", "mirrored" }); net.SelectedIndex = 0;
                var ok = new Button { Left = 210, Top = 174, Width = 90, Text = "Save", DialogResult = DialogResult.OK };
                var cancel = new Button { Left = 308, Top = 174, Width = 90, Text = "Cancel", DialogResult = DialogResult.Cancel };
                f.Controls.AddRange(new Control[] {
                    new Label { Left = 18, Top = 21, Width = 135, Text = "Memory (MiB):" }, ram,
                    new Label { Left = 18, Top = 57, Width = 135, Text = "Processors:" }, cpu,
                    new Label { Left = 18, Top = 93, Width = 135, Text = "Swap (MiB):" }, swap,
                    new Label { Left = 18, Top = 129, Width = 135, Text = "Networking mode:" }, net,
                    ok, cancel
                });
                f.AcceptButton = ok; f.CancelButton = cancel;
                if (f.ShowDialog(parent) != DialogResult.OK) return null;
                return new[] { "profile", "apply", "custom", ram.Text.Trim(), cpu.Text.Trim(), swap.Text.Trim(), Convert.ToString(net.SelectedItem) };
            }
        }
    }
}

