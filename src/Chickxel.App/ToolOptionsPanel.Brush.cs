using System.Globalization;
using Avalonia.VisualTree;
using Chickxel.App.Localization;
using Chickxel.Core.Assets;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>
/// 도구 설정의 브러시 도구 묶음: 브러시 고르기(내 브러시, 그다음 받은 브러시)·관리·제작과 획 미리보기, 도장(모양·크기·간격·둥글기·각도·획 방향 따라 돌기·개수·무늬·밀도),
/// 굵기 변화(시작·끝 가늘게·가장 가는 크기·불투명도도·필압·속도), 흔들림(위치·크기·각도·불투명도·뒤집기·색조·채도·명도), 색·불투명도(색 고르기·바뀌는 길이·불투명도·가장자리 흐림).
/// 값 줄마다 정보박스(설명 + 그 값만 바꿔 가며 그은 움직이는 예시 — <see cref="BrushSettingDemo"/>)가 붙는다. 받은 브러시도 고칠 수 있다 — 처음 고칠 때 원본은 그대로 두고
/// "이름 사본" 내 브러시로 복사해 고친다(<see cref="EditorContext.EditBrushPreset"/>, 위에 안내 글).
/// 손떨림 보정(끌어 그리는 도구 공통)과 문지르기(방식·세기) 묶음도 여기서 만든다. 줄 이름 칸은 묶음 상자들에 걸쳐 같은 폭이다.
/// 엔진·추가 모양·무늬 변형·이중 브러시·섞기·겹쳐 칠하기·입력 연결은 <c>ToolOptionsPanel.BrushMore.cs</c>.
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
    private TextBlock _brushReadOnly = null!;
    /// <summary>브러시 값 묶음(기능 제작의 브러시 쪽에서는 이것만 보임).</summary>
    private Control[] _brushValueBoxes = [];
    private readonly TabStrip _brushShape = new(TabStripKind.Segmented) { Focusable = false, IsTabStop = false, Margin = default };
    private NumericUpDown _brushSize = null!, _brushSpacing = null!, _brushDensity = null!, _brushOpacity = null!, _brushSoftness = null!;
    private NumericUpDown _brushAngle = null!, _brushRoundness = null!, _brushCount = null!;
    private NumericUpDown _brushStartTaper = null!, _brushEndTaper = null!, _brushTaperMin = null!, _brushPressureSize = null!, _brushPressureOpacity = null!, _brushSpeedSize = null!;
    private NumericUpDown _brushJitterPos = null!, _brushJitterSize = null!, _brushJitterHue = null!, _brushJitterSat = null!, _brushJitterBright = null!;
    private NumericUpDown _brushJitterAngle = null!, _brushJitterOpacity = null!;
    private NumericUpDown _brushColorPeriod = null!, _brushSecondaryOpacity = null!;
    private ComboBox _brushTexture = null!, _brushColorSource = null!, _brushColorCurve = null!, _brushSoftEdge = null!;
    private CheckBox _brushTaperOpacity = null!, _brushTaper = null!, _brushFollowStroke = null!, _brushFlipJitter = null!;
    /// <summary>시작·끝 가늘게 줄들(체크를 끄면 숨김).</summary>
    private Control _brushTaperRows = null!;
    /// <summary>시작·끝 가늘게를 다시 켤 때 되살릴 길이(마지막으로 켜져 있던 값, 처음은 가늘어지는 펜 값).</summary>
    private (int Start, int End) _lastTaper = (12, 16);
    private Control _brushDensityRow = null!, _brushColorPeriodRow = null!, _brushColorCurveRow = null!, _brushSecondaryOpacityRow = null!, _brushSoftEdgeRow = null!;
    private NumericUpDown _stabilizer = null!, _smudgeStrength = null!, _smudgeSize = null!;
    private ComboBox _smudgeMode = null!;
    private Control _smudgeStrengthRow = null!;

    /// <summary>브러시·손떨림 보정·문지르기 묶음을 만든다(생성자에서 한 번).</summary>
    private void BuildBrushTool()
    {
        // ── 엔진
        BuildBrushEngineBox();

        // ── 브러시 고르기(만들기·복제·이름·지우기·가져오기·내보내기·올리기는 에셋 관리자의 브러시 칸 — "브러시 관리…")
        _brushList.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<BrushPreset>((p, _) => p is null ? null : BrushItem(p));
        _brushList.Tip(UiStrings.Brush_ListTip);
        _brushList.SelectionChanged += (_, _) =>
        {
            if (!_updating && _brushList.SelectedItem is BrushPreset p) _ctx.BrushPresetId = p.Id;
        };
        var manage = Ui.Button(VectorIcon.Package, UiStrings.Brush_Manage, (_, _) =>
        {
            if (Owner is { } o) AssetManagerWindow.OpenBrushes(o, _ctx.BrushPresetId);
        }).Tip(UiStrings.Brush_ManageTip);
        manage.Focusable = false;
        var make = Ui.Button(VectorIcon.Sparkles, UiStrings.Brush_Make, (_, _) => EffectMakerWindow.OpenPage(MakerPage.Brushes)).Tip(UiStrings.Brush_MakeTip);
        make.Focusable = false;
        var brushButtons = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(3, 0, 3, 2), Children = { manage, make } };
        _brushReadOnly = new TextBlock
        {
            Text = UiStrings.Brush_ReadOnlyNote, TextWrapping = TextWrapping.Wrap, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize,
            Margin = new Thickness(3, 0, 3, 2), MaxWidth = 300, HorizontalAlignment = HorizontalAlignment.Left,
        };
        _brushPreviewView.Tip(UiStrings.Brush_PreviewTip);
        _brushPresetBox = InfoGroup(UiStrings.Brush_Group, UiStrings.Brush_Info, Ui.Stack(
            Ui.Row(Ui.Label(UiStrings.Brush_List), _brushList), brushButtons, _brushReadOnly, _brushPreviewView));

        // ── 도장
        foreach (var s in BrushShapes)
            _brushShape.Add(s.Text, (g, r, b) => VectorIcons.Draw(g, s.Icon, r, 10, b, filled: true), s.Tip);
        // 넷째 칸 = 커스텀 모양(받은·만든 브러시 모양 — 아래 줄에서 고름).
        _brushShape.Add(UiStrings.BrushTip_Custom, (g, r, b) => VectorIcons.Draw(g, VectorIcon.Image, r, 10, b), UiStrings.BrushTip_CustomTip);
        // 칸이 넷이라 도구 설정 폭에 들어가게 글만 보인다(모양은 풍선 도움말과 획 미리보기로).
        for (int i = 0; i < _brushShape.Count; i++) _brushShape.SetIconVisible(i, false);
        _brushShape.SelectionChanged += (_, _) =>
        {
            if (_updating || _brushShape.SelectedIndex < 0) return;
            if (_brushShape.SelectedIndex < BrushShapes.Length)
            {
                _customTipPending = false;
                EditBrush(p => p with { Shape = BrushShapes[_brushShape.SelectedIndex].Shape, Tip = null });
                RefreshBrush();
            }
            else ChooseCustomTip();
        };
        BuildBrushTipRow();
        _brushSize = BrushNum(1, BrushFootprint.MaxSize, "brush.size", UiStrings.Brush_SizeTip, (p, v) => p with { Size = v }, 1, 2, 3, 4, 6, 8, 12, 16, 24, 32);
        _brushSpacing = BrushNum(1, BrushPreset.MaxSpacing, "brush.preset.spacing", UiStrings.Brush_SpacingTip, (p, v) => p with { Spacing = v }, 1, 2, 3, 4, 6, 8, 12, 16);
        _brushTexture = Ui.Combo(150, TextureNames);
        _brushTexture.Tip(UiStrings.Brush_TextureTip);
        _brushTexture.SelectionChanged += (_, _) =>
        {
            if (_updating || _brushTexture.SelectedIndex < 0) return;
            var texture = (BrushTexture)_brushTexture.SelectedIndex;
            // 그림 무늬를 처음 고르면 첫 모양을 무늬 그림으로
            EditBrush(p => p with { Texture = texture, TextureImage = texture == BrushTexture.Image ? p.TextureImage ?? BrushTipPicker.First : p.TextureImage });
        };
        _brushDensity = BrushNum(1, 100, "brush.preset.density", UiStrings.Brush_DensityTip, (p, v) => p with { Density = v }, 10, 20, 25, 33, 50, 66, 75, 100);
        _brushDensityRow = FormRow(UiStrings.Brush_Density, _brushDensity, "%",
            Demo(UiStrings.Brush_DensityTip, UiStrings.Brush_Density, (p, v) => p with { Density = v }, [10, 30, 60, 100], Pct,
                p => p.Texture == BrushTexture.None ? p with { Texture = BrushTexture.Noise } : p, UiStrings.Brush_TextureNoise));
        _brushAngle = BrushNum(0, BrushPreset.MaxAngle, "brush.preset.angle", UiStrings.Brush_AngleTip, (p, v) => p with { Angle = v }, 0, 15, 30, 45, 60, 90, 135);
        _brushFollowStroke = Check(UiStrings.Brush_FollowStroke, UiStrings.Brush_FollowStrokeTip, v => EditBrush(p => p with { FollowStroke = v }));
        _brushRoundness = BrushNum(BrushPreset.MinRoundness, 100, "brush.preset.roundness", UiStrings.Brush_RoundnessTip, (p, v) => p with { Roundness = v }, 10, 20, 30, 50, 75, 100);
        _brushCount = BrushNum(1, BrushPreset.MaxCount, "brush.preset.count", UiStrings.Brush_CountTip, (p, v) => p with { Count = v }, 1, 2, 3, 4, 6, 8, 12, 16);
        // 모양 단추는 글이 길어 이름 칸 없이 한 줄을 다 쓴다(브러시 설정의 모양 단추와 같음).
        _brushShape.Tip(UiStrings.Brush_Shape);
        _brushTipBox = Ui.Group(UiStrings.Brush_TipGroup, Ui.Stack(
            Ui.Row(_brushShape, Demo(UiStrings.Brush_Shape, UiStrings.Brush_Shape, (p, v) => p with { Shape = BrushShapes[v].Shape, Tip = null },
                [.. Enumerable.Range(0, BrushShapes.Length)], v => BrushShapes[v].Text, p => p with { Size = Math.Max(p.Size, 8) }, Also(SizeText(8)))),
            _brushTipRow,
            BuildBrushExtraTipRows(),
            FormRow(UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_CAF69A1BB7, _brushSize, "px",
                Demo(UiStrings.Brush_SizeTip, UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_CAF69A1BB7, (p, v) => p with { Size = v }, [1, 3, 6, 10, 16], Px)),
            FormRow(UiStrings.Brush_Spacing, _brushSpacing, "px",
                Demo(UiStrings.Brush_SpacingTip, UiStrings.Brush_Spacing, (p, v) => p with { Spacing = v }, [1, 3, 6, 12], Px)),
            FormRow(UiStrings.Brush_Roundness, _brushRoundness, "%",
                Demo(UiStrings.Brush_RoundnessTip, UiStrings.Brush_Roundness, (p, v) => p with { Roundness = v }, [100, 60, 30, 10], Pct,
                    p => p with { Size = Math.Max(p.Size, 9), Angle = p.Angle == 0 && !p.FollowStroke ? 45 : p.Angle }, Also(SizeText(9), AngleText(45)))),
            FormRow(UiStrings.Brush_Angle, _brushAngle, "°",
                Demo(UiStrings.Brush_AngleTip, UiStrings.Brush_Angle, (p, v) => p with { Angle = v }, [0, 45, 90, 135], Deg, Flat, Also(RoundText(30)))),
            Ui.Row(_brushFollowStroke, Demo(UiStrings.Brush_FollowStrokeTip, UiStrings.Brush_FollowStroke, (p, v) => p with { FollowStroke = v != 0 }, [0, 1], OnOff,
                Flat, Also(RoundText(30)))),
            FormRow(UiStrings.Brush_Count, _brushCount, null,
                Demo(UiStrings.Brush_CountTip, UiStrings.Brush_Count, (p, v) => p with { Count = v }, [1, 3, 6], v => v.ToString(CultureInfo.CurrentCulture),
                    p => p with { PositionJitter = Math.Max(p.PositionJitter, 4), Spacing = Math.Max(p.Spacing, 4) },
                    Also(UiStrings.Brush_JitterPosition + " 4px", UiStrings.Brush_Spacing + " 4px"))),
            FormRow(UiStrings.Brush_Texture, _brushTexture, null,
                Demo(UiStrings.Brush_TextureTip, UiStrings.Brush_Texture, (p, v) => p with { Texture = (BrushTexture)v },
                    // 그림 무늬는 무늬 그림이 있어야 보여 예시에서 뺀다
                    [.. Enumerable.Range(0, TextureNames.Length).Where(v => v != (int)BrushTexture.Image)], v => TextureNames[v],
                    p => p with { Size = Math.Max(p.Size, 10), Density = p.Density == 100 ? 40 : p.Density }, Also(SizeText(10), UiStrings.Brush_Density + " 40%"))),
            _brushDensityRow,
            _brushTextureRows = BuildBrushTextureRows()));
        BuildBrushDualBox();

        // ── 굵기 변화
        _brushTaper = Check(UiStrings.Brush_Taper, UiStrings.Brush_TaperTip, on => EditBrush(p => on
            ? p with { StartTaper = _lastTaper.Start, EndTaper = _lastTaper.End }
            : p with { StartTaper = 0, EndTaper = 0 }));
        _brushStartTaper = BrushNum(0, BrushPreset.MaxTaper, "brush.preset.taper", UiStrings.Brush_StartTaperTip, (p, v) => p with { StartTaper = v }, 0, 4, 8, 12, 16, 24, 32, 64);
        _brushEndTaper = BrushNum(0, BrushPreset.MaxTaper, "brush.preset.taper", UiStrings.Brush_EndTaperTip, (p, v) => p with { EndTaper = v }, 0, 4, 8, 12, 16, 24, 32, 64);
        _brushTaperMin = BrushNum(0, 100, "brush.preset.taperMin", UiStrings.Brush_TaperMinTip, (p, v) => p with { TaperMinSize = v }, 0, 10, 25, 33, 50, 75);
        _brushTaperOpacity = Check(UiStrings.Brush_TaperOpacity, UiStrings.Brush_TaperOpacityTip, v => EditBrush(p => p with { TaperOpacity = v }));
        _brushPressureSize = BrushNum(0, 100, "brush.preset.pressure", UiStrings.Brush_PressureSizeTip, (p, v) => p with { PressureSize = v }, 0, 25, 50, 75, 100);
        _brushPressureOpacity = BrushNum(0, 100, "brush.preset.pressure", UiStrings.Brush_PressureOpacityTip, (p, v) => p with { PressureOpacity = v }, 0, 25, 50, 75, 100);
        _brushSpeedSize = BrushNum(-100, 100, "brush.preset.speed", UiStrings.Brush_SpeedSizeTip, (p, v) => p with { SpeedSize = v }, -100, -50, -25, 0, 25, 50, 100);
        // 가늘게 줄의 예시는 가늘게를 켠 채로(꺼져 있으면 시작 12px·끝 16px)
        static BrushPreset Tapered(BrushPreset p) => p.StartTaper > 0 || p.EndTaper > 0 ? p with { Size = Math.Max(p.Size, 6) } : p with { StartTaper = 12, EndTaper = 16, Size = Math.Max(p.Size, 6) };
        string taperAlso = Also(UiStrings.Brush_Taper, SizeText(6));
        _brushTaperRows = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                FormRow(UiStrings.Brush_StartTaper, _brushStartTaper, "px",
                    Demo(UiStrings.Brush_StartTaperTip, UiStrings.Brush_StartTaper, (p, v) => p with { StartTaper = v }, [0, 10, 30, 60], Px, Tapered, taperAlso)),
                FormRow(UiStrings.Brush_EndTaper, _brushEndTaper, "px",
                    Demo(UiStrings.Brush_EndTaperTip, UiStrings.Brush_EndTaper, (p, v) => p with { EndTaper = v }, [0, 10, 30, 60], Px, Tapered, taperAlso)),
                FormRow(UiStrings.Brush_TaperMin, _brushTaperMin, "%",
                    Demo(UiStrings.Brush_TaperMinTip, UiStrings.Brush_TaperMin, (p, v) => p with { TaperMinSize = v }, [0, 25, 50, 75], Pct, Tapered, taperAlso)),
                Ui.Row(_brushTaperOpacity, Demo(UiStrings.Brush_TaperOpacityTip, UiStrings.Brush_TaperOpacity, (p, v) => p with { TaperOpacity = v != 0 }, [0, 1], OnOff,
                    Tapered, taperAlso)),
            },
        };
        _brushDynamicsBox = InfoGroup(UiStrings.Brush_DynamicsGroup, UiStrings.Brush_DynamicsInfo, Ui.Stack(
            Ui.Row(_brushTaper, Demo(UiStrings.Brush_TaperTip, UiStrings.Brush_Taper,
                (p, v) => v != 0 ? p with { StartTaper = Math.Max(p.StartTaper, 12), EndTaper = Math.Max(p.EndTaper, 16) } : p with { StartTaper = 0, EndTaper = 0 }, [0, 1], OnOff,
                p => p with { Size = Math.Max(p.Size, 6) }, Also(SizeText(6)))),
            _brushTaperRows,
            FormRow(UiStrings.Brush_PressureSize, _brushPressureSize, "%",
                Demo(UiStrings.Brush_PressureSizeTip, UiStrings.Brush_PressureSize, (p, v) => p with { PressureSize = v }, [0, 50, 100], Pct, Bigger(6), Also(SizeText(6)))),
            FormRow(UiStrings.Brush_PressureOpacity, _brushPressureOpacity, "%",
                Demo(UiStrings.Brush_PressureOpacityTip, UiStrings.Brush_PressureOpacity, (p, v) => p with { PressureOpacity = v }, [0, 50, 100], Pct, Bigger(6), Also(SizeText(6)))),
            FormRow(UiStrings.Brush_SpeedSize, _brushSpeedSize, "%",
                Demo(UiStrings.Brush_SpeedSizeTip, UiStrings.Brush_SpeedSize, (p, v) => p with { SpeedSize = v }, [-100, 0, 100], Pct, Bigger(6), Also(SizeText(6))))));

        // ── 흔들림
        _brushJitterPos = BrushNum(0, BrushPreset.MaxPositionJitter, "brush.preset.jitterPos", UiStrings.Brush_JitterPositionTip, (p, v) => p with { PositionJitter = v }, 0, 1, 2, 3, 4, 6, 8);
        _brushJitterSize = BrushNum(0, 100, "brush.preset.jitter", UiStrings.Brush_JitterSizeTip, (p, v) => p with { SizeJitter = v }, 0, 10, 25, 50, 75, 100);
        _brushJitterAngle = BrushNum(0, 180, "brush.preset.jitterAngle", UiStrings.Brush_JitterAngleTip, (p, v) => p with { AngleJitter = v }, 0, 10, 20, 45, 90, 180);
        _brushJitterOpacity = BrushNum(0, 100, "brush.preset.jitter", UiStrings.Brush_JitterOpacityTip, (p, v) => p with { OpacityJitter = v }, 0, 10, 25, 50, 75, 100);
        _brushFlipJitter = Check(UiStrings.Brush_FlipJitter, UiStrings.Brush_FlipJitterTip, v => EditBrush(p => p with { FlipJitter = v }));
        _brushJitterHue = BrushNum(0, BrushPreset.MaxHueJitter, "brush.preset.jitterHue", UiStrings.Brush_JitterHueTip, (p, v) => p with { HueJitter = v }, 0, 5, 10, 20, 30, 60, 180);
        _brushJitterSat = BrushNum(0, 100, "brush.preset.jitter", UiStrings.Brush_JitterSaturationTip, (p, v) => p with { SaturationJitter = v }, 0, 5, 10, 20, 30, 50);
        _brushJitterBright = BrushNum(0, 100, "brush.preset.jitter", UiStrings.Brush_JitterBrightnessTip, (p, v) => p with { BrightnessJitter = v }, 0, 5, 10, 20, 30, 50);
        static BrushPreset Spaced(BrushPreset p) => p with { Spacing = Math.Max(p.Spacing, 4), Size = Math.Max(p.Size, 5) };
        string spacedAlso = Also(UiStrings.Brush_Spacing + " 4px", SizeText(5));
        _brushJitterBox = Ui.Group(UiStrings.Brush_JitterGroup, Ui.Stack(
            FormRow(UiStrings.Brush_JitterPosition, _brushJitterPos, "px",
                Demo(UiStrings.Brush_JitterPositionTip, UiStrings.Brush_JitterPosition, (p, v) => p with { PositionJitter = v }, [0, 2, 4, 8], Px, Spaced, spacedAlso)),
            FormRow(UiStrings.Brush_JitterSize, _brushJitterSize, "%",
                Demo(UiStrings.Brush_JitterSizeTip, UiStrings.Brush_JitterSize, (p, v) => p with { SizeJitter = v }, [0, 30, 60, 100], Pct, Spaced, spacedAlso)),
            FormRow(UiStrings.Brush_JitterAngle, _brushJitterAngle, "°",
                Demo(UiStrings.Brush_JitterAngleTip, UiStrings.Brush_JitterAngle, (p, v) => p with { AngleJitter = v }, [0, 30, 90, 180], Deg,
                    p => Flat(Spaced(p)), Also(RoundText(30), UiStrings.Brush_Spacing + " 4px"))),
            FormRow(UiStrings.Brush_JitterOpacity, _brushJitterOpacity, "%",
                Demo(UiStrings.Brush_JitterOpacityTip, UiStrings.Brush_JitterOpacity, (p, v) => p with { OpacityJitter = v }, [0, 50, 100], Pct, Spaced, spacedAlso)),
            Ui.Row(_brushFlipJitter, Demo(UiStrings.Brush_FlipJitterTip, UiStrings.Brush_FlipJitter, (p, v) => p with { FlipJitter = v != 0 }, [0, 1], OnOff,
                p => Flat(Spaced(p)) with { Angle = p.Angle == 0 ? 30 : p.Angle }, Also(RoundText(30), AngleText(30), UiStrings.Brush_Spacing + " 4px"))),
            FormRow(UiStrings.Brush_JitterHue, _brushJitterHue, "°",
                Demo(UiStrings.Brush_JitterHueTip, UiStrings.Brush_JitterHue, (p, v) => p with { HueJitter = v }, [0, 20, 60, 180], Deg, Spaced, spacedAlso)),
            FormRow(UiStrings.Brush_JitterSaturation, _brushJitterSat, "%",
                Demo(UiStrings.Brush_JitterSaturationTip, UiStrings.Brush_JitterSaturation, (p, v) => p with { SaturationJitter = v }, [0, 25, 50], Pct, Spaced, spacedAlso)),
            FormRow(UiStrings.Brush_JitterBrightness, _brushJitterBright, "%",
                Demo(UiStrings.Brush_JitterBrightnessTip, UiStrings.Brush_JitterBrightness, (p, v) => p with { BrightnessJitter = v }, [0, 25, 50], Pct, Spaced, spacedAlso))));

        // ── 색·불투명도
        // 순서 = BrushColorSource 값
        _brushColorSource = Ui.Combo(150, ColorSourceNames);
        _brushColorSource.Tip(UiStrings.Brush_ColorTip);
        _brushColorSource.SelectionChanged += (_, _) =>
        {
            if (!_updating && _brushColorSource.SelectedIndex >= 0) EditBrush(p => p with { ColorSource = (BrushColorSource)_brushColorSource.SelectedIndex });
        };
        _brushColorPeriod = BrushNum(BrushPreset.MinColorPeriod, BrushPreset.MaxColorPeriod, "brush.preset.period", UiStrings.Brush_ColorPeriodTip,
            (p, v) => p with { ColorPeriod = v }, 8, 16, 32, 64, 128);
        _brushColorPeriodRow = FormRow(UiStrings.Brush_ColorPeriod, _brushColorPeriod, "px",
            Demo(UiStrings.Brush_ColorPeriodTip, UiStrings.Brush_ColorPeriod, (p, v) => p with { ColorPeriod = v }, [8, 32, 128], Px,
                p => (Along(p.ColorSource) || p.ColorSource == BrushColorSource.Rainbow ? p : p with { ColorSource = BrushColorSource.AlongStroke })
                    with { Size = Math.Max(p.Size, 6) }, Also(SizeText(6))));
        // 바뀌는 모양(획 따라 바뀜·한 번 바뀜), 순서 = BrushColorCurve 값
        _brushColorCurve = Ui.Combo(150, ColorCurveNames);
        _brushColorCurve.Tip(UiStrings.Brush_ColorCurveTip);
        _brushColorCurve.SelectionChanged += (_, _) =>
        {
            if (!_updating && _brushColorCurve.SelectedIndex >= 0) EditBrush(p => p with { ColorCurve = (BrushColorCurve)_brushColorCurve.SelectedIndex });
        };
        _brushColorCurveRow = FormRow(UiStrings.Brush_ColorCurve, _brushColorCurve, null,
            Demo(UiStrings.Brush_ColorCurveTip, UiStrings.Brush_ColorCurve, (p, v) => p with { ColorCurve = (BrushColorCurve)v }, [.. Enumerable.Range(0, ColorCurveNames.Length)],
                v => ColorCurveNames[v],
                p => (Along(p.ColorSource) ? p : p with { ColorSource = BrushColorSource.AlongStroke }) with { Size = Math.Max(p.Size, 6), ColorPeriod = Math.Min(p.ColorPeriod, 32) },
                Also(SizeText(6))));
        _brushOpacity = BrushNum(1, 100, "brush.preset.opacity", UiStrings.Brush_OpacityTip, (p, v) => p with { Opacity = v }, 10, 25, 33, 50, 66, 75, 100);
        _brushSecondaryOpacity = BrushNum(1, 100, "brush.preset.secondaryOpacity", UiStrings.Brush_SecondaryOpacityTip, (p, v) => p with { SecondaryOpacity = v },
            10, 25, 33, 50, 66, 75, 100);
        _brushSecondaryOpacityRow = FormRow(UiStrings.Brush_SecondaryOpacity, _brushSecondaryOpacity, "%",
            Demo(UiStrings.Brush_SecondaryOpacityTip, UiStrings.Brush_SecondaryOpacity, (p, v) => p with { SecondaryOpacity = v }, [100, 50, 10], Pct,
                p => (TwoColors(p.ColorSource) ? p : p with { ColorSource = BrushColorSource.AlongStroke }) with { Size = Math.Max(p.Size, 6) }, Also(SizeText(6))));
        _brushSoftness = BrushNum(0, 100, "brush.preset.softness", UiStrings.Brush_SoftnessTip, (p, v) => p with { Softness = v }, 0, 25, 50, 75, 100);
        // 흐림 모양, 순서 = BrushSoftEdge 값
        _brushSoftEdge = Ui.Combo(150, SoftEdgeNames);
        _brushSoftEdge.Tip(UiStrings.Brush_SoftEdgeTip);
        _brushSoftEdge.SelectionChanged += (_, _) =>
        {
            if (!_updating && _brushSoftEdge.SelectedIndex >= 0) EditBrush(p => p with { SoftEdge = (BrushSoftEdge)_brushSoftEdge.SelectedIndex });
        };
        _brushSoftEdgeRow = FormRow(UiStrings.Brush_SoftEdge, _brushSoftEdge, null,
            Demo(UiStrings.Brush_SoftEdgeTip, UiStrings.Brush_SoftEdge, (p, v) => p with { SoftEdge = (BrushSoftEdge)v }, [.. Enumerable.Range(0, SoftEdgeNames.Length)],
                v => SoftEdgeNames[v], p => p with { Size = Math.Max(p.Size, 14), Softness = Math.Max(p.Softness, 80) },
                Also(SizeText(14), UiStrings.Brush_Softness + " 80%")));
        var (blendRow, mixRow) = BuildBrushBlendRows();
        _brushColorBox = Ui.Group(UiStrings.Brush_ColorGroup, Ui.Stack(
            FormRow(UiStrings.Brush_Color, _brushColorSource, null,
                Demo(UiStrings.Brush_ColorTip, UiStrings.Brush_Color, (p, v) => p with { ColorSource = (BrushColorSource)v }, [.. Enumerable.Range(0, ColorSourceNames.Length)],
                    v => ColorSourceNames[v], p => p with { Size = Math.Max(p.Size, 6), Spacing = Math.Max(p.Spacing, 2), ColorPeriod = Math.Min(p.ColorPeriod, 48) },
                    Also(SizeText(6)))),
            _brushColorPeriodRow,
            _brushColorCurveRow,
            FormRow(UiStrings.Brush_Opacity, _brushOpacity, "%",
                Demo(UiStrings.Brush_OpacityTip, UiStrings.Brush_Opacity, (p, v) => p with { Opacity = v }, [100, 60, 30], Pct, Bigger(6), Also(SizeText(6)))),
            _brushSecondaryOpacityRow,
            blendRow,
            mixRow,
            FormRow(UiStrings.Brush_Softness, _brushSoftness, "%",
                Demo(UiStrings.Brush_SoftnessTip, UiStrings.Brush_Softness, (p, v) => p with { Softness = v }, [0, 50, 100], Pct, Bigger(12), Also(SizeText(12)))),
            _brushSoftEdgeRow));
        BuildBrushBuildUpBox();
        BuildBrushLinkBox();
        // 차례 = 도구 설정에 보이는 차례
        _brushValueBoxes = [_brushEngineBox, _brushTipBox, _brushDualBox, _brushDynamicsBox, _brushJitterBox, _brushColorBox, _brushBuildUpBox, _brushLinkBox];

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
        _ctx.InstalledBrushesChanged += (_, _) => RefreshBrushList();
        _ctx.ReceivedBrushCopied += copy => ShowStatus(UiStrings.FormatBrush_ReceivedCopied(name: copy.Name));
        RefreshBrushList();
    }

    /// <summary>"이름 | 값 [단위] [정보박스]" 줄: 이름 칸은 브러시·보정·문지르기 묶음에 걸쳐 같은 폭.</summary>
    private static Grid FormRow(string label, Control content, string? unit = null, Control? info = null)
    {
        var grid = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto) { SharedSizeGroup = BrushLabelGroup }, new ColumnDefinition(GridLength.Auto) },
            Margin = new Thickness(0, 1),
        };
        var l = Ui.Label(label);
        l.VerticalAlignment = VerticalAlignment.Center;
        l.Margin = new Thickness(3, 0, 6, 0);
        var value = Ui.Row(content);
        if (unit is not null) value.Children.Add(Ui.Label(unit));
        if (info is not null) value.Children.Add(info);
        Grid.SetColumn(value, 1);
        grid.Children.Add(l);
        grid.Children.Add(value);
        return grid;
    }

    // ───────────── 설정마다의 움직이는 예시(정보박스) ─────────────

    /// <summary>
    /// 설정 줄의 정보박스: 설명 글(<paramref name="tip"/>)과 그 아래 움직이는 예시(<see cref="BrushSettingDemo"/> — 지금 브러시에서 이 값만 <paramref name="values"/>로 바꿔 가며 그은 획).
    /// <paramref name="prepare"/>는 값이 잘 보이게 먼저 바꿀 것, <paramref name="also"/>는 그것을 적은 글.
    /// </summary>
    private InfoBadge Demo(string tip, string name, Func<BrushPreset, int, BrushPreset> apply, int[] values, Func<int, string> text,
        Func<BrushPreset, BrushPreset>? prepare = null, string? also = null, Func<BrushPreset, PixelImage>? render = null)
        => Ui.InfoBadge(tip, () => new BrushSettingDemo(name, () => _ctx.BrushPreset, apply, values, text, prepare, also, render));

    /// <summary>예시에서 함께 바꾼 값들을 한 줄로.</summary>
    private static string Also(params string[] values) => string.Join(" · ", values);

    private static string Px(int v) => v.ToString(CultureInfo.CurrentCulture) + "px";
    private static string Pct(int v) => v.ToString(CultureInfo.CurrentCulture) + "%";
    private static string Deg(int v) => v.ToString(CultureInfo.CurrentCulture) + "°";
    private static string OnOff(int v) => v != 0 ? UiStrings.Brush_DemoOn : UiStrings.Brush_DemoOff;
    private static string SizeText(int v) => UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_CAF69A1BB7 + " " + Px(v);
    private static string RoundText(int v) => UiStrings.Brush_Roundness + " " + Pct(v);
    private static string AngleText(int v) => UiStrings.Brush_Angle + " " + Deg(v);

    /// <summary>예시용: 크기를 적어도 <paramref name="size"/>px로(작은 브러시는 차이가 안 보임).</summary>
    private static Func<BrushPreset, BrushPreset> Bigger(int size) => p => p with { Size = Math.Max(p.Size, size) };

    /// <summary>예시용: 각도가 보이게 납작하게(둥글기 30% 이하, 크기 9px 이상).</summary>
    private static BrushPreset Flat(BrushPreset p) => p with { Roundness = Math.Min(p.Roundness, 30), Size = Math.Max(p.Size, 9) };

    /// <summary>무늬 칸의 글(차례 = <see cref="BrushTexture"/>).</summary>
    private static string[] TextureNames =>
    [
        UiStrings.Brush_TextureNone, UiStrings.Brush_TextureNoise, UiStrings.Brush_TextureOrdered, UiStrings.Brush_TextureHLines, UiStrings.Brush_TextureVLines,
        UiStrings.Brush_TextureDiagonal, UiStrings.Brush_TextureGrid, UiStrings.Brush_TextureHalftone, UiStrings.Brush_TextureGrain, UiStrings.Brush_TextureImage,
    ];

    /// <summary>색 칸의 글(차례 = <see cref="BrushColorSource"/>).</summary>
    private static string[] ColorSourceNames =>
    [
        UiStrings.Brush_ColorPrimary, UiStrings.Brush_ColorSecondary, UiStrings.Brush_ColorRandom, UiStrings.Brush_ColorAlong,
        UiStrings.Brush_ColorRandomBlend, UiStrings.Brush_ColorRainbow, UiStrings.Brush_ColorAlongOnce,
    ];

    /// <summary>바뀌는 모양 칸의 글(차례 = <see cref="BrushColorCurve"/>).</summary>
    private static string[] ColorCurveNames =>
        [UiStrings.Brush_CurvePingPong, UiStrings.Brush_CurveSmooth, UiStrings.Brush_CurveRepeat, UiStrings.Brush_CurveStep];

    /// <summary>흐림 모양 칸의 글(차례 = <see cref="BrushSoftEdge"/>).</summary>
    private static string[] SoftEdgeNames =>
        [UiStrings.Brush_SoftLinear, UiStrings.Brush_SoftSmooth, UiStrings.Brush_SoftEdgeOnly, UiStrings.Brush_SoftDither];

    /// <summary>획 길이를 따라 두 색이 바뀌는 방법(바뀌는 모양을 씀).</summary>
    private static bool Along(BrushColorSource s) => s is BrushColorSource.AlongStroke or BrushColorSource.AlongOnce;

    /// <summary>보조색을 쓰는 방법(보조색 쪽 불투명도를 씀).</summary>
    private static bool TwoColors(BrushColorSource s) => s is not (BrushColorSource.Primary or BrushColorSource.Rainbow);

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
            _brushShape.SelectedIndex = p.Tip is not null || _customTipPending ? BrushShapes.Length : Array.FindIndex(BrushShapes, s => s.Shape == p.Shape);
            RefreshBrushTipRow(p);
            RefreshBrushMore(p);
            _brushSize.Value = p.Size;
            _brushSpacing.Value = p.Spacing;
            _brushAngle.Value = p.Angle;
            _brushFollowStroke.IsChecked = p.FollowStroke;
            _brushRoundness.Value = p.Roundness;
            _brushCount.Value = p.Count;
            _brushTexture.SelectedIndex = (int)p.Texture;
            _brushDensity.Value = p.Density;
            _brushDensityRow.IsVisible = p.Texture != BrushTexture.None;
            bool tapered = p.StartTaper > 0 || p.EndTaper > 0;
            if (tapered) _lastTaper = (p.StartTaper, p.EndTaper);
            _brushTaper.IsChecked = tapered;
            _brushTaperRows.IsVisible = tapered;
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
            _brushJitterAngle.Value = p.AngleJitter;
            _brushJitterOpacity.Value = p.OpacityJitter;
            _brushFlipJitter.IsChecked = p.FlipJitter;
            _brushColorSource.SelectedIndex = (int)p.ColorSource;
            _brushColorPeriod.Value = p.ColorPeriod;
            _brushColorPeriodRow.IsVisible = Along(p.ColorSource) || p.ColorSource == BrushColorSource.Rainbow;
            _brushColorCurve.SelectedIndex = (int)p.ColorCurve;
            _brushColorCurveRow.IsVisible = Along(p.ColorSource);
            _brushOpacity.Value = p.Opacity;
            _brushSecondaryOpacity.Value = p.SecondaryOpacity;
            _brushSecondaryOpacityRow.IsVisible = TwoColors(p.ColorSource);
            _brushSoftness.Value = p.Softness;
            _brushSoftEdge.SelectedIndex = (int)p.SoftEdge;
            _brushSoftEdgeRow.IsVisible = p.Softness > 0;
            _stabilizer.Value = _ctx.Stabilizer;
            _smudgeMode.SelectedIndex = (int)_ctx.SmudgeMode;
            _smudgeStrength.Value = _ctx.SmudgeStrength;
            _smudgeSize.Value = _ctx.SmudgeSize;
            _smudgeStrengthRow.IsVisible = _ctx.SmudgeMode == SmudgeMode.Blend;
        }
        finally { _updating = wasUpdating; }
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

    private Window? Owner => TopLevel.GetTopLevel(this) as Window;

    /// <summary>브러시·보정·문지르기 묶음 안 컨트롤의 가이드 자리(아니면 null). 브러시 묶음은 브러시 도구 쪽의 그 묶음 절, 커스텀 모양 줄은 그 절.</summary>
    private HelpTarget? BrushHelpTarget(Control c)
    {
        bool Inside(Control box) => c == box || c.FindAncestorOfType<GroupBox>() == box;
        var page = HelpTarget.ToolPage(ToolKind.Brush);
        if (c == _brushTipRow || c.FindAncestorOfType<BrushTipPicker>() == _brushTipRow) return new(page, Anchor: "Custom shapes");
        if (Inside(_brushPresetBox)) return new(page, Anchor: UiStrings.Brush_List);
        if (Inside(_brushTipBox)) return new(page, Anchor: UiStrings.Brush_TipGroup);
        if (Inside(_brushDynamicsBox)) return new(page, Anchor: UiStrings.Brush_DynamicsGroup);
        if (Inside(_brushJitterBox)) return new(page, Anchor: UiStrings.Brush_JitterGroup);
        if (Inside(_brushColorBox)) return new(page, Anchor: UiStrings.Brush_ColorGroup);
        if (Inside(_brushEngineBox) || Inside(_brushDualBox) || Inside(_brushBuildUpBox) || Inside(_brushLinkBox)) return new(page);
        if (Inside(_stabilizerBox)) return new(HelpTarget.ToolPage(ToolKind.Pencil), Anchor: UiStrings.Stabilizer_Group);
        if (Inside(_smudgeBox)) return new(HelpTarget.ToolPage(ToolKind.Smudge));
        return null;
    }
}
