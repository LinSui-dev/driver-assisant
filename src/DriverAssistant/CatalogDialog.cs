using System.Threading;
using System.Windows.Controls;
using System.Windows.Media;
namespace DriverAssistant;

public partial class MainWindow
{
    void OpenCatalog(object sender,RoutedEventArgs e){
        var devices=Chosen;
        if(devices.Length==0 && Table.SelectedItem is ViewRow row)devices=row.Members;
        if(devices.Length==0){Notice.Text="请勾选需要查找驱动包的设备，或点选一行。";return;}
        var groups=devices.GroupBy(d=>string.Join("|",d.Hardware),StringComparer.OrdinalIgnoreCase).ToArray();
        var supported=groups.Where(g=>DriverCatalog.Keys(g.First()).Length>0).ToList();
        if(supported.Count==0){
            MessageBox.Show(this,"所选设备没有可用于目录检索的型号 ID，或属于固件。部分处理器、虚拟设备和系统组件由 Windows 提供内置驱动。可通过“更多”手动查看支持页。","查找驱动包");
            return;
        }
        var dialog=new CatalogWindow{Owner=this,Icon=Icon,Width=Math.Min(880,ActualWidth),Height=Math.Min(580,ActualHeight)};
        dialog.Info.Text=$"已选 {devices.Length} 个实例（含隐藏项），可查 {supported.Count} 组型号。搜索只向微软提交硬件型号 ID，不提交序列号。每组最多列出 3 个候选，限目录首屏。候选仅供下载，版本更高不代表适合替换。";
        var list=dialog.Results;
        var status=dialog.Status;
        var bar=dialog.Bar;
        var search=dialog.SearchPackages;
        var details=dialog.DetailsButton;
        var save=dialog.SavePackage;
        var stop=dialog.CancelButton;
        CancellationTokenSource? operation=null;
        var catalog=new DriverCatalog();
        CatalogItem? Current()=>(list.SelectedItem as ListBoxItem)?.Tag as CatalogItem;
        void Controls(){
            search.IsEnabled=operation==null;
            stop.IsEnabled=operation!=null;
            details.IsEnabled=Current()!=null;
            save.IsEnabled=operation==null && Current()!=null;
        }
        void Add(string heading,string message,CatalogItem? item=null){
            var row=new {
                Heading=heading,Message=message,Version=item?.Version.ToString(),
                Date=item?.Updated,Size=item==null?null:SizeText(item.Bytes),
                Source=item==null?null:"微软目录"
            };
            list.Items.Add(new ListBoxItem{Content=row,Tag=item});
        }
        async Task Execute(Func<CancellationToken,Task> work){
            if(operation!=null)return;
            using var source=new CancellationTokenSource();
            operation=source;Controls();bar.Value=0;
            try{await work(source.Token);}
            catch(OperationCanceledException){status.Text=source.IsCancellationRequested?"操作已取消。":"连接超时，请稍后重试。";}
            catch(Exception ex){status.Text="操作未完成 · "+ex.Message;}
            finally{operation=null;Controls();}
        }
        dialog.Closing+=(_,_)=>operation?.Cancel();
        stop.Click+=(_,_)=>operation?.Cancel();
        list.SelectionChanged+=(_,_)=>Controls();
        search.Click+=async (_,_)=>await Execute(async token=>{
            dialog.EmptyState.Visibility=Visibility.Collapsed;
            list.Items.Clear();
            int count=0,matched=0,failed=0;
            foreach(var group in groups.Except(supported)){
                foreach(var device in group)device.CatalogSummary="无型号检索";
                Add(group.First().Name,"不支持型号检索，可能使用系统内置驱动或属于固件。");
            }
            foreach(var group in supported){
                token.ThrowIfCancellationRequested();
                var d=group.First();
                status.Text=$"正在查询 {++count}/{supported.Count} · {d.Name}";
                try{
                    var matches=await catalog.Find(d,Environment.OSVersion.Version.Build,token);
                    token.ThrowIfCancellationRequested();
                    foreach(var device in group)
                        device.CatalogSummary=matches.Count==0?"目录未命中":$"目录 {matches.Count} 个包";
                    if(matches.Count==0)Add(d.Name,"本次未找到 ID、平台和系统均匹配的包。可从“更多”查看厂商官网。");
                    else matched++;
                    foreach(var (item,id) in matches){
                        var comparison=string.Join(" / ",group.Select(x=>item.Compare(x.Version)).Distinct());
                        Add($"{d.Name}  ·  {comparison}",
                            $"{item.Title}\n{id}",item);
                    }
                }catch(Exception ex) when(!token.IsCancellationRequested){
                    foreach(var device in group)device.CatalogSummary="目录查询失败";
                    failed++;
                    Add(d.Name,"查询失败 · "+ex.Message);
                }
                bar.Value=(double)count/supported.Count;
            }
            status.Text=$"有候选 {matched} 组 · 未匹配 {count-matched-failed} 组 · 查询失败 {failed} 组 · 不支持 {groups.Length-count} 组";
        });
        details.Click+=(_,_)=>{
            if(Current() is not {} item)return;
            try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(item.Details){UseShellExecute=true});}
            catch(Exception ex){status.Text=ex.Message;}
        };
        save.Click+=async (_,_)=>{
            if(Current() is not {} item)return;
            var picker=new Microsoft.Win32.SaveFileDialog{Title="另存官方 CAB 包（不安装）",Filter="驱动包|*.cab",
                FileName=$"Driver-{item.Version}-{item.Id}.cab",DefaultExt=".cab"};
            if(picker.ShowDialog(dialog)!=true)return;
            if(File.Exists(picker.FileName)){status.Text="请选择未使用的文件名，避免覆盖已有驱动包。";return;}
            await Execute(async token=>{
                status.Text="正在解析官方下载地址…";
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(TimeSpan.FromMinutes(45));
                var clock=System.Diagnostics.Stopwatch.StartNew();
                var progress=new Progress<long>(bytes=>{
                    if(operation?.Token!=token)return;
                    bar.Value=(double)bytes/item.Bytes;
                    status.Text=$"正在下载 {SizeText(bytes)} / {SizeText(item.Bytes)} · {SizeText((long)(bytes/Math.Max(.1,clock.Elapsed.TotalSeconds)))}/s";
                });
                await DriverCatalog.Download(item,picker.FileName,progress,timeout.Token);
                bar.Value=1;
                status.Text="大小与 SHA-256 校验通过，未安装。已保存到 "+picker.FileName;
            });
        };
        dialog.ShowDialog();
        UpdateList();
    }
}
