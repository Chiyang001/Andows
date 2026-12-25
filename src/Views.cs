using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shell;
using System.Windows.Input;

namespace Andows {
    internal partial class App {
        static readonly List<Entry> library=new List<Entry>();

        static void InitTheme(){
            using(var s=Resource("Theme.xaml"))
                Application.Current.Resources=(ResourceDictionary)XamlReader.Load(s);
        }
        static Window ReadWindow(string file, double caption){
            Window view;
            using(var s=Resource(file))view=(Window)XamlReader.Load(s);
            view.Icon=logo;
            WindowChrome.SetWindowChrome(view,new WindowChrome {
                CaptionHeight=caption, ResizeBorderThickness=new Thickness(view.ResizeMode==ResizeMode.CanResize?6:0),
                GlassFrameThickness=new Thickness(0), CornerRadius=new CornerRadius(15), UseAeroCaptionButtons=false
            });
            view.SourceInitialized+=delegate{WindowShape.Enable(new System.Windows.Interop.WindowInteropHelper(view).Handle);};
            var surface=(Grid)view.Content;
            Action clip=delegate{
                surface.Clip=view.WindowState==WindowState.Maximized?null:
                    new RectangleGeometry(new Rect(surface.RenderSize),15,15);
            };
            surface.SizeChanged+=delegate{clip();};
            view.StateChanged+=delegate{clip();};
            var close=(Button)view.FindName("Close");
            WindowChrome.SetIsHitTestVisibleInChrome((IInputElement)view.FindName("Actions")??close,true);
            close.Click+=delegate{view.Close();};
            return view;
        }
        static void Header(){
            Find<Image>("Brand").Source=logo;
            Find<Button>("Min").Click+=delegate{SystemCommands.MinimizeWindow(window);};
            Find<Button>("Max").Click+=delegate{
                if(window.WindowState==WindowState.Maximized)SystemCommands.RestoreWindow(window);
                else SystemCommands.MaximizeWindow(window);
            };
            window.StateChanged+=delegate{
                bool max=window.WindowState==WindowState.Maximized;
                var b=Find<Button>("Max");
#if WIN7
                b.Content=max?"❐":"□";
#else
                b.Content=max?"\uE923":"\uE922";
#endif
                b.ToolTip=max?"还原":"最大化";
                System.Windows.Automation.AutomationProperties.SetName(b,b.ToolTip.ToString());
                Find<Grid>("Layout").Margin=new Thickness(max?8:0);
            };
            Find<Button>("About").Click+=delegate{CreateAbout().ShowDialog();};
            window.SizeChanged+=delegate{
                Find<TextBlock>("AboutLabel").Visibility=window.ActualWidth<565?Visibility.Collapsed:Visibility.Visible;
                Find<Viewbox>("Artwork").Width=Math.Max(166,Math.Min(window.ActualWidth*.402,265));
            };
        }
        static Window CreateAbout(){
            var about=ReadWindow("About.xaml",50);
            about.Owner=window;
            ((Image)about.FindName("AppLogo")).Source=logo;
            ((System.Windows.Shapes.Ellipse)about.FindName("Avatar")).Fill=new ImageBrush(ImageFile(Resource("Developer.png"))){Stretch=Stretch.UniformToFill};
            ((TextBlock)about.FindName("Version")).Text="版本 "+typeof(App).Assembly.GetName().Version.ToString(3);
            BindLink(about,"Bilibili","https://space.bilibili.com/404891612");
            BindLink(about,"GitHub","https://github.com/Chiyang001?tab=repositories");
            about.Loaded+=delegate{
                if(SystemParameters.ClientAreaAnimation){
                    var pane=(Grid)about.FindName("Layout");
                    pane.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.55,1,TimeSpan.FromMilliseconds(155)));
                }
            };
            return about;
        }
        static void BindLink(Window view,string id,string url){
            var button=(Button)view.FindName(id);
            button.ToolTip=url;
            button.Click+=delegate{
                try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
                catch{MessageBox.Show(view,"无法启动默认浏览器，请访问\n"+url,"Andows");}
            };
        }
        static ContextMenu Menu(Button button){
            return new ContextMenu{
                PlacementTarget=button,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,
                Style=(Style)Application.Current.FindResource("ActionMenu")
            };
        }
        static void Refresh(){
            library.Clear();
            library.AddRange(Entry.All().Where(item=>!item.FactoryEntry));
            FilterApps();
            UpdateStatus();
        }
        static void Search(){
            var search=Find<TextBox>("Search");
            search.TextChanged+=delegate{FilterApps();Find<ScrollViewer>("ListScroll").ScrollToTop();};
            Find<Button>("ClearSearch").Click+=delegate{search.Clear();search.Focus();};
            window.PreviewKeyDown+=(s,e)=>{
                if(e.Key==Key.F && Keyboard.Modifiers==ModifierKeys.Control){search.Focus();search.SelectAll();e.Handled=true;}
                if(e.Key==Key.Escape && search.IsKeyboardFocused){search.Clear();e.Handled=true;}
            };
        }
        static void FilterApps(){
            var panel=Find<StackPanel>("Items");
            var search=Find<TextBox>("Search");
            var query=search.Text.Trim();
            Find<TextBlock>("Hint").Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
            Find<Button>("ClearSearch").Visibility=search.Text.Length>0?Visibility.Visible:Visibility.Collapsed;
            panel.Children.Clear();
            int count=0;
            foreach(var item in library) {
                if(query.Length>0 && item.Label.IndexOf(query,StringComparison.CurrentCultureIgnoreCase)<0 &&
                   item.Id.IndexOf(query,StringComparison.OrdinalIgnoreCase)<0)continue;
                if(count++>0)panel.Children.Add(new Border{Height=1,Margin=new Thickness(71,1,14,1),Background=Color("#EDF2EF")});
                panel.Children.Add(AppRow(item));
            }
            Find<TextBlock>("Count").Text=count.ToString();
            Find<StackPanel>("Empty").Visibility=count==0?Visibility.Visible:Visibility.Collapsed;
            Find<TextBlock>("EmptyText").Text=query.Length>0?"没有找到匹配的应用":"安装的应用会显示在这里";
        }
        static FrameworkElement AppRow(Entry item){
            var template=(DataTemplate)window.FindResource("ApplicationRow");
            var row=(FrameworkElement)template.LoadContent();
            ImageSource icon=logo;
            if(File.Exists(item.Png))try{icon=ImageFile(File.OpenRead(item.Png));}catch(IOException){}
            catch(NotSupportedException){}
            string prefix=item.EnvironmentLabel==""?"":item.EnvironmentLabel+" · ";
            row.DataContext=new {Name=item.Label,Package=prefix+item.Id,Icon=icon};
            var options=(Button)row.FindName("Options");
            var menu=Menu(options);
            Add(menu,"创建桌面快捷方式",()=>item.Link());
            Add(menu,"固定到任务栏…",delegate{
                item.Link();
                MessageBox.Show(window,"接下来会选中“"+item.Label+"”的快捷方式。右键点击它，选择“固定到任务栏”。部分系统需要先点“显示更多选项”。\n\n也可以在应用运行时，右键点击任务栏中的应用图标进行固定。","固定到任务栏",MessageBoxButton.OK,MessageBoxImage.Information);
                Process.Start("explorer.exe","/select,\""+item.Shortcut+"\"");
            });
            if(item.Id!=Engine.Store)Add(menu,"卸载应用",delegate{
                if(MessageBox.Show(window,"卸载“"+prefix+item.Label+"”并删除它在 Andows 中的数据？","Andows",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)Start("remove",item.Key);
            });
            options.Click+=delegate{menu.IsOpen=true;};
            ((Button)row.FindName("Launch")).Click+=delegate{Start("open",item.Key);};
            ((Button)row.FindName("Run")).Click+=delegate{Start("open",item.Key);};
            return row;
        }
        static void DropFeedback(bool ready){
            Find<Border>("DropBox").BorderBrush=ready?Color("#80E8A8"):Brushes.Transparent;
            Find<TextBlock>("Headline").Text=ready?"松开以安装":"安装安卓应用";
        }
        static string DroppedFile(DragEventArgs e){
            var files=e.Data.GetData(DataFormats.FileDrop) as string[];
            return !busy && files!=null && files.Length==1 && Apk.Supported(files[0])?files[0]:null;
        }
    }
}
