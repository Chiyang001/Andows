using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Andows {
    internal partial class App {
        static void OnSwitch(CheckBox toggle,RoutedEventHandler changed){
            toggle.Checked+=changed;
            toggle.Unchecked+=changed;
        }
        static void BindDeviceSettings(Window w){
            var device=(StackPanel)w.FindName("DevicePage");
            var software=(StackPanel)w.FindName("SoftwarePage");
            var pages=(ScrollViewer)w.FindName("Pages");
            var notice=(TextBlock)w.FindName("ChangeHint");
            string deviceHint=Engine.CoreEdition?"性能、显示和 Root 更改将在下次启动安卓环境时生效。":"安装时自动匹配安卓系统与处理器架构。";
            Action<bool> page=first=>{
                device.Visibility=first?Visibility.Visible:Visibility.Collapsed;
                software.Visibility=first?Visibility.Collapsed:Visibility.Visible;
                notice.Text=first?deviceHint:"设置自动保存，右键托盘图标可以退出 Andows。";
                pages.ScrollToTop();
            };
            ((RadioButton)w.FindName("DeviceTab")).Checked+=delegate{page(true);};
            ((RadioButton)w.FindName("SoftwareTab")).Checked+=delegate{page(false);};
            ((Button)w.FindName("Done")).Click+=delegate{w.Close();};
            page(true);
            ((TextBlock)w.FindName("DeviceTitle")).Text=Engine.CoreEdition?"Android 15":Engine.Android;
            ((TextBlock)w.FindName("DeviceState")).Text=Engine.Running?"正在运行 · 关闭窗口后保持在线":"已关闭 · 打开应用时自动启动";
            var snap=(CheckBox)w.FindName("AutoSnap");
            snap.IsChecked=Engine.AutoSnap;
            var shortcuts=(CheckBox)w.FindName("AutoShortcuts");
            shortcuts.IsChecked=Engine.AutoShortcuts;
            OnSwitch(shortcuts,delegate{
                if(shortcuts.IsChecked==Engine.AutoShortcuts)return;
                try{Engine.AutoShortcuts=shortcuts.IsChecked==true;}
                catch(Exception e){shortcuts.IsChecked=Engine.AutoShortcuts;Error(e);}
            });
            var hotkey=(CheckBox)w.FindName("BossKey");
            var keyHint=(TextBlock)w.FindName("BossKeyHint");
            string normalHint=keyHint.Text;
            Action refreshKey=delegate{
                if(bossKey!=null)bossKey.Refresh();
                keyHint.Text=Engine.BossKeyEnabled && !BossKey.Active?
                    "快捷键已被占用，请释放后重试，或使用托盘菜单。":normalHint;
            };
            hotkey.IsChecked=Engine.BossKeyEnabled;
            refreshKey();
            OnSwitch(hotkey,delegate{
                if(hotkey.IsChecked==Engine.BossKeyEnabled)return;
                try{Engine.BossKeyEnabled=hotkey.IsChecked==true;refreshKey();}
                catch(Exception e){hotkey.IsChecked=Engine.BossKeyEnabled;Error(e);}
            });
            var remember=(CheckBox)w.FindName("RememberSize");
            remember.IsChecked=Engine.RememberSize;
            OnSwitch(remember,delegate{
                if(remember.IsChecked==Engine.RememberSize)return;
                try{Engine.RememberSize=remember.IsChecked==true;}
                catch(Exception e){remember.IsChecked=Engine.RememberSize;Error(e);}
            });
            OnSwitch(snap,delegate{
                if(snap.IsChecked==Engine.AutoSnap)return;
                try{Engine.AutoSnap=snap.IsChecked==true;}
                catch(Exception e){snap.IsChecked=Engine.AutoSnap;Error(e);}
            });
            if(!Engine.CoreEdition){
                ((Border)w.FindName("PerformanceCard")).Visibility=Visibility.Collapsed;
                ((Border)w.FindName("DeveloperCard")).Visibility=Visibility.Collapsed;
                return;
            }
            var cpu=(ComboBox)w.FindName("Cpu");
            var ram=(ComboBox)w.FindName("Memory");
            var fps=(ComboBox)w.FindName("FrameRate");
            var res=(ComboBox)w.FindName("Resolution");
            var density=(ComboBox)w.FindName("Density");
            var vsync=(CheckBox)w.FindName("Vsync");
            var root=(CheckBox)w.FindName("RootAccess");
            var adb=(CheckBox)w.FindName("AdbDebug");
            var adbHint=(TextBlock)w.FindName("AdbDebugHint");
            var rootHint=(TextBlock)w.FindName("RootAccessHint");
            root.IsChecked=Engine.RootEnabled;
            Action refreshRoot=delegate{
                rootHint.Text=Engine.RootEnabled?"启动后在安卓桌面打开 KernelSU，仅向信任的应用授权。":
                    "开启后可在安卓桌面的 KernelSU 中逐个管理授权。";
            };
            refreshRoot();
            adb.IsChecked=Engine.AdbEnabled;
            Action refreshAdb=delegate{
                var address=Engine.LocalEndpoint;
                adbHint.Text=!Engine.AdbEnabled?"连接本机调试工具，关闭后仍保留内部投屏连接。":
                    address==null?"设备启动后，可在本机使用 adb devices 查看。":"本机调试地址   "+address;
            };
            refreshAdb();
            cpu.ItemsSource=Enumerable.Range(2,DeviceOptions.CpuLimit-1).Select(x=>x+" 核").ToArray();
            ram.ItemsSource=Enumerable.Range(2,Engine.MemoryLimit-1).Select(x=>x+" GB").ToArray();
            fps.ItemsSource=DeviceOptions.Rates.Select(x=>x+" FPS").ToArray();
            res.ItemsSource=DeviceOptions.Widths.Select(x=>x+" × "+x*9/16).ToArray();
            density.ItemsSource=DeviceOptions.Densities.Select(x=>x+" DPI").ToArray();
            bool filling=false;
            Action<DeviceOptions> fill=o=>{
                filling=true;
                cpu.SelectedIndex=o.Cpu-2;ram.SelectedIndex=o.Memory-2;
                res.SelectedIndex=Array.IndexOf(DeviceOptions.Widths,o.Width);
                fps.SelectedIndex=Array.IndexOf(DeviceOptions.Rates,o.Fps);
                density.SelectedIndex=Array.IndexOf(DeviceOptions.Densities,o.Dpi);
                vsync.IsChecked=o.Vsync;
                filling=false;
            };
            fill(DeviceOptions.Load());
            Action save=delegate{
                if(filling)return;
                try{
                    int width=DeviceOptions.Widths[res.SelectedIndex];
                    new DeviceOptions{
                        Cpu=cpu.SelectedIndex+2,Memory=ram.SelectedIndex+2,Width=width,Height=width*9/16,
                        Dpi=DeviceOptions.Densities[density.SelectedIndex],Fps=DeviceOptions.Rates[fps.SelectedIndex],
                        Vsync=vsync.IsChecked==true
                    }.Save();
                    notice.Text="已保存，下一次启动 Android 15 时生效。";
                }catch(Exception e){fill(DeviceOptions.Load());Error(e);}
            };
            foreach(var choice in new[]{cpu,ram,res,density,fps})choice.SelectionChanged+=delegate{save();};
            OnSwitch(vsync,delegate{save();});
            ((Button)w.FindName("ResetDevice")).Click+=delegate{fill(DeviceOptions.Defaults());save();};
            OnSwitch(root,delegate{
                if(root.IsChecked==Engine.RootEnabled)return;
                try{
                    Engine.SetRoot(root.IsChecked==true);
                    refreshRoot();
                    notice.Text=Engine.DeviceOnline?"请先保存工作，关闭安卓窗口，点击「关闭环境」后重新启动。":
                        "已保存，下一次启动 Android 15 时生效。";
                }catch(Exception e){root.IsChecked=Engine.RootEnabled;Error(e);}
            });
            OnSwitch(adb,async delegate{
                bool enable=adb.IsChecked==true;
                if(enable==Engine.AdbEnabled || !adb.IsEnabled)return;
                adb.IsEnabled=false;
                adbHint.Text="正在更新本机调试连接…";
                try{await Task.Run(()=>Engine.SetAdb(enable));}
                catch(Exception e){if(w.IsVisible)Error(e);else Engine.Log("ADB 开关 "+e.Message);}
                finally{
                    adb.IsChecked=Engine.AdbEnabled;
                    adb.IsEnabled=true;
                    refreshAdb();
                }
            });
        }
    }
}
