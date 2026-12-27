using RayTracer.Basics;

namespace RayTracer.Core;

/// <summary>
/// This class represents an area light: a light with width, a lit rectangle rather than a point,
/// which is what gives a shadow a soft edge instead of a hard one.
/// <para>
/// A point light is either seen from a place or hidden from it, so its shadow turns from lit to
/// dark in the span of a single pixel.  Nothing in the world does that -- every real light has a
/// face, and along the edge of a shadow a point sees part of that face past the blocker and the
/// rest of it hidden, so the shadow fades rather than snaps.  That fading, the penumbra, is the
/// whole of what this adds, and it is bought the plain way POV-Ray buys it: the face is looked at
/// from a grid of places across it and the results averaged, so a point that half the grid can see
/// comes out half lit.
/// </para>
/// <para>
/// It is a point light in all else -- it stands somewhere and its light falls off with the cone of
/// nothing -- so it inherits where it lies from.  The one care is that the grid, left plain, bands:
/// evenly spaced samples turn the penumbra into a staircase of a few gray steps.  Nudging each
/// sample off its square by a fixed, seeded jitter breaks the steps into a smooth fall while
/// keeping the render the same from one run to the next, which is the same bargain the noise and
/// the L-systems strike.
/// </para>
/// </summary>
public class AreaLight : PointLight
{
    /// <summary>
    /// This is the seed the jitter falls back on when a scene names none, so that a scene which
    /// says nothing about it still renders the same way every time.
    /// </summary>
    private const int DefaultSeed = 0;

    /// <summary>
    /// This property holds one full edge of the lit rectangle, as a vector from side to side.  The
    /// light reaches half of it either way of its location, so the location is the center of the
    /// face rather than a corner.
    /// </summary>
    public Vector Axis1 { get; set; } = new (1, 0, 0);

    /// <summary>
    /// This property holds the other full edge of the lit rectangle.
    /// </summary>
    public Vector Axis2 { get; set; } = new (0, 0, 1);

    /// <summary>
    /// This property holds how many samples are taken across <see cref="Axis1"/>.
    /// </summary>
    public int USteps { get; set; } = 4;

    /// <summary>
    /// This property holds how many samples are taken across <see cref="Axis2"/>.
    /// </summary>
    public int VSteps { get; set; } = 4;

    /// <summary>
    /// This property notes whether the samples are nudged off their grid to smooth the penumbra.
    /// It is on by default, since a plain grid bands; turning it off gives the bare grid, which is
    /// what a scene wanting POV-Ray's un-jittered behavior would ask for.
    /// </summary>
    public bool Jitter { get; set; } = true;

    /// <summary>
    /// This property holds the seed for the jitter, for a scene that wants a particular scatter or
    /// wants to vary it.  Left unset, <see cref="DefaultSeed"/> stands in.
    /// </summary>
    public int? Seed { get; set; }

    private readonly Lazy<(double[] U, double[] V)> _jitter;
    private readonly Lazy<(double[] U, double[] V)> _spread;

    public AreaLight()
    {
        _jitter = new Lazy<(double[], double[])>(BuildJitter);
        _spread = new Lazy<(double[], double[])>(BuildSpread);
    }

    /// <summary>
    /// This property notes how many places the face is looked at from, which is the grid it is
    /// divided into.
    /// </summary>
    public override int SampleCount => USteps * VSteps;

    /// <summary>
    /// This method carries where a copy of this light stands, and the two sides of its face, through the
    /// given placing, so a panel turns, tilts and grows with whatever it is fixed to.
    /// </summary>
    /// <param name="placing">What carries a point from the surface's space into the world.</param>
    protected override void PlaceBy(Func<Point, Point> placing)
    {
        Point center = placing(Location);

        Axis1 = placing(Location + Axis1) - center;
        Axis2 = placing(Location + Axis2) - center;

        base.PlaceBy(placing);
    }

    /// <summary>
    /// This method works out one of the places on the face the light is looked at from: the middle of the
    /// sample's own square of the face, as an offset running from half the face one way to half the other,
    /// nudged about within its square by the jitter -- the same for every point, unless the light has a
    /// <see cref="Light.Variation"/> -- and added to the center.
    /// </summary>
    /// <param name="point">The point being lit.</param>
    /// <param name="index">Which sample, counted across <see cref="Axis1"/> first.</param>
    /// <returns>The sample: which way it lies from the point, how far off, and -- being no
    /// spotlight -- all of the light aimed that way.</returns>
    public override LightSample SampleToward(Point point, int index, Vector normal = null)
    {
        int u = index % USteps;
        int v = index / USteps;
        (double nudgeU, double nudgeV) = NudgeFor(point, index);

        // Each sample stands in the middle of its own square of the face, nudged about within it by the jitter,
        // so the samples cover the face the light was given and no more.  Spaced from edge to edge as POV-Ray
        // spaces them, and then jittered half a square, they spread past it -- by a third at the four steps
        // given unless said, by half at two -- so a light's size changed with how many samples it took.  A single
        // step along an axis has nothing to spread over, and sits at the middle.
        double alongU = USteps > 1 ? (u + 0.5 + nudgeU) / USteps - 0.5 : 0;
        double alongV = VSteps > 1 ? (v + 0.5 + nudgeV) / VSteps - 0.5 : 0;

        Point on = Location + Axis1 * alongU + Axis2 * alongV;
        Vector toward = on - point;

        return new LightSample(toward.Unit, toward.Magnitude, Profile is null ? 1 : IntensityToward(point));
    }

