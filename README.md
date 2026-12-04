<div align="center">

# LinuxCore X

**A native, ultra-lightweight Windows 11 workstation for genuine Linux execution — zero Electron bloat, real kernels, real GUI apps, and full WHPX virtual machines.**

Created by **[Atharv Hatwar](https://github.com/atharv01h)**

[![Windows x64](https://img.shields.io/badge/Platform-Windows%2011%20x64-0078D6?style=flat-square&logo=windows)](https://github.com/atharv01h/LinuxCoreX/releases)
[![Rust Host Adapter](https://img.shields.io/badge/Core-Rust%202024%20(0%20deps)-DEA584?style=flat-square&logo=rust)](src/main.rs)
[![WinForms UI](https://img.shields.io/badge/UI-Native%20WinForms-512BD4?style=flat-square)](desktop/Workstation.cs)
[![Memory](https://img.shields.io/badge/UI%20RAM-~35%20MiB-2EA043?style=flat-square)](BENCHMARKS.md)
[![Startup](https://img.shields.io/badge/Startup-77%20ms-2EA043?style=flat-square)](BENCHMARKS.md)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue?style=flat-square)](LICENSE)

[Download Setup (`LinuxCoreX-Setup-x64.exe`)](https://github.com/atharv01h/LinuxCoreX/releases) · [Portable Zip](https://github.com/atharv01h/LinuxCoreX/releases) · [Compatibility Matrix](COMPATIBILITY_MATRIX.md) · [Benchmarks](BENCHMARKS.md)

</div>

---

## Why LinuxCore X?

Most desktop wrappers ship a 300+ MB Chromium/Electron runtime or simulate commands. **LinuxCore X** combines a **zero-dependency Rust host adapter (`linuxcore.exe`)** with a **native `.NET` WinForms workstation (`LinuxCoreX.exe`)** (`~35 MiB` working set, `77 ms` startup) to run **authentic Linux kernels** directly on Windows:

| Capability | LinuxCore X | Typical Web / Electron Wrappers |
| --- | --- | --- |
| **Desktop Footprint** | **`~35 MiB` RAM · `77 ms` startup · `0 s` idle CPU** | 250–600 MiB RAM |
| **Linux Execution** | **Real Linux kernels** (WSL 2 + WHPX QEMU VMs) | Simulated or single-distro shell |
| **Built-In Terminal** | **Native Windows `CreatePseudoConsole` (ConPTY)** multi-tab & split-pane VT/ANSI emulator | External popup or JS xterm overhead |
| **Supply Chain** | **Zero external Rust crates** (`Cargo.lock` = 1 package) | Hundreds of transitive npm/cargo deps |
| **Storage Control** | Keep distros, VM disks, swap & backups **inside your chosen folder** (off `C:`) | Scattered across `%LocalAppData%` |

---

## Screenshots

### Built-In ConPTY Terminal (Tabs, Split Panes, `vim` / `htop` / `Ctrl+C`, Dark & Light Themes)
![LinuxCore X Built-In ConPTY Terminal](docs/screenshots/terminal.png)

### Dual-Pane Windows <-> Linux File Manager (Drag-and-Drop, `chmod`, Native `ext4` Access)
![Dual-Pane File Manager](docs/screenshots/file-manager.png)

### ScriptPad (Line Numbers, Syntax Highlighting, `Ctrl+Space` Autocomplete, `F5` Run / `F9` Debug)
![ScriptPad Editor](docs/screenshots/script-editor.png)

### Network Diagnostics & Live Compatibility Matrix
<table>
  <tr>
    <td><img src="docs/screenshots/network.png" alt="Network Diagnostics" /></td>
    <td><img src="docs/screenshots/compatibility.png" alt="Live Compatibility Dashboard" /></td>
  </tr>
</table>

### Isolated Support Engineer Practice Lab (10 Rootless Container Incidents, SLA Timer & RCA)
![Practice Lab](docs/screenshots/practice-lab.png)

---

## Key Features

### 1. Hybrid Genuine Linux Execution
- **WSL 2 Lightweight Engine**: Runs real ELF64 binaries, `systemd`, `journalctl`, namespaces, cgroups, and distro package managers (`apt`, `dnf`, `pacman`, `apk`, `zypper`, `flatpak`, `snap`).
- **Full Kernel VM Engine (QEMU + WHPX)**: Hardware-accelerated virtual machines (`-accel whpx`) with VirtIO disk/net/ballooning, temporary `-snapshot` boots, `127.0.0.1`-only NAT port forwarding, `serial` / `gtk` / `dsound` (`intel-hda`) consoles, and `qemu-img` QCOW2 creation, checking, snapshots, and compaction.
- **Remote SSH & SFTP**: Unified launcher over Windows OpenSSH (`ssh` / `sftp`) with strict host-key verification and custom config file support.

### 2. Terminal-First Native Workstation (21 Workspaces)
- **Built-In ConPTY Terminal**: Launches directly into a live Linux shell (`bash -l` without blocking on pending WSL OOBE locks), supporting 16/256/TrueColor ANSI, alternate screen buffers (`vim`, `nano`, `htop`, `less`), `ResizePseudoConsole`, `Ctrl+C`/`Ctrl+D`/`Ctrl+Z`/`Tab`, scrollback search, drag-and-drop paths, split panes, and external **Pop out**.
- **Quick Command Bar**: Run one-liner Linux commands from any diagnostic workspace and inspect exact executed commands, `stdout`, `stderr`, and exit codes.
- **Resource Profiles & Reclamation**: One-click **Eco (512 MB)**, **Balanced (1024 MB)**, and **Custom** `.wslconfig` profiles (`autoMemoryReclaim=gradual`, `swapFile` placement, `nat`/`mirrored`), plus explicit `wsl --shutdown`, `sparse`, and VHDX compaction.

### 3. GUI Apps, Bidirectional Audio, Hardware & Networking
- **WSLg GUI & Optional Desktops**: Run Wayland and X11 Linux apps (`xclock`, `mousepad`, `geany`, `firefox-esr`, `gimp`, `vlc`) as native desktop windows, plus OpenGL/Vulkan and `/dev/dxg` / `nvidia-smi` GPU inspection.
- **PulseAudio, ALSA & Microphone**: Inspect `RDPSink`/`RDPSource`, adjust sink/mic volume and mute, run `paplay` tone and `parec` microphone loopback tests, inspect ALSA/PipeWire compatibility, and verify Windows microphone privacy permissions.
- **Hardware & USB/IP Separation**: Separate views for physical Windows WMI hardware (CPU, GPU, displays, batteries, thermals, Wi-Fi/Ethernet) vs. guest devices (`lscpu`, `lspci`, `lsusb`, `/dev/dxg`) plus explicitly approved `usbipd-win` attachment.
- **Network & Server Tools**: Live `ip`, `ss`, `ping`, `traceroute`/`tracepath`, `curl`, `openssl` TLS inspection, bounded `tcpdump`, `nftables`, `ip netns`, `sshd`/`nginx`/`apache2` config validation, `crontab`, and `/etc` config backups.

### 4. Storage Control & Security by Design
- **Installation-Folder Storage**: Defaults runtime data, WSL distributions (`wsl --install --location` & `wsl --manage --move`), `swap.vhdx`, QCOW2 images, backups, and lab logs to `<install_dir>\data` (changeable anytime in **Settings -> Set storage folder**) so your `C:` drive stays clean.
- **Security Boundaries**: Zero plaintext password storage, confirmation guards on destructive actions (typed distribution name required to unregister), SHA-512 checksum verification on Debian cloud image downloads, and rootless `--network=none --read-only --cap-drop=all` container isolation for Practice Lab drills.

---

## Verified Benchmarks

Measured on Windows 11 x64 (`10.0.26300`), AMD Ryzen 5 4600H, Debian 13.5 WSL 2 & Debian 13 nocloud QCOW2 (see [BENCHMARKS.md](BENCHMARKS.md)):

| Metric | Measured Result |
| --- | --- |
| Workstation UI startup to input idle | **`77.25 ms`** |
| Workstation UI memory (`WorkingSet` / `Private`) | **`35.17 MiB` / `23.52 MiB`** |
| Workstation UI idle CPU (over 2 s) | **`0 s`** |
| Native WSL 2 `ext4` sequential write (`fsync`) | **`686.3 MiB/s`** |
| Native WSL 2 `ext4` sequential read | **`4168.5 MiB/s`** |
| Loopback TCP throughput (`127.0.0.1`) | **`1832.1 MiB/s`** |
| WHPX Debian 13 QCOW2 cold boot to `login:` | **`17.63 s`** |

---

## Quick Start

### Install via Windows Setup (Recommended)
1. Download **`LinuxCoreX-Setup-x64.exe`** from the [Releases](https://github.com/atharv01h/LinuxCoreX/releases) page (verify checksum against `SHA256SUMS`).
2. Run the per-user installer — choose your preferred install folder (e.g., on `D:\`). The setup wizard automatically inspects your CPU, virtualization, graphics, audio, and WSL state.
3. Launch **LinuxCore X** from the Start Menu and start typing in the **Terminal** tab (`Ctrl+T` opens additional tabs).

### Portable Mode
1. Download **`LinuxCoreX-portable-x64.zip`**, extract anywhere, and run `LinuxCoreX.exe`.
2. Open **Settings -> Storage locations** (or **Set storage folder**) to keep WSL distros, VM images, and backups inside that folder.

---

## Build From Source

Requires Windows 10/11 x64, Rust MSVC (`rust-toolchain.toml`), .NET Framework 4.x (`csc.exe`), and Inno Setup 6 (for `-Installer`). Full details in [BUILD_INSTRUCTIONS.md](BUILD_INSTRUCTIONS.md).

```powershell
# Audit dependency lockfile and tracked files
powershell -File scripts/audit.ps1

# Format, lint, and run Rust unit tests
cargo fmt --check
cargo clippy --locked --all-targets -- -D warnings
cargo test --locked

# Build portable binaries, zip, Inno Setup installer, and SHA256SUMS
powershell -File scripts/build.ps1 -Installer

# Run desktop smoke tests (or pass -Distro Debian -Extended for full guest integration)
powershell -File scripts/test.ps1
```

---

## License & Author

- **Author & Creator**: **Atharv Hatwar** ([`atharv01h`](https://github.com/atharv01h))
- **License**: [MIT License](LICENSE) — see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for external tool and runtime boundaries.
