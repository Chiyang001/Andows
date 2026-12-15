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

        // The Android 15 AVC encoder is software based. Limit the mirror, not
        // the guest resolution or the video's decoder. A small presentation
        // buffer smooths delivery jitter without adding latency to games.
        internal static string PlaybackOptions(bool wide,int width,bool game){
            if(game)return "";
            int edge=wide?width:(int)Math.Ceiling(width*16.0/9);
            int limit=edge<=1280?1280:1536;
            return " --max-size="+limit+" --video-buffer=24 --video-codec-options=priority=0,latency=0,max-bframes=0";
        }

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
        internal static int WindowMode(bool minimized){
            return minimized?2:0;
        }
        static string PaceChange(Process p,string display){
            var handle=p.MainWindowHandle;
            if(handle==IntPtr.Zero)return null;
            int mode=WindowMode(IsIconic(handle));
            string key=Profile+"."+display+"."+mode;
            string previous;
            if(rates.TryGetValue(p.Id,out previous) && key==previous)return null;
            string path="/data/local/tmp/andows-pace-"+display;
            // bind() clears old hints on a newly created display. A new guard, however,
            // must also restore normal speed if a previous guard had throttled it.
            rates[p.Id]=key;
            return mode==0?"rm -f "+path:"printf 22 > "+path;
        }
    }
}
