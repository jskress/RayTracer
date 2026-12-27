using RayTracer.Basics;
using RayTracer.Geometry;
using RayTracer.Graphics;

namespace RayTracer.Core;

/// <summary>
/// This class is a light that is a <i>volume of glowing stuff</i> rather than a lamp: the medium
/// inside a surface, lighting what is around it.
/// <para>
/// Everything else in this renderer that glows only glows at the eye.  A medium adds its light to
/// rays that pass through it, so a flame is bright to look at -- and nothing carried that light out
/// to the ground, so a fire in a dark room left the room dark and every scene with a fire in it had
/// to stand a lamp inside the fire by hand and keep the two in step.  This is what removes that.
/// </para>
/// <para>
/// It is a light like any other from the outside: it is asked for a number of places to be looked at
/// from, it answers with a direction and a distance for each, and the scene casts its shadow ray and
/// applies its Phong exactly as for a lamp.  What differs is where the places are -- scattered through
/// the stuff, rather than over the face of a rectangle -- and that each carries its own color, since a
/// flame is white at its heart and red at its tip.
/// </para>
/// </summary>
public class VolumeLight : Light
{
    /// <summary>
    /// How many parts the box is cut into along each axis when the stuff is measured.  This is
    /// not how many samples a render takes; it is how finely the shape is known before it starts.
    /// </summary>
    private const int Across = 48;

    /// <summary>
    /// How many ways out of each part are looked along to tell how much of its light leaves the stuff.
    /// </summary>
    private const int WaysOut = 16;

    /// <summary>
    /// This property holds how many places this light is looked at from.
    /// </summary>
    public int Samples
    {
        get;
        set
        {
            field = value;
            _steps = (StepNear(value, 0.7548776662466927), StepNear(value, 0.5698402909980532));
        }
    }

    private readonly Surface _surface;
    private readonly Medium _medium;
    private readonly Point _corner;
    private readonly Vector _span;
    private readonly bool _bent;
    private readonly bool _findsWhatIsTurned;
    private readonly float[] _density;
    private readonly float[] _along;
    private readonly float[] _up;
    private readonly float[] _across;
    private readonly double _volume;
    private readonly double _nearest;
    private double _farEnough;
    private (int Up, int Along) _steps;

