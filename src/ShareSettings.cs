using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Andows {
    internal partial class App {
        static void BindSharing(Window settings){
            var path=(TextBlock)settings.FindName("SharePath");
            var state=(TextBlock)settings.FindName("ShareState");
            var guest=(TextBlock)settings.FindName("GuestPath");
            var select=(Button)settings.FindName("BrowseShare");
            var open=(Button)settings.FindName("OpenShare");
            var sync=(Button)settings.FindName("SyncShare");
            var disable=(Button)settings.FindName("DisableShare");
            string root=Engine.SharedFolder;
            Action update=delegate{
                bool enabled=root!="";
                path.Text=enabled?root:"选择要与安卓共享的电脑文件夹";
                path.ToolTip=enabled?root:null;
                state.Text=Engine.ShareStatus(root);
                guest.Text=enabled?"安卓端    内部存储 / "+Engine.AndroidShare(root).Substring("/sdcard/".Length).Replace("/"," / "):"安卓端    尚未连接";
                guest.ToolTip=enabled?Engine.AndroidShare(root):null;
                select.Content=enabled?"更改":"选择";
                open.IsEnabled=sync.IsEnabled=disable.IsEnabled=enabled;
                sync.Content=Engine.Running?"立即同步":"启动并同步";
            };
            var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
            timer.Tick+=delegate{update();};
            settings.Loaded+=delegate{timer.Start();};
            settings.Closed+=delegate{timer.Stop();};
            open.Click+=delegate{
                if(!Directory.Exists(root)){MessageBox.Show(settings,"目录不存在或暂时不可用，请重新选择。","共享目录");return;}
                Process.Start("explorer.exe","\""+root+"\"");
            };
            sync.Click+=delegate{
                if(!Engine.Running){settings.Close();Start("warm");return;}
                state.Text="正在同步…";
                Engine.RequestShare();
            };
            disable.Click+=delegate{
                Engine.SelectShare("");
                root="";
                update();
            };
            select.Click+=delegate{
                try{
                    dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                    dynamic choice=shell.BrowseForFolder(new WindowInteropHelper(settings).Handle.ToInt32(),"选择与安卓应用共享的文件夹",0x51,0);
                    if(choice==null)return;
                    string folder=Engine.ValidateShare((string)choice.Self.Path);
                    if(String.Equals(folder,root,StringComparison.OrdinalIgnoreCase))return;
                    var answer=MessageBox.Show(settings,"将此目录和子目录中的文件与安卓双向同步？\n\n"+folder+
                        "\n\n有存储权限的安卓应用可能读取或修改这些文件。请选择专用目录，避免包含隐私资料。切换目录会保留原有文件。",
                        "更改共享目录",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No);
                    if(answer!=MessageBoxResult.Yes)return;
                    Engine.SelectShare(folder);
                    root=folder;
                    update();
                }catch(Exception ex){
                    Engine.Log("共享设置 "+ex.Message);
                    MessageBox.Show(settings,ex is IOException?ex.Message:"无法使用所选文件夹，请检查访问权限。","共享目录");
                }
            };
            update();
        }
    }
}
