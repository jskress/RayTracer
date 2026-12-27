using RayTracer.Basics;
using RayTracer.Core;
using RayTracer.Geometry;
using RayTracer.Graphics;
using RayTracer.Options;
using RayTracer.Parser;
using RayTracer.Pigments;

namespace Tests;

/// <summary>
/// These tests cover the light a volume of glowing stuff casts on what is around it.
/// <para>
/// The energy here was derived rather than tuned, so what these check is the derivation.  The one that
/// matters is the first: a small glowing ball and a lamp carrying the same power must light a distant
/// surface to the same brightness.  Get the π wrong, or the density integral, and that comparison is
/// off by a clean factor -- which is exactly how a missing π was caught once before in the sky work.
/// </para>
/// </summary>
[TestClass]
public class TestVolumeLight
{
    // Stuff as thick as it is said to be.
    private sealed class Thick(Func<Point, double> thickness) : DensityShape
    {
        public override double ValueAt(Point point) => thickness(point);
    }

    /// <summary>
    /// Builds a small sphere filled with glowing stuff of the given emission, and the volume light
    /// that goes with it.
    /// </summary>
    private static (VolumeLight Light, double Stuff) GlowingBall(double radius, Color emission)
    {
        Medium medium = new () { Emission = emission };
        Sphere ball = new () { Transform = Transforms.Scale(radius) };

        ball.PrepareForRendering();

        VolumeLight light = new (ball, medium) { Samples = 400 };

        // What the derivation calls "the stuff": the density integral in world units.  For a uniform
        // density of one it is the volume of the ball -- not of the cube round it, which it once was, the
        // corners of the box being counted along with the ball.
        return (light, 4 * Math.PI / 3 * radius * radius * radius);
    }

    [TestMethod]
    public void TestAGlowingVolumeCarriesTheEnergyTheMathsSays()
    {
        // A volume of emission j and size V, seen from far enough away that it is effectively a point,
        // delivers an irradiance of j·V/r².  This renderer's shading is pigment × color × cosine, and a
        // Lambertian surface under irradiance E gives back E/π -- so the color a sample carries must be
        // j·V/(π r²).  That is what is checked, against the arithmetic written out here rather than
        // against the code's own formula.
        const double Radius = 0.1;
        const double Distance = 20;

        (VolumeLight light, double stuff) = GlowingBall(Radius, new Color(2, 2, 2));
        Point far = new (0, 0, -Distance);
        Color total = Colors.Black;

        for (int index = 0; index < light.SampleCount; index++)
            total += light.ColorFor(light.SampleToward(far, index));

        // The samples are averaged by the scene, so the average is what one of them is worth.
        Color average = total * (1.0 / light.SampleCount);
        double expected = 2 * stuff / (Math.PI * Distance * Distance);

        Assert.AreEqual(expected, average.Red, expected * 0.005,
            $"a volume of emission 2 and size {stuff:F4} at {Distance} away should carry " +
            $"{expected:F8}, and carried {average.Red:F8}");
    }

    // How much stuff a light says it has: what its samples carry, on average, to a place far enough off that it is a
    // speck, the emission being one.
    private static double StuffOf(VolumeLight light)
    {
        Point far = new (0, 0, -1e4);

        return Enumerable.Range(0, light.SampleCount)
            .Average(index => light.ColorFor(light.SampleToward(far, index)).Red) * Math.PI * 1e8;
    }

    // The places a light is looked at from.
    private static List<Point> PlacesOf(VolumeLight light, Point from) => Enumerable.Range(0, light.SampleCount)
        .Select(index => light.SampleToward(from, index))
        .Select(sample => from + sample.Direction * sample.Distance)
        .ToList();

    private static readonly Medium Glow = new () { Emission = new Color(1, 1, 1) };

    private static T Ready<T>(T surface) where T : Surface
    {
        surface.PrepareForRendering();

        return surface;
    }

    /// <summary>
    /// A glow gives the light of what is inside its surface, whatever the surface, and not of what would be in the
    /// rest of the box round it: a ball, two balls' overlap, a ball with a bite out of it, two balls in one group that
    /// lap over each other, and a ball bent along a spline, which holds as much as it did straight.
    /// </summary>
    [TestMethod]
    public void TestAGlowGivesTheLightOfWhatIsInsideItsSurface()
    {
        const double ball = 4 * Math.PI / 3;

        // Two balls of one, their middles one apart, share a lens of 5/12 pi.
        const double lens = 5 * Math.PI / 12;

        static Sphere At(double x) => new () { Transform = Transforms.Translate(x, 0, 0) };
        static CsgSurface Of(CsgOperation operation) => new ()
        {
            Operation = operation, Left = At(-0.5), Right = At(0.5)
        };

        Group both = new ();

        both.Add(At(-0.5));
        both.Add(At(0.5));

        Sphere bent = new ()
        {
            Deformation = new Deformation
            {
                Spline = TestDeformation.Arc(3, Math.PI / 2, 8), Toward = new Vector(0, 1, 0),
                From = new Point(0, -1, 0)
            }
        };

        foreach ((string what, Surface surface, double expected) in new (string, Surface, double)[]
                 {
                     ("a cube", new Cube(), 8), ("a ball", new Sphere(), ball),
                     ("a stretched ball", new Sphere { Transform = Transforms.Scale(1, 3, 2) }, 6 * ball),
                     ("two balls' overlap", Of(CsgOperation.Intersection), lens),
                     ("a bitten ball", Of(CsgOperation.Difference), ball - lens),
                     ("two balls lapping", both, 2 * ball - lens), ("a bent ball", bent, ball)
                 })
        {
            Assert.AreEqual(
                expected, StuffOf(new VolumeLight(Ready(surface), Glow)), expected * 0.005,
                $"{what} holds {expected:0.000}");
        }
    }

