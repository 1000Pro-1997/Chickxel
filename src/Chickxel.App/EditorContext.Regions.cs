using Chickxel.App.Localization;
using Chickxel.Core.Model;

namespace Chickxel.App;

// 영역 도구(히트박스·액션 포인트)의 화면 상태: 고른 영역, 끄는 중 미리보기, 새로 끌어 만들 종류. 문서를 바꾸는 일은 모두 실행취소 한 단계다.
public sealed partial class EditorContext
{
    private int _selectedRegion = -1;
    private RegionShape? _regionPreview;
    private RegionKind _newRegionKind = RegionKind.Box;

    /// <summary>고른 영역이 바뀜(목록 창·도구 설정·타임라인 표시).</summary>
    public event EventHandler? RegionSelectionChanged;

    /// <summary>고른 영역 번호(없으면 −1). 영역이 줄어 번호가 넘치면 없는 것으로 본다.</summary>
    public int SelectedRegion => Project is { } p && _selectedRegion >= 0 && _selectedRegion < p.Regions.Count ? _selectedRegion : -1;

    public Region? SelectedRegionObject => SelectedRegion is >= 0 and var i ? Project!.Regions[i] : null;

    public void SelectRegion(int index)
    {
        if (Project is not { } p || index >= p.Regions.Count) index = -1;
        if (index < 0) index = -1;
        if (index == _selectedRegion) return;
        _selectedRegion = index;
        _regionPreview = null;
        RegionSelectionChanged?.Invoke(this, EventArgs.Empty);
        ViewChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>영역 도구로 빈 곳을 끌 때 만드는 종류(상자·점).</summary>
    public RegionKind NewRegionKind
    {
        get => _newRegionKind;
        set
        {
            if (_newRegionKind == value) return;
            _newRegionKind = value;
            OptionsChanged();
        }
    }

    /// <summary>영역 <paramref name="index"/>가 지금 프레임에서 보이는 모양(고른 영역을 끄는 중이면 미리보기 값, 영역이 없는 프레임이면 null).</summary>
    public RegionShape? ShownRegionShape(int index)
    {
        if (Project is not { } p || (uint)index >= (uint)p.Regions.Count) return null;
        return index == _selectedRegion && _regionPreview is { } preview ? preview : p.Regions[index].ShapeAt(_frame);
    }

    /// <summary>고른 영역을 끄는 중: 기록 없이 화면만 바꾼다.</summary>
    public void PreviewRegionShape(RegionShape? shape)
    {
        if (_regionPreview == shape) return;
        _regionPreview = shape;
        ViewChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>끌기를 마친 모양을 고른 영역의 지금 프레임에 기록한다(<see cref="SpriteProject.SetRegionShape"/>). 미리보기가 없으면 아무것도 하지 않는다.</summary>
    public void CommitRegionShape()
    {
        if (_regionPreview is not { } shape) return;
        _regionPreview = null;
        if (Project is { } p && SelectedRegion is >= 0 and var i) Structural(() => p.SetRegionShape(i, _frame, shape));
        ViewChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>고른 영역의 지금 프레임 모양을 바꾼다(도구 설정·목록 창의 숫자, 방향키).</summary>
    public void SetRegionShapeHere(RegionShape shape)
    {
        if (Project is not { } p || SelectedRegion is not (>= 0 and var i)) return;
        Structural(() => p.SetRegionShape(i, _frame, shape));
    }

    /// <summary>
    /// 지금 프레임에 키 하나로 새 영역을 만들고 고른다(이름은 겹치지 않게 — <paramref name="name"/>이 없으면 상자 "box", 점 "point").
    /// 한도를 넘으면 만들지 않고 까닭을 돌려준다.
    /// </summary>
    public string? AddRegion(RegionKind kind, RegionShape shape, string? name = null)
    {
        if (Project is not { } p) return null;
        try
        {
            Structural(() => p.AddRegion(p.UniqueRegionName(name ?? (kind == RegionKind.Point ? "point" : "box")), kind, _frame, shape));
        }
        catch (InvalidOperationException ex)
        {
            return ex.Message;
        }
        SelectRegion(p.Regions.Count - 1);
        return null;
    }

    /// <summary>새 영역의 처음 모양: 상자는 캔버스 가운데 절반 크기, 점은 캔버스 가운데.</summary>
    public RegionShape DefaultRegionShape(RegionKind kind)
    {
        int w = Project?.Width ?? 1, h = Project?.Height ?? 1;
        return kind == RegionKind.Point
            ? RegionShape.At(w / 2, h / 2)
            : new RegionShape(new Rectangle(w / 4, h / 4, Math.Max(1, w / 2), Math.Max(1, h / 2)));
    }

    public void RemoveSelectedRegion()
    {
        if (Project is not { } p || SelectedRegion is not (>= 0 and var i)) return;
        Structural(() => p.RemoveRegion(i));
        SelectRegion(Math.Min(i, p.Regions.Count - 1));
    }

    /// <summary>고른 영역: 지금 프레임에 키 넣기(지금 보이는 모양 그대로 — 영역이 없는 프레임이면 가장 가까운 모양이나 기본 모양).</summary>
    public void AddRegionKeyHere()
    {
        if (Project is not { } p || SelectedRegionObject is not { } region) return;
        int i = SelectedRegion;
        var shape = region.ShapeAt(_frame)
            ?? region.Keys.LastOrDefault(k => k.Frame < _frame && k.Shape is not null).Shape
            ?? region.Keys.FirstOrDefault(k => k.Shape is not null).Shape
            ?? DefaultRegionShape(region.Kind);
        Structural(() => p.SetRegionKey(i, _frame, shape));
    }

    /// <summary>고른 영역: 지금 프레임에 '없음' 키 넣기(이 프레임부터 영역이 없음).</summary>
    public void AddRegionEmptyKeyHere()
    {
        if (Project is not { } p || SelectedRegion is not (>= 0 and var i)) return;
        Structural(() => p.SetRegionKey(i, _frame, null));
    }

    /// <summary>고른 영역: 지금 프레임의 키 빼기.</summary>
    public void RemoveRegionKeyHere()
    {
        if (Project is not { } p || SelectedRegion is not (>= 0 and var i)) return;
        Structural(() => p.RemoveRegionKey(i, _frame));
    }

    /// <summary>
    /// 영역 속성(이름·종류·색·사용자 데이터)을 바꾼다. 이름이 비었거나 겹치면 바꾸지 않고 까닭을 돌려준다.
    /// 종류를 바꾸면 키의 모양도 그 종류로 바뀐다(상자 → 점은 왼쪽 위, 점 → 상자는 1×1).
    /// </summary>
    public string? SetRegion(int index, Region region)
    {
        if (Project is not { } p || (uint)index >= (uint)p.Regions.Count) return null;
        try
        {
            Structural(() => p.SetRegion(index, region));
            return null;
        }
        catch (ArgumentException ex)
        {
            return ex.Message;
        }
    }

    public void MoveRegion(int from, int to)
    {
        if (Project is not { } p || (uint)from >= (uint)p.Regions.Count) return;
        to = Math.Clamp(to, 0, p.Regions.Count - 1);
        if (from == to) return;
        Structural(() => p.MoveRegion(from, to));
        if (_selectedRegion == from) SelectRegion(to);
    }

    /// <summary>영역 상태 줄(도구 설정·목록 창): 지금 프레임에서의 모양과 키 여부.</summary>
    public string RegionStatus(Region region)
    {
        var shape = region.ShapeAt(_frame);
        string where = shape is not { } s ? UiStrings.Region_StatusNone
            : region.Kind == RegionKind.Point ? string.Format(System.Globalization.CultureInfo.CurrentCulture, UiStrings.Region_StatusPoint, s.Bounds.X, s.Bounds.Y)
            : string.Format(System.Globalization.CultureInfo.CurrentCulture, UiStrings.Region_StatusBox, s.Bounds.X, s.Bounds.Y, s.Bounds.Width, s.Bounds.Height);
        return region.HasKey(_frame) ? string.Format(System.Globalization.CultureInfo.CurrentCulture, UiStrings.Region_StatusKeyed, where) : where;
    }
}
