using Avalonia.VisualTree;
using Chickxel.App.Localization;
using Chickxel.Core.Assets;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>
/// 도구 설정의 브러시 도구 묶음: 브러시 고르기(내 브러시, 그다음 받은 브러시)·새로·복제·이름 바꾸기·지우기·가져오기·내보내기·홈페이지에 올리기·기본 브러시 되돌리기와
/// 획 미리보기, 도장(모양·크기·간격·무늬·밀도), 굵기 변화(시작·끝 가늘게·가장 가는 크기·불투명도도·필압·속도), 흔들림(위치·크기·색조·채도·명도),
/// 색·불투명도(색 고르기·바뀌는 길이·불투명도·가장자리 흐림). 받은 브러시는 읽기 전용이라 값 칸이 꺼지고 복제 안내가 보인다.
/// 손떨림 보정(끌어 그리는 도구 공통)과 문지르기(방식·세기) 묶음도 여기서 만든다. 줄 이름 칸은 묶음 상자들에 걸쳐 같은 폭이다.
/// </summary>
public sealed partial class ToolOptionsPanel
{
    private const string BrushLabelGroup = "brushLabel";

    private GroupBox _brushPresetBox = null!, _brushTipBox = null!, _brushDynamicsBox = null!, _brushJitterBox = null!, _brushColorBox = null!;
    private GroupBox _stabilizerBox = null!, _smudgeBox = null!;
    private readonly ComboBox _brushList = new() { Width = 170, Margin = new Thickness(3), Focusable = false };
    private readonly ToolOptionsPanel.StampView _brushPreviewView = new() { Width = 256, Height = 96, Margin = new Thickness(3) };
    private PixelImage? _brushPreviewImage;
    private (BrushPreset Preset, Color32 Primary, Color32 Secondary)? _brushPreviewShown;
    private Button[] _brushMineOnly = [];
    private TextBlock _brushReadOnly = null!;
    /// <summary>받은 브러시를 고르면 꺼지는 값 묶음.</summary>
    private Control[] _brushValueBoxes = [];
    private readonly TabStrip _brushShape = new(TabStripKind.Segmented) { Focusable = false, IsTabStop = false, Margin = default };
    private NumericUpDown _brushSize = null!, _brushSpacing = null!, _brushDensity = null!, _brushOpacity = null!, _brushSoftness = null!;
    private NumericUpDown _brushStartTaper = null!, _brushEndTaper = null!, _brushTaperMin = null!, _brushPressureSize = null!, _brushPressureOpacity = null!, _brushSpeedSize = null!;
    private NumericUpDown _brushJitterPos = null!, _brushJitterSize = null!, _brushJitterHue = null!, _brushJitterSat = null!, _brushJitterBright = null!;
    private NumericUpDown _brushColorPeriod = null!;
    private ComboBox _brushTexture = null!, _brushColorSource = null!;
    private CheckBox _brushTaperOpacity = null!;
    private Control _brushDensityRow = null!, _brushColorPeriodRow = null!;
    private NumericUpDown _stabilizer = null!, _smudgeStrength = null!, _smudgeSize = null!;
    private ComboBox _smudgeMode = null!;
    private Control _smudgeStrengthRow = null!;

    private static FileFilter BrushFileFilter => new(UiStrings.Brush_FileType, "*" + BrushLibrary.FileExtension);

