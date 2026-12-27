using RayTracer.Basics;
using RayTracer.Core;
using RayTracer.Graphics;

namespace Tests;

/// <summary>
/// These tests cover the color the air actually comes out, which is where the model stops being
/// arithmetic and starts being a sky.
/// </summary>
[TestClass]
public class TestSkyRadiance
{
    private static Color LookingAt(Vector view, Vector sun, double turbidity = 2.5)
    {
        Atmosphere air = new () { Turbidity = turbidity };

        return SpectralColor.ToColor(air.RadianceToward(view.Unit, sun.Unit, 0));
    }

    [TestMethod]
    public void TestTheSkyOverheadIsBlue()
    {
        Color zenith = LookingAt(new Vector(0, 1, 0), new Vector(0.3, 0.8, 0));

        Assert.IsTrue(zenith.Blue > zenith.Green && zenith.Green > zenith.Red,
            $"the zenith came out {zenith}");
        Assert.IsTrue(zenith.Blue > 0, $"the zenith came out {zenith}");
    }

    [TestMethod]
    public void TestTheHorizonIsPalerThanTheZenith()
    {
        Vector sun = new (0.3, 0.8, 0);
        Color zenith = LookingAt(new Vector(0, 1, 0), sun);
        Color horizon = LookingAt(new Vector(0, 0.02, 1), sun);
        double zenithSpread = zenith.Blue / zenith.Red;
        double horizonSpread = horizon.Blue / horizon.Red;

        Assert.IsTrue(horizonSpread < zenithSpread,
            $"the horizon should be the paler: {horizonSpread} against {zenithSpread}");
    }

    [TestMethod]
    public void TestALowSunGoesRed()
    {
        Atmosphere air = new ();
        Color high = SpectralColor.ToColor(air.SunlightAfterAir(new Vector(0, 1, 0).Unit, 0));
        Color low = SpectralColor.ToColor(air.SunlightAfterAir(new Vector(0, 0.03, 1).Unit, 0));

        // Stated as an ordering rather than as a ratio, because a sunset this deep is a color a
        // screen cannot actually make: converted honestly it wants a negative amount of blue, and a
        // ratio against that would say nothing.  What can be said is that the light is overwhelmingly
        // red, that almost no blue is left, and that it has dimmed hard on the way in.
        Assert.IsTrue(low.Red > low.Green && low.Green > low.Blue,
            $"a low sun should be strongly red: {low}");
        Assert.IsTrue(low.Blue / low.Red < 0.2 && high.Blue / high.Red > 0.7,
            $"the blue should be nearly gone: {low} against {high}");
        Assert.IsTrue(low.Red < high.Red * 0.5, $"and dim as well: {low} against {high}");
    }

    [TestMethod]
    public void TestTheSunDimsByWhatTheAirTakes()
    {
        // Straight overhead, sunlight should lose about what a vertical column takes out -- which is
        // the measured number the coefficients were checked against, now arriving through the march.
        Atmosphere air = new () { Turbidity = 1 };
        double[] above = Atmosphere.SunlightPerBand();
        double[] below = air.SunlightAfterAir(new Vector(0, 1, 0), 0);
        int green = 0;

        for (int band = 1; band < SpectralColor.Bands; band++)
        {
            if (Math.Abs(SpectralColor.WavelengthOf(band) - 550) <
                Math.Abs(SpectralColor.WavelengthOf(green) - 550))
                green = band;
        }

        double survived = below[green] / above[green];
        double expected = Math.Exp(-Atmosphere.VerticalAirDepthAt(SpectralColor.WavelengthOf(green)));

        Assert.AreEqual(expected, survived, 0.005,
            $"the march lost {1 - survived} where the column says {1 - expected}");
    }

    [TestMethod]
    public void TestHazeWashesTheColorOut()
    {
        Vector view = new (0, 0.15, 1);
        Vector sun = new (0.3, 0.8, 0);
        Color clear = LookingAt(view, sun, 2);
        Color murky = LookingAt(view, sun, 8);

        Assert.IsTrue(murky.Blue / murky.Red < clear.Blue / clear.Red,
            $"haze should wash out the blue: {murky} against {clear}");
    }

