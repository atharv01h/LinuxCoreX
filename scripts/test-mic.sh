set -eu
file=$(mktemp)
trap 'rm -f "$file"' EXIT
command -v parec >/dev/null
# Read an exact three seconds of mono signed 16-bit PCM at 16 kHz.
timeout 8 sh -c 'parec --raw --rate=16000 --format=s16le --channels=1 | head -c 96000 >"$1"' recorder "$file"
[ "$(wc -c <"$file")" -eq 96000 ] || { echo 'Incomplete microphone stream.' >&2; exit 1; }
paplay --raw --rate=16000 --format=s16le --channels=1 "$file"
printf 'Played three seconds of captured input. Confirm you heard the phrase you spoke.\n'
