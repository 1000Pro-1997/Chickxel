using Chickxel.App.Localization;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;

namespace Chickxel.App;

/// <summary>
/// 브러시 도구 상태: 내 브러시 모음(<see cref="Brushes"/>)과 받은 브러시(<see cref="InstalledBrushes"/>, 읽기 전용), 고른 브러시.
/// 손떨림 보정 세기(그리는 도구 공통)와 문지르기 방식·세기도 여기 둔다(도구 설정 — 실행취소 없음).
/// </summary>
public sealed partial class EditorContext
{
    private BrushLibrary _brushes = new();
    private IReadOnlyList<BrushPreset> _installedBrushes = [];
    private string? _brushPresetId;
    private int _stabilizer;
    private SmudgeMode _smudgeMode = SmudgeMode.Blend;
    private int _smudgeStrength = Smudge.DefaultStrength;
    private int _smudgeSize = Smudge.DefaultSize;

    /// <summary>내 브러시 모음이 바뀜(더하기·지우기·이름·값) — 메인 창이 파일에 저장한다.</summary>
    public event EventHandler? BrushesChanged;

    /// <summary>기본 브러시 값(지금 언어 이름 — 공식 기본 브러시 <see cref="Chickxel.Core.Assets.OfficialBrushes"/>와 같은 값·차례). 새 브러시의 처음 값과 예전 모음의 기본 브러시 알아보기에 쓴다.</summary>
    public static IReadOnlyList<BrushPreset> DefaultBrushes() => BrushPreset.Defaults(
    [
        UiStrings.Brush_DefaultRound, UiStrings.Brush_DefaultTaper, UiStrings.Brush_DefaultSpray,
        UiStrings.Brush_DefaultTexture, UiStrings.Brush_DefaultSoft, UiStrings.Brush_DefaultScatter, UiStrings.Brush_DefaultFlat,
    ]);

    /// <summary>내 브러시 모음(메인 창이 파일에서 읽어 넣음).</summary>
    public BrushLibrary Brushes
    {
        get => _brushes;
        set
        {
            _brushes = value;
            OptionsChanged();
        }
    }

    /// <summary>받은 브러시(에셋 저장소의 <c>brush</c> 에셋 중 상점·패키지 파일에서 온 것, 이름표 = 에셋 ID). 메인 창이 저장소가 바뀔 때마다 넣는다.</summary>
    public IReadOnlyList<BrushPreset> InstalledBrushes
    {
        get => _installedBrushes;
        set
        {
            _installedBrushes = value;
            InstalledBrushesChanged?.Invoke(this, EventArgs.Empty);
            OptionsChanged();
        }
    }

    /// <summary>받은 브러시 목록이 바뀜(저장소가 바뀔 때 — 도구 설정의 브러시 목록이 다시 그린다. 내 모음이 아니라 저장하지 않음).</summary>
    public event EventHandler? InstalledBrushesChanged;

    /// <summary>고르는 목록의 브러시: 내 브러시, 그다음 받은 브러시.</summary>
    public IEnumerable<BrushPreset> AllBrushes => _brushes.Presets.Concat(_installedBrushes);

    public bool IsInstalledBrush(BrushPreset? preset) => preset is not null && _brushes.Find(preset.Id) is null && _installedBrushes.Any(p => p.Id == preset.Id);

    /// <summary>고른 브러시(없거나 지워졌으면 첫 브러시, 하나도 없으면 기본 둥근 브러시).</summary>
    public BrushPreset BrushPreset
        => _brushes.Find(_brushPresetId)
           ?? _installedBrushes.FirstOrDefault(p => p.Id == _brushPresetId)
           ?? AllBrushes.FirstOrDefault()
           ?? DefaultBrushes()[0];

    public string? BrushPresetId
    {
        get => BrushPreset.Id;
        set
        {
            if (_brushPresetId == value) return;
            _brushPresetId = value;
            OptionsChanged();
        }
    }

    /// <summary>
    /// 고른 브러시의 값을 바꾼다. 받은 브러시(상점·패키지 파일 — 읽기 전용)를 고치면 원본은 그대로 두고 바꾼 값을 "이름 사본" 내 브러시로 더해 고르고
    /// <see cref="ReceivedBrushCopied"/>로 알린다(그 뒤 고침은 사본에). 바꿨으면 저장을 알린다.
    /// </summary>
    public void EditBrushPreset(Func<BrushPreset, BrushPreset> change)
    {
        var current = BrushPreset;
        bool mine = _brushes.Find(current.Id) is not null;
        if (!mine && !IsInstalledBrush(current)) return;
        var next = change(current).Normalized();
        if (next == current) return;
        if (mine) _brushes.Replace(next);
        else
        {
            next = next with { Id = Guid.NewGuid().ToString("N"), Name = _brushes.UniqueName(UiStrings.FormatTipMaker_CopyName(name: current.Name)) };
            _brushes.Presets.Add(next);
            _brushPresetId = next.Id;
        }
        NotifyBrushesEdited();
        if (!mine) ReceivedBrushCopied?.Invoke(next);
    }

    /// <summary>받은 브러시를 고쳐 내 브러시 사본(인자)을 만들었다(도구 설정·기능 제작이 상태 줄에 알림).</summary>
    public event Action<BrushPreset>? ReceivedBrushCopied;

    /// <summary>브러시 모음을 고친 뒤 부른다(저장·화면).</summary>
    public void NotifyBrushesEdited()
    {
        BrushesChanged?.Invoke(this, EventArgs.Empty);
        OptionsChanged();
    }

    /// <summary>손떨림 보정 세기(0 = 끔, 1~<see cref="StrokeStabilizer.MaxStrength"/>) — 연필·브러시·지우개 같은 끌어 그리는 도구에 쓴다.</summary>
    public int Stabilizer
    {
        get => _stabilizer;
        set { value = Math.Clamp(value, 0, StrokeStabilizer.MaxStrength); if (_stabilizer == value) return; _stabilizer = value; OptionsChanged(); }
    }

    /// <summary>문지르기 방식(픽셀 밀기·섞어 문지르기).</summary>
    public SmudgeMode SmudgeMode
    {
        get => _smudgeMode;
        set { if (!Enum.IsDefined(value)) value = SmudgeMode.Blend; if (_smudgeMode == value) return; _smudgeMode = value; OptionsChanged(); }
    }

    /// <summary>문지르기 붓 크기(px, 둥근 붓 — 연필·지우개 브러시와 따로 기억).</summary>
    public int SmudgeSize
    {
        get => _smudgeSize;
        set { value = Math.Clamp(value, 1, BrushFootprint.MaxSize); if (_smudgeSize == value) return; _smudgeSize = value; OptionsChanged(); }
    }

    /// <summary>문지르기 붓 도장(둥근 모양).</summary>
    public BrushFootprint SmudgeBrush => BrushFootprint.Get(BrushShape.Circle, _smudgeSize);

    /// <summary>섞어 문지르기 세기(%, 1~100 — 클수록 붓에 묻은 색이 멀리 번짐).</summary>
    public int SmudgeStrength
    {
        get => _smudgeStrength;
        set { value = Math.Clamp(value, 1, 100); if (_smudgeStrength == value) return; _smudgeStrength = value; OptionsChanged(); }
    }
}
