using RayTracer.Basics;
using RayTracer.Extensions;
using RayTracer.Core;
using RayTracer.Pigments;

namespace RayTracer.Geometry;

/// <summary>
/// This is the base class for all pieces of geometry.
/// </summary>
public abstract class Surface : NamedThing
{
    private static long _surfacesMade;

    /// <summary>
    /// This property carries the order in which this surface came into being, and exists to settle
    /// which of two surfaces is shaded when a ray meets both at exactly the same distance.
    /// <para>
    /// Such a tie is commoner than it sounds -- two solids meeting exactly at a face, a cube
    /// subtracted from another so that their sides are coplanar -- and something has to decide it.
    /// What decided it before was the order the crossings happened to be handed to the sorter, which
    /// is to say nothing decided it: <c>List.Sort</c> is not a stable sort, so equal keys come out in
    /// whatever order the sort's own bookkeeping left them.  Change how the geometry is walked and the
    /// answer changes.  That was measurable -- reversing the walk over a group's children moved two
    /// pixels of one gallery scene, and introducing the tree of boxes moved two others.
    /// </para>
    /// <para>
    /// Counting surfaces as they are built gives an order that is the order they are written in, since
    /// a scene file is read once, start to finish, on one thread.  So the tie goes to whichever surface
    /// the author mentioned first, which is at least a reason, and it is the same reason on every run
    /// however the geometry is arranged for searching.
    /// </para>
    /// </summary>
    internal long Ordinal { get; } = Interlocked.Increment(ref _surfacesMade);

    /// <summary>
    /// This property holds a reference to the parent of the surface if there is one.
    /// </summary>
    public Surface Parent { get; set; }

    /// <summary>
    /// This property holds the seed for any randomness to use.
    /// If it is not specified, default randomness will be used where needed.
    /// </summary>
    public int? Seed { get; set; }

    /// <summary>
    /// This holds the material for the surface.
    /// </summary>
    public Material Material { get; set; }

    /// <summary>
    /// This property suppresses shadow detection on this object.
    /// </summary>
    public bool NoShadow { get; set; }

    /// <summary>
    /// This property says that this object turns none of the photons of a scene's caustics: they, and a
    /// shadow ray, go straight past it as a shadow ray always has.  It is for a flat pane, whose two faces
    /// bend light back the way it came, so that the straight line is exact.
    /// </summary>
    public bool NoCaustics { get; set; }

    /// <summary>
    /// This property says that the sky comes into a room through this object -- a window's glass, a sash, or
    /// the cube cut out of a wall for a window or a door -- so that a sky light looks through it from inside
    /// (see <see cref="Core.SkyPortals"/>).  The opening is the middle of the object's box, between its two
    /// widest sides.  It changes nothing about the object itself.
    /// </summary>
    public bool OpensToTheSky { get; set; }

    /// <summary>
    /// This property holds the weather this surface says it has been out in, if it says so; see
    /// <see cref="Core.Weather"/>.  It reaches every part of a group or object that says it.
    /// </summary>
    public Weather Weather { get; set; }

    /// <summary>
    /// This property holds the weather that reaches this surface, its own or the nearest round it, settled
    /// before rendering by <see cref="WeatherSettler"/>.
    /// </summary>
    internal Weather SettledWeather { get; set; }

    /// <summary>
    /// This property holds an optional bounding box for the group.
    /// </summary>
    public BoundingBox BoundingBox { get; set; }

    /// <summary>
    /// This property notes that this surface is shared among instances and has already been made
    /// ready.
    /// <para>
    /// **This is not a general "already prepared" flag, and it must not become one.**  Getting a
    /// surface ready twice is otherwise perfectly allowed -- a caller may change something and ask
    /// again, and a test does exactly that -- but a *shared* shape is reached once by every instance
    /// pointing at it, and the second time round its box would be padded a second time.
    /// </para>
    /// </summary>
    internal bool SharedAndReady { get; set; }

    /// <summary>
    /// This property holds what the scene said about where this surface goes in terms of the things
    /// beside it, rather than in numbers, or <c>null</c> when it was simply put somewhere.  See
    /// <see cref="Placement"/> for why it is carried rather than worked out where it was written.
    /// </summary>
    public List<Placement> Placements { get; set; }

    /// <summary>
    /// This property holds how many places the stuff inside this surface is looked at from when
    /// it lights the scene, or <c>null</c> when it does not light the scene at all.
    /// <para>
    /// A glowing medium is otherwise seen and not felt: it adds its light to rays that pass
    /// through it, so a flame is bright to look at, and nothing carries that light out to the
    /// ground.  Saying this turns the stuff inside into a light as well.
    /// </para>
    /// </summary>
    public int? GivesLightSamples { get; set; }

    /// <summary>
    /// This property holds a description of the hair this surface grows, or <c>null</c> if it grows
    /// none.  See <see cref="Geometry.Hair"/>.
    /// </summary>
    public HairGrowth HairGrowth { get; set; }

    /// <summary>
    /// This property holds the hair this surface grows, once it has been readied for rendering and
    /// grown it.
    /// <para>
    /// **The hair is found through the surface rather than standing beside it**, so that wherever the
    /// surface goes, the hair goes too: it is hit when the surface is asked about a ray, and boxed in
    /// with it when something holding the surface asks where it is.  Only what the surface really
    /// covers leaves it out -- placing one thing atop another should set it on the other's skin, not
    /// on the tips of its fur.
    /// </para>
    /// </summary>
    public Hair Hair { get; private set; }

    /// <summary>
    /// This property holds how the surface is bent along a spline, or <c>null</c> if it is not.  The bend is done in
    /// the surface's own space, before its transforms: they place the bent shape.  See <see cref="Geometry.Deformation"/>.
    /// </summary>
    public Deformation Deformation { get; set; }

    /// <summary>
    /// This property holds the transform for the surface for converting from world to
    /// surface space.
    /// </summary>
    public Matrix Transform
    {
        get => _transform;
        set
        {
            _transform = value;

            if (_inverseTransform.IsValueCreated)
                _inverseTransform = new Lazy<Matrix>(CreateInverseTransform);
        }
    }

