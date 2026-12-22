using Avalonia.VisualTree;
using Chickxel.Core.Edit;
using Chickxel.App.Localization;

namespace Chickxel.App;

/// <summary>
/// 그라데이션 도구의 칠하기 효과 묶음(<see cref="GradientFillOptions"/>): 모양(모양·반복·거울·거꾸로), 띠·칸(딱딱 끊는 띠 수·블록 크기),
/// 더티(세기·크기·무늬·씨앗), 칠할 곳(전체·끈 사각형·투명한 곳 두기·아래 위에 섞기). 값은 바뀌는 대로 도구 설정에 저장된다.
/// </summary>
public sealed partial class ToolOptionsPanel
{
    private GroupBox _gradientShapeBox = null!, _gradientBandsBox = null!, _gradientDirtBox = null!, _gradientAreaBox = null!;
    private ComboBox _gradientShape = null!, _gradientDirtStyle = null!, _gradientArea = null!;
    private NumericUpDown _gradientRepeat = null!, _gradientBands = null!, _gradientBlock = null!, _gradientDirt = null!, _gradientDirtSize = null!, _gradientDirtSeed = null!;
    private CheckBox _gradientMirror = null!, _gradientReverse = null!, _gradientOpaqueOnly = null!, _gradientBlendOver = null!;
    private Control _gradientDirtRows = null!;

