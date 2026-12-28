namespace Chickxel.Core.Animation;

/// <summary>이벤트 마커의 종류.</summary>
public enum AnimEventKind
{
    /// <summary>보통 이벤트: 게임 엔진에서 이름(함수 이름)과 값으로 알림.</summary>
    Event,
    /// <summary>소리: 그 프레임에 소리 파일을 튼다(이름이 있으면 이벤트로도 알림).</summary>
    Sound,
}

/// <summary>이벤트 마커가 함께 보내는 값의 종류(하나만).</summary>
public enum AnimEventValueKind
{
    None,
    Text,
    Int,
    Float,
}

/// <summary>소리 마커의 소리 파일을 쓸 수 있는지(<see cref="AnimEvent.CheckSoundFile"/>).</summary>
public enum AnimSoundFile
{
    Ok,
    /// <summary>확장자가 소리 파일(wav·ogg·mp3)이 아님.</summary>
    NotSound,
    /// <summary>없거나 보통 파일이 아님.</summary>
    Missing,
    /// <summary><see cref="AnimEvent.MaxSoundBytes"/>보다 큼.</summary>
    TooLarge,
}

/// <summary>
/// 애니메이션의 이벤트 마커 하나(유니티 Animation Event·Godot 메서드 트랙 키처럼): 프레임, 이름(게임 엔진이 부르는 함수 이름), 값(글·정수·실수 중 하나 또는 없음),
/// 종류(보통·소리 — 소리는 소리 파일). 같은 프레임에 여럿 있어도 된다(목록 차례로 알림). 그림(GIF·영상)에는 나타나지 않고 게임 엔진 내보내기에만 들어간다.
/// </summary>
public sealed class AnimEvent
{
    /// <summary>소리 마커로 쓸 수 있는 파일 확장자(Unity·Godot 둘 다 읽는 것).</summary>
    public static readonly IReadOnlyList<string> SoundExtensions = [".wav", ".ogg", ".mp3"];

    /// <summary>소리 마커로 쓰는 파일 크기의 최대(내보낼 때 복사하고 미리 들을 때 읽는 양의 한도).</summary>
    public const long MaxSoundBytes = 64L * 1024 * 1024;

    /// <summary>
    /// 소리 마커의 파일을 복사·재생해도 되는지: 확장자가 <see cref="SoundExtensions"/>이고, 있는 보통 파일(폴더·장치 경로 <c>\\.\</c>가 아님)이며,
    /// <see cref="MaxSoundBytes"/> 이하. 남이 준 애니메이션 파일의 경로가 소리가 아닌 파일을 가리켜도 그 파일을 읽지 않게 한다.
    /// </summary>
    public static AnimSoundFile CheckSoundFile(string path)
    {
        if (!SoundExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase)) return AnimSoundFile.NotSound;
        if (path.StartsWith(@"\\.\", StringComparison.Ordinal)) return AnimSoundFile.Missing;
        try
        {
            var info = new FileInfo(path);
            return !info.Exists ? AnimSoundFile.Missing : info.Length > MaxSoundBytes ? AnimSoundFile.TooLarge : AnimSoundFile.Ok;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return AnimSoundFile.Missing;
        }
    }

    /// <summary>마커를 둘 수 있는 마지막 프레임(타임라인 눈금 끝).</summary>
    public const int MaxFrame = 99999;

    public string Id { get; init; } = Guid.NewGuid().ToString("N")[..12];
    public int Frame { get; set; }
    /// <summary>이름(함수 이름). 보통 이벤트는 비면 내보내지 않고, 소리는 비면 소리만 튼다.</summary>
    public string Name { get; set; } = "";
    public AnimEventKind Kind { get; set; }
    /// <summary>보통 이벤트가 보내는 값의 종류(<see cref="Text"/>·<see cref="Int"/>·<see cref="Float"/> 중 이것만 씀 — 나머지는 종류를 되돌릴 때를 위해 남겨 둠).</summary>
    public AnimEventValueKind ValueKind { get; set; }
    public string Text { get; set; } = "";
    public int Int { get; set; }
    public float Float { get; set; }
    /// <summary>소리 파일 경로(소리 마커 — 애니메이션 파일에는 그 파일 폴더 기준 상대 경로로 적음: <see cref="AnimSceneFile"/>).</summary>
    public string Sound { get; set; } = "";

    /// <summary>게임 엔진으로 내보내는 마커인지: 보통 이벤트는 이름이 있어야 하고, 소리는 소리 파일이 있어야 한다.</summary>
    public bool Exported => Kind == AnimEventKind.Sound ? Sound.Trim().Length > 0 : Name.Trim().Length > 0;

    /// <summary>같은 id의 사본(실행 취소용).</summary>
    public AnimEvent Clone() => (AnimEvent)MemberwiseClone();

    /// <summary>같은 내용의 새 마커(새 id — 복사·붙여 넣기·애니메이션 복제). <paramref name="frame"/>이 있으면 그 프레임에.</summary>
    public AnimEvent Copy(int? frame = null) => new()
    {
        Frame = frame ?? Frame, Name = Name, Kind = Kind, ValueKind = ValueKind, Text = Text, Int = Int, Float = Float, Sound = Sound,
    };
}

// 이벤트 마커 목록 다루기: 프레임 차례를 지키며 넣고(같은 프레임은 넣은 차례), 여럿을 한꺼번에 프레임을 밀고 당긴다.
public sealed partial class AnimAction
{
    /// <summary>이 애니메이션의 이벤트 마커(프레임 차례 — 같은 프레임은 넣은 차례. 고르지 않은 애니메이션도 여기 그대로).</summary>
    public List<AnimEvent> Events { get; init; } = [];

    /// <summary>마커를 넣는다(프레임 0 앞이면 0으로): 같은 프레임의 마커들 뒤, 다음 프레임 마커 앞.</summary>
    public void AddEvent(AnimEvent e)
    {
        e.Frame = Math.Clamp(e.Frame, 0, AnimEvent.MaxFrame);
        int at = Events.FindIndex(x => x.Frame > e.Frame);
        if (at < 0) Events.Add(e);
        else Events.Insert(at, e);
    }

    /// <summary>
    /// 마커들(<paramref name="ids"/>)을 <paramref name="delta"/>프레임 옮긴다(타임라인에서 끌기 — 키와 함께 밀고 당김). 하나라도 0 프레임 앞으로 나가면 옮기지 않고 false.
    /// 옮긴 뒤에도 프레임 차례를 지킨다(같은 프레임에 겹쳐도 됨 — 먼저 있던 것이 앞).
    /// </summary>
    public bool MoveEvents(IReadOnlyCollection<string> ids, int delta)
    {
        var moving = Events.Where(e => ids.Contains(e.Id)).ToList();
        if (moving.Count == 0 || moving.Any(e => e.Frame + delta < 0 || e.Frame + delta > AnimEvent.MaxFrame)) return false;
        foreach (var e in moving) e.Frame += delta;
        SortEvents();
        return true;
    }

    /// <summary>프레임 차례로 다시 놓는다(프레임을 직접 바꾼 뒤 — 같은 프레임끼리는 그대로).</summary>
    public void SortEvents()
    {
        var sorted = Events.Select((e, i) => (e, i)).OrderBy(x => x.e.Frame).ThenBy(x => x.i).Select(x => x.e).ToList();
        Events.Clear();
        Events.AddRange(sorted);
    }

    /// <summary>마지막 마커의 프레임(없으면 −1).</summary>
    public int LastEventFrame => Events.Count == 0 ? -1 : Events.Max(e => e.Frame);
}