    /// <summary>
    /// This property holds a recipe for where this surface stands part way through the shutter's
    /// opening, or null if it holds still.  It is given a fraction, nothing at the moment the
    /// shutter opens and one as it closes, and answers with the motion to lay over the surface's
    /// own transform.
    /// <para>
    /// It is a recipe rather than a matrix because a motion cannot be worked out until it is known
    /// how many instants the shutter will be sampled at, and that is the camera's business, settled
    /// long after the scene is read.
    /// </para>
    /// </summary>
    public Func<double, Matrix> MotionAt { get; set; }

    /// <summary>
    /// This property holds what the scene says of this surface as a body -- a thing moved by gravity, the air, what
    /// it strikes and what it is tied to -- or null if its transforms alone say where it stands.
    /// </summary>
    public Core.Physics.Body Body { get; set; }

    /// <summary>
    /// This property holds the two named places this surface is stretched between, or null if its transforms alone
    /// say where it stands: a connecting rod between its crosshead and its crank pin.
    /// </summary>
    public Span Span { get; set; }

    /// <summary>
    /// This property notes whether this surface moves while the shutter is open.
    /// </summary>
    public bool Moves => _movingTransforms is not null;

    /// <summary>
    /// This property holds the instants the camera looks at, kept while preparing so that a surface
    /// holding others within it may hand them on to its children.
    /// </summary>
    protected double[] SampleTimes { get; private set; }

    /// <summary>
    /// This property provides every place this surface stands while the shutter is open -- just
    /// the one, if it holds still.  A parent gathering its children into a bounding box needs all
    /// of them, since a box drawn around where a thing starts would have the group turn away rays
    /// that should have found it further along its travels.
    /// </summary>
    public IEnumerable<Matrix> TransformsThroughShutter =>
        _movingTransforms ?? [Transform];

    /// <summary>
    /// This property provides the inverse of the surface's transform.
    /// </summary>
    private Matrix InverseTransform => _inverseTransform.Value;

    /// <summary>
    /// This property provides the transposed inverse of the surface's transform.
    /// </summary>
    private Matrix TransformedInverseTransform => _transposedInverseTransform.Value;

    private Matrix _transform;
    private Lazy<Matrix> _inverseTransform;
    private Lazy<Matrix> _transposedInverseTransform;
    private Matrix[] _movingTransforms;
    private Matrix[] _movingInverses;
    private Matrix[] _movingTransposedInverses;

    /// <summary>
    /// This method returns the inverse transform to use for a ray that sees the scene at the given
    /// instant.  A surface that holds still has but the one, whichever instant is asked for.
    /// </summary>
    internal Matrix InverseTransformAt(int timeIndex) =>
        _movingInverses is null ? InverseTransform : _movingInverses[timeIndex];

    /// <summary>
    /// This method returns the transposed inverse transform to use for a ray that sees the scene at
    /// the given instant, which is what carries a normal back out to the world.
    /// </summary>
    internal Matrix TransposedInverseTransformAt(int timeIndex) =>
        _movingTransposedInverses is null
            ? TransformedInverseTransform
            : _movingTransposedInverses[timeIndex];

    protected Surface()
    {
        _transform = Matrix.Identity;
        _inverseTransform = new Lazy<Matrix>(CreateInverseTransform);
        _transposedInverseTransform = new Lazy<Matrix>(CreateTransposedInverseTransform);
    }

    /// <summary>
    /// This method creates the inverse of our transformation matrix.
    /// </summary>
    /// <returns>The inverse of our transformation matrix.</returns>
    private Matrix CreateInverseTransform()
    {
        if (_transposedInverseTransform.IsValueCreated)
            _transposedInverseTransform = new Lazy<Matrix>(CreateTransposedInverseTransform);

        return _transform.Invert();
    }

    /// <summary>
    /// This method creates the transposed inverse of our transformation matrix.
    /// </summary>
    /// <returns>The transposed inverse of our transformation matrix.</returns>
    private Matrix CreateTransposedInverseTransform()
    {
        return InverseTransform.Transpose();
    }

    /// <summary>
    /// This method is called once prior to rendering to give the surface a chance to
    /// perform any expensive precomputing that will help ray/intersection tests go faster.
    /// </summary>
    public void PrepareForRendering() => PrepareForRendering(null);

    /// <summary>
    /// This method is called once prior to rendering to give the surface a chance to
    /// perform any expensive precomputing that will help ray/intersection tests go faster.
    /// </summary>
    /// <param name="sampleTimes">How far through the shutter's opening each of the camera's samples
    /// looks, or null when nothing is moving and there is but the one instant to see.</param>
    public void PrepareForRendering(double[] sampleTimes)
    {
        SampleTimes = sampleTimes;

        PrepareSurfaceForRendering();

        if (MotionAt is not null && sampleTimes is { Length: > 1 })
            BuildMotionTransforms(sampleTimes);

        if (BoundingBox is null)
        {
            BoundingBox = GetDefaultBoundingBox();
            _boxIsDerived = true;
        }

        BoundingBox?.Expand();

        // The bend is measured on the shape's own box.
        Deformation?.Prepare(this);

        // Last, since growing hair asks the surface where rays cross it, and that takes everything
        // above.  Once only: a surface readied again keeps the hair it has.
        if (HairGrowth is not null && Hair is null)
        {
            Hair = Hair.Grow(this, HairGrowth);

            Hair.PrepareForRendering();
        }
    }

    /// <summary>
    /// This method stands a surface that has been prepared somewhere else, moving as it is said to: a body, once the
    /// world has moved it to where it stands at the frame's time and worked out how it moves through the frame.
    /// </summary>
    /// <param name="transform">Where it stands at the frame's instant.</param>
    /// <param name="motion">How it moves from there while the shutter is open, or null if it holds still.</param>
    internal void StandAt(Matrix transform, Func<double, Matrix> motion)
    {
        Transform = transform;
        MotionAt = motion;
        _movingTransforms = null;
        _movingInverses = null;
        _movingTransposedInverses = null;

        if (motion is not null && SampleTimes is { Length: > 1 })
            BuildMotionTransforms(SampleTimes);
    }

    /// <summary>
    /// This method returns where this surface stands in its parent's space at one of the instants the camera looks
    /// at: its transform, or, if it moves while the shutter is open, its transform at that instant.
    /// </summary>
    /// <param name="timeIndex">Which instant.</param>
    /// <returns>The transform at that instant.</returns>
    internal Matrix TransformAt(int timeIndex) => _movingTransforms is null ? Transform : _movingTransforms[timeIndex];

