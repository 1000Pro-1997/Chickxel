using System.Numerics;
using Chickxel.Core.Model;
using Chickxel.Core.Vfx;

namespace Chickxel.Core.Animation;

/// <summary>키프레임으로 움직이는 값(위치·회전·크기·불투명도)과 그림 애니메이션(<see cref="Clip"/>).</summary>
public enum AnimProperty
{
    PositionX,
    PositionY,
    PositionZ,
    RotationX,
    RotationY,
    RotationZ,
    ScaleX,
    ScaleY,
    Opacity,
    /// <summary>
    /// 그림 애니메이션(프레임 여러 장인 그림): 키마다 그 프레임부터 틀 것(<see cref="AnimKey.Clip"/>) — 수가 아니라 다음 키에서 딱 바뀌고, 키에서 처음부터 다시 튼다.
    /// 키가 없으면 전체를 장면 시간에 맞춰 되풀이.
    /// </summary>
    Clip,
    /// <summary>
    /// 켜짐(유니티 게임 오브젝트 켜기·끄기처럼): 1 = 켬, 0 = 끔(자기와 자식이 그려지지 않음). 수가 아니라 다음 키에서 딱 바뀐다(키 모양과 관계없이 끊어 바꿈).
    /// 키가 없을 때의 값은 <see cref="AnimObject.Visible"/>.
    /// </summary>
    Active,
}

/// <summary>그림 애니메이션 키가 틀 프레임: 전체, 넣어 온 문서의 태그 하나, 한 프레임(멈춤), 직접 정한 구간.</summary>
public enum AnimClipKind { All, Tag, Frame, Range }

/// <summary>그림 애니메이션을 끝까지 튼 뒤: 처음부터 되풀이, 끝 프레임에서 멈춤, 거꾸로 돌아갔다 다시.</summary>
public enum AnimClipLoop { Loop, Once, PingPong }

/// <summary>
/// 그림 애니메이션 키가 틀 것. <see cref="From"/>·<see cref="To"/> = 프레임 번호(0부터, 포함 — <see cref="AnimClipKind.Frame"/>은 From만), <see cref="Tag"/> = 태그 이름
/// (오브젝트에 그 태그가 없으면 전체), <see cref="Speed"/> = 빠르기 배수.
/// </summary>
public sealed record AnimClip(AnimClipKind Kind = AnimClipKind.All, string? Tag = null, int From = 0, int To = 0, AnimClipLoop Loop = AnimClipLoop.Loop, float Speed = 1)
{
    public static readonly AnimClip Default = new();
}

/// <summary>넣어 온 문서의 프레임 태그(이름, 처음·끝 프레임 번호 — 0부터, 포함).</summary>
public sealed record AnimFrameTag(string Name, int From, int To);

/// <summary>키에서 다음 키까지 값이 바뀌는 모양.</summary>
public enum AnimEase
{
    /// <summary>고르게.</summary>
    Linear,
    /// <summary>천천히 시작해 빨라짐.</summary>
    EaseIn,
    /// <summary>빠르게 시작해 천천히 멈춤.</summary>
    EaseOut,
    /// <summary>천천히 시작해 천천히 멈춤.</summary>
    EaseInOut,
    /// <summary>다음 키까지 그대로 있다가 한 번에 바뀜.</summary>
    Step,
    /// <summary>뒤로 살짝 당겼다가 나감(예비 동작).</summary>
    BackIn,
    /// <summary>지나쳤다가 돌아와 멈춤.</summary>
    BackOut,
    /// <summary>지나쳤다 돌아오며 용수철처럼 출렁이다 멈춤.</summary>
    ElasticOut,
    /// <summary>끝에서 공처럼 통통 튀다 멈춤.</summary>
    BounceOut,
    /// <summary>천천히 시작해 더 크게 빨라짐(3차).</summary>
    CubicIn,
    /// <summary>아주 빠르게 시작해 더 길게 천천히 멈춤(3차).</summary>
    CubicOut,
    /// <summary>더 천천히 시작해 더 천천히 멈춤(앞뒤 반씩 3차).</summary>
    CubicInOut,
    /// <summary>뒤로 당겼다가 나가서 지나쳤다 돌아옴.</summary>
    BackInOut,
    /// <summary>제자리에서 출렁이다가 크게 튀어 나감(출렁이며 멈춤을 거꾸로).</summary>
    ElasticIn,
    /// <summary>처음에 통통 튀다가 나감(통통 튀며 멈춤을 거꾸로).</summary>
    BounceIn,
}

/// <summary>
/// 키 하나: 프레임 번호, 값, 다음 키까지 바뀌는 모양. 그림 애니메이션(<see cref="AnimProperty.Clip"/>) 키는 값 대신 <see cref="Clip"/>.
/// <see cref="Shape"/>가 있으면 다음 키까지는 <see cref="Ease"/> 대신 직접 다듬은 모양(모양을 다시 고르면 없어짐).
/// <see cref="Handle"/> = 그래프에서 이 키의 왼쪽(앞 구간 끝)·오른쪽(이 구간 시작) 핸들을 묶는 방식(자동은 쓰지 않음 — 따로·맞춤·대칭).
/// </summary>
public readonly record struct AnimKey(int Frame, float Value, AnimEase Ease = AnimEase.Linear, AnimClip? Clip = null, AnimShape? Shape = null,
    AnimHandleMode Handle = AnimHandleMode.Free);

/// <summary>한 값의 키 목록(프레임 차례, 같은 프레임에 키는 하나).</summary>
public sealed class AnimTrack
{
    private readonly List<AnimKey> _keys = new();

    public IReadOnlyList<AnimKey> Keys => _keys;

    /// <summary>키를 넣는다(그 프레임에 키가 있으면 값·모양을 바꿈).</summary>
    public void Set(AnimKey key)
    {
        int i = _keys.FindIndex(k => k.Frame >= key.Frame);
        if (i < 0) _keys.Add(key);
        else if (_keys[i].Frame == key.Frame) _keys[i] = key;
        else _keys.Insert(i, key);
    }

    /// <summary>그 프레임의 키를 지운다. 지웠으면 true.</summary>
    public bool Remove(int frame) => _keys.RemoveAll(k => k.Frame == frame) > 0;

    /// <summary>그 프레임의 키(없으면 null).</summary>
    public AnimKey? At(int frame) => _keys.FindIndex(k => k.Frame == frame) is var i and >= 0 ? _keys[i] : null;

    /// <summary>
    /// 이 트랙 곡선 위의 <paramref name="frame"/>에 값 <paramref name="value"/>로 키를 넣는다(이미 키가 있으면 그대로). 새 키는 앞 키의 모양을 이어 쓰고,
    /// 앞 키가 다듬은 모양(<see cref="AnimKey.Shape"/>)이면 그 모양을 그 자리에서 둘로 나눠 곡선이 그대로다.
    /// </summary>
    public void Insert(int frame, float value)
    {
        if (At(frame) is not null) return;
        int next = _keys.FindIndex(k => k.Frame > frame);
        int prev = (next < 0 ? _keys.Count : next) - 1;
        if (prev < 0)
        {
            Set(new AnimKey(frame, value));
            return;
        }
        var a = _keys[prev];
        if (next < 0 || a.Shape is not { } shape)
        {
            Set(new AnimKey(frame, value, a.Ease));
            return;
        }
        var (left, right) = shape.Split((frame - a.Frame) / (double)(_keys[next].Frame - a.Frame));
        _keys[prev] = a with { Shape = left };
        // 나눈 곳은 곡선이 매끈하게 이어짐 — 핸들 맞춤
        Set(new AnimKey(frame, value, a.Ease, Shape: right, Handle: AnimHandleMode.Aligned));
    }

    /// <summary>
    /// 그 시점(<paramref name="frame"/>, 소수 가능)의 값: 첫 키 앞은 첫 키 값, 마지막 키 뒤는 마지막 키 값, 그 사이는 앞 키의 모양(<see cref="Progress"/>)으로 잇는다.
    /// 키가 없으면 null.
    /// </summary>
    public float? Evaluate(double frame)
    {
        if (_keys.Count == 0) return null;
        if (frame <= _keys[0].Frame) return _keys[0].Value;
        for (int i = 1; i < _keys.Count; i++)
        {
            var b = _keys[i];
            if (frame > b.Frame) continue;
            var a = _keys[i - 1];
            double t = (frame - a.Frame) / (b.Frame - a.Frame);
            return (float)(a.Value + (b.Value - a.Value) * Progress(a, t));
        }
        return _keys[^1].Value;
    }

    /// <summary>키 <paramref name="a"/>에서 다음 키까지 0~1 시간 비율의 진행(직접 다듬은 모양이 있으면 그것, 아니면 <see cref="Ease(AnimEase, double)"/>).</summary>
    public static double Progress(AnimKey a, double t) => a.Shape is { } shape ? shape.Evaluate(t) : Ease(a.Ease, t);

