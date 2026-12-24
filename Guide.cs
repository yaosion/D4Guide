using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.WinForms;

public class Guide : Form {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,int mod,int key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetStyle(IntPtr h,int index);
    [DllImport("user32.dll",EntryPoint="SetWindowLongW")] static extern int SetStyle(IntPtr h,int index,int style);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr SendMessage(IntPtr handle,int message,IntPtr wParam,string text);
    readonly TextBox link=new TextBox();
    readonly Button history=new Button();
    readonly RecentBuilds recent=new RecentBuilds(System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"D4Guide"));
    readonly ComboBox boards=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList};
    readonly ComboBox variants=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList};
    Catalog catalog;
    string baseUrl;
    AutoFollow auto;
    int misses;
    readonly Map map=new Map {Dock=DockStyle.Fill};
    readonly EquipmentPanel gear=new EquipmentPanel {Dock=DockStyle.Fill,Visible=false};
    readonly Panel bottom=new Panel{Dock=DockStyle.Bottom,Height=170};
    readonly Panel gearFooter=new Panel{Dock=DockStyle.Bottom,Height=42,Visible=false};
    readonly Button switchPage=new Button(),overview=new Button();
    readonly Label summary=new Label();
    readonly CheckBox filter=new CheckBox{Text="仅显示精造词条"};
    bool showingGear;
    readonly Label title=new Label(),status=new Label(),keys=new Label();
    readonly Timer tick=new Timer {Interval=40};
    readonly Button follow=new Button(),import=new Button();
    readonly bool[] enabled=new bool[5];
    Rectangle region;
    Motion tracker;
    int pitch;
    bool loading,calibrating,locked;
    string keyInfo;

    public Guide() {
        Text=Program.Name+"  "+Updater.Current.ToString(2);
        Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        link.HandleCreated+=(s,e)=>SendMessage(link.Handle,0x1501,new IntPtr(1),"在这里输入bd主页链接");
        TopMost=true;
        StartPosition=FormStartPosition.Manual;
        MinimumSize=new Size(376,520);
        Font=new Font("Microsoft YaHei UI",9);
        BackColor=Color.FromArgb(23,33,45);
        ForeColor=Color.WhiteSmoke;
        var screen=Screen.FromPoint(Cursor.Position).WorkingArea;
        Bounds=new Rectangle(screen.Left,screen.Top,Math.Max(376,Math.Min(650,screen.Width-1920>=400?screen.Width-1920:screen.Width/4)),screen.Height);
        var top=new Panel{Dock=DockStyle.Top,Height=151};
        Controls.Add(gear);Controls.Add(map);Controls.Add(top);Controls.Add(bottom);Controls.Add(gearFooter);
        Row(top,title,8,25,84);
        ActionButton(top,switchPage,"装备",10,3,76,()=>ShowGear(!showingGear),true);
        switchPage.BackColor=Color.Teal;
        title.ForeColor=Color.PaleTurquoise;
        title.UseMnemonic=false;
        title.Text="暗黑核  /  粘贴链接后导入所有方案";
        Row(top,link,41,25,136);
        ActionButton(top,history,"历史",82,37,54,ShowHistory,true);
        Row(top,variants,76,28,0);
        Row(top,boards,111,28,76);
        variants.SelectedIndexChanged+=(s,e)=>SelectVariant();
        ActionButton(top,import,"导入",10,37,66,LoadPlan,true);
        ActionButton(top,overview,"全览",10,107,66,()=>{Stop();map.Fit();},true);
        filter.SetBounds(12,109,146,28);
        summary.SetBounds(162,109,top.Width-174,28);
        summary.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
        summary.TextAlign=ContentAlignment.MiddleRight;
        summary.ForeColor=Color.Wheat;
        top.Controls.Add(filter);top.Controls.Add(summary);
        filter.Visible=summary.Visible=false;
        filter.CheckedChanged+=(s,e)=>RefreshGear();
        Row(gearFooter,new Label{Text="★ 太古     F6 显隐     F9 鼠标穿透",ForeColor=Color.LightSteelBlue},7,28,76);
        ActionButton(gearFooter,new Button(),"说明",10,5,66,ShowHelp,true);
        boards.SelectionChangeCommitted+=(s,e)=>CenterBoard();
        map.MouseDown+=(s,e)=>Stop();
        Row(bottom,new Label{Text="金色  路线    ·    紫色  插槽    ·    橙色  传奇    ·    青色  起点",ForeColor=Color.Wheat},7,23,0);
        ActionButton(bottom,new Button(),"手动 F7",10,34,81,Calibrate);
        ActionButton(bottom,follow,"跟随 F8",98,34,86,Toggle);
        ActionButton(bottom,new Button(),"居中",191,34,62,CenterBoard);
        ActionButton(bottom,new Button(),"－",261,34,39,()=>map.Zoom(.9f));
        ActionButton(bottom,new Button(),"＋",307,34,39,()=>map.Zoom(1.1f));
        Row(bottom,status,73,32,0);
        Row(bottom,keys,106,24,0);
        Row(bottom,new Label{Text=Portable.Credit,ForeColor=Color.PaleTurquoise},134,27,85);
        ActionButton(bottom,new Button(),"说明",10,131,66,ShowHelp,true);
        keys.ForeColor=Color.LightSteelBlue;
        status.Text="粘贴链接并导入，滚轮缩放，拖动参考盘平移";
        tick.Tick+=(s,e)=>Track();
        Shown+=delegate {
            string unavailable="";
            for(int i=0;i<enabled.Length;i++) {
                enabled[i]=RegisterHotKey(Handle,700+i,0x4000,(int)Keys.F6+i);
                if(!enabled[i])unavailable+=" F"+(6+i);
            }
            keys.Text=keyInfo=unavailable==""?"F6 显隐      F9 鼠标穿透      F10 居中":"快捷键被占用："+unavailable+"，请使用按钮";
        };
        FormClosed+=delegate {
            Stop();
            for(int i=0;i<enabled.Length;i++)if(enabled[i])UnregisterHotKey(Handle,700+i);
            tick.Dispose();
        };
        Resize+=delegate {if(WindowState==FormWindowState.Minimized)Stop();};
    }
    void Row(Panel panel,Control child,int y,int height,int gap) {
        child.SetBounds(12,y,panel.Width-24-gap,height);
        child.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
        var label=child as Label;
        if(label!=null){label.AutoEllipsis=true;label.TextAlign=ContentAlignment.MiddleLeft;}
        panel.Controls.Add(child);
    }
    void ActionButton(Panel panel,Button btn,string text,int x,int y,int w,Action action,bool right=false) {
        btn.Text=text;
        btn.FlatStyle=FlatStyle.Flat;
        btn.FlatAppearance.BorderSize=0;
        btn.BackColor=btn==import?Color.Teal:Color.FromArgb(42,64,83);
        btn.SetBounds(right?panel.Width-x-w:x,y,w,31);
        if(right)btn.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        btn.Click+=(s,e)=>action();
        panel.Controls.Add(btn);
    }
    void ShowHelp() {
        Stop();
        using(var dialog=new Form {Text=Text+"   ·   "+Portable.Credit,TopMost=true,
            StartPosition=FormStartPosition.CenterScreen,Size=new Size(670,540),Font=Font,
            MinimizeBox=false,ShowInTaskbar=false}) {
            var tabs=new TabControl {Dock=DockStyle.Fill};
            dialog.Controls.Add(tabs);
            foreach(string file in new[]{"README.md","LICENSE.txt","NOTICE.txt"}) {
                var page=new TabPage(file=="README.md"?"使用说明":"WebView2 "+file);
                var text=Portable.Text(file).Replace("\r\n","\n");
                if(file=="README.md")text=text.Split(new[]{"## 构建与验证"},StringSplitOptions.None)[0]
                    .Replace("## ","").Replace("# ","").Replace("`","");
                page.Controls.Add(new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,
                    Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,Text=text.Replace("\n",Environment.NewLine),
                    BackColor=BackColor,ForeColor=ForeColor});
                tabs.TabPages.Add(page);
            }
            dialog.ShowDialog(this);
        }
    }
    void ShowHistory() {
        try {
            var entries=recent.Read();
            var menu=new ContextMenuStrip();
            menu.Closed+=(s,e)=>BeginInvoke(new Action(menu.Dispose));
            if(entries.Count==0)menu.Items.Add("暂无成功导入的 BD").Enabled=false;
            foreach(var entry in entries) {
                string caption=entry.Title.Length>36?entry.Title.Substring(0,36)+"…":entry.Title;
                var item=menu.Items.Add(caption.Replace("&","&&"));
                item.ToolTipText=entry.Title+Environment.NewLine+entry.Url;
                item.Click+=(s,e)=>{link.Text=entry.Url;LoadPlan();};
            }
            if(entries.Count>0) {
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add("清空历史").Click+=(s,e)=>{
                    if(MessageBox.Show(this,"清空本机的 BD 导入历史？",Text,MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
                    try {recent.Clear();}
                    catch(Exception ex) {MessageBox.Show(this,"清空历史失败："+ex.Message,Text);}
                };
            }
            menu.Show(history,0,history.Height);
        } catch(Exception ex) {MessageBox.Show(this,"读取历史失败："+ex.Message,Text);}
    }
    async void LoadPlan() {
        if(loading)return;
        Stop();
        loading=true;
        history.Enabled=import.Enabled=link.Enabled=variants.Enabled=false;
        import.Text="加载中";
        status.Text="正在加载暗黑核公开方案…";
        using(var view=new WebView2{Visible=false}) {
            Controls.Add(view);
            try {
                Catalog p=await Planner.Load(view,link.Text);
                if(IsDisposed)return;
                DisplayPlan(p,link.Text);
                try {recent.Remember(link.Text,title.Text);}
                catch(Exception ex) {MessageBox.Show(this,"已导入，但无法保存历史："+ex.Message,Text);}
            } catch(Exception ex) {
                if(!IsDisposed) {
                    status.Text="导入失败，未替换参考盘";
                    if(ex.GetBaseException() is Microsoft.Web.WebView2.Core.WebView2RuntimeNotFoundException ||
                       ex is Microsoft.Web.WebView2.Core.WebView2RuntimeNotFoundException) {
                        if(MessageBox.Show(this,"从暗黑核导入需要 Microsoft Edge WebView2 运行时。\n要打开微软官方下载页吗？安装后请重新启动参考窗。",
                            Text,MessageBoxButtons.YesNo,MessageBoxIcon.Information)==DialogResult.Yes)
                            System.Diagnostics.Process.Start("https://developer.microsoft.com/microsoft-edge/webview2/#download-section");
                    } else MessageBox.Show(this,ex.Message,Text);
                }
            } finally {
                loading=false;
                if(!IsDisposed) {
                    history.Enabled=import.Enabled=link.Enabled=variants.Enabled=true;
                    import.Text="导入";
                }
            }
        }
    }
    public void DisplayPlan(Catalog list,string url) {
        baseUrl=Planner.Address(url).Split('&')[0];
        catalog=list;variants.Items.Clear();
        for(int i=0;i<list.variants.Length;i++) {
            var p=list.variants[i];
            variants.Items.Add((i+1)+"  "+p.title+(p.error==null?"":"（无可用盘面）"));
        }
        title.Text=String.IsNullOrWhiteSpace(list.buildTitle)?"BD "+baseUrl.Split('=')[1]:list.buildTitle;
        variants.SelectedIndex=list.selected;
    }
    public void CheckVariants() {
        for(int i=0;i<catalog.variants.Length;i++) {
            variants.SelectedIndex=i;
            var p=catalog.variants[i];
            if(boards.Items.Count!=p.boards.Length || map.Plan!=(p.error==null?p:null)
                || link.Text!=baseUrl+"&var="+(i+1))throw new Exception("方案切换异常");
            if(map.Plan!=null)map.CheckBounds();
        }
        variants.SelectedIndex=catalog.selected;
        map.Fit();
        Console.WriteLine("Verified {0} selections and pan limits",catalog.variants.Length);
        ShowGear(true);
        for(int i=0;i<catalog.variants.Length;i++) {
            variants.SelectedIndex=i;
            if(gear.Current!=catalog.variants[i])throw new Exception("装备切换异常");
        }
        variants.SelectedIndex=catalog.selected;
        ShowGear(false);
        Console.WriteLine("Verified {0} equipment selections",catalog.variants.Length);
    }
    public void ShowGear(bool show,bool onlyMaster=false) {
        Stop();
        showingGear=show;
        switchPage.Text=show?"巅峰盘":"装备";
        map.Visible=bottom.Visible=boards.Visible=overview.Visible=!show;
        filter.Visible=summary.Visible=gear.Visible=gearFooter.Visible=show;
        if(!show) {
            gear.Display(null,false);
            return;
        }
        if(onlyMaster)filter.Checked=true;
        RefreshGear();
        gear.Focus();
    }
    void RefreshGear() {
        var plan=variants.SelectedIndex<0?null:catalog.variants[variants.SelectedIndex];
        summary.Text=gear.Display(plan,filter.Checked);
    }
    void SelectVariant() {
        int i=variants.SelectedIndex;
        if(i<0)return;
        Stop();pitch=0;
        link.Text=baseUrl+"&var="+(i+1);
        var p=catalog.variants[i];
        if(showingGear)RefreshGear();
        map.Plan=p.error==null?p:null;
        boards.DataSource=p.boards;
        map.Fit();map.Invalidate();
        status.Text=p.error??"游戏放右侧，露出红色盘框，按 F8 自动跟随";
    }
    void CenterBoard() {Stop();map.Center(boards.SelectedItem as Board);}
    void Calibrate() {
        if(calibrating || loading || map.Plan==null || !Visible)return;
        Stop();calibrating=true;
        try {
            using(var pick=new Calibration(Screen.FromControl(this).WorkingArea,Right)) {
                if(pick.ShowDialog(this)!=DialogResult.OK)return;
                region=pick.CaptureArea;pitch=pick.Pitch;
                status.Text="每格 "+pitch+" px，拖动参考盘对齐后按 F8";
            }
        } finally {calibrating=false;}
    }
    void Stop() {
        tick.Stop();
        if(tracker==null && auto==null)return;
        if(auto!=null){auto.Dispose();auto=null;}
        if(tracker!=null){tracker.Dispose();tracker=null;}
        follow.Text="跟随 F8";pitch=0;
        status.Text="已暂停，F8 自动跟随，F7 手动校准";
    }
    void Toggle() {
        if(tick.Enabled){Stop();return;}
        if(loading || calibrating || !Visible || map.Plan==null)return;
        if(pitch==0) {
            try {auto=new AutoFollow(Screen.FromControl(this).WorkingArea,Right,map.Plan);}
            catch(Exception ex){status.Text=ex.Message;return;}
            misses=0;tick.Interval=70;
            map.Center(boards.SelectedItem as Board);
            status.Text="正在定位红色盘框和节点…";
        } else {
            tracker=new Motion(region.Width,region.Height);tick.Interval=40;
            status.Text="手动跟随中  ·  每格 "+pitch+" px  ·  F8 暂停";
        }
        follow.Text="暂停 F8";
        tick.Start();
    }
    void Track() {
        if(Bounds.IntersectsWith(auto==null?region:auto.Area)) {Stop();status.Text="参考窗遮挡识别区，请按 F8 重新定位";return;}
        try {
            if(auto!=null) {
                var hit=auto.Capture();
                if(hit==null) {
                    if(++misses==5)status.Text="等待匹配，请露出完整盘框，或按 F7 手动校准";
                    if(misses>=150){Stop();status.Text="未匹配，确认方案和盘面方向，F7 可手动校准";}
                    return;
                }
                misses=0;
                boards.SelectedItem=hit.Board;
                map.Locate(hit.Board,hit.X,hit.Y);
                status.Text="自动跟随  ·  "+hit.Board.name+"  ·  F8 暂停";
                return;
            }
            Point? d=tracker.Capture(region.Location);
            if(!d.HasValue){Stop();status.Text="手动跟随失配，F7 重校或 F8 自动跟随";return;}
            if(!d.Value.IsEmpty)map.Shift(d.Value.X/(float)pitch,d.Value.Y/(float)pitch);
        } catch(Exception) {Stop();status.Text="截屏失败，请按 F7 重新选择区域";}
    }
    void LockPanel(bool value) {
        if(value==locked)return;
        locked=value;
        if(value)Opacity=.92;
        int style=GetStyle(Handle,-20);
        SetStyle(Handle,-20,value ? style|0x80020 : style & ~0x20);
        if(!value)Opacity=1;
        keys.Text=value?"鼠标穿透已开  ·  按 F9 解锁":keyInfo;
    }
    protected override void WndProc(ref Message m) {
        if(m.Msg==0x312 && !loading && !calibrating) {
            switch(m.WParam.ToInt32()) {
                case 700: if(Visible){Stop();LockPanel(false);Hide();}else Show(); break;
                case 701: if(!showingGear)Calibrate();break;
                case 702: if(!showingGear)Toggle();break;
                case 703: if(Visible && enabled[3])LockPanel(!locked);break;
                case 704: if(!showingGear)CenterBoard();break;
            }
        }
        base.WndProc(ref m);
    }
}
