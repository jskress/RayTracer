using RayTracer.Basics;
using RayTracer.Geometry;
using RayTracer.Graphics;

namespace RayTracer.Core;

/// <summary>
/// This class is the base of everything that lights a scene.
/// <para>
/// A light answers two questions, and the different sorts of light answer them differently.  The
/// first is which way, and how far off, it lies from a point being shaded: a lamp in the room is a
/// direction that swings as one moves about and a distance that shrinks as one nears it, where the
/// sun is the same direction everywhere and no reachable distance at all.  The second is how much
/// of itself it aims that way, which is the whole of what a spotlight adds -- everything within its
/// cone and nothing outside it.  With those two answered, the shading and the shadowing are the
/// same for every light, and live here.
/// </para>
/// </summary>
public abstract class Light : NamedThing
{
    /// <summary>
    /// This property notes the color of the light.  Setting it lets go of any
    /// <see cref="Spectrum"/>, which described the color it replaces.
    /// </summary>
    public Color Color
    {
        get => _color;
        set
        {
            _color = value;
            Spectrum = null;
        }
    }

    /// <summary>
    /// This property holds the light's color wavelength by wavelength, in <see cref="SpectralColor"/>'s
    /// bands, for a light worked out that way -- the sun a physical sky hangs -- or <c>null</c> for one
    /// that is only a color.  It must describe the same light as <see cref="Color"/>, which a render in
    /// red, green and blue goes on using; set it after the color, since setting the color clears it.
    /// </summary>
    public double[] Spectrum { get; set; }

    private Color _color = Colors.White;

    /// <summary>
    /// This method makes the light the color of something glowing at the given temperature.  It gives
    /// the light the glow's own spectrum as well, so that a render carrying light wavelength by
    /// wavelength lights the scene with the glow itself rather than with a spectrum guessed from its
    /// color.  For a glow the two are close, both being smooth, but the glow is what the light really
    /// is.  See <see cref="SpectralColor.Blackbody"/>.
    /// <para>
    /// **It is scaled so that its brightest channel is one**, as a color written out by hand would be;
    /// see <see cref="SpectralColor.GlowAt"/> for why.  A warm light at strength one is therefore dimmer
    /// than a white one, which is what <see cref="Brighten"/> is for.
    /// </para>
    /// </summary>
    /// <param name="kelvin">The temperature, in kelvin.</param>
    public void SetColorTemperature(double kelvin)
    {
        (Color color, double[] glow) = SpectralColor.GlowAt(kelvin);

        Color = color;
        Spectrum = glow;
    }

    /// <summary>
    /// This method makes the light give the light a named lamp gives (see <see cref="Lamps"/>): its color, and its
    /// spectrum for a render carrying light wavelength by wavelength, scaled so that its brightest channel is one, as a
    /// temperature's glow is.
    /// </summary>
    /// <param name="name">The lamp's name.</param>
    public void SetLamp(string name)
    {
        (Color color, double[] perBand) = Lamps.Named(name);

        Color = color;
        Spectrum = perBand;
    }

    /// <summary>
    /// This method makes the light brighter or dimmer by the given factor, leaving its color alone --
    /// its spectrum too, where it has one.
    /// </summary>
    /// <param name="factor">What to multiply the light by.</param>
    public void Brighten(double factor)
    {
        double[] spectrum = Spectrum;

        Color = Color * factor;

        if (spectrum is not null)
            Spectrum = spectrum.Select(amount => amount * factor).ToArray();
    }

    /// <summary>
    /// This property holds the surfaces that close round this light where it stands on something -- the
    /// bulb of the lamp it was written in -- each with the instances it stands behind, or <c>null</c> for
    /// a light with nothing round it.  None of them shadows it: light leaves a bulb through its glass,
    /// and a bulb drawn as a glowing ball would otherwise put the whole room in its shadow.  A shade open
    /// at its ends is no enclosure, and shadows the light as anything else does.  See
    /// <see cref="LightPlacer"/>.
    /// </summary>
    public IReadOnlySet<(Surface Surface, Portals Portals)> Housing { get; internal set; }

    /// <summary>
    /// This field holds where a light standing on something moving stands at each instant the camera
    /// looks at, the light itself first; or <c>null</c> for a light that stays where it is.
    /// </summary>
    private Light[] _atTimes;

    /// <summary>
    /// This method returns the light as it stands at one instant of the shutter's opening -- itself, for
    /// any light that does not move.  A light standing on something moving goes with it, and a ray is
    /// lit by it where it stood at the ray's own instant, so its light and its shadows blur as the thing
    /// carrying it does.
    /// </summary>
    /// <param name="timeIndex">Which instant of the shutter's opening.</param>
    /// <returns>The light at that instant.</returns>
    public Light At(int timeIndex)
    {
        Light[] atTimes = _atTimes;

        return atTimes is null || timeIndex <= 0 || timeIndex >= atTimes.Length ? this : atTimes[timeIndex];
    }

