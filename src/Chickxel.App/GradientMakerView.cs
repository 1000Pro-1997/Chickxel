using Chickxel.App.Localization;
using Chickxel.Core.Assets;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>
/// 기능 제작의 "그라데이션" 쪽: 그라데이션 에셋(<see cref="GradientPreset"/>)을 만들고 고친다.
/// 왼쪽 = 즐겨찾기·내 것·받은 것 차례의 그라데이션 목록(고르면 그것을 고쳐 씀 — 받은 것은 저장하면 내 그라데이션으로 새로), 가운데 = 정지점 편집기(모든 설정)와
/// 큰 미리보기(띠·도트 견본·모양 견본 — 그라데이션 도구 칠하기 <see cref="GradientFill.Apply"/>로 그림), 오른쪽 = 저장·그라데이션 도구에 쓰기·올리기.
/// </summary>
internal sealed class GradientMakerView : UserControl
{
    /// <summary>도트 견본 크기(px)와 화면 배율.</summary>
    private const int SampleWidth = 64, SampleHeight = 32, ShapeSide = 32, SampleZoom = 4;

    private readonly EditorContext _ctx;
    private readonly Func<Window> _owner;
    private readonly GradientEditor _editor;
    private readonly TextBox _name;
    private readonly ListBox _list = new() { MinHeight = 120 };
    private readonly GradientSwatch _strip = new() { Height = 28 };
    private readonly ToolOptionsPanel.StampView _pixelSample = new() { Width = SampleWidth * SampleZoom, Height = SampleHeight * SampleZoom, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly ToolOptionsPanel.StampView _shapeSample = new() { Width = ShapeSide * SampleZoom, Height = ShapeSide * SampleZoom, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBlock _shapeCaption = Caption("");
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, MaxWidth = 280, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize };
    private readonly PublishNudge _nudge;
    private bool _shutDown, _updating;
    /// <summary>목록에서 고른 채로 둘 에셋 ID(받은 것을 사본으로 열었으면 그 받은 것, 새 것·복제면 null).</summary>
    private string? _shownId;

    /// <summary>고치는 내 그라데이션 에셋 ID(새 것·복제·받은 것이면 null — 저장하면 새로 생김).</summary>
    internal string? AssetId { get; private set; }

    /// <summary>지금 이름 칸.</summary>
    internal string GradientName => _name.Text?.Trim() ?? "";

    /// <summary>마지막 저장 뒤 바뀐 것이 있는지.</summary>
    internal bool Dirty { get; private set; }

    public GradientMakerView(EditorContext ctx, Func<Window> owner, Func<MainForm?> main)
    {
        _ctx = ctx;
        _owner = owner;

        // ── 왼쪽: 그라데이션 목록
        _list.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<AssetEntry>((e, _) => e is null ? null : Row(e));
        ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);
        _list.SelectionChanged += (_, _) =>
        {
            // 묻는 상자는 목록이 고르기를 마친 뒤에 띄운다.
            if (!_updating && _list.SelectedItem is AssetEntry entry)
                Dispatcher.UIThread.Post(() => { if (!_shutDown) Switch(() => OpenEntry(entry)); });
        };
        AssetMenu.Attach<AssetEntry>(_list, GradientMenu);
        AppAssets.WarmLatest();
        var newGradient = Ui.ActionButton(VectorIcon.Plus, UiStrings.GradientMaker_New, (_, _) => Switch(NewGradient)).Tip(UiStrings.GradientMaker_NewTip);
        var duplicate = Ui.ActionButton(VectorIcon.Copy, UiStrings.GradientMaker_Duplicate, (_, _) => Duplicate()).Tip(UiStrings.GradientMaker_DuplicateTip);
        var manage = Ui.Button(VectorIcon.Package, UiStrings.GradientMaker_Manage, (_, _) => AssetManagerWindow.Open(_owner(), AssetKinds.Gradient, _shownId))
            .Tip(UiStrings.GradientMaker_ManageTip);
        var listButtons = new WrapPanel { Orientation = Orientation.Horizontal, Children = { newGradient, duplicate, manage } };
        var listPanel = new DockPanel();
        DockPanel.SetDock(listButtons, Dock.Bottom);
        listPanel.Children.Add(listButtons);
        listPanel.Children.Add(_list);
        var left = BrushTipMakerView.FillGroup(UiStrings.GradientMaker_ListTitle, listPanel);
        left.Width = 250;

        // ── 가운데: 편집기와 미리보기
        _editor = new GradientEditor(() => _ctx.Primary, spatialAngle: true, presetMenu: false) { MaxWidth = 560, HorizontalAlignment = HorizontalAlignment.Left };
        _editor.Changed += () =>
        {
            Dirty = true;
            Updated();
        };
        var editGroup = Ui.Group(UiStrings.GradientMaker_EditTitle, Ui.Stack(_editor, Ui.InfoBadge(UiStrings.GradientMaker_EditInfo)));
        var samples = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            Children =
            {
                new StackPanel { Spacing = 2, Margin = new Thickness(0, 0, 16, 0), Children = { _pixelSample, Caption(UiStrings.GradientMaker_PixelSample) } },
                new StackPanel { Spacing = 2, Children = { _shapeSample, _shapeCaption } },
            },
        };
        var previewGroup = Ui.Group(UiStrings.GradientMaker_PreviewTitle, Ui.Stack(_strip, samples, Ui.InfoBadge(UiStrings.GradientMaker_PreviewInfo)));
        var center = new ScrollViewer
        {
            Content = new StackPanel { Spacing = 8, Children = { editGroup, previewGroup } },
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Margin = new Thickness(8, 0),
        };

