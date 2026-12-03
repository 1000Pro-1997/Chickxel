using System.Drawing;
using Chickxel.Core.Edit;
using Chickxel.Core.Model;

namespace Chickxel.Core.Pixelate;

/// <summary>
/// 배경 지우기·프레임 나누기까지 마친 원본(후보마다 다시 하지 않음 — 이 두 단계 설정이 같으면 함께 쓴다). 여러 스레드에서 읽어도 된다.
/// </summary>
public sealed class PixelateSource
{
    private readonly Lazy<Lab[]> _lab;

    private PixelateSource(PixelImage original, PixelImage cleaned, BackgroundResult bg, FrameSplit split, BackgroundSettings bgs, FrameSettings fs)
    {
        Original = original;
        Cleaned = cleaned;
        Background = bg;
        Split = split;
        BackgroundSettings = bgs;
        FrameSettings = fs;
        ContentBounds = split.Frames.Count == 0 ? Rectangle.Empty : split.Frames.Select(f => f.Bounds).Aggregate(Rectangle.Union);
        (ProfileX, ProfileY) = GridDetector.Profiles(cleaned, ContentBounds.IsEmpty ? cleaned.Bounds : ContentBounds);
        _lab = new Lazy<Lab[]>(() => GridDetector.LabOf(cleaned), LazyThreadSafetyMode.ExecutionAndPublication);
        _outlineLightness = new Lazy<double>(() => SourceOutline.MeasureLightness(Cleaned, Lab, Split), LazyThreadSafetyMode.ExecutionAndPublication);
        _autoOutline = new Lazy<bool[]>(() => SourceOutline.Detect(Cleaned, Lab, Split, OutlineLightness), LazyThreadSafetyMode.ExecutionAndPublication);
        // 칸 크기 어림은 작으니 넉넉히, 외곽선 따기는 프레임마다 외곽선 밝기 몇 가지만(최적화의 한 묶음이 쓰는 이웃 값들).
        int frames = split.Frames.Count + 1;
        _scales = new(Math.Max(1024, frames * 64));
        _vectors = new(Math.Max(64, frames * 4));
    }

    public PixelImage Original { get; }
    /// <summary>배경을 지운 원본(배경 = 완전 투명, 나머지 불투명).</summary>
    public PixelImage Cleaned { get; }
    public BackgroundResult Background { get; }
    public FrameSplit Split { get; }
    public BackgroundSettings BackgroundSettings { get; }
    public FrameSettings FrameSettings { get; }
    /// <summary>모든 프레임 범위를 합친 사각형.</summary>
    public Rectangle ContentBounds { get; }
    public double[] ProfileX { get; }
    public double[] ProfileY { get; }
    internal Lab[] Lab => _lab.Value;

    private readonly Memo<(int Frame, double Jitter, ScaleSource Source, double Darkness), ScaleEstimate> _scales;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<int, Lazy<(double[], double[])>> _profiles = new();
    private readonly System.Collections.Concurrent.ConcurrentDictionary<int, Lazy<GridDetector.BlockEdgeMap>> _blocks = new();

    /// <summary>프레임 하나의 경계 세기(기억해 둠).</summary>
    public (double[] X, double[] Y) FrameProfiles(int frame)
        => _profiles.GetOrAdd(frame, f => new Lazy<(double[], double[])>(
            () => GridDetector.Profiles(Cleaned, Split.Frames[f].Bounds, Split.Labels, f))).Value;

    /// <summary>뚜렷한 경계(<see cref="GridDetector.BlockEdges"/>, <paramref name="frame"/> = −1이면 그림 전체, 기억해 둠).</summary>
    public GridDetector.BlockEdgeMap BlockEdges(int frame)
        => _blocks.GetOrAdd(frame, f => new Lazy<GridDetector.BlockEdgeMap>(() => f < 0
            ? GridDetector.BlockEdges(Cleaned, Lab, ContentBounds.IsEmpty ? Cleaned.Bounds : ContentBounds)
            : GridDetector.BlockEdges(Cleaned, Lab, Split.Frames[f].Bounds, Split.Labels, f))).Value;

    private readonly System.Collections.Concurrent.ConcurrentDictionary<int, Lazy<GridDetector.EdgeSums>> _sums = new();

    /// <summary>프레임 하나의 경계 세기 누적(<see cref="GridDetector.Sums"/> — 칸 경계 지역 보정의 띠별 맞는 정도, 기억해 둠).</summary>
    public GridDetector.EdgeSums EdgeSums(int frame)
        => _sums.GetOrAdd(frame, f => new Lazy<GridDetector.EdgeSums>(() => GridDetector.Sums(Cleaned, Split.Frames[f].Bounds, Split.Labels, f))).Value;

    private readonly Memo<(int Frame, double Darkness), VectorOutline.Tracing> _vectors;

    /// <summary>프레임 하나의 어두운 덩어리와 뼈대 선(<see cref="VectorOutline.Trace"/>, 외곽선 밝기마다 기억해 둠).</summary>
    public VectorOutline.Tracing VectorTrace(int frame, double darkness)
        => _vectors.Get((frame, darkness), k => VectorOutline.Trace(Cleaned, Lab, Split.Frames[k.Frame].Bounds, Split.Labels, k.Frame, k.Darkness));

    /// <summary>
    /// 정해진 수까지만 기억하는 값(여러 스레드에서 함께 씀, 넘치면 가장 오래 안 쓴 것부터 버림 — 버려도 다시 구할 뿐 결과는 같다). 값은 열쇠마다 한 번만 구한다
    /// (같은 열쇠를 동시에 찾으면 먼저 시작한 쪽을 기다림, 구하는 동안은 잠그지 않음).
    /// </summary>
    private sealed class Memo<TKey, TValue>(int capacity) where TKey : notnull
    {
        private readonly Dictionary<TKey, LinkedListNode<(TKey Key, Lazy<TValue> Value)>> _map = [];
        private readonly LinkedList<(TKey Key, Lazy<TValue> Value)> _lru = new();

        public TValue Get(TKey key, Func<TKey, TValue> make)
        {
            Lazy<TValue> value;
            lock (_map)
            {
                if (_map.TryGetValue(key, out var node))
                {
                    _lru.Remove(node);
                    _lru.AddFirst(node);
                    value = node.Value.Value;
                }
                else
                {
                    value = new Lazy<TValue>(() => make(key), LazyThreadSafetyMode.ExecutionAndPublication);
                    _map[key] = _lru.AddFirst((key, value));
                    while (_map.Count > capacity && _lru.Last is { } last)
                    {
                        _lru.RemoveLast();
                        _map.Remove(last.Value.Key);
                    }
                }
            }
            return value.Value;
        }
    }

    private readonly Lazy<double> _outlineLightness;
    private readonly Lazy<bool[]> _autoOutline;
    private EditedOutline? _editedOutline;
    private volatile OutlineEdits? _outlineEdits;

    /// <summary>고침을 덧씌운 외곽선 하나(어떤 고침 묶음으로 만들었는지 — 묶음이 바뀌면 다시 만든다).</summary>
    private sealed class EditedOutline(OutlineEdits edits, Lazy<bool[]> mask)
    {
        public OutlineEdits Edits { get; } = edits;
        public Lazy<bool[]> Mask { get; } = mask;
    }

    /// <summary>
    /// 사용자가 붓으로 고친 원본 외곽선(<see cref="Pixelate.OutlineEdits"/> — <see cref="Cleaned"/>와 같은 크기, null = 없음). 묶음은 바뀌지 않으므로 통째로 바꿔 끼우면 되고
    /// 여러 스레드에서 읽어도 된다(돌리는 중에 바꾸면 그 뒤 시도부터). 크기가 다르면 <see cref="ArgumentException"/>.
    /// </summary>
    public OutlineEdits? OutlineEdits
    {
        get => _outlineEdits;
        set
        {
            if (value is not null && (value.Width != Cleaned.Width || value.Height != Cleaned.Height))
                throw new ArgumentException($"Outline edits size {value.Width}x{value.Height} differs from the source {Cleaned.Width}x{Cleaned.Height}.", nameof(value));
            _outlineEdits = value;
        }
    }

    /// <summary>
    /// 원본 외곽선으로 볼 밝기(OKLab L 상한, <see cref="SourceOutline.MeasureLightness"/> — 원본 둘레에서 한 번 잼, 설정의 외곽선 밝기와 상관없음).
    /// <see cref="AutoOutline"/>와 결과 칸 옮기기(<see cref="SourceOutline.Cells"/>)가 이 값으로 어두운 픽셀을 가른다.
    /// </summary>
    public double OutlineLightness => _outlineLightness.Value;

    /// <summary>
    /// 자동 원본 외곽선(<see cref="SourceOutline.Detect"/>를 <see cref="OutlineLightness"/>로 — 길이 = <see cref="Cleaned"/> 폭 × 높이, 행 우선, 한 번만 구해 둠).
    /// 고치지 말 것(함께 쓰는 배열).
    /// </summary>
    public bool[] AutoOutline() => _autoOutline.Value;

    /// <summary>
    /// 원본 외곽선: <see cref="AutoOutline"/>에 <see cref="OutlineEdits"/>를 덧씌운 것(1 = 외곽선 — 프레임 안 불투명 픽셀만, −1 = 아님). 고침이 없으면 자동 외곽선 배열 그대로,
    /// 있으면 마지막 고침 묶음의 것을 기억해 둔다. 고치지 말 것(함께 쓰는 배열).
    /// </summary>
    public bool[] Outline()
    {
        var edits = _outlineEdits;
        if (edits is null || edits.IsEmpty) return AutoOutline();
        var cached = Volatile.Read(ref _editedOutline);
        if (cached is not null && ReferenceEquals(cached.Edits, edits)) return cached.Mask.Value;
        var made = new EditedOutline(edits, new Lazy<bool[]>(() => SourceOutline.Apply(AutoOutline(), edits, Cleaned, Split.Labels)));
        var prior = Interlocked.CompareExchange(ref _editedOutline, made, cached);
        return (prior != cached && prior is not null && ReferenceEquals(prior.Edits, edits) ? prior : made).Mask.Value;
    }

    /// <summary>
    /// 자동 칸 크기(<paramref name="frame"/> = −1이면 그림 전체, 기억해 둠 — 후보마다 다시 재지 않음). 외곽선 두께는 <see cref="PaletteSettings.MeasureDarkness"/>로 잰다
    /// (밝기를 낮춰도 검은 외곽선은 외곽선 — 표본 마법사: 0.2로 재면 번진 가장자리만 세어 5.7px, 진짜 띠는 14px). 칸 크기 상한은 <see cref="MaxCell"/>.
    /// </summary>
    public ScaleEstimate EstimatedScale(int frame, double jitter, ScaleSource source, double darkness)
    {
        jitter = PixelateRanges.Jitter.Clamp(jitter);
        darkness = PaletteSettings.MeasureDarkness(darkness);
        return _scales.Get((frame, jitter, source, darkness), key =>
        {
            if (key.Frame < 0)
                return ContentBounds.IsEmpty ? default : GridDetector.EstimateScale(Cleaned, null, -1, ContentBounds, key.Jitter, key.Source, key.Darkness, BlockEdges(-1), MaxCell(-1));
            return GridDetector.EstimateScale(Cleaned, Split.Labels, key.Frame, Split.Frames[key.Frame].Bounds, key.Jitter, key.Source, key.Darkness, BlockEdges(key.Frame), MaxCell(key.Frame));
        });
    }

    /// <summary>
    /// 자동 칸 크기 상한(원본 px, <see cref="GridDetector.MaxCellFor"/>): 프레임 하나면 그 스프라이트 범위의 짧은 변 / <see cref="GridDetector.MinSpriteCells"/>,
    /// −1(그림 전체)이면 프레임마다 잰 상한의 중앙값 — 여러 프레임을 한 범위로 재면 프레임 간격이 칸처럼 보이므로 프레임 범위로 정한다(작은 조각 프레임 하나에 끌려가지 않게 중앙값).
    /// 프레임이 없으면 0.
    /// </summary>
    public double MaxCell(int frame)
    {
        var frames = Split.Frames;
        if (frames.Count == 0) return 0;
        if (frame >= 0) return GridDetector.MaxCellFor(frames[frame].Bounds);
        var caps = frames.Select(f => GridDetector.MaxCellFor(f.Bounds)).Order().ToList();
        return caps[caps.Count / 2];
    }

    private int[]? _framePixels;

    /// <summary>프레임마다 배경을 지운 원본의 그림 픽셀 수(기억해 둠) — 결과가 그림을 얼마나 덮는지(<see cref="Pixelator.CheckFailure"/>).</summary>
    public IReadOnlyList<int> FramePixels
    {
        get
        {
            if (_framePixels is { } done) return done;
            var counts = new int[Split.Frames.Count];
            var labels = Split.Labels;
            var px = Cleaned.Pixels;
            for (int i = 0; i < px.Length; i++)
                if (labels[i] >= 0 && labels[i] < counts.Length && px[i].A != 0) counts[labels[i]]++;
            return _framePixels = counts;
        }
    }

