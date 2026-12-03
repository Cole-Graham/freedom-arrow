using UnityEngine;

namespace FAUnitAnimations;

// Remap the stock dismount clip to the FA panel's physical hinge and swing axis.
internal sealed class DoorMotion
{
    private readonly Transform source;
    private readonly Quaternion closedSource, closedTarget;
    private readonly Vector3 axis;
    private readonly float travel;

    internal DoorMotion(Transform root, Transform driver, Transform target, string motion)
    {
        source = driver;
        closedSource = driver.localRotation;
        closedTarget = target.localRotation;
        var axisRoot = motion.StartsWith("X") ? Vector3.right : Vector3.up;
        axis = target.parent.InverseTransformDirection(root.TransformDirection(axisRoot)).normalized;
        travel = motion switch { "X-65" => -65f, "Y-85" => -85f, "Y+85" => 85f,
            _ => throw new System.ArgumentException("Unknown FA door motion " + motion) };
    }

    internal Quaternion Rotation()
    {
        var amount = Mathf.Clamp01(Quaternion.Angle(closedSource, source.localRotation) / 82f);
        return Quaternion.AngleAxis(travel * amount, axis) * closedTarget;
    }
}
