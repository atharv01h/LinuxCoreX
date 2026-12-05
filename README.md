<div align="center">

# LinuxCore X

### **Genuine Linux Kernels on Windows — Zero Electron Bloat, Built-In ConPTY Terminal & WHPX VMs**

Created by **[Atharv Hatwar](https://github.com/atharv01h)**

[![Windows CI](https://github.com/atharv01h/LinuxCoreX/actions/workflows/windows.yml/badge.svg)](https://github.com/atharv01h/LinuxCoreX/actions/workflows/windows.yml)
[![Latest Release](https://img.shields.io/github/v/release/atharv01h/LinuxCoreX?style=flat-square&color=2EA043&label=Release)](https://github.com/atharv01h/LinuxCoreX/releases/latest)
[![Platform](https://img.shields.io/badge/Windows-11%20x64-0078D6?style=flat-square&logo=windows)](https://github.com/atharv01h/LinuxCoreX/releases/latest)
[![Rust Core](https://img.shields.io/badge/Core-Rust%20(0%20deps)-DEA584?style=flat-square&logo=rust)](src/main.rs)
[![Native UI](https://img.shields.io/badge/UI-WinForms%20(~35%20MiB)-512BD4?style=flat-square)](BENCHMARKS.md)
[![Startup](https://img.shields.io/badge/Startup-77%20ms-2EA043?style=flat-square)](BENCHMARKS.md)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue?style=flat-square)](LICENSE)

[**Download Installer (`.exe`)**](https://github.com/atharv01h/LinuxCoreX/releases/latest) •
[**Portable ZIP**](https://github.com/atharv01h/LinuxCoreX/releases/latest) •
[**LinuxCore X vs. WSL**](#linuxcore-x-vs-standard-wsl) •
[**Installation & Setup Guide**](#installation--setup-guide) •
[**Screenshots**](#visual-tour) •
[**21 Workspaces**](#all-21-workspaces--shortcuts) •
[**Benchmarks**](#verified-benchmarks)

<br />

<img src="docs/screenshots/terminal.png" alt="LinuxCore X Workstation with embedded ConPTY multi-tab terminal" width="94%" />

*Native Windows workstation (`~35 MiB` RAM, `77 ms` cold start) driving real WSL 2 Linux distros, WSLg GUI apps, ConPTY terminals, and hardware-accelerated QEMU VMs.*

</div>

---

## Why LinuxCore X?

Most Linux desktop tools on Windows either bundle a heavy **300+ MB Chromium/Electron runtime**, simulate fake commands, or dump multi-gigabyte virtual disks silently onto your `C:` drive.

**LinuxCore X** pairs a **zero-dependency Rust host adapter** (`linuxcore.exe`) with a **native `.NET` WinForms UI** (`LinuxCoreX.exe`) so you get authentic Linux kernel execution with tiny host overhead:

| Capability | LinuxCore X | Typical Electron / Web UIs | Raw Terminal Alone |
| :--- | :--- | :--- | :--- |
| **App Footprint** | **`~35 MiB` RAM • `77 ms` startup • `0 s` idle CPU** | 250–600 MiB RAM | Minimal UI, manual CLI flags |
| **Linux Execution** | **Real Linux kernels** via WSL 2 + WHPX QEMU VMs | Single wrapper or emulated shell | Manual WSL / QEMU commands |
| **Built-In Terminal** | **Native Windows ConPTY** (`CreatePseudoConsole`) tabs & split panes | Bundled JS xterm + Node overhead | Separate window hopping |
| **Storage Control** | Defaults distros, VM disks, swap & backups to **your install folder** (off `C:`) | Hardcoded in `%LocalAppData%` | Manual `.vhdx` exports/imports |
| **Supply Chain** | **0 external Rust crates** (`Cargo.lock` = 1 package) | Hundreds of transitive npm/cargo crates | Host CLI binaries |

---

## LinuxCore X vs. Standard WSL

> **WSL 2 is a kernel runtime engine.** **LinuxCore X is the native Windows workstation that drives WSL 2, ConPTY, and QEMU (WHPX) together** — automating what WSL leaves manual and adding full VMs, a file manager, script IDE, diagnostics, and `C:`-drive storage control in a **`~35 MiB`** desktop app.

| Dimension | Standard WSL (`wsl.exe` CLI) | LinuxCore X (`LinuxCoreX.exe` + `linuxcore.exe`) |
| :--- | :--- | :--- |
| **Execution Engines** | WSL 2 managed kernel only *(no GRUB, custom kernels, `initramfs`, or QCOW2 snapshots)* | **Hybrid:** WSL 2 distros **+** Full **QEMU (WHPX)** Linux VMs **+** **OpenSSH / SFTP** — with zero silent engine switching |
| **Default Storage & `C:` Bloat** | Registers `ext4.vhdx` and swap files inside `%LocalAppData%` on `C:` by default | Routes distros (`--location`), QCOW2 disks, backups & `swapFile` into **`<install_dir>\data`** (`Settings -> Set storage folder`), plus 2-click **Move distro to storage** & **Compact VHDX** |
| **RAM & CPU Control** | Manually hand-edit `%UserProfile%\.wslconfig` INI syntax + run `wsl --shutdown` | One-click **Eco (512M)**, **Balanced (1G)** & **Custom** `.wslconfig` profiles (`autoMemoryReclaim=gradual`, custom swap path) + guided **Reclaim RAM** |
| **Terminal Workflow** | Separate `wsl.exe` windows or external terminal tabs | **Built-in ConPTY** (`CreatePseudoConsole`) multi-tab & split-pane VT/ANSI terminal, scrollback search, drag-and-drop paths, plus **Quick command** bar on every view |
| **Windows ↔ Linux Files** | Raw Explorer UNC path (`\\wsl.localhost\...`) or manual `wslpath` commands | **Dual-pane File Manager** (`Windows <-> Linux ext4`), visual `chmod` editor, symlink viewer, drag-and-drop, and jump-to-directory shell |
| **Script Authoring** | Edit in `vim`/`nano` inside terminal or configure external IDE remote extensions | Built-in **ScriptPad IDE**: line numbers, syntax highlighting, `Ctrl+Space` autocomplete, env vars, `chmod +x`, **`F5` Run**, and **`F9` Debug (`sh -x`)** |
| **System, Audio & Network Ops** | Memorize `systemctl`, `journalctl`, `ss`, `ip`, `nft`, `openssl`, `tcpdump`, `pactl`, plus separate Windows hardware queries | **Dedicated workspaces** separating physical Windows WMI hardware from guest devices (`lscpu`/`lspci`/`lsusb`/`/dev/dxg`), PulseAudio volume & mic loopback, TLS/`tcpdump` UI, `/etc` backups, and `usbipd-win` management |
| **Compatibility Visibility** | Trial-and-error to discover GPU, audio, Wayland, or kernel-module limits | **Live Compatibility Matrix** classifying host & guest capabilities across *Fully Supported*, *Partial*, *Requires Config*, *Full VM*, and *Hardware Passthrough* |
| **Hands-On Practice** | Build your own sandboxed test containers manually | Built-in **10-Incident Support Engineer Lab** running ephemeral offline rootless Podman containers (`--network=none --read-only --cap-drop=all`) with SLA timer, hints & RCA export |
| **Destructive Safety** | `wsl --unregister Distro` deletes everything immediately with one Enter key | Requires **typing the exact distribution name** to delete, verifies **SHA-512** checksums on Debian VM downloads, and binds VM NAT strictly to `127.0.0.1` |

**Quick rule of thumb:** Stick to raw `wsl.exe` if you only ever want one bare CLI prompt and already memorize every WSL/QEMU/Linux flag. Choose **LinuxCore X** when you want **full control over your disks, RAM, VMs, files, scripts, diagnostics, and terminal workflows** in one fast, self-contained Windows workstation.

---

## Installation & Setup Guide

### 1. System Requirements

| Requirement | Standard Use (WSL 2 + GUI + Terminal) | Optional Full VM Mode (Custom Kernels / GRUB) |
| :--- | :--- | :--- |
| **OS** | Windows 11 x64 (`22000+` for setup; Windows 10 `22H2+` x64 portable) | Same |
| **CPU** | x64 with hardware virtualization (`Intel VT-x` / `AMD-V`) enabled in BIOS | Same + Hypervisor (`WHPX`) enabled |
| **Runtime Dependencies** | None bundled needed — `.NET Framework 4.x` ships with Windows | [QEMU for Windows](https://www.qemu.org/download/#windows) (`%ProgramFiles%\qemu` or `.\qemu`) |
| **Optional Extras** | `podman` inside Linux guest (for 10-incident Practice Lab) | [`usbipd-win`](https://github.com/dorssel/usbipd-win) (only for USB passthrough) |

---

### 2. Install LinuxCore X

Choose either the **Windows Setup Wizard** (recommended) or the **Portable ZIP** (no installer needed).

#### Option A — Windows Setup Wizard (Recommended)

1. Open the [**Latest Release**](https://github.com/atharv01h/LinuxCoreX/releases/latest) page and download **`LinuxCoreX-Setup-x64.exe`** (and optionally `SHA256SUMS`).
2. *(Optional but recommended)* Verify the download integrity in PowerShell:
   ```powershell
   Get-FileHash .\LinuxCoreX-Setup-x64.exe -Algorithm SHA256
   Get-Content .\SHA256SUMS
   ```
3. Double-click **`LinuxCoreX-Setup-x64.exe`** (per-user installer — standard user install, no system-wide bloat):
   - **Step 1 — Windows host discovery:** Setup checks your OS, CPU, RAM, hypervisor state, GPU, audio, network, and existing WSL distros.
   - **Step 2 — Pick your install folder:** Choose any drive/folder (for example, `D:\Programs\LinuxCore X` to keep your `C:` drive clean).
   - **Step 3 — Smart defaults on a brand-new PC:** If no WSL environment is detected, Setup automatically pre-selects missing WSL prerequisites (or pre-selects **Install Debian** if WSL is already ready) so you don't have to guess what to check.
4. Click **Finish** with **Open LinuxCore X** checked (or run **`LinuxCoreX.exe`** in Portable Mode).

#### Option B — Portable Mode (Zero Install)

1. Download **`LinuxCoreX-portable-x64.zip`** from [**Releases**](https://github.com/atharv01h/LinuxCoreX/releases/latest).
2. Extract it to any folder (e.g., `D:\LinuxCoreX\`).
3. Double-click **`LinuxCoreX.exe`**. Runtime storage automatically initializes inside **`.\data\`** next to `LinuxCoreX.exe`.

---

### 3. Automatic First-Launch Setup (Zero Manual Steps)

When **`LinuxCoreX.exe`** opens on a brand-new PC with **0 WSL 2 distros**, it automatically runs the 5-step setup pipeline (`Distributions -> Auto-setup environment`):

1. **Verifies storage & BIOS virtualization:** Initializes `<install_dir>\data` (`wsl`, `vm`, `backups`, `sessions`) and checks `Intel VT-x` / `AMD-V`.
2. **Enables WSL 2 prerequisites (only if missing):** Launches `wsl --install --no-distribution` (triggers standard Windows UAC; if Windows needs 1 restart to activate virtualization, Setup pauses cleanly and **resumes automatically** on your next launch after reboot).
3. **Applies balanced `.wslconfig` memory limits:** Configures `1024 MB` cap + `swapFile` inside `<StorageRoot>\wsl` *(only if you don't already have a `.wslconfig`)*.
4. **Installs Debian (WSL 2) into `<StorageRoot>\wsl\Debian`:** Keeps your `C:` drive clean automatically.
5. **Bootstraps essential Linux tools & opens Terminal:** Installs missing utilities (`curl`, `iproute2`, `ping`, `openssl`, `pulseaudio-utils`, `alsa-utils`, `x11-apps`, `podman` + `alpine:3.22` Practice Lab image) and drops you straight into an interactive **Linux Terminal** tab.

*(If you already have WSL 2 + Ubuntu/Debian installed, **LinuxCore X** skips onboarding and opens your shell tab in **77 ms** — and you can still trigger **Auto-setup environment** anytime under **Distributions** to verify tools or relocate storage.)*

<details>
<summary><strong>Manual Storage Relocation, Resource Tuning & Optional Extras</strong></summary>

#### Keep Your `C:` Drive Clean (Move Existing Distros & Storage)
LinuxCore X defaults its `StorageRoot` to `<install_dir>\data` (`wsl`, `vm`, `backups`, `sessions`), keeping large virtual disks off `C:`:
1. Open **Settings** -> click **Storage locations** to see where `wsl`, `vm`, `backups`, and `sessions` currently live.
2. Click **Set storage folder** to point storage anywhere (e.g. `D:\LinuxData`), or **Use install folder** to reset to `<install_dir>\data`.
3. Already have Ubuntu or Debian eating space on `C:`? Click **Move distro to storage** (also available under **Distributions**) to safely terminate and relocate its `ext4.vhdx` off `C:`!

#### Cap Memory & Prevent RAM Bloat
WSL 2 can grow host `vmmemWSL` memory if unconfigured:
1. Open **Resources**.
2. Choose **Eco profile (512M)**, **Balanced (1G)**, or **Custom profile** — LinuxCore X writes your `.wslconfig` (`autoMemoryReclaim=gradual` + routes `swapFile` into your chosen storage folder).
3. Click **Reclaim RAM (shutdown)** whenever you want WSL to pick up new limits and return unused RAM to Windows.

</details>

#### Optional: Full Linux VMs (QEMU + WHPX)
Need custom kernels, `GRUB`, `initramfs`, kernel modules, `LVM`, or instant QCOW2 snapshots?
1. Install [QEMU for Windows](https://www.qemu.org/download/#windows) (to `C:\Program Files\qemu` or place binaries in `<app>\qemu\`).
2. Open **Virtual machine** -> click **Download Debian image** (automatically downloads Debian 13 `nocloud-amd64` QCOW2 and verifies its SHA-512 checksum).
3. Click **Start VM** to choose RAM, vCPUs, networking (`isolated` or `127.0.0.1` NAT forwarding), temporary `-snapshot` or persistent disk, and console mode (`serial` / `graphics` / `multimedia`).

#### Optional: 10-Incident Support Engineer Practice Lab
1. Auto-setup installs `podman` and `alpine:3.22` automatically on Debian/Ubuntu guests (or install `podman` manually under **Packages -> Install package -> `podman`** and click **Practice lab -> Download practice image**).
2. Click **Open lab console** (or launch individual drills like `permissions`, `symlink`, `log-triage`) — every drill runs offline in a hardened rootless container (`--network=none --read-only --cap-drop=all`).

<details>
<summary><strong>Troubleshooting First-Time Setup (Click to expand)</strong></summary>

| Symptom | Fix |
| :--- | :--- |
| **Setup enabled WSL prerequisites, now distros fail to register** | Restart Windows once so the Virtual Machine Platform & WSL kernel finishes activating, then launch **LinuxCore X -> Distributions -> Install**. |
| **`HypervisorPresent: False` or `VirtualizationFirmwareEnabled: False`** | Enable **Intel VT-x / SVM (AMD-V)** in your motherboard BIOS/UEFI and ensure Windows "Virtual Machine Platform" feature is enabled. |
| **`.wslconfig` RAM changes don't show up in `free -h`** | Open **Resources -> Reclaim RAM (shutdown)** (runs `wsl --shutdown` safely) and reopen your Linux tab. |
| **QEMU / Full VM says `qemu-system-x86_64.exe` not found** | Install QEMU into `%ProgramFiles%\qemu` (or copy QEMU into `<LinuxCoreX>\qemu\`). WSL 2 mode works fine without QEMU. |
| **Practice Lab says `podman` missing** | Open **Packages -> Install package** -> type `podman` -> then **Practice lab -> Download practice image**. |

</details>

---

## Visual Tour

### Dual-Pane File Manager (`Windows <-> Linux ext4`)
Browse Windows drives alongside your Linux guest root (`ext4`), copy/upload/download files, create folders, inspect symlink targets, edit `chmod` permissions visually, or jump straight to a shell at the current directory.
<p align="center">
  <img src="docs/screenshots/file-manager.png" alt="Dual-pane Windows and Linux File Manager" width="92%" />
</p>

### ScriptPad IDE (`Line Numbers, Autocomplete & Debug`)
Multi-tab Linux script editor built right into Windows: syntax highlighting, line-number gutter, `Ctrl+Space` keyword/shebang autocomplete, per-run environment variables, one-click `chmod +x`, **`F5` Run**, and **`F9` Debug (`sh -x`)**.
<p align="center">
  <img src="docs/screenshots/script-editor.png" alt="ScriptPad editor with line numbers and autocomplete" width="92%" />
</p>

### Live Network Diagnostics & Host/Guest Compatibility Advisor
Inspect real routing tables, sockets (`ss -tunap`), TLS certificates, `nftables`, and bounded `tcpdump` traces alongside a real-time compatibility matrix covering WSLg, PulseAudio, `/dev/dxg` GPU/CUDA, WHPX, and USB/IP.
<table>
  <tr>
    <td width="50%">
      <img src="docs/screenshots/network.png" alt="Linux Network Diagnostics Workspace" />
      <p align="center"><sub><strong>Network Workspace</strong> — Live addresses, routes, sockets, DNS, TLS &amp; <code>tcpdump</code></sub></p>
    </td>
    <td width="50%">
      <img src="docs/screenshots/compatibility.png" alt="Live Compatibility Assessment" />
      <p align="center"><sub><strong>Compatibility Matrix</strong> — Explicit Fully Supported / Partial / Full VM classification</sub></p>
    </td>
  </tr>
</table>

### Isolated 10-Incident Support Engineer Practice Lab
Hands-on Linux troubleshooting drills inside ephemeral rootless Podman containers (`--network=none --read-only --cap-drop=all`), complete with incident tickets, SLA timer, progressive hints, live verification, and RCA report export.
<p align="center">
  <img src="docs/screenshots/practice-lab.png" alt="Practice Lab Incident Console" width="92%" />
</p>

---

## All 21 Workspaces & Shortcuts

<details open>
<summary><strong>Explore All 21 Built-In Workspaces</strong></summary>

| Category | Workspaces | Highlights |
| :--- | :--- | :--- |
| **Shell & Lifecycle** | `Terminal`, `Distributions`, `Resources`, `Settings` | Multi-tab/split-pane ConPTY shell, distro catalog/backup/clone/move/VHDX compact, `.wslconfig` Eco/Balanced/Custom profiles, storage folder control |
| **Files & Code** | `Files`, `Script editor`, `Applications` | Dual-pane `ext4` + Windows browser, ScriptPad IDE (`F5`/`F9`), WSLg Wayland/X11 GUI launcher & desktop sessions |
| **Ops, Logs & Network** | `Processes`, `Services`, `Servers`, `Packages`, `System logs`, `Network` | `ps`/`top`, `systemd` unit control & `journalctl`, `sshd`/`nginx`/`apache2` config validation + `/etc` backup, `apt`/`dnf`/`pacman`/`apk`, `ip`/`ss`/`openssl`/`tcpdump`/`nft` |
| **Hardware, Audio & VMs** | `Hardware`, `Audio`, `Storage`, `Remote SSH`, `Virtual machine` | Separate WMI Windows vs Linux hardware inventory + `usbipd-win`, PulseAudio/ALSA/mic privacy tests, `.vhdx` mount/resize, OpenSSH/SFTP, QEMU WHPX VM + QCOW2 snapshots |
| **Containers & Labs** | `Containers`, `Practice lab`, `Compatibility` | Live Podman/Docker inspection, 10 rootless incident drills with SLA & RCA export, live host/guest capability matrix |

</details>

| Shortcut | Where | Action |
| :--- | :--- | :--- |
| `Ctrl+T` | Global | Open a new Linux shell tab in **Terminal** |
| `Ctrl+K` | Diagnostics | Focus and select **Find workspace** filter |
| `F5` | Diagnostics | Refresh detected WSL 2 distributions |
| `Enter` | Quick command bar | Execute one-liner Linux command in selected distro |
| `Ctrl+Space` / `F5` / `F9` | ScriptPad | Autocomplete / Run script / Debug with `sh -x` |
| `Ctrl+N` / `Ctrl+O` / `Ctrl+S` | ScriptPad | New / Open / Save script (`Ctrl+F` Find, `Ctrl+H` Replace) |

---

## Architecture

```mermaid
flowchart LR
    UI["LinuxCoreX.exe<br/>Native WinForms (~35 MiB)"] -->|Direct pipes / @session.args| Core["linuxcore.exe<br/>Zero-Dep Rust Core"]
    UI -->|CreatePseudoConsole ConPTY| Term["Built-In Multi-Tab Terminal"]
    Core -->|WSL 2 / WSLg| WSL["Genuine Linux Distros<br/>systemd • ext4 • Wayland/X11 • PulseAudio"]
    Core -->|QEMU + WHPX| VM["Standalone Full Linux VMs<br/>QCOW2 • VirtIO • 127.0.0.1 NAT"]
    Core -->|Windows OpenSSH| SSH["Remote SSH & SFTP"]
    WSL & VM -->|Default StorageRoot| Data["&lt;install_dir&gt;&#92;data<br/>wsl • vm • backups • swap.vhdx"]
```

- **Strict command & security boundaries**: Argument vectors instead of shell string interpolation, explicit confirmation with typed distro name to delete, SHA-512 verified cloud Debian image downloads, `127.0.0.1`-bound VM NAT forwarding, and zero plaintext password caching ([SECURITY.md](SECURITY.md)).
- **No silent engine switching**: WSL 2 workloads never silently boot a QEMU VM, and physical USB/disk operations always prompt explicitly ([COMPATIBILITY_MATRIX.md](COMPATIBILITY_MATRIX.md)).

---

## Verified Benchmarks

Measured locally on Windows 11 x64 (`10.0.26300`), AMD Ryzen 5 4600H, Debian 13.5 WSL 2 & Debian 13 `nocloud` QCOW2 ([BENCHMARKS.md](BENCHMARKS.md)):

| Metric | Measured Result |
| :--- | :--- |
| Workstation UI cold start to input idle (`LinuxCoreX.exe`) | **`77.25 ms`** |
| Workstation UI memory (`WorkingSet` / `Private`) | **`35.17 MiB` / `23.52 MiB`** |
| Workstation UI idle CPU (2 s sample) | **`0 s`** |
| Native WSL 2 `ext4` sequential write (`fsync`) | **`686.3 MiB/s`** |
| Native WSL 2 `ext4` sequential read | **`4168.5 MiB/s`** |
| Loopback TCP throughput (`127.0.0.1`) | **`1832.1 MiB/s`** |
| WHPX Debian 13 QCOW2 cold boot to `login:` | **`17.63 s`** |

---

## Build From Source

Requires Windows 10/11 x64, Rust MSVC (`rust-toolchain.toml`), `.NET Framework 4.x` (`csc.exe`), and Inno Setup 6 (`-Installer`). Full details in [BUILD_INSTRUCTIONS.md](BUILD_INSTRUCTIONS.md).

```powershell
# 1. Audit zero-external-crate lockfile, licenses & tracked artifacts
powershell -File scripts/audit.ps1

# 2. Format, clippy (warnings denied), and Rust unit tests
cargo fmt --check
cargo clippy --locked --all-targets -- -D warnings
cargo test --locked

# 3. Build portable zip, Inno Setup installer, and SHA256SUMS into dist/
powershell -File scripts/build.ps1 -Installer

# 4. Run headless CI smoke suite (or add -Distro Debian -Extended for full guest tests)
powershell -File scripts/test.ps1
```

---

## Project Docs & License

- **Architecture & Compatibility**: [ARCHITECTURE.md](ARCHITECTURE.md) • [COMPATIBILITY_MATRIX.md](COMPATIBILITY_MATRIX.md) • [KNOWN_ISSUES.md](KNOWN_ISSUES.md)
- **Changelog & Roadmap**: [CHANGELOG.md](CHANGELOG.md) • [ROADMAP.md](ROADMAP.md) • [CONTRIBUTING.md](CONTRIBUTING.md)
- **Author & Creator**: **Atharv Hatwar** ([`@atharv01h`](https://github.com/atharv01h))
- **License**: Released under the [MIT License](LICENSE) — see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for external tool notices.
