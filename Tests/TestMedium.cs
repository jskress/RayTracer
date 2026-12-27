using RayTracer.Basics;
using RayTracer.Core;
using RayTracer.Fields;
using RayTracer.Geometry;
using RayTracer.Graphics;
using RayTracer.Patterns;
using RayTracer.Pigments;

namespace Tests;

/// <summary>
/// These tests cover what a medium does to a ray crossing it.  They are arithmetic rather than
/// pictures, because with the density even throughout there is an exact answer to check against:
/// what survives a crossing is <c>exp(-σd)</c>, and what the medium adds along the way is the
/// integral of its own light dimmed by however much medium still lay ahead of it.
/// </summary>
[TestClass]
public class TestMedium
{
    /// <summary>
    /// Integrates what a medium of the given coefficients gives off over the given distance, the
    /// slow and obvious way, as something to hold the closed form to.
    /// </summary>
    private static double EmissionByBruteForce(
        double absorption, double emission, double density, double distance, int steps = 2_000_000)
    {
        double step = distance / steps;
        double total = 0;

        for (int index = 0; index < steps; index++)
        {
            double at = (index + 0.5) * step;

            total += emission * density * Math.Exp(-absorption * density * at) * step;
        }

        return total;
    }

    [TestMethod]
    public void TestWhatSurvivesACrossingFollowsBeersLaw()
    {
        Medium medium = new () { Absorption = new Color(0.1, 0.2, 0.4) };

        Color through = medium.GetTransmittanceOver(3);

        Assert.AreEqual(Math.Exp(-0.1 * 3), through.Red, 1e-12);
        Assert.AreEqual(Math.Exp(-0.2 * 3), through.Green, 1e-12);
        Assert.AreEqual(Math.Exp(-0.4 * 3), through.Blue, 1e-12);
    }

    [TestMethod]
    public void TestDensityMultipliesTheAbsorption()
    {
        // Twice as much of the stuff absorbs as strongly as twice the distance of it does, which is
        // what having the two as separate numbers is worth: how much there is may be tuned without
        // touching what it does.
        Medium thin = new () { Absorption = new Color(0.3, 0.3, 0.3), Density = 1 };
        Medium thick = new () { Absorption = new Color(0.3, 0.3, 0.3), Density = 2 };

        Assert.AreEqual(
            thin.GetTransmittanceOver(4).Red, thick.GetTransmittanceOver(2).Red, 1e-12);
    }

    [TestMethod]
    public void TestWhatTheMediumAddsMatchesTheIntegral()
    {
        // The closed form against the sum it stands for.  A medium's own light is dimmed by the
        // medium still in front of it, so what a long span adds is nothing like its length times
        // its brightness -- the far end of it barely shows.
        const double absorption = 0.35;
        const double emission = 0.8;
        const double density = 1.4;
        const double distance = 6;

        Medium medium = new ()
        {
            Absorption = new Color(absorption, absorption, absorption),
            Emission = new Color(emission, emission, emission),
            Density = density
        };
        Color seen = medium.ApplyOver(Colors.Black, distance);
        double expected = EmissionByBruteForce(absorption, emission, density, distance);

        Assert.AreEqual(expected, seen.Red, 1e-6, $"the medium added {seen.Red}, not {expected}");
    }

    [TestMethod]
    public void TestWhatIsBehindArrivesDimmed()
    {
        Medium medium = new () { Absorption = new Color(0.5, 0.5, 0.5) };
        Color seen = medium.ApplyOver(new Color(1, 1, 1), 2);

        Assert.AreEqual(Math.Exp(-1), seen.Red, 1e-12);
    }

    [TestMethod]
    public void TestAnEndlessCrossingSettlesAtTheMediumsOwnColor()
    {
        // The one that decides what a ray which strikes nothing comes back with.  Let the span run
        // on forever and what lies beyond cannot matter at all, so what is left is the color the
        // medium's own numbers imply: what it gives off, divided by what it takes out.
        Medium medium = new ()
        {
            Absorption = new Color(0.2, 0.4, 0.5),
            Emission = new Color(0.1, 0.3, 0.5)
        };
        Color endless = medium.ApplyOver(new Color(1, 1, 1), double.PositiveInfinity);

        Assert.AreEqual(0.1 / 0.2, endless.Red, 1e-12);
        Assert.AreEqual(0.3 / 0.4, endless.Green, 1e-12);
        Assert.AreEqual(0.5 / 0.5, endless.Blue, 1e-12);

        // And it does not matter in the least what was behind it.
        Color otherSide = medium.ApplyOver(Colors.Black, double.PositiveInfinity);

        Assert.IsTrue(endless.Matches(otherSide), $"{endless} against {otherSide}");
    }

    [TestMethod]
    public void TestAMediumThatAbsorbsNothingStillAddsItsOwnLightEvenly()
    {
        // The general form for what a medium adds is a nought over a nought when it absorbs nothing,
        // so this is the limit rather than the formula: with nothing taking light out, what is put
        // in simply piles up with the distance.
        Medium medium = new () { Emission = new Color(0.25, 0.25, 0.25) };

        Assert.AreEqual(0.5, medium.ApplyOver(Colors.Black, 2).Red, 1e-12);
        Assert.AreEqual(1.0, medium.ApplyOver(Colors.Black, 4).Red, 1e-12);

        // And it must arrive at that limit smoothly rather than leaping to it, so a scene tuning its
        // absorption toward nothing sees no step change.
        Medium nearly = new ()
        {
            Absorption = new Color(1e-9, 1e-9, 1e-9), Emission = new Color(0.25, 0.25, 0.25)
        };

        Assert.AreEqual(0.5, nearly.ApplyOver(Colors.Black, 2).Red, 1e-8);
    }

    [TestMethod]
    public void TestTheTwoFormsAgreeWhereTheyMeet()
    {
        // What a medium adds is worked out two ways -- the plain form, and a series for when the
        // plain form would be all cancellation -- so the seam between them is worth standing on.
        // A visible step here would show up as a band in any scene whose absorption crossed it.
        Medium medium = new () { Emission = new Color(0.7, 0.7, 0.7) };

        foreach (double crossings in new[] { 1e-4, 1e-4 + 1e-12, 1e-4 - 1e-12 })
        {
            medium.Absorption = new Color(crossings / 2, crossings / 2, crossings / 2);

            double added = medium.ApplyOver(Colors.Black, 2).Red;
            double expected = 0.7 / (crossings / 2) * (1 - Math.Exp(-crossings));

            Assert.AreEqual(expected, added, 1e-10, $"at {crossings} crossings");
        }
    }

