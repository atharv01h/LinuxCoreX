set -u
uname -srm
printf 'PID 1: '; cat /proc/1/comm
id
printf 'Wayland: %s\nX11: %s\nPulseAudio: %s\n' "${WAYLAND_DISPLAY:-unset}" "${DISPLAY:-unset}" "${PULSE_SERVER:-unset}"
for tool in systemctl podman docker apt-get dnf yum pacman apk zypper flatpak snap pactl aplay arecord wpctl glxinfo vulkaninfo nvidia-smi ssh tcpdump openssl tracepath traceroute crontab; do
    if command -v "$tool" >/dev/null; then command -v "$tool"; else printf '%s unavailable\n' "$tool"; fi
done
if [ -e /dev/dxg ]; then printf 'WSL GPU device: /dev/dxg present\n'; else printf 'WSL GPU device: /dev/dxg absent\n'; fi
cat /proc/filesystems