    /// <summary>
    /// 프레임 하나의 원본 그림: 배경을 지운 원본을 그 프레임 범위(<see cref="FrameRegion.Bounds"/>)로 자르고 그 프레임 픽셀(<see cref="FrameSplit.Labels"/>)만 남긴 것 —
    /// 범위 안의 버린 잡티·이웃 프레임 픽셀은 투명. 결과와 나란히 보이는 같은 프레임 원본(새 그림, 왼쪽 위 = 범위 왼쪽 위).
    /// </summary>
    public PixelImage FrameImage(int frame)
    {
        var b = Split.Frames[frame].Bounds;
        var img = new PixelImage(b.Width, b.Height);
        var labels = Split.Labels;
        var px = Cleaned.Pixels;
        int w = Cleaned.Width;
        for (int y = b.Top; y < b.Bottom; y++)
            for (int x = b.Left; x < b.Right; x++)
                if (labels[y * w + x] == frame) img[x - b.Left, y - b.Top] = px[y * w + x];
        return img;
    }

    public static PixelateSource Prepare(PixelImage image, PixelateSettings s)
    {
        var bg = BackgroundRemoval.Run(image, s.Background);
        if (s.Background.KeepBackground && bg.Color is { } color)
        {
            // 배경 남기기: 배경을 배경색 한 색으로 고르게 하고 그림 전체를 한 프레임으로.
            var all = new bool[bg.Foreground.Length];
            Array.Fill(all, true);
            var flat = BackgroundRemoval.Flatten(image, bg.Foreground, color);
            return new PixelateSource(image, flat, bg with { Foreground = all }, FrameSplitter.Run(all, image.Width, image.Height, s.Frames with { Mode = FrameSplitMode.Single }), s.Background, s.Frames);
        }
        var cleaned = BackgroundRemoval.Apply(image, bg.Foreground);
        var split = FrameSplitter.Run(bg.Foreground, image.Width, image.Height, s.Frames);
        return new PixelateSource(image, cleaned, bg, split, s.Background, s.Frames);
    }

    /// <summary>같은 원본을 <paramref name="s"/>로 다시 준비한다(<see cref="Prepare"/>) — 외곽선 고침(<see cref="OutlineEdits"/> — 원본 좌표)은 그대로 넘긴다.</summary>
    public PixelateSource Reprepare(PixelateSettings s)
    {
        var again = Prepare(Original, s);
        again.OutlineEdits = OutlineEdits;
        return again;
    }

    /// <summary>
    /// 배경 지운 결과는 그대로 두고 프레임만 <paramref name="frames"/>로 다시 나눈 준비 결과(뽑아서 최적화 — <see cref="PixelateOptimizeOptions.SampleFrames"/>).
    /// 배경 남기기(한 장)면 다시 나눌 것이 없으므로 쓰지 않는다. 외곽선 고침(<see cref="OutlineEdits"/> — 원본 좌표)은 그대로 넘긴다.
    /// </summary>
    public PixelateSource WithFrames(FrameSettings frames)
        => new(Original, Cleaned, Background, FrameSplitter.Run(Background.Foreground, Original.Width, Original.Height, frames), BackgroundSettings, frames)
        {
            OutlineEdits = OutlineEdits,
        };

    /// <summary>이 준비 결과를 <paramref name="s"/>에도 쓸 수 있는지(배경·나누기 설정이 같음 — 맞추기·캔버스는 상관없음).</summary>
    public bool Matches(PixelateSettings s)
        => BackgroundSettings == s.Background && SplitKey(FrameSettings) == SplitKey(s.Frames);

    /// <summary>
    /// <paramref name="image"/>를 <paramref name="s"/>로 준비한 결과의 열쇠(원본은 참조로, 배경·나누기 설정은 <see cref="Matches"/>와 같은 기준 — 열쇠가 같으면 같은 준비 결과를 쓴다).
    /// </summary>
    public static (PixelImage Image, BackgroundSettings Background, FrameSettings Frames) KeyFor(PixelImage image, PixelateSettings s)
        => (image, s.Background, SplitKey(s.Frames));

    private static FrameSettings SplitKey(FrameSettings f) => f with { Align = FrameAlign.BottomCenter, CommonCanvas = true };
}

/// <summary>
/// 결과 프레임 하나가 원본 어디서 왔는지: 칸 경계(원본 px)와 캔버스에서 칸 (0,0)의 위치, 원본 범위. <see cref="Local"/> = 칸 경계 지역 보정(없으면 곧은 격자 —
/// 칸 사각형·원본 자리 → 칸은 <see cref="Layout"/>).
/// </summary>
public sealed record PixelateFrameMap(int[] XCuts, int[] YCuts, int OffsetX, int OffsetY, Rectangle SourceBounds)
{
    public LocalCuts? Local { get; init; }

    /// <summary>칸 배치(지역 보정 포함).</summary>
    public CellLayout Layout() => new(XCuts, YCuts, Local);
}

/// <summary>
/// 점수에 쓰는 측정값. <see cref="ColorShift"/> = 넓게 쓰인 원본 색(불투명 픽셀의 <see cref="Pixelator.MajorColorShare"/> 이상인 OKLab 묶음)마다
/// 원본 평균 색과 그 자리 결과 평균 색의 OKLab 거리 중 가장 큰 값(신발 갈색이 금색 쪽으로 밀리는 것처럼 큰 면의 색이 통째로 바뀐 정도).
/// <see cref="BlockRepetition"/> = 결과가 아직 k배 확대 그림인 정도(칸이 진짜 칸보다 작음 — <see cref="Pixelator.CellRepetition"/>, 0~1).
/// </summary>
public sealed record PixelateMetrics(
    double Fidelity,
    int Orphans,
    int OpaquePixels,
    double OutlineGaps,
    int Colors,
    double Consistency,
    double GridConfidence,
    double OutlineThin = 1,
    double ColorShift = 0,
    double BlockRepetition = 0,
    double LineRegularity = 1);

/// <summary>
/// 실패한 결과(칸 크기 감지가 잘못됨 — <see cref="Pixelator.CheckFailure"/>): 점수 0(<see cref="PixelateScoring.Score"/>), 후보·최적화가 스스로 고르지 않고,
/// AI 그리기는 문서에 넣지 않는다.
/// </summary>
public enum PixelateFailure
{
    None,
    /// <summary>결과가 모두 투명.</summary>
    Empty,
    /// <summary>결과가 원본 그림의 일부만 덮음(<see cref="Pixelator.MinCoverage"/> 미만).</summary>
    NearlyEmpty,
    /// <summary>쓴 색이 한 가지(실루엣 덩어리).</summary>
    OneColor,
    /// <summary>모든 프레임이 <see cref="Pixelator.MinResultSide"/>×<see cref="Pixelator.MinResultSide"/>보다 작음.</summary>
    TooSmall,
}

/// <summary>정리 결과: 프레임(캔버스 크기 그림), 쓴 색, 격자, 측정값.</summary>
public sealed class PixelateResult
{
    public required PixelateSettings Settings { get; init; }
    /// <summary>결과 프레임(색 빼기까지 한 것).</summary>
    public required IReadOnlyList<PixelImage> Frames { get; init; }
    /// <summary>고정 색·색 빼기 전 결과 프레임(둘 다 없으면 <see cref="Frames"/>와 같은 목록) — 둘을 바꿀 때 다시 돌리지 않고 여기서 다시 고친다(<see cref="Pixelator.WithPaletteEdits"/>).</summary>
    public required IReadOnlyList<PixelImage> BaseFrames { get; init; }
    /// <summary>
    /// 결과 픽셀 자리의 원본 칸 색(팔레트 전, <see cref="Pixelator.CellColor"/>와 같은 색): <see cref="Frames"/>와 같은 크기·배치, 칸이 없거나 투명한 자리는 투명.
    /// 크게 보기의 원본 칸 표시가 쓴다.
    /// </summary>
    public required IReadOnlyList<PixelImage> SourceColors { get; init; }
    /// <summary>
    /// 고정 색·색 빼기가 견주는 색: <see cref="SourceColors"/>와 같되 팔레트 뒤 정리가 바꾼 픽셀은 정리한 색(<see cref="Pixelator.PaletteEditSources"/>).
    /// 고정 색은 이 색이 지금 색보다 고정 색에 더 가까운 픽셀만, 색 빼기는 뺀 픽셀을 이 색에 가장 가까운 남은 색으로 바꾼다.
    /// </summary>
    public required IReadOnlyList<PixelImage> PaletteEditSources { get; init; }
    public required IReadOnlyList<PixelateFrameMap> Maps { get; init; }
    /// <summary>결과에 쓰인 색(밝기 순).</summary>
    public required IReadOnlyList<Color32> Palette { get; init; }
    /// <summary>쓴 평균 칸 크기(원본 px).</summary>
    public required double Scale { get; init; }
    /// <summary>분석으로 찾은 칸 크기(수동이면 고른 값).</summary>
    public required double DetectedScale { get; init; }
    public required (double X, double Y) Offset { get; init; }
    /// <summary>자동 색 수였으면 고른 수(고정 색 포함), 아니면 설정 값.</summary>
    public required int ResolvedColors { get; init; }
    /// <summary>측정값 — 색 빼기 전 결과(<see cref="BaseFrames"/>)로 잰다: 점수·후보 순위가 색 빼기에 흔들리지 않는다.</summary>
    public required PixelateMetrics Metrics { get; init; }
    /// <summary>
    /// 색 빼기 전 색: <see cref="Frames"/>와 같은 크기·배치로, 색 빼기(<see cref="PaletteSettings.ExcludedColors"/>)가 바꾼 픽셀에 원래(뺀) 색, 나머지는 투명.
    /// 바뀐 픽셀이 없으면 빈 목록.
    /// </summary>
    public IReadOnlyList<PixelImage> ExcludedFrames { get; init; } = [];
    /// <summary>실패한 결과인지와 까닭(색 빼기 전 결과로 정함 — <see cref="Pixelator.CheckFailure"/>).</summary>
    public PixelateFailure Failure { get; init; }
    public bool Failed => Failure != PixelateFailure.None;
    /// <summary>처음 자동 칸 크기의 결과가 실패해 다른 어림으로 다시 돌린 결과면 그 처음 칸 크기(원본 px), 아니면 0.</summary>
    public double RetriedFrom { get; init; }
    /// <summary>판정 과정을 적으며 돌린 결과(<see cref="Pixelator.TracePixel"/>)면 그 픽셀의 단계별 색, 아니면 null.</summary>
    internal PixelTrace? Trace { get; init; }

    /// <summary>가장 큰 프레임 크기(같은 캔버스면 모두 이 크기).</summary>
    public Size Size => Frames.Count == 0 ? Size.Empty : new Size(Frames.Max(f => f.Width), Frames.Max(f => f.Height));

    /// <summary>모두 같은 크기로(작은 프레임은 맞추기 기준대로 놓음). 이미 같으면 그대로.</summary>
    public IReadOnlyList<PixelImage> CommonFrames() => Common(Frames);

    /// <summary><see cref="ExcludedFrames"/>를 <see cref="CommonFrames"/>와 같은 자리로(없으면 빈 목록).</summary>
    public IReadOnlyList<PixelImage> CommonExcludedFrames() => Common(ExcludedFrames);

    private IReadOnlyList<PixelImage> Common(IReadOnlyList<PixelImage> frames)
    {
        var size = Size;
        if (frames.All(f => f.Size == size)) return frames;
        var anchor = Settings.Frames.Align == FrameAlign.Center ? Anchor.Center : Anchor.BottomCenter;
        return frames.Select(f => f.Size == size ? f : f.ResizeCanvas(size.Width, size.Height, anchor)).ToList();
    }
}

/// <summary>
/// AI 그림 픽셀로 정리 — 배경 지우기 → 프레임 나누기 → 격자 찾기 → 칸마다 색 고르기 → 팔레트 → 정리 → 프레임 맞추기·떨림 줄이기.
/// </summary>
public static class Pixelator
{
    public static PixelateResult Run(PixelImage image, PixelateSettings s, CancellationToken ct = default)
        => Run(PixelateSource.Prepare(image, s), s, ct);

    public static PixelateResult Run(PixelateSource src, PixelateSettings s, CancellationToken ct = default) => Run(src, s, null, null, ct);

