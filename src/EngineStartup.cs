using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Andows {
    internal static partial class Engine {
        const long GiB=1024L*1024*1024;
        static string SoftwareMarker {get{return Path.Combine(Avd,"Andows.software");}}
        internal static bool Compatibility {
            get{
#if WIN7
                return true;
#else
                return File.Exists(SoftwareMarker);
#endif
            }
            set{
                Directory.CreateDirectory(Avd);
                if(value)File.WriteAllText(SoftwareMarker,"");
                else File.Delete(SoftwareMarker);
            }
        }
#if WIN7
        const string PlatformHelp="请开启 BIOS 中的处理器虚拟化，检查 Win7 兼容的 Google AEHD 1.7 或 Intel HAXM 驱动是否可用，然后重启电脑。";
        const string CompatGraphics=" -gpu swiftshader_indirect -feature -Vulkan";
#else
        const string PlatformHelp="请检查 BIOS 中的处理器虚拟化，并在「启用或关闭 Windows 功能」中开启「Windows 虚拟机监控程序平台」，重启电脑后重试。";
        const string CompatGraphics=" -gpu swiftshader -feature -Vulkan";
#endif
        static int DataDiskSize(long free){
            // The first boot creates a raw partition before converting it to QCOW2.
            // Leave room for the OS, guest cache and filesystem overhead.
            foreach(int size in new[]{48,32,24,14,10,6,4})
                if(free>=(size+4)*GiB)return size;
            return 0;
        }

        static void PrepareDevice(string folder,string ini){
            string file=Path.Combine(folder,"config.ini");
            bool fresh=!File.Exists(Path.Combine(folder,"userdata-qemu.img")) &&
                       !File.Exists(Path.Combine(folder,"userdata-qemu.img.qcow2"));
            if(fresh){
                long free=new DriveInfo(Path.GetPathRoot(folder)).AvailableFreeSpace;
                int size=DataDiskSize(free);
                if(size==0)throw new IOException("创建安卓设备需要至少 8 GiB 可用空间。请先清理 "+Path.GetPathRoot(folder)+" 盘。");
#if WIN7
                size=Math.Min(size,14);
#endif
                if(Play)size=Math.Min(size,14);
                string config=File.ReadAllText(Path.Combine(Data,"config.ini")).Replace("=Andows","="+Profile)
                    .Replace("android-34","android-"+GuestApi).Replace("disk.dataPartition.size=48G","disk.dataPartition.size="+size+"G");
                if(Play)config=config.Replace("google_apis","google_apis_playstore").Replace("Google APIs","Google Play\nPlayStore.enabled=true");
                File.WriteAllText(file,config);
                Log(Profile+" 新设备数据分区 "+size+" GiB");
            }
            if(!File.Exists(file))throw new IOException("安卓设备配置缺失。已保留数据，请从设置中打开「环境与日志目录」检查设备配置。");
            if(!File.Exists(ini) || fresh || !File.ReadAllText(ini).Contains("path="+folder+"\n")){
                File.WriteAllText(ini,"avd.ini.encoding=UTF-8\npath="+folder+"\ntarget=android-"+GuestApi+"\n");
                File.Delete(Saved); // a moved AVD must boot with its new paths
            }
        }

        // Preserve useful diagnostics only. Normal emulator output includes ADB public
        // keys, IP addresses, environment details and authenticated console paths.
        sealed class BootTrace {
            readonly Queue<string> lines=new Queue<string>();
            int ended;
            public void Receive(object sender,DataReceivedEventArgs args){
                string line=args.Data;
                lock(lines){
                    if(line==null){ended++;Monitor.PulseAll(lines);return;}
                    if(line.Length>1024 || Regex.IsMatch(line,@"(?i)adb.*key|token|password|authorization|private key|public key"))return;
                    if(!Regex.IsMatch(line,@"(?i)warn|error|fail|fatal|panic|cannot|not enough|insufficient|missing|denied|invalid|unknown option|requires|could not|aborted|out of memory|no space|not supported|already running|not found"))return;
                    if(lines.Count>=32)lines.Dequeue();
                    lines.Enqueue(line.Trim());
                }
            }
            public string Report(bool exited){
                lock(lines){
                    for(int i=0;exited && ended<2 && i<2;i++)Monitor.Wait(lines,350);
                    string text=String.Join("\n",lines);
                    if(text.Length>0)Log(Profile+" 引擎诊断\n"+text);
                    return text;
                }
            }
        }

        static string StartupIssue(string output,int code){
            string text=output.ToLowerInvariant();
            if(Regex.IsMatch(text,@"not enough (free )?(disk )?space|insufficient (free )?(disk )?space|no space left|disk (space|is full)|disk full|has(sufficient)?diskspace.*(fail|error)"))
                return "安卓环境所在磁盘空间不足。请清理 "+Path.GetPathRoot(Data)+" 盘后重试。";
            if(Regex.IsMatch(text,@"requires hardware acceleration|failed to (initialize|create).*(whpx|haxm|hypervisor)|whpx.*(fail|error)|hypervisor.*(not installed|not available|not usable)|vt-x is disabled|svm is disabled|acceleration.*not supported"))
                return PlatformHelp;
            if(Regex.IsMatch(text,@"broken avd|unknown avd|avd.*not found|missing kernel|invalid sdk root|cannot find.*(system\.img|kernel-ranchu)|unknown option|could not load pc bios"))
                return "安卓引擎或设备配置不完整。请关闭环境后覆盖安装对应的离线版，保留应用数据。";
            if(Regex.IsMatch(text,@"already running|multiple emulators|another emulator instance|failed to (get|acquire).*lock|address already in use|port .*in use|cannot bind"))
                return "安卓设备或端口正被占用。请等待上次关闭完成后重试。";
            if(Regex.IsMatch(text,@"permission denied|access is denied|read-only file system"))
                return "安卓环境目录无法写入。请检查当前用户对数据目录的访问权限。";
            if(code==unchecked((int)0xC0000135) || code==unchecked((int)0xC0000139) || Regex.IsMatch(text,@"(msvcp|vcruntime|ucrtbase).*\.dll"))
                return "缺少或无法加载运行库。请检查 Windows 更新、通用 CRT 和 Visual C++ x64 运行库，并覆盖安装离线版。";
            return null;
        }

        static bool AllocationFailed(string text){
            return Regex.IsMatch(text,@"(?i)out of memory|not enough (physical )?(ram|memory)|cannot allocate memory|could not allocate|failed to allocate.*(ram|memory)|paging file|commit limit|insufficient (ram|memory)");
        }
        static Exception BootFailure(int code,string trace,bool compatible){
            string reason=StartupIssue(trace,code);
            if(reason==PlatformHelp)return new PlatformException(PlatformHelp);
            if(reason==null && AllocationFailed(trace))reason="系统无法分配安卓所需内存。请关闭占用内存较多的程序，并检查系统分页文件。";
            if(reason==null)reason=compatible?"切换图形渲染后仍未能启动安卓环境。":"安卓环境未能启动。";
            return new Exception(reason+"\n\n退出码 "+code+"。请在设置中打开「环境与日志目录」，查看 Andows.log 的「引擎诊断」。");
        }

        static Process LaunchGuest(bool quick,bool fresh,string hardware,bool compatible,BootTrace trace,Action<string> status){
            if(Listening())throw new Exception("安卓端口 "+Port+" 或 "+(Port+1)+" 已被占用，未更改其他设备。");
            var drive=new DriveInfo(Path.GetPathRoot(Data));
            Log(Profile+" 环境所在盘可用 "+(drive.AvailableFreeSpace/GiB)+" GiB");
            string accel=Run(Emulator,"-accel-check",12000);
            Log(Profile+" 虚拟化检测 "+accel.Replace("\r","").Replace("\n"," "));
            if(String.IsNullOrWhiteSpace(accel))throw new Exception("安卓引擎自检未能运行。请检查运行库是否完整，或重新安装对应的离线版。");
            if(!Regex.IsMatch(accel,@"accel:\s*0\b"))throw new PlatformException(PlatformHelp);
            status(compatible?"正在调整图形渲染并启动安卓":fresh?(current==Guest.Large?"首次准备大容量游戏环境":"首次启动，正在准备简体中文环境"):quick?"正在快速恢复安卓环境":"正在启动安卓系统");
            File.Delete(Saved);
            string args="-avd "+Profile+" -port "+Port+" -no-window -no-boot-anim -timezone Asia/Shanghai";
#if !WIN7
            args+=" -no-metrics";
#endif
            // In headless mode "auto" can select software even on a healthy GPU.
            args+=compatible?CompatGraphics:" -gpu host";
            args+=hardware;
            if(compatible || drive.AvailableFreeSpace<16*GiB)args+=" -no-snapshot";
            else if(!quick)args+=" -no-snapshot-load";
#if WIN7
            // 32.1.11 misreads non-ASCII absolute paths for both the PC BIOS and
            // VerifiedBootParams.textproto. Resolve both from the emulator directory.
            // Keep -qemu last so the launcher still sees every Android option.
            args+=" -sysdir ../system-images/android-"+GuestApi+(Play?"/google_apis_playstore":"/google_apis")+"/x86_64 -qemu -L lib/pc-bios";
#endif
            Log(Profile+(quick?" 快速恢复 ":" 完整启动 ")+args);
            var info=StartInfo(Emulator,args);
            info.RedirectStandardOutput=info.RedirectStandardError=true;
            info.StandardOutputEncoding=info.StandardErrorEncoding=Encoding.UTF8;
            var process=new Process{StartInfo=info};
            process.OutputDataReceived+=trace.Receive;
            process.ErrorDataReceived+=trace.Receive;
            try{
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                return process;
            }catch{process.Dispose();throw;}
        }
    }
}
