#if CORE
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Andows {
    // The elevated setup and the desktop process use the same 64-bit view and exit codes.
    internal enum HostStep {
        Success, Files, OtherPath, Mismatch, Unsupported, Busy, Server, Class, Proxy,
        ServiceCheck, Driver, DriverCheck, Access, Payload, Pending
    }

    internal static class SharedHost {
        const string ServerKey=@"SOFTWARE\Classes\CLSID\{50859a2f-a5dd-4fcd-b107-ff2a37b33e4a}\LocalServer32";
        const string DriverKey=@"SYSTEM\CurrentControlSet\Services\MuMuNxSup";
        internal const string Service="MuMuNxSVC.exe", Driver="MuMuNxSup.sys";
        internal static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"MuMuNxVbox");
        internal static readonly string ServicePath=Path.Combine(Root,"Hypervisor",Service);
        internal static readonly string DriverPath=Path.Combine(Root,"LoadedDrivers",Driver);

        [DllImport("kernel32.dll", SetLastError=true)]
        static extern bool IsWow64Process2(IntPtr process,out ushort guest,out ushort native);
        internal static bool NativeX64 {
            get{
                try {
                    ushort guest,native;
                    using(var process=Process.GetCurrentProcess())
                        return IsWow64Process2(process.Handle,out guest,out native) && native==0x8664;
                }catch(EntryPointNotFoundException){
                    // Windows 10 releases before IsWow64Process2 did not emulate x64 on ARM.
                    return Environment.Is64BitProcess;
                }
            }
        }
        static string Read(string path,string name){
            using(var key=Registry.LocalMachine.OpenSubKey(path)){
                if(key==null)return "";
                object value=key.GetValue(name,"");
                return value as string ?? "(invalid)";
            }
        }
        internal static string RegisteredService {get{return Read(ServerKey,"").Trim().Trim('"');}}
        internal static string RegisteredDriver {
            get{
                string value=Read(DriverKey,"ImagePath").Trim().Trim('"');
                if(value.StartsWith(@"\??\",StringComparison.Ordinal))return value.Substring(4);
                if(value.StartsWith(@"\SystemRoot\",StringComparison.OrdinalIgnoreCase))
                    return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),value.Substring(12));
                return value;
            }
        }
        internal static bool DriverKeyExists {
            get{using(var key=Registry.LocalMachine.OpenSubKey(DriverKey))return key!=null;}
        }
        internal static bool Installed {
            get{
                if(!NativeX64)return false;
                string server=RegisteredService,driver=RegisteredDriver;
                if(!File.Exists(server) || !File.Exists(driver))return false;
                string folder=Path.GetDirectoryName(server);
                return File.Exists(Path.Combine(folder,"VBoxC.dll")) && File.Exists(Path.Combine(folder,"VBoxProxyStub.dll"));
            }
        }
        internal static int Result(HostStep step,int detail=0){
            return ((int)step<<16) | (detail&0xffff);
        }
        internal static string Message(int code){
            var step=(HostStep)(code>>16);
            string error;
            switch(step){
                case HostStep.Unsupported:return "Android 15 内置版需要原生 x64 Windows。当前系统无法加载随包的 x64 驱动。";
                case HostStep.Busy:return "已有虚拟化组件安装任务，请等待完成后再试。";
                case HostStep.OtherPath:return "已有其他路径的虚拟化组件或驱动记录不完整。已保留原组件，请先用原安装程序修复。";
                case HostStep.Mismatch:return "共享目录含有其他文件、链接或不同版本的组件。已保留原文件，请先修复已有组件。";
                case HostStep.Payload:return "虚拟化组件校验失败，请重新下载并运行 Andows 安装包。";
                case HostStep.ServiceCheck:return "服务注册后未检测到预期的系统记录。请重启 Windows，再运行「检测与修复」。";
                case HostStep.DriverCheck:return "驱动安装后未检测到预期的系统记录。请重启 Windows，再运行「检测与修复」。";
                case HostStep.Pending:return "组件安装仍未完成，请稍后运行「检测与修复」。";
                case HostStep.Server:error="虚拟化服务注册失败（R1）";break;
                case HostStep.Class:error="虚拟化接口注册失败（R2）";break;
                case HostStep.Proxy:error="虚拟化代理注册失败（R3）";break;
                case HostStep.Driver:error="虚拟化驱动安装失败（D1）";break;
                case HostStep.Access:error="无法访问系统组件目录，请确认管理员授权";break;
                case HostStep.Files:error="共享组件文件准备失败";break;
                default:error="虚拟化组件安装未完成";break;
            }
            return error+"，错误代码 0x"+(code&0xffff).ToString("X4")+"。请重启 Windows 后运行「检测与修复」。";
        }
    }
}
#endif