    /// <summary>그라데이션 칠하기 효과 묶음을 만든다(생성자에서 한 번).</summary>
    private void BuildGradientFill()
    {
        // ── 모양
        _gradientShape = Ui.Combo(150, UiStrings.GradientFill_ShapeLinear, UiStrings.GradientFill_ShapeReflected, UiStrings.GradientFill_ShapeRadial,
            UiStrings.GradientFill_ShapeDiamond, UiStrings.GradientFill_ShapeSquare, UiStrings.GradientFill_ShapeAngle);
        _gradientShape.Tip(UiStrings.GradientFill_ShapeTip);
        _gradientShape.SelectionChanged += (_, _) =>
        {
            if (_gradientShape.SelectedIndex >= 0) EditFill(o => o with { Shape = (GradientShape)_gradientShape.SelectedIndex });
        };
        _gradientRepeat = FillNum(1, GradientFillOptions.MaxRepeat, "gradient.fill.repeat", UiStrings.GradientFill_RepeatTip, (o, v) => o with { Repeat = v }, 1, 2, 3, 4, 6, 8);
        _gradientMirror = Check(UiStrings.GradientFill_Mirror, UiStrings.GradientFill_MirrorTip, v => EditFill(o => o with { Mirror = v }));
        _gradientReverse = Check(UiStrings.GradientFill_Reverse, UiStrings.GradientFill_ReverseTip, v => EditFill(o => o with { Reverse = v }));
        var reset = Ui.Button(VectorIcon.Undo2, UiStrings.GradientFill_Reset, (_, _) => _ctx.GradientFill = GradientFillOptions.Default).Tip(UiStrings.GradientFill_ResetTip);
        reset.Focusable = false;
        reset.HorizontalAlignment = HorizontalAlignment.Left;
        _gradientShapeBox = InfoGroup(UiStrings.GradientFill_ShapeGroup, UiStrings.GradientFill_ShapeInfo, Ui.Stack(
            FormRow(UiStrings.GradientFill_Shape, _gradientShape),
            FormRow(UiStrings.GradientFill_Repeat, _gradientRepeat, UiStrings.GradientFill_Times),
            _gradientMirror, _gradientReverse, reset));

        // ── 띠·칸
        _gradientBands = FillNum(0, GradientFillOptions.MaxBands, "gradient.fill.bands", UiStrings.GradientFill_BandsTip, (o, v) => o with { Bands = v }, 0, 3, 4, 5, 6, 8, 12, 16);
        _gradientBlock = FillNum(1, GradientFillOptions.MaxBlockSize, "gradient.fill.block", UiStrings.GradientFill_BlockTip, (o, v) => o with { BlockSize = v }, 1, 2, 3, 4, 6, 8, 16);
        _gradientBandsBox = InfoGroup(UiStrings.GradientFill_BandsGroup, UiStrings.GradientFill_BandsInfo, Ui.Stack(
            FormRow(UiStrings.GradientFill_Bands, _gradientBands),
            FormRow(UiStrings.GradientFill_Block, _gradientBlock, "px")));

        // ── 더티
        _gradientDirt = FillNum(0, 100, "gradient.fill.dirt", UiStrings.GradientFill_DirtTip, (o, v) => o with { DirtStrength = v }, 0, 10, 20, 30, 50, 75, 100);
        _gradientDirtSize = FillNum(1, GradientFillOptions.MaxDirtSize, "gradient.fill.dirtSize", UiStrings.GradientFill_DirtSizeTip, (o, v) => o with { DirtSize = v }, 1, 2, 3, 4, 6, 8, 16);
        _gradientDirtStyle = Ui.Combo(150, UiStrings.GradientFill_DirtGrain, UiStrings.GradientFill_DirtCloud, UiStrings.GradientFill_DirtScratch);
        _gradientDirtStyle.Tip(UiStrings.GradientFill_DirtStyleTip);
        _gradientDirtStyle.SelectionChanged += (_, _) =>
        {
            if (_gradientDirtStyle.SelectedIndex >= 0) EditFill(o => o with { DirtStyle = (GradientDirtStyle)_gradientDirtStyle.SelectedIndex });
        };
        _gradientDirtSeed = FillNum(0, 9999, "gradient.fill.seed", UiStrings.GradientFill_SeedTip, (o, v) => o with { DirtSeed = v });
        var shuffle = Ui.IconButton(VectorIcon.Shuffle, UiStrings.GradientFill_NewSeedTip, (_, _) => EditFill(o => o with { DirtSeed = Random.Shared.Next(0, 10000) }), size: 13);
        shuffle.Focusable = false;
        _gradientDirtRows = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                FormRow(UiStrings.GradientFill_DirtSize, _gradientDirtSize, "px"),
                FormRow(UiStrings.GradientFill_DirtStyle, _gradientDirtStyle),
                FormRow(UiStrings.GradientFill_Seed, Ui.Row(_gradientDirtSeed, shuffle)),
            },
        };
        _gradientDirtBox = InfoGroup(UiStrings.GradientFill_DirtGroup, UiStrings.GradientFill_DirtInfo, Ui.Stack(
            FormRow(UiStrings.GradientFill_Dirt, _gradientDirt, "%"),
            _gradientDirtRows));

        // ── 칠할 곳
        _gradientArea = Ui.Combo(150, UiStrings.GradientFill_AreaEverywhere, UiStrings.GradientFill_AreaDragBox);
        _gradientArea.Tip(UiStrings.GradientFill_AreaTip);
        _gradientArea.SelectionChanged += (_, _) =>
        {
            if (_gradientArea.SelectedIndex >= 0) EditFill(o => o with { Area = (GradientArea)_gradientArea.SelectedIndex });
        };
        _gradientOpaqueOnly = Check(UiStrings.GradientFill_OpaqueOnly, UiStrings.GradientFill_OpaqueOnlyTip, v => EditFill(o => o with { OpaqueOnly = v }));
        _gradientBlendOver = Check(UiStrings.GradientFill_BlendOver, UiStrings.GradientFill_BlendOverTip, v => EditFill(o => o with { BlendOver = v }));
        _gradientAreaBox = InfoGroup(UiStrings.GradientFill_AreaGroup, UiStrings.GradientFill_AreaInfo, Ui.Stack(
            FormRow(UiStrings.GradientFill_Area, _gradientArea),
            _gradientOpaqueOnly, _gradientBlendOver));
    }

    private NumericUpDown FillNum(int min, int max, string recentKey, string tip, Func<GradientFillOptions, int, GradientFillOptions> set, params decimal[] presets)
    {
        var num = NumBox(min, max, v => EditFill(o => set(o, v))).RecentKey(recentKey);
        if (presets.Length > 0) num.Presets(presets);
        num.Tip(tip);
        return num;
    }

    private void EditFill(Func<GradientFillOptions, GradientFillOptions> change)
    {
        if (!_updating) _ctx.GradientFill = change(_ctx.GradientFill);
    }

    /// <summary>칠하기 효과 묶음에 지금 값을 넣는다(<see cref="Refresh"/>의 갱신 중에 부름).</summary>
    private void RefreshGradientFill()
    {
        var o = _ctx.GradientFill;
        _gradientShape.SelectedIndex = (int)o.Shape;
        _gradientRepeat.Value = o.Repeat;
        _gradientMirror.IsChecked = o.Mirror;
        _gradientMirror.IsVisible = o.Repeat > 1;
        _gradientReverse.IsChecked = o.Reverse;
        _gradientBands.Value = o.Bands;
        _gradientBlock.Value = o.BlockSize;
        _gradientDirt.Value = o.DirtStrength;
        _gradientDirtSize.Value = o.DirtSize;
        _gradientDirtStyle.SelectedIndex = (int)o.DirtStyle;
        _gradientDirtSeed.Value = o.DirtSeed;
        _gradientDirtRows.IsVisible = o.DirtStrength > 0;
        _gradientArea.SelectedIndex = (int)o.Area;
        _gradientOpaqueOnly.IsChecked = o.OpaqueOnly;
        _gradientBlendOver.IsChecked = o.BlendOver;
    }

    private Control[] GradientFillBoxes => [_gradientShapeBox, _gradientBandsBox, _gradientDirtBox, _gradientAreaBox];

    /// <summary>칠하기 효과 묶음 안 컨트롤의 가이드 자리: 그라데이션 효과 쪽의 그 묶음 절(아니면 null).</summary>
    private HelpTarget? GradientFillHelpTarget(Control c)
    {
        (Control Box, string Anchor)[] boxes =
        [
            (_gradientShapeBox, UiStrings.GradientFill_ShapeGroup), (_gradientBandsBox, UiStrings.GradientFill_BandsGroup),
            (_gradientDirtBox, UiStrings.GradientFill_DirtGroup), (_gradientAreaBox, UiStrings.GradientFill_AreaGroup),
        ];
        foreach (var (box, anchor) in boxes)
            if (c == box || c.FindAncestorOfType<GroupBox>() == box) return new("tools-gradient-effects", Anchor: anchor);
        return null;
    }
}
