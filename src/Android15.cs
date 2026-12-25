using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace Andows {
    internal static partial class Engine {
        const string CoreRelative=@"android15\nx_device\15.0\shell\MuMuNxDevice.exe";
        [ThreadStatic] static string coreSerial;
        // Keep the Android launcher, Windows library and old shortcuts in sync.
        // Only these exact packages are eligible for factory app removal.
        static readonly string[] FactoryExtras={
            "com.mumu.store","com.netease.mumu.cloner","com.mumu.acc","com.mumu.shared.sdk",
            "com.nemu.oaidmanager","com.nemu.nlp","app.lawnchair"
        };
        internal static bool FactoryApp(string package){return package!="app.lawnchair" && FactoryExtras.Contains(package);}
#if CORE
        internal static readonly bool CoreEdition=true;
        static string CoreRoot {get{return Path.Combine(Data,"android15");}}
        static string CoreDevice {get{return Path.Combine(CoreRoot,@"vms\AndowsPlayer-15.0-0");}}
        static string CoreExe {get{return Path.Combine(Data,CoreRelative);}}
        static string CorePid {get{return Path.Combine(CoreRoot,"device.pid");}}
        static bool CoreRunning {get{return Instances(CoreExe).Length>0;}}
        internal static bool HostInstalled {get{return SharedHost.Installed;}}
        internal const string HostPrompt="Android 15 需要补齐 Windows 虚拟化服务或驱动。Andows 会先校验已有文件，再补注册或安装缺失的组件。共享组件位于系统盘，安卓应用和数据仍保留在所选目录。\n\n现在以管理员权限继续吗？";
        internal static Action ConfirmHost;
        internal static void InstallHost(){
            if(!SharedHost.NativeX64)throw new PlatformNotSupportedException(SharedHost.Message(SharedHost.Result(HostStep.Unsupported)));
            if(HostInstalled)return;
            var helper=Path.Combine(Path.GetDirectoryName(Desktop.Exe),"AndowsSupport.exe");
            if(!File.Exists(helper))throw new IOException("缺少虚拟化支持组件，请重新运行 Andows 安装包。");
            using(var stream=File.OpenRead(helper)){
                using(var sha=SHA256.Create())
                    if(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","")!=Provision.Pin("core-support"))
                        throw new IOException("虚拟化支持组件校验失败，请重新运行安装包。");
                using(var p=Process.Start(new ProcessStartInfo(helper){UseShellExecute=true,Verb="runas",
                    WorkingDirectory=Environment.SystemDirectory,WindowStyle=ProcessWindowStyle.Hidden})){
                    p.WaitForExit();
                    Log("虚拟化支持组件退出码 "+p.ExitCode);
                    if(p.ExitCode!=0){
                        string reason=SharedHost.Message(p.ExitCode);
                        Log("虚拟化支持组件 "+reason);
                        throw new IOException(reason);
                    }
                    if(!HostInstalled)throw new IOException("虚拟化服务或驱动未就绪。请重启 Windows 后运行「检测与修复」。");
                }
            }
        }
        static void WriteConfig(string path,object value){
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path,value as string ?? new JavaScriptSerializer().Serialize(value),new UTF8Encoding(false));
        }
        // Only pristine engine files ship in the installer. All per-machine identifiers
        // and writable disks are created on the selected drive by the device itself.
        static void ConfigureCore(){
            string root=CoreRoot, player=Path.Combine(root,@"nx_device\15.0"), config=Path.Combine(player,@"configs\device");
            string json;
            using(var reader=new StreamReader(typeof(Engine).Assembly.GetManifestResourceStream("core.json")))
                json=reader.ReadToEnd().Replace("@ROOT@",new JavaScriptSerializer().Serialize(root).Trim('"'));
            Directory.CreateDirectory(Path.Combine(root,"nx_main"));
            WriteConfig(Path.Combine(root,@"configs\main\install_config.json"),json);
            WriteConfig(Path.Combine(root,@"configs\install_config.json"),json);
            WriteConfig(Path.Combine(config,"hypervisor_config.json"), new {config_version="2",hypervisor=new {
                name="MuMuNx",version="7.0.15.0",install_dir=player,install_name="MuMuNxVbox",config_name=".MUMUNX"}});
            var folders=new Dictionary<string,object>();
            foreach(var f in new Dictionary<string,string>{{"user","Shared"},{"keymap","keymap_config"},{"apk","install_apk"},{"product","products"}}){
                var dir=f.Key=="user"?f.Value:Path.Combine(@"nx_device\15.0\vms\AndowsPlayer-15.0-base",f.Value);
                var location=Path.Combine(root,dir);
                Directory.CreateDirectory(location);
                folders[f.Key]=new {name=f.Value,path=location,writable="true",automount="true",dir_name=dir,target_dir="__INSTDIR__"};
            }
            WriteConfig(Path.Combine(config,"vm_config.json"),new {config_version="2",vm=new {
                sharefolder=folders,vaddress=new {path=@"nx_device\15.0\device\VaddressDevice.dll"}}});
            WriteConfig(Path.Combine(config,"vms_config.json"),new {config_version="2",
                vm_import=new {name="152.0.50.004-mumu15-default-x64-release",nonrotational="true"}});
            WriteConfig(Path.Combine(config,"shell_config.json"),new {config_version="2"});
            Directory.CreateDirectory(Path.Combine(CoreDevice,"private_shared"));
            string local=Path.Combine(CoreDevice,"configs");
            var options=DeviceOptions.Load();
            string cpu=options.Cpu.ToString(),memory=options.Memory+".000000",fps=options.Fps.ToString();
            string resolution=options.Width+".000000:"+options.Height+".000000:"+options.Dpi+".000000";
            WriteConfig(Path.Combine(local,"customer_config.json"),new {
                customer=new {apk_associate="false",quit_directly="true"},
                setting=new {disk_share=new {mode=new {choose="disk_share.mode.readonly"}},
                    performance=new {mode=new {choose="performance.mode.custom",custom=new {cpu=cpu,memory=memory}}},
                    resolution=new {current=resolution,mode=new {intelligence_preselect_enable="0"}},
                    frame_setting=new {desired_framerate=fps,vertical_sync=options.Vsync?"1":"0"},
                    other_setting=new {root_mode=RootEnabled?"1":"0"}}});
            string machine=Path.Combine(local,"vm_config.json");
            if(!File.Exists(machine))WriteConfig(machine,new {vm=new {cpu=cpu,memory=memory,root=RootEnabled?"true":"false",system_vdi=new {sharable="Readonly"}}});
            else{
                // Existing instances take their initial custom performance values
                // from the VM itself. Preserve its disk, identity and port mappings.
                var jsonReader=new JavaScriptSerializer();
                var map=jsonReader.Deserialize<Dictionary<string,object>>(File.ReadAllText(machine));
                var vm=map["vm"] as Dictionary<string,object>;
                if(vm==null)throw new IOException("无法读取安卓设备配置。");
                vm["cpu"]=cpu;vm["memory"]=memory;vm["root"]=RootEnabled?"true":"false";
                WriteConfig(machine+".tmp",map);
                File.Replace(machine+".tmp",machine,null);
            }
            string window=Path.Combine(local,"shell_config.json");
            if(!File.Exists(window))WriteConfig(window,new {
                renderer=new {resolution=new {height=options.Height+".000000",width=options.Width+".000000",dpi=options.Dpi+".000000"},fps_limit=fps,fps_limit_real=fps},
                player=new {advanced=new {adb_debug=new {mode="0"}}}});
        }
#endif
        // The TCP table supplies ownership, unlike a successful adb connect.
        [DllImport("iphlpapi.dll")]
        static extern uint GetExtendedTcpTable(IntPtr table,ref int size,bool sort,int family,int kind,uint reserved);
        static bool OwnListener(int port,int pid){
            return ListenerOwners(port,false,true).Contains(pid);
        }
        // MIB_TCPROW_OWNER_PID and MIB_TCP6ROW_OWNER_PID. Ports are in network
        // order. Only an exact IPv4 loopback binding proves device ownership.
        static IEnumerable<int> ListenerOwners(int port,bool ipv6,bool loopbackOnly){
            int family=ipv6?23:2, stride=ipv6?56:24, portOffset=ipv6?20:8;
            int size=0;
            GetExtendedTcpTable(IntPtr.Zero,ref size,false,family,3,0);
            for(int attempt=0;attempt<3 && size>=4;attempt++){
                var table=Marshal.AllocHGlobal(size);
                try{
                    uint result=GetExtendedTcpTable(table,ref size,false,family,3,0);
                    if(result==122)continue; // The listener table grew between calls.
                    if(result!=0)yield break;
                    int count=Marshal.ReadInt32(table);
                    for(int i=0;i<count;i++){
                        var row=IntPtr.Add(table,4+stride*i);
                        if(loopbackOnly && (ipv6 || Marshal.ReadInt32(row,4)!=0x0100007f))continue;
                        if(Marshal.ReadByte(row,portOffset)*256+Marshal.ReadByte(row,portOffset+1)==port)
                            yield return Marshal.ReadInt32(row,stride-4);
                    }
                    yield break;
                }finally{Marshal.FreeHGlobal(table);}
            }
        }
#if CORE
        static Process CoreProcess(){
            if(!File.Exists(CorePid))return null;
            var token=File.ReadAllText(CorePid);
            foreach(var p in Instances(CoreExe)){
                try{if(WindowToken(p)==token)return p;}catch(InvalidOperationException){}
                p.Dispose();
            }
            return null;
        }
        static string Endpoint(Process p){
            try{
                object obj=new JavaScriptSerializer().DeserializeObject(File.ReadAllText(Path.Combine(CoreDevice,@"configs\vm_config.json")));
                foreach(string key in new[]{"vm","nat","port_forward","adb","host_port"}){
                    var map=obj as Dictionary<string,object>;
                    if(map==null || !map.TryGetValue(key,out obj))return null;
                }
                int port;
                if(int.TryParse(Convert.ToString(obj),out port) && port>=1024 && port<=65535 && OwnListener(port,p.Id) && !p.HasExited)
                    return "127.0.0.1:"+port;
            }catch(IOException){}catch(ArgumentException){}
            return null;
        }
        static bool CoreOwned(){
            using(var p=CoreProcess())coreSerial=p==null?null:Endpoint(p);
            return coreSerial!=null;
        }
        const string HomeComponent="top.andows.home/.Home";
        // Only the factory system packages of the bundled image, in the owner
        // or the verified Andows clone profile. Never touch user APKs.
        static HashSet<string> SystemApps(int user){
            string list=Shell("pm list packages -s --user "+user,10000);
            var apps=new HashSet<string>(list.Replace("\r","").Split('\n').Where(x=>x.StartsWith("package:")).Select(x=>x.Substring(8)));
            if(!apps.Contains("com.android.settings"))throw new IOException("设备应用清单暂不可用，请重新启动 Android 桌面。");
            return apps;
        }
        static void PrepareProfile(int user=0){
            if(current!=Guest.Core || !CoreOwned())throw new IOException("无法确认当前安卓设备。");
            var installed=SystemApps(user);
            var extras=FactoryExtras.Where(installed.Contains).ToArray();
            if(extras.Length==0)return;
            // Do this after verifying the replacement HOME. Keep package data
            // for existing profiles and never modify the signed system image.
            foreach(string id in extras){
                if(!CoreOwned())throw new IOException("安卓设备已断开。");
                Shell("pm uninstall -k --user "+user+" "+id,20000);
            }
            if(FactoryExtras.Any(SystemApps(user).Contains))
                throw new IOException("安卓桌面初始化未完成，请关闭安卓环境后重试。");
            if(user==0)ShowCoreHome(false);
            Log("已清理独立设备的预装应用 "+extras.Length);
        }
        static void PrepareHome(){
            string path=Path.Combine(CoreRoot,"home.apk"),stamp=path+".sha256";
            byte[] bytes;
            using(var source=typeof(Engine).Assembly.GetManifestResourceStream("home.apk"))
            using(var buffer=new MemoryStream()){source.CopyTo(buffer);bytes=buffer.ToArray();}
            string digest;
            using(var sha=SHA256.Create())digest=BitConverter.ToString(sha.ComputeHash(bytes));
            if(!File.Exists(stamp) || File.ReadAllText(stamp)!=digest || !Shell("pm path top.andows.home").StartsWith("package:")){
                File.WriteAllBytes(path,bytes);
                string result=Cmd("install --user 0 --no-incremental -r "+Quote(path),60000);
                if(!result.Contains("Success")){
                    Log("桌面安装 "+result);
                    throw new IOException("Andows 桌面安装失败，请检查内置环境。");
                }
                File.WriteAllText(stamp,digest);
            }
            const string resolve="cmd package resolve-activity --brief -a android.intent.action.MAIN -c android.intent.category.HOME";
            if(!Shell(resolve).Contains(HomeComponent)){
                string reply=Shell("cmd package set-home-activity --user 0 "+HomeComponent);
                if(!Shell(resolve).Contains(HomeComponent)){
                    Log("桌面设置 "+reply);
                    throw new IOException("未能将 Andows 设置为独立设备的默认桌面。");
                }
                ShowCoreHome(false);
            }
            PrepareProfile();
        }
        static void ShowCoreHome(bool overview){
            string tasks=Shell("dumpsys activity recents | grep -E 'Recent #|Activities=' | head -80");
            string ids=LiveRecentApps(tasks);
            string result=Shell("am start --user 0 --display 0 -a android.intent.action.MAIN -c android.intent.category.HOME -n "+HomeComponent+
                " --ez overview "+(overview?"true":"false")+" --es tasks "+(ids==""?"empty":ids));
            if(result.Contains("Error:")||result.Contains("Exception"))throw new IOException("未能打开 Andows 桌面。");
        }
        static void BootCore(Action<string> status){
            if(!SharedHost.NativeX64)throw new PlatformNotSupportedException(SharedHost.Message(SharedHost.Result(HostStep.Unsupported)));
            if(!Provision.CoreReady)throw new IOException("Android 15 文件不完整，请重新运行 Andows 内置版安装包。");
            CheckCoreServer();
            if(!HostInstalled){
                if(ConfirmHost==null)throw new IOException("请在 Andows 设置中准备虚拟化组件。");
                ConfirmHost();
                status("正在校验并准备虚拟化组件");
                InstallHost();
            }
            var process=CoreProcess();
            bool cold=process==null;
            if(process==null){
                if(CoreRunning)throw new IOException("设备仍在退出或启动记录不匹配，请稍后再试。");
                status("正在启动 Android 15");
                ConfigureCore();
                process=Process.Start(new ProcessStartInfo(CoreExe,"--vm AndowsPlayer-15.0-0"){
                    WorkingDirectory=Path.GetDirectoryName(CoreExe),UseShellExecute=true,WindowStyle=ProcessWindowStyle.Hidden});
                File.WriteAllText(CorePid,WindowToken(process));
                NotifyGuard();
            }
            using(var p=process){
                var timer=Stopwatch.StartNew();
                bool refreshed=false;
                while(timer.Elapsed.TotalSeconds<150){
                    if(p.HasExited)throw new IOException("Android 15 设备意外退出（"+p.ExitCode+"）。请在设置中检测虚拟化支持。");
                    // Connecting while the host has NAT but no guest daemon can leave
                    // a stale offline transport in the shared adb server.
                    if(cold && timer.Elapsed.TotalSeconds<10){
                        status("正在启动 Android 15 · "+(int)timer.Elapsed.TotalSeconds+" 秒");
                        Thread.Sleep(1000);continue;
                    }
                    coreSerial=Endpoint(p);
                    if(coreSerial!=null){
                        // Port forwarding precedes adbd on a cold boot. A timeout
                        // during this phase should not abort the whole launch.
                        try{Run(Adb,"connect "+coreSerial,9000);}
                        catch(Exception ex){Log("等待 Android 15 调试服务 "+ex.Message);Thread.Sleep(750);continue;}
                        var health=ProbeSafely();
                        if(health==Health.Offline && !refreshed && timer.Elapsed.TotalSeconds>=16 && Endpoint(p)==coreSerial){
                            refreshed=true;
                            try{Run(Adb,"disconnect "+coreSerial,3000);}catch(Exception ex){Log(ex.Message);}
                        }
                        if(health==Health.Ready || health==Health.Setup){
                            if(health==Health.Setup){
                                Cmd("push "+Quote(Path.Combine(Data,"bridge.jar"))+" "+BridgePath+".tmp");
                                if(Shell("chmod 444 "+BridgePath+".tmp && mv "+BridgePath+".tmp "+BridgePath+" && echo ready")!="ready")
                                    throw new IOException("未能准备应用信息组件。");
                            }
                            if(cold)status("正在准备 Andows 桌面");
                            PrepareHome();
                            if(cold)PrepareDebugging();
                            PrepareKeyboard(cold);
                            Log("Android 15 就绪 PID "+p.Id+" "+coreSerial+" "+timer.ElapsedMilliseconds+" ms");
                            return;
                        }
                    }
                    status("正在连接 Android 15 · "+(int)timer.Elapsed.TotalSeconds+" 秒");
                    Thread.Sleep(750);
                }
                throw new IOException("Android 15 启动超时，请检测虚拟化支持并检查端口占用。");
            }
        }
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr window,StringBuilder value,int size);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr window,StringBuilder value,int size);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window,uint msg,IntPtr w,IntPtr l);
        static void StopCore(){
            using(var p=CoreProcess()){
                if(p==null)return;
                var serial=Endpoint(p);
                if(serial!=null && AdbEnabled)try{RegisterDevice(false);}catch(Exception ex){Log("断开本机调试 "+ex.Message);}
                if(serial!=null)RememberCoreKeyboard(serial);
                if(serial!=null)try{Run(Adb,"-s "+serial+" shell sync",8000);}catch(Exception ex){Log(ex.Message);}
                EnumWindows((window,data)=>{
                    int pid;
                    GetWindowThreadProcessId(window,out pid);
                    if(pid!=p.Id || p.HasExited)return true;
                    var cls=new StringBuilder(80);var title=new StringBuilder(120);
                    GetClassName(window,cls,80);GetWindowText(window,title,120);
                    if(cls.ToString()=="Qt5156QWindowIcon" && title.Length>0 && title.ToString()!="MuMuNxDevice")
                        PostMessage(window,16,IntPtr.Zero,IntPtr.Zero);
                    return true;
                },IntPtr.Zero);
                if(!p.WaitForExit(30000))throw new IOException("Android 15 仍在关闭中，已保留设备进程以保护应用数据。");
                File.Delete(CorePid);
                if(serial!=null && !System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(x=>"127.0.0.1:"+x.Port==serial))
                    Run(Adb,"disconnect "+serial,5000);
            }
        }
#else
        internal static readonly bool CoreEdition=false;
        static bool CoreRunning {get{return false;}}
        static bool CoreOwned(){coreSerial=null;return false;}
        static void ShowCoreHome(bool overview){throw new IOException("需要 Android 15 内置版。");}
        static void BootCore(Action<string> status){throw new IOException("此应用需要 Andows 的 Android 15 内置版。");}
        static void StopCore(){}
#endif
    }
}