    /// <summary>
    /// This method records where a light standing on something moving stands at each instant; see
    /// <see cref="At"/>.  The first must be this light.
    /// </summary>
    /// <param name="atTimes">The light at each instant.</param>
    internal void MovesThrough(Light[] atTimes)
    {
        _atTimes = atTimes;
    }

    /// <summary>
    /// This method returns a copy of the light written in some surface's own space, carried out into the
    /// world: everything about where it stands goes through the given placing, and a distance it fades
    /// over grows or shrinks with the scale of that space, as everything else written there does.  Only
    /// a light that stands somewhere can be carried; a sun and a sky are infinitely far off.
    /// </summary>
    /// <param name="placing">What carries a point from the surface's space into the world.</param>
    /// <returns>The light, placed in the world.</returns>
    internal Light PlacedBy(Func<Point, Point> placing)
    {
        Light placed = (Light) MemberwiseClone();

        placed._atTimes = null;
        placed.Housing = null;
        placed.PlaceBy(placing);

        if (FadeDistance is { } distance)
            placed.FadeDistance = distance * ScaleOf(placing);

        return placed;
    }

    /// <summary>
    /// This method carries everything about where a copy of this light stands through the given placing.
    /// </summary>
    /// <param name="placing">What carries a point from the surface's space into the world.</param>
    protected virtual void PlaceBy(Func<Point, Point> placing)
    {
        throw new NotSupportedException(
            $"A {GetType().Name} is infinitely far off, so it cannot stand on anything.");
    }

    /// <summary>
    /// This method works out how much a placing grows or shrinks things, taken evenly across its three
    /// directions: the cube root of how much it grows a volume.
    /// </summary>
    /// <param name="placing">The placing.</param>
    /// <returns>How much it scales by.</returns>
    private static double ScaleOf(Func<Point, Point> placing)
    {
        Point origin = placing(Point.Zero);
        Vector x = placing(new Point(1, 0, 0)) - origin;
        Vector y = placing(new Point(0, 1, 0)) - origin;
        Vector z = placing(new Point(0, 0, 1)) - origin;

        return Math.Cbrt(Math.Abs(x.Dot(y.Cross(z))));
    }

    /// <summary>
    /// This method works out which way the light lies from the given point, and how far a shadow
    /// ray must travel before it has gone past the light and stops being able to shade the point.
    /// </summary>
    /// <param name="point">The point being lit.</param>
    /// <returns>The unit direction from the point toward the light, and the distance to it, which
    /// is <see cref="double.PositiveInfinity"/> for a light with no place, such as the sun.</returns>
    public abstract (Vector Direction, double Distance) TowardFrom(Point point);

    /// <summary>
    /// This method works out how much of the light is aimed at the given point, before anything in
    /// the way is taken into account: all of it for a light that shines everywhere alike, and less,
    /// down to none, for a spotlight as the point falls toward the edge of its cone and out of it.
    /// </summary>
    /// <param name="point">The point being lit.</param>
    /// <returns>The fraction of the light aimed at the point, between zero and one.</returns>
    public virtual double IntensityToward(Point point) => 1;

    /// <summary>
    /// This property holds which run of numbers the places this light is looked at from are varied by, from one
    /// point being lit to the next, or <c>null</c> where it is looked at from the same ones for every point.
    /// <para>
    /// **Looked at from the same places, a light leaves no grain**: an open floor comes out perfectly smooth, and so
    /// does a soft shadow, however few they are, which is why they are the same unless told.  But whatever stands in
    /// the way of one of them then throws its whole outline, faint and hard-edged, so a fence throws every one of its
    /// bars once for each, and a wide penumbra comes out in layers.  Neighboring pixels agree on those outlines, so
    /// no denoiser can tell them from the scene.  Varied by an amount that is a fixed function of the point, the
    /// same error falls differently on each pixel, and is the grain a denoiser is for -- so a picture that is to be
    /// denoised numbers its lights here, and no other does.
    /// </para>
    /// <para>
    /// Each light is given a number of its own, so that the grain of one is not the grain of the next.
    /// </para>
    /// </summary>
    public int? Variation { get; set; }

    // How many runs of numbers a light may ask for to pick one of its samples by.
    private const int RunsALight = 3;

    /// <summary>
    /// This method moves one of the numbers a sample is picked by along for the point being lit, wrapping round from
    /// one to nothing, where the light has a <see cref="Variation"/>; and otherwise leaves it as it is.  All of a
    /// light's samples are moved alike, so they stay as evenly spread among themselves as they were.
    /// </summary>
    /// <param name="number">The number, from nothing up to one.</param>
    /// <param name="point">The point being lit.</param>
    /// <param name="which">Which of the numbers a sample is picked by it is: nought, one or two.</param>
    /// <returns>The number to pick by.</returns>
    protected double Varied(double number, Point point, int which)
    {
        // Runs numbered below nought, which nothing else that is drawn for a point asks for.
        return Variation is { } variation
            ? (number + Scene.ShiftFor(point, -1 - RunsALight * variation - which)) % 1
            : number;
    }