    /// <summary>
    /// A density says nothing of where the surface ends, and what it says of places outside is not stuff.  Here coals
    /// lie in the bottom of a ball, a slab as wide as the box and an eighth of it deep: a cap of the ball glows, less
    /// than a fifth of the slab.
    /// </summary>
    [TestMethod]
    public void TestCoalsOutsideTheirShellGiveNoLight()
    {
        Medium coals = new ()
        {
            Emission = new Color(1, 1, 1), DensityPattern = new Thick(place => place.Y < -0.75 ? 1 : 0)
        };

        // The cap of a ball of one cut off a quarter of the way up its lower half: pi h^2 (3 - h) / 3.
        const double cap = Math.PI * 0.25 * 0.25 * 2.75 / 3;
        VolumeLight light = new (Ready(new Sphere()), coals) { Samples = 64 };

        Assert.AreEqual(cap, StuffOf(light), cap * 0.03);

        // Within a part of the box, a forty-eighth of it, of being inside.
        foreach (Point place in PlacesOf(light, new Point(0, -4, 0)))
            Assert.IsLessThan(1.03, (place - Point.Zero).Magnitude, $"{place} is outside the shell");
    }

    /// <summary>
    /// Every place a glow is looked at from is inside its surface, for photons as for shading, picked as often in one
    /// place as another, and with the odds it says; and it says there are none of finding it outside.
    /// </summary>
    [TestMethod]
    public void TestAGlowIsLookedAtOnlyInsideItsSurface()
    {
        VolumeLight light = new (Ready(new Sphere()), Glow) { Samples = 8, Variation = 0 };
        int total = 0, outer = 0, right = 0;

        for (int place = 0; place < 4000; place++)
        {
            Point from = new (0.0013 * place, -6, 0.0007 * place);

            foreach (LightSample sample in Enumerable.Range(0, 8).Select(index => light.SampleToward(from, index))
                         .Append(light.PhotonSample(
                             from, (place + 0.5) * 0.61803 % 1, (place + 0.5) * 0.75488 % 1,
                             (place + 0.5) * 0.56984 % 1)))
            {
                Point seen = from + sample.Direction * sample.Distance;
                double away = (seen - Point.Zero).Magnitude;

                Assert.IsLessThan(1.03, away, $"{seen} is outside the ball");
                Assert.AreEqual(light.OddsAt(seen), sample.Odds, 1e-9, $"the odds of {seen}");
                Assert.AreEqual(3 / (4 * Math.PI), sample.Odds, 0.002, "the odds of a ball's every place are alike");

                total++;
                outer += away > 0.7 ? 1 : 0;
                right += seen.X > 0.5 ? 1 : 0;
            }
        }

        Assert.AreEqual(
            1 - 0.343, outer / (double) total, 0.006, "of a ball, 0.657 is past seven tenths of the way out");
        Assert.AreEqual(5 / 32.0, right / (double) total, 0.005, "and 5/32 past half way to one side");
        Assert.AreEqual(0, light.OddsAt(new Point(0.9, 0.9, 0.9)), "the corner of the box is no place in the ball");
        Assert.AreEqual(0, light.OddsAt(new Point(0.82, 0.82, 0.1)), "nor is one beside it that the skin cuts off");
        Assert.AreEqual(0, light.OddsAt(new Point(0, 1.5, 0)), "nor is anywhere outside the box");
    }

    // How much of a ball's light gets out of it, for one whose stuff absorbs so much over its radius: what crosses the
    // disc it shows, averaged over it, for what it would be if nothing were absorbed.
    private static double ShareLeavingABall(double absorbed) =>
        3 / (4 * absorbed) * (1 - (1 - (1 + 2 * absorbed) * Math.Exp(-2 * absorbed)) / (2 * absorbed * absorbed));

    // How much of the light of a ball of glowing stuff arrives at a place far off, in each color.
    private static Color ShareArriving(VolumeLight light)
    {
        Point far = new (300, 500, -800);
        RgbSpectrum arriving = RgbSpectrum.Black, carried = RgbSpectrum.Black;

        for (int index = 0; index < light.SampleCount; index++)
        {
            LightSample sample = light.SampleToward(far, index);

            arriving += light.EmittedToward<RgbSpectrum>(sample);
            carried += RgbSpectrum.From(light.ColorFor(sample));
        }

        // However the places are picked, what they carry before anything is taken off is the light of the whole ball.
        double distance = (far - new Point(0, 0, 0)).Magnitude;
        double whole = 4.0 / 3 / (distance * distance);

        Assert.AreEqual(whole, carried.Red / light.SampleCount, whole * 0.02, "the stuff in all should be a ball's");

        return (arriving * (1.0 / (light.SampleCount * whole))).ToColor();
    }

