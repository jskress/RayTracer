using RayTracer.Basics;
using RayTracer.Fields;
using RayTracer.Graphics;
using RayTracer.Patterns;
using RayTracer.Pigments;
using RayTracer.Terms;

namespace Tests;

[TestClass]
public class TestPatternFiltering
{
    [TestMethod]
    public void TestTheNoiseAveragesAreWhatTheyAreWrittenDownAs()
    {
        // Two constants are measured off the noise generator rather than derived, and band-limiting
        // leans on both: a layer of noise too fine to see is faded toward its own average, and
        // fading toward the wrong number stains everything it touches rather than merely softening
        // it.  Measured wrong once already -- fading toward nought took a granite wall twice as far
        // from a supersampled truth as no filtering at all.
        //
        // So they are checked here.  If the noise is ever changed, this is what says so.
        NoiseGenerator generator = NoiseGenerator.ForSeed(11);
        double value = 0, rectified = 0, cubed = 0;
        Vector displacement = new (0, 0, 0);
        int count = 0;

        for (int x = 0; x < 40; x++)
        for (int y = 0; y < 40; y++)
        for (int z = 0; z < 40; z++)
        {
            Point point = new (x * 0.37, y * 0.41, z * 0.43);
            double noise = generator.Noise(point);

            value += noise;
            cubed += noise * noise * noise;
            rectified += Math.Abs(0.5 - noise);
            displacement += generator.DNoise(point);
            count++;
        }

        Assert.AreEqual(NoiseGenerator.AverageValue, value / count, 0.01,
            "the noise no longer averages what the band-limiting believes it does");
        Assert.AreEqual(NoiseGenerator.AverageRectifiedValue, rectified / count, 0.01,
            "the rectified noise no longer averages what granite's band-limiting believes");
        Assert.AreEqual(NoiseGenerator.AverageCubedValue, cubed / count, 0.01,
            "the cubed noise no longer averages what the dents band-limiting believes");

        // And this is the one that may be faded toward nothing, which is why it is worth pinning.
        Assert.AreEqual(0, displacement.Magnitude / count, 0.01,
            "the displacement noise is no longer centred on nothing, so fading it out now shifts " +
            "every pattern that turbulence stirs");
    }

    [TestMethod]
    public void TestALatticeAveragesItselfOverThePatchItIsGiven()
    {
        // A brick pattern answers 0 for mortar and 1 for brick.  Asked about a patch big enough to
        // hold a great many of both, it must answer with the *proportion* -- somewhere between the
        // two -- because that is what the patch honestly looks like.  Answering 0 or 1 for a wall
        // too far off to show its courses is the whole cause of the banding this exists to stop.
        BrickPattern brick = new ();
        Point point = new (3.3, 2.7, 1.9);

        double sampled = brick.Evaluate(point);
        double averaged = brick.Evaluate(point, new Footprint(
            new Vector(40, 0, 0), new Vector(0, 40, 0)));

        Assert.IsTrue(sampled is 0 or 1,
            $"a point sample of a brick should be one thing or the other, and was {sampled}");
        Assert.IsTrue(averaged is > 0.05 and < 0.95,
            $"asked about a patch forty units across, the brick answered {averaged:F4} -- it is " +
            "still answering for a point, so nothing is being filtered");
    }

    /// <summary>
    /// A patch over a pattern picking among four pigments is the mix of those it covers, and of no others: half on
    /// the square that picks the first and half on the one beside it that picks the fourth is half of each, not the
    /// second and third its averaged index would be.
    /// </summary>
    [TestMethod]
    public void TestAPatchAcrossManyPigmentsMixesOnlyThoseItCovers()
    {
        PigmentSet set = new ();

        foreach (Color color in new[] { Colors.Red, Colors.Green, Colors.Blue, Colors.White })
            set.AddEntry(new SolidPigment(color));

        set.Banded = false;

        PatternPigment squares = new () { Pattern = new SquarePattern(), PigmentSet = set };
        Footprint patch = new (new Vector(0.4, 0, 0), new Vector(0, 0, 0.4));

        Assert.IsTrue(squares.GetColorFor(new Point(1, 0, 0.5), patch).Matches(new Color(1, 0.5, 0.5)),
            $"half red and half white, not {squares.GetColorFor(new Point(1, 0, 0.5), patch)}");

        // Wholly within one square, a patch is that square's pigment exactly, as a point there is.
        Assert.IsTrue(squares.GetColorFor(new Point(0.5, 0, 0.5), patch).Matches(Colors.Red));
        Assert.IsTrue(squares.GetColorFor(new Point(1.5, 0, 0.5), new Footprint(new Vector(0.2, 0, 0),
            new Vector(0, 0, 0.2))).Matches(Colors.White));
    }

