using RayTracer.Basics;
using RayTracer.Graphics;
using RayTracer.Pigments;
using RayTracer.Terms;

namespace Tests;

[TestClass]
public class TestTypeConversions
{
    /// <summary>
    /// The DSL hands numbers around as doubles, so this is the shape every number literal
    /// arrives in.
    /// </summary>
    private static object Coerce<TTarget>(object value)
    {
        (CoercionResult result, object coerced) = CoerceWithResult<TTarget>(value);

        Assert.AreEqual(CoercionResult.OfProperType, result,
            $"could not coerce {value ?? "null"} to {typeof(TTarget).Name}");

        return coerced;
    }

    private static (CoercionResult, object) CoerceWithResult<TTarget>(object value)
    {
        // TypeConversions is internal, so reach it the way the Terms layer does.
        return (ValueTuple<CoercionResult, object>) typeof(Term).Assembly
            .GetType("RayTracer.Terms.TypeConversions")!
            .GetMethod("Coerce", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
            .Invoke(null, [value, new[] { typeof(TTarget) }])!;
    }

    [TestMethod]
    public void TestANumberBecomesANullableInt()
    {
        // Every "seed" in the DSL runs through here, and none of them worked: a Nullable<int>
        // matches none of the exact-type tests further down, so it fell past all of them to the
        // failure at the end -- "Could not convert 7 to any of the types, Nullable`1".  Nothing
        // in the gallery names a seed, which is how that went unnoticed.
        Assert.AreEqual(7, Coerce<int?>(7.0));
    }

    [TestMethod]
    public void TestNullIsFineForANullableButNotForItsUnderlyingType()
    {
        // The one value a nullable can take that its underlying type cannot.  This is why the
        // nullable has to be unwrapped ahead of the null guard: Nullable<int> reports itself as
        // a value type, so that guard would otherwise reject exactly this.
        (CoercionResult nullableResult, object nullableValue) = CoerceWithResult<int?>(null);

        Assert.AreEqual(CoercionResult.OfProperType, nullableResult);
        Assert.IsNull(nullableValue);

        (CoercionResult intResult, _) = CoerceWithResult<int>(null);

        Assert.AreEqual(CoercionResult.CouldNotCoerce, intResult);
    }

    [TestMethod]
    public void TestANullableTakesTheSameConversionsItsUnderlyingTypeDoes()
    {
        // A nullable should be no harder to satisfy than what it wraps, so whatever reaches the
        // underlying type must reach it too -- including a rounded double.
        Assert.AreEqual(7, Coerce<int?>(7.0));
        Assert.AreEqual(7, Coerce<int>(7.0));
        Assert.AreEqual((short) 7, Coerce<short?>(7.0));
        Assert.AreEqual(true, Coerce<bool?>(true));
    }

    [TestMethod]
    public void TestNonNullableConversionsStillWork()
    {
        // A guard that unwrapping nullables first didn't disturb anything already working.
        Assert.AreEqual(7, Coerce<int>(7.0));
        Assert.AreEqual("7", Coerce<string>(7.0));
        Assert.IsInstanceOfType<Point>(Coerce<Point>(new NumberTuple(1, 2, 3, double.NaN)));
        Assert.IsInstanceOfType<Vector>(Coerce<Vector>(new NumberTuple(1, 2, 3, double.NaN)));
        Assert.IsInstanceOfType<Color>(Coerce<Color>(new NumberTuple(1, 2, 3, double.NaN)));
    }

    [TestMethod]
    public void TestAVectorUsedAsAColorIsOpaque()
    {
        // A vector's fourth number is nought, which is how the arithmetic knows it for one, and says nothing of how
        // opaque a color is.  It was once taken for alpha, so that a color worked out as a vector was not there at all.
        Assert.IsTrue(new Color(0.6, 0.4, 0.2).Matches((Color) Coerce<Color>(new Vector(0.6, 0.4, 0.2))));
        Assert.IsTrue(new Color(0.6, 0.4, 0.2).Matches((Color) Coerce<Color>(new Point(0.6, 0.4, 0.2))));

        // However a transform left it.
        Assert.IsTrue(new Color(0.6, 0.4, 0.2).Matches((Color) Coerce<Color>(new Point(0.6, 0.4, 0.2, 0.5))));

        // And the same on the way to a pigment.
        SolidPigment pigment = (SolidPigment) Coerce<Pigment>(new Vector(0.6, 0.4, 0.2));

        Assert.IsTrue(new Color(0.6, 0.4, 0.2).Matches(pigment.GetColorFor(Point.Zero)));
    }

    [TestMethod]
    public void TestAListOfFourNumbersKeepsItsAlpha()
    {
        Assert.IsTrue(new Color(0.6, 0.4, 0.2, 0.5).Matches(
            (Color) Coerce<Color>(new NumberTuple(0.6, 0.4, 0.2, 0.5))));
        Assert.IsTrue(new Color(0.6, 0.4, 0.2, 0).Matches(
            (Color) Coerce<Color>(new NumberTuple(0.6, 0.4, 0.2, 0))));
    }

    [TestMethod]
    public void TestAPointAndAVectorEachBecomeTheOtherWhole()
    {
        // A point is one a transform moves, and a vector one it only turns, by their fourth numbers: so neither may
        // bring its own along when it is made into the other.
        Assert.AreEqual(new Point(1, 2, 3), Coerce<Point>(new Vector(1, 2, 3)));
        Assert.AreEqual(new Vector(1, 2, 3), Coerce<Vector>(new Point(1, 2, 3)));

        Matrix moved = Transforms.Translate(10, 0, 0);

        Assert.IsTrue(new Point(11, 2, 3).Matches(moved * (Point) Coerce<Point>(new Vector(1, 2, 3))));
        Assert.IsTrue(new Vector(1, 2, 3).Matches(moved * (Vector) Coerce<Vector>(new Point(1, 2, 3))));
    }
}
