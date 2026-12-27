using RayTracer.Basics;
using RayTracer.Core;

namespace Tests;

/// <summary>
/// These tests cover the area light's geometry: where across its face it is looked at from, and
/// that those places span the face as they should.  What the sampling does to a shadow -- the soft
/// edge that is the point of it -- is covered by rendering in <see cref="TestLightClauses"/>.
/// </summary>
[TestClass]
public class TestAreaLights
{
    /// <summary>
    /// An area light two units wide each way, centerd at the origin, with the jitter turned off so
    /// the samples land on an exact grid the arithmetic can be checked against.
    /// </summary>
    private static AreaLight PlainGrid(int uSteps, int vSteps) => new ()
    {
        Location = Point.Zero,
        Axis1 = new Vector(2, 0, 0),
        Axis2 = new Vector(0, 0, 2),
        USteps = uSteps,
        VSteps = vSteps,
        Jitter = false
    };

    [TestMethod]
    public void TestTheGridHasASampleForEverySquare()
    {
        Assert.AreEqual(1, PlainGrid(1, 1).SampleCount);
        Assert.AreEqual(16, PlainGrid(4, 4).SampleCount);
        Assert.AreEqual(15, PlainGrid(5, 3).SampleCount);
    }

    [TestMethod]
    public void TestASingleSampleSitsAtTheCenter()
    {
        // A one-by-one area light is a point light at its center, so from anywhere it is looked at
        // just as a lamp there would be.
        AreaLight light = PlainGrid(1, 1);
        Point from = new (0, -10, 0);

        LightSample sample = light.SampleToward(from, 0);

        Assert.IsTrue(sample.Direction.Matches(new Vector(0, 1, 0)), "toward the center from below is up");
        Assert.AreEqual(10, sample.Distance, 1e-9);
        Assert.AreEqual(1, sample.Cone, 1e-9);
    }

    [TestMethod]
    public void TestTheSamplesStandInTheMiddlesOfTheirSquares()
    {
        // A two-wide grid along each axis cuts the face into four squares, and each sample stands in the middle
        // of its own: a quarter of a full axis either way of the center.  The face is two units across each way,
        // so the samples sit at ±0.5 -- within the face, not at its corners, which jittered half a square would
        // have strayed past it.
        AreaLight light = PlainGrid(2, 2);
        List<Point> places = [];
        Point from = new (0, -100, 0);

        for (int index = 0; index < light.SampleCount; index++)
        {
            LightSample sample = light.SampleToward(from, index);

            places.Add(from + sample.Direction * sample.Distance);
        }

        // The four middles, in the grid's order.
        Assert.IsTrue(places[0].Matches(new Point(-0.5, 0, -0.5)));
        Assert.IsTrue(places[1].Matches(new Point(0.5, 0, -0.5)));
        Assert.IsTrue(places[2].Matches(new Point(-0.5, 0, 0.5)));
        Assert.IsTrue(places[3].Matches(new Point(0.5, 0, 0.5)));
    }

    [TestMethod]
    public void TestJitterMovesTheSamplesButKeepsThemNearTheirSquares()
    {
        // With jitter on, the samples are nudged off the middles of their squares, but never out of them: every
        // one stays on the face.
        AreaLight jittered = new ()
        {
            Location = Point.Zero,
            Axis1 = new Vector(2, 0, 0),
            Axis2 = new Vector(0, 0, 2),
            USteps = 4,
            VSteps = 4,
            Jitter = true
        };
        AreaLight plain = PlainGrid(4, 4);
        Point from = new (0, -100, 0);
        bool anyMoved = false;

        for (int index = 0; index < 16; index++)
        {
            Point jitteredPoint = from + Sample(jittered, index);
            Point plainPoint = from + Sample(plain, index);
            double moved = (jitteredPoint - plainPoint).Magnitude;

            // A square here is half a unit across, and the nudge at most half of one each way, so a sample
            // never leaves its square, and never the face.
            Assert.IsTrue(moved <= Math.Sqrt(0.5) * 0.5 + 1e-9, $"sample {index} strayed {moved:F3}, out of its square");
            Assert.IsTrue(Math.Abs(jitteredPoint.X) <= 1 && Math.Abs(jitteredPoint.Z) <= 1, $"sample {index} left the face");

            if (moved > 1e-6)
                anyMoved = true;
        }

        Assert.IsTrue(anyMoved, "jitter should actually move the samples");
    }

