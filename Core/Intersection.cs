using RayTracer.Basics;
using RayTracer.Extensions;
using RayTracer.Geometry;

namespace RayTracer.Core;

/// <summary>
/// This class represents an intersection between a ray and a piece of geometry.
/// </summary>
public class Intersection : IComparable<Intersection>
{
    /// <summary>
    /// This holds the geometry that was intersected.
    /// </summary>
    public Surface Surface { get; }

    /// <summary>
    /// This holds the distance along the ray where the intersection happened.  A bent shape (see
    /// <see cref="Deformation"/>) finds its crossings along chords in its own space and sets this to where along the
    /// ray each lies.
    /// </summary>
    public double Distance { get; internal set; }

    /// <summary>
    /// This holds the instances this hit was found through, innermost first, or none when the surface
    /// stands in the scene in its own right.
    /// <para>
    /// **This is what makes shared geometry possible at all.**  Everything that carries a point or a
    /// normal between the world and a surface walks <see cref="Surface.Parent"/>, and a surface has
    /// exactly one parent -- so a shape reachable from a dozen places has no answer to "whereabouts
    /// am I".  The hit itself knows, because it came through particular instances; each is recorded
    /// here on the way out, and the walk picks them up, one after another, wherever the parents run
    /// out.  See <see cref="Geometry.Portals"/>.
    /// </para>
    /// </summary>
    public Portals Portals
    {
        get => _portals;
        set
        {
            _portals = value;

            // What a shared shape wears depends on the instances it was met through, so an outer one stamping
            // the hit must not find an answer worked out before it had.
            _surfaceMaterial = null;
        }
    }

    private Portals _portals;

    /// <summary>
    /// This holds the material the surface is shaded with here: its own, unless the ray that found it
    /// had already been spread by a rough surface and the surface is a smooth mirror or clear glass,
    /// in which case it is shaded as a rough one (see <see cref="Scene"/>'s regularizing).  Anything
    /// asking which surface this is, rather than how it looks, asks <see cref="Surface"/> instead.
    /// </summary>
    public Material Material
    {
        get => _material ?? SurfaceMaterial;
        set => _material = value;
    }

    private Material _material;

    /// <summary>
    /// This property holds the material the surface wears where the ray met it -- before any blend or weather is
    /// settled on it: its own, or, for a surface of a shared shape left the default, the material its holders gave
    /// the place it stands in (see <see cref="Surface.MaterialThrough"/>).
    /// </summary>
    public Material SurfaceMaterial => _surfaceMaterial ??= Surface.MaterialThrough(Portals) ?? Material.Default;

    private Material _surfaceMaterial;

    /// <summary>
    /// This holds the point of intersection.
    /// </summary>
    public Point Point { get; private set; }

    /// <summary>
    /// This holds the point of intersection, slightly above the actual surface.
    /// </summary>
    public Point OverPoint { get; private set; }

    /// <summary>
    /// This holds the point of intersection, slightly below the actual surface.
    /// </summary>
    public Point UnderPoint { get; private set; }

    /// <summary>
    /// This holds the point a light, or a bounce, sets off from.  It is the over point for anything
    /// with an inside, and a step towards the eye for a sheet met from behind, whose over point lies
    /// behind it.  See where it is worked out for why the over point cannot serve both.
    /// </summary>
    public Point LitPoint { get; private set; }

    /// <summary>
    /// This holds the point a ray mirrored here sets off from: the lit point, except where something that
    /// lets light through is met from inside, where it is the under point -- inside, as the light it
    /// mirrors back is.
    /// </summary>
    public Point MirrorPoint { get; private set; }

    /// <summary>
    /// This property holds the eye vector at this point of intersection.
    /// </summary>
    public Vector Eye { get; private set; }

    /// <summary>
    /// This property notes whether the intersection information needs to be flipped
    /// inside for outside.
    /// </summary>
    public bool ShouldFlipInsideForOut { get; set; }