    /// <summary>0~1 진행을 모양에 맞춰 바꾼다(지나치는 모양은 0~1 밖으로 나감).</summary>
    public static double Ease(AnimEase ease, double t) => ease switch
    {
        AnimEase.EaseIn => t * t,
        AnimEase.EaseOut => 1 - (1 - t) * (1 - t),
        AnimEase.EaseInOut => t * t * (3 - 2 * t),
        AnimEase.Step => t >= 1 ? 1 : 0,
        AnimEase.BackIn => BackC3 * t * t * t - BackC1 * t * t,
        AnimEase.BackOut => 1 + BackC3 * (t - 1) * (t - 1) * (t - 1) + BackC1 * (t - 1) * (t - 1),
        AnimEase.ElasticOut => ElasticOut(t),
        AnimEase.BounceOut => Bounce(t),
        AnimEase.CubicIn => t * t * t,
        AnimEase.CubicOut => 1 - (1 - t) * (1 - t) * (1 - t),
        AnimEase.CubicInOut => t < 0.5 ? 4 * t * t * t : 1 - 4 * (1 - t) * (1 - t) * (1 - t),
        AnimEase.BackInOut => t < 0.5 ? BackIn2(2 * t) / 2 : 1 - BackIn2(2 - 2 * t) / 2,
        AnimEase.ElasticIn => 1 - ElasticOut(1 - t),
        AnimEase.BounceIn => 1 - Bounce(1 - t),
        _ => t,
    };

    private static double ElasticOut(double t) => t <= 0 ? 0 : t >= 1 ? 1 : Math.Pow(2, -10 * t) * Math.Sin((t * 10 - 0.75) * (2 * Math.PI / 3)) + 1;

    /// <summary>앞뒤 당김(<see cref="AnimEase.BackInOut"/>)의 반쪽: 당김 세기 <see cref="BackC2"/>의 당겼다 출발(easings.net — 반쪽마다 약 10% 넘침).</summary>
    private static double BackIn2(double u) => u * u * ((BackC2 + 1) * u - BackC2);

    /// <summary>Back 모양의 당김 세기(easings.net 값 — 약 10% 지나침)와 그 + 1.</summary>
    internal const double BackC1 = 1.70158, BackC3 = BackC1 + 1, BackC2 = BackC1 * 1.525;

    private static double Bounce(double t)
    {
        const double n = 7.5625, d = 2.75;
        if (t < 1 / d) return n * t * t;
        if (t < 2 / d) return n * (t -= 1.5 / d) * t + 0.75;
        if (t < 2.5 / d) return n * (t -= 2.25 / d) * t + 0.9375;
        return n * (t -= 2.625 / d) * t + 0.984375;
    }

    /// <summary>모양이 두 키 값 밖으로 나가는지(지나치거나 당김).</summary>
    public static bool Overshoots(AnimEase ease) => ease is AnimEase.BackIn or AnimEase.BackOut or AnimEase.ElasticOut or AnimEase.BackInOut or AnimEase.ElasticIn;

    /// <summary>그 키에서 다음 키까지 두 키 값 밖으로 나가는지(직접 다듬은 모양 포함).</summary>
    public static bool Overshoots(AnimKey key) => key.Shape is { } shape ? shape.Overshoots() : Overshoots(key.Ease);

    /// <summary>
    /// <paramref name="keep"/>가 아닌 모양의 구간(<paramref name="shapes"/>가 아니면 직접 다듬은 모양도)을 프레임마다 키(고르게)로 푼 사본
    /// (엔진이 그 모양을 따라 할 수 없을 때 — 프레임마다 값은 같음). 풀 구간이 없으면 자기 자신.
    /// </summary>
    public AnimTrack Baked(Func<AnimEase, bool> keep, bool shapes = false)
    {
        bool Keep(AnimKey k) => k.Shape is null ? keep(k.Ease) : shapes;
        bool any = false;
        for (int i = 0; i < _keys.Count - 1; i++) any |= !Keep(_keys[i]);
        if (!any) return this;
        var baked = new AnimTrack();
        for (int i = 0; i < _keys.Count; i++)
        {
            var k = _keys[i];
            if (i == _keys.Count - 1 || Keep(k))
            {
                baked._keys.Add(k);
                continue;
            }
            baked._keys.Add(k with { Ease = AnimEase.Linear, Shape = null });
            for (int f = k.Frame + 1; f < _keys[i + 1].Frame; f++) baked._keys.Add(new AnimKey(f, Evaluate(f)!.Value));
        }
        return baked;
    }

    /// <summary>
    /// <paramref name="from"/> 프레임의 키를 <paramref name="to"/>로 옮긴다(그 자리에 키가 있으면 덮음). 옮겼으면 true.
    /// </summary>
    public bool Move(int from, int to)
    {
        if (At(from) is not { } key || from == to) return false;
        Remove(from);
        Set(key with { Frame = Math.Max(0, to) });
        return true;
    }

    /// <summary>그 프레임 키의 번호(없으면 −1).</summary>
    public int IndexOf(int frame) => _keys.FindIndex(k => k.Frame == frame);

    // ───────────── 그래프 핸들(키 양쪽 — 유니티 곡선 편집기의 키 탄젠트처럼) ─────────────

    /// <summary>
    /// 구간 A→B에서 다듬을 모양(다듬지 않았으면 정해진 모양과 같은 모양점): 값이 바뀌지 않는 구간·계단은 null(값 차의 비율로 나타낼 수 없음).
    /// </summary>
    public static AnimShape? EditableShape(AnimKey a, AnimKey b)
        => Math.Abs(b.Value - a.Value) < 1e-6 ? null : a.Shape ?? AnimShape.FromEase(a.Ease);

    /// <summary>
    /// <paramref name="index"/>번 키의 한쪽 핸들(<paramref name="outSide"/> = 오른쪽 — 다음 구간 시작, 아니면 왼쪽 — 앞 구간 끝):
    /// 기울기(값 ÷ 프레임)와 길이(프레임). 그쪽 구간이 없거나 다듬을 수 없으면 null.
    /// </summary>
    public (double Slope, double Length)? KeyHandle(int index, bool outSide)
    {
        if (Side(index, outSide) is not { } side) return null;
        var knots = side.Shape.Knots;
        var (a, b) = (_keys[side.A], _keys[side.A + 1]);
        double dv = b.Value - a.Value, df = b.Frame - a.Frame;
        return outSide
            ? (knots[0].Out * dv / df, knots[0].OutWeight * knots[1].T * df)
            : (knots[^1].In * dv / df, knots[^1].InWeight * (1 - knots[^2].T) * df);
    }

    /// <summary>그 키 한쪽의 구간(앞 키 번호)과 그 모양 — 없거나 다듬을 수 없으면 null.</summary>
    private (int A, AnimShape Shape)? Side(int index, bool outSide)
    {
        int a = outSide ? index : index - 1;
        if (a < 0 || a + 1 >= _keys.Count || EditableShape(_keys[a], _keys[a + 1]) is not { } shape) return null;
        return (a, shape);
    }

    /// <summary>한쪽 핸들을 기울기(값 ÷ 프레임)·길이(프레임)로 그 구간 모양에 바로 쓴다(짝은 건드리지 않음). 그쪽을 다듬을 수 없으면 그대로.</summary>
    private void WriteSide(int index, bool outSide, double slope, double length)
    {
        if (Side(index, outSide) is not { } side) return;
        var (a, b) = (_keys[side.A], _keys[side.A + 1]);
        double dv = b.Value - a.Value, df = b.Frame - a.Frame;
        var knots = side.Shape.Knots;
        double span = (outSide ? knots[1].T : 1 - knots[^2].T) * df;
        int knot = outSide ? 0 : knots.Count - 1;
        _keys[side.A] = a with { Shape = side.Shape.WithHandle(knot, outSide, slope * df / dv, length / span) };
    }

    /// <summary>
    /// <paramref name="index"/>번 키의 한쪽 핸들을 기울기(값 ÷ 프레임)·길이(프레임)로. 그 키가 맞춤·대칭이면 반대쪽도 같은 기울기(대칭은 같은 길이도),
    /// <paramref name="breakPair"/>면 키를 따로로 바꾸고 이쪽만.
    /// </summary>
    public void SetKeyHandle(int index, bool outSide, double slope, double length, bool breakPair = false)
    {
        if (breakPair && _keys[index].Handle != AnimHandleMode.Free) _keys[index] = _keys[index] with { Handle = AnimHandleMode.Free };
        WriteSide(index, outSide, slope, length);
        var mode = _keys[index].Handle;
        if (mode == AnimHandleMode.Free || KeyHandle(index, !outSide) is not { } other) return;
        WriteSide(index, !outSide, slope, mode == AnimHandleMode.Mirrored ? length : other.Length);
    }

