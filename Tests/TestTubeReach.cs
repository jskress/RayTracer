using RayTracer.Basics;
using RayTracer.Core;
using RayTracer.Geometry;

namespace Tests;

/// <summary>
/// These tests hold the early look a curved tube takes at a ray, <see cref="TubeReach"/>, to the tube itself: a
/// line it passes by must be one that meets nothing.  The tube is worked out here apart from the engine, as balls
/// strung very closely along the curve.
/// </summary>
[TestClass]
public class TestTubeReach
{
    private const int Balls = 4000;
    private const int Lines = 4000;

    /// <summary>
    /// A line that goes through any of the balls may never be passed by, whatever the curve and however its
    /// thickness varies; and most of those that miss by a good deal should be, or there is no point to it.
    /// </summary>
    [TestMethod]
    public void TestNoLineThatMeetsATubeIsPassedBy()
    {
        Random random = new (1163);
        int met = 0, missed = 0, passed = 0;

        for (int count = 0; count < 40; count++)
        {
            Point[] controls = Enumerable.Range(0, 3 + count % 2).Select(_ => PlaceIn(random, 3)).ToArray();
            double[] radii = controls.Select(_ => 0.02 + 0.3 * random.NextDouble()).ToArray();
            TubeReach reach = new (controls, radii);
            (Point Middle, double Radius)[] balls = Enumerable.Range(0, Balls + 1)
                .Select(ball => BallAt(controls, radii, (double) ball / Balls))
                .ToArray();

            for (int line = 0; line < Lines / 40; line++)
            {
                // Half are aimed to graze a ball, where being wrong would show.
                (Point middle, double radius) = balls[random.Next(balls.Length)];
                Point through = line % 2 == 0
                    ? PlaceIn(random, 4)
                    : middle + AsUnit(PlaceIn(random, 1)) * radius * (0.9 + 0.2 * random.NextDouble());
                Point from = PlaceIn(random, 9);
                Ray ray = new (from, (through - from) * (0.1 + 3 * random.NextDouble()));
                double nearest = balls.Min(ball => OffTheLine(ball.Middle, ray) - ball.Radius);
                bool mayMeet = reach.MayMeet(ray);

                if (nearest < 0)
                {
                    met++;
                    Assert.IsTrue(mayMeet, $"A line {-nearest} inside tube {count} was passed by.");
                }
                else if (nearest > 0.5)
                {
                    missed++;

                    if (!mayMeet)
                        passed++;
                }
            }
        }

        Assert.IsTrue(met > 1000, $"Only {met} lines met a tube.");
        Assert.IsTrue(missed > 300, $"Only {missed} lines missed a tube well.");
        Assert.IsTrue(passed > 0.95 * missed, $"Of {missed} lines that missed well, only {passed} were passed by.");
    }

    /// <summary>
    /// The same of whole segments, which must be met by just the rays whose lines go through the balls.
    /// </summary>
    [TestMethod]
    public void TestCurvedSegmentsAreMetWhereTheyStand()
    {
        Random random = new (1345);
        int met = 0;

        for (int count = 0; count < 30; count++)
        {
            Point[] controls = Enumerable.Range(0, 3 + count % 2).Select(_ => PlaceIn(random, 3)).ToArray();
            double[] radii = controls.Select(_ => 0.05 + 0.15 * random.NextDouble()).ToArray();
            Surface segment = controls.Length == 3
                ? new TubeQuadSegment
                {
                    Start = controls[0], StartRadius = radii[0], Control = controls[1], ControlRadius = radii[1],
                    End = controls[2], EndRadius = radii[2]
                }
                : new TubeCubicSegment
                {
                    Start = controls[0], StartRadius = radii[0], Control1 = controls[1], Control1Radius = radii[1],
                    Control2 = controls[2], Control2Radius = radii[2], End = controls[3], EndRadius = radii[3]
                };
            // The ends are cut square across the curve, so balls near them stick out of the segment.
            (Point Middle, double Radius)[] balls = Enumerable.Range(Balls / 5, 3 * Balls / 5)
                .Select(ball => BallAt(controls, radii, (double) ball / Balls))
                .ToArray();

            segment.PrepareForRendering();

            for (int line = 0; line < 60; line++)
            {
                (Point middle, double radius) = balls[random.Next(balls.Length)];
                Point through = middle + AsUnit(PlaceIn(random, 1)) * radius * 0.9 * random.NextDouble();
                Point from = PlaceIn(random, 9);
                List<Intersection> intersections = [];

                segment.AddIntersections(new Ray(from, (through - from).Unit), intersections);

                met++;
                Assert.IsTrue(intersections.Count > 0, $"A ray through the middle of tube {count} met nothing.");
            }
        }

        Assert.AreEqual(1800, met);
    }

    /// <summary>
    /// A tube drawn back onto one place, and a ray that sets off from inside one, are not passed by either.
    /// </summary>
    [TestMethod]
    public void TestAShortTubeAndARayFromInsideAreMet()
    {
        Point place = new (1, 2, 3);
        TubeReach ball = new ([place, place, place], 0.5, 0.5, 0.5);

        Assert.IsTrue(ball.MayMeet(new Ray(new Point(1, 2, -9), new Vector(0, 0, 1))));
        Assert.IsTrue(ball.MayMeet(new Ray(place, new Vector(0, 1, 0))));
        Assert.IsFalse(ball.MayMeet(new Ray(new Point(1, 2.6, -9), new Vector(0, 0, 1))));

        // Straight along the whole of a straight one, where the chord is seen as a point.
        TubeReach straight = new ([new Point(0, 0, 0), new Point(1, 0, 0), new Point(2, 0, 0)], 0.1, 0.1, 0.1);

        Assert.IsTrue(straight.MayMeet(new Ray(new Point(-5, 0.0999, 0), new Vector(1, 0, 0))));
        Assert.IsFalse(straight.MayMeet(new Ray(new Point(-5, 0.1001, 0), new Vector(1, 0, 0))));

        // And across it, by a hair to either side.
        Assert.IsTrue(straight.MayMeet(new Ray(new Point(0.7, 0.0999, -5), new Vector(0, 0, 1))));
        Assert.IsFalse(straight.MayMeet(new Ray(new Point(0.7, 0.1001, -5), new Vector(0, 0, 1))));
    }

    private static Vector AsUnit(Point point) => (point - Point.Zero).Unit;

    private static Point PlaceIn(Random random, double reach) => new (
        reach * (2 * random.NextDouble() - 1), reach * (2 * random.NextDouble() - 1),
        reach * (2 * random.NextDouble() - 1));

    /// <summary>
    /// This method returns the ball a tube has at one place along it, by Bernstein's sum.
    /// </summary>
    private static (Point, double) BallAt(Point[] controls, double[] radii, double t)
    {
        double[] shares = controls.Length == 3
            ? [(1 - t) * (1 - t), 2 * t * (1 - t), t * t]
            : [Math.Pow(1 - t, 3), 3 * t * (1 - t) * (1 - t), 3 * t * t * (1 - t), t * t * t];

        return (
            new Point(
                shares.Zip(controls, (share, control) => share * control.X).Sum(),
                shares.Zip(controls, (share, control) => share * control.Y).Sum(),
                shares.Zip(controls, (share, control) => share * control.Z).Sum()),
            shares.Zip(radii, (share, radius) => share * radius).Sum());
    }

    private static double OffTheLine(Point place, Ray ray) =>
        (place - ray.Origin).Cross(ray.Direction).Magnitude / ray.Direction.Magnitude;
}
