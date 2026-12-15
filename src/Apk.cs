using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;

namespace Andows {
    internal sealed partial class Apk : IDisposable {
        public readonly string FilePath, Package;
        readonly Task<string> digest;
        public string Hash { get { return digest.GetAwaiter().GetResult(); } }
        public long Length { get; private set; }
        public bool HasGameEngine { get; private set; }
        public static bool Supported(string file) {
            return file!=null && (file.EndsWith(".apk",StringComparison.OrdinalIgnoreCase) ||
                file.EndsWith(".apks",StringComparison.OrdinalIgnoreCase));
        }
        readonly FileStream stream;
        public static bool Valid(string id) {
            return id != null && id.Length < 220 && Regex.IsMatch(id, @"\A[A-Za-z][A-Za-z0-9_]*(\.[A-Za-z][A-Za-z0-9_]*)+\z");
        }
        public Apk(string file) {
            FilePath=Path.GetFullPath(file);
            if(!File.Exists(FilePath) || !Supported(FilePath))
                throw new Exception("请选择一个存在的 .apk 或 .apks 文件。");
            stream=File.Open(FilePath,FileMode.Open,FileAccess.Read,FileShare.Read);
            try {
                using(var zip=new ZipArchive(stream,ZipArchiveMode.Read,true)) {
                    if(zip.GetEntry("AndroidManifest.xml")!=null)ReadPart(zip,stream);
                    else ExtractParts(zip);
                    Package=CheckParts();
                }
                stream.Position=0;
                // Keep a read lock until installation finishes, but overlap hashing with boot and upload.
                digest=Task.Run(delegate{
                    using(var sha=new SHA256CryptoServiceProvider())
                        return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
                });
            } catch(Exception ex) {
                Cleanup();
                if(ex is FormatException || ex is IOException || ex is UnauthorizedAccessException)throw;
                throw new Exception("无法读取 APK 或 APKs，请检查安装包是否完整。");
            }
        }
        const int MaxManifest=8*1024*1024;
        static byte[] ReadExact(Stream s,int length) {
            var data=new byte[length];
            for(int pos=0;pos<length;) {
                int n=s.Read(data,pos,length-pos);
                if(n<=0)throw new InvalidDataException();
                pos+=n;
            }
            return data;
        }
        static byte[] ManifestBytes(ZipArchiveEntry entry,FileStream file){
            if(entry==null || entry.Length<8 || entry.Length>MaxManifest)throw new InvalidDataException();
            try{
                using(var input=entry.Open())return ReadExact(input,(int)entry.Length);
            }catch(InvalidDataException){
                // Some APKs mark a stored binary manifest with an unknown ZIP method
                // and a bogus compressed length. Accept only a matching first local
                // record, bounded by the XML length and verified against its CRC.
                file.Position=0;
                byte[] h=ReadExact(file,30);
                int method=BitConverter.ToUInt16(h,8);
                if(BitConverter.ToUInt32(h,0)!=0x04034b50 || (h[6]&9)!=0 || method==0 || method==8 ||
                   BitConverter.ToUInt32(h,22)!=entry.Length || BitConverter.ToUInt16(h,26)!=19 ||
                   Encoding.ASCII.GetString(ReadExact(file,19))!="AndroidManifest.xml")throw;
                file.Position+=BitConverter.ToUInt16(h,28);
                byte[] xml=ReadExact(file,(int)entry.Length);
                if(BitConverter.ToInt32(xml,4)!=xml.Length)throw;
                uint crc=0xffffffff;
                foreach(byte value in xml){
                    crc^=value;
                    for(int bit=0;bit<8;bit++)crc=(crc>>1)^((crc&1)==1?0xedb88320u:0u);
                }
                if(~crc!=BitConverter.ToUInt32(h,14))throw;
                return xml;
            }
        }
        // Treat the SDK and library declarations as routing hints. Android still
        // validates the original signed file(s), including obfuscated manifests.
        internal int MinSdk {get;private set;}
        internal bool NeedsGoogle {get;private set;}
        Part ReadManifest(byte[] b) {
            Func<int,int> u16=i=>BitConverter.ToUInt16(b,i);
            Func<int,int> i32=i=>BitConverter.ToInt32(b,i);
            if(u16(0)!=3) throw new InvalidDataException();
            Func<int,string> str=null;
            Part part=null;
            checked {
                for(int p=u16(2);p<b.Length;) {
                    int size=i32(p+4), head=u16(p+2);
                    if(head<8 || size<head || p+size>b.Length) throw new InvalidDataException();
                    if(u16(p)==1) {
                        int table=p+head, num=i32(p+8), start=p+i32(p+20);
                        bool utf8=(i32(p+16)&256)!=0;
                        str=index=>{
                            if(index<0 || index>=num) throw new InvalidDataException();
                            int off=start+i32(table+4*index);
                            if(utf8) {
                                off+=(b[off]&128)==0?1:2;
                                int n=b[off++];
                                if(n>=128) n=((n&127)<<8)+b[off++];
                                return Encoding.UTF8.GetString(b,off,n);
                            }
                            int length=u16(off);
                            off+=2;
                            if(length>=32768) { length=((length&32767)<<16)+u16(off);off+=2; }
                            return Encoding.Unicode.GetString(b,off,length*2);
                        };
                    } else if(u16(p)==0x102 && str!=null) {
                        int ext=p+head;
                        string tag=str(i32(ext+4));
                        bool root=part==null;
                        if(root && tag!="manifest")throw new InvalidDataException();
                        if(!root && tag!="uses-sdk" && tag!="uses-library"){p+=size;continue;}
                        int first=ext+u16(ext+8), stride=u16(ext+10);
                        if(stride<20 || first+stride*u16(ext+12)>p+size)throw new InvalidDataException();
                        if(root)part=new Part();
                        string library=null;
                        bool required=true;
                        for(int i=0;i<u16(ext+12);i++) {
                            int a=first+stride*i;
                            int type=b[a+15],value=i32(a+16);
                            string name=str(i32(a+4));
                            if(tag=="uses-sdk" && name=="minSdkVersion" && (type==16 || type==17))
                                MinSdk=Math.Max(MinSdk,value);
                            if(tag=="uses-library" && name=="name" && type==3)library=str(value);
                            if(tag=="uses-library" && name=="required" && type==18)required=value!=0;
                            if(!root)continue;
                            if(i32(a)==-1 && type==3){
                                if(name=="package")part.Id=str(value);
                                if(name=="split")part.Split=str(value);
                            }
                            if(name=="versionCode" && (type==16 || type==17))part.Version=value;
                        }
                        if(!Valid(part.Id))throw new InvalidDataException();
                        if(required && library=="com.google.android.maps")NeedsGoogle=true;
                    }
                    p+=size;
                }
            }
            if(part==null)throw new InvalidDataException();
            return part;
        }
        public void Dispose(){try{digest.GetAwaiter().GetResult();}finally{Cleanup();}}
    }
}
