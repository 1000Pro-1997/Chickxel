using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Chickxel.App.Localization;
using Chickxel.Core.Animation;
using Chickxel.Core.Assets;
using Chickxel.Core.Vfx;

namespace Chickxel.App;

// 애니메이션의 VFX: 효과 칸 아래 'VFX' 묶음(내 것·받은 것 VFX 에셋)에서 끌어 오브젝트에 넣는다 — 오브젝트 효과(AnimEffect Kind = Vfx, 그 오브젝트를 따라감)
// 또는 자식 VFX 오브젝트(AnimObject.Vfx — 따로 키를 받고 켜짐 키로 방출을 켜고 끔). 넣을 때 VFX를 복사해 애니메이션에 담고(파일에 같이 저장) 에셋 id를 적어 둔다('에셋에서 업데이트').
// 담은 VFX는 고치지 않고 바꿔 끼운다(그리기 캐시가 VFX 참조로 맞춤 — 실행취소 사본과도 나눠 씀).
internal sealed partial class AnimationEditor
{
    /// <summary>효과 칸에서 끄는 중인 VFX 에셋 id.</summary>
    private string? _dragVfx;
    private (string Id, Avalonia.Point At)? _vfxPress;
    /// <summary>VFX 썸네일(에셋 내용 해시 → 정지 그림 — 내용이 같으면 다시 굽지 않음, 못 그리면 null).</summary>
    private static readonly Dictionary<string, WriteableBitmap?> VfxThumbs = new();