    [TestMethod]
    public void TestTheSurroundingsDimALampAsWellAsAView()
    {
        // A fog stands between a lamp and what it lights as surely as it stands between the eye and
        // what it looks at, so the light itself must be charged for its trip.  What the medium gives
        // off has no part in this: a shadow ray asks after the lamp's light and nothing else.
        Scene scene = new ()
        {
            Environment = new SceneEnvironment
            {
                Medium = new Medium
                {
                    Absorption = new Color(0.25, 0.25, 0.25),
                    Emission = new Color(0.5, 0.5, 0.5)
                }
            }
        };
        Color reaching = scene.GetLightReaching(
            Point.Zero, new Vector(0, 0, 1), 4);

        Assert.AreEqual(Math.Exp(-1), reaching.Red, 1e-12, $"the lamp arrived at {reaching.Red}");

        // And with nothing in the way at all, the lamp arrives whole.
        Assert.IsTrue(Colors.White.Matches(
            new Scene().GetLightReaching(Point.Zero, new Vector(0, 0, 1), 4)));
    }

    /// <summary>
    /// Averages a phase function over the whole sphere, which is what says whether it is measured
    /// against an even spread: one that is must average to one, however lopsided it may be.
    /// </summary>
    private static double AverageOverTheSphere(Medium medium, int steps = 20_000)
    {
        double total = 0;

        // Even steps in the cosine are even steps in solid angle, which is what makes this a plain
        // average rather than one that needs weighting.
        for (int index = 0; index < steps; index++)
            total += medium.PhaseFor(-1 + 2 * (index + 0.5) / steps);

        return total / steps;
    }

    [TestMethod]
    public void TestAnEvenSpreadIsEvenAndAveragesToOne()
    {
        Medium medium = new () { Scattering = new Color(1, 1, 1) };

        Assert.AreEqual(1, medium.PhaseFor(1), 1e-12);
        Assert.AreEqual(1, medium.PhaseFor(0), 1e-12);
        Assert.AreEqual(1, medium.PhaseFor(-1), 1e-12);
        Assert.AreEqual(1, AverageOverTheSphere(medium), 1e-6);
    }

    [TestMethod]
    public void TestALopsidedSpreadStillAveragesToOne()
    {
        // Anisotropy moves light from one side to the other and must invent none on the way, or a
        // medium would brighten or dim purely for preferring a direction.
        Medium medium = new () { Scattering = new Color(1, 1, 1) };

        foreach (double anisotropy in new[] { 0.3, 0.7, -0.4, -0.85 })
        {
            medium.Anisotropy = anisotropy;

            Assert.AreEqual(1, AverageOverTheSphere(medium), 1e-3,
                $"an anisotropy of {anisotropy} did not conserve what it spread");
        }

        medium.Anisotropy = 0;
        medium.PhaseFunction = PhaseFunction.Rayleigh;

        Assert.AreEqual(1, AverageOverTheSphere(medium), 1e-6, "Rayleigh's did not either");
    }

    [TestMethod]
    public void TestForwardScatteringFavorsTheWayTheLightWasGoing()
    {
        Medium forward = new () { Scattering = new Color(1, 1, 1), Anisotropy = 0.6 };
        Medium backward = new () { Scattering = new Color(1, 1, 1), Anisotropy = -0.6 };

        Assert.IsTrue(forward.PhaseFor(1) > forward.PhaseFor(0),
            "forward scattering should favor straight on over sideways");
        Assert.IsTrue(forward.PhaseFor(0) > forward.PhaseFor(-1),
            "and sideways over straight back");

        // And the other way about is the mirror of it, exactly.
        Assert.AreEqual(forward.PhaseFor(1), backward.PhaseFor(-1), 1e-12);
        Assert.AreEqual(forward.PhaseFor(-1), backward.PhaseFor(1), 1e-12);

        // Rayleigh's sends as much back as on, and least to the sides.
        Medium rayleigh = new ()
        {
            Scattering = new Color(1, 1, 1), PhaseFunction = PhaseFunction.Rayleigh
        };

        Assert.AreEqual(rayleigh.PhaseFor(1), rayleigh.PhaseFor(-1), 1e-12);
        Assert.IsTrue(rayleigh.PhaseFor(0) < rayleigh.PhaseFor(1));
    }

    [TestMethod]
    public void TestTurningLightAsideAlsoTakesItOutOfTheRay()
    {
        // Light turned aside no longer travels along the ray, so a medium that only scatters must dim
        // what lies beyond it exactly as one that only absorbs does.
        Medium scattering = new () { Scattering = new Color(0.3, 0.3, 0.3) };
        Medium absorbing = new () { Absorption = new Color(0.3, 0.3, 0.3) };

        Assert.AreEqual(
            absorbing.GetTransmittanceOver(4).Red, scattering.GetTransmittanceOver(4).Red, 1e-12);

        // And the two together stop light at the sum of their rates.
        Medium both = new ()
        {
            Absorption = new Color(0.1, 0.1, 0.1), Scattering = new Color(0.2, 0.2, 0.2)
        };

        Assert.AreEqual(Math.Exp(-0.3 * 4), both.GetTransmittanceOver(4).Red, 1e-12);
        Assert.AreEqual(0.3, both.MeanExtinction, 1e-12);
    }

    [TestMethod]
    public void TestScatteringSettlesTheMediumsOwnLightToo()
    {
        // What a medium's own light settles at is decided by everything that stops light coming this
        // way, so a medium that turns its glow aside is as limited by that as by swallowing it -- and
        // having a way to be stopped is what lets it fill the endless surroundings at all.
        Medium medium = new ()
        {
            Scattering = new Color(0.4, 0.4, 0.4), Emission = new Color(0.2, 0.2, 0.2)
        };

        Assert.IsFalse(medium.MustBeBounded);
        Assert.AreEqual(0.5, medium.ApplyOver(Colors.Black, double.PositiveInfinity).Red, 1e-12);
    }