    /// <summary>
    /// <paramref name="index"/>번 키의 핸들 묶음: 맞춤 = 두 기울기의 가운데로 같은 방향, 대칭 = 그에 더해 길이를 같게(평균), 따로 = 그대로.
    /// </summary>
    public void SetKeyMode(int index, AnimHandleMode mode)
    {
        if (mode == AnimHandleMode.Auto)
        {
            SmoothKey(index);
            return;
        }
        _keys[index] = _keys[index] with { Handle = mode };
        if (mode == AnimHandleMode.Free || KeyHandle(index, false) is not { } left || KeyHandle(index, true) is not { } right) return;
        double slope = (left.Slope + right.Slope) / 2;
        double length = (left.Length + right.Length) / 2;
        WriteSide(index, false, slope, mode == AnimHandleMode.Mirrored ? length : left.Length);
        WriteSide(index, true, slope, mode == AnimHandleMode.Mirrored ? length : right.Length);
    }

    /// <summary>양쪽 핸들을 같은 기울기(값 ÷ 프레임)로(길이는 그대로) — 맞춤이 됨.</summary>
    private void SetKeySlope(int index, double slope)
    {
        foreach (bool outSide in (bool[])[false, true])
            if (KeyHandle(index, outSide) is { } h) WriteSide(index, outSide, slope, h.Length);
        if (_keys[index].Handle == AnimHandleMode.Free) _keys[index] = _keys[index] with { Handle = AnimHandleMode.Aligned };
    }

    /// <summary>양쪽 핸들을 수평으로(기울기 0 — 멈춘 듯 머무름).</summary>
    public void FlatKey(int index) => SetKeySlope(index, 0);

    /// <summary>
    /// 양쪽 핸들을 앞뒤 키를 잇는 기울기로(유니티 Clamped Auto·Blender Auto Clamped처럼 — 앞뒤 키보다 높거나 낮은 꼭대기·바닥과 처음·끝 키는 평평해 넘치지 않음).
    /// </summary>
    public void SmoothKey(int index)
    {
        double slope = 0;
        if (index > 0 && index < _keys.Count - 1)
        {
            var (p, k, n) = (_keys[index - 1], _keys[index], _keys[index + 1]);
            bool extreme = (k.Value - p.Value) * (n.Value - k.Value) <= 0;
            if (!extreme) slope = (n.Value - p.Value) / (double)(n.Frame - p.Frame);
        }
        SetKeySlope(index, slope);
    }

    /// <summary>양쪽 핸들이 앞뒤 키를 곧게 향하게(그 구간 직선 방향 — 핸들은 따로가 됨).</summary>
    public void LinearKey(int index)
    {
        _keys[index] = _keys[index] with { Handle = AnimHandleMode.Free };
        foreach (bool outSide in (bool[])[false, true])
        {
            if (KeyHandle(index, outSide) is not { } h) continue;
            var (a, b) = outSide ? (_keys[index], _keys[index + 1]) : (_keys[index - 1], _keys[index]);
            WriteSide(index, outSide, (b.Value - a.Value) / (double)(b.Frame - a.Frame), h.Length);
        }
    }

    /// <summary>사본.</summary>
    public AnimTrack Clone()
    {
        var copy = new AnimTrack();
        copy._keys.AddRange(_keys);
        return copy;
    }
}

