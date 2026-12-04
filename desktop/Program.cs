using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Reflection;
[assembly: AssemblyTitle("LinuxCore X")]
[assembly: AssemblyProduct("LinuxCore X")]
[assembly: AssemblyCompany("Atharv Hatwar")]
[assembly: AssemblyVersion("0.1.0.0")]
[assembly: AssemblyCopyright("Copyright 2026 Atharv Hatwar")]
namespace CoreX {
    internal static class Program {
        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [STAThread] static void Main() {
            SetProcessDpiAwarenessContext(new IntPtr(-4));
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Workstation());
        }
    }

    internal static class Dialogs {
        public static string Input(IWin32Window parent,string title,string caption,string initial) {
            using(var dialog=new Form {Text=title, StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,
                MinimizeBox=false,MaximizeBox=false,AutoScaleMode=AutoScaleMode.Font,ClientSize=new Size(470,145),Font=new Font("Segoe UI",10)}) {
                var label=new Label {Left=18,Top=14,Width=435,Height=40,Text=caption};
                var field=new TextBox {Left=18,Top=56,Width=435,Text=initial};
                var ok=new Button {Left=260,Top=100,Width=90,Text="Continue",DialogResult=DialogResult.OK};
                var cancel=new Button {Left=360,Top=100,Width=90,Text="Cancel",DialogResult=DialogResult.Cancel};
                dialog.Controls.AddRange(new Control[]{label,field,ok,cancel});
                dialog.AcceptButton=ok; dialog.CancelButton=cancel;
                dialog.Shown+=(s,e)=>{field.Focus();field.SelectAll();};
                return dialog.ShowDialog(parent)==DialogResult.OK ? field.Text.Trim() : null;
            }
        }
    }
}