    [TestMethod]
    public void TestTheGatheredLightMatchesTheIntegralItStandsFor()
    {
        // The one term with no answer to be written down, held to the sum it stands for.  A lamp sits
        // in an endless fog and the eye looks straight through the lamp's own place: what the eye gets
        // is everything the fog turns toward it along the way, each scrap dimmed twice over -- once on
        // its way from the lamp to where it turned, and again on its way from there to the eye.
        const double scattering = 0.2;

        Scene scene = new ()
        {
            Background = new SolidPigment(Colors.Black),
            Environment = new SceneEnvironment
            {
                Medium = new Medium
                {
                    Scattering = new Color(scattering, scattering, scattering),
                    Samples = 4_000
                }
            }
        };

        scene.Lights.Add(new PointLight { Location = Point.Zero, Color = Colors.White });

        Color seen = scene.GetColorFor(new Ray(new Point(0, 0, -5), Directions.In), 1);

        // The same thing summed the slow and obvious way.  An even spread hands back one in every
        // direction, so the shape drops out and what is left is the two trips through the fog.
        double expected = 0;
        const double step = 0.0005;

        for (double along = step / 2; along < 400; along += step)
        {
            double toTheLamp = Math.Abs(along - 5);

            expected += Math.Exp(-scattering * along) * scattering *
                        Math.Exp(-scattering * toTheLamp) * step;
        }

        Assert.AreEqual(expected, seen.Red, 5e-4,
            $"the gathered light came to {seen.Red}, where the sum says {expected}");
    }

    [TestMethod]
    public void TestMoreSamplesFindTheSameAnswer()
    {
        // The estimate leans on none of its own arrangements: asking in sixteen places and asking in
        // five hundred must find the same light, or the count would be a knob that changes the picture
        // rather than one that settles it.
        Color few = GatheredWith(16);
        Color many = GatheredWith(500);

        Assert.AreEqual(many.Red, few.Red, many.Red * 0.1,
            $"sixteen places gave {few.Red} where five hundred gave {many.Red}");

        // And asking twice gives the same answer twice, however the work was divided up.
        Assert.IsTrue(GatheredWith(16).Matches(few));
    }

    /// <summary>
    /// Looks through a lit fog with the given number of sampling places, and hands back what the eye
    /// gets.
    /// </summary>
    private static Color GatheredWith(int samples)
    {
        Scene scene = new ()
        {
            Background = new SolidPigment(Colors.Black),
            Environment = new SceneEnvironment
            {
                Medium = new Medium
                {
                    Scattering = new Color(0.25, 0.25, 0.25),
                    Anisotropy = 0.4,
                    Samples = samples
                }
            }
        };

        scene.Lights.Add(new PointLight { Location = new Point(2, 1, 0), Color = Colors.White });

        return scene.GetColorFor(new Ray(new Point(0, 0, -5), Directions.In), 1);
    }

    [TestMethod]
    public void TestAFogWithNoLampGathersNothing()
    {
        // Scattering only ever hands on light that came from somewhere, so with nothing shining there
        // is nothing to hand on -- and the medium is then exactly as cheap as one that cannot scatter.
        Scene scene = new ()
        {
            Background = new SolidPigment(Colors.Black),
            Environment = new SceneEnvironment
            {
                Medium = new Medium { Scattering = new Color(0.5, 0.5, 0.5) }
            }
        };

        Assert.IsTrue(Colors.Black.Matches(
            scene.GetColorFor(new Ray(new Point(0, 0, -5), Directions.In), 1)));
    }

    [TestMethod]
    public void TestAShapeSaysHowMuchOfTheStuffIsWhere()
    {
        Medium even = new () { Absorption = new Color(1, 1, 1) };

        Assert.IsFalse(even.HasShape);
        Assert.AreEqual(1, even.DensityAt(Point.Zero));

        // The plain density scales whatever the shape says, so one number thins the whole of it.
        Medium shaped = new ()
        {
            Absorption = new Color(1, 1, 1),
            Density = 0.5,
            DensityField = FieldFunction.Compile(new FieldConstant(3))
        };

        Assert.IsTrue(shaped.HasShape);
        Assert.AreEqual(1.5, shaped.DensityAt(Point.Zero), 1e-12);

        // A shape that would go negative is empty there rather than negative: a density below nothing
        // would have a ray gaining light for crossing the stuff.
        Medium negative = new ()
        {
            Absorption = new Color(1, 1, 1),
            DensityField = FieldFunction.Compile(new FieldConstant(-2))
        };

        Assert.AreEqual(0, negative.DensityAt(Point.Zero));
    }

    [TestMethod]
    public void TestAPatternMayShapeTheDensityToo()
    {
        // The same job as a function, said the other way.  A checker is the plainest thing to hold it
        // to, since where it is on and where it is off can be worked out by hand.
        Medium blocks = new ()
        {
            Absorption = new Color(1, 1, 1),
            Density = 0.5,
            DensityPattern = new DensityShape { Pattern = new CheckerPattern() }
        };

        Assert.IsTrue(blocks.HasShape, "a pattern is a shape, so the crossing must be marched");
        Assert.AreEqual(0, blocks.DensityAt(Point.Zero), "the checker is off at the origin");
        Assert.AreEqual(0.5, blocks.DensityAt(new Point(1.5, 0.5, 0.5)), 1e-12,
            "and on in the next block along, with the medium's own density scaling it");
    }

    [TestMethod]
    public void TestTheTransformPlacesThePattern()
    {
        // Without this the feature would be nearly useless: a pattern sits at the scale of the space
        // it is written in, and the things media fill are a couple of units across, so most of the
        // library would give one block and no more.  The same point, the same pattern, a different
        // footing, and so a different answer.
        Point point = new (1.5, 0.5, 0.5);
        Medium asWritten = new ()
        {
            Absorption = new Color(1, 1, 1),
            DensityPattern = new DensityShape { Pattern = new CheckerPattern() }
        };
        Medium spreadWider = new ()
        {
            Absorption = new Color(1, 1, 1),
            DensityPattern = new DensityShape
            {
                Pattern = new CheckerPattern(), Transform = Transforms.Scale(2)
            }
        };

        Assert.AreEqual(1, asWritten.DensityAt(point));
        Assert.AreEqual(0, spreadWider.DensityAt(point),
            "spread to twice its size, that point falls in the block before");
    }

