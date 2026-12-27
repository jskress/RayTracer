using RayTracer.Basics;
using RayTracer.Core;
using RayTracer.General;

namespace Tests;

/// <summary>
/// These tests cover the camera's lens: where across it rays are fired from, that they all still
/// aim at the same spot on the focal plane, and that a camera which asked for no blur is left on
/// the pinhole path it was always on.  What the blur looks like once rendered -- and that a scene
/// can ask for it -- is covered in <see cref="TestCameraClauses"/>.
/// </summary>
[TestClass]
public class TestFocalBlur
{
    private static RenderContext Context() => new () { Width = 201, Height = 101 };

    [TestMethod]
    public void TestAPinholeTakesOneSampleAtTheCenter()
    {
        CameraSampler pinhole = new (0, 5);

        Assert.AreEqual(1, pinhole.SampleCount, "no aperture means no lens to spread across");
        Assert.AreEqual((0.0, 0.0), pinhole.OffsetFor(0));
    }

    [TestMethod]
    public void TestAskingForBlurWithoutAnApertureChangesNothing()
    {
        // Blur samples alone do not open the lens; without a width there is nothing to gather
        // across, and the camera must stay on the single-ray path.
        CameraSampler lens = new (0, 5, 0, 64);

        Assert.AreEqual(1, lens.SampleCount);
    }

    [TestMethod]
    public void TestAWideLensTakesTheSamplesItWasAskedFor()
    {
        Assert.AreEqual(16, new CameraSampler(0.5, 5).SampleCount);
        Assert.AreEqual(32, new CameraSampler(0.5, 5, 0, 32).SampleCount);
        // Even asked for none, a ray has to come from somewhere.
        Assert.AreEqual(1, new CameraSampler(0.5, 5, 0, 0).SampleCount);
    }

    [TestMethod]
    public void TestTheSamplesStayWithinTheLens()
    {
        // The offsets are given on the unit disc and scaled by the aperture when a ray is built,
        // so every one of them must lie within a unit of the center.
        CameraSampler lens = new (0.5, 5, 0, 64);

        for (int index = 0; index < lens.SampleCount; index++)
        {
            (double x, double y) = lens.OffsetFor(index);

            Assert.IsTrue(Math.Sqrt(x * x + y * y) <= 1.0 + 1e-9,
                $"sample {index} fell outside the lens at ({x:F3}, {y:F3})");
        }
    }

    [TestMethod]
    public void TestTheSamplesSpreadAcrossTheWholeLens()
    {
        // A pattern that clumped in the middle would blur unevenly, so check the samples reach out
        // toward the rim and land on all four sides of the center.
        CameraSampler lens = new (1, 5, 0, 64);
        double furthest = 0;
        bool left = false, right = false, below = false, above = false;

        for (int index = 0; index < lens.SampleCount; index++)
        {
            (double x, double y) = lens.OffsetFor(index);

            furthest = Math.Max(furthest, Math.Sqrt(x * x + y * y));
            left |= x < -0.3;
            right |= x > 0.3;
            below |= y < -0.3;
            above |= y > 0.3;
        }

        Assert.IsTrue(furthest > 0.8, $"the samples reached only {furthest:F2} of the way out");
        Assert.IsTrue(left && right && below && above, "the samples missed a side of the lens");
    }

    [TestMethod]
    public void TestTheSameSeedGivesTheSameLens()
    {
        CameraSampler first = new (0.5, 5, 0, 32, 7);
        CameraSampler second = new (0.5, 5, 0, 32, 7);
        CameraSampler other = new (0.5, 5, 0, 32, 8);
        bool anyDiffer = false;

        for (int index = 0; index < 32; index++)
        {
            Assert.AreEqual(first.OffsetFor(index), second.OffsetFor(index),
                $"sample {index} differed between two lenses seeded alike");

            if (first.OffsetFor(index) != other.OffsetFor(index))
                anyDiffer = true;
        }

        Assert.IsTrue(anyDiffer, "a different seed should scatter the samples differently");
    }

    [TestMethod]
    public void TestEveryRayThroughTheLensCrossesTheSameFocalPoint()
    {
        // This is the whole of what focal blur rests on: the rays leave the lens from different
        // places but meet again on the focal plane, so whatever sits there is struck by all of
        // them and stays sharp.
        const double focalDistance = 4;

        PixelToRayConverter mechanics = new PerspectiveRayConverter(
            Context(), Math.PI / 2, Matrix.Identity, new CameraSampler(0.4, focalDistance, 0, 16));
        Point meeting = null;

        for (int index = 0; index < mechanics.Sampler.SampleCount; index++)
        {
            Ray ray = mechanics.GetRayForPixel(60, 30, sampleIndex: index);
            // Walk each ray out to the focal plane, which lies square across the way the camera
            // looks, and see where it lands.
            double t = focalDistance / -ray.Direction.Z;
            Point landing = ray.Origin + ray.Direction * t;

            if (meeting is null)
                meeting = landing;
            else
            {
                Assert.IsTrue(meeting.Matches(landing),
                    $"sample {index} crossed the focal plane at {landing}, not {meeting}");
            }
        }
    }

