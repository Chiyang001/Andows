using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using Microsoft.Win32;

namespace Andows {
    internal static class Storage {
        const string Marker=".andows-root";
        internal static string Folder {get{return Engine.DataName+"Data";}}
        internal static string Legacy {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Engine.DataName);}}
        internal static string Location(string appFolder){
            string root=Path.Combine(appFolder,Folder);
            // The installer places the runtime marker beside the executable. Older
            // development binaries can still be run against the legacy installation.
            return File.Exists(Path.Combine(appFolder,"Andows.runtime")) || File.Exists(Path.Combine(root,Marker))?root:Legacy;
        }
        static bool Marked(string path){
            string file=Path.Combine(path,Marker);
            return File.Exists(file) && File.ReadAllText(file)==Engine.DataName;
        }
        static string Previous(){
            string last=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Andows",Folder,null) as string;
            if(!String.IsNullOrEmpty(last) && Path.IsPathRooted(last) && Path.GetFileName(last)==Folder && Marked(last))return last;
            if(File.Exists(Path.Combine(Legacy,"config.ini")) || Directory.Exists(Path.Combine(Legacy,@"engine\screen")) ||
                Directory.Exists(Path.Combine(Legacy,"apps")))return Legacy;
            return null;
        }
        internal static void CheckPath(string path){
            for(var dir=new DirectoryInfo(path);dir!=null;dir=dir.Parent)
                if(dir.Exists && (dir.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("不能通过目录联接或符号链接迁移安卓数据。");
        }
        internal static IEnumerable<FileSystemInfo> Contents(DirectoryInfo dir){
            foreach(var entry in dir.EnumerateFileSystemInfos()){
                if((entry.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("数据中包含链接，已停止迁移。");
                if(entry is DirectoryInfo)foreach(var child in Contents((DirectoryInfo)entry))yield return child;
                yield return entry;
            }
        }
        static byte[] Digest(string path){
            using(var sha=SHA256.Create())using(var file=File.OpenRead(path))return sha.ComputeHash(file);
        }
        static void CheckIdle(string old){
            foreach(var proc in Process.GetProcessesByName("qemu-system-x86_64-headless").Concat(Process.GetProcessesByName("scrcpy")).Concat(Process.GetProcessesByName("MuMuNxDevice"))){
                using(proc){
                    string name;
                    try{name=proc.MainModule.FileName;}catch{continue;}
                    if(name.StartsWith(old+"\\",StringComparison.OrdinalIgnoreCase))
                        throw new IOException("请先在旧版 Andows 设置中关闭安卓环境，退出主窗口后再迁移。");
                }
            }
        }
        // Called only for a confirmed move. Do not merge two Android data disks.
        internal static void Relocate(string old,string dest){
            old=Path.GetFullPath(old).TrimEnd('\\');dest=Path.GetFullPath(dest).TrimEnd('\\');
            if((dest+"\\").StartsWith(old+"\\",StringComparison.OrdinalIgnoreCase) ||
               (old+"\\").StartsWith(dest+"\\",StringComparison.OrdinalIgnoreCase) || Directory.Exists(dest) || File.Exists(dest))
                throw new IOException("新旧数据目录不能重叠，目标必须是尚未使用的目录。");
            CheckPath(old);CheckPath(dest);CheckIdle(old);
            var entries=Contents(new DirectoryInfo(old)).ToList();
            if(Path.GetPathRoot(old).Equals(Path.GetPathRoot(dest),StringComparison.OrdinalIgnoreCase)){
                Directory.Move(old,dest);return;
            }
            if(new DriveInfo(Path.GetPathRoot(dest)).AvailableFreeSpace<entries.OfType<FileInfo>().Sum(f=>f.Length)+1024L*1024*1024)
                throw new IOException("所选磁盘空间不足以迁移原有数据。请腾出空间或选择其他目录。");
            string stage=dest+".moving-"+Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(stage);
            try{
                foreach(var entry in entries){
                    string path=Path.Combine(stage,entry.FullName.Substring(old.Length+1));
                    if(entry is DirectoryInfo){Directory.CreateDirectory(path);continue;}
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.Copy(entry.FullName,path);
                    if(!Digest(path).SequenceEqual(Digest(entry.FullName)))throw new IOException("迁移校验失败，旧数据已保留。");
                }
                CheckIdle(old);
                foreach(var file in entries.OfType<FileInfo>()){
                    var now=new FileInfo(file.FullName);
                    if(!now.Exists || now.Length!=file.Length || now.LastWriteTimeUtc!=file.LastWriteTimeUtc)
                        throw new IOException("旧数据正在变化，请关闭安卓环境后重试。");
                }
                Directory.Move(stage,dest);
            }catch{
                try{
                    foreach(var entry in Contents(new DirectoryInfo(stage)).ToList())entry.Delete();
                    Directory.Delete(stage);
                }catch(IOException){}catch(UnauthorizedAccessException){}
                throw;
            }
            // Only remove the exact files copied and verified above, never a recursive
            // delete of the old tree. Keep newly created or changed files in place.
            foreach(var entry in entries){
                try{
                    var file=entry as FileInfo;
                    if(file!=null){
                        var now=new FileInfo(file.FullName);
                        if(now.Length!=file.Length || now.LastWriteTimeUtc!=file.LastWriteTimeUtc)continue;
                    }
                    entry.Delete();
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
            try{Directory.Delete(old);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        internal static int Prepare(string destination,bool silent){
            try{
                string dest=Path.GetFullPath(destination);
                if(Path.GetFileName(dest)!=Folder || !Path.IsPathRooted(destination))return 1;
                CheckPath(dest);
                if(Marked(dest))return 0;
                if(Directory.Exists(dest) && Directory.EnumerateFileSystemEntries(dest).Any())
                    throw new IOException("目标数据目录已有其他文件。请更换安装目录以保留原有文件。");
                string old=Previous();
                if(old!=null && !silent){
                    var answer=MessageBox.Show("检测到已有安卓环境。要将应用和数据迁至本次安装目录吗？\n\n原位置  "+old+
                        "\n新位置  "+dest+"\n\n选择“是”将移动数据，跨盘迁移会在校验后移除原文件，可能需要几分钟。选择“否”会在新目录使用独立环境并保留旧文件。",
                        "Andows · 迁移环境",MessageBoxButton.YesNoCancel,MessageBoxImage.Question,MessageBoxResult.Cancel);
                    if(answer==MessageBoxResult.Cancel)return 3;
                    if(answer==MessageBoxResult.Yes){
                        using(var gate=new Mutex(false,@"Local\Andows.Operation")){
                            try{if(!gate.WaitOne(5000))return 2;}catch(AbandonedMutexException){}
                            try{
                                if(Directory.Exists(dest))Directory.Delete(dest);
                                Relocate(old,dest);
                            }finally{gate.ReleaseMutex();}
                        }
                    }
                }
                Directory.CreateDirectory(dest);
                File.WriteAllText(Path.Combine(dest,Marker),Engine.DataName);
                return 0;
            }catch(Exception e){
                if(!silent)MessageBox.Show(Engine.UserMessage(e),"Andows · 准备数据目录",MessageBoxButton.OK,MessageBoxImage.Warning);
                return 1;
            }
        }
    }
}
