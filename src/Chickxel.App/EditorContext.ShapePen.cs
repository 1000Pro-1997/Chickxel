using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>
/// 모양 펜 상태: 세트 모음(내 세트 — <see cref="ShapeSets"/>)과 받은 세트(<see cref="InstalledShapeSets"/>, 읽기 전용), 고른 세트, 다음에 찍을 모양,
/// 지금 색으로 물들이기, 끌기 간격(도구 설정 — 실행취소 없음).
/// </summary>
public sealed partial class EditorContext
{
    /// <summary>끌기 간격 최댓값(px, 최솟값은 1 — 1이면 모든 픽셀에 찍어 이어진 자국).</summary>
    public const int MaxShapePenSpacing = 256;

    private StampLibrary _shapeSets = new();
    private string? _shapePenSetId;
    private int _shapePenIndex;
    private bool _shapePenTint;
    private int _shapePenSpacing = 1;
    private bool _shapePenOptimizedSpacing = true;
    private readonly StampPicker _shapePenPicker = new();
    /// <summary>모양 칸에서 고른 모양 번호(작은 것부터). null = 무작위 칸(모든 모양).</summary>
    private List<int>? _shapePenSelection;
    private StampOrder _shapePenOrder = StampOrder.Random;
    private IReadOnlyList<StampSet> _installedShapeSets = [];

    /// <summary>세트 모음이 바뀜(세트·모양 더하기·지우기, 이름·순서, 기본 세트 되돌리기) — 메인 창이 파일에 저장한다.</summary>
    public event EventHandler? ShapeSetsChanged;
    /// <summary>고른 세트나 다음 모양이 바뀜(도장을 찍을 때마다 포함).</summary>
    public event EventHandler? ShapePenChanged;

    /// <summary>모양 펜 세트 모음(메인 창이 파일에서 읽어 넣음). 바꾸면 고른 세트를 다시 맞춘다.</summary>
    public StampLibrary ShapeSets
    {
        get => _shapeSets;
        set
        {
            _shapeSets = value;
            ShapePenSetId = _shapePenSetId;
        }
    }