    [TestMethod]
    public void TestTheRaysLeaveFromDifferentPlacesAcrossTheLens()
    {
        PixelToRayConverter mechanics = new PerspectiveRayConverter(
            Context(), Math.PI / 2, Matrix.Identity, new CameraSampler(0.4, 4, 0, 16));
        Point first = mechanics.GetRayForPixel(60, 30, sampleIndex: 0).Origin;
        bool anyMoved = false;

        for (int index = 1; index < mechanics.Sampler.SampleCount; index++)
        {
            Point origin = mechanics.GetRayForPixel(60, 30, sampleIndex: index).Origin;

            // The lens is a disc facing the way the camera looks, so no sample may sit off it.
            Assert.AreEqual(0, origin.Z, 1e-9, "a lens sample left the plane of the lens");
            Assert.IsTrue(Math.Sqrt(origin.X * origin.X + origin.Y * origin.Y) <= 0.4 + 1e-9,
                "a lens sample fell outside the aperture");

            if (!first.Matches(origin))
                anyMoved = true;
        }

        Assert.IsTrue(anyMoved, "every ray left from the same place, so nothing would blur");
    }

    [TestMethod]
    public void TestAPinholeRayIsUnchanged()
    {
        // The pinhole path is kept apart precisely so that it stays identical, so this pins the
        // ray a camera with no aperture gives against the one it always gave.
        PixelToRayConverter mechanics = new PerspectiveRayConverter(Context(), Math.PI / 2);
        Ray ray = mechanics.GetRayForPixel(100, 50);

        Assert.IsTrue(Point.Zero.Matches(ray.Origin));
        Assert.IsTrue(new Vector(0, 0, -1).Matches(ray.Direction));
    }

    [TestMethod]
    public void TestACameraFocusesOnWhatItLooksAtByDefault()
    {
        // Said nothing else, the focus falls where the camera was aimed, which is nearly always
        // what was meant.
        Camera camera = new () { Location = new Point(0, 0, -5), LookAt = Point.Zero };

        Assert.AreEqual(5, camera.GetFocalDistance(), 1e-9);
    }

    [TestMethod]
    public void TestAFocalPointIsMeasuredAlongTheWayTheCameraLooks()
    {
        // What matters is how far ahead the point lies, not how far off it is: a point away to one
        // side is in focus along with everything else the same distance ahead of the camera.
        Camera camera = new ()
        {
            Location = new Point(0, 0, -5),
            LookAt = Point.Zero,
            FocalPoint = new Point(3, 0, -1)
        };

        Assert.AreEqual(4, camera.GetFocalDistance(), 1e-9);
    }

    [TestMethod]
    public void TestAStatedDistanceWinsOverAPoint()
    {
        Camera camera = new ()
        {
            Location = new Point(0, 0, -5),
            LookAt = Point.Zero,
            FocalPoint = new Point(0, 0, 0),
            FocalDistance = 2
        };

        Assert.AreEqual(2, camera.GetFocalDistance(), 1e-9);
    }

    /// <summary>
    /// This tests that a lens of blades keeps every sample inside its polygon -- a pentagon, turned -- and on
    /// the unit circle's side of it, which is where the vertices lie.
    /// </summary>
    [TestMethod]
    public void TestABladedLensKeepsToItsPolygon()
    {
        const int blades = 5;
        double turn = 0.3;
        CameraSampler lens = new (0.5, 5, 0, 512, null, blades, turn);
        double edge = Math.Cos(Math.PI / blades);

        for (int index = 0; index < lens.SampleCount; index++)
        {
            (double x, double y) = lens.OffsetFor(index);

            for (int blade = 0; blade < blades; blade++)
            {
                double facing = turn + (2 * blade + 1) * Math.PI / blades;

                Assert.IsLessThanOrEqualTo(edge + 1e-9, x * Math.Cos(facing) + y * Math.Sin(facing),
                    $"sample {index} at ({x:F3}, {y:F3}) is past blade {blade}");
            }
        }
    }

    /// <summary>
    /// This tests that a lens of blades fills its polygon evenly: the polygon half its size, about the same
    /// middle, holds a quarter of the samples, as it holds a quarter of the area.
    /// </summary>
    [TestMethod]
    public void TestABladedLensFillsItsPolygonEvenly()
    {
        const int blades = 6;
        CameraSampler lens = new (0.5, 5, 0, 4096, null, blades);
        double edge = Math.Cos(Math.PI / blades) / 2;
        int inside = 0;

        for (int index = 0; index < lens.SampleCount; index++)
        {
            (double x, double y) = lens.OffsetFor(index);
            bool within = true;

            for (int blade = 0; blade < blades && within; blade++)
            {
                double facing = (2 * blade + 1) * Math.PI / blades;

                within = x * Math.Cos(facing) + y * Math.Sin(facing) <= edge;
            }

            if (within)
                inside++;
        }

        Assert.AreEqual(0.25, inside / (double) lens.SampleCount, 0.02);
    }