    /// <summary>
    /// This property notes how many places this light is looked at from when a point is shaded.
    /// It is one for every light with no width to it -- a lamp, the sun, a spotlight -- and more
    /// only for an area light, which is looked at across its face so that its shadow may soften.
    /// </summary>
    public virtual int SampleCount => 1;

    /// <summary>
    /// This property reports whether a ray can meet this light: whether it is something in the scene
    /// a mirror would show, as the sky and a glowing volume are, rather than a point of light with
    /// nothing to see.  A rough surface takes such a light from what it mirrors and gives it no
    /// highlight of its own, so that its light is not counted twice.
    /// </summary>
    public virtual bool CanBeSeen => false;

    /// <summary>
    /// This property reports whether a smooth surface's highlight from each of this light's samples
    /// takes that sample's own light rather than the light's color as a whole -- which it must for a
    /// light whose color differs from one sample to the next as much as a photographed sky's does,
    /// whose sun is a hundred thousand times the blue around it.
    /// </summary>
    protected internal virtual bool HighlightsBySample => false;

    /// <summary>
    /// This method returns the angle across the patch of this light that one of its samples stands for, seen
    /// from where it is looked at from: nothing for a light that is a point, or a direction.  See
    /// <see cref="Coat.HighlightAlphaFor"/>.
    /// </summary>
    /// <param name="sample">The sample.</param>
    /// <returns>The angle, in radians.</returns>
    public virtual double SpreadOf(LightSample sample) => 0;

    /// <summary>
    /// This method works out one of the places this light is looked at from, of the
    /// <see cref="SampleCount"/> there are.  A light with no width is the whole of itself from its
    /// one place, so it ignores the index and answers as it lies; an area light spreads its
    /// samples across its face.
    /// </summary>
    /// <param name="point">The point being lit.</param>
    /// <param name="index">Which sample, from zero up to <see cref="SampleCount"/>.</param>
    /// <returns>The sample: which way it lies, how far off, and how much of the light it carries.</returns>
    /// <param name="normal">The surface normal at the point, where there is a surface; <c>null</c> when
    /// the point being lit is in the middle of a medium and so faces no particular way.  Only a light
    /// spread over directions has any use for it -- it lets the samples be spent on the half of the
    /// sky the point can actually see.</param>
    public virtual LightSample SampleToward(Point point, int index, Vector normal = null)
    {
        (Vector direction, double distance) = TowardFrom(point);

        return new LightSample(direction, distance, IntensityToward(point));
    }

    /// <summary>
    /// This method works out one of the places this light is looked at from, for a strand of hair, which
    /// faces no particular way: it takes light from every direction, from behind as much as from in
    /// front.  A light with a place answers as it would anything else; one spread over directions spreads
    /// its samples over all of them.
    /// <para>
    /// A sample's weight is what turns the light along it into light arriving, in the units this
    /// renderer's lights carry -- the irradiance they would give a surface square to them, divided by π.
    /// </para>
    /// </summary>
    /// <param name="point">The point being lit.</param>
    /// <param name="index">Which sample, from zero up to <see cref="SampleCount"/>.</param>
    /// <returns>The sample.</returns>
    public virtual LightSample SampleAround(Point point, int index) => SampleToward(point, index);

    /// <summary>
    /// This method picks one place or direction on this light for a photon to set off from, by the given
    /// numbers, standing for the whole of the light by itself -- as a sample does averaged with the rest.
    /// A light with one place or one direction has nothing to pick; one spread over an area, the sky or a
    /// volume picks anywhere over it, not among its samples: a lens brings each of those to its own point,
    /// and photons sent from a few dozen of them left a few dozen bright specks round a glass ball's focus.
    /// Asked again with the same numbers from somewhere else, it gives the same place, as seen from there.
    /// </summary>
    /// <param name="point">Where the light is looked at from.</param>
    /// <param name="first">The first number, between nought and one.</param>
    /// <param name="second">The second.</param>
    /// <param name="third">The third.</param>
    /// <returns>The sample.</returns>
    public virtual LightSample PhotonSample(Point point, double first, double second, double third) =>
        SampleAround(point, 0);

    /// <summary>
    /// This method returns the color this light carries along one of its samples.  For every light with
    /// a color of its own that is simply that color, the same in every direction.  A light spread over
    /// the sky is different: it is a different color whichever way you look, so it answers by the
    /// direction the sample lies in.
    /// </summary>
    /// <param name="sample">The sample being asked about.</param>
    /// <returns>The color the light carries along it.</returns>
    public virtual Color ColorFor(LightSample sample) => Color;

    /// <summary>
    /// This method returns the light this light carries along one of its samples, in whatever bands the
    /// render is carrying light in: <see cref="ColorFor"/>, turned into light as an illuminant, or the
    /// light's own spectrum where it has one and the render can hold it.
    /// </summary>
    /// <typeparam name="TS">The kind of light being carried.</typeparam>
    /// <param name="sample">The sample being asked about.</param>
    /// <returns>The light it carries along it.</returns>
    public virtual TS EmittedToward<TS>(LightSample sample)
        where TS : struct, ISpectrum<TS>
    {
        return TS.IsSpectral && Spectrum is not null && sample.Carried is null
            ? TS.FromSampled(Spectrum)
            : TS.FromIlluminant(ColorFor(sample));
    }

