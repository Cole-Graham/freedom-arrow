namespace FreedomArrow.Conquest;
// The logic of the deployment's ready button and ready sounds, without game types (Lateralus 28 Dec 2026). Answers of the hub arrive on a network thread:
// Answer() only stores them. Everything else runs on the game's main thread; sounds must not start from another thread. Answers can be lost, late, in the
// wrong order or missing for seconds, so an answer always carries the whole state and nothing depends on seeing every one.

// The player's own ready state. The last click always wins: it is sent with every poll until the hub's answer to a poll after that click shows it, and again
// when the hub does not have it any more (restart). An answer to a poll before the last click is not used.
sealed class ReadyClick
{
    readonly object gate=new();bool ready;int wanted=-1,clicks;
    public bool Ready{get{lock(gate)return ready;}}
    public void Click(){lock(gate){ready=!ready;wanted=ready?1:0;clicks++;}}
    public void Reset(){lock(gate){ready=false;wanted=-1;clicks=0;}}
    public (int state,int click) Send(){lock(gate)return(wanted,clicks);}
    public void Answer(int click,bool mine)
    {
        lock(gate)
        {
            if(click!=clicks)return;
            if(clicks==0)ready=mine;                                 // not clicked in this session: back in a match he left while ready
            else wanted=mine==ready?-1:ready?1:0;
        }
    }
}

// Ready sounds: "B", own team only, 4 sounds in a row, then 15 s muted, the count resets every 10 s. The hub counts the sounds of each team and keeps the
// limit per player (DeployRoom.Sound in the hub); a client plays one when a number of its own team rises.
// EnemyReady(): the entire enemy team got ready while the own team is not: "G", at most once every 15 s.
sealed class ReadySounds
{
    // hubNow = the hub's clock; up / down / lastUp = sounds of the own team and whether the last one was "ready"; own / enemy = ready players, -1 = not known
    public readonly record struct State(string Match,long HubNow,int Up,int Down,bool LastUp,int Own,int Enemy);
    // Play: 1 ready, -1 not ready, 0 nothing. The circles of the own team behind it: Count, from circle From (0 = first; under 0 = not known). Hold = seconds until the second sound.
    public readonly record struct Sound(int Play,int From,int Count,double Hold=0);
    const double Second=0.4,Quiet=3;const long Gap=1500,ClockStep=5000;
    readonly object gate=new();State got;bool any;
    State last;Sound next;double nextAt=-1,quietUntil=-1;
    string enemyMatch="";bool enemyAll;double enemyNext;

    public void Reset(){lock(gate){any=false;got=default;}last=default;nextAt=quietUntil=-1;enemyMatch="";enemyAll=false;enemyNext=0;}
    // false = older than one we have: do not use it (a jump of 5 s or more is the hub's clock, not a late answer)
    public bool Answer(State s)
    {
        lock(gate)
        {
            if(any&&s.Match==got.Match&&s.HubNow<got.HubNow&&got.HubNow-s.HubNow<ClockStep)return false;
            if(any&&s.Match==got.Match&&s.HubNow==got.HubNow&&(s.Up<got.Up||s.Down<got.Down))return false;   // same millisecond: the higher numbers are newer
            got=s;any=true;return true;
        }
    }
    bool Newest(string match,out State s){lock(gate){s=got;return any&&s.Match==match;}}
    public Sound Next(string match,double time)
    {
        if(!Newest(match,out var s))return default;
        var was=last;last=s;
        if(was.Match!=match){nextAt=-1;return default;}              // first answer of a match: no sound for what was before
        if(s.Up<was.Up||s.Down<was.Down){nextAt=-1;quietUntil=time+Quiet;return default;}   // the hub was restarted; everyone's ready is sent again: silent
        int up=s.Up-was.Up,down=s.Down-was.Down;
        if(up+down==0)
        {
            if(nextAt<0||time<nextAt)return default;
            nextAt=-1;return next;
        }
        nextAt=-1;if(time<quietUntil)return default;
        int net=s.Own>=0&&was.Own>=0?s.Own-was.Own:0;
        if(up>0&&down>0)
        {
            if(s.HubNow-was.HubNow>Gap){if(net==0)return default;up=net>0?1:0;}   // a gap in the connection: only what is different now
            else
            {
                // on and off between two answers: both sounds in their order, on the same circle, the last one is the state it has now
                int at=s.Own<0?-1:s.LastUp?s.Own-1:s.Own;next=new(s.LastUp?1:-1,at,1);nextAt=time+Second;return new(-next.Play,at,1,Second);
            }
        }
        int n=Math.Max(1,Math.Abs(net));
        return up>0?new(1,s.Own<n?-n:s.Own-n,n):new(-1,s.Own<0?-n:s.Own,n);
    }
    // true = play it now. ownPlayers / enemyPlayers = human players of the teams. Only the change to "all ready" counts, and not when it starts the countdown.
    public bool EnemyReady(string match,double time,int ownPlayers,int enemyPlayers)
    {
        if(!Newest(match,out var s)||s.Own<0||s.Enemy<0||enemyPlayers<=0)return false;
        bool was=enemyAll;enemyAll=s.Enemy>=enemyPlayers;
        if(match!=enemyMatch){enemyMatch=match;return false;}
        if(!enemyAll||was||s.Own>=ownPlayers||time<enemyNext||time<quietUntil)return false;
        enemyNext=time+15;return true;
    }
}
