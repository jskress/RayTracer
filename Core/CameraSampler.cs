using RayTracer.Basics;

namespace RayTracer.Core;

/// <summary>
/// This class carries the places a camera looks from and the instants it looks at, and hands them
/// out a sample at a time.
/// <para>
/// A camera by default is a pinhole whose shutter does not linger: every ray leaves one point and
/// sees the scene frozen, so nothing is ever out of focus and nothing moving is ever smeared.  Two
/// things spoil that, and a real camera has both.  A lens gathers across a disc, so only what lies
/// at the distance it is focused on stays sharp -- that is depth of field.  A shutter stays open
/// for a while, so anything that moves while it is open is caught everywhere it passed through --
/// that is motion blur.
/// </para>
/// <para>
/// Both are worked out by sampling, and both are drawn from one set of samples rather than two.
/// That matters: a scene wanting sixteen places across the lens and sixteen instants of the shutter
/// wants sixteen rays with a place and an instant apiece, not the two hundred and fifty-six rays
/// every pairing of them would come to.  The pairing buys nothing, since what is being worked out
/// is a single average over both at once.
/// </para>
/// </summary>
public class CameraSampler
{
    private const int DefaultSeed = 0;

    /// <summary>
    /// This property holds the radius of the lens, in the scene's units.  Zero is a pinhole.
    /// </summary>
    public double Aperture { get; }

    /// <summary>
    /// This property holds how far ahead of the camera things are in sharp focus.
    /// </summary>
    public double FocalDistance { get; }

    /// <summary>
    /// This property holds how long the shutter stays open, measured against the motions a scene
    /// gives its surfaces: at one, a thing moves the whole of its motion while the shutter is open.
    /// Zero is a shutter that does not linger, so nothing smears.
    /// </summary>
    public double Shutter { get; }

    /// <summary>
    /// This property notes how many samples the camera takes.  It is one when the lens has no
    /// width and the shutter does not linger, which is what keeps a plain camera on exactly the
    /// path it was always on.
    /// </summary>
    public int SampleCount { get; }

    /// <summary>
    /// This property notes whether the places across the lens and the instants of the shutter's opening are varied
    /// from one place in the picture to the next.
    /// <para>
    /// **The same for every place, they leave a blur without a speck of grain**, which is why they are unless told.
    /// But a blur made of too few is so many sharp pictures laid over one another, and neighboring pixels agree on
    /// every one, so no denoiser can tell them from the scene.  Varied by a fixed function of the place in the
    /// picture, the same error is grain, which is what a denoiser is for; see <see cref="Light.Variation"/>.
    /// </para>
    /// </summary>
    public bool Varies { get; }

    /// <summary>
    /// This property holds how far through the shutter's opening each instant that a ray may look at is.  There is
    /// one for each sample.  Where they vary there are <see cref="FewestInstants"/> at the least, in the order they
    /// come, for the samples to pick among: where everything stands at an instant is worked out ahead of the
    /// render, so there can be only so many.
    /// </summary>
    public double[] Instants { get; }

    // How many instants the shutter's opening is cut into, at the least, where they vary.
    private const int FewestInstants = 32;

    // How many looks a pixel's guides take through the camera, at the least; see ForGuides.
    private const int FewestGuideLooks = 64;

    private readonly Lazy<(double X, double Y)[]> _places;
    private readonly Lazy<(double X, double Y)[]> _offsets;
    private readonly Lazy<double[]> _times;
    private readonly int _seed;
    private readonly int _blades;
    private readonly double _bladeTurn;
    private readonly bool _byPixel;

    public CameraSampler(
        double aperture, double focalDistance, double shutter = 0, int samples = 16,
        int? seed = null, int blades = 0, double bladeTurn = 0, bool varies = false)
        : this(aperture, focalDistance, shutter, samples, seed ?? DefaultSeed, blades, bladeTurn, varies, null)
    {
    }

    /// <summary>
    /// This constructor makes a sampler, given the instants it is to pick among when it is to take them from another
    /// rather than cut up the shutter's opening for itself.  One given them varies from pixel to pixel, not within
    /// one.
    /// </summary>
    private CameraSampler(
        double aperture, double focalDistance, double shutter, int samples, int seed, int blades, double bladeTurn,
        bool varies, double[] instants)
    {
        Aperture = aperture;
        FocalDistance = focalDistance;
        Shutter = shutter;
        SampleCount = aperture > 0 || shutter > 0 ? Math.Max(1, samples) : 1;
        Varies = varies && SampleCount > 1;

        _seed = seed;
        _blades = blades;
        _bladeTurn = bladeTurn;
        _byPixel = instants is not null;

        // Built on first use rather than here, since a plain camera needs neither, and lazily so
        // that the parallel scanners may share the one sampler safely.
        _places = new Lazy<(double X, double Y)[]>(() => BuildPlaces(SampleCount, seed));
        _offsets = new Lazy<(double X, double Y)[]>(
            () => _places.Value.Select(place => OnTheLens(place.X, place.Y)).ToArray());
        _times = new Lazy<double[]>(() => BuildTimes(SampleCount, seed));

        Instants = instants ?? CutUpTheOpening();
    }

