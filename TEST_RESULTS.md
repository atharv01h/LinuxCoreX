# Test results

Verified on x64 Windows 11 (build 10.0.26300) with WSL 3.0.5.0, Microsoft Linux 6.18.58.1, WSLg 1.0.79, Debian 13.5 (WSL 2) and QEMU 11.1 (WHPX):

- `scripts/audit.ps1`: Passed (locked dependency graph contains only `linuxcore`, licenses and tracked-file checks passed).
- `cargo fmt --check` and `cargo clippy --locked --all-targets -- -D warnings`: Passed.
- `cargo test --locked`: 7 passed, 0 failed (`exact_name_and_version`, `reject_options_and_paths`, `unicode_output`, `isolated_snapshot`, `nat_loopback_forwarding_and_multimedia`, `rejects_bad_resources_forwards_and_tags`, `creates_and_preserves_wslconfig_sections`).
- `scripts/test.ps1` (CI mode without distro): Passed (`DesktopSmoke.cs` 21 workspaces, Settings, Compatibility dashboard, WMI host inventory, ScriptPad with gutter, 10-incident PracticeLab UI).
- `scripts/test.ps1 -Distro Debian -Extended`: Passed (`DesktopSmoke.cs` live Quick command execution, live embedded ConPTY `TerminalControl` shell command & `Ctrl+C` signal `SIGINT=130`, live `[Fully supported]` compatibility assessment, live dual-pane `FileManager` `/` listing + 9 `tests/live.py` extended suites: ext4/symlinks/permissions, argv/UTF-8/stderr/exit codes, Bash/Python/PTY signals, bidirectional Windows files, systemd/journalctl/ip/HTTP, WSLg Wayland/X11/`xclock`, WSLg PulseAudio sinks/sources/volume/`paplay`/`parec` 8000-byte capture, `capabilities.sh`, and all 10 isolated rootless Podman practice incidents).
- `tests/cli_and_vm_tools.ps1 -Distro Debian`: Passed (`.wslconfig` eco/custom, `@session.args`, `qemu-img` create/info/check/snapshot/compact).
- `tests/conpty.py --distro Debian`, `tests/ssh_live.py --distro Debian`, `tests/backup_live.py --distro Debian`: Passed.
- `tests/installer.ps1`: Passed (per-user silent Inno Setup install, SHA-256 match with updated `LinuxCoreX.exe`, `linuxcore version`, clean uninstall).
- `tests/vm_boot.py` (Debian 13 nocloud QCOW2, SHA-512 verified): Passed in WHPX isolated temporary mode with `-device virtio-balloon` (`Linux 6.12.118+deb13-amd64;systemd`, clean guest `poweroff`, unchanged source QCOW2 SHA-512).

## Unverified / hardware-dependent

- Audible speaker playback (`scripts/play-tone.sh`) and spoken microphone loopback (`scripts/test-mic.sh`): PulseAudio `RDPSink`/`RDPSource`, sink volume, `paplay`, and `parec` 8000-byte capture passed automatically; human listening and voice confirmation require manual testing via the **Audio** workspace.
- Physical USB/IP attachment (`usbipd-win` is not installed on the test host): install `usbipd-win`, open **Hardware -> USB/IP inventory**, then run **Attach USB to WSL** and verify inside Linux with `lsusb`.
- QEMU `graphics` and `multimedia` (`-display gtk`, `-audiodev dsound`, `intel-hda`): argument generation is unit-tested, while interactive GTK window and host speaker playback in full VM mode require manual launch from **Virtual machine**.
- Interactive Inno Setup GUI wizard pages (`packaging/setup-wizard.iss`): silent install/uninstall is automated; interactive page display requires running `LinuxCoreX-Setup-x64.exe` interactively.