    /// <summary>브러시·손떨림 보정·문지르기 묶음을 만든다(생성자에서 한 번).</summary>
    private void BuildBrushTool()
    {
        // ── 브러시 고르기와 모음 동작
        _brushList.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<BrushPreset>((p, _) => p is null ? null : BrushItem(p));
        _brushList.Tip(UiStrings.Brush_ListTip);
        _brushList.SelectionChanged += (_, _) =>
        {
            if (!_updating && _brushList.SelectedItem is BrushPreset p) _ctx.BrushPresetId = p.Id;
        };
        Button Icon(VectorIcon icon, string tip, Action action)
        {
            var b = Ui.IconButton(icon, tip, (_, _) => action(), size: 13);
            b.Focusable = false;
            return b;
        }
        var newBrush = Icon(VectorIcon.Plus, UiStrings.Brush_NewTip, NewBrush);
        var duplicate = Icon(VectorIcon.Copy, UiStrings.Brush_DuplicateTip, DuplicateBrush);
        var rename = Icon(VectorIcon.Pencil, UiStrings.Brush_RenameTip, RenameBrush);
        var delete = Danger(Icon(VectorIcon.Trash, UiStrings.Brush_DeleteTip, DeleteBrush));
        var import = Icon(VectorIcon.Download, UiStrings.Brush_ImportTip, ImportBrushes);
        var export = Icon(VectorIcon.Upload, UiStrings.Brush_ExportTip, ExportBrush);
        var restore = Icon(VectorIcon.Undo2, UiStrings.Brush_RestoreTip, RestoreDefaultBrushes);
        var publish = Ui.Button(VectorIcon.Globe, UiStrings.Brush_Publish, async (_, _) => await PublishBrushAsync()).Tip(UiStrings.Brush_PublishTip);
        publish.Focusable = false;
        _brushMineOnly = [rename, delete, publish];
        var buttons = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 2, LineSpacing = 2 };
        buttons.Children.AddRange([newBrush, duplicate, rename, delete, import, export, restore, publish]);
        _brushReadOnly = new TextBlock
        {
            Text = UiStrings.Brush_ReadOnlyNote, TextWrapping = TextWrapping.Wrap, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize,
            Margin = new Thickness(3, 0, 3, 2), MaxWidth = 300, HorizontalAlignment = HorizontalAlignment.Left,
        };
        _brushPreviewView.Tip(UiStrings.Brush_PreviewTip);
        _brushPresetBox = InfoGroup(UiStrings.Brush_Group, UiStrings.Brush_Info, Ui.Stack(
            Ui.Row(Ui.Label(UiStrings.Brush_List), _brushList), buttons, _brushReadOnly, _brushPreviewView));

        // ── 도장
        foreach (var s in BrushShapes)
            _brushShape.Add(s.Text, (g, r, b) => VectorIcons.Draw(g, s.Icon, r, 10, b, filled: true), s.Tip);
        _brushShape.SelectionChanged += (_, _) =>
        {
            if (!_updating && _brushShape.SelectedIndex >= 0) EditBrush(p => p with { Shape = BrushShapes[_brushShape.SelectedIndex].Shape });
        };
        _brushSize = BrushNum(1, BrushFootprint.MaxSize, "brush.size", UiStrings.Brush_SizeTip, (p, v) => p with { Size = v }, 1, 2, 3, 4, 6, 8, 12, 16, 24, 32);
        _brushSpacing = BrushNum(1, BrushPreset.MaxSpacing, "brush.preset.spacing", UiStrings.Brush_SpacingTip, (p, v) => p with { Spacing = v }, 1, 2, 3, 4, 6, 8, 12, 16);
        _brushTexture = Ui.Combo(150, UiStrings.Brush_TextureNone, UiStrings.Brush_TextureNoise, UiStrings.Brush_TextureOrdered);
        _brushTexture.Tip(UiStrings.Brush_TextureTip);
        _brushTexture.SelectionChanged += (_, _) =>
        {
            if (!_updating && _brushTexture.SelectedIndex >= 0) EditBrush(p => p with { Texture = (BrushTexture)_brushTexture.SelectedIndex });
        };
        _brushDensity = BrushNum(1, 100, "brush.preset.density", UiStrings.Brush_DensityTip, (p, v) => p with { Density = v }, 10, 20, 25, 33, 50, 66, 75, 100);
        _brushDensityRow = FormRow(UiStrings.Brush_Density, _brushDensity, "%");
        // 모양 단추는 글이 길어 이름 칸 없이 한 줄을 다 쓴다(브러시 설정의 모양 단추와 같음).
        _brushShape.Tip(UiStrings.Brush_Shape);
        _brushTipBox = Ui.Group(UiStrings.Brush_TipGroup, Ui.Stack(
            _brushShape,
            FormRow(UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_CAF69A1BB7, _brushSize, "px"),
            FormRow(UiStrings.Brush_Spacing, _brushSpacing, "px"),
            FormRow(UiStrings.Brush_Texture, _brushTexture),
            _brushDensityRow));

