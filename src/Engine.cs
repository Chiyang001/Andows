using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Net.NetworkInformation;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Andows {
    internal static partial class Engine {
#if WIN7
        internal const string DataName="AndowsWin7", Api="33", Android="Android 13";
#else
        internal const string DataName="Andows", Api="34", Android="Android 14";
#endif
        public static readonly string Data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),DataName);
        public static readonly string Root=Path.Combine(Data,"engine");
        public static readonly string Base=AppDomain.CurrentDomain.BaseDirectory;
        public static readonly string LogFile=Path.Combine(Data,"Andows.log");
        static readonly string Adb=Path.Combine(Root,@"screen\adb.exe"), Screen=Path.Combine(Root,@"screen\scrcpy.exe"),
            Emulator=Path.Combine(Root,@"emulator\emulator.exe"), Avd=Path.Combine(Data,"avd"), Used=Path.Combine(Data,"recent"),
            Machine=Path.Combine(Root,@"emulator\qemu\windows-x86_64\qemu-system-x86_64-headless.exe");
        [ThreadStatic] static bool large;
        static int Port {get{return large?5586:5582;}}
        static string Profile {get{return large?"AndowsLarge":"Andows";}}
        static string Device {get{return "-s emulator-"+Port+" ";}}
        const string BridgePath="/data/local/tmp/andows-fast1.jar",
            Bridge="CLASSPATH="+BridgePath+" app_process / top.andows.Bridge ";
        static string Quote(string s){return "\""+s+"\"";}
        public static void Log(string text) {
            try{Directory.CreateDirectory(Data);File.AppendAllText(LogFile,DateTime.Now.ToString("MM-dd HH:mm:ss.fff ")+text+Environment.NewLine);} catch{}
        }
        static ProcessStartInfo StartInfo(string file,string args){
            var si=new ProcessStartInfo(file,args){WorkingDirectory=Path.GetDirectoryName(file),UseShellExecute=false,CreateNoWindow=true};
            si.EnvironmentVariables["ANDROID_SDK_ROOT"]=Root;si.EnvironmentVariables["ANDROID_HOME"]=Root;
            si.EnvironmentVariables["ANDROID_AVD_HOME"]=Avd;si.EnvironmentVariables["ADB"]=Adb;
            si.EnvironmentVariables.Remove("ANDROID_SERIAL");
            si.EnvironmentVariables.Remove("ADB_SERVER_SOCKET");
            si.EnvironmentVariables.Remove("ANDROID_ADB_SERVER_PORT");
            return si;
        }
        public static string Run(string exe,string args,int timeout){
            var s=StartInfo(exe,args);
            s.RedirectStandardOutput=s.RedirectStandardError=true;
            s.StandardOutputEncoding=s.StandardErrorEncoding=Encoding.UTF8;
            using(var p=Process.Start(s)) {
                var output=p.StandardOutput.ReadToEndAsync();
                var err=p.StandardError.ReadToEndAsync();
                if(!p.WaitForExit(timeout)){try{p.Kill();}catch{} throw new Exception("等待响应超时，请稍后重试。");}
                if(!Task.WaitAll(new Task[]{output,err},3000))throw new Exception("安卓服务暂时没有响应。");
                return (output.Result+"\n"+err.Result).Trim();
            }
        }
        static string Cmd(string args,int timeout=6000){return Run(Adb,Device+args,timeout);}
        static string Shell(string cmd,int timeout=6000){return Cmd("shell "+Quote(cmd),timeout);}
        static bool IsProcess(Process p,string path) {
            try{return string.Equals(p.MainModule.FileName,path,StringComparison.OrdinalIgnoreCase);} catch{return false;}
        }
        static Process[] Instances(string path){
            return Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path)).Where(p=>IsProcess(p,path)).ToArray();
        }
        public static bool Running {get {return Instances(Machine).Length!=0;}}
        static bool Owned(int timeout=1500){
            // ADB blocks for two seconds when asked to contact a powered-down guest.
            return Running && IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(x=>x.Port==Port)
                && Regex.IsMatch(Cmd("emu avd name",timeout),"^"+Profile+@"\s+OK");
        }
        static bool Ready(){
            try{return Owned() && Probe()==Health.Ready;}catch{return false;}
        }
        static void Boot(Action<string> status) {
            var sw=Stopwatch.StartNew();
            if(Ready()){Log(Profile+" 常驻就绪 "+sw.ElapsedMilliseconds+" ms");return;}
            status("正在连接安卓环境");
            Provision.Ensure(status);
            string folder=Path.Combine(Avd,Profile+".avd");
            string ini=Path.Combine(Avd,Profile+".ini");
            Directory.CreateDirectory(folder);
            PrepareDevice(folder,ini);
            Run(Adb,"start-server",6000);
            if(Connect(folder,status)==Health.Ready){
                Shell("wm dismiss-keyguard",3000);
                Log(Profile+" 安卓就绪 "+sw.ElapsedMilliseconds+" ms");
                return;
            }
            status("正在准备简体中文环境");
            string push=Cmd("push "+Quote(Path.Combine(Data,"bridge.jar"))+" "+BridgePath+".tmp");
            if(!push.Contains("file pushed"))throw new Exception("安卓组件传输失败，请重新打开。");
            string result=Shell("chmod 444 "+BridgePath+".tmp && mv "+BridgePath+".tmp "+BridgePath+"; settings put global stay_on_while_plugged_in 7; wm dismiss-keyguard; "+Bridge+"locale",15000);
            if(!result.Contains("LOCALE=zh-CN")){Log(result);throw new Exception("未能初始化简体中文环境，请重试。");}
            Log(Profile+" 安卓就绪 "+sw.ElapsedMilliseconds+" ms");
        }

        static void Touch(){File.WriteAllText(Used,"");}
        static readonly Dictionary<int,long> empty=new Dictionary<int,long>();
        static readonly HashSet<string> observed=new HashSet<string>();
        static string WindowState(bool events=false){
            string query="dumpsys activity activities | grep -E '^Display #|Hist  #'; dumpsys display | grep mViewports";
            if(events)query+="; logcat -b events -d -t 128 -v time -s wm_activity_launch_time:I am_anr:I am_crash:I";
            return Shell(query).Replace("\r","");
        }
        // Keep only timestamps, package names and launch times. Never persist raw logcat lines.
        static void ReportEvents(string state,string package){
            foreach(string line in state.Split('\n')){
                if(!line.Contains(","+package) || line.Length<18)continue;
                string tag=line.Contains("wm_activity_launch_time")?"安卓首帧":
                    line.Contains("am_anr")?"安卓无响应":line.Contains("am_crash")?"应用崩溃":null;
                if(tag==null)continue;
                var process=Regex.Match(line,","+Regex.Escape(package)+@"(:[a-zA-Z0-9_.]+)?(?=[,/])");
                if(!process.Success)continue;
                string key=Profile+" "+line.Substring(0,18)+" "+package+process.Groups[1].Value+" "+tag;
                if(!observed.Add(key))continue;
                var duration=Regex.Match(line,@",(\d+)\]$");
                if(tag=="安卓无响应")MarkSlowStart(package,line.Substring(0,18));
                Log(key+(tag=="安卓首帧"&&duration.Success?" "+duration.Groups[1].Value+" ms":""));
            }
        }
        static bool HasContent(string state,string display){
            return Regex.IsMatch(state,@"(?m)^Display #"+display+@" [^\n]*\n[ \t]*\* Hist  #");
        }
        internal static bool CanCloseDisplay(double ageMs,bool hadContent,double emptyMs){
            // A notification can trigger two immediate polls. A virtual screen is also
            // created before startActivity(), particularly noticeable on slow installs.
            return (hadContent || ageMs>=12000) && emptyMs>=2000;
        }
        static void CheckWindows(Process[] screens){
            if(!Owned())return;
            // A virtual display survives the last Activity. Give Android time to attach
            // the first Activity and to hand off between launchers and the main screen.
            var state=WindowState(true);
            if(!state.Contains("Display #0 "))return;
            foreach(var pid in rates.Keys.Where(pid=>!screens.Any(x=>x.Id==pid)).ToArray())rates.Remove(pid);
            foreach(var pid in empty.Keys.Where(pid=>!screens.Any(x=>x.Id==pid)).ToArray())empty.Remove(pid);
            var foreground=GetForegroundWindow();
            bool androidActive=foreground!=IntPtr.Zero && screens.Any(x=>x.MainWindowHandle==foreground);
            var changes=new List<string>();
            foreach(Match match in Regex.Matches(state,@"displayId=(\d+), uniqueId='virtual:com.android.shell,2000,andows\.([A-Za-z0-9_.]+),")){
                string id=match.Groups[2].Value;
                if(!Apk.Valid(id))continue;
                var item=new Entry(id);
                string pidFile=Path.Combine(item.Folder,"window.pid");
                int pid;
                if(!File.Exists(pidFile)||!Int32.TryParse(File.ReadAllText(pidFile),out pid))continue;
                var p=screens.FirstOrDefault(x=>x.Id==pid);
                if(p==null || p.MainWindowTitle!=item.Label)continue;
                ReportEvents(state,id);
                if(HasContent(state,match.Groups[1].Value)){
                    empty.Remove(pid);
                    var change=PaceChange(p,match.Groups[1].Value,androidActive,foreground);
                    if(change!=null)changes.Add(change);
                    continue;
                }
                long since;
                long now=Stopwatch.GetTimestamp();
                if(!empty.TryGetValue(pid,out since)){empty[pid]=now;continue;}
                if(CanCloseDisplay((DateTime.UtcNow-p.StartTime.ToUniversalTime()).TotalMilliseconds,
                    rates.ContainsKey(pid),1000.0*(now-since)/Stopwatch.Frequency)){
                    if(!TryRecovery(item,p,match.Groups[1].Value))p.CloseMainWindow();
                    empty.Remove(pid);
                }
            }
            if(changes.Count>0){
                try{if(Shell(String.Join("; ",changes))!="")rates.Clear();}
                catch{rates.Clear();throw;}
            }
        }
        static bool Enter(Mutex m,int ms){try{return m.WaitOne(ms);}catch(AbandonedMutexException){return true;}}
        public static void Locked(Action task){
            using(var gate=new Mutex(false,@"Local\Andows.Operation")){
                if(!Enter(gate,240000))throw new Exception("另一个应用仍在准备，请稍后重试。");
                try{Power(false);task();}finally{
                    gate.ReleaseMutex();
                    try{NotifyGuard();}catch(Exception e){Log("后台服务 "+e.Message);}
                }
            }
        }
        static void Stop(){
            if(Instances(Screen).Length>0)throw new Exception("请先关闭已打开的安卓应用窗口。");
            if(!Running)return;
            foreach(var useLarge in new[]{true,false}){
                large=useLarge;
                if(!File.Exists(Path.Combine(Avd,Profile+".ini"))||!Owned())continue;
                ShutdownGuest(true);
            }
            for(int i=0;i<120 && Running;i++)Thread.Sleep(250);
            if(Running)throw new Exception("安卓环境正在退出，请稍后再试。");
        }
        public static void Execute(string action,string arg,Action<string> status) {
            var watch=Stopwatch.StartNew();
            Log("请求 "+action);
            using(var apk=action=="apk"?new Apk(arg):null){
                var item=action=="warm"||action=="warm-large"||action=="stop"?null:new Entry(apk==null?arg:apk.Package);
                Locked(delegate{
                    if(action=="stop"){status("正在保存和关闭安卓环境");Stop();return;}
                    if(item!=null)item=new Entry(item.Id);
                    large=action=="warm-large"||UseLargeProfile(item,apk);
                    if(item!=null)item.Large=large;
                    Boot(status);Touch();
                    if(item!=null && action!="remove")Power(false);
                    if(item==null)return;
                    if(action=="remove"){
                        status("正在卸载 "+item.Label);
                        string r=Cmd("uninstall "+item.Id,60000);
                        if(!r.Contains("Success") && Owned() && Shell("pm path "+item.Id)=="")r="Success";
                        if(!r.Contains("Success")){Log(r);throw new Exception("卸载失败，请稍后重试。");}
                        item.Forget();return;
                    }
                    if(apk==null && String.IsNullOrEmpty(item.Hash))throw new Exception("找不到已安装的应用，请重新打开 APK。");
                    bool launcher=false,firstInstall=false;
                    if(apk!=null && !RecoverInstalled(apk,item) &&
                        (String.IsNullOrEmpty(item.Hash) || apk.Hash!=item.Hash || !Shell("pm path "+item.Id).StartsWith("package:"))){
                        status("正在安装 "+Path.GetFileNameWithoutExtension(apk.FilePath));
                        string r=Install(apk,status);
                        if(!Regex.IsMatch(r,@"(?m)^Success\s*$")){
                            Log(r);
                            if(r.Contains("NO_MATCHING_ABIS"))throw new Exception("此安装包与 64 位环境不兼容，请下载 arm64-v8a 或 x86_64 版本。");
                            if(r.Contains("UPDATE_INCOMPATIBLE"))throw new Exception("签名与已安装应用不同，已保留原应用和数据。");
                            if(r.Contains("VERSION_DOWNGRADE"))throw new Exception("已安装更高版本，未覆盖应用。");
                            if(r.Contains("MISSING_SPLIT"))throw new Exception("此 APK 缺少分包，请使用完整安装包。");
                            if(r.Contains("INSUFFICIENT_STORAGE"))throw new Exception("安卓空间不足，请先卸载不需要的应用。");
                            throw new Exception("安装失败。请确认这是兼容 "+Android+" 的完整 APK。");
                        }
                        firstInstall=String.IsNullOrEmpty(item.Hash);
                        item.Hash=apk.Hash;
                        try{
                            string meta=Shell(Bridge+item.Id,12000);
                            item.SetMeta(meta);
                            launcher=meta.Contains("LAUNCHER="+item.Id+"/");
                        }catch(Exception e){Log(e.Message);}
                        item.Save();
                        if(apk.Length>=4194304)QueueOptimization(item);
                        Log("安装完成 "+item.Id+" "+watch.ElapsedMilliseconds+" ms");
                    } else Log("复用安装 "+item.Id);
                    if(!launcher && !Shell("cmd package resolve-activity --brief -a android.intent.action.MAIN -c android.intent.category.LAUNCHER "+item.Id).Contains(item.Id+"/"))
                        throw new Exception("未找到可启动的应用入口。可在 Andows 中卸载此应用。");
                    status("正在打开 "+item.Label);
                    Open(item,firstInstall);
                    File.SetLastWriteTimeUtc(item.FileName,DateTime.UtcNow);
                    Log("窗口出现 "+item.Id+" "+watch.ElapsedMilliseconds+" ms");
                });
            }
        }
        static void Open(Entry item,bool firstInstall) {
            string pidFile=Path.Combine(item.Folder,"window.pid");
            int pid;
            // A launcher restart can leave a healthy virtual display without a matching pid file.
            var existing=Instances(Screen).Where(x=>x.MainWindowTitle==item.Label).ToArray();
            if(existing.Length==1)pid=existing[0].Id;
            else if(!File.Exists(pidFile)||!Int32.TryParse(File.ReadAllText(pidFile),out pid))pid=0;
            if(pid>0){
                try{
                    var old=Process.GetProcessById(pid);
                    if(IsProcess(old,Screen) && old.MainWindowHandle!=IntPtr.Zero && old.MainWindowTitle==item.Label) {
                        var state=WindowState();
                        var match=Regex.Match(state,@"displayId=(\d+), uniqueId='virtual:com.android.shell,2000,andows\."+Regex.Escape(item.Id)+",");
                        if(match.Success&&!HasContent(state,match.Groups[1].Value) &&
                            (DateTime.UtcNow-old.StartTime.ToUniversalTime()).TotalSeconds>=12) {
                            old.CloseMainWindow();old.WaitForExit(1500);
                        } else if(match.Success) {
                            File.WriteAllText(pidFile,pid.ToString());
                            try{item.Link();}catch(Exception ex){Log(ex.Message);}
                            Taskbar.Apply(old.MainWindowHandle,item);
                            Desktop.ShowWindowAsync(old.MainWindowHandle,9);
                            Desktop.SetForegroundWindow(old.MainWindowHandle);return;
                        }
                    }
                }catch(ArgumentException){}
            }
            string spec=DisplaySpec(item);
            Log("窗口画面 "+item.Id+" "+spec);
            var start=StartInfo(Screen,Device+"--new-display="+spec+" --vd-name=andows."+item.Id+" --display-ime-policy=local --no-vd-system-decorations --start-app="+item.Id+
                (item.Game?"":" --no-mouse-hover")+
                " --window-title="+Quote(item.Label)+" --no-audio --no-clipboard-autosync --video-codec-options=priority=0,latency=0,max-bframes=0 --window-width="+
                WindowWidth(item));
            Taskbar.Prepare(start,item);
#if WIN7
            start.Arguments+=" --hwdec=disabled --render-driver=software";
#endif
            start.EnvironmentVariables["SCRCPY_SERVER_PATH"]=DisplayServer();
            if(ShowScreen(start,item,pidFile,firstInstall))return;
            // Some GPU drivers cannot create the extra EGL surface. Fall back only
            // on a failed client start, never after an app window has been shown.
            Log("低延迟窗口初始化失败，改用兼容显示 "+item.Id);
            start.EnvironmentVariables.Remove("SCRCPY_SERVER_PATH");
#if !WIN7
            start.Arguments+=" --hwdec=disabled --render-driver=software";
#endif
            if(!ShowScreen(start,item,pidFile,firstInstall))
                throw new Exception("应用窗口未能打开，请重新尝试。");
        }
        static bool ShowScreen(ProcessStartInfo start,Entry item,string pidFile,bool firstInstall){
            var p=Process.Start(start);
            try{p.PriorityClass=ProcessPriorityClass.AboveNormal;}catch(Exception e){Log("窗口优先级 "+e.Message);}
            File.WriteAllText(pidFile,p.Id.ToString());
            if(firstInstall)ArmRecovery(item,p.Id);
            try{item.Link();}catch(Exception ex){Log(ex.Message);}
            for(int i=0;i<160;i++){
                Thread.Sleep(80);p.Refresh();
                if(p.HasExited){
                    if(p.ExitCode==0)throw new Exception("应用窗口已关闭。");
                    return false;
                }
                if(p.MainWindowHandle!=IntPtr.Zero){
                    Taskbar.Apply(p.MainWindowHandle,item);
                    Desktop.SetForegroundWindow(p.MainWindowHandle);
                    return true;
                }
            }
            if(!p.HasExited)p.CloseMainWindow();
            throw new Exception("应用窗口未能打开，请重新尝试。");
        }
    }
}
