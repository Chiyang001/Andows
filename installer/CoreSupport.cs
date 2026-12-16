using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Threading;

[assembly: AssemblyTitle("Andows 安卓虚拟化支持")]
[assembly: AssemblyProduct("Andows")]
[assembly: AssemblyCompany("炽阳001")]
[assembly: AssemblyVersion("0.2.0.1")]

namespace Andows {
    // The entry point accepts no paths, processes, or other parameters from the caller.
    internal sealed class CoreSupport {
        internal interface ISystem {
            bool NativeX64 {get;}
            string Server {get;}
            string Driver {get;}
            bool DriverKey {get;}
            int Register(HostStep step,string folder);
        }
        sealed class WindowsSystem : ISystem {
            public bool NativeX64 {get{return SharedHost.NativeX64;}}
            public string Server {get{return SharedHost.RegisteredService;}}
            public string Driver {get{return SharedHost.RegisteredDriver;}}
            public bool DriverKey {get{return SharedHost.DriverKeyExists;}}
            public int Register(HostStep step,string folder){
                string path,args="";
                switch(step){
                    case HostStep.Server:
                        path=Path.Combine(folder,SharedHost.Service);args="/RegServer";break;
                    case HostStep.Class:
                    case HostStep.Proxy:
                        path=Path.Combine(Environment.SystemDirectory,"regsvr32.exe");
                        args="/s \""+Path.Combine(folder,step==HostStep.Class?"VBoxC.dll":"VBoxProxyStub.dll")+"\"";break;
                    case HostStep.Driver:path=Path.Combine(folder,"SUPInstall.exe");break;
                    default:throw new InvalidOperationException();
                }
                var info=new ProcessStartInfo(path,args){WorkingDirectory=folder,UseShellExecute=false,CreateNoWindow=true};
                info.EnvironmentVariables["PATH"]=Environment.SystemDirectory+";"+Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                using(var process=Process.Start(info)){
                    if(!process.WaitForExit(120000))return SharedHost.Result(HostStep.Pending);
                    return process.ExitCode==0?0:SharedHost.Result(step,process.ExitCode);
                }
            }
        }