    /// <summary>
    /// This constructor measures the stuff inside the surface once, so that the samples a render takes
    /// can be spent where there is something to see.
    /// <para>
    /// A flame fills perhaps a fifth of the shell it is carried in, and the rest is empty; samples
    /// spread evenly through the shell would spend four fifths of themselves on nothing.  So the box
    /// is walked once here, part by part, and running totals kept -- then a sample picks its place in
    /// proportion to how much stuff is there.
    /// </para>
    /// <para>
    /// **Only what is inside the surface is stuff.**  A density goes on past the surface's edge as far as anyone
    /// cares to ask about it, and one that is the same everywhere goes on into the corners of the box: counted
    /// there, a glowing ball gave the light of the cube round it, nearly twice its own, and a bed of coals lying in
    /// the bottom of its shell the light of all the coals that would have been outside it.
    /// </para>
    /// <para>
    /// **And only what lets its light out is worth looking at.**  Nothing given off deep in stuff too thick to see
    /// through ever leaves it: picked by the stuff alone, nearly every sample of a thick glow fell where none of its
    /// light got out, and the few that did not stood for all of it.  So where the stuff stops some of its own light,
    /// a place is picked in proportion to how much of its light leaves as well; see <see cref="ShareLeaving"/>.
    /// </para>
    /// </summary>
    /// <param name="surface">The surface the stuff fills.</param>
    /// <param name="medium">The stuff.</param>
    /// <param name="findsWhatIsTurned">Whether the scene finds the light the stuff turns aside for itself, as one
    /// that follows bounced light does where the surface casts a shadow; see
    /// <see cref="EmittedToward{TS}"/>.</param>
    public VolumeLight(Surface surface, Medium medium, bool findsWhatIsTurned = false)
    {
        _surface = surface;
        _medium = medium;
        _findsWhatIsTurned = findsWhatIsTurned;
        _bent = Bent(surface);

        BoundingBox box = surface.BoundingBox;

        _corner = box.Minimum;
        _span = box.Maximum - box.Minimum;
        _density = new float[Across * Across * Across];
        _along = new float[_density.Length];
        _up = new float[Across * Across];
        _across = new float[Across];

        // How big the box is in the world: its own size, times how much the surface's placement
        // in the world stretches space -- its own transform and every group's round it.  Volume scales by
        // the determinant, and the density function is written in the surface's own space while the light
        // has to be right in the world's.  Taken from the surface's own transform alone, a fire in a group
        // scaled to half kept its full-size light: eight times what its glow showed.
        Vector right = surface.DirectionToWorld(new Vector(1, 0, 0));
        Vector up = surface.DirectionToWorld(new Vector(0, 1, 0));
        Vector ahead = surface.DirectionToWorld(new Vector(0, 0, 1));
        double boxVolume = Math.Abs(_span.X * _span.Y * _span.Z) * Math.Abs(right.Dot(up.Cross(ahead)));

        _volume = boxVolume / _density.Length;

        // How close a point may get to one of these samples before the sample stops being a fair
        // stand-in for it.  Each sample speaks for a piece of the box, not for a point, and the inverse
        // square of a *point* runs away to infinity as something approaches it -- so a floor an inch
        // from a fire came out with a searing white spot on it where one sample happened to land near.
        // A piece a twelfth of the box each way holds a finite amount of stuff spread over a finite space,
        // and nothing can be nearer to all of it than its own size; this is the radius of a ball of that
        // volume, which is the honest floor.
        _nearest = Math.Cbrt(boxVolume / (12 * 12 * 12) * 3 / (4 * Math.PI));
        Size = Math.Cbrt(boxVolume);
        Samples = 24;

        // A box without any thickness holds nothing.
        if (boxVolume <= 0)
            return;

        Measure();
        Weigh(StopsItsOwnLight ? WaysOutOf(right, up, ahead) : null);
    }

    // Whether the stuff stops any of the light it gives off that nothing else will find.
    private bool StopsItsOwnLight => _medium.Absorbs || (_findsWhatIsTurned && _medium.Scatters);

    /// <summary>
    /// This method measures how thick the stuff is in the middle of every part of the box, nought where that is
    /// outside the surface.  A line is followed through the box for each row of parts, so that the surface is asked
    /// where it begins and ends along the row once, rather than of every part in turn whether it holds it.
    /// </summary>
    private void Measure()
    {
        Parallel.For(0, Across, x =>
        {
            for (int y = 0; y < Across; y++)
            {
                // Set off from a box's length short of it, so as to be outside whatever is in it.
                Ray row = new (PlaceIn(x, y, -Across, 0.5, 0.5, 0), new Vector(0, 0, 1));

                foreach ((double into, double outOf) in Containment.RunsWithin(_surface, row))
                {
                    int first = Math.Max(0, (int) Math.Ceiling((into / _span.Z - 1) * Across - 0.5));
                    int last = Math.Min(Across - 1, (int) Math.Floor((outOf / _span.Z - 1) * Across - 0.5));

                    for (int z = first; z <= last; z++)
                        _density[PartAt(x, y, z)] = (float) _medium.DensityAt(PlaceIn(x, y, z, 0.5, 0.5, 0.5));
                }
            }
        });
    }

    /// <summary>
    /// This method adds up what each part is worth looking at: along every row, up every slab of rows, and across the
    /// box from slab to slab.
    /// </summary>
    /// <param name="waysOut">The ways out to weigh the parts by, or <c>null</c> when all their light leaves.</param>
    private void Weigh(Vector[] waysOut)
    {
        Parallel.For(0, Across, x =>
        {
            float slab = 0;

            for (int y = 0; y < Across; y++)
            {
                float row = 0;

                for (int z = 0; z < Across; z++)
                {
                    int part = PartAt(x, y, z);

                    if (_density[part] > 0)
                        row += (float) (_density[part] * (waysOut is null ? 1 : ShareLeaving(x, y, z, waysOut)));

                    _along[part] = row;
                }

                _up[x * Across + y] = slab += row;
            }
        });

        float total = 0;

        for (int x = 0; x < Across; x++)
            _across[x] = total += _up[x * Across + Across - 1];
    }

