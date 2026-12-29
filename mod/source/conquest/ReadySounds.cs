namespace FreedomArrow.Conquest;
// Ready sounds of the deployment (Lateralus 28 Dec 2026: sound "B", own team only, 4 sounds in a row, then 15 s muted, the count resets every 10 s).
// The hub counts the sounds of each team and keeps the limit per player (DeployRoom.Sound in the hub); a client plays one when a number of its own
// team rises. No game types in here. Answer() runs on a network thread and only stores the numbers; Next() runs on the game's main thread, once a
// frame, and says what to play: sounds must not start from another thread.
sealed class ReadySounds
{
    readonly object gate=new();
    string gotKey="";long gotAt;int gotUp,gotDown;bool got;       // newest answer
    string key="";int up,down;double offAt=-1;                    // what has been played
    public void Answer(string match,long hubNow,int u,int d)
    {
        lock(gate)
        {
            if(got&&match==gotKey&&hubNow<gotAt)return;            // two answers can arrive in the wrong order: an older one is dropped
            gotKey=match;gotAt=hubNow;gotUp=u;gotDown=d;got=true;
        }
    }
    public void Reset(){lock(gate){got=false;gotKey="";}key="";offAt=-1;}
    // 1 = play ready, -1 = play not ready, 0 = nothing. match = the match (and team) of this client now; an answer for another one is not used.
    public int Next(string match,double time)
    {
        int u,d;lock(gate){if(!got||gotKey!=match)return 0;u=gotUp;d=gotDown;}
        if(match!=key||u<up||d<down){key=match;up=u;down=d;offAt=-1;return 0;}   // first answer of a match, or the hub was restarted: start from its numbers, no sound
        bool on=u>up,off=d>down;up=u;down=d;
        if(on){if(off)offAt=time+0.4;return 1;}                          // both in one answer: ready first, not ready 0.4 s later
        if(off||offAt>=0&&time>=offAt){offAt=-1;return -1;}
        return 0;
    }
}
