using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

class UiSmoke {
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic;
    static Type app;
    static object Call(string method){
        return app.GetMethod(method,Flags).Invoke(null,null);
    }
    static void Require(bool ok,string msg){if(!ok)throw new Exception(msg);}
    static void Render(Window w,string name){
        w.UpdateLayout();
        w.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
        var grid=(Grid)w.Content;
        Require(grid.Clip is RectangleGeometry && ((RectangleGeometry)grid.Clip).RadiusX>=10,"Rounded window "+name);
        var img=new RenderTargetBitmap((int)Math.Ceiling(grid.ActualWidth*1.5),(int)Math.Ceiling(grid.ActualHeight*1.5),144,144,PixelFormats.Pbgra32);
        img.Render(grid);
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(img));
        using(var s=File.Create(".cache/"+name+".png"))png.Save(s);
        Console.WriteLine(name+" "+grid.ActualWidth+" x "+grid.ActualHeight);
    }
    static void Show(Window w){
        w.ShowInTaskbar=false; w.ShowActivated=false;
        w.WindowStartupLocation=WindowStartupLocation.Manual;w.Left=-9000;w.Top=-9000;
        w.Show();
    }
    [STAThread] static int Main(string[] args){
        try {
            var assembly=Assembly.LoadFile(Path.GetFullPath(args[0]));
            app=assembly.GetType("Andows.App");
            var application=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var image=app.GetMethod("ImageFile",Flags).Invoke(null,new object[]{assembly.GetManifestResourceStream("Andows.ico")});
            app.GetField("logo",Flags).SetValue(null,image);
            Call("Home");
            var w=(Window)app.GetField("window",Flags).GetValue(null);
            Show(w);
            var desktop=(Button)w.FindName("AndroidDesktop");
            Require((string)desktop.Content=="启动 Android 桌面" && desktop.ContextMenu==null && w.FindName("Play")==null,"Desktop shortcut");
            Render(w,"home");
            bool opened=false;
            w.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate{
                Require(w.OwnedWindows.Count==1,"About window");
                var about=w.OwnedWindows[0];
                ((Grid)about.Content).BeginAnimation(UIElement.OpacityProperty,null);
                Render(about,"about");
                Require(((TextBlock)about.FindName("Version")).Text.EndsWith(assembly.GetName().Version.ToString(3)),"Version");
                Require((string)((Button)about.FindName("Bilibili")).ToolTip=="https://space.bilibili.com/404891612","Bilibili");
                Require((string)((Button)about.FindName("GitHub")).ToolTip=="https://github.com/Chiyang001?tab=repositories","GitHub");
                opened=true;
                ((Button)about.FindName("Close")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }));
            ((Button)w.FindName("About")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(opened && w.OwnedWindows.Count==0,"About navigation");
            bool configured=false;
            w.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate{
                Require(w.OwnedWindows.Count==1,"Settings window");
                var settings=w.OwnedWindows[0];
                var toggle=(CheckBox)settings.FindName("AutoStart");
                Require(settings.FindName("Compatibility")==null,"Obsolete rendering toggle");
                Require(settings.FindName("OpenStore") is Button && settings.FindName("RefreshStore") is Button,"Store actions");
                Require(toggle!=null && toggle.IsChecked==(bool)assembly.GetType("Andows.Desktop").GetProperty("AutoStart").GetValue(null,null),"Auto-start setting");
                Require(!String.IsNullOrWhiteSpace(((TextBlock)settings.FindName("SharePath")).Text),"Shared folder path");
                Require(((TextBlock)settings.FindName("GuestPath")).Text.Contains("安卓端"),"Android folder path");
                foreach(var action in new[]{"BrowseShare","OpenShare","SyncShare","DisableShare","Diagnose","Logs"})
                    Require(settings.FindName(action) is Button,action);
                Render(settings,"settings");
                var devices=(RadioButton)settings.FindName("DeviceTab");
                var software=(RadioButton)settings.FindName("SoftwareTab");
                Require(devices.IsChecked==true && ((StackPanel)settings.FindName("DevicePage")).IsVisible,"Device settings first");
                if((bool)assembly.GetType("Andows.Engine").GetField("CoreEdition",Flags).GetValue(null)){
                    foreach(string id in new[]{"Cpu","Memory","FrameRate","Resolution","Density"}){
                        var c=(ComboBox)settings.FindName(id);
                        Require(c.IsVisible && c.SelectedIndex>=0,"Selected "+id);
                        c.IsDropDownOpen=true; settings.UpdateLayout(); c.IsDropDownOpen=false;
                    }
                    foreach(var id in new[]{"RootAccess","AdbDebug","Vsync"})
                        Require(((CheckBox)settings.FindName(id)).IsVisible,"Switch "+id);
                }
                software.IsChecked=true;
                Render(settings,"software");
                Require(!devices.IsChecked.Value && toggle.IsVisible && ((CheckBox)settings.FindName("AutoSnap")).IsVisible,"Software tab");
                Require(((CheckBox)settings.FindName("BossKey")).IsVisible,"Boss key switch");
                var shortcuts=(CheckBox)settings.FindName("AutoShortcuts");
                Require(shortcuts.IsVisible && shortcuts.IsChecked==(bool)assembly.GetType("Andows.Engine").GetProperty("AutoShortcuts",Flags).GetValue(null,null),"Automatic shortcuts setting");
                devices.IsChecked=true;
                configured=true;
                ((Button)settings.FindName("Close")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }));
            ((Button)w.FindName("More")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(configured && w.OwnedWindows.Count==0,"Settings navigation");
            var progress=(Window)app.GetMethod("ReadWindow",Flags).Invoke(null,new object[]{"Progress.xaml",44d});
            ((Image)progress.FindName("Brand")).Source=(ImageSource)image;
            ((TextBlock)progress.FindName("Progress")).Text="正在启动安卓系统 · 12 秒";
            Show(progress);
            Render(progress,"progress");
            var transfer=app.GetMethod("ShowTransfer",Flags);
            if(transfer!=null){
                foreach(bool standalone in new[]{false,true}){
                    var target=standalone?progress:w;
                    app.GetField("window",Flags).SetValue(null,target);
                    app.GetField("standalone",Flags).SetValue(null,standalone);
                    if(standalone)((TextBlock)target.FindName("Progress")).Text="正在下载安卓系统";
                    if(!standalone){
                        w.Width=w.MinWidth;
                        app.GetMethod("SetStatus",Flags).Invoke(null,new object[]{"正在下载安卓系统"});
                    }
                    transfer.Invoke(null,new object[]{1048576000L,2031908389L,27300000d});
                    var bar=(ProgressBar)target.FindName("TransferBar");
                    Require(!bar.IsIndeterminate && bar.Value==1048576000L && bar.Maximum==2031908389L && bar.IsVisible,"Transfer progress");
                    Require(((TextBlock)target.FindName("TransferStats")).Text.Contains("MiB/s"),"Speed");
                    Render(target,standalone?"download-apk":"download-home");
                    transfer.Invoke(null,new object[]{0L,0L,0d});
                    Require(standalone?bar.IsIndeterminate:!bar.IsVisible,"Transfer reset");
                }
                app.GetField("standalone",Flags).SetValue(null,false);
                app.GetField("window",Flags).SetValue(null,w);
                w.Width=684;
            }
            progress.Close();
            // In-memory entries exercise the row template even with an empty local library.
            var library=(System.Collections.IList)app.GetField("library",Flags).GetValue(null);
            var entry=assembly.GetType("Andows.Entry");
            library.Clear();
            foreach(string id in new[]{"sample.first","sample.second","sample.third","sample.fourth","sample.fifth"}){
                var item=Activator.CreateInstance(entry,new object[]{id});
                entry.GetField("Label").SetValue(item,id=="sample.first"?"测试中文长名称在窄窗口下的截断效果和按钮位置 123456789":"窗口测试 "+(library.Count+1));
                library.Add(item);
            }
            Call("FilterApps");
            Render(w,"library");
            w.Width=w.MinWidth;w.Height=w.MinHeight;
            var search=(TextBox)w.FindName("Search");
            search.Text="not_an_app_4e0f8ce";
            Require(((TextBlock)w.FindName("Count")).Text=="0","Filter");
            Render(w,"compact");
            search.Clear();
            var items=(StackPanel)w.FindName("Items");
            if(items.Children.Count>0){
                var row=(FrameworkElement)items.Children[0];
                string first=(string)row.DataContext.GetType().GetProperty("Package").GetValue(row.DataContext,null);
                search.Text=first;
                Require(((TextBlock)w.FindName("Count")).Text!="0","Package search");
                search.Clear();
            }
            Render(w,"compactApps");
            w.Close();
            return 0;
        } catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
