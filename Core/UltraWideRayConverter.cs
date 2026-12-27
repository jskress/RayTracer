using RayTracer.Basics;
using RayTracer.General;

namespace RayTracer.Core;

/// <summary>
/// This class is the ultra-wide projection: a rectangular wide-angle one that fills the whole
/// frame rather than a circle, with less of the corner stretch a very wide perspective camera
/// has.  The field of view is the angle across the width; the height takes as much of it as the
/// image's shape calls for.  Each pixel maps to a longitude and a latitude, so the world curves
/// away toward the edges, but the frame stays a rectangle.
/// <para>
/// It has no flat lens to gather across, so a scene that asks it for an aperture is warned and
/// gets a pinhole.  The shutter still works, so it may still be set moving.
/// </para>
/// </summary>
public class UltraWideRayConverter : PixelToRayConverter
{
    private readonly double _halfHorizontal;
    private readonly double _halfVertical;
    private readonly double _spread;

    public UltraWideRayConverter(
        RenderContext context, double fieldOfView, Matrix transform, CameraSampler sampler)
        : base(context, transform, sampler)
    {
        _halfHorizontal = fieldOfView / 2;
        _halfVertical = _halfHorizontal / Aspect;

        // How much of the sky one pixel covers.  Across the frame a pixel turns the ray by the
        // field of view over the width, and up it by the vertical field over the height -- and those
        // come to the same number, since the vertical field is the horizontal one divided by the very
        // aspect that relates the two.  Nearer the top and bottom the horizontal turn shrinks by the
        // cosine of the latitude, so this is the wider of the two everywhere, which is the side to
        // err on.
        _spread = _halfHorizontal * 2.0 / Width;
    }

    /// <summary>
    /// This method is used to generate a ray for the pixel at the given location.
    /// </summary>
    public override Ray GetRayForPixel(
        int x, int y, double centerX = 0.5, double centerY = 0.5,
        double shiftX = 0, double shiftY = 0, int sampleIndex = 0)
    {
        (double fx, double fy) = FrameCoordinate(x, y, centerX, centerY, shiftX, shiftY);
        int instant = Sampler.InstantFor(sampleIndex, x + centerX + shiftX, y + centerY + shiftY);

        double longitude = fx * _halfHorizontal;
        double latitude = fy * _halfVertical;

        double cosLatitude = Math.Cos(latitude);
        double dirX = Math.Sin(longitude) * cosLatitude;
        double dirY = Math.Sin(latitude);
        double dirZ = -Math.Cos(longitude) * cosLatitude;

        Point origin = InverseTransform * Point.Zero;
        Vector direction = (InverseTransform * new Point(dirX, dirY, dirZ) - origin).Unit;

        return new Ray(origin, direction, instant, _spread);
    }
}
