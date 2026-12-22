using System.Drawing;
using Chickxel.Core.Model;

namespace Chickxel.Core.Edit;

/// <summary>획 위의 입력 점 하나: 이미지 좌표(픽셀 가운데 = +0.5), 필압(0~1, 마우스 = 1), 속도(화면 px/ms, 모르면 0).</summary>
public readonly record struct BrushInput(double X, double Y, float Pressure = 1f, double Speed = 0);

/// <summary>획 위에 놓인 도장 하나(아직 크기·색을 정하지 않음 — <see cref="BrushStroke.Resolve"/>).</summary>
public readonly record struct BrushDab(Point Center, double Distance, float Pressure, double Speed, uint Seed);

/// <summary>정해진 도장: 가운데(흔들림 포함), 한 변(px), 불투명도(0~1), 색.</summary>
public readonly record struct ResolvedDab(Point Center, int Size, float Alpha, Color32 Color, uint Seed);

/// <summary>
/// 사용자 브러시(<see cref="BrushPreset"/>) 획 하나: 입력 점을 따라 간격마다 도장을 놓고(<see cref="MoveTo"/>), 도장마다 크기·불투명도·색을 정하며
/// (<see cref="Resolve"/> — 가늘게·필압·속도·흔들림), 도장이 덮는 칸과 칸마다 덮는 정도(0~1)를 낸다(<see cref="Cells"/> — 모양·가장자리 흐림·무늬).
/// 무작위 값은 획 씨앗과 도장 번호로 정해지므로 같은 입력이면 늘 같은 결과다(끝 가늘게로 다시 칠해도 같음).
/// </summary>
public sealed class BrushStroke
{
    /// <summary>속도 영향이 가장 커지는 빠르기(화면 px/ms).</summary>
    public const double FastSpeed = 4;

