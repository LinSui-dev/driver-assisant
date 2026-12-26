using Xunit;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.IO;
namespace DriverAssistant.Tests;
public class WindowTests{
 [Fact] public void Layout(){
    Exception? error=null;
    var thread=new Thread(()=>{
        try{
            var w=new MainWindow();
            var area=(FrameworkElement)w.Content;
            var table=(DataGrid)w.FindName("Table");
            var devices=new List<Device>{
                new("test","Intel 网络控制器","Net",[],"Intel","24.90.0.3","oem21.inf",0),
                new("2","未知设备","未知",[],"","","",28),
                new("3","显卡","Display",[],"","","",0){Selected=true},
                new("4","声卡","Media",[],"","","",0)};
            typeof(MainWindow).GetField("rows",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.SetValue(w,devices);
            var search=(TextBox)w.FindName("Search");
            var all=(Button)w.FindName("SelectAllButton");
            var clear=(Button)w.FindName("ClearButton");
            search.Text="设备";
            all.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(new[]{false,true,true,false},devices.Select(d=>d.Selected));
            Assert.False(all.IsEnabled);
            clear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.All(devices,d=>Assert.False(d.Selected));
            search.Clear();
            all.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.All(devices,d=>Assert.True(d.Selected));
            clear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            table.ItemsSource=devices.Take(2);
            ((TextBlock)w.FindName("Summary")).Text="在场设备  2      缺少驱动  1      已禁用  0      需关注  1";
            ((TextBlock)w.FindName("Notice")).Text="检测完成。悬停查看硬件 ID，未勾选的设备将跳过。";
            area.Measure(new Size(1100,670));
            area.Arrange(new Rect(0,0,1100,670));
            area.UpdateLayout();
            Assert.True(table.ActualHeight>300);
            if(Environment.GetEnvironmentVariable("DA_RENDER") is string path){
                var bmp=new RenderTargetBitmap(1100,670,96,96,PixelFormats.Pbgra32);
                bmp.Render(area);
                var png=new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(bmp));
                using var output=File.Create(path);
                png.Save(output);
            }
            typeof(MainWindow).GetMethod("Quit",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(w,null);
        }catch(Exception ex){error=ex;}
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    Assert.True(thread.Join(15000));
    Assert.Null(error);
 }
}