    /// <summary>
    /// This property holds the surface normal at this point of intersection.
    /// </summary>
    public Vector Normal { get; private set; }

    /// <summary>
    /// This property holds the reflection vector at the point of intersection.
    /// </summary>
    public Vector Reflect { get; private set; }

    /// <summary>
    /// This property notes whether the hit occurred inside the surface or out.
    /// </summary>
    public bool Inside { get; private set; }

    /// <summary>
    /// This holds the index of refraction of where the ray came from.
    /// </summary>
    public double N1 { get; private set; }

    /// <summary>
    /// This holds the index of refraction of the surface being entered.
    /// </summary>
    public double N2 { get; private set; }

    /// <summary>
    /// This property holds what the ray was travelling through before this crossing, or <c>null</c>
    /// for the space between the scene's objects.
    /// </summary>
    public Interior InteriorBefore { get; private set; }

    /// <summary>
    /// This property holds what the ray travels through after this crossing, or <c>null</c> for the
    /// space between the scene's objects.
    /// </summary>
    public Interior InteriorAfter { get; private set; }

    /// <summary>
    /// This property holds the surface the ray was inside before this crossing -- the one whose interior
    /// is <see cref="InteriorBefore"/> -- or <c>null</c> for the space between the scene's objects.  A
    /// medium with a shape needs it, being described in that surface's own space.
    /// </summary>
    public Surface ContainerBefore { get; private set; }

    /// <summary>
    /// This property holds the instances <see cref="ContainerBefore"/> was met through, if it stands in a
    /// shape shared in many places, so that its shape can be found where this one of it stands.
    /// </summary>
    public Portals ContainerPortals { get; private set; }

    /// <summary>
    /// This property reports whether light crossing here is bent by different amounts at different
    /// wavelengths, which is the case when either side of the crossing is a substance that spreads
    /// colors.
    /// </summary>
    public bool Disperses => InteriorBefore is { Disperses: true } || InteriorAfter is { Disperses: true };

    private double _environmentIndexOfRefraction = 1;

    /// <summary>
    /// This property notes which instant of the shutter's opening the ray that found this
    /// intersection saw the scene at.  Everything fired onward from here -- toward a light, off a
    /// mirror, through glass -- must see it at the same instant.
    /// </summary>
    public int TimeIndex { get; internal set; }

    /// <summary>
    /// This property holds how far off the surface, in the world, a ray cast from this crossing sets off; see
    /// <see cref="Surface.SelfOffsetAt"/>, and <see cref="FarShare"/> for a crossing a long way from the world's
    /// middle.
    /// </summary>
    public double SelfOffset { get; private set; }

    /// <summary>
    /// This is the least share of a crossing's distance from the world's middle -- its largest coordinate -- a ray
    /// cast from it sets off by, 2^-40.
    /// <para>
    /// **A place a long way off is known only to a share of how far off it is.**  Its coordinates are rounded to
    /// about a ten-thousand-trillionth of themselves, and carrying it into a surface's own space rounds it again by
    /// as much as the surface stands off -- so 384,000 km off, where the Moon sees the Earth, a crossing is known
    /// only to some hundred-millionths of a meter, and ten or a hundred times further off to more than the
    /// millionth every surface sets off itself by: its shadow rays began inside it, and a planet came out speckled
    /// all over.  Four thousand times the rounding is ample; and it passes the millionth only past 1,100 km from
    /// the middle, so a scene of any ordinary size sets off exactly as it always did.
    /// </para>
    /// <para>
    /// **And a share of how far the place may be from the surface's own middle**, where it was found (see
    /// <see cref="Surface.ReachInTheWorld"/>): the Ringworld's air, a band 150 million kilometers round its star,
    /// was found to some hundredths of a millimeter at a place a few kilometers from the world's middle, a ray
    /// leaving the top of the air met it again by chance, and a mountain seen past it came out in rings.  That too
    /// passes the millionth only for a surface more than 1,100 km across.
    /// </para>
    /// </summary>
    private const double FarShare = 1.0 / (1L << 40);

