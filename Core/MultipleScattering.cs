using RayTracer.Basics;
using RayTracer.Graphics;

namespace RayTracer.Core;

/// <summary>
/// This class holds the light that has been turned aside more than once before reaching the eye.
/// <para>
/// Following only the first turn leaves out about a tenth of the light overhead on a clear day with the sun
/// high, a third of it at the horizon, and more than half of it there in thick haze.  It is easy to see why:
/// a beam turned aside by the air has not stopped -- it is still light, still travelling, and the air
/// it meets next will turn some of it again.  Nothing about the first turn is special.  What is
/// followed here is all the turns after the first, added together.
/// </para>
/// <para>
/// Two things make that tractable rather than ruinous.  The first is that after a turn or two the
/// light has forgotten which way it came from, so it may be treated as arriving evenly from every
/// direction -- which drops the whole business from a question about directions to a question about
/// two numbers, how high you are and how high the sun is.  The second is that the orders form a
/// geometric series: if a place gets back some fraction of what it sends out, then the third turn is
/// that fraction of the second, the fourth that fraction of the third, and the sum of all of them
/// forever is <c>1/(1-f)</c>.  So every remaining order is had for the price of the second.
/// </para>
/// <para>
/// What it costs in honesty: the evenness is an approximation, and it is worst for the second turn,
/// which really does still remember the sun.  It tells most near the horizon and near the sun itself.
/// It is a far smaller error than leaving the light out altogether.
/// </para>
/// </summary>
public class MultipleScattering
{
    /// <summary>
    /// This field holds how far off the sun may be from level and still count as low, as the sine of that angle.
    /// The columns of the table crowd together within about this much of the horizon.
    /// </summary>
    private const double LowSun = 0.2;

    /// <summary>
    /// This field holds how forward the ways round each ring are made to lean.  It is well short of how forward
    /// the haze itself throws light: the rings carry the air's light as well, which leans no way at all.
    /// </summary>
    private const double Leaning = 0.35;

    /// <summary>
    /// This field holds the sine of the lowest the sun can stand and still light any air at all that a look from
    /// anywhere in the air can reach.  Each of the three turns is the angle from the top of the air down to where
    /// the ground stops being in the way: the place itself may be that high, the look may run out to the top of
    /// the air again beyond the ground's edge, and the sun may shine over the edge from there.
    /// </summary>
    private static readonly double LowestSun =
        -Math.Sin(3 * Math.Acos(Atmosphere.GroundRadius / Atmosphere.TopRadius));

    private readonly double[][] _entries;
    private readonly int _heights;
    private readonly int _sunAngles;
    private readonly double _tallest;

    /// <summary>
    /// This constructor works out, for every height and every height of sun, how much light arrives
    /// having been turned aside more than once.
    /// </summary>
    /// <param name="turbidity">How hazy the air is.</param>
    /// <param name="heights">How many heights to work out.</param>
    /// <param name="sunAngles">How many heights of sun to work out.</param>
    /// <param name="ringsAbove">How many rings of the sky above the horizon to gather from at each.</param>
    /// <param name="ringsBelow">How many rings below it.</param>
    /// <param name="waysRound">How many ways round each ring to look, over half of it.</param>
    public MultipleScattering(
        double turbidity, int heights = 20, int sunAngles = 32, int ringsAbove = 10, int ringsBelow = 4,
        int waysRound = 5)
    {
        _heights = heights;
        _sunAngles = sunAngles;
        _tallest = Atmosphere.TopRadius - Atmosphere.GroundRadius;
        _entries = new double[heights * sunAngles][];

        // Coarser than the sky itself is worked out at, and rightly so: this is a smooth correction
        // spread over the whole sky rather than anything with an edge in it, and it is being asked for
        // at every place in a table that is itself being asked for at every place.
        Atmosphere air = new ()
        {
            Turbidity = turbidity, Steps = 24, StepsTowardSun = 4
        };
        (double Sine, double Share)[][] rings = new (double, double)[heights][];
        double[][] comesBack = new double[heights][];

        Parallel.For(0, heights, row =>
        {
            rings[row] = RingsSeenFrom(HeightAt(row), ringsAbove, ringsBelow);
            comesBack[row] = ComesBackAt(air, HeightAt(row), rings[row]);
        });

        Parallel.For(0, heights * sunAngles, entry =>
        {
            int row = entry / sunAngles;

            _entries[entry] = WorkOutOne(
                air, HeightAt(row), SunSineAt(entry % sunAngles), rings[row], comesBack[row], waysRound);
        });
    }

