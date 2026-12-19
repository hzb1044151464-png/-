using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;

internal sealed class ClipRecord {
    public const int Text=1,Picture=2,Files=3;
    public string Id=Guid.NewGuid().ToString("N"),Value="",App="";
    public int Kind;
    public byte[] Png;
    public bool Star;
    public DateTime When=DateTime.UtcNow;
    public int Size {get{return Png==null?Encoding.UTF8.GetByteCount(Value):Png.Length;}}
    public string[] Paths {get{return Value.Split('\n');}}
    public string TypeName {get{return Kind==Text?"文字":Kind==Picture?"图片":"文件";}}
    public string Label {
        get {
            if(Kind==Picture)return "图片  ·  "+Math.Max(1,Size/1024)+" KB";
            if(Kind==Files){
                var parts=Paths;string first=Path.GetFileName(parts[0]);
                return (first.Length==0?parts[0]:first)+(parts.Length>1?"  等 "+parts.Length+" 项":"");
            }
            return Value.Substring(0,Math.Min(240,Value.Length)).Trim().Replace("\r","").Replace('\n',' ');
        }
    }
    public bool Same(ClipRecord other){
        return other.Kind==Kind&&Value==other.Value&&
            (Kind!=Picture||(Png.Length==other.Png.Length&&Png.SequenceEqual(other.Png)));
    }
    BitmapSource small;
    public BitmapSource Image(bool preview=false){
        if(preview&&small!=null)return small;
        using(var ms=new MemoryStream(Png)){
            var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;
            b.StreamSource=ms;if(preview){
                var header=BitmapFrame.Create(ms,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
                if(header.PixelWidth>=header.PixelHeight)b.DecodePixelWidth=Math.Min(header.PixelWidth,120);
                else b.DecodePixelHeight=Math.Min(header.PixelHeight,120);
                ms.Position=0;
            }
            b.EndInit();b.Freeze();if(preview)small=b;return b;
        }
    }
    public static ClipRecord FromImage(BitmapSource image){
        if(image==null||(long)image.PixelWidth*image.PixelHeight>20000000)return null;
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(image));
        using(var ms=new MemoryStream()){
            enc.Save(ms);if(ms.Length>ClipStore.MaxItem)return null;
            return new ClipRecord{Kind=Picture,Png=ms.ToArray()};
        }
    }
}