    /// <summary>
    /// This property holds how fast the ray that found this point was widening, so that anything
    /// born of it can carry on at the same rate.
    /// </summary>
    public double ConeSpread { get; private set; }

    /// <summary>
    /// This property holds how far the light had come by the time it got here, which is where a
    /// reflected or refracted ray starts counting from.
    /// </summary>
    public double ConeTravelled { get; private set; }

    /// <summary>
    /// This property holds how much of the surface this ray covers where it lands -- see
    /// <see cref="RayTracer.Basics.Footprint"/>.  A pattern is asked for the colour of this patch
    /// rather than of the one point at its middle.
    /// </summary>
    public Footprint Footprint { get; private set; } = Footprint.None;

    /// <summary>
    /// This property holds how wide the ray that found this crossing had grown by the time it got here, as
    /// a radius, or nought for a ray with no width.  A ray setting off from here toward a light is given
    /// it, so that a strand of hair finer than that in the way blocks only its share of the light.
    /// </summary>
    public double FootprintRadius { get; private set; }

    /// <summary>
    /// This property exposes the reflectance for this intersection.
    /// </summary>
    public double Reflectance => GetReflectance();

    /// <summary>
    /// This method returns the indices of refraction on either side of this crossing for light of the
    /// given wavelength.  <c>PrepareUsing()</c> must have been called.
    /// </summary>
    /// <param name="wavelength">The wavelength, in nanometers, or <c>NaN</c> for light of every
    /// wavelength at once.</param>
    /// <returns>The index the ray was in, and the one it enters.</returns>
    public (double N1, double N2) IndicesAt(double wavelength)
    {
        return (
            InteriorBefore?.IndexOfRefractionAt(wavelength) ?? _environmentIndexOfRefraction,
            InteriorAfter?.IndexOfRefractionAt(wavelength) ?? _environmentIndexOfRefraction);
    }

    public Intersection(Surface surface, double distance)
    {
        Surface = surface;
        Distance = distance;
        Point = null!;
        OverPoint = null!;
        UnderPoint = null!;
        Eye = null!;
        Normal = null!;
        Reflect = null!;
        Inside = false;
    }

