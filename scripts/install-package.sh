set -eu
package=$1
if command -v apt-get >/dev/null; then set -- apt-get install -- "$package"
elif command -v dnf >/dev/null; then set -- dnf install -- "$package"
elif command -v yum >/dev/null; then set -- yum install -- "$package"
elif command -v pacman >/dev/null; then set -- pacman -S -- "$package"
elif command -v apk >/dev/null; then set -- apk add -- "$package"
elif command -v zypper >/dev/null; then set -- zypper install -- "$package"
else echo 'No supported package manager found.' >&2; exit 1
fi
if [ "$(id -u)" = 0 ]; then exec "$@"; fi
exec sudo "$@"
