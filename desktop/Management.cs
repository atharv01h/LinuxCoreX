using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CoreX {
    internal sealed partial class Workstation {
        void DeleteGuest(){
            string d=Distro;
            var confirmation=Ask("Permanently delete all files in "+d+"? Type its exact name to confirm.");
            if(confirmation==null)return;
            if(confirmation!=d)throw new InvalidOperationException("The confirmation did not match. The environment was retained.");
            Run("remove",d,confirmation);
        }
        void CloneGuest(){
            string d=Distro;
            var name=Ask("New distribution name for the clone");
            if(String.IsNullOrEmpty(name))return;
            if(name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name=="."||name=="..")throw new InvalidOperationException("Choose a valid new name.");
            Directory.CreateDirectory(Platform.WslDir);
            using(var f=new FolderBrowserDialog{Description="Choose the parent folder for the clone and its temporary export",SelectedPath=Platform.WslDir}){
                if(f.ShowDialog(this)==DialogResult.OK && Approve("Clone "+d+" as "+name+"? Quiesce databases first for an application-consistent backup."))
                    Run("clone",d,name,Path.Combine(f.SelectedPath,name));
            }
        }
        async void DownloadImage(){
            Directory.CreateDirectory(Platform.VmDir);
            using(var f=new SaveFileDialog{FileName=DebianImage.FileName,InitialDirectory=Platform.VmDir,Filter="QCOW2 disk|*.qcow2"}){
                if(f.ShowDialog(this)!=DialogResult.OK)return;
                if(!Approve("Download the Debian 13 amd64 nocloud image and verify its published SHA-512 checksum?"))return;
                string path=f.FileName;
                await ShowResult("Downloading from cloud.debian.org and checking SHA-512",()=>DebianImage.Download(path));
            }
        }
        void OpenWslSettings(){
            var exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"WSL\wslsettings\wslsettings.exe");
            if(!File.Exists(exe))throw new InvalidOperationException("WSL Settings is unavailable. Configure supported global options through your user .wslconfig file.");
            Process.Start(Platform.StartInfo(exe,new string[0])).Dispose();
        }
        async void ApplyWslProfile(string mode){
            var args=new List<string>();
            if(mode=="custom"){
                var custom=FormDialogs.AskCustomProfile(this);if(custom==null)return;
                args.AddRange(custom);
            }else{
                if(!Approve("Update user .wslconfig with the "+mode+" profile (swap stored in "+Platform.WslDir+")?"))return;
                args.AddRange(new[]{"profile","apply",mode});
            }
            Directory.CreateDirectory(Platform.WslDir);
            args.Add(Path.Combine(Platform.WslDir,"swap.vhdx"));
            string cmd="linuxcore "+Platform.Join(args);
            await ShowResult(cmd,async delegate{return (await Platform.Capture(args.ToArray())).ToString();});
        }
        void CreateVmDisk(){
            Directory.CreateDirectory(Platform.VmDir);
            using(var f=new SaveFileDialog{FileName="linux-disk.qcow2",InitialDirectory=Platform.VmDir,Filter="QCOW2 disk|*.qcow2"}){
                if(f.ShowDialog(this)!=DialogResult.OK)return;
                var gb=Ask("Virtual disk capacity in GB (sparse allocation, 1-2048)","16");
                if(!String.IsNullOrEmpty(gb))Run("vm-create",f.FileName,gb);
            }
        }
        void CompactVmDisk(){
            Directory.CreateDirectory(Platform.VmDir);
            using(var src=new OpenFileDialog{Title="Select source QCOW2 image",InitialDirectory=Platform.VmDir,Filter="QCOW2 disk|*.qcow2"}){
                if(src.ShowDialog(this)!=DialogResult.OK)return;
                using(var dst=new SaveFileDialog{Title="Save compacted QCOW2 copy",InitialDirectory=Platform.VmDir,FileName=Path.GetFileNameWithoutExtension(src.FileName)+"-compacted.qcow2",Filter="QCOW2 disk|*.qcow2"}){
                    if(dst.ShowDialog(this)==DialogResult.OK)Run("vm-compact",src.FileName,dst.FileName);
                }
            }
        }
        void ManageVmSnapshot(string op){
            Directory.CreateDirectory(Platform.VmDir);
            using(var f=new OpenFileDialog{InitialDirectory=Platform.VmDir,Filter="QCOW2 disk|*.qcow2"}){
                if(f.ShowDialog(this)!=DialogResult.OK)return;
                if(op=="list"){Run("vm-snapshot",f.FileName,"list");return;}
                var tag=Ask("Snapshot tag (alphanumeric, ., _, -)","clean");
                if(String.IsNullOrEmpty(tag))return;
                if(op=="create"||Approve(op+" snapshot "+tag+" on "+Path.GetFileName(f.FileName)+"?"))Run("vm-snapshot",f.FileName,op,tag);
            }
        }
        void RunUsbip(params string[] args){
            string exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"usbipd-win","usbipd.exe");
            if(!File.Exists(exe))throw new InvalidOperationException("usbipd-win is required for host USB passthrough inventory and attachment.");
            CaptureTool(exe,args);
        }
        void AttachUsb(){
            var busid=Ask("USB BUSID from USB/IP inventory (e.g. 1-4)");
            if(String.IsNullOrWhiteSpace(busid)||busid.StartsWith("-")||busid.Any(c=>!(Char.IsLetterOrDigit(c)||c=='-'||c=='.')))
                throw new InvalidOperationException("Enter a valid USB BUSID such as 1-4.");
            if(Approve("Attach USB device "+busid+" to WSL 2? Physical USB attachment binds the device away from Windows."))
                RunUsbip("attach","--wsl","--busid",busid);
        }
        void LaunchDesktopSession(){
            string de=Ask("Installed desktop session command (e.g. xfce4-session, startlxqt, mate-session)","xfce4-session");
            if(String.IsNullOrEmpty(de))return;
            if(Approve("Start "+de+" inside "+Distro+" via WSLg? Heavy desktop environments are optional and must already be installed."))
                Interactive(de);
        }
        void ShowStorageLocations(){
            string root=Platform.StorageRoot;
            string drive=Path.GetPathRoot(root);
            string freeText="Unknown";
            try{ var di=new DriveInfo(drive); freeText=String.Format("{0:F2} GB free / {1:F2} GB total on {2}",di.AvailableFreeSpace/1073741824.0,di.TotalSize/1073741824.0,drive); }catch{}
            output.Text="LinuxCore X Storage Settings\r\n\r\n"
                +"Installation folder : "+AppDomain.CurrentDomain.BaseDirectory+"\r\n"
                +"Active storage root : "+root+"\r\n"
                +"WSL distros folder  : "+Platform.WslDir+"\r\n"
                +"VM images folder    : "+Platform.VmDir+"\r\n"
                +"Backups folder      : "+Platform.BackupDir+"\r\n"
                +"Lab tickets & state : "+Platform.DataDir+"\r\n"
                +"Drive capacity      : "+freeText;
        }
        void ChangeStorageFolder(){
            using(var f=new FolderBrowserDialog{Description="Select where LinuxCore X should store WSL distros, VM images, backups and app data",SelectedPath=Platform.StorageRoot}){
                if(f.ShowDialog(this)!=DialogResult.OK)return;
                Platform.SetStorageRoot(f.SelectedPath);
                ShowStorageLocations();
            }
        }
        void MoveDistroToStorage(){
            string d=Distro;
            string dest=Path.Combine(Platform.WslDir,d);
            if(!Approve("Move "+d+" virtual disk (ext4.vhdx) into:\r\n"+dest+"\r\n\r\nThis shuts down running "+d+" sessions during the move."))return;
            Run("move",d,dest);
        }
        static int ReadRegFlag(string name){
            using(var key=Registry.CurrentUser.OpenSubKey(@"Software\LinuxCoreX")){
                object v=key==null?null:key.GetValue(name);
                return v is int ? (int)v : 0;
            }
        }
        static void SetRegFlag(string name,int? value){
            using(var key=Registry.CurrentUser.CreateSubKey(@"Software\LinuxCoreX")){
                if(value.HasValue) key.SetValue(name,value.Value,RegistryValueKind.DWord);
                else key.DeleteValue(name,false);
            }
        }
        async void AutoSetupEnvironment(bool autoTriggered){
            if(busy)return;
            try{
                bool pendingReboot=ReadRegFlag("AutoSetupPendingReboot")==1;
                if(autoTriggered){
                    if(ReadRegFlag("AutoSetupDeclined")==1 && !pendingReboot){
                        nav.SelectedItem="Distributions";
                        output.Text="No WSL 2 Linux distribution is registered yet.\r\nClick \"Auto-setup environment\" above to automatically configure WSL 2, balanced memory limits, Debian Linux, and core tools inside:\r\n"+Platform.StorageRoot;
                        return;
                    }
                }else{
                    SetRegFlag("AutoSetupDeclined",null);
                }
                nav.SelectedItem="Distributions";
                bool setupComplete=false;
                await ShowResult("Automatic workstation setup",async()=>{
                    var log=new StringBuilder();
                    Action<string> step=msg=>{log.AppendLine(msg);AppendProgress(msg);};

                    Platform.EnsureStorageDirs();
                    string vtx=Platform.WmiValue("SELECT VirtualizationFirmwareEnabled FROM Win32_Processor","VirtualizationFirmwareEnabled");
                    string hv=Platform.WmiValue("SELECT HypervisorPresent FROM Win32_ComputerSystem","HypervisorPresent");
                    step("[1/5] Storage root ready: "+Platform.StorageRoot+" (Hypervisor="+hv+", FirmwareVTx="+vtx+")");
                    if(vtx.Equals("False",StringComparison.OrdinalIgnoreCase) && !hv.Equals("True",StringComparison.OrdinalIgnoreCase)){
                        step("[Stopped] Hardware virtualization (Intel VT-x / AMD-V) is disabled in BIOS/UEFI.");
                        step("Enable virtualization in firmware settings, restart Windows, then click \"Auto-setup environment\".");
                        return log.ToString();
                    }

                    var statusRep=await Platform.Capture("status");
                    bool wslReady=statusRep.Code==0 && hv.Equals("True",StringComparison.OrdinalIgnoreCase);
                    if(!wslReady){
                        if(pendingReboot){
                            SetRegFlag("AutoSetupPendingReboot",null);
                            step("[Stopped] Windows still reports WSL 2 / Hypervisor is inactive after restart.");
                            step("Verify Virtual Machine Platform is enabled and virtualization is on in BIOS, then click \"Auto-setup environment\".");
                            return log.ToString();
                        }
                        step("[2/5] Enabling WSL 2 prerequisites via Windows (administrator approval may appear)...");
                        int code;
                        try{
                            code=await Task.Run(()=>Platform.RunElevated(Path.Combine(Platform.SystemDir,"wsl.exe"),"--install --no-distribution"));
                        }catch(Win32Exception ex){
                            if(ex.NativeErrorCode==1223){
                                SetRegFlag("AutoSetupDeclined",1);
                                step("[Paused] Administrator approval was canceled. Click \"Auto-setup environment\" whenever you are ready.");
                                return log.ToString();
                            }
                            step("[Stopped] Could not start WSL prerequisite installer: "+ex.Message);
                            return log.ToString();
                        }
                        var afterRep=await Platform.Capture("status");
                        string hvAfter=Platform.WmiValue("SELECT HypervisorPresent FROM Win32_ComputerSystem","HypervisorPresent");
                        if(code==3010 || afterRep.Code!=0 || !hvAfter.Equals("True",StringComparison.OrdinalIgnoreCase)){
                            SetRegFlag("AutoSetupPendingReboot",1);
                            SetRegFlag("AutoSetupDeclined",null);
                            step("[Restart required] Windows configured WSL 2 prerequisites (code "+code+").");
                            step("Restart your computer, then open LinuxCore X again — setup will resume automatically.");
                            if(!IsDisposed) BeginInvoke((Action)(()=>MessageBox.Show(this,"Windows enabled WSL 2 prerequisites and needs a restart to activate virtualization.\r\n\r\nRestart Windows and open LinuxCore X again — Debian Linux setup will resume automatically.","LinuxCore X Setup",MessageBoxButtons.OK,MessageBoxIcon.Information)));
                            return log.ToString();
                        }
                    }
                    SetRegFlag("AutoSetupPendingReboot",null);
                    SetRegFlag("AutoSetupDeclined",null);
                    step("[2/5] WSL 2 platform is active.");

                    string wslCfg=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".wslconfig");
                    bool appliedNewProfile=false;
                    if(!File.Exists(wslCfg)){
                        var profRep=await Platform.Capture("profile","apply","balanced",Path.Combine(Platform.WslDir,"swap.vhdx"));
                        appliedNewProfile=profRep.Code==0;
                        step(appliedNewProfile
                            ? "[3/5] Configured Balanced .wslconfig memory cap & swap in "+Platform.WslDir+"."
                            : "[3/5] Skipped .wslconfig setup: "+profRep.Error);
                    }else{
                        step("[3/5] Preserved existing user .wslconfig.");
                    }

                    string target=Platform.Distributions().Where(kv=>kv.Value==2).Select(kv=>kv.Key).FirstOrDefault();
                    if(target==null){
                        string dest=Path.Combine(Platform.WslDir,"Debian");
                        step("[4/5] Downloading and registering Debian (WSL 2) into "+dest+"...");
                        var inst=await Platform.Capture("install","Debian",dest);
                        var updated=Platform.Distributions();
                        target=updated.ContainsKey("Debian")&&updated["Debian"]==2?"Debian":updated.Where(kv=>kv.Value==2).Select(kv=>kv.Key).FirstOrDefault();
                        if(target==null){
                            step("[Stopped] Debian installation did not complete (Exit code "+inst.Code+").");
                            if(!String.IsNullOrWhiteSpace(inst.Output)) step(inst.Output.Trim());
                            if(!String.IsNullOrWhiteSpace(inst.Error)) step(inst.Error.Trim());
                            step("Check internet access (or restart Windows if WSL was just enabled), then click \"Auto-setup environment\".");
                            return log.ToString();
                        }
                    }
                    step("[4/5] Linux distribution ready: "+target);

                    step("[5/5] Installing essential Linux utilities (curl, ip, ping, openssl, WSLg/audio tools, Podman + Alpine practice image)...");
                    var bootRep=await Platform.CaptureTimeout(600000,"exec",target,"sh","-c",Asset("bootstrap.sh"));
                    if(!String.IsNullOrWhiteSpace(bootRep.Output)) step(bootRep.Output.Trim());
                    if(bootRep.Code!=0 && !String.IsNullOrWhiteSpace(bootRep.Error)) step("[Notice] Optional package setup finished with code "+bootRep.Code+": "+bootRep.Error.Trim());

                    if(appliedNewProfile){
                        step("Applying memory and swap configuration via wsl --shutdown...");
                        await Platform.Capture("shutdown");
                    }
                    step("Workstation setup complete! Launching Linux Terminal...");
                    setupComplete=true;
                    return log.ToString();
                });

                if(!IsDisposed){
                    Safe(RefreshGuests);
                    if(setupComplete && guest.SelectedItem!=null){
                        nav.SelectedItem="Terminal";
                        terminalHost.EnsureDefaultShell(DistroOrNull);
                    }
                }
            }catch(Exception ex){
                if(!IsDisposed){ output.Text="Automatic setup failed: "+ex.Message; context.Text="Setup failed"; }
            }
        }
    }
}
