using System.Diagnostics;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>
/// 복구 저장 보관소(<see cref="RecoveryStore"/>, <c>&lt;설정 폴더&gt;/Chickxel/Recovery</c>)를 열린 문서에 잇는다. 문서마다 사본 하나:
/// 지금 상태의 사본을 UI 스레드에서 만들고(셀 복사) 작업 한 줄(백그라운드)에서 차례대로 쓴다 — 쓰는 동안에도 편집을 막지 않는다.
/// 저장해 수정됨이 꺼지면 사본을 지우고, 저장하지 않고 닫으면 보관함으로 옮긴다. 쓰기 실패 알림(<see cref="Failed"/>)만 작업 스레드에서 오고
/// 나머지는 UI 스레드에서만 부른다.
/// </summary>
internal sealed class RecoveryKeeper(string root)
{
    /// <summary>열린 문서의 사본 상태.</summary>
    private sealed class Tracked(string id)
    {
        public readonly string Id = id;
        /// <summary>보관소에 사본이 있다(쓰기를 줄에 세웠거나 되살려 가져왔다).</summary>
        public bool HasCopy;
        /// <summary>마지막으로 사본을 만든 프로젝트 인스턴스와 그때의 <see cref="SpriteProject.ChangeStamp"/>.</summary>
        public SpriteProject? Project;
        public long Stamp;
        /// <summary>수정됨이 꺼지는지 지켜보는 프로젝트와 그 처리기.</summary>
        public SpriteProject? Watched;
        public EventHandler? OnDirty;
        /// <summary>되살린 문서가 원래 가리키던 파일(사본 정보에 계속 적는다 — 되살린 문서는 경로가 없다). 없으면 null.</summary>
        public string? Origin;
    }

    private readonly Dictionary<OpenDocument, Tracked> _docs = new(ReferenceEqualityComparer.Instance);
    private readonly object _lock = new();
    private Task _tail = Task.CompletedTask;
    private int _writing, _writes;
    private long _lastCost;

    public RecoveryStore Store { get; } = new(root);

    /// <summary>사본을 쓰지 못했다(작업 스레드에서 발생).</summary>
    public event Action<Exception>? Failed;

    /// <summary>줄에 선(쓰는 중인) 사본 쓰기가 있는지.</summary>
    public bool IsWriting => Volatile.Read(ref _writing) > 0;

    /// <summary>
    /// 마지막 사본 하나를 만들고 쓰는 데 걸린 시간(큰 문서는 그만큼 띄엄띄엄 쓰게). 실행의 첫 쓰기는 재지 않는다 — 처음 도는 코드라 오래 걸려
    /// 문서 크기를 말해 주지 않는다.
    /// </summary>
    public TimeSpan LastCost => Stopwatch.GetElapsedTime(0, Interlocked.Read(ref _lastCost));

    private void Enqueue(Action work)
    {
        lock (_lock)
            _tail = _tail.ContinueWith(_ =>
            {
                try
                {
                    work();
                }
                catch (Exception ex)
                {
                    // 사본 쓰기는 효과 계산(썸네일)까지 하므로 저장(ProjectSaveJob.Run)처럼 모든 실패를 받아 알린다 — 복구 저장 실패로 앱이 끝나면 안 된다.
                    Failed?.Invoke(ex);
                }
            }, TaskScheduler.Default);
    }

    /// <summary>문서의 사본 정보: 탭 제목, 임시 제목, 가리키던 파일(연 그림·영상, 없으면 프로젝트 파일 — 되살린 문서면 원래 가리키던 파일), 크기.</summary>
    private static RecoveryInfo Describe(OpenDocument doc, Tracked t)
    {
        var p = doc.Project;
        var path = doc.DiskPath;
        return new RecoveryInfo(path is null ? p.DisplayName : Path.GetFileName(path), p.TempTitle, path ?? t.Origin, DateTime.UtcNow,
            p.Width, p.Height, p.Frames.Count, p.Layers.Count);
    }

    private Tracked TrackedOf(OpenDocument doc)
    {
        if (!_docs.TryGetValue(doc, out var t)) _docs[doc] = t = new Tracked(RecoveryStore.NewId());
        return t;
    }

    /// <summary>문서의 프로젝트(되돌리기·프레임 나누기로 인스턴스가 바뀔 수 있음)의 수정됨이 꺼지면(저장함) 사본을 바로 지운다.</summary>
    private void Watch(OpenDocument doc, Tracked t)
    {
        var p = doc.Project;
        if (ReferenceEquals(t.Watched, p)) return;
        Unwatch(t);
        t.OnDirty = (_, _) =>
        {
            if (!p.IsDirty && ReferenceEquals(doc.Project, p)) Drop(doc);
        };
        t.Watched = p;
        p.DirtyChanged += t.OnDirty;
    }

    private static void Unwatch(Tracked t)
    {
        if (t.Watched is { } old) old.DirtyChanged -= t.OnDirty;
        t.Watched = null;
        t.OnDirty = null;
    }

