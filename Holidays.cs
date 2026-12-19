using System;
using System.Collections.Generic;
using System.Globalization;

partial class Desk {
    // 国办发明电〔2026〕10号、〔2025〕7号。未公布的年份只标节名。
    static readonly Dictionary<DateTime,string> breaks = new Dictionary<DateTime,string>();
    static readonly HashSet<DateTime> workdays = new HashSet<DateTime>();
    static readonly ChineseLunisolarCalendar lunar = new ChineseLunisolarCalendar();
    static Desk(){
        Break(2026,1,1,3,"元旦"); Break(2026,2,15,23,"春节"); Break(2026,4,4,6,"清明");
        Break(2026,5,1,5,"劳动节"); Break(2026,6,19,21,"端午"); Break(2026,9,25,27,"中秋"); Break(2026,10,1,7,"国庆");
        Work(2026,104,214,228,509,920,1010);
        Break(2027,1,1,3,"元旦"); Break(2027,2,5,13,"春节"); Break(2027,4,3,5,"清明");
        Break(2027,5,1,5,"劳动节"); Break(2027,6,9,9,"端午"); Break(2027,9,15,15,"中秋"); Break(2027,10,1,7,"国庆");
        Work(2027,131,214,508,926,1009);
    }
    static void Work(int year,params int[] days){
        foreach(int d in days)workdays.Add(new DateTime(year,d/100,d%100));
    }
    static void Break(int year,int month,int first,int last,string name){
        for(int d=first;d<=last;d++)breaks[new DateTime(year,month,d)]=name;
    }
    static string Festival(DateTime date){
        switch(date.Month*100+date.Day){
            case 101:return "元旦";
            case 501:return "劳动节";
            case 601:return "儿童节";
            case 1001:return "国庆";
        }
        if(date==new DateTime(2026,4,5)||date==new DateTime(2027,4,5))return "清明";
        if(date<lunar.MinSupportedDateTime||date>=lunar.MaxSupportedDateTime.Date)return "";
        if(lunar.GetDayOfYear(date.AddDays(1))==1)return "除夕";
        int month=lunar.GetMonth(date),leap=lunar.GetLeapMonth(lunar.GetYear(date));
        if(month==leap)return "";
        if(leap>0&&month>leap)month--;
        switch(month*100+lunar.GetDayOfMonth(date)){
            case 101:return "春节";
            case 115:return "元宵";
            case 505:return "端午";
            case 707:return "七夕";
            case 815:return "中秋";
            case 909:return "重阳";
            case 1208:return "腊八";
        }
        return "";
    }
    static string Holiday(DateTime date,out string hint){
        var name=Festival(date);string festival;
        if(workdays.Contains(date)){hint=(name==""?"":name+" · ")+"调休补班";return "班";}
        if(breaks.TryGetValue(date,out festival)){
            hint=(name!=""&&name!=festival?name+" · ":"")+festival+"假期";
            return name==""?"休":name;
        }
        hint=name;
        return name;
    }
}
