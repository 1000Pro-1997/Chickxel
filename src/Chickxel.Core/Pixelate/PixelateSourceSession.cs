using System.Drawing;
using Chickxel.Core.Model;

namespace Chickxel.Core.Pixelate;

/// <summary>
/// 픽셀로 정리 창의 원본 하나에서 나온 준비 상태: 준비한 결과들(배경 지우기·프레임 나누기 설정마다 하나 — <see cref="Get"/>), 원본 보기에 보이는 준비 결과(<see cref="Prepared"/>),
/// 마지막으로 적용한 나누기(<see cref="AppliedFrames"/>)와 직접 고친 슬롯(<see cref="ManualRegions"/>), 붓으로 고친 외곽선(<see cref="OutlineEdits"/>). 원본을 바꾸면 <see cref="Reset"/>.
/// <see cref="Get"/>·<see cref="Find"/>·<see cref="Attach"/>는 작업 스레드에서 불러도 되고, 나머지는 화면 스레드에서만 쓴다.
/// </summary>
public sealed class PixelateSourceSession
{
    /// <summary>준비 결과를 기억해 둘 기본 수(원본 크기 배열 여러 벌씩이라 많이 두지 않음).</summary>
    public const int DefaultCapacity = 8;

    private readonly int _capacity;
    private readonly Func<PixelImage, PixelateSettings, PixelateSource> _prepare;
    /// <summary>
    /// 지금 원본으로 준비한 결과들: 후보 준비·최적화·색 판정이 같은 설정이면 다시 쓴다. 작업 스레드도 더하므로 잠가서 쓴다.
    /// 가장 오래 안 쓴 것이 앞(<see cref="_capacity"/>개 넘으면 앞에서 버림 — 버린 설정은 다시 준비).
    /// </summary>
    private readonly List<PixelateSource> _sources = [];
    /// <summary>준비 중인 일(<see cref="PixelateSource.KeyFor"/>마다 하나 — 같은 설정을 동시에 찾으면 먼저 시작한 준비를 기다림). <see cref="_sources"/>로 잠근다.</summary>
    private readonly Dictionary<(PixelImage Image, BackgroundSettings Background, FrameSettings Frames), Lazy<PixelateSource>> _preparing = [];
    private volatile OutlineEdits? _outlineEdits;

    /// <param name="capacity">준비 결과를 기억해 둘 수.</param>
    /// <param name="prepare">준비 방법(null = <see cref="PixelateSource.Prepare"/>).</param>
    public PixelateSourceSession(int capacity = DefaultCapacity, Func<PixelImage, PixelateSettings, PixelateSource>? prepare = null)
    {
        _capacity = Math.Max(1, capacity);
        _prepare = prepare ?? PixelateSource.Prepare;
    }

    /// <summary>원본 보기에 보이는 준비 결과(배경 지운 모습·외곽선 붓의 기준, null = 아직 없음).</summary>
    public PixelateSource? Prepared { get; set; }

    /// <summary>현재 원본에 마지막으로 적용한 나누기(슬롯은 원본 px). 화면의 나누기 입력과 별개이며 원본 교체·'프레임 나누기 적용' 뒤 첫 준비(<see cref="SetPrepared"/>)에서만 새로 만든다.</summary>
    public FrameSettings? AppliedFrames { get; private set; }

    /// <summary>화면 설정에 남길 직접 편집한 슬롯(null = 프레임 나누기 입력값만 저장).</summary>
    public IReadOnlyList<FrameSlot>? ManualRegions { get; set; }

    /// <summary>
    /// 지금 원본에서 붓으로 고친 외곽선(원본 px, null = 없음). 바꾸면 준비한 모든 결과에 붙이고(<see cref="Attach"/>), 새로 준비하는 결과에도 붙는다.
    /// 작업 스레드는 참조만 읽는다.
    /// </summary>
    public OutlineEdits? OutlineEdits
    {
        get => _outlineEdits;
        set
        {
            _outlineEdits = value;
            lock (_sources)
                foreach (var s in _sources) Attach(s);
        }
    }