    /// <summary>
    /// This method returns ways out of the stuff to look along, spread evenly over the world, each as a vector in the
    /// surface's own space that reaches out of the box from anywhere in it.
    /// </summary>
    /// <param name="right">What one along X comes to in the world.</param>
    /// <param name="up">What one along Y does.</param>
    /// <param name="ahead">What one along Z does.</param>
    private Vector[] WaysOutOf(Vector right, Vector up, Vector ahead)
    {
        // As far as its three sides laid end to end is out of the box, whichever way is taken.
        _farEnough = right.Magnitude * _span.X + up.Magnitude * _span.Y + ahead.Magnitude * _span.Z;
        double each = _farEnough / right.Dot(up.Cross(ahead));
        (Vector x, Vector y, Vector z) = (up.Cross(ahead) * each, ahead.Cross(right) * each, right.Cross(up) * each);

        return Enumerable.Range(0, WaysOut)
            .Select(way =>
            {
                double height = 1 - (2 * way + 1.0) / WaysOut;
                double wide = Math.Sqrt(1 - height * height);
                double angle = way * 2.399963229728653;
                Vector heading = new (wide * Math.Cos(angle), height, wide * Math.Sin(angle));

                return new Vector(heading.Dot(x), heading.Dot(y), heading.Dot(z));
            })
            .ToArray();
    }

    /// <summary>
    /// This method returns about how much of the light given off in one part leaves the stuff, on average over the
    /// ways out and the three colors.
    /// <para>
    /// The stuff is taken as half as thick as it is, which picks places somewhat deeper than the light comes from.  It
    /// costs little, and a place whose light gets out only by a way between those looked along is then picked rather
    /// too seldom instead of next to never, so that no sample ever stands for a great deal of light.  Nothing but how
    /// evenly the samples share the light hangs on any of this, which is why a bent surface can be taken unbent.
    /// </para>
    /// </summary>
    private double ShareLeaving(int x, int y, int z, Vector[] waysOut)
    {
        Point place = PlaceIn(x, y, z, 0.5, 0.5, 0.5);
        double leaving = 0;

        foreach (Vector way in waysOut)
        {
            RgbSpectrum left = Left<RgbSpectrum>(StuffAlong(place, place + way) * _farEnough * 0.5);

            leaving += left.Average;
        }

        return leaving / waysOut.Length;
    }

    /// <summary>
    /// This method returns how much of the stuff's own light is left to it past a given amount of the stuff.
    /// </summary>
    private TS Left<TS>(double thickness)
        where TS : struct, ISpectrum<TS>
    {
        TS left = _medium.UnabsorbedBy<TS>(thickness);

        return _findsWhatIsTurned ? left * _medium.UnturnedBy<TS>(thickness) : left;
    }

    /// <summary>
    /// This property holds how big the glow is in the world: the side of a cube as big as the box it was measured
    /// over.  It is the length that turns the odds of picking a place in the glow, per unit of volume, into odds that
    /// can be weighed against a direction's -- see <see cref="WeightOf"/>.
    /// </summary>
    public double Size { get; }

    /// <summary>
    /// This method returns what one of this light's ways of reaching a place in it weighs, against a rough surface's
    /// looking toward it, in sharing the glow between the two: the light's samples times the odds of picking the
    /// place, per unit of volume, times the square of its distance and the glow's size.  The odds of looking are per
    /// unit of solid angle, and looking walks a whole run through the glow, so a length is wanted to weigh the two
    /// alike: taken as one unit of whatever the scene was written in, the split between them shifted with the unit.
    /// </summary>
    /// <param name="odds">The odds of picking the place, per unit of volume in the world.</param>
    /// <param name="distance">How far the place is from where it is seen from.</param>
    /// <returns>The weight.</returns>
    public double WeightOf(double odds, double distance) => SampleCount * odds * distance * distance * Size;

    /// <summary>
    /// This property reports whether there is anything here to light with.  A medium that emits
    /// nothing, or one whose density came out at nought everywhere, is not a light and should not be
    /// added to a scene as one.
    /// </summary>
    public bool Lights => _across[Across - 1] > 0;