    /// <summary>
    /// This method returns the light's own color as light, in whatever bands the render is carrying
    /// light in.
    /// </summary>
    /// <typeparam name="TS">The kind of light being carried.</typeparam>
    /// <returns>The light.</returns>
    public TS Emitted<TS>()
        where TS : struct, ISpectrum<TS>
    {
        return TS.IsSpectral && Spectrum is not null
            ? TS.FromSampled(Spectrum)
            : TS.FromIlluminant(Color);
    }

    /// <summary>
    /// This property holds the distance at which the light's color means what it says, or
    /// <c>null</c> for a light that does not dim with distance at all.
    /// <para>
    /// Real light spreads.  A lamp throwing a certain amount of light scatters it over a sphere that
    /// grows as it goes, so what falls on a square inch at ten feet is a quarter of what falls on one
    /// at five -- which is why a candle lights a book held near it and leaves the far wall dark.
    /// Nothing here did that until now: a light of one made a white surface come back at one whether
    /// it stood a foot away or a hundred.  That is fine for a sun, which is so far off that nothing in
    /// a scene is meaningfully nearer to it than anything else, and quite wrong for a candle.
    /// </para>
    /// <para>
    /// Left unsaid it stays unsaid, and every scene written before this renders exactly as it did.
    /// </para>
    /// </summary>
    public double? FadeDistance { get; set; }

    /// <summary>
    /// This property holds how quickly the light dims once past that distance.  Two is what light
    /// actually does and is the default; one dims more gently than the world does, and nothing at all
    /// leaves it undimmed, both being there for when a scene wants a look rather than the truth.
    /// </summary>
    public double FadePower { get; set; } = 2;

    /// <summary>
    /// This method returns how much of the light survives being spread over the distance it travelled.
    /// <para>
    /// Within the stated distance it is left alone rather than allowed to grow without bound, since
    /// the true law runs to infinity at no distance at all and a lamp is not a point in any case.  So
    /// the distance names where the light is worth what it claims, and past there it thins as it
    /// really does.
    /// </para>
    /// </summary>
    /// <param name="distance">How far the light travelled.</param>
    /// <returns>The share of it that arrives.</returns>
    public double FadingOver(double distance)
    {
        // A light at infinity cannot be nearer to one thing than another, so a sun and a sky never
        // dim however this is set.
        if (FadeDistance is not { } reference || reference <= 0 ||
            double.IsInfinity(distance) || distance <= reference)
            return 1;

        return FadePower == 2
            ? reference * reference / (distance * distance)
            : Math.Pow(reference / distance, FadePower);
    }

    /// <summary>
    /// This method shades a point under this light looked at from where it lies, which is the
    /// whole of it for every light but an area one.  It is the convenient form for a caller that
    /// has no sample of its own in hand.
    /// </summary>
    /// <param name="point">The point being illuminated.</param>
    /// <param name="eye">The eye vector.</param>
    /// <param name="normal">The surface normal vector.</param>
    /// <param name="surface">The surface being illuminated.</param>
    /// <param name="lightReaching">How much of this light arrives at the point.</param>
    /// <returns>The resulting color.</returns>
    public Color ApplyPhong(Point point, Vector eye, Vector normal, Surface surface, Color lightReaching)
    {
        return ApplyPhong(point, eye, normal, surface, SampleToward(point, 0), lightReaching);
    }

    /// <summary>
    /// This method works out the color a surface takes on under this light, shaded in three bands.
    /// See <see cref="ApplyPhong{TS}"/>.
    /// </summary>
    public Color ApplyPhong(
        Point point, Vector eye, Vector normal, Surface surface, LightSample sample,
        Color lightReaching, Footprint footprint = null, Portals portals = default)
    {
        return ApplyPhong(
            point, eye, normal, surface, sample, RgbSpectrum.From(lightReaching), footprint,
            portals).ToColor();
    }

