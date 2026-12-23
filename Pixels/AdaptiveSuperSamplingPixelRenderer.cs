using RayTracer.Core;
using RayTracer.Graphics;

namespace RayTracer.Pixels;

/// <summary>
/// This class renders a pixel by firing five rays for each pixel in a pattern that looks
/// like the 5-pip side of a die.  If any of the four corner colors differ from the center
/// color by more than a threshold, recursion will happen on that corner (up to a certain
/// depth).  Then the five colors are averaged to produce the final color.
/// <para>
/// **A corner drawn by chance has no say in whether it is looked at more closely.**  Light found by looking in a few
/// directions of many is grainy: most places come out a little dark, and a few very bright, and only on the average
/// of them all is it right.  A bright corner beside a dark center, looked at again, is averaged with four darker
/// places and counts for a fifth of what it did; a dark one beside a dark center is let stand and counts for the
/// whole.  So the more a color weighed the less it was likely to be bright, and a room lit by bounced light came
/// out a third too dark.  What a color weighs must not hang on the color, so for a corner drawn by chance (see
/// <see cref="Scene.DrewByChance"/>) it is the next corner round that says, by differing from the center or not.
/// An edge that runs through the pixel is as well found by that, and the rest is just as it was: a corner nothing
/// was drawn for is still asked itself.
/// </para>
/// </summary>
public class AdaptiveSuperSamplingPixelRenderer : PixelRenderer
{
    /// <summary>
    /// How far a corner's color may sit from the center's before that corner is looked at more
    /// closely.  A tenth was the only value this ever had, and it was written into the class where
    /// nobody could reach it.
    /// </summary>
    internal const double DefaultThreshold = 0.1;

    private readonly int _maximumDepth;
    private readonly double _threshold;

    public AdaptiveSuperSamplingPixelRenderer(
        PixelToRayConverter converter, int maximumDepth, double threshold = DefaultThreshold)
        : base(converter)
    {
        _maximumDepth = maximumDepth;
        _threshold = threshold;
    }

    /// <summary>
    /// This method is used to render a specific pixel by determining the appropriate
    /// color and returning it.  The implementation of this method must be stateless
    /// since the same instance is used for all pixels.
    /// </summary>
    /// <param name="scene">The scene being rendered.</param>
    /// <param name="x">The X coordinate of the pixel to render.</param>
    /// <param name="y">The Y coordinate of the pixel to render.</param>
    /// <returns>The color for the indicated pixel.</returns>
    public override Color Render(Scene scene, int x, int y)
    {
        return Evaluate(scene, x, y, 0.5, 0.5, 0.25, _maximumDepth);
    }