    /// <summary>
    /// This property notes how many places this light is looked at from.
    /// </summary>
    public override int SampleCount => Samples;

    /// <summary>
    /// This property notes that a ray can meet this light -- a glowing stuff, which shows in a mirror like anything
    /// else.
    /// </summary>
    public override bool CanBeSeen => true;

    /// <summary>
    /// A smooth surface's highlight from a glow takes what each sample delivers -- the glow's own color, fading with
    /// distance as all its light does -- as the diffuse light does.  Taken from the light's color as a whole, it was
    /// white and as bright from across a room as from an inch away: a fire put a gray sheen on a polished floor.
    /// </summary>
    protected internal override bool HighlightsBySample => true;

    /// <summary>
    /// This method answers where the middle of the stuff lies, for the one caller that wants a light
    /// as a single place rather than as a spread.
    /// </summary>
    /// <param name="point">The point being lit.</param>
    /// <returns>Which way the middle of the stuff lies, and how far off.</returns>
    public override (Vector Direction, double Distance) TowardFrom(Point point)
    {
        Point middle = _surface.SurfaceToWorld(_corner + _span * 0.5);
        Vector toward = middle - point;

        return (toward.Unit, toward.Magnitude);
    }

    /// <summary>
    /// This method works out one of the places this light is looked at from: a point somewhere in the
    /// stuff, chosen in proportion to how much stuff is there.
    /// </summary>
    /// <param name="point">The point being lit.</param>
    /// <param name="index">Which sample this is.</param>
    /// <param name="normal">The surface normal, which a volume has no use for.</param>
    /// <returns>The sample, carrying the color the stuff is at that place.</returns>
    public override LightSample SampleToward(Point point, int index, Vector normal = null)
    {
        // A lattice: the samples are spread evenly across the box, as evenly up it, and as evenly along it, no two of
        // them ever equally far any of the three ways.  The middle of them is then the middle of the stuff however
        // few they are; it needs nothing remembered between them; and it is the same pattern at every point, or that
        // pattern moved along by a fixed function of the point, which is what keeps a render the same twice over.
        double first = (index + 0.5) / Samples;
        double second = ((long) index * _steps.Up % Samples + 0.5) / Samples;
        double third = ((long) index * _steps.Along % Samples + 0.5) / Samples;

        return SampleAt(point, Varied(first, point, 0), Varied(second, point, 1), Varied(third, point, 2));
    }

    /// <summary>
    /// This method works out how far on each sample is from the one before it, up the stuff or along it: the whole
    /// number nearest a given share of them all that has no factor in common with how many they are, since only by
    /// such a step do they come to each of as many places before they come to any of them again.
    /// </summary>
    /// <param name="samples">How many samples there are.</param>
    /// <param name="share">The share, irrational, so that no few of them ever line up.</param>
    /// <returns>The step.</returns>
    private static int StepNear(int samples, double share)
    {
        // One always serves.
        return Enumerable.Range(1, Math.Max(1, samples - 1))
            .Where(step => CommonFactor(step, samples) == 1)
            .DefaultIfEmpty(1)
            .MinBy(step => Math.Abs(step - samples * share));
    }

    // The greatest number that goes into both.
    private static int CommonFactor(int one, int other) => other == 0 ? one : CommonFactor(other, one % other);

    /// <summary>
    /// This method picks a place anywhere in the stuff for a photon to set off from, in proportion to how
    /// much stuff is there.
    /// </summary>
    /// <param name="point">Where the light is looked at from.</param>
    /// <param name="first">How far across the stuff, between nought and one.</param>
    /// <param name="second">How far up it.</param>
    /// <param name="third">How far along it.</param>
    /// <returns>The sample.</returns>
    public override LightSample PhotonSample(Point point, double first, double second, double third) =>
        SampleAt(point, first, second, third);