    [TestMethod]
    public void TestTheGroundIsInTheWayLookingDown()
    {
        // From sea level, every downward look meets the ground at once, so there is no air in front
        // of it at all and the answer is exactly nothing rather than merely a little.
        //
        // This test used to allow "a little", and that let a real fault through: a ray starting exactly
        // on the ground and pointing down was reckoned to miss the planet, and marched twelve thousand
        // kilometers through it.  What made the answer look reasonable anyway was that the rock counted
        // as sea level air, which swallowed the light almost at once.  A test that asks for the right
        // answer rather than a plausible one would have caught it on the first run.
        Vector sun = new (0.3, 0.8, 0);

        foreach (double down in new[] { -90.0, -45, -10, -1 })
        {
            double angle = down * Math.PI / 180;
            Vector view = new (Math.Cos(angle), Math.Sin(angle), 0);
            Color seen = LookingAt(view, sun);

            Assert.AreEqual(0, seen.Red, 1e-9, $"looking {down} degrees down gave {seen}");
            Assert.AreEqual(0, seen.Green, 1e-9, $"looking {down} degrees down gave {seen}");
            Assert.AreEqual(0, seen.Blue, 1e-9, $"looking {down} degrees down gave {seen}");
        }

        // And looking level or up, there is air ahead and the sky is not nothing.
        Assert.IsTrue(LookingAt(new Vector(1, 0.001, 0), sun).Blue > 0,
            "a level look should still find air ahead of it");
    }

    /// <summary>
    /// This method works out what some bands of the once-turned light come to the plain way, for the walk to be
    /// held to: even steps, so many that how they are spread no longer matters.
    /// </summary>
    private static double[] WrittenOutPlainly(
        Atmosphere air, int[] bands, double height, double lookingUp, double sunUp, double around)
    {
        const int steps = 3000, towardSun = 800;
        double[] airTurned = bands
            .Select(band => Atmosphere.AirScatteringAt(SpectralColor.WavelengthOf(band))).ToArray();
        double hazeTurned = air.HazeScattering(), hazeStopped = air.HazeExtinction();
        double start = Atmosphere.GroundRadius + height;
        double up = Math.Sin(lookingUp), sun = Math.Sin(sunUp);
        double cosine = Math.Cos(lookingUp) * Math.Cos(sunUp) * Math.Cos(around) + up * sun;
        double g = air.HazeForwardness;
        double airWay = 3 * (1 + cosine * cosine) / (16 * Math.PI);
        double hazeWay = (1 - g * g) / (4 * Math.PI * Math.Pow(1 + g * g - 2 * g * cosine, 1.5));
        double step = LengthOf(start, up) / steps;
        double airBefore = 0, hazeBefore = 0;
        double[] light = new double[bands.Length];

        for (int index = 0; index < steps; index++)
        {
            double along = (index + 0.5) * step;
            double radius = RadiusAt(start, up, along);
            double airHere = Atmosphere.AirDensityAt(radius - Atmosphere.GroundRadius) * step;
            double hazeHere = Atmosphere.HazeDensityAt(radius - Atmosphere.GroundRadius) * step;

            // How high the sun stands there: the place is so far along the view from the start, and the view so
            // far round toward the sun.
            (double airToSun, double hazeToSun) = AmountsAlong(
                radius, (start * sun + along * cosine) / radius, towardSun);

            for (int band = 0; band < bands.Length; band++)
            {
                double depth = airTurned[band] * (airBefore + airHere / 2 + airToSun) +
                               hazeStopped * (hazeBefore + hazeHere / 2 + hazeToSun);

                light[band] += Atmosphere.SunlightPerBand()[bands[band]] * Math.Exp(-depth) *
                               (airTurned[band] * airHere * airWay + hazeTurned * hazeHere * hazeWay);
            }

            airBefore += airHere;
            hazeBefore += hazeHere;
        }

        return light;
    }

    /// <summary>
    /// This method adds up the air and haze along a straight way in many even steps, or says there is no end of
    /// them where the planet stands in the way.
    /// </summary>
    private static (double Air, double Haze) AmountsAlong(double from, double heading, int steps)
    {
        if (heading < 0 && from * Math.Sqrt(1 - heading * heading) < Atmosphere.GroundRadius)
            return (double.PositiveInfinity, double.PositiveInfinity);

        double step = LengthOf(from, heading) / steps;
        double air = 0, haze = 0;

        for (int index = 0; index < steps; index++)
        {
            double above = RadiusAt(from, heading, (index + 0.5) * step) - Atmosphere.GroundRadius;

            air += Atmosphere.AirDensityAt(above) * step;
            haze += Atmosphere.HazeDensityAt(above) * step;
        }

        return (air, haze);
    }

    /// <summary>
    /// This method returns how far from the planet's middle a place along a straight way is.
    /// </summary>
    private static double RadiusAt(double from, double heading, double along) =>
        Math.Sqrt(from * from + 2 * from * heading * along + along * along);

    /// <summary>
    /// This method returns how far a straight way runs before it is out of the air or into the ground.
    /// </summary>
    private static double LengthOf(double from, double heading)
    {
        double toLowest = -from * heading;
        double squared = toLowest * toLowest - from * from;
        double ground = squared + Atmosphere.GroundRadius * Atmosphere.GroundRadius;

        return toLowest > 0 && ground > 0
            ? toLowest - Math.Sqrt(ground)
            : toLowest + Math.Sqrt(squared + Atmosphere.TopRadius * Atmosphere.TopRadius);
    }