    /// <summary>
    /// A glow stands in its own light: what its stuff absorbs of it on the way out never arrives, in each color as
    /// that color is absorbed.  A ball of stuff that absorbs its own light twice over in a radius gave three times what
    /// left it, and one that does eight times over, ten times.
    /// </summary>
    [TestMethod]
    public void TestAGlowStandsInItsOwnLight()
    {
        Medium soot = new () { Emission = new Color(1, 1, 1), Absorption = new Color(0.5, 2, 8) };
        VolumeLight light = new (Ready(new Sphere()), soot) { Samples = 4001 };
        Color share = ShareArriving(light);

        Assert.AreEqual(0.332, ShareLeavingABall(2), 0.001, "a third of it, at two, by the arithmetic");
        Assert.AreEqual(ShareLeavingABall(0.5), share.Red, ShareLeavingABall(0.5) * 0.02);
        Assert.AreEqual(ShareLeavingABall(2), share.Green, ShareLeavingABall(2) * 0.02);
        Assert.AreEqual(ShareLeavingABall(8), share.Blue, ShareLeavingABall(8) * 0.04);

        // And however its places are picked, stuff thicker in some of them than in others carries what there is of it:
        // here two at the middle, thinning to none at the skin, which comes to sixteen fifteenths of pi.
        Medium thinning = new ()
        {
            Emission = new Color(1, 1, 1), Absorption = new Color(4, 4, 4),
            DensityPattern = new Thick(at => 2 * Math.Max(0, 1 - at.X * at.X - at.Y * at.Y - at.Z * at.Z))
        };

        Assert.AreEqual(
            16 * Math.PI / 15, StuffOf(new VolumeLight(Ready(new Sphere()), thinning) { Samples = 4001 }), 0.05);

        // Band by band it is the same reckoning, a gray absorption being the same in every band.
        Medium gray = new () { Emission = new Color(1, 1, 1), Absorption = new Color(2, 2, 2) };
        VolumeLight spectral = new (Ready(new Sphere()), gray);
        LightSample sample = spectral.SampleToward(new Point(0, -3, 0), 5);
        BandSpectrum bands = spectral.EmittedToward<BandSpectrum>(sample);
        BandSpectrum before = BandSpectrum.FromIlluminant(spectral.ColorFor(sample));

        for (int band = 0; band < BandSpectrum.Count; band++)
            Assert.AreEqual(before[band] * Math.Exp(-2 * sample.Within), bands[band], before[band] * 0.01 + 1e-12);
    }

    /// <summary>
    /// How much of its own stuff stands between a place in a glow and whoever looks at it is what a walk from the one
    /// to the other would add up, whatever shape it fills and wherever that stands: through a hollow, out of one
    /// part of a group and into another, along a bend, and no further than a place inside it.
    /// </summary>
    [TestMethod]
    public void TestAGlowKnowsWhatStandsInItsWay()
    {
        static double Lumpy(Point at) => 1 + 0.8 * Math.Sin(5 * at.X + 1) * Math.Sin(4 * at.Y) * Math.Sin(3 * at.Z + 2);

        CsgSurface hollow = new ()
        {
            Operation = CsgOperation.Difference, Left = new Sphere(),
            Right = new Sphere { Transform = Transforms.Scale(0.6) }
        };
        Group apart = new ();

        apart.Add(new Sphere { Transform = Transforms.Translate(-1.5, 0, 0) });
        apart.Add(new Sphere { Transform = Transforms.Translate(1.5, 0.2, 0) });

        Group holder = new () { Transform = Transforms.Translate(1, 2, 0) * Transforms.Scale(0.5) };
        Sphere held = new () { Transform = Transforms.RotateAroundZ(0.6) * Transforms.Scale(3, 1, 2) };

        holder.Add(held);
        Ready(holder);

        Sphere bent = new ()
        {
            Deformation = new Deformation
            {
                Spline = TestDeformation.Arc(3, Math.PI / 2, 8), Toward = new Vector(0, 1, 0),
                From = new Point(0, -1, 0)
            }
        };

        foreach ((string what, Surface surface) in new (string, Surface)[]
                 {
                     ("a ball", Ready(new Sphere())), ("a hollow ball", Ready(hollow)), ("two apart", Ready(apart)),
                     ("one stretched, turned and held", held), ("a bent one", Ready(bent))
                 })
        {
            Medium stuff = new ()
            {
                Emission = new Color(1, 1, 1), Absorption = new Color(1, 1, 1), DensityPattern = new Thick(Lumpy)
            };
            VolumeLight light = new (surface, stuff) { Samples = 40 };
            (Vector direction, double distance) = light.TowardFrom(new Point(0, 0, -50));
            Point middle = new Point(0, 0, -50) + direction * distance;
            double off = 0, all = 0;

            foreach (Point from in new[] { middle + new Vector(-5, -1, 2), middle + new Vector(0.3, 4, 1), middle })
            {
                for (int index = 0; index < light.SampleCount; index++)
                {
                    LightSample sample = light.SampleToward(from, index);
                    const int steps = 400;
                    double walked = 0;

                    for (int step = 0; step < steps; step++)
                    {
                        Point at = from + sample.Direction * (sample.Distance * (step + 0.5) / steps);

                        if (Containment.Holds(surface, surface == held ? holder.InverseTransformAt(0) * at : at))
                            walked += Lumpy(surface.WorldToSurface(at)) * sample.Distance / steps;
                    }

                    // One line may run along the edge of a row of parts; all of them together may not.
                    Assert.AreEqual(walked, sample.Within, 0.2, $"{what}: between {from} and sample {index}");
                    off += sample.Within - walked;
                    all += walked;
                }
            }

            Assert.AreEqual(0, off / all, 0.015, $"{what} was off by {off / all:P1}");
            Assert.AreEqual(0, light.SampleToward(new Point(double.NaN, 0, 0), 0).Within, "nowhere is no way off");
        }
    }

