using RayTracer.Basics;

namespace RayTracer.Geometry;

/// <summary>
/// This class says, cheaply, whether a ray's line comes near enough to a curved run of tube to meet it at all.
/// <para>
/// **Finding where a ray meets a curved tube is dear**: a polynomial of the sixth or the tenth degree is pinned
/// down and its roots found, and a box round a curve is nearly all empty -- a vault's rib, an eighth of a meter
/// thick, stands in a box five meters each way, and every ray through the box paid for a solve that found
/// nothing.  So the curve is cut into short pieces, each of which lies within a rod about its chord: a Bézier
/// curve lies within the points that control it, each piece of one is a Bézier curve with control points of its
/// own, and the tube is balls strung along it, none wider than the widest control point says.  A line that
/// passes every rod by passes the tube by.
/// </para>
/// </summary>
internal sealed class TubeReach
{
    /// <summary>
    /// How many pieces a curve is cut into.  A quarter of a circle cut so strays from each chord by a
    /// thousandth of its radius, which is next to nothing beside any tube worth drawing.
    /// </summary>
    private const int Pieces = 16;

    /// <summary>
    /// How many numbers each rod takes: where its chord begins (three), the chord (three), its length squared,
    /// how far about the chord the rod goes, squared, and how far about the chord's middle, squared.
    /// </summary>
    private const int Stride = 9;

    private readonly double[] _rods = new double[Pieces * Stride];

    /// <summary>
    /// This constructor lays the rods along a tube.
    /// </summary>
    /// <param name="controls">The control points of the tube's middle.</param>
    /// <param name="radii">The tube's radius at each of them.</param>
    public TubeReach(Point[] controls, params double[] radii)
    {
        double radius = radii.Max();

        for (int piece = 0; piece < Pieces; piece++)
        {
            Point[] part = Casing.Between(controls, (double) piece / Pieces, (double) (piece + 1) / Pieces);
            Point start = part[0];
            Vector chord = part[^1] - start;
            double square = chord.Dot(chord);
            double astray = part.Max(point => OffTheChord(point - start, chord, square));
            // A little over, so that no crossing the solve would find is lost to rounding here.
            double reach = (radius + astray) * 1.000001 + Math.Sqrt(square) * 1e-9;
            double round = reach + Math.Sqrt(square) / 2;
            int at = piece * Stride;

            _rods[at] = start.X;
            _rods[at + 1] = start.Y;
            _rods[at + 2] = start.Z;
            _rods[at + 3] = chord.X;
            _rods[at + 4] = chord.Y;
            _rods[at + 5] = chord.Z;
            _rods[at + 6] = square;
            _rods[at + 7] = reach * reach;
            _rods[at + 8] = round * round;
        }
    }

    /// <summary>
    /// This method returns how far a place lies from a chord.
    /// </summary>
    private static double OffTheChord(Vector from, Vector chord, double square)
    {
        double share = square > 0 ? Math.Clamp(from.Dot(chord) / square, 0, 1) : 0;

        return (from - chord * share).Magnitude;
    }

    /// <summary>
    /// This method returns whether a ray's line, ahead of where it sets off or behind, comes within reach of the
    /// tube.  It may say so of a line that just misses, and never says not of one that meets it.
    /// </summary>
    /// <param name="ray">The ray, in the tube's own space.</param>
    /// <returns><c>true</c>, if the tube may be met, or <c>false</c>, if it cannot be.</returns>
    public bool MayMeet(Ray ray)
    {
        double ox = ray.Origin.X, oy = ray.Origin.Y, oz = ray.Origin.Z;
        double dx = ray.Direction.X, dy = ray.Direction.Y, dz = ray.Direction.Z;
        double perSquare = 1 / (dx * dx + dy * dy + dz * dz);

        for (int at = 0; at < _rods.Length; at += Stride)
        {
            double ux = _rods[at + 3], uy = _rods[at + 4], uz = _rods[at + 5];
            double wx = _rods[at] - ox, wy = _rods[at + 1] - oy, wz = _rods[at + 2] - oz;

            // How far off the line passes the chord's middle, which settles most.  What is allowed over it goes
            // as the square of how far off the ray set out, as the rounding does.
            double mx = wx + ux / 2, my = wy + uy / 2, mz = wz + uz / 2;
            double away = mx * mx + my * my + mz * mz;
            double along = mx * dx + my * dy + mz * dz;
            double spare = away * 1e-12;

            if (away - along * along * perSquare > _rods[at + 8] + spare)
                continue;

            // And how far off it passes the chord: both seen down the line, where the line is a point.
            double alongW = (wx * dx + wy * dy + wz * dz) * perSquare;
            double alongU = (ux * dx + uy * dy + uz * dz) * perSquare;

            wx -= alongW * dx;
            wy -= alongW * dy;
            wz -= alongW * dz;
            ux -= alongU * dx;
            uy -= alongU * dy;
            uz -= alongU * dz;

            double seen = ux * ux + uy * uy + uz * uz;
            double share = seen > _rods[at + 6] * 1e-18 ? -(wx * ux + wy * uy + wz * uz) / seen : 0;

            share = share < 0 ? 0 : share > 1 ? 1 : share;
            wx += share * ux;
            wy += share * uy;
            wz += share * uz;

            // Put this way about, a line that is no line at all is not taken for one that misses.
            if (!(wx * wx + wy * wy + wz * wz > _rods[at + 7] + spare))
                return true;
        }

        return false;
    }
}