    [TestMethod]
    public void TestTheSkyIsAsBrightAsTheIntegralSaysAllTheWayDown()
    {
        // The horizon is where this went wrong.  A level look crosses so much air that every step of the walk
        // is thick, and all of a step's light used to be charged the whole of the step: a fifth too dark on a
        // clear day, and more than half too dark in thick haze.  Views from a height are
        // held to it too, since one that passes over the ground has its thickest air part way along.
        (double Turbidity, double Height, double Up, double Sun)[] looks =
        [
            (2.5, 0, 90, 45), (2.5, 0, 10, 45), (2.5, 0, 0.5, 45), (2.5, 0, 0, 5),
            (8, 0, 3, 45), (8, 0, 0, 45), (8, 0, 0.5, 5),
            (2.5, 3000, -1.5, 45), (2.5, 3000, -30, 5), (2.5, 0, 0, -2)
        ];

        foreach ((double turbidity, double height, double lookingUp, double sunUp) in looks)
        {
            double up = lookingUp * Math.PI / 180, sun = sunUp * Math.PI / 180, around = 0.9;
            Atmosphere air = new () { Turbidity = turbidity };
            double[] walked = air.RadianceToward(
                new Vector(Math.Cos(up) * Math.Cos(around), Math.Sin(up), Math.Cos(up) * Math.Sin(around)).Unit,
                new Vector(Math.Cos(sun), Math.Sin(sun), 0).Unit, height);

            int[] bands = [4, 16, 27];
            double[] expected = WrittenOutPlainly(air, bands, height, up, sun, around);

            for (int index = 0; index < bands.Length; index++)
            {
                double share = walked[bands[index]] / expected[index];

                Assert.AreEqual(1, share, 0.01,
                    $"looking {lookingUp} degrees up from {height} m, the sun at {sunUp} and the turbidity " +
                    $"{turbidity}, band {bands[index]} came to {share} of what it should");
            }
        }
    }

    [TestMethod]
    public void TestTheSunLosesAllThatTheHazeTakes()
    {
        // Straight up, how much stands in the way can be written down: a column of something thinning
        // exponentially holds one scale height's worth, less what lies over the top of the air.  Sixteen even
        // steps to the top of the air were each nearly four kilometers long, and found nearly a third less haze
        // than there is, most of it lying in the lowest two.
        const double top = Atmosphere.TopRadius - Atmosphere.GroundRadius;
        Atmosphere air = new () { Turbidity = 8 };
        double[] left = air.SunlightAfterAir(new Vector(0, 1, 0), 0);

        for (int band = 0; band < SpectralColor.Bands; band++)
        {
            double depth =
                Atmosphere.AirScatteringAt(SpectralColor.WavelengthOf(band)) * Atmosphere.AirScaleHeight *
                (1 - Atmosphere.AirDensityAt(top)) +
                air.HazeExtinction() * Atmosphere.HazeScaleHeight * (1 - Atmosphere.HazeDensityAt(top));

            Assert.AreEqual(1, left[band] / (Atmosphere.SunlightPerBand()[band] * Math.Exp(-depth)), 0.002,
                $"band {band} of the sun overhead");
        }

        // And low down, where the way through the haze is long and a sun taken for brighter than it is tells
        // most: it was nearly a third too bright here.
        double up = Math.Sin(5 * Math.PI / 180);
        double[] low = air.SunlightAfterAir(new Vector(Math.Cos(5 * Math.PI / 180), up, 0).Unit, 0);
        (double airPassed, double hazePassed) = AmountsAlong(Atmosphere.GroundRadius, up, 20000);
        double passed = Atmosphere.AirScatteringAt(SpectralColor.WavelengthOf(16)) * airPassed +
                        air.HazeExtinction() * hazePassed;

        Assert.AreEqual(1, low[16] / (Atmosphere.SunlightPerBand()[16] * Math.Exp(-passed)), 0.01,
            "the sun five degrees up");
    }

    [TestMethod]
    public void TestAirThatOnlyTurnsLightLosesNoneOfIt()
    {
        // Clean air swallows nothing, so whatever does not get through it was turned aside: the share sent back
        // and the share that survives come to one, by whatever way they are looked for.  They fell short of
        // it while all the light turned along a step was charged for crossing the whole of the step.
        Atmosphere air = new () { Turbidity = 1 };

        foreach (double lookingUp in new[] { 90.0, 10, 0 })
        {
            double up = lookingUp * Math.PI / 180;
            Vector view = new Vector(Math.Cos(up), Math.Sin(up), 0).Unit;
            double[] back = air.TurnedBackAlong(view, 0);
            double[] through = air.SunlightAfterAir(view, 0);

            for (int band = 0; band < SpectralColor.Bands; band++)
            {
                double lost = 1 - through[band] / Atmosphere.SunlightPerBand()[band];

                Assert.AreEqual(1, back[band] / lost, 0.005, $"band {band}, {lookingUp} degrees up");
            }
        }
    }
}