        // ── 굵기 변화
        _brushStartTaper = BrushNum(0, BrushPreset.MaxTaper, "brush.preset.taper", UiStrings.Brush_StartTaperTip, (p, v) => p with { StartTaper = v }, 0, 4, 8, 12, 16, 24, 32, 64);
        _brushEndTaper = BrushNum(0, BrushPreset.MaxTaper, "brush.preset.taper", UiStrings.Brush_EndTaperTip, (p, v) => p with { EndTaper = v }, 0, 4, 8, 12, 16, 24, 32, 64);
        _brushTaperMin = BrushNum(0, 100, "brush.preset.taperMin", UiStrings.Brush_TaperMinTip, (p, v) => p with { TaperMinSize = v }, 0, 10, 25, 33, 50, 75);
        _brushTaperOpacity = Check(UiStrings.Brush_TaperOpacity, UiStrings.Brush_TaperOpacityTip, v => EditBrush(p => p with { TaperOpacity = v }));
        _brushPressureSize = BrushNum(0, 100, "brush.preset.pressure", UiStrings.Brush_PressureSizeTip, (p, v) => p with { PressureSize = v }, 0, 25, 50, 75, 100);
        _brushPressureOpacity = BrushNum(0, 100, "brush.preset.pressure", UiStrings.Brush_PressureOpacityTip, (p, v) => p with { PressureOpacity = v }, 0, 25, 50, 75, 100);
        _brushSpeedSize = BrushNum(-100, 100, "brush.preset.speed", UiStrings.Brush_SpeedSizeTip, (p, v) => p with { SpeedSize = v }, -100, -50, -25, 0, 25, 50, 100);
        _brushDynamicsBox = InfoGroup(UiStrings.Brush_DynamicsGroup, UiStrings.Brush_DynamicsInfo, Ui.Stack(
            FormRow(UiStrings.Brush_StartTaper, _brushStartTaper, "px"),
            FormRow(UiStrings.Brush_EndTaper, _brushEndTaper, "px"),
            FormRow(UiStrings.Brush_TaperMin, _brushTaperMin, "%"),
            _brushTaperOpacity,
            FormRow(UiStrings.Brush_PressureSize, _brushPressureSize, "%"),
            FormRow(UiStrings.Brush_PressureOpacity, _brushPressureOpacity, "%"),
            FormRow(UiStrings.Brush_SpeedSize, _brushSpeedSize, "%")));