    /// <summary>
    /// This method is used to evaluate the color for a particular point within a pixel.
    /// It will recurse as necessary.
    /// </summary>
    /// <param name="scene">The scene being rendered.</param>
    /// <param name="x">The X coordinate of the pixel to render.</param>
    /// <param name="y">The Y coordinate of the pixel to render.</param>
    /// <param name="cx">The X coordinate of what to take as the center of our five points.</param>
    /// <param name="cy">The Y coordinate of what to take as the center of our five points.</param>
    /// <param name="shift">The amount of shift to get the four surrounding points.</param>
    /// <param name="depth">The current recursion depth, aiming toward 0.</param>
    /// <param name="known">The color already traced at the center, if it was: the corner of the square this one
    /// subdivides, which is the middle of this one.  Traced again, a fifth of the rays where a pixel subdivides were
    /// ones already followed.</param>
    /// <returns>The color for the given point within the pixel.</returns>
    private Color Evaluate(Scene scene, int x, int y, double cx, double cy, double shift, int depth, Color known = null)
    {
        Color center = known ?? LookAt(scene, x, y, cx, cy, 0, 0).Color;
        Look topLeft = LookAt(scene, x, y, cx, cy, -shift, -shift);
        Look topRight = LookAt(scene, x, y, cx, cy, shift, -shift);
        Look bottomLeft = LookAt(scene, x, y, cx, cy, -shift, shift);
        Look bottomRight = LookAt(scene, x, y, cx, cy, shift, shift);

        if (depth <= 0)
            return Average(center, topLeft.Color, topRight.Color, bottomLeft.Color, bottomRight.Color);

        double nextShift = shift / 2;
        Color seen = Seen is null ? center : Seen(center);

        depth--;

        // Each corner beside the one next to it round the pixel, for one drawn by chance to be judged by.
        return Average(
            center,
            LooksCloser(seen, topLeft, topRight)
                ? Evaluate(scene, x, y, cx - shift, cy - shift, nextShift, depth, topLeft.Color)
                : topLeft.Color,
            LooksCloser(seen, topRight, bottomRight)
                ? Evaluate(scene, x, y, cx + shift, cy - shift, nextShift, depth, topRight.Color)
                : topRight.Color,
            LooksCloser(seen, bottomLeft, topLeft)
                ? Evaluate(scene, x, y, cx - shift, cy + shift, nextShift, depth, bottomLeft.Color)
                : bottomLeft.Color,
            LooksCloser(seen, bottomRight, bottomLeft)
                ? Evaluate(scene, x, y, cx + shift, cy + shift, nextShift, depth, bottomRight.Color)
                : bottomRight.Color);
    }

    /// <summary>
    /// This method averages a square's five colors.
    /// </summary>
    private static Color Average(Color center, Color topLeft, Color topRight, Color bottomLeft, Color bottomRight)
    {
        return Colors.Average([center, topLeft, topRight, bottomLeft, bottomRight]);
    }

    /// <summary>
    /// This method looks at one spot within a pixel, noting whether chance had a hand in what is seen there.
    /// </summary>
    /// <param name="scene">The scene being rendered.</param>
    /// <param name="x">The X coordinate of the pixel to render.</param>
    /// <param name="y">The Y coordinate of the pixel to render.</param>
    /// <param name="centerX">The X offset within the pixel to treat as center.</param>
    /// <param name="centerY">The Y offset within the pixel to treat as center.</param>
    /// <param name="shiftX">The amount to shift the X coordinate off that center.</param>
    /// <param name="shiftY">The amount to shift the Y coordinate off that center.</param>
    /// <returns>What is seen there.</returns>
    internal virtual Look LookAt(
        Scene scene, int x, int y, double centerX, double centerY, double shiftX, double shiftY)
    {
        Scene.DrewByChance = false;

        Color color = Trace(scene, x, y, centerX, centerY, shiftX, shiftY);

        return new Look(color, Scene.DrewByChance);
    }

    /// <summary>
    /// This method notes whether a corner is to be looked at more closely: whether it differs from the center, or,
    /// for one drawn by chance, whether the next corner round does.
    /// </summary>
    /// <param name="seenCenter">The center's color, as the picture will show it.</param>
    /// <param name="corner">The corner.</param>
    /// <param name="next">The next corner round the pixel.</param>
    /// <returns><c>true</c> if the corner is to be looked at more closely.</returns>
    private bool LooksCloser(Color seenCenter, Look corner, Look next)
    {
        return Differs(seenCenter, corner.ByChance ? next.Color : corner.Color);
    }

    /// <summary>
    /// This method notes whether a corner differs from the center, as the picture will show it, by more than
    /// the threshold.
    /// </summary>
    private bool Differs(Color seenCenter, Color corner)
    {
        return seenCenter.Distance(Seen is null ? corner : Seen(corner)) > _threshold;
    }

    /// <summary>
    /// This record holds what is seen at one spot within a pixel.
    /// </summary>
    /// <param name="Color">The color seen there.</param>
    /// <param name="ByChance">Whether chance had a hand in it.</param>
    internal readonly record struct Look(Color Color, bool ByChance);
}
