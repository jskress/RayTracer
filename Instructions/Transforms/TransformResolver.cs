using Lex.Parser;
using RayTracer.Basics;
using RayTracer.Extensions;
using RayTracer.General;

namespace RayTracer.Instructions.Transforms;

/// <summary>
/// This class is used to resolve a value that is a matrix.
/// </summary>
/// <remarks>
/// Note: This class extends <see cref="ObjectResolver{TValue}"/> for the convenience of
/// playing nice with the variable and extensible items systems; we provide our own
/// <c>Resolve()</c> method.
/// </remarks>
public class TransformResolver : ObjectResolver<Matrix>, ICloneable
{
    /// <summary>
    /// This property holds the list of creators for the collection of transforms that will
    /// be combined for our final value.
    /// </summary>
    public List<TransformCreator> TransformCreators { get; private set; } = [];

    private bool _reversed;

    /// <summary>
    /// This method is used to execute the resolver to produce a value.  A transform that squashes space flat is
    /// refused, against the text that wrote it: everything put somewhere by a transform is met by carrying rays back
    /// through it, and there is no way back from flat.  Its inverse comes out as sixteen of no number at all, which
    /// used to make some surfaces vanish and others stop the render with a complaint about an algorithm.
    /// </summary>
    /// <param name="context">The current render context.</param>
    /// <param name="variables">The current set of scoped variables.</param>
    public override Matrix Resolve(RenderContext context, Variables variables)
    {
        Matrix transform = Resolve(context, variables, out TokenException complaint);

        return complaint is null ? transform : throw complaint;
    }

    /// <summary>
    /// This method builds the combined transform, handing back what there is to complain of in it, if it squashes
    /// space flat, rather than refusing it.
    /// </summary>
    /// <param name="context">The current render context.</param>
    /// <param name="variables">The current set of scoped variables.</param>
    /// <param name="complaint">What to refuse it with, or <c>null</c> if there is nothing wrong with it.</param>
    /// <returns>The combined transform.</returns>
    internal Matrix Resolve(RenderContext context, Variables variables, out TokenException complaint)
    {
        List<Matrix> transforms = TransformsAt(context, variables, 1);
        Matrix combined = Combined(transforms);

        // Each is asked for itself as well as the whole, since a scale of nought between two turns leaves the whole
        // a rounding error away from flat rather than flat.  They stand last written first, and the first written
        // of those at fault is the one to point at.
        int culprit = transforms.FindLastIndex(transform => !transform.CanInvert);

        // Several that each shrink a thing a very great deal may leave nothing of it between them.
        if (culprit < 0 && !combined.CanInvert)
            culprit = 0;

        complaint = culprit < 0 ? null : ComplaintAbout(TransformCreators[culprit], transforms[culprit]);

        return combined;
    }

    private static TokenException ComplaintAbout(TransformCreator creator, Matrix transform)
    {
        string message = double.IsFinite(transform.Determinant)
            ? creator.WhyItIsFlat(transform)
            : "This transform holds a number that is infinite, or is no number at all.";

        return new TokenException(message) { Token = creator.ErrorToken };
    }

    /// <summary>
    /// This method builds the combined transform as it stands some fraction of the way through
    /// being applied, which is what a motion asks for at each instant the shutter is open.  It is
    /// built whatever it comes to: a motion may carry a thing through flat on its way.
    /// </summary>
    /// <param name="context">The current render context.</param>
    /// <param name="variables">The current set of scoped variables.</param>
    /// <param name="fraction">How much of the transform to apply, from zero to one.</param>
    public Matrix ResolveAt(RenderContext context, Variables variables, double fraction)
    {
        return Combined(TransformsAt(context, variables, fraction));
    }

    // Each of our transforms so far through being applied, the last written first.
    private List<Matrix> TransformsAt(RenderContext context, Variables variables, double fraction)
    {
        if (!_reversed)
        {
            TransformCreators.Reverse();

            _reversed = true;
        }

        return TransformCreators
            .Select(creator => creator.ResolveAt(context, variables, fraction))
            .ToList();
    }

    private static Matrix Combined(List<Matrix> transforms)
    {
        return transforms.IsEmpty()
            ? Matrix.Identity
            : transforms[1..].Aggregate(
                transforms[0],
                (accumulator, next) => accumulator * next);
    }

    /// <summary>
    /// This method is used to apply our resolvers to the appropriate properties of a named
    /// object.
    /// </summary>
    /// <param name="context">The current render context.</param>
    /// <param name="variables">The current set of scoped variables.</param>
    /// <param name="value">The value to update.</param>
    protected override void SetProperties(RenderContext context, Variables variables, Matrix value)
    {
        // Since we hijack the Resolve() method, we don't really need to do anything here.
    }

    /// <summary>
    /// This method creates a copy of this resolver.
    /// </summary>
    /// <returns>A clone of this resolver.</returns>
    public object Clone()
    {
        TransformResolver resolver = (TransformResolver) MemberwiseClone();

        // Force the lists to be physically different, but with the same content.
        resolver.TransformCreators = [..resolver.TransformCreators];

        return resolver;
    }
}
