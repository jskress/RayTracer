using RayTracer.Basics;
using RayTracer.General;

namespace RayTracer.Instructions.Transforms;

/// <summary>
/// This class provides the means for creating a single scale matrix.
/// </summary>
public class ScaleCreator : TransformCreator
{
    /// <summary>
    /// Scaling by nothing means scaling by one, so a scale given part way is measured from there
    /// rather than from zero, which would shrink the thing away to nothing at the outset.
    /// </summary>
    protected override double IdentityValue => 1;

    /// <summary>
    /// This method says what is wrong with this scale when it came out squashing space flat: which way it is nought.
    /// </summary>
    /// <param name="transform">What it came out as.</param>
    /// <returns>What is wrong with it.</returns>
    internal override string WhyItIsFlat(Matrix transform)
    {
        string[] axes = [..new[] { "X", "Y", "Z" }.Where((_, index) => transform.Entry(index, index) == 0)];

        return axes.Length switch
        {
            // None is nought outright, only so small that the three together come to nothing.
            0 => "This scale is so small that it leaves nothing of what it is put on.",
            3 => "This scale is 0, which leaves nothing of what it is put on.",
            _ => $"This scale is 0 along {string.Join(" and ", axes)}, which squashes what it is put on flat."
        };
    }

    /// <summary>
    /// This method is used to create the appropriate scale matrix, based on the given
    /// values.
    /// </summary>
    /// <param name="context">The current render context.</param>
    /// <param name="doubles">The array of doubles, if any, our terms resolved to.</param>
    /// <param name="tuples">The array of tuples, if any, our terms resolved to.</param>
    /// <returns>The created matrix.</returns>
    protected override Matrix CreateTransform(RenderContext context, double[] doubles, NumberTuple[] tuples)
    {
        return Axis switch
        {
            TransformAxis.X => RayTracer.Basics.Transforms.Scale(doubles[0], 1, 1),
            TransformAxis.Y => RayTracer.Basics.Transforms.Scale(1, doubles[0], 1),
            TransformAxis.Z => RayTracer.Basics.Transforms.Scale(1, 1, doubles[0]),
            TransformAxis.All when doubles.Length > 0 =>
                RayTracer.Basics.Transforms.Scale(doubles[0]),
            TransformAxis.All when tuples.Length > 0 =>
                RayTracer.Basics.Transforms.Scale(tuples[0].X, tuples[0].Y, tuples[0].Z),
            TransformAxis.None => throw new Exception("Invalid scale"),
            _ => throw new Exception("Invalid scale")
        };
    }
}
