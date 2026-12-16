namespace FreedomArrow;

// BA 27085931. SpawnCommand gives an override priority over low default.
// Movement gives low default priority. A transport can have both flags.
internal static class PlaneSpawnPolicy
{
    internal static bool TryHeight(float terrain, float low, float high, bool lowDefault,
        bool hasOverride, float ratio, float simulationY, out float targetY)
    {
        targetY = simulationY;
        if (!float.IsFinite(terrain) || !float.IsFinite(simulationY) ||
            !(low > 0 && high > low && float.IsFinite(high)) ||
            (hasOverride && !float.IsFinite(ratio))) return false;

        float upper = hasOverride ? MathF.Max(high, high + (high - low) * ratio) : high;
        float flight = lowDefault ? low : upper;
        float order = hasOverride ? upper : flight;
        float expected = (terrain + order) + flight;
        float target = terrain + flight;
        // Only match the double addition, never subtract from an arbitrary scripted height.
        if (!float.IsFinite(expected) || !float.IsFinite(target) || target >= simulationY ||
            MathF.Abs(simulationY - expected) > 0.01f) return false;
        targetY = target;
        return true;
    }
}
