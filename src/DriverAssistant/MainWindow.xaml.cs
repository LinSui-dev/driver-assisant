using System.Windows.Controls;
using Microsoft.Win32;
using System.Threading;
namespace DriverAssistant;
public partial class MainWindow : Window
{
    List<Device> rows=[];
    Device[] Chosen=>rows.Where(x=>x.Selected).ToArray();
    public MainWindow(){
        InitializeComponent();
        var area=SystemParameters.WorkArea;
        MinWidth=Math.Min(MinWidth,area.Width);
        MinHeight=Math.Min(MinHeight,area.Height);
        Width=Math.Min(Width,area.Width);
        Height=Math.Min(Height,area.Height);
        var icon=System.Windows.Media.Imaging.BitmapDecoder.Create(
            new Uri("pack://application:,,,/DriverAssistant;component/DriverAssistant.ico"),
            System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,
            System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
        Icon=icon.Frames.MaxBy(frame=>frame.PixelWidth);
        Table.SizeChanged+=(_,_)=>{
            var width=Math.Max(0,Table.ActualWidth-832);
            Table.Columns[1].Width=205+width*.44;
            Table.Columns[3].Width=108+width*.10;
            Table.Columns[4].Width=111+width*.13;
            Table.Columns[5].Width=111+width*.13;
            Table.Columns[6].Width=117+width*.20;
            var space=Table.ActualHeight-Table.ColumnHeaderHeight-(Table.ActualWidth<832 ? 17 : 0);
            Table.RowHeight=Math.Clamp(Math.Floor(space/Math.Max(1,Math.Floor(space/39))),36,46);
        };
        ConfigureTray();
        Loaded+=(_,_)=>{
            if(settings.Resident && Environment.GetCommandLineArgs().Contains("--tray"))Hide();
            Refresh(this,new RoutedEventArgs());
        };
    }
    async void Refresh(object sender,RoutedEventArgs e)=>await Run(Scan);
    int generation;
    CancellationTokenSource? lookup;
    void StopLookup(){
        lookup?.Cancel();
        lookup=null;
        foreach(var d in rows.Where(x=>x.CatalogSummary is "目录查询中" or "等待查询"))
            d.CatalogSummary="目录未查完";
    }
    bool checking;
    void SetChecking(bool active){
        checking=active;
        Rescan.IsEnabled=!active;
        CheckProgress.Visibility=active ? Visibility.Visible : Visibility.Hidden;
    }
    async Task Scan(){
        StopLookup();
        var current=++generation;
        SetChecking(false);
        Summary.Text="正在读取本机设备…";
        rows=await Task.Run(Inventory.Scan);
        bool online=Sources.Internet();
        SetChecking(online);
        var review=CheckPending();
        foreach(var d in rows)Matching.Apply(d,[],online?"正在联网查询":"未联网");
        if(!online){
            var net=rows.Where(d=>d.Network).ToArray();
            Notice.Text=$"当前离线 · 网络设备 {net.Length} 项，缺驱动 {net.Count(d=>d.Code==28)} 项，禁用 {net.Count(d=>d.Code==22)} 项。请检查网络或从“更多”导入驱动。"+review;
            rows=rows.OrderByDescending(d=>d.Network).ToList();
        }else{
            Notice.Text="已完成本机检测，正在查询 Windows Update…"+review;
            lookup=new CancellationTokenSource();
            _=FindUpdates(current,review,lookup);
        }
        UpdateList();
    }
    async Task FindUpdates(int current,string review,CancellationTokenSource session){
        using var lifetime=session;
        List<Offer> offers=[];
        string? error=null;
        var windows=Task.Run(WindowsDrivers.Query).WaitAsync(TimeSpan.FromMinutes(3));
        // A missing device can use a safe catalog key even while the WU service is busy.
        var urgent=LookupGroups(CatalogPlan.Automatic(rows.Where(d=>d.Code==28).ToList()),
            "正在优先检索缺失驱动",session);
        try{offers=await windows;}
        catch(Exception ex){error="Windows Update 查询失败 · "+ex.Message;}
        if(current!=generation){await urgent;return;}
        SetChecking(false);
        foreach(var d in rows)Matching.Apply(d,offers,error);
        var summary=(error??$"可安装更新 {rows.Count(d=>d.HasUpdate)} 项 · 缺少驱动 {rows.Count(d=>d.Code==28)} 项")+review;
        if(urgent.IsCompleted && !session.IsCancellationRequested)Notice.Text=summary;
        UpdateList();
        await urgent;
        if(session.IsCancellationRequested || current!=generation)return;
        try{
            await LookupGroups(CatalogPlan.Automatic(rows),summary,session);
            if(!session.IsCancellationRequested){
                int found=rows.Count(x=>x.CatalogHits is {Count:>0});
                int failures=rows.Count(x=>x.CatalogError!="");
                Notice.Text=$"{summary} · {found} 台设备有目录候选包"+
                    (failures>0?$" · {failures} 台查询失败，可重试":"")+
                    (found>0?" · 点击“查找驱动包”核对并下载":"");
            }
        }finally{
            if(lookup==session)lookup=null;
            if(current==generation)UpdateList();
        }
    }
    async Task LookupGroups(CatalogPlan plan,string summary,CancellationTokenSource session){
        try{
            foreach(var group in plan.Groups)
                foreach(var d in group.Members)d.CatalogSummary="等待查询";
            string progress="";
            var catalog=new DriverCatalog{Waiting=seconds=>{
                if(!session.IsCancellationRequested)
                    Notice.Text=seconds==0?progress:$"微软目录限流，{seconds} 秒后自动继续 · 已查到的包可在“查找驱动包”查看";
            }};
            for(int i=0;i<plan.Groups.Length;i++){
                var group=plan.Groups[i];
                session.Token.ThrowIfCancellationRequested();
                foreach(var d in group.Members)d.CatalogSummary="目录查询中";
                Notice.Text=progress=$"{summary} · 正在查找候选包 {i+1}/{plan.Groups.Length} · {group.Members[0].Name}";
                UpdateList();
                await group.Query((d,ct)=>catalog.Find(d,Environment.OSVersion.Version.Build,ct),session.Token);
            }
            if(!session.IsCancellationRequested)UpdateList();
        }catch(OperationCanceledException) when(session.IsCancellationRequested){}
        catch(Exception ex){
            if(!session.IsCancellationRequested){
                Notice.Text=DriverCatalog.Describe(ex)+" 可通过“查找驱动包”继续。";
                StopLookup();
            }
        }
    }
    Device One(){
        var list=Chosen;
        if(list.Length!=1)throw new InvalidOperationException("请只勾选一台目标设备，逐项确认驱动。");
        return list[0];
    }
    async void Online(object sender,RoutedEventArgs e)=>await Run(()=>ProcessSelection(false));
    async void Import(object sender,RoutedEventArgs e)=>await Run(async ()=>{
        var d=One();
        var dialog=new Microsoft.Win32.OpenFileDialog{Title="导入 Intel 无线 24.90.0 或有线 31.4 完整 ZIP",Filter="Intel 官方包|*.zip"};
        if(dialog.ShowDialog(this)==true)await Inspect(d,dialog.FileName);
    });
    async Task Inspect(Device d,string path){
        Notice.Text="正在验证来源、硬件 ID 和目录签名…";
        var options=await Task.Run(()=>Sources.Match(path,d));
        if(options.Count==0){Notice.Text="官方包中没有通过匹配的 x64 网卡驱动。";return;}
        var best=options.FirstOrDefault(c=>Matching.ClientInf(c.Entry,Environment.OSVersion.Version.Build)
            && (Environment.OSVersion.Version.Build<22000 || c.Entry.Contains("/W11/")))??options[0];
        Notice.Text=$"{d.Name}  ·  当前 {d.Version}  →  候选 {best.Version}  ·  {best.Entry}";
        if(MessageBox.Show(this,Notice.Text+"\n确认进入备份和安装流程？","Intel 官方包",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)
            await Elevate("install",d,path,best.Entry,best.Version);
    }
    static string PendingFile=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DriverAssistant","pending.txt");
    async void BackupNow(object sender,RoutedEventArgs e)=>await Run(()=>ProcessSelection(true));
    async void Restore(object sender,RoutedEventArgs e)=>await Run(async ()=>{
        var d=One();
        foreach(var item in Recovery.History(d.Id)){
            var answer=MessageBox.Show(this,$"{d.Name}  ·  {item.Info.Version}\\n备份 {item.Key}\\n是：恢复此包    否：查看更早备份".Replace("\\n","\n"),"恢复备份",MessageBoxButton.YesNoCancel,MessageBoxImage.Question,MessageBoxResult.Cancel);
            if(answer==MessageBoxResult.Cancel)return;
            if(answer==MessageBoxResult.No)continue;
            await Elevate("restore",d,item.Key,"",item.Info.Version);
            return;
        }
        Notice.Text="此设备没有更多可用的本机备份。";
    });
    async Task Elevate(string action,Device d,string file,string entry,string version){
        Notice.Text="等待管理员确认及处理…";
        var code=await InvokeService(action,d.Id,d.Version,d.Inf,file,entry);
        if(code is 3 or 4){
            pending[d.Id]=version;
            SavePending();
        }
        await Scan();
        Notice.Text=code switch{
            0 when action=="backup"=>"备份已验证并保存至 "+Recovery.Root,
            0=>"操作完成，绑定版本及设备状态复检通过。",
            2=>"已取消。",3=>"需要重新启动电脑，重启后请再次打开驱动助手复检。",
            4=>"驱动状态或版本尚未通过复检，请检查设备或恢复备份。",
            _=>"操作未完成，请查看管理员窗口提示。"};
    }
    async Task Run(Func<Task> action){
        PanelRoot.IsEnabled=false;
        try {await action();}
        catch(Exception ex){Notice.Text="操作未完成 · "+ex.Message;}
        finally {PanelRoot.IsEnabled=true;Progress.Visibility=Visibility.Collapsed;}
    }
    bool english=Registry.GetValue(@"HKEY_CURRENT_USER\Software\DriverAssistant","EnglishCategories",0) is 1;
    readonly HashSet<string> open=new(StringComparer.OrdinalIgnoreCase);
    List<Device> visible=[];
    void SetLanguage(bool value){
        using var key=Registry.CurrentUser.CreateSubKey(Key);
        key.SetValue("EnglishCategories",value?1:0);
        english=value;
        UpdateList();
    }
    void LanguageClick(object s,RoutedEventArgs e)=>SetLanguage(!english);
    void OpenMenu(object sender,RoutedEventArgs e){
        var b=(Button)sender;
        b.ContextMenu.PlacementTarget=b;
        b.ContextMenu.Placement=System.Windows.Controls.Primitives.PlacementMode.Custom;
        b.ContextMenu.CustomPopupPlacementCallback=(popup,target,_)=>{
            var x=target.Width-popup.Width+8; // shadow inset
            return [
                new(new Point(x,target.Height-4),System.Windows.Controls.Primitives.PopupPrimaryAxis.Horizontal),
                new(new Point(x,4-popup.Height),System.Windows.Controls.Primitives.PopupPrimaryAxis.Horizontal)
            ];
        };
        b.ContextMenu.IsOpen=true;
    }
    void SelectShown(object sender,RoutedEventArgs e)=>Select(visible);
    void SelectRow(object sender,RoutedEventArgs e)=>Select(((ViewRow)((CheckBox)sender).DataContext).Members);
    void Select(IReadOnlyList<Device> items){
        var value=ViewRow.Selection(items)!=true;
        foreach(var d in items)d.Selected=value;
        UpdateList();
    }
    void Clear(object s,RoutedEventArgs e){foreach(var d in rows)d.Selected=false;UpdateList();}
    void ChangeRange(object sender,RoutedEventArgs e){
        if(Table==null)return;
        int before=Chosen.Length;
        UpdateList();
        int removed=before-Chosen.Length;
        if(removed>0)Notice.Text=$"切换范围已取消 {removed} 个范围外的勾选。";
    }
    void Filter(object s,RoutedEventArgs e){if(Table!=null && CategoryLanguage!=null)UpdateList();}
    void Toggle(object sender,RoutedEventArgs e){
        var item=(ViewRow)((FrameworkElement)sender).DataContext;
        if(!open.Add(item.Key))open.Remove(item.Key);
        UpdateList();
    }
    void DoubleClickRow(object s,System.Windows.Input.MouseButtonEventArgs e){
        if(s is not DataGridRow {Item:ViewRow item})return;
        if(item.Group)Toggle(s,e);else ShowDetails(item.First);
    }
    Device Focused(){
        if(Chosen.Length==1)return One();
        if(Table.SelectedItem is ViewRow row)return row.First;
        if(Chosen.Length>1)throw new InvalidOperationException("已勾选多台设备，请点击要查询的设备行。");
        return One();
    }
    void ShowDetails(Device d)=>MessageBox.Show(this,$"{d.Name}\n{DeviceScope.Explain(d,rows)}\n{d.Status} · {d.Category}\n当前版本 {d.Version} · {d.Provider}\n自动匹配 {d.Available}\n{d.CatalogSummary}\n{d.SourceInfo}\n\n{d.Detail}","设备详情");
    async void Details(object s,RoutedEventArgs e)=>await Run(()=>{ShowDetails(Focused());return Task.CompletedTask;});
    async void Support(object s,RoutedEventArgs e)=>await Run(()=>{
        var route=(s as MenuItem)?.Tag as string;
        string uri=route switch{
            "computer"=>Matching.SupportPage()??throw new InvalidOperationException("未识别整机品牌，请选择设备支持页或微软目录。"),
            "catalog"=>Matching.CatalogPage(Focused()),
            _=>Matching.DevicePage(Focused())
        };
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri){UseShellExecute=true});
        return Task.CompletedTask;
    });
    void UpdateList(){
        CategoryLanguage.Content=english?"Class ⇄":"类别 ⇄";
        var query=Search.Text.Trim();
        var scope=DeviceRange.SelectedIndex==0 ? rows.Where(DeviceScope.Managed).ToList() : rows;
        if(scope!=rows)
            foreach(var d in rows.Where(x=>x.Selected && !DeviceScope.Managed(x)))d.Selected=false;
        visible=scope.Where(x=>(Scope.SelectedIndex switch {
            1=>x.Code==28,2=>x.Code is not (0 or 22 or 28 or -1),3=>x.HasUpdate,
            4=>x.Code==22,5=>x.Status=="正常"&&!x.HasUpdate,6=>x.Selected,7=>x.Network,8=>x.Status=="待确认",_=>true}) &&
            (x.Name+x.Detail+x.Provider+x.Category+Categories.Label(x.Category,false)).Contains(query,StringComparison.OrdinalIgnoreCase)).ToList();
        var display=ViewRow.Build(visible,open,english).ToList();
        var active=Table.SelectedItem as ViewRow;
        Table.ItemsSource=display;
        if(active!=null)Table.SelectedItem=display.FirstOrDefault(x=>x.First.Id==active.First.Id && x.Group==active.Group);
        EmptyList.Visibility=visible.Count==0 && rows.Count>0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyList.Text=scope.Count==0 ? "当前没有需要单独管理的设备，请在顶栏切换到“全部设备”。" : "没有符合条件的设备，请调整搜索词或筛选条件。";
        SelectAllButton.IsEnabled=visible.Count>0;
        SelectAllButton.IsChecked=ViewRow.Selection(visible);
        Install.IsEnabled=Chosen.Length>0 && !checking;
        var bytes=WorkItem.Plan(rows).Where(x=>x.Reason=="").Sum(x=>x.Package!.Bytes);
        Summary.Text=$"全机 {rows.Count}     正常 {rows.Count(x=>x.Status=="正常"&&!x.HasUpdate)}     需关注 {rows.Count(x=>x.Status!="正常")}     可更新 {rows.Count(x=>x.HasUpdate)}";
        Foot.Text=$"显示 {display.Count(x=>x.Child==0)} 组  /  {visible.Count} 个实例    ·    已选 {Chosen.Length}（隐藏 {Chosen.Length-visible.Count(x=>x.Selected)}）    ·    预计下载 {SizeText(bytes)}";
    }
}
