using System;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Andows {
    internal sealed class PlatformException:Exception {
        internal PlatformException(string message):base(message){}
    }
    internal static partial class Engine {
        internal enum Fix { None, Platform, Launch, Host }
        internal class Diagnostic {
            public string Message;
            public Fix Repair=Fix.None;
        }
        static string Wmi(string table,string field){
            try{
                using(var query=new ManagementObjectSearcher("SELECT "+field+" FROM "+table))
                using(var result=query.Get()){
                    foreach(ManagementObject entry in result)using(entry)return Convert.ToString(entry[field]);
                }
            }catch(Exception ex){Log("虚拟化状态 "+ex.Message);}
            return "";
        }
        internal static Diagnostic PlatformPlan(bool accelerated,bool active,string firmware,string feature,bool off){
            if(accelerated)return new Diagnostic{Message="安卓引擎的硬件加速自检通过，无需更改 Windows 功能。"};
#if WIN7
            return new Diagnostic{Message=PlatformHelp};
#else
            if(!active && firmware=="False")return new Diagnostic{Message="未检测到固件虚拟化。请保存工作并进入 UEFI / BIOS，在 CPU 设置中开启 Intel VT-x 或 AMD SVM，保存并重启，再运行检测。"};
            if(feature=="2" || feature=="3")
                return new Diagnostic{Repair=Fix.Platform,Message="硬件加速自检未通过，Windows 虚拟机监控程序平台尚未启用。\n\n是否以管理员权限启用此功能及其依赖？Windows 可能需要联网获取组件。完成后请自行重启。"};
            if(!active && off)return new Diagnostic{Repair=Fix.Launch,Message="检测到当前 Windows 启动项禁止启动虚拟机监控程序。是否以管理员权限将 hypervisorlaunchtype 设为 Auto？将在下次重启时生效，可能影响其他虚拟机软件。"};
            return new Diagnostic{Message=PlatformHelp+"\n\n如果刚刚启用了平台，请先重启。若仍失败，请确认当前启动项允许自动启动 Hypervisor，或检查宿主机是否支持嵌套虚拟化。"};
#endif
        }
        internal static Diagnostic DiagnoseHost(){
#if CORE
            if(!SharedHost.NativeX64)return new Diagnostic{Message=SharedHost.Message(SharedHost.Result(HostStep.Unsupported))};
            if(!Provision.CoreReady)return new Diagnostic{Message="Android 15 引擎文件不完整，请重新运行内置版安装包。"};
            if(Wmi("Win32_ComputerSystem","HypervisorPresent")!="True" && Wmi("Win32_Processor","VirtualizationFirmwareEnabled")=="False")
                return PlatformPlan(false,false,"False","",false);
            if(!HostInstalled)return new Diagnostic{Repair=Fix.Host,Message=HostPrompt};
            if(!Provision.PlayRuntimeReady)return new Diagnostic{Message="Android 15 文件、虚拟化驱动和服务已安装。打开应用时会自动启动设备。"};
#endif
            string accel=Run(Emulator,"-accel-check",12000);
            if(Regex.IsMatch(accel,@"accel:\s*0\b"))return PlatformPlan(true,false,"","",false);
            if(String.IsNullOrWhiteSpace(accel))return new Diagnostic{Message="模拟器未能执行自检，请检查 Visual C++ x64 运行库和引擎文件。"};
            bool active=Wmi("Win32_ComputerSystem","HypervisorPresent")=="True";
            string firmware=Wmi("Win32_Processor","VirtualizationFirmwareEnabled");
            string feature=Wmi("Win32_OptionalFeature WHERE Name='HypervisorPlatform'","InstallState");
            bool off=false;
            if(!active)try{
                off=Regex.IsMatch(Run(Path.Combine(Environment.SystemDirectory,"bcdedit.exe"),"/enum {current}",6000),
                    @"(?im)^\s*hypervisorlaunchtype\s+off\s*$");
            }catch(Exception e){Log(e.Message);}
            Log("加速自检失败 Hypervisor="+active+" Firmware="+firmware+" Platform="+feature+" LaunchOff="+off);
            return PlatformPlan(false,active,firmware,feature,off);
        }
        internal static void RepairHost(Fix fix){
#if CORE
            if(fix==Fix.Host){InstallHost();return;}
#endif
            if(fix!=Fix.Platform && fix!=Fix.Launch)return;
            bool enable=fix==Fix.Platform;
            var info=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,enable?"dism.exe":"bcdedit.exe"),
                enable?"/Online /Enable-Feature /FeatureName:HypervisorPlatform /All /NoRestart":"/set {current} hypervisorlaunchtype auto"){
                    UseShellExecute=true,Verb="runas",WorkingDirectory=Environment.SystemDirectory,WindowStyle=ProcessWindowStyle.Hidden
                };
            using(var p=Process.Start(info)){
                p.WaitForExit();
                Log("Windows "+fix+" 退出码 "+p.ExitCode);
                if(p.ExitCode!=0 && p.ExitCode!=3010)throw new IOException("Windows 未能完成操作，退出码 "+p.ExitCode+"。请检查 Windows 更新及功能状态后重试。");
            }
        }
    }
    internal partial class App {
        static bool diagnosing;
        static async void Diagnose(Window owner){
            if(diagnosing)return;
            if(!Engine.CoreEdition && !Provision.Ready){
                if(owner!=window)owner.Close();
                Start("warm");
                return;
            }
            diagnosing=true;
            bool keepOpen=true;
            System.ComponentModel.CancelEventHandler block=(s,e)=>{if(keepOpen)e.Cancel=true;};
            owner.Closing+=block;
            var button=owner.FindName("Diagnose") as Button;
            if(button!=null){button.IsEnabled=false;button.Content="正在检测";}
            try{
                var plan=await Task.Run(()=>Engine.DiagnoseHost());
                bool repair=plan.Repair!=Engine.Fix.None;
                string message=plan.Message;
                if(MessageBox.Show(owner,message,"安卓环境检测",repair?MessageBoxButton.YesNo:MessageBoxButton.OK,
                    MessageBoxImage.Information,repair?MessageBoxResult.No:MessageBoxResult.OK)==MessageBoxResult.Yes){
                    if(button!=null)button.Content=plan.Repair==Engine.Fix.Host?"正在修复":"正在启用";
                    await Task.Run(()=>Engine.RepairHost(plan.Repair));
                    MessageBox.Show(owner,plan.Repair==Engine.Fix.Host?
                        "已确认虚拟化服务和驱动注册完成。请启动 Android 桌面。如仍无法启动，请重启 Windows 后再试。":
                        "已完成操作。请保存工作，重启 Windows 后再次打开 Andows。","安卓环境");
                }
            }catch(System.ComponentModel.Win32Exception e){
                if(e.NativeErrorCode!=1223)Error(e);
            }catch(Exception ex){Error(ex);}
            finally{
                keepOpen=false;owner.Closing-=block;diagnosing=false;
                if(button!=null){button.IsEnabled=true;button.Content="检测与修复";}
                if(standalone && !busy)owner.Close();
            }
        }
    }
}