    // The instants a ray may look at: each sample's own, or, where they vary, as many for each sample as makes
    // enough of them, even over the opening.
    private double[] CutUpTheOpening()
    {
        if (!Varies)
            return Enumerable.Range(0, SampleCount).Select(TimeFractionFor).ToArray();

        int count = Shutter > 0 ? (FewestInstants + SampleCount - 1) / SampleCount * SampleCount : SampleCount;

        return Enumerable.Range(0, count).Select(instant => (instant + 0.5) / count * Shutter).ToArray();
    }

    /// <summary>
    /// This method returns what a denoiser's guides are to look through the camera by.
    /// <para>
    /// The guides say what each pixel shows, and are only of use if they hold no grain to speak of.  Looked at as
    /// the picture is, a pixel's few samples spread over everything a blur mixes there would make the guides as
    /// grainy as the picture, and the denoiser would keep the grain it found in them.  A look for the guides is
    /// cheap, lighting nothing, so they take more, spread evenly over the lens and the opening for the pixel as a
    /// whole.  They see the same instants, those being all there are.
    /// </para>
    /// </summary>
    /// <returns>The sampler for the guides, which is this one where the samples do not vary.</returns>
    internal CameraSampler ForGuides() => Varies
        ? new CameraSampler(
            Aperture, FocalDistance, Shutter, Math.Max(SampleCount, FewestGuideLooks), _seed, _blades, _bladeTurn,
            true, Instants)
        : this;

    /// <summary>
    /// This method returns where across the lens the given sample is taken from, as an offset from
    /// the lens's center in the camera's own left/up directions.
    /// </summary>
    /// <param name="index">Which sample, from zero up to <see cref="SampleCount"/>.</param>
    /// <returns>The offset across the lens, which is the center itself for a pinhole.</returns>
    public (double X, double Y) OffsetFor(int index) =>
        SampleCount == 1 ? (0, 0) : _offsets.Value[index];

    /// <summary>
    /// This method returns where across the lens the given sample is taken from, for one place in the picture.  It is
    /// the same for every place unless they vary; see <see cref="Varies"/>.  Where they do, all of a place's are
    /// moved along together, wrapping round, so they stay as evenly spread over the lens as they were.
    /// </summary>
    /// <param name="index">Which sample, from zero up to <see cref="SampleCount"/>.</param>
    /// <param name="x">How far across the picture the place is, in pixels.</param>
    /// <param name="y">How far down it is.</param>
    /// <returns>The offset across the lens.</returns>
    public (double X, double Y) OffsetFor(int index, double x, double y)
    {
        if (!Varies)
            return OffsetFor(index);

        (double u, double v) = _places.Value[index];

        return OnTheLens((u + ShiftAt(x, y, 161)) % 1, (v + ShiftAt(x, y, 162)) % 1);
    }

    /// <summary>
    /// This method returns which of the <see cref="Instants"/> the given sample looks at, for one place in the
    /// picture: its own; or, where they vary, one from its own share of the shutter's opening.
    /// </summary>
    /// <param name="index">Which sample, from zero up to <see cref="SampleCount"/>.</param>
    /// <param name="x">How far across the picture the place is, in pixels.</param>
    /// <param name="y">How far down it is.</param>
    /// <returns>Which instant.</returns>
    public int InstantFor(int index, double x, double y)
    {
        if (!Varies)
            return index;

        // The shares are not all moved along alike: a thing passing by would show itself as often as there are
        // samples, a share apart.
        int share = (int) (_times.Value[index] * SampleCount);
        double within = (share * 0.6180339887498949 + ShiftAt(x, y, 163)) % 1;

        return Math.Min((int) ((share + within) / SampleCount * Instants.Length), Instants.Length - 1);
    }

    // A number from nothing up to one belonging to one place in the picture, or to a whole pixel of it.
    private double ShiftAt(double x, double y, int which)
    {
        if (_byPixel)
            (x, y) = (Math.Floor(x), Math.Floor(y));

        // Stretched by two irrationals: whole pixels and halves of them differ in so few of their bits that one
        // place in fourteen of a picture would share its number with another.
        return Scene.ShiftFor(new Point(x * 0.7548776662466927, y * 0.5698402909980532, 0), which);
    }

    // Where on the lens a place on the unit square falls.
    private (double X, double Y) OnTheLens(double u, double v) => _blades >= 3
        ? ToPolygon(u, v, _blades, _bladeTurn)
        : ToDisc(u * 2 - 1, v * 2 - 1);

    /// <summary>
    /// This method returns how far through the shutter's opening the given sample looks, from zero
    /// as it opens to one as it closes.
    /// </summary>
    /// <param name="index">Which sample, from zero up to <see cref="SampleCount"/>.</param>
    /// <returns>How far into its motion a surface has got by the time this sample sees it: from
    /// nothing up to the shutter's own value, so that a shutter of a half catches everything half
    /// way through what it was set to do.  The very start, for a shutter that does not linger.</returns>
    public double TimeFractionFor(int index) =>
        SampleCount == 1 || Shutter <= 0 ? 0 : _times.Value[index] * Shutter;