    /// <summary>
    /// Light a glow's stuff turns aside is not lost: it leaves some other way and lights the same surroundings, so it
    /// is not taken off -- unless the scene follows bounced light, which finds that light for itself.  A place in the
    /// stuff itself is told how much was turned aside, since there it is followed; and all told, the two come to
    /// the same.
    /// </summary>
    [TestMethod]
    public void TestLightTurnedAsideIsNotLost()
    {
        Medium smoke = new ()
        {
            Emission = new Color(1, 1, 1), Absorption = new Color(0.5, 0.5, 0.5), Scattering = new Color(1, 2, 3)
        };
        Sphere ball = Ready(new Sphere());
        Point from = new (0, -3, 0);
        VolumeLight light = new (ball, smoke), found = new (ball, smoke, true);
        LightSample sample = light.SampleToward(from, 3), other = found.SampleToward(from, 3);
        Color plain = light.ColorFor(sample), bare = found.ColorFor(other);
        Color kept = light.EmittedToward<RgbSpectrum>(sample).ToColor();
        Color left = found.EmittedToward<RgbSpectrum>(other).ToColor();

        Assert.IsGreaterThan(0.05, sample.Within, "some of the ball should be in the way");
        Assert.AreEqual(plain.Red * Math.Exp(-0.5 * sample.Within), kept.Red, 1e-9);
        Assert.AreEqual(plain.Blue * Math.Exp(-0.5 * sample.Within), kept.Blue, 1e-9);
        Assert.AreEqual(bare.Red * Math.Exp(-1.5 * other.Within), left.Red, 1e-9);
        Assert.AreEqual(bare.Blue * Math.Exp(-3.5 * other.Within), left.Blue, 1e-9);
        Assert.AreEqual(Math.Exp(-3 * sample.Within), light.LeftUnturned<RgbSpectrum>(sample).Blue, 1e-9);
        Assert.AreEqual(1, found.LeftUnturned<RgbSpectrum>(other).Blue, 1e-12);
    }

    /// <summary>
    /// Bounced light looks into a glow whose shell casts a shadow and finds the light its stuff turned aside, so that
    /// light is taken off what its samples carry: the floor under such a ball is lit by what the ball shows, and no
    /// more.  It passes by a ball that casts no shadow, though, so what one of those turned aside is given whether
    /// light bounces or not: taken off whenever it did, the floor was left a third as bright.  And either ball, lit by
    /// its own glow, looks the same both ways.
    /// </summary>
    [TestMethod]
    public void TestLightTurnedAsideIsCountedOnce()
    {
        const string bouncing = "diffuse bounces 1  diffuse samples 100";
        const string floor =
            "orthographic camera { location [0, 0.5, 0]  look at [0, 0, 0]  up [0, 0, 1]  field of view 60 }\n" +
            "plane { material { pigment White  specular 0 } }\n";
        const string facing =
            "orthographic camera { location [0, 2, -5]  look at [0, 2, 0]  field of view 90  focal distance 1.2 }\n";

        double told = Light("", "no shadow", floor), found = Light(bouncing, "no shadow", floor);

        Assert.IsGreaterThan(0.01, told, "the floor should be lit");
        Assert.AreEqual(told, found, told * 0.01, "bounces make no difference to one that casts no shadow");

        // How much more of the ball shows for what it turns aside, by eye and by the floor.
        double shown = Light("", "", facing) / Light("", "", facing, 0);
        double given = Light(bouncing, "", floor) / Light("", "", floor, 0);

        Assert.AreEqual(1, given / shown, 0.04, $"the ball shows {shown:0.000} and gives {given:0.000}");

        told = Light("", "", facing, 2, 1);
        found = Light("diffuse bounces 1", "", facing, 2, 1);

        Assert.AreEqual(told, found, told * 0.02, "and what it shows of itself is the same either way");

        return;

        static double Light(string with, string shadow, string look, double turned = 2, double absorbed = 0)
        {
            return BrightnessOf(
                "context { width 16  height 12  angles are degrees  no gamma  color depth 16  scale ambient by 0\n" +
                $"  medium samples 150  medium bounces 2  {with} }}\nbackground Black\n{look}" +
                $"sphere {{ translate [0, 2, 0]  {shadow}  gives light samples 64\n" +
                "  material { pigment [1, 1, 1, 0]  ambient 0  diffuse 0  specular 0\n" +
                "    interior { ior 1  medium { emission [0.1, 0.1, 0.1]  " +
                $"scattering {turned}  absorption {absorbed} }} }} }} }}\n");
        }
    }

