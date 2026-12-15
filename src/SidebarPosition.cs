using System;

namespace Andows {
    // The floating position is a fraction of the usable travel, not of the
    // screen. Resizing and rotating keep the controls inside the same window.
    internal sealed class SidebarPosition {
        internal double X=1,Y=.5;
        internal bool Docked=true;
        internal static int Clamp(int value,int min,int max){
            return Math.Max(min,Math.Min(value,max));
        }
        internal static double Fraction(int n,int length,int snap){
            if(length<=0)return .5;
            int margin=Math.Min(snap,length/4);
            if(n<=margin)return 0;
            if(n>=length-margin)return 1;
            if(Math.Abs(n-length*.5)<=margin*.65)return .5;
            return Math.Max(0,Math.Min(1,(double)n/length));
        }
        internal void Drop(int x,int y,int width,int height,int snap,bool tab){
            if(!tab){
                X=Fraction(x,width,snap);
                Docked=X==0 || X==1;
            }
            Y=Fraction(y,height,snap);
        }
        internal void Reset(){X=1;Y=.5;Docked=true;}
    }
}