/// <summary>
/// 장면에 놓은 그림 하나(유니티의 게임 오브젝트처럼): 그림(여러 프레임이면 그 길이대로 되풀이), 피벗(그림 픽셀 좌표 — 회전·크기의 중심이자 위치가 가리키는 점),
/// 부모(있으면 부모를 따라 움직임), 값마다 기본값과 키 목록.
/// </summary>
public sealed class AnimObject
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    /// <summary>부모 오브젝트 id(없으면 장면 바로 아래).</summary>
    public string? ParentId { get; set; }
    /// <summary>넣어 온 곳(파일 경로나 열린 문서 이름 — 한 번에 넣은 오브젝트가 같음, 직접 만든 오브젝트는 null). 계층 목록이 같은 곳끼리 같은 색 띠로 묶어 보인다.</summary>
    public string? Source { get; set; }
    /// <summary>넣어 온 문서의 레이어 이름(문서에서 넣은 오브젝트만 — 그 문서가 바뀌면 그림·피벗을 다시 가져오고, 여기서 피벗을 바꾸면 그 레이어에도). 그 밖에는 null.</summary>
    public string? SourceLayer { get; set; }
    /// <summary>
    /// 그림(잘라 낸 것)의 왼쪽 위가 문서 캔버스의 어디였는지(캔버스 픽셀 — 피벗을 문서 레이어 피벗과 오가며 바꿀 때 씀). 문서에서 넣지 않았거나 예전 파일이면 null.
    /// </summary>
    public System.Drawing.PointF? SourceOrigin { get; set; }
    /// <summary>키가 없을 때 켜져 있는지(<see cref="AnimProperty.Active"/>의 기본값 — 계층 목록의 체크).</summary>
    public bool Visible
    {
        get => BaseValue(AnimProperty.Active) >= 0.5f;
        set
        {
            if (value) Values.Remove(AnimProperty.Active);
            else Values[AnimProperty.Active] = 0;
        }
    }

    /// <summary>그 시점에 켜져 있는지(자기만 — 부모까지는 <see cref="AnimScene.IsShown"/>).</summary>
    public bool IsActiveAt(double frame) => Evaluate(AnimProperty.Active, frame) >= 0.5f;
    /// <summary>3D 레이어에서 넣어 온 오브젝트의 모델(자기 회전은 모델을 돌려 다시 그림, 그 밖에는 null).</summary>
    public AnimModel? Model { get; set; }
    /// <summary>3D 레이어에서 넣어 온 오브젝트인지.</summary>
    public bool IsModel => Model is not null;
    /// <summary>
    /// VFX 오브젝트의 효과(그림이 없어도 그 자리(피벗)에서 파티클을 그림 — 세계 회전·크기를 따름). 처음 보이는 프레임에 시작하고 켜짐(부모 포함)이 방출을 켜고 끈다.
    /// 고칠 때는 새 객체로 바꿔 넣는다(사본끼리 나눠 씀). 아니면 null.
    /// </summary>
    public VfxEffect? Vfx { get; set; }
    /// <summary>VFX를 가져온 에셋 id('에셋에서 다시 가져오기'용).</summary>
    public string? VfxAssetId { get; set; }
    /// <summary>VFX 무작위 시드.</summary>
    public int VfxSeed { get; set; } = 1;
    /// <summary>VFX 오브젝트인지.</summary>
    public bool IsVfx => Vfx is not null;
    /// <summary>그림 프레임(크기가 같지 않아도 됨 — 피벗은 첫 프레임 기준 픽셀 자리). 비었으면 그림 없는 오브젝트(자식을 묶어 옮기는 손잡이 — 그리지 않음).</summary>
    public List<PixelImage> Frames { get; init; } = new();
    /// <summary>프레임마다 길이(ms). 프레임 수와 같다.</summary>
    public List<int> FrameDurations { get; init; } = new();
    /// <summary>넣어 온 문서의 프레임 태그(그림 애니메이션 키가 태그로 고를 수 있음).</summary>
    public List<AnimFrameTag> Tags { get; init; } = new();
    public float PivotX { get; set; }
    public float PivotY { get; set; }
    /// <summary>키가 없을 때의 값(키가 있으면 키가 이김).</summary>
    public Dictionary<AnimProperty, float> Values { get; init; } = new();
    public Dictionary<AnimProperty, AnimTrack> Tracks { get; init; } = new();

    /// <summary>
    /// 그림 애니메이션 키(<see cref="AnimProperty.Clip"/>)가 없을 때(첫 키 앞도) 트는 것 — 위치 기본값처럼 키를 다 지우면 마지막에 보던 것이 남는다.
    /// 태그가 있는 문서를 넣으면 첫 태그, 아니면 전체.
    /// </summary>
    public AnimClip BaseClip { get; set; } = AnimClip.Default;

    /// <summary>스킨들(넣어 온 레이어에 스킨이 둘 이상일 때 — 아니면 비었음). 지금 그림(<see cref="Frames"/>)은 <see cref="SkinIndex"/> 스킨의 프레임.</summary>
    public List<AnimSkin> Skins { get; init; } = new();

    /// <summary>지금 입힌 스킨 번호(<see cref="Skins"/>가 비었으면 0).</summary>
    public int SkinIndex { get; private set; }

    /// <summary>스킨을 바꿔 입힌다(그림 프레임이 그 스킨 것으로). 범위 밖이면 그대로.</summary>
    public void SetSkin(int index)
    {
        if ((uint)index >= (uint)Skins.Count) return;
        SkinIndex = index;
        Frames.Clear();
        Frames.AddRange(Skins[index].Frames);
    }

    public static float DefaultValue(AnimProperty p) => p is AnimProperty.ScaleX or AnimProperty.ScaleY or AnimProperty.Opacity or AnimProperty.Active ? 1 : 0;

    /// <summary>키가 없을 때의 값.</summary>
    public float BaseValue(AnimProperty p) => Values.TryGetValue(p, out var v) ? v : DefaultValue(p);

    /// <summary>그 시점의 값(키가 있으면 키에서, 없으면 기본값).</summary>
    public float Evaluate(AnimProperty p, double frame)
    {
        if (!Tracks.TryGetValue(p, out var track) || track.Keys.Count == 0) return BaseValue(p);
        if (p == AnimProperty.Active)
        {
            // 켜짐은 끊어 바꿈: 그 시점 앞의 마지막 키 값(첫 키 앞은 첫 키 값)
            var keys = track.Keys;
            var last = keys[0];
            foreach (var k in keys)
            {
                if (k.Frame > frame) break;
                last = k;
            }
            return last.Value >= 0.5f ? 1 : 0;
        }
        return track.Evaluate(frame) ?? BaseValue(p);
    }

    /// <summary>키가 하나라도 있는 값의 트랙(없으면 null).</summary>
    public AnimTrack? TrackOf(AnimProperty p) => Tracks.TryGetValue(p, out var t) && t.Keys.Count > 0 ? t : null;

    /// <summary>
    /// 그 값을 바꾸고 <paramref name="frame"/>에 키를 넣는다(그 프레임 키가 있으면 모양은 그대로). 아직 키가 없는 값을 0이 아닌 프레임에서 바꾸면
    /// 0 프레임에 바꾸기 전 값으로 키를 먼저 넣는다(유니티 녹화처럼 — 처음부터 그 프레임까지 바뀌어 감).
    /// </summary>
    public void Set(AnimProperty p, float value, int frame)
    {
        if (TrackOf(p) is not { } track)
        {
            track = Tracks[p] = new AnimTrack();
            if (frame != 0) track.Set(new AnimKey(0, BaseValue(p)));
        }
        // 그 프레임 키가 있으면 값만 바꿈(모양·다듬은 모양은 그대로)
        var ease = p == AnimProperty.Active ? AnimEase.Step : AnimEase.Linear;
        track.Set(track.At(frame) is { } old ? old with { Value = value, Ease = p == AnimProperty.Active ? ease : old.Ease } : new AnimKey(frame, value, ease));
    }

    /// <summary>
    /// 녹화를 끄고 바꿀 때(처음 상태 정하기 — 키를 만들지 않음): 키가 없으면 기본값을 바꾸고, 키가 있으면 모든 키와 기본값을 같은 만큼 옮겨
    /// <paramref name="frame"/>에서 <paramref name="value"/>가 되게 한다(움직임 모양은 그대로). 켜짐은 그 시점에 쓰이는 키(첫 키 앞이면 첫 키) 값만 바꾼다.
    /// 불투명도는 0~1로 자른다. 그림 애니메이션(<see cref="AnimProperty.Clip"/>)은 값이 아니라 키로만 정하므로 <see cref="Set"/>과 같다.
    /// </summary>
    public void SetUnrecorded(AnimProperty p, float value, int frame)
    {
        if (p == AnimProperty.Clip)
        {
            Set(p, value, frame);
            return;
        }
        if (TrackOf(p) is not { } track)
        {
            Values[p] = value;
            return;
        }
        if (p == AnimProperty.Active)
        {
            var keys = track.Keys;
            var current = keys[0];
            foreach (var k in keys)
            {
                if (k.Frame > frame) break;
                current = k;
            }
            track.Set(current with { Value = value });
            return;
        }
        float delta = value - Evaluate(p, frame);
        if (delta == 0) return;
        static float Fit(AnimProperty p, float v) => p == AnimProperty.Opacity ? Math.Clamp(v, 0, 1) : v;
        Values[p] = Fit(p, BaseValue(p) + delta);
        foreach (var k in track.Keys.ToList()) track.Set(k with { Value = Fit(p, k.Value + delta) });
    }

    /// <summary>장면 시점(<paramref name="frame"/>, 소수 가능)에 보이는 그림 프레임.</summary>
    public PixelImage FrameAt(double frame, int fps) => Frames[FrameIndex(frame, fps)];

    /// <summary>
    /// 장면 시점(<paramref name="frame"/>, 소수 가능)에 보이는 그림 프레임 번호: 그 시점 앞의 마지막 그림 애니메이션 키(<see cref="AnimProperty.Clip"/>)가 고른 프레임들을
    /// 그 키에서 처음부터 그 빠르기·되풀이 방식대로 튼다. 키가 없거나 첫 키 앞이면 <see cref="BaseClip"/>(보통 전체)을 장면 처음부터.
    /// </summary>
    public int FrameIndex(double frame, int fps)
    {
        if (Frames.Count <= 1) return 0;
        double msPerFrame = 1000.0 / Math.Max(1, fps);
        AnimKey? active = null;
        if (TrackOf(AnimProperty.Clip) is { } track)
            foreach (var k in track.Keys)
            {
                if (k.Frame > frame) break;
                active = k;
            }
        if (active is not { } key) return Play(Sequence(BaseClip), BaseClip.Loop, frame * msPerFrame * SpeedOf(BaseClip));
        var clip = key.Clip ?? AnimClip.Default;
        return Play(Sequence(clip), clip.Loop, (frame - key.Frame) * msPerFrame * SpeedOf(clip));
    }

    /// <summary>그 그림 애니메이션을 한 번 다 트는 데 걸리는 장면 프레임 수(되풀이하면 한 바퀴, 왕복이면 갔다 온 길이 — 1 이상).</summary>
    public int ClipFrames(AnimClip clip, int fps)
    {
        if (Frames.Count <= 1) return 1;
        var seq = Sequence(clip);
        double ms = 0;
        foreach (int i in clip.Loop == AnimClipLoop.PingPong ? PingPong(seq) : seq) ms += Math.Max(1, FrameDurations[i]);
        return Math.Max(1, (int)Math.Ceiling(ms / SpeedOf(clip) * Math.Max(1, fps) / 1000 - 1e-6));
    }

    /// <summary>그 그림 애니메이션이 트는 프레임 번호 차례(없는 태그 = 전체, 번호는 그림 안으로 맞춤).</summary>
    public List<int> Sequence(AnimClip clip)
    {
        int last = Math.Max(0, Frames.Count - 1);
        (int from, int to) = clip.Kind switch
        {
            AnimClipKind.Frame => (clip.From, clip.From),
            AnimClipKind.Range => (clip.From, clip.To),
            AnimClipKind.Tag when Tags.Find(t => t.Name == clip.Tag) is { } tag => (tag.From, tag.To),
            _ => (0, last),
        };
        from = Math.Clamp(from, 0, last);
        to = Math.Clamp(to, 0, last);
        if (to < from) (from, to) = (to, from);
        return [.. Enumerable.Range(from, to - from + 1)];
    }

    private static double SpeedOf(AnimClip clip) => Math.Clamp(clip.Speed, 0.05, 100);

    /// <summary>왕복 한 바퀴의 차례(끝 두 프레임은 한 번씩: 0 1 2 3 2 1).</summary>
    private static IEnumerable<int> PingPong(List<int> seq) => seq.Concat(Enumerable.Reverse(seq).Skip(1).SkipLast(1));

    /// <summary>차례를 <paramref name="ms"/>만큼 튼 자리의 프레임 번호(프레임 길이대로).</summary>
    private int Play(List<int> seq, AnimClipLoop loop, double ms)
    {
        var order = loop == AnimClipLoop.PingPong ? PingPong(seq).ToList() : seq;
        double total = 0;
        foreach (int i in order) total += Math.Max(1, FrameDurations[i]);
        if (ms < 0) ms = 0;
        if (loop == AnimClipLoop.Once && ms >= total) return order[^1];
        double t = ms % total;
        foreach (int i in order)
        {
            t -= Math.Max(1, FrameDurations[i]);
            if (t < 0) return i;
        }
        return order[^1];
    }

    /// <summary>키·이름·부모를 복사(그림은 같은 것을 나눠 씀 — 그림은 고치지 않음). <paramref name="newId"/>면 새 id.</summary>
    public AnimObject Clone(bool newId = false) => new()
    {
        Id = newId ? Guid.NewGuid().ToString("N") : Id,
        Name = Name,
        ParentId = ParentId,
        Source = Source,
        SourceLayer = SourceLayer,
        SourceOrigin = SourceOrigin,
        Model = Model,
        Vfx = Vfx,
        VfxAssetId = VfxAssetId,
        VfxSeed = VfxSeed,
        Frames = [.. Frames],
        FrameDurations = [.. FrameDurations],
        Tags = [.. Tags],
        BaseClip = BaseClip,
        PivotX = PivotX,
        PivotY = PivotY,
        Values = new(Values),
        Tracks = Tracks.ToDictionary(kv => kv.Key, kv => kv.Value.Clone()),
        Skins = [.. Skins],
        SkinIndex = SkinIndex,
    };

    /// <summary>
    /// 부모 기준 변형(그림 픽셀 → 부모 공간): 피벗을 원점으로 옮기고 → 크기 → 회전(X → Y → Z, 도) → 위치.
    /// 좌표는 x 오른쪽, y 아래, z 보는 사람 쪽(클수록 앞). <paramref name="rotate"/>가 false면 회전을 빼고(3D 오브젝트의 그림 평면 — 회전은 모델이 돎).
    /// </summary>
    public Matrix4x4 LocalMatrix(double frame, bool rotate = true)
    {
        float V(AnimProperty p) => Evaluate(p, frame);
        const float Deg = MathF.PI / 180f;
        var m = Matrix4x4.CreateTranslation(-PivotX, -PivotY, 0) * Matrix4x4.CreateScale(V(AnimProperty.ScaleX), V(AnimProperty.ScaleY), 1);
        if (rotate)
            m = m * Matrix4x4.CreateRotationX(V(AnimProperty.RotationX) * Deg)
                * Matrix4x4.CreateRotationY(V(AnimProperty.RotationY) * Deg)
                * Matrix4x4.CreateRotationZ(V(AnimProperty.RotationZ) * Deg);
        return m * Matrix4x4.CreateTranslation(V(AnimProperty.PositionX), V(AnimProperty.PositionY), V(AnimProperty.PositionZ));
    }

    /// <summary>자기 회전(도, X·Y·Z).</summary>
    public Vector3 RotationAt(double frame) => new(Evaluate(AnimProperty.RotationX, frame), Evaluate(AnimProperty.RotationY, frame), Evaluate(AnimProperty.RotationZ, frame));

    /// <summary>
    /// 장면 시점에 그릴 그림과 그 왼쪽 위의 그림 픽셀 좌표(오브젝트 그림 기준). 3D 오브젝트가 돌아 있으면 모델을 돌려 다시 그린 그림이고
    /// <c>Turned</c>가 true(그림 평면은 돌리지 않음 — <see cref="AnimScene.DrawMatrix"/>), 아니면 그 시점의 그림 프레임과 (0, 0).
    /// </summary>
    public (PixelImage Image, int X, int Y, bool Turned) DrawnAt(double frame, int fps)
    {
        int index = FrameIndex(frame, fps);
        if (Model is { } model && RotationAt(frame) is var rotation && !AnimModel.IsUnrotated(rotation))
        {
            var (image, x, y) = model.Render(index, rotation, PivotX, PivotY);
            return (image, x, y, true);
        }
        return (Frames[index], 0, 0, false);
    }
}