    /// <summary>
    /// 결과가 실패하면(<see cref="CheckFailure"/> — 칸 크기 감지가 잘못됨) 자동 격자는 다른 어림(<see cref="RetryEstimates"/>)으로 차례로 다시 돌려 처음 실패하지 않은 결과를
    /// 쓴다(<see cref="PixelateResult.RetriedFrom"/>). 모두 실패하면 처음 결과(실패 표시 그대로).
    /// </summary>
    /// <param name="scoreMetric">'주요 색 변화'와 칸끼리 '원본과 닮음' 측정에 쓸 색 거리(null = 이 설정의 <see cref="PaletteSettings.ColorDistance"/>) — 자동 최적화는
    /// 시작 설정의 거리로 모든 시도를 재서, 색 거리를 바꿔 본 시도가 자기 자로 잰 점수로 이기지 않게 한다.</param>
    /// <param name="judge">'원본과 닮음' 색 차이 판정(null = <see cref="FidelityJudge.Default"/>).</param>
    /// <param name="trace">판정 과정을 적을 픽셀(<see cref="TracePixel"/>), 보통은 null.</param>
    internal static PixelateResult Run(PixelateSource src, PixelateSettings s, ColorMetric? scoreMetric, FidelityJudge? judge, CancellationToken ct,
        PixelTraceTarget? trace = null)
    {
        var first = RunOnce(src, s, scoreMetric, judge, null, 0, ct, trace);
        return first.Failed ? Retry(src, s, scoreMetric, judge, first, ct, trace) : first;
    }

    /// <summary>
    /// 결과 <paramref name="r"/>의 픽셀 (<paramref name="x"/>, <paramref name="y"/>)(프레임 <paramref name="frame"/>의 캔버스 좌표)이 단계마다 어떤 색이었는지:
    /// 같은 준비 결과(<paramref name="src"/>)·설정으로 다시 돌리며(같은 입력이면 같은 결과) 그 픽셀만 적는다. 칸 밖·투명 픽셀이거나, 다시 돌린 결과 색이
    /// <paramref name="r"/>와 다르면(준비 결과가 그 결과의 것이 아님) null.
    /// </summary>
    public static PixelTrace? TracePixel(PixelateSource src, PixelateResult r, int frame, int x, int y, CancellationToken ct = default)
    {
        if (frame < 0 || frame >= r.Frames.Count || frame >= r.Maps.Count || !r.Frames[frame].Contains(x, y)) return null;
        var shown = r.Frames[frame][x, y];
        if (shown.A == 0) return null;
        var map = r.Maps[frame];
        var again = Run(src, r.Settings, null, null, ct, new PixelTraceTarget(frame, x - map.OffsetX, y - map.OffsetY));
        return again.Trace is { } t && t.X == x && t.Y == y && t.Final == shown ? t : null;
    }

    /// <summary>다시 돌려 볼 어림 수 상한(실패한 결과에서만).</summary>
    private const int MaxRetries = 4;

    /// <summary>실패한 결과 <paramref name="failed"/>를 다른 어림으로 다시 돌린다(자동 격자·배율 크기 아님일 때만 — 아니면 그대로).</summary>
    internal static PixelateResult Retry(PixelateSource src, PixelateSettings s, ColorMetric? scoreMetric, FidelityJudge? judge, PixelateResult failed, CancellationToken ct,
        PixelTraceTarget? trace = null)
    {
        if (s.Grid.Mode != GridMode.Auto || s.Size.Mode == OutputSizeMode.ScaleFactor || src.Split.Frames.Count == 0) return failed;
        foreach (var est in RetryEstimates(src, s, failed.DetectedScale))
        {
            ct.ThrowIfCancellationRequested();
            var r = RunOnce(src, s, scoreMetric, judge, est, failed.DetectedScale, ct, trace);
            if (!r.Failed) return r;
        }
        return failed;
    }

    /// <summary>
    /// 실패한 칸 크기 <paramref name="from"/> 다음으로 해 볼 어림(최대 <see cref="MaxRetries"/>개): 그림 전체 어림의 세 방식 값(외곽선 두께·덩어리 경계·색 경계 —
    /// 경계 일치가 높은 순, 덩어리 경계 값이면 경계열도 뚜렷한 경계로), 그다음 실패한 크기의 ½·⅓. 칸 크기 상한(<see cref="PixelateSource.MaxCell"/>)을 넘거나
    /// 1px 아래거나 이미 해 본 크기(±5%)는 뺀다.
    /// </summary>
    internal static List<ScaleEstimate> RetryEstimates(PixelateSource src, PixelateSettings s, double from)
    {
        var e = src.EstimatedScale(-1, s.Grid.Jitter, ScaleSourceFor(s), s.Palette.OutlineDarkness);
        double cap = src.MaxCell(-1);
        var list = new List<ScaleEstimate>();
        void Add(double v, ScaleSource used, bool exact)
        {
            if (v < 1 || v > cap || (from > 0 && Math.Abs(v / from - 1) <= 0.05) || list.Any(x => Math.Abs(x.Scale / v - 1) <= 0.05)) return;
            list.Add(e with { Scale = v, Used = used, Exact = exact, ClearBlocks = false, ThinOutline = false });
        }
        (double Value, ScaleSource Used, double Match)[] sources = [(e.Outline, ScaleSource.Outline, e.OutlineMatch), (e.Blocks, ScaleSource.EdgeLines, e.BlocksMatch), (e.Edges, ScaleSource.ColorEdges, e.EdgesMatch)];
        foreach (var o in sources.OrderByDescending(o => o.Match)) Add(o.Value, o.Used, false);
        if (from > 0)
            foreach (int k in new[] { 2, 3 }) Add(from / k, e.Used, e.Exact);
        return list.Count > MaxRetries ? list.GetRange(0, MaxRetries) : list;
    }

    /// <summary>
    /// 결과가 원본 그림을 이 비율보다 덜 덮으면(결과 불투명 픽셀 수 ÷ 프레임마다 원본 그림 픽셀 수 / 칸 넓이의 합) 실패(<see cref="PixelateFailure.NearlyEmpty"/>).
    /// 맞는 칸 크기면 0.8~1.1(가는 머리카락처럼 칸의 일부만 덮는 곳이 빠지는 만큼 작음) — 칸이 프레임만 하면 칸마다 그림이 알파 문턱에 못 미쳐 거의 0.
    /// 캔버스 넓이에 대한 비율이 아닌 까닭: 고정 크기·원래 위치 유지 캔버스는 사용자가 정한 크기라 작은 스프라이트도 정상이다.
    /// </summary>
    public const double MinCoverage = 0.25;

    /// <summary>
    /// 모든 결과 프레임의 불투명 범위가 가로·세로 모두 이보다 작으면 실패(<see cref="PixelateFailure.TooSmall"/>) — 그런 결과는 칸이 프레임 간격·덩어리 크기로 잡힌 것.
    /// 큰 덩어리 시험 그림(8×6칸)은 긴 변이 8이라 통과한다.
    /// </summary>
    public const int MinResultSide = 8;

    /// <summary>
    /// 실패한 결과인지(<see cref="PixelateFailure"/>): 불투명 픽셀이 없음, 원본 그림을 <see cref="MinCoverage"/>보다 덜 덮음(<paramref name="scales"/> = 프레임마다 평균 칸 크기),
    /// 쓴 색이 한 가지 이하(<paramref name="colors"/>), 모든 프레임이 <see cref="MinResultSide"/>×<see cref="MinResultSide"/>보다 작음 — 이 순서로 처음 맞는 까닭.
    /// 점수 항목은 결과에 있는 픽셀로만 재므로(외톨이·외곽선·색 바뀜·블록 반복도는 픽셀이 없으면 나쁠 것도 없음) 빈 결과도 충실도 하나만 나빠 점수가 60점대로 나온다 —
    /// 그래서 점수가 아니라 이 검사로 거른다(<see cref="PixelateScoring.Score"/>는 실패한 결과를 0점으로).
    /// </summary>
    public static PixelateFailure CheckFailure(PixelateSource src, IReadOnlyList<PixelImage> frames, IReadOnlyList<double> scales, int colors)
    {
        long opaque = 0;
        bool big = false;
        foreach (var f in frames)
        {
            foreach (var c in f.Pixels) if (c.A != 0) opaque++;
            var b = f.GetOpaqueBounds();
            if (Math.Max(b.Width, b.Height) >= MinResultSide) big = true;
        }
        if (opaque == 0) return PixelateFailure.Empty;
        double expected = 0;
        var pixels = src.FramePixels;
        for (int f = 0; f < frames.Count && f < pixels.Count && f < scales.Count; f++)
            if (scales[f] > 0) expected += pixels[f] / (scales[f] * scales[f]);
        if (expected > 0 && opaque < expected * MinCoverage) return PixelateFailure.NearlyEmpty;
        if (colors <= 1) return PixelateFailure.OneColor;
        return big ? PixelateFailure.None : PixelateFailure.TooSmall;
    }

