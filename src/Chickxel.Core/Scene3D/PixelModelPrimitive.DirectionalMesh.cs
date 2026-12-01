using System.Numerics;
using Chickxel.Core.Model;
using Chickxel.Core.Pixelate;

namespace Chickxel.Core.Scene3D;

public sealed partial record PixelModelPrimitive
{
    internal void AppendDirectionalMesh(int modelWidth, int modelHeight, int modelDepth, List<PosedPrimitive> primitives)
    {
        var positions = new List<Vector3>();
        var normals = new List<Vector3>();
        var indices = new List<int>();
        AppendBaseMesh(modelWidth, modelHeight, modelDepth, positions, normals, null, null, indices);
        primitives.Add(new DirectionalMesher(this, modelWidth, modelHeight, modelDepth, positions, normals, indices).Build());
    }

    private sealed class DirectionalMesher
    {
        // One triangle clipped by six cell planes and up to six paint planes.
        private const int MaxPolygon = 16;
        private const float SectionEpsilon = 1e-5f;
        private const float FacingEpsilon = 1e-7f;
        private static readonly (PixelModelSide Side, Vector3 Outward)[] Projections =
        [
            (PixelModelSide.Front, Vector3.UnitZ), (PixelModelSide.Back, -Vector3.UnitZ),
            (PixelModelSide.Left, -Vector3.UnitX), (PixelModelSide.Right, Vector3.UnitX),
            (PixelModelSide.Top, Vector3.UnitY), (PixelModelSide.Bottom, -Vector3.UnitY),
        ];

        private readonly PixelModelPrimitive _shape;
        private readonly Vector3 _origin;
        private readonly int[] _sizes;
        private readonly bool[][] _splits;
        private readonly bool[][] _walls;
        private readonly bool[] _painted = new bool[Projections.Length];
        private readonly Vertex[] _source;
        private readonly List<int> _sourceIndices;
        private readonly int[] _outputBySource;
        private readonly Color32 _baseColor;
        private readonly Vector4 _baseLinear;
        private readonly bool _mayCut;
        private readonly List<Vector3> _positions = [];
        private readonly List<Vector3> _normals = [];
        private readonly List<Vector4> _colors = [];
        private readonly List<int> _indices = [];

        private readonly record struct Vertex(Vector3 P, Vector3 N, int Source = -1);
        private readonly record struct FacePaint(Vector3 Outward, Color32 Color);
        private readonly record struct SectionEdge(float U0, float V0, float U1, float V1)
        {
            internal double At(double v) => v == V0 ? U0 : v == V1 ? U1 : U0 + ((double)U1 - U0) * ((v - V0) / ((double)V1 - V0));
        }

        internal DirectionalMesher(PixelModelPrimitive shape, int modelWidth, int modelHeight, int modelDepth,
            List<Vector3> positions, List<Vector3> normals, List<int> indices)
        {
            _shape = shape;
            _origin = new Vector3(shape.X - modelWidth / 2f, modelHeight / 2f - shape.Y, modelDepth / 2f - shape.Z);
            _sizes = [shape.Width, shape.Height, shape.Thickness];
            _splits = [new bool[shape.Width], new bool[shape.Height], new bool[shape.Thickness]];
            _walls = [new bool[shape.Width], new bool[shape.Height], new bool[shape.Thickness]];
            _source = new Vertex[positions.Count];
            _sourceIndices = indices;
            _outputBySource = new int[positions.Count];
            _baseColor = shape.Color.WithAlpha(255);
            _baseLinear = Linear(_baseColor);
            _mayCut = shape.Holes is not null || shape.HorizontalHoles is not null || shape.VerticalHoles is not null;
            for (int i = 0; i < positions.Count; i++)
            {
                var p = Flip(positions[i] - _origin);
                _source[i] = new Vertex(new Vector3(Snap(p.X), Snap(p.Y), Snap(p.Z)), normals[i], i);
            }
        }

