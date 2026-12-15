#if CORE
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Andows {
    internal static partial class Provision {
        // 152.0.50.004 only. The AVC alias is advertised as a hardware codec.
        // Some players then use an incompatible path and show only keyframes.
        // Keep the Android software AVC decoder, all encoders and other formats.
        internal const string CoreImage="android15/nx_device/15.0/vms/AndowsPlayer-15.0-base/system.vdi";
        const long ImageBytes=1880096768, VideoXmlPosition=438900736;
        const int VideoXmlBytes=6932;
        const string FactoryXml="31C6220376EF633083869C5727FE8A542E5B29C5CFFC13CE7EA0EA2B2907B644";
        const string SoftwareXml="3AF506D631150EA0A9ECFDD055D6238425C04DD04EE8CF95B3365163EFA6EF6D";

        static string XmlDigest(byte[] data){
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","");
        }

        internal static byte[] SelectAvcDecoder(byte[] xml){
            string hash=XmlDigest(xml);
            if(hash==SoftwareXml)return null;
            if(hash!=FactoryXml)throw new InvalidDataException("安卓视频解码配置版本不匹配，已保留原文件。");
            // Latin-1 maps byte positions 1:1. Never shift any subsequent ext4 data.
            string text=Encoding.GetEncoding(28591).GetString(xml);
            int begin=text.IndexOf("<MediaCodec name=\"OMX.qcom.video.decoder.avc\" type=\"video/avc\">",StringComparison.Ordinal);
            const string endTag="</MediaCodec>";
            int end=text.IndexOf(endTag,begin,StringComparison.Ordinal)+endTag.Length;
            byte[] result=(byte[])xml.Clone();
            for(int i=begin;i<end;i++)result[i]=(byte)' ';
            if(XmlDigest(result)!=SoftwareXml)throw new InvalidDataException("安卓视频解码配置校验失败。");
            return result;
        }

        static byte[] ReadVideoXml(Stream disk){
            if(disk.Length!=ImageBytes)throw new InvalidDataException("安卓系统镜像大小不匹配。");
            disk.Position=VideoXmlPosition;
            using(var reader=new BinaryReader(disk,Encoding.UTF8,true))return reader.ReadBytes(VideoXmlBytes);
        }

        // Called by setup with the VM offline. Fresh installs already have a
        // private staging file. Upgrades stage a complete copy before replacing
        // the base, preserving the VM-assigned disk identity and the data disk.
        internal static void PrepareAvc(string image,bool staged){
            if((File.GetAttributes(image)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("不能通过文件链接更新安卓视频配置。");
            if(staged){
                using(var file=File.Open(image,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){
                    var updated=SelectAvcDecoder(ReadVideoXml(file));
                    if(updated==null)return;
                    file.Position=VideoXmlPosition;
                    file.Write(updated,0,updated.Length);
                    file.Flush(true);
                    if(XmlDigest(ReadVideoXml(file))!=SoftwareXml)throw new InvalidDataException("安卓视频配置写入失败。");
                }
                return;
            }
            string temp=image+"."+Guid.NewGuid().ToString("N")+".andows-part";
            try{
                using(var source=File.OpenRead(image)){
                    if(SelectAvcDecoder(ReadVideoXml(source))==null)return;
                    source.Position=0;
                    using(var output=File.Open(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                        source.CopyTo(output,1024*1024);
                }
                PrepareAvc(temp,true);
                File.Replace(temp,image,null);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
    }
}
#endif
