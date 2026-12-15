namespace FreedomArrow.Conquest;

// Objective dimensions are full diameters. Map rotations are Unity yaw quaternions.
internal readonly struct CaptureEllipse
{
    readonly double cos, sin, inverseX, inverseZ;

    CaptureEllipse(double width, double depth, double y, double w, double norm)
    {
        cos = (w*w - y*y) / norm;
        sin = 2*y*w / norm;
        inverseX = 2 / width;
        inverseZ = 2 / depth;
    }

    public static bool TryCreate(bool circle, double width, double depth, double y, double w, out CaptureEllipse ellipse)
    {
        ellipse = default;
        double norm = y*y + w*w;
        if (!circle || width == depth || width <= 0 || depth <= 0 || norm <= 0 ||
            !double.IsFinite(width + depth + norm)) return false;
        ellipse = new CaptureEllipse(width, depth, y, w, norm);
        return true;
    }

    public bool Outside(double dx, double dz)
    {
        // Inverse rotation first. Retain positions exactly on the outline.
        double x = (cos*dx - sin*dz) * inverseX;
        double z = (sin*dx + cos*dz) * inverseZ;
        return x*x + z*z > 1.000001;
    }
}