        internal PosedPrimitive Build()
        {
            MarkPaint(0, 2, _shape.Paint);
            MarkPaint(1, 2, _shape.BackPaint);
            MarkPaint(2, 0, _shape.LeftPaint);
            MarkPaint(3, 0, _shape.RightPaint);
            MarkPaint(4, 1, _shape.TopPaint);
            MarkPaint(5, 1, _shape.BottomPaint);
            MarkCuts(0, PixelModelSide.Left, _shape.HorizontalHoles);
            MarkCuts(1, PixelModelSide.Top, _shape.VerticalHoles);
            MarkCuts(2, PixelModelSide.Front, _shape.Holes);

            Span<Vertex> triangle = stackalloc Vertex[3];
            for (int i = 0; i < _sourceIndices.Count; i += 3)
            {
                triangle[0] = _source[_sourceIndices[i]];
                triangle[1] = _source[_sourceIndices[i + 1]];
                triangle[2] = _source[_sourceIndices[i + 2]];
                if (HasArea(triangle[0].P, triangle[1].P, triangle[2].P)) SplitSurface(triangle, 0, default);
            }
            if (_mayCut) AddCutWalls();

            return new PosedPrimitive(_positions.ToArray(), _normals.ToArray(), null, _colors.ToArray(), _indices.ToArray(),
                PixelModelSolid.Material) { Node = 0 };
        }

        private static Vector3 Flip(Vector3 p) => new(p.X, -p.Y, -p.Z);
        private static Vector4 Linear(Color32 c) => new(OkLab.ToLinear(c.R), OkLab.ToLinear(c.G), OkLab.ToLinear(c.B), 1);
        private static bool HasArea(Vector3 a, Vector3 b, Vector3 c) => Vector3.Cross(b - a, c - a).LengthSquared() > 1e-18f;
        private static float Snap(float value)
        {
            float integer = MathF.Round(value);
            return MathF.Abs(value - integer) < SectionEpsilon ? integer : value;
        }

        // The two coordinates on a grid plane are the cyclic successors of its normal axis.
        private static Vector3 Point(int axis, float at, float u, float v) => axis switch
        {
            0 => new(at, u, v),
            1 => new(v, at, u),
            _ => new(u, v, at),
        };

        private (int X, int Y, int Z) WorldCell(Vector3 p) => ((int)p.X + _shape.X, (int)p.Y + _shape.Y, (int)p.Z + _shape.Z);

        private bool IsCut(Vector3 p)
        {
            var (x, y, z) = WorldCell(p);
            return _shape.IsCut(x, y, z);
        }

        private void MarkPaint(int projection, int axis, PixelImage? map)
        {
            if (map is null) return;
            int uAxis = (axis + 1) % 3, vAxis = (axis + 2) % 3;
            var side = Projections[projection].Side;
            var previousRow = new Color32?[_sizes[uAxis]];
            for (int v = 0; v < _sizes[vAxis]; v++)
            {
                Color32? previousColumn = null;
                for (int u = 0; u < _sizes[uAxis]; u++)
                {
                    var (x, y, z) = WorldCell(Point(axis, 0, u, v));
                    var paint = _shape.ProjectedPaintAt(side, x, y, z);
                    if (paint.HasValue) _painted[projection] = true;
                    if (u > 0 && paint != previousColumn) _splits[uAxis][u] = true;
                    if (v > 0 && paint != previousRow[u]) _splits[vAxis][v] = true;
                    previousRow[u] = previousColumn = paint;
                }
            }
        }

        private void MarkCuts(int axis, PixelModelSide side, PixelImage? map)
        {
            if (map is null) return;
            int uAxis = (axis + 1) % 3, vAxis = (axis + 2) % 3;
            var previousRow = new bool[_sizes[uAxis]];
            for (int v = 0; v < _sizes[vAxis]; v++)
            {
                bool previousColumn = false;
                for (int u = 0; u < _sizes[uAxis]; u++)
                {
                    var (x, y, z) = WorldCell(Point(axis, 0, u, v));
                    bool cut = _shape.ProjectionHoleAt(side, x, y, z);
                    if (u > 0 && cut != previousColumn) _splits[uAxis][u] = _walls[uAxis][u] = true;
                    if (v > 0 && cut != previousRow[u]) _splits[vAxis][v] = _walls[vAxis][v] = true;
                    previousRow[u] = previousColumn = cut;
                }
            }
        }

