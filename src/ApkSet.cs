using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;

namespace Andows {
    internal sealed partial class Apk {
        sealed class Part {
            internal string Id,Split="",Path;
            internal int? Version;
            internal string[] Abis;
        }
        readonly List<Part> parts=new List<Part>();
        readonly List<FileStream> locks=new List<FileStream>();
        string staging;
        public bool IsArchive {get{return staging!=null;}}
        public bool Needs32 {get;private set;}
        internal bool Supports32 {get{return Abis.Length==0 || Abis.Intersect(Legacy).Any();}}
        public string[] Abis {get;private set;}
        static readonly string[] Legacy={"x86","armeabi-v7a","armeabi"};
        static readonly string[] Modern={"x86_64","arm64-v8a"};

        void ReadPart(ZipArchive zip,FileStream input){
            var part=ReadManifest(ManifestBytes(zip.GetEntry("AndroidManifest.xml"),input));
            part.Path=input.Name;
            part.Abis=zip.Entries.Where(f=>Regex.IsMatch(f.FullName,@"^lib/[^/]+/[^/]+\.so$"))
                .Select(f=>f.FullName.Split('/')[1]).Distinct().ToArray();
            // Configuration splits sometimes carry ABI-specific assets only.
            if(part.Abis.Length==0 && part.Split.Length!=0){
                var name=part.Split.Split('.').Last();
                part.Abis=Modern.Concat(Legacy).Where(a=>a==name || a.Replace('-','_')==name).ToArray();
            }
            HasGameEngine|=zip.Entries.Any(f=>f.Name=="libunity.so" || f.Name=="libUE4.so" ||
                f.Name=="libUnreal.so" || f.Name=="libcocos2dcpp.so");
            Length+=input.Length;
            parts.Add(part);
        }
        void ExtractParts(ZipArchive zip){
            var files=zip.Entries.Where(f=>f.FullName.EndsWith(".apk",StringComparison.OrdinalIgnoreCase)).ToArray();
            // bundletool may include standalone APKs for older Android versions
            // alongside the split set. Never install two variants in one session.
            if(zip.GetEntry("toc.pb")!=null){
                var splits=files.Where(f=>f.FullName.StartsWith("splits/",StringComparison.Ordinal)).ToArray();
                if(splits.Length!=0)files=splits;
                else if(zip.GetEntry("universal.apk")!=null)files=new[]{zip.GetEntry("universal.apk")};
            }
            if(files.Length==0)throw new FormatException("没有找到 Android 清单或 APK 分包，请检查文件格式。");
            if(files.Length>512 || files.Any(f=>f.Length<=0 || f.Length>4L*1024*1024*1024) ||
                files.Sum(f=>f.Length)>8L*1024*1024*1024)
                throw new FormatException("APKs 分包数量或展开大小超出限制。");
            staging=Path.Combine(Engine.Data,"temp","Andows-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(staging);
            byte[] buffer=new byte[128*1024];
            foreach(var entry in files){
                // Use generated names only. Neither archive paths nor split IDs go
                // into a local filename or an adb command.
                string path=Path.Combine(staging,parts.Count+".apk");
                using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                using(var source=entry.Open()){
                    int n;
                    while((n=source.Read(buffer,0,buffer.Length))!=0){
                        if(output.Position+n>entry.Length)throw new InvalidDataException();
                        output.Write(buffer,0,n);
                    }
                    if(output.Position!=entry.Length)throw new InvalidDataException();
                }
                var input=File.OpenRead(path);
                locks.Add(input);
                using(var nested=new ZipArchive(input,ZipArchiveMode.Read,true))ReadPart(nested,input);
            }
        }
        string CheckParts(){
            if(parts.Count(p=>p.Split=="")!=1)
                throw new FormatException("需要一个基础 APK。请提供同一版本的完整 APKs，或单个通用 APK。");
            if(parts.Select(p=>p.Id).Distinct().Count()!=1 || parts.Select(p=>p.Version).Distinct().Count()!=1)
                throw new FormatException("APKs 中包含不同包名或版本的文件，未安装。");
            if(parts.Select(p=>p.Split).Distinct().Count()!=parts.Count)
                throw new FormatException("APKs 中有重复的分包，请使用同一设备的单套分包。");
            Abis=parts.SelectMany(p=>p.Abis).Distinct().ToArray();
            Needs32=Abis.Intersect(Legacy).Any() && !Abis.Intersect(Modern).Any();
            return parts[0].Id;
        }
        public string[] SelectFiles(string abiList){
            var supported=abiList.Trim().Split(',');
            string abi=supported.FirstOrDefault(a=>Abis.Contains(a));
            if(Abis.Length>0 && abi==null)
                throw new FormatException("安装包架构 "+String.Join("、",Abis)+" 与当前环境不匹配。当前支持 "+String.Join("、",supported)+"。");
            var selected=parts.Where(p=>p.Split=="" || p.Abis.Length==0 || p.Abis.Contains(abi))
                .OrderBy(p=>p.Split!="").Select(p=>p.Path).ToArray();
            return selected;
        }
        void Cleanup(){
            stream.Dispose();
            foreach(var input in locks)input.Dispose();
            if(staging!=null){
                try{Directory.Delete(staging,true);}
                catch(IOException){Engine.Log("分包临时目录仍在使用");}
                catch(UnauthorizedAccessException){Engine.Log("无法移除分包临时目录");}
            }
        }
    }
}
