"""Verify backup, import, clone and typed removal using one uniquely named minimal test distribution."""
import argparse
import io
from pathlib import Path
import subprocess
import tarfile
import tempfile
import uuid

ROOT=Path(__file__).resolve().parents[1]
CORE=ROOT/"dist/portable/linuxcore.exe"
def invoke(*args,check=True):
    p=subprocess.run([CORE,*args],capture_output=True,timeout=120)
    if check and p.returncode:raise RuntimeError((p.stdout+p.stderr).decode(errors="replace"))
    return p

def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument("--distro",required=True)
    distro=parser.parse_args().distro
    # Use a tiny, real rootfs from the already selected Podman practice image.
    cid=invoke("exec",distro,"podman","create","--pull=never","--network=none","docker.io/library/alpine:3.22","true").stdout.decode().strip()
    try: data=invoke("exec",distro,"podman","export",cid).stdout
    finally:invoke("exec",distro,"podman","rm",cid)
    with tarfile.open(fileobj=io.BytesIO(data)) as tar:
        if not any(m.name.lstrip("./")=="bin/busybox" for m in tar):raise ValueError("Expected Alpine root filesystem")
    with tempfile.TemporaryDirectory() as folder:
        base=Path(folder);archive=base/"input.tar";archive.write_bytes(data)
        label="LinuxCore-Test-"+uuid.uuid4().hex[:12];clone=label+"-Clone";owned=[]
        try:
            invoke("restore",label,base/"original",archive);owned.append(label)
            invoke("exec",label,"sh","-c","echo linuxcore-fixture >/root/linuxcore-marker")
            exported=base/"backup.tar";invoke("backup",label,exported)
            if invoke("backup",label,exported,check=False).returncode==0:raise AssertionError("Overwrote existing archive")
            with tarfile.open(exported) as tar:
                entry=next(m for m in tar if m.name.lstrip("./")=="root/linuxcore-marker")
                assert tar.extractfile(entry).read()==b"linuxcore-fixture\n"
            invoke("clone",label,clone,base/"copy");owned.append(clone)
            assert invoke("exec",clone,"cat","/root/linuxcore-marker").stdout.strip()==b"linuxcore-fixture"
            assert invoke("remove",clone,"wrong-name",check=False).returncode!=0
            print("PASS import, native Linux execution, export, overwrite refusal, clone and confirmation guard")
        finally:
            for name in reversed(owned):invoke("remove",name,name)
        print("PASS removal of owned test registrations")

if __name__=="__main__":main()