        // ── 오른쪽: 저장
        _name = new TextBox { Width = 200, Watermark = UiStrings.GradientMaker_NameWatermark };
        // TextChanged는 다음 차례에 오므로(_updating으로 못 거름) 넣어 둔 이름과 다를 때만 고침으로 본다
        _name.TextChanged += (_, _) => { if (_name.Text != _loadedName) Dirty = true; };
        var save = Ui.Button(VectorIcon.Save, UiStrings.GradientMaker_Save, (_, _) => Save()).Tip(UiStrings.GradientMaker_SaveTip);
        var useTool = Ui.Button(VectorIcon.Palette, UiStrings.GradientMaker_UseTool, (_, _) => UseOnTool()).Tip(UiStrings.GradientMaker_UseToolTip);
        var publish = Ui.ActionButton(VectorIcon.Globe, UiStrings.GradientMaker_Publish, async (_, _) => await PublishAsync()).Tip(UiStrings.GradientMaker_PublishTip);
        _nudge = new PublishNudge(publish, UiStrings.GradientMaker_PublishTip);
        var saveBox = Ui.Group(UiStrings.GradientMaker_SaveTitle, Ui.Stack(Ui.Row(Ui.Label(UiStrings.GradientMaker_Name), _name),
            new WrapPanel { Orientation = Orientation.Horizontal, Children = { save, useTool, publish } }, _status));
        var right = new StackPanel { Width = 310, Spacing = 8, Children = { saveBox } };

        var columns = new DockPanel();
        DockPanel.SetDock(left, Dock.Left);
        DockPanel.SetDock(right, Dock.Right);
        columns.Children.AddRange([left, right, center]);
        Content = new Border { Padding = new Thickness(10), Child = columns };
        this.HelpAt("screen-gradient-maker");