/// <summary>오브젝트 그림의 스킨 하나(넣어 온 문서 레이어의 스킨): 이름과 그 스킨의 프레임(모든 스킨이 같은 크기·피벗 — 레이어 스킨을 모두 담는 범위로 자름).</summary>
public sealed record AnimSkin(string Name, IReadOnlyList<PixelImage> Frames);

/// <summary>
/// 장면 안의 애니메이션 하나(유니티 애니메이션 클립처럼 — 걷기·공격 같은 동작마다 하나): 이름, 게임 엔진에서 되풀이하는지, 고르지 않은 동안 맡아 둔 키.
/// 오브젝트·계층·기본값은 모든 애니메이션이 함께 쓰고, 키(<see cref="AnimObject.Tracks"/>)만 애니메이션마다 다르다.
/// 고른 애니메이션(<see cref="AnimScene.Action"/>)의 키는 오브젝트에 들어 있고, 나머지는 여기에 맡겨 둔다(<see cref="AnimScene.SelectAction"/>가 바꿔 넣음).
/// </summary>
public sealed partial class AnimAction
{
    /// <summary>이름(비면 화면에서 기본 이름으로 보임 — 예전 파일의 하나뿐인 애니메이션).</summary>
    public string Name { get; set; } = "";

    /// <summary>게임 엔진으로 내보낼 때 되풀이하는지(걷기 = 켬, 공격 = 끔).</summary>
    public bool Loop { get; set; } = true;

    /// <summary>고르지 않은 동안의 키(오브젝트 id → 속성 → 트랙). 고른 애니메이션이면 null.</summary>
    internal Dictionary<string, Dictionary<AnimProperty, AnimTrack>>? Stored { get; set; } = new();

    /// <summary>이 애니메이션의 효과(오브젝트마다 프레임 범위 — 고르지 않은 애니메이션도 여기 그대로).</summary>
    public List<AnimEffect> Effects { get; init; } = [];

    public AnimAction Clone() => new()
    {
        Name = Name,
        Loop = Loop,
        Effects = [.. Effects.Select(e => e.Clone())],
        Events = [.. Events.Select(e => e.Clone())],
        Stored = Stored?.ToDictionary(o => o.Key, o => o.Value.ToDictionary(t => t.Key, t => t.Value.Clone())),
    };
}

/// <summary>
/// 애니메이션 장면(캔버스 없음 — 끝없는 공간, 원점은 장면 가운데): 초당 프레임, 길이(프레임), 배경색, 원근(카메라 거리), 게임 엔진 단위(유닛당 픽셀),
/// 오브젝트(계층 차례로 그림 — 깊이(z)가 다르면 깊이가 먼저).
/// </summary>
public sealed class AnimScene
{
    public int Fps { get; set; } = 24;
    /// <summary>
    /// 애니메이션 길이(프레임 — 유니티 클립처럼 정해 두지 않고 키에서 나옴): 마지막 키 다음 칸까지. 키가 없으면 움직이는 그림 한 바퀴 길이, 그것도 없으면 1.
    /// </summary>
    public int Length
    {
        get
        {
            int last = -1;
            foreach (var o in Objects)
                foreach (var (p, track) in o.Tracks)
                {
                    if (track.Keys.Count == 0) continue;
                    var end = track.Keys[^1];
                    // 그림 애니메이션은 마지막 키가 고른 것을 한 번 다 틀 때까지
                    last = Math.Max(last, p == AnimProperty.Clip ? end.Frame + o.ClipFrames(end.Clip ?? AnimClip.Default, Fps) - 1 : end.Frame);
                }
            // 효과는 끝 프레임 뒤 남은 것(궤적·파티클)이 사라질 때까지
            foreach (var e in Action.Effects)
                if (e.Enabled && Find(e.ObjectId) is not null) last = Math.Max(last, e.To + (int)Math.Ceiling(e.TailFrames(Fps) - 1e-9));
            // VFX 오브젝트는 방출이 끝난 뒤(한 번 효과의 길이 또는 꺼진 뒤) 파티클이 사라질 때까지
            foreach (var o in Objects)
                if (VfxSpan(o) is { End: var end } && double.IsFinite(end)) last = Math.Max(last, (int)Math.Ceiling(end - 1e-9) - 1);
            // 이벤트 마커가 마지막 키 뒤에 있으면 거기까지(엔진에서 그 마커가 불리게)
            last = Math.Max(last, Action.LastEventFrame);
            if (last >= 0) return last + 1;
            int cycle = 1;
            foreach (var o in Objects)
                if (o.Frames.Count > 1)
                    cycle = Math.Max(cycle, o.ClipFrames(o.BaseClip, Fps));
            return cycle;
        }
    }
    /// <summary>게임 엔진으로 내보낼 때 1유닛이 몇 그림 픽셀인지(Unity Pixels Per Unit — 문서를 넣으면 그 문서 값으로).</summary>
    public float PixelsPerUnit { get; set; } = SpriteSettings.DefaultPixelsPerUnit;
    public Color32 Background { get; set; } = Color32.Transparent;
    /// <summary>원근으로 보는지(아니면 정사영 — z는 그리는 차례에만 씀). 새 장면은 끔(원근 값이 없는 예전 파일은 켬 — <see cref="AnimSceneFile"/>).</summary>
    public bool Perspective { get; set; }
    /// <summary>원근일 때 카메라와 z = 0 평면 사이 거리(그림 픽셀).</summary>
    public float CameraDistance { get; set; } = 400;
    /// <summary>그림으로 만들 때 그림 픽셀 하나를 몇 픽셀로(1이면 무대 크기 그대로 — 돌린 픽셀이 다시 네모 칸에 맞춰짐). 새 장면은 1(배율 값이 없는 예전 파일은 4 — <see cref="AnimSceneFile"/>).</summary>
    public int ExportScale { get; set; } = 1;
    /// <summary>그림으로 만들 때 가장자리를 부드럽게(한 픽셀을 나눠 찍어 평균). 새 장면은 끔(픽셀 그대로).</summary>
    public bool ExportSmooth { get; set; }
    /// <summary>
    /// 그림으로 만들 때 키 사이를 이어 그리는지(무대 재생의 '부드럽게'처럼 — 장면 프레임 사이에 프레임을 더 넣어 초당 약 50장으로).
    /// 끄면 장면 프레임마다 한 장. 새 장면·이 값이 없는 예전 파일 모두 켬.
    /// </summary>
    public bool ExportInBetween { get; set; } = true;
    public List<AnimObject> Objects { get; init; } = new();

