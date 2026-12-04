# Compatibility matrix

| Capability | Backend | Evidence and dependency |
| --- | --- | --- |
| Kernel, x86-64 binaries and direct command execution | WSL 2 | Verified on Debian 13.5 with Microsoft Linux 6.18.58.1. |
| Users, file metadata, IPC, scripts, networking and services | WSL 2 | Verified in `tests/live.py` (ext4, hard/symbolic links, chmod, signals, systemd, journalctl, ip, HTTP). |
| VT applications, signals, shell history, tabs, split panes | Local and remote consoles | Windows Terminal (`wt.exe` tabs & split panes via `@session.args`) + ConPTY verified in `tests/conpty.py`. |
| Bidirectional Windows-Linux files and dual-pane manager | WSL 2 + Explorer | Verified in `tests/live.py` and `DesktopSmoke.cs` (`FileManager` listing `/` and `wslpath`). |
| Standalone guest, GRUB, initramfs, modules, LVM, QCOW2 snapshots | Full VM (QEMU + WHPX) | Verified `tests/vm_boot.py` (Debian 13 `6.12.118+deb13-amd64`, `systemd`, `-device virtio-balloon`) and `qemu-img` snapshot/compact tools. |
| X11 / Wayland / audio playback and microphone stream | WSLg | Verified `wayland-info`, `xdpyinfo`, `xclock`, `RDPSink`/`RDPSource`, `paplay`, and `parec` capture. Human listening/mic speech requires manual check. |
| GPU / CUDA compute | WSL 2 (`/dev/dxg`) | Detected `NVIDIA GeForce GTX 1650` via `/usr/lib/wsl/lib/nvidia-smi`; OpenGL defaults to Mesa `llvmpipe` unless D3D12 driver is configured. |
| Host and guest network interfaces | All | WSL NAT/mirrored configured via `.wslconfig` profiles; QEMU VM defaults to `isolated` and offers `nat` with `127.0.0.1`-only `hostfwd`. |
| Wireless monitor mode, hardware Wi-Fi management, USB | Device passthrough required | Virtual Ethernet has no physical radio controls. Requires `usbipd-win` + guest driver or native Linux (`usbipd-win` absent on test host). |
| Physical disks and firmware | Native hardware or explicit VHDX | Management UI exposes read-only inventory and `.vhd`/`.vhdx` attachment only; raw physical disk formatting remains disabled. |
| Remote SSH and SFTP | Existing Linux host | Verified in `tests/ssh_live.py` using Windows OpenSSH with pinned host keys. |
| Containers and incident practice | WSL 2 + Podman | Verified all 10 isolated incidents in `scripts/practice.sh` (`--network=none --read-only --cap-drop=all`) + `PracticeLab` ticketing UI. |
| Other distributions | Official WSL catalog or verified archive | Debian is verified. Package manager availability and systemd vary by image. |
