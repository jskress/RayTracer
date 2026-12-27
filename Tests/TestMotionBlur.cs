using RayTracer.Basics;
using RayTracer.Core;
using RayTracer.General;
using RayTracer.Geometry;
using RayTracer.Graphics;
using RayTracer.Patterns;
using RayTracer.Pigments;

namespace Tests;

/// <summary>
/// These tests cover the machinery motion blur rests on: the instants the camera looks at, and a
/// moving surface being found where it stands at each of them -- including from inside a group,
/// whose bounding box has to cover everywhere its children go.  What a scene writes to ask for it,
/// and that a transform given part way goes part of the way, are covered by rendering in
/// <see cref="TestCameraClauses"/>.
/// </summary>
[TestClass]
public class TestMotionBlur
{
    /// <summary>
    /// A motion that slides a surface the given distance along X over the shutter's opening.
    /// </summary>
    private static Func<double, Matrix> SlideAlongX(double distance) =>
        fraction => Transforms.Translate(distance * fraction, 0, 0);

    [TestMethod]
    public void TestAShutterThatDoesNotLingerTakesOneSample()
    {
        CameraSampler still = new (0, 5);

        Assert.AreEqual(1, still.SampleCount, "nothing moves, so there is one instant to see");
        Assert.AreEqual(0, still.TimeFractionFor(0));
    }

    [TestMethod]
    public void TestAnOpenShutterTakesTheSamplesItWasAskedFor()
    {
        Assert.AreEqual(16, new CameraSampler(0, 5, 1).SampleCount);
        Assert.AreEqual(32, new CameraSampler(0, 5, 1, 32).SampleCount);
    }

    [TestMethod]
    public void TestTheLensAndTheShutterShareOneSetOfSamples()
    {
        // The whole point of gathering both from one set: asking for both costs no more rays than
        // asking for either, rather than one ray for every pairing of the two.
        Assert.AreEqual(24, new CameraSampler(0.5, 5, 1, 24).SampleCount);
    }

    [TestMethod]
    public void TestTheInstantsSpanTheOpening()
    {
        // One instant to each equal slice of the opening, so no stretch of it is looked at twice
        // while another is missed entirely.
        CameraSampler sampler = new (0, 5, 1, 20);
        List<double> times = Enumerable.Range(0, 20)
            .Select(sampler.TimeFractionFor)
            .ToList();

        Assert.IsTrue(times.All(time => time is >= 0 and < 1), "an instant fell outside the opening");

        List<int> slices = times.Select(time => (int) (time * 20)).OrderBy(slice => slice).ToList();

        CollectionAssert.AreEqual(Enumerable.Range(0, 20).ToList(), slices,
            "the instants did not fall one to a slice of the opening");
    }

    [TestMethod]
    public void TestHowLongTheShutterStaysOpenSaysHowFarAMotionGets()
    {
        // The shutter is not merely a switch: its value is how much of a surface's motion is caught
        // while it is open.  Held open half as long, everything gets half as far, so the instants
        // must span half the range -- which is exactly what a first cut at this got wrong, since
        // the value was only ever tested against zero and every setting blurred alike.
        CameraSampler whole = new (0, 5, 1, 16, 3);
        CameraSampler half = new (0, 5, 0.5, 16, 3);

        for (int index = 0; index < 16; index++)
        {
            Assert.AreEqual(whole.TimeFractionFor(index) / 2, half.TimeFractionFor(index), 1e-12,
                $"sample {index} did not halve when the shutter was open half as long");
        }

        Assert.IsTrue(Enumerable.Range(0, 16).All(index => half.TimeFractionFor(index) < 0.5),
            "a shutter open half as long should never catch a motion past its half way point");
    }

    [TestMethod]
    public void TestTheInstantsAreTheSameEveryTime()
    {
        CameraSampler first = new (0, 5, 1, 16, 4);
        CameraSampler second = new (0, 5, 1, 16, 4);

        for (int index = 0; index < 16; index++)
            Assert.AreEqual(first.TimeFractionFor(index), second.TimeFractionFor(index));
    }