    /// <summary>
    /// This method is responsible for precomputing things once we know that we are
    /// the intersection of interest.
    /// </summary>
    /// <param name="ray">The ray to use in computing things.</param>
    /// <param name="intersections">The full list of intersections involved.</param>
    /// <param name="environmentIndexOfRefraction">The index of refraction of the space between the
    /// scene's objects, which a ray is in whenever it is inside none of them.  One -- a vacuum -- is
    /// the default, and is what a caller with no scene to ask should leave it as.</param>
    /// <param name="wavelength">The one wavelength, in nanometers, the ray carries light at, which
    /// decides how much a substance that spreads colors bends it; <c>NaN</c>, the default, for a ray
    /// carrying every wavelength at once.</param>
    public void PrepareUsing(
        Ray ray, List<Intersection> intersections, double environmentIndexOfRefraction = 1,
        double wavelength = double.NaN)
    {
        Point = ray.At(Distance);
        Eye = -ray.Direction;
        TimeIndex = ray.TimeIndex;

        // How wide the ray is here is known before the normal, so that a surface roughened by a picture can read it
        // over the patch the ray covers; see Surface.NormalAt.
        FootprintRadius = ray.RadiusAt(Distance);
        Normal = Surface.NormalAt(Point, this);
        Inside = Normal.Dot(Eye) < 0;

        // **A surface shaded as rounder than it is, met on the side its flat face faces, is met from outside**, and
        // so is a roughened one met on the side its own face faces.  Where its shading normal faces away from the eye
        // -- a smooth triangle on a crest, a bump on a crater's far wall, seen at a graze -- the normal is bent to lie
        // just on the eye's side, keeping as much of its lean as it can: laid square to the eye, a hundredth of the
        // eye's way added, and made a unit again.
        if (Inside && Surface.FacetAt(this) is { } facet && facet.Dot(Eye) > 0)
        {
            Inside = false;
            Normal = (Normal - Eye * Normal.Dot(Eye) + Eye * 0.01).Unit;
        }

        if (ShouldFlipInsideForOut)
        {
            Normal = -Normal;
            Inside = !Inside;
        }

        SelfOffset = Math.Max(
            Surface.SelfOffsetAt(TimeIndex, Portals),
            Math.Max(
                Math.Max(Math.Abs(Point.X), Math.Max(Math.Abs(Point.Y), Math.Abs(Point.Z))),
                Surface.ReachInTheWorld) * FarShare);

        Vector adjustment = Normal * SelfOffset;

        (OverPoint, UnderPoint) = LeavingPoints(adjustment);

        // Where a light, or a bounce, sets off from.  For everything with an inside this is simply the
        // over point; for a sheet met from behind it is a step towards the eye instead.
        //
        // **It has to be a separate point, and not the over point written differently.**  A sheet's
        // normal points whichever way its author wrote it (see Surface.IsASheet), so half of all
        // sheets face away from whoever is looking, and the over point of one of those lies *behind*
        // it -- from where a shadow ray finds the very surface it is standing on and the sheet renders
        // black.  But the over and under points are also the two sides a ray refracting through
        // something sets off from, and a refracted ray must carry on *through* the sheet, which is the
        // opposite side from the eye.  Moving the over point to serve the light broke transparency
        // through a pane in three tests at once; one point cannot do both jobs.
        //
        // **Towards the eye, rather than along the normal reversed.**  The normal here is the shading
        // normal, so a bump or a ripple has already tilted it; on a rippled plane seen at a graze it
        // tilts near the tangent, where either sign of it lifts the point hardly at all and the wrong
        // sign buries it.  Reversing the normal cost a rippled plane a whole band of its light.  The
        // eye is the one direction that is on the right side however far the normal has been bent.
        //
        // **And for an opaque surface met from inside, on the eye's side too.**  The over point lies
        // outside a closed surface whichever side it is met from, which suits glass met from within --
        // its inner face takes the light falling on its outer one -- but an opaque one has no light
        // falling through it: seen from inside, a hollow ball or the inside of a box is lit by whatever
        // is inside with it, and from the over point a lamp at the middle of a ball was hidden from the
        // whole of its wall by the wall itself.
        Material material = Material;
        bool opaque = material.Transparency <= 0 && !material.PigmentMayTransmit;

        LitPoint = Inside && (Surface.IsASheet || opaque)
            ? Point + Eye * SelfOffset
            : OverPoint;

        // **And for a surface shaded as rounder than it is, from where the round surface would be.**  Set off from
        // the flat facet, a coarse mesh's shadow rays met the facets beside them wherever the light grazed it, and
        // the edge of its shadow was a staircase of whole triangles (see SmoothTriangle.RiseAt).  Only on the side
        // the surface faces: met from behind, or turned inside out by a CSG, it has no round side to rise to.
        if (!Inside && !ShouldFlipInsideForOut && Surface.RiseAt(this) is { } rise)
            LitPoint += rise;

        // **But what glass mirrors from inside stays inside.**  Set off from the over point, a ray mirrored
        // off the inner face of a pane began just outside it, met the same face again a hair away, and was
        // bent into the glass as if it had come from the air -- so the light a ball's rim or a prism's face
        // turns back entirely, past the critical angle, was shaded as light coming in.
        MirrorPoint = Inside && !(Surface.IsASheet || opaque) ? UnderPoint : LitPoint;
        Reflect = ray.Direction.Reflect(Normal);

        (Surface before, Surface after, Portals beforeThrough, Portals afterThrough) =
            intersections.FindContainers(this);

        ContainerBefore = before;
        ContainerPortals = beforeThrough;
        InteriorBefore = before is null ? null : IntersectionExtensions.InteriorOf(before, beforeThrough);
        InteriorAfter = after is null ? null : IntersectionExtensions.InteriorOf(after, afterThrough);
        _environmentIndexOfRefraction = environmentIndexOfRefraction;
        (N1, N2) = IndicesAt(wavelength);

        // How much of the surface this ray is answerable for.  It is worked out here, where the
        // distance and the normal are both to hand, and it is what lets a pattern answer for a patch
        // instead of for a point.  A ray that was never told it spreads gives a footprint of nothing,
        // which is every ray that existed before this did.
        Footprint = Footprint.For(FootprintRadius, ray.Direction, Normal);

        // Kept so that a ray born here -- off a mirror, or through glass -- can go on widening from
        // the width this one had reached, rather than starting again from nothing.  A wall seen in a
        // mirror across a room is as far from the eye as the light has travelled to reach it.
        ConeSpread = ray.Spread;
        ConeTravelled = ray.Travelled + Distance;

        if (Inside)
            Normal = -Normal;
    }