    [TestMethod]
    public void TestAPatternBuiltForAColorMapIsSpreadBackAcrossTheRange()
    {
        // A pattern built to choose between six pigments hands back a whole number naming which one,
        // not a fraction, so read straight it would quietly mean six times the density.  Every pattern
        // in the library has to land inside the same range to be usable here.
        DensityShape sixWays = new () { Pattern = new TriangularPattern() };
        List<double> seen = [];

        for (int x = 0; x < 12; x++)
        {
            for (int z = 0; z < 12; z++)
            {
                double value = sixWays.ValueAt(new Point(x * 0.31, 0, z * 0.29));

                Assert.IsTrue(value is >= 0 and <= 1,
                    $"a six-way pattern gave {value}, which is outside the range");

                seen.Add(value);
            }
        }

        Assert.IsTrue(seen.Distinct().Count() > 2,
            "the bands should still be told apart after being spread");

        // A two-way pattern is spread by one, so its "on" stays all the way on rather than being
        // halved -- the spreading must not cost a checker its contrast.
        DensityShape twoWays = new () { Pattern = new CheckerPattern() };

        Assert.AreEqual(1, twoWays.ValueAt(new Point(1.5, 0.5, 0.5)));
    }

    [TestMethod]
    public void TestWalkingAnEvenShapeFindsWhatTheExactAnswerSays()
    {
        // The one test that holds the walk to something known.  A shape that is the same everywhere is
        // still walked -- the renderer cannot know the function is constant -- so it must arrive at
        // what the closed form gives for that same even density.  If the walk is wrong in its
        // bookkeeping, this is where it shows, because the right answer is available in one line.
        Color exact = LookedThroughABallOf(null);
        Color walked = LookedThroughABallOf(FieldFunction.Compile(FieldConstant.One));

        Assert.AreEqual(exact.Red, walked.Red, exact.Red * 0.02,
            $"the walk gave {walked.Red} where the exact answer is {exact.Red}");
        Assert.AreEqual(exact.Green, walked.Green, exact.Green * 0.02);
        Assert.AreEqual(exact.Blue, walked.Blue, exact.Blue * 0.02);
    }

    [TestMethod]
    public void TestFinerStepsFindTheAnswerMoreNearly()
    {
        // A lamp's light is asked for at one place in each step, so what the walk finds of it approaches the
        // exact answer as the steps get finer rather than being right at any particular count.  Its error must
        // therefore fall.
        Color exact = LookedThroughABallOf(null);
        double coarse = Math.Abs(LookedThroughABallOf(
            FieldFunction.Compile(FieldConstant.One), 8).Red - exact.Red);
        double fine = Math.Abs(LookedThroughABallOf(
            FieldFunction.Compile(FieldConstant.One), 256).Red - exact.Red);

        Assert.IsTrue(fine < coarse,
            $"finer steps were no better: {fine} against {coarse}");
    }

    /// <summary>
    /// What a medium takes out and gives off is written down for each step of a walk, not only for a whole
    /// crossing, so a density that is the same everywhere is answered exactly in however few steps, one among
    /// them, band by band, and in whatever bands the render carries light in.  Until 2026-12-26 a step's light
    /// was dimmed by what lay nearer than the step but not by the step itself, and this ball, at its thickest
    /// and in three steps, showed four times the light it should in the color it stops soonest.
    /// </summary>
    [TestMethod]
    public void TestAnEvenShapeIsAnsweredExactlyInHoweverFewSteps()
    {
        FieldFunction everywhere = FieldFunction.Compile(FieldConstant.One);
        Ray ray = new (new Point(0, 0, -5), Directions.In);

        foreach (double thickness in new[] { 0, 1e-7, 1e-4, 0.01, 0.3, 3 })
        {
            Scene exact = Glowing(null, 16);
            Color right = exact.GetColorFor(ray, 5);
            BandSpectrum rightInBands = exact.GetColorFor<BandSpectrum>(ray, 5);

            foreach (int steps in new[] { 1, 3, 16 })
            {
                Scene walked = Glowing(everywhere, steps);
                Color seen = walked.GetColorFor(ray, 5);
                BandSpectrum seenInBands = walked.GetColorFor<BandSpectrum>(ray, 5);
                string which = $"{thickness} thick in {steps} steps: {seen}, not {right}";

                Assert.AreEqual(right.Red, seen.Red, 1e-11 * right.Red, which);
                Assert.AreEqual(right.Green, seen.Green, 1e-11 * right.Green, which);
                Assert.AreEqual(right.Blue, seen.Blue, 1e-11 * right.Blue, which);
                Assert.AreEqual(right.Alpha, seen.Alpha, 1e-11, which);

                for (int band = 0; band < BandSpectrum.Count; band++)
                    Assert.AreEqual(rightInBands[band], seenInBands[band], 1e-11 * rightInBands[band], which);
            }

            continue;

            Scene Glowing(FieldFunction shape, int samples) => SceneOf(new Sphere
            {
                Material = new Material
                {
                    Pigment = new SolidPigment(Colors.White), Ambient = 0, Diffuse = 0, Specular = 0,
                    Transparency = 1,
                    Interior = new Interior
                    {
                        Medium = new Medium
                        {
                            // One color of it is stopped twice as soon as another, and one not at all.
                            Absorption = new Color(thickness, 2 * thickness, 0),
                            Emission = new Color(0.2, 0.15, 0.1),
                            DensityField = shape, Samples = samples
                        }
                    }
                }
            }, new Point(0, 0, -20), new Color(0.3, 0.6, 0.9));
        }
    }

    /// <summary>
    /// A thick glow of a density that varies is no brighter for being walked in few steps: a lumpy ball, too thick
    /// to see across, gives the same light over the whole of it in sixteen steps as in five hundred.  Until
    /// 2026-12-26 it gave twice as much in sixteen.
    /// </summary>
    [TestMethod]
    public void TestAThickGlowIsNoBrighterInFewSteps()
    {
        double few = Lumpy(16), many = Lumpy(500);

        Assert.IsGreaterThan(0.01, many, "the ball should glow");
        Assert.AreEqual(many, few, many * 0.01);

        return;

        static double Lumpy(int steps) => LookedAtABallOf(
            "emission 10  absorption 40  density function { max(0, 1.6 * (noise(4 * x, 4 * y, 4 * z) - 0.25)) }", steps);
    }