        private int FirstCell(float lower, int axis) => Math.Clamp((int)MathF.Floor(lower), 0, _sizes[axis] - 1);
        private int LastCell(float upper, int first, int axis) => Math.Clamp((int)MathF.Ceiling(upper) - 1, first, _sizes[axis] - 1);

        private void SplitSurface(scoped ReadOnlySpan<Vertex> polygon, int axis, Vector3 cell)
        {
            if (axis == 3)
            {
                if (!_mayCut || !IsCut(cell)) Shade(polygon, cell);
                return;
            }

            float min = polygon[0].P[axis], max = min;
            foreach (var vertex in polygon[1..])
            {
                min = MathF.Min(min, vertex.P[axis]);
                max = MathF.Max(max, vertex.P[axis]);
            }
            int first = FirstCell(min, axis), last = LastCell(max, first, axis);
            int end = NextSplit(axis, first + 1, last);
            if (end > last)
            {
                cell[axis] = first;
                SplitSurface(polygon, axis + 1, cell);
                return;
            }

            Span<Vertex> low = stackalloc Vertex[MaxPolygon];
            Span<Vertex> high = stackalloc Vertex[MaxPolygon];
            for (int start = first; start <= last; start = end, end = NextSplit(axis, end + 1, last))
            {
                scoped ReadOnlySpan<Vertex> piece = polygon;
                if (start > first) piece = low[..ClipPosition(piece, low, axis, start, true)];
                if (piece.Length < 3) continue;
                if (end <= last) piece = high[..ClipPosition(piece, high, axis, end, false)];
                if (piece.Length < 3) continue;
                cell[axis] = start;
                SplitSurface(piece, axis + 1, cell);
            }
        }

        private int NextSplit(int axis, int start, int last)
        {
            while (start <= last && !_splits[axis][start]) start++;
            return start;
        }

        private static int ClipPosition(scoped ReadOnlySpan<Vertex> polygon, Span<Vertex> result, int axis, float edge, bool keepAbove)
            => Clip(polygon, result, default, axis, edge, keepAbove);

        // With a spatial plane, split the geometry; with a normal-space plane, only split its color assignment.
        private static int Clip(scoped ReadOnlySpan<Vertex> polygon, Span<Vertex> result, Vector3 direction,
            int axis = -1, float edge = 0, bool keepAbove = true)
        {
            float Distance(Vertex vertex) => axis < 0 ? Vector3.Dot(vertex.N, direction) : keepAbove ? vertex.P[axis] - edge : edge - vertex.P[axis];
            var a = polygon[^1];
            float da = Distance(a);
            int count = 0;
            foreach (var b in polygon)
            {
                float db = Distance(b);
                if ((da < 0 && db > 0) || (da > 0 && db < 0))
                {
                    // Always interpolate in the same order even if the adjacent triangle winds the edge backwards.
                    bool ordered = axis >= 0 ? a.P[axis] < b.P[axis] : da < 0;
                    var (lo, hi, d0, d1) = ordered ? (a, b, da, db) : (b, a, db, da);
                    float t = axis >= 0 ? (edge - lo.P[axis]) / (hi.P[axis] - lo.P[axis]) : d0 / (d0 - d1);
                    var p = Vector3.Lerp(lo.P, hi.P, t);
                    if (axis >= 0) p[axis] = edge;
                    result[count++] = new Vertex(p, Vector3.Lerp(lo.N, hi.N, t));
                }
                if (db >= 0) result[count++] = b;
                (a, da) = (b, db);
            }
            return count;
        }

        private void Shade(scoped ReadOnlySpan<Vertex> polygon, Vector3 cell, bool reverse = false)
        {
            var (x, y, z) = WorldCell(cell);
            var fallback = _shape.ColorAt(x, y);
            Span<FacePaint> paints = stackalloc FacePaint[6];
            bool changesTint = false;
            int count = 0;
            for (int i = 0; i < Projections.Length; i++)
            {
                if (!_painted[i]) continue;
                var (side, outward) = Projections[i];
                if (_shape.ProjectedPaintAt(side, x, y, z) is not { } paint) continue;
                foreach (var vertex in polygon)
                {
                    if (Vector3.Dot(vertex.N, outward) <= FacingEpsilon) continue;
                    paints[count++] = new FacePaint(outward, paint);
                    changesTint |= paint != fallback;
                    break;
                }
            }
            if (!changesTint)
            {
                Emit(polygon, fallback, reverse);
                return;
            }

            // On curves a painted direction can reach all the way to its silhouette. Where multiple
            // painted views meet, the most directly facing one wins; an opposite view never wins.
            for (int chosen = -1; chosen < count; chosen++) ShadeRegion(polygon, paints[..count], chosen, fallback, reverse);
        }

