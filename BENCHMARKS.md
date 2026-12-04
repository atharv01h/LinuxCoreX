# Benchmarks

## WSL 2 + Desktop Workstation (`scripts/benchmark.ps1 -Distro Debian -Samples 7`)

Measured on x64 Windows 11 (10.0.26300), AMD Ryzen 5 4600H (12 logical processors), Debian 13.5 WSL 2 (with built-in ConPTY `TerminalHost` auto-starting):

- UI start to first input idle (`LinuxCoreX.exe`): `77.25 ms`
- UI working set: `35.17 MiB` (target: `< 100 MB`)
- UI private bytes: `23.52 MiB`
- UI idle CPU over 2 s: `0 s`
- Direct `wsl.exe -d Debian --cd ~ --exec true` (7 samples): `132.42`–`148.83 ms` (mean `139.23 ms`)
- `linuxcore.exe exec Debian true` (7 samples): `185.51`–`206.86 ms` (mean `196.00 ms`, adapter overhead `~57 ms` from `wsl --list --verbose` verification)
- Shared `vmmemWSL` working set: `621.91 MiB` (unconfigured host WSL `MemTotal: 3685144 kB`)

## Native Guest I/O & Loopback Throughput (Debian 13.5 WSL 2)

- Native ext4 sequential write (64 MiB with `fsync`): `686.3 MiB/s`
- Native ext4 sequential read (64 MiB): `4168.5 MiB/s`
- Loopback TCP throughput (256 MiB transfer over `127.0.0.1`): `1832.1 MiB/s`

## WHPX Full VM (`tests/vm_boot.py`, Debian 13 nocloud QCOW2, 512 MiB RAM, 2 vCPUs)

- Cold boot to serial `login:` prompt (including `systemd-firstboot`): `17.63 s`

## Pending benchmarks

- Eco (`512MB`) / Balanced (`1024MB`) `.wslconfig` impact across `wsl --shutdown` restarts.
- End-to-end audio buffer latency and graphical frame timing.