        AppAssets.Changed += OnAssetsChanged;
        NewGradient();
    }

    private static TextBlock Caption(string text) => new()
    {
        Text = text, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize, TextWrapping = TextWrapping.Wrap,
    };

    /// <summary>목록 한 줄: 즐겨찾기 별·이름·받은 곳(받은 것만), 그 아래 그라데이션 띠.</summary>
    private static Control Row(AssetEntry entry)
    {
        var name = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        if (entry.Favorite) name.Children.Add(Ui.Icon(VectorIcon.Star, 13, filled: true));
        name.Children.Add(new TextBlock { Text = entry.DisplayName, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        if (!AppAssets.IsMine(entry) && (entry.Store?.DisplayName ?? entry.Author?.Name) is { } from)
            name.Children.Add(new TextBlock { Text = from, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        var swatch = new GradientSwatch { Preset = entry.Gradient, Height = 12, Margin = new Thickness(0, 3, 0, 2) };
        return new StackPanel { Children = { name, swatch } };
    }

    private void OnAssetsChanged() => Dispatcher.UIThread.Post(() => { if (!_shutDown) RefreshList(); });

    /// <summary>목록을 다시 채운다(즐겨찾기 → 내 것 → 받은 것, 그 안은 라이브러리 차례; 지금 보여 주는 것을 고른 채로).</summary>
    private void RefreshList()
    {
        _updating = true;
        try
        {
            var gradients = GradientPresetUi.Available.Where(e => e.Gradient is not null)
                .OrderBy(e => e.Favorite ? 0 : AppAssets.IsMine(e) ? 1 : 2).ToList();
            _list.ItemsSource = gradients;
            _list.SelectedItem = _shownId is { } id ? gradients.FirstOrDefault(e => e.Id == id) : null;
        }
        finally { _updating = false; }
    }

    /// <summary>바뀐 것이 있으면 저장할지 묻고(예 = 저장, 아니요 = 버림) <paramref name="open"/>을 한다. 저장하지 못하면 멈추고 목록을 되돌린다.</summary>
    private void Switch(Action open)
    {
        if (Dirty && Ui.Ask(_owner(), UiStrings.FormatGradientMaker_SaveChangesQuestion(name: GradientName), UiStrings.GradientMaker_SaveChangesTitle,
                MessageButtons.YesNo, MessageIcon.Question) == DialogResult.Yes && !Save())
        {
            RefreshList();
            return;
        }
        open();
    }

    /// <summary>목록의 그라데이션을 연다: 내 것이면 그 자리를 고치고, 받은 것이면 고쳐 저장할 때 내 그라데이션으로 새로 만든다.</summary>
    private void OpenEntry(AssetEntry entry)
    {
        _nudge.Stop();
        bool received = AppAssets.Catalog.IsReceivedAsIs(entry, AppAssets.MyHandle) || AssetCatalog.IsReceived(entry, AppAssets.MyHandle);
        AssetId = received ? null : entry.Id;
        _shownId = entry.Id;
        SetName(received ? UiStrings.FormatGradientMaker_CopyName(name: entry.DisplayName) : entry.Name);
        _editor.LoadPreset(entry.Gradient!);
        Dirty = false;
        RefreshList();
        Updated();
        ShowStatus(received ? UiStrings.GradientMaker_ReceivedNote : "");
    }

    /// <summary>
    /// 목록 줄의 오른쪽 버튼 메뉴: 그라데이션 도구에 쓰기·즐겨찾기, 내 것은 이름 바꾸기·복제·올리기, 받은 것은 내 에셋으로 복사·(상점에서 온 것이면) 최신 버전으로 업데이트,
    /// 그리고 에셋 관리자에서 보기·삭제. 고치던 것을 지우면 새 그라데이션으로 시작한다.
    /// </summary>
    private List<object> GradientMenu(AssetEntry entry)
    {
        bool mine = AppAssets.IsMine(entry);
        var items = new List<object>
        {
            AssetMenu.Item(VectorIcon.MousePointerClick, UiStrings.GradientMaker_UseTool, () =>
            {
                var g = entry.Gradient!;
                _ctx.GradientStops = g.Stops;
                _ctx.GradientAlphaStops = g.AlphaStops;
                _ctx.GradientInterpolation = g.Interpolation;
                _ctx.GradientDither = g.Dither;
                _ctx.GradientColorSpace = g.ColorSpace;
                ShowStatus(UiStrings.GradientMaker_UsedOnTool);
            }),
            AssetMenu.Favorite(_owner(), entry),
            new Separator(),
        };
        if (mine)
        {
            items.Add(AssetMenu.Item(VectorIcon.Pencil, UiStrings.Assets_Rename, () => Rename(entry)));
            items.Add(AssetMenu.Item(VectorIcon.Copy, UiStrings.GradientMaker_Duplicate, () => Switch(() =>
            {
                OpenEntry(entry);
                Duplicate();
            })));
            items.Add(AssetMenu.Item(VectorIcon.Globe, UiStrings.Assets_Publish, async () => await AssetPublishDialog.RunAsync(_owner(), entry.Id)));
        }
        else
        {
            items.Add(AssetMenu.Item(VectorIcon.Copy, UiStrings.Assets_CopyToPersonal, () => AppAssets.CopyAsMine(_owner(), entry)));
            if (AssetMenu.Update(_owner, entry, ShowStatus) is { } update) items.Add(update);
        }
        items.Add(new Separator());
        items.Add(AssetMenu.Item(VectorIcon.Package, UiStrings.EffectPreset_ShowInManager, () => AssetManagerWindow.Open(_owner(), AssetKinds.Gradient, entry.Id)));
        items.Add(AssetMenu.Item(VectorIcon.Trash, UiStrings.Assets_Delete, () =>
        {
            if (AssetMenu.Delete(_owner(), entry) && (AssetId == entry.Id || _shownId == entry.Id)) NewGradient();
        }));
        return items;
    }

    /// <summary>내 그라데이션의 이름을 바꾼다(같은 이름의 내 그라데이션이 있으면 알림). 고치던 것이면 이름 칸도 바꾼다.</summary>
    private void Rename(AssetEntry entry)
    {
        var siblings = AppAssets.Catalog.Available(AssetKinds.Gradient).Where(e => e.Id != entry.Id && AppAssets.IsMine(e)).Select(e => e.Name).ToList();
        string? name = InputDialog.Ask(_owner(), UiStrings.Assets_Rename, UiStrings.Assets_NamePrompt, entry.Name, siblings)?.Trim();
        if (string.IsNullOrEmpty(name) || name == entry.Name) return;
        if (siblings.Any(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase)))
        {
            Ui.Warn(_owner(), string.Format(System.Globalization.CultureInfo.CurrentCulture, UiStrings.Assets_DuplicateName, name), UiStrings.Assets_Rename);
            return;
        }
        if (!AppAssets.Try(_owner(), () => AppAssets.Store.SaveGradient(entry.Id, entry.Gradient! with { Name = name }), UiStrings.Assets_ActionError)) return;
        if (AssetId == entry.Id && GradientName == entry.Name) SetName(name);
    }

    /// <summary>새 그라데이션(검정 → 흰색)을 시작한다.</summary>
    private void NewGradient()
    {
        _nudge.Stop();
        AssetId = null;
        _shownId = null;
        SetName(NewName());
        _editor.LoadPreset(new GradientPreset { Stops = EditorContext.DefaultGradientStops, AlphaStops = EditorContext.DefaultGradientAlphaStops });
        Dirty = false;
        RefreshList();
        Updated();
        ShowStatus("");
    }

    /// <summary>지금 그라데이션을 사본으로 둔다(편집기 값은 그대로, 저장하면 새 내 그라데이션).</summary>
    private void Duplicate()
    {
        _nudge.Stop();
        AssetId = null;
        _shownId = null;
        SetName(UiStrings.FormatGradientMaker_CopyName(name: GradientName.Length > 0 ? GradientName : NewName()));
        Dirty = true;
        RefreshList();
        ShowStatus(UiStrings.GradientMaker_Duplicated);
    }

    private static string NewName() => UiStrings.FormatGradientMaker_NewName(number: GradientPresetUi.Personal.Count + 1);

    /// <summary>마지막으로 칸에 넣은 이름(<see cref="SetName"/>) — 이와 다를 때만 이름을 고친 것으로 본다.</summary>
    private string _loadedName = "";

    private void SetName(string name)
    {
        _loadedName = name;
        _updating = true;
        _name.Text = name;
        _updating = false;
    }

    /// <summary>편집기 값이 바뀐 뒤: 띠·도트 견본·모양 견본을 새로 그린다.</summary>
    private void Updated()
    {
        var preset = _editor.ToPreset(GradientName, favorite: false);
        _strip.Preset = preset;
        _pixelSample.Image = Render(preset, SampleWidth, SampleHeight, GradientShape.Linear);
        var shape = preset.Shape switch
        {
            EffectGradientShape.Square => GradientShape.Square,
            EffectGradientShape.Angular => GradientShape.Angle,
            _ => GradientShape.Radial,
        };
        _shapeSample.Image = Render(preset, ShapeSide, ShapeSide, shape);
        _shapeCaption.Text = shape switch
        {
            GradientShape.Square => UiStrings.GradientFill_ShapeSquare,
            GradientShape.Angle => UiStrings.GradientFill_ShapeAngle,
            _ => UiStrings.GradientFill_ShapeRadial,
        };
        _pixelSample.InvalidateVisual();
        _shapeSample.InvalidateVisual();
    }

    /// <summary>
    /// 그라데이션 도구로 칠한 것과 같은 견본(투명 바탕): 직선은 왼쪽 끝에서 오른쪽 끝으로, 그 밖의 모양은 가운데에서 오른쪽 끝까지를 반지름으로.
    /// 디더링은 부드럽게일 때만 쓴다(<see cref="GradientSwatch"/>와 같음).
    /// </summary>
    private static PixelImage Render(GradientPreset preset, int width, int height, GradientShape shape)
    {
        var image = new PixelImage(width, height);
        var start = shape == GradientShape.Linear ? new Point(0, height / 2) : new Point(width / 2, height / 2);
        var dither = preset.Interpolation == GradientInterpolation.Smooth ? preset.Dither : GradientDither.None;
        GradientFill.Apply(image, start, new Point(width - 1, height / 2), preset.Stops, preset.Interpolation, dither, null, preset.AlphaStops,
            preset.ColorSpace, GradientFillOptions.Default with { Shape = shape });
        return image;
    }

    private void ShowStatus(string text) => _status.Text = text;

    /// <summary>내 그라데이션으로 저장한다(고치던 내 것이면 그 자리 — 즐겨찾기는 그대로). 이름이 틀리거나 실패하면 알리고 false.</summary>
    private bool Save()
    {
        string name = GradientName.Length > 0 ? GradientName : NewName();
        bool favorite = AssetId is { } id && AppAssets.Catalog.Find(id) is { Favorite: true };
        if (GradientPresetUi.Save(_owner(), AssetId, _editor.ToPreset(name, favorite)) is not { } saved) return false;
        AssetId = saved.Id;
        _shownId = saved.Id;
        SetName(name);
        Dirty = false;
        RefreshList();
        ShowStatus(UiStrings.FormatGradientMaker_Saved(name: name));
        _nudge.Saved(saved.Id, published: saved.Store is not null);
        return true;
    }

    /// <summary>그라데이션 도구의 색 설정(정지점·불투명도·보간·디더링·색 공간)에 넣는다 — 프리셋 메뉴에서 고른 것과 같음(저장하지 않아도 됨).</summary>
    private void UseOnTool()
    {
        _ctx.GradientStops = _editor.Stops;
        _ctx.GradientAlphaStops = _editor.AlphaStops;
        _ctx.GradientInterpolation = _editor.Interpolation;
        _ctx.GradientDither = _editor.Dither;
        _ctx.GradientColorSpace = _editor.ColorSpace;
        ShowStatus(UiStrings.GradientMaker_UsedOnTool);
    }

    /// <summary>올리기: 바뀐 것이 있거나 저장한 적 없으면 먼저 저장하고 에셋 올리기 창을 연다.</summary>
    private async Task PublishAsync()
    {
        if ((Dirty || AssetId is null) && !Save()) return;
        await AssetPublishDialog.RunAsync(_owner(), AssetId!);
    }

    /// <summary>닫을 때: 에셋 알림을 떼고 반짝임을 멈춘다.</summary>
    internal void Shutdown()
    {
        _shutDown = true;
        AppAssets.Changed -= OnAssetsChanged;
        _nudge.Stop();
    }
}
