namespace FreedomArrow;
// Refund time of a sold plane in whole minutes (Lateralus 27 Dec 2026, thread 1568104480459722894; sheet "Plane Refund Time (Proposal)", work/dynamic-refund-1227).
// No game types here: mod/economy-tests checks this file. ground / air = the loadout has air-to-ground / air-to-air weapons; usedGround / usedAir = the share of each that was
// fired (0..1); fuel = fuel used, in seconds of normal flight.
sealed class PlaneRefundRule
{
    public float Min=1,Max=5;              // minutes
    public float Limit=4;                  // until both weapon types are used; from there it rises to Max with the smaller of the two shares. One weapon type: always this limit
    public float BasePerType=1;            // minutes for each weapon type on board
    public float AllWeapons=2;             // minutes for all weapons used, split over the types on board
    public float FuelPerSecond=3;          // seconds of fuel for one second of refund
    public float Transport=4;              // minutes for a transport, always
    public bool Valid=>Min>0&&Limit>=Min&&Max>=Limit&&BasePerType>=0&&AllWeapons>=0&&FuelPerSecond>0&&Transport>0;
    public int TransportMinutes=>(int)MathF.Round(Transport,MidpointRounding.AwayFromZero);
    // a plane without either weapon type (AC-130 with guns only, EA-6B with jammers only) has the base of one type and its fuel
    public int Minutes(bool ground,bool air,float usedGround,float usedAir,float fuel)
    {
        int types=(ground?1:0)+(air?1:0);
        float g=ground?Math.Clamp(usedGround,0f,1f):0f,a=air?Math.Clamp(usedAir,0f,1f):0f;
        float time=Math.Max(1,types)*BasePerType+(types==0?0f:AllWeapons*(g+a)/types)+Math.Max(0f,fuel)/FuelPerSecond/60f;
        float limit=types==2?Limit+(Max-Limit)*Math.Min(g,a):Limit;
        return (int)MathF.Round(Math.Clamp(Math.Min(time,limit)+1e-4f,Min,Max),MidpointRounding.AwayFromZero);   // 1e-4: 2:30 rounds up also after float errors
    }
}