    [TestMethod]
    public void TestWhenASampleLooksIsNotTiedToWhereItLooksFrom()
    {
        // The places across the lens are laid out in index order, so were the instants too, every
        // sample early in the opening would sit on one side of the lens and every late one on the
        // other -- and a moving thing would smear crookedly rather than along its path.  The
        // instants are shuffled to break that tie.
        CameraSampler sampler = new (1, 5, 1, 32);
        int early = 0;
        int earlyAndLeft = 0;

        for (int index = 0; index < 32; index++)
        {
            if (sampler.TimeFractionFor(index) >= 0.5)
                continue;

            early++;

            if (sampler.OffsetFor(index).X < 0)
                earlyAndLeft++;
        }

        Assert.IsTrue(earlyAndLeft > 0 && earlyAndLeft < early,
            $"the early instants all fell on one side of the lens ({earlyAndLeft} of {early})");
    }

    [TestMethod]
    public void TestASurfaceThatHoldsStillKeepsTheOnePlace()
    {
        Sphere still = new ();

        still.PrepareForRendering([0, 0.5, 1]);

        Assert.IsFalse(still.Moves);
        Assert.AreEqual(1, still.TransformsThroughShutter.Count(),
            "a surface that does not move stands in exactly one place");
    }

    [TestMethod]
    public void TestAMovingSurfaceStandsInAPlaceForEachInstant()
    {
        Sphere ball = new () { MotionAt = SlideAlongX(4) };

        ball.PrepareForRendering([0, 0.5, 1]);

        Assert.IsTrue(ball.Moves);
        Assert.AreEqual(3, ball.TransformsThroughShutter.Count());
    }

    /// <summary>
    /// A surface its motion has squashed flat by some instant of the shutter still has a place to stand then that
    /// rays can be carried back from, all but flat, and stands exactly where it did at every other instant -- with
    /// the scale of nought plain, or between two turns, where rounding leaves the whole not quite flat.
    /// </summary>
    [TestMethod]
    public void TestASurfaceSquashedFlatByItsMotionCanStillBeAsked()
    {
        Matrix before = Transforms.RotateAroundZ(33) * Transforms.RotateAroundX(10);
        Matrix after = Transforms.RotateAroundY(20) * Transforms.RotateAroundX(50);
        Func<double, Matrix>[] motions =
        [
            fraction => Transforms.Scale(1 - fraction),
            fraction => Transforms.Scale(1, 1, 1 - fraction),
            fraction => after * Transforms.Scale(1 - fraction, 1, 1) * before
        ];

        Assert.IsTrue(motions[2](1).CanInvert, "the turned one is only flat but for rounding, or it tests nothing more");

        foreach (Func<double, Matrix> motion in motions)
        {
            Sphere ball = new () { Transform = Transforms.Translate(0.1, 0.2, 0.3), MotionAt = motion };

            ball.PrepareForRendering([0, 0.5, 1]);

            Matrix[] places = ball.TransformsThroughShutter.ToArray();

            for (int index = 0; index < places.Length; index++)
            {
                Matrix exact = motion(index / 2.0) * ball.Transform;

                for (int entry = 0; entry < 16; entry++)
                {
                    Assert.AreEqual(exact.Entry(entry / 4, entry % 4), places[index].Entry(entry / 4, entry % 4), 2e-6,
                        $"where it stands at instant {index}");
                }

                if (index < 2)
                    Assert.AreEqual(exact.ToString(), places[index].ToString(), "left just as it was when not flat");

                // Back again, a point comes out where it went in, which it does not from flat.
                Point point = new (0.3, -0.4, 0.5);
                Point back = ball.InverseTransformAt(index) * (places[index] * point);

                Assert.AreEqual(0, (back - point).Magnitude, 1e-6, $"there and back at instant {index}");
            }
        }
    }

