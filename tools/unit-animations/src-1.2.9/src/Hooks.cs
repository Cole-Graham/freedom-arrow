using System.Collections.Generic;
using FA129;

namespace FAUnitAnimations;

// One Hook per patched feature. The ids are the feature names that BuilderHooks.Patch logs.
internal static class H
{
    private static readonly Dictionary<string, Hook> All = new();
    internal static Hook For(string feature)
    {
        lock (All)
        {
            if (!All.TryGetValue(feature, out var hook)) All[feature] = hook = new Hook(feature);
            return hook;
        }
    }
    internal static readonly Hook BoneLookup = For("calibrated bone lookup");
    internal static readonly Hook OverlayApply = For("overlay bind pose and renderer calibration");
    internal static readonly Hook StationVisuals = For("selected station visuals and materials");
    internal static readonly Hook StationKeep = For("keep selected station renderers");
    internal static readonly Hook StationBone = For("selected station bone");
    internal static readonly Hook AnimInit = For("station calibration and preview");
    internal static readonly Hook Sprut = For("Sprut model selection");
    internal static readonly Hook Cupola = For("repaired cupola registration");
    internal static readonly Hook ViewBridge = For("FAModels view bridge");
}
