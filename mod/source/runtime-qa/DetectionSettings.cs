using System.Text.Json.Nodes;
namespace FreedomArrow;
public sealed class DetectionSettings
{
    public float MaxFlashValue{get;}
    public float SpottedPenalty{get;}
    public float SpottedPenaltyBuildings{get;}
    public float ForestCover{get;}
    public float BuildingCover{get;}
    // Forest sight walk: each forest step on a sight line costs max(1, Opacity + Multiplier x step number). Vanilla -15 / 0.75.
    // FA wall (Lateralus 28 Nov 2026 13:4x, "Queue the wall but I want it to be for 140m"): -7,000,000 / 100,000, so steps 1-70 (140 m) cost 1
    // and step 71 costs 100,000, more than any sight budget: every optics level sees the same 140 m into woods.
    public float ForestOpacity{get;}
    public float ForestMultiplier{get;}
    public DetectionSettings(float flash,float spotted,float spottedBuildings,float forest,float building,float forestOpacity,float forestMultiplier)
    {
        MaxFlashValue=flash;SpottedPenalty=spotted;SpottedPenaltyBuildings=spottedBuildings;ForestCover=forest;BuildingCover=building;
        ForestOpacity=forestOpacity;ForestMultiplier=forestMultiplier;
    }
    public bool Same(DetectionSettings o)=>MaxFlashValue==o.MaxFlashValue&&SpottedPenalty==o.SpottedPenalty&&SpottedPenaltyBuildings==o.SpottedPenaltyBuildings&&ForestCover==o.ForestCover&&BuildingCover==o.BuildingCover
        &&ForestOpacity==o.ForestOpacity&&ForestMultiplier==o.ForestMultiplier;
    public static DetectionSettings Parse(string json)
    {
        var o=JsonNode.Parse(json).AsObject();
        float Read(string name,float min,float max)
        {
            if(!o.TryGetPropertyValue(name,out var node)||node==null)throw new InvalidDataException("Missing detection setting "+name);
            float v=node.GetValue<float>();
            if(!(v>=min&&v<=max))throw new InvalidDataException("Detection setting out of range: "+name);
            return v;
        }
        if(o.Count!=7)throw new InvalidDataException("Unexpected detection settings");
        return new(Read("MaxFlashValue",1,10),Read("SpottedPenalty",1,10),Read("SpottedPenaltyBuildings",1,10),Read("ForestCover",1,10),Read("BuildingCover",1,10),
            Read("ForestOpacity",-10000000,1),Read("ForestMultiplier",0,1000000));
    }
}
