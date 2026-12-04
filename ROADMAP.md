# Roadmap

- **Core Host Adapter & Execution Engine** — WSL 2 execution, distribution lifecycle (`install --location`, `move`, `backup`, `restore`, `clone`, `remove`, `sparse`, `compact`, `resize`), OpenSSH `ssh`/`sftp`, and WHPX QEMU virtual machines (`virtio-balloon`, `127.0.0.1` NAT forwarding, `qemu-img` disks/snapshots).
- **Native Desktop Workstation** — Embedded multi-tab/split-pane ConPTY terminal, quick command runner, 21 workspaces, dark/light themes, dual-pane Windows <-> Linux file manager, `ScriptPad` editor, live compatibility matrix, and configurable installation-folder storage.
- **Networking, Audio, Hardware & Support Lab** — Live `ip`/`ss`/`nft`/`tcpdump`/`openssl`, WSLg Wayland/X11/PulseAudio diagnostics, WMI host vs. guest hardware separation, `usbipd-win` passthrough controls, `.wslconfig` Eco/Balanced/Custom RAM profiles, and 10 isolated rootless Podman support incidents with SLA/RCA ticketing.
- **Upcoming Enhancements** — Automated WHPX GUI/multimedia verification, Eco vs. Balanced `.wslconfig` memory benchmarks across restarts, and optional distribution catalog presets.

See [DEVELOPMENT_STATUS.md](DEVELOPMENT_STATUS.md), [TEST_RESULTS.md](TEST_RESULTS.md), and [COMPATIBILITY_MATRIX.md](COMPATIBILITY_MATRIX.md) for current verification coverage.