    /// <summary>
    /// A moving thing's pattern moves with it: shaded at an instant, a point is read where the thing stands then, so
    /// the pattern blurs as its outline does.  (Read where it stood as the shutter opened, the pattern held still in
    /// the world and stayed sharp on a blurred ball.)
    /// </summary>
    [TestMethod]
    public void TestAMovingSurfacesPatternMovesWithIt()
    {
        PigmentSet squares = new ();

        squares.AddEntry(new SolidPigment(Colors.Black));
        squares.AddEntry(new SolidPigment(Colors.White), 1);

        Sphere ball = new ()
        {
            MotionAt = SlideAlongX(1),
            Material = new Material { Pigment = new PatternPigment { Pattern = new CheckerPattern(), PigmentSet = squares } }
        };
        Scene scene = new ();
        Point world = new (1.5, 0.5, 0.5);

        ball.PrepareForRendering([0, 1]);

        (Scene, int) was = scene.ShadeHere(0);
        Color whenOpened = ball.Material.GetColorFor(ball, world);

        scene.ShadeHere(1);

        Color whenClosed = ball.Material.GetColorFor(ball, world);

        Scene.ShadeAgain(was);

        Assert.IsTrue(whenOpened.Matches(Colors.White), "1.5 along the ball as the shutter opens");
        Assert.IsTrue(whenClosed.Matches(Colors.Black), "and 0.5 along it once it has moved one");
    }

    [TestMethod]
    public void TestAMovingSurfaceIsFoundWhereItStandsAtEachInstant()
    {
        // The ball starts at the origin and slides four to the right.  Looked for at the instant
        // the shutter opens it is at the start, and at the instant it closes it is at the end --
        // and, just as tellingly, it is not at the other place at either.
        Sphere ball = new () { MotionAt = SlideAlongX(4) };

        ball.PrepareForRendering([0, 1]);

        Assert.IsTrue(IsHitAt(ball, 0, 0), "at the first instant it should be where it started");
        Assert.IsFalse(IsHitAt(ball, 4, 0), "it should not yet have reached the end");
        Assert.IsTrue(IsHitAt(ball, 4, 1), "at the last instant it should have gone the whole way");
        Assert.IsFalse(IsHitAt(ball, 0, 1), "it should no longer be where it started");
    }

    [TestMethod]
    public void TestAGroupStillFindsAMovingChildAtTheEndOfItsTravels()
    {
        // This is the trap motion sets for a group.  The group tests its own bounding box before
        // troubling its children, so a box drawn around where a moving child starts would turn away
        // the very rays that should have found it further along, and the thing would be sliced off
        // part way through its own blur.  The box has to cover everywhere it goes.
        Sphere mover = new () { MotionAt = SlideAlongX(6) };
        Group group = new ();

        group.Add(mover);
        group.PrepareForRendering([0, 0.5, 1]);

        Assert.IsTrue(IsHitAt(group, 0, 0), "the group lost its child at the start of its travels");
        Assert.IsTrue(IsHitAt(group, 3, 1), "the group lost its child mid-way");
        Assert.IsTrue(IsHitAt(group, 6, 2), "the group lost its child at the end of its travels");
    }

    [TestMethod]
    public void TestAGroupWithNothingMovingIsBoundedAsItAlwaysWas()
    {
        // The swept box must not quietly widen a group whose children all hold still.
        Sphere still = new () { Transform = Transforms.Translate(3, 0, 0) };
        Group group = new ();

        group.Add(still);
        group.PrepareForRendering([0, 0.5, 1]);

        Assert.IsTrue(IsHitAt(group, 3, 0));
        Assert.IsFalse(IsHitAt(group, 6, 0), "the group's box reached past where its child stands");
    }

    /// <summary>
    /// Fires a ray straight down through the given X at the given instant, and reports whether it
    /// struck anything.
    /// </summary>
    private static bool IsHitAt(Surface surface, double x, int timeIndex)
    {
        List<Intersection> intersections = [];

        surface.Intersect(
            new Ray(new Point(x, 10, 0), new Vector(0, -1, 0), timeIndex), intersections);

        return intersections.Count > 0;
    }

