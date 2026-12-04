"""Boot an explicitly selected Debian nocloud image with WHPX in temporary disk mode."""
import argparse
import hashlib
from pathlib import Path
import queue
import re
import secrets
import subprocess
import threading
import time

ROOT = Path(__file__).resolve().parents[1]

def sha512(path):
    with path.open("rb") as f:
        return hashlib.file_digest(f, "sha512").hexdigest()

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("image",type=Path)
    parser.add_argument("--sha512",required=True,help="Publisher's checksum for the selected Debian nocloud image")
    args=parser.parse_args()
    image=args.image.resolve(strict=True)
    before=sha512(image)
    if before != args.sha512.lower(): raise ValueError("Image checksum mismatch")
    secret=secrets.token_hex(16).encode()
    started=time.monotonic()
    proc=subprocess.Popen([ROOT/"dist/portable/linuxcore.exe","vm",image,"512","2","isolated","temporary"],
                          stdout=subprocess.PIPE,stderr=subprocess.STDOUT,stdin=subprocess.PIPE,bufsize=0)
    events=queue.Queue()
    def collect():
        while True:
            data=proc.stdout.read(4096)
            events.put(data)
            if not data: break
    threading.Thread(target=collect,daemon=True).start()
    transcript=bytearray()
    def redact(buf):
        out=bytes(buf[-1000:]).replace(secret,b"[redacted]")
        for i in range(0,len(secret)-5,6):
            out=out.replace(secret[i:i+6],b"[redacted]")
        return repr(out)
    def wait(pattern,seconds):
        deadline=time.monotonic()+seconds
        while not re.search(pattern,transcript):
            try: data=events.get(timeout=max(0.01,deadline-time.monotonic()))
            except queue.Empty: raise RuntimeError("Timed out waiting for serial output: "+redact(transcript))
            if not data: raise RuntimeError("VM exited: "+redact(transcript))
            transcript.extend(data)
            if time.monotonic()>deadline: raise RuntimeError("Serial timeout: "+redact(transcript))
    def send(s):
        # QEMU's default 16550A UART FIFO is 16 bytes; pace writes so serial commands never drop bytes.
        payload=s+b"\n"
        for i in range(0,len(payload),4):
            proc.stdin.write(payload[i:i+4]);proc.stdin.flush()
            time.sleep(0.02)
    try:
        # Debian nocloud can run systemd-firstboot before presenting a login.
        # Only accept documented skip prompts on this temporary, isolated boot.
        prompt=rb"login:|Press any key to proceed|empty to skip[^\r\n]*\):|(?i:repeat[^\r\n]*password[^\r\n]*:)|(?i:password again[^\r\n]*:)"
        for _ in range(14):
            wait(prompt,150)
            if b"login:" in transcript: break
            print("First boot:", bytes(transcript).replace(secret,b"[redacted]").decode(errors="replace").splitlines()[-1][-180:],flush=True)
            proceed=b"Press any key" in transcript
            prompted_password=b"password" in transcript.lower().split(b"\n")[-1] or b"root password" in transcript.lower()
            if prompted_password:
                try: wait(rb"\(press TAB for no echo\)",2)
                except RuntimeError: pass
                time.sleep(0.2)
            response=secret if prompted_password else b" " if proceed else b""
            transcript.clear()
            if proceed:
                proc.stdin.write(b" ");proc.stdin.flush()
            else:
                send(response)
        else: raise RuntimeError("First-boot prompt limit exceeded")
        print("Serial login prompt after %.2f s" % (time.monotonic()-started),flush=True)
        transcript.clear();send(b"root");wait(rb"Password:",15);transcript.clear();send(secret);wait(rb"#[ \t]*(?:\x1b\[[^a-zA-Z]*[a-zA-Z])?\s*$",30)
        send(b"printf 'LCX_RESULT=%s;' \"$(uname -sr)\"; cat /proc/1/comm")
        wait(rb"LCX_RESULT=Linux [^\r\n]+;systemd",30)
        print(re.search(rb"LCX_RESULT=Linux [^\r\n]+;systemd",transcript)[0].decode(),flush=True)
        send(b"poweroff");code=proc.wait(timeout=90)
        if code: raise RuntimeError("VM exit status %d"%code)
    finally:
        if proc.poll() is None: subprocess.run(["taskkill","/PID",str(proc.pid),"/T","/F"],capture_output=True)
        proc.stdin.close()
    if sha512(image)!=before: raise RuntimeError("Temporary mode modified the source image")
    print("PASS isolated WHPX boot, kernel, PID 1, guest poweroff and unchanged base image")

if __name__=="__main__":main()