    /// <summary>
    /// A patch straddling a gradient's repeat mixes the colors at the two ends of its map, rather than taking the
    /// color of the average value -- the middle of the map, a color the patch holds none of: a green seam down every
    /// repeat of a red-to-blue gradient seen at a distance.  A patch away from the repeat is as it always was.
    /// </summary>
    [TestMethod]
    public void TestAPatchAcrossAGradientsRepeatMixesItsEnds()
    {
        PigmentSet map = new ();

        map.AddEntry(new SolidPigment(Colors.Red), 0);
        map.AddEntry(new SolidPigment(Colors.Green), 0.5);
        map.AddEntry(new SolidPigment(Colors.Blue), 0.99);

        GradientPattern gradient = new () { BandType = BandType.LinearX };
        PatternPigment pigment = new () { Pattern = gradient, PigmentSet = map };
        Footprint patch = new (new Vector(0.2, 0, 0), new Vector(0, 0, 0.2));
        Color seam = pigment.GetColorFor(new Point(1, 0, 0.5), patch);

        Assert.IsTrue(seam.Green < 0.2 && seam.Red + seam.Blue > 0.6, $"across the repeat the patch came out {seam}");

        Point away = new (0.4, 0, 0.5);
        Footprint small = new (new Vector(0.05, 0, 0), new Vector(0, 0, 0.05));

        Assert.IsTrue(pigment.GetColorFor(away, small).Matches(map.GetColorFor(away, gradient.ValueFor(away, small), small)),
            "away from the repeat, the color of the average as before");
    }

    /// <summary>
    /// A ramp read through a warp that holds it flat at one end of its range shows none of the color at the other end.
    /// The patch used to be read along a straight chord from the bent middle, which ran on below nought where the warp
    /// never does, wrapped round, and laid a thin line of the far end's color all along the edge of the flat part.
    /// </summary>
    [TestMethod]
    public void TestARampHeldAtAnEndShowsNoneOfTheOther()
    {
        PigmentSet map = new ();

        map.AddEntry(new SolidPigment(Colors.Red), 0);
        map.AddEntry(new SolidPigment(Colors.Blue), 0.99);

        Footprint patch = new (new Vector(0.1, 0, 0), new Vector(0, 0, 0.1));

        // Held at nought and rising from it, and rising to just under one and held there.
        (string, FieldExpression, Func<double, double>, double)[] holds =
        [
            ("held at its start", Call("max", FieldVariable.X, new FieldConstant(0)), x => Math.Max(x, 0), 0),
            ("held at its end", Call("min", FieldVariable.X, new FieldConstant(0.985)), x => Math.Min(x, 0.985), 0.985)
        ];

        foreach ((string name, FieldExpression held, Func<double, double> value, double corner) in holds)
        {
            PatternPigment pigment = new ()
            {
                Pattern = new GradientPattern { BandType = BandType.LinearX, Warp = new Warp(held, null, null) },
                PigmentSet = map
            };

            for (int step = -20; step <= 20; step++)
            {
                double middle = corner + step * 0.005;
                double blue = 0;

                for (int sample = 0; sample < 1000; sample++)
                    blue += value(middle + ((sample + 0.5) / 1000 - 0.5) * 0.1) / 0.99 / 1000;

                Color color = pigment.GetColorFor(new Point(middle, 0, 0.5), patch);

                Assert.AreEqual(blue, color.Blue, 0.01, $"{name}, the patch at {middle:0.000} came out {color}");
                Assert.AreEqual(1 - blue, color.Red, 0.01, $"{name}, the patch at {middle:0.000} came out {color}");
            }
        }
    }