    /// <summary>
    /// Told to vary, a camera cuts its shutter's opening into more instants than it has samples, evenly, and each
    /// sample looks at one of those in its own share of the opening: another from one place in the picture to the
    /// next, and each as often as the others.
    /// </summary>
    [TestMethod]
    public void TestTheInstantsVaryFromPlaceToPlaceOnlyWhenTold()
    {
        CameraSampler steady = new (0, 5, 0.5, 8);
        CameraSampler varied = new (0, 5, 0.5, 8, varies: true);
        int[] seen = new int[32];
        const int places = 2000;

        CollectionAssert.AreEqual(
            Enumerable.Range(0, 8).Select(steady.TimeFractionFor).ToArray(), steady.Instants, "one for each sample");
        Assert.HasCount(32, varied.Instants);

        for (int instant = 0; instant < 32; instant++)
            Assert.AreEqual((instant + 0.5) / 32 * 0.5, varied.Instants[instant], 1e-12, "even over the opening");

        for (int index = 0; index < 8; index++)
            Assert.AreEqual(index, steady.InstantFor(index, 3.5, 7.5));

        for (int place = 0; place < places; place++)
        {
            int[] instants = Enumerable.Range(0, 8).Select(index => varied.InstantFor(index, place, 7.5)).ToArray();

            CollectionAssert.AreEquivalent(
                Enumerable.Range(0, 8).ToArray(), instants.Select(instant => instant / 4).ToArray(),
                "one to each share of the opening");

            foreach (int instant in instants)
                seen[instant]++;
        }

        foreach (int count in seen)
            Assert.AreEqual(places / 4, count, places / 20, "each should be looked at as often as the next");
    }

    /// <summary>
    /// There are never fewer instants than samples, nor fewer than thirty-two for a shutter that lingers; and none are
    /// added for one that does not, however much its lens varies.
    /// </summary>
    [TestMethod]
    public void TestThereAreOnlyAsManyInstantsAsAreOfUse()
    {
        static int Count(double aperture, double shutter, int samples) =>
            new CameraSampler(aperture, 5, shutter, samples, varies: true).Instants.Length;

        Assert.AreEqual(1, Count(0, 0, 16));
        Assert.AreEqual(16, Count(0.5, 0, 16));
        Assert.AreEqual(32, Count(0, 1, 16));
        Assert.AreEqual(36, Count(0, 1, 12));
        Assert.AreEqual(100, Count(0, 1, 100));
    }

    /// <summary>
    /// Every projection hands its rays the instant its sampler gives them for the place in the picture they are for,
    /// from first to last.
    /// </summary>
    [TestMethod]
    public void TestEveryProjectionLooksAtTheInstantsItsSamplerGives()
    {
        RenderContext context = new () { Width = 200, Height = 100 };
        CameraSampler sampler = new (0, 5, 1, 4, varies: true);
        CameraSampler lens = new (0.2, 5, 1, 4, varies: true);
        PixelToRayConverter[] projections =
        [
            new PerspectiveRayConverter(context, 1, Matrix.Identity, sampler),
            new PerspectiveRayConverter(context, 1, Matrix.Identity, lens),
            new OrthographicRayConverter(context, 1, Matrix.Identity, sampler),
            new OrthographicRayConverter(context, 1, Matrix.Identity, lens),
            new FisheyeRayConverter(context, 1, Matrix.Identity, sampler),
            new UltraWideRayConverter(context, 1, Matrix.Identity, sampler),
            new PanoramicRayConverter(context, 1, Matrix.Identity, sampler),
            new SphericalRayConverter(context, Matrix.Identity, sampler)
        ];

        foreach (PixelToRayConverter projection in projections)
        {
            HashSet<int> seen = [];

            // Along the picture's middle, and from its very corner, which a fisheye does not reach.
            foreach ((int x, int y) in Enumerable.Range(0, 200).Select(x => (x, 50)).Append((0, 0)))
            {
                for (int index = 0; index < 4; index++)
                {
                    int instant = projection.GetRayForPixel(x, y, 0.25, 0.75, 0.125, -0.25, index).TimeIndex;

                    Assert.AreEqual(
                        projection.Sampler.InstantFor(index, x + 0.375, y + 0.5), instant,
                        $"{projection.GetType().Name} at {x}, {y}");
                    seen.Add(instant);
                }
            }

            Assert.HasCount(32, seen, $"{projection.GetType().Name} should look at every instant somewhere");
        }
    }
}