        private void ShadeRegion(scoped ReadOnlySpan<Vertex> polygon, scoped ReadOnlySpan<FacePaint> paints,
            int chosen, Color32 fallback, bool reverse)
        {
            Span<Vertex> a = stackalloc Vertex[MaxPolygon];
            Span<Vertex> b = stackalloc Vertex[MaxPolygon];
            scoped ReadOnlySpan<Vertex> region = polygon;
            bool useA = true;
            for (int i = 0; i < paints.Length; i++)
            {
                var direction = chosen < 0 ? -paints[i].Outward
                    : i == chosen ? paints[chosen].Outward : paints[chosen].Outward - paints[i].Outward;
                float min = float.PositiveInfinity, max = float.NegativeInfinity;
                foreach (var vertex in region)
                {
                    float score = Vector3.Dot(vertex.N, direction);
                    min = MathF.Min(min, score);
                    max = MathF.Max(max, score);
                }
                if (max <= FacingEpsilon)
                {
                    // A planar face may tie everywhere (for example, a sloped pyramid face).
                    if (min >= -FacingEpsilon && (chosen < 0 || chosen < i)) continue;
                    return;
                }
                if (min >= 0) continue;
                int length = useA ? Clip(region, a, direction) : Clip(region, b, direction);
                if (length < 3) return;
                region = useA ? a[..length] : b[..length];
                useA = !useA;
            }
            Emit(region, chosen < 0 ? fallback : paints[chosen].Color, reverse);
        }

        private void Emit(scoped ReadOnlySpan<Vertex> polygon, Color32 color, bool reverse)
        {
            var tint = color == _baseColor ? _baseLinear : Linear(color);
            int first = -1, previous = -1;
            for (int i = 2; i < polygon.Length; i++)
            {
                if (!HasArea(polygon[0].P, polygon[i - 1].P, polygon[i].P))
                {
                    previous = -1;
                    continue;
                }
                if (first < 0) first = AddVertex(polygon[0], tint);
                if (previous < 0) previous = AddVertex(polygon[i - 1], tint);
                int next = AddVertex(polygon[i], tint);
                _indices.Add(first);
                _indices.Add(reverse ? next : previous);
                _indices.Add(reverse ? previous : next);
                previous = next;
            }
        }

        private int AddVertex(Vertex vertex, Vector4 tint)
        {
            if (vertex.Source >= 0 && _outputBySource[vertex.Source] is var mapped && mapped > 0 && _colors[mapped - 1] == tint) return mapped - 1;
            int index = _positions.Count;
            _positions.Add(_origin + Flip(vertex.P));
            _normals.Add(vertex.N.LengthSquared() > 0 ? Vector3.Normalize(vertex.N) : Vector3.UnitY);
            _colors.Add(tint);
            if (vertex.Source >= 0) _outputBySource[vertex.Source] = index + 1;
            return index;
        }

