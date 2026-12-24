using Lex.Parser;
using RayTracer.Basics;
using RayTracer.Core;
using RayTracer.General;
using RayTracer.Geometry;
using RayTracer.Instructions.Core;
using RayTracer.Instructions.Transforms;

namespace RayTracer.Instructions.Surfaces;

/// <summary>
/// This class is used to resolve a value that is a surface.
/// </summary>
public class SurfaceResolver<TValue> : NamedObjectResolver<TValue>, ISurfaceResolver
    where TValue : Surface, new()
{
    /// <summary>
    /// This property holds the resolver for our turbulence's seed property.
    /// </summary>
    public Resolver<int?> SeedResolver { get; set; }

    /// <summary>
    /// This property holds the resolver for the material property of the surface.
    /// </summary>
    public Resolver<Material> MaterialResolver { get; set; }

    /// <summary>
    /// This property holds the resolver for the no shadow property of the surface.
    /// </summary>
    public Resolver<bool> NoShadowResolver { get; set; }

    /// <summary>
    /// This property holds the resolver for whether the surface turns the photons of a scene's caustics.
    /// </summary>
    public Resolver<bool> NoCausticsResolver { get; set; }

    /// <summary>
    /// This property holds the resolver for whether the sky comes into a room through the surface.
    /// </summary>
    public Resolver<bool> PortalResolver { get; set; }

    /// <summary>
    /// This property holds the resolver for how many places the stuff inside the surface is
    /// looked at from when it lights the scene.
    /// </summary>
    public Resolver<int?> GivesLightResolver { get; set; }

    /// <summary>
    /// This property holds the resolver for the bounding box property of our group.
    /// </summary>
    public BoundingBoxResolver BoundingBoxResolver { get; set; }

    /// <summary>
    /// This property holds what the scene said about where this surface goes in terms of the things
    /// beside it, in the order it said them.
    /// </summary>
    public List<PlacementResolver> PlacementResolvers { get; set; }

    /// <summary>
    /// This property holds the resolver for our surface's transform.
    /// </summary>
    public TransformResolver TransformResolver { get; set; }

    /// <summary>
    /// This property holds the resolver for how our surface moves while the shutter is open.
    /// </summary>
    public TransformResolver MotionResolver { get; set; }

    /// <summary>
    /// This property holds the resolver for the hair the surface grows, if it grows any.
    /// </summary>
    public HairGrowthResolver HairResolver { get; set; }

    /// <summary>
    /// This property holds the resolver for the weather the surface has been out in, if it says.
    /// </summary>
    public WeatherResolver WeatherResolver { get; set; }

    /// <summary>
    /// This property holds the resolver for what the scene says of the surface as a body, if it is one.
    /// </summary>
    public BodyResolver BodyResolver { get; set; }

    /// <summary>
    /// This property holds the resolver for the two named places the surface is stretched between, or null.
    /// </summary>
    public SpanResolver SpanResolver { get; set; }

    /// <summary>
    /// This property holds the resolver for how the surface is bent along a spline, or null.
    /// </summary>
    public DeformationResolver DeformationResolver { get; set; }

    /// <summary>
    /// This property notes whether this resolver would make the surface give light.
    /// </summary>
    public bool GivesLight => GivesLightResolver is not null;

    /// <summary>
    /// This method is used to execute the resolver to produce a value as a surface.
    /// </summary>
    /// <param name="context">The current render context.</param>
    /// <param name="variables">The current set of scoped variables.</param>
    public Surface ResolveToSurface(RenderContext context, Variables variables)
    {
        return Resolve(context, variables);
    }

    /// <summary>
    /// This method is used to apply our resolvers to the appropriate properties of a surface.
    /// </summary>
    /// <param name="context">The current render context.</param>
    /// <param name="variables">The current set of scoped variables.</param>
    /// <param name="value">The value to update.</param>
    protected override void SetProperties(RenderContext context, Variables variables, TValue value)
    {
        SeedResolver.AssignTo(value, target => target.Seed, context, variables);
        MaterialResolver.AssignTo(value, target => target.Material, context, variables);

        // This is the one place a material is written onto a surface rather than handed down to it,
        // so it is where the material learns which surface it belongs to.  See Material.Anchor.
        if (MaterialResolver is not null && value.Material is not null)
            value.Material.Anchor = value;

        NoShadowResolver.AssignTo(value, target => target.NoShadow, context, variables);
        NoCausticsResolver.AssignTo(value, target => target.NoCaustics, context, variables);
        PortalResolver.AssignTo(value, target => target.OpensToTheSky, context, variables);
        GivesLightResolver.AssignTo(value, target => target.GivesLightSamples, context, variables);
        HairResolver.AssignTo(value, target => target.HairGrowth, context, variables);
        WeatherResolver.AssignTo(value, target => target.Weather, context, variables);
        BodyResolver.AssignTo(value, target => target.Body, context, variables);
        SpanResolver.AssignTo(value, target => target.Span, context, variables);
        DeformationResolver.AssignTo(value, target => target.Deformation, context, variables);
        BoundingBoxResolver.AssignTo(value, target => target.BoundingBox, context, variables);

        if (TransformResolver is not null)
            value.Transform = StandingNow(context, variables);

        // A placement cannot be turned into a position here: it is a statement about the region
        // another surface occupies, and nothing has been built yet, let alone measured.  So the
        // request is carried onto the surface and settled once the whole group is standing.
        if (PlacementResolvers is not null)
        {
            value.Placements = PlacementResolvers
                .Select(placement => placement.Resolve(context, variables))
                .ToList();
        }

        // A motion is handed over as a recipe rather than a matrix, since how far through it to go
        // cannot be known until the camera says how many instants it will look at, which is settled
        // well after this -- with the names and settings as they stand here, so that one set again
        // further down the file does not change it after the fact, as it changed nothing else here.
        if (MotionResolver is not null)
        {
            RenderContext then = context.AsItStands();
            Variables names = variables.AsTheyStand();

            value.MotionAt = fraction => MotionResolver.ResolveAt(then, names, fraction);
        }

        // A placement that follows the time is a motion too, through the frame: as far through it as the shutter
        // is open, the surface stands where its placement puts it at that later time.  It is laid over the
        // placement at the frame's own instant, after any motion said outright.
        if (TimedMotionFor(context, variables, value.Transform) is { } timed)
        {
            Func<double, Matrix> said = value.MotionAt;

            value.MotionAt = said is null ? timed : fraction => said(fraction) * timed(fraction);
        }

        base.SetProperties(context, variables, value);
    }

    // How much of a frame is the moment after its instant; see StandingNow.
    private const double AMoment = 1e-4;

    /// <summary>
    /// This method returns where the surface is put, refusing a transform that squashes it flat -- but not one that
    /// is only passing through flat at a frame's instant, as something growing from nothing is at the animation's
    /// first.  That is put where it stands a moment later, when it is there, a ten-thousandth of a frame on.
    /// </summary>
    /// <param name="context">The current render context.</param>
    /// <param name="variables">The current set of scoped variables.</param>
    /// <returns>Where the surface is put.</returns>
    private Matrix StandingNow(RenderContext context, Variables variables)
    {
        Matrix now = TransformResolver.Resolve(context, variables, out TokenException complaint);

        if (complaint is null)
            return now;

        if (FollowsTheFrame(context, variables))
        {
            Matrix soon = TransformResolver.Resolve(
                context, Later(context, variables, AMoment), out TokenException still);

            if (still is null)
                return soon;
        }

        throw complaint;
    }

    // Whether what is written in terms of `time` here is written in terms of the frame's.  A scene that names
    // something `time` of its own means that by it: shifting the frame's under it would make a motion of nothing.
    private static bool FollowsTheFrame(RenderContext context, Variables variables) =>
        context.FrameInterval > 0 &&
        variables.GetValue("time", typeof(double)) is double time && time == context.Time;

    // The given names as they stand a share of a frame after its instant.
    private static Variables Later(RenderContext context, Variables variables, double fraction)
    {
        Variables later = new (variables);

        later.SetValue("time", context.Time + fraction * context.FrameInterval);

        return later;
    }

    /// <summary>
    /// This method returns, for a frame of an animation, the motion of a placement that follows the time: the
    /// way from where it puts the surface at the frame's instant to where it puts it a share of a frame later.
    /// A placement the time does not move -- it puts the surface in the same place a frame later -- has none.
    /// </summary>
    /// <param name="context">The current render context.</param>
    /// <param name="variables">The current set of scoped variables.</param>
    /// <param name="now">Where the placement puts the surface at the frame's instant.</param>
    /// <returns>The motion, or null.</returns>
    private Func<double, Matrix> TimedMotionFor(RenderContext context, Variables variables, Matrix now)
    {
        if (TransformResolver is null || !FollowsTheFrame(context, variables))
            return null;

        // Looked at a frame on whatever it comes to: something shrinking away may be flat by then, and stand here
        // in its last frame none the worse for it.  See Surface.StandingAt for the shutter that sees it so.
        if (TransformResolver.ResolveAt(context, Later(context, variables, 1), 1).Matches(now))
            return null;

        // Worked out later, with the names and settings as they stand here; see the motion above.
        RenderContext then = context.AsItStands();
        Variables names = variables.AsTheyStand();
        Matrix undo = now.Invert();

        return fraction => TransformResolver.ResolveAt(then, Later(then, names, fraction), 1) * undo;
    }

    /// <summary>
    /// This method creates a copy of this resolver.
    /// </summary>
    /// <returns>A clone of this resolver.</returns>
    public virtual object Clone()
    {
        SurfaceResolver<TValue> resolver = (SurfaceResolver<TValue>) MemberwiseClone();

        // **The two members parsing MUTATES, rather than assigns, have to be copies.**  A run of
        // transform clauses is handed the resolver it already has so that the run accumulates
        // instead of replacing what came before it, and a placement appends to its own list -- so a
        // shallow copy leaves every use of one named surface writing into the same transform.
        //
        // What that looked like: `object ear { translate A }` and `object ear { translate B }` put
        // BOTH ears at A + B, one inside the other, so the pair of them read as a single ear in the
        // wrong place -- and with the two translations roughly opposite, as a pair of ears usually
        // is, the sum landed nowhere near the head and neither ear could be found at all.  Using
        // the shape once was fine, which is what made it look like a problem with the second use.
        //
        // Every other member here is assigned wholesale by the parser, so those may be shared.
        resolver.TransformResolver = (TransformResolver) TransformResolver?.Clone();
        resolver.PlacementResolvers = PlacementResolvers is null ? null : [..PlacementResolvers];

        return resolver;
    }

    /// <summary>
    /// This method lays what this resolver says over a surface already made.
    /// </summary>
    /// <param name="context">The current render context.</param>
    /// <param name="variables">The current set of scoped variables.</param>
    /// <param name="surface">The surface already made.</param>
    public void ApplyToSurface(RenderContext context, Variables variables, Surface surface)
    {
        if (surface is not TValue value)
            return;

        Matrix already = value.Transform;
        Func<double, Matrix> moving = value.MotionAt;

        // The call's own motions -- said outright, or a placement that follows the time -- are worked out alone,
        // and the body's laid beneath them below.
        value.MotionAt = null;

        ApplyTo(context, variables, value);

        Matrix outer = already is not null && TransformResolver is not null ? value.Transform : Matrix.Identity;

        // What the call said belongs *outside* what the primitive already made.  The body's transform
        // is written in the primitive's own frame and the call's is written in the caller's, so the
        // two compose -- the call's last, since it is the outer one -- rather than the call's simply
        // replacing what the body said.
        //
        // Assigning over it is what used to happen, and it went unnoticed for as long as it did
        // because every primitive written so far hands back a group with no transform of its own,
        // keeping its transforms on the things inside.  The moment one puts a transform on the thing
        // it gives back -- a stone scaled to size, say -- a call that adds `translate` to place it
        // threw the size away.
        if (already is not null && TransformResolver is not null)
            value.Transform = value.Transform * already;

        // And a motion the body gave is written in the primitive's frame too, inside the call's transform, as a
        // child's motion is inside its group's: carried out through that transform, beneath the call's own.  Left
        // as it was, it moved the thing about the caller's origin, a bar the body spun swinging round it; and a
        // call's motion threw it away.
        if (moving is not null)
        {
            Matrix undo = outer.Invert();
            Func<double, Matrix> called = value.MotionAt;

            value.MotionAt = called is null
                ? fraction => outer * moving(fraction) * undo
                : fraction => called(fraction) * outer * moving(fraction) * undo;
        }
    }
}
