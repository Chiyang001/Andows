using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Linq;
using System.Threading;

namespace Andows {
    // Both editions validate and extract the same archives.
    internal static partial class Provision {
#if ONLINE
        internal const string Missing="首次打开应用时需下载约 1.89 GiB 组件";
#else
        internal const string Missing="请运行离线安装包以准备安卓环境";
#endif
        class Part {
            internal string Archive,Inner,Folder,Hash;
            internal string[] Required;
            internal Part(string archive,string inner,string folder,string hash,params string[] required){
                Archive=archive;Inner=inner+"/";Folder=folder;Hash=hash;Required=required;
            }
            internal bool Valid(string root){
                var path=Path.Combine(root,Folder);
                var stamp=Path.Combine(path,".sha256");
                return File.Exists(stamp) && File.ReadAllText(stamp)==Hash &&
                    Required.All(f=>File.Exists(Path.Combine(path,f)) && new FileInfo(Path.Combine(path,f)).Length>0);
            }
        }
        static readonly Part[] Components={
            new Part("scrcpy.zip","scrcpy-win64-v5.1","screen","C605B06A5875F54DCCEECC499DCEE0ECA0E3102ECFACF738660C12DBCBDC78D4",
                "adb.exe","scrcpy.exe","SDL3.dll","scrcpy-server","AdbWinApi.dll","AdbWinUsbApi.dll","libusb-1.0.dll"),
            new Part("emulator.zip","emulator","emulator","D069EAB462EA1DA4A18E21B0887C4F95EA240FFBA26A1760DB056A6F1B0C0338",
                "emulator.exe",@"qemu\windows-x86_64\qemu-system-x86_64-headless.exe","source.properties"),
            new Part("android.zip","x86_64",@"system-images\android-34\google_apis\x86_64","783A40134BAF4F3012D4464FBE1571B1612A0DBD2E7A44D14BD8328923443833",
                "system.img","vendor.img","userdata.img","ramdisk.img","kernel-ranchu","source.properties")
        };
        public static bool Ready {get{return Components.All(c=>c.Valid(Engine.Root));}}
        static void Extract(Part c,string archives,string root){
            if(c.Valid(root))return;
            string folder=Path.GetFullPath(Path.Combine(root,c.Folder));
            string stamp=Path.Combine(folder,".sha256");
            using(var file=File.OpenRead(Path.Combine(archives,c.Archive))){
                using(var sha=SHA256.Create()){
                    if(BitConverter.ToString(sha.ComputeHash(file)).Replace("-","")!=c.Hash)
                        throw new InvalidDataException("组件校验失败 "+c.Archive);
                }
                file.Position=0;
                using(var zip=new ZipArchive(file,ZipArchiveMode.Read)){
                    Directory.CreateDirectory(folder);
                    File.Delete(stamp);
                    foreach(var f in zip.Entries){
                        if(!f.FullName.StartsWith(c.Inner,StringComparison.Ordinal)||f.Name=="")continue;
                        string dest=Path.GetFullPath(Path.Combine(folder,f.FullName.Substring(c.Inner.Length)));
                        if(!dest.StartsWith(folder+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
                        Directory.CreateDirectory(Path.GetDirectoryName(dest));
                        f.ExtractToFile(dest,true);
                    }
                }
            }
            File.WriteAllText(stamp,c.Hash);
            if(!c.Valid(root))throw new InvalidDataException("组件不完整 "+c.Archive);
        }
        static void SupportFiles(string data,string root){
            foreach(var name in new[]{"config.ini","bridge.jar"}){
                using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
                using(var dst=File.Create(Path.Combine(data,name)))src.CopyTo(dst);
            }
            string tools=Path.Combine(root,"platform-tools");
            Directory.CreateDirectory(tools);
            foreach(var file in new[]{"adb.exe","AdbWinApi.dll","AdbWinUsbApi.dll","libusb-1.0.dll"}){
                string target=Path.Combine(tools,file);
                if(!File.Exists(target)||new FileInfo(target).Length==0)
                    File.Copy(Path.Combine(root,"screen",file),target,true);
            }
        }
        internal static void Install(string archives,string data){
            string root=Path.Combine(data,"engine");
            if(!Components.All(c=>c.Valid(root)) &&
                new DriveInfo(Path.GetPathRoot(data)).AvailableFreeSpace<10L*1024*1024*1024)
                throw new IOException("请在系统盘预留至少 13 GB 空间后重新安装。");
            foreach(var part in Components)Extract(part,archives,root);
            SupportFiles(data,root);
        }
        internal static int Setup(){
            try{
                using(var operation=new Mutex(false,@"Local\Andows.Operation")){
                    try{if(!operation.WaitOne(5000))return 2;}catch(AbandonedMutexException){}
                    try{
                        if(!Ready && Engine.Running)return 2;
                        Install(Engine.Base,Engine.Data);
                    }finally{operation.ReleaseMutex();}
                }
                return 0;
            }catch(Exception ex){Engine.Log("离线安装失败 "+ex.Message);return 1;}
        }
        public static void Ensure(Action<string> status){
#if ONLINE
            if(!Ready){
                if(Engine.Running)throw new IOException("请先关闭安卓环境，再重新准备组件。");
                DownloadMissing(Engine.Data,status);
                return;
            }
#else
            if(!Ready)throw new IOException("未找到完整的安卓环境，请重新运行 Andows 离线安装包。");
#endif
            SupportFiles(Engine.Data,Engine.Root);
        }
    }
}
