using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;

namespace Chickxel.Core.Model;

/// <summary>
/// 타임랩스 한 장: 찍을 때 한 번 압축한 PNG(캔버스 1배 합성 그림)와 그 크기·픽셀 해시. 만든 뒤 고치지 않는다(저장·사본이 같은 바이트를 같이 씀).
/// </summary>
public sealed class TimelapseShot
{
    internal TimelapseShot(int width, int height, ulong hash, byte[] png)
    {
        Width = width;
        Height = height;
        Hash = hash;
        Png = png;
    }

    public int Width { get; }
    public int Height { get; }

    /// <summary>픽셀 내용 해시(직전 장과 같은 그림인지 볼 때 — <see cref="HashOf"/>).</summary>
    public ulong Hash { get; }

    /// <summary>PNG 바이트(그대로 — 고치지 말 것).</summary>
    public byte[] Png { get; }

    /// <summary>그림을 한 장으로 압축한다.</summary>
    public static TimelapseShot Of(PixelImage image) => new(image.Width, image.Height, HashOf(image), Encode(image));

    /// <summary>PNG를 풀어 그림으로. 손상됐으면 <see cref="InvalidDataException"/>.</summary>
    public PixelImage Decode()
    {
        using var ms = new MemoryStream(Png, writable: false);
        return PngIO.Load(ms);
    }

    internal static byte[] Encode(PixelImage image)
    {
        using var ms = new MemoryStream();
        PngIO.Save(image, ms);
        return ms.ToArray();
    }

    /// <summary>픽셀 배열의 해시(SHA-256 앞 8바이트).</summary>
    internal static ulong HashOf(PixelImage image)
    {
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(MemoryMarshal.AsBytes(image.Pixels.AsSpan()), hash);
        return BinaryPrimitives.ReadUInt64LittleEndian(hash);
    }
}

/// <summary>
/// 그리는 과정 기록(타임랩스). 실행취소 기록에 새 단계가 쌓일 때마다(획 확정·붙여넣기·변형·레이어 조작 등 문서를 바꾸는 모든 동작) 편집 중인 프레임
/// (<see cref="Frame"/>)의 합성 그림(효과·지금 스킨 포함, 캔버스 1배)을 한 장 남긴다. 직전 장과 같은 그림은 남기지 않는다.
/// <list type="bullet">
/// <item>실행취소하면 그 단계에서 찍은 장이 빠지고 다시 실행하면 돌아온다(새 편집으로 다시 실행 목록이 지워지면 함께 버림) — 실수한 획이 영상에 남지 않는다.
/// 이 연결은 장을 찍은 실행 중에만 있다(파일에서 읽은 장은 되돌려도 남는다).</item>
/// <item>장은 찍을 때 한 번 PNG로 압축해 바이트로만 둔다(풀린 그림을 쌓지 않음). 해시·압축은 작업 스레드에서 하고, 합성은 계산량이
/// <see cref="SyncWork"/> 이하면 부른 스레드에서 바로(그 순간의 그림 그대로), 넘으면 순서표만 만들어 작업 스레드에서 한다 — 그리는 동안 문서가 바뀌었으면
/// 섞였을 수 있어 그 장은 버린다(다음 변경이 다시 찍음).</item>
/// <item>한도(<see cref="MaxShots"/>장·<see cref="MaxBytes"/>바이트)를 넘으면 한 장 걸러 솎고 그 뒤로는 변경 <see cref="Stride"/>번마다 한 장만 찍어
/// 전체 구간이 고르게 남는다. 캔버스가 <see cref="ThrottlePixels"/>보다 크면 최소 간격(<see cref="ThrottleMsPerMegapixel"/>)을 둔다.</item>
/// </list>
/// 찍기·켜고 끄기·<see cref="Frame"/>은 프로젝트를 고치는 스레드(UI)에서만 부르고, 읽기(<see cref="Snapshot"/> 등)는 아무 스레드에서나 된다.
/// </summary>
public sealed class TimelapseRecorder
{
    /// <summary>남기는 장 수 한도.</summary>
    public const int MaxShots = 4000;

    /// <summary>남기는 장의 PNG 바이트 합 한도.</summary>
    public const long MaxBytes = 16L << 20;

    /// <summary>합성 계산량(<see cref="RenderPlan.EstimatedWork"/>)이 이 이하면 부른 스레드에서 바로 합성한다.</summary>
    internal const long SyncWork = 1L << 20;

