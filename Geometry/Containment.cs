using RayTracer.Basics;
using RayTracer.Core;

namespace RayTracer.Geometry;

/// <summary>
/// This class answers whether a place is inside a closed surface, for the things that fill a surface with
/// something of their own: the points a grown tree grows toward, the seeds a fracture breaks a solid around.
/// </summary>
internal static class Containment
{
    // The three ways looked out from a place to tell whether it is inside a surface, the place inside if most of
    // them say so: none of them along an axis, so that none runs along the edge or the seam of anything ordinary.
    private static readonly Vector[] Looks =
    [
        new Vector(0.267, 0.534, 0.802).Unit, new Vector(-0.873, 0.218, -0.436).Unit,
        new Vector(0.408, -0.816, 0.408).Unit
    ];

    /// <summary>
    /// This method reports whether a place, in the space a surface stands in, is inside it: inside any of a group's
    /// surfaces, inside what an instance shares, and otherwise inside by most of three looks out crossing it an odd
    /// number of times.
    /// <para>
    /// A group is asked part by part, since its parts may overlap -- a crown of three spheres -- and a look out
    /// through two of them crosses an even number of times from a place inside both.
    /// </para>
    /// </summary>
    internal static bool Holds(Surface surface, Point place)
    {
        switch (surface)
        {
            // A group built of sheets -- a mesh of triangles, from a Wavefront file, a closed sweep or a height field
            // -- is one hull, and asked part by part no triangle holds anything, so nothing was ever inside it.  It
            // is counted whole, by crossings, as a single closed surface is.
            case Group group when !HoldsSheets(group):
            {
                Point inside = group.InverseTransformAt(0) * place;

                return group.Surfaces.Any(child => Holds(child, inside));
            }
            case Instance instance:
                return Holds(instance.Prototype, instance.InverseTransformAt(0) * place);
        }

        int odd = 0;

        foreach (Vector look in Looks)
        {
            List<Intersection> crossings = [];

            surface.Intersect(new Ray(place, look), crossings);

            if (crossings.Count(crossing => crossing.Distance > 0) % 2 == 1)
                odd++;
        }

        return odd >= 2;
    }

    /// <summary>
    /// This method returns the runs of a ray inside a solid, the ray being in the space the solid stands in.
    /// </summary>
    /// <param name="solid">The solid, readied.</param>
    /// <param name="ray">The ray, which should set off from outside it.</param>
    /// <returns>Where the ray goes in and where it comes out again, nearest first, none of them overlapping.</returns>
    internal static List<(double In, double Out)> RunsInside(Surface solid, Ray ray)
    {
        if (solid is Instance || (solid is Group group && !HoldsSheets(group)))
            return RunsWithin(solid, solid.InverseTransformAt(0).Transform(ray));

        List<Intersection> crossings = [];

        solid.Intersect(ray, crossings);

        return Between(crossings);
    }

    /// <summary>
    /// This method returns the runs of a ray inside a solid, the ray being in the solid's own space, before its
    /// transforms: inside any part of a group (its parts may overlap, and a ray through two of them crosses an even
    /// number of times from inside both), inside what an instance shares, and otherwise between alternate crossings.
    /// </summary>
    /// <param name="solid">The solid, readied.</param>
    /// <param name="ray">The ray, which should set off from outside it.</param>
    /// <returns>Where the ray goes in and where it comes out again, nearest first, none of them overlapping.</returns>
    internal static List<(double In, double Out)> RunsWithin(Surface solid, Ray ray)
    {
        switch (solid)
        {
            case Group group when !HoldsSheets(group):
                return Merged(group.Surfaces.SelectMany(part => RunsInside(part, ray)));
            case Instance instance:
                return RunsInside(instance.Prototype, ray);
        }

        List<Intersection> crossings = [];

        solid.AddIntersections(ray, crossings);

        return Between(crossings);
    }

    // The runs between one crossing and the next, and the next two, and so on.  One left over is let go.
    private static List<(double In, double Out)> Between(List<Intersection> crossings)
    {
        List<(double In, double Out)> runs = [];
        List<double> distances = crossings.Select(crossing => crossing.Distance).Order().ToList();

        for (int at = 0; at + 1 < distances.Count; at += 2)
            runs.Add((distances[at], distances[at + 1]));

        return runs;
    }

    // Runs that overlap or touch joined into one.
    private static List<(double In, double Out)> Merged(IEnumerable<(double In, double Out)> runs)
    {
        List<(double In, double Out)> merged = [];

        foreach ((double into, double outOf) in runs.OrderBy(run => run.In))
        {
            if (merged.Count > 0 && into <= merged[^1].Out)
                merged[^1] = (merged[^1].In, Math.Max(merged[^1].Out, outOf));
            else
                merged.Add((into, outOf));
        }

        return merged;
    }

    // Whether a group is made, anywhere in it, of sheets rather than of closed solids.
    internal static bool HoldsSheets(Surface surface) =>
        surface.IsASheet || (surface is Group group && group.Surfaces.Any(HoldsSheets));
}