    /// <summary>
    /// This method lays the instants out across the time the shutter is open, one to each equal
    /// slice of it, so that no stretch of the opening is looked at twice while another is missed.
    /// <para>
    /// The slices are handed out in a shuffled order rather than in turn, and that matters, because
    /// the places across the lens are laid out in index order too.  Taken in step, the samples
    /// early in the opening would all sit on one side of the lens and the late ones on the other,
    /// and a moving thing would smear crookedly rather than along its path.  Shuffling breaks the
    /// tie between where a sample looks from and when it looks.
    /// </para>
    /// </summary>
    private static double[] BuildTimes(int count, int seed)
    {
        // A stream of its own, so that changing one of the two patterns does not shift the other.
        Random random = new (seed + 8191);
        int[] order = Enumerable.Range(0, count).ToArray();

        for (int index = count - 1; index > 0; index--)
        {
            int swap = random.Next(index + 1);

            (order[index], order[swap]) = (order[swap], order[index]);
        }

        return order
            .Select(slice => (slice + random.NextDouble()) / count)
            .ToArray();
    }

    /// <summary>
    /// This method lays the samples out across the unit square that is then mapped onto the lens.
    /// <para>
    /// Scattering them at random leaves clumps and gaps, and it takes a great many samples before
    /// the grain that causes settles down.  These are spread deliberately instead: one coordinate
    /// steps evenly through the samples, the other follows the radical inverse, which fills in
    /// between what has already been placed rather than landing near it.  Each is then nudged
    /// within its own share of the space so the pattern does not print itself on the image, and
    /// the nudges are drawn once from a seed rather than afresh at every pixel, so a render repeats
    /// exactly from one run to the next.  The pairs are square, and squeezing a square into a
    /// circle by polar coordinates alone would crowd the samples toward the middle, so they are
    /// mapped across concentrically, which keeps them as evenly spread on the disc as they were on
    /// the square.
    /// </para>
    /// </summary>
    private static (double X, double Y)[] BuildPlaces(int count, int seed)
    {
        Random random = new (seed);
        (double X, double Y)[] places = new (double, double)[count];
        // One turn of the whole pattern, so two lenses given different seeds do not merely repeat
        // each other's places.
        double turn = random.NextDouble();

        for (int index = 0; index < count; index++)
        {
            double u = (index + random.NextDouble()) / count;
            double v = (RadicalInverse(index) + turn) % 1.0;

            places[index] = (u, v);
        }

        return places;
    }

    /// <summary>
    /// This method returns the given index reflected about the binary point -- 1 becomes .1, 2
    /// becomes .01, 3 becomes .11, and so on.  Taken in order, the results never bunch up.
    /// </summary>
    private static double RadicalInverse(int index)
    {
        double result = 0;
        double fraction = 0.5;

        for (uint bits = (uint) index; bits > 0; bits >>= 1)
        {
            result += fraction * (bits & 1);
            fraction *= 0.5;
        }

        return result;
    }

    /// <summary>
    /// This method maps a point on the unit square onto a polygon of blades inscribed in the unit circle,
    /// keeping the spread of points even: the polygon is taken as as many triangles as it has blades, all of a
    /// size, the first coordinate picking the triangle and going on to say how far out in it the point lies --
    /// by its square root, since a triangle widens as it goes out -- and the second how far across.
    /// </summary>
    private static (double X, double Y) ToPolygon(double u, double v, int blades, double bladeTurn)
    {
        double scaled = u * blades;
        int which = Math.Min((int) scaled, blades - 1);
        double outward = Math.Sqrt(scaled - which);
        double from = bladeTurn + 2 * Math.PI * which / blades;
        double to = from + 2 * Math.PI / blades;
        double x = (1 - v) * Math.Cos(from) + v * Math.Cos(to);
        double y = (1 - v) * Math.Sin(from) + v * Math.Sin(to);

        return (outward * x, outward * y);
    }

    /// <summary>
    /// This method maps a point on the square running from -1 to 1 each way onto the unit disc,
    /// keeping the spread of points even.  It is Shirley and Chiu's concentric mapping: the square
    /// is taken as four wedges, and a point's larger coordinate gives the radius while the smaller
    /// gives how far around the wedge it lies.
    /// </summary>
    private static (double X, double Y) ToDisc(double a, double b)
    {
        if (a == 0 && b == 0)
            return (0, 0);

        double radius, angle;

        if (a * a > b * b)
        {
            radius = a;
            angle = Math.PI / 4 * (b / a);
        }
        else
        {
            radius = b;
            angle = Math.PI / 2 - Math.PI / 4 * (a / b);
        }

        return (radius * Math.Cos(angle), radius * Math.Sin(angle));
    }
}