    /// <param name="forced">자동 칸 크기 대신 쓸 어림(다시 돌릴 때 — <see cref="Retry"/>), null이면 보통대로.</param>
    /// <param name="retriedFrom">다시 돌린 결과면 처음 칸 크기(<see cref="PixelateResult.RetriedFrom"/>).</param>
    /// <param name="trace">판정 과정을 적을 픽셀(<see cref="TracePixel"/> — 결과의 <see cref="PixelateResult.Trace"/>), 보통은 null.</param>
    internal static PixelateResult RunOnce(PixelateSource src, PixelateSettings s, ColorMetric? scoreMetric, FidelityJudge? judge, ScaleEstimate? forced, double retriedFrom,
        CancellationToken ct, PixelTraceTarget? trace = null)
    {
        var rec = trace is { } target && target.Frame >= 0 && target.Frame < src.Split.Frames.Count ? new PixelTraceRecorder(target) : null;
        var split = src.Split;
        int nf = split.Frames.Count;
        var grids = FitGrids(src, s, forced, ct);
        ct.ThrowIfCancellationRequested();

        // 1) 칸마다 색(지역 보정이면 띠마다 다시 고른 칸 경계 안에서).
        var cells = new PixelImage[nf];
        var layouts = new CellLayout[nf];
        for (int f = 0; f < nf; f++)
        {
            var b = split.Frames[f].Bounds;
            var xc = Margin(Slice(grids[f].XCuts, b.Left, b.Right));
            var yc = Margin(Slice(grids[f].YCuts, b.Top, b.Bottom));
            var local = s.Grid.LocalCorrection ? LocalGrid.Correct(src.BlockEdges(f), xc, yc, s.Grid.LocalShift, s.Grid.LocalBand, s.Grid.LocalMinCell) : null;
            layouts[f] = new CellLayout(xc, yc, local);
            if (local is not null)
                grids[f] = grids[f] with { Confidence = LocalGrid.Confidence(src.EdgeSums(f), layouts[f]) };
            cells[f] = Downsample(src, f, layouts[f], s.Downsample);
            if (rec is not null && f == rec.Target.Frame) rec.Cells(PixelTraceStep.Cell, cells[f]);
            ct.ThrowIfCancellationRequested();
        }
        // 팔레트 전 칸 색(고정 색·색 빼기의 원본 칸 색 — PixelateResult.SourceColors).
        var raw = cells.Select(c => c.Clone()).ToArray();

        // 2) 팔레트.
        int resolved = ApplyPalette(cells, s.Palette, rec, ct);
        // 정리 전 팔레트 색: 정리가 바꾼 픽셀을 알아 고정 색·색 빼기가 되돌리지 않게(PixelateResult.PaletteEditSources).
        var paletted = cells.Select(c => c.Clone()).ToArray();
        ct.ThrowIfCancellationRequested();

        // 3) 정리. 원본 외곽선을 따르면(CleanupSettings.SourceOutline) 칸마다 원본 외곽선인지 — 외곽선 1px로 얇게는 그런 칸만 벗긴다.
        var outline = OutlineColor(cells, s.Palette.OutlineDarkness);
        double measureDark = PaletteSettings.MeasureDarkness(s.Palette.OutlineDarkness);
        bool[][]? sourceCells = null;
        if (s.Cleanup.SourceOutline)
        {
            var sourceOutline = src.Outline();
            sourceCells = new bool[nf][];
            for (int f = 0; f < nf; f++) sourceCells[f] = SourceOutline.Cells(sourceOutline, src, f, layouts[f], s.Downsample);
        }
        for (int f = 0; f < nf; f++)
        {
            var img = cells[f];
            bool traced = rec is not null && f == rec.Target.Frame;
            if (s.Palette.SnapOutline)
            {
                SnapDark(img, outline, s.Palette.OutlineDarkness);
                if (traced) rec!.Cells(PixelTraceStep.SnapOutline, img);
            }
            if (s.Cleanup.OutlineFit == OutlineFit.Vector)
            {
                VectorOutline.Apply(img, src.VectorTrace(f, s.Palette.OutlineDarkness), split.Frames[f].Bounds, src.Cleaned.Width,
                    layouts[f], outline, s.Palette.OutlineDarkness, s.Cleanup);
                if (traced) rec!.Cells(PixelTraceStep.VectorOutline, img);
            }
            PixelCleanup.Run(img, s.Cleanup, outline, s.Palette.OutlineDarkness, traced ? step => rec!.Cells(step, img) : null, sourceCells?[f]);
            ct.ThrowIfCancellationRequested();
        }
        ct.ThrowIfCancellationRequested();

        // 4) 캔버스에 놓기. 원본 칸 색도 결과와 같은 자리로(칸 (c, r) → 캔버스 (c + OffsetX, r + OffsetY)).
        var (frames, maps) = Arrange(src, s, cells, layouts, grids);
        var sourceColors = new List<PixelImage>(nf);
        var palettedFrames = new List<PixelImage>(nf);
        for (int f = 0; f < nf; f++)
        {
            var canvas = new PixelImage(frames[f].Width, frames[f].Height);
            canvas.Blit(raw[f], maps[f].OffsetX, maps[f].OffsetY);
            sourceColors.Add(canvas);
            var before = new PixelImage(frames[f].Width, frames[f].Height);
            before.Blit(paletted[f], maps[f].OffsetX, maps[f].OffsetY);
            palettedFrames.Add(before);
        }
        if (s.Consistency.TemporalMajority) PixelCleanup.TemporalMajority(frames, s.Consistency.MaxContrast);
        var editSources = PaletteEditSources(frames, palettedFrames, sourceColors);
        PixelTrace? pixelTrace = null;
        if (rec is not null)
        {
            var t = rec.Target;
            int tx = t.Column + maps[t.Frame].OffsetX, ty = t.Row + maps[t.Frame].OffsetY;
            if (s.Consistency.TemporalMajority) rec.Add(PixelTraceStep.Temporal, frames[t.Frame].Get(tx, ty));
            pixelTrace = rec.Build(tx, ty);
        }

        var palette = UsedColors(frames);
        double scale = grids.Length == 0 ? 0 : grids.Average(g => g.Scale);
        // 외곽선 1px 점수: 맞춘(캔버스에 놓고 떨림까지 줄인) 마지막 결과 픽셀에서, 외곽선 밝기를 낮춰도 검은 외곽선은 세도록(PaletteSettings.MeasureDarkness).
        // 원본 외곽선을 따르면 두꺼움도 원본 외곽선 칸만 센다(넓은 검은 면을 벗겨야 점수가 오르지 않게 — 얇게와 같은 기준).
        int outlineEdge = 0, outlineThick = 0, lineRuns = 0, irregularRuns = 0;
        for (int f = 0; f < nf; f++)
        {
            var peelable = sourceCells is null ? null
                : SourceOutline.ToCanvas(sourceCells[f], layouts[f].Columns, layouts[f].Rows, frames[f], maps[f].OffsetX, maps[f].OffsetY);
            var (edge, thick, runs, irregular) = PixelCleanup.OutlineQuality(frames[f], measureDark, peelable);
            outlineEdge += edge;
            outlineThick += thick;
            lineRuns += runs;
            irregularRuns += irregular;
        }
        var metrics = Measure(src, frames, maps, grids, s.Palette.OutlineDarkness, palette.Count, scoreMetric ?? ColorMetric.For(s.Palette), judge ?? FidelityJudge.Default, ct)
            with
            {
                OutlineThin = outlineEdge == 0 ? 1 : 1 - outlineThick / (double)outlineEdge,
                LineRegularity = lineRuns == 0 ? 1 : 1 - irregularRuns / (double)lineRuns,
            };
        var result = new PixelateResult
        {
            Settings = s,
            Frames = frames,
            BaseFrames = frames,
            SourceColors = sourceColors,
            PaletteEditSources = editSources,
            Maps = maps,
            Palette = palette,
            Scale = scale,
            DetectedScale = grids.Length == 0 ? 0 : grids.Average(g => g.DetectedScale),
            Offset = grids.Length == 0 ? (0, 0) : grids[0].Offset,
            ResolvedColors = resolved,
            Metrics = metrics,
            Failure = CheckFailure(src, frames, [.. grids.Select(g => g.Scale)], palette.Count),
            RetriedFrom = retriedFrom,
            Trace = pixelTrace,
        };
        // 5) 고정 색·색 빼기 — 다 만든 결과의 뒤처리(팔레트를 다시 만들지 않음, 다른 픽셀·색은 그대로).
        return s.Palette.PinnedColors.Count == 0 && s.Palette.ExcludedColors.Count == 0
            ? result
            : WithPaletteEdits(result, s.Palette.PinnedColors, s.Palette.ExcludedColors);
    }

    /// <summary>
    /// 고정 색·색 빼기가 견줄 색(<see cref="PixelateResult.PaletteEditSources"/>): 원본 칸 색, 다만 팔레트 뒤 정리(외곽선 맞추기·얇게·하나로·외톨이·구멍·L자·
    /// 프레임 떨림 줄이기)가 팔레트 색에서 바꾼 픽셀은 그 정리한 색. 원본 칸 색으로 견주면 정리가 일부러 바꾼 픽셀(예: 겹 외곽선을 벗겨 안쪽 밝은 색으로 바꾼
    /// 자리)이 원본 칸 색(어두운 외곽선)에 더 가까운 고정 색으로 다시 바뀐다.
    /// </summary>
    private static List<PixelImage> PaletteEditSources(IReadOnlyList<PixelImage> frames, IReadOnlyList<PixelImage> paletted, IReadOnlyList<PixelImage> sources)
    {
        var result = new List<PixelImage>(frames.Count);
        for (int f = 0; f < frames.Count; f++)
        {
            var img = sources[f].Clone();
            var px = img.Pixels;
            var now = frames[f].Pixels;
            var before = paletted[f].Pixels;
            for (int i = 0; i < px.Length; i++)
                if (now[i] != before[i]) px[i] = now[i];
            result.Add(img);
        }
        return result;
    }

    /// <summary>
    /// 고정 색·색 빼기만 바꾼 결과: 다시 돌리지 않고 뒤처리 전 결과(<see cref="PixelateResult.BaseFrames"/>)에 고정 색을 더한 뒤(<see cref="PaletteEdits.AddPins"/> —
    /// 원본 칸 색이 지금 색보다 고정 색에 더 가까운 픽셀만 그 고정 색으로) <paramref name="excluded"/>를 뺀다(<see cref="PaletteEdits.Apply"/> — 뺀 색 픽셀만
    /// 원본 칸 색에 가장 가까운 남은 색으로, 고정 색은 빼지 않음). 측정값·격자·칸 대응은 그대로, 설정의 두 목록만 바뀐다. 둘 다 비면 뒤처리 전 결과 그대로.
    /// </summary>
    public static PixelateResult WithPaletteEdits(PixelateResult r, IReadOnlyList<string> pinned, IReadOnlyList<string> excluded)
    {
        var settings = r.Settings with { Palette = r.Settings.Palette with { PinnedColors = pinned, ExcludedColors = excluded } };
        IReadOnlyList<PixelImage> frames = r.BaseFrames;
        IReadOnlyList<PixelImage> excludedFrames = [];
        // 판정 과정: 뒤처리 전 단계 그대로에 고정 색·색 빼기가 바꾼 색만 더한다.
        var trace = r.Trace;
        var traceSteps = trace?.Steps.Where(e => e.Step is not (PixelTraceStep.Pinned or PixelTraceStep.Excluded)).ToList();
        void Note(PixelTraceStep step, IReadOnlyList<PixelImage> images)
        {
            if (trace is null || traceSteps is null || trace.Frame >= images.Count) return;
            var c = images[trace.Frame].Get(trace.X, trace.Y);
            if (traceSteps.Count == 0 || traceSteps[^1].Color != c) traceSteps.Add(new PixelTraceEntry(step, c));
        }
        if (pinned.Count > 0 || excluded.Count > 0)
        {
            var metric = ColorMetric.For(settings.Palette);
            var copy = r.BaseFrames.Select(f => f.Clone()).ToList();
            int changed = PaletteEdits.AddPins(copy, r.PaletteEditSources, pinned, metric);
            Note(PixelTraceStep.Pinned, copy);
            var replaced = new PixelImage?[copy.Count];
            if (PaletteEdits.Apply(copy, r.PaletteEditSources, excluded, pinned, replaced, metric) > 0)
            {
                changed++;
                excludedFrames = replaced.Select((x, i) => x ?? new PixelImage(copy[i].Width, copy[i].Height)).ToList();
            }
            Note(PixelTraceStep.Excluded, copy);
            if (changed > 0) frames = copy;
        }
        return new PixelateResult
        {
            Settings = settings,
            Frames = frames,
            BaseFrames = r.BaseFrames,
            SourceColors = r.SourceColors,
            PaletteEditSources = r.PaletteEditSources,
            Maps = r.Maps,
            Palette = ReferenceEquals(frames, r.Frames) ? r.Palette : UsedColors(frames),
            Scale = r.Scale,
            DetectedScale = r.DetectedScale,
            Offset = r.Offset,
            ResolvedColors = r.ResolvedColors,
            Metrics = r.Metrics,
            ExcludedFrames = excludedFrames,
            Failure = r.Failure,
            RetriedFrom = r.RetriedFrom,
            Trace = trace is null || traceSteps is null ? null : new PixelTrace
            {
                Frame = trace.Frame,
                X = trace.X,
                Y = trace.Y,
                Steps = traceSteps,
                Candidates = trace.Candidates,
                Metric = trace.Metric,
                Dithered = trace.Dithered,
            },
        };
    }

    /// <summary>
    /// 자동 격자가 실제로 쓸 칸 크기 기준: 외곽선 맞추기가 "크기를 줄여서"면 외곽선 두께(외곽선이 1px이 되는 크기 — 같은 칸을 잰 다른 값이 더 잘 맞으면 그 값,
    /// <see cref="GridDetector.EstimateScale"/>), 아니면(외곽선만 얇게·벡터로 다시 그리기·맞추지 않음) 격자 설정.
    /// </summary>
    public static ScaleSource ScaleSourceFor(PixelateSettings s)
        => s.Cleanup.OutlineFit == OutlineFit.Shrink ? ScaleSource.Outline : s.Grid.Source;

    /// <summary>그림 전체의 격자(프레임마다 찾기여도 전체 기준) — 대화상자에 찾은 값을 보일 때. <paramref name="darkness"/>는 외곽선으로 볼 밝기.</summary>
    public static GridFit DetectGrid(PixelateSource src, PixelGridSettings g, double darkness)
    {
        var bounds = src.ContentBounds.IsEmpty ? src.Cleaned.Bounds : src.ContentBounds;
        var est = g.Mode == GridMode.Auto ? src.EstimatedScale(-1, g.Jitter, g.Source, darkness) : default;
        return GridDetector.Fit(src.ProfileX, src.ProfileY, bounds, g, est, est.BlockCuts ? src.BlockEdges(-1) : null);
    }