    /// <summary>
    /// Told to vary, a lens is looked through at other places from one place in the picture to the next -- the same
    /// ones every time, still on the lens, still evenly spread over it for each place, and said to be drawn by chance.
    /// Not told, it is looked through at the same ones everywhere.
    /// </summary>
    [TestMethod]
    public void TestALensVariesFromPlaceToPlaceOnlyWhenTold()
    {
        CameraSampler steady = new (0.5, 5, 0, 16);
        CameraSampler varied = new (0.5, 5, 0, 16, varies: true);
        double worst = 0, square = 0;
        const int places = 500;

        Scene.DrewByChance = false;

        for (int index = 0; index < 16; index++)
            Assert.AreEqual(steady.OffsetFor(index), steady.OffsetFor(index, 3.5, 7.5));

        Assert.IsFalse(Scene.DrewByChance, "nothing should be taken by chance");

        for (int place = 0; place < places; place++)
        {
            double sumX = 0, sumY = 0;

            for (int index = 0; index < 16; index++)
            {
                (double x, double y) = varied.OffsetFor(index, place + 0.5, 7.5);

                Assert.IsLessThanOrEqualTo(1 + 1e-9, x * x + y * y, "off the lens");
                Assert.AreEqual((x, y), varied.OffsetFor(index, place + 0.5, 7.5), "one place should see the same");
                Assert.AreNotEqual((x, y), varied.OffsetFor(index, place + 0.75, 7.5), "a step across");
                Assert.AreNotEqual((x, y), varied.OffsetFor(index, place + 0.5, 7.75), "a step down");

                sumX += x;
                sumY += y;
                square += x * x + y * y;
            }

            worst = Math.Max(worst, Math.Max(Math.Abs(sumX), Math.Abs(sumY)) / 16);
        }

        Assert.IsTrue(Scene.DrewByChance, "the places should be said to be drawn by chance");
        // Sixteen dropped at random would stray by 0.125 as a rule, and by three times that at the worst.
        Assert.IsLessThan(0.13, worst, $"one place's samples stray by {worst:0.000} from the middle of the lens");
        Assert.AreEqual(0.5, square / (16 * places), 0.005, "the lens should be covered evenly out to its rim");
    }

    /// <summary>
    /// A varying lens of blades keeps to its polygon.
    /// </summary>
    [TestMethod]
    public void TestAVaryingBladedLensKeepsToItsPolygon()
    {
        CameraSampler lens = new (0.5, 5, 0, 16, null, 6, varies: true);
        double furthest = 0;

        for (int place = 0; place < 200; place++)
        {
            for (int index = 0; index < 16; index++)
            {
                (double x, double y) = lens.OffsetFor(index, place, 0);

                for (int blade = 0; blade < 6; blade++)
                {
                    double facing = (2 * blade + 1) * Math.PI / 6;

                    furthest = Math.Max(furthest, x * Math.Cos(facing) + y * Math.Sin(facing));
                }
            }
        }

        // Its flats lie a cosine of thirty degrees out.
        Assert.IsLessThanOrEqualTo(Math.Cos(Math.PI / 6) + 1e-9, furthest);
        Assert.IsGreaterThan(0.8, furthest, "the opening should be used out to its blades");
    }

    /// <summary>
    /// A denoiser's guides look through a camera that varies at sixty-four places at the least, the same for the whole
    /// of a pixel, however few the picture's samples; and through one that does not, just as the picture does.
    /// </summary>
    [TestMethod]
    public void TestTheGuidesLookThroughTheLensMoreEvenlyThanThePictureDoes()
    {
        CameraSampler steady = new (0.5, 5, 1, 8);
        CameraSampler varied = new (0.5, 5, 1, 8, varies: true);
        CameraSampler guides = varied.ForGuides();

        Assert.AreSame(steady, steady.ForGuides());
        Assert.AreEqual(64, guides.SampleCount);
        Assert.AreEqual(100, new CameraSampler(0.5, 5, 0, 100, varies: true).ForGuides().SampleCount);
        Assert.AreSame(varied.Instants, guides.Instants, "there are no other instants to see");

        for (int index = 0; index < guides.SampleCount; index++)
        {
            Assert.AreEqual(guides.OffsetFor(index, 3.125, 7.375), guides.OffsetFor(index, 3.875, 7.625));
            Assert.AreEqual(guides.InstantFor(index, 3.125, 7.375), guides.InstantFor(index, 3.875, 7.625));
            Assert.AreNotEqual(guides.OffsetFor(index, 3.5, 7.5), guides.OffsetFor(index, 4.5, 7.5));
        }

        CollectionAssert.AreEquivalent(
            Enumerable.Range(0, 64).Select(look => look / 2).ToArray(),
            Enumerable.Range(0, 64).Select(index => guides.InstantFor(index, 3.5, 7.5)).ToArray(),
            "each instant should be looked at as often as the next");
    }
}
