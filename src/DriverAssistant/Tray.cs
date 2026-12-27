using Microsoft.Win32;
using Forms=System.Windows.Forms;
using System.Windows.Controls;
namespace DriverAssistant;

public record Preferences(bool Resident=true,bool Startup=false);
public partial class MainWindow
{
    const string Key=@"Software\DriverAssistant";
    const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ProductName="DriverAssistant";
    static string StartupCommand=>"\""+Environment.ProcessPath+"\" --tray";
    static Preferences ReadSettings(){
        using var user=Registry.CurrentUser.OpenSubKey(Key);
        using var run=Registry.CurrentUser.OpenSubKey(RunKey);
        return new(user?.GetValue("Resident") is not 0,
            string.Equals(run?.GetValue(ProductName) as string,StartupCommand,StringComparison.OrdinalIgnoreCase));
    }
    Preferences settings=ReadSettings();
    Forms.NotifyIcon? tray;
    bool quitting;
    void ConfigureTray(){
        tray=new Forms.NotifyIcon{Text="驱动助手",Icon=System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!)??System.Drawing.SystemIcons.Application};
        tray.ContextMenuStrip=new Forms.ContextMenuStrip();
        tray.ContextMenuStrip.Items.Add("打开驱动助手",null,(_,_)=>Dispatcher.Invoke(BringBack));
        tray.ContextMenuStrip.Items.Add("完全退出",null,(_,_)=>Dispatcher.Invoke(Quit));
        tray.DoubleClick+=(_,_)=>Dispatcher.Invoke(BringBack);
        tray.Visible=settings.Resident;
        Closing+=(_,e)=>{
            if(quitting)return;
            if(!PanelRoot.IsEnabled && !settings.Resident){
                e.Cancel=true;
                MessageBox.Show(this,"请等待当前操作结束。");
                return;
            }
            if(settings.Resident){e.Cancel=true;Hide();}
        };
        Closed+=(_,_)=>{
            StopLookup();
            tray.Visible=false;
            tray.ContextMenuStrip.Dispose();
            tray.Icon?.Dispose();
            tray.Dispose();
        };
    }
    void BringBack(){
        Show();
        WindowState=WindowState.Normal;
        Activate();
    }
    void Quit(){
        if(!PanelRoot.IsEnabled){MessageBox.Show("操作进行中，结束后可完全退出。");return;}
        quitting=true;
        Close();
    }
    void SettingsClick(object s,RoutedEventArgs e){
        var panel=new StackPanel{Margin=new Thickness(24)};
        var dialog=new Window{Title="驱动助手 · 设置",Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            ResizeMode=ResizeMode.NoResize,SizeToContent=SizeToContent.WidthAndHeight,Content=panel,FontFamily=FontFamily,FontSize=14};
        var stay=new CheckBox{Content="关闭主窗口后驻留系统托盘",IsChecked=settings.Resident};
        var boot=new CheckBox{Content="登录 Windows 后自动启动",IsChecked=settings.Startup,Margin=new Thickness(0,16,0,20)};
        var save=new Button{Content="保存设置",IsDefault=true,Padding=new Thickness(16,8,16,8)};
        var exit=new Button{Content="完全退出",Padding=new Thickness(16,8,16,8)};
        panel.Children.Add(new TextBlock{Text="启动与关闭",FontSize=21,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,20)});
        panel.Children.Add(stay);panel.Children.Add(boot);
        var language=new CheckBox{Content="使用英文设备类别",IsChecked=english,Margin=new Thickness(0,0,0,16)};
        panel.Children.Add(language);
        panel.Children.Add(new TextBlock{Text="后台不会自动安装驱动。移动便携程序后请重新设置自启。",FontSize=12,Margin=new Thickness(0,0,0,22)});
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        actions.Children.Add(exit);actions.Children.Add(save);panel.Children.Add(actions);
        exit.Click+=(_,_)=>{dialog.Close();Quit();};
        save.Click+=(_,_)=>{
            try{
                var next=new Preferences(stay.IsChecked==true,boot.IsChecked==true);
                if(next.Startup!=settings.Startup){
                    using var run=Registry.CurrentUser.CreateSubKey(RunKey);
                    if(next.Startup)run.SetValue(ProductName,StartupCommand);
                    else if(run.GetValue(ProductName) as string==StartupCommand)run.DeleteValue(ProductName,false);
                }
                using var user=Registry.CurrentUser.CreateSubKey(Key);
                user.SetValue("Resident",next.Resident?1:0);
                settings=ReadSettings();
                SetLanguage(language.IsChecked==true);
                tray!.Visible=settings.Resident;
                dialog.Close();
            }catch(Exception ex){MessageBox.Show(dialog,ex.Message);}
        };
        dialog.ShowDialog();
    }
}