    /// <summary>
    /// A thick glow that a rough floor shares between its lamps' light and its reflection is as bright walked in
    /// four steps as in sixty-four.  A glow seen so is walked even where it is alike throughout, and until
    /// 2026-12-26 each step's light left out the step's own dimming: in four steps the floor came out 17% brighter.
    /// </summary>
    [TestMethod]
    public void TestAGlowSharedWithAReflectionIsNoBrighterInFewSteps()
    {
        double few = Shared(4), many = Shared(64);

        Assert.IsGreaterThan(0.01, many, "the floor should show the glow");
        Assert.AreEqual(many, few, many * 0.02);

        return;

        static double Shared(int steps)
        {
            return BrightnessOf(
                "context { width 24  height 18  angles are degrees  no gamma  color depth 16  scale ambient by 0\n" +
                $"  reflection samples 256  medium samples {steps} }}\n" +
                "camera { location [0, 2, -6]  look at [0, 0, 0]  field of view 30 }\nbackground Black\n" +
                "plane { material { pigment White  diffuse 0  specular 0  reflective 0.9  roughness 0.6 } }\n" +
                "sphere { translate [0, 2.5, 0]  no shadow  gives light samples 64\n" +
                "  material { pigment [1, 1, 1, 0]  ambient 0  diffuse 0  specular 0\n" +
                "    interior { ior 1  medium { emission [1.5, 1.5, 1.5]  absorption 3 } } } }\n");
        }
    }

    // The average brightness of a small picture.
    internal static double BrightnessOf(string scene)
    {
        Canvas canvas = TestDenoising.Rendered(scene, new RenderOptions());
        double sum = 0;

        for (int y = 0; y < canvas.Height; y++)
        {
            for (int x = 0; x < canvas.Width; x++)
                sum += canvas.GetPixel(x, y).Red;
        }

        return sum / (canvas.Width * canvas.Height);
    }

    /// <summary>
    /// A glow too thick to see into is looked at near its skin, where the light it gives comes from.  Picked by the
    /// stuff alone, its samples stand a quarter of a radius deep on average, and all but one in twenty give next to
    /// nothing: a floor was lit by the one or two that were left.
    /// </summary>
    [TestMethod]
    public void TestAThickGlowIsLookedAtWhereItsLightLeavesIt()
    {
        Medium thick = new () { Emission = new Color(1, 1, 1), Absorption = new Color(30, 30, 30) };
        VolumeLight light = new (Ready(new Sphere()), thick) { Samples = 64 };
        Point from = new (0, -5, 0);

        Assert.IsLessThan(0.08, PlacesOf(light, from).Average(at => 1 - (at - new Point(0, 0, 0)).Magnitude));
    }

    /// <summary>
    /// Whether a glow's shell casts a shadow makes no difference to what its light does: to a card standing in it,
    /// which it reaches through the stuff between once and not twice, or to a floor lit by way of a mirror.  With a
    /// shell that cast none, photons took nothing off at all, and three times too much came by the mirror.
    /// </summary>
    [TestMethod]
    public void TestAGlowsShellMakesNoDifferenceToItsLight()
    {
        const string head =
            "context { width 24  height 18  angles are degrees  no gamma  scale ambient by 0  WITH }\n" +
            "camera { location [0, 3, -5]  look at [0, 0.8, 0]  field of view 60 }\nbackground Black\n";
        const string card =
            "cube { scale [0.7, 0.02, 0.7]  translate [0, 1.7, 0]  material { pigment White  specular 0 } }\n";
        const string mirror =
            "plane { material { pigment White  specular 0 } }\n" +
            "cube { scale [1.2, 0.05, 1.2]  translate [0, 0.7, 0]  material { pigment Black  specular 0 } }\n" +
            "cube { scale [0.05, 1.5, 1.5]  translate [2.5, 1.8, 0]\n" +
            "  material { pigment Black  diffuse 0  specular 0  reflective 1 } }\n";

        double cast = Light(card, "", ""), clear = Light(card, "no shadow", "");

        Assert.IsGreaterThan(0.01, clear, "the card should be lit");
        Assert.AreEqual(clear, cast, clear * 0.001, "the card is lit alike");

        const string photons = "caustics photons 60000";

        cast = Light(mirror, "", photons) - Light(mirror, "", "");
        clear = Light(mirror, "no shadow", photons) - Light(mirror, "no shadow", "");

        double whole = Light(mirror, "no shadow", photons, 0) - Light(mirror, "no shadow", "", 0);

        Assert.AreEqual(clear, cast, clear * 0.05, "the floor is lit alike by way of the mirror");
        Assert.AreEqual(ShareLeavingABall(2), clear / whole, 0.02, "and with the stuff's share taken off");

        return;

        static double Light(string stage, string shadow, string with, double absorbed = 2)
        {
            return BrightnessOf(
                head.Replace("WITH", with) + stage +
                $"sphere {{ translate [0, 2, 0]  {shadow}  gives light samples 64\n" +
                "  material { pigment [1, 1, 1, 0]  ambient 0  diffuse 0  specular 0\n" +
                $"    interior {{ ior 1  medium {{ emission [0.3, 0.3, 0.3]  absorption {absorbed} }} }} }} }}\n");
        }
    }