        // ── 흔들림
        _brushJitterPos = BrushNum(0, BrushPreset.MaxPositionJitter, "brush.preset.jitterPos", UiStrings.Brush_JitterPositionTip, (p, v) => p with { PositionJitter = v }, 0, 1, 2, 3, 4, 6, 8);
        _brushJitterSize = BrushNum(0, 100, "brush.preset.jitter", UiStrings.Brush_JitterSizeTip, (p, v) => p with { SizeJitter = v }, 0, 10, 25, 50, 75, 100);
        _brushJitterHue = BrushNum(0, BrushPreset.MaxHueJitter, "brush.preset.jitterHue", UiStrings.Brush_JitterHueTip, (p, v) => p with { HueJitter = v }, 0, 5, 10, 20, 30, 60, 180);
        _brushJitterSat = BrushNum(0, 100, "brush.preset.jitter", UiStrings.Brush_JitterSaturationTip, (p, v) => p with { SaturationJitter = v }, 0, 5, 10, 20, 30, 50);
        _brushJitterBright = BrushNum(0, 100, "brush.preset.jitter", UiStrings.Brush_JitterBrightnessTip, (p, v) => p with { BrightnessJitter = v }, 0, 5, 10, 20, 30, 50);
        _brushJitterBox = Ui.Group(UiStrings.Brush_JitterGroup, Ui.Stack(
            FormRow(UiStrings.Brush_JitterPosition, _brushJitterPos, "px"),
            FormRow(UiStrings.Brush_JitterSize, _brushJitterSize, "%"),
            FormRow(UiStrings.Brush_JitterHue, _brushJitterHue, "°"),
            FormRow(UiStrings.Brush_JitterSaturation, _brushJitterSat, "%"),
            FormRow(UiStrings.Brush_JitterBrightness, _brushJitterBright, "%")));

        // ── 색·불투명도
        // 순서 = BrushColorSource 값
        _brushColorSource = Ui.Combo(150, UiStrings.Brush_ColorPrimary, UiStrings.Brush_ColorSecondary, UiStrings.Brush_ColorRandom, UiStrings.Brush_ColorAlong);
        _brushColorSource.Tip(UiStrings.Brush_ColorTip);
        _brushColorSource.SelectionChanged += (_, _) =>
        {
            if (!_updating && _brushColorSource.SelectedIndex >= 0) EditBrush(p => p with { ColorSource = (BrushColorSource)_brushColorSource.SelectedIndex });
        };
        _brushColorPeriod = BrushNum(BrushPreset.MinColorPeriod, BrushPreset.MaxColorPeriod, "brush.preset.period", UiStrings.Brush_ColorPeriodTip,
            (p, v) => p with { ColorPeriod = v }, 8, 16, 32, 64, 128);
        _brushColorPeriodRow = FormRow(UiStrings.Brush_ColorPeriod, _brushColorPeriod, "px");
        _brushOpacity = BrushNum(1, 100, "brush.preset.opacity", UiStrings.Brush_OpacityTip, (p, v) => p with { Opacity = v }, 10, 25, 33, 50, 66, 75, 100);
        _brushSoftness = BrushNum(0, 100, "brush.preset.softness", UiStrings.Brush_SoftnessTip, (p, v) => p with { Softness = v }, 0, 25, 50, 75, 100);
        _brushColorBox = Ui.Group(UiStrings.Brush_ColorGroup, Ui.Stack(
            FormRow(UiStrings.Brush_Color, _brushColorSource),
            _brushColorPeriodRow,
            FormRow(UiStrings.Brush_Opacity, _brushOpacity, "%"),
            FormRow(UiStrings.Brush_Softness, _brushSoftness, "%")));
        _brushValueBoxes = [_brushTipBox, _brushDynamicsBox, _brushJitterBox, _brushColorBox];

        // ── 손떨림 보정(끌어 그리는 도구 공통)
        _stabilizer = NumBox(0, StrokeStabilizer.MaxStrength, v => _ctx.Stabilizer = v).Presets(0, 1, 2, 3, 4, 5, 6, 8, 10).RecentKey("stroke.stabilizer");
        _stabilizer.Tip(UiStrings.Stabilizer_Tip);
        _stabilizerBox = InfoGroup(UiStrings.Stabilizer_Group, UiStrings.Stabilizer_Info, Ui.Stack(FormRow(UiStrings.Stabilizer_Strength, _stabilizer)));

