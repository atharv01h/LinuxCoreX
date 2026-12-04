"""Exercise the packaged host adapter on an explicitly selected WSL 2 distribution."""
import argparse

from pathlib import Path
import subprocess
import tempfile

import unittest

ROOT = Path(__file__).resolve().parents[1]
CORE = ROOT / "dist/portable/linuxcore.exe"
DISTRO = None
EXTENDED = False

def core(*args, stdin=None, timeout=60):
    result = subprocess.run([CORE, *args], input=None if stdin is None else stdin.encode("utf-8"),
                            capture_output=True, timeout=timeout)
    result.stdout = result.stdout.decode("utf-8", "replace").replace("\r\n", "\n")
    result.stderr = result.stderr.decode("utf-8", "replace").replace("\r\n", "\n")
    return result

class GuestTests(unittest.TestCase):
    def guest(self, *args, stdin=None, timeout=60):
        p = core("exec", DISTRO, *args, stdin=stdin, timeout=timeout)
        self.assertEqual(p.returncode, 0, p.stdout + p.stderr)
        return p.stdout

    def test_kernel_and_native_filesystem(self):
        self.assertEqual(self.guest("uname", "-s").strip(), "Linux")
        self.assertIn(self.guest("stat", "-f", "-c", "%T", "/").strip(), ("ext2/ext3", "ext4"))
        self.guest("sh", "-ec", 'd=$(mktemp -d); trap \'rm -r "$d"\' EXIT; cd "$d"; touch a; chmod 640 a; ln a b; ln -s a c; test a -ef b; test -L c; test "$(stat -c %a a)" = 640')

    def test_argv_errors_and_exit(self):
        words = ["a b", 'he said "hi"', "dollar$HOME", "a;b", "x\\y", "你好", ""]
        self.assertEqual(self.guest("printf", "<%s>", *words), "".join("<"+w+">" for w in words))
        p = core("exec", DISTRO, "sh", "-c", 'echo failure >&2; exit 37')
        self.assertEqual(p.returncode, 37); self.assertIn("failure", p.stderr)
        self.assertNotEqual(core("exec", DISTRO, "linuxcore-no-such-executable").returncode, 0)
        self.assertNotEqual(core("shell", "LinuxCoreX-missing-distribution").returncode, 0)

    def test_scripts_process_and_shell_pty(self):
        self.assertEqual(self.guest("bash","-c",'a=(3 4); echo "$((a[0]+a[1]))"').strip(),"7")
        self.assertEqual(self.guest("python3","-c","print(6*7)").strip(),"42")
        self.guest("sh","-ec","sleep 5 & p=$!; kill \"$p\"; wait \"$p\" || test \"$?\" -gt 128")
        text = self.guest("script","-qec","sh -i","/dev/null",stdin="x=ab\ncd /tmp\nprintf 'result=%s/%s\\n' \"$x\" \"$PWD\"\nexit\n")
        self.assertIn("result=ab//tmp",text)

    def test_windows_file_access(self):
        with tempfile.TemporaryDirectory() as d:
            p=Path(d)/"host file with spaces.txt"
            p.write_bytes(b"host\n")
            linux=self.guest("wslpath","-u",str(p)).strip()
            self.guest("sh","-ec",'test "$(cat "$1")" = host; echo guest >> "$1"',"file",linux)
            self.assertEqual(p.read_bytes(),b"host\nguest\n")
        kernel=Path(r"\\wsl.localhost") / DISTRO / "proc/sys/kernel/ostype"
        self.assertEqual(kernel.read_text().strip(),"Linux")

    def test_service_and_network(self):
        self.assertEqual(self.guest("cat","/proc/1/comm").strip(),"systemd")
        self.guest("systemctl","list-units","--no-pager")
        self.guest("journalctl","-n","1","--no-pager")
        self.guest("ip","-brief","addr")
        self.assertIn("127.0.0.1",self.guest("getent","ahostsv4","localhost"))
        self.assertIn("200",self.guest("python3","-c",
            "from http.server import BaseHTTPRequestHandler,HTTPServer\nfrom threading import Thread\nfrom urllib.request import urlopen\n"
            "class Handler(BaseHTTPRequestHandler):\n def do_GET(self): self.send_response(200); self.end_headers()\n"
            "with HTTPServer(('127.0.0.1',0),Handler) as srv:\n t=Thread(target=srv.handle_request); t.start(); "
            "print(urlopen('http://127.0.0.1:%d/'%srv.server_port,timeout=3).status); t.join()"))

    def test_display_protocols_and_window(self):
        if not EXTENDED: self.skipTest("use --extended for WSLg and Podman")
        self.assertIn("wl_compositor",self.guest("wayland-info"))
        self.assertIn("dimensions:",self.guest("xdpyinfo"))
        self.guest("sh","-ec",'xclock -name linuxcore-test-clock & p=$!; trap \'kill "$p" 2>/dev/null || :; wait "$p" 2>/dev/null || :\' EXIT; for i in 1 2 3 4 5; do xwininfo -root -tree | grep -i linuxcore-test-clock && exit 0; sleep 1; done; exit 1')

    def test_audio_server(self):
        if not EXTENDED: self.skipTest("use --extended for WSLg")
        self.assertIn("RDPSink",self.guest("pactl","list","short","sinks"))
        self.assertIn("RDPSource",self.guest("pactl","list","short","sources"))
        self.assertIn("%",self.guest("pactl","get-sink-volume","@DEFAULT_SINK@"))
        # A silent stream tests protocol completion without audible playback; parec verifies PCM stream bytes arrive.
        self.guest("sh","-ec","head -c 16000 /dev/zero | paplay --raw --channels=1 --format=s16le --rate=16000")
        captured=self.guest("sh","-ec","timeout 4 parec --raw --channels=1 --format=s16le --rate=16000 | head -c 8000 | wc -c").strip()
        self.assertEqual(captured,"8000")

    def test_capabilities_script(self):
        cap=(ROOT/"scripts/capabilities.sh").read_text().replace("\r\n","\n")
        out=self.guest("sh","-c",cap)
        self.assertIn("Linux ",out)
        self.assertIn("PID 1:",out)
        self.assertIn("ext4",out)

    def test_isolated_practice(self):
        if not EXTENDED: self.skipTest("use --extended for Podman")
        lab=(ROOT/"scripts/practice.sh").read_text().replace("\r\n","\n")
        container=["podman","run","--rm","-i","--pull=never","--network=none","--read-only","--cap-drop=all",
                   "--security-opt=no-new-privileges","--pids-limit=64","--memory=96m","--user=65534:65534",
                   "--tmpfs=/tmp:rw,nosuid,nodev,size=8m,mode=1777","docker.io/library/alpine:3.22"]
        self.guest(*container,"sh","-ec",'test "$(id -u)" = 65534; test ! -w /etc; test "$(ls /sys/class/net)" = lo')
        cases=[
            ("permissions","chmod 600 health.txt"),
            ("symlink","ln -sfn releases/v1 current"),
            ("script","printf '#!/bin/sh\\necho health: up\\n' > check.sh"),
            ("env-config","sed -i 's/APP_PORT=invalid/APP_PORT=8080/' app.env"),
            ("log-triage","grep ERROR var/log/app.log | awk '{print $3}' > rca.txt"),
            ("cron-syntax","printf '*/5 * * * * /usr/local/bin/rotate.sh\\n' > cron.job"),
            ("path-override","chmod 755 bin/worker"),
            ("disk-cleanup","rm -f var/cache/stale.tmp"),
            ("hosts-config","sed -i 's/9999/8080/' proxy.conf"),
            ("pid-lock","rm -f service.pid"),
        ]
        for case,repair in cases:
            with self.subTest(case=case):
                self.assertIn("Resolved.",self.guest(*container,"sh","-c",lab,"practice",case,stdin=repair+"\nexit\n"))
        p=core("exec",DISTRO,*container,"sh","-c",lab,"practice","permissions",stdin="exit\nn\n")
        self.assertNotEqual(p.returncode,0); self.assertNotIn("Resolved.",p.stdout)

if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--distro",required=True); parser.add_argument("--extended",action="store_true")
    options=parser.parse_args()
    DISTRO=options.distro; EXTENDED=options.extended
    unittest.main(argv=["live.py"],verbosity=2)