    /// <summary>
    /// A thick cloud lit from in front is as bright walked in eight steps as answered without walking.  What a lamp
    /// sends a place falls away with how deep it stands, and most of the light leaving a thick step comes from its
    /// near end, so that is where the lamp is asked about: asked about anywhere in the step alike, the cloud came
    /// out 30% too dark, and before the step's own dimming was counted at all, 74% too bright.
    /// </summary>
    [TestMethod]
    public void TestAThickCloudIsLitAlikeWalkedOrNot()
    {
        const string cloud = "scattering 14  absorption 0.4  ";

        double exact = LookedAtABallOf(cloud, 64);
        double walked = LookedAtABallOf(cloud + "density function { 1 }", 8);

        Assert.IsGreaterThan(0.01, exact, "the cloud should be lit");
        Assert.AreEqual(exact, walked, exact * 0.04);
    }

    /// <summary>
    /// A path followed back through a medium turns as deep in it as its stuff says, and in one that is alike
    /// throughout that is the same depth walked or not.  Put always at the middle of the step it fell in, a turn
    /// in thick stuff came deeper than it should, and light turned more than once came out 2% dim however many
    /// steps the eye's own ray was walked in.
    /// </summary>
    [TestMethod]
    public void TestAPathTurnsAsDeepAsTheStuffSays()
    {
        Sphere ball = new ();
        Medium even = new () { Scattering = new Color(14, 14, 14) };
        Medium walked = new ()
        {
            Scattering = new Color(14, 14, 14), DensityField = FieldFunction.Compile(FieldConstant.One)
        };

        ball.PrepareForRendering();

        // A share of 0.999 is stopped half a unit in; past two units, where the ball ends, only one so near all
        // of the light that the path should have gone out the far side.
        foreach (double fraction in new[] { 0, 0.001, 0.3, 0.6, 0.9, 0.999, 1 - 1e-14 })
        {
            double deep = Turned(even, fraction);

            Assert.AreEqual(deep, Turned(walked, fraction), 1e-9, $"{fraction} of the way");
            Assert.AreEqual(fraction > 0.9999, double.IsNaN(deep), $"{fraction} of the way");
        }

        return;

        double Turned(Medium medium, double fraction) => Scene.TurnedAgainAfter(
            medium, ball, default, new Point(0, 0, -1), Directions.In, fraction, 0, []);
    }

    // The brightness of a ball of the given stuff, seen by itself and lit by one lamp off to the eye's side.
    private static double LookedAtABallOf(string stuff, int steps) => TestVolumeLight.BrightnessOf(
        "context { width 72  height 72  angles are degrees  no gamma  color depth 16  scale ambient by 0\n" +
        $"  medium samples {steps} }}\nbackground Black\n" +
        "camera { location [0, 0, -5]  look at [0, 0, 0]  field of view 22 }\n" +
        "point light { location [-4, 5, -4] }\n" +
        "sphere { material { pigment [1, 1, 1, 0]  ambient 0  diffuse 0  specular 0\n" +
        $"  interior {{ ior 1  medium {{ {stuff} }} }} }} }}\n");

    /// <summary>
    /// Looks through a glass ball filled with a lit, glowing medium of the given shape, and hands back
    /// what the eye gets.  A shape of <c>null</c> is an even density, which is answered exactly rather
    /// than walked.
    /// </summary>
    private static Color LookedThroughABallOf(FieldFunction shape, int samples = 64)
    {
        Sphere ball = new ()
        {
            Material = new Material
            {
                Pigment = new SolidPigment(Colors.White),
                Ambient = 0,
                Diffuse = 0,
                Specular = 0,
                Transparency = 1,
                Interior = new Interior
                {
                    Medium = new Medium
                    {
                        Absorption = new Color(0.3, 0.4, 0.5),
                        Emission = new Color(0.2, 0.15, 0.1),
                        Scattering = new Color(0.4, 0.4, 0.4),
                        DensityField = shape,
                        Samples = samples
                    }
                }
            }
        };
        Scene scene = new () { Background = new SolidPigment(Colors.Black) };

        ball.PrepareForRendering();
        scene.Surfaces.Add(ball);
        scene.Lights.Add(new PointLight { Location = new Point(3, 3, -3), Color = Colors.White });

        return scene.GetColorFor(new Ray(new Point(0, 0, -5), Directions.In), 5);
    }

    [TestMethod]
    public void TestNoBouncesIsExactlyWhatItAlwaysWas()
    {
        // The anchor for the whole of this.  Following no further turns must leave the arithmetic
        // untouched rather than nearly untouched: it is what lets every picture drawn before multiple
        // scattering existed stand unchanged, and what makes the added light plainly the added light.
        Color without = InsideALitCloud(0);

        Assert.IsTrue(without.Matches(InsideALitCloud(0)), "and it must not wander between renders");

        Color with = InsideALitCloud(3);

        Assert.IsFalse(with.Matches(without), "three turns should plainly add light");
    }

    [TestMethod]
    public void TestFollowingThePathFurtherFindsMoreLight()
    {
        // Each turn can only add: light that was turned twice is light that was previously thrown away
        // rather than light taken from somewhere else.  And each turn adds less than the one before,
        // by the share the medium swallows, so the total settles rather than running away.
        double[] found =
        [
            InsideALitCloud(0).Red, InsideALitCloud(1).Red, InsideALitCloud(2).Red,
            InsideALitCloud(4).Red, InsideALitCloud(8).Red
        ];

        for (int index = 1; index < found.Length; index++)
        {
            Assert.IsTrue(found[index] > found[index - 1],
                $"{found[index]} after more turns, against {found[index - 1]} before");
        }

        // What the last four turns added, against what the first one did.  A medium that swallows some
        // of what it stops cannot keep adding at the same rate, so the tail must be the smaller.
        double first = found[1] - found[0];
        double tail = found[4] - found[3];

        Assert.IsTrue(tail < first,
            $"the tail of it added {tail}, where the first turn added {first}");
    }

    [TestMethod]
    public void TestWhatEachTurnIsWorthIsWhatTheMediumPassesOn()
    {
        // The share of stopped light that carried on rather than being swallowed.  It falls out of the
        // coefficients alone: how much stuff is there scales what is stopped and what is passed on
        // alike, so it cancels, and a place in a thin part of a cloud passes on the same share as a
        // place in a thick part.
        Medium medium = new ()
        {
            Absorption = new Color(0.25, 0, 1), Scattering = new Color(0.75, 1, 1)
        };

        Assert.AreEqual(0.75, medium.Albedo.Red, 1e-12);
        Assert.AreEqual(1, medium.Albedo.Green, 1e-12, "nothing absorbed means nothing lost");
        Assert.AreEqual(0.5, medium.Albedo.Blue, 1e-12);

        // A medium that stops nothing at all passes nothing on, rather than dividing by nothing.
        Assert.AreEqual(0, new Medium().Albedo.Red);
    }

