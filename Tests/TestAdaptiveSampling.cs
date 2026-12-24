using RayTracer.Basics;
using RayTracer.Core;
using RayTracer.General;
using RayTracer.Geometry;
using RayTracer.Graphics;
using RayTracer.Pigments;
using RayTracer.Pixels;

namespace Tests;

/// <summary>
/// These tests cover how a pixel is looked at more closely where it needs it, and above all that looking more
/// closely finds the same light: a rule that weighs a color by what the color is comes out too bright or too dark
/// on light drawn by chance, and by any amount, while still looking like light.
/// </summary>
[TestClass]
public class TestAdaptiveSampling
{
    private const int Size = 200;

    /// <summary>
    /// This class stands in for a scene: every place in the picture has a color worked out from the place alone.
    /// </summary>
    private class StandIn(int depth, double threshold, bool byChance, Func<double, double, double> brightness)
        : AdaptiveSuperSamplingPixelRenderer(null, depth, threshold)
    {
        internal long Looks { get; private set; }

        internal override Look LookAt(
            Scene scene, int x, int y, double centerX, double centerY, double shiftX, double shiftY)
        {
            Looks++;

            double seen = brightness(x + centerX + shiftX, y + centerY + shiftY);

            return new Look(new Color(seen, seen, seen), byChance);
        }

        internal double[] Pixels()
        {
            double[] pixels = new double[Size * Size];

            for (int index = 0; index < pixels.Length; index++)
                pixels[index] = Render(null, index % Size, index / Size).Red;

            return pixels;
        }
    }

    /// <summary>
    /// This method returns a number from nought to one for a place, as good as random from one to the next.
    /// </summary>
    private static double Drawn(double x, double y) => Scene.ShiftFor(new Point(x + 0.123, y + 0.456, 7), 3);

    /// <summary>
    /// This tests that light drawn by chance keeps its brightness however closely it is looked at: light that one
    /// place in twenty finds, twenty times as bright; light no place finds quite alike; and light only a little
    /// grainy.  All three are one on the average.
    /// </summary>
    [TestMethod]
    [DataRow(1, 0.5)]
    [DataRow(2, 0.15)]
    [DataRow(3, 0.1)]
    public void TestGrainyLightKeepsItsBrightness(int depth, double threshold)
    {
        Dictionary<string, Func<double, double, double>> lights = new ()
        {
            ["rare"] = (x, y) => Drawn(x, y) < 0.05 ? 20 : 0,
            ["uneven"] = (x, y) => -Math.Log(1 - Drawn(x, y)),
            ["a little grainy"] = (x, y) => 0.75 + Drawn(x, y) / 2
        };

        foreach ((string name, Func<double, double, double> brightness) in lights)
        {
            double plain = new StandIn(0, threshold, true, brightness).Pixels().Average();
            double close = new StandIn(depth, threshold, true, brightness).Pixels().Average();

            Assert.AreEqual(1, plain, 0.03, $"{name} light, each pixel looked at in five places");
            Assert.AreEqual(1, close, 0.03, $"{name} light, looked at up to {depth} times more closely");
        }
    }

    /// <summary>
    /// This tests that a picture nothing in was drawn for by chance is the very picture it always was, to the bit:
    /// each corner that differs from the center looked at more closely, and no other.
    /// </summary>
    [TestMethod]
    [DataRow(1, 0.5)]
    [DataRow(3, 0.1)]
    public void TestAPictureWithoutChanceIsAsItWas(int depth, double threshold)
    {
        // Edges at every slant, and some fine, uneven detail.
        double Brightness(double x, double y) =>
            Math.Sin(x * x / 40 + y / 3) > 0.2 ? 0.9 : 0.1 + 0.3 * Drawn(Math.Floor(x * 3), Math.Floor(y * 3));

        Color At(double x, double y)
        {
            double seen = Brightness(x, y);

            return new Color(seen, seen, seen);
        }

        // The rule as it stood.
        Color AsItWas(int x, int y, double cx, double cy, double shift, int left, Color center)
        {
            Color Corner(int across, int down)
            {
                double cornerX = cx + across * shift, cornerY = cy + down * shift;
                Color corner = At(x + cx + across * shift, y + cy + down * shift);

                return left > 0 && center.Distance(corner) > threshold
                    ? AsItWas(x, y, cornerX, cornerY, shift / 2, left - 1, corner)
                    : corner;
            }

            return Colors.Average([center, Corner(-1, -1), Corner(1, -1), Corner(-1, 1), Corner(1, 1)]);
        }

        double[] pixels = new StandIn(depth, threshold, false, Brightness).Pixels();

        for (int index = 0; index < pixels.Length; index++)
        {
            int x = index % Size, y = index / Size;
            double expected = AsItWas(x, y, 0.5, 0.5, 0.25, depth, At(x + 0.5, y + 0.5)).Red;

            Assert.AreEqual(expected, pixels[index], 0.0, $"pixel ({x}, {y})");
        }
    }