    /// <summary>
    /// This method works out again what this surface works out about the things inside it once they have been
    /// prepared, when some of them have since been moved -- a joint turned to aim, a rod stretched between its marks:
    /// its box, unless one was written for it, and, for a group, how its children are arranged for searching.  The
    /// things inside it must have been worked out again first.
    /// </summary>
    internal virtual void Resettle()
    {
        if (!_boxIsDerived)
            return;

        BoundingBox = GetDefaultBoundingBox();
        BoundingBox?.Expand();
        Deformation?.Prepare(this);
    }

    // Whether the box was worked out from the surface rather than written for it.
    private bool _boxIsDerived;

    /// <summary>
    /// This method works out where this surface stands at each instant the camera looks, and the
    /// matrices for carrying rays into its space and normals back out at each of them.
    /// <para>
    /// They are worked out once, here, rather than for every ray, which is the whole reason a ray
    /// carries which instant it sees the scene at rather than the instant itself: there are only
    /// ever as many places to stand as there are samples, so the inverting -- much the dearest part
    /// -- is done a handful of times for the whole render instead of millions.
    /// </para>
    /// </summary>
    /// <param name="sampleTimes">How far through the shutter's opening each of the camera's samples
    /// looks.</param>
    private void BuildMotionTransforms(double[] sampleTimes)
    {
        _movingTransforms = sampleTimes
            .Select(StandingAt)
            .ToArray();
        _movingInverses = _movingTransforms
            .Select(matrix => matrix.Invert())
            .ToArray();
        _movingTransposedInverses = _movingInverses
            .Select(matrix => matrix.Transpose())
            .ToArray();
    }

    // How far back toward where it stands at the shutter's opening a surface squashed flat part way through is
    // stood, as a share of the way.
    private const double ALittle = 1e-6;

    // Where this surface stands at one instant of the shutter.  One that its motion has squashed flat by then --
    // shrunk away to nothing before the shutter closes -- is stood a millionth of the way back toward where it was,
    // so that rays may still be carried into its space: as thin as makes no difference, seen face on as a flat thing
    // is, and, shrunk every way, too small to be met.
    private Matrix StandingAt(double fraction)
    {
        Matrix there = MotionAt(fraction) * Transform;

        return IsFlat(there) ? there * (1 - ALittle) + Transform * ALittle : there;
    }

    // Whether a transform squashes space flat, or so near it that only rounding says otherwise: a scale of nought
    // laid between two turns comes out so.  The space it leaves of a unit cube is measured against the most its
    // sides could enclose.
    private static bool IsFlat(Matrix transform)
    {
        Vector x = transform * new Vector(1, 0, 0), y = transform * new Vector(0, 1, 0), z = transform * new Vector(0, 0, 1);

        return Math.Abs(x.Cross(y).Dot(z)) <= 1e-15 * x.Magnitude * y.Magnitude * z.Magnitude;
    }

    /// <summary>
    /// This method is called once prior to rendering to give the surface a chance to
    /// perform any expensive precomputing that will help ray/intersection tests go faster.
    /// </summary>
    protected virtual void PrepareSurfaceForRendering() {}

    /// <summary>
    /// This method returns the region this surface really occupies, rather than the slightly generous
    /// one the ray tester is given.
    /// <para>
    /// **A surface built out of others has to work this out rather than unpad its own box.**  A group
    /// or a CSG takes its box from the boxes of its children, and those were padded before they were
    /// gathered -- so taking one whisker back off the outside leaves every child's whisker inside it,
    /// each already stretched by whatever transform carried it up.  The only answer that holds at
    /// every scale is to ask the children the same question all the way down.
    /// </para>
    /// </summary>
    /// <returns>The region this surface occupies, or <c>null</c> if it is unbounded.</returns>
    internal virtual BoundingBox TrueBoundingBox()
    {
        return BoundingBox?.WithoutPadding();
    }

    /// <summary>
    /// This method returns the box a child of ours occupies in <i>our</i> space, or <c>null</c> when
    /// the child cannot say where it is and so nothing may be ruled out on its behalf.
    /// <para>
    /// A child that moves is taken in every place it stands while the shutter is open, not merely
    /// where it starts.  A box drawn around its first position alone would turn away rays that ought
    /// to have found it further along its travels, and the thing would be cut off part way through
    /// its own blur.  Since a ray only ever sees one of the instants sampled, gathering exactly those
    /// is no approximation of the path swept -- it is the whole of what any ray can find.
    /// </para>
    /// </summary>
    /// <param name="surface">The child to place.</param>
    /// <param name="trueExtent">Whether to take the region it really covers, padding taken off, and its
    /// hair left out, rather than the box the ray tester is given.</param>
    /// <returns>The box it occupies here, or <c>null</c> if it has none.</returns>
    internal static BoundingBox BoxAround(Surface surface, bool trueExtent = false)
    {
        BoundingBox box = new ();

        // The hair is in the surface's own space, under a transform of its own that undoes the
        // surface's -- see Hair.
        BoundingBox hair = trueExtent || surface.Hair is null ? null : BoxAround(surface.Hair);

        foreach (Matrix transform in surface.TransformsThroughShutter)
        {
            if (hair is not null)
                box.Add(hair.TransformedBy(transform));

            if (surface.BoundingBox != null)
            {
                // Taken back to the surface's real extent, and taken back *here* rather than
                // afterward, since the padding goes on before the transform and is stretched by it.
                // A bent shape occupies the box it is bent into.
                BoundingBox mine = surface.Deformation?.OuterBox is { } bent ? bent
                    : trueExtent ? surface.TrueBoundingBox()
                    : surface.BoundingBox;

                box.Add(mine.TransformedBy(transform));
            }
            // **A triangle names itself here rather than carrying a box, and that is deliberate.**
            // Giving it a GetDefaultBoundingBox of its own -- so this branch could go and the general
            // mechanism serve every surface alike -- was tried and measured, and it costs about thirty
            // percent of a height field: 0.854s against 1.123s, most of it in setup, because the field
            // is a hundred and thirty thousand triangles and each one then allocates and fills a box
            // that only its parent ever reads.  The renders are identical, so this buys nothing.
            //
            // Three other explanations for that cost were tried and were all wrong, which is worth
            // recording: it is not the padding (an exact, unpadded box saved 0.07s of it), and it is
            // not the box being tested against the triangle on the way in -- skipping that test on
            // both the ordinary and the shadow path changed nothing measurable.  It is the making of
            // the boxes, not the using of them.
            //
            // So a triangle is the one shape whose extent is worked out here instead: three points a
            // parent can gather, with nothing kept per triangle.
            else if (surface is Triangle triangle)
            {
                box.Add(transform * triangle.Point1);
                box.Add(transform * triangle.Point2);
                box.Add(transform * triangle.Point3);
            }
            else
                return null;
        }

        // Empty is returned as empty rather than as nothing, for the same reason a group returns an
        // empty box for having nothing in it: a child that occupies no region can be hit by no ray,
        // where a child with no box at all has to be treated as though it could be hit by any of
        // them.  Returning null here put the second meaning on the first case, and since a group is
        // unbounded the moment any child is, that one wrong answer travelled all the way up.
        return box;
    }