    [TestMethod]
    public void TestTheJitterIsTheSameEveryTime()
    {
        // The scatter is fixed once and reused, so a scene renders the same from one run to the
        // next -- which is why two lights built the same way sample the same places.
        AreaLight first = new ()
        {
            Location = Point.Zero, Axis1 = new Vector(2, 0, 0), Axis2 = new Vector(0, 0, 2),
            USteps = 4, VSteps = 4, Jitter = true, Seed = 3
        };
        AreaLight second = new ()
        {
            Location = Point.Zero, Axis1 = new Vector(2, 0, 0), Axis2 = new Vector(0, 0, 2),
            USteps = 4, VSteps = 4, Jitter = true, Seed = 3
        };
        Point from = new (0, -100, 0);

        for (int index = 0; index < 16; index++)
            Assert.IsTrue((Sample(first, index) - Sample(second, index)).Magnitude < 1e-12);
    }

    /// <summary>
    /// An area light two units wide each way, centered at the origin, whose samples are moved about for the point
    /// being lit, as they are where a picture is to be denoised.
    /// </summary>
    private static AreaLight Varied(int uSteps, int vSteps, int variation = 0, int? seed = null) => new ()
    {
        Location = Point.Zero, Axis1 = new Vector(2, 0, 0), Axis2 = new Vector(0, 0, 2),
        USteps = uSteps, VSteps = vSteps, Seed = seed, Variation = variation
    };

    [TestMethod]
    public void TestTheSamplesVaryFromPointToPointOnlyWhenTold()
    {
        // Left alone, every point sees the same places on the face, and nothing is said to be drawn by chance.  Told
        // to vary, a point still sees the same places every time it asks, each in its own square of the face, but
        // a point a step away sees others -- and chance is said to have had a hand in it, so that nobody takes the
        // grain for the scene.
        AreaLight light = Varied(4, 3);
        Point here = new (0.3, -10, 0.7), there = new (0.31, -10, 0.7);

        for (int index = 0; index < light.SampleCount; index++)
        {
            light.Variation = null;
            Scene.DrewByChance = false;

            Assert.IsTrue(PlaceSeen(light, here, index).Matches(PlaceSeen(light, there, index)),
                "left alone, the same places should be seen from everywhere");
            Assert.IsFalse(Scene.DrewByChance, "and nothing taken by chance");

            light.Variation = 5;

            Point seen = PlaceSeen(light, here, index);

            Assert.IsTrue(Scene.DrewByChance, "varied, the light should say its places are drawn by chance");
            Assert.IsTrue(seen.Matches(PlaceSeen(light, here, index)), "a point should see the same every time");
            Assert.IsFalse(seen.Matches(PlaceSeen(light, there, index)), "a step away should see others");
            Assert.AreEqual(index % 4, (int) Math.Floor((seen.X + 1) / 2 * 4), $"sample {index} left its column");
            Assert.AreEqual(index / 4, (int) Math.Floor((seen.Z + 1) / 2 * 3), $"sample {index} left its row");
        }
    }

    [TestMethod]
    public void TestVariedSamplesStayEvenlySpreadWithinTheirRowsAndColumns()
    {
        // Down a column of the grid, the samples stand spread evenly across the column's width, so that a shadow's
        // edge running down the column hides its true share of it to within a sample; and along a row likewise.
        AreaLight light = Varied(5, 4);

        for (int place = 0; place < 20; place++)
        {
            Point from = new (place * 0.13, -10, place * 0.07);
            Point[] seen = Enumerable.Range(0, 20).Select(index => PlaceSeen(light, from, index)).ToArray();

            for (int column = 0; column < 5; column++)
                AssertEven(Enumerable.Range(0, 4).Select(row => (seen[row * 5 + column].X + 1) / 2 * 5 - column));

            for (int row = 0; row < 4; row++)
                AssertEven(Enumerable.Range(0, 5).Select(column => (seen[row * 5 + column].Z + 1) / 2 * 4 - row));
        }

        return;

        void AssertEven(IEnumerable<double> across)
        {
            double[] sorted = across.Order().ToArray();

            for (int index = 1; index < sorted.Length; index++)
                Assert.AreEqual(1.0 / sorted.Length, sorted[index] - sorted[index - 1], 1e-9);
        }
    }