    /// <summary>
    /// This method returns how much light arrives at a place having been turned aside more than once.
    /// <para>
    /// What is kept, and mixed, is the fourth root of the light.  Once the sun is down the light halves with
    /// every degree or less that it sinks, and mixing the light itself runs a straight line over the sag
    /// between one column and the next, always too bright.  Its fourth root sags far less.
    /// </para>
    /// </summary>
    /// <param name="height">How high the place is, in meters.</param>
    /// <param name="sunCosine">The cosine of the sun's angle from straight up there.</param>
    /// <returns>How much arrives, band by band.</returns>
    public double[] At(double height, double sunCosine)
    {
        double alongHeight = Math.Sqrt(Math.Clamp(height, 0, _tallest) / _tallest) * (_heights - 1);
        double alongSun = Math.Clamp(
            (Spread(sunCosine) - Spread(LowestSun)) / (Spread(1) - Spread(LowestSun)), 0, 1) * (_sunAngles - 1);
        int lowHeight = Math.Clamp((int) alongHeight, 0, _heights - 1);
        int highHeight = Math.Min(lowHeight + 1, _heights - 1);
        int lowSun = Math.Clamp((int) alongSun, 0, _sunAngles - 1);
        int highSun = Math.Min(lowSun + 1, _sunAngles - 1);
        double downHeight = alongHeight - lowHeight;
        double acrossSun = alongSun - lowSun;
        double[] found = new double[SpectralColor.Bands];

        for (int band = 0; band < SpectralColor.Bands; band++)
        {
            double top = Mix(
                _entries[lowHeight * _sunAngles + lowSun][band],
                _entries[lowHeight * _sunAngles + highSun][band], acrossSun);
            double bottom = Mix(
                _entries[highHeight * _sunAngles + lowSun][band],
                _entries[highHeight * _sunAngles + highSun][band], acrossSun);
            double root = Mix(top, bottom, downHeight);
            double squared = root * root;

            found[band] = squared * squared;
        }

        return found;
    }

    /// <summary>
    /// This method works out one entry of the table.
    /// </summary>
    /// <param name="air">The air to look through.</param>
    /// <param name="height">How high the place is, in meters.</param>
    /// <param name="sunSine">The sine of the sun's height above level.</param>
    /// <param name="rings">The rings of the sky to look at, and the share of the sphere each stands for.</param>
    /// <param name="comesBack">How much of what the place sends out the air sends back to it.</param>
    /// <param name="waysRound">How many ways round each ring to look.</param>
    /// <returns>The fourth root of how much arrives having been turned more than once, band by band.</returns>
    private static double[] WorkOutOne(
        Atmosphere air, double height, double sunSine, (double Sine, double Share)[] rings,
        double[] comesBack, int waysRound)
    {
        double sunCosine = Math.Sqrt(Math.Max(0, 1 - sunSine * sunSine));
        Vector towardSun = new (sunCosine, sunSine, 0);
        double[] total = new double[SpectralColor.Bands];

        foreach ((double sine, double share) in rings)
        {
            double cosine = Math.Sqrt(Math.Max(0, 1 - sine * sine));

            // Haze throws light so hard forward that the sky has a small bright ring round the sun, and looks
            // spread evenly either strike it or miss it.  So the ways round are crowded toward the sun's side of
            // the ring, as densely as 1 / (even - toward cos(way)), which is a forward throw's own shape but for
            // a power, and each look counts for less in proportion.  That density can be stepped along exactly;
            // where the ring passes nowhere near the sun it comes out even by itself.
            double even = 1 + Leaning * Leaning - 2 * Leaning * sine * sunSine;
            double toward = 2 * Leaning * cosine * sunCosine;
            double narrowing = Math.Sqrt((even - toward) / (even + toward));
            double scale = Math.Sqrt(even * even - toward * toward);

            // The sky is the same on either side of the sun, so half of each ring stands for all of it.
            for (int look = 0; look < waysRound; look++)
            {
                double way = 2 * Math.Atan(narrowing * Math.Tan(Math.PI / 2 * (look + 0.5) / waysRound));
                double counting = share / waysRound * (even - toward * Math.Cos(way)) / scale;
                double[] arriving = air.RadianceToward(
                    new Vector(cosine * Math.Cos(way), sine, cosine * Math.Sin(way)), towardSun, height);

                for (int band = 0; band < SpectralColor.Bands; band++)
                    total[band] += arriving[band] * counting;
            }
        }

        // Every turn after the second is that same fraction of the one before, so all of them
        // together come to the second divided by one less the fraction.  The fraction is well
        // under one for any real air; the guard is against a sum running away if it ever were not.
        for (int band = 0; band < SpectralColor.Bands; band++)
            total[band] = Math.Sqrt(Math.Sqrt(total[band] / (1 - Math.Min(comesBack[band], 0.95))));

        return total;
    }

