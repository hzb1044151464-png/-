using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

partial class Desk {
    const int PickerKey=0x5153;
    [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr h);
    [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] static extern IntPtr GetClipboardOwner();
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr w);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w,out uint pid);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern uint SendInput(uint count,KeyPacket[] packets,int size);
    [StructLayout(LayoutKind.Sequential)]
    struct KeyboardData {public ushort key,scan;public uint flags,time;public UIntPtr extra;}
    [StructLayout(LayoutKind.Sequential)]
    struct MouseData {public int x,y;public uint data,flags,time;public UIntPtr extra;}
    [StructLayout(LayoutKind.Explicit)]
    struct InputData {
        [FieldOffset(0)]public KeyboardData keyboard;
        [FieldOffset(0)]public MouseData mouse;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct KeyPacket {
        public uint type;
        public InputData data;
        public static KeyPacket Key(ushort vk,bool up){
            var p=new KeyPacket{type=1};p.data.keyboard.key=vk;p.data.keyboard.flags=up?2u:0u;return p;
        }
    }
    ClipStore clips;
    bool pickerBound,listening,writingClip,pastePending;
    uint writtenSequence;
    int captureTicket;
    Forms.ToolStripMenuItem pauseItem,openPicker;
    ClipView center,pickerView;
    Window picker;
    IntPtr pasteTarget;
    readonly DispatcherTimer cleanupTimer=new DispatcherTimer{Interval=TimeSpan.FromMinutes(10)};
    static void Later(int ms,Action f){
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};
        timer.Tick+=delegate{timer.Stop();f();};timer.Start();
    }
    void InitClips(){
        clips=new ClipStore(Path.Combine(Path.GetDirectoryName(file),"Clips"));
        cleanupTimer.Tick+=delegate{
            try{if(clips.Trim())RefreshClips();}catch{ClipProblem();}
        };
    }
    void ClipProblem(){
        clips.Warning="未能更新本地记录，请检查存储空间和权限";
        RefreshClips();
    }
    void ClipTip(string text){
        if(tray!=null&&!stopping)tray.ShowBalloonTip(2200,"晴序 · 剪贴板",text,Forms.ToolTipIcon.Info);
        if(center!=null&&page==6)center.Status.Text=text;
    }
    void SetupClipboard(Forms.ContextMenuStrip menu){
        noteMessages.AddHook(HandleClipMessage);
        openPicker=new Forms.ToolStripMenuItem("剪贴板");
        openPicker.Click+=delegate{OpenPicker(IntPtr.Zero);};
        pauseItem=new Forms.ToolStripMenuItem();
        pauseItem.Click+=delegate{if(!clips.Enabled){Reveal();Go(6);}else ToggleRecording();};
        menu.Items.Insert(3,openPicker);menu.Items.Insert(4,pauseItem);
        menu.Opening+=delegate{BindClipKeys();UpdateTrayLabels();};
        BindClipKeys();Listen(clips.Enabled);UpdateTrayLabels();cleanupTimer.Start();
    }
    void BindClipKeys(){
        var h=noteMessages.Handle;
        if(!pickerBound)pickerBound=RegisterHotKey(h,PickerKey,0x4001,0x56);
    }
    void UpdateTrayLabels(){
        if(pauseItem==null)return;
        openPicker.ShortcutKeyDisplayString=pickerBound?"Alt + V":"快捷键被占用";
        pauseItem.Text=clips.Enabled?"暂停剪贴板记录":"剪贴板记录已关闭 · 前往开启";
        tray.Text="晴序 · 剪贴板"+(clips.Enabled?"记录中":"已暂停");
    }
    void StopClipboard(){
        cleanupTimer.Stop();Listen(false);
        if(pickerBound)UnregisterHotKey(noteMessages.Handle,PickerKey);
        noteMessages.RemoveHook(HandleClipMessage);
    }
    void Listen(bool on){
        captureTicket++;
        if(on&&!listening){
            listening=AddClipboardFormatListener(noteMessages.Handle);
            if(!listening){clips.Enabled=false;clips.Warning="无法监听剪贴板，请重试";}
        }else if(!on&&listening){
            RemoveClipboardFormatListener(noteMessages.Handle);listening=false;
        }
    }
    void ToggleRecording(){
        bool was=clips.Enabled;
        clips.Enabled=!was;
        Listen(clips.Enabled);
        try{clips.Options();}catch{
            if(clips.Enabled){clips.Enabled=false;Listen(false);}
            clips.Warning="设置未能保存，请检查目录权限";
        }
        BindClipKeys();UpdateTrayLabels();RefreshClips();
    }
    IntPtr HandleClipMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
        if(stopping)return IntPtr.Zero;
        if(msg==0x0312){
            int keyId=wp.ToInt32();var target=GetForegroundWindow();
            if(keyId==PickerKey&&pickerBound){
                handled=true;Dispatcher.BeginInvoke(new Action(()=>OpenPicker(target)));
            }
        }else if(msg==0x031D&&listening&&!writingClip){
            int ticket=++captureTicket;uint sequence=GetClipboardSequenceNumber();
            if(sequence!=writtenSequence){
                IntPtr foreground=GetForegroundWindow();
                Dispatcher.BeginInvoke(new Action(()=>Capture(ticket,sequence,foreground,0)));
            }
        }
        return IntPtr.Zero;
    }
    static string ProcessLabel(IntPtr h){
        if(h==IntPtr.Zero)return "";
        uint pid;GetWindowThreadProcessId(h,out pid);
        try{using(var p=Process.GetProcessById((int)pid))return p.ProcessName;}catch{return "";}
    }
    static bool PrivateFormats(IDataObject obj){
        foreach(string name in new[]{"ExcludeClipboardContentFromMonitorProcessing","Clipboard Viewer Ignore","CanIncludeInClipboardHistory","CanUploadToCloudClipboard","Password","KeePass Password","application/x-kde-passwordManagerHint"}){
            if(!obj.GetDataPresent(name,false))continue;
            if(name!="CanIncludeInClipboardHistory"&&name!="CanUploadToCloudClipboard")return true;
            var stream=obj.GetData(name,false) as MemoryStream;
            if(stream==null||stream.Length<4||BitConverter.ToInt32(stream.ToArray(),0)==0)return true;
        }
        return false;
    }
    ClipRecord ExtractClip(IDataObject obj,string source,string foreground){
        if(!clips.Enabled||obj==null||clips.BlockedApp(source)||clips.BlockedApp(foreground)||PrivateFormats(obj))return null;
        ClipRecord result=null;
        if(obj.GetDataPresent(DataFormats.FileDrop,false)){
            var list=obj.GetData(DataFormats.FileDrop,false) as string[];
            if(list==null||list.Length==0||list.Length>1000)return null;
            result=new ClipRecord{Kind=ClipRecord.Files,Value=string.Join("\n",list)};
        }else if(obj.GetDataPresent(DataFormats.UnicodeText,false)||obj.GetDataPresent(DataFormats.Text,false)){
            string value=obj.GetData(DataFormats.UnicodeText,true) as string;
            if(ClipStore.Sensitive(value))return null;
            result=new ClipRecord{Kind=ClipRecord.Text,Value=value};
        }else if(obj.GetDataPresent(DataFormats.Bitmap,true)){
            result=ClipRecord.FromImage(obj.GetData(DataFormats.Bitmap,true) as BitmapSource);
        }
        if(result!=null)result.App=source==""?foreground:source;
        return result;
    }
    void Capture(int ticket,uint seq,IntPtr foreground,int attempt){
        if(stopping||!listening||ticket!=captureTicket||seq==writtenSequence||seq!=GetClipboardSequenceNumber())return;
        ClipRecord c;
        try{
            var source=ProcessLabel(GetClipboardOwner());var active=ProcessLabel(foreground);
            if(clips.BlockedApp(source)||clips.BlockedApp(active))return;
            c=ExtractClip(Clipboard.GetDataObject(),source,active);
        }catch{
            if(attempt<4)Later(45*(attempt+1),()=>Capture(ticket,seq,foreground,attempt+1));
            return;
        }
        if(c==null||seq!=GetClipboardSequenceNumber()||!listening||ticket!=captureTicket)return;
        try{clips.Put(c);RefreshClips();}catch{ClipProblem();}
    }

    static DataObject Payload(ClipRecord c){
        var d=new DataObject();
        if(c.Kind==ClipRecord.Files){
            var files=new System.Collections.Specialized.StringCollection();files.AddRange(c.Paths);d.SetFileDropList(files);
        }else if(c.Kind==ClipRecord.Picture){
            d.SetImage(c.Image());d.SetData("PNG",new MemoryStream(c.Png));
        }else d.SetText(c.Value,TextDataFormat.UnicodeText);
        return d;
    }
    bool CopyRecord(ClipRecord c){
        try{
            if(c.Kind==ClipRecord.Files&&c.Paths.Any(p=>!File.Exists(p)&&!Directory.Exists(p))){
                ClipTip("文件已移动或不可用，未粘贴");return false;
            }
            writingClip=true;
            Clipboard.SetDataObject(Payload(c),true);
            writtenSequence=GetClipboardSequenceNumber();
            return true;
        }catch{ClipTip("剪贴板正忙，请重试");return false;}
        finally{writingClip=false;}
    }
    void StartPaste(ClipRecord c,IntPtr target){
        if(pastePending||stopping||!clips.Items.Contains(c))return;
        if(target==IntPtr.Zero){if(CopyRecord(c))ClipTip("已复制，可用 Ctrl + V 粘贴");return;}
        SetForegroundWindow(target);
        pastePending=true;
        uint start=GetClipboardSequenceNumber();
        int tries=0;
        Action send=null;
        send=()=>{
            if(stopping||!clips.Items.Contains(c)||GetClipboardSequenceNumber()!=start){
                pastePending=false;return;
            }
            bool held=new[]{0x12,0x10,0x11,0x5B,0x5C,0x56,0x0D}.Any(k=>GetAsyncKeyState(k)<0);
            if((held||target!=GetForegroundWindow())&&++tries<20){Later(40,send);return;}
            pastePending=false;
            if(held||target!=GetForegroundWindow()){ClipTip("原窗口未就绪，未粘贴");return;}
            if(!CopyRecord(c))return;
            var keys=new[]{KeyPacket.Key(0x11,false),KeyPacket.Key(0x56,false),KeyPacket.Key(0x56,true),KeyPacket.Key(0x11,true)};
            if(target!=GetForegroundWindow()||writtenSequence!=GetClipboardSequenceNumber()||
                SendInput(4,keys,Marshal.SizeOf(typeof(KeyPacket)))!=4){
                ClipTip("已复制，请在目标窗口按 Ctrl + V");return;
            }
        };
        Later(55,send);
    }
}