        // Every byte below comes from this helper's embedded payload. An existing
        // file must match before any registration is attempted. Never overwrite it.
        sealed class Payload : IDisposable {
            readonly Dictionary<string,ZipArchiveEntry> files=new Dictionary<string,ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
            readonly List<FileStream> locked=new List<FileStream>();
            internal Payload(ZipArchive archive){
                foreach(var entry in archive.Entries){
                    if(entry.Name!=entry.FullName || String.IsNullOrEmpty(entry.Name) ||
                        entry.Name.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || entry.Name=="." || entry.Name=="..")
                        throw new InvalidDataException();
                    files.Add(entry.Name,entry);
                }
            }
            static void NoLink(string path){
                if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
            }
            internal void Verify(string path,string name){
                NoLink(path);
                var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
                locked.Add(file);
                using(var src=files[name].Open())
                using(var hash=SHA256.Create()){
                    if(file.Length!=files[name].Length || !hash.ComputeHash(file).SequenceEqual(hash.ComputeHash(src)))
                        throw new InvalidDataException();
                }
            }
            internal void Scan(string folder,string[] names){
                if(names.Any(n=>!files.ContainsKey(n)))throw new InvalidDataException();
                if(!Directory.Exists(folder))return;
                NoLink(folder);
                foreach(string path in Directory.GetFileSystemEntries(folder)){
                    string name=Path.GetFileName(path);
                    if(!names.Contains(name,StringComparer.OrdinalIgnoreCase) || Directory.Exists(path))throw new InvalidDataException();
                    Verify(path,name);
                }
            }
            internal void Complete(string folder,string[] names){
                Directory.CreateDirectory(folder);
                NoLink(folder);
                foreach(string name in names){
                    string path=Path.Combine(folder,name);
                    if(locked.Any(f=>String.Equals(f.Name,path,StringComparison.OrdinalIgnoreCase)))continue;
                    // A power loss must never leave a truncated DLL under its final name.
                    string staging=Path.Combine(Path.GetDirectoryName(folder),"Andows-"+Guid.NewGuid().ToString("N")+".tmp");
                    using(var src=files[name].Open()){
                        using(var dst=new FileStream(staging,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                            src.CopyTo(dst);
                    }
                    File.Move(staging,path);
                    Verify(path,name);
                }
                if(Directory.GetFileSystemEntries(folder).Length!=names.Length)throw new InvalidDataException();
            }
            public void Dispose(){foreach(var file in locked)file.Dispose();}
        }

        static string[] Names(string group){
            using(var input=new StreamReader(typeof(CoreSupport).Assembly.GetManifestResourceStream(group+".txt")))
                return input.ReadToEnd().Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
        }
        static bool Same(string left,string right){
            return String.Equals(left,right,StringComparison.OrdinalIgnoreCase);
        }
        static bool DriverLocation(string path,string expected){
            return Same(path,expected) || Same(path,Path.Combine(Environment.SystemDirectory,"drivers",SharedHost.Driver));
        }
        static bool DriverReady(ISystem system,string expected){
            var driver=system.Driver;
            return DriverLocation(driver,expected) && File.Exists(driver);
        }

        internal static int Install(string root,ISystem system){
            var step=HostStep.Files;
            try{
                if(!system.NativeX64)return SharedHost.Result(HostStep.Unsupported);
                string host=Path.Combine(root,"Hypervisor"),drivers=Path.Combine(root,"LoadedDrivers");
                string serverPath=Path.Combine(host,SharedHost.Service),driverPath=Path.Combine(drivers,SharedHost.Driver);
                string server=system.Server,driver=system.Driver;
                if((server!="" && !Same(server,serverPath)) || (system.DriverKey && !DriverReady(system,driverPath)))
                    return SharedHost.Result(HostStep.OtherPath);
                bool needsDriver=!system.DriverKey;
                if(!needsDriver && Same(server,serverPath) && File.Exists(serverPath) &&
                    File.Exists(Path.Combine(host,"VBoxC.dll")) && File.Exists(Path.Combine(host,"VBoxProxyStub.dll")))return 0;
                if(Directory.Exists(root) && (File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)
                    return SharedHost.Result(HostStep.Mismatch);

                step=HostStep.Payload;
                var serviceFiles=Names("service");
                var driverFiles=Names("driver");
                using(var stream=typeof(CoreSupport).Assembly.GetManifestResourceStream("components.zip"))
                using(var archive=new ZipArchive(stream,ZipArchiveMode.Read))
                using(var payload=new Payload(archive)){
                    step=HostStep.Files;
                    // Check both locations before changing either. A failed install
                    // may leave just the service files, or a complete unregistered driver.
                    payload.Scan(host,serviceFiles);
                    if(needsDriver)payload.Scan(drivers,driverFiles);
                    else payload.Verify(driver,SharedHost.Driver);
                    payload.Complete(host,serviceFiles);
                    if(!Same(system.Server,server))return SharedHost.Result(HostStep.OtherPath);
                    foreach(var registration in new[]{HostStep.Server,HostStep.Class,HostStep.Proxy}){
                        if(registration==HostStep.Server && server!="")continue;
                        step=registration;
                        int result=system.Register(step,host);
                        if(result!=0)return result;
                    }
                    if(!Same(system.Server,serverPath))return SharedHost.Result(HostStep.ServiceCheck);
                    if(needsDriver){
                        step=HostStep.Files;
                        if(system.DriverKey)return SharedHost.Result(HostStep.OtherPath);
                        payload.Complete(drivers,driverFiles);
                        if(system.DriverKey)return SharedHost.Result(HostStep.OtherPath);
                        step=HostStep.Driver;
                        int result=system.Register(step,drivers);
                        if(result!=0)return result;
                    }
                    return DriverReady(system,driverPath)?0:SharedHost.Result(HostStep.DriverCheck);
                }
            }catch(InvalidDataException){return SharedHost.Result(step==HostStep.Payload?step:HostStep.Mismatch);}
            catch(UnauthorizedAccessException e){return SharedHost.Result(HostStep.Access,e.HResult);}
            catch(Win32Exception e){return SharedHost.Result(step,e.NativeErrorCode);}
            catch(Exception e){return SharedHost.Result(step,e.HResult);}
        }

        static int Main(){
            try{
                using(var id=WindowsIdentity.GetCurrent())
                    if(!new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator))return SharedHost.Result(HostStep.Access,5);
                using(var gate=new Mutex(false,@"Global\Andows.Android15.HostSetup")){
                    try{if(!gate.WaitOne(0))return SharedHost.Result(HostStep.Busy);}
                    catch(AbandonedMutexException){}
                    try{return Install(SharedHost.Root,new WindowsSystem());}
                    finally{gate.ReleaseMutex();}
                }
            }catch(Exception e){return SharedHost.Result(HostStep.Access,e.HResult);}
        }
    }
}
