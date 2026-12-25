#if CORE
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Andows {
    internal static partial class Provision {
        // Original 0.2.0 archive. Check each group independently and leave
        // modified groups, unknown files and linked directories alone.
        static void RemoveLegacyShellFiles(string destination){
            string shell=Path.Combine(destination,@"android15\nx_device\15.0\shell");
            RemoveShellGroup(shell,"resources","12B7A9F5C1DC6030F84F3A6A080FC9D8625BD5E30B946A211EDD8045FE372956");
            RemoveShellGroup(shell,"lua","82F71FB7AEFDEDD0DA6401285DF79AA079A37EBBED7185C7725A8EFC1B5C134F");
            RemoveShellGroup(shell,"CefView","9CD1B56D18AF583F01A18451CF3570DAC379F363FEFA343C0D52B2381665A201");
            RemoveShellGroup(shell,@"rcc\NxCleanerResource.rcc","B1E5F1547413E618A4CA9801E3BC0DCCF562EF773853DDDF557796F1BA1C0866");
            RemoveShellGroup(shell,@"rcc\NxCrashResource.rcc","4AC439B30372A1E630F3BA5AF776F2277603A027AE0D1FD5B48C30C2B9FDEC1D");
            RemoveShellGroup(shell,@"theme\MuMuDebug.reg","1FB4F0DF2CA87551C698E4ECE861F9444183823EECDEE2496C9A79B89D6DAC2F");
        }
        static string HexDigest(byte[] bytes){return BitConverter.ToString(bytes).Replace("-","");}
        static void RemoveShellGroup(string shell,string relative,string expected){
            string path=Path.Combine(shell,relative);
            try{
                if(!File.Exists(path) && !Directory.Exists(path))return;
                Storage.CheckPath(Path.GetDirectoryName(path));
                if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return;
                var directory=new DirectoryInfo(path);
                var entries=directory.Exists?Storage.Contents(directory).ToArray():new FileSystemInfo[]{new FileInfo(path)};
                var manifest=new StringBuilder();
                using(var hash=SHA256.Create()){
                    foreach(var file in entries.OfType<FileInfo>().OrderBy(f=>f.FullName.Replace('\\','/'),StringComparer.Ordinal)){
                        string name=file.FullName.Substring(shell.Length+1).Replace('\\','/');
                        using(var input=file.OpenRead())
                            manifest.Append(name).Append('|').Append(HexDigest(hash.ComputeHash(input))).Append('\n');
                    }
                    if(HexDigest(hash.ComputeHash(Encoding.UTF8.GetBytes(manifest.ToString())))!=expected)return;
                }
                // Contents yields children before their parents. Never recurse
                // on deletion, including when a new file appeared mid-upgrade.
                foreach(var entry in entries)entry.Delete();
                if(directory.Exists)directory.Delete();
            }catch(IOException){Engine.Log("旧版界面资源正在使用或已变更，已跳过清理。");}
             catch(UnauthorizedAccessException){Engine.Log("无法访问旧版界面资源，已跳过清理。");}
        }
    }
}
#endif
