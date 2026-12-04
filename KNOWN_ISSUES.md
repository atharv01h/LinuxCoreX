# Known issues

1. Physical speaker playback (`play-tone.sh`), spoken microphone loopback (`test-mic.sh`), interactive QEMU `graphics`/`multimedia` GTK+DirectSound windows, and `usbipd-win` physical USB attachment have not been interactively verified on hardware.
2. `wsl.exe` discovery overhead adds ~58 ms per `linuxcore exec` invocation because `require_guest` verifies `wsl --list --verbose` before launching.
3. WSL 2 `.wslconfig` resource profile changes require an explicit `linuxcore shutdown` (`wsl --shutdown`) before `vmmemWSL` picks up new memory/processor limits; LinuxCore X never shuts down active sessions automatically without user confirmation.