// Separate files avoid rewriting a large image history for each small copy.
// Only random IDs are visible in file names. Never persist a plaintext staging file.
internal sealed class ClipStore {
    public const int MaxItem=8*1024*1024;
    public readonly List<ClipRecord> Items=new List<ClipRecord>();
    public int Days=7,Limit=200,Capacity=100;
    public bool Enabled;
    public string Exclude="KeePass, KeePassXC, 1Password, Bitwarden, LastPass, Dashlane, Enpass";
    public string Warning="";
    readonly string dir;
    public ClipStore(string directory){
        dir=directory;
        if(!Directory.Exists(dir))return;
        try{
            if(File.Exists(Location("options"))){
                using(var r=Reader(Location("options"))){
                    bool on=r.ReadBoolean();Days=r.ReadInt32();Limit=r.ReadInt32();Capacity=r.ReadInt32();Exclude=r.ReadString();
                    Enabled=on;
                }
            }
            foreach(string path in Directory.GetFiles(dir,"*.clip")){
                string id=Path.GetFileNameWithoutExtension(path);
                Guid g;if(!Guid.TryParseExact(id,"N",out g))continue;
                try{
                    using(var r=Reader(path)){
                        var c=new ClipRecord{Id=id,Kind=r.ReadInt32(),When=DateTime.FromBinary(r.ReadInt64()),Star=r.ReadBoolean(),App=r.ReadString(),Value=r.ReadString()};
                        if(c.Kind==ClipRecord.Picture){int size=r.ReadInt32();if(size<=0||size>MaxItem)continue;c.Png=r.ReadBytes(size);if(c.Png.Length!=size)continue;}
                        if(c.Kind>=1&&c.Kind<=3)Items.Add(c);
                    }
                }catch{Warning="部分记录无法读取，已跳过";}
            }
            Items.Sort((a,b)=>b.When.CompareTo(a.When));Trim();
        }catch{Enabled=false;Warning="无法读取剪贴板设置，记录已暂停";}
    }
    string Location(string id){return Path.Combine(dir,id+".bin");}
    static BinaryReader Reader(string path){
        return new BinaryReader(new MemoryStream(ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser)));
    }
    void Write(string path,Action<BinaryWriter> fill){
        Directory.CreateDirectory(dir);
        using(var ms=new MemoryStream()){
            using(var writer=new BinaryWriter(ms)){fill(writer);}
            var cipher=ProtectedData.Protect(ms.ToArray(),null,DataProtectionScope.CurrentUser);
            string temp=path+".tmp";
            try{
                File.WriteAllBytes(temp,cipher);
                if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
    }
    public void Options(){
        Write(Location("options"),w=>{w.Write(Enabled);w.Write(Days);w.Write(Limit);w.Write(Capacity);w.Write(Exclude);});
    }
    string RecordPath(ClipRecord c){return Path.Combine(dir,c.Id+".clip");}
    void Save(ClipRecord c){
        Write(RecordPath(c),w=>{
            w.Write(c.Kind);w.Write(c.When.ToBinary());w.Write(c.Star);w.Write(c.App);w.Write(c.Value);
            if(c.Kind==ClipRecord.Picture){w.Write(c.Png.Length);w.Write(c.Png);}
        });
    }
    public bool BlockedApp(string name){
        return !string.IsNullOrEmpty(name)&&Exclude.Split(new[]{',','，',';','；','\n','\r'},StringSplitOptions.RemoveEmptyEntries)
            .Any(x=>string.Equals(Regex.Replace(x.Trim(),@"(?i)\.exe$",""),name,StringComparison.OrdinalIgnoreCase));
    }
    public static bool Sensitive(string text){
        if(string.IsNullOrWhiteSpace(text)||text.Length>524288||text.Contains("\0"))return true;
        string s=text.Trim();
        if(Regex.IsMatch(s,@"^(?:\d[ -]?){4,8}$|^(?:\d[ -]?){13,19}$"))return true;
        if(Regex.IsMatch(s,@"(?i)验证码|动态口令|一次性密码|密码\s*[:：=]|-----BEGIN [^-\r\n]*PRIVATE KEY|(?:password|passwd|api[_-]?key|access[_-]?token|secret|otp)\s*[:=]|bearer\s+[\w.-]+|(?:sk-|gh[pousr]_|github_pat_)[\w-]{14,}"))return true;
        return s.Length>=16&&s.Length<=128&&Regex.IsMatch(s,@"^[A-Za-z0-9+_/=.-]+$")&&Regex.IsMatch(s,"[a-z]")&&Regex.IsMatch(s,"[A-Z]")&&Regex.IsMatch(s,"[0-9]");
    }
    public ClipRecord Put(ClipRecord c){
        if(c==null||c.Size>MaxItem||c.Size==0)return null;
        var old=Items.FirstOrDefault(x=>x.Same(c));
        if(old!=null){c.Id=old.Id;c.Star=c.Star||old.Star;}
        Save(c);
        if(old!=null){
            Items.Remove(old);
        }
        Items.Insert(0,c);
        Trim();return c;
    }
    public void Favorite(ClipRecord c){
        if(!Items.Contains(c))return;
        c.Star=!c.Star;
        try{Save(c);}catch{c.Star=!c.Star;throw;}
        Trim();
    }
    public void Remove(ClipRecord c){
        File.Delete(RecordPath(c));Items.Remove(c);
    }
    public bool Trim(){
        long bytes=0;int count=0;int before=Items.Count;
        foreach(var c in Items.Where(x=>!x.Star).ToList()){
            if(c.When<DateTime.UtcNow.AddDays(-Days)||count>=Limit||bytes+c.Size>Capacity*1048576L)Remove(c);
            else{bytes+=c.Size;count++;}
        }
        return before!=Items.Count;
    }
}
