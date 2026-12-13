using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;

class FrameLatency {
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int x,y,w,h; }
    [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd,out Rect r);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr hwnd,IntPtr dc,uint flags);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,uint msg,int button,int xy);
    static int Main(string[] args){
        SetThreadDpiAwarenessContext(new IntPtr(-4));
        var p=Process.GetProcessById(int.Parse(args[0]));
        if(p.ProcessName!="scrcpy" || p.MainWindowTitle!="AndowsFrameProbe")return 2;
        IntPtr hwnd=p.MainWindowHandle;
        Rect r;
        if(!GetClientRect(hwnd,out r)||r.w<100)return 3;
        var times=new List<int>();
        int samples=int.Parse(args[1]),failures=0;
        using(var bmp=new Bitmap(r.w,r.h))
        using(var graphics=Graphics.FromImage(bmp)){
            int x=r.w/2, y=r.h/2;
            for(int i=0;i<samples+3;i++){
                Thread.Sleep(67+i%5*3);
                bool bright=i%2==0;
                var t=Stopwatch.StartNew();
                int xy=x+((y+(bright?-r.h/4:r.h/4))<<16);
                PostMessage(hwnd,0x200,0,xy);
                if(!PostMessage(hwnd,0x201,1,xy))return 4;
                PostMessage(hwnd,0x202,0,xy);
                bool seen=false;
                while(t.ElapsedMilliseconds<2500){
                    var dc=graphics.GetHdc();
                    bool ok=PrintWindow(hwnd,dc,3);
                    graphics.ReleaseHdc(dc);
                    if(!ok)return 5;
                    Color color=bmp.GetPixel(x,y);
                    if(bright?color.R>220&&color.G>220&&color.B>220:color.R<30&&color.G<30&&color.B<30){seen=true;break;}
                    Thread.Sleep(2);
                }
                if(!seen){Console.WriteLine("miss "+i+" "+bmp.GetPixel(x,y)); bmp.Save(".cache/frames/miss.png"); failures++; if(failures>2)break; continue;}
                if(i>=3)times.Add((int)t.ElapsedMilliseconds);
            }
        }
        Console.WriteLine("samples: "+String.Join(",",times));
        if(failures!=0||times.Count<samples){Console.WriteLine("Missing input responses: "+failures);return 6;}
        times.Sort();
        Console.WriteLine("p50={0} ms p95={1} ms max={2} ms",times[(samples-1)/2],times[(int)Math.Ceiling(samples*.95)-1],times[samples-1]);
        return 0;
    }
}