    /// <summary>
    /// This property reports how far off itself this surface needs a ray to start, as a multiple of
    /// the usual nudge.
    /// <para>
    /// A ray cast *from* a surface -- toward a light, or as a reflection -- starts from the hit point
    /// moved a millionth of a unit along the normal, and that nudge is the whole of what keeps the
    /// surface from blocking its own light.  A millionth is ample for a shape whose crossing is
    /// written down in closed form, since the point is then as exact as the arithmetic allows.  It is
    /// not always enough for one whose crossing has to be *solved for*: the solver's error can exceed
    /// the nudge, leaving the point fractionally inside, and every ray leaving it starts within the
    /// solid.  Such a surface says so here.
    /// </para>
    /// </summary>
    public virtual double SelfOffsetScale => 1;

    /// <summary>
    /// This property notes that the surface was given the default material when the scene was settled, nothing
    /// having dressed it -- or having dressed it only with decals over whatever it is handed (see
    /// <see cref="OwnBeforeTheDefault"/>).  A surface of a shape shared between places that wears the default wears,
    /// where a ray meets it, the material its holders gave that place instead: see <see cref="MaterialThrough"/>.
    /// </summary>
    internal bool WearsTheDefault { get; set; }

    /// <summary>
    /// This property holds what the surface had of its own when it was given the default: nothing, or a material
    /// that only adds decals to whatever it is handed.
    /// </summary>
    internal Material OwnBeforeTheDefault { get; set; }

    /// <summary>
    /// This method returns the material this surface wears where a ray met it through the given instances: its own,
    /// or, for a surface of a shared shape left the default, the material the nearest of the instances was dressed
    /// in by its holders -- with this surface's own decals over it, if it had any.  So a shape shared between two
    /// groups of different materials wears each group's where it stands in it, as weather does.
    /// </summary>
    /// <param name="portals">The instances the ray met the surface through.</param>
    /// <returns>The material.</returns>
    internal Material MaterialThrough(Portals portals)
    {
        // Before the scene is settled, a surface with nothing of its own is as undressed as one given the default.
        if (!WearsTheDefault && Material is not null)
            return Material;

        if (DressedThrough(portals) is not { } dressed)
            return Material;

        return Wearing(OwnBeforeTheDefault is null ? dressed : OwnBeforeTheDefault.HandedDownTo(dressed));
    }

    /// <summary>
    /// This method returns what the instances a shape was met through dress it in: the material of the innermost one
    /// dressed, with the decals of any between that only add decals to what they are handed (`material inherited`)
    /// laid over it, as a group hands its material down through such parts.  It is <c>null</c> if none of them is
    /// dressed and none adds decals.
    /// </summary>
    /// <param name="portals">The instances, innermost first.</param>
    /// <returns>The material, or <c>null</c>.</returns>
    private static Material DressedThrough(Portals portals)
    {
        for (Portals through = portals; !through.IsEmpty; through = through.Outward)
        {
            Surface instance = through.Through;

            if (instance.Material is not { } its)
                continue;

            if (!instance.WearsTheDefault)
                return its;

            // Decals over whatever dresses it from further out, or over the default it was settled with.
            if (instance.OwnBeforeTheDefault is { } decals)
                return DressedThrough(through.Outward) is { } beyond ? decals.HandedDownTo(beyond) : its;
        }

        return null;
    }

    /// <summary>
    /// This method returns the material this surface wears when dressed in the given one: that one, unless the
    /// surface has something of its own to add to whatever it wears, as a blob's components have their pigments.
    /// </summary>
    /// <param name="material">The material the surface is dressed in.</param>
    /// <returns>The material it wears.</returns>
    internal virtual Material Wearing(Material material) => material;

    /// <summary>
    /// This method returns how far, in the world, a ray cast from this surface sets off from it: the usual nudge
    /// times <see cref="SelfOffsetScale"/>.  A surface whose crossings are found to an accuracy in its own units
    /// says so here instead, since in the world that accuracy is as large as the surface is stretched -- a shape
    /// marched to a ten-thousandth and scaled up a thousandfold is found only to a tenth, and a nudge of a
    /// ten-thousandth left every ray from it starting inside it.
    /// </summary>
    /// <param name="timeIndex">Which instant of the shutter's opening the crossing was found at.</param>
    /// <param name="portals">The instances the surface was found through, if it was.</param>
    /// <returns>How far off itself a ray sets off.</returns>
    internal virtual double SelfOffsetAt(int timeIndex, Portals portals) => DoubleExtensions.Epsilon * SelfOffsetScale;

    /// <summary>
    /// This property holds how far, in the world, a place on this surface may lie from its own space's origin along any
    /// of its own axes: as far as its own box reaches along each, stretched as its space is along that one.  Nought for
    /// a surface that runs on for ever or has no box.  Worked out once, when first asked, which is while rendering: threads that ask at once
    /// each work out the same number, and a double is written whole.
    /// <para>
    /// **A crossing is found in the surface's own space, and rounded there.**  Its coordinates there are known only to
    /// a share of themselves, and carried out to the world that is a share of this -- so a surface scaled up a hundred
    /// and fifty million kilometers, the Ringworld's air, is found only to some hundredths of a millimeter wherever
    /// in the world the crossing lies, and a ray set off from it by less began, as often as not, behind it.  See
    /// <see cref="Intersection.SelfOffset"/>.
    /// </para>
    /// </summary>
    internal double ReachInTheWorld
    {
        get
        {
            double reach = _reachInTheWorld;

            if (double.IsNaN(reach))
                _reachInTheWorld = reach = MeasureTheReach();

            return reach;
        }
    }

