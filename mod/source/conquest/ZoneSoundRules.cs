namespace FreedomArrow.Conquest;
// Which zone sound plays, without game types (Lateralus 29 Dec 2026, "yes" to the five rules in thread 1568104480459722894). One instance per match.
// - Own team captured / enemy captured: on completion, from any owner. Captures of the same kind within 3 s share one sound.
// - Under attack: the moment a zone of the own team starts to fall. Three sounds by the zone's value (1-3, 4-5, 6 and more), at most once every 30 s per
//   zone. Zones attacked at the same time: only the most valuable one sounds.
// - One sound at a time: under attack (higher value first), then enemy captured, then own team captured. A sound that has to wait longer than 3 s is dropped.
sealed class ZoneSoundRules
{
    public enum Kind{None,OwnCapture,EnemyCapture,Attack1,Attack4,Attack6}
    public const int Nobody=0,Own=1,Enemy=2;
    // Falling = the zone's own capture progress goes down at this moment
    public readonly record struct Zone(int Id,int Value,int Owner,bool Falling);
    public const float ZoneQuiet=30,SameCapture=3,MaxWait=3;
    // Seconds of each file (audio/zone-*.ogg) with a short pause after it, so that two sounds never run into each other.
    public static readonly float[] Length={0,.65f,.85f,1.05f,1.2f,1.75f};
    sealed class State{public int Owner;public bool Hit;public float Quiet=float.NegativeInfinity;}
    readonly Dictionary<int,State> zones=new();
    readonly float[] waiting=new float[6],lastCapture={float.NegativeInfinity,float.NegativeInfinity,float.NegativeInfinity};
    float busyUntil=float.NegativeInfinity;Kind playing;

    public ZoneSoundRules(){Array.Fill(waiting,float.NegativeInfinity);}
    public static Kind Attack(int value)=>value>=6?Kind.Attack6:value>=4?Kind.Attack4:Kind.Attack1;

    public Kind Next(float now,IEnumerable<Zone> seen)
    {
        foreach(var z in seen)
        {
            bool hit=z.Owner==Own&&z.Falling;
            if(!zones.TryGetValue(z.Id,out var s)){zones[z.Id]=new State{Owner=z.Owner,Hit=hit};continue;}   // first look (start, rejoin): nothing happened yet
            if(z.Owner!=s.Owner)
            {
                if(z.Owner!=Nobody)
                {
                    var k=z.Owner==Own?Kind.OwnCapture:Kind.EnemyCapture;
                    if(now-lastCapture[(int)k]>=SameCapture){lastCapture[(int)k]=now;waiting[(int)k]=now;}
                }
                s.Owner=z.Owner;
            }
            if(hit&&!s.Hit&&now>=s.Quiet){s.Quiet=now+ZoneQuiet;waiting[(int)Attack(z.Value)]=now;}
            s.Hit=hit;
        }
        // of several attacks only the most valuable one, also against the one that plays now
        var top=now<busyUntil&&playing>=Kind.Attack1?playing:Kind.None;
        for(var k=Kind.Attack6;k>=Kind.Attack1;k--)
        {
            if(k<=top)waiting[(int)k]=float.NegativeInfinity;
            else if(now-waiting[(int)k]<=MaxWait)top=k;
        }
        if(now<busyUntil)return Kind.None;
        for(var k=Kind.Attack6;k>Kind.None;k--)
        {
            float since=waiting[(int)k];waiting[(int)k]=now-since<=MaxWait?since:float.NegativeInfinity;
            if(now-since>MaxWait)continue;
            waiting[(int)k]=float.NegativeInfinity;playing=k;busyUntil=now+Length[(int)k];return k;
        }
        return Kind.None;
    }
}
