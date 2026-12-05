#!/bin/sh
set -eu

missing=""
check_bin() {
    command -v "$1" >/dev/null 2>&1 || missing="$missing $2"
}

check_bin curl curl
check_bin ip iproute2
check_bin ping iputils-ping
check_bin openssl openssl
check_bin pactl pulseaudio-utils
check_bin aplay alsa-utils
check_bin xclock x11-apps
check_bin podman podman

if [ -n "$missing" ]; then
    if command -v apt-get >/dev/null 2>&1; then
        if [ "$(id -u)" = 0 ]; then
            export DEBIAN_FRONTEND=noninteractive
            apt-get update -qq
            # shellcheck disable=SC2086
            apt-get install -y -qq ca-certificates $missing
        elif command -v sudo >/dev/null 2>&1 && sudo -n true 2>/dev/null; then
            sudo -n env DEBIAN_FRONTEND=noninteractive apt-get update -qq
            # shellcheck disable=SC2086
            sudo -n env DEBIAN_FRONTEND=noninteractive apt-get install -y -qq ca-certificates $missing
        else
            echo "Run in Terminal with sudo to finish optional tools: apt-get update && apt-get install -y$missing"
        fi
    else
        echo "Skipping apt bootstrap (non-Debian guest). Optional packages:$missing"
    fi
fi

if command -v podman >/dev/null 2>&1; then
    podman image exists docker.io/library/alpine:3.22 2>/dev/null || podman pull -q docker.io/library/alpine:3.22 || true
fi

echo "Linux guest tools ready."

