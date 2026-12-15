using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Andows {
    internal static partial class Engine {
        static string ShareEvent {get{return SessionName("ShareChanged");}}
        const string ShareKey=@"HKEY_CURRENT_USER\Software\Andows";
        static string DefaultShare {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"Andows 共享");}}
        static string FolderKey(string root){
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(root.ToUpperInvariant())),0,8).Replace("-","");
        }
        internal static string AndroidShare(string root){
            // Separate mappings prevent an old phone folder from being imported into a newly selected PC folder.
            return "/sdcard/Download/Andows"+(String.Equals(root,DefaultShare,StringComparison.OrdinalIgnoreCase)?"":"-"+FolderKey(root).Substring(0,10));
        }
        internal static string SharedFolder {
            get{
                string selected=Registry.GetValue(ShareKey,"SharedFolder",null) as string;
                if(selected!=null)return selected;
                using(var gate=new Mutex(false,@"Local\Andows.InitShare")){
                    if(!Enter(gate,4000))throw new IOException("共享目录正忙。");
                    try{
                        selected=Registry.GetValue(ShareKey,"SharedFolder",null) as string;
                        if(selected!=null)return selected;
                        selected=DefaultShare;
                        for(int i=2;Directory.Exists(selected)||File.Exists(selected);i++)selected=DefaultShare+" "+i;
                        Directory.CreateDirectory(selected);
                        Registry.SetValue(ShareKey,"SharedFolder",selected);
                        return selected;
                    }finally{gate.ReleaseMutex();}
                }
            }
        }
        internal static string ValidateShare(string path){
            if(String.IsNullOrWhiteSpace(path)||!Regex.IsMatch(path,@"^[a-zA-Z]:\\"))throw new IOException("请选择本机文件夹。");
            string full=Path.GetFullPath(path).TrimEnd('\\');
            if(full.Length<4 || !Directory.Exists(full))throw new IOException("请选择已存在的文件夹，不能共享整个磁盘。");
            foreach(var special in new[]{Environment.SpecialFolder.Windows,Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.ApplicationData,Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolder.CommonApplicationData}){
                string blocked=Environment.GetFolderPath(special);
                if(!String.IsNullOrEmpty(blocked)&&(full+"\\").StartsWith(blocked+"\\",StringComparison.OrdinalIgnoreCase))
                    throw new IOException("请选择系统和应用数据目录之外的文件夹。");
            }
            if(full.Equals(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),StringComparison.OrdinalIgnoreCase) ||
               (full+"\\").StartsWith(Data+"\\",StringComparison.OrdinalIgnoreCase) ||
               (Data+"\\").StartsWith(full+"\\",StringComparison.OrdinalIgnoreCase) ||
               Base.StartsWith(full+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("请单独选择要共享的资料文件夹。");
            SafeDirectory(full);
            return full;
        }
        static void SafeDirectory(string path){
            for(var current=new DirectoryInfo(path);current!=null;current=current.Parent){
                if(current.Exists && (current.Attributes&FileAttributes.ReparsePoint)!=0)
                    throw new IOException("共享目录不能通过符号链接或目录联接访问。");
            }
        }
        internal static void SelectShare(string path){
            Registry.SetValue(ShareKey,"SharedFolder",path==""?"":ValidateShare(path));
            RequestShare();
        }
        internal static void RequestShare(){
            EventWaitHandle ev;
            if(EventWaitHandle.TryOpenExisting(ShareEvent,out ev)){using(ev)ev.Set();}
        }
        static string ShareStatusPath(string root){return Path.Combine(Data,"share-"+FolderKey(root)+".status");}
        internal static string ShareStatus(string root){
            if(root=="")return "共享已关闭，已有文件会保留";
            if(!Running)return "安卓环境启动后自动同步";
            try{
                string path=ShareStatusPath(root);
                if(File.Exists(path))return File.ReadAllText(path);
            }catch(IOException){}
            return "等待同步";
        }
        static void ShareLoop(){
            var sessions=Guests.Concat(new[]{Guest.Core}).ToDictionary(g=>g,g=>new ShareSession());
            try{ShareLoop(sessions);}
            finally{foreach(var session in sessions.Values)session.Dispose();}
        }
        static void ShareLoop(Dictionary<Guest,ShareSession> sessions){
            using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,ShareEvent)){
                while(Running){
                    string root=null;
                    try{
                        root=SharedFolder;
                        if(root!=""){
                            if(!Directory.Exists(root))throw new IOException("电脑端目录不可用");
                            SafeDirectory(root);
                            bool connected=false;
                            int failed=0;
                            foreach(var guest in sessions.Keys){
                                current=guest;
                                if(guest==Guest.Core?!CoreRunning:!File.Exists(Path.Combine(Avd,Profile+".ini")))continue;
                                var remote=sessions[guest].ListFiles(AndroidShare(root));
                                if(remote==null)continue;
                                connected=true;
                                failed+=SyncFiles(root,remote);
                            }
                            string message=!connected?"正在连接安卓环境":failed>0?"部分文件未同步，将自动重试":"已同步 · "+DateTime.Now.ToString("HH:mm:ss");
                            File.WriteAllText(ShareStatusPath(root),message);
                        }else foreach(var session in sessions.Values)session.Dispose();
                    }catch(Exception e){
                        Log("共享目录 "+e.Message);
                        try{if(!String.IsNullOrEmpty(root))File.WriteAllText(ShareStatusPath(root),"同步失败，请检查目录或安卓连接");}catch(IOException){}
                    }
                    signal.WaitOne(Instances(Screen).Length>0?5000:45000);
                }
            }
        }

        static readonly StringComparer Names=StringComparer.OrdinalIgnoreCase;
        static bool ShareName(string name){
            if(String.IsNullOrEmpty(name)||name.Contains('\\')||name.Length>230)return false;
            foreach(string part in name.Split('/')){
                if(part.Length==0||part.StartsWith(".")||part.EndsWith(".")||part.EndsWith(" ")||
                    part.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
                    Regex.IsMatch(part,@"^(con|prn|aux|nul|com\d|lpt\d)(\.|$)|^~\$|\.(tmp|part|crdownload|andowstmp)$",RegexOptions.IgnoreCase))
                    return false;
            }
            return true;
        }
        static string HostStamp(string path){
            var f=new FileInfo(path);
            if(!f.Exists)return "";
            if((f.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("已跳过文件链接。");
            return f.Length+" "+f.LastWriteTimeUtc.Ticks;
        }
        static IEnumerable<string> LocalFiles(string root,string sub){
            foreach(var info in new DirectoryInfo(Path.Combine(root,sub)).EnumerateFileSystemInfos()){
                string relative=sub+info.Name;
                if((info.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Hidden|FileAttributes.System))!=0 || !ShareName(relative))continue;
                if((info.Attributes&FileAttributes.Directory)==0)yield return relative;
                else foreach(var file in LocalFiles(root,relative+"/"))yield return file;
            }
        }
        static string ShPath(string s){return "'"+s.Replace("'","'\\''")+"'";}
        const string Stat="stat -c '%s %y' ";
        static string PhoneStamp(string path){
            string file=ShPath(path);
            string r=Shell("if [ -f "+file+" ]; then "+Stat+file+"; else echo MISSING; fi");
            if(r=="MISSING")return "";
            if(!Regex.IsMatch(r,@"^\d+ \d{4}-"))throw new IOException("无法核对安卓文件。");
            return r;
        }
        // One transport-bound shell per verified AVD. A disconnected shell cannot
        // follow a replacement device. Only generated directory names go into commands.
        sealed class ShareSession:IDisposable {
            Process shell;
            public void Dispose(){
                if(shell==null)return;
                try{if(!shell.HasExited)shell.Kill();}catch(InvalidOperationException){}
                finally{shell.Dispose();shell=null;}
            }
            public Dictionary<string,string> ListFiles(string dir){
                try{
                    if(shell==null||shell.HasExited){
                        Dispose();
                        if(!Ready())return null;
                        var start=StartInfo(Adb,Device+"shell -T sh");
                        start.RedirectStandardInput=start.RedirectStandardOutput=start.RedirectStandardError=true;
                        start.StandardOutputEncoding=Encoding.UTF8;
                        shell=Process.Start(start);
                        shell.BeginErrorReadLine();
                    }
                    string token="END_"+Guid.NewGuid().ToString("N");
                    byte[] query=Encoding.UTF8.GetBytes(ShareQuery(dir,token));
                    var input=shell.StandardInput.BaseStream;
                    input.Write(query,0,query.Length);
                    input.Flush();
                    var output=shell.StandardOutput;
                    var read=Task.Run(()=>ReadPhone(output,token));
                    if(!read.Wait(30000))throw new IOException("读取安卓共享目录超时。");
                    return read.Result;
                }catch{Dispose();throw;}
            }
        }
        static string ShareQuery(string dir,string token){
            // Empty directories only need shell builtins. Keep stat recursive for
            // nonempty trees: editing a child does not change the parent mtime.
            string path=ShPath(dir);
            return "if { [ -d "+path+" ] || mkdir -p "+path+"; } && cd "+path+
                " && { set -- *; { [ $# = 1 ] && [ \"$1\" = '*' ] && [ ! -e '*' ]; } || find . -type f -exec stat -c '%s %y|%n' {} +; }; "+
                "then echo "+token+"; else echo FAILED; fi; set --; cd /\n";
        }
        static Dictionary<string,string> ReadPhone(TextReader output,string token){
            var result=new Dictionary<string,string>(Names);
            string line;
            while((line=output.ReadLine())!=token){
                if(line==null||line=="FAILED")throw new IOException("无法读取安卓共享目录。");
                int i=line.IndexOf("|./",StringComparison.Ordinal);
                if(i<1||!Regex.IsMatch(line,@"^\d+ \d{4}-"))throw new IOException("安卓目录清单不完整。");
                string name=line.Substring(i+3);
                if(ShareName(name))result.Add(name,line.Substring(0,i));
            }
            return result;
        }
        static string HashLocal(string path){
            using(var stream=File.OpenRead(path))
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
        }
        static bool SameFile(string local,string phone){
            string hash=Shell("sha256sum "+ShPath(phone),90000);
            return hash.StartsWith(HashLocal(local)+" ",StringComparison.Ordinal);
        }
        static void ScanMedia(string phone){
            try{Shell("am broadcast -a android.intent.action.MEDIA_SCANNER_SCAN_FILE -d "+ShPath("file://"+phone)+" >/dev/null",3000);}catch{}
        }
        static string SendFile(string local,string phone,string before,string remote,string root){
            string parent=phone.Substring(0,phone.LastIndexOf('/'));
            string stage=parent+"/.andows-"+Guid.NewGuid().ToString("N");
            try{
                if(Shell("mkdir -p "+ShPath(parent)+" && echo OK")!="OK")throw new IOException("安卓目录不可写。");
                string r=Cmd("push -Z "+Quote(local)+" "+Quote(stage),600000);
                if(!r.Contains("file pushed")||HostStamp(local)!=before || SharedFolder!=root)throw new IOException("传输期间文件或共享目录发生变化。");
                if(PhoneStamp(phone)!=remote)throw new IOException("安卓文件已变化。");
                string dest=ShPath(phone);
                string after=Shell("test ! -d "+dest+" && mv -f "+ShPath(stage)+" "+dest+" && "+Stat+dest);
                if(!Regex.IsMatch(after,@"^\d+ \d{4}-"))throw new IOException("安卓文件保存失败。");
                ScanMedia(phone);
                return after;
            }finally{try{Shell("rm -f "+ShPath(stage));}catch{}}
        }
        static string ReceiveFile(string local,string phone,string before,string remote,string root){
            string parent=Path.GetDirectoryName(local);
            SafeDirectory(parent);
            Directory.CreateDirectory(parent);
            string tmp=Path.Combine(parent,"."+Guid.NewGuid().ToString("N")+".andowstmp");
            try{
                string r=Cmd("pull -Z "+Quote(phone)+" "+Quote(tmp),600000);
                if(!r.Contains("file pulled")||PhoneStamp(phone)!=remote || SharedFolder!=root)throw new IOException("接收期间文件或共享目录发生变化。");
                SafeDirectory(parent);
                if(HostStamp(local)!=before)throw new IOException("电脑文件已变化。");
                if(before=="")File.Move(tmp,local);
                else File.Replace(tmp,local,null);
                return HostStamp(local);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
        static string ConflictPath(string path){
            string dir=Path.GetDirectoryName(path),name=Path.GetFileNameWithoutExtension(path),ext=Path.GetExtension(path);
            for(int i=1;;i++){
                string p=Path.Combine(dir,name+" (安卓副本 "+i+")"+ext);
                if(!File.Exists(p)&&!Directory.Exists(p))return p;
            }
        }
        static string Stamp(Dictionary<string,string> files,string name){
            string result;
            return files.TryGetValue(name,out result)?result:"";
        }
        // Store the last matching pair, never propagate deletion. A concurrent edit
        // keeps the Android version in a separate file before the Windows version is sent.
        static int SyncFiles(string root,Dictionary<string,string> remote){
            string dir=AndroidShare(root);
            string index=Path.Combine(Data,"share-"+Profile+"-"+FolderKey(root)+".tsv");
            var old=new Dictionary<string,string>(Names);
            if(File.Exists(index))foreach(string line in File.ReadAllLines(index)){
                int i=line.IndexOf('\t');
                if(i>0)old[line.Substring(0,i)]=line.Substring(i+1);
            }
            var local=LocalFiles(root,"").ToDictionary(n=>n,n=>HostStamp(Path.Combine(root,n)),Names);
            var next=new Dictionary<string,string>(Names);
            int failed=0;
            bool checkedDevice=false;
            foreach(string name in local.Keys.Union(remote.Keys,Names)){
                string h=Stamp(local,name),a=Stamp(remote,name),prev=Stamp(old,name);
                if(prev==h+"\t"+a){next[name]=prev;continue;}
                if(SharedFolder!=root)return 0;
                // Transfers use separate adb processes. Verify the target again
                // before the first change, never on unchanged background scans.
                if(!checkedDevice){
                    if(!Ready())throw new IOException("安卓环境已断开。");
                    checkedDevice=true;
                }
                string file=Path.Combine(root,name.Replace('/','\\')),phone=dir+"/"+name;
                string[] prior=prev.Split('\t');
                if(prior.Length!=2)prior=new[]{"",""};
                try{
                    bool send=h!="" && h!=prior[0],receive=a!="" && a!=prior[1];
                    if(send&&receive){
                        if(SameFile(file,phone))send=false;
                        else ReceiveFile(ConflictPath(file),phone,"",a,root);
                        receive=false;
                    }
                    if(send) a=SendFile(file,phone,h,a,root);
                    if(receive) h=ReceiveFile(file,phone,h,a,root);
                    next[name]=h+"\t"+a;
                }catch(Exception e){
                    if(prev!="")next[name]=prev;
                    failed++;
                    Log("共享文件 "+e.Message);
                }
            }
            if(next.Count!=old.Count||next.Any(pair=>Stamp(old,pair.Key)!=pair.Value)){
                string tmp=index+".tmp";
                File.WriteAllLines(tmp,next.Select(pair=>pair.Key+"\t"+pair.Value));
                if(File.Exists(index))File.Replace(tmp,index,null);else File.Move(tmp,index);
            }
            return failed;
        }
    }
}
