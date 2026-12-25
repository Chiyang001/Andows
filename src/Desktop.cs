using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using System.Collections.Generic;

namespace Andows {
    internal enum Guest { Standard, Large, Play32, Play64, Core }

    internal class Entry {
        public readonly string Id,Key;
        public readonly int Number;
        public bool IsClone {get{return Number>1;}}
        internal bool FactoryEntry {get{return Target==Guest.Core && Engine.FactoryApp(Id);}}
        internal string DisplayKey {get{return IsClone?Key.Substring(3):Id;}}
        internal bool CanClone {get{return Target==Guest.Core && Id!=Engine.Store && Id!="top.andows.home" && Id!="top.andows.input";}}
        public string Label,Hash,Shortcut;
        public bool Landscape,Game;
        public Guest Target;
        internal string EnvironmentLabel {get{return Target==Guest.Core?"Android 15":Target==Guest.Play32?"Play 32 位":Target==Guest.Play64?"Play 64 位":"";}}
        public string Folder { get {return Path.Combine(Engine.Data,"apps",Key);} }
        public string Ico { get {return Path.Combine(Folder,"app.ico");} }
        public string Png { get {return Path.Combine(Folder,"app.png");} }
        public string FileName {get {return Path.Combine(Folder,"info.txt");}}
        // Play devices have independent Android user data, even for the same package.
        // Keep older shortcut arguments and standard/large profile records unchanged.
        internal static string KeyFor(Guest guest,string id){
            return guest==Guest.Core?"15+"+id:guest==Guest.Play32?"32+"+id:guest==Guest.Play64?"64+"+id:id;
        }
        // Keep the original 15+package and R6 15+2+package shortcut formats.
        static bool ParseKey(string key,out int number,out string id){
            number=1;id=key;
            if(key==null)return false;
            if(key.StartsWith("15+",StringComparison.Ordinal)){
                id=key.Substring(3);
                int split=id.IndexOf('+');
                if(split>=0){
                    string part=id.Substring(0,split);
                    if(!Regex.IsMatch(part,@"\A[1-9][0-9]*\z") || !Int32.TryParse(part,out number) || number<2)return false;
                    id=id.Substring(split+1);
                }
            }else if(key.StartsWith("32+",StringComparison.Ordinal)||key.StartsWith("64+",StringComparison.Ordinal))id=key.Substring(3);
            return Apk.Valid(id);
        }
        internal static bool ValidKey(string key){
            int number;string id;
            return ParseKey(key,out number,out id);
        }
        public Entry(string key) {
            if(!ParseKey(key,out Number,out Id)) throw new Exception("应用标识无效。");
            Key=key;
            Target=key.StartsWith("15+")?Guest.Core:key.StartsWith("32+")?Guest.Play32:key.StartsWith("64+")?Guest.Play64:Guest.Standard;
            Label=Id;
            if(File.Exists(FileName)){
                var values=File.ReadAllLines(FileName);
                if(values.Length>=3) { Label=values[0]; Hash=values[1]; Shortcut=values[2]; }
                if(Number==2 && Label.EndsWith(" · 分身",StringComparison.Ordinal))Label+=" 2";
                if(values.Length>=5) { Landscape=values[3]=="landscape"; Game=values[4]=="game"; }
                if(Target==Guest.Standard && values.Length>=6 && values[5]=="large")Target=Guest.Large;
            }
        }
        public static IEnumerable<Entry> All() {
            string dir=Path.Combine(Engine.Data,"apps");
            Directory.CreateDirectory(dir);
            return Directory.GetDirectories(dir).Select(Path.GetFileName).Where(ValidKey).Select(id=>new Entry(id))
                .Where(x=>!String.IsNullOrEmpty(x.Hash)).OrderByDescending(x=>File.GetLastWriteTimeUtc(x.FileName));
        }
        public void Save(){
            Directory.CreateDirectory(Folder);
            File.WriteAllLines(FileName,new[]{Label,Hash,Shortcut,Landscape?"landscape":"auto",Game?"game":"app",
                Target==Guest.Standard?"default":Target.ToString().ToLowerInvariant()});
        }
        public void SetMeta(string info) {
            Directory.CreateDirectory(Folder);
            foreach(var line in info.Split('\n')){
                if(line.StartsWith("ORIENTATION=")){
                    Landscape=Regex.IsMatch(line.Trim(),@"^ORIENTATION=(0|6|8|11)$");
                }
                if(line.StartsWith("GAME="))Game=line.Trim()=="GAME=true";
                if(line.StartsWith("NAME=")) {
                    string name=Encoding.UTF8.GetString(Convert.FromBase64String(line.Substring(5)));
                    name=Regex.Replace(name,@"[\p{Cc}\p{Cf}\p{Zl}\p{Zp}<>""/\\:|?*]","").Trim(' ','.');
                    if(name.Length>0)Label=name.Substring(0,Math.Min(name.Length,56));
                }
                if(line.StartsWith("ICON=")){
                    var bytes=Convert.FromBase64String(line.Substring(5));
                    WriteIcon(bytes);
                }
            }
        }
        internal void WriteIcon(byte[] bytes){
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Png,bytes);
            using(var w=new BinaryWriter(File.Create(Ico))) {
                w.Write(new byte[]{0,0,1,0,1,0,128,128,0,0,1,0,32,0});
                w.Write(bytes.Length);w.Write(22);w.Write(bytes);
            }
        }
        // Explicit menu commands may always create a shortcut. The startup,
        // reopen and clone paths share this opt-out across processes.
        internal void AutoLink(){
            if(!Engine.AutoShortcuts || FactoryEntry)return;
            try{Link();}catch(Exception ex){Engine.Log("创建桌面快捷方式 "+ex.Message);}
        }
        public void Link() {
            if(Desktop.Owns(Shortcut,Key)){Taskbar.Stamp(this);return;}
            string name=Label;
            if(EnvironmentLabel!="")name+=" ("+EnvironmentLabel+")";
            if(Regex.IsMatch(name,@"^(con|prn|aux|nul|com\d|lpt\d)(\.|$)",RegexOptions.IgnoreCase)) name="Andows "+name;
            Shortcut=Desktop.Link(name,"--open "+Key,File.Exists(Ico)?Ico:Desktop.Exe);
            Save();
            Taskbar.Stamp(this);
        }
        public void Forget(){
            if(Desktop.Owns(Shortcut,Key)) File.Delete(Shortcut);
            File.Delete(FileName);File.Delete(Ico);File.Delete(Png);
            File.Delete(Path.Combine(Folder,"window.pid"));
            File.Delete(Path.Combine(Folder,"pending.dex"));
            File.Delete(Path.Combine(Folder,"last-anr"));
            File.Delete(Path.Combine(Folder,"first-window.pending"));
            File.Delete(Path.Combine(Folder,"scrcpy.png"));
            File.Delete(Path.Combine(Folder,"disconnected.png"));
            if(!Directory.EnumerateFileSystemEntries(Folder).Any()) Directory.Delete(Folder);
        }
    }
    internal static partial class Desktop {
        public static readonly string Exe=typeof(Desktop).Assembly.Location;
        const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
        static string StartupCommand {get{return "\""+Exe+"\" --startup";}}
        public static bool AutoStart {
            get {
                using(var run=Registry.CurrentUser.OpenSubKey(RunKey))
                    return run!=null&&String.Equals(run.GetValue("Andows") as string,StartupCommand,StringComparison.OrdinalIgnoreCase);
            }
            set {
                using(var run=Registry.CurrentUser.CreateSubKey(RunKey)){
                    if(value)run.SetValue("Andows",StartupCommand,RegistryValueKind.String);
                    else if(String.Equals(run.GetValue("Andows") as string,StartupCommand,StringComparison.OrdinalIgnoreCase))
                        run.DeleteValue("Andows",false);
                }
            }
        }
        static readonly string Home=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        const string Classes=@"Software\Classes\", Key="Andows.Apk", State=@"Software\Andows";
        [DllImport("shell32.dll")] static extern void SHChangeNotify(int id,uint flags,IntPtr a,IntPtr b);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr hwnd,int command);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr LoadImage(IntPtr h,string file,uint type,int w,int height,uint flags);
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr wp,IntPtr lp,uint flags,uint ms,out IntPtr result);
        public static void Icon(IntPtr h,string file) {
            if(!File.Exists(file))return;
            IntPtr icon=LoadImage(IntPtr.Zero,file,1,0,0,16),r;
            if(icon==IntPtr.Zero)return;
            for(int i=0;i<2;i++)SendMessageTimeout(h,0x80,(IntPtr)i,icon,2,500,out r);
        }
        static dynamic Shortcut(string path) {
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            return shell.CreateShortcut(path);
        }
        public static bool Owns(string path,string id) {
            try {
                if(string.IsNullOrEmpty(path)||!String.Equals(Path.GetDirectoryName(path),Home,StringComparison.OrdinalIgnoreCase)||
                   !path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)||!File.Exists(path))return false;
                return Taskbar.Matches(path,"--open "+id);
            }catch{return false;}
        }
        public static string Link(string name,string args,string icon) {
            for(int i=0;i<100;i++){
                string path=Path.Combine(Home,name+(i==0?"":" (Andows "+i+")")+".lnk");
                if(File.Exists(path)) {
                    try{
                        if(Taskbar.Matches(path,args))return path;
                    }catch{}
                    continue;
                }
                dynamic link=Shortcut(path);
                link.TargetPath=Exe;link.Arguments=args;link.WorkingDirectory=Path.GetDirectoryName(Exe);
                link.IconLocation=icon+",0";link.Description="Andows · "+name;
                link.Save();return path;
            }
            throw new Exception("无法创建桌面快捷方式。");
        }
        static readonly string[] Extensions={".apk",".apks"};
        [DllImport("Shlwapi.dll",CharSet=CharSet.Unicode)]
        static extern int AssocQueryString(uint flags,uint type,string association,string extra,StringBuilder result,ref int size);
        static bool OpensWithAndows(string suffix){
            int size=4096;
            var path=new StringBuilder(size);
            return AssocQueryString(0,2,suffix,"open",path,ref size)==0 &&
                string.Equals(path.ToString(),Exe,StringComparison.OrdinalIgnoreCase);
        }
        public static bool IsDefault {get{return Extensions.All(OpensWithAndows);}}
        public static bool AnyDefault {get{return Extensions.Any(OpensWithAndows);}}
        public static void Associate(bool enable) {
            if(enable)using(var prog=Registry.CurrentUser.CreateSubKey(Classes+Key)){
                prog.SetValue("","安卓应用安装包");
                using(var cmd=prog.CreateSubKey(@"shell\open\command"))cmd.SetValue("","\""+Exe+"\" \"%1\"");
                using(var ico=prog.CreateSubKey("DefaultIcon"))ico.SetValue("","\""+Exe+"\",0");
            }
            using(var state=Registry.CurrentUser.CreateSubKey(State))
            foreach(string suffix in Extensions)
            using(var ext=enable?Registry.CurrentUser.CreateSubKey(Classes+suffix):Registry.CurrentUser.OpenSubKey(Classes+suffix,true)){
                if(ext==null)continue;
                string previous=suffix==".apk"?"PreviousHandler":"PreviousApksHandler";
                bool associated=(ext.GetValue("") as string)==Key;
                if(enable){
                    using(var open=ext.CreateSubKey("OpenWithProgids"))open.SetValue(Key,new byte[0],RegistryValueKind.None);
                    if(!associated)state.SetValue(previous,ext.GetValue("",""));
                    ext.SetValue("",Key);
                } else if(associated) {
                    string prev=state.GetValue(previous,"") as string;
                    if(String.IsNullOrEmpty(prev))ext.DeleteValue("",false);else ext.SetValue("",prev);
                    state.DeleteValue(previous,false);
                }
            }
            SHChangeNotify(0x8000000,0,IntPtr.Zero,IntPtr.Zero);
        }
    }
}