    /// <summary>
    /// This method works out the color a surface takes on under this light, by Phong's reckoning:
    /// an ambient term that a shadow does not touch, a diffuse term for how squarely the surface
    /// faces the light, and a specular highlight for how nearly it mirrors the light into the eye.
    /// </summary>
    /// <param name="point">The point being illuminated.</param>
    /// <param name="eye">The eye vector.</param>
    /// <param name="normal">The surface normal vector.</param>
    /// <param name="surface">The surface being illuminated.</param>
    /// <param name="sample">The place on the light this shading looks at it from -- which way it
    /// lies, and how much of it is aimed this way.  For every light but an area light there is one
    /// such place; an area light is shaded once per sample and the results averaged.</param>
    /// <param name="lightReaching">How much of this light arrives at the point: white, if it is
    /// in full view of the light, black, if something opaque stands in the way, and something in
    /// between if what stands in the way lets light through.</param>
    /// <returns>The resulting color.</returns>
    /// <param name="footprint">How much of the surface the ray that found this point covers there,
    /// so that a pattern too fine to resolve is averaged rather than sampled at a point.  Nothing,
    /// for a caller with no footprint to give, which asks the pigment for a point as before.</param>
    /// <param name="portals">The instances this point was found through, when the surface is a shape
    /// shared among several places, so that its pattern is read in the right space.</param>
    /// <param name="ownShare">How much of the light the surface keeps to show as its own color, the
    /// rest being mirrored -- which takes from the ambient and diffuse terms and leaves the highlight
    /// alone.  All of it, unless the material follows <see cref="Material.Fresnel"/>.</param>
    /// <param name="highlightShare">How much of a rough surface's highlight this sample gives, where
    /// the surface's reflection may find the same light another way; see
    /// <see cref="Scene"/>'s weighing of the two.  Left out, a light a ray can meet gives none and
    /// any other gives all of it.</param>
    /// <param name="glass">The indices of refraction on the eye's side and the far side, for a rough
    /// surface that lets light through: its facets then mirror by its own index rather than by
    /// <see cref="Material.Reflective"/> alone, and a lamp on the far side glows through it.  Null for
    /// any other surface.</param>
    /// <param name="material">The material to shade with, where it is not the surface's own; see
    /// <see cref="Intersection.Material"/>.</param>
    /// <param name="film">How the surface's film shares out the light, for a surface that has one:
    /// what it lets on is all the ambient and diffuse terms have to show, and its highlight takes the
    /// film's color.  See <see cref="ThinFilm"/>.</param>
    /// <param name="highlights">Whether the surface shows a highlight at all: not where it is met along a
    /// path of bounced light, which carries light from one matte surface to the next and leaves light
    /// focused by shiny ones to the caustics.  See <see cref="Scene"/>'s bounces.</param>
    /// <param name="coat">The surface's clear coat, for a surface that has one: the index of what lies
    /// outside it, and how much of the coat's highlight this sample gives (see <paramref name="highlightShare"/>).
    /// Everything the surface beneath gives back is charged for crossing the coat both ways, and the coat
    /// adds a highlight of its own.  See <see cref="Coat"/>.</param>
    /// <param name="facets">The facets of a brushed surface, which give its highlight in place of facets
    /// leaning alike every way; <c>null</c> for any other.  See <see cref="Facets"/>.</param>
    /// <param name="metal">What is bare metal where the surface is being lit, whose highlight takes the metal's
    /// share of each band in place of the light's own color; <c>null</c> where none is.  See
    /// <see cref="BareMetal"/>.</param>
    /// <typeparam name="TS">The kind of light being carried.</typeparam>
    public TS ApplyPhong<TS>(
        Point point, Vector eye, Vector normal, Surface surface, LightSample sample,
        TS lightReaching, Footprint footprint = null, Portals portals = default, double ownShare = 1,
        double? highlightShare = null, (double Near, double Far)? glass = null, Material material = null,
        FilmShares<TS>? film = null, bool highlights = true, (Coat Coat, double Outside, double Share)? coat = null,
        Facets facets = null, BareMetal? metal = null, bool ambient = true)
        where TS : struct, ISpectrum<TS>
    {
        material ??= surface.Material ?? Material.Default;
        // The pigment's own color is kept as well as the lit one, because a metallic highlight
        // tints by the surface's color alone -- using the lit color would fold the light in twice.
        TS pigmentColor = TS.FromReflectance(
            material.GetColorFor(surface, point, normal, footprint, portals, new Viewing(eye, normal, sample.Direction)));
        TS color = pigmentColor * EmittedToward<TS>(sample);

        // Skipped outright when the surface keeps all of it, which every surface did before Fresnel,
        // so that they come out bit for bit as they always have.
        if (ownShare != 1)
            color *= ownShare;

        // A film lets on only what it does not mirror, and that is all the surface beneath has to show.
        if (film is { } passing)
            color *= passing.Passed;
        Vector vector = sample.Direction;

        // Ambient light stands in for light that has bounced around the scene rather than come
        // straight from this source, so it is the one term a shadow does not take away.
        // A light a tree holds lends none of its own: the light standing for all the held lights' ambient does.
        TS ambientColor = ambient ? color * material.EffectiveAmbient : TS.Black;

        // Under a coat, the light the ambient stands for reaches the surface from all round and leaves it
        // toward the eye, crossing the coat both ways.
        if (coat is { } over)
            ambientColor *= over.Coat.ThroughFromAround<TS>(eye.Dot(normal), over.Outside);

        // Under a sheen, what the cloth's fibers give back of it never reaches the weave.
        Sheen sheen = material.SheenApplies ? material.Sheen : null;

        if (sheen is not null)
            ambientColor *= sheen.Beneath(eye.Dot(normal));

        // How much of the light is pointed this way at all, which is where a spotlight's cone comes
        // in.  It scales everything that depends on the light arriving, and leaves the ambient term
        // alone -- a point outside the cone is as good as one in shadow, but still catches whatever
        // bounced light the ambient stands for.  A plain light aims all of itself everywhere, so
        // the reaching color is passed straight through untouched, which keeps such a light's
        // shading exactly what it was before any of this existed.
        double intensity = sample.Cone * FadingOver(sample.Distance);
        TS reaching = intensity == 1 ? lightReaching : lightReaching * intensity;

        if (reaching.IsBlack)
            return ambientColor;

        TS diffuseColor;
        TS specularColor;
        double lightDotNormal = vector.Dot(normal);

        if (lightDotNormal < 0)
        {
            diffuseColor = TS.Black;
            specularColor = TS.Black;

            // A lamp behind rough glass glows through it, softly, where it stands -- the frosted globe
            // round a bulb, the frosted window at night.  Worked out from the same facets as the blur.
            // A lamp a ray can meet already shows in what the glass lets through, so it gives only the
            // share it is owed: none for the sky, and a glowing volume's share by how likely its own
            // samples are to find it beside the glass's rays.
            double share = highlightShare ?? (CanBeSeen ? 0 : 1);

            if (glass is { } sides && material.IsRough && share > 0)
                specularColor = GlowOf(eye, normal, material, pigmentColor, sample, sides, share);
        }
        else
        {
            // How much of the light the surface takes, before its color is applied.  Brilliance
            // shapes how the falloff runs as the surface turns away, and the grain then takes fine
            // flecks back out of it -- both in that order, and both POV-Ray's.
            double surfaceIntensity = material.Brilliance == 1
                ? lightDotNormal
                : Math.Pow(lightDotNormal, material.Brilliance);

            surfaceIntensity = Math.Max(0, surfaceIntensity * material.Diffuse - material.GrainAt(point));

            diffuseColor = color * surfaceIntensity;

            Vector reflect = (-vector).Reflect(normal);
            double reflectDotEye = reflect.Dot(eye);

            if (material.IsRough)
            {
                // A rough surface's highlight is its facets' reflection of the lamp.  A lamp a ray can
                // meet -- the sky, a glowing volume -- already shows in what the surface mirrors, so it
                // gives only the share its own samples are owed, which for the sky is none.
                double share = highlightShare ?? (CanBeSeen ? 0 : 1);
                Func<double, double> reflectance = glass is { } sides
                    ? cos => material.Reflective * Microfacets.GlassReflectance(cos, sides.Near, sides.Far)
                    : material.ReflectanceAt;
                // Spread over the patch of an area light the sample stands for, so that a window in a surface of
                // little roughness is one patch of light and not a grid of dots; see Microfacets.WidenedBy.
                double spread = SpreadOf(sample);

                // Bare metal's facets mirror each band by the metal's share at the angle the eye meets them; the
                // highlight is worked out for facets that mirror it all, and given that share after.
                if (metal is not null)
                    reflectance = _ => 1;

                double alpha = Microfacets.WidenedBy(material.Roughness * material.Roughness, spread);
                double factor = share == 0
                    ? 0
                    : facets is not null
                        ? share * facets.Highlight(eye, vector, reflectance, spread)
                        : share * Microfacets.Highlight(normal, eye, vector, alpha, reflectance);

                // Facets few enough to count give the lamp to the few that catch it; see Glints.
                if (factor != 0 && facets is null && material.Glints is { } glints)
                    factor *= GlintShareOf(glints, material, surface, point, footprint, portals, normal, eye, alpha, sample);

                // What the facets give back of the lamp after mirroring it among themselves, which the highlight
                // of a single mirroring leaves out; see Microfacets.Compensation.  Rough glass's facets let through
                // what they do not mirror, and are made up for by the glass's own albedo, the two together.
                if (factor != 0 && glass is { } faces)
                    factor *= Microfacets.GlassCompensation(eye.Dot(normal), alpha, faces.Near, faces.Far);

                double albedo = factor == 0 || glass is not null
                    ? 1
                    : facets?.AlbedoFor(facets.ToLocal(eye), spread) ?? Microfacets.Albedo(eye.Dot(normal), alpha);

                if (metal is null && glass is null)
                    factor *= Microfacets.CompensationFor(albedo, material.ReflectanceFromAround);

                // The light along this sample, not the light's own color: a glowing volume's samples
                // each carry what their share of the glow delivers here, which the highlight must take
                // as the diffuse term does, or it would shine as brightly from across a street as from
                // an inch away.
                specularColor = factor == 0 ? TS.Black : EmittedToward<TS>(sample) * factor;

                if (factor != 0 && metal is { } bare)
                {
                    double cos = eye.Dot((eye + vector).Unit);

                    specularColor *= bare.Mirrors<TS>(cos, material.ReflectanceAt(cos)) *
                                     Microfacets.CompensationFor(
                                         albedo, bare.MirrorsFromAround<TS>(material.ReflectanceFromAround));
                }
                else if (factor != 0 && material.Metallic != 0 && material.Metal is null)
                    specularColor *= material.GetMetallicTint(pigmentColor, lightDotNormal);
            }
            // Phong's highlight is a stand-in for the mirror image of a lamp in a surface's skin, and under a
            // coat the skin is the coat's, which gives a highlight of its own below.
            else if (reflectDotEye < 0 || coat is not null)
                specularColor = TS.Black;
            else
            {
                double factor = Math.Pow(reflectDotEye, material.Shininess);

                specularColor = (HighlightsBySample ? EmittedToward<TS>(sample) : Emitted<TS>()) *
                                material.Specular * factor;

                // A highlight is the lamp's mirror image, and a film colors it as it colors any other.  A
                // film always mirrors, so a lamp a ray can meet -- the sky, a glowing volume -- already
                // shows in what it mirrors and gives no highlight besides, as on a rough surface; under a
                // sky, every one of the sky's samples would otherwise put its own dot on a bubble.
                if (film is { } filmed)
                    specularColor = CanBeSeen ? TS.Black : specularColor * filmed.Highlight;

                // A metal's highlight takes the color of the metal rather than of the light.  The
                // angle used is the light against the normal, which is the approximation POV-Ray
                // makes here too: the halfway vector would be more correct, but Phong exists
                // precisely to avoid computing it.  Bare metal's is its own share of each band, at the same angle.
                if (metal is { } bare)
                    specularColor *= bare.Mirrors<TS>(lightDotNormal, 1);
                else if (material.Metallic != 0 && material.Metal is null)
                    specularColor *= material.GetMetallicTint(pigmentColor, lightDotNormal);
            }

            // A surface that is not rough may have grains of its own that glint -- ice in snow, quartz in sand -- a
            // highlight of their own beside whatever else it shows.  Lamps a ray can meet give them none.
            if (!material.IsRough && material.Glints is { } grains && highlights &&
                (highlightShare ?? (CanBeSeen ? 0 : 1)) is var grainShare && grainShare > 0)
            {
                double alpha = Microfacets.WidenedBy(grains.GrainAlpha, SpreadOf(sample));
                double factor = grainShare * Microfacets.Highlight(normal, eye, vector, alpha, GrainReflectanceAt);

                if (factor != 0)
                    factor *= GlintShareOf(grains, material, surface, point, footprint, portals, normal, eye, alpha, sample);

                if (factor != 0)
                    specularColor += EmittedToward<TS>(sample) * factor;
            }
        }

        // Whatever the light lost on its way here is charged against both terms that depend on it
        // arriving.  Since it is a color rather than a fraction, light that came through colored
        // glass lights this surface in that color.
        //
        // The two terms are charged separately rather than added and charged together, which looks
        // like the long way round and is done on purpose: it keeps the additions grouped exactly as
        // they were before any of this existed.  Floating point addition does not associate, so
        // regrouping them shifts the odd pixel by one level even when nothing has been lost -- and
        // a scene with nothing transparent in it should come out bit for bit unchanged.
        // What the surface beneath a coat gives back crossed the coat coming in from the lamp and going out
        // to the eye; and the coat mirrors the lamp itself, by its own facets and its own index.
        TS coatColor = TS.Black;

        if (coat is { } coated && lightDotNormal > 0)
        {
            TS through = coated.Coat.Through<TS>(eye.Dot(normal), lightDotNormal, coated.Outside);

            diffuseColor *= through;
            specularColor *= through;

            double spread = SpreadOf(sample);
            double alpha = coated.Coat.HighlightAlphaFor(spread);
            double factor = !highlights || coated.Share == 0
                ? 0
                : coated.Share * Microfacets.Highlight(
                    normal, eye, vector, alpha, cos => coated.Coat.ReflectanceAt(cos, coated.Outside));

            // Made up for as any rough lobe is, where the coat is rough or an area light's patch widens it.  A smooth
            // coat's highlight of a lamp that is a point is a mirror image drawn as a narrow lobe, and is left be.
            if (factor != 0 && (coated.Coat.IsRough || spread > 0))
            {
                factor *= Microfacets.Compensation(
                    eye.Dot(normal), alpha,
                    Microfacets.GlassReflectanceFromAround(coated.Outside, coated.Coat.IndexOfRefraction));
            }

            if (factor != 0)
                coatColor = EmittedToward<TS>(sample) * factor;
        }

        // A cloth's fibers give back their share of the lamp's light toward a graze, and what they give back
        // never reaches the weave beneath them.
        TS sheenColor = TS.Black;

        if (sheen is not null && lightDotNormal > 0)
        {
            double beneath = sheen.Beneath(eye.Dot(normal), lightDotNormal);

            diffuseColor *= beneath;
            specularColor *= beneath;

            if (highlights)
            {
                sheenColor = EmittedToward<TS>(sample) * TS.FromReflectance(sheen.Color) *
                             sheen.Highlight(normal, eye, vector);
            }
        }

        if (!highlights)
            return ambientColor + diffuseColor * reaching;

        if (coat is null && sheen is null)
            return ambientColor + diffuseColor * reaching + specularColor * reaching;

        return ambientColor + diffuseColor * reaching + specularColor * reaching + coatColor * reaching +
               sheenColor * reaching;
    }

