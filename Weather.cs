using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Device.Location;
using System.Globalization;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using H=System.Windows.HorizontalAlignment;

partial class Desk {
    public class Place {
        public string name {get;set;}
        public string admin1 {get;set;}
        public string country {get;set;}
        public double latitude {get;set;}
        public double longitude {get;set;}
        public bool Valid(){return Math.Abs(latitude)<=90&&Math.Abs(longitude)<=180;}
    }
    class Places {public Place[] results {get;set;}}
    class Forecast {public Reading current {get;set;}}
    class Reading {
        public double? temperature_2m {get;set;}
        public int? weather_code {get;set;}
        public string Caption(){
            if(!temperature_2m.HasValue||!weather_code.HasValue)throw new InvalidDataException();
            int n=weather_code.Value;
            var label=n==0?"晴":n==1?"少云":n==2?"多云":n==3?"阴":n==45||n==48?"雾":
                n>=51&&n<=55?"毛毛雨":n==56||n==57||n==66||n==67?"冻雨":
                n==61?"小雨":n==63?"中雨":n==65?"大雨":n>=71&&n<=77?"下雪":
                n>=80&&n<=82?"阵雨":n==85||n==86?"阵雪":n==95?"雷雨":n==96||n==99?"雷暴冰雹":"气温";
            return label+"  "+Math.Round(temperature_2m.Value,1).ToString("0.#",CultureInfo.InvariantCulture)+"°C";
        }
    }
    static T WeatherJson<T>(string url){
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        var request=(HttpWebRequest)WebRequest.Create(url);
        request.Timeout=10000;request.ReadWriteTimeout=10000;request.AllowAutoRedirect=false;
        request.UserAgent="QingXuDesk/1.0";request.AutomaticDecompression=DecompressionMethods.GZip;
        using(var response=request.GetResponse())
        using(var reader=new StreamReader(response.GetResponseStream())){
            var buffer=new char[65536];
            int length=reader.ReadBlock(buffer,0,buffer.Length);
            if(length==buffer.Length)throw new InvalidDataException();
            return new JavaScriptSerializer().Deserialize<T>(new string(buffer,0,length));
        }
    }
    static Place[] FindCities(string text){
        var result=WeatherJson<Places>("https://geocoding-api.open-meteo.com/v1/search?name="+Uri.EscapeDataString(text)+"&count=5&language=zh");
        return (result.results??new Place[0]).Where(p=>p.Valid()&&!string.IsNullOrEmpty(p.name)).ToArray();
    }
    static string WeatherAt(Place p){
        string address=string.Format(CultureInfo.InvariantCulture,
            "https://api.open-meteo.com/v1/forecast?latitude={0:F1}&longitude={1:F1}&current=temperature_2m,weather_code",
            p.latitude,p.longitude);
        return WeatherJson<Forecast>(address).current.Caption();
    }
    static async Task<Place> Locate(){
        try{
            using(var watcher=new GeoCoordinateWatcher(GeoPositionAccuracy.Default)){
                // TryStart can succeed with NoData while Windows is acquiring its first fix.
                var elapsed=System.Diagnostics.Stopwatch.StartNew();
                bool started=watcher.TryStart(false,TimeSpan.FromSeconds(9));
                while(true){
                    if(watcher.Permission==GeoPositionPermission.Denied||watcher.Status==GeoPositionStatus.Disabled)
                        throw new UnauthorizedAccessException();
                    if(!started)return null;
                    var pos=watcher.Position.Location;
                    if(pos!=null&&!pos.IsUnknown)
                        return new Place{name="当前位置",latitude=Math.Round(pos.Latitude,1),longitude=Math.Round(pos.Longitude,1)};
                    if(elapsed.ElapsedMilliseconds>=15000)return null;
                    await Task.Delay(200).ConfigureAwait(false);
                }
            }
        }catch(UnauthorizedAccessException){throw;}
        catch(Exception){return null;}
    }