        private void AddCutWalls()
        {
            var section = new List<SectionEdge>();
            var rows = new List<float>();
            var crossings = new List<(double U, int Edge)>();
            for (int axis = 0; axis < 3; axis++)
            {
                int uAxis = (axis + 1) % 3, vAxis = (axis + 2) % 3;
                for (int plane = 1; plane < _sizes[axis]; plane++)
                {
                    if (!_walls[axis][plane]) continue;
                    section.Clear();
                    rows.Clear();
                    CollectSection(axis, uAxis, vAxis, plane, section, rows);
                    if (section.Count == 0) continue;
                    // Between section endpoints and pixel boundaries, crossings are linear and
                    // cut/paint state is constant along the row. Pair crossings to preserve voids.
                    for (int v = 1; v < _sizes[vAxis]; v++)
                        if (_splits[vAxis][v]) rows.Add(v);
                    rows.Sort();
                    for (int r = 1; r < rows.Count; r++)
                    {
                        float v0 = rows[r - 1], v1 = rows[r];
                        if (v0 == v1) continue;
                        double middle = ((double)v0 + v1) / 2;
                        crossings.Clear();
                        for (int e = 0; e < section.Count; e++)
                        {
                            var edge = section[e];
                            if (edge.V0 < middle && middle < edge.V1) crossings.Add((edge.At(middle), e));
                        }
                        crossings.Sort(static (a, b) => a.U.CompareTo(b.U));
                        for (int e = 1; e < crossings.Count; e += 2)
                        {
                            var left = section[crossings[e - 1].Edge];
                            var right = section[crossings[e].Edge];
                            AddWallRow(axis, uAxis, vAxis, plane, v0, v1,
                                (float)left.At(v0), (float)left.At(v1), (float)right.At(v0), (float)right.At(v1));
                        }
                    }
                }
            }
        }

        private void CollectSection(int axis, int uAxis, int vAxis, int plane, List<SectionEdge> section, List<float> rows)
        {
            Span<int> tri = stackalloc int[3];
            Span<Vector3> intersection = stackalloc Vector3[2];
            for (int i = 0; i < _sourceIndices.Count; i += 3)
            {
                tri[0] = _sourceIndices[i];
                tri[1] = _sourceIndices[i + 1];
                tri[2] = _sourceIndices[i + 2];
                if (!HasArea(_source[tri[0]].P, _source[tri[1]].P, _source[tri[2]].P)) continue;
                int count = 0;
                for (int t = 0; t < 3; t++)
                {
                    var a = _source[tri[t]].P;
                    var b = _source[tri[(t + 1) % 3]].P;
                    if ((a[axis] < plane) == (b[axis] < plane)) continue;
                    if (a[axis] > b[axis]) (a, b) = (b, a);
                    intersection[count++] = Vector3.Lerp(a, b, (plane - a[axis]) / (b[axis] - a[axis]));
                }
                if (count != 2) continue;
                var (p, q) = (intersection[0], intersection[1]);
                if (p[vAxis] > q[vAxis]) (p, q) = (q, p);
                if (p[vAxis] == q[vAxis]) continue;
                section.Add(new SectionEdge(p[uAxis], p[vAxis], q[uAxis], q[vAxis]));
                rows.Add(p[vAxis]);
                rows.Add(q[vAxis]);
            }
        }

        private void AddWallRow(int axis, int uAxis, int vAxis, int plane, float v0, float v1,
            float left0, float left1, float right0, float right1)
        {
            int start = FirstCell(MathF.Min(left0, left1), uAxis);
            int end = LastCell(MathF.Max(right0, right1), start, uAxis);
            int v = FirstCell(v0, vAxis);
            Span<Vertex> polygon = stackalloc Vertex[4];
            Span<Vertex> lower = stackalloc Vertex[MaxPolygon];
            Span<Vertex> upper = stackalloc Vertex[MaxPolygon];
            int next = NextSplit(uAxis, start + 1, end);
            for (int u = start; u <= end; u = next, next = NextSplit(uAxis, next + 1, end))
            {
                var lowCell = Point(axis, plane - 1, u, v);
                var highCell = Point(axis, plane, u, v);
                bool lowCut = IsCut(lowCell), highCut = IsCut(highCell);
                if (lowCut == highCut) continue;
                var normal = Flip(Point(axis, lowCut ? -1 : 1, 0, 0));
                polygon[0] = new Vertex(Point(axis, plane, left0, v0), normal);
                polygon[1] = new Vertex(Point(axis, plane, right0, v0), normal);
                polygon[2] = new Vertex(Point(axis, plane, right1, v1), normal);
                polygon[3] = new Vertex(Point(axis, plane, left1, v1), normal);
                scoped ReadOnlySpan<Vertex> piece = polygon;
                if (u > start) piece = lower[..ClipPosition(piece, lower, uAxis, u, true)];
                if (piece.Length < 3) continue;
                if (next <= end) piece = upper[..ClipPosition(piece, upper, uAxis, next, false)];
                if (piece.Length >= 3) Shade(piece, lowCut ? highCell : lowCell, lowCut);
            }
        }
    }
}