    /// <param name="estimate">자동 격자에서 프레임마다·그림 전체 어림 대신 쓸 어림(<see cref="Retry"/>), null이면 보통대로.</param>
    private static GridFit[] FitGrids(PixelateSource src, PixelateSettings s, ScaleEstimate? estimate, CancellationToken ct)
    {
        var split = src.Split;
        int nf = split.Frames.Count;
        var result = new GridFit[nf];
        if (nf == 0) return result;
        var size = s.Size;
        double forced = 0;
        if (size.Mode == OutputSizeMode.ScaleFactor) forced = 1 / PixelateRanges.Factor.Clamp(size.Factor);
        // 단일 프레임은 기존 그림 전체 격자를 유지한다. 여러 프레임은 배율이 같아도
        // 각각의 경계 세기에서 시작 위치와 칸 경계를 찾는다.
        if (nf == 1)
        {
            var bounds = src.ContentBounds;
            result[0] = forced > 0
                ? new GridFit(GridDetector.UniformCuts(bounds.Left, bounds.Right, forced, 0), GridDetector.UniformCuts(bounds.Top, bounds.Bottom, forced, 0), forced, forced, 0)
                : estimate is { } e && s.Grid.Mode == GridMode.Auto
                    ? GridDetector.Fit(src.ProfileX, src.ProfileY, bounds, s.Grid, e, e.BlockCuts ? src.BlockEdges(-1) : null)
                    : DetectGrid(src, s.Grid with { Source = ScaleSourceFor(s) }, s.Palette.OutlineDarkness);
            if (forced > 0)
                result[0] = result[0] with { Confidence = 0.5 * (GridDetector.Confidence(src.ProfileX, result[0].XCuts, bounds.Left, bounds.Right) + GridDetector.Confidence(src.ProfileY, result[0].YCuts, bounds.Top, bounds.Bottom)) };
        }
        else
        {
            // 원본이 같은 크기 프레임들이면 자동 칸 크기를 모든 프레임에 하나로(프레임마다 어림한 크기의 중앙값) — 프레임마다 결과 크기가 흔들리지 않게
            if (estimate is null && forced <= 0 && s.Grid.Mode == GridMode.Auto && s.Frames.SourceFrames > 0)
            {
                var all = Enumerable.Range(0, nf).Select(f => src.EstimatedScale(f, s.Grid.Jitter, ScaleSourceFor(s), s.Palette.OutlineDarkness))
                    .Where(e => e.Scale > 0).OrderBy(e => e.Scale).ToList();
                if (all.Count > 0) estimate = all[all.Count / 2];
            }
            for (int f = 0; f < nf; f++)
            {
                ct.ThrowIfCancellationRequested();
                var b = split.Frames[f].Bounds;
                var (ex, ey) = src.FrameProfiles(f);
                if (forced > 0)
                {
                    var xc = GridDetector.FitCuts(ex, b.Left, b.Right, forced, 0);
                    var yc = GridDetector.FitCuts(ey, b.Top, b.Bottom, forced, 0);
                    double conf = 0.5 * (GridDetector.Confidence(ex, xc, b.Left, b.Right) + GridDetector.Confidence(ey, yc, b.Top, b.Bottom));
                    result[f] = new GridFit(xc, yc, forced, forced, conf);
                }
                else
                {
                    var est = s.Grid.Mode == GridMode.Auto ? estimate ?? src.EstimatedScale(f, s.Grid.Jitter, ScaleSourceFor(s), s.Palette.OutlineDarkness) : default;
                    result[f] = GridDetector.Fit(ex, ey, b, s.Grid, est, est.BlockCuts ? src.BlockEdges(f) : null);
                }
            }
        }

        // 고정 크기: 스프라이트가 여백을 뺀 가로×세로 칸에 꼭 맞게 원본을 그 칸 수로 나눈다 — 찾은 칸이 더 크면(결과가 작아 여백만 커짐) 쪼개고,
        // 더 작으면(결과가 넘침) 합친다. 찾은 칸 크기가 목표와 2% 안이면 찾은 경계를 그대로 쓴다(덩어리 경계에 맞춘 선이 더 정확).
        if (size.Mode == OutputSizeMode.FixedSize)
        {
            int pad = Math.Max(0, size.Padding);
            int maxW = split.Frames.Max(f => f.Bounds.Width), maxH = split.Frames.Max(f => f.Bounds.Height);
            double sx = maxW / (double)Math.Max(1, size.Width - 2 * pad);
            double sy = maxH / (double)Math.Max(1, size.Height - 2 * pad);
            if (size.KeepAspect) sx = sy = Math.Max(sx, sy);
            sx = Math.Max(sx, 1);
            sy = Math.Max(sy, 1);
            double current = result.Max(g => g.Scale);
            if (Math.Abs(sx - current) > current * 0.02 || Math.Abs(sy - current) > current * 0.02)
            {
                for (int f = 0; f < nf; f++)
                {
                    ct.ThrowIfCancellationRequested();
                    var b = split.Frames[f].Bounds;
                    var (ex, ey) = src.FrameProfiles(f);
                    var xc = GridDetector.FitCuts(ex, b.Left, b.Right, sx, 0);
                    var yc = GridDetector.FitCuts(ey, b.Top, b.Bottom, sy, 0);
                    double conf = 0.5 * (GridDetector.Confidence(ex, xc, b.Left, b.Right) + GridDetector.Confidence(ey, yc, b.Top, b.Bottom));
                    result[f] = new GridFit(xc, yc, 0.5 * (sx + sy), result[f].DetectedScale, conf);
                }
            }
        }
        return result;
    }

    /// <summary>[lo, hi)를 덮는 경계만(첫 경계 ≤ lo, 끝 경계 ≥ hi).</summary>
    private static int[] Slice(int[] cuts, int lo, int hi)
    {
        int i0 = 0, i1 = cuts.Length - 1;
        for (int i = 0; i < cuts.Length; i++) if (cuts[i] <= lo) i0 = i;
        for (int i = cuts.Length - 1; i >= 0; i--) if (cuts[i] >= hi) i1 = i;
        if (i1 <= i0) return [cuts[0], Math.Max(cuts[0] + 1, cuts[^1])];
        return cuts[i0..(i1 + 1)];
    }

    /// <summary>양쪽에 칸 하나씩 더한 경계(정리가 둘레로 1px 자랄 자리).</summary>
    private static int[] Margin(int[] cuts)
    {
        int first = cuts.Length > 1 ? cuts[1] - cuts[0] : 1, last = cuts.Length > 1 ? cuts[^1] - cuts[^2] : 1;
        var r = new int[cuts.Length + 2];
        r[0] = cuts[0] - Math.Max(1, first);
        Array.Copy(cuts, 0, r, 1, cuts.Length);
        r[^1] = cuts[^1] + Math.Max(1, last);
        return r;
    }

    /// <summary>칸마다 색: 칸 사각형(지역 보정이면 그 칸의 띠 경계 — <see cref="CellLayout.Cell"/>)에서 둘레 <see cref="DownsampleSettings.BorderFraction"/>를 뺀 안쪽 픽셀로.</summary>
    private static PixelImage Downsample(PixelateSource src, int frame, CellLayout layout, DownsampleSettings s)
    {
        var img = new PixelImage(layout.Columns, layout.Rows);
        var sampler = new CellSampler(src, frame, s);
        for (int cy = 0; cy < img.Height; cy++)
            for (int cx = 0; cx < img.Width; cx++)
                img[cx, cy] = sampler.Sample(layout, cx, cy);
        return img;
    }

    /// <summary>
    /// 원본 칸 하나의 대표 색(정리가 그 칸에 고르는 팔레트 전 색 — <see cref="DownsampleSettings"/>의 방식·둘레 비율·알파 문턱·묶는 간격 그대로).
    /// 칸 (<paramref name="column"/>, <paramref name="row"/>)은 <paramref name="layout"/>(결과의 <see cref="PixelateFrameMap.Layout"/>) 기준, 칸 밖이거나 비어 있으면 투명.
    /// </summary>
    public static Color32 CellColor(PixelateSource src, int frame, CellLayout layout, int column, int row, DownsampleSettings s)
        => column < 0 || row < 0 || column >= layout.Columns || row >= layout.Rows || frame < 0 || frame >= src.Split.Frames.Count
            ? Color32.Transparent
            : new CellSampler(src, frame, s).Sample(layout, column, row);

    /// <summary>
    /// 칸 (<paramref name="cx"/>, <paramref name="cy"/>)에서 칸 색을 고르는 안쪽 범위 [Xa, Xb) × [Ya, Yb)(원본 px, 그림 <paramref name="w"/> × <paramref name="h"/> 안으로 자름):
    /// 칸 사각형에서 둘레 <paramref name="border"/>(<see cref="DownsampleSettings.BorderFraction"/>, 맞춘 값)를 뺀 것 — 남는 폭이 1px 미만이면 그 축은 빼지 않는다. 비면 Xa ≥ Xb 또는 Ya ≥ Yb.
    /// </summary>
    internal static (int Xa, int Ya, int Xb, int Yb) SampleArea(CellLayout layout, int cx, int cy, double border, int w, int h)
        => SampleArea(layout.Cell(cx, cy), border, w, h);

    private static (int Xa, int Ya, int Xb, int Yb) SampleArea((int X0, int Y0, int X1, int Y1) cell, double border, int w, int h)
    {
        var (x0, y0, x1, y1) = cell;
        int iy = (int)((y1 - y0) * border);
        if (y1 - y0 - 2 * iy < 1) iy = 0;
        int ix = (int)((x1 - x0) * border);
        if (x1 - x0 - 2 * ix < 1) ix = 0;
        return (Math.Max(0, x0 + ix), Math.Max(0, y0 + iy), Math.Min(w, x1 - ix), Math.Min(h, y1 - iy));
    }

    /// <summary>칸 색 고르기(한 프레임, 설정 값을 한 번만 맞추고 칸 픽셀 목록을 다시 씀).</summary>
    private sealed class CellSampler(PixelateSource src, int frame, DownsampleSettings s)
    {
        private readonly double _border = PixelateRanges.BorderFraction.Clamp(s.BorderFraction);
        private readonly double _alphaMin = PixelateRanges.AlphaThreshold.Clamp(s.AlphaThreshold);
        private readonly int _step = (int)PixelateRanges.SnapStep.Clamp(s.SnapStep);
        private readonly List<Color32> _members = new(256);
        private readonly List<WeightedCluster> _clusters = new(16);
        // 중앙값·최빈값 작업 자리(칸마다 다시 씀).
        private byte[] _channel = new byte[256];
        private readonly Dictionary<int, (int N, int R, int G, int B)> _bins = [];

        private struct WeightedCluster
        {
            public Color32 Seed;
            public long Weight, R, G, B;
            public int Count;
            public bool Center;
        }

        /// <summary>칸 사각형(지역 보정이면 그 칸의 띠 경계)에서 둘레 <see cref="DownsampleSettings.BorderFraction"/>를 뺀 안쪽 픽셀로 고른 색(비면 투명).</summary>
        public Color32 Sample(CellLayout layout, int cx, int cy)
        {
            var cleaned = src.Cleaned;
            int w = cleaned.Width, h = cleaned.Height;
            var labels = src.Split.Labels;
            var px = cleaned.Pixels;
            var (x0, y0, x1, y1) = layout.Cell(cx, cy);
            var (xa, ya, xb, yb) = SampleArea((x0, y0, x1, y1), _border, w, h);
            if (xa >= xb || ya >= yb) return Color32.Transparent;
            var members = _members;
            bool weighted = s.Mode is DownsampleMode.CenterWeighted or DownsampleMode.ClusterWeighted;
            if (!weighted) members.Clear();
            bool clustered = s.Mode == DownsampleMode.ClusterWeighted;
            if (clustered) _clusters.Clear();
            int clusterDistanceSquared = clustered ? Math.Clamp(_step * 2, 24, 48) : 0;
            clusterDistanceSquared *= clusterDistanceSquared;
            long weightSum = 0, red = 0, green = 0, blue = 0;
            int memberCount = 0;
            int total = (xb - xa) * (yb - ya);
            for (int y = ya; y < yb; y++)
                for (int x = xa; x < xb; x++)
                {
                    int i = y * w + x;
                    if (labels[i] != frame || px[i].A == 0) continue;
                    var color = px[i];
                    memberCount++;
                    if (!weighted) { members.Add(color); continue; }
                    // Integer tent weights work for both odd and even 4–5px cells, including cropped cells.
                    int weight = (xb - xa - Math.Abs(2 * x - xa - xb + 1))
                               * (yb - ya - Math.Abs(2 * y - ya - yb + 1));
                    if (clustered)
                        AddCluster(color, weight, clusterDistanceSquared, x == (x0 + x1) / 2 && y == (y0 + y1) / 2);
                    else
                    {
                        weightSum += weight;
                        red += (long)color.R * weight;
                        green += (long)color.G * weight;
                        blue += (long)color.B * weight;
                    }
                }
            if (memberCount == 0 || memberCount < total * _alphaMin) return Color32.Transparent;
            return s.Mode switch
            {
                DownsampleMode.Mean => Mean(members),
                DownsampleMode.Median => Median(members),
                DownsampleMode.Center => CenterSample(cleaned, labels, frame, (x0 + x1) / 2, (y0 + y1) / 2, members),
                DownsampleMode.CenterWeighted => new Color32((byte)(red / weightSum), (byte)(green / weightSum), (byte)(blue / weightSum)),
                DownsampleMode.ClusterWeighted => DominantCluster(),
                _ => ModeColor(members, _step),
            };
        }

        private void AddCluster(Color32 color, int weight, int distanceLimitSquared, bool center)
        {
            // Bounded RGB distance keeps separate materials separate even at a large SnapStep.
            int best = -1, bestDistance = distanceLimitSquared + 1;
            for (int i = 0; i < _clusters.Count; i++)
            {
                var seed = _clusters[i].Seed;
                int dr = color.R - seed.R, dg = color.G - seed.G, db = color.B - seed.B;
                int distance = dr * dr + dg * dg + db * db;
                if (distance > distanceLimitSquared || distance >= bestDistance) continue;
                best = i;
                bestDistance = distance;
            }
            var cluster = best < 0 ? new WeightedCluster { Seed = color } : _clusters[best];
            cluster.Count++;
            cluster.Weight += weight;
            cluster.R += (long)color.R * weight;
            cluster.G += (long)color.G * weight;
            cluster.B += (long)color.B * weight;
            cluster.Center |= center;
            if (best < 0) _clusters.Add(cluster);
            else _clusters[best] = cluster;
        }

