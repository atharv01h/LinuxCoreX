# Changelog

## v0.1.0

- Built Rust host adapter (`linuxcore.exe`) with zero external crates supporting WSL 2 execution, distribution lifecycle (`install --location`, `move`, `backup`, `restore`, `clone`, `remove`, `stop`, `shutdown`, `sparse`, `compact`, `resize`, `mount-vhd`), `.wslconfig` Eco/Balanced/Custom profiles with `swapFile`, OpenSSH `ssh`/`sftp`, WHPX QEMU booting (`virtio-balloon`, loopback NAT forwarding, `serial`/`graphics`/`multimedia`), and `qemu-img` QCOW2 disk/snapshot/compact commands.
- Built WinForms desktop workstation (`LinuxCoreX.exe`) with an embedded multi-tab/split-pane ConPTY VT/ANSI terminal (`TerminalControl` + `TerminalHost`), Quick command bar, unified VM/profile forms (`FormDialogs`), configurable installation-folder storage (`Settings -> Storage locations / Set storage folder / Move distro to storage`), dual-pane Windows <-> Linux `FileManager`, `ScriptPad` editor (line numbers, theme support, debounced syntax highlighting, autocomplete, env vars, `chmod +x`), live `Compatibility` dashboard, differentiated `Servers` tooling, 10-incident rootless Podman `PracticeLab` with SLA timer and RCA logging, and SHA-512 verified Debian QCOW2 downloader.
- Added Inno Setup per-user installer with host hardware/WSL discovery wizard and full unit, desktop smoke, ConPTY, OpenSSH/SFTP, backup/clone, installer lifecycle, and WHPX Debian 13 boot tests.
