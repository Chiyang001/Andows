using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace Andows {
    internal static partial class Engine {
        const string RecoveryFile="first-window.pending";
        const string Player="cn.kuwo.player", EntryPage=Player+"/.activities.EntryActivity",
            FullEntry=Player+"/cn.kuwo.player.activities.EntryActivity",
            PermissionPage="com.google.android.permissioncontroller/com.android.permissioncontroller.permission.ui.GrantPermissionsActivity";
        static readonly DateTime EpochUtc=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc);

        static void ArmRecovery(Entry item,int pid){
            if(item.Id!=Player)return;
            try{
                using(var p=Process.GetProcessById(pid))
                    File.WriteAllText(Path.Combine(item.Folder,RecoveryFile),WindowToken(p));
            }catch(Exception){Log("未能记录首次启动窗口 "+item.Id);}
        }
        internal static string WindowToken(Process p){
            return p.Id+" "+p.StartTime.ToUniversalTime().Ticks;
        }

        // Kuwo can finish its only activity immediately after returning from the
        // system permission sheet. Require the entire sequence from the same task.
        // Missing events, user interaction on return or any other page fail closed.
        internal static string RecoveryProcess(string events,string display,long started,long now){
            if(!Regex.IsMatch(display,@"\A[1-9][0-9]{0,8}\z") || now<started || now-started>90000)return null;
            string task=null,entry=null,permission=null,pid=null;
            long resumed=0,finished=0;
            bool entryTap=false,permissionTap=false,permissionClosed=false;
            foreach(string line in events.Split('\n')){
                if(String.IsNullOrWhiteSpace(line)||line.StartsWith("--------- beginning of events"))continue;
                Match m=Regex.Match(line,@"^\s*(\d{10})\.(\d{3})\s+\d+\s+\d+\s+[A-Z]\s+(\w+)\s*:\s*(.*?)\s*$");
                if(!m.Success)return null;
                long t=Int64.Parse(m.Groups[1].Value+m.Groups[2].Value,CultureInfo.InvariantCulture);
                string tag=m.Groups[3].Value,data=m.Groups[4].Value;
                string[] f=data.Trim('[',']').Split(',');
                if(task==null){
                    if(tag!="wm_task_to_front" || f.Length!=3 || f[0]!="0" || f[2]!=display)continue;
                    if(t<started-3000 || t>started+12000 || !Regex.IsMatch(f[1],"^[0-9]+$"))return null;
                    task=f[1];continue;
                }
                if(tag=="am_proc_start"){
                    if(f.Length<6)return null;
                    if(f[3]!=Player)continue;
                    if(pid!=null || entry==null || f[0]!="0" || f[4]!="top-activity" ||
                       f[5]!="{"+FullEntry+"}" || !Regex.IsMatch(f[1],"^[1-9][0-9]*$"))return null;
                    pid=f[1];continue;
                }
                if(tag=="input_interaction"){
                    if(permissionClosed || !data.Contains("PointerEventDispatcher"+display+" (server)"))return null;
                    if(permission==null && pid!=null && data.Contains(" "+FullEntry+" (server)"))entryTap=true;
                    else if(permission!=null && data.Contains(" "+PermissionPage+" (server)"))permissionTap=true;
                    else return null;
                    continue;
                }
                if(tag=="wm_task_removed"){
                    if(finished==0 || f.Length<4 || f[0]!=task || f[2]!=display || f[3]!="removeChild")return null;
                    continue;
                }
                if(f.Length<4 || f[0]!="0" || f[2]!=task || finished!=0)return null;
                if(tag=="wm_create_activity" && f.Length>=5){
                    if(entry==null && f[3]==EntryPage && f[4]=="android.intent.action.MAIN")entry=f[1];
                    else if(entryTap && permission==null && f[3]==PermissionPage &&
                        f[4]=="android.content.pm.action.REQUEST_PERMISSIONS_FOR_OTHER")permission=f[1];
                    else return null;
                }else if(tag=="wm_finish_activity" && f.Length==5 && f[4]=="app-request"){
                    if(permissionTap && !permissionClosed && f[1]==permission && f[3]==PermissionPage)permissionClosed=true;
                    else if(resumed>0 && f[1]==entry && f[3]==EntryPage && t>=resumed && t-resumed<=5000)finished=t;
                    else return null;
                }else if(tag=="wm_resume_activity" && permissionClosed && resumed==0 && f[1]==entry && f[3]==EntryPage){
                    resumed=t;
                }else return null;
            }
            return finished>0 && now>=finished-1000 && now-finished<=15000 ? pid : null;
        }

        // On Android 15 the notification sheet may open before EntryActivity
        // is resumed. If the splash times out untouched, Android removes both
        // activities. Do not retry a dismissal, crash or background relaunch.
        internal static string SplashTimeout(string events,string display,int user,long started,long now){
            if(now<started || now-started>30000 || !Regex.IsMatch(display,@"^[1-9]\d*$"))return null;
            const string dialog="com.android.permissioncontroller/.permission.ui.GrantPermissionsActivity";
            string task=null,entry=null,permission=null,pid=null;
            long ended=0;
            bool removed=false;
            foreach(string line in events.Split('\n')){
                var row=Regex.Match(line,@"^\s*(\d{10})\.(\d{3})\s+\d+\s+\d+\s+\w\s+(\w+)\s*:\s*(.*)$");
                if(!row.Success)continue;
                long time=Int64.Parse(row.Groups[1].Value+row.Groups[2].Value);
                string tag=row.Groups[3].Value,data=row.Groups[4].Value.Trim().Trim('[',']');
                string[] f=data.Split(',');
                if(task==null){
                    if(tag=="wm_task_to_front" && f.Length==3 && f[0]==user.ToString() && f[2]==display &&
                        time>=started-3000 && time<=started+12000)task=f[1];
                    continue;
                }
                if(tag.StartsWith("input_") || tag=="wm_back_navi_canceled")return null;
                if(tag=="wm_task_removed" && f.Length>=4 && f[0]==task){
                    if(f[2]!=display || f[3]!="removeChild" || !removed)return null;
                    continue;
                }
                if(f.Length<3 || f[0]!=user.ToString())continue;
                if(tag.StartsWith("am_")){
                    if(tag=="am_proc_start" && f.Length>=6 && f[3]==Player && f[5]=="{"+FullEntry+"}" &&
                            Regex.IsMatch(f[1],"^[1-9][0-9]*$") && pid==null)pid=f[1];
                    else if(f[2]==Player || (f.Length>3 && f[3]==Player))return null;
                    continue;
                }
                if(f[2]!=task || f.Length<4)continue;
                if(tag=="wm_create_activity" && f.Length>=5 && f[3]==EntryPage && entry==null && f[4]=="android.intent.action.MAIN")entry=f[1];
                else if(tag=="wm_create_activity" && f.Length>=5 && f[3]==dialog && entry!=null && permission==null &&
                    f[4]=="android.content.pm.action.REQUEST_PERMISSIONS_FOR_OTHER")permission=f[1];
                else if(tag=="wm_finish_activity" && f.Length==5 && f[1]==entry && f[3]==EntryPage && f[4]=="app-request" && permission!=null)ended=time;
                else if(tag=="wm_resume_activity" && f[1]==permission && f[3]==dialog)continue;
                else if(tag=="wm_finish_activity" && f.Length==5 && f[1]==permission && f[3]==dialog && f[4]=="removeChild" && ended>0)removed=true;
                else return null;
            }
            return removed && now-ended>=0 && now-ended<=12000?pid:null;
        }
        static bool TryRecovery(Entry item,Process p,string display){
            if(item.Id!=Player || item.Target!=current)return false;
            string marker=Path.Combine(item.Folder,RecoveryFile);
            if(!File.Exists(marker))return false;
            bool dispatching=false;
            try{
                if(File.ReadAllText(marker)!=WindowToken(p))return false;
                File.Delete(marker); // consume before querying, even if the guard restarts or ADB times out
                long started=(long)(p.StartTime.ToUniversalTime()-EpochUtc).TotalMilliseconds;
                if(DateTime.UtcNow-p.StartTime.ToUniversalTime()>TimeSpan.FromSeconds(90))return false;
                string events=Shell("logcat -d -b events -v epoch -T '"+(started/1000-3).ToString(CultureInfo.InvariantCulture)+
                    ".000' -s wm_task_to_front wm_create_activity wm_finish_activity wm_resume_activity wm_task_removed "+
                    "wm_new_intent wm_back_navi_canceled am_proc_start am_kill am_proc_died am_anr am_crash input_interaction input_cancel",3000);
                long now=(long)(DateTime.UtcNow-EpochUtc).TotalMilliseconds;
                int user=EntryUser(item);
                string pid=current==Guest.Core?SplashTimeout(events,display,user,started,now):RecoveryProcess(events,display,started,now);
                if(pid==null)return false;
                string state=WindowState();
                p.Refresh();
                if(p.HasExited || p.MainWindowHandle==IntPtr.Zero || p.MainWindowTitle!=item.Label ||
                   !state.Contains("displayId="+display+", uniqueId='virtual:com.android.shell,2000,andows."+item.DisplayKey+",") ||
                   !state.Contains("Display #"+display+" "))return false;
                if(HasContent(state,display))return true; // app recovered while we read its events
                // Relaunch only through Android's normal launcher intent. No permissions
                // are granted and a process that has died or restarted is never retried.
                dispatching=true;
                string result=Shell("pidof "+Player+" | grep -qw "+pid+" && am start --user "+user+" --display "+display+
                    " -a android.intent.action.MAIN -c android.intent.category.LAUNCHER -p "+Player,4000);
                if(!result.Contains("Starting: Intent") || result.Contains("Error") || result.Contains("Exception"))return false;
                Log("首次权限页返回后入口已结束，原窗口重新启动一次 "+item.Id);
                return true;
            }catch(Exception){
                // A timeout after dispatch does not prove that Android failed to start.
                // Let the next empty-window check decide, without issuing a second start.
                Log("未能确认首次启动状态 "+item.Id);return dispatching;
            }
        }
    }
}
