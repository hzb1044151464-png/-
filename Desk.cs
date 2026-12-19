using System;
using System.Runtime.InteropServices;
using System.Windows.Shell;
using System.Windows.Media.Animation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Shapes;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Xml.Serialization;
using P=System.IO.Path;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;
using MPath=System.Windows.Shapes.Path;
using M=System.Windows.Media;
public class Entry {
 public string Name="",Target="",Date="",Due="",Details="";
 public int Kind;
 public bool Done;
 public string StartAt="",EndAt="",Period="";
 public int Percent;
 public NoteData Note;
 public string SourceNote;
}
partial class Desk : Window {
 const string ink="#192019",blue="#396739",muted="#485844",line="#E2E8DB",sky="#D6E9CE",white="#FFFFFF";
 static Brush B(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
 static Thickness T(double h,double v){return new Thickness(h,v,h,v);}
 static StackPanel Stack(bool row=false){return new StackPanel{Orientation=row?Orientation.Horizontal:Orientation.Vertical};}
 static TextBlock Text(string s,double size=14,string color=ink,bool bold=false){
 return new TextBlock{FontFamily=new FontFamily("Microsoft YaHei"),Text=s,FontSize=size,Foreground=B(color),FontWeight=bold?FontWeights.Bold:FontWeights.Normal,VerticalAlignment=V.Center,TextTrimming=TextTrimming.CharacterEllipsis};}
 new static TextBlock Icon(string hex,double size=17,string color=blue){
 var t=Text(char.ConvertFromUtf32(Convert.ToInt32(hex,16)),size,color);t.FontFamily=new FontFamily("Segoe MDL2 Assets");t.HorizontalAlignment=H.Center;return t;}
 static Border Box(UIElement child,string bg=white,double pad=0,double radius=12,string stroke=null){
 return new Border{Child=child,Background=B(bg),Padding=new Thickness(pad),CornerRadius=new CornerRadius(radius),BorderBrush=stroke==null?null:B(stroke),BorderThickness=new Thickness(stroke==null?0:1)};}
 static Grid Row(UIElement a,UIElement b,double width=0){
 var g=new Grid();g.ColumnDefinitions.Add(new ColumnDefinition{Width=width>0?new GridLength(width):new GridLength(1,GridUnitType.Star)});g.ColumnDefinitions.Add(new ColumnDefinition{Width=width>0?new GridLength(1,GridUnitType.Star):GridLength.Auto});Grid.SetColumn(b,1);g.Children.Add(a);g.Children.Add(b);return g;}
 static void Add(Panel p,FrameworkElement e,double top=0){e.Margin=new Thickness(0,top,0,0);p.Children.Add(e);}
 static bool Motion {get{return SystemParameters.ClientAreaAnimation;}}
 static Duration Ms(double n){return new Duration(TimeSpan.FromMilliseconds(n));}
 static void Tween(Animatable target,DependencyProperty prop,double to,int time,bool spring=false){
 double from=(double)target.GetValue(prop);
 target.BeginAnimation(prop,null);target.SetValue(prop,to);
 if(Motion)target.BeginAnimation(prop,new DoubleAnimation(from,to,Ms(time)){EasingFunction=spring?(IEasingFunction)new BackEase{Amplitude=prop==TranslateTransform.YProperty&&Math.Abs(from-to)>30?.14:.68,EasingMode=EasingMode.EaseOut}:new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
 }
 static Grid Surface(UIElement view){
 var root=new Grid();var water=new Canvas{IsHitTestVisible=false,ClipToBounds=true};root.Children.Add(view);root.Children.Add(water);root.Tag=water;return root;
 }
 static void Ripple(Border b,Point p,bool dark){
 var w=Window.GetWindow(b);if(w!=null)RippleAt(b,p,dark,w.Content as Grid);
 }
 static void RippleAt(Border b,Point p,bool dark,Grid root){
 if(root==null||!Motion)return;var layer=root.Tag as Canvas;if(layer==null)return;
 double width=b.ActualWidth,height=b.ActualHeight;
 var origin=b.TranslatePoint(new Point(),layer);
 double radius=Math.Min(24,Math.Min(width,height)/2);
 var mask=new Canvas{Width=width,Height=height,Clip=new RectangleGeometry(new Rect(0,0,width,height),radius,radius)};
 Canvas.SetLeft(mask,origin.X);Canvas.SetTop(mask,origin.Y);
 double r=new Vector(Math.Max(p.X,width-p.X),Math.Max(p.Y,height-p.Y)).Length+2;
 var scale=new ScaleTransform(0.035,0.035);
 var wave=new Ellipse{Width=2*r,Height=2*r,Fill=B(dark?"#66E4FFCB":"#423B9457"),Stroke=B(dark?"#88FFFFFF":"#5571AF77"),StrokeThickness=1.5,RenderTransformOrigin=new Point(.5,.5),RenderTransform=scale};
 Canvas.SetLeft(wave,p.X-r);Canvas.SetTop(wave,p.Y-r);mask.Children.Add(wave);layer.Children.Add(mask);
 Tween(scale,ScaleTransform.ScaleXProperty,1,470);Tween(scale,ScaleTransform.ScaleYProperty,1,470);
 var fade=new DoubleAnimation(1,0,Ms(410)){BeginTime=TimeSpan.FromMilliseconds(50)};
 fade.Completed+=delegate{layer.Children.Remove(mask);};mask.BeginAnimation(OpacityProperty,fade);
 }
 static void Pose(Border b,int state){
 var group=(TransformGroup)b.RenderTransform;var scale=(ScaleTransform)group.Children[0];var shift=(TranslateTransform)group.Children[1];
 bool down=state==2,over=state==1;int ms=down?85:state==3?360:205;
 bool release=state==3;over=over||release;
 Tween(scale,ScaleTransform.ScaleXProperty,down?.93:over?1.035:1,ms,release);
 Tween(scale,ScaleTransform.ScaleYProperty,down?.865:over?1.055:1,ms,release);
 Tween(shift,TranslateTransform.YProperty,down?1:over?-Math.Min(1.5,b.ActualHeight*.025):0,ms,release);
 }
 static Border Btn(UIElement el,Action fn,string bg="Transparent",double x=8,double y=7,string tip=null,bool liftOnly=false){
 var b=Box(el,bg,0,24);b.Padding=T(x,y);b.Cursor=Cursors.Hand;b.ToolTip=tip;
 var group=new TransformGroup();group.Children.Add(new ScaleTransform());group.Children.Add(new TranslateTransform());b.RenderTransformOrigin=new Point(.5,.5);b.RenderTransform=group;
 var fill=new SolidColorBrush(((SolidColorBrush)B(bg)).Color);b.Background=fill;
 bool dark=bg==blue||bg==danger,pressed=false;
 Color hot=((SolidColorBrush)B(bg==danger?"#A2313D":dark?"#29562E":"#BCE9B8")).Color;
 Color idle=bg=="Transparent"?Color.FromArgb(0,hot.R,hot.G,hot.B):fill.Color;
 // Wide clipboard rows lift their contents only. Keep the pointer target and action column fixed.
 var lift=liftOnly?new TranslateTransform():null;
 if(liftOnly)el.RenderTransform=lift;
 Action<int> pose=state=>{
 if(!liftOnly){Pose(b,state);return;}
 Tween(lift,TranslateTransform.YProperty,state==2?1:state==0?0:-2,state==2?85:state==3?330:190,state==3);};
 Action<bool> hover=over=>{
 if(!liftOnly){
 var start=fill.Color;fill.BeginAnimation(SolidColorBrush.ColorProperty,null);fill.Color=over?hot:idle;
 if(Motion)fill.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(start,fill.Color,Ms(over?165:235)){FillBehavior=FillBehavior.Stop});
 }
 if(!pressed)pose(over?1:0);};
 b.MouseEnter+=delegate{hover(true);};b.MouseLeave+=delegate{hover(false);};
 b.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
 e.Handled=true;pressed=b.CaptureMouse();if(!pressed)return;
 Ripple(b,e.GetPosition(b),dark);pose(2);};
 b.LostMouseCapture+=delegate{if(pressed){pressed=false;pose(0);}};
 b.MouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e){
 if(!pressed)return;e.Handled=true;pressed=false;
 var point=e.GetPosition(b);bool inside=new Rect(b.RenderSize).Contains(point);
 b.ReleaseMouseCapture();pose(inside?3:0);if(inside)fn();};
 return b;}
 static Border Primary(string name,Action act){var s=Stack(true);Add(s,Icon("E710",14,white));Add(s,Text("  "+name,14,white,true));return Btn(s,act,blue,16,11);}
 static TextBox Input(string value){return new TextBox{FontFamily=new FontFamily("Microsoft YaHei"),Text=value,Padding=T(10,9),VerticalContentAlignment=V.Center,BorderBrush=B("#D8E2D1"),Foreground=B(ink),FontSize=14};}
 List<Entry> data=new List<Entry>();
 string file;
 DateTime day=DateTime.Today;
 int page=0,filter=0;
 string[] titles={"工作台","全部待办","日历计划","软件启动","常用网站","灵感便签","剪贴板"};
 string[] glyphs={"E80F","E9D5","E787","E71D","E774","E70B","E8C8"};
 string key{get{return day.ToString("yyyy-MM-dd");}}
 string label{get{return (day==DateTime.Today?"今天 · ":"")+day.ToString("M月d日");}}
 static XmlSerializer xml=new XmlSerializer(typeof(List<Entry>));
 void Load(){
 if(File.Exists(file)){using(var f=File.OpenRead(file))data=(List<Entry>)xml.Deserialize(f);return;}
 foreach(var name in new[]{"记事本","计算器","资源管理器","任务管理器"}){
 string path=new[]{P.Combine(Environment.SystemDirectory,"notepad.exe"),P.Combine(Environment.SystemDirectory,"calc.exe"),P.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),P.Combine(Environment.SystemDirectory,"Taskmgr.exe")}[data.Count];
 data.Add(new Entry{Name=name,Target=path,Kind=3});}
 data.RemoveAll(e=>!File.Exists(e.Target));
 foreach(var url in new[]{"必应搜索|https://www.bing.com","GitHub|https://github.com","知乎|https://www.zhihu.com","哔哩哔哩|https://www.bilibili.com"})data.Add(new Entry{Name=url.Split('|')[0],Target=url.Split('|')[1],Kind=4});
 }
 bool Save(){
 try{Directory.CreateDirectory(P.GetDirectoryName(file));using(var f=File.Create(file+".tmp"))xml.Serialize(f,data);
 if(File.Exists(file))File.Replace(file+".tmp",file,file+".bak");else File.Move(file+".tmp",file);return true;}
 catch(Exception e){MessageBox.Show("更改未保存，请检查磁盘和目录权限。\n"+e.Message);return false;}
 }
 void Refresh(){Save();Draw();}
 public Desk(string path){
 Language=System.Windows.Markup.XmlLanguage.GetLanguage("zh-CN");file=path;Title="晴序  ·  个人效率工作台";Width=Math.Min(1160,SystemParameters.WorkArea.Width);Height=Math.Min(820,SystemParameters.WorkArea.Height);MinWidth=960;MinHeight=660;
 WindowStartupLocation=WindowStartupLocation.CenterScreen;Background=B("#F8FBF2");FontFamily=new FontFamily("Microsoft YaHei");UseLayoutRounding=true;
 finishTimer.Tick+=delegate{FinishSort();};
 Load();InitClips();InitWeather();Draw();EnableDrops();
 var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMinutes(1)};var today=DateTime.Today;
 timer.Tick+=delegate{if(today!=DateTime.Today){if(day==today)day=DateTime.Today;today=DateTime.Today;Draw();}else if(page==1&&IsVisible&&!finishTimer.IsEnabled)Draw();else if(page==0)UpdateWeather();};timer.Start();
 }
 void Go(int i){page=i;filter=0;Draw();}
 readonly Grid stage=new Grid{ClipToBounds=true};
 readonly TranslateTransform cursorY=new TranslateTransform();
 readonly ScaleTransform stretch=new ScaleTransform();
 readonly TextBlock[] captions=new TextBlock[7],symbols=new TextBlock[7];
 bool previewMotion=false;
 int displayed=-1;
 readonly Border pageHeader=new Border{VerticalAlignment=V.Center,Margin=new Thickness(30,0,26,0)};
 readonly StackPanel controls=Stack(true);
 // Fit maximized windows to the work area of their current monitor.
 [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
 struct Area{public int left,top,right,bottom;}
 [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
 struct MonitorData{public int size;public Area screen,work;public int flags;}
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern IntPtr MonitorFromWindow(IntPtr hwnd,uint flags);
 [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Auto)]
 static extern bool GetMonitorInfo(IntPtr handle,ref MonitorData data);
 static IntPtr SizeLimit(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
 if(msg==0x24&&lp!=IntPtr.Zero){
 var m=new MonitorData{size=System.Runtime.InteropServices.Marshal.SizeOf(typeof(MonitorData))};
 if(GetMonitorInfo(MonitorFromWindow(hwnd,2),ref m)){
 System.Runtime.InteropServices.Marshal.WriteInt32(lp,8,m.work.right-m.work.left);
 System.Runtime.InteropServices.Marshal.WriteInt32(lp,12,m.work.bottom-m.work.top);
 System.Runtime.InteropServices.Marshal.WriteInt32(lp,16,m.work.left-m.screen.left);
 System.Runtime.InteropServices.Marshal.WriteInt32(lp,20,m.work.top-m.screen.top);
 handled=true;
 }}
 return IntPtr.Zero;
 }
 static void Chrome(Window window,Grid root,bool main){
 double radius=main?23:20;
 window.Icon=Avatar;window.WindowStyle=WindowStyle.None;
 if(main)window.SourceInitialized+=delegate{
 var source=System.Windows.Interop.HwndSource.FromHwnd(new System.Windows.Interop.WindowInteropHelper(window).Handle);source.AddHook(SizeLimit);
 };
 // Keep the surface outside the root clip transparent at every display scale.
 window.AllowsTransparency=true;
 window.Background=Brushes.Transparent;
 WindowChrome.SetWindowChrome(window,new WindowChrome{
 CaptionHeight=main?73:66,ResizeBorderThickness=new Thickness(main?6:0),
 CornerRadius=new CornerRadius(radius),GlassFrameThickness=new Thickness(0),UseAeroCaptionButtons=false});
 Action clip=()=>{
 if(root.ActualWidth<1||root.ActualHeight<1)return;
 root.Clip=window.WindowState==WindowState.Maximized?null:new RectangleGeometry(new Rect(root.RenderSize),radius,radius);};
 root.SizeChanged+=delegate{clip();};window.StateChanged+=delegate{clip();};
 window.Content=root;
 }
 static Border WindowKey(string icon,string title,Action action){
 bool busy=false;
 var symbol=Icon(icon,15,ink);
 var button=Btn(symbol,()=>{
 if(busy)return;
 if(!Motion){action();return;}
 busy=true;
 var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(110)};
 timer.Tick+=delegate{timer.Stop();busy=false;action();};timer.Start();
 },"Transparent",0,0,title);
 button.Width=button.Height=39;button.Margin=T(2,0);
 WindowChrome.SetIsHitTestVisibleInChrome(button,true);
 System.Windows.Automation.AutomationProperties.SetName(button,title);
 return button;
 }
 void ToggleSize(){
 if(WindowState==WindowState.Maximized)SystemCommands.RestoreWindow(this);
 else SystemCommands.MaximizeWindow(this);
 }
 void Frame(StackPanel nav){
 var minimize=WindowKey("E921","最小化",()=>SystemCommands.MinimizeWindow(this));
 var size=WindowKey("E922","最大化",ToggleSize);
 var close=WindowKey("E8BB","关闭",Close);
 StateChanged+=delegate{
 bool full=WindowState==WindowState.Maximized;
 ((TextBlock)size.Child).Text=full?"\uE923":"\uE922";
 size.ToolTip=full?"还原":"最大化";
 System.Windows.Automation.AutomationProperties.SetName(size,(string)size.ToolTip);
 };
 controls.Children.Add(minimize);controls.Children.Add(size);controls.Children.Add(close);
 controls.VerticalAlignment=V.Center;controls.Margin=new Thickness(0,0,18,0);
 var top=Row(pageHeader,controls);top.Height=80;DockPanel.SetDock(top,Dock.Top);
 var section=new DockPanel();section.Children.Add(top);section.Children.Add(stage);
 var pane=Box(section,"#F8FBF2",0,0);
 pane.Background=FrostBackground();
 pane.CornerRadius=new CornerRadius(26,0,0,26);
 var layout=Row(Box(nav,"#ECEFE5",12,0),pane,84);
 layout.Background=B("#ECEFE5");Chrome(this,Surface(layout),true);
 }

 static readonly BitmapFrame Avatar=ReadAvatar();
 static BitmapFrame ReadAvatar(){
 using(var stream=typeof(Desk).Assembly.GetManifestResourceStream("QingXu.ico")){
 var frames=new IconBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames;
 var avatar=frames.OrderByDescending(frame=>frame.PixelWidth).First();avatar.Freeze();return avatar;
 }}
 void Setup(){
 var nav=Stack();
 var brand=new Image{Source=Avatar,Width=55,Height=55,Stretch=Stretch.Uniform};RenderOptions.SetBitmapScalingMode(brand,BitmapScalingMode.HighQuality);brand.ToolTip="晴序";Add(nav,brand,4);
 var rail=new Grid();var links=Stack();
 var mark=Box(null,sky,0,25);mark.Height=62;mark.VerticalAlignment=V.Top;mark.IsHitTestVisible=false;
 var move=new TransformGroup();move.Children.Add(stretch);move.Children.Add(cursorY);mark.RenderTransform=move;mark.RenderTransformOrigin=new Point(.5,.5);
 rail.Children.Add(mark);rail.Children.Add(links);Add(nav,rail,36);
 for(int i=0;i<7;i++){
 int n=i;var row=Stack();symbols[i]=Icon(glyphs[i],21,muted);Add(row,symbols[i]);
 var cap=captions[i]=Text(new[]{"首页","待办","日历","软件","网站","便签","剪贴板"}[i],13,ink);cap.HorizontalAlignment=H.Center;Add(row,cap,5);
 var b=Btn(row,()=>Go(n),"Transparent",0,0,titles[i]);row.VerticalAlignment=V.Center;b.Height=62;Add(links,b,i==0?0:10);
 }
 Frame(nav);
 }
 void Present(ScrollViewer scroll){
 bool change=displayed!=page;
 var old=stage.Children.Count==0?null:stage.Children[stage.Children.Count-1] as ScrollViewer;
 if(!change&&old!=null)scroll.ScrollToVerticalOffset(old.VerticalOffset);
 stage.Children.Clear();
 if(change){
 for(int i=0;i<7;i++){captions[i].FontWeight=i==page?FontWeights.Bold:FontWeights.Normal;captions[i].Foreground=B(i==page?blue:ink);symbols[i].Foreground=B(i==page?blue:muted);}
 if(displayed>=0&&(IsVisible||previewMotion)&&Motion){
 Tween(cursorY,TranslateTransform.YProperty,page*72,370,true);
 stretch.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(1,1.22,Ms(135)){AutoReverse=true,FillBehavior=FillBehavior.Stop});
 stretch.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(1,.92,Ms(135)){AutoReverse=true,FillBehavior=FillBehavior.Stop});
 var shift=new TranslateTransform(0,page>displayed?14:-14);scroll.RenderTransform=shift;Tween(shift,TranslateTransform.YProperty,0,265);
 if(old!=null){old.IsHitTestVisible=false;stage.Children.Add(old);var fade=new DoubleAnimation(old.Opacity,0,Ms(125));fade.Completed+=delegate{stage.Children.Remove(old);};old.BeginAnimation(OpacityProperty,fade);}
 scroll.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,Ms(185)){FillBehavior=FillBehavior.Stop});
 }else cursorY.Y=page*72;
 displayed=page;
 }
 stage.Children.Add(scroll);
 }

 void Draw(){
 BeginView();
 if(Content==null)Setup();
 var body=Stack();var header=Stack();Add(header,Text(page==0?"晴序":titles[page],24,ink,true));
 string[] desc={"","按计划周期管理任务，点击日期查看当天安排","选择日期，安排当天的任务","拖入 .exe 或 .lnk 添加软件，右键编辑或移除","点击图标访问网站，右键编辑或移除","点击便签在桌面打开，编辑后自动保存",pickerBound?"Alt + V 快速粘贴，悬停预览内容":"Alt + V 不可用，可从托盘打开浮窗"};
 if(page!=0)Add(header,Text(desc[page],13,muted),5);
 var action=page==6?ClipHeader():page==5?Primary("新建便签",NewNote):Primary(page<3?"新建待办":page==3?"添加软件":"添加网站",()=>Edit(page<3?1:page,null));action.VerticalAlignment=V.Center;
 if(page==0){
 var stats=Stack(true);int n=data.Count(x=>OnDay(x,key)&&!x.Done),m=data.Count(x=>OnDay(x,key)&&x.Done);
 Add(stats,Text("  待完成   ",13,muted));Add(stats,CountText("pending",n.ToString(),20,ink,true));Add(stats,Text("     ✦     ",15,blue));Add(stats,Text("已完成   ",13,muted));Add(stats,CountText("done",m.ToString()+"  ",20,ink,true));
 var pill=Frost(stats,"#D5E9D7",0,26);pill.Padding=T(14,7);pageHeader.Child=Row(header,pill);
 }else {WindowChrome.SetIsHitTestVisibleInChrome(action,true);pageHeader.Child=Row(header,action);}
 if(page==6){ShowCenter();return;}center=null;
 if(page==0||page==2){
 var left=Stack();var right=Stack();
 if(page==0){Add(left,Banner());Add(left,Tasks(false),14);Add(right,CalendarBox());}
 else{Add(left,CalendarBox());Add(left,Progress(),16);Add(right,Tasks(false));}
 var main=Row(left,right);main.ColumnDefinitions[1].Width=new GridLength(page==0?0.83:0.9,GridUnitType.Star);left.Margin=new Thickness(0,0,14,0);Add(body,main);
 if(page==0){var apps=Links(3);apps.Margin=new Thickness(0,0,14,0);var pair=Row(apps,Links(4));pair.ColumnDefinitions[1].Width=new GridLength(0.83,GridUnitType.Star);Add(body,pair,14);}
 }else Add(body,page==1?Planning():page==5?NotesBoard():Links(page),4);
 var scroll=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(30,1,30,22)};
 Present(scroll);
 }
 Border Banner(){
 var s=Stack();var heading=Text(day==DateTime.Today?"我的一天":"日程计划",30,white,true);
 if(day==DateTime.Today)Add(s,Row(heading,WeatherChip(),122));else Add(s,heading);Add(s,Text(day.ToString("yyyy年M月d日  ·  dddd",new System.Globalization.CultureInfo("zh-CN")),14,"#EDF5E9"),5);
 var c=Btn(Text(" ＋  新建待办 ",14,blue,true),()=>Edit(1,null),white,13,9);c.HorizontalAlignment=H.Left;Add(s,c,19);
 var buddy=new Image{Source=Avatar,Width=94,Height=94,VerticalAlignment=V.Center,Margin=T(5,0),ToolTip="晴宝"};
 RenderOptions.SetBitmapScalingMode(buddy,BitmapScalingMode.HighQuality);
 var hero=Box(Row(s,buddy),blue,22,28,"#DDFFFFFF");hero.CornerRadius=new CornerRadius(28,68,28,28);
 hero.Background=new LinearGradientBrush(Color.FromRgb(48,96,62),Color.FromRgb(76,135,105),26);return hero;
 }
 Border Progress(){
 var list=data.Where(x=>OnDay(x,key)).ToList();int n=list.Count(x=>x.Done);
 var s=Stack();Add(s,Row(Text("完成进度",15,ink,true),CountText("day",n+" / "+list.Count,15,blue,true)));
 var bar=Box(null,"#F8FBF2",0,5);bar.Height=8;var fill=Box(null,blue,0,5);fill.HorizontalAlignment=H.Left;bar.Child=fill;FillProgress(fill,"daily-bar",n/(double)Math.Max(1,list.Count));Add(s,bar,16);return Frost(s,sky,21,26);
 }
 Border CalendarBox(){
 var s=Stack();var tools=Stack(true);
 Add(tools,Btn(Icon("E76B",13,ink),()=>{day=day.AddMonths(-1);Draw();}));
 Add(tools,Btn(Text("今天",12,blue),()=>{day=DateTime.Today;Draw();},sky,9,4));
 Add(tools,Btn(Icon("E76C",13,ink),()=>{day=day.AddMonths(1);Draw();}));
 Add(s,Row(Text(day.ToString("yyyy年 M月"),17,ink,true),tools));
 var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=7};
 foreach(char c in "一二三四五六日"){var t=Text(c.ToString(),12,muted);t.HorizontalAlignment=H.Center;t.Height=34;grid.Children.Add(t);}
 var start=new DateTime(day.Year,day.Month,1);start=start.AddDays(-(((int)start.DayOfWeek+6)%7));
 for(int i=0;i<42;i++){
 var date=start.AddDays(i);bool sel=date==day,now=date==DateTime.Today;
 var stamp=date.ToString("yyyy-MM-dd");
 var items=data.Where(x=>x.Date==stamp).ToList();int dueCount=data.Count(x=>x.Due==stamp);
 var marks=Stack(true);marks.HorizontalAlignment=H.Center;marks.VerticalAlignment=V.Bottom;marks.Margin=new Thickness(0,0,0,3);
 string hint;string holiday=Holiday(date,out hint);
 var g=new Grid();var t=Text(date.Day.ToString(),holiday==""?15:14,sel?white:now?blue:date.Month==day.Month?ink:"#9CA697",sel||now);t.HorizontalAlignment=H.Center;g.Children.Add(t);
 if(holiday!=""){
    t.Margin=new Thickness(0,0,0,18);
    var note=Text(holiday,10,sel?white:holiday=="班"?"#80581E":"#AF4148",true);
    note.HorizontalAlignment=H.Center;note.Margin=new Thickness(0,10,0,0);
    g.Children.Add(note);
 }else t.Margin=new Thickness(0,0,0,4);
 if(items.Count>0)marks.Children.Add(Dot(items.All(x=>x.Done)?(sel?"#7FF9BF":"#27B097"):(sel?"#90DFFF":"#17859A")));
 if(dueCount>0)marks.Children.Add(Dot(sel?"#FF8290":red));g.Children.Add(marks);
 var b=Btn(g,()=>{day=date;if(page==1)Go(2);else Draw();},sel?blue:now?sky:holiday=="班"?"#55F4DFAF":holiday!=""?"#66FFE4DF":"Transparent",0,0,(hint==""?"":hint+"\n")+items.Count+" 项计划"+(dueCount==0?"":" · "+dueCount+" 项截止"));b.Height=page==2?56:42;b.Margin=new Thickness(page==1?0:2,1, page==1?0:2,1);grid.Children.Add(b);
 }
 Add(s,grid,10);var legend=Stack(true);Add(legend,Text("●",12,"#17859A"));Add(legend,Text("  待完成      ",12,muted));Add(legend,Text("●",12,"#27B097"));Add(legend,Text("  已完成",12,muted));Add(legend,Text("      ●",12,red));Add(legend,Text("  截止",12,muted));Add(s,legend,12);
 return Frost(s,"#E4F1EC",page==1?15:21,27);
 }

 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct ShellFileInfo{
 public IntPtr handle;
 public int index;
 public uint attributes;
 [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string display;
 [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)] public string typeName;
 }
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
 static extern IntPtr SHGetFileInfo(string file,uint attr,out ShellFileInfo info,uint size,uint flags);
 [DllImport("comctl32.dll")]
 static extern IntPtr ImageList_GetIcon(IntPtr list,int index,uint flags);
 [DllImport("user32.dll")]
 static extern bool DestroyIcon(IntPtr icon);
 static BitmapSource AppIcon(string file){
 // Use only the shell image index. The shortcut overlay is a separate layer.
 ShellFileInfo info;
 IntPtr list=SHGetFileInfo(file,0,out info,(uint)Marshal.SizeOf(typeof(ShellFileInfo)),0x4000);
 if(list==IntPtr.Zero)return null;
 IntPtr handle=ImageList_GetIcon(list,info.index,1);
 if(handle==IntPtr.Zero)return null;
 try{
 var source=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
 source.Freeze();return source;
 }finally{DestroyIcon(handle);}
 }
 Border Links(int kind){
 bool app=kind==3;var s=Stack();var list=data.Where(x=>x.Kind==kind);
 var more=page==0?Btn(Icon("E72A",19,ink),()=>Go(kind),"Transparent",6,4,"管理入口"):Btn(Text("＋  添加",13,blue),()=>Edit(kind,null),sky);
 Add(s,Row(Text(app?"快捷启动":"常用网站",19,ink,true),more));
 var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=page==0?5:6};
 foreach(var item in list.Take(page==0?4:int.MaxValue)){
 var a=Stack();FrameworkElement img=null;
 if(app)try{var icon=AppIcon(item.Target);if(icon!=null)img=new Image{Source=icon,Width=33,Height=33};}catch{}
 if(img==null){
 string letter=item.Name.Substring(0,System.Globalization.StringInfo.GetNextTextElement(item.Name).Length).ToUpper();
 var mark=app?Icon("E71D",20,white):Text(item.Name=="必应搜索"?"b":item.Name=="哔哩哔哩"?"B":letter,20,white,true);mark.HorizontalAlignment=H.Center;
 var square=Box(mark,app?blue:item.Target.Contains("bing.com")?"#0CA6B5":item.Target.Contains("github.com")?"#21304A":item.Target.Contains("bilibili.com")?"#FC83A4":blue,0,10);square.Width=square.Height=35;img=square;}
 var frame=new Grid{Height=38};frame.Children.Add(img);if(!app)SiteLogo(item.Target,frame);Add(a,frame);var caption=Text(item.Name,13);caption.TextAlignment=TextAlignment.Center;Add(a,caption,8);
 var b=Btn(a,()=>Open(item),"Transparent",1,8,item.Name+"\n"+item.Target+"\n右键编辑或移除");
 b.MouseRightButtonUp+=delegate{Edit(kind,item);};grid.Children.Add(b);
 }
 var plus=Stack();var plusIcon=Box(Icon("E710",18,ink),"#99FFFFFF",0,20);plusIcon.Width=plusIcon.Height=38;Add(plus,plusIcon);var hint=Text("添加",13,muted);hint.HorizontalAlignment=H.Center;Add(plus,hint,8);grid.Children.Add(Btn(plus,()=>Edit(kind,null)));
 Add(s,grid,15);return Frost(s,app?"#B2DFA9":"#9DE3EA",22,28);
 }
 static bool Valid(string path,bool app){
 if(app)return path.Length>3&&char.IsLetter(path[0])&&path[1]==':'&&path[2]=='\\'&&File.Exists(path)&&new[]{".exe",".lnk"}.Contains(P.GetExtension(path).ToLowerInvariant());
 Uri u;return Uri.TryCreate(path,UriKind.Absolute,out u)&&(u.Scheme=="https"||u.Scheme=="http")&&u.Host.Length>0;}
 static void Open(Entry item){
 try{if(!Valid(item.Target,item.Kind==3))throw new Exception("路径无效，请右键修改。");
 var p=new ProcessStartInfo(item.Target){UseShellExecute=true};if(item.Kind==3)p.WorkingDirectory=P.GetDirectoryName(item.Target);Process.Start(p);}
 catch(Exception ex){MessageBox.Show(ex.Message,"无法打开");}}
 const string red="#DD4654";
 static bool OnDay(Entry x,string d){return x.Kind==1&&(x.Date==d||x.Due==d);}
 static Ellipse Dot(string color){
 return new Ellipse{Width=5,Height=5,Margin=T(1.5,0),Fill=B(color)};}
 static Border Field(TextBox box,string hint,bool multi){
 box.BorderThickness=new Thickness(0);box.Padding=T(2,1);box.Background=Brushes.Transparent;
 box.FontSize=multi?14:17;box.FontWeight=multi?FontWeights.Normal:FontWeights.Bold;
 if(multi){box.Height=100;box.AcceptsReturn=true;box.TextWrapping=TextWrapping.Wrap;box.VerticalContentAlignment=V.Top;box.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;}
 var g=new Grid();g.Children.Add(box);var t=Text(hint,14,"#83907F");t.Margin=T(5,2);t.IsHitTestVisible=false;if(multi)t.VerticalAlignment=V.Top;g.Children.Add(t);
 Action show=()=>t.Visibility=box.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
 show();box.TextChanged+=delegate{show();};
 var b=Box(g,white,12,15,line);
 box.GotKeyboardFocus+=delegate{b.BorderBrush=B("#7CAC73");};box.LostKeyboardFocus+=delegate{b.BorderBrush=B(line);};return b;
 }
 static StackPanel DateField(DatePicker picker,bool optional,TextBox time){
 var s=Stack();var heading=Stack(true);Add(heading,Dot(optional?red:"#17859A"));Add(heading,Text(optional?"  截止时间":"  开始时间",14,ink,true));
 if(optional)Add(heading,Text("  可选",12,muted));
 var clear=Btn(Text("清除",12,blue),()=>{picker.SelectedDate=null;picker.Text="";time.Clear();},"Transparent",6,4);
 Action update=()=>clear.Visibility=optional&&picker.SelectedDate.HasValue?Visibility.Visible:Visibility.Hidden;
 update();picker.SelectedDateChanged+=delegate{if(!picker.SelectedDate.HasValue)time.Clear();update();};
 Add(s,Row(heading,clear));
 picker.Language=System.Windows.Markup.XmlLanguage.GetLanguage("zh-CN");picker.BorderThickness=new Thickness(0);picker.Background=Brushes.Transparent;picker.Padding=T(2,3);picker.FontSize=15;
 var holder=Box(picker,white,8,14,line);Add(s,Row(holder,TimeField(time)),5);return s;
 }
 Border Tasks(bool all){
 var s=Stack();var list=data.Where(x=>x.Kind==1&&(all||OnDay(x,key))).OrderBy(x=>x.Done).ThenBy(x=>Moment(x,false)).ToList();
 var tools=Stack(true);int j=0;foreach(var name in new[]{"全部","未完成","已完成"}){int v=j++;Add(tools,Btn(Text(name,13,v==filter?blue:muted),()=>{filter=v;Draw();},v==filter?sky:"Transparent",8,5));}
 Add(s,Row(Text(all?"待办清单":day==DateTime.Today?"今日待办":day.ToString("M月d日")+" 待办",18,ink,true),tools));
 if(!all){
 var input=quickInput=Input("");var hint=Text("输入标题，回车快速添加",14,muted);hint.Margin=T(12,0);hint.IsHitTestVisible=false;input.TextChanged+=delegate{hint.Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Collapsed;};
 input.Padding=T(16,9);hint.Margin=T(16,0);var panel=new Grid();panel.Children.Add(input);panel.Children.Add(hint);
 Action commit=()=>{if(input.Text.Trim()=="")return;data.Add(new Entry{Name=input.Text.Trim(),Kind=1,Date=key});filter=0;Refresh();};
 input.KeyDown+=delegate(object o,KeyEventArgs e){if(e.Key==Key.Enter)commit();};var plus=Btn(Icon("E710",16,white),()=>Edit(1,null,input.Text),blue,12,10,"填写具体内容和截止日期");plus.Margin=new Thickness(8,0,0,0);
 input.BorderThickness=new Thickness(0);input.Background=Brushes.Transparent;Add(s,Row(Box(panel,white,1,21),plus),16);}
 int count=0;
 foreach(var item in list.Where(x=>filter==0||x.Done==(filter==2))){
 count++;
 Grid name;var check=TaskCheck(item,15,out name);
 var info=Stack();Add(info,name);
 if(!string.IsNullOrWhiteSpace(item.Details))Add(info,Text(item.Details.Replace("\r","").Replace("\n","  "),13,muted),4);
 Add(info,Text((LongPlan(item)?"长期计划":"短期计划")+"  ·  "+StateText(item),12,StateText(item)=="已逾期"?danger:muted,true),5);
 Add(info,Schedule(item),6);
 var edit=Btn(info,()=>Edit(1,item),"Transparent",6,7,"编辑待办");
 var end=Stack(true);if(all)Add(end,Btn(Text(item.Date,13,blue),()=>{day=DateTime.Parse(item.Date);Go(2);},sky));
 var source=data.FirstOrDefault(x=>x.Note!=null&&x.Note.Id==item.SourceNote);
 if(source!=null)Add(end,Btn(Icon("E70B",16,blue),()=>ShowNote(source),sky,8,7,"查看原便签和图片"));
 Add(end,Btn(Icon("E70F",14,muted),()=>Edit(1,item),"Transparent",8,7,"编辑或删除"));
 check.VerticalAlignment=V.Center;end.VerticalAlignment=V.Center;Add(s,Frost(Row(Row(check,edit,34),end),white,6,17),9);
 }
 if(count==0){var empty=Stack();Add(empty,Icon("E9D5",27,"#709467"));var t=Text(filter==0?(all?"还没有待办":"这一天还没有安排"):"没有符合条件的待办",13,muted);t.HorizontalAlignment=H.Center;Add(empty,t,9);Add(s,empty,24);}
 var result=Frost(s,"#E4F0DD",22,27);result.MinHeight=all?300:234;return result;
 }
 const string danger="#BE414C";
 static bool ConfirmRemoval(Window owner,string title,string name,string message,string verb="删除"){
    var d=new Window{Owner=owner,Title=title,FontFamily=owner.FontFamily,Width=408,
        ResizeMode=ResizeMode.NoResize,SizeToContent=SizeToContent.Height,ShowInTaskbar=false,
        WindowStartupLocation=WindowStartupLocation.CenterOwner,UseLayoutRounding=true};
    var s=Stack();
    var badge=Box(Icon("E74D",20,danger),"#FBE3DE",0,22);
    badge.Width=badge.Height=44;badge.HorizontalAlignment=H.Left;
    Add(s,Row(Row(badge,Text(title,21,ink,true),57),WindowKey("E8BB","取消",d.Close)));
    var subject=Text(name.Trim(),15,ink,true);subject.ToolTip=name;
    var block=Box(subject,"#EAF1E4",0,15);block.Padding=T(15,12);Add(s,block,18);
    var body=Text(message,14,muted);body.TextWrapping=TextWrapping.Wrap;body.LineHeight=23;
    Add(s,body,14);
    var actions=Stack(true);actions.HorizontalAlignment=H.Right;
    Func<string,bool,Border> choice=(caption,result)=>{
        Action finish=()=>{if(d.IsVisible)d.DialogResult=result;};
        var label=Text(caption,14,result?white:blue,true);label.HorizontalAlignment=H.Center;
        var button=Btn(label,finish,result?danger:sky,14,10);
        button.Width=94;button.Focusable=true;
        button.BorderThickness=new Thickness(2);button.BorderBrush=Brushes.Transparent;
        button.GotKeyboardFocus+=delegate{button.BorderBrush=B(result?"#F1A7AC":"#9AC593");};
        button.LostKeyboardFocus+=delegate{button.BorderBrush=Brushes.Transparent;};
        button.KeyDown+=delegate(object sender,KeyEventArgs e){
            if(e.Key==Key.Enter||e.Key==Key.Space){e.Handled=true;if(!e.IsRepeat)finish();}
        };
        return button;
    };
    var cancel=choice("取消",false);Add(actions,cancel);
    var yes=choice(verb,true);yes.Margin=new Thickness(12,0,0,0);actions.Children.Add(yes);
    Add(s,actions,22);
    var surface=Surface(Box(s,"#F8FBF2",24,0));
    Chrome(d,surface,false);
    d.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Escape){e.Handled=true;d.Close();}};
    d.Loaded+=delegate{
        cancel.Focus();
        if(Motion)surface.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,Ms(155)){FillBehavior=FillBehavior.Stop});
    };
    return d.ShowDialog()==true;
 }
 void Edit(int kind,Entry old,string seed="",int category=0){
 bool app=kind==3,task=kind==1;
 var w=new Window{Owner=IsVisible?this:null,Title=(old==null?"添加":"编辑")+(app?"软件":task?"待办":"网站"),Width=task?608:465,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,FontFamily=FontFamily};
 var s=Stack();Add(s,Row(Text(w.Title,21,ink,true),WindowKey("E8BB","关闭",w.Close)));var name=Input(old==null?seed:old.Name);var target=Input(old==null?"":old.Target);
 var date=new DatePicker{SelectedDate=old!=null&&task?DateTime.Parse(old.Date):day,FontSize=15,Padding=T(8,6)};
 var due=new DatePicker{SelectedDate=old!=null&&old.Due!=""?(DateTime?)DateTime.Parse(old.Due):null};
 var details=Input(old==null?"":old.Details);
 var start=Input(old==null?"":old.StartAt);var finish=Input(old==null?"":old.EndAt);
 var options=new RadioButton[3];
 if(old!=null)category=old.Period=="long"?2:old.Period=="short"?1:0;
 if(task){
 Add(s,PeriodChoice(options,category),12);
 Add(s,Text("自动分类按自然日计算，含首尾超过 7 天归长期，未设截止默认短期。",12,muted),6);
 Add(s,Text("主标题",14,ink,true),12);Add(s,Field(name,"给待办起个标题",false),8);
 Add(s,Text("具体内容",14,ink,true),16);Add(s,Field(details,"补充步骤、备注或相关链接…",true),8);details.Height=76;
 var plan=DateField(date,false,start);plan.Margin=new Thickness(0,0,14,0);
 var dates=Row(plan,DateField(due,true,finish));dates.ColumnDefinitions[1].Width=new GridLength(1,GridUnitType.Star);Add(s,dates,14);Add(s,Text("按 24 小时制填写，如 09:30。留空时按日期安排。",12,muted),7);
 }else{
 Add(s,Text("显示名称",13,muted),20);Add(s,name,6);
 Add(s,Text(app?"启动路径（本机 .exe 或受信任的 .lnk）":"网站地址（HTTP / HTTPS）",13,muted),16);
 if(app){
 var browse=Btn(Text("选择文件",14,blue),()=>{var d=new Microsoft.Win32.OpenFileDialog{Filter="软件和快捷方式|*.exe;*.lnk",DereferenceLinks=false};if(d.ShowDialog(w)==true){target.Text=d.FileName;if(name.Text.Trim()=="")name.Text=P.GetFileNameWithoutExtension(d.FileName);}},sky,10,10);
 Add(s,Row(target,browse),6);}else Add(s,target,6);}
 var err=Text("",12,"#CC4053");Add(s,err,10);
 Action ok=()=>{
 string path=target.Text.Trim().Trim('"');if(kind==4&&!path.Contains("://"))path="https://"+path;
 if(!task&&!Valid(path,app)){err.Text=app?"请选择存在的本机程序或快捷方式":"请输入有效的网站地址";return;}
 if(!task&&name.Text.Trim()=="")name.Text=app?P.GetFileNameWithoutExtension(path):new Uri(path).Host;
 string begin="",end="";if(task){name.Focus();if(name.Text.Trim()==""){err.Text="请填写主标题";return;}
 if(!date.SelectedDate.HasValue){err.Text="请选择计划日期";return;}
 if(!ReadTime(start,out begin)||!ReadTime(finish,out end)){err.Text="请填写有效时间，例如 09:30";return;}
 if(!due.SelectedDate.HasValue&&end!=""){err.Text="填写截止时分后，请选择截止日期";return;}
 if(due.SelectedDate<date.SelectedDate||(date.SelectedDate==due.SelectedDate&&end!=""&&string.CompareOrdinal(begin,end)>0)){err.Text="截止时间不能早于开始时间";return;}}
 var item=old??new Entry();item.Kind=kind;item.Name=name.Text.Trim();
 if(task){string d=date.SelectedDate.Value.ToString("yyyy-MM-dd");item.Date=d;item.StartAt=begin;item.EndAt=end;item.Period=options[2].IsChecked==true?"long":options[1].IsChecked==true?"short":"";item.Details=details.Text.Trim();item.Due=due.SelectedDate.HasValue?due.SelectedDate.Value.ToString("yyyy-MM-dd"):"";if(page==1||!OnDay(item,key))day=date.SelectedDate.Value;filter=0;}else item.Target=path;
 if(old==null)data.Insert(0,item);w.Close();Refresh();};
 var buttons=Stack(true);Add(buttons,Btn(Text("取消",14,muted),()=>w.Close(),"Transparent",18,10));Add(buttons,Btn(Text("保存",14,white,true),ok,blue,22,10));
 var remove=Btn(Text(task?"删除待办":"移除入口",13,danger),()=>{
    if(ConfirmRemoval(w,task?"删除待办？":app?"移除软件入口？":"移除网站？",old.Name,
       task?"这项待办将从清单和日历中删除，无法撤销。":app?"只移除晴序中的入口，电脑上的软件和快捷方式会保留。":"此网站将从晴序的常用网站中移除。",
       task?"删除":"移除")){data.Remove(old);w.Close();Refresh();}
 });remove.HorizontalAlignment=H.Left;if(old==null)remove.Visibility=Visibility.Hidden;
 Add(s,Row(remove,buttons),12);Chrome(w,Surface(Box(s,"#F8FBF2",24,0)),false);w.ContentRendered+=delegate{name.Focus();};w.PreviewKeyDown+=delegate(object o,KeyEventArgs e){if(e.Key==Key.Escape)w.Close();};name.KeyDown+=delegate(object o,KeyEventArgs e){if(e.Key==Key.Enter)ok();};target.KeyDown+=delegate(object o,KeyEventArgs e){if(e.Key==Key.Enter)ok();};
 #if TEST
 if(task){var v=(Grid)w.Content;v.Measure(new Size(w.Width,double.PositiveInfinity));v.Arrange(new Rect(0,0,w.Width,v.DesiredSize.Height));v.UpdateLayout();var bmp=new RenderTargetBitmap((int)Math.Ceiling(v.ActualWidth),(int)Math.Ceiling(v.ActualHeight),96,96,PixelFormats.Pbgra32);bmp.Render(v);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using(var f=File.Create("edit.png"))enc.Save(f);due.SelectedDate=date.SelectedDate.Value.AddDays(-1);ok();if(err.Text==""||old.Due=="")throw new Exception("invalid deadline");due.SelectedDate=null;ok();return;}
 #endif
 w.ShowDialog();
 }
 #if TEST
 static void Pump(int ms){
 var frame=new System.Windows.Threading.DispatcherFrame();var t=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};t.Tick+=delegate{t.Stop();frame.Continue=false;};t.Start();System.Windows.Threading.Dispatcher.PushFrame(frame);
 }
 static void EffectsTest(Desk w){
 Console.WriteLine("Animation setting "+Motion);if(!Motion)return;
 var root=(Grid)w.Content;var layer=(Canvas)root.Tag;
 var b=(Border)((StackPanel)w.captions[2].Parent).Parent;
 w.previewMotion=true;Pose(b,1);Pump(190);
 var scale=(ScaleTransform)((TransformGroup)b.RenderTransform).Children[0];
 if(scale.ScaleX<=1)throw new Exception("hover");
 RippleAt(b,new Point(12,12),false,root);Pose(b,2);Pump(90);
 if(scale.ScaleX>=1||layer.Children.Count!=1)throw new Exception("down");
 Pose(b,3);w.Go(2);Pump(95);Console.WriteLine("Moving "+w.cursorY.Y);
 w.Go(4);Pump(40);w.Go(1);Pump(550);
 Console.WriteLine("Rest "+w.cursorY.Y+" waves "+layer.Children.Count+" pages "+w.stage.Children.Count);
 if(w.cursorY.Y!=72||layer.Children.Count!=0||w.stage.Children.Count!=1)throw new Exception("cleanup");
 }
 #endif
 [STAThread] static void Main(string[] args){
 try{
 #if TEST
 var w=new Desk(P.GetFullPath("demo3.xml"));w.data.RemoveAll(x=>x.Kind==1);
 w.data.Add(new Entry{Kind=1,Date=w.key,Name="整理本周项目资料",Details="汇总设计图纸和会议记录，发给项目组。\n核对版本号。",Due=w.day.AddDays(3).ToString("yyyy-MM-dd")});w.data.Add(new Entry{Kind=1,Date=w.key,Name="确认下周会议时间",Done=true,Due=w.key});
 w.data.Add(new Entry{Kind=1,Date=w.day.AddDays(3).ToString("yyyy-MM-dd"),Name="准备会议"});
 w.data.Add(new Entry{Kind=1,Date=w.day.AddDays(-3).ToString("yyyy-MM-dd"),Name="归档",Done=true});w.Save();w.data.Clear();w.Load();if(w.data.Count(x=>x.Date==w.key)!=2||Valid("file:///C:/",false)||!Valid("https://example.org",false))throw new Exception("test");
 Open(new Entry{Kind=3,Target=P.GetFullPath("Probe.exe")});
 foreach(var x in w.data.Where(x=>x.Kind>1))Console.WriteLine(x.Name+" "+Valid(x.Target,x.Kind==3));
 for(int i=0;i<6;i++){w.Go(i%5);int width=i==5?940:1140;var view=(FrameworkElement)w.Content;view.Measure(new Size(width,775));view.Arrange(new Rect(0,0,width,775));view.UpdateLayout();var bmp=new RenderTargetBitmap(width,775,96,96,PixelFormats.Pbgra32);bmp.Render(view);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using(var f=File.Create("test"+i+".png"))enc.Save(f);}
 var sample=w.data.First(x=>x.Name=="整理本周项目资料");
 if(!sample.Details.Contains("\n")||w.data.Count(x=>OnDay(x,sample.Due))!=2||w.data.Count(x=>OnDay(x,w.key))!=2)throw new Exception("deadline");
 var stamp=sample.Due;w.Edit(1,sample);w.data.Clear();w.Load();
 if(w.data.Any(x=>x.Due==stamp)||w.data.Count(x=>OnDay(x,stamp))!=1)throw new Exception("clear");
 using(var reader=new StringReader("<ArrayOfEntry><Entry><Kind>1</Kind><Name>old</Name><Date>2026-10-01</Date></Entry></ArrayOfEntry>")){
 var legacy=((List<Entry>)xml.Deserialize(reader))[0];if(legacy.Details!=""||legacy.Due!=""||legacy.Name!="old")throw new Exception("legacy");}
 Console.WriteLine("Legacy, duplicate, invalid date and clear passed");EffectsTest(w);
 #else
 RunDesktop(args);
 #endif
 }catch(Exception e){
 #if TEST
 Console.WriteLine(e);Environment.ExitCode=1;
 #else
 MessageBox.Show(e.Message,"晴序");
 #endif
 }}
}