    /// <summary>원본을 바꿈: 원본에서 나온 것(준비 결과·준비 중인 일·적용한 나누기·고친 슬롯·고친 외곽선)을 모두 비운다. 그때 준비 중이던 결과는 끝나도 기억하지 않는다.</summary>
    public void Reset()
    {
        ManualRegions = null;
        AppliedFrames = null;
        Prepared = null;
        lock (_sources)
        {
            _sources.Clear();
            _preparing.Clear();
        }
        // 고친 외곽선은 그 원본의 것.
        _outlineEdits = null;
    }

    /// <summary>'프레임 나누기 적용': 적용한 나누기·고친 슬롯·보이는 준비 결과를 비운다(다음 준비에서 화면의 나누기 입력으로 새로 나눔).</summary>
    public void ResetFrames()
    {
        ManualRegions = null;
        AppliedFrames = null;
        Prepared = null;
    }

    /// <summary>
    /// 준비가 끝난 결과를 원본 보기에 보일 것으로: 아직 적용한 나누기가 없으면 그 결과가 나눈 자리(<see cref="FrameRegion.Slot"/>)를 적용한 나누기의 슬롯으로 정한다.
    /// </summary>
    public void SetPrepared(PixelateSource src)
    {
        Prepared = src;
        AppliedFrames ??= src.FrameSettings with { ManualRegions = src.Split.Frames.Select(f =>
        {
            var r = f.Slot;
            return new FrameSlot(r.X, r.Y, r.Width, r.Height);
        }).ToArray() };
    }

    /// <summary>
    /// 원본 보기에서 적용한 슬롯 하나를 <paramref name="rectangle"/>로 고친다(편집 기준은 후보의 잘린 칸이 아닌 화면에 보이는 적용 슬롯). 보이는 준비 결과가 없거나
    /// 적용한 슬롯 밖이면 false(바꾸지 않음).
    /// </summary>
    public bool EditFrame(int index, Rectangle rectangle)
    {
        if (Prepared is null || AppliedFrames?.ManualRegions is not { } active || index < 0 || index >= active.Count) return false;
        var slots = active.ToArray();
        slots[index] = new FrameSlot(rectangle.X, rectangle.Y, rectangle.Width, rectangle.Height);
        ManualRegions = slots;
        AppliedFrames = AppliedFrames with { ManualRegions = slots };
        return true;
    }

    /// <summary>준비·최적화에는 화면의 미적용 나누기 값 대신 마지막으로 적용한 슬롯을 사용한다(맞추기·공통 캔버스는 <paramref name="settings"/> 그대로).</summary>
    public PixelateSettings WithAppliedFrames(PixelateSettings settings)
        => AppliedFrames is { } applied
            ? settings with { Frames = applied with { Align = settings.Frames.Align, CommonCanvas = settings.Frames.CommonCanvas } }
            : settings;

    /// <summary>적용한 슬롯의 사각형(원본 px, 적용한 나누기가 없으면 비어 있음).</summary>
    public Rectangle[] AppliedRects()
        => AppliedFrames?.ManualRegions is { } regions ? regions.Select(r => new Rectangle(r.X, r.Y, r.Width, r.Height)).ToArray() : [];

    /// <summary>적용한 나누기의 프레임 수(원본 격자 프레임 수가 있으면 그것까지만, 없으면 0) — 뽑아서 찾을 프레임을 고르는 기준.</summary>
    public int AppliedFrameCount
        => AppliedFrames is { ManualRegions: { } regions } applied
            ? applied.SourceFrames > 0 ? Math.Min(applied.SourceFrames, regions.Count) : regions.Count
            : 0;

    /// <summary>
    /// 원본 보기의 붓질 하나: 보이는 준비 결과 크기의 고친 외곽선에 칠해 담고 모든 준비 결과에 붙인다(다 지워지면 null). 보이는 준비 결과가 없으면 false.
    /// </summary>
    public bool PaintOutline(IReadOnlyList<(int X, int Y)> centers, int radius, sbyte value)
    {
        if (Prepared is not { } src) return false;
        int width = src.Cleaned.Width, height = src.Cleaned.Height;
        var basis = _outlineEdits is { } old && old.Width == width && old.Height == height ? old : OutlineEdits.Empty(width, height);
        var edits = basis.Paint(centers, radius, value);
        OutlineEdits = edits.IsEmpty ? null : edits;
        return true;
    }