    /// <summary>
    /// This tests that an edge is smoothed as well where the light on it was drawn by chance, for no more looks: the
    /// next corner round finds an edge that runs through the pixel as the corner itself would.
    /// </summary>
    [TestMethod]
    [DataRow(1, 0.5)]
    [DataRow(2, 0.15)]
    public void TestAnEdgeIsSmoothedAsWellByEither(int depth, double threshold)
    {
        // A field of discs, whose edges run every way through every part of a pixel.
        const double radius = 6.3, apart = 14.7;

        double Brightness(double x, double y)
        {
            double fromX = x - Math.Round(x / apart) * apart, fromY = y - Math.Round(y / apart) * apart;

            return fromX * fromX + fromY * fromY < radius * radius ? 0.9 : 0.1;
        }

        double[] truth = new double[Size * Size];

        for (int index = 0; index < truth.Length; index++)
        {
            for (int part = 0; part < 256; part++)
                truth[index] += Brightness(
                    index % Size + (part % 16 + 0.5) / 16, index / Size + (part / 16 + 0.5) / 16) / 256;
        }

        (double Error, long Looks) Measured(bool byChance)
        {
            StandIn standIn = new (depth, threshold, byChance, Brightness);
            double error = standIn.Pixels().Select((pixel, index) => Math.Pow(pixel - truth[index], 2)).Average();

            return (Math.Sqrt(error), standIn.Looks);
        }

        (double Error, long Looks) itself = Measured(false), next = Measured(true);

        Assert.IsLessThanOrEqualTo(itself.Error, next.Error, "the edges came out rougher");
        Assert.IsLessThanOrEqualTo(itself.Looks * 1.02, next.Looks, "the edges took more looks");
    }

    /// <summary>
    /// This tests a whole scene: a floor lit by nothing but an endless ceiling far overhead, a tenth of which glows,
    /// in narrow strips, so that one bounce in ten finds any light.  The floor's brightness is known exactly, and it
    /// is that however closely a pixel is looked at.
    /// </summary>
    [TestMethod]
    public void TestAFloorLitByBouncesIsAsBrightHoweverCloselyLookedAt()
    {
        const double glow = 6, diffuse = 0.8;
        const double expected = glow * 0.1 * diffuse;

        double Rendered(int depth)
        {
            Scene scene = new () { DiffuseBounces = 1, DiffuseSamples = 1 };

            scene.Surfaces.Add(new Plane
            {
                Material = new Material
                {
                    Pigment = new SolidPigment(Colors.White), Ambient = 0, Diffuse = diffuse, Specular = 0
                }
            });
            scene.Surfaces.Add(new Plane
            {
                Material = new Material
                {
                    Pigment = new Strips(), Ambient = 0, Diffuse = 0, Specular = 0,
                    Emission = new Color(glow, glow, glow)
                },
                Transform = Transforms.Translate(0, 100, 0) * Transforms.RotateAroundX(Math.PI, true)
            });

            RenderContext context = new ()
            {
                Width = 80, Height = 80,
                AntiAliasing = new AliasingOption { AdaptiveDepth = depth }
            };
            Canvas canvas = new Camera
            {
                Location = new Point(0, 5, 0), LookAt = new Point(0, 0, 0), Up = new Vector(0, 0, 1)
            }.Render(context, scene);

            return Enumerable.Range(0, 6400).Average(pixel => canvas.GetPixel(pixel % 80, pixel / 80).Red);
        }

        Assert.AreEqual(expected, Rendered(0), expected * 0.06, "in five places a pixel");
        Assert.AreEqual(expected, Rendered(2), expected * 0.06, "more closely");
    }

    /// <summary>
    /// This tests which light is taken to be drawn by chance: what bounces bring is, and what a lamp or a broad
    /// lamp's fixed places bring is not.
    /// </summary>
    [TestMethod]
    public void TestWhichLightIsDrawnByChance()
    {
        bool DrawnFor(Light light, int bounces)
        {
            Scene scene = new () { DiffuseBounces = bounces, DiffuseSamples = 4 };

            scene.Surfaces.Add(new Plane
            {
                Material = new Material { Pigment = new SolidPigment(Colors.White), Ambient = 0, Specular = 0 }
            });
            scene.Lights.Add(light);

            Scene.DrewByChance = false;
            scene.GetColorFor(new Ray(new Point(0, 5, 0), new Vector(0, -1, 0.2).Unit));

            return Scene.DrewByChance;
        }

        PointLight lamp = new () { Location = new Point(3, 8, 0) };
        AreaLight broad = new ()
        {
            Location = new Point(3, 8, 0), Axis1 = new Vector(1, 0, 0), Axis2 = new Vector(0, 0, 1),
            USteps = 4, VSteps = 4
        };

        Assert.IsFalse(DrawnFor(lamp, 0), "a lamp's light");
        Assert.IsFalse(DrawnFor(broad, 0), "a broad lamp's light");
        Assert.IsTrue(DrawnFor(lamp, 1), "bounced light");
    }

    /// <summary>
    /// White on a tenth of a plane, in strips, and black between them.
    /// </summary>
    private class Strips : Pigment
    {
        public override Color GetColorFor(Point point)
        {
            return point.X - Math.Floor(point.X) < 0.1 ? Colors.White : Colors.Black;
        }

        public override bool Matches(Pigment other) => ReferenceEquals(this, other);
    }
}
