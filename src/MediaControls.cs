using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

namespace Andows {
    internal static partial class Engine {
        internal sealed class Levels {
            internal int Volume,Maximum,Brightness;
            internal int Percent {get{return (int)Math.Round(100.0*Volume/Maximum);}}
        }
        const string MediaQuery="cmd media_session volume --stream 3 --get";
        const string LevelQuery=MediaQuery+"; echo ANDOWS_LIGHT=$(settings get system screen_brightness)";
        internal static Levels ParseLevels(string text){
            var volume=Regex.Match(text,@"volume is (\d+) in range \[0\.\.(\d+)\]");
            var light=Regex.Match(text,@"ANDOWS_LIGHT=(\d+)");
            int max=volume.Success?int.Parse(volume.Groups[2].Value):0;
            if(max<=0 || max>1000)throw new IOException("未能读取安卓媒体音量。");
            int brightness=100;
            if(light.Success){
                // Android's brightness slider is perceptual, the setting is linear.
                double x=Math.Min(255,int.Parse(light.Groups[1].Value))*12.0/255;
                brightness=(int)Math.Round(100*(x<=1?.5*Math.Sqrt(x):.17883277*Math.Log(x-.28466892)+.55991073));
            }
            return new Levels{Volume=Math.Min(max,int.Parse(volume.Groups[1].Value)),Maximum=max,Brightness=brightness};
        }
        internal static Levels AdjustLevels(Entry item,Process p,bool primary,string command,int steps){
            if(!OwnScreen(item,p,primary)||!Owned(3000))throw new IOException("安卓窗口已断开。");
            if(command==null)return ParseLevels(Shell(LevelQuery));
            if(command=="brighter" || command=="dimmer"){
                string key=command=="brighter"?"221":"220";
                return ParseLevels(Shell("input keyevent "+key+"; sleep 0.10; "+LevelQuery,5000));
            }
            if(current==Guest.Core){
                string arg=command=="mute"?"--ez mute true":"--ei steps "+steps;
                string answer=Shell("am broadcast --user 0 -n top.andows.home/.Volume "+arg+"; "+LevelQuery,5000);
                if(!answer.Contains("result=1"))throw new IOException("未能调整媒体音量，请检查安卓音频设置。");
                return ParseLevels(answer);
            }
            if(command=="mute")return ParseLevels(Shell("input keyevent 164; sleep 0.1; "+LevelQuery));
            var prior=ParseLevels(Shell(LevelQuery));
            int step=Math.Max(1,(int)Math.Round(prior.Maximum*.05));
            int target=Math.Max(0,Math.Min(prior.Maximum,prior.Volume+steps*step));
            return ParseLevels(Shell("cmd media_session volume --stream 3 --set "+target+" --show; "+LevelQuery));
        }
    }
}
