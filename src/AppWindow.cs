using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace Andows {
    internal static partial class Engine {
        // Only the activity on display 0 belongs to the shared primary surface.
        // An older task in the history, an IME or another display is not its owner.
        internal static string PrimaryCloseTarget(string state,string launched){
            string display=null;
            foreach(string row in state.Replace("\r","").Split('\n')){
                Match header=Regex.Match(row,@"^\s*Display #(\d+)\b");
                if(header.Success){display=header.Groups[1].Value;continue;}
                if(display!="0")continue;
                Match activity=Regex.Match(row,@"^\s*(?:topResumedActivity|mResumedActivity)\s*[:=]\s*ActivityRecord\{[^}]*?\bu0 ([\w.]+)/");
                if(!activity.Success)continue;
                string id=activity.Groups[1].Value;
                if(id=="top.andows.home")id=launched;
                return Apk.Valid(id) && id!="top.andows.home" && id!="top.andows.input"?id:null;
            }
            return null;
        }

        internal static bool CanStopPackage(string id,string packages){
            if(!Apk.Valid(id) || id=="top.andows.home" || id=="top.andows.input")return false;
            return packages.Replace("\r","").Split('\n').Contains("package:"+id);
        }

        // Stopped Android 15 tasks remain in recents with Activities=[].
        // Preserve Android's order but omit those empty history entries.
        internal static string LiveRecentApps(string tasks){
            var ids=new System.Collections.Generic.List<string>();
            string id=null;
            foreach(string row in tasks.Split('\n')){
                if(row.Contains("Recent #")){
                    id=Regex.Match(row,@"\b(?:I=|A=(?:\d+:)?)([a-zA-Z0-9_.]+)(?=[/\s}])").Groups[1].Value;
                }else if(row.Contains("Activities=[")){
                    if(row.Contains("ActivityRecord{") && Apk.Valid(id) && id!="top.andows.home" && !FactoryApp(id) && !ids.Contains(id))
                        ids.Add(id);
                    id=null;
                }
            }
            return String.Join(",",ids);
        }

        internal static void AppWindowClosed(Entry item,int pid,string token,bool primary){
            current=item.Target;
            // Serialize with Open/Remove. If the user already relaunched this app
            // or the VM was restarted, an old controls process must do nothing.
            using(var gate=new Mutex(false,@"Local\Andows.Operation")){
                if(!Enter(gate,60000)){Log("关窗时设备仍在准备，已跳过停止应用。");return;}
                try{
                    if(ExitPending())return;
                    string file=primary?PrimaryFile:Path.Combine(item.Folder,"window.pid");
                    if(!File.Exists(file) || File.ReadAllText(file)!=(primary?token:pid.ToString()))return;
                    if(!Owned(3000))return;
                    string target=item.Id;
                    if(primary){
                        // The SDK desktop and account flows are separate from app windows.
                        if(current!=Guest.Core)return;
                        string owner=File.Exists(file+".app")?File.ReadAllText(file+".app"):"";
                        string state=Shell("dumpsys activity activities | grep -E '^Display #|topResumedActivity|mResumedActivity'");
                        target=PrimaryCloseTarget(state,owner);
                        if(Apk.Valid(target)){
                            var separate=new Entry(Entry.KeyFor(Guest.Core,target));
                            foreach(var screen in Instances(Screen))using(screen){
                                if(OwnScreen(separate,screen,false))return;
                            }
                        }
                    }
                    int user=primary?0:EntryUser(item);
                    if(!Apk.Valid(target) || !CanStopPackage(target,Shell("pm list packages -3 --user "+user)))return;
                    if(!Owned(3000))return;
                    string result=Shell("am force-stop --user "+user+" "+target,10000);
                    Log(Profile+" 关窗停止 u"+user+" "+target+(result==""?"":" "+result));
                    // Otherwise the previous activity may resume playback unseen.
                    if(primary && result=="" && !ExitPending())ShowCoreHome(false);
                }finally{
                    gate.ReleaseMutex();
                }
            }
        }
    }
}