        private Color32 DominantCluster()
        {
            int best = 0;
            for (int i = 1; i < _clusters.Count; i++)
            {
                var candidate = _clusters[i];
                var current = _clusters[best];
                if (candidate.Weight > current.Weight
                    || candidate.Weight == current.Weight && (candidate.Center && !current.Center
                        || candidate.Center == current.Center && candidate.Count > current.Count))
                    best = i;
            }
            var winner = _clusters[best];
            return new Color32((byte)(winner.R / winner.Weight), (byte)(winner.G / winner.Weight), (byte)(winner.B / winner.Weight));
        }

        private Color32 Median(List<Color32> m)
        {
            if (_channel.Length < m.Count) _channel = new byte[m.Count];
            return new Color32(MedianChannel(m, 0), MedianChannel(m, 1), MedianChannel(m, 2));
        }

        /// <summary>채널 하나(0 = R, 1 = G, 2 = B)를 작은 것부터 늘어놓은 m.Count / 2번째 값.</summary>
        private byte MedianChannel(List<Color32> m, int channel)
        {
            var v = _channel.AsSpan(0, m.Count);
            for (int i = 0; i < v.Length; i++)
            {
                var c = m[i];
                v[i] = channel == 0 ? c.R : channel == 1 ? c.G : c.B;
            }
            v.Sort();
            return v[m.Count / 2];
        }

        private Color32 CenterSample(PixelImage img, int[] labels, int label, int x, int y, List<Color32> fallback)
        {
            if (img.Contains(x, y) && labels[y * img.Width + x] == label && img[x, y].A != 0) return img[x, y].WithAlpha(255);
            return Median(fallback);
        }

        /// <summary>채널마다 <paramref name="step"/> 간격으로 묶어 가장 큰 묶음(같으면 먼저 그 수에 닿은 것)의 평균.</summary>
        private Color32 ModeColor(List<Color32> m, int step)
        {
            var bins = _bins;
            bins.Clear();
            int bestKey = 0, bestN = 0;
            foreach (var c in m)
            {
                int key = (c.R / step) << 16 | (c.G / step) << 8 | c.B / step;
                ref var v = ref System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(bins, key, out _);
                v = (v.N + 1, v.R + c.R, v.G + c.G, v.B + c.B);
                if (v.N > bestN) { bestN = v.N; bestKey = key; }
            }
            var best = bins[bestKey];
            return new Color32((byte)(best.R / best.N), (byte)(best.G / best.N), (byte)(best.B / best.N));
        }
    }

    private static Color32 Mean(List<Color32> m)
    {
        long r = 0, g = 0, b = 0;
        foreach (var c in m) { r += c.R; g += c.G; b += c.B; }
        return new Color32((byte)(r / m.Count), (byte)(g / m.Count), (byte)(b / m.Count));
    }

    /// <summary>
    /// 팔레트를 만들고 그 색으로 바꾼다. 고른(자동이면 찾은) 색 수를 돌려준다. 고정 색은 여기서 다루지 않는다 — 다 만든 결과의 뒤처리(<see cref="WithPaletteEdits"/>).
    /// <paramref name="rec"/>가 있으면 그 프레임이 쓴 팔레트·색 거리와 바꾼 색을 적는다.
    /// </summary>
    private static int ApplyPalette(PixelImage[] cells, PaletteSettings s, PixelTraceRecorder? rec, CancellationToken ct)
    {
        var existing = s.ExistingColors.Select(h => PixelateSettings.ParseColor(h, Color32.Transparent)).Where(c => c.A != 0).ToList();
        if (s.Method == PaletteMethod.KeepOriginal || (s.Method == PaletteMethod.Existing && existing.Count == 0))
            return CountColors(cells);
        var metric = ColorMetric.For(s);
        int[][] groups = s.Shared || s.Method == PaletteMethod.Existing
            ? [Enumerable.Range(0, cells.Length).ToArray()]
            : Enumerable.Range(0, cells.Length).Select(i => new[] { i }).ToArray();
        int resolved = 0;
        foreach (var group in groups)
        {
            var images = group.Select(i => cells[i]).ToArray();
            List<Color32> palette;
            if (s.Method == PaletteMethod.Existing)
            {
                palette = existing;
                resolved = palette.Count;
            }
            else
            {
                // 원본 색: 가장자리·섞인 칸을 덜 세고, 묶음마다 실제 칸 색. 평균: 쓰인 수 그대로 묶음 평균.
                var (hist, members) = s.ColorSource == PaletteColorSource.Original
                    ? PaletteBuilder.WeightedHistogram(images, s.EdgeWeight, s.OutlineDarkness)
                    : (PaletteBuilder.Histogram(images), null);
                if (hist.Count == 0) continue;
                ct.ThrowIfCancellationRequested();
                if (s.Method is PaletteMethod.OkLch or PaletteMethod.DistanceGroups)
                {
                    // 문턱 묶기(OKLCh 범위·색 거리 반경): 색 수는 문턱이 정한다(색 수·넓게 쓰인 색 지키기는 쓰지 않음).
                    palette = s.Method == PaletteMethod.OkLch
                        ? PaletteBuilder.OkLchGroups(hist, PixelateRanges.OkLchMaxL.Clamp(s.OkLchMaxL), PixelateRanges.OkLchMaxC.Clamp(s.OkLchMaxC),
                            PixelateRanges.OkLchMaxH.Clamp(s.OkLchMaxH), members, metric)
                        : PaletteBuilder.DistanceGroups(hist, PixelateRanges.GroupRadius.Clamp(s.GroupRadius), metric, members);
                    if (s.KeepDistinctHues) palette = KeepDistinct(palette, hist, members, replace: false, metric, s);
                    resolved = Math.Max(resolved, palette.Count);
                }
                else
                {
                    int k = s.Colors > 0 ? Math.Clamp(s.Colors, 2, PaletteBuilder.MaxColors) : PaletteBuilder.AutoCount(hist);
                    palette = s.Method == PaletteMethod.MedianCut ? PaletteBuilder.MedianCut(hist, k, members, metric) : PaletteBuilder.KMeans(hist, k, members, metric).Palette;
                    // 자동 색 수면 넓게 쓰인 색이 다른 색과 섞여 바뀌지 않게 더한다(고른 색 수는 그대로).
                    if (s.Colors <= 0) palette = PaletteBuilder.KeepMajorColors(palette, hist, members, metric: metric);
                    // 다른 색상 지키기: 작은 면이라도 색상이 뚜렷이 다른 색(귀 그늘의 살구색 등)이 다른 색상(금색)으로 바뀌지 않게.
                    if (s.KeepDistinctHues) palette = KeepDistinct(palette, hist, members, s.Colors > 0 && palette.Count >= k, metric, s);
                    resolved = Math.Max(resolved, Math.Max(k, palette.Count));
                }
            }
            ct.ThrowIfCancellationRequested();
            // 디더 없음: 고른 색 거리로 가장 가까운 색(명암 계열 우선이면 같은 계열 먼저 — ColorMetric.Nearest).
            // 디더(Bayer): RGB 거리(PaletteRemap)의 두 색 섞기 — 명암 계열 우선이면 섞을 바탕 색도 고른 색 거리(같은 계열 먼저)로 고르고, 색상이 다른 유채색과는
            // 섞지 않는다(ColorDistance.CanDither — 살구색 그늘에 금색 점이 찍히지 않게).
            if (s.Dither == PaletteDither.None) MapNearest(images, palette, metric, ct);
            else
            {
                PaletteRemap remap;
                if (s.PreferShadeFamily)
                {
                    var pal = palette.Select(metric.Point).ToArray();
                    remap = new PaletteRemap(palette, c => palette[metric.Nearest(metric.Point(c), pal)],
                        (a, b) => ColorDistance.CanDither(OkLab.FromColor(a), OkLab.FromColor(b)));
                }
                else remap = new PaletteRemap(palette);
                foreach (var img in images)
                {
                    ct.ThrowIfCancellationRequested();
                    remap.Apply(img, s.Dither);
                }
            }
            if (rec is not null && group.Contains(rec.Target.Frame))
            {
                rec.Palette(palette, metric, s.Dither != PaletteDither.None);
                rec.Cells(PixelTraceStep.Palette, cells[rec.Target.Frame]);
            }
        }
        return resolved;
    }

    private static List<Color32> KeepDistinct(List<Color32> palette, IReadOnlyList<(Color32 Color, double Count)> hist,
        IReadOnlyList<List<(Color32 Color, double Weight)>>? members, bool replace, ColorMetric metric, PaletteSettings s)
        => PaletteBuilder.KeepDistinctHues(palette, hist, members, replace, metric,
            PixelateRanges.DistinctMinChroma.Clamp(s.DistinctMinChroma), PixelateRanges.DistinctMinHue.Clamp(s.DistinctMinHue),
            PixelateRanges.DistinctMinArea.Clamp(s.DistinctMinArea));

