using System.Globalization;
using System.Text.Json;
namespace FreedomArrow;
// When the ranked season ends (Lateralus 29 Dec 2026, thread Lateralus UI: "the ranked menu should show when the season ends", then "I want A but I also want the season
// bar as well"). The hub sends seasonTime {starts, ends, prizeUsd, now} in GetRanked when its ranked/config.json has an end date; without one the page shows nothing.
// The countdown runs on the hub's clock (now), so a wrong clock on the PC does not matter. No Unity here: drawn by RankedPage.cs (SeasonTop, SeasonBar).
sealed class SeasonClock
{
    public DateTime? Starts;public DateTime Ends;public int Prize;TimeSpan ahead;   // ahead = hub clock minus PC clock
    public static SeasonClock Read(JsonElement root,DateTime pcUtc)
    {
        try
        {
            if(!root.TryGetProperty("seasonTime",out var t)||t.ValueKind!=JsonValueKind.Object)return null;
            var c=new SeasonClock{Ends=Utc(t.GetProperty("ends")),Prize=t.TryGetProperty("prizeUsd",out var p)&&p.ValueKind==JsonValueKind.Number?p.GetInt32():0};
            if(t.TryGetProperty("starts",out var s)&&s.ValueKind==JsonValueKind.String)c.Starts=Utc(s);
            c.ahead=Utc(t.GetProperty("now"))-pcUtc;return c;
        }
        catch{return null;}
    }
    static DateTime Utc(JsonElement e)=>e.GetDateTimeOffset().UtcDateTime;
    public TimeSpan Left(DateTime pcUtc)=>Ends-(pcUtc+ahead);
    public bool Soon(DateTime pcUtc)=>Left(pcUtc).TotalHours<48;
    public bool Ended(DateTime pcUtc)=>Left(pcUtc)<=TimeSpan.Zero;
    // whole days until the last two days, then hours, then minutes; never "0 ..."
    public string LeftText(DateTime pcUtc,bool zh)
    {
        var l=Left(pcUtc);
        if(l<=TimeSpan.Zero)return zh?"已结束":"ENDED";
        if(l.TotalHours>=48)return N((int)l.TotalDays,"DAY","天",zh);
        if(l.TotalHours>=1)return N((int)l.TotalHours,"HOUR","小时",zh);
        return N(Math.Max(1,(int)l.TotalMinutes),"MINUTE","分钟",zh);
    }
    static string N(int n,string en,string unit,bool zh)=>zh?$"剩余 {n} {unit}":$"{n} {en}{(n==1?"":"S")} LEFT";
    public string EndText(DateTime pcUtc,bool zh)
    {
        var at=Ends.ToLocalTime();bool over=Ended(pcUtc);
        string s=zh?$"{at:yyyy年M月d日 HH:mm}（本地时间）{(over?"已结束":"结束")}":(over?"Ended ":"Ends ")+at.ToString("d MMM yyyy, HH:mm",CultureInfo.InvariantCulture)+" your time";
        return Prize>0?s+(zh?$"  ·  奖池 {Prize} 美元":$"  ·  ${Prize} prize pool"):s;
    }
    // share of the season that is over, or -1 without a usable start
    public float Done(DateTime pcUtc)=>Starts is DateTime a&&a<Ends?(float)Math.Clamp((pcUtc+ahead-a)/(Ends-a),0,1):-1f;
}
