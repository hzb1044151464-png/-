using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

partial class Desk {
    readonly Dictionary<string,Task<BitmapSource>> logos=new Dictionary<string,Task<BitmapSource>>();
    readonly Dictionary<string,DateTime> attempts=new Dictionary<string,DateTime>();
    static readonly SemaphoreSlim slots=new SemaphoreSlim(4);

    // Contact only the saved origin and its declared icons. Do not send bookmark paths,
    // credentials, cookies or browser history to a favicon lookup service.
    static byte[] Fetch(Uri url,int limit,out Uri final){
        final=url;
        for(int hop=0;hop<4;hop++){
            if((final.Scheme!="http"&&final.Scheme!="https")||final.UserInfo.Length!=0)return null;
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            var request=(HttpWebRequest)WebRequest.Create(final);
            request.UserAgent="Mozilla/5.0 (Windows NT 10.0; Win64; x64) QingXu/1.0";
            request.Timeout=4500;request.ReadWriteTimeout=4500;
            request.AllowAutoRedirect=false;
            request.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
            using(var response=(HttpWebResponse)request.GetResponse()){
                if((int)response.StatusCode>=300){
                    var next=new Uri(final,response.Headers["Location"]);
                    if(final.Scheme=="https"&&next.Scheme!="https")return null;
                    final=next;continue;
                }
                using(var input=response.GetResponseStream())
                using(var output=new MemoryStream()){
                    byte[] buf=new byte[8192];int n;
                    while(output.Length<limit&&(n=input.Read(buf,0,Math.Min(buf.Length,limit-(int)output.Length)))>0)output.Write(buf,0,n);
                    return output.ToArray();
                }
            }
        }
        return null;
    }
    static BitmapSource DecodeLogo(byte[] bytes){
        if(bytes==null||bytes.Length<8)return null;
        using(var ms=new MemoryStream(bytes)){
            var d=BitmapDecoder.Create(ms,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.OnLoad);
            var f=d.Frames.Where(x=>x.PixelWidth>=8&&x.PixelHeight>=8&&x.PixelWidth<=2048&&x.PixelHeight<=2048)
                .OrderBy(x=>Math.Abs(x.PixelWidth-64)).FirstOrDefault();
            if(f==null)return null;f.Freeze();return f;
        }
    }
    static string AttributeValue(string tag,string name){
        var m=Regex.Match(tag,@"\s"+name+@"\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+))",RegexOptions.IgnoreCase);
        return WebUtility.HtmlDecode(m.Groups[1].Value+m.Groups[2].Value+m.Groups[3].Value);
    }
    static IEnumerable<Uri> IconLinks(Uri page,string html){
        foreach(Match m in Regex.Matches(html,@"<link\b[^>]{1,2048}>",RegexOptions.IgnoreCase)){
            string rel=AttributeValue(m.Value,"rel"),href=AttributeValue(m.Value,"href");
            Uri u;
            if(!Regex.IsMatch(rel,@"\bicon\b",RegexOptions.IgnoreCase)||href==""||!Uri.TryCreate(page,href,out u))continue;
            if(u.Scheme!="https"&&!(u.Scheme=="http"&&u.Host==page.Host&&page.Scheme=="http"))continue;
            if(!u.AbsolutePath.EndsWith(".svg",StringComparison.OrdinalIgnoreCase))yield return u;
        }
    }
    static BitmapSource DownloadLogo(Uri origin){
        Uri end;
        try{
            var logo=DecodeLogo(Fetch(new Uri(origin,"/favicon.ico"),1048576,out end));
            if(logo!=null)return logo;
        }catch{}
        byte[] page=Fetch(origin,300000,out end);
        if(page==null)return null;
        foreach(var u in IconLinks(end,Encoding.UTF8.GetString(page)).Distinct().Take(4)){
            try{Uri unused;var icon=DecodeLogo(Fetch(u,1048576,out unused));if(icon!=null)return icon;}catch{}
        }
        return null;
    }
    static BitmapSource CachedLogo(Uri origin,string dir){
        slots.Wait();
        try{
            string id;
            using(var hash=System.Security.Cryptography.SHA256.Create())
                id=BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(origin.AbsoluteUri))).Replace("-","");
            var path=Path.Combine(dir,id+".png");
            BitmapSource existing=null;
            try{
                if(File.Exists(path)){
                    existing=DecodeLogo(File.ReadAllBytes(path));
                    if(existing!=null&&File.GetLastWriteTimeUtc(path)>DateTime.UtcNow.AddDays(-14))return existing;
                }
            }catch{}
            BitmapSource fresh=null;
            try{fresh=DownloadLogo(origin);}catch{}
            if(fresh==null)return existing;
            try{
                Directory.CreateDirectory(dir);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(fresh));
                using(var f=File.Create(path))png.Save(f);
            }catch{}
            return fresh;
        }finally{slots.Release();}
    }
    void SiteLogo(string address,Grid holder){
#if !TEST
        Uri url;
        if(!Uri.TryCreate(address,UriKind.Absolute,out url)||url.UserInfo.Length!=0)return;
        var origin=new Uri(url.GetLeftPart(UriPartial.Authority)+"/");
        string key=origin.AbsoluteUri;
        Task<BitmapSource> job;
        if(!logos.TryGetValue(key,out job)||(job.IsCompleted&&attempts[key]<DateTime.UtcNow.AddMinutes(-15))){
            attempts[key]=DateTime.UtcNow;
            string dir=Path.Combine(Path.GetDirectoryName(file),"SiteIcons");
            job=logos[key]=Task.Run(()=>CachedLogo(origin,dir));
        }
        Action paint=()=>{
            if(job.Status!=TaskStatus.RanToCompletion||job.Result==null)return;
            var icon=new Image{Source=job.Result,Width=35,Height=35,Stretch=Stretch.Uniform};
            RenderOptions.SetBitmapScalingMode(icon,BitmapScalingMode.HighQuality);
            holder.Children.Clear();holder.Children.Add(icon);
        };
        if(job.IsCompleted)paint();
        else job.ContinueWith(t=>{if(!Dispatcher.HasShutdownStarted)Dispatcher.BeginInvoke(paint);});
#endif
    }
}
