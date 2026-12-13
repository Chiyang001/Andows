using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;

namespace Andows {
    internal sealed class Apk : IDisposable {
        public readonly string FilePath, Package;
        readonly Task<string> digest;
        public string Hash { get { return digest.GetAwaiter().GetResult(); } }
        public long Length { get { return stream.Length; } }
        public readonly bool HasGameEngine;
        readonly FileStream stream;
        public static bool Valid(string id) {
            return id != null && id.Length < 220 && Regex.IsMatch(id, @"\A[A-Za-z][A-Za-z0-9_]*(\.[A-Za-z][A-Za-z0-9_]*)+\z");
        }
        public Apk(string file) {
            FilePath=Path.GetFullPath(file);
            if(!File.Exists(FilePath) || !FilePath.EndsWith(".apk",StringComparison.OrdinalIgnoreCase))
                throw new Exception("请选择一个存在的 .apk 文件。");
            stream=File.Open(FilePath,FileMode.Open,FileAccess.Read,FileShare.Read);
            try {
                using(var zip=new ZipArchive(stream,ZipArchiveMode.Read,true)) {
                    HasGameEngine=zip.Entries.Any(f=>f.Name=="libunity.so" || f.Name=="libUE4.so" ||
                        f.Name=="libUnreal.so" || f.Name=="libcocos2dcpp.so");
                    var m=zip.GetEntry("AndroidManifest.xml");
                    if(m==null || m.Length>8*1024*1024) throw new InvalidDataException();
                    var data=new byte[(int)m.Length];
                    using(var s=m.Open()) {
                        int pos=0;
                        while(pos<data.Length) {
                            int n=s.Read(data,pos,data.Length-pos);
                            if(n<=0) throw new InvalidDataException();
                            pos+=n;
                        }
                    }
                    Package=ReadPackage(data);
                    if(!Valid(Package)) throw new InvalidDataException();
                }
                stream.Position=0;
                // Keep a read lock until installation finishes, but overlap hashing with boot and upload.
                digest=Task.Run(delegate{
                    using(var sha=new SHA256CryptoServiceProvider())
                        return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
                });
            } catch(Exception) {
                stream.Dispose();
                throw new Exception("无法读取 APK。请确认下载完整，并使用单个完整 APK 安装包。");
            }
        }
        // Android binary XML. Decode only the root element and its package attribute.
        static string ReadPackage(byte[] b) {
            Func<int,int> u16=i=>BitConverter.ToUInt16(b,i);
            Func<int,int> i32=i=>BitConverter.ToInt32(b,i);
            if(u16(0)!=3) throw new InvalidDataException();
            Func<int,string> str=null;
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
                        if(str(i32(ext+4))!="manifest") throw new InvalidDataException();
                        int first=ext+u16(ext+8), stride=u16(ext+10);
                        if(stride<20) throw new InvalidDataException();
                        for(int i=0;i<u16(ext+12);i++) {
                            int a=first+stride*i;
                            if(i32(a)==-1 && str(i32(a+4))=="package" && b[a+15]==3) return str(i32(a+16));
                        }
                        break;
                    }
                    p+=size;
                }
            }
            throw new InvalidDataException();
        }
        public void Dispose(){try{digest.GetAwaiter().GetResult();}finally{stream.Dispose();}}
    }
}