    private static readonly byte[] Bayer4 = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];

    private readonly List<BrushDab> _dabs = [];
    private readonly uint _seed;
    private BrushInput? _last;
    private double _length, _nextAt;

    public BrushStroke(BrushPreset preset, uint seed)
    {
        Preset = preset.Normalized();
        _seed = seed;
    }

    public BrushPreset Preset { get; }
    public IReadOnlyList<BrushDab> Dabs => _dabs;
    /// <summary>지금까지 지나온 길이(px).</summary>
    public double Length => _length;

    /// <summary>획을 <paramref name="input"/>까지 늘인다(첫 점이면 거기에 첫 도장). 새로 놓은 도장 수를 돌려준다(<see cref="Dabs"/> 끝에 더해짐).</summary>
    public int MoveTo(BrushInput input)
    {
        if (_last is not { } last)
        {
            _last = input;
            Add(input.X, input.Y, 0, input.Pressure, input.Speed);
            _nextAt = Preset.Spacing;
            return 1;
        }
        double dx = input.X - last.X, dy = input.Y - last.Y;
        double seg = Math.Sqrt(dx * dx + dy * dy);
        if (seg <= 0) return 0;
        int added = 0;
        while (_length + seg >= _nextAt)
        {
            double t = (_nextAt - _length) / seg;
            Add(last.X + dx * t, last.Y + dy * t, _nextAt, last.Pressure + (input.Pressure - last.Pressure) * (float)t, input.Speed);
            _nextAt += Preset.Spacing;
            added++;
        }
        _length += seg;
        _last = input;
        return added;
    }

    private void Add(double x, double y, double distance, float pressure, double speed)
        => _dabs.Add(new BrushDab(new Point((int)Math.Floor(x), (int)Math.Floor(y)), distance, Math.Clamp(pressure, 0f, 1f), Math.Max(0, speed),
            Hash(_seed, (uint)_dabs.Count)));

    /// <summary>
    /// 도장 하나의 크기·불투명도·색. <paramref name="totalLength"/>는 획 전체 길이(획을 마친 뒤 — 끝 가늘게에 씀, 그리는 중이면 null).
    /// <paramref name="primary"/>는 누른 버튼의 색, <paramref name="secondary"/>는 반대 색.
    /// </summary>
    public ResolvedDab Resolve(BrushDab dab, Color32 primary, Color32 secondary, double? totalLength)
    {
        var p = Preset;
        double taper = 1;
        if (p.StartTaper > 0 && dab.Distance < p.StartTaper) taper = Math.Min(taper, dab.Distance / p.StartTaper);
        if (p.EndTaper > 0 && totalLength is { } total && total - dab.Distance < p.EndTaper)
            taper = Math.Min(taper, Math.Max(0, total - dab.Distance) / p.EndTaper);
        double minSize = p.TaperMinSize / 100.0;
        double taperFactor = minSize + (1 - minSize) * taper;

        double sizeFactor = taperFactor;
        double alpha = p.Opacity / 100.0;
        if (p.TaperOpacity) alpha *= taper;
        sizeFactor *= 1 - p.PressureSize / 100.0 * (1 - dab.Pressure);
        alpha *= 1 - p.PressureOpacity / 100.0 * (1 - dab.Pressure);
        if (p.SpeedSize != 0) sizeFactor *= Math.Max(0.05, 1 + p.SpeedSize / 100.0 * Math.Min(1, dab.Speed / FastSpeed));
        if (p.SizeJitter > 0) sizeFactor *= 1 - p.SizeJitter / 100.0 * Unit(dab.Seed, 1);
        int size = Math.Clamp((int)Math.Round(p.Size * sizeFactor, MidpointRounding.AwayFromZero), 1, BrushFootprint.MaxSize);

        var center = dab.Center;
        if (p.PositionJitter > 0)
            center = new Point(center.X + (int)Math.Round((Unit(dab.Seed, 2) * 2 - 1) * p.PositionJitter),
                center.Y + (int)Math.Round((Unit(dab.Seed, 3) * 2 - 1) * p.PositionJitter));

        var color = p.ColorSource switch
        {
            BrushColorSource.Secondary => secondary,
            BrushColorSource.Random => Unit(dab.Seed, 4) < 0.5 ? primary : secondary,
            BrushColorSource.AlongStroke => Gradient.Lerp(primary, secondary, Triangle(dab.Distance / p.ColorPeriod)),
            _ => primary,
        };
        if (color.A > 0 && (p.HueJitter > 0 || p.SaturationJitter > 0 || p.BrightnessJitter > 0))
        {
            var (h, s, v) = color.ToHsv();
            h += (float)((Unit(dab.Seed, 5) * 2 - 1) * p.HueJitter);
            s += (float)((Unit(dab.Seed, 6) * 2 - 1) * p.SaturationJitter / 100.0);
            v += (float)((Unit(dab.Seed, 7) * 2 - 1) * p.BrightnessJitter / 100.0);
            color = Color32.FromHsv(h, s, v, color.A);
        }
        return new ResolvedDab(center, size, (float)Math.Clamp(alpha, 0, 1), color, dab.Seed);
    }

    /// <summary>
    /// 도장이 덮는 칸과 덮는 정도(0~1, 0인 칸은 내지 않음)를 <paramref name="into"/>에 담는다(앞 내용은 지움).
    /// 덮는 정도 = 가장자리 흐림 × 도장 불투명도. 무늬는 칸을 빼기만 한다(무작위 = 도장마다, 고정 = 캔버스 칸마다).
    /// </summary>
    public void Cells(ResolvedDab dab, List<(Point Cell, float Coverage)> into)
    {
        into.Clear();
        if (dab.Alpha <= 0) return;
        var p = Preset;
        if (p.Tip is { } tip)
        {
            foreach (var (o, tipCoverage) in tip.Mask(dab.Size, p.TipAlpha))
            {
                var cell = new Point(dab.Center.X + o.X, dab.Center.Y + o.Y);
                if (Textured(p, dab, cell)) continue;
                float a = tipCoverage * dab.Alpha;
                if (a > 0) into.Add((cell, a));
            }
            return;
        }
        var fp = BrushFootprint.Get(p.Shape, dab.Size);
        double c = (dab.Size - 1) / 2.0 - fp.Start, radius = dab.Size / 2.0;
        double soft = p.Softness / 100.0;
        foreach (var o in fp.Offsets)
        {
            var cell = new Point(dab.Center.X + o.X, dab.Center.Y + o.Y);
            if (Textured(p, dab, cell)) continue;
            double coverage = 1;
            if (soft > 0 && dab.Size > 2)
            {
                double dx = Math.Abs(o.X - c), dy = Math.Abs(o.Y - c);
                double dist = p.Shape switch
                {
                    BrushShape.Square => Math.Max(dx, dy),
                    BrushShape.Diamond => dx + dy,
                    _ => Math.Sqrt(dx * dx + dy * dy),
                };
                double edge = Math.Clamp((dist + 0.5) / radius, 0, 1);
                coverage = Math.Clamp((1 - edge) / soft, 0, 1);
            }
            float a = (float)(coverage * dab.Alpha);
            if (a > 0) into.Add((cell, a));
        }
    }

    /// <summary>무늬가 이 칸을 빼는지(무작위 = 도장마다, 고정 = 캔버스 칸마다 — 밀도만큼 남김).</summary>
    private static bool Textured(BrushPreset p, ResolvedDab dab, Point cell)
    {
        double density = p.Density / 100.0;
        return p.Texture switch
        {
            BrushTexture.Noise => Unit(Hash(dab.Seed, (uint)cell.X * 73856093u ^ (uint)cell.Y * 19349663u), 0) >= density,
            BrushTexture.Ordered => (Bayer4[(cell.Y & 3) * 4 + (cell.X & 3)] + 0.5) / 16 >= density,
            _ => false,
        };
    }

    /// <summary>0, 1, 2 … 를 0 → 1 → 0 → 1 … 로 오가는 삼각파.</summary>
    private static double Triangle(double u)
    {
        double f = u % 2;
        return f <= 1 ? f : 2 - f;
    }

    /// <summary>씨앗과 번호로 정해지는 [0, 1) 값.</summary>
    private static double Unit(uint seed, uint index) => (Hash(seed, index) >> 8) / (double)(1u << 24);

    private static uint Hash(uint seed, uint index)
    {
        uint h = seed * 0x9E3779B1u ^ (index + 0x7F4A7C15u) * 0x85EBCA77u;
        h ^= h >> 15;
        h *= 0x2C1B3C6Du;
        h ^= h >> 12;
        h *= 0x297A2D39u;
        h ^= h >> 15;
        return h;
    }
}

/// <summary>브러시 도장을 칸 색에 합치는 셈(획 시작 때 색 기준 — 한 획 안에서 겹쳐도 더 진해지지 않게 칸마다 가장 큰 불투명도만 씀).</summary>
public static class BrushComposite
{
    /// <summary>
    /// 획 시작 때 색 <paramref name="below"/> 위에 <paramref name="color"/>를 불투명도 <paramref name="alpha"/>(0~255)로 칠한 색.
    /// 255면 그 색 그대로(연필처럼 바꿔 넣음), 색이 투명이면 그만큼 지운다.
    /// </summary>
    public static Color32 Apply(Color32 below, Color32 color, byte alpha)
    {
        if (color.A == 0) return ShapeStamp.Erase(below, alpha);
        if (alpha == 255) return color;
        return Color32.BlendOver(below, color.WithAlpha((byte)((color.A * alpha + 127) / 255)));
    }

    /// <summary>덮는 정도(0~1)를 0~255 불투명도로.</summary>
    public static byte ToByte(float coverage) => (byte)Math.Clamp((int)MathF.Round(coverage * 255), 0, 255);
}