    private double _reachInTheWorld = double.NaN;

    private double MeasureTheReach()
    {
        if (BoundingBox is not { IsEmpty: false } box)
            return 0;

        // Each axis by its own stretch: a height field's heights in its own units are not stretched as its width is,
        // and taken by the greatest stretch, a field twelve kilometers wide with heights to 891 reached 10,700 km.
        double x = ReachAlong(box.Minimum.X, box.Maximum.X, new Vector(1, 0, 0));
        double y = ReachAlong(box.Minimum.Y, box.Maximum.Y, new Vector(0, 1, 0));
        double z = ReachAlong(box.Minimum.Z, box.Maximum.Z, new Vector(0, 0, 1));

        return double.IsNaN(x + y + z) ? 0 : Math.Max(x, Math.Max(y, z));
    }

    /// <summary>
    /// This method returns how far along one of its own axes a surface's box reaches from its origin, in the world, or
    /// not a number for a box that runs to the end of the numbers there -- which is how a surface with no end on that
    /// axis draws one (text's outline does), and stands for no box at all.
    /// </summary>
    private double ReachAlong(double low, double high, Vector axis)
    {
        double most = Math.Max(Math.Abs(low), Math.Abs(high));

        return double.IsInfinity(most) || most > 1e100
            ? double.NaN
            : most * DirectionToWorld(axis).Magnitude;
    }

    /// <summary>
    /// This method returns how far above the place a ray met it a ray leaving this surface, on the side it faces,
    /// should set off, in the world and over and above the usual nudge: nothing, unless the surface is shaded as
    /// something rounder than it is (see <see cref="SmoothTriangle.RiseAt"/>).
    /// </summary>
    /// <param name="intersection">Where the ray met it.</param>
    /// <returns>How far to rise, or <c>null</c> for not at all.</returns>
    internal virtual Vector RiseAt(Intersection intersection) => null;

    /// <summary>
    /// This method returns, for a surface shaded at a normal other than its own, the normal in the world of the face
    /// a ray met it on, which side it is met from is decided by: the flat face of one shaded as something rounder
    /// than it is (see <see cref="SmoothTriangle.FacetAt"/>), or the unroughened face of one its material roughens;
    /// nothing for any other surface, whose shading normal is its own.
    /// <para>
    /// **A roughening tilts the normal, not the skin.**  Where a bump leans away from an eye meeting the surface at
    /// a graze -- a crater's far wall on a moon seen from orbit -- the tilted normal faces away from the eye, and
    /// taken at its word the surface was met from inside: its normal turned into the ground and the place lit as
    /// its underside, black.  Seen at a slant, a cratered moon came out peppered with black specks (until
    /// 2026-12-19).  Worked out again only when asked, which is only when the tilted normal says inside.
    /// </para>
    /// </summary>
    /// <param name="intersection">Where the ray met it.</param>
    /// <returns>The face's normal, or <c>null</c>.</returns>
    internal virtual Vector FacetAt(Intersection intersection)
    {
        if (Material?.SurfaceNormal is null)
            return null;

        int timeIndex = intersection.TimeIndex;
        Portals portals = intersection.Portals;
        Point surfacePoint = WorldToSurface(intersection.Point, timeIndex, portals);

        return NormalToWorld(
            SurfaceNormalAt(surfacePoint, intersection), timeIndex, portals,
            Deformation.AnyMade ? surfacePoint : null);
    }

    /// <summary>
    /// This method returns how much this surface's own space is stretched in the world, at its most: the longest
    /// of its three axes carried out to the world, through its parents and the instances it was found through.
    /// </summary>
    /// <param name="timeIndex">Which instant to measure at.</param>
    /// <param name="portals">The instances the surface was found through, if it was.</param>
    /// <returns>The greatest stretch.</returns>
    internal double StretchInTheWorld(int timeIndex, Portals portals) => Math.Max(
        DirectionToWorld(new Vector(1, 0, 0), timeIndex, portals).Magnitude,
        Math.Max(DirectionToWorld(new Vector(0, 1, 0), timeIndex, portals).Magnitude,
            DirectionToWorld(new Vector(0, 0, 1), timeIndex, portals).Magnitude));

    /// <summary>
    /// This property reports whether the surface is a sheet: a thing with two faces and no inside.
    /// <para>
    /// **What it settles is which side a ray leaving the surface starts on.**  For a solid, the nudge
    /// that keeps a point from blocking its own light goes along the surface's own normal, and that is
    /// right: the normal names the outside.  A sheet has no outside, so its normal points whichever
    /// way it happened to be written, and half the sheets ever written point away from whoever is
    /// looking.  Nudging along that normal puts the point *behind* the sheet, and the shadow ray then
    /// leaves from under the very thing it is standing on and finds it in the way.  The surface goes
    /// black, and it goes black for no reason its author could see -- reversing one sign in the
    /// arithmetic lights it perfectly.
    /// </para>
    /// <para>
    /// So a sheet's lights and bounces set off from a step towards whoever is looking instead --
    /// <see cref="Intersection.LitPoint"/>, which is a point of its own rather than a change to the
    /// over point, since that one still has to name the far side for anything refracting through.
    /// This says nothing about shading, which already turns the normal to face the eye; it is only
    /// about which side a ray leaving the surface starts on.
    /// </para>
    /// </summary>
    public virtual bool IsASheet => false;

    /// <summary>
    /// This method returns the boxes, in the surface's own space, that the surface lies wholly within between
    /// them, for the light of the glowing surfaces to look at it by (see <see cref="Casing"/>): its own box,
    /// unless it can do better.  A surface without end has none.
    /// </summary>
    /// <returns>The boxes.</returns>
    public virtual IEnumerable<Casing> Casings() =>
        BoundingBox is { IsEmpty: false } box ? [Casing.Of(box)] : [];