    /// <summary>캔버스 픽셀 수가 이보다 크면 찍는 사이에 최소 간격을 둔다.</summary>
    internal const long ThrottlePixels = 1L << 20;

    /// <summary>큰 캔버스의 최소 간격: 백만 픽셀마다 이만큼(ms).</summary>
    internal const int ThrottleMsPerMegapixel = 250;

    /// <summary>압축을 기다리는 그림의 픽셀 수 한도(넘으면 기다리던 마지막 그림을 새 그림으로 바꿈).</summary>
    private const long MaxQueuedPixels = 16L << 20;

    /// <summary>열린 묶음 안에서 찍은 장의 임시 주인(묶음이 닫히면 그 묶음 단계로 바뀜).</summary>
    private const long GroupOwner = -1;

    private readonly SpriteProject _project;
    private readonly object _gate = new();
    /// <summary>남은 장(오래된 것부터)과 그 장을 찍은 실행취소 단계 번호(0 = 없음).</summary>
    private readonly List<(TimelapseShot Shot, long Owner)> _shots = [];
    /// <summary>실행취소로 빠진 장(다시 실행하면 돌아옴).</summary>
    private readonly List<(TimelapseShot Shot, long Owner)> _undone = [];
    private readonly List<Job> _queue = [];
    private Job? _current;
    private bool _pumping;
    private long _bytes, _undoneBytes, _queuedPixels;
    private int _stride = 1, _skipped;
    private bool _enabled;
    /// <summary>기다리거나 그리는 중인 작업 스레드 합성 수(없으면 변경 알림을 세지 않음).</summary>
    private volatile int _renders;

    // 실행취소 기록 따라가기(UI 스레드)
    private readonly ConditionalWeakTable<IUndoCommand, StrongBox<long>> _ids = new();
    private long _lastId;
    private IUndoCommand? _top, _redoTop;
    private bool _wasGrouping;
    private long _notBefore;

    /// <summary>이 문서의 장 수 한도(<see cref="MaxShots"/>).</summary>
    internal int ShotLimit { get; set; } = MaxShots;

    /// <summary>이 문서의 바이트 한도(<see cref="MaxBytes"/>).</summary>
    internal long ByteLimit { get; set; } = MaxBytes;

    /// <summary>시각(ms) — 큰 캔버스의 최소 간격 계산용.</summary>
    internal Func<long> Clock { get; set; } = static () => Environment.TickCount64;

    internal TimelapseRecorder(SpriteProject project)
    {
        _project = project;
        _top = project.History.UndoTop;
        _redoTop = project.History.RedoTop;
        project.History.Changed += OnHistoryChanged;
        project.Changed += OnProjectChanged;
    }

    /// <summary>장 수·켜짐이 바뀌면 발생(작업 스레드에서도 불림).</summary>
    public event EventHandler? Changed;

