using System.Drawing;
using Chickxel.Core.Model;

namespace Chickxel.Core.Edit;

/// <summary>
/// 획 위의 입력 점 하나: 이미지 좌표(픽셀 가운데 = +0.5), 필압(0~1, 마우스 = 1), 속도(화면 px/ms, 모르면 0),
/// 펜 기울기(0 = 곧게 ~ 1 = 많이 눕힘)·기운 쪽(라디안)·펜 돌림(라디안) — 모르는 입력은 0.
/// </summary>
public readonly record struct BrushInput(double X, double Y, float Pressure = 1f, double Speed = 0, float Tilt = 0, double TiltDirection = 0, double Twist = 0);

/// <summary>
/// 획 위에 놓인 도장 하나(아직 크기·색을 정하지 않음 — <see cref="BrushStroke.Resolve"/>). <see cref="Direction"/>은 그 자리의 획 방향(라디안),
/// <see cref="Index"/>는 획 위 자리의 차례(한 자리에 여러 개면 같은 차례).
/// </summary>
public readonly record struct BrushDab(Point Center, double Distance, float Pressure, double Speed, uint Seed, double Direction = 0, int Index = 0,
    float Tilt = 0, double TiltDirection = 0, double Twist = 0);

/// <summary>
/// 정해진 도장: 가운데(흔들림 포함), 한 변(px), 불투명도(0~1 — 겹쳐 진해지기면 흐름), 색, 돌린 각도(라디안, 시계 방향)·좌우 뒤집기.
/// <see cref="Cap"/>은 겹쳐 진해지기의 상한(0~1), <see cref="Roundness"/>는 둥글기(0~1), <see cref="TipIndex"/>는 쓸 커스텀 모양(0 = 첫 모양).
/// </summary>
public readonly record struct ResolvedDab(Point Center, int Size, float Alpha, Color32 Color, uint Seed, double Angle = 0, bool Flip = false)
{
    public float Cap { get; init; } = 1;
    public double Roundness { get; init; } = 1;
    public int TipIndex { get; init; }
    public int Index { get; init; }
    public double Direction { get; init; }
    public double Distance { get; init; }
}

/// <summary>
/// 사용자 브러시(<see cref="BrushPreset"/>) 획 하나: 입력 점을 따라 간격마다 도장을 놓고(<see cref="MoveTo"/> — 한 자리에 <see cref="BrushPreset.Count"/>개,
/// 에어브러시는 멈춘 자리에도 <see cref="Hold"/>), 도장마다 크기·불투명도·색·각도를 정하며(<see cref="Resolve"/> — 가늘게·필압·속도·흔들림·획 방향·입력 연결·물감 섞기),
/// 도장이 덮는 칸과 칸마다 덮는 정도(0~1)를 낸다(<see cref="Cells"/> — 엔진·모양·둥글기·각도·가장자리 흐림·무늬·이중 브러시).
/// 무작위 값은 획 씨앗과 도장 번호로 정해지므로 같은 입력이면 늘 같은 결과다(끝 가늘게로 다시 칠해도 같음 — 물감 섞기는 <see cref="ResetMix"/> 뒤 다시).
/// </summary>
public sealed class BrushStroke
{
    /// <summary>속도 영향이 가장 커지는 빠르기(화면 px/ms).</summary>
    public const double FastSpeed = 4;