    string CityPath {get{return System.IO.Path.Combine(System.IO.Path.GetDirectoryName(file),"weather-city.json");}}
    Place chosenCity;
    Border weatherButton;
    TextBlock weatherLabel;
    string weatherNow="",weatherError="";
    DateTime weatherChecked=DateTime.MinValue,weatherNext=DateTime.MinValue;
    int weatherId;
    bool weatherBusy;
    void InitWeather(){
#if !TEST
        try{
            if(File.Exists(CityPath)){
                var p=new JavaScriptSerializer().Deserialize<Place>(File.ReadAllText(CityPath));
                if(p!=null&&p.Valid()&&!string.IsNullOrWhiteSpace(p.name))chosenCity=p;
            }
        }catch(Exception){}
        IsVisibleChanged+=delegate{Dispatcher.BeginInvoke(new Action(()=>UpdateWeather()));};
        StateChanged+=delegate{UpdateWeather();};
#endif
    }
    void PaintWeather(){
        if(weatherButton==null)return;
        string city=chosenCity==null?"当前位置":chosenCity.name;
        var stale=weatherError!=""||DateTime.Now-weatherChecked>TimeSpan.FromHours(1);
        weatherLabel.Text=weatherNow!=""?(stale?"上次 ":"")+weatherNow:
            weatherBusy?(chosenCity==null?"定位中…":"更新中…"):weatherError==""?"查看天气":weatherError;
        weatherButton.ToolTip=city+(weatherNow==""?"":"  ·  "+weatherChecked.ToString("M月d日 HH:mm")+" 更新")+
            (weatherError==""?"":"\n"+weatherError)+"\n点击切换城市或刷新  ·  Open-Meteo";
    }
    Border WeatherChip(){
        weatherLabel=Text("",13,"#254E37",true);
        weatherButton=Btn(weatherLabel,WeatherSettings,"#E0F7EFE5",11,6);
        weatherButton.VerticalAlignment=VerticalAlignment.Center;weatherButton.HorizontalAlignment=H.Left;
        weatherButton.Margin=new Thickness(12,0,0,0);
        PaintWeather();UpdateWeather();return weatherButton;
    }
    async void UpdateWeather(bool force=false){
        if(!force&&(page!=0||day!=DateTime.Today||!IsVisible||WindowState==WindowState.Minimized||weatherBusy||DateTime.Now<weatherNext))return;
        var ticket=++weatherId;
        weatherBusy=true;weatherError="";PaintWeather();
        try{
            Place place=chosenCity??await Task.Run(()=>Locate());
            if(ticket!=weatherId||stopping)return;
            if(place==null){weatherError="定位重试";return;}
            var result=await Task.Run(()=>WeatherAt(place));
            if(ticket!=weatherId||stopping)return;
            weatherNow=result;weatherChecked=DateTime.Now;
        }catch(UnauthorizedAccessException){if(ticket==weatherId)weatherError="定位受限";}
        catch(Exception){if(ticket==weatherId)weatherError="天气离线";}
        finally{
            if(ticket==weatherId){
                weatherBusy=false;
                weatherNext=DateTime.Now.AddMinutes(weatherError==""?30:weatherError=="定位重试"?1:10);
                PaintWeather();
            }
        }
    }
    void WeatherSettings(){
        var dialog=new Window{Owner=this,Title="天气位置",FontFamily=FontFamily,Width=410,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,
            ShowInTaskbar=false,SizeToContent=SizeToContent.Height,UseLayoutRounding=true};
        var panel=Stack();Add(panel,Row(Text("天气位置",21,ink,true),WindowKey("E8BB","关闭",dialog.Close)));
        var info=Text(chosenCity==null?"自动定位 · Windows 位置服务":"当前城市 · "+chosenCity.name,14,blue,true);
        Add(panel,Row(info,Btn(Text("刷新",13,blue),()=>{dialog.Close();UpdateWeather(true);},sky,14,7)),12);
        var status=Text(weatherError=="定位受限"?"请在 Windows 设置 → 隐私和安全性 → 位置中允许定位，或手动选择城市。":
            weatherError=="定位重试"?"暂时没收到位置。可点刷新重试，或手动选择城市。":
            weatherError==""?"":"天气更新失败，请检查网络后刷新。",13,muted);status.TextWrapping=TextWrapping.Wrap;
        Action<Place> choose=p=>{
            try{
                if(p==null)File.Delete(CityPath);
                else{
                    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(CityPath));
                    File.WriteAllText(CityPath,new JavaScriptSerializer().Serialize(p));
                }
            }catch(Exception){status.Text="无法保存，请检查本机数据目录权限。";return;}
            chosenCity=p;weatherNow="";dialog.Close();UpdateWeather(true);
        };
        var note=Text("自动定位需要 Windows 位置权限。仅向 Open-Meteo 发送保留一位小数的经纬度，不保存定位记录。",12,muted);
        note.TextWrapping=TextWrapping.Wrap;note.LineHeight=20;Add(panel,note,10);
        Add(panel,Btn(Text("使用自动定位",14,white,true),()=>choose(null),blue,16,10),12);
        var input=Input("");input.MaxLength=48;
        var results=Stack();
        bool searching=false;
        Func<Task> search=async ()=>{
            var text=input.Text.Trim();if(searching)return;
            results.Children.Clear();
            if(text.Length<2){status.Text="请输入至少两个字，例如「北京」。";return;}
            searching=true;input.IsReadOnly=true;status.Text="正在搜索…";
            try{
                var places=await Task.Run(()=>FindCities(text));
                if(!dialog.IsVisible)return;
                status.Text=places.Length==0?"没有找到，试试去掉「市」或输入拼音。":"选择一个城市";
                foreach(var p in places){
                    var title=string.Join(" · ",new[]{p.name,p.admin1,p.country}.Where(t=>!string.IsNullOrEmpty(t)).Distinct());
                    Add(results,Btn(Text(title,14,ink),()=>choose(p),white,12,8,title),5);
                }
            }catch(Exception){status.Text="搜索失败，请检查网络后重试。";}
            finally{searching=false;input.IsReadOnly=false;}
        };
        var button=Btn(Text("搜索",14,blue,true),async ()=>await search(),sky,16,10);
        button.Margin=new Thickness(10,0,0,0);Add(panel,Row(Field(input,"输入城市名称",false),button),16);
        Add(panel,status,8);Add(panel,results);
        var credit=Text("天气数据  Open-Meteo   ·   地名  GeoNames",12,muted);
        Add(panel,Btn(credit,()=>Open(new Entry{Kind=4,Target="https://open-meteo.com/"}),"Transparent",0,4),9);
        input.KeyDown+=async (sender,e)=>{if(e.Key==Key.Enter)await search();};
        dialog.PreviewKeyDown+=(sender,e)=>{if(e.Key==Key.Escape)dialog.Close();};
        Chrome(dialog,Surface(Box(panel,"#F6FBF4",24,0)),false);
        dialog.ShowDialog();
    }
}
