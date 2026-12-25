using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace Andows {
    internal static partial class Engine {
        static long GuestTime(){
            try{
                string clock=Shell("date +%s.%3N");
                if(Regex.IsMatch(clock,@"^\d{10}\.\d{3}$"))return long.Parse(clock.Replace(".",""));
            }catch(Exception ex){Log("读取安卓时间 "+ex.Message);}
            return 0;
        }
        internal static bool LaunchCrashed(string events,string package,long since,int user){
            if(since<=0)return false;
            // event-log-tags 30039 starts with [User,PID,Process Name,...].
            foreach(Match row in Regex.Matches(events,@"(?m)^\s*(\d{10})\.(\d{3})\s+\d+\s+\d+\s+\w\s+am_crash\s*:\s*\["+user+@",\d+,([^,\r\n]+),")){
                if(row.Groups[3].Value==package && long.Parse(row.Groups[1].Value+row.Groups[2].Value)>=since)return true;
            }
            return false;
        }
        // A Windows video surface appears before Android launches the first activity.
        // Only act on a newly recorded crash in this package's main process.
        static void VerifyLaunch(Entry item,long since,Process screen,int user=0){
            if(since<=0)return;
            for(int i=0;i<3;i++){
                Thread.Sleep(720);
                string events;
                try{events=Shell("logcat -b events -d -t 192 -v epoch -s am_crash",3000);}
                catch(Exception e){Log("启动检查 "+e.Message);return;}
                if(!LaunchCrashed(events,item.Id,since,user))continue;
                Log(Profile+" 启动时崩溃 "+item.Id);
                if(screen!=null && !screen.HasExited)screen.CloseMainWindow();
                throw new Exception("“"+item.Label+"”已安装，但在 "+GuestAndroid+" 中启动时闪退。已保留应用数据。可以尝试应用的其他版本或 x86_64 安装包。");
            }
        }
        static string PrimaryFile {get{return Path.Combine(Data,Profile+".primary");}}
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern bool SetWindowText(IntPtr h,string text);
        internal static bool NativeNavigation(bool primary,bool builtIn,string displays){
            if(!primary)return false;
            if(Regex.IsMatch(displays,@"mNavigationBar=Window\{[^}]*NavigationBar0\b"))return true;
            if(displays.Contains("mDisplayId=0"))return false;
            return builtIn;
        }
        static void AttachControls(Entry item,Process p,bool primary){
            try{
                string displays="";
                if(primary)try{displays=Shell("dumpsys window displays | grep -E 'mDisplayId=0|mNavigationBar='",2500);}catch(Exception e){Log(e.Message);}
                bool native=NativeNavigation(primary,current!=Guest.Core,displays);
                string args="--controls "+item.Key+" "+p.Id+" "+(native?"native":primary?"primary":"app");
                Process.Start(StartInfo(Desktop.Exe,args)).Dispose();
            }catch(Exception e){Log("导航栏 "+e.Message);}
        }
        internal static bool OwnScreen(Entry item,Process p,bool primary){
            current=item.Target;
            if(!IsProcess(p,Screen))return false;
            string file=primary?PrimaryFile:Path.Combine(item.Folder,"window.pid");
            return File.Exists(file) && File.ReadAllText(file)==(primary?WindowToken(p):p.Id.ToString());
        }
        // Only the desktop mirror listens to launcher taps. Input is a package
        // name, never a host command or a path supplied by the Android side.
        internal static Process ListenToHome(Entry item,Process screen){
            current=item.Target;
            if(current!=Guest.Core || !CoreOwned())return null;
            var start=StartInfo(Adb,Device+"shell -T content read --uri content://top.andows.home.windows");
            start.RedirectStandardOutput=true;
            var requests=Process.Start(start);
            requests.OutputDataReceived+=(sender,args)=>{
                if(!Apk.Valid(args.Data) || FactoryApp(args.Data))return;
                try{
                    if(screen.HasExited || !OwnScreen(item,screen,true) || !CoreOwned() || ExitPending())return;
                    string key=Entry.KeyFor(Guest.Core,args.Data);
                    Process.Start(StartInfo(Desktop.Exe,"--from-home "+key)).Dispose();
                }catch(Exception e){Log("桌面启动 "+e.Message);}
            };
            requests.BeginOutputReadLine();
            return requests;
        }
        // Android launches the system launcher, overview and Google account flows on display 0.
        static void OpenPrimary(Entry item,bool launch){
            using(var gate=new Mutex(false,@"Local\Andows.Primary."+Profile)){
                if(!Enter(gate,15000))throw new IOException("安卓主屏正在准备，请稍后重试。");
                try{ShowPrimary(item,launch);}finally{gate.ReleaseMutex();}
            }
        }
        static void ShowPrimary(Entry item,bool launch){
            long since=0;
            if(launch){
                string resolve=Shell("cmd package resolve-activity --brief -a android.intent.action.MAIN -c android.intent.category.LAUNCHER "+item.Id);
                Match name=Regex.Match(resolve,@"(?m)^"+Regex.Escape(item.Id)+@"/[a-zA-Z0-9_.]+(?=\s*$)");
                if(!name.Success)throw new Exception("没有找到可启动的应用入口。");
                since=GuestTime();
                string result=Shell("am start --display 0 -a android.intent.action.MAIN -c android.intent.category.LAUNCHER -n "+name.Value,12000);
                if(result.Contains("Error:")||result.Contains("Exception"))throw new Exception("安卓未能打开 "+item.Label+"。");
            }
            Process screen=null;
            foreach(var p in Instances(Screen)){
                if(OwnScreen(item,p,true) && ScreenHandle(p)!=IntPtr.Zero){screen=p;break;}
            }
            string title=launch?item.Label+" · Andows":"Andows · 安卓桌面";
            if(screen==null){
                int width=Math.Min(510,(int)(System.Windows.SystemParameters.WorkArea.Height*.46));
                bool wide=false;
                if(current==Guest.Core){
                    string display=Shell("dumpsys display | grep mViewports");
                    wide=Regex.IsMatch(display,@"displayId=0,[^}]*orientation=[13]\b");
                    width=WindowControls.DesktopWidth(wide);
                }
                var start=StartInfo(Screen,Device+"--display-id=0 --no-audio "+(launch && item.Game?"":"--prefer-text ")+"--window-title="+Quote(title)+
                    " --window-width="+width+PlaybackOptions(wide,width,launch && item.Game));
                start.EnvironmentVariables["SCRCPY_SERVER_PATH"]=DisplayServer();
#if WIN7
                start.Arguments+=" --hwdec=disabled --render-driver=software";
#endif
                if(launch)Taskbar.Prepare(start,item);
                screen=Process.Start(start);
                try{screen.PriorityClass=ProcessPriorityClass.AboveNormal;}catch(Exception e){Log("窗口优先级 "+e.Message);}
                File.WriteAllText(PrimaryFile,WindowToken(screen));
                for(int i=0;i<160 && !screen.HasExited && ScreenHandle(screen)==IntPtr.Zero;i++){
                    Thread.Sleep(80);screen.Refresh();
                }
                if(screen.HasExited || ScreenHandle(screen)==IntPtr.Zero){
                    if(!screen.HasExited)screen.Kill();
                    throw new Exception("未能连接安卓主屏。请在设置中检查运行环境。");
                }
            }
            var handle=ScreenHandle(screen);
            SetWindowText(handle,title);
            // A reused screen keeps its original controls process. Record the
            // most recent explicit launch independently of that process's args.
            File.WriteAllText(PrimaryFile+".app",launch?item.Id:"");
            if(IsWindowVisible(handle)){
                Desktop.ShowWindowAsync(handle,9);
                Desktop.SetForegroundWindow(handle);
            }
            AttachControls(item,screen,true);
            if(!launch)return;
            try{VerifyLaunch(item,since,null);}
            catch{
                // A failed app on display 0 returns to the launcher. Keep its
                // shared surface usable without advertising the crashed app.
                if(current==Guest.Core && !screen.HasExited)SetWindowText(handle,"Andows · 安卓桌面");
                throw;
            }
            try{item.Link();}catch(Exception ex){Log(ex.Message);}
            Taskbar.Apply(handle,item);
            Desktop.Icon(handle,item.Ico);
        }
        internal static Match AppDisplay(string state,Entry item){
            return Regex.Match(state,@"displayId=([1-9]\d*), uniqueId='virtual:com\.android\.shell,2000,andows\."+Regex.Escape(item.DisplayKey)+",");
        }
        // Some splash activities launch their main activity on display 0.
        // Restore the task (including any open permission dialog) intact.
        internal static string MovedTask(string state,string package,int user){
            if(!Apk.Valid(package) || user<0)return null;
            bool primary=false;
            foreach(string line in state.Split('\n')){
                if(line.StartsWith("Display #")){primary=line.StartsWith("Display #0 ");continue;}
                if(!primary)continue;
                var record=Regex.Match(line,@"^\s*\* Hist +#\d+: ActivityRecord\{[^}]*?\bu"+user+" "+Regex.Escape(package)+@"/[^ ]+ t([1-9]\d*)\b");
                if(record.Success && !line.Contains("finishing"))return record.Groups[1].Value;
            }
            return null;
        }
        static bool RestoreWindowTask(string state,Entry item,Process screen,string display){
            if(current!=Guest.Core || !state.Contains(" "+item.Id+"/"))return false;
            string task=MovedTask(state,item.Id,EntryUser(item));
            if(task==null || screen.HasExited || !OwnScreen(item,screen,false) || !CoreOwned())return false;
            string reply=Shell("am display move-stack "+task+" "+display,5000);
            if(reply!="")return false;
            Log(Profile+" 恢复独立窗口 "+item.DisplayKey+" 屏幕 "+display);
            return true;
        }
        static bool LaunchOnDisplay(Entry item,Process screen,int user,string component){
            for(int i=0;i<65;i++){
                Thread.Sleep(120);
                if(screen.HasExited)return false;
                var match=AppDisplay(Shell("dumpsys display | grep mViewports"),item);
                if(!match.Success)continue;
                string display=match.Groups[1].Value;
                if(screen.HasExited)return false;
                string result=Shell("am start --user "+user+" --display "+display+
                    " -a android.intent.action.MAIN -c android.intent.category.LAUNCHER -n '"+component+"'",12000);
                if(!result.Contains("Starting: Intent") || result.Contains("Error") || result.Contains("Exception"))
                    throw new IOException("Android 未能在独立窗口中启动 "+item.Label+"。");
                Log(Profile+" 独立窗口 "+item.Id+" u"+user+" 屏幕 "+display);
                return true;
            }
            throw new IOException("未能创建独立的 Android 屏幕，请重新打开应用。");
        }
        static string DisplayId(Entry item){
            string state=Shell("dumpsys display | grep mViewports");
            var match=AppDisplay(state,item);
            if(!match.Success)throw new IOException("当前应用屏幕已关闭。");
            return match.Groups[1].Value;
        }
        internal static void Control(Entry item,Process p,bool primary,string action){
            current=item.Target;
            if(!OwnScreen(item,p,primary) || !Owned(3000))throw new IOException("安卓窗口已断开。");
            if(action=="home" || action=="recent"){
                if(current==Guest.Core){
                    ShowCoreHome(action=="recent");
                    if(primary)SetWindowText(p.MainWindowHandle,action=="recent"?"Andows · 最近任务":"Andows · 安卓桌面");
                    else OpenPrimary(new Entry(Entry.KeyFor(Guest.Core,"top.andows.home")),false);
                    return;
                }
                Shell("input -d 0 keyevent "+(action=="home"?3:187));
                if(!primary)OpenPrimary(item,false);
                return;
            }
            string id=primary?"0":DisplayId(item);
            if(action=="back"){Shell("input -d "+id+" keyevent 4");return;}
            if(action!="rotate" && action!="auto")throw new ArgumentException("未知操作");
            bool auto=action=="auto";
            string display=" -d "+id+" ";
            var orientation=Regex.Match(Shell("dumpsys display | grep mViewports"),@"displayId="+id+@",[^}]*orientation=(\d)");
            string rotation=orientation.Success && (int.Parse(orientation.Groups[1].Value)%2)==1?"0":"1";
            string command=current==Guest.Play32?
                "wm set-fix-to-user-rotation"+display+(auto?"disabled":"enabled")+"; wm set-user-rotation "+(auto?"free":"lock")+display+(auto?"":rotation):
                "wm fixed-to-user-rotation"+display+(auto?"default":"enabled")+"; wm user-rotation"+display+(auto?"free":"lock "+rotation);
            string reply=Shell(command);
            if(Regex.IsMatch(reply,"(?i)error|exception|unknown command"))throw new IOException("安卓未能完成旋转。");
        }
    }
}