    /// <summary>
    /// This method picks a sample: a part of the box as often as it is worth looking at, and anywhere in it as often as
    /// anywhere else there.  The first number says how far across the box, the second how far up what is there, and
    /// the third how far along what is there of that.
    /// <para>
    /// **Each way needs a number of its own.**  The parts are numbered along the box first, then up it, then across,
    /// and samples picking theirs by one number, set evenly down the list, are spread evenly across it but not along
    /// it: twenty-four picking from a list of twelve each way were all at one end, and a glowing ball's light came
    /// from its edge; and moved together from point to point, for a picture that is to be denoised, they went from
    /// one end to the other together, and a floor close by came out in blotches.
    /// </para>
    /// </summary>
    private LightSample SampleAt(Point point, double first, double second, double third)
    {
        (int x, double alongX) = PickAmong(_across, 0, first);
        (int y, double alongY) = PickAmong(_up, x * Across, second);
        (int z, double alongZ) = PickAmong(_along, PartAt(x, y, 0), third);
        Point local = PlaceIn(x, y, z, alongX, alongY, alongZ);
        Point where = _surface.SurfaceToWorld(local);
        Vector toward = where - point;
        double distance = toward.Magnitude;
        double odds = OddsOf(x, y, z);

        // The whole of the energy is here, and it is worked out rather than tuned.  A Lambertian
        // surface under an irradiance E gives back E/π, and this renderer's shading multiplies the
        // light's color by the pigment and the cosine and nothing else -- so what a sample must carry
        // is the irradiance its share of the stuff delivers, divided by π: what a place gives off, over
        // how likely the place was to have been picked at all.  The inverse square is here and nowhere else,
        // which is why this light must never also be given a fade distance -- that would apply it
        // twice.
        double reach = Math.Max(distance, _nearest);
        Color carried = _medium.EmissionAt(local) * (_density[PartAt(x, y, z)] / (odds * Math.PI * reach * reach));

        return new LightSample(
            toward.Unit, distance, 1, carried, odds, Within: StuffBetween(point, local, where, distance));
    }

    /// <summary>
    /// This method picks one of a row of parts, or of rows, or of slabs, as often as it is worth looking at.
    /// </summary>
    /// <param name="running">The running totals to pick by.</param>
    /// <param name="start">Where the row begins among them.</param>
    /// <param name="number">The number to pick by, from nothing up to one.</param>
    /// <returns>Which it is, and how far through it the number fell.</returns>
    private static (int Which, double Along) PickAmong(float[] running, int start, double number)
    {
        double wanted = number * running[start + Across - 1];
        int low = 0, high = Across - 1;

        while (low < high)
        {
            int middle = (low + high) / 2;

            if (running[start + middle] > wanted)
                high = middle;
            else
                low = middle + 1;
        }

        double before = low > 0 ? running[start + low - 1] : 0;
        double worth = running[start + low] - before;

        if (worth > 0)
            return (low, Math.Clamp((wanted - before) / worth, 0, 1));

        // Rounding alone comes here, the number being less than one: the end of the last that is worth anything.
        while (low > 0 && running[start + low] <= running[start + low - 1])
            low--;

        return (low, 1);
    }

    /// <summary>
    /// This method returns how much of the stuff lies between a point and a place in it, as a length: how thick it is
    /// along the way, added up over the way.  It is added up part by part from what was measured to begin with,
    /// rather than asked of the medium again, since it is wanted for every sample of every point lit, and a density
    /// made of noise takes longer to ask about a few times than the rest of a sample takes in all.
    /// </summary>
    /// <param name="point">The point, in the world.</param>
    /// <param name="local">The place in the stuff, in the surface's own space.</param>
    /// <param name="where">The same place, in the world.</param>
    /// <param name="distance">How far apart they are, in the world.</param>
    /// <returns>The density along the way times how far that is; nought for stuff that stops no light.</returns>
    private double StuffBetween(Point point, Point local, Point where, double distance)
    {
        // Asked this way round, a point that is no number at all, off a surface with no facing to it, is no way off.
        if (!(distance > 0) || (!_medium.Absorbs && !_medium.Scatters))
            return 0;

        // A straight way stays straight in the surface's own space, and as even -- unless the surface is bent, when it
        // is taken in short steps, each of them straight enough.
        if (!_bent)
            return StuffAlong(local, _surface.WorldToSurface(point)) * distance;

        const int steps = 32;
        double total = 0;
        Point from = local;

        for (int step = 1; step <= steps; step++)
        {
            Point to = _surface.WorldToSurface(where + (point - where) * ((double) step / steps));

            total += StuffAlong(from, to);
            from = to;
        }

        return total * distance / steps;
    }