    /// <summary>
    /// This method is called once the surface is certain to have a material, and before that
    /// material's pigment is given its chance to get ready.  It is where a surface that wants a hand
    /// in its own pigment may take one -- a blob whose components carry colors of their own wraps
    /// the material's pigment here, so that the mixing happens inside the ordinary pigment lookup
    /// and nothing along the shading path need know a blob from a sphere.
    /// <para>
    /// It cannot be done when the surface prepares itself, which runs earlier: a surface that was
    /// never given a material does not have one yet at that point.
    /// </para>
    /// </summary>
    public virtual void MaterialIsSettled() {}

    /// <summary>
    /// This method may be overridden to produce a default bounding box for this
    /// shape.
    /// If the user specified one, it will not be replaced and this method
    /// will not be called.
    /// </summary>
    /// <returns>A default bounding box, if any, for the surface.</returns>
    protected virtual BoundingBox GetDefaultBoundingBox()
    {
        return null;
    }

    /// <summary>
    /// This method finds where a ray crosses this surface, but only within a stretch of the ray, and
    /// is for asking whether anything stands between a point and a light.
    /// <para>
    /// A shadow query throws away every crossing behind the point it started from and every crossing
    /// past the light, so a box lying wholly in either of those stretches holds nothing the query
    /// could use, and the surfaces inside it need never be asked.  On the teapot scene that is about
    /// two crossings in five.
    /// </para>
    /// <para>
    /// <b>The bound is not passed to the surface itself, only used to rule its box out.</b>  That is
    /// what keeps this from breaking a CSG surface: a CSG works out what is solid by walking every
    /// crossing of both its halves in order, and needs the ones behind the ray's origin to know
    /// whether it started inside.  Ruling out a CSG whose whole box is behind the point is fine --
    /// every crossing it could report would have been discarded anyway -- but truncating the list
    /// *inside* one would change what it thinks is solid.  So the bound travels only as far as the
    /// next box, and a surface asked to intersect is always asked in full.
    /// </para>
    /// </summary>
    /// <param name="ray">The ray to test.</param>
    /// <param name="intersections">The list to add any intersections to.</param>
    /// <param name="maxDistance">How far along the ray to care about; anything at or past this, or
    /// behind the origin, may be ignored.  Infinite for a light with no near side.</param>
    public void IntersectWithin(Ray ray, List<Intersection> intersections, double maxDistance)
    {
        ray = InverseTransformAt(ray.TimeIndex).Transform(ray);

        // A bent shape is followed along the ray only as far as a shadow ray can want.
        if (Deformation is not null)
        {
            Deformation.Intersect(this, ray, intersections, 0, maxDistance);

            return;
        }

        // The hair reaches beyond the surface's own box, so it is asked before that box can turn the
        // ray away.
        Hair?.IntersectWithin(ray, intersections, maxDistance);

        if (BoundingBox is not null)
        {
            (double from, double to) = BoundingBox.GetIntersections(ray);

            // A miss, or a box lying wholly behind the point, or wholly past the light.  Reaching
            // this method is itself what licenses the last two: only a shadow query asks this way,
            // and a shadow query discards exactly those crossings.  An ordinary intersection goes
            // through Intersect instead, and keeps them -- CSG counts the ones behind the origin to
            // work out what is solid, and refraction needs them to tell leaving from entering.
            //
            // Note that the behind test does not depend on the far bound at all.  A sky light has no
            // near side, so its distance is infinite and nothing can ever be past it; tying the two
            // together, as this first did, quietly bought nothing on every scene lit by one.
            if (from > to || to < 0 || from > maxDistance)
                return;
        }

        AddIntersectionsWithin(ray, intersections, maxDistance);
    }

    /// <summary>
    /// This method hands a bounded query on to the surface.  Only a group has anything to do with the
    /// bound -- it passes it down to its own children -- and every other surface simply answers in
    /// full, which is what makes the bound safe to give to anything at all.
    /// </summary>
    protected virtual void AddIntersectionsWithin(
        Ray ray, List<Intersection> intersections, double maxDistance)
    {
        AddIntersections(ray, intersections);
    }

    public void Intersect(Ray ray, List<Intersection> intersections)
    {
        // A moving surface is carried into its own space by where it stands at the instant this
        // ray sees the scene, so the ray finds it where it was then.  The bounding box is tested
        // after that, in the surface's own space, where a motion does not reach -- the box a
        // moving thing needs to be judged against from outside is its parent's, which is drawn
        // wide enough to cover everywhere it goes.
        ray = InverseTransformAt(ray.TimeIndex).Transform(ray);

        if (Deformation is not null)
        {
            Deformation.Intersect(this, ray, intersections);

            return;
        }

        if (BoundingBox == null || BoundingBox.IsHitBy(ray))
            AddIntersections(ray, intersections);

        Hair?.Intersect(ray, intersections);
    }

    /// <summary>
    /// This method finds where a ray crosses this surface, exactly as <see cref="Intersect"/> does,
    /// and reports as well whether the ray begins inside it -- see <see cref="StartsInside"/>.  It is
    /// what a <see cref="CsgSurface"/> asks of its two sides, getting both answers from the one trip
    /// down: a long chain of combinations asking the second question separately would walk the whole
    /// chain below it again at every link.
    /// </summary>
    /// <param name="ray">The ray to test.</param>
    /// <param name="intersections">The list to add any intersections to.</param>
    /// <returns><c>true</c>, if the ray, followed back endlessly, is inside this solid.</returns>
    internal bool IntersectReportingStart(Ray ray, List<Intersection> intersections)
    {
        ray = InverseTransformAt(ray.TimeIndex).Transform(ray);

        // A bent shape has a box, so it ends somewhere.
        if (Deformation is not null)
        {
            Deformation.Intersect(this, ray, intersections);

            return false;
        }

        Hair?.Intersect(ray, intersections);

        // Anything with a box ends somewhere, so a ray followed back far enough is out of it.
        if (BoundingBox != null)
        {
            if (BoundingBox.IsHitBy(ray))
                AddIntersections(ray, intersections);

            return false;
        }

        return AddIntersectionsReportingStart(ray, intersections);
    }

