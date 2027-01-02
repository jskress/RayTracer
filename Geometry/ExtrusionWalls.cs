using RayTracer.Basics;
using RayTracer.Core;
using RayTracer.Graphics;

namespace RayTracer.Geometry;

/// <summary>
/// This class holds the walls of an extrusion, one for each segment of its outline, and finds where a ray meets
/// them.
/// <para>
/// **A ray is between an extrusion's two faces for a short way only**, and seen from above, along the way the
/// outline was pushed, that way is a short line.  A window's tracery is a plate a hand deep with a hundred
/// curves cut through it, and a ray through it passes near one or two of them.  So each segment has a box
/// round it, and each run of eight a box round theirs, and a wall whose box that line misses is passed by.
/// What is found is what asking every wall finds, in the order the outline is drawn.
/// </para>
/// </summary>
internal sealed class ExtrusionWalls
{
    private const int RunLength = 8;

    private readonly ExtrusionPathSurface[] _walls;
    private readonly Extent[] _extents;
    private readonly Extent[] _runs;
    private readonly double _minimumY;
    private readonly double _maximumY;

    /// <summary>
    /// This constructor stands a wall on each segment of an outline.
    /// </summary>
    /// <param name="segments">The outline's segments.</param>
    /// <param name="minimumY">Where the walls begin.</param>
    /// <param name="maximumY">Where they end.</param>
    public ExtrusionWalls(IReadOnlyList<IPathSegment> segments, double minimumY, double maximumY)
    {
        _minimumY = minimumY;
        _maximumY = maximumY;
        _walls = segments.Select(segment => new ExtrusionPathSurface(segment, minimumY, maximumY)).ToArray();
        _extents = segments.Select(segment => Extent.Of(segment.Points)).ToArray();
        _runs = _extents.Chunk(RunLength).Select(Extent.Of).ToArray();
    }

    /// <summary>
    /// This method adds every place where a ray meets the walls.
    /// </summary>
    /// <param name="surface">The extrusion the walls are of.</param>
    /// <param name="ray">The ray.</param>
    /// <param name="intersections">The list to add to.</param>
    public void AddIntersections(Surface surface, Ray ray, List<Intersection> intersections)
    {
        TwoDRay projected = TwoDRay.ProjectedToXz(ray);
        Extent between = BetweenTheFaces(ray);

        for (int run = 0; run < _runs.Length; run++)
        {
            if (_runs[run].Misses(between))
                continue;

            int end = Math.Min((run + 1) * RunLength, _walls.Length);

            for (int index = run * RunLength; index < end; index++)
            {
                if (_extents[index].Misses(between))
                    continue;

                foreach (TwoDIntersection intersection in _walls[index].GetTwoDIntersections(ray, projected))
                {
                    if (intersection is not null)
                        intersections.Add(intersection.FromXz(surface));
                }
            }
        }
    }

    /// <summary>
    /// This method returns the box round a ray's way between the two faces, seen from above.  It is drawn a
    /// little large, so that no crossing is lost to rounding; a ray that runs level, or an extrusion with no
    /// end, has no such way, and is given a box that holds everything.
    /// </summary>
    private Extent BetweenTheFaces(Ray ray)
    {
        double rise = ray.Direction.Y;
        double first = (_minimumY - ray.Origin.Y) / rise;
        double second = (_maximumY - ray.Origin.Y) / rise;
        double x1 = ray.Origin.X + first * ray.Direction.X, z1 = ray.Origin.Z + first * ray.Direction.Z;
        double x2 = ray.Origin.X + second * ray.Direction.X, z2 = ray.Origin.Z + second * ray.Direction.Z;
        double spare = 1e-6 * (Math.Abs(x2 - x1) + Math.Abs(z2 - z1)) +
                       1e-9 * (Math.Abs(x1) + Math.Abs(z1) + Math.Abs(ray.Origin.X) + Math.Abs(ray.Origin.Z));

        return double.IsFinite(spare)
            ? new Extent(
                Math.Min(x1, x2) - spare, Math.Min(z1, z2) - spare, Math.Max(x1, x2) + spare, Math.Max(z1, z2) + spare)
            : Extent.Everywhere;
    }

    /// <summary>
    /// This record holds a box in the plane of the outline.
    /// </summary>
    private readonly record struct Extent(double LeastX, double LeastY, double MostX, double MostY)
    {
        public static readonly Extent Everywhere = new (
            double.NegativeInfinity, double.NegativeInfinity, double.PositiveInfinity, double.PositiveInfinity);

        public static Extent Of(TwoDPoint[] points) => new (
            points.Min(point => point.X), points.Min(point => point.Y),
            points.Max(point => point.X), points.Max(point => point.Y));

        public static Extent Of(Extent[] parts) => new (
            parts.Min(part => part.LeastX), parts.Min(part => part.LeastY),
            parts.Max(part => part.MostX), parts.Max(part => part.MostY));

        public bool Misses(Extent other) =>
            other.MostX < LeastX || other.LeastX > MostX || other.MostY < LeastY || other.LeastY > MostY;
    }
}
