using RayTracer.Basics;
using RayTracer.Graphics;
using RayTracer.Instructions.Pigments;
using RayTracer.Pigments;

namespace RayTracer.Terms;

/// <summary>
/// This class contains all our supported type conversions.
/// </summary>
internal static class TypeConversions
{
    /// <summary>
    /// This method is used to coerce the given value to the specified target type.
    /// </summary>
    /// <param name="value">The value to coerce.</param>
    /// <param name="targetTypes">The types to try for the coercion.</param>
    /// <returns>A result describing whether the value could be coerced and the value.</returns>
    internal static (CoercionResult, object) Coerce(object value, params Type[] targetTypes)
    {
        // Can't coerce when we don't know the target type, so just use what we've got.
        if (targetTypes == null || targetTypes.Length == 0)
            return (CoercionResult.NotCoerced, value);

        foreach (Type type in targetTypes)
        {
            (CoercionResult, object) coercion = CoerceToType(value, type);

            if (coercion.Item1 == CoercionResult.OfProperType)
                return coercion;
        }

        return (CoercionResult.CouldNotCoerce, value);
    }

    /// <summary>
    /// This method is used to attempt to coerce the given value to the indicated type.
    /// </summary>
    /// <param name="value">The value to coerce.</param>
    /// <param name="targetType">The type to coerce it to.</param>
    /// <returns>A result describing whether the value could be coerced and the value.</returns>
    private static (CoercionResult, object) CoerceToType(object value, Type targetType)
    {
        // Whatever satisfies a type satisfies its nullable form too, since a boxed value of the
        // one assigns straight to the other -- and a nullable is additionally satisfied by null.
        // So unwrap and ask about the underlying type.
        //
        // This has to come first.  A Nullable<T> reports itself as a value type, so the null
        // guard below would otherwise turn away the very value only a nullable can take; and
        // nothing further down recognizes one either, since the tests there are all for exact
        // types -- Nullable<int> is not typeof(int), so a nullable int fell past every branch to
        // the failure at the end.  That is what left every "seed" in the DSL unusable.
        Type underlyingType = Nullable.GetUnderlyingType(targetType);

        if (underlyingType is not null)
        {
            return value is null
                ? (CoercionResult.OfProperType, null)
                : CoerceToType(value, underlyingType);
        }

        // Can't coerce null to a value type.
        if (targetType.IsValueType && value == null)
            return (CoercionResult.CouldNotCoerce, null);

        // If the value is already of the right type, we're done.
        //
        // An interface has to be asked about separately: IsSubclassOf answers only about base
        // classes, so a value that plainly satisfies an interface was turned away by every test here
        // and fell to the failure at the end.  Nothing needed it until a pigment a scene had written
        // for itself began arriving as the makings of one rather than the thing itself.
        if (value == null || value.GetType() == targetType ||
            value.GetType().IsSubclassOf(targetType) ||
            (targetType.IsInterface && targetType.IsInstanceOfType(value)))
            return (CoercionResult.OfProperType, value);

        // Handle going to some form of tuple.  Only a tuple can become one, and it matters that
        // anything else falls past this rather than being turned away here: the conversion of a
        // color's name to the color itself sits below, and a string that stopped at this test could
        // never reach it.
        if (value is NumberTuple && (targetType == typeof(Point) || targetType == typeof(Vector) ||
                                     targetType == typeof(Color)))
            return CoerceTuples(value, targetType);
        
        // Handle going to a pigment.
        if (targetType == typeof(Pigment))
            return CoerceToPigment(value);

        if (value is string text && targetType == typeof(Color))
        {
            Color color = Colors.FromString(text);

            return color == null
                ? (CoercionResult.CouldNotCoerce, null)
                : (CoercionResult.OfProperType, color);
        }

        if (targetType == typeof(int) && value is double doubleValue)
            return (CoercionResult.OfProperType, Convert.ToInt32(doubleValue));

        if (targetType == typeof(short) && value is double shortValue)
            return (CoercionResult.OfProperType, Convert.ToInt16(shortValue));

        return targetType == typeof(string)
            ? (CoercionResult.OfProperType, value.ToString())
            : (CoercionResult.CouldNotCoerce, value);
    }

    /// <summary>
    /// This method is used to coerce a number tuple into an appropriate target type.
    /// </summary>
    /// <param name="value">The value to coerce.</param>
    /// <param name="targetType">The type to coerce it to.</param>
    /// <returns>A result describing whether the value could be coerced and the value.</returns>
    private static (CoercionResult, object) CoerceTuples(object value, Type targetType)
    {
        if (value is not NumberTuple tuple)
            return (CoercionResult.CouldNotCoerce, value);

        CoercionResult coercionResult = CoercionResult.OfProperType;

        // The fourth number of a list is one its author wrote, a color's alpha.  A point's or a vector's is nobody's:
        // it is only how the arithmetic tells the two apart, one for a point and nought for a vector, and means nothing
        // to whatever the value is made into.  Carried over, it made every vector used as a color -- a blend of two
        // lists, a list scaled -- wholly transparent, and every one used as a point a place that no transform could
        // move: a lamp stood by such a blend stayed behind when its group was moved.
        bool hasW = value.GetType() == typeof(NumberTuple) && !double.IsNaN(tuple.W);

        if (targetType == typeof(Color))
        {
            value = hasW
                ? new Color(tuple.X, tuple.Y, tuple.Z, tuple.W)
                : new Color(tuple.X, tuple.Y, tuple.Z);
        }
        else if (targetType == typeof(Point))
        {
            value = hasW
                ? new Point(tuple.X, tuple.Y, tuple.Z, tuple.W)
                : new Point(tuple.X, tuple.Y, tuple.Z);
        }
        else if (targetType == typeof(Vector))
        {
            value = hasW
                ? new Vector(tuple.X, tuple.Y, tuple.Z, tuple.W)
                : new Vector(tuple.X, tuple.Y, tuple.Z);
        }
        else
            coercionResult = CoercionResult.CouldNotCoerce;

        return (coercionResult, value);
    }

    /// <summary>
    /// This method is used to coerce a number tuple into a pigment.
    /// </summary>
    /// <param name="value">The value to coerce.</param>
    /// <returns>A result describing whether the value could be coerced and the value.</returns>
    private static (CoercionResult, object) CoerceToPigment(object value)
    {
        // Something that is already the makings of a pigment is not a thing to make one *out of*, so
        // it is declined here and left for a later type to claim.  Without this it is swallowed:
        // nothing below recognizes it, so it falls through as "could not", and the caller sees a
        // nothing where it had asked about a pigment.  That is how a pigment a scene wrote for itself
        // vanished on its way to being used.
        if (value is IPigmentResolver)
            return (CoercionResult.CouldNotCoerce, value);

        CoercionResult result = CoercionResult.OfProperType;

        if (value is NumberTuple)
            (result, value) = CoerceTuples(value, typeof(Color));

        if (value.GetType() == typeof(Color))
            value = new SolidPigment((Color)value);
        else
            result = CoercionResult.CouldNotCoerce;

        return (result, value);
    }
}