    /// <summary>
    /// A glow's light comes from its middle, however few places it is looked at from.  Picking them by one number down
    /// the list of its cells, twenty-four -- the number unless a scene says -- were all at one end of it.
    /// </summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(8)]
    [DataRow(16)]
    [DataRow(20)]
    [DataRow(24)]
    [DataRow(28)]
    [DataRow(36)]
    [DataRow(64)]
    [DataRow(401)]
    public void TestAGlowsLightComesFromItsMiddle(int samples)
    {
        foreach (Surface surface in new Surface[] { new Cube(), new Sphere() })
        {
            List<Point> places = PlacesOf(
                new VolumeLight(Ready(surface), Glow) { Samples = samples }, new Point(0, -5, 0));
            Vector middle = new (places.Average(at => at.X), places.Average(at => at.Y), places.Average(at => at.Z));

            Assert.IsLessThan(
                surface is Cube ? 1e-9 : 0.09, middle.Magnitude, $"{samples} places' middle was at {middle}");

            // In a ball the rows are of different lengths, and two of them may come out alike.
            if (surface is Cube)
            {
                Assert.HasCount(samples, places.Select(at => Math.Round(at.Z, 9)).Distinct().ToList(),
                    "no two should be equally far along it");
            }
            Assert.HasCount(samples, places.Select(at => Math.Round(at.Y, 9)).Distinct().ToList(),
                "nor equally far up it");
        }
    }

    /// <summary>
    /// A surface asked to give light and holding nothing, having no inside, gives none: a sheet, which has no inside,
    /// and two balls that do not meet, of which the overlap is wanted.
    /// </summary>
    [TestMethod]
    public void TestWhatHoldsNothingGivesNoLight()
    {
        CsgSurface apart = new ()
        {
            Operation = CsgOperation.Intersection, Left = new Sphere(),
            Right = new Sphere { Transform = Transforms.Translate(1.99, 1.99, 0) }
        };

        Assert.IsFalse(new VolumeLight(Ready(apart), Glow).Lights);
        Assert.IsFalse(new VolumeLight(Ready(new Parallelogram
        {
            Point = Point.Zero, Side1 = new Vector(1, 0, 1), Side2 = new Vector(0, 1, 0)
        }), Glow).Lights);
    }

    /// <summary>
    /// In a scene, a sheet that asks to give light is passed over, as a fire that has gone out is, and a plane, which
    /// goes on forever, is refused by name.  Either stopped the render with an object reference that was not set.
    /// </summary>
    [TestMethod]
    public void TestASheetIsPassedOverAndAnEndlessGlowRefused()
    {
        const string glowing =
            "gives light  material { transparency 1  interior { medium { emission [1, 1, 1] } } } }\n";
        string folder = Directory.CreateTempSubdirectory().FullName;

        try
        {
            Render("triangle { points [0, 0, 0], [1, 0, 0], [0, 1, 0]  " + glowing);

            Assert.IsTrue(File.Exists(Path.Combine(folder, "out.png")), "the picture should be made");

            InvalidOperationException refused = Assert.ThrowsExactly<InvalidOperationException>(
                () => Render("plane { " + glowing));

            Assert.Contains("must have an end", refused.Message);
        }
        finally
        {
            Directory.Delete(folder, true);
        }

        return;

        void Render(string surface)
        {
            string scene = Path.Combine(folder, "scene.igl");

            File.WriteAllText(scene, "camera { location [0, 1, -5]  look at [0, 0, 0] }\n" + surface);
            new LanguageParser(scene).Parse().Render(new RenderOptions
            {
                OutputFileName = Path.Combine(folder, "out.png"), Width = 4, Height = 3, ProgressStyleText = "none"
            });
        }
    }

    /// <summary>
    /// A glow's light is the stuff there is in the world: the same ball held in a group scaled to half carries an
    /// eighth of the light, as the glow it shows does, not the full-size light its own transform alone would say.
    /// </summary>
    [TestMethod]
    public void TestAGlowInAScaledGroupGivesItsScaledLight()
    {
        Medium medium = new () { Emission = new Color(2, 2, 2) };
        Sphere loose = new () { Transform = Transforms.Scale(0.1) };
        Sphere held = new () { Transform = Transforms.Scale(0.1) };
        Group half = new () { Transform = Transforms.Scale(0.5) };

        half.Add(held);
        loose.PrepareForRendering();
        half.PrepareForRendering();

        Point far = new (0, 0, -20);
        VolumeLight whole = new (loose, medium) { Samples = 400 };
        VolumeLight halved = new (held, medium) { Samples = 400 };
        double Total(VolumeLight light) => Enumerable.Range(0, light.SampleCount)
            .Sum(index => light.ColorFor(light.SampleToward(far, index)).Red);

        Assert.AreEqual(1.0 / 8, Total(halved) / Total(whole), 0.01, "a ball half the size gives an eighth of the light");
    }