        // ── 문지르기
        // 순서 = SmudgeMode 값
        _smudgeMode = Ui.Combo(150, UiStrings.Smudge_ModeBlend, UiStrings.Smudge_ModePush);
        _smudgeMode.Tip(UiStrings.Smudge_ModeTip);
        _smudgeMode.SelectionChanged += (_, _) =>
        {
            if (!_updating && _smudgeMode.SelectedIndex >= 0) _ctx.SmudgeMode = (SmudgeMode)_smudgeMode.SelectedIndex;
        };
        _smudgeStrength = NumBox(1, 100, v => _ctx.SmudgeStrength = v).Presets(10, 25, 33, 50, 66, 75, 90, 100).Unit("%").RecentKey("smudge.strength");
        _smudgeStrength.Tip(UiStrings.Smudge_StrengthTip);
        _smudgeStrengthRow = FormRow(UiStrings.Smudge_Strength, _smudgeStrength, "%");
        _smudgeSize = NumBox(1, BrushFootprint.MaxSize, v => _ctx.SmudgeSize = v).Presets(2, 3, 4, 6, 8, 12, 16, 24, 32).RecentKey("smudge.size");
        _smudgeSize.Tip(UiStrings.Smudge_SizeTip);
        _smudgeBox = InfoGroup(UiStrings.Smudge_Group, UiStrings.Smudge_Info, Ui.Stack(
            FormRow(UiStrings.Smudge_Mode, _smudgeMode),
            FormRow(UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_CAF69A1BB7, _smudgeSize, "px"),
            _smudgeStrengthRow));