    /// <summary>
    /// The same of a pattern that picks among pigments: held at the very edge of a square, it shows that square alone
    /// and none of the one the other side, whether two pigments are mixed by the average pick or more by their shares.
    /// </summary>
    [TestMethod]
    public void TestALatticeHeldAtAnEdgeShowsNoneOfItsNeighbor()
    {
        Warp held = new (Call("max", FieldVariable.X, new FieldConstant(0)), null, null);
        Footprint patch = new (new Vector(0.1, 0, 0), new Vector(0, 0, 0.1));

        foreach (Pattern pattern in new Pattern[] { new CheckerPattern { Warp = held }, new SquarePattern { Warp = held } })
        {
            PigmentSet pigments = new ();

            pigments.AddEntry(new SolidPigment(Colors.Red));

            for (int index = 1; index < pattern.DiscretePigmentsNeeded; index++)
                pigments.AddEntry(new SolidPigment(Colors.Blue));

            PatternPigment pigment = new () { Pattern = pattern, PigmentSet = pigments };

            for (int step = -20; step <= 20; step++)
            {
                Color color = pigment.GetColorFor(new Point(step * 0.005, 0, 0.5), patch);

                Assert.IsTrue(color.Matches(Colors.Red),
                    $"{pattern.GetType().Name}: the patch at {step * 0.005:0.000} came out {color}");
            }
        }
    }

    /// <summary>
    /// A warp that jumps -- an angle at its cut -- is read either side of the jump and nowhere between, so planks laid
    /// round a pipe show no smear down the line where the angle starts again.
    /// </summary>
    [TestMethod]
    public void TestAPatchAcrossAJumpHoldsOnlyWhatLiesEitherSide()
    {
        // The angle round the Y axis, cut along -X, as twenty whole boards.
        FieldExpression around = FieldArithmetic.Of(FieldOperator.Multiply, new FieldConstant(10 / Math.PI),
            Call("atan2", FieldVariable.Z, FieldVariable.X));
        PlanksPattern planks = new ()
        {
            PlankSize = new Vector(1000, 1, 1), SeamSize = 0.02, Warp = new Warp(null, around, null)
        };
        Footprint patch = new (new Vector(0, 0, 0.02), new Vector(0, 0.02, 0));

        // The cut falls in the middle of a board: boards are centered on nought, so the tenth from it either way is one
        // half each side of the cut.  Beside it, a patch lies wholly on one half.
        double below = planks.ValueFor(new Point(-1, 0, -0.05), patch);
        double above = planks.ValueFor(new Point(-1, 0, 0.05), patch);
        double across = planks.ValueFor(new Point(-1, 0, 0), patch);

        Assert.AreEqual((below + above) / 2, across, 1e-9, $"{below} below the cut, {above} above it, {across} across it");
    }

    private static FieldExpression Call(string name, params FieldExpression[] arguments) =>
        FieldCall.Of(FunctionCatalog.Instance.ResolveForTypes(name, [.. arguments.Select(_ => typeof(double))]).Signature,
            arguments, null);

    [TestMethod]
    public void TestAPatchOfNothingLeavesAPatternExactlyAsItWas()
    {
        // The guarantee that lets all of this be added without disturbing a single existing render:
        // a ray that was never told it spreads gives a footprint of nothing, and a footprint of
        // nothing must give the very same answer the point sample always did.
        BrickPattern brick = new ();
        CheckerPattern checker = new ();

        foreach (Point point in (Point[])
                 [new (0.1, 0.2, 0.3), new (3.3, 2.7, 1.9), new (-4.5, 0.05, 12.25)])
        {
            Assert.AreEqual(brick.Evaluate(point), brick.Evaluate(point, Footprint.None), 1e-12);
            Assert.AreEqual(checker.Evaluate(point), checker.Evaluate(point, Footprint.None), 1e-12);
            Assert.AreEqual(brick.ValueFor(point), brick.ValueFor(point, Footprint.None), 1e-12);
        }
    }

    [TestMethod]
    public void TestBandLimitingKeepsTheShapeAndDropsOnlyTheGrain()
    {
        // The reason this is done by layer rather than by fading the whole pattern toward its
        // average.  A granite wall too far off to show its grain is still granite -- it keeps the
        // large mottling that is the shape of the stone.  Fading the lot would leave flat paint.
        GranitePattern granite = new () { Seed = 3 };
        Point[] points =
            [new (0.05, 0, 0), new (0.55, 0, 0), new (1.05, 0, 0), new (1.55, 0, 0)];

        // A patch wide enough to swallow the grain but not the mottling.
        Footprint patch = new (new Vector(0.02, 0, 0), new Vector(0, 0.02, 0));
        double[] filtered = points.Select(point => granite.Evaluate(point, patch)).ToArray();
        double spread = filtered.Max() - filtered.Min();

        Assert.IsTrue(spread > 0.02,
            $"across places half a unit apart the filtered granite varied by only {spread:F4}; the " +
            "coarse mottling has gone as well as the grain, which is flat paint rather than stone");
    }
}
