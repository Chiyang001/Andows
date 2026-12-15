using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Andows {
    internal static partial class Engine {
        // Legacy 8 GiB userdata disks cannot be expanded safely in-place. Keep previously
        // installed packages in their original profile, including when applying an update.
        static bool UseLargeProfile(Entry item,Apk apk){
            if(item==null)return false;
            if(!String.IsNullOrEmpty(item.Hash)||apk==null)return item.Target==Guest.Large;
            if(apk.Length<512L*1024*1024 && !apk.HasGameEngine)return false;
            var config=Path.Combine(Avd,@"Andows.avd\config.ini");
            return File.Exists(config) && Regex.IsMatch(File.ReadAllText(config),
                @"(?im)^disk\.dataPartition\.size\s*=\s*(4|8|12|16)G\s*$");
        }
        [StructLayout(LayoutKind.Sequential)]
        struct MemoryStatus {
            internal uint Length,Load;
            internal ulong Total,Available,CommitLimit,CommitFree,Virtual,VirtualFree,Extended;
        }
        [DllImport("kernel32.dll")]
        static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
        // Physical RAM alone overestimates the budget on a busy PC. Leave room for
        // the desktop, graphics buffers and any other running Android instance.
        internal static int RamBudget(int total,int free,int commit){
            int reserve=Math.Min(4096,Math.Max(1536,total/5));
            int max=Math.Min(12288,(total+512)/3);
            int budget=Math.Min(max,Math.Min(free-reserve,commit-2048));
            if(budget<2048)throw new Exception("当前可用内存不足，请先关闭占用内存较多的程序后重试。");
            return budget/512*512;
        }
        internal static int CoreBudget(int threads){
            // The bundled x86_64 engine clamps requests above six to six.
            return Math.Min(6,Math.Max(2,threads-1));
        }
        // Play devices often share the host with the original Android session.
        // Keep 2 GiB free for Windows and graphics, and cap the secondary VM.
        internal static int PlayRamBudget(int free,int commit){
            int budget=Math.Min(4096,Math.Min(free,commit)-2048);
            if(budget<2048)throw new Exception("启动 Google Play 环境需要至少 4 GiB 可用内存。请关闭不用的应用，或在设置中关闭安卓环境后重试。");
            return budget/512*512;
        }
        static string HardwareArgs(bool compatible){
            var m=new MemoryStatus{Length=(uint)Marshal.SizeOf(typeof(MemoryStatus))};
            int cores=CoreBudget(Environment.ProcessorCount), ram=3072;
            if(GlobalMemoryStatusEx(ref m)){
                int total=(int)(m.Total>>20),free=(int)(m.Available>>20),commit=(int)(m.CommitFree>>20);
                Log(Profile+" 主机 "+Environment.ProcessorCount+" 线程，内存 "+total+" MiB，可用 "+free+" MiB，可提交 "+commit+" MiB");
                ram=Play?PlayRamBudget(free,commit):RamBudget(total,free,commit);
            }
            if(compatible){ram=Math.Min(3072,ram);cores=Math.Min(4,cores);}
            Log(Profile+" 安卓配置 "+cores+" 核 "+ram+" MiB");
            return " -cores "+cores+" -memory "+ram;
        }
        // Match density to the render size so Android keeps a 400 x 720 dp viewport.
        // A full-size stream can queue hundreds of milliseconds in the guest AVC encoder.
        internal static string StreamSize(bool landscape,bool game,bool lowMemory){
            int scale=lowMemory?7:game?9:8;
            int shortSide=80*scale,longSide=144*scale;
            return (landscape?longSide+"x"+shortSide:shortSide+"x"+longSide)+"/"+(32*scale);
        }
        static string DisplaySpec(Entry item){
            var m=new MemoryStatus{Length=(uint)Marshal.SizeOf(typeof(MemoryStatus))};
            bool small=Environment.ProcessorCount<8 || (GlobalMemoryStatusEx(ref m)&&m.Available<3072UL*1048576);
            return StreamSize(item.Landscape,item.Game,small);
        }
        static int WindowWidth(Entry item){
            var area=System.Windows.SystemParameters.WorkArea;
            return item.Landscape?(int)Math.Min(1152,Math.Min(area.Width*.84,area.Height*1.48)):
                Math.Min(540,(int)(area.Height*.46));
        }
        static string StandardInstall(Apk apk,Action<string> status,string reason){
            Log("普通安装 "+reason);
            status("正在使用标准安装方式");
            return Cmd("install "+(current==Guest.Core?"--user 0 ":"")+"--no-incremental -r "+Quote(apk.FilePath),600000);
        }
        // A launcher interruption between commit and writing info.txt must not reinstall an identical APK.
        static bool RecoverInstalled(Apk apk,Entry entry) {
            if(apk.IsArchive || !String.IsNullOrEmpty(entry.Hash))return false;
            string installed=Shell("pm path "+entry.Id);
            if(!Regex.IsMatch(installed,@"\Apackage:/data/app/[A-Za-z0-9_~=/+.-]+/base\.apk\z"))return false;
            string actual=Shell("sha256sum '"+installed.Substring(8)+"'",30000);
            if(!actual.StartsWith(apk.Hash+" ",StringComparison.OrdinalIgnoreCase))return false;
            entry.SetMeta(Shell(Bridge+entry.Id,12000));
            entry.Hash=apk.Hash;
            entry.Save();
            if(apk.Length>=4194304)QueueOptimization(entry);
            Log("已核实并恢复本地安装记录 "+entry.Id);
            return true;
        }
        // Never dismiss Android's ANR dialog or restart an app behind the user's back.
        // Retry profile-guided optimization when the user has closed all app windows.
        internal static bool RepeatedHang(string previous,string current){
            DateTime a,b;
            if(!DateTime.TryParseExact(previous,"MM-dd HH:mm:ss.fff",CultureInfo.InvariantCulture,DateTimeStyles.None,out a) ||
               !DateTime.TryParseExact(current,"MM-dd HH:mm:ss.fff",CultureInfo.InvariantCulture,DateTimeStyles.None,out b))return false;
            return b>a && b-a<=TimeSpan.FromMinutes(10);
        }
        static void MarkSlowStart(string package,string stamp){
            var entry=new Entry(Entry.KeyFor(current,package));
            if(String.IsNullOrEmpty(entry.Hash)||entry.Target!=current)return;
            var last=Path.Combine(entry.Folder,"last-anr");
            if(File.Exists(last)){
                string previous=File.ReadAllText(last);
                if(previous==stamp || previous.Contains(" "+stamp+" ") || RepeatedHang(stamp,previous))return;
                if(RepeatedHang(previous,stamp)){
                    // Never terminate a live session or drop the user's app data.
                    // Only bypass quick restore on the next real engine start.
                    File.WriteAllText(ColdNext,"");
                    Log(Profile+" "+package+" 多次无响应，下次启动将重新引导安卓");
                }
            }
            File.WriteAllText(last,stamp);
            QueueOptimization(entry);
        }
        static void QueueOptimization(Entry entry){
            if(entry.Target==Guest.Play32 || entry.Target==Guest.Core)return;
            try{File.WriteAllText(Path.Combine(entry.Folder,"pending.dex"),entry.Hash);}
            catch(IOException e){Log(e.Message);}
        }
        // Only the UUID printed by our own ART command can be cancelled. Leave
        // other Android jobs untouched, and keep the pending file for the next idle period.
        internal static string CompilationId(string line){
            Guid id;
            var match=Regex.Match(line??"", @"\bpm art cancel ([a-fA-F0-9-]{36})'");
            return match.Success && Guid.TryParseExact(match.Groups[1].Value,"D",out id)?id.ToString("D"):null;
        }
        static bool CompileInBackground(string package){
            var start=StartInfo(Adb,Device+"shell "+Quote("cmd package compile -v -m speed-profile -p PRIORITY_BACKGROUND --primary-dex "+package));
            start.RedirectStandardOutput=start.RedirectStandardError=true;
            using(var process=Process.Start(start))
            using(var gate=new Mutex(false,@"Local\Andows.Operation")){
                var first=process.StandardOutput.ReadLineAsync();
                var errors=process.StandardError.ReadToEndAsync();
                var timer=Stopwatch.StartNew();
                string job=null;
                Task<string> rest=null;
                bool yield=false;
                while(!process.WaitForExit(80)){
                    if(rest==null && first.IsCompleted){
                        job=CompilationId(first.Result);
                        rest=process.StandardOutput.ReadToEndAsync();
                    }
                    if(!yield){
                        if(!Enter(gate,0))yield=true;
                        else{
                            gate.ReleaseMutex();
                            yield=DateTime.UtcNow-File.GetLastWriteTimeUtc(Used)<IdleDelay;
                        }
                    }
                    if((yield || timer.ElapsedMilliseconds>=300000) && job!=null){
                        if(Owned()){
                            string result=Shell("cmd package art cancel "+job,2500);
                            Log("前台优先 "+package+(result.Contains("Job cancelled")?" 已暂停空闲优化":" 优化已结束"));
                        }
                        job=null;
                    }
                    if(timer.ElapsedMilliseconds>=305000){
                        try{process.Kill();}catch{}
                        return false;
                    }
                }
                if(!first.Wait(3000))return false;
                if(rest==null)rest=process.StandardOutput.ReadToEndAsync();
                if(!Task.WaitAll(new Task[]{first,rest,errors},3000))return false;
                return process.ExitCode==0 && Regex.IsMatch(first.Result+"\n"+rest.Result,@"(?m)^Final Status: (PERFORMED|SKIPPED)\s*$");
            }
        }
        static readonly TimeSpan IdleDelay=TimeSpan.FromSeconds(90);
        // Only use the guest's ART compiler after the last app closes. Never hold the
        // install/launch mutex across compilation: a new launch must be able to proceed.
        static void OptimizeIdle(){
            foreach(var item in Entry.All()){
                string path=Path.Combine(item.Folder,"pending.dex");
                if(!File.Exists(path)||File.ReadAllText(path)!=item.Hash)continue;
                current=item.Target;
                if(!Owned())continue;
                // The foreground launcher can reconnect while an optimization is running.
                // Keep compilation at ART's background priority and off the window monitor thread.
                if(Instances(Screen).Length>0 || DateTime.UtcNow-File.GetLastWriteTimeUtc(Used)<IdleDelay)return;
                var sw=Stopwatch.StartNew();
                bool done=CompileInBackground(item.Id);
                Log("空闲优化 "+item.Id+" "+sw.ElapsedMilliseconds+" ms "+(done?"完成":"稍后重试"));
                if(done&&File.Exists(path)&&File.ReadAllText(path)==item.Hash)File.Delete(path);
                return;
            }
        }
        static string Install(Apk apk,Action<string> status){
            var timer=Stopwatch.StartNew();
            if(apk.IsArchive){
                string[] files=apk.SelectFiles(Shell("getprop ro.product.cpu.abilist"));
                status("正在安装 "+files.Length+" 个 APK 文件");
                string args=(files.Length==1?"install":"install-multiple")+(current==Guest.Core?" --user 0":"")+" --no-incremental -r "+String.Join(" ",files.Select(Quote));
                if(args.Length>32000)throw new IOException("分包路径过长，无法一次安装。请使用精简的设备专用 APKs。");
                Log(Profile+" 安装 APKs "+apk.Package+" 共 "+files.Length+" 个文件");
                return Cmd(args,600000);
            }
            if(current==Guest.Play32)return StandardInstall(apk,status,"Android 11");
            if(current==Guest.Core)return StandardInstall(apk,status,"Android 15");
            if(apk.Length<4*1024*1024)return StandardInstall(apk,status,"小型安装包");
            string size=apk.Length.ToString(CultureInfo.InvariantCulture);
            // The fast session defers ahead-of-time compilation. Android's installer still checks the APK.
            var space=Regex.Match(Shell("df -k /data | tail -1"),@"^\S+\s+\d+\s+\d+\s+(\d+)\s+");
            if(space.Success && long.Parse(space.Groups[1].Value)*1024L<2*apk.Length+512L*1024*1024)
                return StandardInstall(apk,status,"临时空间不足");
            string session=null;
            const string tmp="/data/local/tmp/andows-install.apk";
            bool committed=false,writeStarted=false;
            try{
                string create=Shell(Bridge+"session "+size+" "+apk.Package,15000);
                var match=Regex.Match(create,@"(?m)^SESSION=(\d+)\s*$");
                if(!match.Success)return StandardInstall(apk,status,"快速会话不可用");
                session=match.Groups[1].Value;
                status("正在传输安装包  "+(apk.Length/1048576)+" MB");
                writeStarted=true;
                // APK is already compressed. Do not recompress it over the local emulator link.
                string push=Cmd("push -Z "+Quote(apk.FilePath)+" "+tmp,360000);
                Log("安装传输 "+timer.ElapsedMilliseconds+" ms  "+size+" bytes");
                if(!push.Contains("file pushed")){
                    if(push.Contains("No space left"))return "INSTALL_FAILED_INSUFFICIENT_STORAGE";
                    throw new IOException("安装包传输失败，请检查安卓环境和剩余空间。");
                }
                status("正在快速安装 "+Path.GetFileNameWithoutExtension(apk.FilePath));
                string result=Shell("cmd package install-write -S "+size+" "+session+" base.apk "+tmp+
                    " && cmd package install-commit "+session,360000);
                committed=Regex.IsMatch(result,@"(?m)^Success\s*$");
                Log("系统安装结束 "+timer.ElapsedMilliseconds+" ms  "+apk.Package+" "+(committed?"成功":"失败"));
                return result;
            }finally{
                if(session!=null)try{
                    string cleanup=committed?"":"cmd package install-abandon "+session+"; ";
                    if(writeStarted)cleanup+="rm -f "+tmp;
                    if(Owned())Shell(cleanup,15000);
                }catch(Exception e){Log("安装清理 "+e.Message);}
            }
        }
    }
}