        _ctx.BrushesChanged += (_, _) => RefreshBrushList();
        RefreshBrushList();
    }

    /// <summary>"이름 | 값 [단위]" 줄: 이름 칸은 브러시·보정·문지르기 묶음에 걸쳐 같은 폭.</summary>
    private static Grid FormRow(string label, Control content, string? unit = null)
    {
        var grid = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto) { SharedSizeGroup = BrushLabelGroup }, new ColumnDefinition(GridLength.Auto) },
            Margin = new Thickness(0, 1),
        };
        var l = Ui.Label(label);
        l.VerticalAlignment = VerticalAlignment.Center;
        l.Margin = new Thickness(3, 0, 6, 0);
        Control value = unit is null ? content : Ui.Row(content, Ui.Label(unit));
        Grid.SetColumn(value, 1);
        grid.Children.Add(l);
        grid.Children.Add(value);
        return grid;
    }

    /// <summary>고른 브러시의 정수 값 칸(바꾸면 바로 브러시에 — 받은 브러시는 바뀌지 않음).</summary>
    private NumericUpDown BrushNum(int min, int max, string recentKey, string tip, Func<BrushPreset, int, BrushPreset> set, params decimal[] presets)
    {
        var num = NumBox(min, max, v => EditBrush(p => set(p, v))).Presets(presets).RecentKey(recentKey);
        num.Tip(tip);
        return num;
    }

    private void EditBrush(Func<BrushPreset, BrushPreset> change)
    {
        if (!_updating) _ctx.EditBrushPreset(change);
    }

    /// <summary>브러시 목록 한 줄: 이름(받은 브러시는 앞에 들어온 길 아이콘과 풍선).</summary>
    private Control BrushItem(BrushPreset preset)
    {
        var row = Ui.Row(Ui.Label(preset.Name));
        if (_ctx.IsInstalledBrush(preset) && AppAssets.Catalog.Find(preset.Id) is { } entry)
        {
            row.Children.Insert(0, Ui.Icon(entry.Source == AssetSources.File ? VectorIcon.Package : VectorIcon.Globe, 12));
            ToolTip.SetTip(row, AppAssets.SourceText(entry.Source));
        }
        return row;
    }

    /// <summary>브러시 목록을 다시 채운다(모음·받은 브러시가 바뀌었을 때).</summary>
    private void RefreshBrushList()
    {
        bool wasUpdating = _updating;
        _updating = true;
        try { _brushList.ItemsSource = _ctx.AllBrushes.ToList(); }
        finally { _updating = wasUpdating; }
        RefreshBrush();
    }

    /// <summary>고른 브러시의 값·미리보기, 보정·문지르기 값을 보인다(<see cref="_updating"/> 안에서도 부름).</summary>
    private void RefreshBrush()
    {
        var p = _ctx.BrushPreset;
        bool installed = _ctx.IsInstalledBrush(p);
        bool wasUpdating = _updating;
        _updating = true;
        try
        {
            if (!ReferenceEquals(_brushList.ItemsSource, null) && _brushList.Items.OfType<BrushPreset>().FirstOrDefault(i => i.Id == p.Id) is { } shown && shown != p)
                RefreshBrushListItems();
            _brushList.SelectedItem = _brushList.Items.OfType<BrushPreset>().FirstOrDefault(i => i.Id == p.Id);
            _brushShape.SelectedIndex = Array.FindIndex(BrushShapes, s => s.Shape == p.Shape);
            _brushSize.Value = p.Size;
            _brushSpacing.Value = p.Spacing;
            _brushTexture.SelectedIndex = (int)p.Texture;
            _brushDensity.Value = p.Density;
            _brushDensityRow.IsVisible = p.Texture != BrushTexture.None;
            _brushStartTaper.Value = p.StartTaper;
            _brushEndTaper.Value = p.EndTaper;
            _brushTaperMin.Value = p.TaperMinSize;
            _brushTaperOpacity.IsChecked = p.TaperOpacity;
            _brushPressureSize.Value = p.PressureSize;
            _brushPressureOpacity.Value = p.PressureOpacity;
            _brushSpeedSize.Value = p.SpeedSize;
            _brushJitterPos.Value = p.PositionJitter;
            _brushJitterSize.Value = p.SizeJitter;
            _brushJitterHue.Value = p.HueJitter;
            _brushJitterSat.Value = p.SaturationJitter;
            _brushJitterBright.Value = p.BrightnessJitter;
            _brushColorSource.SelectedIndex = (int)p.ColorSource;
            _brushColorPeriod.Value = p.ColorPeriod;
            _brushColorPeriodRow.IsVisible = p.ColorSource == BrushColorSource.AlongStroke;
            _brushOpacity.Value = p.Opacity;
            _brushSoftness.Value = p.Softness;
            _stabilizer.Value = _ctx.Stabilizer;
            _smudgeMode.SelectedIndex = (int)_ctx.SmudgeMode;
            _smudgeStrength.Value = _ctx.SmudgeStrength;
            _smudgeSize.Value = _ctx.SmudgeSize;
            _smudgeStrengthRow.IsVisible = _ctx.SmudgeMode == SmudgeMode.Blend;
        }
        finally { _updating = wasUpdating; }
        foreach (var b in _brushMineOnly) b.IsEnabled = !installed;
        foreach (var box in _brushValueBoxes) box.IsEnabled = !installed;
        _brushReadOnly.IsVisible = installed;
        RefreshBrushPreview(p);
    }

    /// <summary>목록의 항목이 예전 값(이름이 바뀐 브러시 등)이면 새 값으로 다시 채운다.</summary>
    private void RefreshBrushListItems() => _brushList.ItemsSource = _ctx.AllBrushes.ToList();

    /// <summary>획 미리보기: 지금 색(투명하면 미리보기 색)으로, 값이나 색이 바뀌었을 때만 다시 그린다.</summary>
    private void RefreshBrushPreview(BrushPreset p)
    {
        if (!_brushPresetBox.IsVisible && _brushPreviewImage is not null) return;
        var c1 = _ctx.Primary.A == 0 ? Chickxel.Core.Edit.BrushPreview.DefaultPrimary : _ctx.Primary;
        var c2 = _ctx.Secondary.A == 0 ? Chickxel.Core.Edit.BrushPreview.DefaultSecondary : _ctx.Secondary;
        if (_brushPreviewShown is { } shown && shown.Preset == p && shown.Primary == c1 && shown.Secondary == c2) return;
        _brushPreviewShown = (p, c1, c2);
        _brushPreviewImage = Chickxel.Core.Edit.BrushPreview.Render(p, 128, 48, c1, c2);
        _brushPreviewView.Image = _brushPreviewImage;
        _brushPreviewView.InvalidateVisual();
    }

    // ───────────── 모음 동작 ─────────────

    private Window? Owner => Ui.WindowOf(this) as Window;

    /// <summary>모음에 더하고 고른다(이름이 겹치면 " (2)" …).</summary>
    private void AddBrush(BrushPreset preset)
    {
        var library = _ctx.Brushes;
        var added = preset.Normalized() with { Id = Guid.NewGuid().ToString("N"), Name = library.UniqueName(preset.Name) };
        library.Presets.Add(added);
        _ctx.BrushPresetId = added.Id;
        _ctx.NotifyBrushesEdited();
    }

    private void NewBrush()
    {
        if (Owner is not { } owner) return;
        var names = _ctx.Brushes.Presets.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        int n = 1;
        while (names.Contains(UiStrings.FormatBrush_NewName(number: n))) n++;
        if (InputDialog.Ask(owner, UiStrings.Brush_NewTip, UiStrings.Brush_NamePrompt, UiStrings.FormatBrush_NewName(number: n)) is not { } name) return;
        AddBrush(EditorContext.DefaultBrushes()[0] with { Name = name });
    }

    private void DuplicateBrush() => AddBrush(_ctx.BrushPreset);

    private void RenameBrush()
    {
        var p = _ctx.BrushPreset;
        if (Owner is not { } owner || _ctx.IsInstalledBrush(p)) return;
        if (InputDialog.Ask(owner, UiStrings.Brush_RenameTip, UiStrings.Brush_NamePrompt, p.Name) is not { } name || name == p.Name) return;
        _ctx.EditBrushPreset(b => b with { Name = _ctx.Brushes.UniqueName(name, b.Id) });
    }

    private void DeleteBrush()
    {
        var p = _ctx.BrushPreset;
        var library = _ctx.Brushes;
        int at = library.Presets.FindIndex(b => b.Id == p.Id);
        if (Owner is not { } owner || at < 0) return;
        if (Ui.Ask(owner, UiStrings.FormatBrush_DeleteConfirm(name: p.Name), UiStrings.Brush_DeleteTip, MessageButtons.OKCancel, MessageIcon.Warning,
                okText: UiStrings.Brush_Delete) != DialogResult.OK) return;
        library.Presets.RemoveAt(at);
        _ctx.BrushPresetId = library.Presets.Count > 0 ? library.Presets[Math.Min(at, library.Presets.Count - 1)].Id : null;
        _ctx.NotifyBrushesEdited();
    }

    /// <summary>기본 브러시 되돌리기: 기본 브러시 중 같은 이름이 없는 것을 끝에 다시 더한다(고친 브러시는 그대로).</summary>
    private void RestoreDefaultBrushes()
    {
        var library = _ctx.Brushes;
        var names = library.Presets.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = EditorContext.DefaultBrushes().Where(p => !names.Contains(p.Name)).ToList();
        if (missing.Count == 0)
        {
            ShowStatus(UiStrings.Brush_RestoreNothing);
            return;
        }
        library.Presets.AddRange(missing);
        _ctx.NotifyBrushesEdited();
        ShowStatus(UiStrings.FormatBrush_Restored(count: missing.Count));
    }

    private void ImportBrushes()
    {
        if (Owner is not { } owner) return;
        var paths = Ui.OpenFiles(owner, UiStrings.Brush_ImportTip, null, BrushFileFilter);
        ImportBrushFiles(owner, _ctx, paths, ShowStatus);
    }

    /// <summary>브러시 파일들을 새 브러시로 더하고 마지막 것을 고른다(읽을 수 없는 파일은 모아 알림) — 캔버스에 파일을 끌어 놓을 때도 쓴다.</summary>
    internal static void ImportBrushFiles(Window owner, EditorContext ctx, IReadOnlyList<string> paths, Action<string> status)
    {
        if (paths.Count == 0) return;
        var failed = new List<string>();
        var imported = new List<string>();
        foreach (var path in paths)
        {
            BrushPreset? preset = null;
            try { preset = BrushFormat.ParseFile(File.ReadAllText(path), Path.GetFileNameWithoutExtension(path)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            if (preset is null)
            {
                failed.Add(Path.GetFileName(path));
                continue;
            }
            var added = preset with { Id = Guid.NewGuid().ToString("N"), Name = ctx.Brushes.UniqueName(preset.Name) };
            ctx.Brushes.Presets.Add(added);
            ctx.BrushPresetId = added.Id;
            imported.Add(added.Name);
        }
        if (imported.Count > 0)
        {
            ctx.NotifyBrushesEdited();
            status(UiStrings.FormatBrush_Imported(names: string.Join(", ", imported)));
        }
        if (failed.Count > 0) Ui.Error(owner, UiStrings.FormatBrush_ImportFailed(names: string.Join(", ", failed)));
    }

    private void ExportBrush()
    {
        var p = _ctx.BrushPreset;
        if (Owner is not { } owner) return;
        var suggested = ProjectFileName.BaseNameFor(p.Name) + BrushLibrary.FileExtension;
        if (Ui.SaveFile(owner, UiStrings.Brush_ExportTip, null, suggested, BrushLibrary.FileExtension, BrushFileFilter) is not { } path) return;
        try
        {
            AtomicFile.WriteText(path, BrushFormat.SerializeFile(p));
            ShowStatus(UiStrings.FormatBrush_Exported(path: path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Ui.Error(owner, UiStrings.FormatBrush_ExportFailed(error: ex.Message));
        }
    }

    /// <summary>
    /// 고른 내 브러시를 홈페이지(상점)에 올린다: 지금 값을 내 에셋으로 떠 두고(같은 이름으로 떠 둔 것이 있으면 그 자리 — 다시 올리면 새 버전) 게시 창을 연다(로그인 필요).
    /// </summary>
    private async Task PublishBrushAsync()
    {
        var p = _ctx.BrushPreset;
        if (Owner is not { } owner || _ctx.IsInstalledBrush(p)) return;
        string? handle = AppAssets.MyHandle;
        var existing = AppAssets.Catalog.Brushes.FirstOrDefault(entry => entry.Source == AssetSources.Local && entry.IsOwnedBy(handle)
                                                                         && string.Equals(entry.Name, p.Name, StringComparison.OrdinalIgnoreCase));
        AssetEntry? saved = null;
        if (!AppAssets.Try(owner, () => saved = existing is not null && existing.Brush is { } stored && stored with { Id = p.Id } == p
                ? existing
                : AppAssets.Store.SaveBrush(existing?.Id, p), UiStrings.Assets_ActionError) || saved is null) return;
        await AssetPublishDialog.RunAsync(owner, saved.Id);
    }

    /// <summary>브러시·보정·문지르기 묶음 안 컨트롤의 가이드 자리(아니면 null).</summary>
    private HelpTarget? BrushHelpTarget(Control c)
    {
        bool Inside(Control box) => c == box || c.FindAncestorOfType<GroupBox>() == box;
        if (Inside(_brushPresetBox) || Inside(_brushTipBox) || Inside(_brushDynamicsBox) || Inside(_brushJitterBox) || Inside(_brushColorBox))
            return new(HelpTarget.ToolPage(ToolKind.Brush));
        if (Inside(_stabilizerBox)) return new("tools-pencil");
        if (Inside(_smudgeBox)) return new(HelpTarget.ToolPage(ToolKind.Smudge));
        return null;
    }
}
