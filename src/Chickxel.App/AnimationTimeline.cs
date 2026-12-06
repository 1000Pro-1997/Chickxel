using System.Globalization;
using Chickxel.App.Localization;
using Chickxel.Core.Animation;

namespace Chickxel.App;

/// <summary>타임라인에서 고른 키 하나(오브젝트 id, 값, 프레임).</summary>
internal readonly record struct KeyRef(string ObjectId, AnimProperty Property, int Frame);

/// <summary>
/// 애니메이션 타임라인(유니티 도프 시트·곡선 보기처럼): 왼쪽 이름 칸에 오브젝트(계층 차례 — 자식은 들여 씀)와 그 아래 키가 있는 값.
/// 도프 시트: 오른쪽에 프레임마다 칸과 키(마름모) — 오브젝트 줄은 그 오브젝트 키가 있는 프레임을 모아 보인다.
/// 그래프(<see cref="GraphMode"/>): 오른쪽에 고른 값들이 시간에 따라 바뀌는 곡선과 키 — 이름 칸의 줄을 누르면 그 값(오브젝트 줄이면 그 오브젝트 값 모두)을, Ctrl(⌘)+누르기 = 더하기·빼기.
/// 눈금 누르기·끌기 = 프레임 옮기기, 키 누르기 = 고르기(Ctrl(⌘)·Shift = 더하기·빼기), 빈 곳 끌기 = 네모 안 키 고르기(Ctrl(⌘)·Shift = 더하기, 끌지 않고 누르면 그 프레임으로),
/// 키 끌기 = 고른 키 옮기기(그래프에서는 값도 — Shift = 한 방향만),
/// 키 우클릭 = 바뀌는 모양·지우기(그래프에서는 곡선 우클릭도 그 구간 모양), 그래프 곡선 두 번 누르기 = 그 프레임에 키, 이름 우클릭 = 그래프 보기·키 모두 고르기·지우기,
/// 휠 = 위아래, Shift+휠 = 옆으로, Ctrl(⌘)+휠 = 프레임 칸 넓이.
/// </summary>
internal sealed class AnimationTimeline : Control
{
    private const double NameWidth = 170, RulerHeight = 22, RowHeight = 20, GraphPad = 14, Hit = 6;
    private static readonly IBrush RowBrush = new SolidColorBrush(Color.FromArgb(18, 255, 255, 255));
    private static readonly IBrush PastEnd = new SolidColorBrush(Color.FromArgb(90, 0, 0, 0));
    private static readonly IBrush SelectedRow = new SolidColorBrush(Color.FromArgb(40, 86, 156, 214));
    private static readonly IPen TickPen = new Pen(AppTheme.BorderBrush, 1);
    private static readonly IPen GridPen = new Pen(new SolidColorBrush(Color.FromArgb(28, 255, 255, 255)), 1);
    private static readonly IPen ZeroPen = new Pen(new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), 1);
    private static readonly IPen PlayheadPen = new Pen(AppTheme.UnsavedBrush, 1.5);
    private static readonly IBrush BoxFill = new SolidColorBrush(Color.FromArgb(55, 86, 156, 214));
    private static readonly IPen BoxPen = new Pen(AppTheme.AccentBrush, 1.5) { DashStyle = new DashStyle([4, 3], 0) };
    /// <summary>고른 키: 노랑 채움 + 흰 테두리로 크게(고르지 않은 키와 확실히 다르게).</summary>
    private static readonly IBrush SelectedKeyBrush = new SolidColorBrush(Color.FromRgb(255, 214, 64));
    /// <summary>그림 애니메이션 키(주황 — 값 키와 겹쳐도 보이게 칸 바탕도 주황)와 키에서 다음 키까지의 띠.</summary>
    private static readonly IBrush ClipKeyBrush = AppTheme.WarningBrush;
    private static readonly IBrush ClipCellBrush = new SolidColorBrush(Color.FromArgb(110, 230, 160, 70));
    private static readonly IBrush ClipBarBrush = new SolidColorBrush(Color.FromArgb(70, 230, 160, 70));

    /// <summary>값마다 그래프 곡선 색(위치 X·Y·Z = 빨강·초록·파랑, 회전은 그 옅은 색).</summary>
    private static readonly Dictionary<AnimProperty, IBrush> CurveBrushes = new()
    {
        [AnimProperty.PositionX] = new SolidColorBrush(Color.FromRgb(229, 83, 75)),
        [AnimProperty.PositionY] = new SolidColorBrush(Color.FromRgb(87, 171, 90)),
        [AnimProperty.PositionZ] = new SolidColorBrush(Color.FromRgb(83, 155, 245)),
        [AnimProperty.RotationX] = new SolidColorBrush(Color.FromRgb(255, 152, 140)),
        [AnimProperty.RotationY] = new SolidColorBrush(Color.FromRgb(160, 225, 150)),
        [AnimProperty.RotationZ] = new SolidColorBrush(Color.FromRgb(150, 208, 255)),
        [AnimProperty.ScaleX] = new SolidColorBrush(Color.FromRgb(218, 170, 63)),
        [AnimProperty.ScaleY] = new SolidColorBrush(Color.FromRgb(176, 131, 240)),
        [AnimProperty.Opacity] = new SolidColorBrush(Color.FromRgb(201, 209, 217)),
    };

    /// <summary>키 우클릭 메뉴의 모양(대표 그래프) 차례.</summary>
    private static readonly AnimEase[] EaseChoices =
    [
        AnimEase.Linear, AnimEase.EaseIn, AnimEase.EaseOut, AnimEase.EaseInOut, AnimEase.Step,
        AnimEase.BackIn, AnimEase.BackOut, AnimEase.ElasticOut, AnimEase.BounceOut,
    ];

    private readonly AnimationEditor _ed;
    /// <summary>펼침 화살표를 보일 오브젝트 줄(키가 있거나 보이는 자식이 있음).</summary>
    private readonly HashSet<AnimObject> _expandable = new();
    private readonly List<(AnimObject Object, AnimProperty? Property)> _rows = new();
    /// <summary>맨 위 '전체' 줄 자리표(오브젝트가 아님 — 장면 모든 키를 프레임마다 모아 보임).</summary>
    private static readonly AnimObject AllRow = new() { Name = "" };
    private readonly Dictionary<AnimObject, int> _depth = new();
    /// <summary>그래프에 보이는 값(오브젝트 id, 값).</summary>
    private readonly HashSet<(string ObjectId, AnimProperty Property)> _graphed = new();
    private double _frameWidth = 14, _scrollX, _scrollY;
    /// <summary>그래프 세로 범위(값 — 그릴 때마다 곡선에 맞춤, 키를 끄는 동안은 그대로).</summary>
    private (double Min, double Max) _range = (0, 1);

    private enum Drag { None, Scrub, Key, GraphKey, Box, Effect }
    private Drag _drag;
    /// <summary>끌기 시작한 점과 누른 키 프레임.</summary>
    private Avalonia.Point _dragStart;
    private int _dragFrame;
    /// <summary>끄는 키들의 처음 자리와 지금까지 옮긴 프레임·값.</summary>
    private List<(KeyRef Ref, AnimKey Key)> _dragKeys = [];
    private int _dragDelta;
    private float _dragValue;
    private bool _keyMoved;
    /// <summary>끌어 고르는 네모(아직 끌지 않았으면 null)와 끌기 전에 골라 둔 키(더하기로 시작했을 때만).</summary>
    private Rect? _box;
    private HashSet<KeyRef> _boxBase = [];
    /// <summary>효과 줄(줄 번호 → 그 효과 — 그 줄의 <c>_rows</c> 칸은 주인 오브젝트).</summary>
    private readonly Dictionary<int, AnimEffect> _effectRows = new();
    /// <summary>끄는 효과 띠: 효과, 잡은 곳(-1 = 왼쪽 끝, 0 = 가운데, 1 = 오른쪽 끝), 끌기 전 범위, 옮겼는지.</summary>
    private AnimEffect? _dragFx;
    private int _dragFxEdge;
    private (int From, int To) _dragFxStart;
    private bool _fxMoved;
    /// <summary>효과 칸에서 끄는 중인 자리(놓을 줄·프레임 표시 — 없으면 null).</summary>
    private Avalonia.Point? _fxDrop;
    private static readonly IBrush FxBarBrush = new SolidColorBrush(Color.FromArgb(150, 150, 110, 230));
    private static readonly IBrush FxTailBrush = new SolidColorBrush(Color.FromArgb(60, 150, 110, 230));
    private static readonly IBrush FxDropBrush = new SolidColorBrush(Color.FromArgb(60, 150, 110, 230));

    public AnimationTimeline(AnimationEditor editor)
    {
        _ed = editor;
        Focusable = true;
        ClipToBounds = true;
        MinHeight = 80;
    }

    /// <summary>오른쪽 칸이 그래프인지(아니면 도프 시트).</summary>
    public bool GraphMode { get; private set; }

    /// <summary>
    /// 그래프 보기를 켜거나 끈다. <paramref name="o"/>가 있으면 그 값(<paramref name="property"/> — null이면 그 오브젝트의 키가 있는 값 모두)을 그래프에 보이고,
    /// 없으면 보이던 값 그대로(아무것도 없으면 고른 오브젝트의 값 모두).
    /// </summary>
    public void ShowGraph(bool on, AnimObject? o = null, AnimProperty? property = null)
    {
        GraphMode = on;
        if (on)
        {
            if (o is not null)
            {
                _graphed.Clear();
                _graphed.UnionWith(Animated(o, property));
            }
            else if (_graphed.Count == 0 && _ed.Selected is { } selected) _graphed.UnionWith(Animated(selected, null));
        }
        _ed.SyncGraphButton();
        InvalidateVisual();
    }

    /// <summary>키가 있는 값(<paramref name="property"/>가 있으면 그것만). 그림 애니메이션은 수가 아니라 그래프에 없다.</summary>
    private static IEnumerable<(string, AnimProperty)> Animated(AnimObject o, AnimProperty? property)
        => Enum.GetValues<AnimProperty>().Where(p => p != AnimProperty.Clip && (property is null || p == property) && o.TrackOf(p) is not null).Select(p => (o.Id, p));

    /// <summary>
    /// 줄 목록을 다시 만든다(오브젝트·키·고른 것이 바뀜): 키가 있는 오브젝트와 고른 오브젝트만, 그 조상은 나무 모양을 위해 함께(키 없는 오브젝트는 빠짐).
    /// 접은 오브젝트(계층 목록과 같이 씀 — <see cref="AnimationEditor.Collapsed"/>)는 값 줄과 자손을 감춘다.
    /// </summary>
    public void Rebuild()
    {
        _rows.Clear();
        _effectRows.Clear();
        _depth.Clear();
        _expandable.Clear();
        var scene = _ed.Scene;
        var tree = scene.Tree();
        var keep = new HashSet<AnimObject>();
        var effects = scene.Action.Effects;
        foreach (var (o, _) in tree)
            if (o == _ed.Selected || o.Tracks.Values.Any(t => t.Keys.Count > 0) || effects.Any(e => e.ObjectId == o.Id))
                for (var p = o; p is not null && keep.Add(p); p = scene.Find(p.ParentId)) { }
        var hidden = new HashSet<string>();
        // 맨 위 '전체' 줄: 어느 오브젝트든 키가 있는 프레임
        if (scene.Objects.Any(o => o.Tracks.Values.Any(t => t.Keys.Count > 0))) _rows.Add((AllRow, null));
        foreach (var (o, depth) in tree)
        {
            if (!keep.Contains(o)) continue;
            if (o.ParentId is { } parent && hidden.Contains(parent))
            {
                hidden.Add(o.Id);
                continue;
            }
            _depth[o] = depth;
            if (o.Tracks.Values.Any(t => t.Keys.Count > 0) || keep.Any(c => c.ParentId == o.Id) || effects.Any(e => e.ObjectId == o.Id)) _expandable.Add(o);
            _rows.Add((o, null));
            if (_ed.Collapsed.Contains(o.Id))
            {
                hidden.Add(o.Id);
                continue;
            }
            foreach (var p in Enum.GetValues<AnimProperty>())
                if (o.TrackOf(p) is not null) _rows.Add((o, p));
            // 효과 줄(띠 — 켜진 프레임 범위)
            foreach (var e in effects.Where(e => e.ObjectId == o.Id))
            {
                _effectRows[_rows.Count] = e;
                _rows.Add((o, null));
            }
        }
        ClampScroll();
        InvalidateVisual();
    }

    public static string PropertyName(AnimProperty p) => p switch
    {
        AnimProperty.PositionX => UiStrings.Anim_GroupPosition + " X",
        AnimProperty.PositionY => UiStrings.Anim_GroupPosition + " Y",
        AnimProperty.PositionZ => UiStrings.Anim_GroupPosition + " Z",
        AnimProperty.RotationX => UiStrings.Anim_GroupRotation + " X",
        AnimProperty.RotationY => UiStrings.Anim_GroupRotation + " Y",
        AnimProperty.RotationZ => UiStrings.Anim_GroupRotation + " Z",
        AnimProperty.ScaleX => UiStrings.Anim_ScaleX,
        AnimProperty.ScaleY => UiStrings.Anim_ScaleY,
        AnimProperty.Opacity => UiStrings.Anim_Opacity,
        AnimProperty.Active => UiStrings.Anim_Visible,
        _ => UiStrings.Anim_Clip,
    };

    /// <summary>그림 애니메이션 키가 트는 것의 짧은 이름(타임라인 띠 — 예: "전체", "idle", "프레임 3", "2–5"; 한 번·왕복·빠르기는 뒤에 붙임).</summary>
    public static string ClipLabel(AnimClip c)
    {
        var text = c.Kind switch
        {
            AnimClipKind.Tag => c.Tag ?? UiStrings.Anim_ClipAll,
            AnimClipKind.Frame => string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_ClipFrameLabel, c.From + 1),
            AnimClipKind.Range => string.Format(CultureInfo.CurrentCulture, "{0}–{1}", c.From + 1, c.To + 1),
            _ => UiStrings.Anim_ClipAll,
        };
        if (c.Kind != AnimClipKind.Frame && c.Loop != AnimClipLoop.Loop)
            text += " · " + (c.Loop == AnimClipLoop.Once ? UiStrings.Anim_ClipLoopOnce : UiStrings.Anim_ClipLoopPingPong);
        if (c.Kind != AnimClipKind.Frame && c.Speed != 1) text += string.Format(CultureInfo.CurrentCulture, " · {0:0.##}×", c.Speed);
        return text;
    }

    private static string EaseName(AnimEase ease) => ease switch
    {
        AnimEase.EaseIn => UiStrings.Anim_EaseIn,
        AnimEase.EaseOut => UiStrings.Anim_EaseOut,
        AnimEase.EaseInOut => UiStrings.Anim_EaseInOut,
        AnimEase.Step => UiStrings.Anim_EaseStep,
        AnimEase.BackIn => UiStrings.Anim_EaseBackIn,
        AnimEase.BackOut => UiStrings.Anim_EaseBackOut,
        AnimEase.ElasticOut => UiStrings.Anim_EaseElasticOut,
        AnimEase.BounceOut => UiStrings.Anim_EaseBounceOut,
        _ => UiStrings.Anim_EaseLinear,
    };

    private double FrameX(int frame) => NameWidth + frame * _frameWidth - _scrollX;

    /// <summary>키(프레임 칸 가운데)의 x.</summary>
    private double KeyX(double frame) => FrameX(0) + (frame + 0.5) * _frameWidth;

    private int FrameAt(double x) => (int)Math.Floor((x - NameWidth + _scrollX) / _frameWidth);

    /// <summary>x 자리의 시점(프레임, 소수 — 키 마름모 가운데가 정수).</summary>
    private double TimeAt(double x) => (x - NameWidth + _scrollX) / _frameWidth - 0.5;

    private int RowAt(double y) => y < RulerHeight ? -1 : (int)Math.Floor((y - RulerHeight + _scrollY) / RowHeight);

    private Rect GraphArea => new(NameWidth, RulerHeight, Math.Max(0, Bounds.Width - NameWidth), Math.Max(0, Bounds.Height - RulerHeight));

    private double ValueY(double v)
    {
        var a = GraphArea;
        return a.Bottom - GraphPad - (v - _range.Min) / (_range.Max - _range.Min) * Math.Max(1, a.Height - 2 * GraphPad);
    }

    /// <summary>세로 1 DIP가 값 얼마인지.</summary>
    private double ValuePerDip => (_range.Max - _range.Min) / Math.Max(1, GraphArea.Height - 2 * GraphPad);

    /// <summary>그 줄의 키 프레임들(오브젝트 줄이면 모든 값의 키를 모음, '전체' 줄이면 모든 오브젝트의 키).</summary>
    private IEnumerable<int> KeyFrames(AnimObject o, AnimProperty? p)
        => o == AllRow ? _ed.Scene.Objects.SelectMany(x => x.Tracks.Values).SelectMany(t => t.Keys).Select(k => k.Frame).Distinct()
            : p is { } only ? o.TrackOf(only)?.Keys.Select(k => k.Frame) ?? [] : o.Tracks.Values.SelectMany(t => t.Keys).Select(k => k.Frame).Distinct();

    /// <summary>그 줄·프레임의 키(<paramref name="frame"/>이 null이면 모든 프레임 — '전체' 줄이면 모든 오브젝트).</summary>
    private IEnumerable<KeyRef> RowKeys(AnimObject o, AnimProperty? p, int? frame)
        => o == AllRow ? _ed.Scene.Objects.SelectMany(x => AnimationEditor.KeysOf(x, null, frame)) : AnimationEditor.KeysOf(o, p, frame);

    /// <summary>키가 하나라도 있는 프레임(눈금 줄 표시).</summary>
    private HashSet<int> AnyKeyFrames() => [.. KeyFrames(AllRow, null)];

    /// <summary>그래프에 그릴 곡선(줄 차례 — 접혀 줄이 없어도 그림).</summary>
    private List<(AnimObject Object, AnimProperty Property, AnimTrack Track)> GraphTracks()
    {
        var result = new List<(AnimObject, AnimProperty, AnimTrack)>();
        foreach (var o in _ed.Scene.Objects)
            foreach (var p in Enum.GetValues<AnimProperty>())
                if (_graphed.Contains((o.Id, p)) && o.TrackOf(p) is { } t) result.Add((o, p, t));
        return result;
    }

    /// <summary>곡선이 모두 들어가는 세로 범위(키 값과 키 사이 곡선 — 지나치는 모양 포함, 위아래 여유).</summary>
    private static (double Min, double Max) FitRange(List<(AnimObject Object, AnimProperty Property, AnimTrack Track)> tracks)
    {
        double min = double.PositiveInfinity, max = double.NegativeInfinity;
        foreach (var (_, _, t) in tracks)
        {
            var keys = t.Keys;
            for (int i = 0; i < keys.Count; i++)
            {
                min = Math.Min(min, keys[i].Value);
                max = Math.Max(max, keys[i].Value);
                if (i == keys.Count - 1) continue;
                for (int s = 1; s < 32; s++)
                {
                    double v = t.Evaluate(keys[i].Frame + (keys[i + 1].Frame - keys[i].Frame) * s / 32.0) ?? 0;
                    min = Math.Min(min, v);
                    max = Math.Max(max, v);
                }
            }
        }
        if (double.IsInfinity(min)) return (0, 1);
        if (max - min < 1e-6)
        {
            double pad = Math.Max(1, Math.Abs(min) * 0.1);
            return (min - pad, max + pad);
        }
        double margin = (max - min) * 0.08;
        return (min - margin, max + margin);
    }

    private void ClampScroll()
    {
        double content = _rows.Count * RowHeight, view = Math.Max(0, Bounds.Height - RulerHeight);
        _scrollY = Math.Clamp(_scrollY, 0, Math.Max(0, content - view));
        // 끝 뒤로도 넉넉히 굴려 새 키를 놓을 수 있게(지금 프레임이 더 뒤면 거기까지)
        double width = (Math.Max(_ed.Scene.Length, _ed.Frame) + 120) * _frameWidth, viewW = Math.Max(0, Bounds.Width - NameWidth);
        _scrollX = Math.Clamp(_scrollX, 0, Math.Max(0, width - viewW));
    }

    public override void Render(DrawingContext g)
    {
        var scene = _ed.Scene;
        double w = Bounds.Width, h = Bounds.Height;
        g.FillRectangle(AppTheme.BackBrush, new Rect(Bounds.Size));
        int first = Math.Max(0, FrameAt(NameWidth)), last = FrameAt(w) + 1;
        int labelEvery = _frameWidth >= 24 ? 1 : _frameWidth >= 12 ? 5 : 10;
        if (GraphMode) DrawGraph(g, labelEvery);

        // 줄
        using (g.PushClip(new Rect(0, RulerHeight, w, Math.Max(0, h - RulerHeight))))
        {
            for (int r = 0; r < _rows.Count; r++)
            {
                double y = RulerHeight + r * RowHeight - _scrollY;
                if (y + RowHeight < RulerHeight || y > h) continue;
                var (o, p) = _rows[r];
                if (_effectRows.TryGetValue(r, out var fx))
                {
                    DrawEffectRow(g, fx, o, y, w, scene.Length);
                    continue;
                }
                if (!GraphMode)
                {
                    var rowRect = new Rect(0, y, w, RowHeight);
                    if (o == _ed.Selected && o != AllRow) g.FillRectangle(SelectedRow, rowRect);
                    else if (p is null) g.FillRectangle(RowBrush, rowRect);
                    // 길이 뒤는 어둡게
                    double end = FrameX(scene.Length);
                    if (end < w) g.FillRectangle(PastEnd, new Rect(Math.Max(NameWidth, end), y, w - Math.Max(NameWidth, end), RowHeight));
                    // 키
                    using (g.PushClip(new Rect(NameWidth, y, Math.Max(0, w - NameWidth), RowHeight)))
                    {
                        var clipTrack = o.TrackOf(AnimProperty.Clip);
                        // 그림 애니메이션 줄: 키에서 다음 키(마지막은 한 번 다 틀 때)까지 주황 띠와 트는 것 이름
                        if (p == AnimProperty.Clip && clipTrack is not null)
                            for (int i = 0; i < clipTrack.Keys.Count; i++)
                            {
                                var k = clipTrack.Keys[i];
                                var clip = k.Clip ?? AnimClip.Default;
                                int stop = i + 1 < clipTrack.Keys.Count ? clipTrack.Keys[i + 1].Frame : k.Frame + o.ClipFrames(clip, scene.Fps);
                                double x0 = KeyX(k.Frame), x1 = KeyX(stop) - _frameWidth / 2;
                                if (x1 < NameWidth || x0 > w) continue;
                                var bar = new Rect(x0, y + 3, Math.Max(0, x1 - x0), RowHeight - 6);
                                g.FillRectangle(ClipBarBrush, bar, 3);
                                AppTheme.DrawTextIn(g, ClipLabel(clip), new Rect(x0 + 8, y, Math.Max(1, bar.Width - 10), RowHeight), AppTheme.TextBrush, 10);
                            }
                        foreach (int f in KeyFrames(o, p))
                        {
                            if (f < first - 1 || f > last) continue;
                            double cx = KeyX(f), size = p is null ? 9 : 10;
                            bool selected = p is { } only
                                ? _ed.SelectedKeys.Contains(new KeyRef(o.Id, only, f))
                                : RowKeys(o, null, f).All(_ed.SelectedKeys.Contains);
                            // 오브젝트 줄: 그 프레임에 그림 애니메이션 키가 있으면 칸 바탕이 주황(값 키와 겹쳐도 보이게)
                            bool clipKey = clipTrack?.At(f) is not null;
                            if (p is null && clipKey) g.FillRectangle(ClipCellBrush, new Rect(FrameX(f) + 1, y + 2, Math.Max(1, _frameWidth - 2), RowHeight - 4), 2);
                            var brush = p == AnimProperty.Clip || p is null && clipKey && AnimationEditor.KeysOf(o, null, f).All(k => k.Property == AnimProperty.Clip) ? ClipKeyBrush
                                : p is null ? AppTheme.DimTextBrush : AppTheme.AccentBrush;
                            DrawKey(g, cx, y + RowHeight / 2, size, brush, selected);
                        }
                    }
                }
                // 이름 칸
                g.FillRectangle(AppTheme.PanelBrush, new Rect(0, y, NameWidth, RowHeight));
                if (GraphMode && o == _ed.Selected) g.FillRectangle(SelectedRow, new Rect(0, y, NameWidth, RowHeight));
                double indent = Math.Min(6, _depth.GetValueOrDefault(o)) * 10;
                if (o == AllRow)
                    AppTheme.DrawTextIn(g, UiStrings.Anim_AllKeysRow, new Rect(8, y, NameWidth - 12, RowHeight), AppTheme.TextBrush, 12, bold: true);
                else if (p is null)
                {
                    bool collapsed = _ed.Collapsed.Contains(o.Id);
                    if (_expandable.Contains(o))
                        VectorIcons.Draw(g, collapsed ? VectorIcon.ChevronRight : VectorIcon.ChevronDown, new Rect(4 + indent, y + 4, 12, 12), 12, AppTheme.DimTextBrush, 2);
                    AppTheme.DrawTextIn(g, o.Name, new Rect(20 + indent, y, Math.Max(1, NameWidth - 24 - indent), RowHeight), AppTheme.TextBrush, 12, bold: true);
                }
                else
                {
                    // 그래프: 보이는 값은 곡선 색 막대와 밝은 글씨
                    bool graphed = GraphMode && _graphed.Contains((o.Id, p.Value));
                    if (graphed) g.FillRectangle(CurveBrushes[p.Value], new Rect(22 + indent, y + 5, 3, RowHeight - 10));
                    AppTheme.DrawTextIn(g, PropertyName(p.Value), new Rect(30 + indent, y, Math.Max(1, NameWidth - 34 - indent), RowHeight),
                        graphed ? AppTheme.TextBrush : AppTheme.DimTextBrush, 11);
                }
            }
        }
        if (_rows.Count == 0)
            AppTheme.DrawText(g, UiStrings.Anim_TimelineEmpty, new Avalonia.Point(NameWidth + 10, RulerHeight + 8), AppTheme.DimTextBrush, 12);
        if (_box is { } box)
        {
            g.FillRectangle(BoxFill, box);
            g.DrawRectangle(null, BoxPen, box);
        }
        // 효과를 놓을 자리: 그 줄과 프레임 칸
        if (_fxDrop is { } drop && EffectDropTarget(drop) is var (_, dropFrame))
        {
            int dr = RowAt(drop.Y);
            double dy = RulerHeight + dr * RowHeight - _scrollY;
            g.FillRectangle(FxDropBrush, new Rect(0, dy, w, RowHeight));
            g.FillRectangle(FxBarBrush, new Rect(FrameX(dropFrame), dy + 2, _frameWidth, RowHeight - 4), 2);
        }

        // 눈금 줄
        g.FillRectangle(AppTheme.PanelBrush, new Rect(0, 0, w, RulerHeight));
        using (g.PushClip(new Rect(NameWidth, 0, Math.Max(0, w - NameWidth), h)))
        {
            var keyed = AnyKeyFrames();
            for (int f = first; f <= last; f++)
            {
                double x = FrameX(f);
                bool major = f % labelEvery == 0;
                g.DrawLine(TickPen, new Avalonia.Point(x, major ? 8 : 15), new Avalonia.Point(x, RulerHeight));
                if (major) AppTheme.DrawText(g, f.ToString(CultureInfo.CurrentCulture), new Avalonia.Point(x + 2, 2), f < scene.Length ? AppTheme.DimTextBrush : AppTheme.BorderBrush, 10);
                // 키가 하나라도 있는 프레임: 칸 아래에 작은 마름모
                if (keyed.Contains(f)) DrawKey(g, KeyX(f), RulerHeight - 4, 6, AppTheme.AccentBrush, false);
            }
            // 지금 프레임
            double px = FrameX(_ed.Frame);
            g.FillRectangle(new SolidColorBrush(Color.FromArgb(70, 235, 64, 64)), new Rect(px, 0, _frameWidth, RulerHeight));
            g.DrawLine(PlayheadPen, new Avalonia.Point(px + _frameWidth / 2, 0), new Avalonia.Point(px + _frameWidth / 2, h));
        }
        g.DrawLine(TickPen, new Avalonia.Point(0, RulerHeight), new Avalonia.Point(w, RulerHeight));
        g.DrawLine(TickPen, new Avalonia.Point(NameWidth, 0), new Avalonia.Point(NameWidth, h));
    }

    /// <summary>그래프: 세로 값 눈금(왼쪽에 값), 프레임 눈금 세로줄, 길이 뒤 어둡게, 곡선과 키.</summary>
    private void DrawGraph(DrawingContext g, int labelEvery)
    {
        var area = GraphArea;
        if (area.Width < 1 || area.Height < 1) return;
        var tracks = GraphTracks();
        if (_drag != Drag.GraphKey) _range = FitRange(tracks);
        using var clip = g.PushClip(area);
        double end = FrameX(_ed.Scene.Length);
        if (end < area.Right) g.FillRectangle(PastEnd, new Rect(Math.Max(area.Left, end), area.Top, area.Right - Math.Max(area.Left, end), area.Height));
        for (int f = Math.Max(0, FrameAt(area.Left)); FrameX(f) <= area.Right; f++)
            if (f % labelEvery == 0) g.DrawLine(GridPen, new Avalonia.Point(KeyX(f), area.Top), new Avalonia.Point(KeyX(f), area.Bottom));

        // 값 눈금: 40 DIP쯤마다 1·2·5 × 10ⁿ
        double step = NiceStep(ValuePerDip * 40);
        for (double v = Math.Ceiling(_range.Min / step) * step; v <= _range.Max; v += step)
        {
            double y = ValueY(v);
            bool zero = Math.Abs(v) < step * 1e-6;
            g.DrawLine(zero ? ZeroPen : GridPen, new Avalonia.Point(area.Left, y), new Avalonia.Point(area.Right, y));
            AppTheme.DrawText(g, (zero ? 0 : v).ToString("0.###", CultureInfo.CurrentCulture), new Avalonia.Point(area.Left + 3, y - 13), AppTheme.DimTextBrush, 10);
        }

        if (tracks.Count == 0)
        {
            AppTheme.DrawText(g, UiStrings.Anim_GraphEmpty, new Avalonia.Point(area.Left + 10, area.Top + 8), AppTheme.DimTextBrush, 12);
            return;
        }
        foreach (var (o, p, t) in tracks)
        {
            var brush = CurveBrushes[p];
            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                for (double x = area.Left; x <= area.Right + 2; x += 2)
                {
                    var point = new Avalonia.Point(x, ValueY(t.Evaluate(TimeAt(x)) ?? 0));
                    if (x == area.Left) ctx.BeginFigure(point, false);
                    else ctx.LineTo(point);
                }
                ctx.EndFigure(false);
            }
            g.DrawGeometry(null, new Pen(brush, o == _ed.Selected ? 2 : 1.25), geometry);
            foreach (var k in t.Keys)
            {
                double cx = KeyX(k.Frame), cy = ValueY(k.Value);
                if (cx < area.Left - 10 || cx > area.Right + 10) continue;
                bool selected = _ed.SelectedKeys.Contains(new KeyRef(o.Id, p, k.Frame));
                DrawKey(g, cx, cy, 10, brush, selected);
            }
        }
    }

    /// <summary>키 마름모 하나: 고른 키는 3px 크게 노랑으로 채우고 흰 테두리.</summary>
    private static void DrawKey(DrawingContext g, double cx, double cy, double size, IBrush brush, bool selected)
    {
        if (selected) size += 3;
        var area = new Rect(cx - size / 2, cy - size / 2, size, size);
        VectorIcons.Draw(g, VectorIcon.Diamond, area, size, selected ? SelectedKeyBrush : brush, 2, filled: true);
        if (selected) VectorIcons.Draw(g, VectorIcon.Diamond, area.Inflate(1.5), size + 3, Brushes.White, 1.5);
    }

    /// <summary><paramref name="raw"/>보다 크거나 같은 1·2·5 × 10ⁿ.</summary>
    private static double NiceStep(double raw)
    {
        if (raw <= 0 || double.IsNaN(raw) || double.IsInfinity(raw)) return 1;
        double pow = Math.Pow(10, Math.Floor(Math.Log10(raw))), m = raw / pow;
        return (m <= 1 ? 1 : m <= 2 ? 2 : m <= 5 ? 5 : 10) * pow;
    }

    /// <summary>점에 있는 도프 시트 키(줄·프레임, 없으면 null).</summary>
    private (int Row, int Frame)? KeyAt(Avalonia.Point p)
    {
        int r = RowAt(p.Y);
        if (r < 0 || r >= _rows.Count || p.X < NameWidth || _effectRows.ContainsKey(r)) return null;
        var (o, prop) = _rows[r];
        foreach (int f in KeyFrames(o, prop))
            if (Math.Abs(KeyX(f) - p.X) <= Math.Max(Hit, _frameWidth / 2)) return (r, f);
        return null;
    }

    /// <summary>점에 있는 그래프 키(가장 가까운 것).</summary>
    private KeyRef? GraphKeyAt(Avalonia.Point p)
    {
        KeyRef? best = null;
        double bestDistance = Hit + 1;
        foreach (var (o, prop, t) in GraphTracks())
            foreach (var k in t.Keys)
            {
                double d = Math.Max(Math.Abs(KeyX(k.Frame) - p.X), Math.Abs(ValueY(k.Value) - p.Y));
                if (d >= bestDistance) continue;
                bestDistance = d;
                best = new KeyRef(o.Id, prop, k.Frame);
            }
        return best;
    }

    /// <summary>점 가까이 지나는 그래프 곡선.</summary>
    private (AnimObject Object, AnimProperty Property, AnimTrack Track)? GraphCurveAt(Avalonia.Point p)
    {
        double time = TimeAt(p.X);
        foreach (var c in GraphTracks())
            if (c.Track.Evaluate(time) is { } v && Math.Abs(ValueY(v) - p.Y) <= Hit) return c;
        return null;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        var point = e.GetCurrentPoint(this);
        var p = point.Position;
        bool left = point.Properties.IsLeftButtonPressed, right = point.Properties.IsRightButtonPressed;
        bool add = Ui.HasCommand(e.KeyModifiers) || e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        if (p.Y < RulerHeight && p.X >= NameWidth)
        {
            if (!left) return;
            BeginScrub(e, FrameAt(p.X));
            return;
        }
        if (GraphMode && p.X >= NameWidth)
        {
            GraphPressed(e, p, left, right, add);
            return;
        }
        int r = RowAt(p.Y);
        // 줄 아래 빈 곳(키 칸): 끌면 네모로 키 고르기
        if (r >= _rows.Count && p.X >= NameWidth && left)
        {
            e.Handled = true;
            if (!add) _ed.SelectedKeys.Clear();
            BeginBox(e, p, add);
            return;
        }
        if (r < 0 || r >= _rows.Count) return;
        var (o, prop) = _rows[r];
        if (_effectRows.TryGetValue(r, out var effect))
        {
            e.Handled = true;
            EffectPressed(e, effect, p, left, right);
            return;
        }
        if (p.X < NameWidth)
        {
            e.Handled = true;
            if (o == AllRow)
            {
                // '전체' 줄 이름: 장면 키 모두 고르기(그래프면 모든 곡선 보기)
                if (!left) return;
                if (GraphMode)
                {
                    _graphed.Clear();
                    foreach (var x in _ed.Scene.Objects) _graphed.UnionWith(Animated(x, null));
                }
                SelectOnly(RowKeys(o, null, null));
                return;
            }
            if (right)
            {
                ShowRowMenu(o, prop);
                return;
            }
            if (!left) return;
            if (prop is null && _expandable.Contains(o) && p.X < 18 + Math.Min(6, _depth.GetValueOrDefault(o)) * 10)
            {
                _ed.ToggleCollapsed(o);
                return;
            }
            if (GraphMode)
            {
                var rows = Animated(o, prop).ToList();
                if (!Ui.HasCommand(e.KeyModifiers)) _graphed.Clear();
                else if (rows.All(_graphed.Contains))
                {
                    _graphed.ExceptWith(rows);
                    rows.Clear();
                }
                _graphed.UnionWith(rows);
            }
            _ed.Select(o);
            InvalidateVisual();
            return;
        }
        if (KeyAt(p) is { } key)
        {
            var keys = RowKeys(o, prop, key.Frame).ToList();
            if (o != AllRow) _ed.Select(o);
            if (right)
            {
                if (!keys.All(_ed.SelectedKeys.Contains)) SelectOnly(keys);
                ShowKeyMenu();
                e.Handled = true;
                return;
            }
            if (!left) return;
            e.Handled = true;
            if (add)
            {
                ToggleSelection(keys);
                return;
            }
            if (!keys.All(_ed.SelectedKeys.Contains)) SelectOnly(keys);
            _ed.SetFrame(key.Frame);
            BeginKeyDrag(e, Drag.Key, p, key.Frame);
            return;
        }
        if (!left) return;
        e.Handled = true;
        // 빈 곳: 끌면 네모로 키 고르기, 끌지 않고 떼면 그 프레임으로(놓을 때 — OnPointerReleased)
        if (!add)
        {
            _ed.SelectedKeys.Clear();
            if (o != AllRow) _ed.Select(o);
        }
        BeginBox(e, p, add);
    }

    private void GraphPressed(PointerPressedEventArgs e, Avalonia.Point p, bool left, bool right, bool add)
    {
        e.Handled = true;
        var scene = _ed.Scene;
        if (GraphKeyAt(p) is { } hit && scene.Find(hit.ObjectId) is { } owner)
        {
            if (owner != _ed.Selected) _ed.Select(owner);
            if (right)
            {
                if (!_ed.SelectedKeys.Contains(hit)) SelectOnly([hit]);
                ShowKeyMenu();
                return;
            }
            if (!left) return;
            if (add)
            {
                ToggleSelection([hit]);
                return;
            }
            if (!_ed.SelectedKeys.Contains(hit)) SelectOnly([hit]);
            _ed.SetFrame(hit.Frame);
            BeginKeyDrag(e, Drag.GraphKey, p, hit.Frame);
            return;
        }
        var curve = GraphCurveAt(p);
        if (right)
        {
            // 곡선 우클릭 = 그 구간(앞 키)의 모양
            if (curve is not { } hitCurve) return;
            var (owner2, prop2, track2) = hitCurve;
            double time = TimeAt(p.X);
            var before = track2.Keys.Where(k => k.Frame <= time).ToList();
            if (before.Count == 0 || before[^1].Frame == track2.Keys[^1].Frame) return;
            if (owner2 != _ed.Selected) _ed.Select(owner2);
            SelectOnly([new KeyRef(owner2.Id, prop2, before[^1].Frame)]);
            ShowKeyMenu();
            return;
        }
        if (!left) return;
        int frame = Math.Max(0, (int)Math.Round(TimeAt(p.X)));
        if (e.ClickCount == 2 && curve is { } target)
        {
            // 곡선 두 번 누르기 = 그 프레임에 키(곡선 위 값, 앞 키의 모양을 이어 씀)
            var (o, prop, track) = target;
            if (track.At(frame) is null)
            {
                float value = MathF.Round(track.Evaluate(frame) ?? 0, 3);
                var ease = PreviousEase(track, frame);
                _ed.Change(null, () => track.Set(new AnimKey(frame, value, ease)));
            }
            SelectOnly([new KeyRef(o.Id, prop, frame)]);
            _ed.SetFrame(frame);
            return;
        }
        if (!add) _ed.SelectedKeys.Clear();
        BeginBox(e, p, add);
    }

    /// <summary><paramref name="frame"/> 앞 키의 모양(앞 키가 없으면 고르게).</summary>
    private static AnimEase PreviousEase(AnimTrack track, int frame)
    {
        var ease = AnimEase.Linear;
        foreach (var k in track.Keys)
            if (k.Frame < frame) ease = k.Ease;
        return ease;
    }

    private void BeginScrub(PointerPressedEventArgs e, int frame)
    {
        _drag = Drag.Scrub;
        _ed.SetFrame(frame);
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    private void BeginBox(PointerPressedEventArgs e, Avalonia.Point start, bool add)
    {
        _drag = Drag.Box;
        _dragStart = start;
        _boxBase = add ? [.. _ed.SelectedKeys] : [];
        _box = null;
        e.Pointer.Capture(this);
        InvalidateVisual();
    }

    /// <summary>네모 안에 마름모 가운데가 든 키(도프 시트: 오브젝트 줄이면 그 프레임의 값 키 모두, 그래프: 보이는 곡선의 키).</summary>
    private IEnumerable<KeyRef> KeysIn(Rect box)
    {
        if (GraphMode)
        {
            foreach (var (o, prop, t) in GraphTracks())
                foreach (var k in t.Keys)
                    if (box.Contains(new Avalonia.Point(KeyX(k.Frame), ValueY(k.Value)))) yield return new KeyRef(o.Id, prop, k.Frame);
            yield break;
        }
        for (int r = 0; r < _rows.Count; r++)
        {
            double cy = RulerHeight + r * RowHeight - _scrollY + RowHeight / 2;
            if (cy < box.Top || cy > box.Bottom || _effectRows.ContainsKey(r)) continue;
            var (o, prop) = _rows[r];
            foreach (int f in KeyFrames(o, prop))
            {
                double cx = KeyX(f);
                if (cx >= NameWidth && cx >= box.Left && cx <= box.Right)
                    foreach (var k in RowKeys(o, prop, f)) yield return k;
            }
        }
    }

    private void SelectOnly(IEnumerable<KeyRef> keys)
    {
        _ed.SelectedKeys.Clear();
        _ed.SelectedKeys.UnionWith(keys);
        InvalidateVisual();
    }

    /// <summary>키들이 모두 골라져 있으면 빼고, 아니면 더한다.</summary>
    private void ToggleSelection(IReadOnlyCollection<KeyRef> keys)
    {
        if (keys.All(_ed.SelectedKeys.Contains)) _ed.SelectedKeys.ExceptWith(keys);
        else _ed.SelectedKeys.UnionWith(keys);
        InvalidateVisual();
    }

    private void BeginKeyDrag(PointerPressedEventArgs e, Drag kind, Avalonia.Point start, int frame)
    {
        var scene = _ed.Scene;
        _dragKeys = [];
        foreach (var k in _ed.SelectedKeys)
            if (scene.Find(k.ObjectId)?.TrackOf(k.Property)?.At(k.Frame) is { } key) _dragKeys.Add((k, key));
        _drag = kind;
        _dragStart = start;
        _dragFrame = frame;
        _dragDelta = 0;
        _dragValue = 0;
        _keyMoved = false;
        e.Pointer.Capture(this);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_drag == Drag.None) return;
        var p = e.GetPosition(this);
        if (_drag == Drag.Scrub)
        {
            _ed.SetFrame(Math.Max(0, GraphMode && p.Y >= RulerHeight ? (int)Math.Round(TimeAt(p.X)) : FrameAt(p.X)));
            return;
        }
        if (_drag == Drag.Effect && _dragFx is { } fx)
        {
            int d = (int)Math.Round((p.X - _dragStart.X) / _frameWidth);
            var (from, to) = _dragFxStart;
            int length = to - from;
            (from, to) = _dragFxEdge switch
            {
                < 0 => (Math.Min(from + d, to), to),
                > 0 => (from, Math.Max(from, to + d)),
                _ => (Math.Max(0, from + d), Math.Max(0, from + d) + length),
            };
            if (from == fx.From && to == fx.To) return;
            _ed.PlaceEffect(fx, from, to, pushUndo: !_fxMoved);
            _fxMoved = true;
            InvalidateVisual();
            return;
        }
        if (_drag == Drag.Box)
        {
            if (_box is null && Math.Abs(p.X - _dragStart.X) + Math.Abs(p.Y - _dragStart.Y) < 4) return;
            // 이름 칸·눈금 줄 밖으로는 넓히지 않음
            var clamped = new Avalonia.Point(Math.Max(NameWidth, p.X), Math.Max(RulerHeight, p.Y));
            _box = new Rect(_dragStart, clamped).Normalize();
            _ed.SelectedKeys.Clear();
            _ed.SelectedKeys.UnionWith(_boxBase);
            _ed.SelectedKeys.UnionWith(KeysIn(_box.Value));
            InvalidateVisual();
            return;
        }
        int frames = (int)Math.Round((p.X - _dragStart.X) / _frameWidth);
        float value = 0;
        if (_drag == Drag.GraphKey)
        {
            value = (float)Math.Round((_dragStart.Y - p.Y) * ValuePerDip, 3);
            // Shift = 한 방향만(많이 움직인 쪽)
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            {
                if (Math.Abs(p.X - _dragStart.X) >= Math.Abs(p.Y - _dragStart.Y)) value = 0;
                else frames = 0;
            }
        }
        if (frames == _dragDelta && value == _dragValue) return;
        // 옮길 자리에 다른 키가 있어 프레임을 못 옮기면 값만
        if (_ed.PlaceKeys(_dragKeys, _dragDelta, frames, value, pushUndo: !_keyMoved)) _dragDelta = frames;
        else if (value == _dragValue || !_ed.PlaceKeys(_dragKeys, _dragDelta, _dragDelta, value, pushUndo: !_keyMoved)) return;
        _dragValue = value;
        _keyMoved = true;
        _ed.SetFrame(_dragFrame + _dragDelta);
        _ed.EditedLive();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        bool graph = _drag == Drag.GraphKey;
        if (_drag == Drag.Effect)
        {
            // 끌지 않고 뗐으면 누른 프레임으로
            if (!_fxMoved) _ed.SetFrame(Math.Max(0, FrameAt(_dragStart.X)));
            _dragFx = null;
        }
        if (_drag == Drag.Box)
        {
            // 끌지 않고 뗐으면 누른 프레임으로
            if (_box is null)
                _ed.SetFrame(Math.Max(0, GraphMode ? (int)Math.Round(TimeAt(_dragStart.X)) : FrameAt(_dragStart.X)));
            _box = null;
            InvalidateVisual();
        }
        _drag = Drag.None;
        e.Pointer.Capture(null);
        // 끄는 동안 그대로 두던 그래프 세로 범위를 곡선에 다시 맞춤
        if (graph) InvalidateVisual();
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (Ui.HasCommand(e.KeyModifiers))
        {
            double old = _frameWidth;
            _frameWidth = Math.Clamp(_frameWidth * (e.Delta.Y > 0 ? 1.2 : 1 / 1.2), 4, 48);
            // 마우스 아래 프레임이 그 자리에 남게
            double x = e.GetPosition(this).X - NameWidth;
            _scrollX = (_scrollX + x) * (_frameWidth / old) - x;
        }
        else if (e.KeyModifiers.HasFlag(KeyModifiers.Shift) || Math.Abs(e.Delta.X) > Math.Abs(e.Delta.Y))
            _scrollX -= (Math.Abs(e.Delta.X) > Math.Abs(e.Delta.Y) ? e.Delta.X : e.Delta.Y) * _frameWidth * 3;
        else _scrollY -= e.Delta.Y * RowHeight * 2;
        ClampScroll();
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        ClampScroll();
    }

    /// <summary>효과 줄: 이름 칸(효과 이름), 켜진 프레임 띠와 그 뒤 궤적이 사라지는 꼬리(옅게), 고른 효과는 테두리.</summary>
    private void DrawEffectRow(DrawingContext g, AnimEffect fx, AnimObject o, double y, double w, int length)
    {
        bool selected = _ed.SelectedEffect?.Id == fx.Id;
        if (!GraphMode)
        {
            if (selected) g.FillRectangle(SelectedRow, new Rect(0, y, w, RowHeight));
            double end = FrameX(length);
            if (end < w) g.FillRectangle(PastEnd, new Rect(Math.Max(NameWidth, end), y, w - Math.Max(NameWidth, end), RowHeight));
            using (g.PushClip(new Rect(NameWidth, y, Math.Max(0, w - NameWidth), RowHeight)))
            {
                double x0 = FrameX(fx.From), x1 = FrameX(fx.To + 1), tail = x1 + fx.Trail * _frameWidth;
                g.FillRectangle(FxTailBrush, new Rect(x1, y + 5, Math.Max(0, tail - x1), RowHeight - 10), 2);
                var bar = new Rect(x0 + 1, y + 3, Math.Max(2, x1 - x0 - 2), RowHeight - 6);
                g.FillRectangle(fx.Enabled ? FxBarBrush : FxTailBrush, bar, 3);
                if (selected) g.DrawRectangle(null, new Pen(SelectedKeyBrush, 1.5), bar, 3, 3);
                AppTheme.DrawTextIn(g, AnimationEditor.EffectName(fx.Kind), new Rect(x0 + 6, y, Math.Max(1, bar.Width - 8), RowHeight), AppTheme.TextBrush, 10);
            }
        }
        g.FillRectangle(AppTheme.PanelBrush, new Rect(0, y, NameWidth, RowHeight));
        if (selected) g.FillRectangle(SelectedRow, new Rect(0, y, NameWidth, RowHeight));
        double indent = Math.Min(6, _depth.GetValueOrDefault(o)) * 10;
        VectorIcons.Draw(g, VectorIcon.Sparkles, new Rect(22 + indent, y + 4, 12, 12), 12, AppTheme.DimTextBrush, 1.5);
        AppTheme.DrawTextIn(g, AnimationEditor.EffectName(fx.Kind), new Rect(38 + indent, y, Math.Max(1, NameWidth - 42 - indent), RowHeight), AppTheme.TextBrush, 11);
    }

    /// <summary>효과 줄을 누름: 이름 칸 = 고르기(우클릭 = 메뉴), 띠 = 고르고 끌어 옮기기(끝을 잡으면 늘이기), 빈 곳 = 그 프레임으로.</summary>
    private void EffectPressed(PointerPressedEventArgs e, AnimEffect fx, Avalonia.Point p, bool left, bool right)
    {
        _ed.SelectEffect(fx);
        if (right)
        {
            var delete = new MenuItem { Header = UiStrings.AnimFx_Remove, Icon = Ui.Icon(VectorIcon.Trash, 14) };
            delete.Click += (_, _) => _ed.DeleteEffect(fx);
            PopupMenus.Show(this, new object[] { delete });
            return;
        }
        if (!left || p.X < NameWidth || GraphMode) return;
        double x0 = FrameX(fx.From), x1 = FrameX(fx.To + 1);
        const double EdgeGrip = 5;
        if (p.X < x0 - EdgeGrip || p.X > x1 + EdgeGrip)
        {
            _ed.SetFrame(Math.Max(0, FrameAt(p.X)));
            return;
        }
        _dragFx = fx;
        _dragFxEdge = Math.Abs(p.X - x0) <= EdgeGrip ? -1 : Math.Abs(p.X - x1) <= EdgeGrip ? 1 : 0;
        _dragFxStart = (fx.From, fx.To);
        _fxMoved = false;
        _drag = Drag.Effect;
        _dragStart = p;
        e.Pointer.Capture(this);
    }

    /// <summary>효과를 놓을 오브젝트와 프레임(점이 오브젝트·값·효과 줄 위면 그 오브젝트, 이름 칸이면 지금 프레임). 없으면 null.</summary>
    internal (AnimObject Object, int Frame)? EffectDropTarget(Avalonia.Point p)
    {
        int r = RowAt(p.Y);
        if (r < 0 || r >= _rows.Count || _rows[r].Object == AllRow) return null;
        return (_rows[r].Object, p.X >= NameWidth ? Math.Max(0, FrameAt(p.X)) : _ed.Frame);
    }

    /// <summary>효과 칸에서 끄는 자리 표시(null = 지움).</summary>
    internal void ShowEffectDrop(Avalonia.Point? p)
    {
        if (_fxDrop == p) return;
        _fxDrop = p;
        InvalidateVisual();
    }

    /// <summary>키 우클릭: 고른 키들의 모양(대표 그래프 — 곡선 그림과 이름)과 지우기.</summary>
    private void ShowKeyMenu()
    {
        var keys = _ed.SelectedKeys.ToList();
        if (keys.Count == 0) return;
        var scene = _ed.Scene;
        // 그림 애니메이션 키는 모양이 없다(다음 키에서 딱 바뀜) — 값 키가 있을 때만 모양 고르기
        var valueKeys = keys.Where(k => k.Property != AnimProperty.Clip).ToList();
        var eases = valueKeys.Select(k => scene.Find(k.ObjectId)?.TrackOf(k.Property)?.At(k.Frame)?.Ease).Distinct().ToList();
        var current = eases.Count == 1 ? eases[0] : null;
        var items = new List<object>();
        foreach (var ease in valueKeys.Count > 0 ? EaseChoices : [])
        {
            var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new EaseGlyph(ease), new TextBlock { Text = EaseName(ease), VerticalAlignment = VerticalAlignment.Center } } };
            var item = new MenuItem { Header = header, ToggleType = MenuItemToggleType.Radio, IsChecked = current == ease };
            item.Click += (_, _) => _ed.SetEase(valueKeys, ease);
            items.Add(item);
        }
        if (items.Count > 0) items.Add(new Separator());
        var copy = new MenuItem { Header = MainStrings.Menu_Edit_Copy_095 + " (Ctrl+C)", Icon = Ui.Icon(VectorIcon.Copy, 14) };
        copy.Click += (_, _) => _ed.CopyKeys();
        items.Add(copy);
        var paste = new MenuItem { Header = MainStrings.Menu_Edit_Paste_097 + " (Ctrl+V)", IsEnabled = _ed.CanPasteKeys };
        paste.Click += (_, _) => _ed.PasteKeys();
        items.Add(paste);
        var delete = new MenuItem { Header = UiStrings.Anim_DeleteKey, Icon = Ui.Icon(VectorIcon.Trash, 14) };
        delete.Click += (_, _) =>
        {
            _ed.SelectedKeys.Clear();
            _ed.SelectedKeys.UnionWith(keys);
            _ed.DeleteSelectedKeys();
        };
        items.Add(delete);
        PopupMenus.Show(this, items);
    }

    /// <summary>이름 우클릭: 그 값(오브젝트 줄이면 그 오브젝트 값 모두)의 그래프 보기·키 모두 고르기·지금 프레임 키 지우기·키 모두 지우기.</summary>
    private void ShowRowMenu(AnimObject o, AnimProperty? property)
    {
        MenuItem Item(string header, VectorIcon? icon, Action action, bool enabled = true)
        {
            var item = new MenuItem { Header = header, IsEnabled = enabled };
            if (icon is { } i) item.Icon = Ui.Icon(i, 14);
            item.Click += (_, _) => action();
            return item;
        }
        bool any = AnimationEditor.KeysOf(o, property).Any();
        bool graphable = Animated(o, property).Any();
        int frame = _ed.Frame;
        PopupMenus.Show(this, new object[]
        {
            Item(UiStrings.Anim_ShowGraph, VectorIcon.ChartSpline, () =>
            {
                _ed.Select(o);
                ShowGraph(true, o, property);
            }, graphable),
            new Separator(),
            Item(UiStrings.Anim_SelectAllKeys, null, () => _ed.SelectRowKeys(o, property), any),
            Item(string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_DeleteKeyAt, frame), VectorIcon.Trash,
                () => _ed.DeleteRowKeys(o, property, frame), AnimationEditor.KeysOf(o, property, frame).Any()),
            Item(UiStrings.Anim_DeleteAllKeys, VectorIcon.Trash, () => _ed.DeleteRowKeys(o, property, null), any),
        });
    }
}

