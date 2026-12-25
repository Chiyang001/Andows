using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;

namespace Andows {
    internal sealed class DeviceOptions {
        public int Cpu {get;set;}
        public int Memory {get;set;}
        public int Width {get;set;}
        public int Height {get;set;}
        public int Dpi {get;set;}
        public int Fps {get;set;}
        public bool Vsync {get;set;}
        internal static readonly int[] Rates={30,45,60,90,120};
        internal static readonly int[] Densities={160,200,240,280,320,360,420,480};
        internal static readonly int[] Widths={960,1280,1600,1920,2560};
        internal static int CpuLimit {get{return Math.Min(16,Math.Max(2,Environment.ProcessorCount));}}
        internal static DeviceOptions Defaults(){
            return new DeviceOptions{Cpu=Math.Min(4,CpuLimit),Memory=Math.Min(4,Engine.MemoryLimit),
                Width=1920,Height=1080,Dpi=280,Fps=60};
        }
        static string FileName {get{return Path.Combine(Engine.Data,"device-settings.json");}}
        bool Valid(){
            return Cpu>=2 && Cpu<=CpuLimit && Memory>=2 && Memory<=Engine.MemoryLimit &&
                Widths.Contains(Width) && Height==Width*9/16 && Densities.Contains(Dpi) && Rates.Contains(Fps);
        }
        internal static DeviceOptions Load(){
            if(File.Exists(FileName)){
                try{
                    var value=new JavaScriptSerializer().Deserialize<DeviceOptions>(File.ReadAllText(FileName));
                    if(value!=null && value.Valid())return value;
                }catch(Exception ex){Engine.Log("读取模拟器配置 "+ex.Message);}
            }
            return Defaults();
        }
        internal void Save(){
            if(!Valid())throw new IOException("所选参数超出本机支持范围。");
            Directory.CreateDirectory(Engine.Data);
            string temp=FileName+"."+Guid.NewGuid().ToString("N");
            try{
                File.WriteAllText(temp,new JavaScriptSerializer().Serialize(this));
                if(File.Exists(FileName))File.Replace(temp,FileName,null);
                else File.Move(temp,FileName);
            }finally{File.Delete(temp);}
        }
    }
    internal static partial class Engine {
        internal static int MemoryLimit {
            get{
                var m=new MemoryStatus{Length=(uint)Marshal.SizeOf(typeof(MemoryStatus))};
                return GlobalMemoryStatusEx(ref m)?Math.Max(2,Math.Min(16,(int)(m.Total>>30)-2)):4;
            }
        }
        static string RootPreference {get{return Path.Combine(Data,"android15","enable-root");}}
        static string AdbPreference {get{return Path.Combine(Data,"android15","enable-adb");}}
        internal static bool RootEnabled {get{return CoreEdition && File.Exists(RootPreference);}}
        internal static bool AdbEnabled {get{return CoreEdition && File.Exists(AdbPreference);}}
        internal static bool AutoSnap {
            get{return !File.Exists(Path.Combine(Data,"disable-sidebar-snap"));}
            set{WritePreference(Path.Combine(Data,"disable-sidebar-snap"),!value);}
        }
        internal static bool AutoShortcuts {
            get{return !File.Exists(Path.Combine(Data,"disable-auto-shortcuts"));}
            set{WritePreference(Path.Combine(Data,"disable-auto-shortcuts"),!value);}
        }
        internal static bool RememberSize {
            get{return !File.Exists(Path.Combine(Data,"auto-desktop-size"));}
            set{WritePreference(Path.Combine(Data,"auto-desktop-size"),!value);}
        }
        static void WritePreference(string file,bool enabled){
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            if(enabled)File.WriteAllText(file,"1");
            else File.Delete(file);
        }
        internal static void SetRoot(bool enabled){
            if(!CoreEdition)throw new InvalidOperationException("此功能适用于 Android 15 内置版。");
            WritePreference(RootPreference,enabled);
        }
        internal static bool DeviceOnline {get{return CoreRunning;}}
        internal static string LocalEndpoint {
            get{try{return CoreOwned()?coreSerial:null;}catch(IOException){return null;}}
        }
        // Use the ADB host protocol for this single device. Invoking an arbitrary
        // client against an existing SDK server can restart it on a version mismatch.
        static string ReadAdb(NetworkStream stream,int count){
            var bytes=new byte[count];
            for(int pos=0;pos<count;){
                int read=stream.Read(bytes,pos,count-pos);
                if(read==0)throw new IOException("本机 ADB 服务已断开。");
                pos+=read;
            }
            return Encoding.UTF8.GetString(bytes);
        }
        static void RegisterDevice(bool enable){
            if(current!=Guest.Core || !CoreOwned())throw new IOException("找不到当前安卓设备。");
            if(!System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(p=>p.Port==5037)){
                if(!enable)return;
                // Only the shared server uses the conventional SDK port.
                try{current=Guest.Standard;Run(Adb,"start-server",8000);}
                finally{current=Guest.Core;}
            }
            // Some SDK servers automatically discover the same VM on 5555.
            // Disconnect only an alias backed by this installation's process.
#if CORE
            using(var owner=CoreProcess()){
                if(owner!=null && OwnListener(5555,owner.Id))SendRegistration("emulator-5554",false);
            }
#endif
            SendRegistration(coreSerial,enable);
        }
        static void SendRegistration(string serial,bool enable){
            string command=(enable?"host:connect:":"host:disconnect:")+serial;
            using(var client=new TcpClient{SendTimeout=4000,ReceiveTimeout=8000}){
                client.Connect(IPAddress.Loopback,5037);
                using(var stream=client.GetStream()){
                    var bytes=Encoding.ASCII.GetBytes(command.Length.ToString("X4")+command);
                    stream.Write(bytes,0,bytes.Length);
                    string status=ReadAdb(stream,4);
                    if(status!="OKAY" && status!="FAIL")throw new IOException("本机 5037 端口被占用。");
                    int length;
                    if(!Int32.TryParse(ReadAdb(stream,4),System.Globalization.NumberStyles.HexNumber,null,out length))
                        throw new IOException("本机 ADB 服务没有响应。");
                    string reply=ReadAdb(stream,length);
                    if(!enable && (reply.Contains("no such device") || reply.Contains("not found")))return;
                    if(status!="OKAY" || (enable && !reply.Contains("connected to "+serial)))
                        throw new IOException("无法更新本机 ADB 连接，请检查 5037 端口。");
                }
            }
        }
        static void ApplyAdb(bool enabled){
            if(current!=Guest.Core || !CoreOwned())throw new IOException("安卓设备正在启动或关闭，请稍后重试。");
            string value=enabled?"1":"0";
            if(Shell("settings put global adb_enabled "+value+" && settings get global adb_enabled")!=value)
                throw new IOException("无法更改安卓调试设置。");
            RegisterDevice(enabled);
        }
        internal static void SetAdb(bool enabled){
            if(!CoreEdition)throw new InvalidOperationException("此功能适用于 Android 15 内置版。");
            Locked(delegate{
                var previous=current;
                bool old=AdbEnabled;
                try{
                    current=Guest.Core;
                    if(CoreRunning)ApplyAdb(enabled);
                    WritePreference(AdbPreference,enabled);
                }catch{
                    try{if(CoreOwned())ApplyAdb(old);}catch(Exception e){Log("恢复调试设置 "+e.Message);}
                    throw;
                }finally{current=previous;}
            });
        }
        static void PrepareDebugging(){
            try{
                if(AdbEnabled)ApplyAdb(true);
                else if(Shell("settings get global adb_enabled")=="1")ApplyAdb(false);
            }catch(Exception e){Log("本机调试连接 "+e.Message);}
        }
    }
}
