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
        var plan=new CatalogPlan(devices,rows);
        if(plan.Groups.Length==0){
            Report("无需检索驱动包",plan.Preview,false);
            return;
        }
        if(lookup!=null){
            StopLookup();
            Notice.Text="已暂停后台目录检索。可在查找窗口继续检索所选设备。";
        }
        var dialog=new CatalogWindow{Owner=this,Icon=Icon,Width=Math.Min(880,ActualWidth),Height=Math.Min(580,ActualHeight)};
        dialog.Info.Text=plan.Preview+"\n仅提交型号 ID 和 Windows 大版本，不提交序列号。每型号最多列出 3 个候选，仅供下载，版本更高不代表适合替换。";
        var list=dialog.Results;
        var status=dialog.Status;
        var bar=dialog.Bar;
        var search=dialog.SearchPackages;
        var details=dialog.DetailsButton;
        var save=dialog.SavePackage;
        var stop=dialog.CancelButton;
        CancellationTokenSource? operation=null;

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
        void ShowGroup(CatalogGroup group){
            var d=group.Members[0];
            if(group.Error!=null)Add(d.Name,"查询失败 · "+group.Error);
            else if(group.Matches.Count==0)Add(d.Name,"目录未命中 · 可从“更多”查看厂商官网。");
            foreach(var (item,id) in group.Matches){
                var comparison=string.Join(" / ",group.Members.Select(x=>item.Compare(x.Version)).Distinct());
                Add($"{d.Name}  ·  {comparison}",$"{item.Title}\n{id}",item);
            }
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
            var pending=plan.Pending();
            var targets=pending.Length>0 ? pending : plan.Groups;
            foreach(var target in targets)target.Reset();
            list.Items.Clear();
            foreach(var done in plan.Groups.Except(targets))ShowGroup(done);
            string progress="";
            var catalog=new DriverCatalog{
                Waiting=seconds=>status.Text=seconds==0 ? progress :
                    $"微软目录限制了请求频率，{seconds} 秒后自动继续。可取消，已完成的结果会保留。"
            };
            try{
                for(int i=0;i<targets.Length;i++){
                    var group=targets[i];
                    status.Text=progress=$"正在查询 {i+1}/{targets.Length} · {group.Members[0].Name}";
                    await group.Query((d,ct)=>catalog.Find(d,Environment.OSVersion.Version.Build,ct),token);
                    ShowGroup(group);
                    bar.Value=(double)(i+1)/targets.Length;
                }
                status.Text=plan.Summary;
            }catch(CatalogThrottledException ex){
                status.Text=ex.Message+$" 剩余 {plan.Pending().Length} 个型号待查询。";
            }finally{
                search.Content=plan.Groups.Any(g=>!g.Completed)?"继续搜索":plan.Pending().Length>0?"重试失败项":"重新搜索";
            }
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
        if(plan.Groups.Any(g=>g.Completed)){
            dialog.EmptyState.Visibility=Visibility.Collapsed;
            foreach(var done in plan.Groups.Where(g=>g.Completed))ShowGroup(done);
            int left=plan.Pending().Length;
            search.Content=left==0?"重新搜索":"继续搜索";
            status.Text=left==0?plan.Summary:$"已加载本次扫描结果，还有 {left} 个型号待检索。";
        }
        dialog.ShowDialog();
        UpdateList();
    }
}
