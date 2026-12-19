using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;

public class NoteData {
    public string Id=Guid.NewGuid().ToString("N");
    public int ColorIndex;
    public bool Pinned,Floating;
    public DateTime Updated=DateTime.Now;
    public double X=double.NaN,Y=double.NaN,W=406,H=448;
    public List<string> Pictures=new List<string>();
}

partial class Desk {
    readonly string[] paper={"#DBEFD5","#FFF1BD","#CAEEF1","#FCE0D8","#E9E0FA","#F7E5EF"};
    readonly string[] shades={"薄荷","奶黄","浅青","杏桃","丁香","樱粉"};
    readonly Dictionary<Entry,Window> windows=new Dictionary<Entry,Window>();
    string PictureDir{get{return Path.Combine(Path.GetDirectoryName(file),"NoteImages");}}
    static string NoteName(Entry e){
        if(!string.IsNullOrWhiteSpace(e.Name))return e.Name.Trim();
        string first=e.Details.Trim().Split('\n','\r')[0];
        if(first.Length>0)return first.Length>32?first.Substring(0,char.IsHighSurrogate(first[31])?31:32)+"…":first;
        return e.Note.Pictures.Count==0?"未命名便签":"图片便签";
    }
    static BitmapSource ReadPicture(string path,int width){
        using(var f=File.OpenRead(path)){
            var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;
            b.StreamSource=f;b.DecodePixelWidth=width;b.EndInit();b.Freeze();return b;
        }
    }
    string AddPicture(Entry e,BitmapSource bitmap){
        Directory.CreateDirectory(PictureDir);
        string name=Guid.NewGuid().ToString("N")+".png";
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
        using(var f=new FileStream(Path.Combine(PictureDir,name),FileMode.CreateNew))png.Save(f);
        e.Note.Pictures.Add(name);return name;
    }
    string PictureFile(string name){
        Guid id;
        if(name==null||name.Length!=36||!name.EndsWith(".png")||!Guid.TryParseExact(name.Substring(0,32),"N",out id))throw new InvalidDataException();
        return Path.Combine(PictureDir,name);
    }
    FrameworkElement Thumb(string name,double height){
        try{
            var i=new Image{Source=ReadPicture(PictureFile(name),360),Height=height,Stretch=Stretch.Uniform,HorizontalAlignment=H.Left};
            i.SizeChanged+=delegate{i.Clip=new RectangleGeometry(new Rect(i.RenderSize),12,12);};return i;
        }catch{return Text("图片不可用",12,muted);}
    }
    void PreviewImage(Window owner,string name){
        try{
            var img=new Image{Source=ReadPicture(PictureFile(name),0),Stretch=Stretch.Uniform};
            var v=new Window{Owner=owner,Title="查看便签图片",Width=Math.Min(820,SystemParameters.WorkArea.Width*.8),Height=Math.Min(620,SystemParameters.WorkArea.Height*.8),WindowStartupLocation=WindowStartupLocation.CenterOwner};
            var dock=new DockPanel();var head=Row(Text("图片预览",18,ink,true),WindowKey("E8BB","关闭",v.Close));
            DockPanel.SetDock(head,Dock.Top);dock.Children.Add(head);dock.Children.Add(img);
            Chrome(v,Surface(Box(dock,"#F8FBF2",18,20)),false);
            v.PreviewKeyDown+=delegate(object o,KeyEventArgs e){if(e.Key==Key.Escape)v.Close();};v.ShowDialog();
        }catch(Exception ex){MessageBox.Show(owner,ex.Message,"无法打开图片");}
    }
    void RedrawNotes(){if(page==5&&!stopping)Draw();}
    void RestoreNotes(){
        foreach(var e in data.Where(x=>x.Note!=null&&x.Note.Floating).ToList())ShowNote(e);
    }
    void NewNote(){
        var e=new Entry{Kind=5,Note=new NoteData{ColorIndex=data.Count(x=>x.Note!=null)%paper.Length}};
        data.Insert(0,e);ShowNote(e);
    }
    Entry Linked(Entry note){return data.FirstOrDefault(x=>x.Kind==1&&x.SourceNote==note.Note.Id);}
    Entry ConvertNote(Entry e){
        var task=Linked(e);
        if(task!=null)return task;
        task=new Entry{Kind=1,Name=NoteName(e),Details=e.Details,Date=DateTime.Today.ToString("yyyy-MM-dd"),SourceNote=e.Note.Id};
        data.Insert(0,task);Save();return task;
    }
    void ToTask(Entry e){
        var task=ConvertNote(e);day=DateTime.Parse(task.Date);
        Go(2);Reveal();
    }
    static Border Tool(string glyph,string label,Action click,string bg="Transparent"){
        var b=Btn(Icon(glyph,16,ink),click,bg,9,8,label);
        System.Windows.Automation.AutomationProperties.SetName(b,label);return b;
    }
    void DeleteNote(Entry e,Window owner){
        string msg=(e.Note.Pictures.Count==0?"这张便签":"这张便签和 "+e.Note.Pictures.Count+" 张附图")+"将被永久删除。"+(Linked(e)==null?"":"关联待办保留。");
        if(!ConfirmRemoval(owner,"删除便签？",NoteName(e),msg))return;
        int index=data.IndexOf(e);if(index<0)return;
        data.RemoveAt(index);
        if(!Save()){data.Insert(index,e);return;}
        Window open;if(windows.TryGetValue(e,out open))open.Close();
        foreach(string image in e.Note.Pictures)try{File.Delete(PictureFile(image));}catch{}
        Draw();
    }
    Border NotesBoard(){
        var notes=data.Where(x=>x.Note!=null).OrderByDescending(x=>x.Note.Pinned).ThenByDescending(x=>x.Note.Updated).ToList();
        if(notes.Count==0){
            var blank=Stack();blank.HorizontalAlignment=H.Center;
            Add(blank,Icon("E70B",40));var title=Text("随手记下第一个想法",19,ink,true);title.TextAlignment=TextAlignment.Center;Add(blank,title,20);
            Add(blank,Text("支持粘贴图片、桌面置顶和一键转待办",14,muted),10);
            var create=Primary("新建便签",NewNote);create.HorizontalAlignment=H.Center;Add(blank,create,24);
            return Box(blank,"#ECF3E7",65,28);
        }
        var panel=Stack();
        var board=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};
        board.SizeChanged+=delegate{int n=Math.Max(1,Math.Min(5,(int)(board.ActualWidth/286)));if(board.Columns!=n)board.Columns=n;};
        foreach(var e in notes){
            var note=e.Note;
            var block=Stack();
            var pin=Tool(note.Pinned?"E77A":"E718",note.Pinned?"取消置顶":"置顶并悬浮",()=>{
                if(!note.Pinned){note.Pinned=true;ShowNote(e);}
                else{note.Pinned=false;Window w;if(windows.TryGetValue(e,out w))w.Topmost=false;}
                Save();RedrawNotes();
            },note.Pinned?"#BDFFFFFF":"Transparent");
            var status=Text((note.Pinned?"已置顶   ":windows.ContainsKey(e)?"悬浮中   ":"")+note.Updated.ToString("M月d日  HH:mm"),12,muted);
            Add(block,Row(status,pin));
            var body=Stack();body.Height=134;
            Add(body,Text(NoteName(e),18,ink,true),3);
            if(!string.IsNullOrWhiteSpace(e.Details)&&e.Name.Trim().Length>0){
                var preview=Text(e.Details.Trim(),14,muted);preview.TextWrapping=TextWrapping.Wrap;preview.MaxHeight=note.Pictures.Count>0?23:86;Add(body,preview,7);
            }
            if(note.Pictures.Count>0){
                var clips=Stack(true);
                foreach(var name in note.Pictures.Take(3)){var thumb=Thumb(name,64);thumb.Width=68;clips.Children.Add(thumb);}
                if(note.Pictures.Count>3)Add(clips,Text("+"+(note.Pictures.Count-3),13,muted));
                Add(body,clips,6);
            }
            Add(block,Btn(body,()=>ShowNote(e),"Transparent",3,1,"在桌面打开便签"),4);
            var actions=Stack(true);
            Add(actions,Tool("E8A7","在桌面打开",()=>ShowNote(e)));
            Add(actions,Tool("E74D","删除便签",()=>DeleteNote(e,this)));
            var task=Btn(Text(Linked(e)==null?"转为待办":"查看待办",13,ink,true),()=>ToTask(e),"#AAFFFFFF",14,7);task.HorizontalAlignment=H.Left;
            Add(block,Row(task,actions),12);
            var card=Box(block,paper[note.ColorIndex],18,24);card.Margin=new Thickness(6);board.Children.Add(card);
        }
        Add(panel,board);return Box(panel,"Transparent",0);
    }

    void ShowNote(Entry entry){
        Window active;
        if(windows.TryGetValue(entry,out active)){
            if(active.WindowState==WindowState.Minimized)active.WindowState=WindowState.Normal;
            active.Topmost=entry.Note.Pinned;active.Activate();return;
        }
        var n=entry.Note;
        var w=new Window{Title=NoteName(entry)+" · 晴序",Width=n.W,Height=n.H,MinWidth=362,MinHeight=345,
            Topmost=n.Pinned,FontFamily=FontFamily,WindowStartupLocation=WindowStartupLocation.CenterScreen};
        if(!double.IsNaN(n.X)&&!double.IsNaN(n.Y)&&n.X>=SystemParameters.VirtualScreenLeft-200&&n.X<SystemParameters.VirtualScreenLeft+SystemParameters.VirtualScreenWidth-80&&n.Y>=SystemParameters.VirtualScreenTop&&n.Y<SystemParameters.VirtualScreenTop+SystemParameters.VirtualScreenHeight-60){
            w.WindowStartupLocation=WindowStartupLocation.Manual;w.Left=n.X;w.Top=n.Y;
        }else if(windows.Count>0){
            var area=SystemParameters.WorkArea;double delta=24*(windows.Count%6);
            w.WindowStartupLocation=WindowStartupLocation.Manual;w.Left=area.Left+(area.Width-w.Width)/2+delta;w.Top=area.Top+(area.Height-w.Height)/2+delta;
        }
        windows.Add(entry,w);n.Floating=true;
        var dock=new DockPanel();var sheet=Box(dock,paper[n.ColorIndex],0,0);sheet.Padding=T(18,14);
        var saved=Text("已保存",12,muted);
        var delay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(450)};
        Action flush=()=>{
            delay.Stop();if(stopping||!data.Contains(entry))return;
            saved.Text=Save()?"已保存":"保存失败";RedrawNotes();
        };
        delay.Tick+=delegate{flush();};
        Action changed=()=>{
            n.Updated=DateTime.Now;w.Title=NoteName(entry)+" · 晴序";saved.Text="保存中…";delay.Stop();delay.Start();
        };
        var colors=Stack(true);
        Action palette=null;
        palette=()=>{
            colors.Children.Clear();
            for(int i=0;i<paper.Length;i++){
                int pos=i;
                var chip=Btn(Icon("E73E",12,pos==n.ColorIndex?ink:"Transparent"),()=>{
                    n.ColorIndex=pos;sheet.Background=B(paper[pos]);palette();changed();
                },paper[pos],0,0,shades[pos]);
                chip.Width=chip.Height=23;chip.BorderBrush=B(pos==n.ColorIndex?blue:"#F8FFFFFF");chip.BorderThickness=new Thickness(1.5);chip.Margin=T(3,0);colors.Children.Add(chip);
            }
        };palette();
        var tools=Stack(true);var pin=Tool("E718","置顶",()=>w.Topmost=!w.Topmost,"#AAFFFFFF");
        Action pinState=()=>{
            n.Pinned=w.Topmost;pin.Child=Icon(n.Pinned?"E77A":"E718",16,ink);pin.ToolTip=n.Pinned?"取消置顶":"保持在最上方";
        };
        pinState();w.IsVisibleChanged+=delegate{pinState();};
        var pinProperty=System.ComponentModel.DependencyPropertyDescriptor.FromProperty(Window.TopmostProperty,typeof(Window));
        EventHandler pinHandler=(o,a)=>{pinState();changed();};
        pinProperty.AddValueChanged(w,pinHandler);
        Add(tools,pin);Add(tools,WindowKey("E921","最小化",()=>w.WindowState=WindowState.Minimized));Add(tools,WindowKey("E8BB","收起便签",w.Close));
        colors.VerticalAlignment=tools.VerticalAlignment=V.Center;
        WindowChrome.SetIsHitTestVisibleInChrome(colors,true);WindowChrome.SetIsHitTestVisibleInChrome(tools,true);
        var head=Row(colors,tools);DockPanel.SetDock(head,Dock.Top);dock.Children.Add(head);
        var title=Input(entry.Name);var body=Input(entry.Details);title.FontSize=21;title.FontWeight=FontWeights.Bold;
        body.FontSize=15;body.AcceptsReturn=true;body.TextWrapping=TextWrapping.Wrap;body.VerticalContentAlignment=V.Top;
        body.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        Func<TextBox,string,Grid> editor=(input,hint)=>{
            input.Background=Brushes.Transparent;input.BorderThickness=new Thickness(0);input.Padding=T(3,6);
            var g=new Grid();g.Children.Add(input);var ghost=Text(hint,input.FontSize,"#6E786C",input==title);
            ghost.IsHitTestVisible=false;ghost.VerticalAlignment=V.Top;ghost.Margin=T(5,6);
            Action update=()=>ghost.Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
            update();input.TextChanged+=delegate{update();entry.Name=title.Text;entry.Details=body.Text;changed();};g.Children.Add(ghost);return g;
        };
        var first=editor(title,"便签标题");first.Margin=new Thickness(0,9,0,2);DockPanel.SetDock(first,Dock.Top);dock.Children.Add(first);
        title.KeyDown+=delegate(object o,KeyEventArgs e){if(e.Key==Key.Enter){e.Handled=true;body.Focus();}};
        var strip=Stack(true);var gallery=new ScrollViewer{Content=strip,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,MaxHeight=110};
        Action photos=null;
        photos=()=>{
            strip.Children.Clear();gallery.Visibility=n.Pictures.Count==0?Visibility.Collapsed:Visibility.Visible;
            foreach(string name in n.Pictures){
                var tile=new Grid{Width=104,Height=82,Margin=T(4,4)};
                var thumb=Btn(Thumb(name,78),()=>PreviewImage(w,name),"Transparent",0,0,"放大查看");tile.Children.Add(thumb);
                var remove=Btn(Icon("E8BB",10,ink),()=>{
                    if(!ConfirmRemoval(w,"移除图片？",NoteName(entry),"这张图片将从便签中移除，原始文件会保留。","移除"))return;
                    n.Pictures.Remove(name);photos();changed();if(Save())try{File.Delete(PictureFile(name));}catch{}
                },white,6,6,"移除图片");
                remove.HorizontalAlignment=H.Right;remove.VerticalAlignment=V.Top;tile.Children.Add(remove);strip.Children.Add(tile);
            }
        };photos();
        Action<BitmapSource> attach=bitmap=>{if(bitmap==null)return;AddPicture(entry,bitmap);photos();changed();gallery.ScrollToRightEnd();};
        var insert=Tool("E8B9","插入图片 · 也可按 Ctrl+V 粘贴",()=>{
            var pick=new Microsoft.Win32.OpenFileDialog{Filter="图片|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tiff",Multiselect=true};
            if(pick.ShowDialog(w)==true)foreach(var path in pick.FileNames){
                try{attach(ReadPicture(path,0));}catch(Exception ex){MessageBox.Show(w,ex.Message,"无法插入图片");}
            }
        },"#AAFFFFFF");
        w.PreviewKeyDown+=delegate(object o,KeyEventArgs a){
            if(a.Key==Key.V&&Keyboard.Modifiers==ModifierKeys.Control){
                try{if(Clipboard.ContainsImage()){a.Handled=true;attach(Clipboard.GetImage());}}catch(Exception ex){MessageBox.Show(w,ex.Message,"无法粘贴图片");}
            }
            if(a.Key==Key.S&&Keyboard.Modifiers==ModifierKeys.Control){a.Handled=true;flush();}
        };
        var left=Stack(true);Add(left,insert);Add(left,Tool("E74D","删除便签",()=>DeleteNote(entry,w)));Add(left,saved);
        var convert=Text(Linked(entry)==null?"转为待办":"查看待办",13,white,true);
        var go=Btn(convert,()=>{flush();ToTask(entry);convert.Text="查看待办";},blue,16,9);
        w.Activated+=delegate{convert.Text=Linked(entry)==null?"转为待办":"查看待办";};
        var footer=Row(left,go);footer.Margin=new Thickness(0,12,0,2);DockPanel.SetDock(footer,Dock.Bottom);dock.Children.Add(footer);
        DockPanel.SetDock(gallery,Dock.Bottom);dock.Children.Add(gallery);dock.Children.Add(editor(body,"记录想法，或粘贴图片…"));
        Chrome(w,Surface(sheet),false);
        // Only the root clip shapes the note. Leave pixels outside it transparent.
        w.AllowsTransparency=true;
        w.Background=Brushes.Transparent;
        var chrome=WindowChrome.GetWindowChrome(w);chrome.CaptionHeight=48;chrome.ResizeBorderThickness=new Thickness(5);
        w.LocationChanged+=delegate{if(w.WindowState==WindowState.Normal){n.X=w.Left;n.Y=w.Top;delay.Stop();delay.Start();}};
        w.SizeChanged+=delegate{if(w.WindowState==WindowState.Normal){n.W=w.ActualWidth;n.H=w.ActualHeight;delay.Stop();delay.Start();}};
        w.Closed+=delegate{
            delay.Stop();pinProperty.RemoveValueChanged(w,pinHandler);windows.Remove(entry);
            if(stopping||!data.Contains(entry))return;
            n.Floating=false;
            if(string.IsNullOrWhiteSpace(entry.Name)&&string.IsNullOrWhiteSpace(entry.Details)&&n.Pictures.Count==0)data.Remove(entry);
            Save();RedrawNotes();
        };
        w.Show();if(entry.Name.Length==0)title.Focus();else body.Focus();
        Save();RedrawNotes();
    }
}
