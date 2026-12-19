using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shell;
using System.Windows.Interop;
using System.Windows.Threading;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;
using Forms=System.Windows.Forms;

partial class Desk {
    sealed class ClipView {
        public bool Compact;
        public int Filter,Index,Count=24;
        public TextBox Search=Input("");
        public TextBlock Status=Text("",12,muted);
        public StackPanel Tabs=Stack(true),Rows=Stack(),Side=Stack();
        public ScrollViewer Scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        public List<ClipRecord> Matches=new List<ClipRecord>();
        public ClipRecord Selected {get{return Index<0||Index>=Matches.Count?null:Matches[Index];}}
        public List<Border> Cards=new List<Border>();
    }
    static string Summary(ClipRecord c){
        var time=c.When.ToLocalTime();
        return c.TypeName+"  ·  "+(time.Date==DateTime.Today?time.ToString("HH:mm"):time.ToString("M/d HH:mm"))+
            (c.App==""?"":"  ·  "+c.App);
    }
    void RefreshClips(){
        if(page==6&&center!=null)RenderList(center);
        if(picker!=null&&picker.IsVisible)RenderList(pickerView);
        UpdateTrayLabels();
    }
    Border Chip(string caption,Action fn,bool dark=false){
        return Btn(Text(caption,13,dark?white:blue,true),fn,dark?blue:sky,15,10);
    }
    Border ClipHeader(){
        var b=Btn(Text("记录与隐私",14,blue,true),ClipOptions,sky,18,11);
        return b;
    }
    void RenderSide(ClipView v){
        var side=v.Side;side.Children.Clear();
        var box=Stack();
        var dot=Stack(true);Add(dot,Dot(clips.Enabled?"#27A269":"#8E9C91"));
        Add(dot,Text(clips.Enabled?"  正在记录":"  记录已暂停",16,ink,true));
        Add(box,dot);
        var desc=Text(clips.Enabled?"文字、图片和文件路径保存在本机。":"开启后从下一次复制开始，历史记录仅保存在本机。",13,muted);
        desc.TextWrapping=TextWrapping.Wrap;desc.LineHeight=21;Add(box,desc,8);
        var toggle=Chip(clips.Enabled?"暂停记录":"开启记录",ToggleRecording,true);toggle.HorizontalAlignment=H.Left;Add(box,toggle,15);
        Add(side,Box(box,sky,20,23));
        var info=Stack();Add(info,Text("本地历史",15,ink,true));
        Add(info,Text(clips.Items.Count+" 条记录    "+clips.Items.Count(x=>x.Star)+" 条收藏",13,muted),7);
        Add(info,Text("保留 "+clips.Days+" 天  ·  收藏不自动清理",12,muted),6);
        var clear=Btn(Text("清除未收藏记录",13,danger),()=>Erase(false),"#FBE6E1",14,8);clear.HorizontalAlignment=H.Left;
        Add(info,clear,15);Add(side,Box(info,"#EDF1E7",19,23),12);
    }
    static bool Match(ClipRecord c,int filter,string text){
        return (filter==0||filter==c.Kind||(filter==4&&c.Star))&&
            (text.Length==0||c.Value.IndexOf(text,StringComparison.OrdinalIgnoreCase)>=0||
             c.App.IndexOf(text,StringComparison.OrdinalIgnoreCase)>=0||c.Label.IndexOf(text,StringComparison.OrdinalIgnoreCase)>=0);
    }
    void SelectClip(ClipView v,int index){
        if(v.Matches.Count==0)return;
        v.Index=Math.Min(Math.Max(0,index),v.Matches.Count-1);
        if(v.Index>=v.Cards.Count){v.Count=v.Index+24;RenderList(v);}
        for(int i=0;i<v.Cards.Count;i++){
            v.Cards[i].Background=B(i==v.Index?"#E2F2D9":white);
            v.Cards[i].BorderBrush=B(i==v.Index?"#A9CE99":line);
        }
        v.Cards[v.Index].BringIntoView();
    }
    void RunClip(ClipView v,ClipRecord c){
        if(c==null||!clips.Items.Contains(c))return;
        if(v.Compact){
            var target=pasteTarget;picker.Hide();StartPaste(c,target);
        }else if(CopyRecord(c))v.Status.Text="已复制   ·   按 Ctrl + V 粘贴";
    }
    void FavoriteClip(ClipRecord c){
        try{clips.Favorite(c);RefreshClips();}catch{ClipProblem();}
    }
    void RemoveClip(ClipRecord c){
        try{clips.Remove(c);RefreshClips();}catch{ClipProblem();}
    }
    static TextBlock Paragraph(string value){
        var t=Text(value,14,ink);t.TextWrapping=TextWrapping.Wrap;t.LineHeight=22;return t;
    }
    FrameworkElement ClipTipView(ClipRecord c){
        if(c.Kind==ClipRecord.Picture)return new Image{Source=c.Image(),MaxWidth=370,MaxHeight=270};
        var t=Paragraph(c.Value.Substring(0,Math.Min(c.Value.Length,1200)));t.MaxWidth=370;t.MaxHeight=240;return t;
    }
    Border ClipRow(ClipView v,ClipRecord c,int index){
        bool photo=c.Kind==2,files=c.Kind==3;
        var badge=Box(photo?(UIElement)new Image{Source=c.Image(true),Width=43,Height=43,Stretch=Stretch.Uniform}:
            Icon(files?"E8B7":"E8D2",19,files?"#845A19":blue),photo?"#D6F0F1":files?"#FFF0CB":"#E2F1DB",0,14);
        badge.Height=badge.Width=42;badge.HorizontalAlignment=H.Left;
        var text=Stack();Add(text,Text(c.Label,14,ink,true));Add(text,Text(Summary(c),12,muted),4);
        text.VerticalAlignment=V.Center;
        var copy=Btn(Row(badge,text,54),()=>RunClip(v,c),"Transparent",6,6,liftOnly:!v.Compact);
        copy.ToolTip=new ToolTip{Content=Text("预览"),Background=B("#F8FBF2"),BorderBrush=B(line),Padding=T(14,12)};
        copy.ToolTipOpening+=delegate{((ToolTip)copy.ToolTip).Content=ClipTipView(c);};
        copy.ToolTipClosing+=delegate{((ToolTip)copy.ToolTip).Content=Text("预览");};
        var actions=Stack(true);actions.VerticalAlignment=V.Center;
        Add(actions,Btn(Icon(c.Star?"E735":"E734",17,c.Star?"#B77700":muted),()=>FavoriteClip(c),"Transparent",7,8,c.Star?"取消收藏":"收藏"));
        if(!v.Compact){
            Add(actions,Tool("E70B","转为便签",()=>MakeFromClip(c,false)));
            Add(actions,Tool("E9D5","转为今日待办",()=>MakeFromClip(c,true)));
            if(photo)Add(actions,Tool("E718","图片悬浮",()=>FloatPicture(c)));
        }
        Add(actions,Tool("E712","更多操作",()=>ClipMenu(v,c,actions)));
        var card=Box(Row(copy,actions),index==v.Index?"#E2F2D9":white,5,17,index==v.Index?"#A9CE99":line);
        card.MouseRightButtonUp+=delegate(object o,MouseButtonEventArgs e){e.Handled=true;ClipMenu(v,c,card);};
        return card;
    }
    void RenderList(ClipView v){
        var selected=v.Selected;
        string query=v.Search.Text.Trim();
        v.Matches=clips.Items.Where(c=>Match(c,v.Filter,query)).OrderByDescending(c=>c.Star).ToList();
        v.Index=selected==null?0:Math.Max(0,v.Matches.IndexOf(selected));
        v.Tabs.Children.Clear();v.Rows.Children.Clear();v.Cards.Clear();
        int i=0;
        foreach(var caption in new[]{"全部","文字","图片","文件","收藏"}){
            int id=i++;bool on=v.Filter==id;
            var tab=Btn(Text(caption,13,on?white:muted,on),()=>{
                v.Filter=id;v.Count=24;v.Matches.Clear();RenderList(v);v.Scroll.ScrollToTop();v.Search.Focus();
            },on?blue:"Transparent",v.Compact?13:17,8);
            v.Tabs.Children.Add(tab);
        }
        v.Status.Text=clips.Warning!=""?clips.Warning:
            v.Compact?(!clips.Enabled?"已暂停记录":"↑ ↓ 选择    Enter 粘贴    Esc 关闭"):
            v.Matches.Count+" 条   ·   点击复制，右键查看更多操作";
        if(!v.Compact)RenderSide(v);
        if(v.Matches.Count==0){
            var empty=Stack();empty.HorizontalAlignment=H.Center;Add(empty,Icon("E8C8",34),18);
            var title=Text(query!=""?"没有匹配的记录":!clips.Enabled?"开启后，试着复制一段文字":v.Filter==4?"点击星标收藏常用内容":"这里还没有记录",15,ink,true);
            title.HorizontalAlignment=H.Center;Add(empty,title,14);
            if(!clips.Enabled&&v.Compact){
                var enable=Chip("开启记录",ToggleRecording,true);enable.HorizontalAlignment=H.Center;Add(empty,enable,15);
                var info=Text("仅记录开启后复制的内容，历史保存在本机",12,muted);
                info.HorizontalAlignment=H.Center;Add(empty,info,12);
            }
            Add(v.Rows,empty,18);return;
        }
        foreach(var item in v.Matches.Take(v.Count)){
            var card=ClipRow(v,item,v.Cards.Count);v.Cards.Add(card);Add(v.Rows,card,6);
        }
        if(v.Count<v.Matches.Count)Add(v.Rows,Chip("加载更多",()=>{v.Count+=24;RenderList(v);}),9);
    }
    FrameworkElement ClipPanel(ClipView v){
        var panel=new DockPanel();
        var top=Stack();DockPanel.SetDock(top,Dock.Top);panel.Children.Add(top);
        var hint=Text("搜索文字、文件路径或来源应用",13,"#758270");hint.Margin=T(6,0);hint.IsHitTestVisible=false;
        v.Search.Background=Brushes.Transparent;v.Search.BorderThickness=new Thickness(0);v.Search.Padding=T(4,6);
        var input=new Grid();input.Children.Add(v.Search);input.Children.Add(hint);
        var clear=Tool("E8BB","清除搜索",()=>{v.Search.Clear();v.Search.Focus();});
        clear.Visibility=Visibility.Hidden;
        var search=Box(Row(Row(Icon("E721",16,muted),input,30),clear),white,5,19,line);
        Add(top,search);Add(top,v.Tabs,11);
        v.Search.TextChanged+=delegate{
            bool blank=v.Search.Text.Length==0;hint.Visibility=blank?Visibility.Visible:Visibility.Hidden;
            clear.Visibility=blank?Visibility.Hidden:Visibility.Visible;v.Count=24;v.Matches.Clear();RenderList(v);v.Scroll.ScrollToTop();
        };
        if(!v.Compact)Add(top,v.Status,10);
        else {var bottom=Box(v.Status,"Transparent",8);DockPanel.SetDock(bottom,Dock.Bottom);panel.Children.Add(bottom);}
        v.Scroll.Content=v.Rows;v.Scroll.Margin=new Thickness(0,5,0,0);panel.Children.Add(v.Scroll);
        RenderList(v);
        if(v.Compact)return panel;
        var shell=Box(panel,"#EEF3E9",17,24);shell.Margin=new Thickness(0,0,16,0);
        var main=Row(shell,v.Side);main.ColumnDefinitions[1].Width=new GridLength(253);return main;
    }
    void ClipKeys(ClipView v,KeyEventArgs e){
        if(e.Key==Key.Escape){
            if(v.Compact)picker.Hide();else v.Search.Clear();e.Handled=true;
        }else if(e.Key==Key.Down||e.Key==Key.Up){
            SelectClip(v,v.Index+(e.Key==Key.Down?1:-1));e.Handled=true;
        }else if(e.Key==Key.Enter){
            e.Handled=true;if(!e.IsRepeat)RunClip(v,v.Selected);
        }
    }
    void ShowCenter(){
        center=new ClipView();
        var panel=ClipPanel(center);
        center.Search.PreviewKeyDown+=delegate(object o,KeyEventArgs e){ClipKeys(center,e);};
        var frame=new ScrollViewer{Content=panel,Padding=new Thickness(30,3,30,22),VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
        Present(frame);
    }

    bool clipChild;
    void OpenPicker(IntPtr target){
        if(stopping||clipChild)return;
        if(picker!=null&&picker.IsVisible){picker.Hide();return;}
        pasteTarget=target;
        if(picker==null){
            pickerView=new ClipView{Compact=true};
            picker=new Window{Title="晴序 · 剪贴板",Topmost=true,ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize,FontFamily=FontFamily,UseLayoutRounding=true};
            var actions=Stack(true);
            Add(actions,WindowKey("E713","打开剪贴板中心",()=>{picker.Hide();Reveal();Go(6);}));
            Add(actions,WindowKey("E8BB","关闭",picker.Hide));
            var head=Row(Text("剪贴板",21,ink,true),actions);head.Margin=new Thickness(3,0,0,12);
            var dock=new DockPanel();DockPanel.SetDock(head,Dock.Top);dock.Children.Add(head);
            dock.Children.Add(ClipPanel(pickerView));
            Chrome(picker,Surface(Box(dock,"#F8FBF2",16,0)),false);
            picker.Deactivated+=delegate{if(!clipChild&&!stopping)picker.Hide();};
            picker.Closing+=delegate(object o,System.ComponentModel.CancelEventArgs e){if(!stopping){e.Cancel=true;picker.Hide();}};
            picker.PreviewKeyDown+=delegate(object o,KeyEventArgs e){ClipKeys(pickerView,e);};
        }
        pickerView.Search.Clear();pickerView.Filter=0;pickerView.Count=24;pickerView.Matches.Clear();
        RenderList(pickerView);pickerView.Scroll.ScrollToTop();
        var p=Forms.Cursor.Position;var area=Forms.Screen.FromPoint(p).WorkingArea;
        var helper=new WindowInteropHelper(picker);helper.EnsureHandle();
        var matrix=HwndSource.FromHwnd(helper.Handle).CompositionTarget.TransformFromDevice;
        var pt=matrix.Transform(new Point(p.X,p.Y));var min=matrix.Transform(new Point(area.Left,area.Top));var max=matrix.Transform(new Point(area.Right,area.Bottom));
        picker.Width=Math.Min(434,max.X-min.X-12);picker.Height=Math.Min(578,max.Y-min.Y-12);
        picker.Left=Math.Max(min.X+6,Math.Min(pt.X+8,max.X-picker.Width-6));
        picker.Top=Math.Max(min.Y+6,Math.Min(pt.Y+8,max.Y-picker.Height-6));
        picker.Show();picker.Activate();pickerView.Search.Focus();
        if(Motion)picker.BeginAnimation(OpacityProperty,new DoubleAnimation(.5,1,Ms(140)));
    }
    void ClipMenu(ClipView view,ClipRecord c,FrameworkElement anchor){
        var menu=new ContextMenu{FontFamily=FontFamily,Background=B("#F8FBF2"),BorderBrush=B(line),Padding=new Thickness(5)};
        Action<string,Action> entry=(name,run)=>{
            var item=new MenuItem{Header=name,Padding=T(10,7),Foreground=B(ink)};
            item.Click+=delegate{
                if(view.Compact)picker.Hide();
                Dispatcher.BeginInvoke(run);
            };
            menu.Items.Add(item);
        };
        entry("复制到剪贴板",()=>{if(CopyRecord(c))ClipTip("已复制");});
        entry(c.Star?"取消收藏":"收藏",()=>FavoriteClip(c));
        if(c.Kind==1)entry("编辑文字",()=>EditTextClip(c));
        if(c.Kind==2)entry("悬浮图片",()=>FloatPicture(c));
        entry("转为便签",()=>MakeFromClip(c,false));
        entry("转为今日待办",()=>MakeFromClip(c,true));
        if(c.Kind==1&&Valid(c.Value.Trim(),false))entry("添加到常用网站",()=>{
            var url=c.Value.Trim();
            if(!data.Any(x=>x.Kind==4&&x.Target==url)){data.Insert(0,new Entry{Kind=4,Name=new Uri(url).Host,Target=url});Save();}
            Reveal();Go(4);
        });
        if(c.Kind==3){
            entry("复制文件路径",()=>CopyRecord(new ClipRecord{Kind=1,Value=c.Value.Replace("\n",Environment.NewLine)}));
            if(c.Paths.Any(x=>Valid(x,true)))entry("添加到快捷启动",()=>{ImportPrograms(c.Paths);Reveal();});
        }
        entry("删除记录",()=>RemoveClip(c));
        if(view.Compact)clipChild=true;
        menu.Closed+=delegate{clipChild=false;if(view.Compact&&!picker.IsActive)picker.Hide();};
        menu.PlacementTarget=anchor;menu.Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        menu.IsOpen=true;
    }
    void MakeFromClip(ClipRecord c,bool task){
        var e=new Entry{Kind=5,Note=new NoteData{ColorIndex=data.Count(x=>x.Note!=null)%paper.Length},Details=c.Value};
        if(c.Kind==2){
            e.Name="图片 · "+c.When.ToLocalTime().ToString("M月d日 HH:mm");
            try{AddPicture(e,c.Image());}catch{ClipTip("无法保存便签图片");return;}
        }else if(c.Kind==3)e.Name=c.Label;
        if(!task||c.Kind==2)data.Insert(0,e);
        if(!task){ShowNote(e);return;}
        if(c.Kind==2)ConvertNote(e);
        else{
            var name=NoteName(e);
            data.Insert(0,new Entry{Kind=1,Name=name,Details=name==e.Details?"":e.Details,Date=DateTime.Today.ToString("yyyy-MM-dd")});
            Save();
        }
        day=DateTime.Today;Go(1);Reveal();
    }
    void FloatPicture(ClipRecord c){
        var img=c.Image();var area=SystemParameters.WorkArea;
        double width=Math.Max(225,Math.Min(area.Width*.55,img.PixelWidth+22.0));
        double height=Math.Max(160,Math.Min(area.Height*.7,58+(width-22)*img.PixelHeight/img.PixelWidth));
        var w=new Window{Title="晴序 · 悬浮图片",Width=width,Height=height,MinWidth=180,MinHeight=125,Topmost=true,FontFamily=FontFamily,WindowStartupLocation=WindowStartupLocation.CenterScreen};
        var tools=Stack(true);Add(tools,WindowKey("E8C8","复制图片",()=>CopyRecord(c)));
        Add(tools,WindowKey("E8BB","关闭",w.Close));
        var dock=new DockPanel();
        var title=Row(Text("  悬浮图片",13,ink,true),tools);
        DockPanel.SetDock(title,Dock.Top);dock.Children.Add(title);
        dock.Children.Add(new Image{Source=img,Stretch=Stretch.Uniform});
        Chrome(w,Surface(Box(dock,"#F8FBF2",9,0)),false);
        WindowChrome.GetWindowChrome(w).CaptionHeight=40;WindowChrome.GetWindowChrome(w).ResizeBorderThickness=new Thickness(5);
        w.KeyDown+=delegate(object o,KeyEventArgs e){if(e.Key==Key.Escape)w.Close();};w.Show();
    }
    Window ClipDialog(string title,StackPanel s){
        var w=new Window{Title=title,Owner=IsVisible?this:null,FontFamily=FontFamily,Width=490,SizeToContent=SizeToContent.Height,
            ResizeMode=ResizeMode.NoResize,WindowStartupLocation=IsVisible?WindowStartupLocation.CenterOwner:WindowStartupLocation.CenterScreen};
        Add(s,Row(Text(title,21,ink,true),WindowKey("E8BB","关闭",w.Close)));
        Chrome(w,Surface(Box(s,"#F8FBF2",23,0)),false);
        w.PreviewKeyDown+=delegate(object o,KeyEventArgs e){if(e.Key==Key.Escape)w.Close();};
        return w;
    }
    void EditTextClip(ClipRecord c){
        var s=Stack();var w=ClipDialog("编辑文字",s);var input=Input(c.Value);
        var field=Field(input,"输入文字",true);input.Height=180;Add(s,field,18);
        var err=Text("",13,danger);Add(s,err,10);
        var buttons=Stack(true);buttons.HorizontalAlignment=H.Right;
        Add(buttons,Btn(Text("取消",14,muted),w.Close,"Transparent",15,9));
        Add(buttons,Chip("保存",()=>{
            if(ClipStore.Sensitive(input.Text)){err.Text="内容为空、过长或疑似敏感信息";return;}
            if(!clips.Items.Contains(c)){w.Close();return;}
            try{
                if(c.Value!=input.Text){
                    var updated=new ClipRecord{Kind=1,Value=input.Text,Star=c.Star,App="晴序"};
                    clips.Put(updated);
                    clips.Remove(c);
                }
                RefreshClips();w.Close();
            }catch{err.Text="保存失败，请检查存储空间";}
        },true));Add(s,buttons,15);w.ShowDialog();
    }
    void Erase(bool all){
        if(!ConfirmRemoval(this,"清理剪贴板历史？",all?"全部记录（包括收藏）":"所有未收藏的记录","只清理晴序的历史，不会删除原始文件、便签或待办。","清除"))return;
        try{foreach(var c in clips.Items.Where(x=>all||!x.Star).ToArray())clips.Remove(c);RefreshClips();}
        catch{ClipProblem();}
    }
    void ClipOptions(){
        var s=Stack();var w=ClipDialog("记录与隐私",s);
        var summary=Paragraph("仅在开启后记录新复制的内容，使用当前 Windows 账户加密保存在本机。暂停后不再读取新内容，已有历史仍可使用。");
        Add(s,Box(summary,sky,14,16),13);
        Add(s,Text("排除应用",15,ink,true),16);
        Add(s,Text("填写进程名，用逗号分隔。例如 KeePass、WeChat.exe",12,muted),5);
        var apps=Input(clips.Exclude);var field=Field(apps,"用逗号分隔进程名",true);apps.Height=52;Add(s,field,8);
        var limits=Stack(true);
        Func<string,int,TextBox> limit=(caption,value)=>{
            var group=Stack();group.Width=135;group.Margin=new Thickness(0,0,14,0);
            Add(group,Text(caption,13,ink,true));var input=Input(value.ToString());Add(group,input,6);
            limits.Children.Add(group);return input;
        };
        var days=limit("保留天数",clips.Days);var count=limit("最多条数",clips.Limit);var cap=limit("容量上限 (MB)",clips.Capacity);
        Add(s,limits,17);
        var hint=Paragraph("收藏不自动清理。单条图片上限 8 MB，文件仅存路径。会跳过部分验证码和敏感标记，复制私密内容前请先暂停。");
        hint.FontSize=13;hint.Foreground=B(muted);Add(s,hint,12);
        var error=Text("",12,danger);Add(s,error,5);
        var buttons=Stack(true);Add(buttons,Btn(Text("取消",14,muted),w.Close,"Transparent",16,8));
        Add(buttons,Chip("保存",()=>{
            int a,b,d;
            if(!int.TryParse(days.Text,out a)||a<1||a>365||!int.TryParse(count.Text,out b)||b<1||b>2000||!int.TryParse(cap.Text,out d)||d<8||d>1024){
                error.Text="请输入 1–365 天、1–2000 条、8–1024 MB";return;
            }
            if((a<clips.Days||b<clips.Limit||d<clips.Capacity)&&!ConfirmRemoval(w,"缩小保存范围？","清除超出新上限的未收藏记录","更改将立即生效，已清除的记录无法恢复。","应用"))return;
            try{
                clips.Days=a;clips.Limit=b;clips.Capacity=d;clips.Exclude=apps.Text;
                clips.Options();clips.Trim();clips.Warning="";RefreshClips();w.Close();
            }catch{error.Text="保存失败，请检查目录权限";}
        },true));
        var clear=Btn(Text("清除全部历史",13,danger),()=>{w.Close();Erase(true);});clear.HorizontalAlignment=H.Left;
        Add(s,Row(clear,buttons),8);w.ShowDialog();
    }
}