    /// <summary>
    /// A smooth surface's highlight from a glow is the glow's own light: the color it glows, fading with distance as
    /// the rest of its light does.  Taken from the light's color as a whole, it was white whatever the glow, and as
    /// bright from twenty away as from ten -- a fire put a gray sheen on a polished floor across the room.
    /// </summary>
    [TestMethod]
    public void TestAGlowsHighlightIsTheGlowsLight()
    {
        (VolumeLight light, _) = GlowingBall(0.1, new Color(2, 0, 0));
        Plane floor = new ()
        {
            Material = new Material
            {
                Pigment = new SolidPigment(Colors.White), Ambient = 0, Diffuse = 0, Specular = 1, Shininess = 10
            }
        };
        Vector up = new (0, 1, 0);

        floor.PrepareForRendering();

        // Straight below the glow, the eye straight above: the glow's mirror image square in the eye.
        Color Highlight(double below) => light.ApplyPhong(new Point(0, -below, 0), up, up, floor, Colors.White);

        Color near = Highlight(10);
        Color far = Highlight(20);

        Assert.IsTrue(near.Red > 0, "a glow should put a highlight on a smooth surface");
        Assert.AreEqual(0, near.Green, 1e-12, $"a red glow's highlight should be red, and was {near}");
        Assert.AreEqual(4, near.Red / far.Red, 0.05, "a glow's highlight should fade with the square of the distance");
    }

    [TestMethod]
    public void TestTwiceTheEmissionIsTwiceTheLight()
    {
        (VolumeLight dim, _) = GlowingBall(0.1, new Color(1, 1, 1));
        (VolumeLight bright, _) = GlowingBall(0.1, new Color(2, 2, 2));
        Point far = new (0, 0, -20);

        double one = dim.ColorFor(dim.SampleToward(far, 0)).Red;
        double two = bright.ColorFor(bright.SampleToward(far, 0)).Red;

        Assert.AreEqual(2, two / one, 0.001, "doubling the emission should double the light");
    }

    [TestMethod]
    public void TestTwiceAsFarIsAQuarterTheLight()
    {
        // The inverse square, which lives in this light and nowhere else -- which is why one of these
        // must never also be given a fade distance.
        //
        // Measured against the distances the samples actually report rather than against the two the
        // points were placed at.  The sample sits somewhere *inside* the ball, so it is not exactly ten
        // and twenty away, and a first version of this asked for a ratio of exactly four and failed on
        // the ball's own radius -- a test wrong about the geometry, not a renderer wrong about light.
        (VolumeLight light, _) = GlowingBall(0.1, new Color(2, 2, 2));

        LightSample near = light.SampleToward(new Point(0, 0, -10), 0);
        LightSample far = light.SampleToward(new Point(0, 0, -20), 0);

        double ratio = light.ColorFor(near).Red / light.ColorFor(far).Red;
        double expected = far.Distance * far.Distance / (near.Distance * near.Distance);

        Assert.AreEqual(expected, ratio, expected * 0.001,
            $"light should fall as the square of the distance, and went {ratio:F4} against {expected:F4}");
    }

    /// <summary>
    /// What a glow's samples weigh against a rough surface's looking, in sharing the glow between them, does not
    /// depend on the unit a scene is written in: the same glow ten times the size, seen from ten times as far, weighs
    /// the same.  (The odds of picking a place, per unit of volume, were weighed against the odds of a direction with
    /// no length between them, so the split moved with the unit.)
    /// </summary>
    [TestMethod]
    public void TestAGlowsWeightDoesNotDependOnTheUnit()
    {
        Medium glowing = new () { Emission = new Color(2, 2, 2) };
        Sphere small = new ();
        Sphere large = new () { Transform = Transforms.Scale(10, 10, 10) };

        small.PrepareForRendering();
        large.PrepareForRendering();

        VolumeLight near = new (small, glowing);
        VolumeLight far = new (large, glowing);
        double weight = near.WeightOf(near.OddsAt(new Point(0.1, 0.2, 0.3)), 3);
        double scaled = far.WeightOf(far.OddsAt(new Point(1, 2, 3)), 30);

        Assert.IsTrue(weight > 0);
        Assert.AreEqual(weight, scaled, weight * 1e-9, "the same glow ten times the size weighed differently");
    }

    [TestMethod]
    public void TestStuffThatGlowsNowhereIsNotALight()
    {
        // A medium whose density comes out at nought everywhere has nothing to light with, and saying
        // so is what keeps it from being added to a scene as a light that does nothing but cost.
        Medium empty = new () { Emission = new Color(2, 2, 2), Density = 0 };
        Sphere ball = new ();

        ball.PrepareForRendering();

        Assert.IsFalse(new VolumeLight(ball, empty).Lights);
    }

