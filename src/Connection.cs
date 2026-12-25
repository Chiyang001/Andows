using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text.RegularExpressions;
using System.Threading;

namespace Andows {
    internal static partial class Engine {
        enum Health { Offline, Starting, Setup, Ready }

        // The emulator console can work even when Android is completely offline.
        static Health Probe(){
            string answer=Shell("getprop sys.boot_completed; getprop persist.sys.locale; service check package; test -s "+BridgePath+" && echo ready",1600).Replace("\r","");
            if(answer=="1\nzh-CN\nService package: found\nready" ||
               current==Guest.Core && answer.StartsWith("1\n") && answer.EndsWith("Service package: found\nready"))return Health.Ready;
            if(answer.StartsWith("1\n")&&answer.Contains("Service package: found"))return Health.Setup;
            return answer.Contains("Service package:")?Health.Starting:Health.Offline;
        }
        public static bool Available(){
            var previous=current;
            try{
                foreach(var guest in Guests){
                    current=guest;
                    if(Ready())return true;
                }
                current=Guest.Core;
                return Ready();
            }finally{current=previous;}
        }
        static bool Listening(){
            return IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(x=>x.Port==Port||x.Port==Port+1);
        }
        static string ListenerName(int pid){
            string id="PID "+pid;
            try{
                using(var process=Process.GetProcessById(pid)){
                    string name=process.ProcessName;
                    if(Regex.IsMatch(name,"mumu|nemu",RegexOptions.IgnoreCase))name="安卓引擎组件";
                    return name+"（"+id+"）";
                }
            }catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
            return id;
        }
        static void CheckCoreServer(){
            int port=CoreServerPort;
            if(!IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(x=>x.Port==port))return;
            foreach(var p in Instances(Adb))using(p){
                if(OwnListener(port,p.Id))return;
            }
            var owners=ListenerOwners(port,false,false).Concat(ListenerOwners(port,true,false))
                .Distinct().Select(ListenerName).ToArray();
            if(owners.Length==0 && !IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(x=>x.Port==port))return;
            string detail=owners.Length==0?"未能读取占用进程，可在资源监视器的「网络 → 侦听端口」中查找。":
                "占用进程为 "+string.Join("、",owners)+"。可在任务管理器的「详细信息」中核对 PID。";
            throw new IOException("安卓设备连接端口 TCP "+port+" 已被占用。\n"+detail+"\n请保存工作，正常退出冲突的程序后重试。");
        }
        static string Saved {get{return Path.Combine(Avd,Profile+".saved");}}
        static string ColdNext {get{return Path.Combine(Avd,Profile+".cold");}}
        static void ShutdownGuest(bool save){
            if(!Owned())throw new Exception("无法确认安卓环境的归属，已取消关闭。");
            File.Delete(Saved);
            if(save){
                try{save=Shell("sync && echo synced",8000)=="synced";}catch{save=false;}
            }
            Cmd("emu kill",3500);
            for(int i=0;i<40 && Listening();i++)Thread.Sleep(200);
            if(Listening())throw new Exception("安卓环境仍在退出，暂时无法重新启动。");
            if(save)File.WriteAllText(Saved,"");
            Log(Profile+(save?" 手动关闭并保存":" 已关闭离线实例"));
        }
        static Health Connect(string folder,Action<string> status){
            bool existing=Owned();
            bool fresh=!File.Exists(Path.Combine(folder,"userdata-qemu.img"));
            bool compatible=Compatibility;
            bool quick=!existing&&!fresh&&!compatible&&File.Exists(Saved)&&File.Exists(Path.Combine(folder,@"snapshots\default_boot\snapshot.pb"));
            if(quick && File.Exists(ColdNext)){
                quick=false;
                Log(Profile+" 上次运行期间应用多次无响应，跳过快照");
            }
            string hardware=existing?null:HardwareArgs(compatible);
            if(quick){
                string config=Path.Combine(folder,"hardware-qemu.ini");
                string last=File.Exists(config)?File.ReadAllText(config):"";
                string previous=" -cores "+Regex.Match(last,@"(?m)^hw\.cpu\.ncore\s*=\s*(\d+)").Groups[1].Value+
                    " -memory "+Regex.Match(last,@"(?m)^hw\.ramSize\s*=\s*(\d+)").Groups[1].Value;
                if(hardware!=previous){
                    // Available host memory fluctuates when several guests are open.
                    // A safe, smaller saved configuration can still resume unchanged.
                    var oldRam=Regex.Match(previous,@"^ -cores (\d+) -memory (\d+)$");
                    var newRam=Regex.Match(hardware,@"^ -cores (\d+) -memory (\d+)$");
                    int saved,limit;
                    if(Play && oldRam.Success && newRam.Success && oldRam.Groups[1].Value==newRam.Groups[1].Value &&
                       int.TryParse(oldRam.Groups[2].Value,out saved) && int.TryParse(newRam.Groups[2].Value,out limit) &&
                       saved>=2048 && saved<=limit){
                        hardware=previous;
                        Log(Profile+" 使用快照配置 "+saved+" MiB");
                    }else{quick=false;Log(Profile+" 资源配置已改变，跳过旧快照");}
                }
            }
            // Existing/quick session -> normal cold boot -> one conservative cold boot.
            // Never start another VM while the previous one is still listening.
            for(int attempt=0;attempt<3;attempt++){
                var trace=new BootTrace();
                if(!existing && hardware==null)hardware=HardwareArgs(compatible);
                using(var process=existing?null:LaunchGuest(quick,fresh,hardware,compatible,trace,status)){
                    var watch=Stopwatch.StartNew();
                    int limit=compatible?300:fresh?240:120;
                    int last=0;
                    bool reconnected=false,retry=false;
                    Health health=Health.Offline;
                    while(watch.Elapsed.TotalSeconds<limit){
                        if(process!=null && process.HasExited && !Listening()){
                            int code=process.ExitCode;
                            Log(Profile+" 引擎诊断 退出码 "+code+"，启动耗时 "+watch.ElapsedMilliseconds+" ms");
                            string detail=trace.Report(true);
                            if(StartupIssue(detail,code)!=null || compatible)throw BootFailure(code,detail,compatible);
                            if(quick){quick=false;Log(Profile+" 跳过异常快照，重新引导");}
                            else{
                                compatible=true;hardware=null;
                                Log(Profile+" 改用软件渲染、关闭 Vulkan 和快照并限制资源");
                            }
                            retry=true;
                            break;
                        }
                        try{health=Owned()?Probe():Health.Offline;}catch{health=Health.Offline;}
                        if(health==Health.Setup||health==Health.Ready){
                            if(!existing&&!quick)File.Delete(ColdNext);
#if !WIN7
                            if(!existing && compatible && !Compatibility){
                                Compatibility=true;
                                Log(Profile+" 已自动切换到软件渲染，下次沿用");
                            }
#endif
                            return health;
                        }
                        int seconds=(int)watch.Elapsed.TotalSeconds;
                        if(health==Health.Offline && (existing||quick)){
                            if(!reconnected && seconds>=(existing?0:3)){
                                reconnected=true;
                                status("正在重新连接安卓服务");
                                try{if(Owned())Cmd("reconnect",1500);}catch{}
                            }
                            if(seconds>=(existing?4:9))break;
                        }
                        if(seconds>=last+2){
                            last=seconds;
                            status((health==Health.Starting?"正在加载安卓服务":"正在启动安卓系统")+" · "+seconds+" 秒");
                        }
                        Thread.Sleep(seconds<4?180:400);
                    }
                    if(retry)continue;
                    trace.Report(false);
                    Log(Profile+" 启动检查 "+health+" "+watch.ElapsedMilliseconds+" ms");
                    if(!(existing||quick)||health!=Health.Offline)break;
                    if(Instances(Screen).Length!=0)throw new Exception("安卓服务离线，请先关闭安卓应用窗口后重试。");
                    status("安卓服务离线，正在重新启动");
                    if(Listening()){
                        if(!Owned())throw new Exception("无法连接 Andows 的安卓控制端口，未关闭其他设备。");
                        var final=ProbeSafely();
                        if(final==Health.Setup||final==Health.Ready)return final;
                        if(final!=Health.Offline)break;
                        ShutdownGuest(false);
                    }
                    if(process!=null&&!process.WaitForExit(5000))throw new Exception("安卓引擎正在退出，请稍后重试。");
                    existing=quick=false;
                }
            }
            throw new Exception("安卓服务仍未就绪。可在设置中关闭环境后重新启动，已安装的应用会保留。");
        }
        static Health ProbeSafely(){try{return Probe();}catch{return Health.Offline;}}
    }
}