    [TestMethod]
    public void TestVariedSamplesSeeTheWholeFaceEvenlyBetweenThem()
    {
        // From one point the samples miss the true share of the face to one side of a line by a little either way,
        // and between many points they come out right.
        AreaLight light = Varied(3, 3);

        foreach (double line in new[] { -0.7, -0.1, 0.45 })
        {
            double seen = Enumerable.Range(0, 2000)
                .Average(place => Enumerable.Range(0, 9)
                    .Average(index => PlaceSeen(light, new Point(place * 0.011, -10, place * 0.017), index) is var at &&
                                      at.X + 0.4 * at.Z < line ? 1.0 : 0.0));
            // How much of the face lies on that side of the line, by a fine grid over it.
            double truth = Enumerable.Range(0, 400)
                .Average(row => Enumerable.Range(0, 400)
                    .Average(column => (column + 0.5) / 200 - 1 + 0.4 * ((row + 0.5) / 200 - 1) < line ? 1.0 : 0.0));

            Assert.AreEqual(truth, seen, 0.005, $"the face to one side of {line}");
        }
    }

    [TestMethod]
    public void TestLightsVaryApartAndBySeed()
    {
        // Two lights alike but for their numbers vary differently, so the grain of one is not the grain of the other,
        // and so do two alike but for their seeds.
        Point from = new (0.3, -10, 0.7);

        Assert.IsTrue(Apart(Varied(4, 4), Varied(4, 4, 1)) > 8, "each light should vary in its own way");
        Assert.IsTrue(Apart(Varied(4, 4), Varied(4, 4, 0, 7)) > 8, "and a seed should change it");
        Assert.AreEqual(0, Apart(Varied(4, 4), Varied(4, 4)), "the same light should be the same");

        return;

        int Apart(AreaLight one, AreaLight other) => Enumerable.Range(0, 16)
            .Count(index => !PlaceSeen(one, from, index).Matches(PlaceSeen(other, from, index)));
    }

    [TestMethod]
    public void TestALightWithNothingToMoveAboutDoesNotVary()
    {
        // One told "no jitter" keeps to the middles of its squares, and one looked at in a single place to its center,
        // neither by chance; one with a single step along an edge stays on the middle line that way.
        Point from = new (0.3, -10, 0.7);
        AreaLight plain = PlainGrid(4, 4), same = PlainGrid(4, 4), single = Varied(1, 1), strip = Varied(1, 6);

        plain.Variation = 3;
        Scene.DrewByChance = false;

        for (int index = 0; index < 16; index++)
            Assert.IsTrue(PlaceSeen(same, from, index).Matches(PlaceSeen(plain, from, index)), $"sample {index}");

        Assert.IsTrue(PlaceSeen(single, from, 0).Matches(Point.Zero), "one sample should stand at the center");
        Assert.IsFalse(Scene.DrewByChance, "neither should take anything by chance");

        for (int index = 0; index < 6; index++)
            Assert.AreEqual(0, PlaceSeen(strip, from, index).X, 1e-9, "a strip should be seen along its middle");
    }

    /// <summary>
    /// Rebuilds the place on a light's face one of its samples stands at, seen from a point.
    /// </summary>
    private static Point PlaceSeen(AreaLight light, Point from, int index)
    {
        LightSample sample = light.SampleToward(from, index);

        return from + sample.Direction * sample.Distance;
    }

    /// <summary>
    /// Rebuilds a sample's position, as an offset from the shaded point, from its direction and
    /// distance.
    /// </summary>
    private static Vector Sample(AreaLight light, int index)
    {
        LightSample sample = light.SampleToward(new Point(0, -100, 0), index);

        return sample.Direction * sample.Distance;
    }
}