    /// <summary>
    /// 받은 모양 펜 세트: 에셋 저장소의 <c>shape-set</c> 에셋 중 상점·패키지 파일에서 온 것(이름표 = 에셋 ID, 저장소 순서). 읽기 전용이라 고치려면 내 세트로 복사한다.
    /// 메인 창이 저장소가 바뀔 때마다 넣는다(업데이트는 바뀐 값으로, 지운 에셋은 빠짐). 넣으면 세트 목록을 다시 그리게 알린다(<see cref="ShapeSetsChanged"/>는 내지 않음 — 내 세트 파일은 그대로).
    /// </summary>
    public IReadOnlyList<StampSet> InstalledShapeSets
    {
        get => _installedShapeSets;
        set
        {
            _installedShapeSets = value;
            InstalledShapeSetsChanged?.Invoke(this, EventArgs.Empty);
            ShapePenChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>받은 세트 목록이 바뀜(설치·업데이트·삭제).</summary>
    public event EventHandler? InstalledShapeSetsChanged;

    /// <summary>받은 세트인지(읽기 전용 — 모양·이름·순서를 고치지 않고, 지우기는 에셋 관리자에서).</summary>
    public bool IsInstalledShapeSet(StampSet? set) => set is not null && _installedShapeSets.Contains(set);

    /// <summary>고르는 목록의 세트: 내 세트, 그다음 받은 세트.</summary>
    public IEnumerable<StampSet> AllShapeSets => _shapeSets.Sets.Concat(_installedShapeSets);

    /// <summary>
    /// 고른 세트(없거나 지워졌으면 첫 세트, 세트가 하나도 없으면 null). 받은 세트도 고를 수 있다. 예전 판의 기본 세트 이름표(설정에 남은 것)는 같은 그림의
    /// 공식 세트로 잇는다(<see cref="Chickxel.Core.Assets.OfficialShapeSets.AssetIdOfRetired"/>).
    /// </summary>
    public StampSet? ShapePenSet
        => _shapeSets.Find(_shapePenSetId)
           ?? (_shapePenSetId is null ? null : _installedShapeSets.FirstOrDefault(s => s.Id == _shapePenSetId))
           ?? (Chickxel.Core.Assets.OfficialShapeSets.AssetIdOfRetired(_shapePenSetId) is { } official ? _installedShapeSets.FirstOrDefault(s => s.Id == official) : null)
           ?? AllShapeSets.FirstOrDefault();

    /// <summary>고른 세트 id. 고르면 무작위 칸(모든 모양)으로 돌아가 첫 모양(차례로 = 처음, 무작위 = 아무거나)부터.</summary>
    public string? ShapePenSetId
    {
        get => ShapePenSet?.Id;
        set
        {
            _shapePenSetId = value;
            _shapePenSelection = null;
            _shapePenIndex = _shapePenPicker.First(ShapePenPool, _shapePenOrder);
            ShapePenChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>다음에 찍을 모양 번호(고른 세트 안).</summary>
    public int ShapePenIndex
    {
        get => ShapePenSet is { Shapes.Count: > 0 } set ? Math.Clamp(_shapePenIndex, 0, set.Shapes.Count - 1) : 0;
        set
        {
            if (_shapePenIndex == value) return;
            _shapePenIndex = value;
            ShapePenChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>다음에 찍을 모양(세트가 비었으면 null).</summary>
    public PixelImage? ShapePenShape => ShapePenSet is { Shapes.Count: > 0 } set ? set.Shapes[ShapePenIndex] : null;

    /// <summary>
    /// 고른 모양 가운데 다음을 고르는 방법(도구 설정 — 세트마다가 아니라 모양 펜 하나, 받은 세트도 바꿀 수 있음): 무작위 또는 차례로.
    /// 예전 '선택된 것'은 차례로로 읽는다(모양 하나만 고르면 늘 그 모양).
    /// </summary>
    public StampOrder ShapePenOrder
    {
        get => _shapePenOrder;
        set
        {
            value = value == StampOrder.Random ? StampOrder.Random : StampOrder.Sequential;
            if (_shapePenOrder == value) return;
            _shapePenOrder = value;
            OptionsChanged();
            ShapePenChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>무작위 칸(모든 모양)을 고른 상태인지.</summary>
    public bool ShapePenAllShapes => _shapePenSelection is null;

    /// <summary>찍을 후보 모양 번호(작은 것부터): 고른 모양들, 무작위 칸이면 세트의 모든 모양.</summary>
    public IReadOnlyList<int> ShapePenPool
    {
        get
        {
            int count = ShapePenSet?.Shapes.Count ?? 0;
            if (_shapePenSelection is { } chosen && chosen.Where(i => i < count).ToList() is { Count: > 0 } kept) return kept;
            return Enumerable.Range(0, count).ToList();
        }
    }

    /// <summary>모양 칸 <paramref name="index"/>가 고른 모양인지(무작위 칸이면 모두 아님 — 칸은 무작위 칸만 고른 것으로 보인다).</summary>
    public bool IsShapePenSelected(int index) => _shapePenSelection?.Contains(index) == true;

    /// <summary>무작위 칸: 세트의 모든 모양을 후보로.</summary>
    public void SelectAllShapePenShapes()
    {
        _shapePenSelection = null;
        _shapePenIndex = _shapePenPicker.First(ShapePenPool, _shapePenOrder);
        ShapePenChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// 모양 칸을 누름: 그 모양만 고른다. <paramref name="toggle"/>(Ctrl·⌘)이면 고른 것에 더하거나 뺀다(무작위 칸이었으면 그 모양부터 새로 고름,
    /// 모두 빼면 무작위 칸). 고른 것 가운데 첫 모양을 다음에 찍는다(눌러 더한 모양이면 그 모양).
    /// </summary>
    public void SelectShapePenShape(int index, bool toggle)
    {
        if (ShapePenSet is not { } set || (uint)index >= (uint)set.Shapes.Count) return;
        if (!toggle || _shapePenSelection is null) _shapePenSelection = [index];
        else if (!_shapePenSelection.Remove(index))
        {
            _shapePenSelection.Add(index);
            _shapePenSelection.Sort();
        }
        if (_shapePenSelection.Count == 0) _shapePenSelection = null;
        _shapePenIndex = _shapePenSelection?.Contains(index) == true ? index : _shapePenPicker.First(ShapePenPool, _shapePenOrder);
        ShapePenChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>도장을 찍은 뒤: 고른 모양 가운데 순서(무작위·차례로)대로 다음 모양으로 넘긴다.</summary>
    public void AdvanceShapePen()
    {
        var pool = ShapePenPool;
        if (pool.Count <= 1) return;
        _shapePenIndex = _shapePenPicker.Next(ShapePenIndex, pool, _shapePenOrder);
        ShapePenChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>모양 펜: 모양의 명암·불투명도는 두고 색만 지금 색(왼쪽 = 기본색, 오른쪽 = 보조색)으로 물들인다.</summary>
    public bool ShapePenTint { get => _shapePenTint; set { if (_shapePenTint == value) return; _shapePenTint = value; OptionsChanged(); } }

    /// <summary>모양 펜 끌기 간격(px, 1~<see cref="MaxShapePenSpacing"/>). 최적화 간격을 켜면 쓰지 않는다.</summary>
    public int ShapePenSpacing
    {
        get => _shapePenSpacing;
        set { value = Math.Clamp(value, 1, MaxShapePenSpacing); if (_shapePenSpacing == value) return; _shapePenSpacing = value; OptionsChanged(); }
    }

    /// <summary>최적화 간격: 끌 때 다음 모양이 앞 도장과 겹치지 않는 첫 자리마다 찍는다(투명한 둘레는 셈하지 않음 — 붙어 이어지되 겹치지 않음).</summary>
    public bool ShapePenOptimizedSpacing
    {
        get => _shapePenOptimizedSpacing;
        set { if (_shapePenOptimizedSpacing == value) return; _shapePenOptimizedSpacing = value; OptionsChanged(); }
    }

    /// <summary>세트 모음을 고친 뒤 부른다: 고른 세트·다음 모양을 맞추고 저장·화면을 알린다.</summary>
    public void NotifyShapeSetsEdited()
    {
        ShapeSetsChanged?.Invoke(this, EventArgs.Empty);
        ShapePenChanged?.Invoke(this, EventArgs.Empty);
    }
}
