using System;
using System.Runtime.InteropServices;

namespace Andows {
    internal static class WindowShape {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
        // Keep the OS frame intact when DWM does not support rounded corners.
        // A custom region also clips SDL's non-client caption and resize borders.
        internal static void Enable(IntPtr window){
            int round=2; // DWMWCP_ROUND
            DwmSetWindowAttribute(window,33,ref round,sizeof(int));
        }
    }
}