    /// <summary>애니메이션들(하나 이상 — 차례 = 목록 차례). 고른 것의 키는 오브젝트에 있다.</summary>
    public List<AnimAction> Actions { get; init; } = [new() { Stored = null }];

    private int _activeAction;

    /// <summary>내보내기 목록(그리기 문서의 내보내기 목록처럼 — 저장할 때 체크한 줄을 같이 만듦).</summary>
    public List<AnimExportEntry> Exports { get; init; } = [];

    /// <summary>고른 애니메이션 번호.</summary>
    public int ActiveAction => Math.Clamp(_activeAction, 0, Actions.Count - 1);

    /// <summary>고른 애니메이션(그 키가 오브젝트에 들어 있음).</summary>
    public AnimAction Action => Actions[ActiveAction];

    /// <summary>
    /// 애니메이션 <paramref name="index"/>를 고른다: 지금 키를 지금 애니메이션에 맡기고 그 애니메이션의 키를 오브젝트에 넣는다(맡긴 키가 없는 오브젝트는 키 없음).
    /// </summary>
    public void SelectAction(int index)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)index, (uint)Actions.Count, nameof(index));
        if (index == ActiveAction && Action.Stored is null) return;
        Stash(Action);
        var next = Actions[index];
        var stored = next.Stored ?? new();
        foreach (var o in Objects)
        {
            o.Tracks.Clear();
            if (stored.TryGetValue(o.Id, out var tracks))
                foreach (var (p, t) in tracks) o.Tracks[p] = t;
        }
        next.Stored = null;
        _activeAction = index;
    }

    /// <summary>오브젝트의 키를 <paramref name="action"/>에 맡긴다(이미 맡겨 둔 애니메이션이면 그대로).</summary>
    private void Stash(AnimAction action)
    {
        if (action.Stored is not null) return;
        var stored = new Dictionary<string, Dictionary<AnimProperty, AnimTrack>>();
        foreach (var o in Objects)
        {
            var tracks = o.Tracks.Where(t => t.Value.Keys.Count > 0).ToDictionary(t => t.Key, t => t.Value);
            if (tracks.Count > 0) stored[o.Id] = tracks;
        }
        action.Stored = stored;
    }

    /// <summary>
    /// 새 애니메이션을 끝에 더한다(고르지는 않음): <paramref name="copyCurrent"/>면 고른 애니메이션의 키를 복사해서, 아니면 키 없이. 더한 번호를 돌려준다.
    /// </summary>
    public int AddAction(string name, bool copyCurrent = false)
    {
        var action = new AnimAction { Name = name, Loop = copyCurrent ? Action.Loop : true };
        if (copyCurrent)
            foreach (var o in Objects)
            {
                var tracks = o.Tracks.Where(t => t.Value.Keys.Count > 0).ToDictionary(t => t.Key, t => t.Value.Clone());
                if (tracks.Count > 0) action.Stored![o.Id] = tracks;
            }
        if (copyCurrent) action.Events.AddRange(Action.Events.Select(e => e.Copy()));
        Actions.Add(action);
        return Actions.Count - 1;
    }

    /// <summary>애니메이션을 지운다(하나뿐이면 지우지 않고 false). 고른 것을 지우면 그 앞(없으면 다음) 것을 고른다.</summary>
    public bool RemoveAction(int index)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)index, (uint)Actions.Count, nameof(index));
        if (Actions.Count <= 1) return false;
        int active = ActiveAction;
        if (index == active)
        {
            SelectAction(index > 0 ? index - 1 : index + 1);
            active = ActiveAction;
        }
        Actions.RemoveAt(index);
        _activeAction = active > index ? active - 1 : active;
        return true;
    }

    /// <summary>애니메이션 차례를 옮긴다(고른 것은 그대로 고른 채).</summary>
    public void MoveAction(int from, int to)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)from, (uint)Actions.Count, nameof(from));
        to = Math.Clamp(to, 0, Actions.Count - 1);
        if (from == to) return;
        var active = Action;
        var item = Actions[from];
        Actions.RemoveAt(from);
        Actions.Insert(to, item);
        _activeAction = Actions.IndexOf(active);
    }

    /// <summary>애니메이션 <paramref name="index"/>를 고른 사본(그림은 나눠 씀 — 게임 엔진 내보내기에서 애니메이션마다).</summary>
    public AnimScene WithAction(int index)
    {
        var copy = Clone();
        copy.SelectAction(index);
        return copy;
    }

    /// <summary>파일 읽기: 고른 번호를 그대로 둔다(키는 이미 오브젝트에 — 그 애니메이션의 <see cref="AnimAction.Stored"/>는 null이어야 함).</summary>
    internal void SetActiveAction(int index) => _activeAction = Math.Clamp(index, 0, Actions.Count - 1);

    public AnimObject? Find(string? id) => id is null ? null : Objects.Find(o => o.Id == id);

    /// <summary>
    /// 계층(유니티 계층 창 차례): 부모 다음에 그 자식들(형제는 목록 차례), 깊이 0부터. 위 → 아래가 그리는 차례(뒤 → 앞)이기도 하다.
    /// 없는 부모를 가리키거나 고리를 이룬 오브젝트는 맨 위 단계로.
    /// </summary>
    public List<(AnimObject Object, int Depth)> Tree()
    {
        var result = new List<(AnimObject, int)>(Objects.Count);
        var visited = new HashSet<string>();
        void Walk(AnimObject o, int depth)
        {
            if (!visited.Add(o.Id)) return;
            result.Add((o, depth));
            foreach (var child in Objects)
                if (child.ParentId == o.Id) Walk(child, depth + 1);
        }
        foreach (var o in Objects)
            if (Find(o.ParentId) is null) Walk(o, 0);
        foreach (var o in Objects) Walk(o, 0);
        return result;
    }

    /// <summary>
    /// 계층에서 옮긴다(유니티 계층 창 끌어 놓기): 부모를 <paramref name="parent"/>로 바꾸고 형제 중 <paramref name="before"/> 앞에 둔다(null이면 맨 뒤 — 맨 앞에 그려짐).
    /// 부모가 바뀌면 <paramref name="frame"/>에서 화면 자리(피벗의 장면 자리)가 그대로이게 위치 값(기본값과 위치 키 모두)을 옮긴다. 자기 자손 아래로는 못 옮긴다(false).
    /// </summary>
    public bool Move(AnimObject o, AnimObject? parent, AnimObject? before, double frame)
    {
        if (!CanParent(o, parent) || before == o) return false;
        if (parent?.Id != o.ParentId)
        {
            var world = Vector3.Transform(new Vector3(o.PivotX, o.PivotY, 0), WorldMatrix(o, frame));
            var local = parent is null ? world
                : Matrix4x4.Invert(Matrix4x4.CreateTranslation(parent.PivotX, parent.PivotY, 0) * WorldMatrix(parent, frame), out var inverse)
                    ? Vector3.Transform(world, inverse) : world;
            Offset(o, AnimProperty.PositionX, MathF.Round(local.X - o.Evaluate(AnimProperty.PositionX, frame), 2));
            Offset(o, AnimProperty.PositionY, MathF.Round(local.Y - o.Evaluate(AnimProperty.PositionY, frame), 2));
            Offset(o, AnimProperty.PositionZ, MathF.Round(local.Z - o.Evaluate(AnimProperty.PositionZ, frame), 2));
            o.ParentId = parent?.Id;
        }
        Objects.Remove(o);
        int at = before is null ? -1 : Objects.IndexOf(before);
        if (at < 0) Objects.Add(o);
        else Objects.Insert(at, o);
        return true;
    }

    /// <summary>값을 모든 프레임에서 똑같이 옮긴다(기본값과 키 모두 — 움직임 모양은 그대로).</summary>
    /// <summary>
    /// 피벗을 (<paramref name="pivotX"/>, <paramref name="pivotY"/>)(그림 픽셀)로 옮기되 그림과 자식은 제자리에 둔다: 그만큼 위치를 옮기고(변형은 <paramref name="frame"/>의 크기·회전으로 —
    /// 모든 애니메이션의 키와 기본값), 자식은 거꾸로 옮긴다(자식은 부모 피벗에 붙음). 문서에서 레이어 피벗을 바꿨을 때처럼.
    /// </summary>
    public void MovePivotInPlace(AnimObject o, float pivotX, float pivotY, double frame)
    {
        float sx = pivotX - o.PivotX, sy = pivotY - o.PivotY;
        if (sx == 0 && sy == 0) return;
        var linear = o.LocalMatrix(frame);
        linear.Translation = Vector3.Zero;
        var applied = Vector3.TransformNormal(new Vector3(sx, sy, 0), linear);
        o.PivotX = pivotX;
        o.PivotY = pivotY;
        OffsetEverywhere(o, AnimProperty.PositionX, applied.X);
        OffsetEverywhere(o, AnimProperty.PositionY, applied.Y);
        OffsetEverywhere(o, AnimProperty.PositionZ, applied.Z);
        foreach (var child in Objects.Where(c => c.ParentId == o.Id))
        {
            OffsetEverywhere(child, AnimProperty.PositionX, -sx);
            OffsetEverywhere(child, AnimProperty.PositionY, -sy);
        }
    }

    /// <summary><see cref="Offset"/>를 기본값·지금 애니메이션의 키와 다른 애니메이션에 맡겨 둔 키 모두에.</summary>
    private void OffsetEverywhere(AnimObject o, AnimProperty p, float delta)
    {
        if (delta == 0) return;
        Offset(o, p, delta);
        foreach (var a in Actions)
            if (a.Stored is { } stored && stored.TryGetValue(o.Id, out var tracks) && tracks.TryGetValue(p, out var track))
                foreach (var k in track.Keys.ToList()) track.Set(k with { Value = k.Value + delta });
    }

    /// <summary>
    /// 문서에서 다시 가져온 그림(<paramref name="fresh"/> — <see cref="AnimProjectImport.LayerImage"/>)을 넣는다: 프레임·길이·스킨(입던 이름이 있으면 그대로)·태그·모델,
    /// 피벗은 문서 캔버스에서 같은 자리면 그대로(잘라 낸 범위가 바뀌면 그만큼 맞춤), 문서 피벗이 옮겨졌으면 그림·자식은 제자리에 두고 옮긴다(<see cref="MovePivotInPlace"/>).
    /// 위치·키·이름은 그대로. 바뀐 것이 없으면 false.
    /// </summary>
    public bool UpdateFromSource(AnimObject o, AnimObject fresh)
    {
        var origin = fresh.SourceOrigin ?? default;
        var oldOrigin = o.SourceOrigin ?? origin;
        static bool SameFrames(IReadOnlyList<PixelImage> a, IReadOnlyList<PixelImage> b)
            => a.Count == b.Count && a.Zip(b).All(p => ReferenceEquals(p.First, p.Second) || p.First.ContentEquals(p.Second));
        bool same = SameFrames(o.Frames, fresh.Frames) && o.FrameDurations.SequenceEqual(fresh.FrameDurations) && o.Tags.SequenceEqual(fresh.Tags)
                    && o.Skins.Count == fresh.Skins.Count && o.Skins.Zip(fresh.Skins).All(p => p.First.Name == p.Second.Name && SameFrames(p.First.Frames, p.Second.Frames))
                    && oldOrigin == origin && Math.Abs(o.PivotX - fresh.PivotX) < 1e-3f && Math.Abs(o.PivotY - fresh.PivotY) < 1e-3f;
        if (same)
        {
            // 예전 파일(잘라 낸 자리를 몰랐음): 그대로이니 자리만 적어 둠
            o.SourceOrigin = origin;
            return false;
        }
        string? skin = o.Skins.Count > o.SkinIndex ? o.Skins[o.SkinIndex].Name : null;
        o.Frames.Clear();
        o.Frames.AddRange(fresh.Frames);
        o.FrameDurations.Clear();
        o.FrameDurations.AddRange(fresh.FrameDurations);
        o.Tags.Clear();
        o.Tags.AddRange(fresh.Tags);
        o.Skins.Clear();
        o.Skins.AddRange(fresh.Skins);
        if (o.Skins.Count > 0) o.SetSkin(o.Skins.FindIndex(k => k.Name == skin) is >= 0 and var i ? i : fresh.SkinIndex);
        o.Model = fresh.Model;
        o.SourceOrigin = origin;
        // 문서 캔버스에서 같은 피벗 자리를 새로 잘라 낸 그림 기준으로, 그다음 문서에서 옮긴 만큼 제자리 옮김
        o.PivotX += oldOrigin.X - origin.X;
        o.PivotY += oldOrigin.Y - origin.Y;
        MovePivotInPlace(o, fresh.PivotX, fresh.PivotY, 0);
        return true;
    }

    public static void Offset(AnimObject o, AnimProperty p, float delta)
    {
        if (delta == 0) return;
        o.Values[p] = o.BaseValue(p) + delta;
        if (o.TrackOf(p) is { } track)
            foreach (var k in track.Keys.ToList()) track.Set(k with { Value = k.Value + delta });
    }

    /// <summary>프레임 → 장면 시간(ms).</summary>
    public double TimeMs(double frame) => frame * 1000.0 / Math.Max(1, Fps);

    /// <summary>
    /// 그 오브젝트의 장면 기준 변형(부모 사슬을 따라 곱함 — 부모가 고리를 이루면 거기서 끊음).
    /// </summary>
    public Matrix4x4 WorldMatrix(AnimObject o, double frame) => Chain(o, o.LocalMatrix(frame), frame);

    /// <summary>
    /// 그림을 놓는 변형: 보통은 <see cref="WorldMatrix"/>, 돌린 3D 오브젝트(<paramref name="turned"/>)는 자기 회전을 뺀 것(모델이 대신 돎 — <see cref="AnimObject.DrawnAt"/>).
    /// </summary>
    public Matrix4x4 DrawMatrix(AnimObject o, double frame, bool turned) => turned ? Chain(o, o.LocalMatrix(frame, rotate: false), frame) : WorldMatrix(o, frame);

    private Matrix4x4 Chain(AnimObject o, Matrix4x4 m, double frame)
    {
        var seen = new HashSet<string> { o.Id };
        for (var p = Find(o.ParentId); p is not null && seen.Add(p.Id); p = Find(p.ParentId))
        {
            // 부모의 피벗 옮김은 빼고(부모 그림 픽셀 공간이 아니라 부모 원점 기준으로 붙음)
            m *= Matrix4x4.CreateTranslation(p.PivotX, p.PivotY, 0) * p.LocalMatrix(frame);
        }
        return m;
    }

    /// <summary>부모 사슬(가까운 부모부터 — 고리를 이루면 거기서 끊음).</summary>
    private IEnumerable<AnimObject> Parents(AnimObject o)
    {
        var seen = new HashSet<string> { o.Id };
        for (var p = Find(o.ParentId); p is not null && seen.Add(p.Id); p = Find(p.ParentId)) yield return p;
    }

    /// <summary>부모 사슬 변형(자기 변형은 빼고): 자기 위치 값(부모 기준)을 장면 좌표로.</summary>
    private Matrix4x4 ParentMatrix(AnimObject o, double frame) => Chain(o, Matrix4x4.Identity, frame);

    private static Vector3 PositionAt(AnimObject o, double frame)
        => new(o.Evaluate(AnimProperty.PositionX, frame), o.Evaluate(AnimProperty.PositionY, frame), o.Evaluate(AnimProperty.PositionZ, frame));

    /// <summary>글로벌 위치: 피벗의 장면 자리(부모가 없으면 위치 값 그대로).</summary>
    public Vector3 GlobalPosition(AnimObject o, double frame) => Vector3.Transform(PositionAt(o, frame), ParentMatrix(o, frame));

    /// <summary>피벗이 장면 자리 <paramref name="global"/>에 오는 위치 값(부모 기준). 부모가 납작하게 눌려 되돌릴 수 없으면 지금 값.</summary>
    public Vector3 LocalPosition(AnimObject o, Vector3 global, double frame)
        => Matrix4x4.Invert(ParentMatrix(o, frame), out var inverse) ? Vector3.Transform(global, inverse) : PositionAt(o, frame);

    private const float Deg = MathF.PI / 180f;

    /// <summary>회전(도, X → Y → Z — <see cref="AnimObject.LocalMatrix"/>와 같은 차례)의 행렬.</summary>
    private static Matrix4x4 Rotation(Vector3 degrees)
        => Matrix4x4.CreateRotationX(degrees.X * Deg) * Matrix4x4.CreateRotationY(degrees.Y * Deg) * Matrix4x4.CreateRotationZ(degrees.Z * Deg);

    /// <summary><see cref="Rotation"/>을 거꾸로: 회전 행렬 → 도(X → Y → Z). Y가 ±90°에 걸리면 X를 0으로.</summary>
    internal static Vector3 Euler(Matrix4x4 m)
    {
        float y = MathF.Asin(Math.Clamp(-m.M13, -1f, 1f));
        float x, z;
        if (MathF.Abs(MathF.Cos(y)) > 1e-5f)
        {
            x = MathF.Atan2(m.M23, m.M33);
            z = MathF.Atan2(m.M12, m.M11);
        }
        else
        {
            x = 0;
            z = MathF.Atan2(-m.M21, m.M22);
        }
        return new Vector3(x, y, z) / Deg;
    }

    /// <summary>부모들의 회전(가까운 부모부터 곱함), 그 Z 합, 모두 Z만 돌았는지.</summary>
    private (Matrix4x4 Matrix, float TurnZ, bool OnlyZ) ParentRotation(AnimObject o, double frame)
    {
        var m = Matrix4x4.Identity;
        float z = 0;
        bool onlyZ = true;
        foreach (var p in Parents(o))
        {
            var r = p.RotationAt(frame);
            onlyZ &= r.X == 0 && r.Y == 0;
            z += r.Z;
            m *= Rotation(r);
        }
        return (m, z, onlyZ);
    }

    /// <summary>
    /// 글로벌 회전(도): 부모들의 회전을 더한 장면 기준 방향(부모 크기는 빼고). 부모가 모두 Z로만 돌았으면 Z에 그 합을 더한 값 그대로(360°를 넘어도 접지 않음).
    /// </summary>
    public Vector3 GlobalRotation(AnimObject o, double frame)
    {
        var local = o.RotationAt(frame);
        var (parents, turnZ, onlyZ) = ParentRotation(o, frame);
        return onlyZ ? local + new Vector3(0, 0, turnZ) : Euler(Rotation(local) * parents);
    }

    /// <summary>글로벌 회전이 <paramref name="global"/>이 되는 자기 회전 값(부모 기준) — <see cref="GlobalRotation"/>을 거꾸로.</summary>
    public Vector3 LocalRotation(AnimObject o, Vector3 global, double frame)
    {
        var (parents, turnZ, onlyZ) = ParentRotation(o, frame);
        return onlyZ ? global - new Vector3(0, 0, turnZ) : Euler(Rotation(global) * Matrix4x4.Transpose(parents));
    }

    /// <summary>부모들의 크기 X·Y를 곱한 것.</summary>
    private Vector2 ParentScale(AnimObject o, double frame)
    {
        var s = Vector2.One;
        foreach (var p in Parents(o)) s *= new Vector2(p.Evaluate(AnimProperty.ScaleX, frame), p.Evaluate(AnimProperty.ScaleY, frame));
        return s;
    }

    /// <summary>글로벌 크기 X·Y: 자기 크기에 부모들의 크기를 곱한 것(유니티 lossyScale처럼 — 돈 부모의 기울임은 빼고).</summary>
    public Vector2 GlobalScale(AnimObject o, double frame)
        => new Vector2(o.Evaluate(AnimProperty.ScaleX, frame), o.Evaluate(AnimProperty.ScaleY, frame)) * ParentScale(o, frame);

    /// <summary>글로벌 크기가 <paramref name="global"/>이 되는 자기 크기(부모 기준). 부모 크기가 0인 축은 지금 값.</summary>
    public Vector2 LocalScale(AnimObject o, Vector2 global, double frame)
    {
        var parents = ParentScale(o, frame);
        return new Vector2(parents.X == 0 ? o.Evaluate(AnimProperty.ScaleX, frame) : global.X / parents.X,
            parents.Y == 0 ? o.Evaluate(AnimProperty.ScaleY, frame) : global.Y / parents.Y);
    }

    /// <summary>글로벌 불투명도(<see cref="OpacityOf"/>)가 <paramref name="global"/>이 되는 자기 불투명도(0~1). 부모가 다 투명하면 지금 값.</summary>
    public float LocalOpacity(AnimObject o, float global, double frame)
    {
        float parents = 1;
        foreach (var p in Parents(o)) parents *= Math.Clamp(p.Evaluate(AnimProperty.Opacity, frame), 0, 1);
        return parents == 0 ? o.Evaluate(AnimProperty.Opacity, frame) : Math.Clamp(global / parents, 0, 1);
    }

    /// <summary>오브젝트가 그 시점에 화면에 보이는지(자기와 부모가 모두 켜짐 — 유니티처럼 꺼진 부모의 자식도 꺼짐).</summary>
    public bool IsShown(AnimObject o, double frame)
    {
        var seen = new HashSet<string>();
        for (var p = o; p is not null && seen.Add(p.Id); p = Find(p.ParentId))
            if (!p.IsActiveAt(frame)) return false;
        return true;
    }

    /// <summary>
    /// VFX 오브젝트의 시간: 시뮬레이션이 시작하는 프레임(처음 보이는 프레임 — 켜짐은 정수 키 프레임에서만 바뀜)과 파티클이 모두 사라지는 프레임
    /// (한 번 효과면 방출 길이 뒤, 마지막 켜짐 키 뒤로 꺼져 있으면 그때부터 남은 것이 사라지는 시간 뒤 — 되풀이하며 계속 켜져 있으면 무한대).
    /// VFX가 없거나 끝까지 보이지 않으면 null.
    /// </summary>
    public (int Start, double End)? VfxSpan(AnimObject o)
    {
        if (o.Vfx is not { } fx) return null;
        // 켜짐은 키 프레임에서만 바뀌니 0과 키 프레임만 보면 됨
        var frames = new List<int> { 0 };
        var seen = new HashSet<string>();
        for (var p = o; p is not null && seen.Add(p.Id); p = Find(p.ParentId))
            if (p.TrackOf(AnimProperty.Active) is { } t)
                foreach (var k in t.Keys)
                    if (k.Frame > 0) frames.Add(k.Frame);
        frames.Sort();
        int start = -1, lastShown = -1;
        for (int i = 0; i < frames.Count; i++)
        {
            if ((i > 0 && frames[i] == frames[i - 1]) || !IsShown(o, frames[i])) continue;
            if (start < 0) start = frames[i];
            lastShown = i;
        }
        if (start < 0) return null;
        double tail = VfxSimulation.TailSeconds(fx) * Math.Max(1, Fps), end = double.PositiveInfinity;
        if (!fx.Loop)
        {
            double emit = 0;
            foreach (var e in fx.Emitters)
                if (e.Enabled && !fx.IsSubEmitterTarget(e)) emit = Math.Max(emit, Math.Max(0, e.Delay) + Math.Max(0, fx.Duration));
            end = start + emit * Math.Max(1, Fps) + tail;
        }
        // 마지막으로 보인 키 다음 키부터 끝까지 꺼져 있으면 그때부터 남은 것이 사라짐
        int off = lastShown + 1;
        while (off < frames.Count && frames[off] == frames[lastShown]) off++;
        if (off < frames.Count) end = Math.Min(end, frames[off] + tail);
        return (start, end);
    }

    /// <summary>
    /// <paramref name="child"/>의 부모를 <paramref name="parent"/>로 바꿀 수 있는지(자기 자신이나 자기 자손을 부모로 삼으면 고리가 됨).
    /// </summary>
    public bool CanParent(AnimObject child, AnimObject? parent)
    {
        var seen = new HashSet<string>();
        for (var p = parent; p is not null && seen.Add(p.Id); p = Find(p.ParentId))
            if (p.Id == child.Id) return false;
        return true;
    }

    /// <summary>
    /// 오브젝트의 불투명도(부모 것을 곱함, 0~1).
    /// </summary>
    public float OpacityOf(AnimObject o, double frame)
    {
        float a = 1;
        var seen = new HashSet<string>();
        for (var p = o; p is not null && seen.Add(p.Id); p = Find(p.ParentId))
            a *= Math.Clamp(p.Evaluate(AnimProperty.Opacity, frame), 0, 1);
        return a;
    }

    /// <summary>키가 있는 마지막 프레임(키가 없으면 0).</summary>
    public int LastKeyFrame => Objects.SelectMany(o => o.Tracks.Values).SelectMany(t => t.Keys).Select(k => k.Frame).DefaultIfEmpty(0).Max();

    /// <summary>실행 취소용 사본(그림은 나눠 씀).</summary>
    public AnimScene Clone() => new()
    {
        Fps = Fps,
        PixelsPerUnit = PixelsPerUnit,
        Background = Background,
        Perspective = Perspective,
        CameraDistance = CameraDistance,
        ExportScale = ExportScale,
        ExportSmooth = ExportSmooth,
        ExportInBetween = ExportInBetween,
        Objects = [.. Objects.Select(o => o.Clone())],
        Actions = [.. Actions.Select(a => a.Clone())],
        Exports = [.. Exports.Select(e => e.Clone())],
        _activeAction = _activeAction,
    };
}
