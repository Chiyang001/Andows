using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;

namespace Andows {
    // Exactly one icon per running installation, owned by the background guard.
    internal sealed class Tray : IDisposable {
        readonly Forms.NotifyIcon icon;
        readonly Icon mark;
        readonly Forms.ContextMenuStrip menu;
        readonly Forms.Timer timer;
        readonly EventWaitHandle quit;
        readonly Forms.ApplicationContext context;
        readonly BossKey bossKey;
        bool closing;

        internal Tray(){
            Forms.Application.EnableVisualStyles();
            bossKey=new BossKey();
            context=new Forms.ApplicationContext();
            quit=new EventWaitHandle(false,EventResetMode.AutoReset,Engine.SessionName("Quit"));
            using(var stream=typeof(Tray).Assembly.GetManifestResourceStream("Andows.ico"))
                mark=new Icon(stream,32,32);
            menu=new Forms.ContextMenuStrip{ShowImageMargin=false};
            menu.Items.Add("打开 Andows",null,(s,e)=>Open(""));
            menu.Items.Add("启动 Android 桌面",null,(s,e)=>Open("--desktop"));
            menu.Items.Add("隐藏 / 恢复所有窗口",null,(s,e)=>Engine.ToggleWindows());
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("退出 Andows",null,(s,e)=>RequestExit()).ToolTipText="关闭所有 Andows 窗口和后台安卓设备";
            icon=new Forms.NotifyIcon{Icon=mark,Text="Andows · 正在后台运行",ContextMenuStrip=menu,Visible=true};
            icon.MouseDoubleClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)Open("");};
            timer=new Forms.Timer{Interval=300};
        }
        internal static void RequestExit(){
            EventWaitHandle request;
            if(EventWaitHandle.TryOpenExisting(Engine.SessionName("Quit"),out request))
                using(request)request.Set();
        }
        void Open(string args){
            if(closing)return;
            try{
                Engine.RestoreWindows();
                if(args=="" && Engine.ActivateLauncher())return;
                Process.Start(Desktop.Exe,args).Dispose();
            }catch(Exception e){
                Engine.Log("托盘启动 "+e.Message);
                icon.ShowBalloonTip(3000,"Andows","打开窗口失败，请检查安装目录。",Forms.ToolTipIcon.Warning);
            }
        }
        internal void Run(Task monitor){
            timer.Tick+=async (s,e)=>{
                if(closing)return;
                if(quit.WaitOne(0)){
                    closing=true;
                    Engine.RestoreWindows();
                    menu.Enabled=false;
                    icon.Text="Andows · 正在关闭安卓设备";
                    try{
                        await Task.Run((Action)Engine.ExitBackground);
                        context.ExitThread();
                    }catch(Exception err){
                        Engine.Log("后台退出 "+err);
                        icon.Text="Andows · 正在后台运行";
                        icon.ShowBalloonTip(5000,"Andows","关闭未完成。请等待当前操作完成后再次退出。",Forms.ToolTipIcon.Warning);
                        menu.Enabled=true;
                        closing=false;
                    }
                }else if(monitor.IsCompleted)context.ExitThread();
            };
            timer.Start();
            Forms.Application.Run(context);
        }
        public void Dispose(){
            bossKey.Dispose();
            Engine.RestoreWindows();
            icon.Visible=false;
            icon.Dispose();mark.Dispose();menu.Dispose();
            timer.Dispose();quit.Dispose();context.Dispose();
        }
    }

    internal static partial class Engine {
        static int CoreServerPort {get{return 26000+Convert.ToInt32(FolderKey(Data).Substring(0,4),16)%12000;}}
        internal static bool ActivateLauncher(){
            foreach(var p in Instances(Desktop.Exe))using(p){
                if(p.MainWindowTitle!="Andows" || p.MainWindowHandle==IntPtr.Zero)continue;
                Desktop.ShowWindowAsync(p.MainWindowHandle,9);
                Desktop.SetForegroundWindow(p.MainWindowHandle);
                return true;
            }
            return false;
        }
        static bool ExitPending(){
            EventWaitHandle pending;
            if(!EventWaitHandle.TryOpenExisting(SessionName("Closing"),out pending))return false;
            using(pending)return pending.WaitOne(0);
        }
        internal static void ExitBackground(){
            using(var pending=new EventWaitHandle(false,EventResetMode.ManualReset,SessionName("Closing")))
            using(var gate=new Mutex(false,@"Local\Andows.Operation")){
                pending.Set();
                try{
                    if(!Enter(gate,120000))throw new IOException("仍在准备安卓设备。");
                    try{
                        var windows=Instances(Screen);
                        foreach(var p in windows){
                            if(!p.HasExited)p.CloseMainWindow();
                        }
                        foreach(var p in windows)using(p){
                            if(!p.WaitForExit(7000))throw new IOException("应用窗口没有响应。");
                        }
                        Stop();
                        EventWaitHandle close;
                        if(EventWaitHandle.TryOpenExisting(SessionName("CloseWindows"),out close))
                            using(close)close.Set();
                        Log("已退出后台设备和窗口");
                    }finally{gate.ReleaseMutex();}
                }finally{pending.Reset();}
            }
        }
        static void StopAdbServers(){
            // The Android 15 transport gets a private server. The SDK transport may
            // be shared with other devices, so leave it alone when in use.
            foreach(var guest in new[]{Guest.Core,Guest.Standard}){
                int port=guest==Guest.Core?CoreServerPort:5037;
                foreach(var p in Instances(Adb))using(p){
                    if(!OwnListener(port,p.Id))continue;
                    current=guest;
                    if(guest==Guest.Standard && Run(Adb,"devices",4000).Trim()!="List of devices attached")continue;
                    if(!p.HasExited && OwnListener(port,p.Id)){
                        Run(Adb,"kill-server",6000);
                        if(!p.WaitForExit(5000))throw new IOException("设备连接服务未退出。");
                    }
                }
            }
        }
    }
}
