using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CoreX {
    internal sealed partial class Workstation {
        static string Asset(string name){using(var stream=typeof(Workstation).Assembly.GetManifestResourceStream(name))using(var reader=new StreamReader(stream))return reader.ReadToEnd().TrimStart('\uFEFF').Replace("\r\n","\n");}
        void Configure(string page) {
            switch(page) {
            case "Terminal":
                break;
            case "Distributions":
                detail.Text="Install from the WSL catalog into your storage folder, manage lifecycle and virtual disks, move, back up, clone, or restore.";
                Add("Auto-setup environment",()=>AutoSetupEnvironment(false));
                Add("Installed",()=>Run("list"));Add("Online catalog",()=>Run("catalog"));
                Add("Install",()=>{var d=Ask("Exact name from the official WSL catalog","Debian");if(!String.IsNullOrEmpty(d)&&Approve("Download and register "+d+" into "+Path.Combine(Platform.WslDir,d)+"?"))Run("install",d,Path.Combine(Platform.WslDir,d));});
                Add("Move to storage",MoveDistroToStorage);
                Add("Stop guest",()=>{var d=Distro;if(Approve("Terminate running processes in "+d+"?"))Run("stop",d);});
                Add("Set default",()=>{var d=Distro;if(Approve("Set "+d+" as the default WSL distribution?"))Run("default",d);});
                Add("Back up",Backup);Add("Import / restore",Restore);Add("Clone",CloneGuest);Add("Delete",DeleteGuest);
                Add("Enable sparse",()=>{var d=Distro;if(Approve("Enable automatic VHDX sparse space reclamation for "+d+"?"))Run("sparse",d,"true");});
                Add("Compact VHDX",()=>{var d=Distro;if(Approve("Compact the VHDX virtual disk for "+d+"?"))Run("compact",d);});
                Add("Default user",()=>{var d=Distro;var u=Ask("Existing Linux username");if(!String.IsNullOrEmpty(u)&&Approve("Set the default user of "+d+" to "+u+"?"))Run("user",d,u);});
                Add("WSL OOBE user setup",()=>{var d=Distro;if(Approve("Run WSL first-time user creation inside "+d+"? Complete the username prompt in Terminal before running other actions."))Session("shell",d);});break;
            case "Applications":
                detail.Text="Start an installed Linux GUI application or optional desktop session via WSLg. Heavy desktop environments are never installed by default.";
                Add("Launch application",()=>{var s=Ask("Linux GUI executable","xclock");if(!String.IsNullOrEmpty(s))Interactive(s);});
                Add("Desktop session",LaunchDesktopSession);
                Probe("Wayland","wayland-info");Probe("X11 display","xdpyinfo");Probe("OpenGL","glxinfo","-B");Probe("Vulkan","vulkaninfo","--summary");
                Probe("GPU / CUDA","sh","-c","ls -l /dev/dxg 2>/dev/null || echo '/dev/dxg absent'; command -v nvidia-smi >/dev/null && nvidia-smi -L || echo 'nvidia-smi unavailable'");break;
            case "Network":
                detail.Text="Inspect the real guest network stack, routing, DNS, TLS, and packet traces. Every action displays the exact Linux command.";
                Probe("Addresses","ip","-brief","address");Probe("Routes","ip","route","show","table","all");Probe("Neighbors / ARP","ip","neigh","show");
                Probe("Sockets","ss","-tunap");Probe("DNS configuration","cat","/etc/resolv.conf");
                Add("Connectivity",()=>{var h=Ask("Host to send four ICMP requests to","127.0.0.1");if(!String.IsNullOrEmpty(h))GuestReport("ping","-c","4","-W","2","--",h);});
                Add("Traceroute",()=>{var h=Ask("Target host for path trace","127.0.0.1");if(!String.IsNullOrEmpty(h))GuestReport("sh","-c","if command -v traceroute >/dev/null; then exec traceroute -n -- \"$1\"; else exec tracepath -n -- \"$1\"; fi","trace",h);});
                Add("DNS lookup",()=>{var h=Ask("Hostname to resolve","localhost");if(!String.IsNullOrEmpty(h))GuestReport("getent","ahosts","--",h);});
                Add("HTTP headers",()=>{var s=Ask("HTTP or HTTPS URL","http://localhost");Uri u;if(s==null)return;if(!Uri.TryCreate(s,UriKind.Absolute,out u)||(u.Scheme!="http"&&u.Scheme!="https"))throw new InvalidOperationException("Enter an HTTP or HTTPS URL.");GuestReport("curl","--head","--max-time","10","--",s);});
                Add("TLS certificate",()=>{var h=Ask("Host:port for TLS inspection","localhost:443");if(String.IsNullOrWhiteSpace(h)||h.StartsWith("-"))return;string host=h.Split(':')[0];GuestReport("sh","-c","command -v openssl >/dev/null || { echo 'openssl is not installed in this guest.' >&2; exit 1; }; printf '' | timeout 8 openssl s_client -servername \"$1\" -connect \"$2\" 2>/dev/null | openssl x509 -noout -subject -issuer -dates","tls",host,h);});
                Add("Packet capture",()=>{var iface=Ask("Network interface (e.g. eth0, lo, any)","any");if(String.IsNullOrWhiteSpace(iface)||iface.StartsWith("-"))return;if(Approve("Capture up to 10 packet headers on interface "+iface+" inside "+Distro+"?"))GuestReport("sh","-c","command -v tcpdump >/dev/null || { echo 'tcpdump is not installed in this guest.' >&2; exit 1; }; if [ \"$(id -u)\" = 0 ]; then exec timeout 10 tcpdump -ni \"$1\" -c 10; else exec sudo timeout 10 tcpdump -ni \"$1\" -c 10; fi","cap",iface);});
                Probe("Namespaces","ip","netns","list");Probe("Link statistics","ip","-s","link");Probe("Firewall rules","nft","list","ruleset");break;
            case "Files":
                detail.Text="Access Linux and Windows files bidirectionally. Keep Linux system files and active builds on native Linux filesystems.";
                Add("Dual-pane manager",()=>new FileManager(Distro,dark).Show(this));
                Add("Open Linux files",OpenFolder);
                Add("Open Win dir in shell",()=>{using(var f=new FolderBrowserDialog{Description="Select a Windows folder to open in Linux"})if(f.ShowDialog(this)==DialogResult.OK)Interactive("sh","-c","cd \"$(wslpath -u \"$1\")\" && exec \"${SHELL:-/bin/sh}\" -l","open",f.SelectedPath);});
                Add("Win to Linux path",()=>{using(var f=new OpenFileDialog())if(f.ShowDialog(this)==DialogResult.OK)GuestReport("wslpath","-u",f.FileName);});
                Add("Linux to Win path",()=>{var p=Ask("Linux path to convert","/home");if(!String.IsNullOrEmpty(p))GuestReport("wslpath","-w",p);});
                Probe("Mounts","findmnt");break;
            case "Script editor":
                detail.Text="Edit multiple scripts with line numbers, highlighting, autocomplete, env vars and chmod +x, then run or debug in Linux.";
                Add("Open editor",()=>new ScriptPad(Distro,dark).Show(this));break;
            case "Processes":
                detail.Text="Inspect real guest processes or open an interactive process monitor.";
                Probe("Process list","ps","-eo","pid,ppid,user,stat,pcpu,pmem,comm","--sort=-pcpu");Add("Interactive top",()=>Interactive("top"));break;
            case "Services":
                detail.Text="Inspect systemd units, view unit definitions, read service logs and manage installed services.";
                Probe("Running services","systemctl","list-units","--type=service","--state=running","--no-pager");Probe("Failed units","systemctl","--failed","--no-pager");
                foreach(string action in new[]{"status","start","stop","restart","enable","disable"}) {
                    string op=action;Add(Char.ToUpper(op[0])+op.Substring(1),()=>{string unit=Ask("Service unit name");if(String.IsNullOrEmpty(unit))return;if(op=="status")GuestReport("systemctl","--no-pager","status","--",unit);else if(Approve(op+" "+unit+" on "+Distro+"?"))Interactive("sh","-c","test \"$(id -u)\" = 0 && exec systemctl \"$@\" || exec sudo systemctl \"$@\"","systemctl",op,"--",unit);});
                }
                Add("Unit file",()=>{string unit=Ask("Service unit name");if(!String.IsNullOrEmpty(unit))GuestReport("systemctl","--no-pager","cat","--",unit);});
                Add("Service logs",()=>{string unit=Ask("Service unit name");if(!String.IsNullOrEmpty(unit))GuestReport("journalctl","--no-pager","-n","100","-u",unit);});
                Probe("Listening ports","ss","-lntup");break;
            case "Servers":
                detail.Text="Inspect installed Linux server stacks, validate configurations, review cron schedules and back up /etc configs. Services bind locally by default.";
                Probe("Detect servers","sh","-c","for s in sshd nginx apache2 httpd postgres mysqld mariadbd redis-server smbd vsftpd node python3 podman docker cron; do command -v \"$s\" 2>/dev/null || :; done; systemctl list-units --type=service --all --no-pager 2>/dev/null | grep -E 'ssh|nginx|apache|httpd|postgres|mysql|mariadb|redis|smb|vsftpd|cron' || true");
                Probe("Validate configs","sh","-c","command -v sshd >/dev/null && { test \"$(id -u)\" = 0 && sshd -t || sudo sshd -t; echo 'sshd -t ok'; } || :; command -v nginx >/dev/null && nginx -t || :; command -v apache2ctl >/dev/null && apache2ctl -t || :");
                Probe("Listening ports","ss","-lntup");
                Probe("Cron jobs","sh","-c","crontab -l 2>/dev/null || echo 'No user crontab'; ls -la /etc/cron.d /etc/cron.daily 2>/dev/null || :");
                Add("Backup /etc config",()=>{string svc=Ask("Directory inside /etc to back up (e.g. nginx, ssh, apache2)","ssh");if(String.IsNullOrWhiteSpace(svc)||svc.Contains("/")||svc.Contains(".."))return;if(Approve("Archive /etc/"+svc+" into ~/server-backup-"+svc+".tar.gz inside "+Distro+"?"))GuestReport("sh","-c","test -d \"/etc/$1\" || { echo \"/etc/$1 not found\" >&2; exit 1; }; tar -czf \"$HOME/server-backup-$1-$(date +%Y%m%d%H%M%S).tar.gz\" -C /etc \"$1\" && ls -lh \"$HOME\"/server-backup-\"$1\"*.tar.gz","bk",svc);});
                Add("Local HTTP check",()=>{var p=Ask("Local HTTP port to probe on 127.0.0.1","80");int port;if(p==null||!int.TryParse(p,out port)||port<1||port>65535)return;GuestReport("curl","-i","--max-time","5","http://127.0.0.1:"+port+"/");});break;
            case "Packages":
                detail.Text="Detect the guest's package manager. Install a named repository package with its normal confirmation and privilege prompts.";
                Probe("Detect managers","sh","-c","for p in apt-get dnf yum pacman apk zypper flatpak snap; do command -v \"$p\" || :; done");
                Add("Install package",()=>{var pkg=Ask("Package name");if(String.IsNullOrWhiteSpace(pkg))return;if(pkg.StartsWith("-")||pkg.Any(c=>!(Char.IsLetterOrDigit(c)||".+:@_-".Contains(c))))throw new InvalidOperationException("Enter a repository package name.");Interactive("sh","-c",Asset("install-package.sh"),"package",pkg);});
                Add("Administration shell",OpenShellSession);break;
            case "System logs":
                detail.Text="Read recent guest journal entries and kernel messages with their original timestamps.";
                Probe("Recent journal","journalctl","--no-pager","-n","150");Probe("Current boot","journalctl","-b","-n","150","--no-pager");Probe("Kernel messages","dmesg","--level=err,warn");break;
            case "Hardware":
                detail.Text="Separate views for physical Windows hardware, devices visible to the Linux guest, and explicit USB/IP or GPU passthrough.";
                Add("Host compute",()=>Host("Host processors, memory and graphics","SELECT Name,NumberOfCores,NumberOfLogicalProcessors,VirtualizationFirmwareEnabled FROM Win32_Processor","SELECT TotalPhysicalMemory,HypervisorPresent FROM Win32_ComputerSystem","SELECT Caption,Version,OSArchitecture,FreePhysicalMemory FROM Win32_OperatingSystem","SELECT Name,AdapterRAM,DriverVersion,CurrentHorizontalResolution,CurrentVerticalResolution,CurrentRefreshRate FROM Win32_VideoController"));
                Add("Host devices",()=>Host("Windows PnP inventory","SELECT Name,PNPClass,Status FROM Win32_PnPEntity WHERE Present=True AND (PNPClass='Bluetooth' OR PNPClass='Camera' OR PNPClass='Monitor' OR PNPClass='USB')","SELECT Name,BatteryStatus,EstimatedChargeRemaining FROM Win32_Battery"));
                Add("Host adapters",()=>Host("Physical network adapters","SELECT Name,AdapterType,NetEnabled,Speed FROM Win32_NetworkAdapter WHERE PhysicalAdapter=True"));
                Add("Host sensors",()=>Host("Windows thermal & power","SELECT Name,CurrentTemperature FROM MSAcpi_ThermalZoneTemperature","SELECT Name,EstimatedChargeRemaining,BatteryStatus FROM Win32_Battery"));
                Probe("Guest CPU","lscpu");
                Probe("Guest GPU / CUDA","sh","-c","ls -la /dev/dxg 2>/dev/null || echo '/dev/dxg absent'; command -v nvidia-smi >/dev/null && nvidia-smi -L || echo 'nvidia-smi unavailable'");
                Probe("Guest PCI","lspci");Probe("Guest USB","lsusb");
                Add("USB/IP inventory",()=>RunUsbip("list"));
                Add("Attach USB to WSL",AttachUsb);
                Add("Detach USB",()=>{var b=Ask("USB BUSID to detach from WSL (e.g. 1-4)");if(!String.IsNullOrWhiteSpace(b)&&!b.StartsWith("-"))RunUsbip("detach","--busid",b);});break;
            case "Audio":
                detail.Text="Inspect WSLg PulseAudio, ALSA/PipeWire compatibility, streams, volume, and Windows microphone permissions.";
                Probe("Audio server","pactl","info");Probe("Outputs","pactl","list","short","sinks");Probe("Inputs","pactl","list","short","sources");
                Probe("Active streams","pactl","list","short","sink-inputs");
                Probe("ALSA & PipeWire","sh","-c","command -v aplay >/dev/null && aplay -l || echo 'aplay unavailable (install alsa-utils)'; command -v wpctl >/dev/null && wpctl status || echo 'wpctl unavailable'; test -f /etc/asound.conf && cat /etc/asound.conf || echo 'No /etc/asound.conf'");
                Add("Set volume %",()=>{var v=Ask("Output volume percentage (0-150)","80");int pct;if(v==null)return;if(!int.TryParse(v,out pct)||pct<0||pct>150)throw new InvalidOperationException("Enter 0-150.");GuestReport("pactl","set-sink-volume","@DEFAULT_SINK@",pct+"%");});
                Add("Toggle output mute",()=>GuestReport("pactl","set-sink-mute","@DEFAULT_SINK@","toggle"));
                Add("Toggle mic mute",()=>GuestReport("pactl","set-source-mute","@DEFAULT_SOURCE@","toggle"));
                Add("Playback test",()=>GuestReport("sh","-c",Asset("play-tone.sh")));
                Add("Microphone test",()=>{if(Approve("Record three seconds from the current microphone in "+Distro+" and play it back? The temporary recording will be removed."))GuestReport("sh","-c",Asset("test-mic.sh"));});
                Add("Windows devices",()=>Host("Windows microphone privacy: "+Platform.MicrophonePrivacyStatus(),"SELECT Name,Status FROM Win32_PnPEntity WHERE PNPClass='AudioEndpoint'","SELECT Name,Status,Manufacturer FROM Win32_SoundDevice"));
                Add("Volume mixer",()=>{Process.Start(Platform.StartInfo(Path.Combine(Platform.SystemDir,"sndvol.exe"),new string[0])).Dispose();});break;
            case "Storage":
                detail.Text="Inspect guest filesystems, swap/LVM, virtual disks, and explicitly mount .vhd/.vhdx virtual disks.";
                Probe("Guest disks","lsblk","-o","NAME,TYPE,SIZE,FSTYPE,MOUNTPOINTS");Probe("Usage","df","-hT");Probe("Inodes","df","-i");
                Probe("Swap & LVM","sh","-c","swapon --show || :; command -v vgs >/dev/null && vgs || echo 'LVM tools unavailable'");
                Probe("Mounts detail","findmnt","-D");
                Add("Mount VHDX",()=>{using(var f=new OpenFileDialog{Filter="Virtual hard disk|*.vhd;*.vhdx"})if(f.ShowDialog(this)==DialogResult.OK && Approve("Attach "+Path.GetFileName(f.FileName)+" to WSL 2?"))Run("mount-vhd",f.FileName);});
                Add("Unmount VHDs",()=>{if(Approve("Unmount all manually attached virtual disks from WSL 2?"))Run("unmount-vhd");});
                Add("Resize WSL disk",()=>{var d=Distro;var sz=Ask("New maximum WSL 2 virtual disk size (e.g. 64GB)","64GB");if(!String.IsNullOrEmpty(sz)&&Approve("Resize "+d+" VHDX limit to "+sz+"?"))Run("resize",d,sz);});
                Add("Host disks",()=>Host("Host disk inventory","SELECT Model,MediaType,Size,InterfaceType FROM Win32_DiskDrive","SELECT DeviceID,Size,FreeSpace FROM Win32_LogicalDisk WHERE DriveType=3"));break;
            case "Remote SSH":
                detail.Text="Connect to a Linux host using a hostname, user@host or an existing OpenSSH config alias. Credentials stay in OpenSSH.";
                foreach(var v in new[]{"ssh","sftp"}){string cmd=v;Add(cmd.ToUpperInvariant(),()=>{var host=Ask("SSH config alias or user@host");if(!String.IsNullOrEmpty(host))Session(cmd,host);});}
                Add("Use SSH config",()=>{var host=Ask("Alias in your trusted OpenSSH config file");if(String.IsNullOrEmpty(host))return;using(var f=new OpenFileDialog())if(f.ShowDialog(this)==DialogResult.OK)Session("ssh",host,f.FileName);});
                Add("Use SFTP config",()=>{var host=Ask("Alias in your trusted OpenSSH config file");if(String.IsNullOrEmpty(host))return;using(var f=new OpenFileDialog())if(f.ShowDialog(this)==DialogResult.OK)Session("sftp",host,f.FileName);});
                Add("Host SSH keys",()=>{string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".ssh");string msg=Directory.Exists(dir)?String.Join("\r\n",Directory.GetFiles(dir).Select(Path.GetFileName)):"No .ssh directory found.";output.Text="OpenSSH user directory: "+dir+"\r\n\r\n"+msg;});break;
            case "Containers":
                detail.Text="Inspect the selected environment's installed container runtime.";
                Probe("Podman containers","podman","ps","-a");Probe("Podman images","podman","images");Probe("Docker containers","docker","ps","-a");Probe("Docker images","docker","images");break;
            case "Practice lab":
                detail.Text="Repair real incidents in disposable rootless Alpine Podman containers with ticketing, hints, SLA tracking and RCA notes.";
                Add("Open lab console",()=>new PracticeLab(Distro,Asset("practice.sh"),dark).Show(this));
                Add("Download practice image",()=>{if(Approve("Pull docker.io/library/alpine:3.22 into "+Distro+" with Podman?"))Interactive("podman","pull","docker.io/library/alpine:3.22");});
                foreach(string v in new[]{"permissions","symlink","script","env-config","log-triage","pid-lock"}) {string incident=v;Add(incident,()=>Interactive("podman","run","--rm","-it","--pull=never","--network=none","--read-only","--cap-drop=all","--security-opt=no-new-privileges","--pids-limit=64","--memory=96m","--user=65534:65534","--tmpfs=/tmp:rw,nosuid,nodev,size=8m,mode=1777","docker.io/library/alpine:3.22","sh","-c",Asset("practice.sh"),"practice",incident));}break;
            case "Compatibility":
                detail.Text="Inspect live host and guest compatibility classifications. Transitions to Full VM or USB/IP require explicit selection.";
                Add("Assess compatibility",async()=>await ShowResult("Compatibility assessment",()=>Compatibility.ProbeReport(DistroOrNull)));
                Add("Open Virtual machine",()=>{nav.SelectedItem="Virtual machine";});
                Add("Open Hardware / USB",()=>{nav.SelectedItem="Hardware";});
                Add("Open Distributions",()=>{nav.SelectedItem="Distributions";});break;
            case "Resources":
                detail.Text="Monitor guest/host memory and configure Eco, Balanced or Custom .wslconfig resource profiles with explicit memory reclamation.";
                Probe("Guest memory","free","-h");Probe("Guest load","uptime");Probe("Memory pressure","cat","/proc/pressure/memory");
                Add("Host memory",()=>Host("Windows memory (KiB)","SELECT TotalVisibleMemorySize,FreePhysicalMemory FROM Win32_OperatingSystem"));
                Add("Show .wslconfig",()=>Run("profile","show"));
                Add("Eco profile (512M)",()=>ApplyWslProfile("eco"));
                Add("Balanced (1G)",()=>ApplyWslProfile("balanced"));
                Add("Custom profile",()=>ApplyWslProfile("custom"));
                Add("Reclaim RAM (shutdown)",()=>{if(Approve("Shut down all running WSL 2 distributions to apply .wslconfig limits and reclaim host memory?"))Run("shutdown");});break;
            case "Virtual machine":
                detail.Text="Boot a standalone QCOW2 Linux image with WHPX, VirtIO ballooning and optional loopback NAT forwarding, or manage QCOW2 disks and snapshots.";
                Add("Start VM",StartVm);Add("Download Debian image",DownloadImage);
                Add("Create QCOW2 disk",CreateVmDisk);
                Add("Disk info",()=>{Directory.CreateDirectory(Platform.VmDir);using(var f=new OpenFileDialog{InitialDirectory=Platform.VmDir,Filter="QCOW2 disk|*.qcow2"})if(f.ShowDialog(this)==DialogResult.OK)Run("vm-info",f.FileName);});
                Add("Check disk",()=>{Directory.CreateDirectory(Platform.VmDir);using(var f=new OpenFileDialog{InitialDirectory=Platform.VmDir,Filter="QCOW2 disk|*.qcow2"})if(f.ShowDialog(this)==DialogResult.OK)Run("vm-check",f.FileName);});
                Add("List snapshots",()=>ManageVmSnapshot("list"));
                Add("Create snapshot",()=>ManageVmSnapshot("create"));
                Add("Restore snapshot",()=>ManageVmSnapshot("apply"));
                Add("Compact QCOW2",CompactVmDisk);break;
            case "Settings":
                detail.Text="Configure where LinuxCore X keeps files (WSL disks, VM images, backups, logs), switch light/dark theme, and inspect WSL versions.";
                Add("Storage locations",ShowStorageLocations);
                Add("Set storage folder",ChangeStorageFolder);
                Add("Use install folder",()=>{Platform.ResetStorageRoot();ShowStorageLocations();});
                Add("Move distro to storage",MoveDistroToStorage);
                Add("Toggle light / dark",()=>{dark=!dark;using(var prefs=Registry.CurrentUser.CreateSubKey(@"Software\LinuxCoreX"))prefs.SetValue("Theme",dark?"Dark":"Light");ApplyTheme();});
                Add("WSL version",()=>Run("status"));Add("WSL resource settings",OpenWslSettings);Probe("Guest capabilities","sh","-c",Asset("capabilities.sh"));break;
            }
        }
        void Backup(){Directory.CreateDirectory(Platform.BackupDir);string d=Distro;using(var f=new SaveFileDialog{InitialDirectory=Platform.BackupDir,Filter="Linux tar archive|*.tar",FileName=d+"-backup.tar"})if(f.ShowDialog(this)==DialogResult.OK)Run("backup",d,f.FileName);}
        void Restore(){Directory.CreateDirectory(Platform.BackupDir);Directory.CreateDirectory(Platform.WslDir);using(var f=new OpenFileDialog{InitialDirectory=Platform.BackupDir,Filter="Linux tar archive|*.tar"})if(f.ShowDialog(this)==DialogResult.OK){
            var name=Ask("New distribution name");if(String.IsNullOrEmpty(name)||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name=="."||name=="..")return;
            using(var parent=new FolderBrowserDialog{Description="Select the parent folder for a new distribution directory",SelectedPath=Platform.WslDir})if(parent.ShowDialog(this)==DialogResult.OK&&Approve("Register the trusted archive as "+name+"?"))Run("restore",name,Path.Combine(parent.SelectedPath,name),f.FileName);}}
        void StartVm(){
            var args=FormDialogs.AskVmLaunch(this);
            if(args==null)return;
            if(Approve("Start WHPX virtual machine for "+Path.GetFileName(args[1])+" ("+args[2]+" MiB, "+args[4]+", "+args[5]+", "+args[6]+")?"))
                Session(args);
        }
    }
}