    /// <summary>
    /// This method works out how much of light given off evenly at a height the air round about sends back to it.
    /// The sun has no part in it, so it is worked out once for each height.
    /// </summary>
    /// <param name="air">The air to look through.</param>
    /// <param name="height">How high the place is, in meters.</param>
    /// <param name="rings">The rings of the sky to look at, and the share of the sphere each stands for.</param>
    /// <returns>The fraction that comes back, band by band.</returns>
    private static double[] ComesBackAt(Atmosphere air, double height, (double Sine, double Share)[] rings)
    {
        double[] total = new double[SpectralColor.Bands];

        foreach ((double sine, double share) in rings)
        {
            double[] back = air.TurnedBackAlong(
                new Vector(Math.Sqrt(Math.Max(0, 1 - sine * sine)), sine, 0), height);

            for (int band = 0; band < SpectralColor.Bands; band++)
                total[band] += back[band] * share;
        }

        return total;
    }

    /// <summary>
    /// This method picks the rings of the sky, each at one height above or below level, that stand for the whole
    /// sphere as it is seen from a place.
    /// <para>
    /// The light lies low: a look just over the horizon crosses more air than any other, and one just under it
    /// ends at the ground.  So the sky is taken in two parts that meet at the horizon, which from a height is
    /// below level, and in each the rings crowd toward it.  Within a part they stand where Gauss and Legendre
    /// put them, which makes a few of them worth many evenly spread.
    /// </para>
    /// </summary>
    /// <param name="height">How high the place is, in meters.</param>
    /// <param name="above">How many rings to pick above the horizon.</param>
    /// <param name="below">How many to pick below it.</param>
    /// <returns>The sine of each ring's height above level, and the share of the sphere it stands for.</returns>
    private static (double Sine, double Share)[] RingsSeenFrom(double height, int above, int below)
    {
        double toEdge = Atmosphere.GroundRadius / (Atmosphere.GroundRadius + height);
        double horizon = -Math.Sqrt(Math.Max(0, 1 - toEdge * toEdge));

        return RingsBetween(horizon, 1, above).Concat(RingsBetween(horizon, -1, below)).ToArray();
    }

    /// <summary>
    /// This method picks the rings between the horizon and straight up or straight down.
    /// </summary>
    /// <param name="horizon">The sine of the horizon's height above level.</param>
    /// <param name="end">One for straight up, or minus one for straight down.</param>
    /// <param name="count">How many rings to pick.</param>
    /// <returns>The sine of each ring's height above level, and the share of the sphere it stands for.</returns>
    private static IEnumerable<(double Sine, double Share)> RingsBetween(double horizon, double end, int count)
    {
        foreach ((double place, double weight) in Scene.GaussLegendre(count))
        {
            // From nothing at the horizon to one at the end, and squared, which is what crowds them.  The sphere is
            // two across in the sine, so half of what a ring spans in it is the ring's share.
            double along = (1 + place) / 2;

            yield return (horizon + (end - horizon) * along * along,
                Math.Abs(end - horizon) * along * weight / 2);
        }
    }

    /// <summary>
    /// This method returns the height a given row of the table stands for.  They are spread by the
    /// square of the row so that most of them sit low down, where nearly all of the air is.
    /// </summary>
    /// <param name="row">The row in question.</param>
    /// <returns>The height there, in meters.</returns>
    private double HeightAt(int row)
    {
        double along = _heights == 1 ? 0 : (double) row / (_heights - 1);

        return along * along * _tallest;
    }

    /// <summary>
    /// This method returns the height of sun a given column of the table stands for.
    /// </summary>
    /// <param name="column">The column in question.</param>
    /// <returns>The sine of the sun's height above level there.</returns>
    private double SunSineAt(int column)
    {
        double along = _sunAngles == 1 ? 0.5 : (double) column / (_sunAngles - 1);
        double spread = Mix(Spread(LowestSun), Spread(1), along);

        // The undoing of Spread, held to what a sine can be.
        return Math.Clamp(LowSun * spread / (1 - Math.Abs(spread)), -1, 1);
    }

    /// <summary>
    /// This method returns where in the table a height of sun falls, before it is stretched to fit the columns.
    /// They crowd toward the horizon, where the light changes fastest with the sun.  Spread evenly, they stood
    /// nearly four degrees apart there, and made the dusk twice as bright as it is.
    /// </summary>
    /// <param name="sine">The sine of the sun's height above level.</param>
    /// <returns>Where it falls, which is nothing at the horizon.</returns>
    private static double Spread(double sine)
    {
        return sine / (LowSun + Math.Abs(sine));
    }

    /// <summary>
    /// This method mixes two numbers in the given proportion.
    /// </summary>
    /// <param name="first">The number at nothing.</param>
    /// <param name="second">The number at one.</param>
    /// <param name="howFar">How far between them to go.</param>
    /// <returns>The mixed number.</returns>
    private static double Mix(double first, double second, double howFar)
    {
        return first + (second - first) * howFar;
    }
}
