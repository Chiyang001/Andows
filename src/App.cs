using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Diagnostics;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Threading.Tasks;
using System.Windows.Threading;
using Microsoft.Win32;
using System.Globalization;
using System.Threading;

[assembly: AssemblyTitle("Andows")]
[assembly: AssemblyProduct("Andows")]
[assembly: AssemblyVersion("0.2.0.0")]
[assembly: AssemblyFileVersion("0.2.0.0")]
[assembly: AssemblyInformationalVersion("0.2.0")]

namespace Andows {
    internal partial class App {
        static Window window;
        static BossKey bossKey;
        static bool busy,standalone;
        static TextBlock progress;
        static BitmapFrame logo;
        static T Find<T>(string id) where T:FrameworkElement {return (T)window.FindName(id);}
        static Stream Resource(string name){
            Stream source=Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
#if CORE
            if(name=="About.xaml")using(var reader=new StreamReader(source))
                return new MemoryStream(System.Text.Encoding.UTF8.GetBytes(reader.ReadToEnd().Replace("Android 14","Android 15")));
#endif
#if WIN7
            // Win7 has no MDL2 or Fluent icon fonts, including in the caption buttons.
            if(name.EndsWith(".xaml")){
                using(var reader=new StreamReader(source)){
                    string xaml=reader.ReadToEnd().Replace("Segoe Fluent Icons, Segoe MDL2 Assets","Segoe UI Symbol, Microsoft YaHei")
                        .Replace("Microsoft YaHei UI","Microsoft YaHei").Replace("Android 14",Engine.Android)
                        .Replace("&#xE8BB;","×").Replace("&#xE921;","−").Replace("&#xE922;","□")
                        .Replace("&#xE712;","…").Replace("&#xE713;","⚙").Replace("&#xE946;","ⓘ")
                        .Replace("&#xE711;","×").Replace("&#xE721;","⌕").Replace("&#xECA5;","▦")
                        .Replace("&#xE71B;","✓").Replace("&#xE8B7;","↔");
                    return new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xaml));
                }
            }
#endif
            return source;
        }
        static Brush Color(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
        static BitmapFrame ImageFile(Stream s) {
            using(s){var b=BitmapFrame.Create(s,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);b.Freeze();return b;}
        }
        static void Background(bool guard){
            try{
                if(guard){Engine.Guard();return;}
#if CORE
                if(!Provision.CoreReady || !Engine.HostInstalled)return;
#else
                if(!Provision.Ready){Engine.Log("静默启动跳过，尚未完成首次准备");return;}
#endif
                // Never enter the WPF message loop or download components at sign-in.
                Engine.Execute("warm","",delegate{});
                if(Entry.All().Any(x=>x.Target==Guest.Large))Engine.Execute("warm-large","",delegate{});
            }catch(Exception e){Engine.Log("后台运行失败 "+e);}
        }
        static void Error(Exception ex){
            if(ex is AggregateException)ex=((AggregateException)ex).Flatten().InnerExceptions[0];
            ex=ex.GetBaseException();Engine.Log(ex.ToString());
            if(ex is PlatformException){Diagnose(window);return;}
            string message=Engine.UserMessage(ex);
            if(ex is UnauthorizedAccessException)message="没有文件访问权限，请将安装包复制到下载文件夹后再试。";
            if(ex is System.ComponentModel.Win32Exception)message="无法启动所需的组件，请检查安装文件是否完整。";
            MessageBox.Show(message,"Andows",MessageBoxButton.OK,MessageBoxImage.Warning);
        }
        [STAThread] static void Main(string[] args){
            Thread.CurrentThread.CurrentUICulture=CultureInfo.GetCultureInfo("zh-CN");
            if((args.Length==2 || args.Length==3) && args[0]=="--setup-data"){
                Environment.ExitCode=Storage.Prepare(args[1],args.Length==3 && args[2]=="--silent");return;
            }
            if((args.Length==1 || args.Length==2) && args[0]=="--setup-environment"){
                Environment.ExitCode=Provision.Setup(args.Length==2?args[1]:Engine.Data);return;
            }
            if(args.Length==1 && Desktop.Setup(args[0]))return;
            if(args.Length==1 && args[0]=="--quit"){Tray.RequestExit();return;}
            if(args.Length==1 && (args[0]=="--startup"||args[0]=="--guard")){
                Background(args[0]=="--guard");return;
            }
            try{
                Directory.CreateDirectory(Engine.Data);
                if(args.Length==4 && args[0]=="--controls"){WindowControls.Run(args);return;}
                if(Engine.RestoreWindows() && args.Length==0 && Engine.ActivateLauncher())return;
                logo=ImageFile(Resource("Andows.ico"));
                var app=new Application();
                app.DispatcherUnhandledException+=(s,e)=>{Error(e.Exception);e.Handled=true;};
                if(args.Length==0)Home();
                else{
                    string action="apk",target=args[0];
                    if(args.Length==2 && args[0]=="--open"){action="open";target=args[1];}
                    else if(args.Length==2 && args[0]=="--clone"){action="clone";target=args[1];}
                    else if(args.Length==2 && args[0]=="--from-home"){action="from-home";target=args[1];}
                    else if(args.Length==1 && args[0]=="--prepare")action="warm";
                    else if(args.Length==1 && args[0]=="--desktop")action="desktop";
                    else if(args.Length==1 && args[0]=="--stop")action="stop";
                    else if(args.Length==1 && args[0]=="--register"){
                        Desktop.Link("Andows","",Desktop.Exe);Desktop.Associate(true);return;
                    }
                    else if(args.Length==1 && args[0]=="--restore"){Desktop.Associate(false);return;}
                    else if(args.Length==1 && args[0]=="--play")action="store64";
                    else if(args.Length==1 && args[0]=="--play32")action="store32";
                    else if(args.Length!=1 || !Apk.Supported(target))throw new Exception("请选择 APK 或 APKs 安装包。");
                    standalone=true;
                    InitTheme();
                    window=ReadWindow("Progress.xaml",44);
                    Find<Image>("Brand").Source=logo;
                    Find<Button>("Min").Click+=delegate{SystemCommands.MinimizeWindow(window);};
                    progress=Find<TextBlock>("Progress");
                    window.Loaded+=delegate{Start(action,target);};
                }
                window.Closing+=(s,e)=>{if(busy){e.Cancel=true;window.WindowState=WindowState.Minimized;}};
                using(var quit=new EventWaitHandle(false,EventResetMode.ManualReset,Engine.SessionName("CloseWindows"))){
                    var registration=ThreadPool.RegisterWaitForSingleObject(quit,(state,timeout)=>{
                        app.Dispatcher.BeginInvoke(new Action(app.Shutdown));
                    },null,Timeout.Infinite,true);
                    using(bossKey=standalone?null:new BossKey()){
                        try{app.Run(window);}finally{registration.Unregister(null);}
                    }
                }
            }catch(Exception e){Error(e);}
        }
        static void SetStatus(string s){
            if(standalone)progress.Text=s;
            else Find<TextBlock>("TransferLabel").Text=Find<TextBlock>("State").Text=s;
        }
        static void ShowTransfer(long bytes,long total,double speed){
            bool active=total>0;
            var stats=Find<TextBlock>("TransferStats");
            var bar=Find<ProgressBar>("TransferBar");
            if(standalone){
                window.Height=active?148:126;
                stats.Visibility=active?Visibility.Visible:Visibility.Collapsed;
                bar.IsIndeterminate=!active;
            }else{
                Find<Grid>("Transfer").Visibility=active?Visibility.Visible:Visibility.Collapsed;
                Find<Grid>("NormalStatus").Visibility=active?Visibility.Collapsed:Visibility.Visible;
            }
            if(!active)return;
            bar.Maximum=total;
            bar.Value=bytes;
            stats.Text=String.Format("{0:0.0}%   ·   {1:0.0} / {2:0.0} MiB",100.0*bytes/total,bytes/1048576.0,total/1048576.0);
            if(speed>0)stats.Text+=speed>=1048576?String.Format("   ·   {0:0.0} MiB/s",speed/1048576):String.Format("   ·   {0:0} KiB/s",speed/1024);
        }
        static bool checking;
        static void RefreshConnection(){
            if(checking)return;
            checking=true;
            var dispatcher=window.Dispatcher;
            Task.Run(()=>Engine.Available()).ContinueWith(task=>{
                bool ready=task.Status==TaskStatus.RanToCompletion && task.Result;
                if(task.IsFaulted)Engine.Log(task.Exception.GetBaseException().Message);
                if(dispatcher.HasShutdownStarted)return;
                dispatcher.BeginInvoke(new Action(delegate{
                    checking=false;
                    if(!busy && Engine.Running){
                        SetStatus(ready?"安卓环境已就绪":"安卓正在连接，打开应用时自动重试");
                        Find<System.Windows.Shapes.Ellipse>("Dot").Fill=Color(ready?"#14A87C":"#D49937");
                    }
                }));
            });
        }
        static void UpdateStatus(){
            if(busy)return;
            bool on=Engine.Running;
            if(on){
                if(Find<TextBlock>("State").Text!="安卓环境已就绪")SetStatus("正在检查安卓连接");
                RefreshConnection();
            }else{
                #if CORE
                SetStatus(Provision.CoreReady?"Android 15 · 打开应用时启动":"Android 15 文件不完整，请重新安装");
#else
                SetStatus(Provision.Ready?"安卓环境已关闭，打开应用时启动":Provision.Missing);
#endif
                Find<System.Windows.Shapes.Ellipse>("Dot").Fill=Color("#8D9F97");
            }
            bool associated=Desktop.IsDefault;
            Find<TextBlock>("AssocText").Text=associated?"已关联 APK / APKs":"启用双击打开";
#if WIN7
            Find<TextBlock>("AssocIcon").Text=associated?"✓":"↗";
#else
            Find<TextBlock>("AssocIcon").Text=associated?"\uE71B":"\uE8A7";
#endif
            Find<Button>("Assoc").Foreground=Color(associated?"#0E7357":"#425D55");
        }
        static async void Start(string action,string arg=""){
            if(busy)return;
            Provision.ConfirmCompatibility=()=>window.Dispatcher.Invoke(new Func<bool>(ConfirmEnvironment));
#if CORE
            Engine.ConfirmHost=()=>{
                bool consent=window.Dispatcher.Invoke(new Func<bool>(()=>MessageBox.Show(window,
                    Engine.HostPrompt,
                    "Andows 虚拟化支持",MessageBoxButton.YesNo,MessageBoxImage.Information)==MessageBoxResult.Yes));
                if(!consent)throw new OperationCanceledException();
            };
#endif
            busy=true;
            if(!standalone)Find<StackPanel>("Items").IsEnabled=Find<Button>("More").IsEnabled=Find<Button>("AndroidDesktop").IsEnabled=Find<Button>("Pick").IsEnabled=false;
            SetStatus(action.StartsWith("apk")?"正在读取安装包":"正在准备");
            Provision.Progress=(bytes,total,speed)=>window.Dispatcher.BeginInvoke(new Action(()=>ShowTransfer(bytes,total,speed)));
            Provision.ConfirmPlay=modern=>window.Dispatcher.Invoke(new Func<bool>(()=>MessageBox.Show(window,
                "将准备独立的 "+(modern?"Android 16（64 位）":"Android 11（兼容 32 位）")+" 环境，包含 Google 服务框架、Play 服务和 Play 商店。\n\n"+
#if CORE
                (Provision.PlayRuntimeReady?"":"首次还需约 435 MiB 的运行组件。\n")+
#endif
                "需从国内镜像下载约 "+(modern?"1.79":"1.31")+" GiB 系统镜像，支持多线程下载和断点续传。应用和账号数据与原环境分开保存。现在下载吗？",
                "Google Play 环境",MessageBoxButton.YesNo,MessageBoxImage.Information)==MessageBoxResult.Yes));
            try{
                await Task.Run(()=>Engine.Execute(action,arg,s=>window.Dispatcher.BeginInvoke(new Action(()=>SetStatus(s)))));
            }catch(OperationCanceledException){
            }catch(Exception ex){Error(ex);}
            finally{
                Provision.ConfirmPlay=null;
                Provision.ConfirmCompatibility=null;
#if CORE
                Engine.ConfirmHost=null;
#endif
                Provision.Progress=null;
                ShowTransfer(0,0,0);
                busy=false;
                if(standalone)window.Close();
                else{
                    Find<StackPanel>("Items").IsEnabled=Find<Button>("More").IsEnabled=Find<Button>("AndroidDesktop").IsEnabled=Find<Button>("Pick").IsEnabled=true;
                    Refresh();
                }
            }
        }
        static bool ConfirmEnvironment(){
#if ONLINE
            return MessageBox.Show("需要从国内镜像下载约 1.88 GiB 安卓组件，支持多线程下载和断点续传。请在安装盘预留至少 16 GB 空间。\n\n环境目录  "+Engine.Data+"\n\n现在开始下载吗？","Andows",MessageBoxButton.YesNo,MessageBoxImage.Information)==MessageBoxResult.Yes;
#else
            MessageBox.Show("未找到完整的安卓环境，请重新运行 Andows 离线安装包。","Andows",MessageBoxButton.OK,MessageBoxImage.Warning);
            return false;
#endif
        }
        static void Add(ContextMenu menu,string text,Action action){
            var opt=new MenuItem{Header=text,Padding=new Thickness(8,6,15,6)};
            opt.Click+=delegate{action();};menu.Items.Add(opt);
        }
        static Window CreateSettings(){
            var settings=ReadWindow("Settings.xaml",51);
            settings.Owner=window;
            settings.MaxHeight=Math.Max(360,SystemParameters.WorkArea.Height-28);
            BindDeviceSettings(settings);
            BindSharing(settings);
            var toggle=(CheckBox)settings.FindName("AutoStart");
            toggle.IsChecked=Desktop.AutoStart;
            toggle.Click+=delegate{
                try{Desktop.AutoStart=toggle.IsChecked==true;}
                catch(Exception e){
                    Engine.Log("自启动 "+e.Message);
                    toggle.IsChecked=Desktop.AutoStart;
                    MessageBox.Show(settings,"无法更改当前用户的开机启动项。","Andows");
                }
            };
            var power=(Button)settings.FindName("Power");
            ((Button)settings.FindName("OpenStore")).Click+=delegate{settings.Close();Start("store");};
            ((Button)settings.FindName("RefreshStore")).Click+=delegate{settings.Close();Start("refresh-play");};
            bool running=Engine.Running;
            power.Content=running?"关闭环境":"启动环境";
            power.Click+=delegate{settings.Close();Start(Engine.Running?"stop":"warm");};
            ((Button)settings.FindName("Diagnose")).Click+=delegate{Diagnose(settings);};
            ((Button)settings.FindName("Link")).Click+=delegate{Desktop.Link("Andows","",Desktop.Exe);settings.Close();};
            var logs=(Button)settings.FindName("Logs");
            logs.ToolTip=Engine.Data;
            logs.Click+=delegate{Process.Start("explorer.exe","\""+Engine.Data+"\"");};
            ((Button)settings.FindName("Help")).Click+=delegate{
                MessageBox.Show(settings,"双击或拖入 APK、APKs，Andows 会自动选择安卓环境。点击「启动 Android 桌面」可打开桌面。窗口下方可以返回、回到主页或查看最近任务，右侧工具栏可以收起。\n\n在设置中打开 Google Play 商店，安装后可刷新应用。不同设备的数据和账号各自独立。\n\n右键系统托盘中的 Andows 图标，选择「退出 Andows」即可关闭窗口和后台设备。\n\n请仅安装来源可信的应用。","使用说明");
            };
            return settings;
        }
        static void PickPackage(){
            var picker=new OpenFileDialog{Filter="安卓安装包 (*.apk, *.apks)|*.apk;*.apks",Title="打开 APK 或 APKs"};
            if(picker.ShowDialog(window)==true)Start("apk",picker.FileName);
        }
        static void Home(){
            InitTheme();
            window=ReadWindow("Home.xaml",61);
            Header();
            Search();
            Find<Button>("Pick").Click+=delegate{PickPackage();};
            Find<Button>("AndroidDesktop").Click+=delegate{Start("desktop");};
            Find<Button>("Assoc").Click+=delegate{
                if(Desktop.IsDefault){
                    if(MessageBox.Show("要更改 APK 和 APKs 的打开方式吗？如果 Windows 已锁定默认应用，还需要在系统中选择一次。","Andows",MessageBoxButton.YesNo)==MessageBoxResult.Yes) {
                        Desktop.Associate(false);
                        if(Desktop.AnyDefault){
                            MessageBox.Show("请在默认应用中分别搜索 .apk 和 .apks，然后选择需要的打开方式。","Andows");
#if WIN7
                            Process.Start("control.exe","/name Microsoft.DefaultPrograms");
#else
                            Process.Start("ms-settings:defaultapps");
#endif
                        }
                    }
                }else{
                    Desktop.Associate(true);
                    if(!Desktop.IsDefault)MessageBox.Show("请右键尚未关联的 APK 或 APKs，选择“打开方式”→“选择其他应用”→ Andows →“始终”。","Andows");
                }
                UpdateStatus();
            };
            Find<Button>("More").Click+=delegate{CreateSettings().ShowDialog();};
            window.DragOver+=(s,e)=>{
                bool ready=DroppedFile(e)!=null;
                DropFeedback(ready);
                e.Effects=ready?DragDropEffects.Copy:DragDropEffects.None;
                e.Handled=true;
            };
            window.DragLeave+=delegate{DropFeedback(false);};
            window.Drop+=(s,e)=>{
                DropFeedback(false);
                var path=DroppedFile(e);
                if(path!=null)Start("apk",path);
            };
            window.Activated+=delegate{if(!busy)Refresh();};
            var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(20)};
            timer.Tick+=delegate{if(window.IsActive)UpdateStatus();};timer.Start();
            Refresh();
        }
    }
}