    [TestMethod]
    public void TestThePickedDirectionsFollowTheShape()
    {
        // The directions a path is followed back along are picked in proportion to the shape, which is
        // what lets each one be counted at its face value.  Drawn many times, then, they must pile up
        // the way the shape says: mostly forward for a medium that carries light on, mostly backward
        // for one that sends it back.
        Vector heading = new (0, 0, 1);
        Medium forward = new () { Scattering = new Color(1, 1, 1), Anisotropy = 0.7 };
        Medium backward = new () { Scattering = new Color(1, 1, 1), Anisotropy = -0.7 };
        Medium evenly = new () { Scattering = new Color(1, 1, 1) };

        Assert.AreEqual(0.7, AverageCosineOf(forward, heading), 0.02);
        Assert.AreEqual(-0.7, AverageCosineOf(backward, heading), 0.02);
        Assert.AreEqual(0, AverageCosineOf(evenly, heading), 0.02);

        // Rayleigh's is even-handed between forward and back, however lopsided it is toward both.
        Assert.AreEqual(0, AverageCosineOf(
            new Medium { Scattering = new Color(1, 1, 1), PhaseFunction = PhaseFunction.Rayleigh },
            heading), 0.02);
    }

    /// <summary>
    /// Averages the cosine of the angle turned through over many picked directions, which for a shape
    /// picked in proportion to itself is the anisotropy it was built with.
    /// </summary>
    private static double AverageCosineOf(Medium medium, Vector heading, int draws = 20_000)
    {
        double total = 0;

        for (int index = 0; index < draws; index++)
        {
            // Evenly spread draws rather than random ones, since what is being checked is the shape
            // rather than any particular run of numbers.
            Vector picked = medium.SampleDirectionAround(
                heading, (index + 0.5) / draws, index * 0.618033988749895 % 1);

            total += picked.Dot(heading);
        }

        return total / draws;
    }

    /// <summary>
    /// Looks into a lit ball of scattering stuff, following the given number of further turns, and
    /// hands back what the eye gets.
    /// </summary>
    private static Color InsideALitCloud(int bounces)
    {
        Sphere ball = new ()
        {
            Material = new Material
            {
                Pigment = new SolidPigment(Colors.White),
                Ambient = 0,
                Diffuse = 0,
                Specular = 0,
                Transparency = 1,
                Interior = new Interior
                {
                    Medium = new Medium
                    {
                        Scattering = new Color(2.5, 2.5, 2.5),
                        Absorption = new Color(0.1, 0.1, 0.1),
                        Samples = 24,
                        Bounces = bounces
                    }
                }
            }
        };
        Scene scene = new () { Background = new SolidPigment(Colors.Black) };

        ball.PrepareForRendering();
        scene.Surfaces.Add(ball);
        scene.Lights.Add(new PointLight { Location = new Point(-4, 2, -3), Color = Colors.White });

        return scene.GetColorFor(new Ray(new Point(0, 0, -5), Directions.In), 5);
    }

    /// <summary>
    /// What stands inside a glowing shell is seen through the glow in front of it, and dimmed by what
    /// fills the shell on both its ways: the eye's, and the light's.
    /// </summary>
    [TestMethod]
    public void TestWhatStandsInsideAMediumIsSeenAndLitThroughIt()
    {
        // A black box whose front face is a quarter in from the middle of a glowing ball of radius one:
        // the eye's ray crosses one and a quarter of the glow before it meets the box, and sees that
        // much of it, as it would with no box there.
        Color glow = new (0.5, 0.5, 0.5);
        Scene glowing = InAShell(new Medium { Emission = glow }, Colors.Black, 0);

        Color glowSeen = glowing.GetColorFor(new Ray(new Point(0, 0, -5), Directions.In));

        Assert.AreEqual(0.5 * 1.25, glowSeen.Red, 1e-5, $"saw {glowSeen}");

        // A white box, lit from straight behind the eye, inside a ball that only absorbs: the light
        // crosses one and a quarter of it to reach the box, and what the box sends back crosses the same
        // again to reach the eye.
        Medium absorbing = new () { Absorption = new Color(0.5, 0.5, 0.5) };
        Color seen = InAShell(absorbing, Colors.White, 1).GetColorFor(new Ray(new Point(0, 0, -5), Directions.In));
        Color bare = InAShell(null, Colors.White, 1).GetColorFor(new Ray(new Point(0, 0, -5), Directions.In));

        Assert.IsTrue(bare.Red > 0.1, $"the bare box came out {bare}");
        Assert.AreEqual(Math.Exp(-0.5 * 1.25 * 2), seen.Red / bare.Red, 1e-5, $"seen {seen} bare {bare}");
    }

    /// <summary>
    /// What stands inside tinted glass is seen through the glass in front of it, faded by as much of it
    /// as lies between.
    /// </summary>
    [TestMethod]
    public void TestWhatStandsInsideTintedGlassIsSeenThroughIt()
    {
        Interior tinted = new () { Clarity = 2 };
        Scene scene = InAShell(null, Colors.White, 1, tinted);
        Color seen = scene.GetColorFor(new Ray(new Point(0, 0, -5), Directions.In));
        Color bare = InAShell(null, Colors.White, 1).GetColorFor(new Ray(new Point(0, 0, -5), Directions.In));

        Assert.AreEqual(tinted.GetFadeOver(1.25), seen.Red / bare.Red, 1e-5, $"seen {seen} bare {bare}");
        Assert.IsTrue(tinted.GetFadeOver(1.25) < 0.9, "the glass faded too little to tell");
    }