    /// <summary>
    /// This method adds where a ray, already in this surface's own space, crosses it, and reports
    /// whether the ray begins inside it.  A surface simply answers the two questions one after the
    /// other; one that holds others may answer both on the same trip.
    /// </summary>
    /// <param name="ray">The ray to test, in this surface's own space.</param>
    /// <param name="intersections">The list to add any intersections to.</param>
    /// <returns><c>true</c>, if the ray, followed back endlessly, is inside this solid.</returns>
    protected virtual bool AddIntersectionsReportingStart(Ray ray, List<Intersection> intersections)
    {
        AddIntersections(ray, intersections);

        return StartsInsideHere(ray);
    }

    /// <summary>
    /// This method reports whether a ray begins inside this solid: whether, followed back endlessly
    /// behind its origin, it is still within it.
    /// <para>
    /// **A <see cref="CsgSurface"/> needs to know**, because it settles what is solid by walking the
    /// crossings of its two sides in order, each one taking the ray into a side or out of it, and so
    /// has to know where the walk begins.  For anything that ends somewhere the answer is outside,
    /// since a ray followed back far enough leaves it behind, and that is all a combination ever used
    /// to assume.  Something that goes on forever can be the other way: a plane is a half-space, and a
    /// ray climbing out of it began inside it, however far back it is followed.  Assume otherwise and
    /// every crossing after that is read backwards -- the plane's one crossing taken for going in
    /// rather than coming out -- so a floor cut from a plane is shadowed by the face the cut took away,
    /// and a sphere cut in half by one shows its missing half to anything looking up at it.
    /// </para>
    /// </summary>
    /// <param name="ray">The ray to test.</param>
    /// <returns><c>true</c>, if the ray, followed back endlessly, is inside this solid.</returns>
    public bool StartsInside(Ray ray)
    {
        return BoundingBox == null && StartsInsideHere(InverseTransformAt(ray.TimeIndex).Transform(ray));
    }

    /// <summary>
    /// This method answers <see cref="StartsInside"/> for a ray already in this surface's own space.
    /// Only something that goes on forever can ever answer yes, so the answer is no unless a surface
    /// says otherwise.
    /// </summary>
    /// <param name="ray">The ray to test, in this surface's own space.</param>
    /// <returns><c>true</c>, if the ray, followed back endlessly, is inside this solid.</returns>
    protected virtual bool StartsInsideHere(Ray ray) => false;

    /// <summary>
    /// This method must be provided by subclasses to determine whether the given
    /// ray intersects the geometry and, if so, where.
    /// </summary>
    /// <param name="ray">The ray to test.</param>
    /// <param name="intersections">The list to add any intersections to.</param>
    public abstract void AddIntersections(Ray ray, List<Intersection> intersections);

    /// <summary>
    /// This method calculates the normal for the surface at the specified point.
    /// </summary>
    /// <param name="point">The point at which the normal should be determined.</param>
    /// <param name="intersection">The intersection information.</param>
    /// <returns>The normal to the surface at the given point.</returns>
    public Vector NormalAt(Point point, Intersection intersection)
    {
        // Asked without an intersection to go on -- as a caller testing the geometry alone may do
        // -- there is no particular instant meant, so the surface is taken where it starts.
        int timeIndex = intersection?.TimeIndex ?? 0;
        Portals portals = intersection?.Portals ?? default;
        Point surfacePoint = WorldToSurface(point, timeIndex, portals);
        Vector normal = SurfaceNormalAt(surfacePoint, intersection);

        // Any roughening happens here, in surface space, which is the same footing the pigment is
        // evaluated on.  Doing it before the normal is carried out to the world means a surface
        // that has been scaled or turned takes its bumps along with it, exactly as it takes its
        // coloring along with it.
        if (Material?.SurfaceNormal is { } roughening)
        {
            if (roughening.ReadsAPicture)
            {
                // A picture is worn by the surface it roughens, as a pigment is by the surface it colors: naming no
                // mapping it is laid by this surface's shape, shuffled it is shuffled by this surface's seed, and
                // triplanar it is laid by the way this surface faces.  Until 2026-11-02 the surface was the wearer
                // of no picture here, so one naming no mapping was laid planar round a ball, and half a texel off a
                // height field's heights.
                using Pigment.WornScope _ = Pigment.WornBy(this);
                using Bearing.Scope __ = roughening.SeesTheFacing
                    ? Bearing.Held(Bearing.Of(this, normal, timeIndex, portals))
                    : default;

                normal = roughening.PerturbAt(normal, surfacePoint, PatchAt(normal, intersection, timeIndex, portals));
            }
            else
                normal = roughening.PerturbAt(normal, surfacePoint);
        }

        // A bend turns a normal by how it bends the shape where the normal is, so the place goes along with it.
        return NormalToWorld(normal, timeIndex, portals, Deformation.AnyMade ? surfacePoint : null);
    }

    /// <summary>
    /// This method returns the patch of this surface a ray covers where it met it, in the surface's own space, for a
    /// roughening read from a picture.  It is worked out here from the surface's own facing: the patch the hit keeps
    /// is worked out from the roughened normal, after this.
    /// </summary>
    /// <param name="normal">The surface's own normal there, in surface space.</param>
    /// <param name="intersection">The hit, if any.</param>
    /// <param name="timeIndex">Which instant the hit is at.</param>
    /// <param name="portals">The instances the surface was found through, if it was.</param>
    /// <returns>The patch, or <c>null</c> for a ray that covers none.</returns>
    private Footprint PatchAt(Vector normal, Intersection intersection, int timeIndex, Portals portals)
    {
        if (intersection is null || intersection.FootprintRadius <= 0 || intersection.Eye is null)
            return null;

        Vector facing = NormalToWorld(normal, timeIndex, portals);

        return WorldToSurface(
            Footprint.For(intersection.FootprintRadius, -intersection.Eye, facing), timeIndex, portals,
            intersection.Point);
    }

    /// <summary>
    /// This method should calculate the normal for the surface at the specified point.
    /// The point will have been transformed to surface-space coordinates.  The vector
    /// returned should also be in surface-space coordinates.
    /// </summary>
    /// <param name="point">The point at which the normal should be determined.</param>
    /// <param name="intersection">The intersection information.</param>
    /// <returns>The normal to the surface at the given point.</returns>
    public abstract Vector SurfaceNormalAt(Point point, Intersection intersection);