/// <summary>모양(<see cref="AnimEase"/>) 곡선 그림: 왼쪽 아래(0)에서 오른쪽 위(1)로 가는 진행, 옅은 선은 0과 1.</summary>
internal sealed class EaseGlyph : Control
{
    private static readonly IPen GuidePen = new Pen(AppTheme.BorderBrush, 1);
    private readonly AnimEase _ease;

    public EaseGlyph(AnimEase ease)
    {
        _ease = ease;
        Width = 30;
        Height = 18;
        VerticalAlignment = VerticalAlignment.Center;
    }

    public override void Render(DrawingContext g)
    {
        // 세로는 −0.25 ~ 1.4(지나치는 모양도 들어가게)
        double w = Bounds.Width, h = Bounds.Height;
        double Y(double v) => h - 1 - (v + 0.25) / 1.65 * (h - 2);
        g.DrawLine(GuidePen, new Avalonia.Point(0, Y(0)), new Avalonia.Point(w, Y(0)));
        g.DrawLine(GuidePen, new Avalonia.Point(0, Y(1)), new Avalonia.Point(w, Y(1)));
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            const int n = 48;
            for (int i = 0; i <= n; i++)
            {
                double t = (double)i / n;
                var point = new Avalonia.Point(1 + t * (w - 2), Y(AnimTrack.Ease(_ease, t)));
                if (i == 0) ctx.BeginFigure(point, false);
                else ctx.LineTo(point);
            }
            ctx.EndFigure(false);
        }
        g.DrawGeometry(null, new Pen(AppTheme.TextBrush, 1.5), geometry);
    }
}
