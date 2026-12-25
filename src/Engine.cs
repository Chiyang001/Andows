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
        public static readonly string Data=Storage.Location(Path.GetDirectoryName(typeof(Engine).Assembly.Location));
        public static readonly string Root=Path.Combine(Data,"engine");
        public static readonly string Base=AppDomain.CurrentDomain.BaseDirectory;
        public static readonly string LogFile=Path.Combine(Data,"Andows.log");
        static readonly string Adb=Path.Combine(Root,@"screen\adb.exe"), Screen=Path.Combine(Root,@"screen\scrcpy.exe"),
            Emulator=Path.Combine(Root,@"emulator\emulator.exe"), Avd=Path.Combine(Data,"avd"), Used=Path.Combine(Data,"recent"),
            Machine=Path.Combine(Root,@"emulator\qemu\windows-x86_64\qemu-system-x86_64-headless.exe");
        static readonly Guest[] Guests={Guest.Standard,Guest.Large,Guest.Play32,Guest.Play64};
        [ThreadStatic] static Guest current;
        static bool Play {get{return current==Guest.Play32 || current==Guest.Play64;}}
        static int Port {get{return current==Guest.Large?5586:current==Guest.Play32?5584:current==Guest.Play64?5580:5582;}}
        static string Profile {get{return current==Guest.Standard?"Andows":"Andows"+current;}}
        static string GuestApi {get{return current==Guest.Play32?"30":current==Guest.Play64?"36":Api;}}
        static string GuestAndroid {get{return current==Guest.Core?"Android 15":current==Guest.Play32?"Android 11":current==Guest.Play64?"Android 16":Android;}}
        internal const string Store="com.android.vending";
        static string Device {get{
            if(current!=Guest.Core)return "-s emulator-"+Port+" ";
            if(coreSerial==null)throw new IOException("Android 15 连接已断开。");
            return "-s "+coreSerial+" ";
        }}
        const string BridgePath="/data/local/tmp/andows-fast1.jar",
            Bridge="CLASSPATH="+BridgePath+" app_process / top.andows.Bridge ";
        static string Quote(string s){return "\""+s+"\"";}
        internal static string UserMessage(Exception error){
            string message=error.Message;
            if(message.IndexOf("mumu",StringComparison.OrdinalIgnoreCase)>=0 ||
                message.IndexOf("nemu.",StringComparison.OrdinalIgnoreCase)>=0)
                return "安卓组件暂时不可用，请在设置中运行「检测与修复」。";
            return message;
        }
        public static void Log(string text) {
            try{Directory.CreateDirectory(Data);File.AppendAllText(LogFile,DateTime.Now.ToString("MM-dd HH:mm:ss.fff ")+text+Environment.NewLine);} catch{}
        }
        static ProcessStartInfo StartInfo(string file,string args){
            var si=new ProcessStartInfo(file,args){WorkingDirectory=Path.GetDirectoryName(file),UseShellExecute=false,CreateNoWindow=true};
            si.EnvironmentVariables["ANDROID_SDK_ROOT"]=Root;si.EnvironmentVariables["ANDROID_HOME"]=Root;
            si.EnvironmentVariables["ANDROID_AVD_HOME"]=Avd;si.EnvironmentVariables["ADB"]=Adb;
            if(!String.Equals(Data,Storage.Legacy,StringComparison.OrdinalIgnoreCase)){
                var temp=Path.Combine(Data,"temp");
                Directory.CreateDirectory(temp);
                si.EnvironmentVariables["TEMP"]=temp;si.EnvironmentVariables["TMP"]=temp;
                si.EnvironmentVariables["ANDROID_EMULATOR_HOME"]=Path.Combine(Data,".android");
                si.EnvironmentVariables["ANDROID_USER_HOME"]=Path.Combine(Data,".android");
                Directory.CreateDirectory(Path.Combine(Data,".android"));
            }
            si.EnvironmentVariables.Remove("ANDROID_SERIAL");
            si.EnvironmentVariables.Remove("ADB_SERVER_SOCKET");
            si.EnvironmentVariables.Remove("ANDROID_ADB_SERVER_PORT");
            if(file==Adb && args=="start-server")si.EnvironmentVariables["ADB_LOCAL_TRANSPORT_MAX_PORT"]="5553";
            if(current==Guest.Core && (file==Adb || file==Screen)){
                si.EnvironmentVariables["ADB_SERVER_SOCKET"]="tcp:"+CoreServerPort;
                si.EnvironmentVariables["ADB_LOCAL_TRANSPORT_MAX_PORT"]="5553";
            }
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
        internal static bool CompatibilityBusy {get{return Instances(Machine).Length!=0;}}
        public static bool Running {get {return CompatibilityBusy || CoreRunning;}}
        internal static bool RuntimeBusy(string data){
            return Instances(Path.Combine(data,CoreRelative)).Length>0 ||
                Instances(Path.Combine(data,@"engine\emulator\qemu\windows-x86_64\qemu-system-x86_64-headless.exe")).Length>0 ||
                Instances(Path.Combine(data,@"engine\screen\scrcpy.exe")).Length>0;
        }
        static bool Owned(int timeout=1500){
            // ADB blocks for two seconds when asked to contact a powered-down guest.
            if(current==Guest.Core)return CoreOwned();
            return IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(x=>x.Port==Port)
                && Instances(Machine).Length!=0
                && Regex.IsMatch(Cmd("emu avd name",timeout),"^"+Profile+@"\s+OK");
        }
        static bool Ready(){
            try{return Owned() && Probe()==Health.Ready;}catch{return false;}
        }
        static void Boot(Action<string> status) {
            if(current==Guest.Core){BootCore(status);return;}
            var sw=Stopwatch.StartNew();
            if(Ready()){Log(Profile+" 常驻就绪 "+sw.ElapsedMilliseconds+" ms");return;}
            status("正在连接安卓环境");
#if CORE
            if(!Play)Provision.Ensure(status);
#else
            Provision.Ensure(status);
#endif
            if(Play)Provision.EnsurePlay(current==Guest.Play64,status);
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
            string query="dumpsys activity activities | grep -E '^Display #|Hist +#'; dumpsys display | grep mViewports";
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
            return Regex.IsMatch(state,@"(?m)^Display #"+display+@" [^\n]*\n[ \t]*\* Hist +#");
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
            var changes=new List<string>();
            foreach(Match match in Regex.Matches(state,@"displayId=(\d+), uniqueId='virtual:com\.android\.shell,2000,andows\.((?:[0-9]+\+)?[A-Za-z0-9_.]+),")){
                string key=Entry.KeyFor(current,match.Groups[2].Value);
                if(!Entry.ValidKey(key))continue;
                var item=new Entry(key);
                string id=item.Id;
                string pidFile=Path.Combine(item.Folder,"window.pid");
                int pid;
                if(!File.Exists(pidFile)||!Int32.TryParse(File.ReadAllText(pidFile),out pid))continue;
                var p=screens.FirstOrDefault(x=>x.Id==pid);
                if(p==null || p.MainWindowTitle!=item.Label)continue;
                ReportEvents(state,id);
                if(HasContent(state,match.Groups[1].Value) || RestoreWindowTask(state,item,p,match.Groups[1].Value)){
                    empty.Remove(pid);
                    var change=PaceChange(p,match.Groups[1].Value);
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
                try{
                    if(ExitPending())throw new OperationCanceledException();
                    Power(false);task();
                }finally{
                    gate.ReleaseMutex();
                    try{NotifyGuard();}catch(Exception e){Log("后台服务 "+e.Message);}
                }
            }
        }
        static void Stop(){
            if(Instances(Screen).Length>0)throw new Exception("请先关闭已打开的安卓应用窗口。");
            current=Guest.Core;
            StopCore();
            foreach(var guest in Guests.Reverse()){
                current=guest;
                if(!File.Exists(Path.Combine(Avd,Profile+".ini"))||!Owned())continue;
                ShutdownGuest(true);
            }
            for(int i=0;i<120 && Running;i++)Thread.Sleep(250);
            if(Running)throw new Exception("安卓环境正在退出，请稍后再试。");
            StopAdbServers();
        }
        public static void Execute(string action,string arg,Action<string> status) {
            var watch=Stopwatch.StartNew();
            Log("请求 "+action);
            using(var apk=action=="apk"?new Apk(arg):null){
                Locked(delegate{
                    if(action=="stop"){status("正在保存和关闭安卓环境");Stop();return;}
                    if(action=="refresh-play"){RefreshPlayApps(status);return;}
                    Entry item=null;
                    if(apk!=null){
                        var target=InstallTarget(apk);
                        item=new Entry(Entry.KeyFor(target,apk.Package));
                        if(target==Guest.Standard && UseLargeProfile(item,apk))target=Guest.Large;
                        item.Target=target;
                    }else if(action=="desktop"){
                        item=new Entry(Entry.KeyFor(CoreEdition?Guest.Core:Guest.Standard,"top.andows.home"));
                    }else if(action=="store"||action=="store32"||action=="store64"){
                        var store=action=="store"?PreferredStore():action=="store32"?Guest.Play32:Guest.Play64;
                        item=new Entry(Entry.KeyFor(store,Store));
                    }else if(action!="warm" && action!="warm-large")item=new Entry(arg);
                    if(item!=null && item.FactoryEntry && action!="remove")
                        throw new IOException("这是已移除的预装组件，请从「我的应用」打开其他应用。");
                    current=item!=null?item.Target:action=="warm-large"?Guest.Large:CoreEdition?Guest.Core:Guest.Standard;
                    Boot(status);Touch();
                    if(current!=Guest.Core && action!="remove")PrepareKeyboard();
                    if(action=="desktop"){
                        if(current==Guest.Core)ShowCoreHome(false);
                        else Shell("input keyevent 3");
                        OpenPrimary(item,false);return;
                    }
                    if(item!=null && action!="remove")Power(false);
                    if(item==null)return;
                    int user=0;
                    if(action=="from-home" && String.IsNullOrEmpty(item.Hash)){
                        if(item.IsClone || !item.CanClone || !CanStopPackage(item.Id,Shell("pm list packages -3 --user 0")))
                            throw new IOException("未找到此桌面应用。");
                        string meta=Shell(Bridge+item.Id,12000);
                        if(!meta.Contains("LAUNCHER="+item.Id+"/"))throw new IOException("没有找到应用入口。");
                        item.SetMeta(meta);
                        item.Hash="desktop";
                        item.Save();
                    }
                    if(action=="clone"){
                        if(!item.CanClone || String.IsNullOrEmpty(item.Hash) ||
                            !CanStopPackage(item.Id,Shell("pm list packages -3 --user "+EntryUser(item))))
                            throw new IOException("请从 Android 15 的已安装应用窗口创建分身。");
                        int number=NextCloneNumber(item.Id,Entry.All());
                        status("正在创建应用分身 "+number);
                        user=CloneUser(number,true,true);
                        item=CreateClone(item,number,user);
                    }else if(item.IsClone){
                        if(String.IsNullOrEmpty(item.Hash))throw new IOException("找不到分身，请从原应用重新创建。");
                        user=CloneUser(item.Number,false,action!="remove");
                    }
                    if(Play && item.Id==Store && apk==null){
                        if(action=="remove")throw new Exception("Google Play 商店是系统应用。");
                        CheckPlay();
                        item.SetMeta(Shell(Bridge+Store,15000));
                        item.Hash="system";
                        item.Save();
                    }
                    if(action=="remove"){
                        status("正在卸载 "+item.Label);
                        string scope=current==Guest.Core?"--user "+user+" ":"";
                        string r=Cmd("uninstall "+scope+item.Id,60000);
                        if(!r.Contains("Success") && Owned() && Shell("pm path "+scope+item.Id)=="")r="Success";
                        if(!r.Contains("Success")){Log(r);throw new Exception("卸载失败，请稍后重试。");}
                        item.Forget();return;
                    }
                    if(apk==null && String.IsNullOrEmpty(item.Hash))throw new Exception("找不到已安装的应用，请重新打开 APK。");
                    bool launcher=false,firstInstall=false;
                    if(current==Guest.Core && apk!=null && apk.Abis.Length>0 &&
                       !apk.Abis.Intersect(Shell("getprop ro.product.cpu.abilist").Split(',')).Any())
                        throw new Exception("未找到支持 "+String.Join("、",apk.Abis)+" 的安卓设备，请检查安装包架构和分包。");
                    if(apk!=null && !RecoverInstalled(apk,item) &&
                        (String.IsNullOrEmpty(item.Hash) || apk.Hash!=item.Hash || !Shell("pm path "+item.Id).StartsWith("package:"))){
                        status("正在安装 "+Path.GetFileNameWithoutExtension(apk.FilePath));
                        string r=Install(apk,status);
                        if(!Regex.IsMatch(r,@"(?m)^Success\s*$")){
                            Log(r);
                            if(r.Contains("NO_MATCHING_ABIS"))throw new Exception("应用原生库与 "+GuestAndroid+" 环境不匹配，请检查安装包架构和分包。");
                            if(r.Contains("OLDER_SDK"))throw new Exception("此应用要求的系统版本高于 "+GuestAndroid+"，请尝试适用于当前系统的版本。");
                            if(r.Contains("UPDATE_INCOMPATIBLE"))throw new Exception("签名与已安装应用不同，已保留原应用和数据。");
                            if(r.Contains("VERSION_DOWNGRADE"))throw new Exception("已安装更高版本，未覆盖应用。");
                            if(r.Contains("MISSING_SPLIT"))throw new Exception("此 APK 缺少必要分包，请打开完整的 APKs 文件。");
                            if(r.Contains("INSUFFICIENT_STORAGE"))throw new Exception("安卓空间不足，请先卸载不需要的应用。");
                            throw new Exception("安装失败。请确认安装包完整且兼容 "+GuestAndroid+"。");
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
                    string component=null;
                    if(!launcher || current==Guest.Core){
                        string resolve=Shell("cmd package resolve-activity --brief --user "+user+" -a android.intent.action.MAIN -c android.intent.category.LAUNCHER "+item.Id);
                        component=Regex.Match(resolve,@"(?m)^"+Regex.Escape(item.Id)+@"/[a-zA-Z0-9_.$]+(?=\s*$)").Value;
                        if(component=="")throw new Exception("未找到可启动的应用入口。可在 Andows 中卸载此应用。");
                    }
                    status("正在打开 "+item.Label);
                    Open(item,firstInstall,user,component);
                    File.SetLastWriteTimeUtc(item.FileName,DateTime.UtcNow);
                    Log("窗口出现 "+item.Id+" "+watch.ElapsedMilliseconds+" ms");
                });
            }
        }
        static Guest PreferredStore(){
#if WIN7
            return Guest.Play32;
#else
            return File.Exists(Path.Combine(Avd,"AndowsPlay32.ini")) && !File.Exists(Path.Combine(Avd,"AndowsPlay64.ini"))
                ?Guest.Play32:Guest.Play64;
#endif
        }
        internal static Guest DefaultTarget(bool core,bool only32,bool x86,bool arm64Only,int minSdk,bool google){
            if(only32){
                if(x86 && core && !google){
                    if(minSdk>35)throw new IOException("此安装包需要 Android 16 或更新版本，且仅提供 32 位库。请使用 64 位或通用安装包。");
                    return Guest.Core;
                }
                if(minSdk>30)throw new IOException("此安装包仅提供 32 位库，且需要 Android 12 或更新版本。请尝试 64 位或通用安装包。");
                return Guest.Play32;
            }
#if WIN7
            return google?Guest.Play32:Guest.Standard;
#else
            if(minSdk>36)throw new IOException("此应用需要比 Android 16 更新的系统。");
            if(google || minSdk>(core?35:34))return Guest.Play64;
            if(core)return Guest.Core;
            return arm64Only?Guest.Play64:Guest.Standard;
#endif
        }
        static Guest InstallTarget(Apk apk){
            var target=DefaultTarget(CoreEdition,apk.Needs32,apk.Abis.Contains("x86"),
                apk.Abis.Contains("arm64-v8a") && !apk.Abis.Contains("x86_64"),apk.MinSdk,apk.NeedsGoogle);
            // Update the most recently used installation when its ABI still fits.
            // A 32-bit-only update cannot be sent to the 64-bit Play store guest.
            if(target==Guest.Play32)return target;
            foreach(var existing in Entry.All().Where(x=>!x.IsClone && x.Id==apk.Package)){
                if(existing.Target==target)return target;
                if(existing.Target==Guest.Play32 && apk.MinSdk<=30 && apk.Supports32)return Guest.Play32;
#if !WIN7
                if(existing.Target==Guest.Play64 && !apk.Needs32)return Guest.Play64;
#endif
                if((existing.Target==Guest.Standard || existing.Target==Guest.Large) && !apk.NeedsGoogle &&
                    apk.MinSdk<=int.Parse(Api) && !apk.Needs32 && (!apk.Abis.Contains("arm64-v8a") || apk.Abis.Contains("x86_64")))
                    return Guest.Standard;
            }
            return target;
        }
        static void RefreshPlayApps(Action<string> status){
            bool found=false;
            foreach(var guest in new[]{Guest.Play32,Guest.Play64}){
                current=guest;
                if(!Ready())continue;
                found=true;
                status("正在读取 "+GuestAndroid+" 商店应用");
                string list=Shell("pm list packages -3 -e -i",15000);
                foreach(Match m in Regex.Matches(list,@"(?m)^package:([A-Za-z0-9_.]+)\s+installer=com\.android\.vending\s*$")){
                    string id=m.Groups[1].Value;
                    if(!Apk.Valid(id))continue;
                    var item=new Entry(Entry.KeyFor(current,id));
                    string meta=Shell(Bridge+id,15000);
                    if(!meta.Contains("LAUNCHER="+id+"/"))continue;
                    item.SetMeta(meta);
                    item.Hash="store";
                    item.Save();
                }
            }
            if(!found)throw new Exception("请先打开对应的 Google Play 商店，再刷新应用列表。");
        }
        static void CheckPlay(){
            // Google APIs images can have a LicenseChecker stub with the same
            // package name. Require an enabled, launchable Play Store as well.
            for(int i=0;i<12;i++){
                if(i>0)Thread.Sleep(1000); // Phonesky may still be enabling its launcher after first boot.
                string result=Shell("pm list packages -e; cmd package resolve-activity --brief -a android.intent.action.MAIN -c android.intent.category.LAUNCHER "+Store,15000);
                var enabled=result.Replace("\r","").Split('\n');
                if(new[]{"com.google.android.gsf","com.google.android.gms",Store}.All(p=>enabled.Contains("package:"+p)) && result.Contains(Store+"/")){
                    Log(Profile+" Google 服务框架、Play 服务和商店入口已就绪");
                    return;
                }
            }
            throw new Exception("未检测到完整且已启用的 Google 服务框架、Play 服务和 Play 商店。");
        }
        static void Open(Entry item,bool firstInstall,int user,string component) {
            if(Play && item.Id==Store){
                OpenPrimary(item,true);
                return;
            }
            string pidFile=Path.Combine(item.Folder,"window.pid");
            int pid;
            // A label is not unique across profiles. Never attach by title alone.
            if(!File.Exists(pidFile)||!Int32.TryParse(File.ReadAllText(pidFile),out pid))pid=0;
            if(pid>0){
                try{
                    var old=Process.GetProcessById(pid);
                    if(IsProcess(old,Screen) && old.MainWindowHandle!=IntPtr.Zero && old.MainWindowTitle==item.Label) {
                        var state=WindowState();
                        var match=AppDisplay(state,item);
                        if(match.Success && (HasContent(state,match.Groups[1].Value) || RestoreWindowTask(state,item,old,match.Groups[1].Value))){
                            File.WriteAllText(pidFile,pid.ToString());
                            try{item.Link();}catch(Exception ex){Log(ex.Message);}
                            Taskbar.Apply(old.MainWindowHandle,item);
                            AttachControls(item,old,false);
                            Desktop.ShowWindowAsync(old.MainWindowHandle,9);
                            Desktop.SetForegroundWindow(old.MainWindowHandle);return;
                        }else if(match.Success &&
                            (DateTime.UtcNow-old.StartTime.ToUniversalTime()).TotalSeconds>=12) {
                            old.CloseMainWindow();old.WaitForExit(1500);
                        } else if(match.Success) {
                            Desktop.SetForegroundWindow(old.MainWindowHandle);return;
                        }
                    }
                }catch(ArgumentException){}
            }
            string spec=DisplaySpec(item);
            Log(Profile+" 窗口画面 "+item.Id+" "+spec);
            string display="--new-display="+spec+" --vd-name=andows."+item.DisplayKey+" --display-ime-policy=local --no-vd-system-decorations";
            var start=StartInfo(Screen,Device+display+(current==Guest.Core?"":" --start-app="+item.Id)+
                (item.Game?"":" --no-mouse-hover")+
                (item.Game?"":" --prefer-text")+
                (current==Guest.Core && !item.Game?" --video-buffer=24":"")+
                " --window-title="+Quote(item.Label)+" --no-audio --video-codec-options=priority=0,latency=0,max-bframes=0 --window-width="+
                WindowWidth(item));
            Taskbar.Prepare(start,item);
#if WIN7
            start.Arguments+=" --hwdec=disabled --render-driver=software";
#endif
            start.EnvironmentVariables["SCRCPY_SERVER_PATH"]=DisplayServer();
            long since=GuestTime();
            if(ShowScreen(start,item,pidFile,firstInstall,since,user,component))return;
            // Some GPU drivers cannot create the extra EGL surface. Fall back only
            // on a failed client start, never after an app window has been shown.
            Log("低延迟窗口初始化失败，改用兼容显示 "+item.Id);
            // Keep the input bridge and the same Android display identity.
            start.Arguments=start.Arguments.Replace("--vd-name=andows.","--vd-name=direct:andows.");
#if !WIN7
            start.Arguments+=" --hwdec=disabled --render-driver=software";
#endif
            if(!ShowScreen(start,item,pidFile,firstInstall,since,user,component))
                throw new Exception("应用窗口未能打开，请重新尝试。");
        }
        static bool ShowScreen(ProcessStartInfo start,Entry item,string pidFile,bool firstInstall,long since,int user,string component){
            var p=Process.Start(start);
            try{p.PriorityClass=ProcessPriorityClass.AboveNormal;}catch(Exception e){Log("窗口优先级 "+e.Message);}
            File.WriteAllText(pidFile,p.Id.ToString());
            if(firstInstall || current==Guest.Core)ArmRecovery(item,p.Id);
            // SDL can wait for the first app frame before showing its HWND.
            // Never fall back to display 0, even if the new display fails.
            if(current==Guest.Core){
                try{
                    if(!LaunchOnDisplay(item,p,user,component))return false;
                }catch{
                    if(!p.HasExited && !p.CloseMainWindow())p.Kill();
                    throw;
                }
            }
            for(int i=0;i<160;i++){
                Thread.Sleep(80);p.Refresh();
                if(p.HasExited){
                    if(p.ExitCode==0)throw new Exception("应用窗口已关闭。");
                    return false;
                }
                var handle=ScreenHandle(p);
                if(handle!=IntPtr.Zero){
                    if(IsWindowVisible(handle)){
                        try{WindowControls.PlaceNewWindow(p,Instances(Screen));}catch(Exception e){Log("窗口位置 "+e.Message);}
                        Desktop.SetForegroundWindow(handle);
                    }
                    Taskbar.Apply(handle,item);
                    AttachControls(item,p,false);
                    VerifyLaunch(item,since,p,user);
                    try{item.Link();}catch(Exception ex){Log(ex.Message);}
                    return true;
                }
            }
            if(!p.HasExited)p.CloseMainWindow();
            throw new Exception("应用窗口未能打开，请重新尝试。");
        }
    }
}
