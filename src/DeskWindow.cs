using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class DeskWindow : Form {
    const string MissingForumLabel="（吧名缺失）";
    static readonly Color Ink=Color.FromArgb(28,48,59), Teal=Color.FromArgb(8,106,105),
        Muted=Color.FromArgb(76,100,110), Paper=Color.FromArgb(242,246,246), Light=Color.FromArgb(213,225,225);
    static readonly Dictionary<string,Font> FontCache=new Dictionary<string,Font>();
    readonly TextBox target=new TextBox(), search=new TextBox();
    readonly ComboBox forum=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
    readonly CheckBox grades=new CheckBox{Text="核验作者吧等级",Checked=true,AutoSize=true};
    readonly CheckBox onlyMissing=new CheckBox{Text="仅缺等级",AutoSize=true,Anchor=AnchorStyles.Left};
    readonly Button start=ButtonFor("开始采集",true), stop=ButtonFor("停止",false), import=ButtonFor("打开 CSV",false),
        enrich=ButtonFor("从明细补查等级",false), excel=ButtonFor("导出 Excel",true),
        byForum=ButtonFor("按吧汇总",false), byPost=ButtonFor("发言明细",false);
    readonly Label status=LabelFor("就绪",10,false), total=Metric(), forums=Metric(), found=Metric(), missing=Metric();
    readonly DataGridView table=new DataGridView();
    readonly Panel resultHost=new Panel {Dock=DockStyle.Fill,BackColor=Color.White};
    readonly Label empty=LabelFor("输入贴吧主页或用户名开始采集，也可以打开已有 CSV。",11,false);
    readonly List<string[]> data=new List<string[]>();
    List<ForumView> groups=new List<ForumView>();
    List<string[]> filtered=new List<string[]>();
    List<ForumView> visibleGroups=new List<ForumView>();
    bool detail, refreshing, closeAfterCancel;
    CancellationTokenSource active;
    string fileLabel="";
    static Font Face(float size,bool bold){
        string key=size.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+(bold?"B":"R");
        Font f;
        if(!FontCache.TryGetValue(key,out f)) FontCache[key]=f=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular);
        return f;
    }
    void SetStatus(string text){
        if(IsDisposed)return;
        if(InvokeRequired){try{BeginInvoke((Action)(()=>{if(!IsDisposed)status.Text=text;}));}catch(ObjectDisposedException){}return;}
        status.Text=text;
    }
    static Label LabelFor(string text,float size,bool bold) {
        return new Label{Text=text,Font=Face(size,bold),ForeColor=Ink,AutoSize=true,Anchor=AnchorStyles.Left,Margin=new Padding(0)};
    }
    static Label Metric(){return LabelFor("0",19,true);}
    static Button ButtonFor(string s,bool primary) {
        var b=new Button{Text=s,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Height=33,
            FlatStyle=FlatStyle.Flat,Font=Face(9,true),Padding=new Padding(9,4,9,4),Cursor=Cursors.Hand,
            Margin=new Padding(3,0,3,0),UseVisualStyleBackColor=false,Anchor=AnchorStyles.Left};
        PaintButton(b,primary);return b;
    }
    static void PaintButton(Button b,bool selected){
        b.BackColor=selected?Teal:Color.White;b.ForeColor=selected?Color.White:Ink;
        b.FlatAppearance.BorderColor=selected?Teal:Light;b.FlatAppearance.MouseOverBackColor=selected?Color.FromArgb(8,89,90):Paper;
    }
    static FlowLayoutPanel Flow(){
        return new FlowLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,WrapContents=false,Margin=new Padding(0),Anchor=AnchorStyles.Left};
    }
    static TableLayoutPanel MakeLayout(int cols,params float[] pct){
        var t=new TableLayoutPanel{ColumnCount=cols,Dock=DockStyle.Fill,Margin=new Padding(0),Padding=new Padding(0)};
        foreach(float p in pct)t.ColumnStyles.Add(p==0?new ColumnStyle(SizeType.AutoSize):new ColumnStyle(SizeType.Percent,p));
        return t;
    }
    static void RowHeight(TableLayoutPanel t,float h){t.RowStyles.Add(new RowStyle(h==0?SizeType.Percent:SizeType.Absolute,h==0?100:h));}
    public DeskWindow(){
        Text="贴吧回复工作台（氖猫优化版）";Font=Face(10,false);ForeColor=Ink;BackColor=Paper;
        AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
        StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(1050,722);MinimumSize=new Size(900,655);
        var root=MakeLayout(1,100);RowHeight(root,72);RowHeight(root,0);RowHeight(root,48);Controls.Add(root);
        var top=MakeLayout(2,100,0);top.BackColor=Ink;top.Padding=new Padding(24,0,23,0);
        var brand=Flow();var mark=new Panel{Size=new Size(35,35),Margin=new Padding(0,0,12,0),BackColor=Color.FromArgb(112,215,196)};
        mark.Paint+=(s,e)=>{using(var pen=new Pen(Ink,3)){e.Graphics.DrawLine(pen,9,11,26,11);e.Graphics.DrawLine(pen,9,17,23,17);e.Graphics.DrawLine(pen,9,23,17,23);}};
        brand.Controls.Add(mark); var name=LabelFor("贴吧回复工作台 · 氖猫优化版",17,true);name.ForeColor=Color.White;brand.Controls.Add(name);
        var files=Flow();files.Controls.Add(import);files.Controls.Add(enrich);top.Controls.Add(brand,0,0);top.Controls.Add(files,1,0);root.Controls.Add(top,0,0);
        var body=MakeLayout(1,100);body.Padding=new Padding(22,14,22,10);RowHeight(body,91);RowHeight(body,86);RowHeight(body,52);RowHeight(body,0);root.Controls.Add(body,0,1);
        var collect=MakeLayout(4,100,0,0,0);collect.BackColor=Color.White;collect.Padding=new Padding(15,5,12,7);collect.Margin=new Padding(0,0,0,10);
        RowHeight(collect,26);RowHeight(collect,0);var title=LabelFor("贴吧主页或用户名",10,true);collect.Controls.Add(title,0,0);collect.SetColumnSpan(title,4);
        target.Anchor=AnchorStyles.Left|AnchorStyles.Right;target.Font=Face(11,false);target.Margin=new Padding(0,0,12,0);target.AccessibleName="贴吧主页或用户名";
        grades.Anchor=AnchorStyles.Left;grades.Margin=new Padding(0,0,10,0);
        collect.Controls.Add(target,0,1);collect.Controls.Add(grades,1,1);collect.Controls.Add(start,2,1);collect.Controls.Add(stop,3,1);body.Controls.Add(collect,0,0);
        var stats=MakeLayout(4,25,25,25,25);var labels=new[]{"公开回复","涉及贴吧","有等级的回复","缺等级的回复"};var numbers=new[]{total,forums,found,missing};
        for(int i=0;i<4;i++){var card=MakeLayout(1,100);card.BackColor=Color.White;card.Padding=new Padding(15,6,5,5);
            card.Margin=new Padding(i==0?0:5,0,i==3?0:5,7);RowHeight(card,22);RowHeight(card,0);
            var caption=LabelFor(labels[i],9,false);caption.ForeColor=Muted;card.Controls.Add(caption,0,0);
            numbers[i].ForeColor=i==2?Teal:Ink;card.Controls.Add(numbers[i],0,1);stats.Controls.Add(card,i,0);}
        body.Controls.Add(stats,0,1);
        var bar=MakeLayout(6,0,0,100,0,0,0);
        bar.Controls.Add(byForum,0,0);bar.Controls.Add(byPost,1,0);
        search.Anchor=AnchorStyles.Left|AnchorStyles.Right;search.Margin=new Padding(14,0,8,0);search.AccessibleName="搜索结果";bar.Controls.Add(search,2,0);
        forum.Width=143;forum.Anchor=AnchorStyles.Left;forum.AccessibleName="按贴吧筛选";bar.Controls.Add(forum,3,0);
        bar.Controls.Add(onlyMissing,4,0);bar.Controls.Add(excel,5,0);
        body.Controls.Add(bar,0,2);body.Controls.Add(resultHost,0,3);
        table.Dock=DockStyle.Fill;table.VirtualMode=true;table.ReadOnly=true;table.AllowUserToAddRows=false;table.AllowUserToDeleteRows=false;
        table.MultiSelect=false;table.AllowUserToResizeRows=false;table.SelectionMode=DataGridViewSelectionMode.FullRowSelect;
        table.AutoGenerateColumns=false;table.BackgroundColor=Color.White;table.BorderStyle=BorderStyle.None;table.RowHeadersVisible=false;
        table.CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;table.GridColor=Light;table.EnableHeadersVisualStyles=false;
        table.ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None;table.ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        table.ColumnHeadersHeight=34;table.ColumnHeadersDefaultCellStyle.BackColor=Color.FromArgb(220,233,232);
        table.ColumnHeadersDefaultCellStyle.ForeColor=Ink;table.ColumnHeadersDefaultCellStyle.Font=Face(9,true);
        table.DefaultCellStyle.Font=Face(9.5f,false);table.DefaultCellStyle.Padding=new Padding(6,0,4,0);table.RowTemplate.Height=33;
        table.DefaultCellStyle.SelectionBackColor=Color.FromArgb(213,238,233);table.DefaultCellStyle.SelectionForeColor=Ink;
        table.AlternatingRowsDefaultCellStyle.BackColor=Color.FromArgb(247,250,249);
        resultHost.Controls.Add(table);empty.Dock=DockStyle.Fill;empty.AutoSize=false;empty.TextAlign=ContentAlignment.MiddleCenter;empty.ForeColor=Muted;resultHost.Controls.Add(empty);
        var foot=new Panel{Dock=DockStyle.Fill,BackColor=Color.White,Padding=new Padding(24,3,20,3),Margin=new Padding(0)};
        status.Dock=DockStyle.Fill;status.AutoSize=false;status.AutoEllipsis=true;status.TextAlign=ContentAlignment.MiddleLeft;
        foot.Controls.Add(status);root.Controls.Add(foot,0,2);
        import.Click+=(s,e)=>OpenLocal();start.Click+=async(s,e)=>await Collect();
        stop.Click+=(s,e)=>{if(active!=null){active.Cancel();status.Text="正在保存已取得的记录…";}};
        enrich.Click+=async(s,e)=>await Recheck();excel.Click+=(s,e)=>ExportWorkbook();
        byForum.Click+=(s,e)=>Switch(false);byPost.Click+=(s,e)=>Switch(true);
        search.TextChanged+=(s,e)=>{if(!refreshing)RefreshTable();};forum.SelectedIndexChanged+=(s,e)=>{if(!refreshing)RefreshTable();};
        onlyMissing.CheckedChanged+=(s,e)=>{if(!refreshing)RefreshTable();};
        table.CellValueNeeded+=CellValue;table.CellDoubleClick+=(s,e)=>Activate(e.RowIndex);
        table.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter && table.CurrentRow!=null){e.Handled=true;e.SuppressKeyPress=true;Activate(table.CurrentRow.Index);}};
        FormClosing+=(s,e)=>{if(active!=null){closeAfterCancel=true;e.Cancel=true;active.Cancel();SetStatus("正在保存已取得的记录并关闭…");}};
        target.KeyDown+=async(s,e)=>{if(e.KeyCode==Keys.Enter && start.Enabled){e.SuppressKeyPress=true;await Collect();}};
        Shown+=(s,e)=>{Cue(target,"粘贴个人主页链接，或输入百度用户名");Cue(search,"搜索吧名或发言内容");};
        UpdateData();Busy(false);Switch(false);
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr p,string text);
    static void Cue(TextBox box,string text){SendMessage(box.Handle,0x1501,new IntPtr(1),text);}

    void Busy(bool on){start.Enabled=import.Enabled=enrich.Enabled=target.Enabled=grades.Enabled=!on;stop.Enabled=on;excel.Enabled=!on && data.Count>0;}
    void Switch(bool posts){detail=posts;PaintButton(byPost,detail);PaintButton(byForum,!detail);
        onlyMissing.Visible=detail;
        table.RowCount=0;table.Columns.Clear();
        var titles=detail?new[]{"贴吧","发言时间","等级","发言内容","核验说明"}:new[]{"贴吧","回复数","有等级","缺等级","观测到的等级","最近发言"};
        var weights=detail?new[]{19,19,7,37,18}:new[]{27,11,11,11,17,23};
        for(int i=0;i<titles.Length;i++) table.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=titles[i],AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill,
            FillWeight=weights[i],SortMode=DataGridViewColumnSortMode.NotSortable});
        RefreshTable();
    }
    void UpdateData(){
        groups=Reports.Groups(data);int graded=groups.Sum(g=>g.Graded);
        total.Text=data.Count.ToString("N0");forums.Text=groups.Count(g=>g.Name!="").ToString("N0");found.Text=graded.ToString("N0");missing.Text=(data.Count-graded).ToString("N0");
        string selection=forum.SelectedIndex>0?forum.SelectedItem.ToString():null;
        refreshing=true;forum.BeginUpdate();forum.Items.Clear();forum.Items.Add("全部贴吧");
        foreach(var g in groups.Where(g=>g.Name!=""))forum.Items.Add(g.Name);
        if(groups.Any(g=>g.Name==""))forum.Items.Add(MissingForumLabel);
        forum.SelectedIndex=selection!=null && forum.Items.IndexOf(selection)>0?forum.Items.IndexOf(selection):0;forum.EndUpdate();refreshing=false;
        excel.Enabled=active==null && data.Count>0;RefreshTable();
    }
    bool ContainsText(string v,string term){return v.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0;}
    void RefreshTable(){
        string term=search.Text.Trim(),selected=forum.SelectedIndex>0?forum.SelectedItem.ToString():null;
        if(selected==MissingForumLabel)selected="";
        var set=groups.Where(g=>selected==null||g.Name==selected);
        if(detail) filtered=set.SelectMany(g=>g.Replies).Where(r=>(!onlyMissing.Checked||!Reports.HasGrade(r)) &&
            (ContainsText(r[4],term)||ContainsText(r[6],term)||ContainsText(r[5],term))).ToList();
        else visibleGroups=set.Where(g=>ContainsText(g.Name,term)||g.Replies.Any(r=>ContainsText(r[6],term))).ToList();
        int count=detail?filtered.Count:visibleGroups.Count;
        if(table.Columns.Count>0){table.RowCount=count;table.Invalidate();}
        empty.Visible=count==0;if(count==0){empty.Text=data.Count==0?"输入贴吧主页或用户名开始采集，也可以打开已有 CSV。":"没有匹配的记录";empty.BringToFront();}
        forum.Enabled=data.Count>0;
    }
    void CellValue(object sender,DataGridViewCellValueEventArgs e){
        if(e.RowIndex<0 || e.ColumnIndex<0)return;
        if(detail && e.RowIndex<filtered.Count){var r=filtered[e.RowIndex];e.Value=new[]{r[4],r[2],Reports.HasGrade(r)?r[8]:"—",r[6],r[9]}[e.ColumnIndex];}
        if(!detail && e.RowIndex<visibleGroups.Count){var g=visibleGroups[e.RowIndex];
            e.Value=new[]{g.Name==""?MissingForumLabel:g.Name,g.Replies.Count.ToString(),g.Graded.ToString(),(g.Replies.Count-g.Graded).ToString(),g.Levels==""?"—":g.Levels,g.Latest}[e.ColumnIndex];}
    }
    void Activate(int index){
        if(index<0)return;
        if(!detail){
            if(index>=visibleGroups.Count)return;
            string name=visibleGroups[index].Name;
            string targetItem=name==""?MissingForumLabel:name;
            refreshing=true;
            try{
                search.Clear();onlyMissing.Checked=false;
                if(forum.Items.IndexOf(targetItem)>=0)forum.SelectedItem=targetItem;
            }finally{refreshing=false;}
            Switch(true);
            return;
        }
        if(index>=filtered.Count)return;
        var r=filtered[index];
        using(var dlg=new Form{Text="发言详情",Font=Font,Size=new Size(670,430),MinimumSize=new Size(450,330),StartPosition=FormStartPosition.CenterParent,BackColor=Paper}){
            var layout=MakeLayout(1,100);layout.Padding=new Padding(20);RowHeight(layout,39);RowHeight(layout,31);RowHeight(layout,0);RowHeight(layout,50);
            var head=LabelFor((r[4]==""?MissingForumLabel:r[4])+"   /   "+(Reports.HasGrade(r)?r[8]+" 级":"等级缺失"),13,true);layout.Controls.Add(head,0,0);
            layout.Controls.Add(LabelFor(r[2]+"    "+r[1]+"    "+r[3],9,false),0,1);
            layout.Controls.Add(new TextBox{Text=r[6],ReadOnly=true,Multiline=true,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical,BackColor=Color.White},0,2);
            var link=ButtonFor("打开原帖",true);link.Enabled=Reports.PublicLink(r[7]);link.Click+=(s,e)=>{try{Process.Start(new ProcessStartInfo(r[7]){UseShellExecute=true});}catch(Exception ex){MessageBox.Show(dlg,ex.Message);}};
            layout.Controls.Add(link,0,3);dlg.Controls.Add(layout);dlg.ShowDialog(this);
        }
    }
    public void LoadLocal(string path){
        var loaded=Reports.Read(path);data.Clear();data.AddRange(loaded);fileLabel=Path.GetFileNameWithoutExtension(path);
        ResetFilters();UpdateData();Switch(false);status.Text="已打开 "+Path.GetFileName(path)+"    双击贴吧可查看发言。";
    }
    void ResetFilters(){refreshing=true;search.Clear();onlyMissing.Checked=false;if(forum.Items.Count>0)forum.SelectedIndex=0;refreshing=false;}
    void OpenLocal(){
        using(var dlg=new OpenFileDialog{Filter="贴吧回复或统计 (*.csv)|*.csv",Title="打开已有结果"}){
            if(dlg.ShowDialog(this)!=DialogResult.OK)return;try{LoadLocal(dlg.FileName);}catch(Exception ex){status.Text=ex.Message;}
        }
    }
    void ExportWorkbook(){
        using(var dlg=new SaveFileDialog{Filter="Excel 工作簿 (*.xlsx)|*.xlsx",FileName=(fileLabel==""?"贴吧回复统计":fileLabel)+"_工作簿.xlsx"}){
            if(dlg.ShowDialog(this)!=DialogResult.OK)return;
            try{WorkbookReport.Save(dlg.FileName,data);status.Text="已导出 "+data.Count+" 条回复至 "+dlg.FileName;}catch(Exception ex){status.Text="导出失败。"+ex.Message;}
        }
    }
    async Task Collect(){
        if(active!=null)return;
        try{
            var input=Feed.Target(target.Text);
            using(var save=new SaveFileDialog{Filter="回复明细 (*.csv)|*.csv",FileName="贴吧公开回复_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+".csv",OverwritePrompt=false}){
                if(save.ShowDialog(this)!=DialogResult.OK)return;
                string path=save.FileName, grouped=Path.Combine(Path.GetDirectoryName(path),Path.GetFileNameWithoutExtension(path)+"_发言涉及的吧.csv");
                if(File.Exists(path)||File.Exists(grouped))throw new IOException("同名文件已存在，请选择新文件名。");
                active=new CancellationTokenSource();Busy(true);SetStatus("正在识别账号…");
                string id=await Feed.Resolve(input,active.Token);int current=1;
                using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read))
                using(var writer=new StreamWriter(file,new UTF8Encoding(true))) {
                    var summary=new ForumSummary(grouped,grades.Checked);
                    var saveWatch=Stopwatch.StartNew();
                    var uiWatch=Stopwatch.StartNew();
                    int pagesSinceSave=0;
                    bool uiDirty=false;
                    Task pendingSave=Task.FromResult(0);
                    data.Clear();fileLabel=Path.GetFileNameWithoutExtension(path);ResetFilters();UpdateData();Switch(false);
                    Exception caught=null;
                    try{
                        int count=await Feed.Export(id,writer,Feed.Page,(p,n)=>{current=p;SetStatus("正在读取第 "+p+" 页，已保存 "+n+" 条回复。");},active.Token,600,
                            p=>MessageBox.Show(this,"连续 20 页为空，服务仍提示还有后续数据。继续读取吗？","第 "+p+" 页",MessageBoxButtons.YesNo)==DialogResult.Yes,grades.Checked,
                            rows=>{
                                foreach(var r in rows){if(!grades.Checked){r[8]="";r[9]="";r[10]="";}data.Add(r);}
                                summary.Add(rows,false);
                                pagesSinceSave++;
                                if(data.Count<=500 || uiWatch.ElapsedMilliseconds>=400){UpdateData();uiWatch.Restart();uiDirty=false;} else uiDirty=true;
                                if((pagesSinceSave>=10 || saveWatch.ElapsedMilliseconds>=5000) && pendingSave.IsCompleted){
                                    pagesSinceSave=0;saveWatch.Restart();
                                    pendingSave=Task.Run(()=>summary.Save());
                                }
                            },
                            grades.Checked?new PublicGrades((n,f)=>SetStatus("第 "+current+" 页，已核验 "+n+" 条，补到等级 "+f+" 条。"),3):null);
                        SetStatus("采集完成，已保存 "+count+" 条回复。可在右侧导出 Excel。");
                    }catch(Exception ex){caught=ex;}
                    try{await pendingSave;}catch{}
                    await Task.Run(()=>summary.Save());
                    if(uiDirty)UpdateData();
                    if(caught!=null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(caught).Throw();
                }
            }
        }catch(OperationCanceledException){SetStatus(active!=null && active.IsCancellationRequested?"采集已停止，已保存的数据可继续查看和导出。":"请求超时，已保存的数据可继续查看和导出。");}
        catch(Exception ex){SetStatus("采集未完成。"+ex.Message);}
        finally{EndTask();}
    }
    async Task Recheck(){
        if(active!=null)return;
        try{
            using(var src=new OpenFileDialog{Filter="回复明细 (*.csv)|*.csv",Title="选择原始回复明细 CSV"})
            using(var dst=new SaveFileDialog{Filter="统计表 (*.csv)|*.csv",OverwritePrompt=false}){
                if(src.ShowDialog(this)!=DialogResult.OK)return;
                var source=src.FileName;
                const string suffix="_发言涉及的吧.csv";
                if(source.EndsWith(suffix)){string sibling=source.Substring(0,source.Length-suffix.Length)+".csv";if(File.Exists(sibling))source=sibling;}
                dst.InitialDirectory=Path.GetDirectoryName(source);dst.FileName=Path.GetFileNameWithoutExtension(source)+"_按吧统计_"+DateTime.Now.ToString("HHmmss")+".csv";
                if(dst.ShowDialog(this)!=DialogResult.OK)return;
                if(File.Exists(dst.FileName))throw new IOException("同名文件已存在，请选择新文件名。");
                active=new CancellationTokenSource();Busy(true);SetStatus("正在读取已有明细…");
                var checker=new PublicGrades((n,f)=>SetStatus("已核验 "+n+" 条原帖，补到等级 "+f+" 条。"),3);
                int count=await ForumSummary.Rebuild(source,dst.FileName,checker,active.Token);
                LoadLocal(dst.FileName);
                SetStatus((active.IsCancellationRequested?"已停止核验，":"已完成，")+"已整理 "+count+" 条回复。统计表已保存。");
            }
        }catch(Exception ex){SetStatus("整理未完成。"+ex.Message);}
        finally{EndTask();}
    }
    void EndTask(){
        if(active!=null)active.Dispose();
        active=null;Busy(false);
        if(closeAfterCancel){closeAfterCancel=false;if(!IsDisposed)BeginInvoke((Action)Close);}
    }
    [STAThread] public static void Main(string[] args){
        System.Net.ServicePointManager.SecurityProtocol|=System.Net.SecurityProtocolType.Tls12;
        System.Net.ServicePointManager.DefaultConnectionLimit=16;
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        var window=new DeskWindow();if(args.Length==1 && File.Exists(args[0])){try{window.LoadLocal(args[0]);}catch(Exception ex){window.status.Text=ex.Message;}}
        Application.Run(window);
    }
}
