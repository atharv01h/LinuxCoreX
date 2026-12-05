using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CoreX {
    internal sealed partial class Workstation : Form {
        readonly ComboBox guest=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill,AccessibleName="WSL 2 distribution"};
        readonly ListBox nav=new ListBox {Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,IntegralHeight=false,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=33,AccessibleName="Workspaces"};
        readonly TextBox filter=new TextBox {Dock=DockStyle.Fill,AccessibleName="Filter workspaces"};
        readonly Label title=new Label {AutoSize=true,Font=new Font("Segoe UI Semibold",20)};
        readonly Label detail=new Label {AutoSize=true,MaximumSize=new Size(760,0)};
        readonly Label context=new Label {AutoSize=true};
        readonly FlowLayoutPanel actions=new FlowLayoutPanel {Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(0,3,0,3)};
        readonly TextBox quickCmd=new TextBox {Dock=DockStyle.Fill,AccessibleName="Quick Linux command"};
        readonly RichTextBox output=new RichTextBox {Dock=DockStyle.Fill,ReadOnly=true,WordWrap=false,DetectUrls=false,BorderStyle=BorderStyle.FixedSingle,Font=new Font("Consolas",10),AccessibleName="Command and result"};
        readonly string[] pages={"Terminal","Distributions","Applications","Network","Files","Script editor","Processes","Services","Packages","System logs","Hardware","Audio","Storage","Remote SSH","Servers","Containers","Practice lab","Resources","Virtual machine","Compatibility","Settings"};
        readonly TableLayoutPanel root=new TableLayoutPanel(), side=new TableLayoutPanel(), body=new TableLayoutPanel(), diagPane=new TableLayoutPanel();
        readonly Panel workspaceHost=new Panel {Dock=DockStyle.Fill};
        readonly TerminalHost terminalHost;
        readonly Label brand=new Label {Text="LinuxCore X",AutoSize=true,Font=new Font("Segoe UI Semibold",19)};
        bool dark,busy;

        string Distro {get {if(guest.SelectedItem==null) throw new InvalidOperationException("Select an installed WSL 2 distribution. Use Distributions to install or restore one.");return guest.SelectedItem.ToString();}}
        string DistroOrNull {get {return guest.SelectedItem==null?null:guest.SelectedItem.ToString();}}
        public Workstation() {
            Text="LinuxCore X"; MinimumSize=new Size(880,600); Size=new Size(1160,780); StartPosition=FormStartPosition.CenterScreen;
            AutoScaleMode=AutoScaleMode.Font; Font=new Font("Segoe UI",10); KeyPreview=true;
            using(var prefs=Registry.CurrentUser.OpenSubKey(@"Software\LinuxCoreX")) dark=prefs==null || !Object.Equals(prefs.GetValue("Theme"),"Light");
            terminalHost=new TerminalHost(()=>DistroOrNull,dark);

            root.Dock=DockStyle.Fill;root.ColumnCount=2;root.RowCount=1;root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,200));root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));Controls.Add(root);
            side.Dock=DockStyle.Fill;side.Padding=new Padding(14,16,12,12);side.RowCount=4;side.ColumnCount=1;
            side.RowStyles.Add(new RowStyle(SizeType.Absolute,48));side.RowStyles.Add(new RowStyle(SizeType.Absolute,22));side.RowStyles.Add(new RowStyle(SizeType.Absolute,36));side.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            side.Controls.Add(brand,0,0);side.Controls.Add(new Label{Text="Find workspace (Ctrl+K)",AutoSize=true},0,1);side.Controls.Add(filter,0,2);side.Controls.Add(nav,0,3);root.Controls.Add(side,0,0);

            body.Dock=DockStyle.Fill;body.Padding=new Padding(20,14,20,12);body.ColumnCount=1;body.RowCount=3;
            body.RowStyles.Add(new RowStyle(SizeType.Absolute,38));body.RowStyles.Add(new RowStyle(SizeType.Percent,100));body.RowStyles.Add(new RowStyle(SizeType.Absolute,26));

            var tools=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=4,RowCount=1};
            tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,58));tools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,96));tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,96));
            tools.Controls.Add(new Label{Text="WSL 2",AutoSize=true,Anchor=AnchorStyles.Left},0,0);tools.Controls.Add(guest,1,0);
            tools.Controls.Add(ButtonFor("Refresh",RefreshGuests),2,0);
            tools.Controls.Add(ButtonFor("Theme",ToggleTheme),3,0);

            diagPane.Dock=DockStyle.Fill;diagPane.ColumnCount=1;diagPane.RowCount=6;
            foreach(var h in new[]{42,46,125,36,24}) diagPane.RowStyles.Add(new RowStyle(SizeType.Absolute,h));
            diagPane.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var cmdBar=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=3,RowCount=1};
            cmdBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,125));cmdBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));cmdBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,88));
            cmdBar.Controls.Add(new Label{Text="Quick command:",AutoSize=true,Anchor=AnchorStyles.Left},0,0);
            cmdBar.Controls.Add(quickCmd,1,0);
            cmdBar.Controls.Add(ButtonFor("Run",RunQuickCommand),2,0);
            quickCmd.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Safe(RunQuickCommand);}};
            diagPane.Controls.Add(title,0,0);diagPane.Controls.Add(detail,0,1);diagPane.Controls.Add(actions,0,2);
            diagPane.Controls.Add(cmdBar,0,3);diagPane.Controls.Add(new Label{Text="Command and result",AutoSize=true,Font=new Font(Font,FontStyle.Bold)},0,4);
            diagPane.Controls.Add(output,0,5);

            workspaceHost.Controls.Add(diagPane);
            workspaceHost.Controls.Add(terminalHost);
            body.Controls.Add(tools,0,0);body.Controls.Add(workspaceHost,0,1);body.Controls.Add(context,0,2);
            root.Controls.Add(body,1,0);

            nav.DrawItem+=(s,e)=>{if(e.Index<0)return;bool on=(e.State&DrawItemState.Selected)!=0;
                using(var brush=new SolidBrush(on ? Color.FromArgb(36,86,95) : side.BackColor))e.Graphics.FillRectangle(brush,e.Bounds);
                TextRenderer.DrawText(e.Graphics,nav.Items[e.Index].ToString(),Font,new Rectangle(e.Bounds.X+8,e.Bounds.Y,e.Bounds.Width-8,e.Bounds.Height),on ? Color.White : side.ForeColor,TextFormatFlags.VerticalCenter|TextFormatFlags.Left);
                if((e.State&DrawItemState.Focus)!=0)e.DrawFocusRectangle();};
            nav.SelectedIndexChanged+=(s,e)=>ShowPage();
            filter.TextChanged+=(s,e)=>FilterPages();
            guest.SelectedIndexChanged+=(s,e)=>{if(!busy) Status();};
            KeyDown+=(s,e)=>{
                bool inTerm=terminalHost.Visible && terminalHost.ContainsFocus;
                if(e.Control&&e.KeyCode==Keys.K&&!inTerm){filter.Focus();filter.SelectAll();e.SuppressKeyPress=true;}
                else if(e.Control&&e.KeyCode==Keys.T){Safe(()=>OpenShellSession());e.SuppressKeyPress=true;}
                else if(e.KeyCode==Keys.F5&&!inTerm){Safe(RefreshGuests);e.SuppressKeyPress=true;}
            };
            Platform.TerminalLauncher=(t,a)=>{if(!IsDisposed)BeginInvoke((Action)(()=>SessionWithTitle(t,a)));};
            FormClosed+=(s,e)=>{Platform.TerminalLauncher=null;terminalHost.Dispose();};
            ApplyTheme();FilterPages();Safe(RefreshGuests);
            Shown+=(s,e)=>{
                if(guest.SelectedItem!=null) terminalHost.EnsureDefaultShell(DistroOrNull);
                else if(ShowInTaskbar&&Left>-10000) BeginInvoke((Action)(()=>AutoSetupEnvironment(true)));
            };
            output.Text="Select an action above, or type a Linux command in Quick command, or switch to Terminal for full interactive shells.";
        }

        void ToggleTheme(){dark=!dark;using(var prefs=Registry.CurrentUser.CreateSubKey(@"Software\LinuxCoreX"))prefs.SetValue("Theme",dark?"Dark":"Light");ApplyTheme();}
        void RunQuickCommand(){string c=quickCmd.Text.Trim();if(String.IsNullOrEmpty(c))return;GuestReport("sh","-c",c);}
        void FilterPages(){string selected=Convert.ToString(nav.SelectedItem);nav.BeginUpdate();nav.Items.Clear();foreach(var p in pages.Where(x=>x.IndexOf(filter.Text,StringComparison.OrdinalIgnoreCase)>=0))nav.Items.Add(p);nav.EndUpdate();
            if(nav.Items.Count>0)nav.SelectedIndex=Math.Max(0,nav.Items.IndexOf(selected));else {title.Text="No matching workspace";detail.Text="Change the workspace filter.";actions.Controls.Clear();}}
        void Status(){context.Text=guest.SelectedItem==null?"No WSL 2 distribution selected":"Selected environment   ·   WSL 2 / "+guest.SelectedItem+"   ·   Ctrl+T new shell tab";}
        void RefreshGuests(){var previous=Convert.ToString(guest.SelectedItem);var items=Platform.Distributions();guest.Items.Clear();foreach(var item in items)if(item.Value==2)guest.Items.Add(item.Key);
            if(guest.Items.Count>0)guest.SelectedIndex=Math.Max(0,String.IsNullOrEmpty(previous) ? 0 : guest.Items.IndexOf(previous));Status();}
        void ApplyTheme(){BackColor=body.BackColor=diagPane.BackColor=dark?Color.FromArgb(25,30,36):Color.FromArgb(248,249,249);ForeColor=body.ForeColor=diagPane.ForeColor=dark?Color.WhiteSmoke:Color.FromArgb(24,34,40);
            side.BackColor=nav.BackColor=dark?Color.FromArgb(18,23,29):Color.FromArgb(228,234,234);side.ForeColor=nav.ForeColor=ForeColor;
            output.BackColor=quickCmd.BackColor=dark?Color.FromArgb(14,19,24):Color.White;output.ForeColor=quickCmd.ForeColor=dark?Color.FromArgb(202,223,216):ForeColor;
            terminalHost.SetTheme(dark);nav.Invalidate();}
        void Safe(Action fn){try{fn();}catch(Exception ex){output.Text=ex.Message;context.Text="Action failed";}}
        Button ButtonFor(string name,Action action){var b=new Button{Text=name,AutoSize=true,Height=32,AutoSizeMode=AutoSizeMode.GrowAndShrink,Padding=new Padding(8,2,8,2),Margin=new Padding(0,2,6,4),UseVisualStyleBackColor=true,ForeColor=Color.FromArgb(20,35,40)};b.Click+=(s,e)=>Safe(action);return b;}
        void Add(string name,Action fn){actions.Controls.Add(ButtonFor(name,fn));}
        string Ask(string caption,string value=""){return Dialogs.Input(this,title.Text,caption,value);}
        bool Approve(string message){return MessageBox.Show(this,message,title.Text,MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.OK;}
        void OpenShellSession(){
            string d=Distro;
            terminalHost.OpenShell(d);
            nav.SelectedItem="Terminal";
            context.Text="Opened shell in Terminal   ·   "+d;
        }
        void Session(params string[] args){var label=(args[0]=="vm"?"WHPX VM":args.Length>1?args[1]:args[0]);SessionWithTitle(label,args);}
        void SessionWithTitle(string label,params string[] args){
            output.Text="linuxcore "+Platform.Join(args);
            terminalHost.OpenSession(label,args);
            nav.SelectedItem="Terminal";
            context.Text="Running in Terminal   ·   "+label;
        }
        void Interactive(params string[] argv){Session(new[]{"exec",Distro}.Concat(argv).ToArray());}
        void GuestReport(params string[] argv){Run(new[]{"exec",Distro}.Concat(argv).ToArray());}
        async void CaptureTool(string exe,params string[] args){
            string cmd=Path.GetFileName(exe)+" "+Platform.Join(args);
            await ShowResult(cmd,async delegate{return (await Platform.CaptureExe(exe,args)).ToString();});
        }
        async void Run(params string[] args){
            if(busy)return;
            string cmd="linuxcore "+Platform.Join(args);
            await ShowResult(cmd,async delegate {return (await Platform.Capture(args)).ToString();});
            if(!IsDisposed && (args[0]=="install"||args[0]=="restore"||args[0]=="clone"||args[0]=="remove"))Safe(RefreshGuests);
        }
        void AppendProgress(string line){
            if(IsDisposed)return;
            if(InvokeRequired){BeginInvoke((Action)(()=>AppendProgress(line)));return;}
            output.AppendText("\r\n"+line);output.SelectionStart=output.TextLength;output.ScrollToCaret();
        }
        async Task ShowResult(string cmd,Func<Task<string>> work){
            if(busy)return;busy=true;actions.Enabled=false;nav.Enabled=false;guest.Enabled=false;filter.Enabled=false;
            output.Text=cmd+"\r\n";context.Text="Running…";
            try{var result=await work();if(!IsDisposed)output.Text=cmd+"\r\n\r\n"+result;}
            catch(Exception ex){if(!IsDisposed)output.AppendText("\r\n"+ex.Message);}
            finally{busy=false;if(!IsDisposed){actions.Enabled=true;nav.Enabled=true;guest.Enabled=true;filter.Enabled=true;Status();}}
        }
        async void Host(string caption,params string[] queries){await ShowResult(caption,()=>Task.Run(()=>Platform.HostReport("Windows host",queries)));}
        void Probe(string label,params string[] argv){Add(label,()=>GuestReport(argv));}
        void OpenFolder(){var d=Distro;if(d.IndexOfAny(new[]{'\\','/'})>=0)throw new InvalidOperationException("Invalid distribution path.");Process.Start(Platform.StartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),new[]{@"\\wsl.localhost\"+d+@"\"})).Dispose();}
        void ShowPage(){
            var page=nav.SelectedItem as string;if(page==null)return;
            title.Text=page;
            bool isTerm=page=="Terminal";
            terminalHost.Visible=isTerm;
            diagPane.Visible=!isTerm;
            if(isTerm){
                terminalHost.EnsureDefaultShell(DistroOrNull);
                var active=terminalHost.ActiveTerminal();
                if(active!=null)active.Focus();
                return;
            }
            foreach(Control c in actions.Controls.Cast<Control>().ToArray())c.Dispose();
            Configure(page);
        }
    }
}
