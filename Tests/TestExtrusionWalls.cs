using RayTracer.Basics;
using RayTracer.Core;
using RayTracer.Geometry;
using RayTracer.Graphics;

namespace Tests;

/// <summary>
/// These tests hold an extrusion's walls, most of which a ray is never asked about, to what asking every wall
/// finds, and an outline's count of crossings to one made from many short lines.
/// </summary>
[TestClass]
public class TestExtrusionWalls
{
    /// <summary>
    /// Every crossing is found, in the same order and at the same distance to the last bit, by rays of every
    /// slant: level, straight down, aimed along a wall, and setting off from between the faces.
    /// </summary>
    [TestMethod]
    public void TestTheWallsFindWhatAskingEachOfThemFinds()
    {
        Random random = new (4534);
        IReadOnlyList<IPathSegment> segments = Tracery().NormalizeFor3D().Segments;
        ExtrusionPathSurface[] each = segments.Select(s => new ExtrusionPathSurface(s, -0.1, 0.25)).ToArray();
        ExtrusionWalls walls = new (segments, -0.1, 0.25);
        Sphere owner = new ();
        int found = 0;

        Assert.IsTrue(segments.Count > 70, $"The outline has only {segments.Count} segments.");

        for (int count = 0; count < 20_000; count++)
        {
            Point from = new (Between(random, -8, 8), Between(random, -3, 3), Between(random, -8, 8));
            Point to = new (Between(random, -5, 5), Between(random, -0.1, 0.25), Between(random, -5, 5));
            Vector way = (count % 8) switch
            {
                0 => new Vector(to.X - from.X, 0, to.Z - from.Z),
                1 => new Vector(0, -1, 0),
                2 => new Vector(1, Between(random, -1e-7, 1e-7), 0),
                _ => to - from
            };

            if (count % 8 is 0 or 2 or 3)
                from = new Point(from.X, Between(random, -0.1, 0.25), from.Z);

            Ray ray = new (from, way);
            TwoDRay projected = TwoDRay.ProjectedToXz(ray);
            double[] expected = each.SelectMany(wall => wall.GetTwoDIntersections(ray, projected))
                .Where(intersection => intersection is not null)
                .Select(intersection => intersection.FromXz(owner).Distance)
                .ToArray();
            List<Intersection> actual = [];

            walls.AddIntersections(owner, ray, actual);

            CollectionAssert.AreEqual(expected, actual.Select(intersection => intersection.Distance).ToArray());
            found += expected.Length;
        }

        Assert.IsTrue(found > 10_000, $"Only {found} crossings were looked for.");
    }

    /// <summary>
    /// Walls with no end have no short way between two faces, and every one of them is asked.
    /// </summary>
    [TestMethod]
    public void TestEndlessWallsAreMet()
    {
        IReadOnlyList<IPathSegment> segments = Tracery().NormalizeFor3D().Segments;
        ExtrusionWalls walls = new (segments, double.NegativeInfinity, double.PositiveInfinity);
        List<Intersection> intersections = [];

        walls.AddIntersections(
            new Sphere(), new Ray(new Point(-9, 400, 4.9), new Vector(1, 2, 0)), intersections);

        Assert.AreEqual(2, intersections.Count);
    }

    /// <summary>
    /// Whether a place is inside a curved outline is the same as whether it is inside the same outline drawn in
    /// short lines, wherever it lies but on the line itself.
    /// </summary>
    [TestMethod]
    public void TestPlacesAreInsideWhereTheyShouldBe()
    {
        Random random = new (1729);
        GeneralPath path = Tracery();
        List<(TwoDPoint From, TwoDPoint To)> lines = path.Segments.SelectMany(InShortLines).ToList();
        int inside = 0, looked = 0;

        for (int count = 0; count < 4000; count++)
        {
            TwoDPoint place = new (Between(random, -6, 6), Between(random, -6, 6));

            if (lines.Any(line => OffTheLine(place, line.From, line.To) < 0.002))
                continue;

            bool expected = lines.Count(line => line.From.Y > place.Y != line.To.Y > place.Y &&
                line.From.X + (place.Y - line.From.Y) * (line.To.X - line.From.X) / (line.To.Y - line.From.Y) >
                place.X) % 2 == 1;

            Assert.AreEqual(expected, path.Contains(place), $"At ({place.X}, {place.Y}).");

            looked++;

            if (expected)
                inside++;
        }

        Assert.IsTrue(looked > 3500 && inside > 1000, $"{inside} inside of {looked} looked at.");
    }

    private static double Between(Random random, double from, double to) =>
        from + (to - from) * random.NextDouble();

    /// <summary>
    /// This method returns a square plate cut through by rings of petals, some drawn in cubics and some in
    /// quadratics, as a rose window's tracery is.
    /// </summary>
    private static GeneralPath Tracery()
    {
        GeneralPath path = new GeneralPath()
            .MoveTo(-5, -5).LineTo(5, -5).LineTo(5, 5).LineTo(-5, 5).ClosePath();

        for (int ring = 0; ring < 2; ring++)
        {
            for (int petal = 0; petal < 12; petal++)
            {
                double angle = 2 * Math.PI * (petal + 0.5 * ring) / 12;
                double near = 1 + 2 * ring, wide = 0.22 + 0.3 * ring;
                TwoDPoint At(double along, double across) => new (
                    along * Math.Cos(angle) - across * Math.Sin(angle),
                    along * Math.Sin(angle) + across * Math.Cos(angle));

                path.MoveTo(At(near, 0));

                if (ring == 0)
                {
                    path.QuadTo(At(near + 0.5, wide * 2), At(near + 1, wide))
                        .QuadTo(At(near + 1.6, 0), At(near + 1, -wide))
                        .QuadTo(At(near + 0.5, -wide * 2), At(near, 0));
                }
                else
                {
                    path.CubicTo(At(near + 0.3, wide), At(near + 0.7, wide), At(near + 1, wide * 0.8))
                        .CubicTo(At(near + 1.6, wide * 0.6), At(near + 1.6, -wide * 0.6), At(near + 1, -wide * 0.8))
                        .CubicTo(At(near + 0.7, -wide), At(near + 0.3, -wide), At(near, 0));
                }

                path.ClosePath();
            }
        }

        return path;
    }

    private static IEnumerable<(TwoDPoint, TwoDPoint)> InShortLines(IPathSegment segment)
    {
        TwoDPoint[] points = segment.Points;
        TwoDPoint last = points[0];

        for (int step = 1; step <= 60; step++)
        {
            TwoDPoint[] left = points;

            while (left.Length > 1)
            {
                left = left.Zip(left.Skip(1), (one, two) => new TwoDPoint(
                    one.X + (two.X - one.X) * step / 60, one.Y + (two.Y - one.Y) * step / 60)).ToArray();
            }

            yield return (last, left[0]);

            last = left[0];
        }
    }

    private static double OffTheLine(TwoDPoint place, TwoDPoint from, TwoDPoint to)
    {
        double x = to.X - from.X, y = to.Y - from.Y;
        double square = x * x + y * y;
        double share = square > 0
            ? Math.Clamp(((place.X - from.X) * x + (place.Y - from.Y) * y) / square, 0, 1)
            : 0;

        return Math.Sqrt(
            Math.Pow(from.X + share * x - place.X, 2) + Math.Pow(from.Y + share * y - place.Y, 2));
    }
}
