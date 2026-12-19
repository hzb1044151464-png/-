using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;

partial class Desk {
    // A soft diffuse backdrop remains inside the window's existing rounded clip.
    static Brush FrostBackground(){
        var drawing=new DrawingGroup();
        using(var dc=drawing.Open()){
            dc.DrawRectangle(B("#F4F9F3"),null,new Rect(0,0,100,100));
            Action<string,double,double,double> glow=(color,x,y,r)=>{
                var tint=((SolidColorBrush)B(color)).Color;
                var fade=Color.FromArgb(0,tint.R,tint.G,tint.B);
                dc.DrawEllipse(new RadialGradientBrush(tint,fade),null,new Point(x,y),r,r);
            };
            dc.PushClip(new RectangleGeometry(new Rect(0,0,100,100)));
            glow("#B6D1EBC5",23,21,48);glow("#C3B5E7EB",88,31,52);
            glow("#9FECE0F6",75,91,36);glow("#B0D4F0D1",8,93,42);
            dc.Pop();
        }
        drawing.Freeze();return new DrawingBrush(drawing);
    }
    static Border Frost(UIElement content,string tint,double pad,double radius){
        var box=Box(content,white,0,radius,"#EFFFFFFF");
        box.Padding=new Thickness(Math.Max(0,pad-1));
        var c=((SolidColorBrush)B(tint)).Color;
        var light=Color.FromArgb(211,(byte)((c.R+255)/2),(byte)((c.G+255)/2),(byte)((c.B+255)/2));
        box.Background=new LinearGradientBrush(light,Color.FromArgb(146,c.R,c.G,c.B),62);
        return box;
    }
    readonly Dictionary<Entry,Action<bool>> finishVisuals=new Dictionary<Entry,Action<bool>>();
    readonly DispatcherTimer finishTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(470)};
    Dictionary<object,string> lastNumbers=new Dictionary<object,string>(),numbers=new Dictionary<object,string>();
    Dictionary<object,double> barValues=new Dictionary<object,double>(),oldBars=new Dictionary<object,double>();
    TextBox quickInput;
    void FinishSort(){
        var input=quickInput;bool focused=input!=null&&input.IsKeyboardFocused;
        Draw();
        if(input==null||quickInput==null)return;
        quickInput.Text=input.Text;
        if(focused)quickInput.Focus();
        quickInput.Select(input.SelectionStart,input.SelectionLength);
    }
    void FillProgress(Border fill,object id,double fraction){
        fill.HorizontalAlignment=H.Stretch;
        double before;
        barValues[id]=fraction;
        if(!Motion||!oldBars.TryGetValue(id,out before))before=fraction;
        var scale=new ScaleTransform(before,1);
        fill.RenderTransform=scale;
        if(before!=fraction)scale.BeginAnimation(ScaleTransform.ScaleXProperty,
            new DoubleAnimation(before,fraction,Ms(360)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
    }
    void BeginView(){
        quickInput=null;weatherButton=null;weatherLabel=null;
        oldBars=displayed==page?barValues:new Dictionary<object,double>();
        barValues=new Dictionary<object,double>();
        finishTimer.Stop();finishVisuals.Clear();
        lastNumbers=displayed==page?numbers:new Dictionary<object,string>();
        numbers=new Dictionary<object,string>();
    }
    // Only the changed digits roll. Slashes, units and unchanged places stay put.
    FrameworkElement CountText(object id,string value,double size,string color,bool bold=false){
        string old;numbers[id]=value;
        if(!Motion||!lastNumbers.TryGetValue(id,out old)||old==value)return Text(value,size,color,bold);
        var row=Stack(true);row.VerticalAlignment=V.Center;
        var pattern=new System.Text.RegularExpressions.Regex(@"[0-9]+|[^0-9]+");
        var a=pattern.Matches(old);var b=pattern.Matches(value);
        if(a.Count!=b.Count)return Text(value,size,color,bold);
        for(int i=0;i<b.Count;i++){
            string before=a[i].Value,after=b[i].Value;int p,q;
            if(before==after||!int.TryParse(before,out p)||!int.TryParse(after,out q)){
                Add(row,Text(after,size,color,bold));continue;
            }
            var length=Math.Max(before.Length,after.Length);
            before=before.PadLeft(length);after=after.PadLeft(length);
            for(int j=0;j<length;j++){
                string next=after[j].ToString(),prev=before[j].ToString();
                if(prev==next){Add(row,Text(next,size,color,bold));continue;}
                var cell=new Grid{ClipToBounds=true,VerticalAlignment=V.Center};
                double step=(q>p?1:-1)*size*1.6;
                var current=Text(next.Trim(),size,color,bold);
                var from=Text(prev.Trim(),size,color,bold);
                var incoming=new TranslateTransform(0,step);var outgoing=new TranslateTransform();
                current.RenderTransform=incoming;from.RenderTransform=outgoing;
                cell.Children.Add(current);cell.Children.Add(from);Add(row,cell);
                var leave=new DoubleAnimation(0,-step,Ms(295)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
                leave.Completed+=delegate{cell.Children.Remove(from);};
                outgoing.BeginAnimation(TranslateTransform.YProperty,leave);
                incoming.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(step,0,Ms(295)){
                    EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
            }
        }
        System.Windows.Automation.AutomationProperties.SetName(row,value);
        return row;
    }
    static void DrawInk(RectangleGeometry clip,bool on,double width,int ms){
        var start=clip.Rect;
        var end=new Rect(0,0,on?width:0,32);
        clip.BeginAnimation(RectangleGeometry.RectProperty,null);clip.Rect=Motion?start:end;
        if(Motion)clip.BeginAnimation(RectangleGeometry.RectProperty,new RectAnimation(start,end,Ms(ms)){
            EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseInOut}});
    }
    Border TaskCheck(Entry x,double size,out Grid title){
        var words=Text(x.Name,size,x.Done?muted:ink,true);
        words.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
        double length=words.DesiredSize.Width;
        var nib=new RectangleGeometry(new Rect(0,0,x.Done?length:0,32));
        var stroke=new Polyline{Stroke=B("#587860"),StrokeThickness=1.9,StrokeStartLineCap=PenLineCap.Round,
            StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,Clip=nib,IsHitTestVisible=false};
        var overlay=new Canvas{IsHitTestVisible=false,ClipToBounds=true};
        overlay.Children.Add(stroke);
        title=new Grid();title.Children.Add(words);title.Children.Add(overlay);
        overlay.SizeChanged+=delegate{
            double w=Math.Min(length,overlay.ActualWidth),h=overlay.ActualHeight*.54;
            stroke.Points=new PointCollection{new Point(1,h+.6),new Point(.29*w,h-.5),
                new Point(.68*w,h+.3),new Point(Math.Max(1,w-1),h-.8)};
        };
        var tickClip=new RectangleGeometry(new Rect(0,0,x.Done?20:0,32));
        var tick=new Polyline{Points=new PointCollection{new Point(4.5,10),new Point(8.5,14),new Point(15.6,6)},
            Stroke=Brushes.White,StrokeThickness=2.1,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
            StrokeLineJoin=PenLineJoin.Round,Clip=tickClip};
        var fill=new SolidColorBrush(x.Done?((SolidColorBrush)B(blue)).Color:Colors.Transparent);
        var scale=new ScaleTransform();
        var mark=Box(null,"Transparent",0,6,x.Done?blue:"#79937F");
        mark.Background=fill;mark.BorderThickness=new Thickness(1.6);
        var face=new Grid{Width=20,Height=20,VerticalAlignment=V.Center,HorizontalAlignment=H.Center,
            RenderTransformOrigin=new Point(.5,.5),RenderTransform=scale};
        face.Children.Add(mark);face.Children.Add(tick);
        var button=Btn(face,()=>MarkTask(x),"Transparent",5,7,"切换完成状态");
        button.Focusable=true;
        button.KeyDown+=(o,e)=>{if(e.Key==System.Windows.Input.Key.Space||e.Key==System.Windows.Input.Key.Enter){
            e.Handled=true;if(!e.IsRepeat)MarkTask(x);
        }};
        System.Windows.Automation.AutomationProperties.SetName(button,"切换完成状态 "+x.Name);
        finishVisuals[x]=done=>{
            var color=((SolidColorBrush)B(blue)).Color;
            var target=done?color:Color.FromArgb(0,color.R,color.G,color.B);
            fill.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(fill.Color,target,Ms(120)));
            mark.BorderBrush=B(done?blue:"#79937F");
            words.Foreground=B(done?muted:ink);
            scale.ScaleX=scale.ScaleY=.72;
            Tween(scale,ScaleTransform.ScaleXProperty,1,340,true);Tween(scale,ScaleTransform.ScaleYProperty,1,340,true);
            DrawInk(tickClip,done,20,195);
            DrawInk(nib,done,Math.Min(length,overlay.ActualWidth),done?410:275);
        };
        return button;
    }
    void CommitProgress(Entry item,bool done,int percent){
        bool changed=done!=item.Done;
        item.Percent=percent;item.Done=done;Save();
        Action<bool> animate;
        if(!changed||!Motion||!finishVisuals.TryGetValue(item,out animate)){Draw();return;}
        animate(done);
        // Sorting completed cards waits for the pen. Another click can reverse it immediately.
        finishTimer.Stop();finishTimer.Start();
    }
}
