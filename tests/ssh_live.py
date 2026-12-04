"""Verify Windows OpenSSH and SFTP against a temporary loopback-only sshd in a test WSL guest."""
import argparse
import os
from pathlib import Path
import subprocess
import tempfile
import time

ROOT=Path(__file__).resolve().parents[1]
CORE=ROOT/"dist/portable/linuxcore.exe"
def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--distro",required=True)
    distro=parser.parse_args().distro
    def guest(*args, data=None):
        return subprocess.run([CORE,"exec",distro,*args],input=data,check=True,capture_output=True,timeout=20).stdout.decode().strip()
    if guest("id","-u")!="0":raise RuntimeError("Use a disposable test distribution with a root test session")
    keygen=Path(os.environ["SystemRoot"])/"System32/OpenSSH/ssh-keygen.exe"
    with tempfile.TemporaryDirectory() as tmp:
        path=Path(tmp); key=path/"client"
        subprocess.run([keygen,"-q","-t","ed25519","-N","","-f",key],check=True)
        d=guest("mktemp","-d","/run/linuxcore-ssh-XXXXXXXX")
        if not d.startswith("/run/linuxcore-ssh-"):raise ValueError("Unexpected temporary directory")
        daemon=None
        try:
            port=guest("python3","-c","import socket; s=socket.socket(); s.bind(('127.0.0.1',0)); print(s.getsockname()[1])")
            guest("ssh-keygen","-q","-t","ed25519","-N","","-f",d+"/server")
            guest("sh","-ec",'umask 077; cat > "$1/authorized_keys"',"setup",d,data=(path/"client.pub").read_bytes())
            hostkey=" ".join(guest("cat",d+"/server.pub").split()[:2])
            (path/"known_hosts").write_text("linuxcore-test "+hostkey+"\n")
            settings="\n".join(["ListenAddress 127.0.0.1","Port "+port,"PidFile "+d+"/pid",
                "HostKey "+d+"/server","AuthorizedKeysFile "+d+"/authorized_keys","PasswordAuthentication no",
                "KbdInteractiveAuthentication no","UsePAM yes","PermitRootLogin prohibit-password",
                "AllowTcpForwarding no","Subsystem sftp internal-sftp",""])
            guest("sh","-ec",'cat > "$1/config"; mkdir -p /run/sshd',"setup",d,data=settings.encode())
            config=path/"client.conf"
            config.write_text("\n".join(["Host linuxcore-test","    HostName 127.0.0.1","    Port "+port,
                "    User root","    BatchMode yes","    ConnectTimeout 5","    IdentitiesOnly yes",
                '    IdentityFile "'+key.as_posix()+'"',"    StrictHostKeyChecking yes","    HostKeyAlias linuxcore-test",
                '    UserKnownHostsFile "'+(path/"known_hosts").as_posix()+'"',""]))
            daemon=subprocess.Popen([CORE,"exec",distro,"/usr/sbin/sshd","-D","-e","-f",d+"/config"],
                stdout=subprocess.DEVNULL,stderr=subprocess.PIPE)
            for _ in range(30):
                if daemon.poll() is not None: raise RuntimeError(daemon.stderr.read().decode())
                if guest("sh","-c",'if [ -s "$1/pid" ]; then echo ready; fi',"ready",d):break
                time.sleep(.15)
            for action,commands,expected in [("ssh",b"uname -s\nexit\n",b"Linux"),("sftp",b"pwd\nquit\n",b"Remote working directory:")]:
                result=subprocess.run([CORE,action,"linuxcore-test",config],input=commands,capture_output=True,timeout=20)
                if result.returncode or expected not in result.stdout:
                    raise RuntimeError(result.stderr.decode(errors="replace"))
                print("PASS",action,"with pinned host key and ephemeral client identity")
        finally:
            guest("sh","-ec",'if [ -s "$1/pid" ]; then kill "$(cat "$1/pid")" 2>/dev/null || :; fi',"cleanup",d)
            if daemon:daemon.wait(timeout=15)
            guest("rm","-r","--",d)

if __name__=="__main__":main()
