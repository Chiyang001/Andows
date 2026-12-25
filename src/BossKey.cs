using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Forms=System.Windows.Forms;

namespace Andows {
    // The launcher can run without a VM, and the tray can outlive the launcher.
    // Windows gives the shortcut to one message window at a time.
    internal sealed class BossKey : Forms.NativeWindow, IDisposable {
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window,int id);
        const int HotKey=1;
        readonly Forms.Timer timer=new Forms.Timer{Interval=1000};
        static readonly string registered=Engine.SessionName("BossKey");
        EventWaitHandle owner;

        internal BossKey(){
            CreateHandle(new Forms.CreateParams{Parent=new IntPtr(-3)}); // HWND_MESSAGE
            timer.Tick+=delegate{Refresh();};
            Refresh();
            timer.Start();
        }
        internal static bool Active {
            get{
                EventWaitHandle signal;
                if(!EventWaitHandle.TryOpenExisting(registered,out signal))return false;
                signal.Dispose();
                return true;
            }
        }
        internal void Refresh(){
            if(!Engine.BossKeyEnabled){Release();return;}
            if(owner!=null || Active)return;
            // MOD_NOREPEAT prevents a long keypress from immediately unhiding.
            if(RegisterHotKey(Handle,HotKey,0x4000|1|2,'H'))
                owner=new EventWaitHandle(false,EventResetMode.ManualReset,registered);
        }
        protected override void WndProc(ref Forms.Message message){
            if(message.Msg==0x0312 && message.WParam==(IntPtr)HotKey && owner!=null){
                if(Engine.BossKeyEnabled)Engine.ToggleWindows();
                return;
            }
            base.WndProc(ref message);
        }
        void Release(){
            if(owner==null)return;
            UnregisterHotKey(Handle,HotKey);
            owner.Dispose();owner=null;
            Engine.RestoreWindows();
        }
        public void Dispose(){
            timer.Dispose();
            Release();
            DestroyHandle();
        }
    }

    internal static partial class Engine {
        static string BossKeyFile {get{return Path.Combine(Data,"enable-boss-key");}}
        internal static bool BossKeyEnabled {
            get{return File.Exists(BossKeyFile);}
            set{WritePreference(BossKeyFile,value);}
        }
        // A property dies with its HWND, unlike a persisted numeric handle. The
        // tray can restore windows hidden by the launcher and vice versa.
        static string HiddenMark {get{return SessionName("Hidden");}}
        delegate bool WindowCallback(IntPtr window,IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumWindows(WindowCallback callback,IntPtr data);
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr window,out int pid);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window,int command);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowTextLength(IntPtr window);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool SetProp(IntPtr window,string key,IntPtr value);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetProp(IntPtr window,string key);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr RemoveProp(IntPtr window,string key);

        static HashSet<int> WindowProcesses(string path){
            var ids=new HashSet<int>();
            foreach(var process in Instances(path))using(process)ids.Add(process.Id);
            return ids;
        }
        // MainWindowHandle ignores hidden windows. A keypress between the
        // first frame and attaching controls must not trigger a second launch.
        internal static IntPtr ScreenHandle(Process screen){
            var handle=screen.MainWindowHandle;
            if(handle!=IntPtr.Zero)return handle;
            string mark=HiddenMark;
            EnumWindows((window,data)=>{
                int pid;
                GetWindowThreadProcessId(window,out pid);
                if(pid!=screen.Id || GetProp(window,mark)==IntPtr.Zero)return true;
                handle=window;
                return false;
            },IntPtr.Zero);
            return handle;
        }
        internal static void ToggleWindows(){
            if(RestoreWindows())return;
            string mark=HiddenMark;
            var launcher=WindowProcesses(Desktop.Exe);
            var screens=WindowProcesses(Screen);
            var active=GetForegroundWindow();
            EnumWindows((window,data)=>{
                int pid;
                GetWindowThreadProcessId(window,out pid);
                if(!launcher.Contains(pid) && !screens.Contains(pid))return true;
                if(!IsWindowVisible(window) || GetWindowTextLength(window)==0)return true;
                // Sidebar, navigation and shade already follow the host visibility.
                var parent=GetWindow(window,4); // GW_OWNER
                int parentPid;
                if(parent!=IntPtr.Zero && GetWindowThreadProcessId(parent,out parentPid)!=0 && screens.Contains(parentPid))return true;
                if(SetProp(window,mark,(IntPtr)(window==active?2:1)) && !Desktop.ShowWindowAsync(window,0))
                    RemoveProp(window,mark);
                return true;
            },IntPtr.Zero);
        }
        internal static bool RestoreWindows(){
            string mark=HiddenMark;
            var hidden=new List<IntPtr>();
            EnumWindows((window,data)=>{
                if(GetProp(window,mark)!=IntPtr.Zero)hidden.Add(window);
                return true;
            },IntPtr.Zero);
            if(hidden.Count==0)return false;
            var ours=WindowProcesses(Desktop.Exe);
            ours.UnionWith(WindowProcesses(Screen));
            IntPtr active=IntPtr.Zero;
            // Restore owners before owned dialogs. SW_SHOWNA preserves each
            // window's minimized or maximized state without stealing focus.
            hidden.Reverse();
            foreach(var window in hidden){
                int pid;
                GetWindowThreadProcessId(window,out pid);
                if(!ours.Contains(pid))continue;
                var previous=RemoveProp(window,mark);
                if(previous==IntPtr.Zero)continue;
                Desktop.ShowWindowAsync(window,8);
                if(previous==(IntPtr)2)active=window;
            }
            if(active!=IntPtr.Zero)Desktop.SetForegroundWindow(active);
            return true;
        }
    }
}