    /// <summary>
    /// What stands inside a medium is lit through it wherever the two are put, and however: in a group
    /// that is moved, in one that is also scaled, and through an instance, the white box in the
    /// absorbing ball is lit as it is standing at the middle of the world.  Until 2026-10-19 the light's
    /// way out of the ball was looked for where the ball would be had its group never moved, missed it,
    /// and arrived undimmed.
    /// </summary>
    [TestMethod]
    public void TestWhatStandsInsideAMediumIsLitThroughItWhereverItIsPut()
    {
        Medium absorbing = new () { Absorption = new Color(0.5, 0.5, 0.5) };
        Matrix moved = Transforms.Translate(1.5, -0.5, 2);
        Ray eye = new (new Point(0, 0, -5), Directions.In);
        Ray movedEye = new (moved * eye.Origin, Directions.In);
        double atTheMiddle = InAShell(absorbing, Colors.White, 1).GetColorFor(eye).Red;

        double Seen(Func<Surface, Surface, Surface> placing, Matrix inside)
        {
            (Sphere ball, Cube box) = ShellWith(absorbing, Colors.White, 1);

            ball.Transform = inside;
            box.Transform = inside * box.Transform;

            return SceneOf(placing(ball, box), moved * new Point(0, 0, -20)).GetColorFor(movedEye).Red;
        }

        double grouped = Seen((ball, box) => new Group { Transform = moved }.Add(ball).Add(box), Matrix.Identity);
        double scaled = Seen(
            (ball, box) => new Group { Transform = moved * Transforms.Scale(2) }.Add(ball).Add(box),
            Transforms.Scale(0.5));
        double shared = Seen(
            (ball, box) => new Instance { Prototype = new Group().Add(ball).Add(box), Transform = moved },
            Matrix.Identity);

        Assert.AreEqual(Math.Exp(-0.5 * 1.25 * 2), atTheMiddle / BareBox(), 1e-5, "at the middle");
        Assert.AreEqual(atTheMiddle, grouped, 1e-9, "in a moved group");
        Assert.AreEqual(atTheMiddle, scaled, 1e-9, "in a moved and scaled group");
        Assert.AreEqual(atTheMiddle, shared, 1e-9, "through an instance");

        static double BareBox() => InAShell(null, Colors.White, 1).GetColorFor(
            new Ray(new Point(0, 0, -5), Directions.In)).Red;
    }

    /// <summary>
    /// A shell that casts no shadow veils none of the light reaching what stands inside it, as it veils none of the
    /// light reaching what stands outside it -- whether the shell says so or an instance it stands in does.  What the
    /// box sends back is still seen through the medium; only the light's way in is whole.  Until 2026-10-30 the light
    /// was charged for the medium inside the shell and for none of it outside, so ground running under a glow's shell
    /// came out darker inside it than out, with an edge where the shell met the ground.
    /// </summary>
    [TestMethod]
    public void TestAShellThatCastsNoShadowVeilsNoLightReachingWhatStandsInsideIt()
    {
        Medium absorbing = new () { Absorption = new Color(0.5, 0.5, 0.5) };
        Ray eye = new (new Point(0, 0, -5), Directions.In);
        Point lamp = new (0, 0, -20);
        double bare = InAShell(null, Colors.White, 1).GetColorFor(eye).Red;

        (Sphere ball, Cube box) = ShellWith(absorbing, Colors.White, 1);
        ball.NoShadow = true;

        double unshadowed = SceneOf(new Group().Add(ball).Add(box), lamp).GetColorFor(eye).Red;

        (Sphere sharedBall, Cube sharedBox) = ShellWith(absorbing, Colors.White, 1);

        double shared = SceneOf(
            new Instance { Prototype = new Group().Add(sharedBall).Add(sharedBox), NoShadow = true },
            lamp).GetColorFor(eye).Red;

        Assert.AreEqual(Math.Exp(-0.5 * 1.25), unshadowed / bare, 1e-5, "a shell that casts no shadow");
        Assert.AreEqual(Math.Exp(-0.5 * 1.25), shared / bare, 1e-5, "in an instance that casts none");
    }

    /// <summary>
    /// A lit cloud is the same wherever it is put, and however: outright, in a group that is moved, in one
    /// that is also scaled, and through an instance.  The cloud turns light again and again and is thicker
    /// in some places than others, so each of its turns asks where its edge lies and how much of it stands
    /// between it and the lamp -- all of which, until 2026-10-19, was asked of the ball as if its group had
    /// never moved, and through an instance where its stuff would be had the instance not been moved.
    /// </summary>
    [TestMethod]
    public void TestALitCloudIsTheSameWhereverItIsPut()
    {
        Matrix moved = Transforms.Translate(1.5, -0.5, 2);
        Matrix sized = Transforms.Scale(1.4);

        // Through the cloud off its middle, clear of the planes its checkered stuff changes at.
        Color Seen(Surface placed) => SceneOf(placed, new Point(-4, 2, -3)).GetColorFor(
            new Ray(new Point(1.5 + 0.42, -0.5 + 0.28, -5), Directions.In), 5);

        Color outright = Seen(Cloud(moved * sized));
        Color grouped = Seen(new Group { Transform = moved }.Add(Cloud(sized)));
        Color scaled = Seen(new Group { Transform = moved * Transforms.Scale(2) }.Add(Cloud(Transforms.Scale(0.7))));
        Color shared = Seen(new Instance { Prototype = Cloud(sized), Transform = moved });

        Assert.IsGreaterThan(0.02, outright.Red, $"the cloud came out {outright}");
        Assert.AreEqual(outright.Red, grouped.Red, 1e-6 * outright.Red, "in a moved group");
        Assert.AreEqual(outright.Red, scaled.Red, 1e-6 * outright.Red, "in a moved and scaled group");
        Assert.AreEqual(outright.Red, shared.Red, 1e-6 * outright.Red, "through an instance");

        static Sphere Cloud(Matrix transform) => new ()
        {
            Material = new Material
            {
                Pigment = new SolidPigment(Colors.White), Ambient = 0, Diffuse = 0, Specular = 0,
                Transparency = 1,
                Interior = new Interior
                {
                    Medium = new Medium
                    {
                        Scattering = new Color(1.5, 1.5, 1.5),
                        Absorption = new Color(0.1, 0.1, 0.1),
                        DensityPattern = new DensityShape { Pattern = new CheckerPattern() },
                        Samples = 24,
                        Bounces = 2
                    }
                }
            },
            Transform = transform
        };
    }

    /// <summary>
    /// This method builds a scene of one thing, placed as it is and lit by a white lamp, on black or before the
    /// color given.
    /// </summary>
    private static Scene SceneOf(Surface placed, Point lamp, Color behind = null)
    {
        Scene scene = new () { Background = new SolidPigment(behind ?? Colors.Black) };

        placed.PrepareForRendering();
        scene.Surfaces.Add(placed);
        scene.Lights.Add(new PointLight { Location = lamp, Color = Colors.White });

        return scene;
    }