    /// <summary>
    /// A glow is looked at in the same places from everywhere, until it is given a variation.  Then each place being
    /// lit looks at places of its own -- the same every time it asks, and said to be drawn by chance, so that nobody
    /// takes the grain for the scene.  Photons go by numbers of their own either way.
    /// </summary>
    [TestMethod]
    public void TestAGlowsSamplesVaryOnlyWhenTold()
    {
        (VolumeLight light, _) = GlowingBall(1, new Color(2, 2, 2));
        Point here = new (0, -3, 0), there = new (0.01, -3, 0);

        light.Samples = 16;

        Point Seen(Point from, int index)
        {
            LightSample sample = light.SampleToward(from, index);

            return from + sample.Direction * sample.Distance;
        }

        Point photon = here + light.PhotonSample(here, 0.3, 0.6, 0.2).Direction;

        for (int index = 0; index < light.Samples; index++)
        {
            light.Variation = null;
            Scene.DrewByChance = false;

            Assert.IsTrue(Seen(here, index).Matches(Seen(there, index)), "one pattern should be seen from everywhere");
            Assert.IsFalse(Scene.DrewByChance, "nothing should be taken by chance");

            light.Variation = 4;

            Point seen = Seen(here, index);

            Assert.IsTrue(Scene.DrewByChance, "the places should be said to be drawn by chance");
            Assert.IsTrue(seen.Matches(Seen(here, index)), "one place should look at the same places every time");
            Assert.IsFalse(seen.Matches(Seen(there, index)), "a step away, others should be looked at");

            light.Variation = 5;

            Assert.IsFalse(seen.Matches(Seen(here, index)), "another light's grain should be another grain");
        }

        Assert.IsTrue(photon.Matches(here + light.PhotonSample(here, 0.3, 0.6, 0.2).Direction));
    }

    /// <summary>
    /// Told to vary, a glow is still looked at as often in one place as there is stuff there, and what it says of its
    /// odds is still so, which a rough surface's reflection of it goes by.  Here the stuff fills half its box, three
    /// times as thick up high as down low, and twice as thick at the far end as at the near.
    /// </summary>
    [TestMethod]
    public void TestAVaryingGlowIsStillSampledByHowThickItIs()
    {
        static double Thickness(Point place) =>
            (place.X < 0 ? 0 : 1) * (place.Y > 0 ? 3 : 1) * (place.Z > 0 ? 2 : 1);

        Cube box = new ();

        box.PrepareForRendering();

        VolumeLight light = new (box, new Medium
        {
            Emission = new Color(2, 2, 2), DensityPattern = new Thick(Thickness)
        })
        {
            Samples = 8, Variation = 0
        };
        double upper = 0, far = 0, across = 0, total = 0;
        const int places = 4000;

        for (int place = 0; place < places; place++)
        {
            Point from = new (0.0013 * place, -40, 0.0007 * place);

            for (int index = 0; index < light.Samples; index++)
            {
                LightSample sample = light.SampleToward(from, index);
                Point seen = from + sample.Direction * sample.Distance;

                Assert.IsGreaterThan(0, Thickness(seen), $"nothing stands at {seen}");
                Assert.AreEqual(light.OddsAt(seen), sample.Odds, 1e-9, $"the odds of {seen}");

                total++;
                upper += seen.Y > 0 ? 1 : 0;
                far += seen.Z > 0 ? 1 : 0;
                across += seen.X;
            }
        }

        Assert.AreEqual(0.75, upper / total, 0.005, "three in four should be where three quarters of the stuff is");
        Assert.AreEqual(2 / 3.0, far / total, 0.005, "and two in three where two thirds of it is");
        Assert.AreEqual(0.5, across / total, 0.005, "and evenly across it");
    }

    /// <summary>
    /// However few a varying glow's samples, they are spread evenly along it and up it as well as across it, wherever
    /// they are moved to.  Picking its cells by one number, sixteen are all equally far along it, wherever that is,
    /// and so stray by 0.94 at the worst: a floor near a glow came out in blotches.
    /// </summary>
    [TestMethod]
    public void TestAVaryingGlowsSamplesAreSpreadEvenlyEveryWay()
    {
        Cube box = new ();

        box.PrepareForRendering();

        VolumeLight light = new (box, new Medium { Emission = new Color(2, 2, 2) }) { Samples = 16, Variation = 0 };

        foreach ((string way, Func<Point, double> along) in new (string, Func<Point, double>)[]
                 {
                     ("across", place => place.X), ("up", place => place.Y), ("along", place => place.Z)
                 })
        {
            double worst = Enumerable.Range(0, 500).Max(place =>
            {
                Point from = new (0.013 * place, -5, 0.007 * place);

                return Math.Abs(Enumerable.Range(0, light.Samples).Average(index =>
                {
                    LightSample sample = light.SampleToward(from, index);

                    return along(from + sample.Direction * sample.Distance);
                }));
            });

            // Sixteen dropped at random would stray by 0.144 as a rule, and by three times that at the worst; evenly
            // spaced, by no more than half the gap from one to the next.
            Assert.IsLessThan(0.0626, worst, $"{way} the glow, one place's samples strayed by {worst:0.000} on average");
        }
    }
}
