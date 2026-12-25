using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Shape=System.Windows.Shapes.Path;

namespace Andows {
    // Owned tool windows follow the SDL frame without changing the renderer or taking keyboard focus.
    internal sealed class WindowControls {
        [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left,Top,Right,Bottom; }
        [StructLayout(LayoutKind.Sequential)] struct Monitor { public int Size;public Rect Bounds,Work;public int Flags; }
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect rect);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out Rect rect);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h,ref Rect origin);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out Pixel point);
        [StructLayout(LayoutKind.Sequential)] struct Pixel {public int X,Y;}
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int width,int height,uint flags);
        delegate void SizeEvent(IntPtr hook,uint evt,IntPtr h,int obj,int child,uint thread,uint time);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first,uint last,IntPtr module,SizeEvent handler,int pid,uint tid,uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
        SizeEvent resize;
        IntPtr sizeHook;
        int originalWidth;
        bool? lastWide;
        bool moving;
        Rect previous;
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h,int flag);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr h,ref Monitor info);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int index,int value);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attr,out Rect rect,int size);
        readonly Entry item;
        readonly Process screen;
        readonly IntPtr host;
        readonly bool primary,native;
        readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(40)};
        readonly string preference=Path.Combine(Engine.Data,"hide-sidebar");
        readonly Window bar,tools,shade,tab;
        readonly SidebarPosition normalPosition=new SidebarPosition(),zoomPosition=new SidebarPosition();
        readonly DispatcherTimer hold=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(330)};
        Window pressed;
        Pixel grab;
        bool dragging;
        readonly WindowShape shape;
        readonly Dictionary<string,Button> buttons=new Dictionary<string,Button>();
        int monitorVersion,volumeSteps;
        bool volumeBusy,toggleMute;
        DateTime lastRead;
        double scale;
        bool collapsed;
        int brightness=100;
        // Keep the first window in place. Prefer free space next to it,
        // reserving room for the tools. Cascade only on crowded displays.
        internal static void PlaceNewWindow(Process screen,Process[] screens){
            IntPtr window=screen.MainWindowHandle;
            Rect rect;
            var monitor=new Monitor{Size=Marshal.SizeOf(typeof(Monitor))};
            if(!GetWindowRect(window,out rect) || !GetMonitorInfo(MonitorFromWindow(window,2),ref monitor))return;
            var work=monitor.Work;
            int width=rect.Right-rect.Left,height=rect.Bottom-rect.Top;
            int right=work.Right-width-84,bottom=work.Bottom-height-70;
            if(right<=work.Left || bottom<=work.Top)return;
            var occupied=new List<Rect>();
            var choices=new List<int>{rect.Left,work.Left+8,right};
            foreach(var other in screens){
                if(other.Id==screen.Id)continue;
                IntPtr h=other.MainWindowHandle;
                Rect r;
                if(h==IntPtr.Zero || IsIconic(h) || !IsWindowVisible(h) || !GetWindowRect(h,out r))continue;
                if(r.Right<=work.Left || r.Left>=work.Right || r.Top>=work.Bottom || r.Bottom<=work.Top)continue;
                occupied.Add(r);
                choices.Add(r.Right+90);
                choices.Add(r.Left-width-90);
            }
            if(occupied.Count==0)return;
            int x=rect.Left,y=SidebarPosition.Clamp(rect.Top,work.Top,bottom);
            long best=Int64.MaxValue;
            foreach(int preferred in choices){
                int left=SidebarPosition.Clamp(preferred,work.Left,right);
                long cost=Math.Abs(left-rect.Left);
                foreach(Rect r in occupied){
                    int overlap=Math.Min(left+width+84,r.Right+84)-Math.Max(left,r.Left);
                    if(overlap>0)cost+=10000L*overlap;
                    if(Math.Abs(left-r.Left)<32)cost+=100000000;
                }
                if(cost<best){best=cost;x=left;}
            }
            if(best>=100000000){
                x=SidebarPosition.Clamp(rect.Left+42*occupied.Count,work.Left,right);
                y=SidebarPosition.Clamp(rect.Top+38*occupied.Count,work.Top,bottom);
            }
            SetWindowPos(window,IntPtr.Zero,x,y,0,0,0x15);
        }
        readonly SemaphoreSlim queue=new SemaphoreSlim(1);
        static readonly Brush Surface=new LinearGradientBrush(Color.FromRgb(34,43,51),Color.FromRgb(21,29,36),90);
        static readonly Brush Line=new SolidColorBrush(Color.FromRgb(60,73,81));
        static readonly Brush Accent=new SolidColorBrush(Color.FromRgb(43,78,77));
        static readonly Brush Mint=new SolidColorBrush(Color.FromRgb(132,233,204));
        static readonly Brush Ink=new SolidColorBrush(Color.FromRgb(223,232,241));
        static string SizeFile(bool wide){return Path.Combine(Engine.Data,wide?"desktop-wide.width":"desktop-tall.width");}
        // SDL takes pixels. WPF WorkArea is in device-independent units and was
        // shrinking the initial client even further on high-DPI monitors.
        internal static int DesktopWidth(bool wide){
            var monitor=new Monitor{Size=Marshal.SizeOf(typeof(Monitor))};
            if(!GetMonitorInfo(MonitorFromWindow(IntPtr.Zero,1),ref monitor))return wide?1080:540;
            return DesktopWidth(wide,monitor.Work);
        }
        static int DesktopWidth(bool wide,Rect work){
            int w=work.Right-work.Left,h=work.Bottom-work.Top;
            double aspect=wide?16.0/9:9.0/16;
            int width=(int)Math.Min(w*.66,h*.78*aspect);
            try{
                int saved;
                var path=SizeFile(wide);
                if(Engine.RememberSize && File.Exists(path) && int.TryParse(File.ReadAllText(path),out saved) && saved>=280)width=saved;
            }catch(IOException){}
            return Math.Max(240,Math.Min(width,(int)Math.Min(w-125,(h-155)*aspect)));
        }
        void OnResize(IntPtr hook,uint evt,IntPtr h,int obj,int child,uint thread,uint time){
            Rect client;
            if(h!=host || !GetClientRect(h,out client))return;
            moving=evt==10;
            if(moving){originalWidth=client.Right;return;}
            if(originalWidth==0 || client.Right==originalWidth || IsZoomed(h) || IsIconic(h) || !Engine.RememberSize)return;
            try{File.WriteAllText(SizeFile(client.Right>client.Bottom),client.Right.ToString());}
            catch(Exception e){Engine.Log("保存窗口尺寸 "+e.Message);}
        }
        // SDL rotates the video around its top-left corner. Keep the old centre
        // and reserve enough space for both controls on the current monitor.
        bool Rotated(Rect work,int side,int barHeight){
            Rect client,frame;
            if(!GetClientRect(host,out client) || !GetWindowRect(host,out frame) || client.Bottom<=0 || client.Right<=0)return false;
            bool wide=client.Right>client.Bottom;
            if(IsZoomed(host)){lastWide=null;return false;}
            bool rotated=lastWide.HasValue && lastWide.Value!=wide && !moving;
            lastWide=wide;
            if(!rotated){previous=frame;return false;}
            int width=DesktopWidth(wide,work);
            int height=(int)Math.Round(width*(wide?9.0/16:16.0/9))+frame.Bottom-frame.Top-client.Bottom;
            width+=frame.Right-frame.Left-client.Right;
            int x=Math.Max(work.Left,Math.Min(work.Right-width-side,(previous.Left+previous.Right-width)/2));
            int y=Math.Max(work.Top,Math.Min(work.Bottom-height-barHeight,(previous.Top+previous.Bottom-height)/2));
            return SetWindowPos(host,IntPtr.Zero,x,y,width,height,0x4014);
        }
        internal static void Run(string[] args){
            int pid;
            if(!int.TryParse(args[2],out pid) || !Entry.ValidKey(args[1]))return;
            using(var gate=new Mutex(false,@"Local\Andows.Controls."+pid)){
                if(!gate.WaitOne(0))return;
                try{
                    var item=new Entry(args[1]);
                    using(var p=Process.GetProcessById(pid)){
                        bool primary=args[3]=="primary" || args[3]=="native";
                        if(!Engine.OwnScreen(item,p,primary) || Engine.ScreenHandle(p)==IntPtr.Zero)return;
                        // GetProcessById alone does not retain a handle after
                        // scrcpy exits. Keep it until the exit code is consumed.
                        p.EnableRaisingEvents=true;
                        string token=Engine.WindowToken(p);
                        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                        new WindowControls(item,p,primary,args[3]=="native");
                        Process requests=null;
                        if(primary && item.Target==Guest.Core)
                            try{requests=Engine.ListenToHome(item,p);}catch(Exception e){Engine.Log("桌面连接 "+e.Message);}
                        try{app.Run();}
                        finally{
                            if(requests!=null)using(requests){
                                try{if(!requests.HasExited)requests.Kill();}catch(InvalidOperationException){}
                            }
                        }
                        // The mirror exits cleanly on X / Alt+F4. A disconnect or
                        // decoder failure is not a request to discard the Android task.
                        if(p.HasExited && p.ExitCode==0)Engine.AppWindowClosed(item,p.Id,token,primary);
                    }
                }catch(Exception e){Engine.Log("窗口工具 "+e);}
                finally{gate.ReleaseMutex();}
            }
        }
        Window Panel(string title,UIElement body,bool passthrough){
            var w=new Window{
                WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,
                ShowActivated=false,AllowsTransparency=true,Background=Brushes.Transparent,Content=body,
                Title=title,Width=1,Height=1,Left=-32000,Top=-32000,UseLayoutRounding=true
            };
            var helper=new WindowInteropHelper(w){Owner=host};
            var handle=helper.EnsureHandle();
            SetWindowLong(handle,-20,GetWindowLong(handle,-20)|0x08000080|(passthrough?0x20:0));
            scale=HwndSource.FromHwnd(handle).CompositionTarget.TransformToDevice.M11;
            return w;
        }
        static Border SurfacePanel(UIElement content,CornerRadius radius,int padding){
            return new Border{Background=Surface,CornerRadius=radius,Padding=new Thickness(padding),Child=content,
                BorderBrush=Line,BorderThickness=new Thickness(1)};
        }
        static Shape Glyph(string geometry,int size,bool solid,bool mint){
            return new Shape{Data=Geometry.Parse(geometry),Stretch=Stretch.Uniform,Width=size,Height=size,
                Stroke=mint?Mint:Ink,Fill=solid?Ink:null,StrokeThickness=solid?1:1.6,
                StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round};
        }
        Button Key(string name,string label,string icon,int size=17){
            var frame=new FrameworkElementFactory(typeof(Border));
            frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(9));
            frame.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Button.BackgroundProperty));
            var content=new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
            content.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
            frame.AppendChild(content);
            bool mint=name=="home" || name=="expand" || name=="rotate" || name=="clone";
            var glyph=Glyph(icon,size,name=="back" || name=="recent",mint);
            var key=new Button{Name=name,ToolTip=label,Focusable=false,Content=glyph,
                Cursor=System.Windows.Input.Cursors.Hand,Background=Brushes.Transparent,
                Template=new ControlTemplate(typeof(Button)){VisualTree=frame}};
            System.Windows.Automation.AutomationProperties.SetName(key,label);
            buttons[name]=key;
            ToolTipService.SetInitialShowDelay(key,250);
            key.MouseEnter+=delegate{key.Background=Accent;glyph.Fill=glyph.Fill!=null?Mint:null;glyph.Stroke=Mint;};
            key.MouseLeave+=delegate{key.Background=Brushes.Transparent;glyph.Fill=glyph.Fill!=null?Ink:null;glyph.Stroke=mint?Mint:Ink;};
            key.PreviewMouseLeftButtonDown+=delegate{
                glyph.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.45,1,TimeSpan.FromMilliseconds(160)));
            };
            key.Click+=delegate{if(!dragging)Invoke(name);};
            return key;
        }
        WindowControls(Entry entry,Process p,bool main,bool systemBar){
            item=entry;screen=p;host=Engine.ScreenHandle(p);primary=main;native=systemBar;
            collapsed=File.Exists(preference);
            shade=Panel("Andows 亮度",new Border{Background=Brushes.Black,CornerRadius=new CornerRadius(0,0,9,9)},true);
            var keys=new UniformGrid{Rows=1,MaxWidth=304,Margin=new Thickness(18,0,18,0)};
            keys.Children.Add(Key("back","返回","M16,4 Q18,3 18,5 L18,19 Q18,21 16,20 L4,13 Q2,12 4,11 Z",14));
            keys.Children.Add(Key("home","安卓主页","M12,2 A10,10 0 1 1 11.99,2 Z",16));
            keys.Children.Add(Key("recent","最近任务","M6,3 H18 Q21,3 21,6 V18 Q21,21 18,21 H6 Q3,21 3,18 V6 Q3,3 6,3 Z",13));
            bar=Panel("Andows 导航",SurfacePanel(keys,new CornerRadius(12),4),false);
            var handle=SurfacePanel(Key("expand","展开侧边栏 · 长按上下移动","M15,5 L8,12 15,19",11),
                new CornerRadius(12,0,0,12),2);
            handle.BorderThickness=new Thickness(1,1,0,1);
            tab=Panel("Andows 展开工具",handle,false);
            var stack=new StackPanel{Width=35};
            var grip=new Border{Height=15,Background=Brushes.Transparent,Cursor=Cursors.SizeAll,
                ToolTip="长按侧栏可拖动，靠近边缘自动吸附。双击这里复位。"};
            grip.Child=new Border{Width=20,Height=3,CornerRadius=new CornerRadius(2),
                Background=new SolidColorBrush(Color.FromRgb(119,142,151))};
            grip.MouseLeftButtonDown+=(s,e)=>{
                if(e.ClickCount==2){
                    CancelDrag();Position.Reset();Follow();e.Handled=true;
                }
            };
            stack.Children.Add(grip);
            Action<Button> add=b=>{b.Height=35;stack.Children.Add(b);};
            Action rule=()=>stack.Children.Add(new Border{Height=1,Background=Line,Margin=new Thickness(7,6,7,6)});
            add(Key("hide","收起到右侧","M6,5 L13,12 6,19 M15,5 L22,12 15,19",14));
            rule();
            add(Key("rotate","切换横竖屏","M3,13 L13,3 Q14,2 15,3 L21,9 Q22,10 21,11 L11,21 Q10,22 9,21 L3,15 Q2,14 3,13 Z M2,8 Q2,2 8,2 M2,8 L5,6 M22,16 Q22,22 16,22 M22,16 L19,18",19));
            add(Key("auto","恢复自动旋转","M4,9 A9,9 0 0 1 20,7 L20,3 M20,7 H16 M20,15 A9,9 0 0 1 4,17 V21 M4,17 H8",16));
            if(!primary && item.CanClone)
                add(Key("clone","应用分身","M5,16 H4 Q2,16 2,14 V4 Q2,2 4,2 H14 Q16,2 16,4 V5 M10,8 H20 Q22,8 22,10 V20 Q22,22 20,22 H10 Q8,22 8,20 V10 Q8,8 10,8 Z M12,15 H18 M15,12 V18",19));
            rule();
            const string speaker="M2,9 H6 L11,5 V19 L6,15 H2 Z ";
            add(Key("louder","媒体音量 +",speaker+"M16,12 H24 M20,8 V16",19));
            add(Key("quieter","媒体音量 −",speaker+"M16,12 H24",19));
            add(Key("mute","静音或恢复",speaker+"M17,9 L23,15 M17,15 L23,9",19));
            rule();
            add(Key("brighter","提高窗口亮度","M12,7 A5,5 0 1 1 11.99,7 Z M12,1 V3 M12,21 V23 M1,12 H3 M21,12 H23 M4,4 L6,6 M18,18 L20,20 M20,4 L18,6 M6,18 L4,20",19));
            add(Key("dimmer","降低窗口亮度","M16,3 A9,9 0 1 0 21,17 A10,10 0 0 1 16,3 Z",16));
            tools=Panel("Andows 侧栏",SurfacePanel(new Viewbox{Child=stack,StretchDirection=StretchDirection.DownOnly},new CornerRadius(15),5),false);
            hold.Tick+=BeginDrag;
            BindDrag(tools);BindDrag(tab);
            tools.MouseEnter+=delegate{ReadLevels();};
            tools.ContentRendered+=delegate{ReadLevels();};
            shape=new WindowShape(host);
            if(main && entry.Target==Guest.Core){
                resize=OnResize;
                sizeHook=SetWinEventHook(10,11,IntPtr.Zero,resize,p.Id,0,0);
            }
            timer.Tick+=delegate{Follow();};
            timer.Start();
        }
        SidebarPosition Position {get{return IsZoomed(host)?zoomPosition:normalPosition;}}
        void BindDrag(Window panel){
            panel.PreviewMouseLeftButtonDown+=(s,e)=>{
                Rect frame;
                Pixel point;
                if(!GetWindowRect(new WindowInteropHelper(panel).Handle,out frame)||!GetCursorPos(out point))return;
                grab=new Pixel{X=point.X-frame.Left,Y=point.Y-frame.Top};
                pressed=panel;
                hold.Stop();hold.Start();
            };
            panel.PreviewMouseLeftButtonUp+=(s,e)=>{
                if(pressed!=panel)return;
                if(dragging){
                    e.Handled=true;
                    MoveSidebar(true);
                }
                CancelDrag();
                Follow();
            };
            panel.PreviewMouseMove+=(s,e)=>{if(pressed==panel && dragging)MoveSidebar(false);};
            panel.LostMouseCapture+=(s,e)=>{if(dragging && pressed==panel && Mouse.Captured!=panel)CancelDrag();};
        }
        void BeginDrag(object sender,EventArgs args){
            hold.Stop();
            if(pressed==null || Mouse.LeftButton!=MouseButtonState.Pressed || !pressed.IsVisible || !Mouse.Capture(pressed)){
                CancelDrag();return;
            }
            dragging=true;
            Mouse.OverrideCursor=collapsed?Cursors.SizeNS:Cursors.SizeAll;
            ((Border)pressed.Content).BorderBrush=Mint;
            MoveSidebar(false);
        }
        void CancelDrag(){
            hold.Stop();
            var panel=pressed;
            pressed=null;
            if(!dragging)return;
            dragging=false;
            Mouse.OverrideCursor=null;
            ((Border)panel.Content).BorderBrush=Line;
            if(Mouse.Captured==panel)Mouse.Capture(null);
        }
        int left,top,travelX,travelY,panelWidth,panelHeight;
        void MoveSidebar(bool drop){
            Pixel mouse;
            if(!GetCursorPos(out mouse))return;
            int x=collapsed?travelX:SidebarPosition.Clamp(mouse.X-grab.X-left,0,travelX);
            int y=SidebarPosition.Clamp(mouse.Y-grab.Y-top,0,travelY);
            if(drop)Position.Drop(x,y,travelX,travelY,Engine.AutoSnap?(int)(24*scale):0,collapsed);
            else Place(pressed,left+x,top+y,panelWidth,panelHeight);
        }
        void DisplayLevels(Engine.Levels levels){
            string sound="媒体音量 "+levels.Percent+"%";
            string light="屏幕亮度 "+levels.Brightness+"%";
            buttons["louder"].ToolTip=sound+" · 调高";
            buttons["quieter"].ToolTip=sound+" · 调低";
            buttons["mute"].ToolTip=sound+(levels.Volume==0?" · 恢复声音":" · 静音");
            buttons["brighter"].ToolTip=light+" · 调高";
            buttons["dimmer"].ToolTip=light+" · 调低";
            foreach(var name in new[]{"louder","quieter","mute","brighter","dimmer"})
                System.Windows.Automation.AutomationProperties.SetHelpText(buttons[name],buttons[name].ToolTip.ToString());
            // The captured video lacks the physical display's backlight.
            int mapped=100-(int)Math.Round(80*Math.Pow(1-levels.Brightness/100.0,3));
            if(brightness!=mapped){brightness=mapped;Follow();}
        }
        async void ReadLevels(){
            if(screen.HasExited || (DateTime.UtcNow-lastRead).TotalMilliseconds<380 || !queue.Wait(0))return;
            lastRead=DateTime.UtcNow;
            try{DisplayLevels(await Task.Run(()=>Engine.AdjustLevels(item,screen,primary,null,0)));}
            catch(Exception e){if(!screen.HasExited)Engine.Log("读取设备音量 "+e.Message);}
            finally{queue.Release();}
        }
        async void WatchSliders(int version){
            // Read back changes made by dragging the system slider, then stop polling.
            for(int i=0;i<6;i++){
                await Task.Delay(650);
                if(version!=monitorVersion || screen.HasExited || IsIconic(host))return;
                ReadLevels();
            }
        }
        // Keep a single pending delta. A burst of clicks must never leave a
        // queue of old volume commands running after the user stops clicking.
        async Task AdjustVolume(string command){
            if(command=="mute"){volumeSteps=0;toggleMute=!toggleMute;}
            else{
                toggleMute=false;
                volumeSteps=SidebarPosition.Clamp(volumeSteps+(command=="louder"?1:-1),-20,20);
            }
            if(volumeBusy)return;
            volumeBusy=true;
            try{
                while((toggleMute || volumeSteps!=0) && !screen.HasExited){
                    await Task.Delay(65);
                    await queue.WaitAsync();
                    try{
                        if(!toggleMute && volumeSteps==0)break;
                        int delta=volumeSteps;
                        string action=toggleMute?"mute":"volume";
                        volumeSteps=0;toggleMute=false;
                        var actual=await Task.Run(()=>Engine.AdjustLevels(item,screen,primary,action,delta));
                        DisplayLevels(actual);
                    }finally{queue.Release();}
                }
                WatchSliders(++monitorVersion);
            }finally{volumeBusy=false;volumeSteps=0;toggleMute=false;}
        }
        async void Invoke(string command){
            try{
                if(command=="clone"){
                    if(!item.CanClone || !Engine.OwnScreen(item,screen,false))return;
                    // Each click queues one independent operation. The engine
                    // allocates the number under the cross-process install lock.
                    Process.Start(new ProcessStartInfo(Desktop.Exe,"--clone "+item.Key){UseShellExecute=false}).Dispose();
                    return;
                }
                if(command=="hide" || command=="expand"){
                    collapsed=command=="hide";
                    if(collapsed)File.WriteAllText(preference,"");else File.Delete(preference);
                    Follow();return;
                }
                if(command=="louder" || command=="quieter" || command=="mute"){
                    await AdjustVolume(command);return;
                }
                await queue.WaitAsync();
                try{
                    if(command=="brighter" || command=="dimmer"){
                        var result=await Task.Run(()=>Engine.AdjustLevels(item,screen,primary,command,0));
                        DisplayLevels(result);
                        WatchSliders(++monitorVersion);
                    }else await Task.Run(()=>Engine.Control(item,screen,primary,command));
                }
                finally{queue.Release();}
            }catch(Exception e){
                Engine.Log("窗口操作 "+command+" "+e.Message);
                if(!screen.HasExited)MessageBox.Show(Engine.UserMessage(e),"Andows");
            }
        }
        void Place(Window w,int x,int y,int width,int height){
            w.Width=Math.Max(1,width)/scale;w.Height=Math.Max(1,height)/scale;
            w.Left=x/scale;w.Top=y/scale;
            if(!w.IsVisible)w.Show();
        }
        void Follow(){
            if(screen.HasExited){
                CancelDrag();
                if(sizeHook!=IntPtr.Zero)UnhookWinEvent(sizeHook);
                timer.Stop();Application.Current.Shutdown();return;
            }
            if(IsIconic(host)||!IsWindowVisible(host)){
                CancelDrag();
                bar.Hide();tools.Hide();shade.Hide();tab.Hide();return;
            }
            Rect r;
            if(DwmGetWindowAttribute(host,9,out r,16)!=0 && !GetWindowRect(host,out r))return;
            var monitor=new Monitor{Size=Marshal.SizeOf(typeof(Monitor))};
            if(!GetMonitorInfo(MonitorFromWindow(host,2),ref monitor))return;
            int gap=(int)(6*scale),side=(int)(47*scale),height=native?0:(int)(40*scale);
            bool zoom=IsZoomed(host);
            var bounds=monitor.Work;
            shape.Update(zoom,r.Left,r.Top,r.Right,r.Bottom,scale);
            if(primary && item.Target==Guest.Core && Rotated(monitor.Work,side+gap,height))return;
            Rect client,point=new Rect();
            if(!GetClientRect(host,out client) || !ClientToScreen(host,ref point))return;
            int bottom=Math.Min(r.Bottom,bounds.Bottom-height);
            if(brightness==100)shade.Hide();
            else{
                shade.Opacity=1-brightness/100.0;
                Place(shade,point.Left,point.Top,client.Right,Math.Min(client.Bottom,bottom-point.Top));
            }
            if(!native)Place(bar,r.Left,bottom,r.Right-r.Left,height);
            int right=Math.Min(bounds.Right,r.Right);
            left=Math.Max(bounds.Left,r.Left)+(collapsed?0:gap);
            top=Math.Max(bounds.Top,point.Top)+gap;
            panelWidth=collapsed?(int)(19*scale):side;
            panelHeight=Math.Min((int)((collapsed?48:buttons.ContainsKey("clone")?385:350)*scale),Math.Max(1,bottom-top-gap));
            travelX=Math.Max(0,right-left-panelWidth-(collapsed?0:gap));
            travelY=Math.Max(0,bottom-top-gap-panelHeight);
            if(dragging){
                if(Mouse.LeftButton==MouseButtonState.Pressed){MoveSidebar(false);return;}
                MoveSidebar(true);CancelDrag();
            }
            var pos=zoom?zoomPosition:normalPosition;
            int x=left+(int)Math.Round(travelX*pos.X);
            int y=top+(int)Math.Round(travelY*pos.Y);
            if(collapsed)x=right-panelWidth;
            else if(!zoom && pos.Docked){
                if(pos.X==1 && r.Right+gap+side<=bounds.Right)x=r.Right+gap;
                if(pos.X==0 && r.Left-gap-side>=bounds.Left)x=r.Left-gap-side;
            }
            var hidden=collapsed?tools:tab;
            if(hidden.IsVisible)hidden.Hide();
            Place(collapsed?tab:tools,x,y,panelWidth,panelHeight);
        }
    }
}