    private static readonly byte[] Bayer4 = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];

    private readonly List<BrushDab> _dabs = [];
    /// <summary>자리마다(도장 <see cref="BrushDab.Index"/>) 획 위의 점(소수 좌표) — 털·리본·스케치·입자 엔진이 앞 자리와 잇는 데 씀.</summary>
    private readonly List<(double X, double Y)> _points = [];
    private readonly uint _seed;
    private BrushInput? _last;
    private double _length, _nextAt;
    /// <summary>물감 섞기에서 붓에 묻은 색(획 처음 = 없음).</summary>
    private Color32? _carry;

    public BrushStroke(BrushPreset preset, uint seed)
    {
        Preset = preset.Normalized();
        _seed = seed;
    }

    public BrushPreset Preset { get; }
    public IReadOnlyList<BrushDab> Dabs => _dabs;
    /// <summary>지금까지 지나온 길이(px).</summary>
    public double Length => _length;

    /// <summary>물감 섞기(<see cref="BrushPreset.Mix"/>)가 캔버스 색을 읽는 곳(칠하는 쪽이 정함 — 없으면 섞지 않음).</summary>
    public Func<Point, Color32>? Sampler { get; set; }

    /// <summary>물감 섞기의 묻은 색을 비운다(획을 처음부터 다시 칠하기 전에).</summary>
    public void ResetMix() => _carry = null;

    /// <summary>획을 <paramref name="input"/>까지 늘인다(첫 점이면 거기에 첫 도장). 새로 놓은 도장 수를 돌려준다(<see cref="Dabs"/> 끝에 더해짐).</summary>
    public int MoveTo(BrushInput input)
    {
        if (_last is not { } last)
        {
            _last = input;
            Add(input.X, input.Y, 0, input.Pressure, input.Speed, 0, input);
            _nextAt = Preset.Spacing;
            return Preset.Count;
        }
        double dx = input.X - last.X, dy = input.Y - last.Y;
        double seg = Math.Sqrt(dx * dx + dy * dy);
        if (seg <= 0) return 0;
        double direction = Math.Atan2(dy, dx);
        // 첫 자리 도장은 방향을 몰랐으므로 첫 구간 방향으로 맞춘다(획 방향 따라 돌기)
        if (_length == 0)
            for (int i = 0; i < _dabs.Count; i++) _dabs[i] = _dabs[i] with { Direction = direction };
        int added = 0;
        while (_length + seg >= _nextAt)
        {
            double t = (_nextAt - _length) / seg;
            Add(last.X + dx * t, last.Y + dy * t, _nextAt, last.Pressure + (input.Pressure - last.Pressure) * (float)t, input.Speed, direction, input);
            _nextAt += Preset.Spacing;
            added += Preset.Count;
        }
        _length += seg;
        _last = input;
        return added;
    }

    /// <summary>에어브러시: 포인터가 멈춘 자리(마지막 점)에 도장 자리 <paramref name="places"/>개를 더 놓는다(획 길이는 그대로). 새로 놓은 도장 수.</summary>
    public int Hold(int places)
    {
        if (_last is not { } last || places <= 0) return 0;
        double direction = _dabs.Count > 0 ? _dabs[^1].Direction : 0;
        for (int i = 0; i < places; i++) Add(last.X, last.Y, _length, last.Pressure, 0, direction, last);
        return places * Preset.Count;
    }

    /// <summary>한 자리에 도장 <see cref="BrushPreset.Count"/>개를 놓는다(씨앗이 달라 흔들림이 저마다 다름).</summary>
    private void Add(double x, double y, double distance, float pressure, double speed, double direction, BrushInput pen)
    {
        var center = new Point((int)Math.Floor(x), (int)Math.Floor(y));
        int index = _points.Count;
        _points.Add((x, y));
        for (int i = 0; i < Preset.Count; i++)
            _dabs.Add(new BrushDab(center, distance, Math.Clamp(pressure, 0f, 1f), Math.Max(0, speed), Hash(_seed, (uint)_dabs.Count), direction, index,
                Math.Clamp(pen.Tilt, 0f, 1f), pen.TiltDirection, pen.Twist));
    }

    /// <summary>
    /// 도장 하나의 크기·불투명도·색. <paramref name="totalLength"/>는 획 전체 길이(획을 마친 뒤 — 끝 가늘게에 씀, 그리는 중이면 null).
    /// <paramref name="primary"/>는 누른 버튼의 색, <paramref name="secondary"/>는 반대 색. 물감 섞기는 차례대로 불러야 맞는다(묻은 색이 이어짐).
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
        // 겹쳐 진해지기면 도장 하나는 흐름만큼, 칸은 불투명도까지 쌓인다
        double alpha = (p.BuildUp ? p.Flow : p.Opacity) / 100.0;
        double cap = p.Opacity / 100.0;
        if (p.TaperOpacity) alpha *= taper;
        sizeFactor *= 1 - p.PressureSize / 100.0 * (1 - dab.Pressure);
        alpha *= 1 - p.PressureOpacity / 100.0 * (1 - dab.Pressure);
        if (p.OpacityJitter > 0) alpha *= 1 - p.OpacityJitter / 100.0 * Unit(dab.Seed, 8);
        if (p.SpeedSize != 0) sizeFactor *= Math.Max(0.05, 1 + p.SpeedSize / 100.0 * Math.Min(1, dab.Speed / FastSpeed));
        if (p.SizeJitter > 0) sizeFactor *= 1 - p.SizeJitter / 100.0 * Unit(dab.Seed, 1);

        // 입력 → 값 연결
        double angleAdd = 0, hueAdd = 0, satAdd = 0, briAdd = 0, scatter = 0, colorMix = 0, roundMul = 1;
        for (int i = 0; i < p.Dynamics.Count; i++)
        {
            var d = p.Dynamics[i];
            double v = d.Value(InputValue(d, dab, i));
            switch (d.Target)
            {
                case BrushTarget.Size: sizeFactor *= v / 100; break;
                case BrushTarget.Opacity:
                    if (p.BuildUp) cap *= v / 100;
                    else alpha *= v / 100;
                    break;
                case BrushTarget.Flow:
                    if (p.BuildUp) alpha *= v / 100;
                    break;
                case BrushTarget.Angle: angleAdd += v; break;
                case BrushTarget.Roundness: roundMul *= v / 100; break;
                case BrushTarget.Scatter: scatter += v; break;
                case BrushTarget.Hue: hueAdd += v; break;
                case BrushTarget.Saturation: satAdd += v; break;
                case BrushTarget.Brightness: briAdd += v; break;
                case BrushTarget.ColorMix: colorMix += v / 100; break;
            }
        }
        int size = Math.Clamp((int)Math.Round(p.Size * sizeFactor, MidpointRounding.AwayFromZero), 1, BrushFootprint.MaxSize);

        var center = dab.Center;
        if (p.PositionJitter > 0)
            center = new Point(center.X + (int)Math.Round((Unit(dab.Seed, 2) * 2 - 1) * p.PositionJitter),
                center.Y + (int)Math.Round((Unit(dab.Seed, 3) * 2 - 1) * p.PositionJitter));
        if (scatter > 0)
        {
            double a = Unit(dab.Seed, 11) * Math.PI * 2, r = scatter * Unit(dab.Seed, 12);
            center = new Point(center.X + (int)Math.Round(Math.Cos(a) * r), center.Y + (int)Math.Round(Math.Sin(a) * r));
        }

        // 보조색 쪽으로 간 정도(0 = 기본색, 1 = 보조색) — 색을 섞고 보조색 쪽 불투명도를 매기는 데 같이 쓴다
        double t = p.ColorSource switch
        {
            BrushColorSource.Secondary => 1,
            BrushColorSource.Random => Unit(dab.Seed, 4) < 0.5 ? 0 : 1,
            BrushColorSource.AlongStroke => Curve(p.ColorCurve, dab.Distance / p.ColorPeriod, once: false),
            BrushColorSource.RandomBlend => Unit(dab.Seed, 4),
            BrushColorSource.AlongOnce => Curve(p.ColorCurve, dab.Distance / p.ColorPeriod, once: true),
            _ => 0,
        };
        var color = p.ColorSource == BrushColorSource.Rainbow ? Rainbow(primary, dab.Distance / p.ColorPeriod)
            : t <= 0 ? primary : t >= 1 ? secondary : Gradient.Lerp(primary, secondary, t);
        if (colorMix != 0)
        {
            double m = Math.Clamp(colorMix, 0, 1);
            color = Gradient.Lerp(color, secondary, m);
            t = Math.Max(t, m);
        }
        if (p.SecondaryOpacity < 100) alpha *= 1 - (1 - p.SecondaryOpacity / 100.0) * t;

        // 물감 섞기: 붓에 묻은 색(캔버스에서 묻혀 옴)을 섞어 칠한다
        if (p.Mix > 0 && Sampler is { } sample && color.A > 0)
        {
            double m = p.Mix / 100.0;
            var under = sample(center);
            var carry = _carry ?? color;
            if (under.A > 0) carry = Gradient.Lerp(carry, under.WithAlpha(255), m);
            _carry = carry;
            color = Gradient.Lerp(color, carry.WithAlpha(color.A), m);
        }

        if (color.A > 0 && (p.HueJitter > 0 || p.SaturationJitter > 0 || p.BrightnessJitter > 0 || hueAdd != 0 || satAdd != 0 || briAdd != 0))
        {
            var (h, s, v) = color.ToHsv();
            h += (float)((Unit(dab.Seed, 5) * 2 - 1) * p.HueJitter + hueAdd);
            s += (float)(((Unit(dab.Seed, 6) * 2 - 1) * p.SaturationJitter + satAdd) / 100.0);
            v += (float)(((Unit(dab.Seed, 7) * 2 - 1) * p.BrightnessJitter + briAdd) / 100.0);
            color = Color32.FromHsv(h, s, v, color.A);
        }
        double angle = (p.Angle + angleAdd) * Math.PI / 180;
        if (p.FollowStroke) angle += dab.Direction;
        if (p.AngleJitter > 0) angle += (Unit(dab.Seed, 9) * 2 - 1) * p.AngleJitter * Math.PI / 180;
        bool flip = p.FlipJitter && Unit(dab.Seed, 10) < 0.5;
        int tips = p.Tip is null ? 1 : 1 + p.ExtraTips.Count;
        int tipIndex = tips <= 1 ? 0 : p.TipOrder == BrushTipOrder.Random ? Math.Min(tips - 1, (int)(Unit(dab.Seed, 13) * tips)) : dab.Index % tips;
        return new ResolvedDab(center, size, (float)Math.Clamp(alpha, 0, 1), color, dab.Seed, angle, flip)
        {
            Cap = (float)Math.Clamp(cap, 0, 1),
            Roundness = Math.Clamp(p.Roundness / 100.0 * roundMul, BrushPreset.MinRoundness / 100.0, 1),
            TipIndex = tipIndex,
            Index = dab.Index,
            Direction = dab.Direction,
            Distance = dab.Distance,
        };
    }

    /// <summary>연결 하나의 입력 값(0~1).</summary>
    private static double InputValue(BrushDynamic d, BrushDab dab, int index) => d.Input switch
    {
        BrushInputKind.Pressure => dab.Pressure,
        BrushInputKind.Speed => Math.Min(1, dab.Speed / FastSpeed),
        BrushInputKind.Distance => dab.Distance % d.Length / d.Length,
        BrushInputKind.Fade => Math.Min(1, dab.Distance / d.Length),
        BrushInputKind.Direction => Turn(dab.Direction),
        BrushInputKind.Random => Unit(dab.Seed, 40 + (uint)index),
        BrushInputKind.Tilt => dab.Tilt,
        BrushInputKind.TiltDirection => Turn(dab.TiltDirection),
        BrushInputKind.Twist => Turn(dab.Twist),
        _ => 0,
    };

    /// <summary>각도(라디안)를 한 바퀴 0~1로.</summary>
    private static double Turn(double radians)
    {
        double f = radians / (Math.PI * 2) % 1;
        return f < 0 ? f + 1 : f;
    }

    /// <summary>
    /// 획 길이 <paramref name="u"/>(주기 단위)에서 보조색 쪽으로 간 정도(0~1). 오감 = 삼각파, 부드럽게 = 코사인, 되풀이 = 톱니, 딱딱 = 주기마다 두 색 번갈아.
    /// <paramref name="once"/>(한 번 바뀜)면 첫 주기 뒤로는 1 — 부드럽게는 양 끝에서 천천히, 딱딱은 주기 끝에서 바로 바뀐다.
    /// </summary>
    private static double Curve(BrushColorCurve curve, double u, bool once)
    {
        if (once)
        {
            double f = Math.Clamp(u, 0, 1);
            return curve switch
            {
                BrushColorCurve.Smooth => f * f * (3 - 2 * f),
                BrushColorCurve.Step => f >= 1 ? 1 : 0,
                _ => f,
            };
        }
        return curve switch
        {
            BrushColorCurve.Smooth => (1 - Math.Cos(Math.PI * u)) / 2,
            BrushColorCurve.Repeat => u - Math.Floor(u),
            BrushColorCurve.Step => (long)Math.Floor(u) % 2 == 0 ? 0 : 1,
            _ => Triangle(u),
        };
    }

    /// <summary>
    /// 가장자리 흐림 모양을 입힌 덮는 정도: <paramref name="linear"/>는 고르게 옅어지는 값(0~1). 부드럽게 = smoothstep, 가장자리만 = 가운데 쪽을 빨리 진하게,
    /// 점으로 = 캔버스에 고정된 4×4 Bayer 문턱으로 칠하거나 말거나(반투명 칸 없음).
    /// </summary>
    private static double SoftCoverage(BrushSoftEdge mode, double linear, Point cell) => mode switch
    {
        BrushSoftEdge.Smooth => linear * linear * (3 - 2 * linear),
        BrushSoftEdge.Edge => 1 - (1 - linear) * (1 - linear),
        BrushSoftEdge.Dither => (Bayer4[(cell.Y & 3) * 4 + (cell.X & 3)] + 0.5) / 16 < linear ? 1 : 0,
        _ => linear,
    };

    /// <summary>도장이 쓰는 커스텀 모양(없으면 null — 사각·원·마름모).</summary>
    private static BrushTip? TipOf(BrushPreset p, ResolvedDab dab)
        => p.Tip is null ? null : dab.TipIndex <= 0 || dab.TipIndex > p.ExtraTips.Count ? p.Tip : p.ExtraTips[dab.TipIndex - 1];

    /// <summary>
    /// 도장이 덮는 칸과 덮는 정도(0~1, 0인 칸은 내지 않음)를 <paramref name="into"/>에 담는다(앞 내용은 지움).
    /// 덮는 정도 = 가장자리 흐림 × 도장 불투명도. 무늬는 칸을 빼기만 한다(무작위 = 도장마다, 고정 = 캔버스 칸마다), 이중 브러시는 두 번째 도장으로 깎는다.
    /// </summary>
    public void Cells(ResolvedDab dab, List<(Point Cell, float Coverage)> into)
    {
        into.Clear();
        if (dab.Alpha <= 0) return;
        var p = Preset;
        if (p.Engine != BrushEngine.Stamp) EngineCells(p, dab, into);
        else if (p.Transforms) TransformedCells(p, dab, into);
        else if (TipOf(p, dab) is { } tip)
        {
            foreach (var (o, tipCoverage) in tip.Mask(dab.Size, p.TipAlpha))
            {
                var cell = new Point(dab.Center.X + o.X, dab.Center.Y + o.Y);
                if (Textured(p, dab, cell)) continue;
                float a = tipCoverage * dab.Alpha;
                if (a > 0) into.Add((cell, a));
            }
        }
        else
        {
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
                    coverage = SoftCoverage(p.SoftEdge, Math.Clamp((1 - edge) / soft, 0, 1), cell);
                }
                float a = (float)(coverage * dab.Alpha);
                if (a > 0) into.Add((cell, a));
            }
        }
        if (p.DualMode != BrushDualMode.Off && into.Count > 0) ApplyDual(p, dab, into);
    }

    /// <summary>
    /// 돌리거나 납작하게·뒤집은 도장의 칸: 칸 가운데를 도장 좌표로 되돌려(각도만큼 거꾸로 돌리고, 뒤집고, 둥글기만큼 세로로 늘림) 모양 안이면 칠한다.
    /// 도장 가운데는 픽셀 아트 도장과 같다(홀수 크기 = 가운데 칸, 짝수 = 오른쪽·아래로 한 칸 더). 커스텀 모양은 가장 가까운 그림 칸을 쓴다.
    /// </summary>
    private static void TransformedCells(BrushPreset p, ResolvedDab dab, List<(Point Cell, float Coverage)> into)
    {
        double r = dab.Size / 2.0;
        double cx = dab.Center.X + (dab.Size % 2 == 1 ? 0.5 : 1.0), cy = dab.Center.Y + (dab.Size % 2 == 1 ? 0.5 : 1.0);
        double cos = Math.Cos(dab.Angle), sin = Math.Sin(dab.Angle), round = dab.Roundness, soft = p.Softness / 100.0;
        int ext = (int)Math.Ceiling(r * 1.5) + 1;
        var tip = TipOf(p, dab);
        double tipScale = tip is null ? 1 : dab.Size / (double)Math.Max(tip.Image.Width, tip.Image.Height);
        for (int y = (int)Math.Floor(cy) - ext; y <= (int)Math.Floor(cy) + ext; y++)
            for (int x = (int)Math.Floor(cx) - ext; x <= (int)Math.Floor(cx) + ext; x++)
            {
                double dx = x + 0.5 - cx, dy = y + 0.5 - cy;
                double u = dx * cos + dy * sin, v = (-dx * sin + dy * cos) / round;
                if (dab.Flip) u = -u;
                double coverage;
                if (tip is not null)
                {
                    var img = tip.Image;
                    int px = (int)Math.Floor(u / tipScale + img.Width / 2.0), py = (int)Math.Floor(v / tipScale + img.Height / 2.0);
                    if (px < 0 || py < 0 || px >= img.Width || py >= img.Height) continue;
                    byte a = img.Pixels[py * img.Width + px].A;
                    if (a == 0) continue;
                    coverage = p.TipAlpha ? a / 255.0 : 1;
                }
                else
                {
                    double au = Math.Abs(u), av = Math.Abs(v);
                    double dist = p.Shape switch
                    {
                        BrushShape.Square => Math.Max(au, av),
                        BrushShape.Diamond => au + av,
                        _ => Math.Sqrt(au * au + av * av),
                    };
                    if (dist > r) continue;
                    coverage = soft > 0 && dab.Size > 2
                        ? SoftCoverage(p.SoftEdge, Math.Clamp((1 - Math.Clamp((dist + 0.5) / r, 0, 1)) / soft, 0, 1), new Point(x, y))
                        : 1;
                }
                var cell = new Point(x, y);
                if (Textured(p, dab, cell)) continue;
                float alpha = (float)(coverage * dab.Alpha);
                if (alpha > 0) into.Add((cell, alpha));
            }
    }

    // ───────────── 엔진(털·리본·스케치·입자) ─────────────

    /// <summary>
    /// 도장 대신 선을 긋는 엔진의 칸: 앞 자리(<see cref="BrushDab.Index"/> − 1)에서 이 자리까지. 위치 흔들림은 앞 자리에도 같이 옮겨 잇는다.
    /// 같은 칸이 여러 번 나오면 가장 진한 덮음만 남긴다.
    /// </summary>
    private void EngineCells(BrushPreset p, ResolvedDab dab, List<(Point Cell, float Coverage)> into)
    {
        var cells = new Dictionary<Point, float>();
        (double X, double Y) at = dab.Index < _points.Count ? _points[dab.Index] : (dab.Center.X + 0.5, dab.Center.Y + 0.5);
        // 흔들림으로 옮긴 만큼(정수 칸) 앞 자리도 옮긴다
        double shiftX = dab.Center.X - Math.Floor(at.X), shiftY = dab.Center.Y - Math.Floor(at.Y);
        double cx = at.X + shiftX, cy = at.Y + shiftY;
        (double X, double Y) before = dab.Index > 0 && dab.Index - 1 < _points.Count ? _points[dab.Index - 1] : at;
        double px = before.X + shiftX, py = before.Y + shiftY;
        double half = dab.Size / 2.0;

        switch (p.Engine)
        {
            case BrushEngine.Bristle:
            {
                // 털은 획 방향에 수직으로 늘어선다(털마다 자리·진하기·마르는 길이가 획 내내 같음)
                double axis = dab.Direction + Math.PI / 2, ax = Math.Cos(axis), ay = Math.Sin(axis);
                for (int k = 0; k < p.Hairs; k++)
                {
                    double f = (k + 0.5) / p.Hairs * 2 - 1 + (Unit(_seed, 1000 + (uint)k) - 0.5) * (2.0 / p.Hairs);
                    double a = dab.Alpha * (0.55 + 0.45 * Unit(_seed, 2000 + (uint)k));
                    if (p.InkLength > 0)
                    {
                        double life = p.InkLength * (0.5 + 0.5 * Unit(_seed, 3000 + (uint)k));
                        a *= Math.Clamp(1 - dab.Distance / life, 0, 1);
                    }
                    if (a <= 0) continue;
                    Segment(px + ax * f * half, py + ay * f * half, cx + ax * f * half, cy + ay * f * half, a, a);
                }
                break;
            }
            case BrushEngine.Ribbon:
            {
                // 도장 축(각도·획 방향 따라 돌기)에 촘촘히 놓인 점들을 앞 자리와 이어 띠를 만든다
                double ax = Math.Cos(dab.Angle), ay = Math.Sin(dab.Angle);
                int n = Math.Clamp(Math.Max(p.Hairs, dab.Size * 2), 2, 96);
                for (int k = 0; k < n; k++)
                {
                    double f = (n == 1 ? 0 : k / (double)(n - 1) * 2 - 1) * dab.Roundness;
                    Segment(px + ax * f * half, py + ay * f * half, cx + ax * f * half, cy + ay * f * half, dab.Alpha, dab.Alpha);
                }
                break;
            }
            case BrushEngine.Sketch:
            {
                Segment(px, py, cx, cy, dab.Alpha, dab.Alpha);
                double density = p.SketchDensity / 100.0;
                for (int j = dab.Index - 2; j >= 0 && j >= dab.Index - 160; j--)
                {
                    var (qx, qy) = _points[j];
                    qx += shiftX;
                    qy += shiftY;
                    double d = Math.Sqrt((qx - cx) * (qx - cx) + (qy - cy) * (qy - cy));
                    if (d < 1 || d > p.Reach) continue;
                    if (Unit(Hash(dab.Seed, (uint)j), 0) >= density) continue;
                    double a = dab.Alpha * (1 - d / p.Reach) * 0.8;
                    Segment(cx, cy, qx, qy, a, a);
                }
                break;
            }
            case BrushEngine.Particle:
            {
                // 입자들이 획 반대쪽으로 흩어져 날아가며(조금 아래로 처짐) 꼬리가 옅어진다
                for (int k = 0; k < p.Hairs; k++)
                {
                    double ang = dab.Direction + Math.PI + (Unit(dab.Seed, 500 + (uint)k) - 0.5) * 2.6;
                    double len = p.Reach * (0.2 + 0.8 * Unit(dab.Seed, 600 + (uint)k));
                    double ox = cx + (Unit(dab.Seed, 700 + (uint)k) - 0.5) * dab.Size, oy = cy + (Unit(dab.Seed, 800 + (uint)k) - 0.5) * dab.Size;
                    double lx = ox, ly = oy;
                    const int Parts = 4;
                    for (int s = 1; s <= Parts; s++)
                    {
                        double f = s / (double)Parts;
                        double nx = ox + Math.Cos(ang) * len * f, ny = oy + Math.Sin(ang) * len * f + f * f * len * 0.35;
                        Segment(lx, ly, nx, ny, dab.Alpha * (1 - (f - 1.0 / Parts)), dab.Alpha * (1 - f) + 0.05);
                        lx = nx;
                        ly = ny;
                    }
                }
                break;
            }
        }
        foreach (var (cell, a) in cells)
            if (a > 0 && !Textured(p, dab, cell)) into.Add((cell, a));

        // 두 점 사이 1px 선(덮는 정도는 처음 a0에서 끝 a1로)
        void Segment(double x0, double y0, double x1, double y1, double a0, double a1)
        {
            var line = Raster.Line(new Point((int)Math.Floor(x0), (int)Math.Floor(y0)), new Point((int)Math.Floor(x1), (int)Math.Floor(y1)));
            for (int i = 0; i < line.Count; i++)
            {
                float a = (float)Math.Clamp(line.Count == 1 ? a1 : a0 + (a1 - a0) * i / (line.Count - 1), 0, 1);
                if (!cells.TryGetValue(line[i], out float had) || had < a) cells[line[i]] = a;
            }
        }
    }

    /// <summary>이중 브러시: 도장 둘레에 두 번째 도장들을 흩어 놓고 겹친 곳만 남기거나(교차) 빼낸다(빼기).</summary>
    private static void ApplyDual(BrushPreset p, ResolvedDab dab, List<(Point Cell, float Coverage)> into)
    {
        var fp = BrushFootprint.Get(p.DualShape, p.DualSize);
        var mask = new HashSet<Point>();
        for (int k = 0; k < p.DualCount; k++)
        {
            int ox = (int)Math.Round((Unit(dab.Seed, 50 + (uint)k) * 2 - 1) * p.DualScatter);
            int oy = (int)Math.Round((Unit(dab.Seed, 60 + (uint)k) * 2 - 1) * p.DualScatter);
            foreach (var o in fp.Offsets) mask.Add(new Point(dab.Center.X + ox + o.X, dab.Center.Y + oy + o.Y));
        }
        bool keepInside = p.DualMode == BrushDualMode.Intersect;
        into.RemoveAll(c => mask.Contains(c.Cell) != keepInside);
    }

    // ───────────── 무늬 ─────────────

    /// <summary>
    /// 무늬가 이 칸을 빼는지(밀도만큼 남김): 무작위 점 = 도장마다, 나머지 = 캔버스 칸에 고정(겹쳐 칠해도 같은 칸 — 크기 배율·각도로 늘리고 돌림).
    /// 줄 무늬는 4칸 주기에서 밀도가 오를수록 고르게 줄이 늘어난다(25% = 4줄마다, 50% = 한 줄 건너). 무늬 뒤집기면 칠하던 칸과 빼던 칸을 맞바꾼다.
    /// </summary>
    private static bool Textured(BrushPreset p, ResolvedDab dab, Point cell)
    {
        if (p.Texture == BrushTexture.None) return false;
        double density = p.Density / 100.0;
        var tc = TextureCell(p, cell);
        bool skip = p.Texture switch
        {
            BrushTexture.Noise => Unit(Hash(dab.Seed, CellKey(cell)), 0) >= density,
            BrushTexture.Ordered => (Bayer4[(tc.Y & 3) * 4 + (tc.X & 3)] + 0.5) / 16 >= density,
            BrushTexture.HorizontalLines => Line(tc.Y) >= density,
            BrushTexture.VerticalLines => Line(tc.X) >= density,
            BrushTexture.DiagonalLines => Line(tc.X + tc.Y) >= density,
            BrushTexture.Grid => Math.Min(Line(tc.X), Line(tc.Y)) >= density,
            BrushTexture.Halftone => (Cluster4[(tc.Y & 3) * 4 + (tc.X & 3)] + 0.5) / 16 >= density,
            BrushTexture.Grain => Unit(Hash(0x6A1Bu, CellKey(tc)), 0) >= density,
            BrushTexture.Image => p.TextureImage is { } image && 1 - ImageValue(image.Image, tc) >= density,
            _ => false,
        };
        return p.TextureInvert ? !skip : skip;

        static double Line(int i) => (LineOrder[i & 3] + 0.5) / 4;
    }

    /// <summary>무늬 칸: 캔버스 칸을 무늬 각도만큼 돌리고 배율로 나눈 칸(각도 0·배율 1이면 그대로).</summary>
    private static Point TextureCell(BrushPreset p, Point cell)
    {
        if (p.TextureScale == 1 && p.TextureAngle == 0) return cell;
        double rad = p.TextureAngle * Math.PI / 180, cos = Math.Cos(rad), sin = Math.Sin(rad);
        double x = cell.X + 0.5, y = cell.Y + 0.5;
        double u = x * cos + y * sin, v = -x * sin + y * cos;
        return new Point((int)Math.Floor(u / p.TextureScale), (int)Math.Floor(v / p.TextureScale));
    }

    /// <summary>그림 무늬의 칸 값(0~1 — 밝기 × 불투명도, 그림을 바둑판처럼 되풀이).</summary>
    private static double ImageValue(PixelImage image, Point tc)
    {
        int x = ((tc.X % image.Width) + image.Width) % image.Width, y = ((tc.Y % image.Height) + image.Height) % image.Height;
        var c = image.Pixels[y * image.Width + x];
        return (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255 * (c.A / 255.0);
    }

    private static uint CellKey(Point cell) => (uint)cell.X * 73856093u ^ (uint)cell.Y * 19349663u;

    /// <summary>4칸 주기 줄의 켜지는 차례(0, 2, 1, 3 — 밀도가 오를 때 줄 사이가 고르게).</summary>
    private static readonly int[] LineOrder = [0, 2, 1, 3];

    /// <summary>망점 4×4 문턱(가운데부터 점이 커짐).</summary>
    private static readonly int[] Cluster4 = [12, 5, 6, 13, 4, 0, 1, 7, 11, 3, 2, 8, 15, 10, 9, 14];

    /// <summary>무지개: <paramref name="color"/>의 색조를 <paramref name="turns"/>바퀴 돌린 색(회색·아주 어두운 색이면 선명하고 밝은 색에서 시작).</summary>
    private static Color32 Rainbow(Color32 color, double turns)
    {
        var (h, s, v) = color.ToHsv();
        if (s < 0.25f) s = 0.85f;
        if (v < 0.35f) v = 0.95f;
        return Color32.FromHsv((float)((h + turns * 360) % 360), s, v, color.A);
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

/// <summary>
/// 브러시 도장을 칸 색에 합치는 셈(획 시작 때 색 기준): 보통은 한 획 안에서 겹쳐도 진해지지 않게 칸마다 가장 큰 불투명도만 쓰고,
/// 겹쳐 진해지기(<see cref="BrushPreset.BuildUp"/>)면 도장마다 쌓아 상한까지. 섞기 모드(<see cref="BrushBlend"/>)로 밑색과 합친다.
/// </summary>
public static class BrushComposite
{
    /// <summary>
    /// 획 시작 때 색 <paramref name="below"/> 위에 <paramref name="color"/>를 불투명도 <paramref name="alpha"/>(0~255)로 칠한 색.
    /// 255면 그 색 그대로(연필처럼 바꿔 넣음), 색이 투명이면 그만큼 지운다.
    /// </summary>
    public static Color32 Apply(Color32 below, Color32 color, byte alpha) => Apply(below, color, alpha, BrushBlend.Normal);

    /// <summary>섞기 모드 <paramref name="blend"/>로 칠한 색(지우기는 모드와 상관없이 지움).</summary>
    public static Color32 Apply(Color32 below, Color32 color, byte alpha, BrushBlend blend)
    {
        if (color.A == 0) return ShapeStamp.Erase(below, alpha);
        if (blend == BrushBlend.Normal && alpha == 255) return color;
        byte eff = (byte)((color.A * alpha + 127) / 255);
        switch (blend)
        {
            case BrushBlend.Behind:
                return Color32.BlendOver(color.WithAlpha(eff), below);
            case BrushBlend.Recolor:
                if (below.A == 0) return below;
                return Gradient.Lerp(below, color.WithAlpha(below.A), eff / 255.0);
            case BrushBlend.Normal:
                return Color32.BlendOver(below, color.WithAlpha(eff));
        }
        if (below.A == 0) return Color32.BlendOver(below, color.WithAlpha(eff));
        var mixed = new Color32(Mix(below.R, color.R, blend), Mix(below.G, color.G, blend), Mix(below.B, color.B, blend), 255);
        return Color32.BlendOver(below, mixed.WithAlpha(eff));
    }

    private static byte Mix(byte b, byte c, BrushBlend blend) => (byte)Math.Clamp(blend switch
    {
        BrushBlend.Multiply => b * c / 255,
        BrushBlend.Screen => 255 - (255 - b) * (255 - c) / 255,
        BrushBlend.Overlay => b < 128 ? 2 * b * c / 255 : 255 - 2 * (255 - b) * (255 - c) / 255,
        BrushBlend.Add => b + c,
        BrushBlend.Darken => Math.Min(b, c),
        BrushBlend.Lighten => Math.Max(b, c),
        _ => c,
    }, 0, 255);

    /// <summary>
    /// 이 칸에 새로 칠할 불투명도(0~255): 보통은 앞서 칠한 것보다 진할 때만(<paramref name="previous"/>보다 작으면 null — 칠하지 않음),
    /// 겹쳐 진해지기면 앞 것 위에 쌓되 상한 <paramref name="cap"/>까지(늘지 않으면 null).
    /// </summary>
    public static byte? Combine(BrushPreset preset, byte? previous, byte alpha, byte cap)
    {
        if (!preset.BuildUp) return previous is { } prev && prev > alpha ? null : alpha;
        int had = previous ?? 0;
        int combined = 255 - (255 - had) * (255 - alpha) / 255;
        combined = Math.Min(combined, Math.Max((int)cap, had));
        return previous is not null && combined <= had ? null : (byte)combined;
    }

    /// <summary>덮는 정도(0~1)를 0~255 불투명도로.</summary>
    public static byte ToByte(float coverage) => (byte)Math.Clamp((int)MathF.Round(coverage * 255), 0, 255);
}