    /// <summary>
    /// This method returns how far a sample is nudged from the middle of its square, in squares, for the point
    /// being lit.
    /// <para>
    /// Where the light has a <see cref="Light.Variation"/>, the nudges are moved along together from one point to
    /// the next, each wrapping round within its own square.  So a sample never leaves its square, and the nudges
    /// stay as evenly spread among themselves as <see cref="BuildSpread"/> made them.  Told <c>no jitter</c>, a
    /// light keeps to the middles of its squares whatever its variation.
    /// </para>
    /// </summary>
    /// <param name="point">The point being lit.</param>
    /// <param name="index">Which sample.</param>
    /// <returns>The nudge along each axis, between minus and plus a half.</returns>
    private (double, double) NudgeFor(Point point, int index)
    {
        if (Variation is null || !Jitter || SampleCount == 1)
            return (_jitter.Value.U[index], _jitter.Value.V[index]);

        return (Varied(_spread.Value.U[index], point, 0) - 0.5, Varied(_spread.Value.V[index], point, 1) - 0.5);
    }

    /// <summary>
    /// This method returns the angle across the patch of the face one sample stands for, seen from where it
    /// was looked at from: a step along each axis, the face being sampled a step apart, over the distance.
    /// </summary>
    /// <param name="sample">The sample.</param>
    /// <returns>The angle, in radians.</returns>
    public override double SpreadOf(LightSample sample)
    {
        double alongU = USteps > 1 ? Axis1.Magnitude / USteps : 0;
        double alongV = VSteps > 1 ? Axis2.Magnitude / VSteps : 0;

        return sample.Distance > 0 ? Math.Sqrt(alongU * alongU + alongV * alongV) / sample.Distance : 0;
    }

    /// <summary>
    /// This method picks a place anywhere on the light's face for a photon to set off from.
    /// </summary>
    /// <param name="point">Where the light is looked at from.</param>
    /// <param name="first">How far along the first axis, between nought and one.</param>
    /// <param name="second">How far along the second.</param>
    /// <param name="third">Unused.</param>
    /// <returns>The sample.</returns>
    public override LightSample PhotonSample(Point point, double first, double second, double third)
    {
        Point on = Location + Axis1 * (first - 0.5) + Axis2 * (second - 0.5);
        Vector toward = on - point;

        return new LightSample(toward.Unit, toward.Magnitude, Profile is null ? 1 : IntensityToward(point));
    }

    /// <summary>
    /// This method works out the jitter offsets once, so that they are fixed for the whole render
    /// and the same from one render to the next.  Each is a nudge between minus and plus a half a
    /// sample's square, and all zero when the jitter is turned off.
    /// </summary>
    /// <returns>The offsets along each axis, one per sample.</returns>
    private (double[], double[]) BuildJitter()
    {
        int count = SampleCount;
        double[] u = new double[count];
        double[] v = new double[count];

        if (Jitter)
        {
            Random random = new Random(Seed ?? DefaultSeed);

            for (int index = 0; index < count; index++)
            {
                u[index] = random.NextDouble() - 0.5;
                v[index] = random.NextDouble() - 0.5;
            }
        }

        return (u, v);
    }

    /// <summary>
    /// This method works out where in their squares the samples of a light that varies start from, before they
    /// are moved along for the point being lit.
    /// <para>
    /// **Down each column of squares, the samples stand evenly spread across the column's width**, one to each
    /// share of it, and along each row evenly spread across the row's: the grid is multi-jittered (Chiu, Shirley
    /// and Wang, 1994).  So a shadow's edge lying along the face hides very nearly its true share of it wherever
    /// it falls, where samples scattered without regard to one another bunch up on one side of it or the other.
    /// Which sample takes which share is shuffled by the seed, or they would stand in slanting rows, and an edge
    /// that slanted with them would cross a whole row at once.
    /// </para>
    /// </summary>
    /// <returns>Where each sample starts along each axis, from nothing up to one.</returns>
    private (double[], double[]) BuildSpread()
    {
        Random random = new (Seed ?? DefaultSeed);
        int[] acrossU = Enumerable.Range(0, VSteps).ToArray();
        int[] acrossV = Enumerable.Range(0, USteps).ToArray();

        random.Shuffle(acrossU);
        random.Shuffle(acrossV);

        return (
            Enumerable.Range(0, SampleCount).Select(index => (acrossU[index / USteps] + 0.5) / VSteps).ToArray(),
            Enumerable.Range(0, SampleCount).Select(index => (acrossV[index % USteps] + 0.5) / USteps).ToArray());
    }
}