    /// <summary>
    /// This method returns the points a ray leaving this crossing sets off from: just off the surface on
    /// the side the normal faces, and just off it on the other.  The time the ray sees the scene at is
    /// known by now, and the point and normal are worked out.
    /// </summary>
    /// <param name="adjustment">The nudge off the surface, along the normal.</param>
    /// <returns>The points to set off from, on this side and the far side.</returns>
    protected virtual (Point Over, Point Under) LeavingPoints(Vector adjustment)
    {
        return (Point + adjustment, Point - adjustment);
    }

    /// <summary>
    /// This method returns the reflectance for this intersection.  It assumes that the
    /// <c>PrepareUsing()</c> method has already been called.
    /// </summary>
    /// <returns>The reflectance for the intersection.</returns>
    private double GetReflectance()
    {
        double cos = Eye.Dot(Normal);

        if (N1 > N2)
        {
            double n = N1 / N2;
            double sin2T = n * n * (1 - cos * cos);

            if (sin2T > 1.0)
                return 1;

            cos = Math.Sqrt(1 - sin2T);
        }

        double factor = (N1 - N2) / (N1 + N2);
        double r0 = factor * factor;

        return r0 + (1 - r0) * Math.Pow(1 - cos, 5);
    }

    /// <summary>
    /// This method is used to compare this intersection to another for the
    /// purpose of sorting.
    /// </summary>
    /// <param name="other">The other intersection to compare to.</param>
    /// <returns>The appropriate comparison of the intersections' distances.</returns>
    public int CompareTo(Intersection other)
    {
        if (ReferenceEquals(this, other))
            return 0;

        if (ReferenceEquals(null, other))
            return 1;

        int byDistance = Distance.CompareTo(other.Distance);

        if (byDistance != 0)
            return byDistance;

        // Equal distances are broken by which surface was built first, so that the order two crossings
        // come out in never depends on the order they went in.  Without this the comparison is only
        // partial, and a partial comparison handed to an unstable sort means the picture depends on how
        // the geometry happened to be walked -- see Surface.Ordinal for what that cost.
        if (!ReferenceEquals(Surface, other.Surface))
        {
            return Surface is null ? -1
                : other.Surface is null ? 1
                : Surface.Ordinal.CompareTo(other.Surface.Ordinal);
        }

        // The same shape -- but a shared shape stands in more than one place, and two crossings of it
        // in two of those places are two different things.  Comparing the shape alone calls them
        // equal, which hands an unstable sort a tie it cannot break and makes the picture depend on
        // the order the geometry happened to be walked.
        return Portals.CompareTo(other.Portals);
    }
}