    /// <summary>
    /// 기록할지. 켜는 순간 지금 그림을 한 장 찍는다(가져온 그림에서 시작한 문서의 첫 장 — 아직 장이 없고 그림이 비어 있으면 찍지 않음).
    /// 끄면 새로 찍지 않을 뿐 남은 장은 그대로다.
    /// </summary>
    public bool Enabled
    {
        get => _enabled;
        set
        {
            Initialized = true;
            if (_enabled == value) return;
            _enabled = value;
            if (value) Capture(0, first: true);
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>켜고 끄기를 이미 정했는지(파일에서 읽었거나 <see cref="Enabled"/>를 넣음) — 아니면 앱이 새 문서 기본값을 넣는다.</summary>
    public bool Initialized { get; private set; }

    /// <summary>찍을 프레임 번호(편집 중인 프레임 — 범위를 벗어나면 찍을 때 맞춤).</summary>
    public int Frame { get; set; }

    /// <summary>남은 장 수(압축 중인 것은 빼고).</summary>
    public int ShotCount
    {
        get { lock (_gate) return _shots.Count; }
    }

    /// <summary>남은 장의 PNG 바이트 합.</summary>
    public long ByteCount
    {
        get { lock (_gate) return _bytes; }
    }

    /// <summary>변경 몇 번마다 한 장을 찍는지(솎을 때마다 두 배).</summary>
    public int Stride
    {
        get { lock (_gate) return _stride; }
    }

    /// <summary>남은 장의 사본(오래된 것부터).</summary>
    public TimelapseShot[] Snapshot()
    {
        lock (_gate) return [.. _shots.Select(s => s.Shot)];
    }

    /// <summary>기다리는 합성·압축이 끝날 때까지 기다린다(저장·내보내기 전). 아무 스레드에서나.</summary>
    public void WaitIdle()
    {
        lock (_gate)
            while (_pumping) Monitor.Wait(_gate);
    }

    /// <summary>기록을 모두 지운다(되돌릴 수 없음). 켜짐은 그대로.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            _shots.Clear();
            _undone.Clear();
            _bytes = _undoneBytes = 0;
            _stride = 1;
            _skipped = 0;
            foreach (var job in _queue) job.State = JobState.Dropped;
            if (_current is not null) _current.State = JobState.Dropped;
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>다른 문서의 기록(켜짐·간격·남은 장 — 장 바이트는 같이 씀)으로 바꾼다. 저장용 사본, 문서를 새 인스턴스로 바꿀 때.</summary>
    public void CopyFrom(TimelapseRecorder other)
    {
        bool enabled;
        int stride;
        TimelapseShot[] shots;
        lock (other._gate)
        {
            enabled = other._enabled;
            stride = other._stride;
            shots = [.. other._shots.Select(s => s.Shot)];
        }
        Load(enabled, stride, shots);
    }

    /// <summary>파일에서 읽은 상태로 바꾼다(찍지 않음).</summary>
    internal void Load(bool enabled, int stride, IReadOnlyList<TimelapseShot> shots)
    {
        lock (_gate)
        {
            _shots.Clear();
            _undone.Clear();
            _undoneBytes = 0;
            foreach (var job in _queue) job.State = JobState.Dropped;
            if (_current is not null) _current.State = JobState.Dropped;
            _shots.AddRange(shots.Select(s => (s, 0L)));
            _bytes = shots.Sum(s => (long)s.Png.Length);
            _stride = Math.Max(1, stride);
            _skipped = 0;
        }
        _enabled = enabled;
        Initialized = true;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    // ───────────── 실행취소 기록 따라가기 ─────────────

    private long IdOf(IUndoCommand? command) => command is null ? 0 : _ids.GetValue(command, _ => new StrongBox<long>(++_lastId)).Value;

    /// <summary>
    /// 실행취소 기록이 바뀜: 되돌렸으면 그 단계의 장을 빼 두고, 다시 실행했으면 돌려놓고, 새 단계면(문서는 이미 그 상태) 한 장 찍는다.
    /// 묶음 안의 기록은 묶음이 닫힐 때 그 묶음 단계의 장이 된다.
    /// </summary>
    private void OnHistoryChanged(object? sender, EventArgs e)
    {
        var history = _project.History;
        var (prevTop, prevRedo, wasGrouping) = (_top, _redoTop, _wasGrouping);
        var top = _top = history.UndoTop;
        var redo = _redoTop = history.RedoTop;
        bool grouping = _wasGrouping = history.IsGrouping;
        if (redo is not null && ReferenceEquals(redo, prevTop) && !ReferenceEquals(top, prevTop))
        {
            Move(IdOf(redo), undo: true);
            return;
        }
        if (top is not null && ReferenceEquals(top, prevRedo) && !ReferenceEquals(top, prevTop))
        {
            Move(IdOf(top), undo: false);
            return;
        }
        lock (_gate)
        {
            if (history.RedoCount == 0) DropUndone();
            if (!grouping) Retag(GroupOwner, IdOf(top));
        }
        // 묶음이 닫힌 알림은 새 변경이 아니다(안의 기록마다 이미 찍음)
        if (history.RedoCount > 0 || wasGrouping && !grouping) return;
        if (grouping) Capture(GroupOwner);
        else if (top is not null && !ReferenceEquals(top, prevTop)) Capture(IdOf(top));
    }

    /// <summary>단계 <paramref name="owner"/>의 장을 빼 두거나(<paramref name="undo"/>) 돌려놓는다. 압축 중인 장도 같이.</summary>
    private void Move(long owner, bool undo)
    {
        bool moved = false;
        lock (_gate)
        {
            var (from, to) = undo ? (_shots, _undone) : (_undone, _shots);
            for (int i = 0; i < from.Count; i++)
            {
                if (from[i].Owner != owner) continue;
                to.Add(from[i]);
                long size = from[i].Shot.Png.Length;
                _bytes += undo ? -size : size;
                _undoneBytes += undo ? size : -size;
                from.RemoveAt(i--);
                moved = true;
            }
            foreach (var job in Jobs())
                if (job.Owner == owner && job.State != JobState.Dropped) job.State = undo ? JobState.Undone : JobState.Live;
            // 빼 둔 장은 한도만큼만(오래된 것부터 버림)
            while (_undoneBytes > ByteLimit && _undone.Count > 0)
            {
                _undoneBytes -= _undone[0].Shot.Png.Length;
                _undone.RemoveAt(0);
            }
            if (!undo) Thin();
        }
        if (moved) Changed?.Invoke(this, EventArgs.Empty);
    }

    private IEnumerable<Job> Jobs() => _current is null ? _queue : _queue.Prepend(_current);

    private void DropUndone()
    {
        _undone.Clear();
        _undoneBytes = 0;
        foreach (var job in Jobs())
            if (job.State == JobState.Undone) job.State = JobState.Dropped;
    }

    private void Retag(long from, long to)
    {
        for (int i = 0; i < _shots.Count; i++)
            if (_shots[i].Owner == from) _shots[i] = (_shots[i].Shot, to);
        for (int i = 0; i < _undone.Count; i++)
            if (_undone[i].Owner == from) _undone[i] = (_undone[i].Shot, to);
        foreach (var job in Jobs())
            if (job.Owner == from) job.Owner = to;
    }

    /// <summary>작업 스레드 합성이 기다리는 동안의 변경 알림을 센다(그리는 동안 문서가 바뀌었는지 — <see cref="Job.Notifies"/>).</summary>
    private void OnProjectChanged(object? sender, ProjectChangedEventArgs e)
    {
        if (_renders == 0) return;
        lock (_gate)
            foreach (var job in Jobs())
                if (job.Plan is not null) job.Notifies++;
    }

    // ───────────── 찍기 ─────────────

    private enum JobState { Live, Undone, Dropped }

    /// <summary>찍을 한 장: 이미 합성한 그림(<see cref="Image"/>) 또는 작업 스레드에서 그릴 순서표(<see cref="Plan"/>).</summary>
    private sealed class Job(long owner)
    {
        public long Owner = owner;
        public JobState State;
        public PixelImage? Image;
        public RenderPlan? Plan;
        /// <summary>
        /// 만든 뒤에 온 프로젝트 변경 알림 수. 기록을 넣은 동작이 곧바로 보내는 알림 하나까지는 같은 변경이고, 그보다 많으면 그 사이 문서가 또 바뀐 것이다.
        /// </summary>
        public int Notifies;
    }

    /// <summary>지금 그림을 한 장 찍는다(<paramref name="first"/>: 켜는 순간의 첫 장 — 간격·솎기 없이). 아직 장이 없고 그림이 비었으면 남기지 않는다.</summary>
    private void Capture(long owner, bool first = false)
    {
        if (!_enabled || _project.Frames.Count == 0 || _project.Layers.Count == 0) return;
        if (!first)
        {
            long pixels = (long)_project.Width * _project.Height, now = 0;
            bool throttled = pixels > ThrottlePixels;
            if (throttled && (now = Clock()) < _notBefore) return;
            lock (_gate)
            {
                if (++_skipped < _stride) return;
                _skipped = 0;
            }
            if (throttled) _notBefore = now + pixels * ThrottleMsPerMegapixel / (1 << 20);
        }
        var plan = _project.PlanFrame(Math.Clamp(Frame, 0, _project.Frames.Count - 1));
        var job = new Job(owner);
        if (plan.EstimatedWork <= SyncWork && !plan.RunsScripts) job.Image = plan.Render();
        else job.Plan = plan;
        lock (_gate)
        {
            if (job.Plan is not null)
            {
                // 기다리던 큰 합성은 낡았다 — 새것 하나만 남긴다
                for (int i = _queue.Count - 1; i >= 0; i--)
                    if (_queue[i].Plan is not null) RemoveQueued(i);
                _renders++;
            }
            else
            {
                long pixels = (long)job.Image!.Width * job.Image.Height;
                while (_queuedPixels + pixels > MaxQueuedPixels && _queue.FindLastIndex(j => j.Image is not null) is >= 0 and var last) RemoveQueued(last);
                _queuedPixels += pixels;
            }
            _queue.Add(job);
            if (_pumping) return;
            _pumping = true;
        }
        Task.Run(Pump);
    }

    private void RemoveQueued(int index)
    {
        var job = _queue[index];
        _queue.RemoveAt(index);
        if (job.Plan is not null) _renders--;
        else _queuedPixels -= (long)job.Image!.Width * job.Image.Height;
    }

    /// <summary>기다리는 장을 차례로 해시·압축해 넣는다(작업 스레드 하나). 실패하면 그 장만 버리고 멈춘다 — 다음에 찍을 때 다시 돈다.</summary>
    private void Pump()
    {
        while (true)
        {
            Job job;
            lock (_gate)
            {
                _current = null;
                if (_queue.Count == 0)
                {
                    _pumping = false;
                    Monitor.PulseAll(_gate);
                    return;
                }
                job = _queue[0];
                RemoveQueued(0);
                if (job.Plan is not null) _renders++; // 그리는 동안에도 알림을 센다
                _current = job;
            }
            bool done = false;
            try
            {
                done = Process(job);
            }
            finally
            {
                lock (_gate)
                {
                    if (job.Plan is not null) _renders--;
                    if (!done)
                    {
                        _current = null;
                        _pumping = false;
                        Monitor.PulseAll(_gate);
                    }
                }
            }
        }
    }

    /// <summary>한 장을 만들어 넣는다(버렸어도 true — false는 예외로 끝나지 못한 것).</summary>
    private bool Process(Job job)
    {
        PixelImage image;
        if (job.Image is { } ready) image = ready;
        else
        {
            lock (_gate)
                if (job.State == JobState.Dropped || job.Notifies > 1) return true;
            image = job.Plan!.Render();
            // 셀 픽셀을 참조로 읽으므로 그리는 동안 문서가 바뀌었거나 획이 열려 있으면 섞였을 수 있다
            lock (_gate)
                if (job.Notifies > 1 || _project.IsStrokeActive) return true;
        }
        ulong hash = TimelapseShot.HashOf(image);
        lock (_gate)
            if (!Wanted(job, image, hash)) return true;
        var png = TimelapseShot.Encode(image);
        if (png.Length > ByteLimit) return true;
        var shot = new TimelapseShot(image.Width, image.Height, hash, png);
        lock (_gate)
        {
            if (!Wanted(job, image, hash)) return true;
            if (job.State == JobState.Undone)
            {
                _undone.Add((shot, job.Owner));
                _undoneBytes += png.Length;
                return true;
            }
            _shots.Add((shot, job.Owner));
            _bytes += png.Length;
            Thin();
        }
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>이 장을 남길지: 버려진 작업이 아니고, 남아 있는 마지막 장과 다른 그림이고, 첫 장이면 빈 그림이 아닐 것(빈 캔버스로 시작하지 않음).</summary>
    private bool Wanted(Job job, PixelImage image, ulong hash)
    {
        if (job.State == JobState.Dropped) return false;
        if (job.State == JobState.Undone) return true;
        if (_shots.Count == 0) return !image.IsBlank();
        var last = _shots[^1].Shot;
        return last.Hash != hash || last.Width != image.Width || last.Height != image.Height;
    }

    /// <summary>
    /// 한도를 넘으면 한 장 걸러 솎고(처음·마지막 장은 남김) 찍는 간격을 두 배로 한다. 두 장 이하인데도 바이트 한도를 넘으면 오래된 장을 버린다.
    /// </summary>
    private void Thin()
    {
        while (_shots.Count > ShotLimit || _bytes > ByteLimit)
        {
            if (_shots.Count <= 2)
            {
                if (_shots.Count < 2) return;
                _bytes -= _shots[0].Shot.Png.Length;
                _shots.RemoveAt(0);
                continue;
            }
            int kept = 0;
            for (int i = 0; i < _shots.Count; i++)
            {
                if (i % 2 == 0 || i == _shots.Count - 1) _shots[kept++] = _shots[i];
                else _bytes -= _shots[i].Shot.Png.Length;
            }
            _shots.RemoveRange(kept, _shots.Count - kept);
            if (_stride < 1 << 20) _stride *= 2;
        }
    }
}