    /// <summary>
    /// This method returns what grains on a surface that is not rough mirror, at the cosine the eye meets one at:
    /// a non-metal's square-on share, climbing toward a graze by Schlick's reckoning.
    /// </summary>
    private static double GrainReflectanceAt(double cos) =>
        Glints.GrainReflectance + (1 - Glints.GrainReflectance) * Math.Pow(1 - Math.Clamp(cos, 0, 1), 5);

    /// <summary>
    /// This method returns how much of the smooth highlight a sample of this light gets from glints at a place:
    /// see <see cref="Glints.ShareAt"/>.  All of it for a ray with no footprint, which has no pixel to count over.
    /// </summary>
    private double GlintShareOf(
        Glints glints, Material material, Surface surface, Point point, Footprint footprint, Portals portals,
        Vector normal, Vector eye, double alpha, LightSample sample)
    {
        if (footprint is null || footprint.IsEmpty)
            return 1;

        Point local = material.WorldToAnchor(surface, point, portals);
        Footprint there = material.WorldToAnchor(surface, footprint, portals, point);

        return glints.ShareAt(local, footprint, there, normal, (eye + sample.Direction).Unit, alpha, SpreadOf(sample));
    }

    /// <summary>
    /// This method returns only the glow of this light through rough glass at a point on the glass's
    /// far side from it -- what <see cref="ApplyPhong{TS}"/> gives there, without the ambient term and
    /// in full rather than shared.  It is what the near side of a pane, aiming at the lamp, finds at
    /// the far side.
    /// </summary>
    /// <param name="point">The point on the glass, on its far side from the light.</param>
    /// <param name="eye">The eye vector, from inside the glass.</param>
    /// <param name="normal">The surface normal on the eye's side.</param>
    /// <param name="surface">The glass.</param>
    /// <param name="sample">The place on the light the glow is looked at from.</param>
    /// <param name="lightReaching">How much of this light arrives at the glass.</param>
    /// <param name="glass">The indices of refraction on the eye's side and the far side.</param>
    /// <param name="footprint">How much of the surface the ray that found this point covers there.</param>
    /// <param name="portals">The instances this point was found through, if any.</param>
    /// <param name="material">The material to shade with, where it is not the surface's own; see
    /// <see cref="Intersection.Material"/>.</param>
    /// <typeparam name="TS">The kind of light being carried.</typeparam>
    /// <returns>The glow, or black where there is none.</returns>
    public TS GlowThrough<TS>(
        Point point, Vector eye, Vector normal, Surface surface, LightSample sample, TS lightReaching,
        (double Near, double Far) glass, Footprint footprint = null, Portals portals = default,
        Material material = null)
        where TS : struct, ISpectrum<TS>
    {
        material ??= surface.Material ?? Material.Default;
        double intensity = sample.Cone * FadingOver(sample.Distance);
        TS reaching = intensity == 1 ? lightReaching : lightReaching * intensity;

        if (reaching.IsBlack || !material.IsRough || sample.Direction.Dot(normal) >= 0)
            return TS.Black;

        TS pigmentColor = TS.FromReflectance(
            material.GetColorFor(surface, point, normal, footprint, portals, new Viewing(eye, normal, sample.Direction)));

        return GlowOf(eye, normal, material, pigmentColor, sample, glass, 1) * reaching;
    }

