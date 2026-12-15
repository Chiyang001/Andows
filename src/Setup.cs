using Microsoft.Win32;
using System;
using System.IO;
using System.Linq;

namespace Andows {
    internal static partial class Desktop {
        internal static bool Setup(string action){
            if(action!="--setup-desktop" && action!="--setup-apk" && action!="--setup-clean")return false;
            try{
                if(action=="--setup-desktop")Link("Andows","",Exe);
                else if(action=="--setup-apk")Associate(true);
                else CleanIntegration();
            }catch(Exception ex){
                Engine.Log("安装维护 "+ex.Message);
                Environment.ExitCode=1;
            }
            return true;
        }
        static void CleanIntegration(){
            // Leave the emulator, installed packages and user files intact. A portable
            // copy may have separate shortcuts, startup registration and APK handler.
            if(AutoStart)AutoStart=false;
            string command;
            using(var key=Registry.CurrentUser.OpenSubKey(Classes+Key+@"\shell\open\command"))
                command=key==null?null:key.GetValue("") as string;
            if(String.Equals(command,"\""+Exe+"\" \"%1\"",StringComparison.OrdinalIgnoreCase)){
                Associate(false);
                foreach(string suffix in Extensions)
                using(var choices=Registry.CurrentUser.OpenSubKey(Classes+suffix+@"\OpenWithProgids",true))
                    if(choices!=null)choices.DeleteValue(Key,false);
                Registry.CurrentUser.DeleteSubKeyTree(Classes+Key,false);
                SHChangeNotify(0x8000000,0,IntPtr.Zero,IntPtr.Zero);
            }
            if(Directory.Exists(Home)){
                foreach(var link in Directory.EnumerateFiles(Home,"Andows*.lnk")){
                    if(OwnsLauncher(link))File.Delete(link);
                }
            }
            if(Directory.Exists(Path.Combine(Engine.Data,"apps"))){
                foreach(var item in Entry.All()){
                    if(Owns(item.Shortcut,item.Key))File.Delete(item.Shortcut);
                }
            }
        }
        static bool OwnsLauncher(string path){
            try{return Taskbar.Matches(path,"");}catch{return false;}
        }
    }
}
