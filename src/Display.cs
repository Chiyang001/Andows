using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Reflection;

namespace Andows {
    internal static partial class Engine {
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();

        // A running guest does not run the provisioning step on an Andows update.
        // Select the embedded display server at each window launch, under Operation.
        static string DisplayServer(){
            const string name="andows-screen.jar";
            string path=Path.Combine(Data,name);
            using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using(var buffer=new MemoryStream()){
                src.CopyTo(buffer);
                byte[] bytes=buffer.ToArray();
                if(!File.Exists(path)||!File.ReadAllBytes(path).SequenceEqual(bytes))
                    File.WriteAllBytes(path,bytes);
            }
            return path;
        }

        // A virtual display keeps producing frames behind a minimized Windows window.
        // Leave the activity, audio and network running. Only pace the encoder.
        static readonly Dictionary<int,string> rates=new Dictionary<int,string>();
        internal static int WindowMode(bool minimized,bool otherAndroidActive){
            return minimized?2:otherAndroidActive?1:0;
        }
        static string PaceChange(Process p,string display,bool androidActive,IntPtr foreground){
            var handle=p.MainWindowHandle;
            if(handle==IntPtr.Zero)return null;
            int mode=WindowMode(IsIconic(handle),androidActive && handle!=foreground);
            string key=Profile+"."+display+"."+mode;
            string previous;
            if(rates.TryGetValue(p.Id,out previous) && key==previous)return null;
            string path="/data/local/tmp/andows-pace-"+display;
            // bind() clears old hints on a newly created display. A new guard, however,
            // must also restore normal speed if a previous guard had throttled it.
            rates[p.Id]=key;
            return mode==0?"rm -f "+path:"printf "+(mode==1?"1":"22")+" > "+path;
        }
    }
}