    /// <summary>
    /// This method works out a light's glow through rough glass, from the same facets as the blur,
    /// before anything stands in its way.
    /// </summary>
    private TS GlowOf<TS>(
        Vector eye, Vector normal, Material material, TS pigmentColor, LightSample sample,
        (double Near, double Far) sides, double share)
        where TS : struct, ISpectrum<TS>
    {
        double alpha = material.Roughness * material.Roughness;
        // Made up for what the facets let through to one another rather than on, as the glass's own rays are; see
        // Microfacets.GlassCompensation.
        double factor = share *
                        Microfacets.TransmittedHighlight(normal, eye, sample.Direction, alpha, sides.Near, sides.Far) *
                        Microfacets.GlassCompensation(eye.Dot(normal), alpha, sides.Near, sides.Far);

        if (factor <= 0)
            return TS.Black;

        // As much as gets through here, which is the pigment's own say as well as the material's: glass made
        // clear by its pigment's alpha, as the docs suggest writing it, otherwise glowed with none of its lamp.
        TS glow = EmittedToward<TS>(sample) * (factor * (1 - (1 - material.Transparency) * pigmentColor.Alpha));

        // Coming through this surface, the light is colored by it as any ray crossing it is.
        if (material.Interior.Filter > 0)
            glow *= material.Interior.GetFilterTint(pigmentColor);

        return glow;
    }
}
