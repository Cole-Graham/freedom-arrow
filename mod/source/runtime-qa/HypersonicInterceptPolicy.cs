using NVector=System.Numerics.Vector3;

namespace FreedomArrow;

// The maths of HypersonicIntercept, with no game types, so it can be run outside the game.
internal static class HypersonicInterceptPolicy
{
    internal const int Points=2001;   // TrajectoryStruct.PointHeights: 2001 heights, the path ends at index 2000 (GetPoint, GetTimeToTrajectoryEnd)
    internal const float Step=0.1f,MaxFlight=180f;
    internal readonly record struct Sam(float Muzzle,float Max,float Acceleration,float Delay);
    // TrajectoryShellComponent: start, horizontal unit direction, ground distance flown, ground speed; Delta = ground distance between two heights.
    internal readonly record struct Path(NVector Initial,NVector Azimuth,float Distance,float Speed,float Delta);

    // The game's own flight time of a guided round over a distance (GetPredictedShootParametersToTarget, the branch for TrajectoryType != 10).
    internal static float SamTime(float dist,in Sam m)
    {
        float average=(m.Max+m.Muzzle)*.5f,burn=(m.Max-m.Muzzle)/m.Acceleration,direct=dist/average;
        return burn>=direct?direct+m.Delay:(dist-average*burn)/m.Max+burn+m.Delay;
    }
    internal static float TimeLeft(in Path p,int points)=>(p.Delta*(points-1)-p.Distance)/p.Speed;
    // Where the round is after `time` more seconds: TrajectoryShellSystem.InternalUpdate (distance += dt * ground speed; position = start +
    // direction * distance + up * height) with the height of TrajectoryStruct.GetPoint (straight line between two table heights).
    internal static NVector Position(in Path p,ReadOnlySpan<float> heights,float time)
    {
        float d=Math.Clamp(p.Distance+p.Speed*time,0f,p.Delta*(heights.Length-1)),x=d/p.Delta;
        int i=Math.Min((int)x,heights.Length-2);
        return p.Initial+p.Azimuth*d+new NVector(0,heights[i]+(x-i)*(heights[i+1]-heights[i]),0);
    }
    static float Gap(in Path p,ReadOnlySpan<float> heights,NVector offset,NVector shooter,in Sam sam,float t,out float dist)
    {
        dist=(Position(p,heights,t)+offset-shooter).Length();
        return SamTime(dist,sam)-t;
    }
    // The earliest time at which the round, by the game's flight-time formula, is at the point where the target then is on its path.
    // reachable false: there is no such time before the path ends; time is then the round's flight time to the end point (more than the
    // time left). False = the inputs cannot be used; the caller keeps the game's result.
    internal static bool Solve(in Path p,ReadOnlySpan<float> heights,NVector offset,NVector shooter,in Sam sam,out float time,out float dist,out bool reachable)
    {
        time=dist=0;reachable=false;
        if(heights.Length<2||!(p.Delta>0)||!(p.Speed>0)||!(sam.Acceleration>0)||!(sam.Max>0)||!(sam.Max+sam.Muzzle>0))return false;
        float left=TimeLeft(p,heights.Length);
        if(!(left>0)||left>MaxFlight)return false;
        int steps=(int)MathF.Ceiling(left/Step);float before=0;
        for(int n=0;n<=steps;n++)
        {
            float t=Math.Min(n*Step,left),gap=Gap(p,heights,offset,shooter,sam,t,out float d);
            if(gap<=0)
            {
                float low=before,high=t;
                for(int i=0;i<10&&high>low;i++)
                {
                    float mid=(low+high)*.5f;
                    if(Gap(p,heights,offset,shooter,sam,mid,out _)<=0)high=mid;else low=mid;
                }
                Gap(p,heights,offset,shooter,sam,high,out dist);time=high;reachable=true;
                return float.IsFinite(time)&&float.IsFinite(dist);
            }
            if(n==steps){time=t+gap;dist=d;}
            before=t;
        }
        return float.IsFinite(time)&&float.IsFinite(dist);
    }
}