    /// <summary>
    /// This method handles converting a given point from the world's coordinate system to
    /// the surface's.
    /// </summary>
    /// <param name="point">The point to convert.</param>
    /// <param name="timeIndex">Which instant of the shutter's opening to place the surface at.</param>
    /// <param name="portals">The instances the point was found through, if it was: where the parents
    /// run out at the top of a shared shape, the walk carries on through the innermost of them.</param>
    /// <returns>The converted point.</returns>
    public Point WorldToSurface(Point point, int timeIndex = 0, Portals portals = default)
    {
        if (Parent != null)
            point = Parent.WorldToSurface(point, timeIndex, portals);
        else if (!portals.IsEmpty)
            point = portals.Through.WorldToSurface(point, timeIndex, portals.Outward);

        point = InverseTransformAt(timeIndex) * point;

        return Deformation is null ? point : Deformation.Undeform(point);
    }

    /// <summary>
    /// This method carries a footprint from the world's coordinate system into the surface's, the
    /// same way and by the same transforms <see cref="WorldToSurface"/> carries a point.
    /// <para>
    /// It has to walk the same chain of parents: a patch measured in the world means nothing to a
    /// pattern until it has been carried into the space that pattern thinks in, and a surface inside
    /// two groups has had two transforms applied to it before its own.
    /// </para>
    /// </summary>
    /// <param name="footprint">The footprint to convert.</param>
    /// <param name="timeIndex">Which instant of the shutter's opening to place the surface at.</param>
    /// <param name="portals">The instances the footprint was found through, if it was.</param>
    /// <param name="place">Where the footprint is, in the world, which a bent surface needs to know how it is bent
    /// there; without it, a bend leaves a footprint as it is.</param>
    /// <returns>The converted footprint.</returns>
    public Footprint WorldToSurface(Footprint footprint, int timeIndex = 0, Portals portals = default, Point place = null)
    {
        if (footprint is null || footprint.IsEmpty)
            return Footprint.None;

        if (Parent != null)
            footprint = Parent.WorldToSurface(footprint, timeIndex, portals, place);
        else if (!portals.IsEmpty)
            footprint = portals.Through.WorldToSurface(footprint, timeIndex, portals.Outward, place);

        footprint = footprint.TransformedBy(InverseTransformAt(timeIndex));

        return Deformation is null || place is null
            ? footprint
            : Deformation.FootprintIn(footprint, WorldToSurface(place, timeIndex, portals));
    }

    /// <summary>
    /// This method handles converting the given point from the surface's coordinate system to the
    /// world's, which is <see cref="WorldToSurface"/> walked the other way.
    /// <para>
    /// It exists for the things that have something to say about a place *inside* a surface and must
    /// say it out in the world: a light made of the stuff filling a surface has to tell a point being
    /// shaded which way to look and how far, and both of those are the world's business.
    /// </para>
    /// </summary>
    /// <param name="point">The point to convert.</param>
    /// <param name="timeIndex">Which instant to convert at.</param>
    /// <param name="portals">The instances the point was found through, if it was.</param>
    /// <returns>The point, in the world's coordinate system.</returns>
    public Point SurfaceToWorld(Point point, int timeIndex = 0, Portals portals = default)
    {
        Matrix forward = _movingTransforms is null ? Transform : _movingTransforms[timeIndex];

        if (Deformation is not null)
            point = Deformation.Deform(point);

        point = forward * point;

        if (Parent != null)
            return Parent.SurfaceToWorld(point, timeIndex, portals);

        return portals.IsEmpty ? point : portals.Through.SurfaceToWorld(point, timeIndex, portals.Outward);
    }

    /// <summary>
    /// This method handles converting a direction lying along the surface -- which way it is brushed, say --
    /// from the surface's coordinate system to the world's.  A direction is carried as the surface itself is,
    /// by its transforms and its parents' and the instances it was found through, without their moves; a
    /// normal is not (see <see cref="NormalToWorld"/>).  It is not made a unit again.
    /// </summary>
    /// <param name="direction">The direction to convert.</param>
    /// <param name="timeIndex">Which instant to convert at.</param>
    /// <param name="portals">The instances the surface was found through, if it was.</param>
    /// <param name="at">Where the direction is, in the surface's own space, which a bent surface needs to know how
    /// it is bent there; without it, a bend leaves a direction as it is.</param>
    /// <returns>The direction, in the world's coordinate system.</returns>
    public Vector DirectionToWorld(Vector direction, int timeIndex = 0, Portals portals = default, Point at = null)
    {
        Matrix forward = _movingTransforms is null ? Transform : _movingTransforms[timeIndex];

        if (Deformation is not null)
        {
            direction = Deformation.DirectionOut(direction, at);
            at = at is null ? null : Deformation.Deform(at);
        }

        direction = forward * direction;
        at = at is null ? null : forward * at;

        if (Parent != null)
            return Parent.DirectionToWorld(direction, timeIndex, portals, at);

        return portals.IsEmpty
            ? direction
            : portals.Through.DirectionToWorld(direction, timeIndex, portals.Outward, at);
    }

    /// <summary>
    /// This method handles converting the given normal from the surface's coordinate system
    /// to the world's
    /// </summary>
    /// <param name="normal">The normal to convert.</param>
    /// <param name="timeIndex">Which instant of the shutter's opening to place the surface at.</param>
    /// <param name="portals">The instances the surface was found through, if it was.</param>
    /// <param name="at">Where the normal is, in the surface's own space, which a bent surface needs to know how it
    /// is bent there; without it, a bend leaves a normal as it is.</param>
    /// <returns>The converted normal.</returns>
    public Vector NormalToWorld(Vector normal, int timeIndex = 0, Portals portals = default, Point at = null)
    {
        if (Deformation is not null)
        {
            normal = Deformation.NormalOut(normal, at);
            at = at is null ? null : Deformation.Deform(at);
        }

        normal = TransposedInverseTransformAt(timeIndex) * normal;
        normal = normal.Clean().Unit;

        // Carried up only when asked for: nothing but a bend further out needs it.
        at = at is null ? null : TransformAt(timeIndex) * at;

        if (Parent != null)
            normal = Parent.NormalToWorld(normal, timeIndex, portals, at);
        else if (!portals.IsEmpty)
            normal = portals.Through.NormalToWorld(normal, timeIndex, portals.Outward, at);

        return normal;
    }
}