    /// <summary>
    /// This method returns how thick the stuff is, on average, along a straight run in the surface's own space, going
    /// from part to part of the box as the run crosses them: nought past the box's edge, and outside the surface.
    /// </summary>
    private double StuffAlong(Point from, Point to)
    {
        Run x = new (from.X, to.X, _corner.X, _span.X), y = new (from.Y, to.Y, _corner.Y, _span.Y),
            z = new (from.Z, to.Z, _corner.Z, _span.Z);
        double along = Math.Max(0, Math.Max(x.Into, Math.Max(y.Into, z.Into)));
        double end = Math.Min(1, Math.Min(x.OutOf, Math.Min(y.OutOf, z.OutOf)));
        double total = 0;

        if (along >= end)
            return 0;

        x.StartAt(along);
        y.StartAt(along);
        z.StartAt(along);

        while (true)
        {
            double next = Math.Min(end, Math.Min(x.Next, Math.Min(y.Next, z.Next)));

            total += _density[PartAt(x.Part, y.Part, z.Part)] * (next - along);

            if (next >= end)
                return total;

            along = next;

            if (!(x.Next <= next ? x.StepOn() : y.Next <= next ? y.StepOn() : z.StepOn()))
                return total;
        }
    }

    /// <summary>
    /// This structure follows a run through the parts of the box one way of the three.
    /// </summary>
    private struct Run
    {
        private readonly double _from;
        private readonly double _rate;

        /// <summary>
        /// Which part the run is in.
        /// </summary>
        internal int Part { get; private set; }

        /// <summary>
        /// How far along the run it comes into the box, this way.
        /// </summary>
        internal double Into { get; }

        /// <summary>
        /// How far along the run it leaves the box, this way.
        /// </summary>
        internal double OutOf { get; }

        /// <summary>
        /// How far along the run it goes on into the next part.
        /// </summary>
        internal double Next { get; private set; }

        internal Run(double from, double to, double corner, double span)
        {
            _from = (from - corner) / span * Across;
            _rate = (to - from) / span * Across;

            if (_rate == 0)
                (Into, OutOf) = _from is >= 0 and <= Across ? (0, 1) : (1, 0);
            else
            {
                (double one, double other) = (-_from / _rate, (Across - _from) / _rate);

                (Into, OutOf) = one < other ? (one, other) : (other, one);
            }
        }

        internal void StartAt(double along)
        {
            Part = Math.Clamp((int) Math.Floor(_from + _rate * along), 0, Across - 1);
            Next = After();
        }

        /// <summary>
        /// This method goes on into the next part.
        /// </summary>
        /// <returns><c>false</c> when there is none.</returns>
        internal bool StepOn()
        {
            Part += Math.Sign(_rate);
            Next = After();

            return Part is >= 0 and < Across;
        }

        private readonly double After() => _rate == 0
            ? double.PositiveInfinity
            : ((_rate > 0 ? Part + 1 : Part) - _from) / _rate;
    }

    // Whether the surface is bent, or stands in something that is; see Deformation.
    private static bool Bent(Surface surface)
    {
        for (Surface here = surface; here is not null; here = here.Parent)
        {
            if (here.Deformation is not null)
                return true;
        }

        return false;
    }

    /// <summary>
    /// This method returns the color this light carries along one of its samples, which for a volume
    /// differs from place to place: a flame is white at the heart and red at the tip.
    /// </summary>
    /// <param name="sample">The sample being asked about.</param>
    /// <returns>The color the stuff is where that sample was taken.</returns>
    public override Color ColorFor(LightSample sample)
    {
        return sample.Carried is null ? Color : sample.Carried * Color;
    }