    /// <summary>고친 외곽선을 <paramref name="src"/>에 붙인다(크기가 다른 준비 결과면 뗀다). 작업 스레드에서도 부른다.</summary>
    public PixelateSource Attach(PixelateSource src)
    {
        var edits = _outlineEdits;
        src.OutlineEdits = edits is not null && edits.Width == src.Cleaned.Width && edits.Height == src.Cleaned.Height ? edits : null;
        return src;
    }

    /// <summary><paramref name="image"/>(지금 원본)으로 <paramref name="s"/>의 배경 지우기·프레임 나누기 설정대로 준비한 결과, 없으면 null. 찾으면 가장 최근에 쓴 것으로.</summary>
    public PixelateSource? Find(PixelImage image, PixelateSettings s)
    {
        lock (_sources) return FindLocked(image, s);
    }

    /// <summary><see cref="Find"/>를 잠근 채로: 찾으면 가장 최근에 쓴 것으로(목록 끝으로) 옮긴다.</summary>
    private PixelateSource? FindLocked(PixelImage image, PixelateSettings s)
    {
        int i = _sources.FindIndex(x => ReferenceEquals(x.Original, image) && x.Matches(s));
        if (i < 0) return null;
        var hit = _sources[i];
        if (i != _sources.Count - 1)
        {
            _sources.RemoveAt(i);
            _sources.Add(hit);
        }
        return hit;
    }

    /// <summary>
    /// <paramref name="s"/>에 쓸 준비 결과: 이미 준비한 것이 있으면 그것, 없으면 준비해 기억한다(작업 스레드에서 불러도 됨 — 준비는 잠그지 않고 하고,
    /// 같은 설정을 준비하는 중이면 그 준비를 기다려 같은 결과를 쓴다). 새로 더할 때 고친 외곽선(<see cref="OutlineEdits"/>)을 붙인다 —
    /// 이미 더한 것은 <see cref="OutlineEdits"/>를 바꿀 때 맞춘다. 준비하다 실패하면 그 예외를 기다리던 쪽에도 던지고, 다음에 부르면 다시 준비한다.
    /// </summary>
    public PixelateSource Get(PixelImage image, PixelateSettings s)
    {
        Lazy<PixelateSource> work;
        lock (_sources)
        {
            if (FindLocked(image, s) is { } hit) return hit;
            var key = PixelateSource.KeyFor(image, s);
            if (!_preparing.TryGetValue(key, out var pending))
            {
                Lazy<PixelateSource>? mine = null;
                mine = new Lazy<PixelateSource>(() => Make(key, mine!), LazyThreadSafetyMode.ExecutionAndPublication);
                _preparing[key] = pending = mine;
            }
            work = pending;
        }
        return work.Value;

        PixelateSource Make((PixelImage Image, BackgroundSettings Background, FrameSettings Frames) key, Lazy<PixelateSource> mine)
        {
            // 준비 중 목록에서 뺀다(아직 이 준비가 들어 있을 때만 true — 그동안 원본을 바꿔 비웠으면 false).
            bool Forget()
            {
                if (!_preparing.TryGetValue(key, out var current) || !ReferenceEquals(current, mine)) return false;
                _preparing.Remove(key);
                return true;
            }
            PixelateSource made;
            try
            {
                made = _prepare(image, s);
            }
            catch
            {
                lock (_sources) Forget();
                throw;
            }
            // 준비 중 목록에서 빼는 것과 결과 목록에 더하는 것을 한 번에 잠가, 그 사이에 같은 설정을 다시 준비하지 않게.
            lock (_sources)
            {
                Attach(made);
                if (Forget())
                {
                    _sources.Add(made);
                    if (_sources.Count > _capacity) _sources.RemoveAt(0);
                }
            }
            return made;
        }
    }
}