    /// <summary>칸마다 <paramref name="metric"/>로 가장 가까운 팔레트 색(알파는 그대로, 같은 색은 한 번만 계산).</summary>
    private static void MapNearest(PixelImage[] images, List<Color32> palette, ColorMetric metric, CancellationToken ct)
    {
        var pal = palette.Select(metric.Point).ToArray();
        var cache = new Dictionary<uint, uint>();
        foreach (var img in images)
        {
            ct.ThrowIfCancellationRequested();
            var px = img.Pixels;
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                if (c.A == 0) continue;
                uint rgb = c.Argb | 0xFF000000u;
                if (!cache.TryGetValue(rgb, out uint to))
                    cache[rgb] = to = palette[metric.Nearest(metric.Point(c), pal)].Argb & 0xFFFFFFu;
                px[i] = new Color32((c.Argb & 0xFF000000u) | to);
            }
        }
    }

    /// <summary>모든 칸 그림에 쓰인 불투명 색 수(예전에는 픽셀을 한 줄 그림으로 이어 셌는데, 큰 시트에서 그림 너비 한도 16384를 넘어 원래 색 유지가 실패했음).</summary>
    private static int CountColors(PixelImage[] cells)
    {
        var set = new HashSet<uint>();
        foreach (var c in cells)
            foreach (var px in c.Pixels)
                if (px.A != 0) set.Add(px.Argb);
        return set.Count;
    }

    /// <summary>
    /// 외곽선 색: 밝기(OKLab L)가 <paramref name="darkness"/> 이하인 색 중 가장 많이 쓰인 색(대개 외곽선 본색), 그런 색이 없으면 가장 어두운 색.
    /// 팔레트로 바꾼 뒤의 칸에서 세므로 늘 팔레트 색 — 원본 색이면 실제 칸 색이다.
    /// </summary>
    private static Color32 OutlineColor(IEnumerable<PixelImage> images, double darkness)
    {
        var counts = new Dictionary<uint, int>();
        foreach (var img in images)
            foreach (var c in img.Pixels)
                if (c.A != 0) counts[c.Argb] = counts.GetValueOrDefault(c.Argb) + 1;
        if (counts.Count == 0) return Color32.Black;
        var light = counts.Keys.ToDictionary(k => k, k => OkLab.FromColor(new Color32(k)).L);
        var dark = counts.Where(kv => light[kv.Key] <= darkness).ToList();
        uint pick = dark.Count > 0
            ? dark.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).First().Key
            : light.OrderBy(kv => kv.Value).ThenBy(kv => kv.Key).First().Key;
        return new Color32(pick);
    }

    private static void SnapDark(PixelImage img, Color32 outline, double darkness)
    {
        var px = img.Pixels;
        var cache = new Dictionary<uint, bool>();
        for (int i = 0; i < px.Length; i++)
        {
            var c = px[i];
            if (c.A == 0 || c == outline) continue;
            if (!cache.TryGetValue(c.Argb, out bool dark)) cache[c.Argb] = dark = OkLab.FromColor(c).L <= darkness;
            if (dark) px[i] = outline;
        }
    }

    /// <summary>
    /// 프레임을 캔버스에 놓는다(맞추기 기준·같은 캔버스·고정 크기). 캔버스는 스프라이트(같은 캔버스면 가장 큰 프레임, 원래 위치 유지면 프레임들을 제자리에 겹친 범위) +
    /// 둘레 여백을 넘지 않는다 — 고정 크기도 그 크기가 상한이라, 원본이 작아 칸을 1px보다 잘게 못 나누거나 비율 유지로 한쪽이 남아도 여백이 늘지 않는다.
    /// </summary>
    private static (List<PixelImage> Frames, List<PixelateFrameMap> Maps) Arrange(
        PixelateSource src, PixelateSettings s, PixelImage[] cells, CellLayout[] layouts, GridFit[] grids)
    {
        int nf = cells.Length;
        int pad = Math.Max(0, s.Size.Padding);
        var trims = new Rectangle[nf];
        for (int f = 0; f < nf; f++)
        {
            trims[f] = cells[f].GetOpaqueBounds();
            if (trims[f].IsEmpty) trims[f] = new Rectangle(0, 0, 1, 1);
        }
        var align = s.Frames.Align;
        // 원래 위치 유지: 자리(띠·칸)의 왼쪽 위에서 몇 칸 떨어졌는지 — 프레임끼리의 위치 차이만 쓴다(자리 둘레의 빈 곳은 여백으로 남기지 않음).
        var slotOffset = new Point[nf];
        for (int f = 0; f < nf; f++)
        {
            var slot = src.Split.Frames[f].Slot;
            double sc = Math.Max(1, grids[f].Scale);
            int left = layouts[f].XCuts[trims[f].Left], top = layouts[f].YCuts[trims[f].Top];
            slotOffset[f] = new Point((int)Math.Round((left - slot.Left) / sc), (int)Math.Round((top - slot.Top) / sc));
        }
        // 원래 위치 유지로 겹친 범위(자리 기준 칸 — 같은 캔버스면 모든 프레임을, 아니면 그 프레임만).
        var placed = new Rectangle[nf];
        if (align == FrameAlign.KeepOffsets)
        {
            var all = nf == 0 ? Rectangle.Empty : Enumerable.Range(0, nf).Select(i => new Rectangle(slotOffset[i], trims[i].Size)).Aggregate(Rectangle.Union);
            for (int f = 0; f < nf; f++) placed[f] = s.Frames.CommonCanvas ? all : new Rectangle(slotOffset[f], trims[f].Size);
        }

        Size Canvas(int f)
        {
            var content = align == FrameAlign.KeepOffsets ? placed[f].Size
                : s.Frames.CommonCanvas ? new Size(trims.Max(t => t.Width), trims.Max(t => t.Height))
                : trims[f].Size;
            var fit = new Size(content.Width + 2 * pad, content.Height + 2 * pad);
            return s.Size.Mode == OutputSizeMode.FixedSize
                ? new Size(Math.Min(Math.Max(1, s.Size.Width), fit.Width), Math.Min(Math.Max(1, s.Size.Height), fit.Height))
                : fit;
        }

        var frames = new List<PixelImage>(nf);
        var maps = new List<PixelateFrameMap>(nf);
        for (int f = 0; f < nf; f++)
        {
            var size = Canvas(f);
            var t = trims[f];
            int x, y;
            switch (align)
            {
                case FrameAlign.KeepOffsets:
                    x = pad + slotOffset[f].X - placed[f].Left;
                    y = pad + slotOffset[f].Y - placed[f].Top;
                    break;
                case FrameAlign.Center:
                    x = (size.Width - t.Width) / 2;
                    y = (size.Height - t.Height) / 2;
                    break;
                default:
                    x = (size.Width - t.Width) / 2;
                    y = size.Height - pad - t.Height;
                    break;
            }
            var canvas = new PixelImage(size.Width, size.Height);
            canvas.Blit(cells[f], t, x, y);
            frames.Add(canvas);
            maps.Add(new PixelateFrameMap(layouts[f].XCuts, layouts[f].YCuts, x - t.Left, y - t.Top, src.Split.Frames[f].Bounds) { Local = layouts[f].Local });
        }
        return (frames, maps);
    }

    private static List<Color32> UsedColors(IEnumerable<PixelImage> frames)
    {
        var set = new HashSet<uint>();
        foreach (var f in frames)
            foreach (var c in f.Pixels)
                if (c.A != 0) set.Add(c.Argb | 0xFF000000u);
        return set.Select(v => new Color32(v)).OrderBy(c => OkLab.FromColor(c).L).ThenBy(c => c.Argb).ToList();
    }

    private static PixelateMetrics Measure(PixelateSource src, List<PixelImage> frames, List<PixelateFrameMap> maps, GridFit[] grids, double darkness, int colors,
        ColorMetric metric, FidelityJudge judge, CancellationToken ct)
    {
        // 충실도 = (투명/불투명이 어긋난 표본 수 + 칸 안 구조 손실 + 색 차이) / 표본 수.
        // 구조 손실: 칸 안쪽 표본이 그 칸 평균에서 흩어진 정도(OKLab 표준편차 × 표본 수) — 검정·살색 경계를 반으로 가른 칸은 크고, 결과 색과는 상관없다.
        // 색 차이(judge.Mode):
        //  칸끼리(<see cref="CellError"/>) — 결과 픽셀을 그 칸 원본의 대표 색(우세 색 묶음 평균 또는 칸 평균)과만 점수용 색 거리로 견준다. 이웃과 섞지 않아
        //  외곽선 속 살구색 점·디더 무늬처럼 칸 하나가 틀린 것이 그대로 감점된다.
        //  주변과 섞어 보기(<see cref="PerceivedError"/>) — S-CIELAB처럼 원본 칸 평균과 결과를 선형광 반대색 채널에서 흐린 뒤 OKLab로 견준다(1px씩 번갈아 놓인
        //  디더 무늬가 섞여 원래 색으로 보이면 맞는 것으로 봄).
        // 칸 테두리는 번짐을 피하려고 제외한다.
        bool cellMode = judge.Mode == FidelityMode.Cell;
        var lab = src.Lab;
        var cleaned = src.Cleaned;
        var labels = src.Split.Labels;
        int w = cleaned.Width;
        double errSum = 0;
        long errN = 0;
        var labCache = new Dictionary<uint, Lab>();
        var buckets = new Dictionary<int, ColorBucket>();
        long matched = 0;
        double perceivedSum = 0;
        var cells = new Dictionary<long, CellStats>();
        var samples = cellMode ? new Dictionary<long, (Lab Out, List<(Lab Color, double Weight)> List)>() : null;
        // 주변과 섞어 보기의 칸마다 선형광 합·결과 색·표본 수(프레임마다 앞자리만 비우고 다시 씀).
        float[] srcLinear = [], outLinear = [];
        int[] counts = [];
        for (int f = 0; f < frames.Count; f++)
        {
            ct.ThrowIfCancellationRequested();
            var m = maps[f];
            var frame = frames[f];
            var b = m.SourceBounds;
            int stride = Math.Max(1, (int)Math.Round(grids[f].Scale / 6));
            var layout = m.Layout();
            var index = layout.Index(b);
            int cols = layout.Columns, rows = layout.Rows;
            int cellCount = cols * rows;
            if (!cellMode)
            {
                if (counts.Length < cellCount)
                {
                    srcLinear = new float[cellCount * 3];
                    outLinear = new float[cellCount * 3];
                    counts = new int[cellCount];
                }
                else
                {
                    Array.Clear(srcLinear, 0, cellCount * 3);
                    Array.Clear(outLinear, 0, cellCount * 3);
                    Array.Clear(counts, 0, cellCount);
                }
            }
            for (int y = b.Top; y < b.Bottom; y += stride)
                for (int x = b.Left; x < b.Right; x += stride)
                {
                    int i = y * w + x;
                    bool srcOn = labels[i] == f && cleaned.Pixels[i].A != 0;
                    index.Locate(x, y, out int col, out int row);
                    var (x0, y0, x1, y1) = layout.Cell(col, row);
                    if (!Inner(x, x0, x1) || !Inner(y, y0, y1)) continue;
                    var outC = frame.Get(col + m.OffsetX, row + m.OffsetY);
                    bool outOn = outC.A != 0;
                    if (!srcOn && !outOn) continue;
                    errN++;
                    if (srcOn != outOn) { errSum += 1; continue; }
                    if (!labCache.TryGetValue(outC.Argb, out var ol)) labCache[outC.Argb] = ol = OkLab.FromColor(outC);
                    var sl = lab[i];
                    long ck = ((long)f << 40) | ((long)row << 20) | (uint)col;
                    ref var cell = ref System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(cells, ck, out _);
                    cell.L += sl.L; cell.A += sl.A; cell.B += sl.B; cell.N++;
                    cell.L2 += sl.L * sl.L; cell.A2 += sl.A * sl.A; cell.B2 += sl.B * sl.B;
                    if (samples is not null)
                    {
                        if (!samples.TryGetValue(ck, out var entry)) samples[ck] = entry = (ol, new List<(Lab, double)>());
                        // 가운데 가중: 칸 가운데가 가장 크고 가장자리로 갈수록 줄어드는 피라미드(칸 색 고르기의 가운데 가중과 같은 모양).
                        double weight = judge.CenterWeighted ? (x1 - x0 - Math.Abs(2 * x - x0 - x1 + 1)) * (double)(y1 - y0 - Math.Abs(2 * y - y0 - y1 + 1)) : 1;
                        entry.List.Add((sl, Math.Max(1, weight)));
                    }
                    else
                    {
                        int ci = row * cols + col;
                        if ((uint)ci < (uint)cellCount)
                        {
                            var sc = cleaned.Pixels[i];
                            srcLinear[ci * 3] += OkLab.ToLinear(sc.R); srcLinear[ci * 3 + 1] += OkLab.ToLinear(sc.G); srcLinear[ci * 3 + 2] += OkLab.ToLinear(sc.B);
                            outLinear[ci * 3] = OkLab.ToLinear(outC.R); outLinear[ci * 3 + 1] = OkLab.ToLinear(outC.G); outLinear[ci * 3 + 2] = OkLab.ToLinear(outC.B);
                            counts[ci]++;
                        }
                    }
                    int key = ((int)MathF.Floor(sl.L / 0.05f) * 64 + (int)MathF.Floor((sl.A + 0.5f) / 0.03f)) * 64 + (int)MathF.Floor((sl.B + 0.5f) / 0.03f);
                    ref var acc = ref System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(buckets, key, out _);
                    acc.L += sl.L; acc.A += sl.A; acc.B += sl.B;
                    acc.OutL += ol.L; acc.OutA += ol.A; acc.OutB += ol.B;
                    acc.N++;
                    matched++;
                }
            if (!cellMode) perceivedSum += PerceivedError(srcLinear, outLinear, counts, cols, rows);
        }
        if (samples is not null) perceivedSum = CellError(samples.Values, metric, judge, ct);
        ct.ThrowIfCancellationRequested();
        double structureSum = 0;
        foreach (var c in cells.Values)
        {
            double n = c.N, mL = c.L / n, mA = c.A / n, mB = c.B / n;
            double variance = c.L2 / n - mL * mL + c.A2 / n - mA * mA + c.B2 / n - mB * mB;
            structureSum += n * Math.Sqrt(Math.Max(0, variance));
        }

        // 칸 경계 둘레(칸 크기의 1/8, 적어도 1px — 작은 칸은 1/4까지)는 번지거나 흔들린 자리로 보고 뺀다.
        static bool Inner(int p, int lo, int hi)
        {
            int size = hi - lo;
            int q = Math.Min(size / 4, Math.Max(1, (int)Math.Round(size / 8.0)));
            return p >= lo + q && p < hi - q;
        }

        int orphans = 0, opaque = 0, edges = 0, gaps = 0;
        var darkCache = new Dictionary<uint, bool>();
        foreach (var frame in frames)
        {
            ct.ThrowIfCancellationRequested();
            orphans += PixelCleanup.CountOrphans(frame);
            for (int y = 0; y < frame.Height; y++)
                for (int x = 0; x < frame.Width; x++)
                {
                    var c = frame[x, y];
                    if (c.A == 0) continue;
                    opaque++;
                    if (frame.Get(x - 1, y).A != 0 && frame.Get(x + 1, y).A != 0 && frame.Get(x, y - 1).A != 0 && frame.Get(x, y + 1).A != 0) continue;
                    edges++;
                    if (!darkCache.TryGetValue(c.Argb, out bool dark)) darkCache[c.Argb] = dark = OkLab.FromColor(c).L <= darkness + 0.1;
                    if (!dark) gaps++;
                }
        }

        // 주요 색 변화: 팔레트 단계의 색 거리(PaletteSettings.ColorDistance — 모두 OKLab와 같은 크기)로 잰다.
        double shift = 0;
        foreach (var acc in buckets.Values)
        {
            if (acc.N < matched * MajorColorShare) continue;
            double n = acc.N;
            var s = new Lab((float)(acc.L / n), (float)(acc.A / n), (float)(acc.B / n));
            var o = new Lab((float)(acc.OutL / n), (float)(acc.OutA / n), (float)(acc.OutB / n));
            shift = Math.Max(shift, metric.Distance(metric.Point(s), metric.Point(o)));
        }

        return new PixelateMetrics(
            errN == 0 ? 1 : (errSum + structureSum + perceivedSum) / errN,
            orphans,
            opaque,
            edges == 0 ? 0 : gaps / (double)edges,
            colors,
            FrameConsistency(frames),
            grids.Length == 0 ? 0 : grids.Average(g => g.Confidence),
            ColorShift: shift,
            BlockRepetition: CellRepetition(cells));
    }

    /// <summary>
    /// 칸끼리 색 차이의 합(칸마다 표본 수만큼 셈 — <see cref="PerceivedError"/>와 같은 크기): 칸마다 원본 대표 색(<see cref="ReferenceColor"/>)과 결과 색의 점수용 색 거리(<paramref name="metric"/>).
    /// </summary>
    private static double CellError(IEnumerable<(Lab Out, List<(Lab Color, double Weight)> List)> cells, ColorMetric metric, FidelityJudge judge, CancellationToken ct)
    {
        var groups = new List<(Lab Seed, double W, double L, double A, double B, int N)>();
        double sum = 0;
        int n = 0;
        foreach (var (output, list) in cells)
        {
            if ((++n & 1023) == 0) ct.ThrowIfCancellationRequested();
            sum += list.Count * metric.Distance(metric.Point(ReferenceColor(list, judge, groups)), metric.Point(output));
        }
        return sum;
    }

    /// <summary>
    /// 칸 표본(OKLab 색·무게)의 대표 색(<see cref="FidelityJudge.Reference"/>): 칸 평균이면 무게 평균, 우세 색 묶음이면 무게 큰 표본부터 씨앗으로
    /// OKLab <see cref="FidelityJudge.GroupRadius"/> 안의 가장 가까운 묶음에 넣고(없으면 새 묶음) 무게 합이 가장 큰 묶음(같으면 표본 수가 많은 것)의 무게 평균.
    /// <paramref name="samples"/>는 무게 순으로 다시 늘어놓는다. <paramref name="groups"/>는 묶음 계산에 다시 쓰는 목록(없으면 새로 만듦).
    /// </summary>
    public static Lab ReferenceColor(List<(Lab Color, double Weight)> samples, FidelityJudge judge,
        List<(Lab Seed, double W, double L, double A, double B, int N)>? groups = null)
    {
        if (judge.Reference == CellReference.Mean)
        {
            double w = 0, l = 0, a = 0, b = 0;
            foreach (var (c, cw) in samples) { w += cw; l += c.L * cw; a += c.A * cw; b += c.B * cw; }
            return new Lab((float)(l / w), (float)(a / w), (float)(b / w));
        }
        double radius = PixelateRanges.FidelityGroupRadius.Clamp(judge.GroupRadius);
        double r2 = radius * radius;
        groups ??= [];
        groups.Clear();
        samples.Sort((p, q) => q.Weight.CompareTo(p.Weight));
        foreach (var (c, cw) in samples)
        {
            int best = -1;
            double bestD = r2;
            for (int g = 0; g < groups.Count; g++)
            {
                var s = groups[g].Seed;
                double dl = c.L - s.L, da = c.A - s.A, db = c.B - s.B, d = dl * dl + da * da + db * db;
                if (d <= bestD) { bestD = d; best = g; }
            }
            if (best < 0) groups.Add((c, cw, c.L * cw, c.A * cw, c.B * cw, 1));
            else
            {
                var g = groups[best];
                groups[best] = (g.Seed, g.W + cw, g.L + c.L * cw, g.A + c.A * cw, g.B + c.B * cw, g.N + 1);
            }
        }
        var top = groups[0];
        foreach (var g in groups)
            if (g.W > top.W || g.W == top.W && g.N > top.N) top = g;
        return new Lab((float)(top.L / top.W), (float)(top.A / top.W), (float)(top.B / top.W));
    }

    /// <summary>
    /// 사람 눈으로 본 색 차이의 합(칸마다 표본 수만큼 셈): 원본 칸 평균과 결과 픽셀을 선형광 반대색 채널(밝기 · 빨강−초록 · 파랑−노랑)로 바꿔,
    /// 밝기는 [1 2 1], 색조는 [1 4 6 4 1]로 이웃 칸과 흐린 뒤(눈은 색 변화를 밝기 변화보다 거칠게 봄 — S-CIELAB, Zhang &amp; Wandell 1996)
    /// OKLab 거리로 잰다. 흐릴 때는 원본·결과가 함께 불투명한 칸만 쓴다(투명은 섞지 않음).
    /// </summary>
    private static double PerceivedError(float[] src, float[] output, int[] counts, int cols, int rows)
    {
        int n = cols * rows;
        var valid = new float[n];
        var s = new float[3][];
        var o = new float[3][];
        for (int c = 0; c < 3; c++) { s[c] = new float[n]; o[c] = new float[n]; }
        for (int i = 0; i < n; i++)
        {
            if (counts[i] == 0) continue;
            valid[i] = 1;
            float inv = 1f / counts[i];
            Opponent(src[i * 3] * inv, src[i * 3 + 1] * inv, src[i * 3 + 2] * inv, s, i);
            Opponent(output[i * 3], output[i * 3 + 1], output[i * 3 + 2], o, i);
        }
        float[] lum = [1, 2, 1], chroma = [1, 4, 6, 4, 1];
        var tmp = new float[n];
        var weight = Blur(valid, valid, lum, cols, rows, tmp);
        var weightC = Blur(valid, valid, chroma, cols, rows, tmp);
        for (int c = 0; c < 3; c++)
        {
            var kernel = c == 0 ? lum : chroma;
            var w = c == 0 ? weight : weightC;
            s[c] = Normalize(Blur(s[c], valid, kernel, cols, rows, tmp), w);
            o[c] = Normalize(Blur(o[c], valid, kernel, cols, rows, tmp), w);
        }
        double sum = 0;
        for (int i = 0; i < n; i++)
        {
            if (counts[i] == 0) continue;
            sum += counts[i] * Lab.Distance(FromOpponent(s, i), FromOpponent(o, i));
        }
        return sum;

        static void Opponent(float r, float g, float b, float[][] into, int i)
        {
            into[0][i] = 0.2126f * r + 0.7152f * g + 0.0722f * b;
            into[1][i] = r - g;
            into[2][i] = b - 0.5f * (r + g);
        }

        static Lab FromOpponent(float[][] ch, int i)
        {
            float y = ch[0][i], rg = ch[1][i], by = ch[2][i];
            float g = y - 0.24865f * rg - 0.0722f * by;
            float r = g + rg;
            float b = by + 0.5f * (r + g);
            return OkLab.FromLinear(r, g, b);
        }

        static float[] Normalize(float[] v, float[] w)
        {
            for (int i = 0; i < v.Length; i++) v[i] = w[i] > 0 ? v[i] / w[i] : 0;
            return v;
        }
    }

    /// <summary>값 × 유효 표시를 가로·세로로 같은 낟알(<paramref name="kernel"/>, 홀수 길이)로 흐린 새 배열(가장자리 밖은 0).</summary>
    private static float[] Blur(float[] values, float[] valid, float[] kernel, int cols, int rows, float[] tmp)
    {
        int r = kernel.Length / 2;
        Array.Clear(tmp);
        for (int y = 0; y < rows; y++)
            for (int x = 0; x < cols; x++)
            {
                float acc = 0;
                for (int k = -r; k <= r; k++)
                {
                    int xx = x + k;
                    if (xx < 0 || xx >= cols) continue;
                    int j = y * cols + xx;
                    acc += kernel[k + r] * values[j] * valid[j];
                }
                tmp[y * cols + x] = acc;
            }
        var result = new float[values.Length];
        for (int y = 0; y < rows; y++)
            for (int x = 0; x < cols; x++)
            {
                float acc = 0;
                for (int k = -r; k <= r; k++)
                {
                    int yy = y + k;
                    if (yy < 0 || yy >= rows) continue;
                    acc += kernel[k + r] * tmp[yy * cols + x];
                }
                result[y * cols + x] = acc;
            }
        return result;
    }

    /// <summary>블록 반복도에서 두 칸의 원본 평균 색을 같은 색으로 볼 OKLab 거리(AI 그림 칸 안 결·잡음은 넘지 않고 칠 사이 경계는 넘는 크기).</summary>
    private const double RepeatTolerance = 0.06;

    /// <summary>충실도에서 칸 하나의 원본 OKLab 합·표본 수·제곱 합(구조 손실·블록 반복도).</summary>
    private struct CellStats
    {
        public double L, A, B, N, L2, A2, B2;
    }

    /// <summary>주요 색 변화의 OKLab 묶음 하나: 원본·결과 OKLab 합과 표본 수.</summary>
    private struct ColorBucket
    {
        public double L, A, B, OutL, OutA, OutB, N;
    }

    /// <summary>
    /// 결과 블록 반복도(0~1, <see cref="PixelateMetrics.BlockRepetition"/>): 칸마다 원본 안쪽 평균 색(<paramref name="cells"/> — 충실도에서 잰 것)으로 본
    /// 가장자리 칸(4-이웃 중 평균 색이 <see cref="RepeatTolerance"/> 넘게 다르거나 그림이 아닌 칸이 있음) 중, 네 칸의 평균 색이 서로 그 안인
    /// 2×2 묶음(그러니 k×k, k ≥ 2 묶음 모두)에 든 비율. 제대로 줄이면 경계가 1칸 계단·1칸 외곽선·1칸 잔무늬라 가장자리 칸 대부분이 묶음에 들지 않고,
    /// 칸 크기가 진짜 칸의 1/k이면 진짜 칸 하나가 k×k 칸으로 나뉘어 가장자리 칸도 거의 다 묶음 안에 든다. 결과 색이 아니라 원본 평균 색으로 재므로
    /// 디더링·외톨이 남기기·칸 색 고르기 방식으로는 줄일 수 없다(격자 자체가 너무 잘게 나뉜 정도). 묶음 위치는 가리지 않는다(AI 그림은 칸마다 흔들림).
    /// 안쪽 칸은 넓은 칠이면 크기와 상관없이 늘 묶음 안이므로 세지 않는다.
    /// </summary>
    private static double CellRepetition(Dictionary<long, CellStats> cells)
    {
        var mean = new Dictionary<long, Lab>(cells.Count);
        foreach (var (k, c) in cells) mean[k] = new Lab((float)(c.L / c.N), (float)(c.A / c.N), (float)(c.B / c.N));
        bool Same(Lab a, long key) => mean.TryGetValue(key, out var b) && Lab.Distance(a, b) <= RepeatTolerance;
        // 키 = 프레임 << 40 | 행 << 20 | 열 — 열·행 ±1은 그대로 더하고 뺀다(0 아래로 가는 이웃은 없음).
        const long Row = 1L << 20;
        var inBlock = new HashSet<long>();
        foreach (var (k, a) in mean)
            if (Same(a, k + 1) && Same(a, k + Row) && Same(a, k + Row + 1)
                && Lab.Distance(mean[k + 1], mean[k + Row]) <= RepeatTolerance && Lab.Distance(mean[k + 1], mean[k + Row + 1]) <= RepeatTolerance
                && Lab.Distance(mean[k + Row], mean[k + Row + 1]) <= RepeatTolerance)
            {
                inBlock.Add(k);
                inBlock.Add(k + 1);
                inBlock.Add(k + Row);
                inBlock.Add(k + Row + 1);
            }
        long edge = 0, repeated = 0;
        foreach (var (k, a) in mean)
        {
            bool border = !Same(a, k + 1) || !Same(a, k + Row) || (k & (Row - 1)) == 0 || !Same(a, k - 1) || ((k >> 20) & (Row - 1)) == 0 || !Same(a, k - Row);
            if (!border) continue;
            edge++;
            if (inBlock.Contains(k)) repeated++;
        }
        return edge == 0 ? 0 : repeated / (double)edge;
    }

    /// <summary>
    /// 넓게 쓰인 색으로 볼 비율: 원본·결과가 함께 불투명한 픽셀 중 이 비율 이상인 OKLab 묶음(밝기 0.05 × a·b 0.03 칸)만 색 바뀜(<see cref="PixelateMetrics.ColorShift"/>)에 센다.
    /// </summary>
    public const double MajorColorShare = 0.01;

    /// <summary>이웃 프레임끼리 색 쓰임(비율) 겹침의 평균(0~1, 1 = 같은 색을 같은 비율로).</summary>
    private static double FrameConsistency(List<PixelImage> frames)
    {
        if (frames.Count < 2) return 1;
        var hists = frames.Select(f =>
        {
            var h = new Dictionary<uint, double>();
            int n = 0;
            foreach (var c in f.Pixels)
            {
                if (c.A == 0) continue;
                h[c.Argb] = h.GetValueOrDefault(c.Argb) + 1;
                n++;
            }
            foreach (var k in h.Keys.ToList()) h[k] /= Math.Max(1, n);
            return h;
        }).ToList();
        double sum = 0;
        for (int i = 0; i + 1 < hists.Count; i++)
        {
            double inter = 0;
            foreach (var (k, v) in hists[i])
                inter += Math.Min(v, hists[i + 1].GetValueOrDefault(k));
            sum += inter;
        }
        return sum / (hists.Count - 1);
    }
}
