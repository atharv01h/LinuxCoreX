"""Exercise LinuxCore X's persistent shell through the Windows pseudoconsole API."""
import argparse
import ctypes as c
from ctypes import wintypes as w
import msvcrt
import os
from pathlib import Path
import queue
import re
import subprocess
import threading
import time

K=c.WinDLL("kernel32",use_last_error=True)
P=c.c_void_p
class Coord(c.Structure):
    _fields_=[("X",c.c_short),("Y",c.c_short)]
class Startup(c.Structure):
    _fields_=[("cb",w.DWORD),("reserved",P),("desktop",P),("title",P),
              *[(n,w.DWORD) for n in ("x","y","xs","ys","cols","rows","fill","flags")],
              ("show",w.WORD),("reserved2",w.WORD),("bytes",P),("input",P),("output",P),("error",P)]
class StartupEx(c.Structure):
    _fields_=[("base",Startup),("attributes",P)]
class Process(c.Structure):
    _fields_=[("process",P),("thread",P),("pid",w.DWORD),("tid",w.DWORD)]
def api(name,signature,ret=w.BOOL):
    f=getattr(K,name);f.argtypes=signature;f.restype=ret;return f
create=api("CreatePseudoConsole",[Coord,P,P,w.DWORD,c.POINTER(P)],c.c_long)
resize=api("ResizePseudoConsole",[P,Coord],c.c_long)
close=api("ClosePseudoConsole",[P],None)
init=api("InitializeProcThreadAttributeList",[P,w.DWORD,w.DWORD,c.POINTER(c.c_size_t)])
update=api("UpdateProcThreadAttribute",[P,w.DWORD,c.c_size_t,P,c.c_size_t,P,P])
delete=api("DeleteProcThreadAttributeList",[P],None)
launch=api("CreateProcessW",[w.LPCWSTR,w.LPWSTR,P,P,w.BOOL,w.DWORD,P,w.LPCWSTR,c.POINTER(StartupEx),c.POINTER(Process)])
wait=api("WaitForSingleObject",[P,w.DWORD],w.DWORD)
terminate=api("TerminateProcess",[P,w.UINT])
release=api("CloseHandle",[P])

def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument("--distro",required=True)
    distro=parser.parse_args().distro
    exe=Path(__file__).resolve().parents[1]/"dist/portable/linuxcore.exe"
    input_read,input_write=os.pipe();output_read,output_write=os.pipe();hp=P()
    if create(Coord(100,30),msvcrt.get_osfhandle(input_read),msvcrt.get_osfhandle(output_write),0,c.byref(hp)):
        raise RuntimeError("CreatePseudoConsole failed")
    os.close(input_read);os.close(output_write)
    events=queue.Queue()
    def drain():
        with os.fdopen(output_read,"rb",buffering=0) as stream:
            while True:
                data=stream.read(8192);events.put(data)
                if not data:break
    reader=threading.Thread(target=drain,daemon=True);reader.start()
    size=c.c_size_t();init(None,1,0,c.byref(size));buf=c.create_string_buffer(size.value)
    if not init(buf,1,0,c.byref(size)):raise c.WinError(c.get_last_error())
    process=Process()
    try:
        if not update(buf,0,0x00020016,hp,c.sizeof(P),None,None):raise c.WinError(c.get_last_error())
        si=StartupEx();si.base.cb=c.sizeof(si);si.attributes=c.cast(buf,P)
        cmd=c.create_unicode_buffer(subprocess.list2cmdline([str(exe),"exec",distro,"bash","--noprofile","--norc","-i"]))
        # A test runner with redirected output can pass those host pipe handles to
        # the child even with inheritance off. Give the pseudoconsole fresh stdio.
        get_handle=api("GetStdHandle",[w.DWORD],P)
        set_handle=api("SetStdHandle",[w.DWORD,P])
        saved={i:get_handle(i) for i in (-10,-11,-12)}
        try:
            for i in saved: set_handle(i,None)
            if not launch(str(exe),cmd,None,None,False,0x80000,None,None,c.byref(si),c.byref(process)):
                raise c.WinError(c.get_last_error())
        finally:
            for i,handle in saved.items():set_handle(i,handle)
        def expect(pattern):
            data=b"";deadline=time.monotonic()+30
            while not re.search(pattern,data):
                try: part=events.get(timeout=max(.01,deadline-time.monotonic()))
                except queue.Empty:raise RuntimeError("ConPTY response timed out: "+repr(data[-500:]))
                if not part:raise RuntimeError("Terminal exited before expected output")
                if b"\x1b[6n" in part:os.write(input_write,b"\x1b[1;1R")
                data+=part
        expect(rb"[#$]");os.write(input_write,b"cd /tmp; lcx=kept; printf 'LCX_%s=%s\\n' STATE \"$lcx:$PWD\"\r")
        expect(b"LCX_STATE=kept:/tmp");print("PASS persistent shell state and working directory")
        if resize(hp,Coord(96,28)):raise RuntimeError("ResizePseudoConsole failed")
        os.write(input_write,b"stty size\r");expect(rb"28 96");print("PASS Linux PTY resize")
        os.write(input_write,b"printf 'LCX_%s\\n' SLEEP; sleep 30\r");expect(b"LCX_SLEEP")
        time.sleep(.35);os.write(input_write,b"\x03");time.sleep(.25)
        os.write(input_write,b"printf 'LCX_%s=%d\\n' SIGNAL $?\r");expect(b"LCX_SIGNAL=130")
        print("PASS Ctrl+C interrupted the Linux foreground process")
        os.write(input_write,b"\x04")
        if wait(process.process,10000)!=0:raise RuntimeError("Ctrl+D did not close the shell")
        print("PASS Ctrl+D closed the real console session")
    finally:
        if process.process and wait(process.process,0)!=0:terminate(process.process,1)
        os.close(input_write);close(hp);reader.join(timeout=3);delete(buf)
        if process.thread:release(process.thread)
        if process.process:release(process.process)
if __name__=="__main__":main()
