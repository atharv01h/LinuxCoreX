# Building

## Prerequisites

- x64 Windows 11 (or Windows 10 22H2+ for portable builds)
- Rust MSVC toolchain (`rust-toolchain.toml`, edition 2024, zero external Cargo crates)
- Visual Studio C++ Build Tools with Windows SDK
- .NET Framework 4.x (`csc.exe` at `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`)
- Optional for installer generation: Inno Setup 6 (`ISCC.exe`)
- Optional for full-VM / extended tests: QEMU (`%ProgramFiles%\qemu`), Python 3, and a registered WSL 2 distribution (e.g. `Debian`) with `podman` and `docker.io/library/alpine:3.22`

## Build & Verification Commands

```powershell
# Dependency, license, and tracked-artifact audit
powershell -File scripts/audit.ps1

# Rust formatting and strict lint
cargo fmt --check
cargo clippy --locked --all-targets -- -D warnings

# Portable zip + Inno Setup installer + SHA256SUMS
powershell -File scripts/build.ps1 -Installer

# Rust unit tests + desktop smoke (CI-safe without WSL distro)
powershell -File scripts/test.ps1

# Full extended verification against a selected WSL 2 distribution
powershell -File scripts/test.ps1 -Distro Debian -Extended
powershell -File tests/cli_and_vm_tools.ps1 -Distro Debian
python tests/conpty.py --distro Debian
python tests/ssh_live.py --distro Debian
python tests/backup_live.py --distro Debian
powershell -File tests/installer.ps1
python tests/vm_boot.py <path-to-debian-13-nocloud-amd64.qcow2> --sha512 <expected-sha512>
```
