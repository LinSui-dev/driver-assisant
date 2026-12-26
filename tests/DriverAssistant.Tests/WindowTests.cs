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
            var all=(CheckBox)table.Columns[0].Header;
            search.Text="设备";
            all.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            Assert.Equal(new[]{false,true,true,false},devices.Select(d=>d.Selected));
            Assert.True(all.IsChecked);
            search.Clear();
            Assert.Null(all.IsChecked);
            all.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            Assert.All(devices,d=>Assert.True(d.Selected));
            all.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            Assert.All(devices,d=>Assert.False(d.Selected));
            for(int i=0;i<8;i++)devices.Add(new("cpu"+i,"Intel Core i5-1135G7 @ 2.40GHz","Processor",[],"Microsoft","10.0.26100.3575","cpu.inf",0));
            search.Text="CPU";
            Assert.Empty(table.Items.Cast<ViewRow>());
            var range=(ComboBox)w.FindName("DeviceRange");
            range.SelectedIndex=1;
            Assert.Single(table.Items.Cast<ViewRow>());
            Assert.Equal(8,((ViewRow)table.Items[0]).Members.Length);
            all.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            devices[0].Selected=true;
            search.Clear();
            range.SelectedIndex=0;
            Assert.True(devices[0].Selected);
            Assert.DoesNotContain(devices.Skip(4),d=>d.Selected);
            Assert.Contains("8",((TextBlock)w.FindName("Notice")).Text);
            search.Text="显卡";
            Assert.Contains("隐藏 1",((TextBlock)w.FindName("Foot")).Text);
            search.Clear();
            ((TextBlock)w.FindName("Notice")).Text="扫描完成。双击设备查看详情。";
            foreach(var size in new[]{new Size(900,490),new Size(768,410),new Size(1280,640)}){
                area.Measure(size);
                area.Arrange(new Rect(size));
                area.UpdateLayout();
                Assert.True(table.ActualHeight>=130);
                Assert.True(((Button)w.FindName("Install")).ActualWidth>80);
            }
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
            Assert.IsType<ScrollViewer>(search.Template.FindName("PART_ContentHost",search));
            var scope=(ComboBox)w.FindName("Scope");
            Assert.Equal(9,scope.Items.Count);
            Assert.NotNull(scope.Template.FindName("PART_Popup",scope));
            var menu=((Button)w.FindName("MoreActions")).ContextMenu!;
            Assert.Equal(7,menu.Items.Count);
            menu.Measure(new Size(400,500));
            menu.Arrange(new Rect(menu.DesiredSize));
            Assert.Equal(34,((MenuItem)menu.Items[0]).ActualHeight);
            var catalog=new CatalogWindow();
            var content=(FrameworkElement)catalog.Content;
            var empty=(StackPanel)catalog.FindName("EmptyState");
            var list=(ListBox)catalog.FindName("Results");
            ((TextBlock)catalog.FindName("Info")).Text="已选 3 个实例（含隐藏项），可查 3 组型号。搜索只向微软提交硬件型号 ID，不提交序列号。每组最多列出 3 个候选，限目录首屏。候选仅供下载，版本更高不代表适合替换。";
            void Render(string state,int width,int height){
                content.Measure(new Size(width,height));
                content.Arrange(new Rect(0,0,width,height));
                content.UpdateLayout();
                Assert.Equal(36,((Button)catalog.FindName("SavePackage")).ActualHeight);
                Assert.True(list.ActualHeight>50);
                if(Environment.GetEnvironmentVariable("DA_RENDER") is not string file)return;
                var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
                bitmap.Render(content);
                var encoder=new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var stream=File.Create(Path.Combine(Path.GetDirectoryName(file)!,state+".png"));
                encoder.Save(stream);
            }
            Render("catalog-small",520,300);
            Assert.Equal(Visibility.Collapsed,((Border)catalog.FindName("SearchIcon")).Visibility);
            Render("catalog-empty",860,530);
            Assert.True(empty.ActualWidth>100);
            empty.Visibility=Visibility.Collapsed;
            for(int i=0;i<12;i++)
                list.Items.Add(new ListBoxItem{Content=new {
                    Heading="无线网络适配器  ·  供核对",Message="示例设备 "+i+"  ·  演示数据\nPCI\\VEN_8086&DEV_1234",
                    Version="23.100.100.1234",Date="2025/10/12",Size="14 MB",Source="微软目录"}});
            list.SelectedIndex=0;
            ((Button)catalog.FindName("SavePackage")).IsEnabled=true;
            ((Button)catalog.FindName("DetailsButton")).IsEnabled=true;
            Render("catalog-narrow",520,410);
            static IEnumerable<Grid> Grids(DependencyObject root){
                for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                    var child=VisualTreeHelper.GetChild(root,i);
                    if(child is Grid grid && grid.ColumnDefinitions.Count==5)yield return grid;
                    foreach(var nested in Grids(child))yield return nested;
                }
            }
            var columns=Grids(content).ToArray();
            Assert.True(columns.Length>=2);
            Assert.All(columns,g=>Assert.True(g.ColumnDefinitions[0].ActualWidth>=g.ActualWidth/3));
            Render("catalog-results",860,530);
            Assert.NotNull(list.ItemContainerGenerator.ContainerFromIndex(0));
            catalog.Close();

            typeof(MainWindow).GetMethod("Quit",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(w,null);
        }catch(Exception ex){error=ex;}
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    Assert.True(thread.Join(15000));
    Assert.Null(error);
 }
}
