using System;
using System.Runtime.InteropServices;

namespace Andows {
    internal sealed class WindowShape {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
        [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr window,IntPtr region,bool redraw);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out Bounds rect);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int left,int top,int right,int bottom,int width,int height);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr handle);
        [StructLayout(LayoutKind.Sequential)] struct Bounds {public int Left,Top,Right,Bottom;}
        readonly IntPtr host;
        readonly bool native;
        int width,height;
        internal static bool Enable(IntPtr window){
            int round=2; // DWMWCP_ROUND
            return DwmSetWindowAttribute(window,33,ref round,sizeof(int))==0;
        }
        internal WindowShape(IntPtr window){host=window;native=Enable(host);}
        // Older Windows versions need a region on the SDL window. Keep the
        // invisible resizing borders out of the visible corner calculation.
        internal void Update(bool zoom,int left,int top,int right,int bottom,double scale){
            if(native)return;
            if(zoom){
                if(width!=0){SetWindowRgn(host,IntPtr.Zero,true);width=height=0;}
                return;
            }
            Bounds frame;
            if((width==right-left && height==bottom-top) || !GetWindowRect(host,out frame))return;
            width=right-left;height=bottom-top;
            int size=(int)Math.Round(22*scale);
            var region=CreateRoundRectRgn(left-frame.Left,top-frame.Top,right-frame.Left+1,bottom-frame.Top+1,size,size);
            if(region!=IntPtr.Zero && SetWindowRgn(host,region,true)==0)DeleteObject(region);
        }
    }
}