    /// <summary>
    /// 문서가 마지막 사본 뒤로 바뀌었으면 지금 상태의 사본을 만들어(UI 스레드, 셀 복사) 쓰기를 줄에 세운다. 세웠으면 true.
    /// 그리는 중이 아닐 때 부른다(자동 저장과 같은 조건).
    /// </summary>
    public bool Save(OpenDocument doc)
    {
        var t = TrackedOf(doc);
        var p = doc.Project;
        Watch(doc, t);
        if (t.HasCopy && ReferenceEquals(t.Project, p) && t.Stamp == p.ChangeStamp) return false;
        long started = Stopwatch.GetTimestamp();
        var copy = ProjectIO.SnapshotForRecovery(p, App.PathCipher);
        long copied = Stopwatch.GetTimestamp() - started;
        t.HasCopy = true;
        t.Project = p;
        t.Stamp = p.ChangeStamp;
        var (id, info) = (t.Id, Describe(doc, t));
        Interlocked.Increment(ref _writing);
        Enqueue(() =>
        {
            long writeStarted = Stopwatch.GetTimestamp();
            try
            {
                Store.Write(id, info, stream => ProjectIO.Save(copy, stream, App.PathCipher));
            }
            finally
            {
                if (Interlocked.Increment(ref _writes) > 1) Interlocked.Exchange(ref _lastCost, copied + Stopwatch.GetTimestamp() - writeStarted);
                Interlocked.Decrement(ref _writing);
            }
        });
        return true;
    }

    /// <summary>
    /// 앱이 끝나기 직전(비상 저장): 사본을 거치지 않고 문서를 바로 쓴다(UI 스레드 — 끝날 때까지 기다림). 쓰는 중이던 앞 사본보다 이것이 남는다.
    /// 썼으면 true.
    /// </summary>
    public bool SaveNow(OpenDocument doc)
    {
        var t = TrackedOf(doc);
        var p = doc.Project;
        if (!Store.Write(t.Id, Describe(doc, t), stream => ProjectIO.Save(p, stream, App.PathCipher))) return false;
        t.HasCopy = true;
        t.Project = p;
        t.Stamp = p.ChangeStamp;
        return true;
    }

    /// <summary>문서의 사본을 지운다(저장했거나 고친 것이 없어졌다). 사본이 없으면 아무것도 하지 않는다.</summary>
    public void Drop(OpenDocument doc)
    {
        if (!_docs.Remove(doc, out var t)) return;
        Unwatch(t);
        var id = t.Id;
        if (t.HasCopy) Enqueue(() => Store.Remove(id));
    }

    /// <summary>
    /// 문서를 닫았다. <paramref name="keep"/>(저장하지 않고 닫음)이면 마지막 상태로 사본을 맞춘 뒤 보관함으로 옮기고, 아니면 사본을 지운다.
    /// </summary>
    public void Close(OpenDocument doc, bool keep)
    {
        if (!keep)
        {
            Drop(doc);
            return;
        }
        Save(doc);
        if (!_docs.Remove(doc, out var t)) return;
        Unwatch(t);
        var id = t.Id;
        Enqueue(() => Store.Keep(id, DateTime.UtcNow));
    }

    /// <summary>되살린 문서를 가져온 사본(<see cref="RecoveryStore.Adopt"/>)에 잇는다 — 바뀌기 전에는 다시 쓰지 않는다.</summary>
    public void Track(OpenDocument doc, RecoveryEntry adopted)
    {
        var t = new Tracked(adopted.Id) { HasCopy = true, Project = doc.Project, Stamp = doc.Project.ChangeStamp, Origin = adopted.Info.OriginalPath };
        _docs[doc] = t;
        Watch(doc, t);
    }

    /// <summary>줄에 선 쓰기·옮기기가 끝날 때까지 기다린다. 시간 안에 끝났으면 true.</summary>
    public bool Flush(TimeSpan timeout)
    {
        Task tail;
        lock (_lock) tail = _tail;
        return tail.Wait(timeout);
    }

    /// <summary>
    /// 깨끗이 끝낸다(문서는 먼저 <see cref="Close"/>로 정리해 둔다): 줄에 선 일이 끝나면 세션을 지운다. 시간 안에 끝나지 않으면 세션을 그대로 둔다 —
    /// 남은 사본은 다음에 켤 때 갑자기 꺼진 것으로 보여 잃지 않는다.
    /// </summary>
    public void End(TimeSpan timeout)
    {
        foreach (var t in _docs.Values) Unwatch(t);
        _docs.Clear();
        if (Flush(timeout)) Store.EndSession();
    }

    /// <summary>
    /// 켤 때(작업 스레드): 보관 기간이 지난 사본을 지우고, 갑자기 꺼진 지난 실행이 남긴 사본을 보관함으로 옮긴다. 옮긴 사본들.
    /// </summary>
    public Task<List<RecoveryEntry>> ClaimCrashedAsync(int keepDays) => Task.Run(() =>
    {
        var now = DateTime.UtcNow;
        Store.Purge(keepDays, now);
        return Store.ClaimCrashed(now);
    });

    /// <summary>가져온 사본(<see cref="RecoveryStore.Adopt"/>)의 프로젝트를 읽는다(경로 없음, 수정됨은 부르는 쪽이 켠다).</summary>
    public static SpriteProject Load(RecoveryEntry adopted)
    {
        using var file = File.OpenRead(adopted.FilePath);
        return ProjectIO.Load(file, App.PathCipher);
    }
}
