using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;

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
    }
}