    /// <summary>효과 칸 VFX 묶음: 줄들, 줄마다 에셋, 맞는 것이 없을 때 안내, 다시 만들어야 하는지(에셋이 바뀜 — 칸이 보일 때 만듦), 검색어.</summary>
    private readonly StackPanel _vfxRows = new() { Spacing = 2 };
    private readonly List<(AssetEntry Entry, Border Tile)> _vfxTiles = new();
    private readonly TextBlock _vfxEmpty = new() { Text = UiStrings.AnimFx_VfxEmpty, Foreground = AppTheme.DimTextBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 2) };
    private GroupBox? _vfxGroup;
    private bool _vfxListDirty = true;
    private string _effectsQuery = "";

    /// <summary>VFX 에셋(즐겨찾기 → 내 것 → 받은 것, 그 안은 저장소 차례 — VFX 탭 목록과 같음).</summary>
    private static List<AssetEntry> VfxEntries()
        => [.. AppAssets.Catalog.Available(AssetKinds.Vfx).Where(e => e.Vfx is not null).OrderBy(e => e.Favorite ? 0 : AppAssets.IsMine(e) ? 1 : 2)];

    private static AssetEntry? VfxEntry(string? id) => id is null ? null : AppAssets.Catalog.Find(id) is { Vfx: not null } entry ? entry : null;

    private static WriteableBitmap? VfxThumb(AssetEntry entry)
    {
        if (VfxThumbs.TryGetValue(entry.ContentHash, out var bmp)) return bmp;
        try
        {
            bmp = ImageUtil.ToBitmap(VfxAssetFormat.Still(entry.Vfx!, 256));
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            bmp = null;
        }
        return VfxThumbs[entry.ContentHash] = bmp;
    }

    /// <summary>VFX 한 바퀴(Duration)의 장면 프레임 수(1 이상 — 새로 넣은 효과의 길이).</summary>
    private int VfxFrames(VfxEffect fx) => Math.Max(1, (int)Math.Ceiling(fx.Duration * _scene.Fps - 1e-6));

    /// <summary>효과·타임라인에 보일 이름(VFX면 담은 VFX 이름).</summary>
    internal static string EffectLabel(AnimEffect e)
        => e.Kind == AnimEffectKind.Vfx && e.Vfx is { Name.Length: > 0 } fx ? fx.Name : EffectName(e.Kind);

    /// <summary>고른 VFX 효과(무대가 붙는 자리 손잡이를 보임 — 없으면 null).</summary>
    internal AnimEffect? SelectedVfxEffect => SelectedEffect is { Kind: AnimEffectKind.Vfx, Vfx: not null } e ? e : null;

    // ───────────── 효과 칸의 VFX 묶음 ─────────────

    /// <summary>효과 칸의 'VFX' 묶음: VFX 탭 열기 단추·정보박스(Alt로 놓으면 자식 오브젝트), VFX 에셋 줄들(썸네일·이름·받은 곳·방출기 수).</summary>
    private Control BuildVfxGroup()
    {
        var open = Ui.Button(VectorIcon.Flame, UiStrings.AnimFx_VfxOpenTab, (_, _) => Dispatcher.UIThread.Post(() => MainForm.Current?.OpenVfxTab()))
            .Tip(UiStrings.AnimFx_VfxOpenTabTip);
        var head = Ui.Row(open, Ui.InfoBadge(UiStrings.AnimFx_VfxInfo));
        _vfxGroup = Ui.Group(UiStrings.AnimFx_Vfx, Ui.Stack(head, _vfxEmpty, _vfxRows));
        _vfxGroup.Margin = new Thickness(0, 6, 0, 0);
        Action changed = () => Dispatcher.UIThread.Post(() =>
        {
            _vfxListDirty = true;
            if (_effectsPane.IsVisible) RefreshVfxList();
        }, DispatcherPriority.Background);
        AppAssets.Changed += changed;
        Closed += (_, _) => AppAssets.Changed -= changed;
        return _vfxGroup;
    }

    /// <summary>VFX 줄들을 다시 만든다(에셋이 바뀌었으면 — 칸이 보일 때만).</summary>
    private void RefreshVfxList()
    {
        if (!_vfxListDirty) return;
        _vfxListDirty = false;
        _vfxRows.Children.Clear();
        _vfxTiles.Clear();
        foreach (var entry in VfxEntries())
        {
            var tile = VfxTile(entry);
            _vfxTiles.Add((entry, tile));
            _vfxRows.Children.Add(tile);
        }
        FilterVfx();
    }

    /// <summary>검색어로 VFX 줄을 거른다(이름 — 맞는 것이 없으면 묶음을 감춤, 에셋이 하나도 없으면 안내).</summary>
    private void FilterVfx()
    {
        var q = _effectsQuery;
        foreach (var (entry, tile) in _vfxTiles)
            tile.IsVisible = q.Length == 0 || entry.DisplayName.Contains(q, StringComparison.CurrentCultureIgnoreCase)
                             || entry.Vfx!.Name.Contains(q, StringComparison.CurrentCultureIgnoreCase);
        _vfxEmpty.IsVisible = _vfxTiles.Count == 0;
        if (_vfxGroup is not null) _vfxGroup.IsVisible = q.Length == 0 || _vfxTiles.Any(t => t.Tile.IsVisible);
    }

    /// <summary>VFX 줄: 끌어 오브젝트에 놓기(Alt = 자식 오브젝트), 두 번 누르기 = 고른 오브젝트에 효과로(고른 것이 없으면 장면에 VFX 오브젝트로).</summary>
    private Border VfxTile(AssetEntry entry)
    {
        var fx = entry.Vfx!;
        var thumb = new Image { Width = 40, Height = 40, Stretch = Avalonia.Media.Stretch.Uniform, Source = VfxThumb(entry) };
        Avalonia.Media.RenderOptions.SetBitmapInterpolationMode(thumb, BitmapInterpolationMode.None);
        var thumbBox = new Border { Width = 44, Height = 44, Background = AppTheme.BackBrush, CornerRadius = new CornerRadius(3), Child = thumb, Margin = new Thickness(0, 0, 8, 0) };
        DockPanel.SetDock(thumbBox, Dock.Left);
        string detail = UiStrings.FormatVfx_EmitterCount(count: fx.Emitters.Count);
        if (!AppAssets.IsMine(entry) && (entry.Store?.DisplayName ?? entry.Author?.Name) is { } from) detail = from + " · " + detail;
        var name = new TextBlock { Text = entry.DisplayName, FontWeight = Avalonia.Media.FontWeight.SemiBold, TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis };
        var info = new TextBlock { Text = detail, Foreground = AppTheme.DimTextBrush, FontSize = 11, TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis };
        var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Children = { name, info } };
        var tile = new Border
        {
            Padding = new Thickness(2),
            BorderBrush = AppTheme.BorderBrush,
            BorderThickness = new Thickness(1),
            Background = AppTheme.PanelBrush,
            Cursor = new Cursor(StandardCursorType.Hand),
            Child = new DockPanel { Children = { thumbBox, text } },
        }.Tip(entry.DisplayName + " — " + UiStrings.AnimFx_VfxTileTip);
        string id = entry.Id;
        tile.PointerEntered += (_, _) => tile.Background = AppTheme.HoverBrush;
        tile.PointerExited += (_, _) => tile.Background = AppTheme.PanelBrush;
        tile.DoubleTapped += (_, _) =>
        {
            if (Selected is { } o) AddVfxEffect(id, o, Frame);
            else AddVfxObject(id, null, null);
        };
        tile.AddHandler(PointerPressedEvent, (_, e) =>
        {
            _vfxPress = e.GetCurrentPoint(tile).Properties.IsLeftButtonPressed ? (id, e.GetPosition(tile)) : null;
        }, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        tile.AddHandler(PointerMovedEvent, (_, e) =>
        {
            if (_vfxPress is not { } press || _dragVfx is not null) return;
            var at = e.GetPosition(tile);
            if (Math.Abs(at.X - press.At.X) + Math.Abs(at.Y - press.At.Y) < 6) return;
            _vfxPress = null;
            StartVfxDrag(e, press.Id, entry.DisplayName);
        }, handledEventsToo: true);
        tile.AddHandler(PointerReleasedEvent, (_, _) => _vfxPress = null, handledEventsToo: true);
        return tile;
    }

    private async void StartVfxDrag(PointerEventArgs e, string id, string name)
    {
        _dragVfx = id;
        try
        {
            var data = new DataTransfer();
            data.Add(DataTransferItem.Create(DataFormat.Text, name));
            await DragDrop.DoDragDropAsync(e, data, DragDropEffects.Copy);
        }
        finally
        {
            _dragVfx = null;
            _timeline.ShowEffectDrop(null);
            _hierarchy.ShowVfxDrop(null);
        }
    }

    /// <summary>
    /// VFX를 놓을 곳: 계층 줄 = 그 오브젝트의 자식 VFX 오브젝트(빈 곳 = 맨 위 단계), 타임라인 오브젝트 줄 = 그 프레임부터 효과, 무대 오브젝트 = 지금 프레임부터 효과,
    /// 빈 무대 = 놓은 자리에 VFX 오브젝트. Alt를 누르고 놓으면 효과 대신 자식 VFX 오브젝트. 놓을 수 없으면 null.
    /// </summary>
    private (AnimObject? Target, int Frame, bool AsObject, Avalonia.Vector? At)? VfxDropTarget(DragEventArgs e)
    {
        bool alt = e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        var h = e.GetPosition(_hierarchy);
        if (_hierarchy.IsEffectivelyVisible && new Rect(_hierarchy.Bounds.Size).Contains(h)) return (_hierarchy.ObjectAt(h), Frame, true, null);
        var p = e.GetPosition(_timeline);
        if (_timeline.IsEffectivelyVisible && new Rect(_timeline.Bounds.Size).Contains(p))
            return _timeline.EffectDropTarget(p) is var (o, frame) ? (o, frame, alt, null) : null;
        if (StagePoint(e) is not { } s) return null;
        return _stage.ObjectAt(s) is { } hit ? (hit, Frame, alt, null) : (null, Frame, true, _stage.ScenePoint(s));
    }

    /// <summary>VFX를 끄는 중: 효과면 타임라인에 놓을 줄·프레임, 자식 오브젝트면 계층에 부모 줄을 표시. 놓을 수 있으면 true.</summary>
    private bool VfxDragOver(DragEventArgs e)
    {
        var target = VfxDropTarget(e);
        var p = e.GetPosition(_timeline);
        _timeline.ShowEffectDrop(target is { AsObject: false } && new Rect(_timeline.Bounds.Size).Contains(p) ? p : null);
        _hierarchy.ShowVfxDrop(target is { AsObject: true } t ? t.Target : null);
        return target is not null;
    }

    private void VfxDrop(DragEventArgs e, string id)
    {
        var target = VfxDropTarget(e);
        _timeline.ShowEffectDrop(null);
        _hierarchy.ShowVfxDrop(null);
        if (target is not { } t) return;
        Dispatcher.UIThread.Post(() =>
        {
            if (t.AsObject) AddVfxObject(id, t.Target, t.At);
            else if (t.Target is { } o) AddVfxEffect(id, o, t.Frame);
        });
    }

    // ───────────── 넣기·바꾸기 ─────────────

    /// <summary>
    /// 새로 붙이는 VFX의 기본 붙는 자리(<paramref name="owner"/> 피벗 기준 그림 픽셀, y 아래): 리본(칼 궤적)이 있는 VFX를 그림 있는 오브젝트에 붙이면
    /// 첫 리본이 무기 끝(피벗에서 가장 먼 불투명 픽셀 — <see cref="AnimWeaponTip"/>)을 지나게 리본 옮김(VFX는 y 위)을 뺀 자리, 그 밖에는 피벗.
    /// </summary>
    private static (double X, double Y) DefaultAttach(VfxEffect fx, AnimObject owner)
    {
        if (owner.Frames.Count == 0 || fx.Emitters.FirstOrDefault(x => x.Enabled && x.Kind == VfxEmitterKind.Ribbon) is not { } ribbon) return (0, 0);
        var tip = AnimWeaponTip.Offset(owner);
        return (Math.Round(tip.X - ribbon.Shape.OffsetX, 1), Math.Round(tip.Y + ribbon.Shape.OffsetY, 1));
    }

    /// <summary>VFX 에셋을 오브젝트 <paramref name="o"/>의 효과로 프레임 <paramref name="frame"/>부터(길이 = VFX 한 바퀴, 붙는 자리 = <see cref="DefaultAttach"/>) 넣고 고른다(실행취소 한 번).</summary>
    internal void AddVfxEffect(string assetId, AnimObject o, int frame)
    {
        if (VfxEntry(assetId)?.Vfx is not { } fx) return;
        int from = Math.Max(0, frame);
        var (ax, ay) = DefaultAttach(fx, o);
        var e = new AnimEffect
        {
            Kind = AnimEffectKind.Vfx, ObjectId = o.Id, Vfx = fx.Clone(), VfxAssetId = assetId, From = from, To = from + VfxFrames(fx) - 1, OffsetX = ax, OffsetY = ay,
        };
        Change(null, () => _scene.Action.Effects.Add(e));
        SelectEffect(e);
    }

    /// <summary>
    /// VFX 오브젝트를 넣고 고른다(실행취소 한 번): <paramref name="parent"/>가 있으면 그 자식으로 그 피벗 자리(리본이 있으면 <see cref="DefaultAttach"/> — 무기 끝)에(맨 뒤 자식 — 부모 앞에 그림),
    /// 없으면 맨 위 단계의 장면 점 <paramref name="at"/>(없으면 원점)에.
    /// </summary>
    internal void AddVfxObject(string assetId, AnimObject? parent, Avalonia.Vector? at)
    {
        if (VfxEntry(assetId)?.Vfx is not { } fx) return;
        var o = new AnimObject { Name = UniqueName(fx.Name.Length > 0 ? fx.Name : UiStrings.AnimFx_Vfx), ParentId = parent?.Id, Vfx = fx.Clone(), VfxAssetId = assetId };
        // 자식의 위치는 부모 피벗 기준 부모 그림 픽셀(효과의 붙는 자리와 같은 좌표)
        var (x, y) = parent is not null ? DefaultAttach(fx, parent) : at is { } p ? (Math.Round(p.X, 1), Math.Round(p.Y, 1)) : (0d, 0d);
        if (x != 0) o.Values[AnimProperty.PositionX] = (float)x;
        if (y != 0) o.Values[AnimProperty.PositionY] = (float)y;
        Change(null, () => _scene.Objects.Add(o));
        _selectedEffectId = null;
        Select(o);
    }

    /// <summary>효과를 같은 VFX의 자식 오브젝트로 바꾼다(붙는 자리 = 위치, 프레임 범위 = 켜짐 키, 뒤에 그리던 것은 깊이 -1 — 실행취소 한 번).</summary>
    private void VfxEffectToObject(AnimEffect e)
    {
        if (e.Vfx is not { } fx || _scene.Find(e.ObjectId) is not { } owner) return;
        var o = new AnimObject
        {
            Name = UniqueName(fx.Name.Length > 0 ? fx.Name : UiStrings.AnimFx_Vfx), ParentId = owner.Id, Vfx = fx, VfxAssetId = e.VfxAssetId, VfxSeed = e.Seed,
        };
        o.Values[AnimProperty.PositionX] = (float)Math.Round(e.OffsetX, 2);
        o.Values[AnimProperty.PositionY] = (float)Math.Round(e.OffsetY, 2);
        if (!e.Front) o.Values[AnimProperty.PositionZ] = -1;
        // 방출하는 프레임 [From, To] → 켜짐 키(그 앞은 꺼짐, To 다음 프레임에 꺼짐 — 남은 입자는 사라질 때까지 보임). 꺼 둔 효과는 늘 꺼짐
        var track = o.Tracks[AnimProperty.Active] = new AnimTrack();
        if (!e.Enabled) track.Set(new AnimKey(0, 0, AnimEase.Step));
        else
        {
            if (e.From > 0) track.Set(new AnimKey(0, 0, AnimEase.Step));
            track.Set(new AnimKey(e.From, 1, AnimEase.Step));
            track.Set(new AnimKey(e.To + 1, 0, AnimEase.Step));
        }
        Change(null, () =>
        {
            _scene.Action.Effects.RemoveAll(x => x.Id == e.Id);
            _scene.Objects.Add(o);
        });
        _selectedEffectId = null;
        Select(o);
    }

    /// <summary>VFX 오브젝트를 부모의 효과로 바꾼다(위치 = 붙는 자리, 켜진 프레임 범위 = 효과 범위, 깊이가 뒤면 뒤에 그림 — 실행취소 한 번). 자식이 있으면 못 바꿈.</summary>
    private void VfxObjectToEffect(AnimObject o)
    {
        if (o.Vfx is not { } fx || _scene.Find(o.ParentId) is not { } parent || _scene.Objects.Any(c => c.ParentId == o.Id)) return;
        var (from, to) = ActiveRange(o, fx);
        var e = new AnimEffect
        {
            Kind = AnimEffectKind.Vfx, ObjectId = parent.Id, Vfx = fx, VfxAssetId = o.VfxAssetId, Seed = o.VfxSeed, From = from, To = to,
            OffsetX = Math.Round(o.Evaluate(AnimProperty.PositionX, Frame), 2), OffsetY = Math.Round(o.Evaluate(AnimProperty.PositionY, Frame), 2),
            Front = o.Evaluate(AnimProperty.PositionZ, Frame) >= 0,
        };
        Change(null, () =>
        {
            _scene.Objects.Remove(o);
            _scene.Action.Effects.Add(e);
        });
        SelectEffect(e);
    }

    /// <summary>VFX 오브젝트가 처음 켜진 프레임부터 그 뒤 꺼지기 전 프레임까지(켜짐 키가 없거나 늘 꺼졌으면 0부터 VFX 한 바퀴, 끝까지 켜져 있으면 마지막 키나 한 바퀴 중 긴 것).</summary>
    private (int From, int To) ActiveRange(AnimObject o, VfxEffect fx)
    {
        int cycle = VfxFrames(fx);
        if (o.TrackOf(AnimProperty.Active) is not { } track) return (0, cycle - 1);
        int last = track.Keys[^1].Frame;
        int from = -1;
        for (int f = 0; f <= last; f++)
        {
            bool on = o.IsActiveAt(f);
            if (from < 0 && on) from = f;
            else if (from >= 0 && !on) return (from, f - 1);
        }
        return from < 0 ? (0, cycle - 1) : (from, Math.Max(last, from + cycle - 1));
    }

    /// <summary>VFX 효과의 붙는 자리를 바꾼다(무대 손잡이를 끄는 동안 — 처음 한 번만 실행취소 기록).</summary>
    internal void SetVfxOffset(AnimEffect e, double x, double y, bool pushUndo)
    {
        x = Math.Round(x, 1);
        y = Math.Round(y, 1);
        if (e.OffsetX == x && e.OffsetY == y) return;
        if (pushUndo) PushUndo();
        e.OffsetX = x;
        e.OffsetY = y;
        EditedLive();
    }

    /// <summary>VFX 에셋을 VFX 탭에서 연다.</summary>
    private static void EditVfxAsset(string? assetId)
    {
        if (VfxEntry(assetId) is { } entry) Dispatcher.UIThread.Post(() => MainForm.Current?.OpenVfx(entry.Id));
    }

    /// <summary>계층 메뉴의 'VFX 오브젝트 넣기': VFX 에셋마다(썸네일 · 이름) — 고르면 <paramref name="parent"/>의 자식으로(없으면 맨 위 단계), 끝에 VFX 탭 열기.</summary>
    internal MenuItem VfxObjectMenu(AnimObject? parent)
    {
        var menu = new MenuItem { Header = UiStrings.Anim_AddVfxObject, Icon = Ui.Icon(VectorIcon.Flame, 14) };
        var entries = VfxEntries();
        foreach (var entry in entries)
        {
            Control? icon = VfxThumb(entry) is { } bmp ? new Image { Source = bmp, Width = 16, Height = 16 } : null;
            var item = new MenuItem { Header = entry.DisplayName, Icon = icon };
            string id = entry.Id;
            item.Click += (_, _) => AddVfxObject(id, parent, null);
            menu.Items.Add(item);
        }
        if (entries.Count == 0) menu.Items.Add(new MenuItem { Header = UiStrings.AnimFx_VfxEmpty, IsEnabled = false });
        menu.Items.Add(new Separator());
        var open = new MenuItem { Header = UiStrings.AnimFx_VfxOpenTab, Icon = Ui.Icon(VectorIcon.Flame, 14) };
        open.Click += (_, _) => Dispatcher.UIThread.Post(() => MainForm.Current?.OpenVfxTab());
        menu.Items.Add(open);
        return menu;
    }

    // ───────────── 인스펙터 ─────────────

    /// <summary>고른 VFX 효과 설정(인스펙터 맨 위)과 VFX 오브젝트 설정(오브젝트 묶음 아래).</summary>
    private readonly StackPanel _vfxEffectPanel = new() { Spacing = 2, IsVisible = false };
    private readonly StackPanel _vfxObjectPanel = new() { Spacing = 2, IsVisible = false };
    private TextBlock? _vfxTitle, _vfxObjectTitle, _vfxMissing, _vfxObjectMissing;
    private CheckBox? _vfxEnabled, _vfxFollow, _vfxFront;
    private NumericUpDown? _vfxFrom, _vfxTo, _vfxOffsetX, _vfxOffsetY, _vfxSeed, _vfxObjectSeed;
    private Button? _vfxEdit, _vfxUpdate, _vfxObjectEdit, _vfxObjectUpdate, _vfxToEffect;

    private void BuildVfxInspector(Func<(string, Control)[], Control> rows)
    {
        // VFX 효과
        _vfxTitle = new TextBlock { FontWeight = Avalonia.Media.FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis, MaxWidth = 220 };
        _vfxEnabled = Ui.Check(UiStrings.AnimFx_Enabled, true);
        _vfxEnabled.IsCheckedChanged += (_, _) => ChangeEffect(null, e => e.Enabled = _vfxEnabled.On());
        _vfxFrom = Ui.Num(0, 100000, 0, 70);
        _vfxFrom.ValueChanged += (_, _) => ChangeEffect("vfxFrom", e =>
        {
            int from = (int)_vfxFrom.NumValue();
            e.To = Math.Max(from, e.To + from - e.From);
            e.From = from;
        });
        _vfxTo = Ui.Num(0, 100000, 0, 70);
        _vfxTo.ValueChanged += (_, _) => ChangeEffect("vfxTo", e => e.To = Math.Max(e.From, (int)_vfxTo.NumValue()));
        _vfxOffsetX = Ui.Num(-100000, 100000, 0, 70, decimals: 1, increment: 1);
        _vfxOffsetY = Ui.Num(-100000, 100000, 0, 70, decimals: 1, increment: 1);
        _vfxOffsetX.ValueChanged += (_, _) => ChangeEffect("vfxOffset", e => e.OffsetX = (double)_vfxOffsetX.NumValue());
        _vfxOffsetY.ValueChanged += (_, _) => ChangeEffect("vfxOffset", e => e.OffsetY = (double)_vfxOffsetY.NumValue());
        _vfxFollow = Ui.Check(UiStrings.AnimVfx_FollowRotation, true).Tip(UiStrings.AnimVfx_FollowRotationTip);
        _vfxFollow.IsCheckedChanged += (_, _) => ChangeEffect(null, e => e.FollowRotation = _vfxFollow.On());
        _vfxFront = Ui.Check(UiStrings.AnimFx_Front, true).Tip(UiStrings.AnimVfx_FrontTip);
        _vfxFront.IsCheckedChanged += (_, _) => ChangeEffect(null, e => e.Front = _vfxFront.On());
        _vfxSeed = Ui.Num(1, 999999, 1, 76).Tip(UiStrings.AnimVfx_SeedTip);
        _vfxSeed.ValueChanged += (_, _) => ChangeEffect("vfxSeed", e => e.Seed = (int)_vfxSeed.NumValue());
        var seedDice = Ui.IconButton(VectorIcon.Dice, UiStrings.AnimVfx_SeedTip, (_, _) => _vfxSeed.Value = Random.Shared.Next(1, 999999));
        _vfxEdit = Ui.Button(VectorIcon.Pencil, UiStrings.AnimVfx_Edit, (_, _) => EditVfxAsset(SelectedVfxEffect?.VfxAssetId)).Tip(UiStrings.AnimVfx_EditTip);
        _vfxUpdate = Ui.Button(VectorIcon.RotateCw, UiStrings.AnimVfx_Update, (_, _) =>
        {
            if (SelectedVfxEffect is { } e && VfxEntry(e.VfxAssetId)?.Vfx is { } fx) Change(null, () => e.Vfx = fx.Clone());
        }).Tip(UiStrings.AnimVfx_UpdateTip);
        _vfxMissing = new TextBlock { Text = UiStrings.AnimVfx_NoAsset, Foreground = AppTheme.DimTextBrush, TextWrapping = TextWrapping.Wrap, MaxWidth = 240 };
        var toObject = Ui.Button(VectorIcon.CornerDownRight, UiStrings.AnimVfx_ToObject, (_, _) =>
        {
            if (SelectedVfxEffect is { } e) VfxEffectToObject(e);
        }).Tip(UiStrings.AnimVfx_ToObjectTip);
        var remove = Ui.Button(VectorIcon.Trash, UiStrings.AnimFx_Remove, (_, _) =>
        {
            if (SelectedEffect is { } e) DeleteEffect(e);
        });
        _vfxEffectPanel.Children.Add(Ui.Group(string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.BetaName, UiStrings.AnimFx_Vfx), rows(
        [
            ("", Ui.Row(_vfxTitle, Ui.InfoBadge(UiStrings.AnimVfx_Info))),
            ("", _vfxEnabled),
            (UiStrings.AnimFx_Frames, Ui.Row(_vfxFrom, Ui.Label("–"), _vfxTo)),
            (UiStrings.AnimVfx_Offset, Ui.Row(Ui.Label("X"), _vfxOffsetX, Ui.Label("Y"), _vfxOffsetY, Ui.InfoBadge(UiStrings.AnimVfx_OffsetTip))),
            ("", _vfxFollow),
            ("", _vfxFront),
            (UiStrings.AnimVfx_Seed, Ui.Row(_vfxSeed, seedDice)),
            ("", _vfxEdit),
            ("", Ui.Stack(_vfxUpdate, _vfxMissing)),
            ("", toObject),
            ("", remove),
        ])));

        // VFX 오브젝트(위치·회전·크기는 아래 보통 묶음)
        _vfxObjectTitle = new TextBlock { FontWeight = Avalonia.Media.FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis, MaxWidth = 220 };
        _vfxObjectSeed = Ui.Num(1, 999999, 1, 76).Tip(UiStrings.AnimVfx_SeedTip);
        _vfxObjectSeed.ValueChanged += (_, _) =>
        {
            if (!_syncing && Selected is { Vfx: not null } o) Change("vfxObjectSeed", () => o.VfxSeed = (int)_vfxObjectSeed.NumValue());
        };
        var objectDice = Ui.IconButton(VectorIcon.Dice, UiStrings.AnimVfx_SeedTip, (_, _) => _vfxObjectSeed.Value = Random.Shared.Next(1, 999999));
        _vfxObjectEdit = Ui.Button(VectorIcon.Pencil, UiStrings.AnimVfx_Edit, (_, _) => EditVfxAsset(Selected?.VfxAssetId)).Tip(UiStrings.AnimVfx_EditTip);
        _vfxObjectUpdate = Ui.Button(VectorIcon.RotateCw, UiStrings.AnimVfx_Update, (_, _) =>
        {
            if (Selected is { Vfx: not null } o && VfxEntry(o.VfxAssetId)?.Vfx is { } fx) Change(null, () => o.Vfx = fx.Clone());
        }).Tip(UiStrings.AnimVfx_UpdateTip);
        _vfxObjectMissing = new TextBlock { Text = UiStrings.AnimVfx_NoAsset, Foreground = AppTheme.DimTextBrush, TextWrapping = TextWrapping.Wrap, MaxWidth = 240 };
        _vfxToEffect = Ui.Button(VectorIcon.ArrowUpLeft, UiStrings.AnimVfx_ToEffect, (_, _) =>
        {
            if (Selected is { Vfx: not null } o) VfxObjectToEffect(o);
        }).Tip(UiStrings.AnimVfx_ToEffectTip);
        _vfxObjectPanel.Children.Add(Ui.Group(string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.BetaName, UiStrings.AnimVfx_ObjectGroup), rows(
        [
            ("", Ui.Row(_vfxObjectTitle, Ui.InfoBadge(UiStrings.AnimVfx_ObjectInfo))),
            (UiStrings.AnimVfx_Seed, Ui.Row(_vfxObjectSeed, objectDice)),
            ("", _vfxObjectEdit),
            ("", Ui.Stack(_vfxObjectUpdate, _vfxObjectMissing)),
            ("", _vfxToEffect),
        ])));
        // 오브젝트 묶음(이름·부모) 바로 아래
        _objectPanel.Children.Insert(Math.Min(1, _objectPanel.Children.Count), _vfxObjectPanel);
    }

    private void RefreshVfxInspector()
    {
        var e = SelectedVfxEffect;
        _vfxEffectPanel.IsVisible = e is not null;
        if (e is not null)
        {
            _vfxTitle!.Text = EffectLabel(e) + " · " + (_scene.Find(e.ObjectId)?.Name ?? "");
            _vfxEnabled!.IsChecked = e.Enabled;
            _vfxFrom!.Value = e.From;
            _vfxTo!.Value = e.To;
            _vfxOffsetX!.Value = (decimal)e.OffsetX;
            _vfxOffsetY!.Value = (decimal)e.OffsetY;
            _vfxFollow!.IsChecked = e.FollowRotation;
            _vfxFront!.IsChecked = e.Front;
            _vfxSeed!.Value = e.Seed;
            bool found = VfxEntry(e.VfxAssetId) is not null;
            _vfxEdit!.IsEnabled = _vfxUpdate!.IsEnabled = found;
            _vfxMissing!.IsVisible = !found;
        }
        var o = Selected is { Vfx: not null } vo ? vo : null;
        _vfxObjectPanel.IsVisible = o is not null;
        if (o is not null)
        {
            _vfxObjectTitle!.Text = o.Vfx!.Name;
            _vfxObjectSeed!.Value = o.VfxSeed;
            bool found = VfxEntry(o.VfxAssetId) is not null;
            _vfxObjectEdit!.IsEnabled = _vfxObjectUpdate!.IsEnabled = found;
            _vfxObjectMissing!.IsVisible = !found;
            _vfxToEffect!.IsEnabled = _scene.Find(o.ParentId) is not null && !_scene.Objects.Any(c => c.ParentId == o.Id);
        }
    }
}
