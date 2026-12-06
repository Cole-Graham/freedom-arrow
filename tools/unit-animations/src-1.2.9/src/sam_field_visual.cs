namespace FAUnitAnimations;

internal static class SamFieldVisual
{
    // These two six-coordinate signatures are the original calibrated markers
    // for the four- and eight-cell banks. The cylinder axes in both meshes
    // point along local +Z at transport rest. New rigs with explicit modes
    // take precedence. The four-cell bank has two distinct parent skeletons.
    internal static bool IsLegacyTransport(string[] parts)
    {
        const string truck = "root/body/turret_0/weapon_0";
        const string trailer = "root/pritsep/turret_0/weapon_0";
        return (parts[1] == truck || parts[1] == trailer) &&
               (parts[2] == "0.0000,1.7100,-5.3600,0.0000,1.3100,-2.4000" ||
                parts[2] == "0.0000,2.1400,-5.5100,0.0000,1.8200,-2.6650");
    }
}
