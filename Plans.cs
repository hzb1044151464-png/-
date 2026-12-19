using System;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Controls.Primitives;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;

partial class Desk {
    readonly bool[] expandedPlans=new bool[2];
    static DateTime Moment(Entry x,bool end){
        var d=end?x.Due:x.Date;
        var t=end?x.EndAt:x.StartAt;
        if(string.IsNullOrEmpty(d))return DateTime.MaxValue;
        var date=DateTime.ParseExact(d,"yyyy-MM-dd",CultureInfo.InvariantCulture);
        if(string.IsNullOrEmpty(t))return end?date.AddTicks(TimeSpan.TicksPerDay-1):date;
        return date.Add(TimeSpan.Parse(t,CultureInfo.InvariantCulture));
    }
    static bool LongPlan(Entry x){
        if(x.Period=="long")return true;
        if(x.Period=="short"||x.Due=="")return false;
        return (Moment(x,true).Date-Moment(x,false).Date).Days>=7;
    }
    static string ClockText(Entry x,bool end){
        var d=end?x.Due:x.Date;var t=end?x.EndAt:x.StartAt;
        return d==""?"":d+(string.IsNullOrEmpty(t)?(end?"":"  全天"):"  "+t);
    }
    static string StateText(Entry x){
        if(x.Done)return "已完成";
        if(DateTime.Now>Moment(x,true))return "已逾期";
        if(DateTime.Now<Moment(x,false))return "未开始";
        return x.Due==DateTime.Today.ToString("yyyy-MM-dd")?"今日截止":"进行中";
    }
    static bool ReadTime(TextBox input,out string value){
        value=input.Text.Trim().Replace('：',':');if(value=="")return true;
        DateTime t;
        if(!DateTime.TryParseExact(value,new[]{"H:mm","HH:mm"},CultureInfo.InvariantCulture,DateTimeStyles.None,out t))return false;
        value=t.ToString("HH:mm",CultureInfo.InvariantCulture);return true;
    }
    static Border TimeField(TextBox input){
        input.BorderThickness=new Thickness(0);input.Padding=T(3,4);input.Background=Brushes.Transparent;input.MaxLength=5;
        var g=new Grid();g.Children.Add(input);var hint=Text("时:分",13,muted);hint.Margin=T(5,0);hint.IsHitTestVisible=false;g.Children.Add(hint);
        Action update=()=>hint.Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Hidden;update();input.TextChanged+=delegate{update();};
        var b=Box(g,white,6,13,line);b.Width=74;b.ToolTip="24 小时制，例如 09:30。留空只记录日期。";b.Margin=new Thickness(6,0,0,0);return b;
    }
    static StackPanel PeriodChoice(RadioButton[] buttons,int choice){
        var list=Stack(true);var labels=new[]{"自动分类","短期计划","长期计划"};
        for(int i=0;i<3;i++){
            var b=buttons[i]=new RadioButton{Content=labels[i],IsChecked=choice==i,FontSize=14,VerticalContentAlignment=V.Center,Foreground=B(ink),Padding=T(5,0)};
            var holder=Box(b,white,10,17);holder.Margin=new Thickness(0,0,8,0);
            b.Checked+=delegate{holder.Background=B(sky);};b.Unchecked+=delegate{holder.Background=B(white);};
            holder.MouseLeftButtonUp+=delegate{b.IsChecked=true;};holder.Cursor=System.Windows.Input.Cursors.Hand;
            if(choice==i)holder.Background=B(sky);list.Children.Add(holder);
        }
        return list;
    }
    static StackPanel Schedule(Entry x){
        var lines=Stack();
        foreach(bool end in new[]{false,true}){
            if(end&&string.IsNullOrEmpty(x.Due))continue;
            bool late=end&&!x.Done&&Moment(x,true)<DateTime.Now;
            var c=late?danger:x.Done?"#67736A":end?"#944441":"#385C55";
            var label=Text(end?(string.IsNullOrEmpty(x.EndAt)?"截止日期":"截止时间"):"开始时间",12,c,true);
            var time=Text(ClockText(x,end),13,c);
            Add(lines,Row(label,time,61),end?5:0);
        }
        return lines;
    }
    void MarkTask(Entry x){
        CommitProgress(x,!x.Done,x.Done&&x.Percent>=100?0:x.Percent);
    }
    void ChangeProgress(Entry x,int delta){
        int pct=Math.Min(100,Math.Max(0,(x.Done?100:x.Percent)+delta));CommitProgress(x,pct==100,pct);
    }
    Border PlanCard(Entry x,int index,bool longer){
        string[] shades=longer?new[]{"#DAE7FA","#ECE3F6","#D6F0F0"}:new[]{"#DCEEDC","#F9EACB","#F6DDDA"};
        var tint=x.Done?"#E6E9E5":shades[index%3];
        var state=StateText(x);
        Grid title;var check=TaskCheck(x,16,out title);
        var edit=Btn(title,()=>Edit(1,x),"Transparent",3,5,x.Name+"\n点击编辑");
        var top=Stack();Add(top,Row(check,edit,31));
        var status=Text(state,12,state=="已逾期"||state=="今日截止"?danger:muted,true);
        string span=x.Due==""?"": "共 "+((Moment(x,true).Date-Moment(x,false).Date).Days+1)+" 天";
        var duration=Text(span,12,muted);
        Add(top,Row(status,duration),4);
        var cap=Box(top,tint,0);cap.Padding=new Thickness(13,9,15,11);cap.CornerRadius=new CornerRadius(18,18,0,0);
        var body=Stack();var dates=Schedule(x);
        var open=Btn(dates,()=>{day=Moment(x,false).Date;Go(2);},"Transparent",3,4,"在日历中查看开始日期");Add(body,open);
        var tools=Stack(true);
        var source=data.FirstOrDefault(a=>a.Note!=null&&a.Note.Id==x.SourceNote);
        if(source!=null)Add(tools,Tool("E70B","原便签",()=>ShowNote(source)));
        Add(tools,Btn(Icon("E70F",13,muted),()=>Edit(1,x),"Transparent",5,5,"编辑或删除"));
        var detail=Text(x.Details==""?"添加备注":x.Details.Replace("\r","").Replace("\n","  ·  "),12,muted);
        var memo=Btn(detail,()=>Edit(1,x),"Transparent",3,3,x.Details==""?"添加备注":x.Details);
        Add(body,Row(memo,tools),4);
        int pct=x.Done?100:x.Percent;
        var track=Box(null,"#E9EEE7",0,4);track.Height=7;track.VerticalAlignment=V.Center;
        var fill=Box(null,longer?"#668AC1":"#60966A",0,4);fill.HorizontalAlignment=H.Left;track.Child=fill;
        FillProgress(fill,x,pct/100.0);
        var down=Btn(Icon("E738",12,muted),()=>ChangeProgress(x,-10),"#F0F4ED",6,6,"减少 10%");down.HorizontalAlignment=H.Left;
        var up=Btn(Icon("E710",12,blue),()=>ChangeProgress(x,10),"#F0F4ED",6,6,"增加 10%");
        var value=CountText(x,pct+"%",12,muted,true);value.Margin=T(8,0);
        Add(body,Row(down,Row(Row(track,value),up),33),6);
        var bottom=Box(body,white,0);bottom.Padding=new Thickness(12,8,12,12);bottom.CornerRadius=new CornerRadius(0,0,18,18);
        var card=Stack();Add(card,cap);Add(card,bottom);
        var result=Box(card,white,0,18,line);result.Margin=new Thickness(5);
        return result;
    }
    Border PlanSection(List<Entry> items,bool longer){
        var s=Stack();var heading=Stack(true);
        Add(heading,Text("●  ",13,longer?"#668AC1":"#63966B"));
        Add(heading,Text(longer?"长期计划":"短期计划",18,ink,true));
        Add(heading,CountText("section"+longer,"    "+items.Count(t=>t.Done)+" / "+items.Count+"  已完成",12,muted));
        var create=Btn(Text("＋ 新建",13,ink,true),()=>Edit(1,null,"",longer?2:1),longer?"#DAE7FA":sky,13,7);
        var head=Row(heading,create);head.Margin=new Thickness(6,0,6,6);s.Children.Add(head);
        var grid=new UniformGrid{Columns=2};
        var visible=items.Where(t=>filter==0||t.Done==(filter==2)).ToList();
        int index=longer?1:0;
        var toggle=Text("",13,blue,true);
        var button=Btn(toggle,()=>{expandedPlans[index]=!expandedPlans[index];Draw();});
        Action arrange=()=>{
            grid.Children.Clear();
            foreach(var x in visible.Take(expandedPlans[index]?visible.Count:grid.Columns))
                grid.Children.Add(PlanCard(x,grid.Children.Count,longer));
            button.Visibility=visible.Count>grid.Columns?Visibility.Visible:Visibility.Collapsed;
            toggle.Text=expandedPlans[index]?"收起":"展开全部 "+visible.Count+" 项";
        };
        grid.SizeChanged+=delegate{int n=grid.ActualWidth<480?1:grid.ActualWidth>=850?3:2;if(n!=grid.Columns){grid.Columns=n;arrange();}};
        arrange();
        if(grid.Children.Count>0){Add(s,grid);button.HorizontalAlignment=H.Center;Add(s,button);}
        else{var blank=Text(filter==0?"暂时没有"+(longer?"长期":"短期")+"计划":"没有符合条件的计划",13,muted);blank.HorizontalAlignment=H.Center;Add(s,blank,12);}
        return Frost(s,"#F5FAF2",14,24);
    }
    Border Metric(string caption,string number,string hint,string bg,string fg){
        var s=Stack();Add(s,Text(caption,13,fg,true));bool summary=caption.EndsWith("计划");
        Add(s,summary?CountText(caption,number,23,fg,true):Text(number,23,fg,true),3);
        Add(s,summary?CountText(caption+"hint",hint,12,fg):Text(hint,12,fg),3);
        var b=Frost(s,bg,15,21);b.ToolTip=number+"  "+hint;b.Margin=new Thickness(0,0,10,0);return b;
    }
    Grid ProgressRing(int pct){
        const double diameter=116,stroke=10;
        const double length=Math.PI*(diameter-stroke)/stroke;
        double previous;
        barValues["ring"]=pct;
        if(!Motion||!oldBars.TryGetValue("ring",out previous))previous=pct;
        var ring=new Grid{Width=diameter,Height=diameter};
        ring.Children.Add(new Ellipse{Stroke=B("#E3ECE0"),StrokeThickness=stroke});
        var arc=new Ellipse{Stroke=B("#669B72"),StrokeThickness=stroke,
            StrokeDashArray=new DoubleCollection{length,length+1},
            StrokeDashOffset=length*(1-previous/100),
            RenderTransform=new RotateTransform(-90,diameter/2,diameter/2)};
        ring.Children.Add(arc);

        // Keep both complete labels centered in the same viewport, even across 9/10 and 99/100.
        var viewport=new Grid{Width=88,Height=36,ClipToBounds=true};
        ring.Children.Add(viewport);
        var value=Text(pct+"%",24,blue,true);
        value.TextAlignment=TextAlignment.Center;
        viewport.Children.Add(value);
        if(previous==pct)return ring;

        var old=Text(previous+"%",24,blue,true);
        old.TextAlignment=TextAlignment.Center;
        viewport.Children.Add(old);
        double step=pct>previous?viewport.Height:-viewport.Height;
        var enter=new TranslateTransform(0,step);
        var leave=new TranslateTransform();
        value.RenderTransform=enter;old.RenderTransform=leave;
        var ease=new CubicEase{EasingMode=EasingMode.EaseInOut};
        var duration=Ms(320);
        var exit=new DoubleAnimation(0,-step,duration){EasingFunction=ease};
        exit.Completed+=delegate{viewport.Children.Remove(old);};
        leave.BeginAnimation(TranslateTransform.YProperty,exit);
        enter.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(step,0,duration){EasingFunction=ease});
        arc.BeginAnimation(Shape.StrokeDashOffsetProperty,new DoubleAnimation(arc.StrokeDashOffset,
            length*(1-pct/100.0),duration){EasingFunction=ease});
        return ring;
    }
    Border Planning(){
        var items=data.Where(x=>x.Kind==1).OrderBy(x=>x.Done).ThenBy(x=>Moment(x,true)).ThenBy(x=>Moment(x,false)).ToList();
        var today=DateTime.Today.ToString("yyyy-MM-dd");
        var daily=items.Where(x=>OnDay(x,today)).ToList();
        var shortList=items.Where(x=>!LongPlan(x)).ToList();var longList=items.Where(LongPlan).ToList();
        var next=items.FirstOrDefault(x=>!x.Done&&!string.IsNullOrEmpty(x.Due));
        // Keep font rounding during counter transitions from shifting the panels below.
        var s=Stack();var overview=new UniformGrid{Columns=4,Height=102};
        overview.Children.Add(Metric("今日计划",daily.Count(x=>x.Done)+" / "+daily.Count,"还剩 "+daily.Count(x=>!x.Done)+" 项","#E1EEDB","#325B38"));
        overview.Children.Add(Metric("短期计划",shortList.Count(x=>!x.Done)+" 项","待完成","#F8EBCC","#75571E"));
        overview.Children.Add(Metric("长期计划",longList.Count(x=>!x.Done)+" 项","待完成","#E2EAF9","#395785"));
        string deadline=next==null?"":(StateText(next)=="已逾期"?"已逾期 · ":"")+ClockText(next,true);
        var alert=Metric("最近截止",next==null?"--":next.Name,deadline,"#F7DEDB","#89383D");
        if(next!=null){
            alert.Cursor=System.Windows.Input.Cursors.Hand;alert.MouseLeftButtonUp+=delegate{Edit(1,next);};
        }else alert.ToolTip=null;
        alert.Margin=new Thickness(0);overview.Children.Add(alert);Add(s,overview);
        var tabs=Stack(true);int k=0;
        foreach(var label in new[]{"全部","未完成","已完成"}){
            int value=k++;Add(tabs,Btn(Text(label,13,value==filter?white:muted,true),()=>{filter=value;Draw();},value==filter?blue:"Transparent",14,7));
        }
        var left=Stack();Add(left,tabs);Add(left,PlanSection(shortList,false),10);Add(left,PlanSection(longList,true),13);
        left.Margin=new Thickness(0,0,15,0);
        var right=Stack();Add(right,CalendarBox());var stats=Stack();int done=items.Count(x=>x.Done);
        Add(stats,Row(Text("总进度",16,ink,true),CountText("total",done+" / "+items.Count+" 项完成",13,muted)));
        var pct=items.Count==0?0:(int)Math.Round(done*100.0/items.Count);
        Add(stats,ProgressRing(pct),14);Add(right,Frost(stats,white,20,23),14);
        var main=Row(left,right);main.ColumnDefinitions[1].Width=new GridLength(302);Add(s,main,16);return Box(s,"Transparent",0);
    }

}
