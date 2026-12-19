using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms=System.Windows.Forms;
using System.Threading;
using System.Windows.Interop;
using System.Runtime.InteropServices;

partial class Desk {
    const int QuickNoteId=0x5152;
    [DllImport("user32.dll",SetLastError=true)]
    static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint vk);
    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    HwndSource noteMessages;
    bool registered;
    void QuickNote(){
        if(stopping)return;
        var blank=windows.Keys.FirstOrDefault(e=>string.IsNullOrWhiteSpace(e.Name)
            &&string.IsNullOrWhiteSpace(e.Details)&&e.Note.Pictures.Count==0);
        if(blank!=null)ShowNote(blank);else NewNote();
    }
    IntPtr OnNoteKey(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
        if(msg==0x0312&&wp.ToInt32()==QuickNoteId&&registered){
            handled=true;
            Dispatcher.BeginInvoke(new Action(QuickNote));
        }
        return IntPtr.Zero;
    }
    void SetUpNoteKey(Forms.ToolStripMenuItem item){
        // A message-only window also works when starting directly in the tray.
        noteMessages=new HwndSource(new HwndSourceParameters("QingXu.QuickNote"){
            ParentWindow=new IntPtr(-3),WindowStyle=0,Width=0,Height=0});
        noteMessages.AddHook(OnNoteKey);
        Action bind=()=>{
            if(!registered)registered=RegisterHotKey(noteMessages.Handle,QuickNoteId,0x4001,0x52);
            item.ShortcutKeyDisplayString=registered?"Alt + R":"Alt + R 不可用";
        };
        bind();
        if(!registered)tray.ShowBalloonTip(3500,"Alt + R 暂不可用","请检查其他软件是否占用此快捷键。释放后右键托盘图标可重试。",Forms.ToolTipIcon.Warning);
        tray.ContextMenuStrip.Opening+=delegate{bind();};
        Application.Current.Exit+=delegate{
            StopClipboard();if(registered)UnregisterHotKey(noteMessages.Handle,QuickNoteId);
            registered=false;noteMessages.Dispose();
        };
    }
    Forms.NotifyIcon tray;
    bool stopping, explained;
    const string StartupPath=@"Software\Microsoft\Windows\CurrentVersion\Run";
    const string StartupName="QingXuDesk";
    static string StartupCommand {
        get { return "\""+typeof(Desk).Assembly.Location+"\" --tray"; }
    }
    static bool StartupEnabled() {
        using(var k=Registry.CurrentUser.OpenSubKey(StartupPath))
            return k!=null && string.Equals(k.GetValue(StartupName) as string,StartupCommand,StringComparison.OrdinalIgnoreCase);
    }
    static void ChangeStartup() {
        try {
            bool enabled=StartupEnabled();
            using(var k=Registry.CurrentUser.CreateSubKey(StartupPath)){
                if(enabled)k.DeleteValue(StartupName,false);
                else k.SetValue(StartupName,StartupCommand,RegistryValueKind.String);
            }
        }catch(Exception e){MessageBox.Show(e.Message,"无法更改开机自启");}
    }
    void Reveal(){
        if(stopping)return;
        if(!IsVisible)Show();
        if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
        Activate();
        foreach(Window dialog in OwnedWindows)if(dialog.IsVisible)dialog.Activate();
    }
    void ExitDesktop(){
        if(stopping)return;
        stopping=true;
        if(!Save()){stopping=false;return;}
        Application.Current.Shutdown();
    }
    void SetupTray(){
        var menu=new Forms.ContextMenuStrip();
        menu.Items.Add("打开晴序",null,(o,e)=>Reveal());
        var quick=new Forms.ToolStripMenuItem("新建便签");
        quick.Click+=delegate{QuickNote();};menu.Items.Add(quick);
        menu.Items.Add("灵感便签",null,(o,e)=>{Reveal();Go(5);});
        menu.Items.Add(new Forms.ToolStripSeparator());
        var startup=new Forms.ToolStripMenuItem("开机自启（登录后驻留托盘）");
        startup.Click+=delegate{ChangeStartup();};
        menu.Items.Add(startup);
        menu.Opening+=delegate{try{startup.Checked=StartupEnabled();}catch{startup.Enabled=false;}};
        menu.Items.Add("退出晴序",null,(o,e)=>ExitDesktop());
        tray=new Forms.NotifyIcon{
            Text="晴序 · 左键打开，右键管理",
            Icon=System.Drawing.Icon.ExtractAssociatedIcon(typeof(Desk).Assembly.Location),
            ContextMenuStrip=menu,Visible=true
        };
        SetUpNoteKey(quick);SetupClipboard(menu);
        tray.MouseClick+=delegate(object o,Forms.MouseEventArgs e){if(e.Button==Forms.MouseButtons.Left)Reveal();};
        tray.BalloonTipClicked+=delegate{Reveal();};
        Closing+=delegate(object o,System.ComponentModel.CancelEventArgs e){
            if(stopping)return;
            e.Cancel=true;Hide();
            if(!explained){
                explained=true;
                tray.ShowBalloonTip(2400,"晴序仍在运行","点击托盘小猫恢复窗口，右键可设置自启或退出。",Forms.ToolTipIcon.Info);
            }
        };
        Application.Current.SessionEnding+=delegate{stopping=true;Save();};
        Application.Current.Exit+=delegate{
            tray.Visible=false;var icon=tray.Icon;tray.Dispose();icon.Dispose();menu.Dispose();
        };
    }
    static void RunDesktop(string[] args) {
        bool quiet=args.Contains("--tray");
        using(var mutex=new Mutex(false,@"Local\QingXuDesk2026"))
        using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\QingXuDesk_Show")){
            bool acquired;
            try{acquired=mutex.WaitOne(0);}catch(AbandonedMutexException){acquired=true;}
            if(!acquired){if(!quiet)signal.Set();return;}
            try {
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                var desk=new Desk(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"QingXuDesk","data.xml"));
                app.MainWindow=desk;
                desk.SetupTray();
                var listener=ThreadPool.RegisterWaitForSingleObject(signal,(s,t)=>desk.Dispatcher.BeginInvoke(new Action(desk.Reveal)),null,-1,false);
                try {
                    if(!quiet)desk.Show();
                    desk.RestoreNotes();
                    app.Run();
                }finally{listener.Unregister(null);}
            }finally{mutex.ReleaseMutex();}
        }
    }

    int ImportPrograms(string[] paths){
        int count=0;
        foreach(var path in paths){
            if(string.IsNullOrWhiteSpace(path)||!Valid(path,true))continue;
            if(data.Any(x=>x.Kind==3&&string.Equals(x.Target,path,StringComparison.OrdinalIgnoreCase)))continue;
            data.Insert(0,new Entry{Kind=3,Name=Path.GetFileNameWithoutExtension(path),Target=path});count++;
        }
        if(count>0){page=3;Refresh();}
        return count;
    }
    void EnableDrops(){
        AllowDrop=true;
        var root=(Grid)Content;
        var hint=Box(Text("",15,white,true),blue,16,22);
        hint.IsHitTestVisible=false;hint.VerticalAlignment=VerticalAlignment.Bottom;
        hint.HorizontalAlignment=HorizontalAlignment.Center;hint.Margin=new Thickness(0,0,0,22);
        hint.Visibility=Visibility.Collapsed;root.Children.Add(hint);
        var hide=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(2400)};
        hide.Tick+=delegate{hide.Stop();hint.Visibility=Visibility.Collapsed;};
        Action<string> say=s=>{((TextBlock)hint.Child).Text=s;hint.Visibility=Visibility.Visible;hide.Stop();hide.Start();};
        PreviewDragOver+=delegate(object o,DragEventArgs e){
            if(!e.Data.GetDataPresent(DataFormats.FileDrop))return;
            e.Handled=true;e.Effects=e.AllowedEffects & DragDropEffects.Copy;
            say("松开即可添加软件 · 支持 .exe 和 .lnk");
        };
        PreviewDragLeave+=delegate{hint.Visibility=Visibility.Collapsed;};
        PreviewDrop+=delegate(object o,DragEventArgs e){
            if(!e.Data.GetDataPresent(DataFormats.FileDrop))return;
            e.Handled=true;e.Effects=e.AllowedEffects & DragDropEffects.Copy;
            if(e.Effects==DragDropEffects.None)return;
            try{
                var files=(string[])e.Data.GetData(DataFormats.FileDrop);
                int n=ImportPrograms(files);
                say("已添加 "+n+" 个软件"+(n<files.Length?" · 跳过 "+(files.Length-n)+" 个重复或不支持的文件":""));
            }catch(Exception ex){say("添加失败："+ex.Message);}
        };
    }
}
