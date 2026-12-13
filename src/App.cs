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
[assembly: AssemblyVersion("0.1.0.0")]

namespace Andows {
    internal partial class App {
        static Window window;
        static bool busy,standalone;
        static TextBlock progress;
        static BitmapFrame logo;
        static T Find<T>(string id) where T:FrameworkElement {return (T)window.FindName(id);}
        static Stream Resource(string name){return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);}
        static Brush Color(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
        static BitmapFrame ImageFile(Stream s) {
            using(s){var b=BitmapFrame.Create(s,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);b.Freeze();return b;}
        }
        static void Background(bool guard){
            try{
                if(guard){Engine.Guard();return;}
                if(!Provision.Ready){Engine.Log("静默启动跳过，尚未完成首次准备");return;}
                // Never enter the WPF message loop or download components at sign-in.
                Engine.Execute("warm","",delegate{});
                if(Entry.All().Any(x=>x.Large))Engine.Execute("warm-large","",delegate{});
            }catch(Exception e){Engine.Log("后台运行失败 "+e);}
        }
        static void Error(Exception ex){
            ex=ex.GetBaseException();Engine.Log(ex.ToString());
            string message=ex.Message;
            if(ex is UnauthorizedAccessException)message="没有文件访问权限，请将安装包复制到下载文件夹后再试。";
            if(ex is System.ComponentModel.Win32Exception)message="无法启动所需的组件，请检查安装文件是否完整。";
            MessageBox.Show(message,"Andows",MessageBoxButton.OK,MessageBoxImage.Warning);
        }
        [STAThread] static void Main(string[] args){
            Thread.CurrentThread.CurrentUICulture=CultureInfo.GetCultureInfo("zh-CN");
            if(args.Length==1 && args[0]=="--setup-environment"){Environment.ExitCode=Provision.Setup();return;}
            if(args.Length==1 && Desktop.Setup(args[0]))return;
            if(args.Length==1 && (args[0]=="--startup"||args[0]=="--guard")){
                Background(args[0]=="--guard");return;
            }
            try{
                Directory.CreateDirectory(Engine.Data);
                logo=ImageFile(Resource("Andows.ico"));
                var app=new Application();
                app.DispatcherUnhandledException+=(s,e)=>{Error(e.Exception);e.Handled=true;};
                if(args.Length==0)Home();
                else{
                    string action="apk",target=args[0];
                    if(args.Length==2 && args[0]=="--open"){action="open";target=args[1];}
                    else if(args.Length==1 && args[0]=="--prepare")action="warm";
                    else if(args.Length==1 && args[0]=="--stop")action="stop";
                    else if(args.Length==1 && args[0]=="--register"){
                        Desktop.Link("Andows","",Desktop.Exe);Desktop.Associate(true);return;
                    }
                    else if(args.Length==1 && args[0]=="--restore"){Desktop.Associate(false);return;}
                    else if(args.Length!=1 || !target.EndsWith(".apk",StringComparison.OrdinalIgnoreCase))throw new Exception("请选择 APK 安装包。");
                    standalone=true;
                    InitTheme();
                    window=ReadWindow("Progress.xaml",44);
                    Find<Image>("Brand").Source=logo;
                    Find<Button>("Min").Click+=delegate{SystemCommands.MinimizeWindow(window);};
                    progress=Find<TextBlock>("Progress");
                    window.Loaded+=delegate{Start(action,target);};
                }
                window.Closing+=(s,e)=>{if(busy){e.Cancel=true;window.WindowState=WindowState.Minimized;}};
                app.Run(window);
            }catch(Exception e){Error(e);}
        }
        static void SetStatus(string s){
            if(standalone)progress.Text=s;
            else Find<TextBlock>("State").Text=s;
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
                SetStatus(Provision.Ready?"安卓环境已关闭，打开应用时启动":Provision.Missing);
                Find<System.Windows.Shapes.Ellipse>("Dot").Fill=Color("#8D9F97");
            }
            bool associated=Desktop.IsDefault;
            Find<TextBlock>("AssocText").Text=associated?"已关联 APK":"启用双击打开";
            Find<TextBlock>("AssocIcon").Text=associated?"\uE71B":"\uE8A7";
            Find<Button>("Assoc").Foreground=Color(associated?"#0E7357":"#425D55");
        }
        static async void Start(string action,string arg=""){
            if(busy)return;
            if(!Provision.Ready && action!="stop" && !ConfirmEnvironment()){
                if(standalone)window.Close();return;
            }
            busy=true;
            if(!standalone)Find<StackPanel>("Items").IsEnabled=Find<Button>("More").IsEnabled=Find<Button>("Pick").IsEnabled=false;
            SetStatus(action=="apk"?"正在读取 APK":"正在准备");
            try{
                await Task.Run(()=>Engine.Execute(action,arg,s=>window.Dispatcher.BeginInvoke(new Action(()=>SetStatus(s)))));
            }catch(Exception ex){Error(ex);}
            finally{
                busy=false;
                if(standalone)window.Close();
                else{
                    Find<StackPanel>("Items").IsEnabled=Find<Button>("More").IsEnabled=Find<Button>("Pick").IsEnabled=true;
                    Refresh();
                }
            }
        }
        static bool ConfirmEnvironment(){
#if ONLINE
            return MessageBox.Show("首次使用需从 GitHub 和 Google 下载约 1.89 GiB 的 Android 14 运行组件。下载中断后可续传。请在系统盘预留至少 13 GB 空间。\n\n现在开始下载吗？","Andows",MessageBoxButton.YesNo,MessageBoxImage.Information)==MessageBoxResult.Yes;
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
            bool running=Engine.Running;
            power.Content=running?"关闭环境":"启动环境";
            power.Click+=delegate{settings.Close();Start(running?"stop":"warm");};
            ((Button)settings.FindName("Link")).Click+=delegate{Desktop.Link("Andows","",Desktop.Exe);settings.Close();};
            ((Button)settings.FindName("Logs")).Click+=delegate{Process.Start("explorer.exe","\""+Engine.Data+"\"");};
            ((Button)settings.FindName("Help")).Click+=delegate{
                MessageBox.Show(settings,"双击 APK 安装并打开，之后可直接使用桌面快捷方式。鼠标右键返回。\n\n关闭应用后，安卓环境会留在后台。开启自启动后，登录 Windows 时会静默准备环境。\n\n请仅安装来源可信的应用。","使用说明");
            };
            return settings;
        }
        static void Home(){
            InitTheme();
            window=ReadWindow("Home.xaml",61);
            Header();
            Search();
            Find<Button>("Pick").Click+=delegate{
                var picker=new OpenFileDialog{Filter="安卓应用安装包 (*.apk)|*.apk",Title="打开 APK"};
                if(picker.ShowDialog(window)==true)Start("apk",picker.FileName);
            };
            Find<Button>("Assoc").Click+=delegate{
                if(Desktop.IsDefault){
                    if(MessageBox.Show("要更改 APK 的打开方式吗？如果 Windows 已锁定默认应用，还需要在系统中选择一次。","Andows",MessageBoxButton.YesNo)==MessageBoxResult.Yes) {
                        Desktop.Associate(false);
                        if(Desktop.IsDefault){
                            MessageBox.Show("请在默认应用中搜索 .apk，然后选择需要的打开方式。","Andows");
                            Process.Start("ms-settings:defaultapps");
                        }
                    }
                }else{
                    Desktop.Associate(true);
                    if(!Desktop.IsDefault)MessageBox.Show("请右键 APK，选择“打开方式”→“选择其他应用”→ Andows →“始终”。","Andows");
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