    /// <summary>
    /// This method builds a scene of a clear ball of radius one, filled as given, with a box inside it
    /// whose front face stands a quarter in from the ball's middle, colored as given and lit by a lamp
    /// straight behind the eye.
    /// </summary>
    private static Scene InAShell(Medium medium, Color box, double diffuse, Interior interior = null)
    {
        (Sphere ball, Cube cube) = ShellWith(medium, box, diffuse, interior);
        Scene scene = new () { Background = new SolidPigment(Colors.Black) };

        ball.PrepareForRendering();
        cube.PrepareForRendering();
        scene.Surfaces.Add(ball);
        scene.Surfaces.Add(cube);
        scene.Lights.Add(new PointLight { Location = new Point(0, 0, -20), Color = Colors.White });

        return scene;
    }

    /// <summary>
    /// This method builds the clear ball and the box inside it that <see cref="InAShell"/> sets in a scene.
    /// </summary>
    private static (Sphere Ball, Cube Box) ShellWith(
        Medium medium, Color box, double diffuse, Interior interior = null)
    {
        interior ??= new Interior();
        interior.Medium = medium;

        Sphere ball = new ()
        {
            Material = new Material
            {
                Pigment = new SolidPigment(Colors.White), Ambient = 0, Diffuse = 0, Specular = 0,
                Transparency = 1, Interior = interior
            }
        };
        Cube cube = new ()
        {
            Material = new Material
            {
                Pigment = new SolidPigment(box), Ambient = 0, Diffuse = diffuse, Specular = 0
            },
            Transform = Transforms.Translate(0, 0, 0.5) * Transforms.Scale(0.25)
        };

        return (ball, cube);
    }

    [TestMethod]
    public void TestAMediumWithNothingToSayChangesNothing()
    {
        Color color = new (0.3, 0.6, 0.9, 0.5);

        Assert.IsTrue(color.Matches(new Medium().ApplyOver(color, 10)));
        Assert.IsTrue(color.Matches(
            new Medium { Absorption = new Color(1, 1, 1), Density = 0 }.ApplyOver(color, 10)));

        // Nor does any medium have anything to say about a crossing of no length at all.
        Assert.IsTrue(color.Matches(
            new Medium { Absorption = new Color(1, 1, 1) }.ApplyOver(color, 0)));
    }

    [TestMethod]
    public void TestAMediumCoversWhatItHides()
    {
        // A fog is a thing that is there, so it stands in front of whatever is behind it -- which
        // for an image rendered over nothing at all means the pixels it fills come out opaque
        // rather than empty.
        Medium medium = new () { Absorption = new Color(0.5, 0.5, 0.5) };
        Color overNothing = medium.ApplyOver(Colors.Transparent, 20);

        Assert.IsTrue(overNothing.Alpha > 0.99, $"the fog covered only {overNothing.Alpha}");

        // A thin one covers only a little.
        Color barely = medium.ApplyOver(Colors.Transparent, 0.01);

        Assert.IsTrue(barely.Alpha < 0.01, $"a whisper of fog covered {barely.Alpha}");
    }

    [TestMethod]
    public void TestAMediumKnowsWhetherItNeedsAFarSide()
    {
        // Light given off where none is absorbed has nothing to settle it, so over an endless span
        // such a medium is infinitely bright.  It is only a fair description of something bounded.
        Assert.IsFalse(new Medium().MustBeBounded);
        Assert.IsFalse(new Medium
        {
            Absorption = new Color(0.1, 0.1, 0.1), Emission = new Color(0.1, 0.1, 0.1)
        }.MustBeBounded);
        Assert.IsTrue(new Medium { Emission = new Color(0.1, 0.1, 0.1) }.MustBeBounded);

        // One color is enough to want a far side, since the others cannot make up for it.
        Assert.IsTrue(new Medium
        {
            Absorption = new Color(0.1, 0.1, 0), Emission = new Color(0.1, 0.1, 0.1)
        }.MustBeBounded);
    }

    /// <summary>
    /// A medium's light read by its density is read at the value its shape has, before the density that scales it, so
    /// thinning the medium with one number leaves its colors alone.  Past the map's top, its last color -- not wrapped
    /// round to its first, as a pigment map's values are -- and where the shape would go below nothing, its first.
    /// Given the density the march already worked out, the answer is the same without the shape being asked again.
    /// </summary>
    [TestMethod]
    public void TestAMediumsLightMayBeReadByItsDensity()
    {
        static Medium Of(double shape, double density)
        {
            PigmentSet map = new ();

            map.AddEntry(new SolidPigment(new Color(1, 0, 0)), 0);
            map.AddEntry(new SolidPigment(new Color(0, 0, 1)), 1);

            return new Medium
            {
                Absorption = new Color(1, 1, 1), Density = density, EmissionByDensity = map,
                DensityField = FieldFunction.Compile(new FieldConstant(shape))
            };
        }

        static void Near(Color expected, Color actual, string what)
        {
            Assert.AreEqual(expected.Red, actual.Red, 1e-9, what);
            Assert.AreEqual(expected.Green, actual.Green, 1e-9, what);
            Assert.AreEqual(expected.Blue, actual.Blue, 1e-9, what);
        }

        Point here = new (0.1, 0.2, 0.3);

        Near(new Color(0.75, 0, 0.25), Of(0.25, 1).EmissionAt(here), "a quarter of the way along the map");
        Near(Of(0.25, 1).EmissionAt(here), Of(0.25, 0.1).EmissionAt(here), "thinning the medium leaves its colors alone");
        Near(new Color(0, 0, 1), Of(1.7, 1).EmissionAt(here), "past the map's top, its last color");
        Near(new Color(1, 0, 0), Of(-0.5, 1).EmissionAt(here), "a shape below nothing, the first");

        Medium medium = Of(0.6, 2.5);

        Near(medium.EmissionAt(here), medium.EmissionAt<RgbSpectrum>(here, medium.DensityAt(here)).ToColor(),
            "the same with the density already known");
        Assert.IsTrue(medium.HasShape && medium.MustBeBounded is false, "a map read by the density is a shape of light");
    }
}