    /// <summary>
    /// This method returns the light this light sends along one of its samples: what the stuff gives off there, less
    /// what the rest of the stuff in the way takes of it.
    /// <para>
    /// **A glow stands in its own light.**  Whoever looks into a thick one sees only as far as its stuff lets light
    /// through, and the light it gives its surroundings is that same light: until it was charged for the way out, a
    /// ball of stuff eight times too thick to see through lit a floor with ten times the light it showed.
    /// </para>
    /// <para>
    /// **What the stuff turns aside is not taken off**, unless the scene will find it.  Light turned aside
    /// goes on to leave the stuff some other way, and lights the same surroundings: a ball that turns light
    /// aside and absorbs none gives all of its light, however thick.  Bounced light finds that light for itself,
    /// looking into the glow and seeing it lit from within -- unless the glow's surface casts no shadow, as most say,
    /// for that it passes by.
    /// </para>
    /// </summary>
    /// <typeparam name="TS">The kind of light being carried.</typeparam>
    /// <param name="sample">The sample being asked about.</param>
    /// <returns>The light along it.</returns>
    public override TS EmittedToward<TS>(LightSample sample)
    {
        TS light = base.EmittedToward<TS>(sample);

        return sample.Within > 0 ? light * Left<TS>(sample.Within) : light;
    }

    /// <summary>
    /// This method returns how much of a sample's light its own stuff does not turn aside on the way, for a place in
    /// the stuff itself, where light turned aside is followed as light turned aside -- all of it, when that has been
    /// taken off the light already.
    /// </summary>
    /// <typeparam name="TS">The kind of light being carried.</typeparam>
    /// <param name="sample">The sample being asked about.</param>
    /// <returns>The fraction of each band.</returns>
    internal TS LeftUnturned<TS>(LightSample sample)
        where TS : struct, ISpectrum<TS>
    {
        return _findsWhatIsTurned ? TS.White : _medium.UnturnedBy<TS>(sample.Within);
    }

    /// <summary>
    /// This property holds the stuff that glows.
    /// </summary>
    public Medium Medium => _medium;

    /// <summary>
    /// This property holds the surface the glowing stuff fills.
    /// </summary>
    public Surface Surface => _surface;

    /// <summary>
    /// This method returns how likely this light is to pick a place as one of its samples, per unit of
    /// volume in the world.  A place is picked by first picking its part of the box and then anywhere within it, so
    /// the odds are those of the part, spread over that much volume.
    /// Nought outside the surface, and in the parts taken to be outside it.
    /// </summary>
    /// <param name="point">The place, in the world.</param>
    /// <param name="timeIndex">Which instant of the shutter's opening the place is asked about at.</param>
    /// <returns>The odds, per unit of volume.</returns>
    public double OddsAt(Point point, int timeIndex = 0)
    {
        Point local = _surface.WorldToSurface(point, timeIndex);
        int x = (int) Math.Floor((local.X - _corner.X) / _span.X * Across);
        int y = (int) Math.Floor((local.Y - _corner.Y) / _span.Y * Across);
        int z = (int) Math.Floor((local.Z - _corner.Z) / _span.Z * Across);

        return x is < 0 or >= Across || y is < 0 or >= Across || z is < 0 or >= Across ? 0 : OddsOf(x, y, z);
    }

    /// <summary>
    /// This method returns the odds of picking a place in one part of the box, per unit of volume in the world:
    /// those of picking its slab, times those of picking its row there, times those of picking it there, all read from
    /// the very totals the picking goes by.
    /// </summary>
    private double OddsOf(int x, int y, int z)
    {
        double odds = Share(_across, 0, x) * Share(_up, x * Across, y) * Share(_along, PartAt(x, y, 0), z);

        return odds / _volume;

        static double Share(float[] running, int start, int which)
        {
            double total = running[start + Across - 1];
            double before = which > 0 ? running[start + which - 1] : 0;

            return total > 0 ? (running[start + which] - before) / total : 0;
        }
    }

    // Where one part of the box is in the lists of them all.
    private static int PartAt(int x, int y, int z) => (x * Across + y) * Across + z;

    /// <summary>
    /// This method returns a place inside one part of the box, in the surface's own space.
    /// </summary>
    private Point PlaceIn(int x, int y, int z, double alongX, double alongY, double alongZ)
    {
        return new Point(
            _corner.X + _span.X * (x + alongX) / Across,
            _corner.Y + _span.Y * (y + alongY) / Across,
            _corner.Z + _span.Z * (z + alongZ) / Across);
    }
}
