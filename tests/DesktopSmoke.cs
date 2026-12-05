using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CoreX;

internal static class DesktopSmoke {
    static T Find<T>(Control root,Func<T,bool> predicate) where T:Control {
        foreach(Control c in root.Controls) {
            var typed=c as T;
            if(typed!=null && predicate(typed))return typed;
            var found=Find(c,predicate);if(found!=null)return found;
        }
        return null;
    }
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);}
    [STAThread] static int Main(string[] args){
        Application.EnableVisualStyles();
        try {
            using(var f=new Workstation()){
                f.ShowInTaskbar=false; f.StartPosition=FormStartPosition.Manual;f.Left=-15000;f.Show();Application.DoEvents();
                var nav=Find<ListBox>(f,x=>true);var output=Find<RichTextBox>(f,x=>true);var guests=Find<ComboBox>(f,x=>true);
                Check(nav.Items.Count>=21,"workspace navigation");
                for(int i=0;i<nav.Items.Count;i++){nav.SelectedIndex=i;Application.DoEvents();Check(Find<Button>(f,x=>x.Text!="Refresh"&&x.Text!="Theme")!=null,nav.SelectedItem+" actions");}
                nav.SelectedItem="Distributions";Application.DoEvents();
                Check(Find<Button>(f,b=>b.Text=="Auto-setup environment")!=null,"auto-setup action");
                Check(typeof(Workstation).Assembly.GetManifestResourceStream("bootstrap.sh")!=null,"bootstrap script resource");
                Check(!String.IsNullOrEmpty(Platform.WmiValue("SELECT HypervisorPresent FROM Win32_ComputerSystem","HypervisorPresent")),"wmi hypervisor query");
                nav.SelectedItem="Settings";Find<Button>(f,b=>b.Text=="WSL version").PerformClick();WaitFor(f,()=>nav.Enabled);
                Check(output.Text.Contains("Exit code")||output.Text.Contains("Cannot launch"),"backend result displayed");
                Find<Button>(f,b=>b.Text=="Storage locations").PerformClick();
                Check(output.Text.Contains("Active storage root :"),"storage locations view");
                nav.SelectedItem="Compatibility";Find<Button>(f,b=>b.Text=="Assess compatibility").PerformClick();WaitFor(f,()=>nav.Enabled);
                Check(output.Text.Contains("LinuxCore X Compatibility Assessment"),"compatibility dashboard");
                if(args.Length>0){
                    guests.SelectedItem=args[0];Check(Convert.ToString(guests.SelectedItem)==args[0],"selected guest");
                    nav.SelectedItem="Distributions";
                    var cmdBox=Find<TextBox>(f,x=>x.AccessibleName=="Quick Linux command");
                    Check(cmdBox!=null,"quick command bar");
                    cmdBox.Text="uname -srm";
                    Find<Button>(f,b=>b.Text=="Run").PerformClick();WaitFor(f,()=>nav.Enabled);
                    Check(output.Text.Contains("Linux ")&&output.Text.Contains("Exit code 0"),"quick command execution");

                    nav.SelectedItem="Terminal";Application.DoEvents();
                    var term=Find<TerminalControl>(f,x=>true);
                    Check(term!=null,"embedded ConPTY terminal");
                    WaitFor(f,()=>term.IsRunning);
                    Thread.Sleep(400);Application.DoEvents();
                    term.SendText("echo LCX_EMBEDDED_PTY_OK; stty size\r");
                    WaitFor(f,()=>term.GetVisibleText().Contains("LCX_EMBEDDED_PTY_OK"));
                    Check(true,"live embedded ConPTY shell command");
                    term.SendText("echo SLEEP_START; sleep 20\r");
                    WaitFor(f,()=>term.GetVisibleText().Contains("SLEEP_START"));
                    Thread.Sleep(250);Application.DoEvents();
                    term.SendText("\x03");
                    Thread.Sleep(250);Application.DoEvents();
                    term.SendText("echo LCX_SIGINT=$?\r");
                    WaitFor(f,()=>term.GetVisibleText().Contains("LCX_SIGINT=130"));
                    Check(true,"embedded ConPTY Ctrl+C signal");
                    term.SendText("exit\r");

                    nav.SelectedItem="Compatibility";Find<Button>(f,b=>b.Text=="Assess compatibility").PerformClick();WaitFor(f,()=>nav.Enabled);
                    Check(output.Text.Contains("[Fully supported]"),"live guest compatibility assessment");
                    using(var fm=new FileManager(args[0],true)){
                        fm.ShowInTaskbar=false;fm.StartPosition=FormStartPosition.Manual;fm.Left=-15000;fm.Show();
                        var lists=new System.Collections.Generic.List<ListView>();
                        Collect(fm,lists);
                        WaitFor(fm,()=>lists.Count==2 && lists[1].Items.Count>0);
                        Check(lists[1].Items.Cast<ListViewItem>().Any(it=>it.Text=="etc"||it.Text=="usr"),"dual-pane Linux directory listing");
                        fm.Close();
                    }
                }
                nav.SelectedItem="Hardware";Find<Button>(f,b=>b.Text=="Host compute").PerformClick();WaitFor(f,()=>nav.Enabled);
                Check(output.Text.Contains("NumberOfCores    ")&&output.Text.Contains("TotalPhysicalMemory    "),"live Windows inventory");
                using(var editor=new ScriptPad("test",true)){editor.ShowInTaskbar=false;editor.Left=-15000;editor.Show();Application.DoEvents();Check(Find<RichTextBox>(editor,x=>true)!=null,"script editor with gutter");editor.Close();}
                using(var lab=new PracticeLab("test","",true)){lab.ShowInTaskbar=false;lab.Left=-15000;lab.Show();Application.DoEvents();var inc=Find<ListBox>(lab,x=>true);Check(inc!=null && inc.Items.Count==10,"practice lab incidents");lab.Close();}
                output.Text=Platform.DecodeOutput(System.Text.Encoding.Unicode.GetBytes("Invalid option"))+"\r\n"+Platform.DecodeOutput(System.Text.Encoding.UTF8.GetBytes("Bad\0Line"))+"\r\nExit code 1";
                Check(output.Text.Contains("Invalid option")&&output.Text.Contains("BadLine")&&output.Text.Contains("Exit code 1"),"utf16 rich-text decode");
                f.Close();
            }return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
    static void Collect<T>(Control root,System.Collections.Generic.List<T> acc) where T:Control {
        foreach(Control c in root.Controls){var t=c as T;if(t!=null)acc.Add(t);Collect(c,acc);}
    }
    static void WaitFor(Form f,Func<bool> done){var timer=Stopwatch.StartNew();while(!done() && timer.ElapsedMilliseconds<45000){Application.DoEvents();Thread.Sleep(20);}Check(done(),"condition met");}
}
