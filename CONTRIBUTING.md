# Contributing

Thank you for contributing to LinuxCore X!

1. Build and test on Windows x64 following [BUILD_INSTRUCTIONS.md](BUILD_INSTRUCTIONS.md).
2. Keep platform-specific operations behind clean backend boundaries (`src/*.rs` for host execution, `desktop/Platform.cs` for Windows integration).
3. Keep external Rust dependencies at zero (`cargo metadata` should contain only `linuxcore`) unless carefully audited for security and MIT/Apache-2.0 compatibility.
4. Verify both success and failure paths against real WSL 2 / WHPX / Windows APIs and ensure `scripts/audit.ps1`, `cargo fmt --check`, `cargo clippy --locked --all-targets -- -D warnings`, and `scripts/test.ps1` pass.
5. Exclude local builds, disk images (`.vhdx`, `.qcow2`, `.iso`, `.tar`), credentials, and personal paths from commits.

Contributions are licensed under the [MIT License](LICENSE), retaining original creator credit for **Atharv Hatwar** and applicable third-party notices.
