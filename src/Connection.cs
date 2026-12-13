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
            if(answer=="1\nzh-CN\nService package: found\nready")return Health.Ready;
            if(answer.StartsWith("1\n")&&answer.Contains("Service package: found"))return Health.Setup;
            return answer.Contains("Service package:")?Health.Starting:Health.Offline;
        }
        public static bool Available(){
            bool previous=large;
            try{
                large=false;
                if(Ready())return true;
                large=true;
                return Ready();
            }finally{large=previous;}
        }
        static bool Listening(){
            return IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(x=>x.Port==Port||x.Port==Port+1);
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
        static Process LaunchGuest(bool quick,bool fresh,string hardware,Action<string> status){
            if(Listening())throw new Exception("安卓端口 "+Port+" 或 "+(Port+1)+" 已被占用，未更改其他设备。");
            string accel=Run(Emulator,"-accel-check",8000);
            if(!Regex.IsMatch(accel,@"accel:\s*0\b")){Log(accel);throw new Exception("请先开启处理器虚拟化和 Windows 虚拟机监控程序平台，然后重启电脑。");}
            status(fresh?(large?"首次准备大容量游戏环境":"首次启动，正在准备简体中文环境"):quick?"正在快速恢复安卓环境":"正在启动安卓系统");
            // Only reuse a snapshot once, following an explicit, synced shutdown.
            File.Delete(Saved);
            string args="-avd "+Profile+" -port "+Port+" -no-window -no-boot-anim -no-metrics -gpu host -timezone Asia/Shanghai"+hardware;
            Log(Profile+(quick?" 快速恢复":" 完整启动"));
            return Process.Start(StartInfo(Emulator,args+(quick?"":" -no-snapshot-load")));
        }
        static Health Connect(string folder,Action<string> status){
            bool existing=Owned();
            bool fresh=!File.Exists(Path.Combine(folder,"userdata-qemu.img"));
            bool quick=!existing&&!fresh&&File.Exists(Saved)&&File.Exists(Path.Combine(folder,@"snapshots\default_boot\snapshot.pb"));
            if(quick && File.Exists(ColdNext)){
                quick=false;
                Log(Profile+" 上次运行期间应用多次无响应，跳过快照");
            }
            string hardware=existing?null:HardwareArgs();
            if(quick){
                string config=Path.Combine(folder,"hardware-qemu.ini");
                string last=File.Exists(config)?File.ReadAllText(config):"";
                string previous=" -cores "+Regex.Match(last,@"(?m)^hw\.cpu\.ncore\s*=\s*(\d+)").Groups[1].Value+
                    " -memory "+Regex.Match(last,@"(?m)^hw\.ramSize\s*=\s*(\d+)").Groups[1].Value;
                if(hardware!=previous){quick=false;Log(Profile+" 资源配置已改变，跳过旧快照");}
            }
            for(int attempt=0;attempt<2;attempt++){
                using(var process=existing?null:LaunchGuest(quick,fresh,hardware??HardwareArgs(),status)){
                    var watch=Stopwatch.StartNew();
                    int limit=fresh?85:50;
                    int last=0;
                    bool reconnected=false;
                    Health health=Health.Offline;
                    while(watch.Elapsed.TotalSeconds<limit){
                        if(process!=null && process.HasExited && !Listening()){
                            if(quick)break;
                            throw new Exception("安卓引擎已退出，退出码 "+process.ExitCode+"。请检查显卡驱动及可用内存。");
                        }
                        try{
                            health=Owned()?Probe():Health.Offline;
                            if(health==Health.Setup||health==Health.Ready){
                                if(!existing&&!quick)File.Delete(ColdNext);
                                return health;
                            }
                        }catch{health=Health.Offline;}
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
