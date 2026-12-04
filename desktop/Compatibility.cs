using System;
using System.IO;
using System.Management;
using System.Text;
using System.Threading.Tasks;

namespace CoreX {
    internal static class Compatibility {
        static string WmiBool(string query, string field) {
            try {
                using (var s = new ManagementObjectSearcher(query))
                using (var rows = s.Get())
                    foreach (ManagementObject row in rows) using (row)
                        return Convert.ToString(row[field]);
            } catch {}
            return "Unknown";
        }

        public static async Task<string> ProbeReport(string distro) {
            var sb = new StringBuilder();
            bool hasQemu = File.Exists(Platform.QemuTool("qemu-system-x86_64.exe"));
            bool hasUsbip = File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"usbipd-win\usbipd.exe"));
            string hv = WmiBool("SELECT HypervisorPresent FROM Win32_ComputerSystem", "HypervisorPresent");
            string vtx = WmiBool("SELECT VirtualizationFirmwareEnabled FROM Win32_Processor", "VirtualizationFirmwareEnabled");
            string mic = Platform.MicrophonePrivacyStatus();

            sb.AppendLine("LinuxCore X Compatibility Assessment");
            sb.AppendLine("Host hypervisor present: " + hv + " | Firmware virtualization: " + vtx);
            sb.AppendLine("QEMU (WHPX): " + (hasQemu ? "Installed" : "Not installed") + " | usbipd-win: " + (hasUsbip ? "Installed" : "Not installed"));
            sb.AppendLine("Windows microphone privacy consent: " + mic);
            sb.AppendLine();

            if (String.IsNullOrEmpty(distro)) {
                sb.AppendLine("[Requires additional configuration] No WSL 2 distribution is selected.");
                sb.AppendLine("  Action: Open Distributions to install Debian or Ubuntu, or open Virtual machine for standalone QCOW2.");
                return sb.ToString();
            }

            const string probe = "printf 'KERNEL=%s\\nPID1=%s\\nWAYLAND=%s\\nX11=%s\\nPULSE=%s\\nDXG=%s\\nNVIDIA=%s\\nPODMAN=%s\\nDOCKER=%s\\nALSA=%s\\nTCPDUMP=%s\\n' " +
                "\"$(uname -r)\" \"$(cat /proc/1/comm 2>/dev/null || echo unknown)\" " +
                "\"${WAYLAND_DISPLAY:-no}\" \"${DISPLAY:-no}\" \"${PULSE_SERVER:-no}\" " +
                "\"$(test -e /dev/dxg && echo yes || echo no)\" " +
                "\"$(command -v nvidia-smi >/dev/null && echo yes || echo no)\" " +
                "\"$(command -v podman >/dev/null && echo yes || echo no)\" " +
                "\"$(command -v docker >/dev/null && echo yes || echo no)\" " +
                "\"$(command -v aplay >/dev/null && echo yes || echo no)\" " +
                "\"$(command -v tcpdump >/dev/null && echo yes || echo no)\"";
            var rep = await Platform.Capture("exec", distro, "sh", "-c", probe);
            if (rep.Code != 0) {
                sb.AppendLine("[Error probing " + distro + "] " + rep.Error + rep.Output);
                return sb.ToString();
            }
            string raw = rep.Output;
            Func<string, string> val = k => {
                foreach (var l in raw.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                    if (l.StartsWith(k + "=")) return l.Substring(k.Length + 1);
                return "no";
            };

            sb.AppendLine("Active WSL 2 Guest: " + distro + " (Kernel " + val("KERNEL") + ", PID 1: " + val("PID1") + ")");
            sb.AppendLine();
            sb.AppendLine("[Fully supported]");
            sb.AppendLine("  - Genuine Linux ELF64 binaries, POSIX syscalls, namespaces, cgroups, ext4 metadata, Bash/Python/PTY");
            sb.AppendLine(val("PID1") == "systemd" ? "  - Systemd service supervision and journald logging" : "  - OpenSSH / SFTP client workflows");
            if (val("WAYLAND") != "no" || val("X11") != "no") sb.AppendLine("  - WSLg GUI windows (Wayland=" + val("WAYLAND") + ", X11=" + val("X11") + ")");
            if (val("PULSE") != "no") sb.AppendLine("  - WSLg PulseAudio playback and capture (" + val("PULSE") + ")");
            if (val("PODMAN") == "yes" || val("DOCKER") == "yes") sb.AppendLine("  - Linux containers (" + (val("PODMAN") == "yes" ? "Podman " : "") + (val("DOCKER") == "yes" ? "Docker" : "") + ")");
            if (hasQemu && hv == "True") sb.AppendLine("  - WHPX Full Linux VM (Virtual machine workspace)");

            sb.AppendLine();
            sb.AppendLine("[Partially supported]");
            sb.AppendLine("  - OpenGL / Vulkan graphics (Mesa llvmpipe software default unless D3D12 gallium driver configured; DXG=" + val("DXG") + ", nvidia-smi=" + val("NVIDIA") + ")");
            sb.AppendLine("  - ALSA / PipeWire apps (require PulseAudio bridge or alsa-utils; aplay=" + val("ALSA") + ")");

            sb.AppendLine();
            sb.AppendLine("[Requires additional configuration]");
            if (val("PODMAN") != "yes" && val("DOCKER") != "yes") sb.AppendLine("  - Containers & Practice Lab: install podman in " + distro);
            if (val("TCPDUMP") != "yes") sb.AppendLine("  - Packet capture: install tcpdump in " + distro);
            if (!hasUsbip) sb.AppendLine("  - Host USB attachment: install usbipd-win on Windows");
            if (!hasQemu) sb.AppendLine("  - Full Linux VM: install QEMU with WHPX support on Windows");
            if (mic != "Allow") sb.AppendLine("  - Microphone recording: grant Windows microphone privacy permission");

            sb.AppendLine();
            sb.AppendLine("[Requires full VM] (Transition manually via Virtual machine workspace; never switched silently)");
            sb.AppendLine("  - Custom Linux kernels, GRUB bootloader, initramfs, arbitrary kernel modules, GPT/MBR disk partitioning, LVM boot recovery");

            sb.AppendLine();
            sb.AppendLine("[Requires hardware passthrough]");
            sb.AppendLine("  - Physical Wi-Fi monitor mode / RF management, raw USB devices (via explicit usbipd attach)");

            sb.AppendLine();
            sb.AppendLine("[Requires native Linux]");
            sb.AppendLine("  - Bare-metal BIOS/ACPI firmware ownership and full PCIe IOMMU GPU passthrough");

            sb.AppendLine();
            sb.AppendLine("[Not supported]");
            sb.AppendLine("  - Running WSL 2 and WHPX VM over the same mutable disk image simultaneously");
            return sb.ToString();
        }
    }
}

