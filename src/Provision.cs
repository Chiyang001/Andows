using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Linq;
using System.Threading;

namespace Andows {
    // Online and offline use the same verifier. Win7 has a separate set of pins.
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
                    Required.All(f=>{
                        var file=new FileInfo(Path.Combine(path,f));
                        return file.Exists && (f=="system.img"?file.Length==4306501632L:file.Length>0);
                    });
            }
        }
        static readonly Part[] Components={
            new Part("scrcpy.zip","scrcpy-win64-v5.1","screen","C605B06A5875F54DCCEECC499DCEE0ECA0E3102ECFACF738660C12DBCBDC78D4",
                "adb.exe","scrcpy.exe","SDL3.dll","scrcpy-server","AdbWinApi.dll","AdbWinUsbApi.dll","libusb-1.0.dll","avcodec-63.dll","avutil-61.dll","avformat-63.dll","swresample-7.dll"),
#if WIN7
            new Part("adb-win7.zip","platform-tools","platform-tools","1E59AFD40A74C5C0EAB0A9FAD3F0FAF8A674267106E0B19921BE9F67081808C2",
                "adb.exe","AdbWinApi.dll","AdbWinUsbApi.dll"),
            new Part("emulator-win7.zip","emulator","emulator","7720A38136399A93AF4A3DA57715D69F26D7B86C74D60EA016162E11F1FAE439",
                "emulator.exe",@"qemu\windows-x86_64\qemu-system-x86_64-headless.exe","source.properties",@"lib64\libOpenglRender.dll",@"lib64\gles_swiftshader\libGLESv2.dll",@"lib\pc-bios\bios-256k.bin"),
            new Part("android33r15.zip","x86_64",@"system-images\android-33\google_apis\x86_64","52E09523C6CC3B507FA4D5B13890FE9C6D34480BF3843CCE16F5F6503CB98284",
                "VerifiedBootParams.textproto",
#else
            new Part("emulator.zip","emulator","emulator","D069EAB462EA1DA4A18E21B0887C4F95EA240FFBA26A1760DB056A6F1B0C0338",
                "emulator.exe",@"qemu\windows-x86_64\qemu-system-x86_64-headless.exe","source.properties",@"lib64\libgfxstream_backend.dll",@"lib64\gles_swiftshader\libGLESv2.dll",@"lib64\vulkan\vulkan-1.dll",@"lib\pc-bios\bios-256k.bin"),
            new Part("android.zip","x86_64",@"system-images\android-34\google_apis\x86_64","783A40134BAF4F3012D4464FBE1571B1612A0DBD2E7A44D14BD8328923443833",
#endif
                "system.img","vendor.img","userdata.img","ramdisk.img","kernel-ranchu","source.properties")
        };
        public static bool Ready {get{return Components.All(c=>c.Valid(Engine.Root));}}
        // The SHA-256-pinned system image archives have extra ZIP64 fields for
        // system.img, even though the legacy offset is also present. Framework
        // 4.8 ignores that extra field and reports both sizes as 0xffffffff.
        // Read only the local record matching the verified archive for this edition.
        static void ExtractSystemImage(FileStream file,ZipArchiveEntry entry,Stream output){
#if WIN7
            const long localHeader=24584581, imageSize=4306501632L;
            const string digest="B8CB55D00A5CD18B9A2D71A3406F21BD56E8F3F64B254B24A02C2230561A7A3E";
#else
            const long localHeader=19671095, imageSize=4306501632L;
            const string digest="156534AA2C707EDFB57026F7B573A561E513433D7643D9CE3230AE6D65804C7A";
#endif
            file.Position=localHeader;
            using(var reader=new BinaryReader(file,Encoding.UTF8,true)){
                if(reader.ReadUInt32()!=0x04034b50)throw new InvalidDataException("系统镜像文件头不匹配");
                reader.ReadUInt16(); // version
                if(reader.ReadUInt16()!=8 || reader.ReadUInt16()!=8)throw new InvalidDataException("系统镜像压缩方式不匹配");
                file.Position+=16; // timestamp, CRC, sizes (provided by data descriptor)
                int nameSize=reader.ReadUInt16(), extraSize=reader.ReadUInt16();
                if(Encoding.UTF8.GetString(reader.ReadBytes(nameSize))!=entry.FullName)
                    throw new InvalidDataException("系统镜像文件名不匹配");
                file.Position+=extraSize;
            }
            using(var source=new DeflateStream(file,CompressionMode.Decompress,true))
            using(var sha=SHA256.Create()){
                var buffer=new byte[256*1024];
                int n;
                while((n=source.Read(buffer,0,buffer.Length))>0){
                    if(output.Position+n>imageSize)throw new InvalidDataException("系统镜像超出预期大小");
                    sha.TransformBlock(buffer,0,n,null,0);
                    output.Write(buffer,0,n);
                }
                sha.TransformFinalBlock(buffer,0,0);
                if(output.Position!=imageSize || BitConverter.ToString(sha.Hash).Replace("-","")!=digest)
                    throw new InvalidDataException("系统镜像内容校验失败");
            }
        }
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
                        string temp=dest+".andows-part";
                        try{
                            using(var output=File.Create(temp)){
                                if(f.FullName=="x86_64/system.img" &&
                                   f.Length==uint.MaxValue && f.CompressedLength==uint.MaxValue)
                                    ExtractSystemImage(file,f,output);
                                else{
                                    using(var source=f.Open())source.CopyTo(output);
                                    if(output.Length!=f.Length)throw new InvalidDataException("解压后大小不匹配");
                                }
                            }
                            File.Delete(dest);
                            File.Move(temp,dest);
                        }catch(InvalidDataException e){
                            throw new InvalidDataException(c.Archive+" / "+f.FullName+" 解压失败："+e.Message,e);
                        }finally{File.Delete(temp);}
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
            Directory.CreateDirectory(Path.Combine(root,"platforms"));
#if WIN7
            // The ADB shipped with scrcpy requires Windows 8+ synchronization APIs.
            foreach(var file in new[]{"adb.exe","AdbWinApi.dll","AdbWinUsbApi.dll"}){
                string source=Path.Combine(tools,file),target=Path.Combine(root,"screen",file);
                if(!File.Exists(target)||new FileInfo(target).Length!=new FileInfo(source).Length)
                    File.Copy(source,target,true);
            }
#else
            foreach(var file in new[]{"adb.exe","AdbWinApi.dll","AdbWinUsbApi.dll","libusb-1.0.dll"}){
                string target=Path.Combine(tools,file);
                if(!File.Exists(target)||new FileInfo(target).Length==0)
                    File.Copy(Path.Combine(root,"screen",file),target,true);
            }
#endif
        }
        internal static void Install(string archives,string data){
            string root=Path.Combine(data,"engine");
#if WIN7
            if(!Components.All(c=>c.Valid(root)) &&
                new DriveInfo(Path.GetPathRoot(data)).AvailableFreeSpace<16L*1024*1024*1024)
                throw new IOException("请在系统盘预留至少 20 GB 空间后重新安装。");
#else
            if(!Components.All(c=>c.Valid(root)) &&
                new DriveInfo(Path.GetPathRoot(data)).AvailableFreeSpace<13L*1024*1024*1024)
                throw new IOException("请在系统盘预留至少 16 GB 空间后重新安装。");
#endif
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
            }catch(Exception ex){Engine.Log("离线安装失败 "+ex);return 1;}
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
