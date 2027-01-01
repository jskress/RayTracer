using RayTracer.Basics;
using RayTracer.Core;
using RayTracer.General;
using RayTracer.Graphics;
using RayTracer.ImageIO;
using RayTracer.Options;
using RayTracer.Parser;
using RayTracer.Pigments;
using RayTracer.Renderer;

namespace Tests;

/// <summary>
/// These tests cover how a scene writes a pigment, checked by rendering, since a clause that
/// parses may still build the wrong thing.  What each pattern looks like is covered by
/// <see cref="TestPatterns"/>; these are about the words a scene is allowed to write.
/// </summary>
[TestClass]
public class TestPigmentClauses
{
    private string _directory;

    [TestInitialize]
    public void CreateWorkingDirectory()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"pigment-tests-{Guid.NewGuid():N}");

        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void RemoveWorkingDirectory()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, true);
    }

    /// <summary>
    /// Renders a ball wearing the given pigment, and reports the error that stopped it, if any.
    /// </summary>
    private string ErrorFrom(string pigment)
    {
        return BallWearing(pigment).Error;
    }

    /// <summary>
    /// Renders a ball wearing the given pigment and hands back the picture, or the error that
    /// stopped it.  The ball is lit by its own pigment alone -- all ambient, no diffuse or specular
    /// -- when a size is asked for, so that a color read off the picture is the color the pigment
    /// gave rather than that color shaded.
    /// </summary>
    private (Canvas Image, string Error) BallWearing(string pigment, int size = 8)
    {
        string path = Path.Combine(_directory, "scene.igl");
        string output = Path.Combine(_directory, "out.png");
        string finish = size > 8 ? "  ambient 1  diffuse 0  specular 0" : "";

        File.WriteAllText(path,
            "context { no gamma }\n" +
            "camera { location [0, 0, -5]  look at [0, 0, 0] }\n" +
            "point light { location [-4, 6, -8] }\n" +
            $"sphere {{ material {{ {pigment}{finish} }} }}");

        StringWriter captured = new ();
        TextWriter was = Console.Out;

        Console.SetOut(captured);

        try
        {
            ImageRenderer renderer = new LanguageParser(path).Parse();

            if (renderer is null)
                return (null, captured.ToString());

            renderer.Render(new RenderOptions
            {
                OutputFileName = output, Width = size, Height = size
            });

            return captured.ToString().Contains("Error")
                ? (null, captured.ToString())
                : (new ImageFile(output).Load()[0], null);
        }
        catch (Exception exception)
        {
            return (null, exception.Message);
        }
        finally
        {
            Console.SetOut(was);
        }
    }

    /// <summary>
    /// Writes a two-color image to the working directory and hands back its name.  The two colors sit
    /// one above the other, since a spherical map runs the image's height from pole to pole: a ball
    /// wearing it is the first color on top and the second below, whichever way it is turned.
    /// </summary>
    private string TwoColorImage(Color above, Color below)
    {
        string name = Path.Combine(_directory, "two-color.png");
        Canvas canvas = new (2, 2);

        canvas.SetColor(above, 0, 0);
        canvas.SetColor(above, 1, 0);
        canvas.SetColor(below, 0, 1);
        canvas.SetColor(below, 1, 1);

        new ImageFile(name).Save(canvas, new RenderContext { ApplyGamma = false });

        return name;
    }

    /// <summary>
    /// Counts how many pixels of the given picture carry the given color, loosely enough to absorb
    /// being written to a file and read back.
    /// </summary>
    private static int PixelsCarrying(Canvas image, Color color)
    {
        int count = 0;

        for (int x = 0; x < image.Width; x++)
        for (int y = 0; y < image.Height; y++)
        {
            Color pixel = image.GetPixel(x, y);

            if (Math.Abs(pixel.Red - color.Red) < 0.02 &&
                Math.Abs(pixel.Green - color.Green) < 0.02 &&
                Math.Abs(pixel.Blue - color.Blue) < 0.02)
                count++;
        }

        return count;
    }

    /// <summary>
    /// This tests that an image may be turned, as any other pigment may, in braces after it -- which a
    /// photograph of the sky needs, to turn its sun round a scene.  A ball wearing a picture red above and
    /// blue below shows blue on top once the picture is turned over.
    /// </summary>
    [TestMethod]
    public void TestAnImageMayBeTurned()
    {
        string image = TwoColorImage(Colors.Red, Colors.Blue);
        (Canvas upright, string uprightError) = BallWearing($"pigment image '{image}' spherical", 24);
        (Canvas turned, string turnedError) = BallWearing($"pigment image '{image}' spherical {{ rotate X 180 }}", 24);

        Assert.IsNull(uprightError, uprightError);
        Assert.IsNull(turnedError, turnedError);

        // Just inside the top of the ball, down the middle of the picture.
        int top = Enumerable.Range(0, upright.Height).First(y => upright.GetPixel(12, y).Alpha > 0.99) + 1;

        Assert.IsGreaterThan(0.9, upright.GetPixel(12, top).Red, $"the upright picture's top: {upright.GetPixel(12, top)}");
        Assert.IsGreaterThan(0.9, turned.GetPixel(12, top).Blue, $"the turned picture's top: {turned.GetPixel(12, top)}");
    }

    /// <summary>
    /// This tests that an image may be given a brightness, alone or beside its transforms, in either
    /// order -- what a photograph of the sky needs to bring its light to the scene's.
    /// </summary>
    [TestMethod]
    public void TestAnImageMayBeBrightened()
    {
        string image = TwoColorImage(Colors.Red, Colors.Blue);
        (Canvas dimmed, string dimmedError) = BallWearing($"pigment image '{image}' spherical {{ brightness 0.5 }}", 24);
        (Canvas both, string bothError) = BallWearing(
            $"pigment image '{image}' spherical {{ rotate X 180  brightness 0.5 }}", 24);
        (Canvas other, string otherError) = BallWearing(
            $"pigment image '{image}' spherical {{ brightness 0.5  rotate X 180 }}", 24);

        (Canvas upright, _) = BallWearing($"pigment image '{image}' spherical", 24);
        (Canvas turned, _) = BallWearing($"pigment image '{image}' spherical {{ rotate X 180 }}", 24);

        Assert.IsNull(dimmedError, dimmedError);
        Assert.IsNull(bothError, bothError);
        Assert.IsNull(otherError, otherError);

        // Just inside the top of the ball, where the picture's first color shows, each dimmed render
        // is half the one at full brightness, to within what an eight-bit file can hold.
        int top = Enumerable.Range(0, dimmed.Height).First(y => dimmed.GetPixel(12, y).Alpha > 0.99) + 1;

        Assert.IsGreaterThan(0.8, upright.GetPixel(12, top).Red, $"the upright picture's top: {upright.GetPixel(12, top)}");
        Assert.AreEqual(upright.GetPixel(12, top).Red / 2, dimmed.GetPixel(12, top).Red, 0.005, "dimmed");
        Assert.AreEqual(turned.GetPixel(12, top).Blue / 2, both.GetPixel(12, top).Blue, 0.005, "turned, then dimmed");
        Assert.AreEqual(turned.GetPixel(12, top).Blue / 2, other.GetPixel(12, top).Blue, 0.005, "dimmed, then turned");
    }

    [TestMethod]
    public void TestAnAgateNeedsNoTurbulence()
    {
        // Turbulence is what gives agate its wandering bands, so a scene nearly always asks for
        // some -- but leaving it off used to take the render down with a null reference rather
        // than simply drawing the unstirred banding.  Marble and wood had always coped.
        Assert.IsNull(ErrorFrom("pigment agate { [0, Red, 1, Blue] }"));
        Assert.IsNull(ErrorFrom("pigment marble { [0, Red, 1, Blue] }"));
        Assert.IsNull(ErrorFrom("pigment wood { [0, Red, 1, Blue] }"));
    }

    /// <summary>
    /// This tests that a brick's sizes may stand on either side of its colors.
    /// <para>
    /// They are read by hand rather than being offered by the pigment's entry clause, so they are
    /// only seen where something looks for them -- and looking only *before* the colors made the
    /// natural order fail with "Expecting a close brace here", an error saying nothing about
    /// `brick size` existing or where it belongs.  The three orders must all be accepted, and must
    /// all give the same picture: accepting them is no use if only one of them takes effect.
    /// </para>
    /// </summary>
    [TestMethod]
    public void TestABricksSizesMayStandEitherSideOfItsColors()
    {
        const string Sizes = "brick size [0.5, 0.2, 0.25]  mortar size 0.06";

        (Canvas before, string beforeError) = BallWearing(
            $"pigment brick {{ {Sizes}  Gray50, Firebrick }}", 24);
        (Canvas after, string afterError) = BallWearing(
            $"pigment brick {{ Gray50, Firebrick  {Sizes} }}", 24);
        (Canvas split, string splitError) = BallWearing(
            "pigment brick { brick size [0.5, 0.2, 0.25]  Gray50, Firebrick  mortar size 0.06 }", 24);

        Assert.IsNull(beforeError, $"sizes before the colors: {beforeError}");
        Assert.IsNull(afterError, $"sizes after the colors: {afterError}");
        Assert.IsNull(splitError, $"sizes either side of the colors: {splitError}");

        for (int y = 0; y < before.Height; y++)
        {
            for (int x = 0; x < before.Width; x++)
            {
                Assert.IsTrue(after.GetPixel(x, y).Matches(before.GetPixel(x, y)),
                    $"sizes after the colors gave a different picture at ({x}, {y})");
                Assert.IsTrue(split.GetPixel(x, y).Matches(before.GetPixel(x, y)),
                    $"sizes either side of the colors gave a different picture at ({x}, {y})");
            }
        }

        // And the sizes must actually be doing something, or the test above would hold just as well
        // with all three of them ignored.
        (Canvas plain, _) = BallWearing("pigment brick { Gray50, Firebrick }", 24);
        bool anyDifferent = false;

        for (int y = 0; y < before.Height && !anyDifferent; y++)
        {
            for (int x = 0; x < before.Width; x++)
            {
                if (!plain.GetPixel(x, y).Matches(before.GetPixel(x, y)))
                {
                    anyDifferent = true;

                    break;
                }
            }
        }

        Assert.IsTrue(anyDifferent, "the sizes changed nothing, so nothing here was really tested");
    }

    [TestMethod]
    public void TestAnImagePigmentMayBeAskedForUncached()
    {
        // "uncached" makes it the first word of the clause, and the pigment parser dispatches on
        // that first word -- so this used to be mistaken for the name of a pattern and rejected
        // with "Unsupported uncached pattern found."
        string image = Path.Combine(_directory, "texture.png");

        // Any real image will do; render a tiny one to point at.
        File.WriteAllText(Path.Combine(_directory, "make.igl"),
            "camera { location [0, 0, -5]  look at [0, 0, 0] }\n" +
            "point light { location [-4, 6, -8] }\n" +
            "sphere { }");
        new LanguageParser(Path.Combine(_directory, "make.igl")).Parse()
            .Render(new RenderOptions { OutputFileName = image, Width = 8, Height = 8 });

        Assert.IsNull(ErrorFrom($"pigment image '{image}'"));
        Assert.IsNull(ErrorFrom($"pigment uncached image '{image}'"));
        Assert.IsNull(ErrorFrom($"pigment uncached image '{image}' spherical"));
    }

    [TestMethod]
    public void TestAPlanarImageMapTilesRatherThanFallingOffTheImage()
    {
        // Left to repeat, a planar map tiles, so a surface reaching to the left of the origin --
        // which a cube at the origin does -- asks for a negative coordinate.  C#'s remainder
        // keeps the sign of its left operand, so that used to index off the front of the image
        // and take the render down.  A second bug sat beside it: "&&" binds tighter than "||",
        // so the Z guard applied whether or not "once" had been asked for.
        string image = Path.Combine(_directory, "texture.png");

        File.WriteAllText(Path.Combine(_directory, "make.igl"),
            "camera { location [0, 0, -5]  look at [0, 0, 0] }\n" +
            "point light { location [-4, 6, -8] }\n" +
            "sphere { material { pigment checker { Red, Blue } } }");
        new LanguageParser(Path.Combine(_directory, "make.igl")).Parse()
            .Render(new RenderOptions { OutputFileName = image, Width = 16, Height = 16 });

        Assert.IsNull(ErrorFrom($"pigment image '{image}' planar"),
            "a tiling planar map must cope with negative coordinates");
        Assert.IsNull(ErrorFrom($"pigment image '{image}' planar once"));
    }

    [TestMethod]
    public void TestAnImagePigmentInsideAnotherPigmentStillLoadsItsImage()
    {
        // A pigment gets its chance to get ready for rendering just before the first ray is fired,
        // and reading an image is what an image pigment does with that chance.  A pigment that holds
        // other pigments used to keep the chance to itself -- unlike a seed, which it passes down --
        // so a nested image pigment never loaded, and the first ray to ask it for a color took the
        // render down with a null reference.  Every kind of pigment that holds another had it.
        Color above = new (0, 1, 0);
        Color below = new (0, 0, 1);
        string image = TwoColorImage(above, below);

        string[] nestings =
        [
            $"pigment checker {{ image '{image}' spherical, color Red }}",
            $"pigment blend {{ image '{image}' spherical, image '{image}' spherical }}",
            $"pigment layer {{ image '{image}' spherical, color Red }}",
            $"pigment mottled {{ noise {{ octaves 1 }} image '{image}' spherical }}"
        ];

        foreach (string nesting in nestings)
        {
            (Canvas picture, string error) = BallWearing(nesting, 60);

            Assert.IsNull(error, $"{nesting}\n{error}");

            // The picture must actually carry what the image says, not merely have been drawn: the
            // colors are the image's own, and the ball is lit by nothing but its pigment, so they
            // arrive unshaded.  "mottled" is the exception -- dimming by noise is the whole point of
            // it -- so there it is enough that the two halves came out differently at all.
            if (nesting.Contains("mottled"))
            {
                HashSet<string> colors = [];

                for (int x = 0; x < picture.Width; x++)
                for (int y = 0; y < picture.Height; y++)
                    colors.Add(picture.GetPixel(x, y).ToString());

                Assert.IsTrue(colors.Count > 2,
                    $"the mottled ball came out in {colors.Count} colors, so the image never showed");

                continue;
            }

            Assert.IsTrue(PixelsCarrying(picture, above) > 0,
                $"{nesting} never showed the top half of its image");
            Assert.IsTrue(PixelsCarrying(picture, below) > 0,
                $"{nesting} never showed the bottom half of its image");
        }
    }

    [TestMethod]
    public void TestASeedInsideAnotherPigmentTakesEffect()
    {
        // The other half of handing a child pigment its chance to get ready: a seed written on the
        // child is applied when it takes that chance.  A pigment does pass its own seed down to its
        // children, but a child that names a seed of its own is saying something nearer, and nothing
        // used to act on it -- two scenes differing only in a nested seed drew the very same picture.
        const string map = "bozo { [0, Red, 1, Blue] }";
        Canvas third = BallWearing($"pigment blend {{ with seed 3 {map}, color Green }}", 60).Image;
        Canvas ninth = BallWearing($"pigment blend {{ with seed 9 {map}, color Green }}", 60).Image;
        int differences = 0;

        Assert.IsNotNull(third);
        Assert.IsNotNull(ninth);

        for (int x = 0; x < third.Width; x++)
        for (int y = 0; y < third.Height; y++)
        {
            if (!third.GetPixel(x, y).Matches(ninth.GetPixel(x, y)))
                differences++;
        }

        Assert.IsTrue(differences > 100,
            $"two seeds should not draw the same picture, and differed in {differences} pixels");

        // And the nearer seed is the one that counts, which is what the guide has always said a seed
        // on a pigment as a whole means: it reaches everything inside that has not been given one of
        // its own.  So what the outer seed says makes no difference here at all.
        Canvas under7 = BallWearing($"pigment with seed 7 blend {{ with seed 3 {map}, color Green }}", 60).Image;
        Canvas under11 = BallWearing($"pigment with seed 11 blend {{ with seed 3 {map}, color Green }}", 60).Image;

        Assert.IsNotNull(under7);
        Assert.IsNotNull(under11);

        for (int x = 0; x < under7.Width; x++)
        for (int y = 0; y < under7.Height; y++)
        {
            Assert.IsTrue(under7.GetPixel(x, y).Matches(under11.GetPixel(x, y)),
                $"the outer seed reached past a seed of its own at {x}, {y}");
            Assert.IsTrue(under7.GetPixel(x, y).Matches(third.GetPixel(x, y)),
                $"an outer seed changed what the inner seed drew at {x}, {y}");
        }
    }

    [TestMethod]
    public void TestADiscretePatternTakesExactlyTheColorsItNeeds()
    {
        // Each of these wants a fixed number of plain colors rather than a color map, and says
        // so when given the wrong count.
        Assert.IsNull(ErrorFrom("pigment checker { Red, Blue }"));
        Assert.IsNull(ErrorFrom("pigment hexagon { Red, Blue, Green }"));
        Assert.IsNull(ErrorFrom("pigment square { Red, Blue, Green, Yellow }"));

        Assert.IsNotNull(ErrorFrom("pigment checker { Red, Blue, Green }"),
            "a checker takes two colors and should refuse a third");
    }

    [TestMethod]
    public void TestAContinuousPatternTakesAColorMap()
    {
        Assert.IsNull(ErrorFrom("pigment granite { [0, Red, 1, Blue] }"));
        Assert.IsNull(ErrorFrom("pigment linear gradient { [0, Red, 1, Blue] }"));

        Assert.IsNotNull(ErrorFrom("pigment granite { Red, Blue }"),
            "a granite is continuous and wants a map rather than two bare colors");
    }

    /// <summary>
    /// This tests that noise given no seed of its own takes the seed of the surface it is read on, each surface its
    /// own, though the pigment is one: a named pigment is one pigment wherever it is named.  Settled onto the pigment
    /// when the scene was, the first surface's seed was every surface's, and a ball seeded 7 wore the noise of the
    /// one seeded 3.
    /// </summary>
    [TestMethod]
    public void TestANamedPigmentTakesEachSurfacesOwnSeed()
    {
        string named = Picture("""
            Stone = pigment granite { [0, [0.2, 0.2, 0.25], 1, [0.9, 0.85, 0.8]]  scale 0.4 }
            sphere { material { pigment Stone  ambient 1  diffuse 0 }  with seed 3  translate X -1.1 }
            sphere { material { pigment Stone  ambient 1  diffuse 0 }  with seed 7  translate X 1.1 }
            """);
        string own = Picture("""
            sphere { material { pigment granite with seed 3 { [0, [0.2, 0.2, 0.25], 1, [0.9, 0.85, 0.8]]  scale 0.4 }
                                ambient 1  diffuse 0 }  translate X -1.1 }
            sphere { material { pigment granite with seed 7 { [0, [0.2, 0.2, 0.25], 1, [0.9, 0.85, 0.8]]  scale 0.4 }
                                ambient 1  diffuse 0 }  translate X 1.1 }
            """);

        Assert.AreEqual(own, named, "a named pigment did not take each surface's own seed");
    }

    /// <summary>
    /// This tests that an image given no map of its own is laid on each surface wearing it by that surface's shape:
    /// flat on a cube, round a sphere.  Settled onto the pigment, the first surface's map was every surface's.
    /// </summary>
    [TestMethod]
    public void TestANamedImageIsLaidOnEachSurfaceByItsOwnShape()
    {
        string image = Path.Combine(_directory, "quarters.png");
        Canvas canvas = new (2, 2);

        canvas.SetColor(Colors.Red, 0, 0);
        canvas.SetColor(Colors.Yellow, 1, 0);
        canvas.SetColor(Colors.Blue, 0, 1);
        canvas.SetColor(Colors.Green, 1, 1);
        new ImageFile(image).Save(canvas, new RenderContext { ApplyGamma = false });

        string named = Picture($$"""
            Picture = pigment image '{{image}}'
            sphere { material { pigment Picture  ambient 1  diffuse 0 }  translate X -1.1 }
            cube { material { pigment Picture  ambient 1  diffuse 0 }  scale 0.7  rotate Y 30  translate X 1.1 }
            """);
        string own = Picture($$"""
            sphere { material { pigment image '{{image}}'  ambient 1  diffuse 0 }  translate X -1.1 }
            cube { material { pigment image '{{image}}'  ambient 1  diffuse 0 }  scale 0.7  rotate Y 30  translate X 1.1 }
            """);

        Assert.AreEqual(own, named, "a named image was not laid on each surface by its own shape");
    }

    /// <summary>
    /// Layers let light through only where every one of them does, so a stack with an opaque layer anywhere in it is
    /// opaque, while an average is clear wherever any of its parts is.  Until 2026-12-28 one clear layer was enough,
    /// and stone drawn as veins over its ground was taken for glass: it mirrored nothing, and could take no coat or
    /// sheen, be no metal and be brushed no way.
    /// </summary>
    [TestMethod]
    public void TestLayersOverAnOpaqueOneLetNoLightThrough()
    {
        SolidPigment clear = new (new Color(1, 1, 1, 0));
        SolidPigment stain = new (new Color(0.4, 0.2, 0.1, 0.6));
        SolidPigment ground = new (new Color(0.5, 0.4, 0.2));

        Assert.IsFalse(Of(true, clear, ground).MayTransmit, "clear over opaque");
        Assert.IsFalse(Of(true, ground, clear).MayTransmit, "opaque over clear");
        Assert.IsFalse(Of(true, clear, stain, ground, stain).MayTransmit, "opaque part of the way down");
        Assert.IsFalse(Of(true, clear, Of(true, stain, ground)).MayTransmit, "opaque in a stack within the stack");
        Assert.IsTrue(Of(true, clear, stain).MayTransmit, "nothing opaque in it");
        Assert.IsTrue(Of(false, clear, ground).MayTransmit, "an average of clear and opaque is half clear");
        Assert.IsFalse(Of(false, ground, ground).MayTransmit, "an average of opaque pigments");

        Assert.AreEqual(1, Of(true, stain, clear, ground).GetColorFor(new Point(0, 0, 0)).Alpha, "its color is opaque");

        Pigment stone = Of(true, clear, ground);

        Assert.IsTrue(new Material { Pigment = stone, Fresnel = true, Reflective = 0.1 }.FresnelApplies);
        Assert.IsTrue(new Material { Pigment = stone, Coat = new Coat() }.CoatApplies);
        Assert.IsTrue(new Material { Pigment = stone, Sheen = new Sheen() }.SheenApplies);
        Assert.IsTrue(new Material { Pigment = stone, Metal = Metal.Named("gold"), Metallic = 1 }.MetalApplies);
        Assert.IsTrue(new Material { Pigment = stone, Roughness = 0.4, Anisotropy = 0.8 }.IsAnisotropic);

        BlendedPigment Of(bool layer, params Pigment[] pigments)
        {
            return new BlendedPigment { Pigments = [..pigments], Layer = layer };
        }
    }

    /// <summary>
    /// A floor painted with a clear layer over its own color is the floor of that color alone, polish and all.
    /// </summary>
    [TestMethod]
    [DataRow("specular 0  fresnel reflective 0.1")]
    [DataRow("specular 0  roughness 0.2")]
    [DataRow("specular 0  coat { }")]
    [DataRow("specular 0  sheen { color [0.8, 0.7, 0.6] }")]
    [DataRow("metal 'gold'  roughness 0.3")]
    public void TestAClearLayerTakesNoPolishOffWhatIsUnderIt(string finish)
    {
        string plain = Floor("color [0.5, 0.4, 0.2]");
        string layered = Floor("layer { color [1, 1, 1, 0], color [0.5, 0.4, 0.2] }");
        string matte = Picture(Body("color [0.5, 0.4, 0.2]", "specular 0"));

        Assert.AreNotEqual(matte, plain, "the finish shows on a plain floor");
        Assert.AreEqual(plain, layered);

        string Floor(string pigment)
        {
            return Picture(Body(pigment, finish));
        }

        string Body(string pigment, string worn)
        {
            return "parallelogram { at [-8, -0.6, -4]  sides [16, 0, 0], [0, 0, 6]\n" +
                   $"    material {{ pigment {pigment}  {worn} }} }}\n" +
                   "parallelogram { at [-8, -0.6, 2]  sides [16, 0, 0], [0, 4, 0]\n" +
                   "    material { pigment linear X stripes { [0.8, 0.1, 0.1], [0.8, 0.8, 0.8] }  specular 0 } }\n";
        }
    }

    /// <summary>
    /// Renders the given scene body, under a fixed camera and light with no gamma, and hands back every pixel as text.
    /// </summary>
    private string Picture(string body)
    {
        string path = Path.Combine(_directory, $"scene-{Guid.NewGuid():N}.igl");
        string output = Path.ChangeExtension(path, ".png");

        File.WriteAllText(path,
            "context { no gamma  width 80  height 40 }\n" +
            "camera { location [0, 0.5, -5]  look at [0, 0, 0]  field of view 50 }\n" +
            "point light { location [-4, 6, -5] }\n" + body);

        ImageRenderer renderer = new LanguageParser(path).Parse();

        Assert.IsNotNull(renderer, "the scene did not parse");

        renderer.Render(new RenderOptions { OutputFileName = output });

        Canvas picture = new ImageFile(output).Load()[0];
        System.Text.StringBuilder pixels = new ();

        for (int y = 0; y < picture.Height; y++)
        for (int x = 0; x < picture.Width; x++)
            pixels.Append(picture.GetPixel(x, y)).Append(';');

        return pixels.ToString();
    }
}
