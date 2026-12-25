using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Andows {
    internal static partial class Engine {
        internal static string SessionName(string action){return @"Local\Andows."+action+"."+FolderKey(Data);}
        static string Changed {get{return SessionName("ActivityChanged");}}
        [StructLayout(LayoutKind.Sequential)]
        struct PowerState { public uint Version,ControlMask,StateMask; }
        [DllImport("kernel32.dll",SetLastError=true)]
        static extern bool SetProcessInformation(IntPtr process,int kind,ref PowerState info,int size);
        // EcoQoS is a scheduling hint. Never suspend the VM, its network or ADB.
        static void Power(bool idle){
            foreach(var process in Instances(Machine)){
                using(process)try{
                    var priority=idle?ProcessPriorityClass.BelowNormal:ProcessPriorityClass.AboveNormal;
                    if(process.PriorityClass!=priority)process.PriorityClass=priority;
#if !WIN7
                    var state=new PowerState{Version=1,ControlMask=1u,StateMask=idle?1u:0u};
                    SetProcessInformation(process.Handle,4,ref state,Marshal.SizeOf(state));
#endif
                }catch(Exception e){Log("调度 "+e.Message);}
            }
        }
        static void NotifyGuard(){
            EventWaitHandle signal;
            if(EventWaitHandle.TryOpenExisting(Changed,out signal)){
                using(signal)signal.Set();
                RequestShare();
            }else if(Running)Process.Start(StartInfo(Desktop.Exe,"--guard")).Dispose();
        }
        static void UpgradeShortcuts(){
            var running=Instances(Screen);
            foreach(var item in Entry.All()){
                try{
                    if(item.FactoryEntry){
                        if(Desktop.Owns(item.Shortcut,item.Key))File.Delete(item.Shortcut);
                        continue;
                    }
                    if(Desktop.Owns(item.Shortcut,item.Key))Taskbar.Stamp(item);
                    string file=Path.Combine(item.Folder,"window.pid");
                    int pid;
                    if(!File.Exists(file)||!Int32.TryParse(File.ReadAllText(file),out pid))continue;
                    foreach(var p in running){
                        if(p.Id!=pid||p.MainWindowTitle!=item.Label||p.MainWindowHandle==IntPtr.Zero)continue;
                        if(!File.Exists(Path.Combine(item.Folder,"scrcpy.png")) || Taskbar.WindowProperty(p.MainWindowHandle,5)!=Taskbar.Identity(item.Key)){
                            Desktop.Icon(p.MainWindowHandle,item.Ico);
                            Taskbar.Apply(p.MainWindowHandle,item);
                        }
                    }
                }catch(Exception e){Log("更新快捷方式 "+e.Message);}
            }
        }
        public static void Guard(){
            using(var g=new Mutex(false,SessionName("Idle"))){
                if(!Enter(g,0))return;
                try{
                    using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,Changed))
                    using(var tray=new Tray()){
                        var monitor=Task.Run(()=>MonitorDevices(signal));
                        tray.Run(monitor);
                        signal.Set();
                        monitor.Wait(2000);
                    }
                }finally{g.ReleaseMutex();}
            }
        }
        static void MonitorDevices(EventWaitHandle signal){
            Task.Run((Action)UpgradeShortcuts);
            Task.Run((Action)ShareLoop);
            bool idle=false,active=false;
            Task optimization=null;
            while(Running){
                var screens=Instances(Screen);
                if(screens.Length>0){
                    active=true;
                    if(idle)Power(false);
                    idle=false;
                    if(CoreEdition){
                        current=Guest.Core;
                        try{CheckWindows(screens);}catch(Exception e){Log(e.Message);}
                    }
                    foreach(var guest in Guests){
                        current=guest;
                        if(!File.Exists(Path.Combine(Avd,Profile+".ini")))continue;
                        try{CheckWindows(screens);}catch(Exception e){Log(e.Message);}
                    }
                    signal.WaitOne(2200);
                    continue;
                }
                if(active){Touch();active=false;observed.Clear();empty.Clear();rates.Clear();RequestShare();}
                int wait=30000;
                using(var gate=new Mutex(false,@"Local\Andows.Operation")){
                    if(!Enter(gate,0)){idle=false;signal.WaitOne(1000);continue;}
                    try{
                        if(Instances(Screen).Length>0)continue;
                        if(!idle){Power(true);idle=true;Log("后台节能待命");}
                        if(DateTime.UtcNow-File.GetLastWriteTimeUtc(Used)>=IdleDelay)wait=60000;
                    }finally{gate.ReleaseMutex();}
                }
                if(wait==60000 && (optimization==null || optimization.IsCompleted)){
                    optimization=Task.Run(delegate{
                        try{OptimizeIdle();}catch(Exception e){Log("空闲优化 "+e.Message);}
                    });
                }
                // Idle waits are interruptible. No periodic Android shell or logcat queries.
                if(signal.WaitOne(wait))idle=false;
            }
        }
    }
}
