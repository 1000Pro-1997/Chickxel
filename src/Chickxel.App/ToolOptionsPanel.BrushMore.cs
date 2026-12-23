using System.Globalization;
using Avalonia.Controls.Templates;
using Chickxel.App.Localization;
using Chickxel.Core.Assets;
using Chickxel.Core.Edit;

namespace Chickxel.App;

/// <summary>
/// 브러시 도구의 더 깊은 설정: 엔진 묶음(도장·털 붓·리본·스케치·입자 — 엔진마다 털·리본·입자 수, 마르는 길이, 닿는·날아가는 거리, 선 밀도),
/// 도장 묶음에 붙는 추가 모양(커스텀 모양 뒤에 번갈아 찍을 모양·순서)과 무늬 변형(크기·각도·뒤집기·그림 무늬), 이중 브러시 묶음,
/// 색 묶음에 붙는 섞기 모드·물감 섞기, 겹쳐 칠하기 묶음(흐름·에어브러시), 입력 연결 묶음(입력 → 값, 최소·최대·곡선 — <see cref="BrushCurveEditor"/>).
/// 값은 <see cref="EditBrush"/>로 넣고 <see cref="RefreshBrushMore"/>로 지금 브러시에 맞춘다(<see cref="RefreshBrush"/>의 갱신 중에).
/// </summary>
public sealed partial class ToolOptionsPanel
{
    private GroupBox _brushEngineBox = null!, _brushDualBox = null!, _brushBuildUpBox = null!, _brushLinkBox = null!;
    private ComboBox _brushEngine = null!, _brushTipOrder = null!, _brushDualMode = null!, _brushDualShape = null!, _brushBlend = null!;
    private NumericUpDown _brushHairs = null!, _brushInkLength = null!, _brushReach = null!, _brushSketchDensity = null!;
    private NumericUpDown _brushTextureScale = null!, _brushTextureAngle = null!;
    private NumericUpDown _brushDualSize = null!, _brushDualScatter = null!, _brushDualCount = null!;
    private NumericUpDown _brushMix = null!, _brushFlow = null!, _brushAirbrushRate = null!;
    private CheckBox _brushTextureInvert = null!, _brushBuildUp = null!, _brushAirbrush = null!;
    /// <summary>엔진마다 이름이 바뀌는 줄(털 수·리본 촘촘함·입자 수 / 선 닿는 거리·날아가는 거리).</summary>
    private Grid _brushHairsRow = null!, _brushReachRow = null!;
    private Control _brushInkLengthRow = null!, _brushSketchDensityRow = null!, _brushExtraTipsRow = null!, _brushTipOrderRow = null!;
    private Control _brushTextureRows = null!, _brushDualRows = null!, _brushFlowRow = null!, _brushAirbrushRateRow = null!;
    /// <summary>그림 무늬의 그림 고르기(모양 고르기와 같은 줄 — 브러시 모양이 무늬 그림도 됨).</summary>
    private BrushTipPicker _brushTextureImageRow = null!;
    /// <summary>추가 모양 칸(누르면 고름 — 빼기 단추가 고른 칸을 뺌).</summary>
    private readonly WrapPanel _brushExtraTips = new() { Orientation = Orientation.Horizontal, MaxWidth = 4 * 28 };
    private Button _brushExtraTipAdd = null!, _brushExtraTipRemove = null!;
    private int _brushExtraTipSelected = -1;
    /// <summary>칸을 만든 추가 모양(바뀌었을 때만 칸을 다시 만든다).</summary>
    private BrushList<BrushTip>? _brushExtraTipsShown;
    /// <summary>입력 연결 줄들(연결 하나에 한 줄, 차례 = <see cref="BrushPreset.Dynamics"/>).</summary>
    private readonly StackPanel _brushLinks = new() { Spacing = 4 };
    private readonly List<BrushLinkRow> _brushLinkRows = [];
    private Button _brushLinkAdd = null!;
    private TextBlock _brushLinkEmpty = null!;

    // ───────────── 엔진 ─────────────

    private void BuildBrushEngineBox()
    {
        _brushEngine = BrushCombo(EngineNames, UiStrings.Brush_EngineTip, (p, i) => p with { Engine = (BrushEngine)i });
        _brushHairs = BrushNum(2, BrushPreset.MaxHairs, "brush.preset.hairs", UiStrings.Brush_HairsTip, (p, v) => p with { Hairs = v }, 4, 6, 8, 12, 16, 24, 32, 48);
        _brushInkLength = BrushNum(0, BrushPreset.MaxInkLength, "brush.preset.inkLength", UiStrings.Brush_InkLengthTip, (p, v) => p with { InkLength = v },
            0, 32, 64, 128, 256, 512, 1024, 2048);
        _brushReach = BrushNum(2, BrushPreset.MaxReach, "brush.preset.reach", UiStrings.Brush_ReachTip, (p, v) => p with { Reach = v }, 4, 8, 12, 16, 24, 32, 48, 64, 96, 128);
        _brushSketchDensity = BrushNum(1, 100, "brush.preset.sketchDensity", UiStrings.Brush_SketchDensityTip, (p, v) => p with { SketchDensity = v },
            10, 20, 30, 50, 75, 100);
        // 엔진 줄의 예시는 그 엔진을 고른 채로(도장이면 털 붓·스케치로), 크기 12px 이상
        static BrushPreset Engined(BrushPreset p, BrushEngine fallback) => (p.Engine == BrushEngine.Stamp ? p with { Engine = fallback } : p) with { Size = Math.Max(p.Size, 12) };
        string also = Also(SizeText(12));
        _brushHairsRow = FormRow(UiStrings.Brush_Hairs, _brushHairs, null,
            DemoNamed(UiStrings.Brush_HairsTip, () => HairsName(_ctx.BrushPreset.Engine), (p, v) => p with { Hairs = v }, [3, 8, 24], Count,
                p => Engined(p, BrushEngine.Bristle), also));
        _brushInkLengthRow = FormRow(UiStrings.Brush_InkLength, _brushInkLength, "px",
            Demo(UiStrings.Brush_InkLengthTip, UiStrings.Brush_InkLength, (p, v) => p with { InkLength = v }, [0, 60, 150, 300], Px,
                p => p with { Engine = BrushEngine.Bristle, Size = Math.Max(p.Size, 12) }, Also(UiStrings.Brush_EngineBristle, SizeText(12))));
        _brushReachRow = FormRow(UiStrings.Brush_SketchReach, _brushReach, "px",
            DemoNamed(UiStrings.Brush_ReachTip, () => ReachName(_ctx.BrushPreset.Engine), (p, v) => p with { Reach = v }, [6, 16, 40], Px,
                p => (p.Engine is BrushEngine.Sketch or BrushEngine.Particle ? p : p with { Engine = BrushEngine.Sketch }) with { Size = Math.Max(p.Size, 12) }, also));
        _brushSketchDensityRow = FormRow(UiStrings.Brush_SketchDensity, _brushSketchDensity, "%",
            Demo(UiStrings.Brush_SketchDensityTip, UiStrings.Brush_SketchDensity, (p, v) => p with { SketchDensity = v }, [10, 30, 100], Pct,
                p => p with { Engine = BrushEngine.Sketch, Size = Math.Max(p.Size, 12) }, Also(UiStrings.Brush_EngineSketch, SizeText(12))));
        _brushEngineBox = InfoGroup(UiStrings.Brush_EngineGroup, UiStrings.Brush_EngineInfo, Ui.Stack(
            FormRow(UiStrings.Brush_Engine, _brushEngine, null,
                Demo(UiStrings.Brush_EngineTip, UiStrings.Brush_Engine, (p, v) => p with { Engine = (BrushEngine)v }, [.. Enumerable.Range(0, EngineNames.Length)],
                    v => EngineNames[v], Bigger(12), also)),
            _brushHairsRow,
            _brushInkLengthRow,
            _brushReachRow,
            _brushSketchDensityRow));
    }

    private static string HairsName(BrushEngine engine) => engine switch
    {
        BrushEngine.Ribbon => UiStrings.Brush_RibbonDensity,
        BrushEngine.Particle => UiStrings.Brush_Particles,
        _ => UiStrings.Brush_Hairs,
    };

    private static string ReachName(BrushEngine engine) => engine == BrushEngine.Particle ? UiStrings.Brush_ParticleReach : UiStrings.Brush_SketchReach;

    // ───────────── 도장: 추가 모양 · 무늬 변형 ─────────────

    /// <summary>커스텀 모양 줄 아래의 추가 모양 줄과 모양 순서 줄.</summary>
    private Control BuildBrushExtraTipRows()
    {
        _brushExtraTipAdd = Ui.ActionButton(VectorIcon.Plus, UiStrings.Brush_ExtraTipAdd).Tip(UiStrings.Brush_ExtraTipAddTip);
        _brushExtraTipAdd.Focusable = false;
        _brushExtraTipAdd.Click += (_, _) => PopupMenus.Show(_brushExtraTipAdd, ExtraTipMenu(), PlacementMode.BottomEdgeAlignedLeft);
        _brushExtraTipRemove = Ui.ActionButton(VectorIcon.Trash, UiStrings.Brush_ExtraTipRemove, (_, _) => RemoveExtraTip()).Tip(UiStrings.Brush_ExtraTipRemoveTip);
        _brushExtraTipRemove.Focusable = false;
        _brushExtraTipsRow = FormRow(UiStrings.Brush_ExtraTips, Ui.Row(_brushExtraTips, _brushExtraTipAdd, _brushExtraTipRemove), null,
            Ui.InfoBadge(UiStrings.Brush_ExtraTipsTip));
        _brushTipOrder = BrushCombo(TipOrderNames, UiStrings.Brush_TipOrderTip, (p, i) => p with { TipOrder = (BrushTipOrder)i });
        _brushTipOrderRow = FormRow(UiStrings.Brush_TipOrder, _brushTipOrder, null,
            Demo(UiStrings.Brush_TipOrderTip, UiStrings.Brush_TipOrder, (p, v) => p with { TipOrder = (BrushTipOrder)v }, [0, 1], v => TipOrderNames[v],
                p => p with { Size = Math.Max(p.Size, 10), Spacing = Math.Max(p.Spacing, 10) }, Also(SizeText(10), UiStrings.Brush_Spacing + " 10px")));
        return new StackPanel { Spacing = 2, Children = { _brushExtraTipsRow, _brushTipOrderRow } };
    }

    /// <summary>추가 모양 더하기 메뉴: 받은·만든 모양(작은 그림과 이름).</summary>
    private List<object> ExtraTipMenu()
    {
        var tips = AppAssets.Catalog.BrushTips.Where(e => e.BrushTip is not null).ToList();
        if (tips.Count == 0) return [new MenuItem { Header = UiStrings.BrushTip_Empty, IsEnabled = false }];
        var items = new List<object>(tips.Count);
        foreach (var entry in tips)
        {
            var tip = entry.BrushTip!;
            var item = new MenuItem { Header = entry.DisplayName, Icon = new StampView { Image = tip.Image, Width = 16, Height = 16 } };
            item.Click += (_, _) => AddExtraTip(tip);
            items.Add(item);
        }
        return items;
    }

    private void AddExtraTip(BrushTip tip)
    {
        if (_ctx.BrushPreset.ExtraTips.Count >= BrushPreset.MaxExtraTips) return;
        _brushExtraTipSelected = _ctx.BrushPreset.ExtraTips.Count;
        EditBrush(p => p with { ExtraTips = new BrushList<BrushTip>([.. p.ExtraTips, tip]) });
    }

    private void RemoveExtraTip()
    {
        int index = _brushExtraTipSelected;
        if (index < 0 || index >= _ctx.BrushPreset.ExtraTips.Count) return;
        _brushExtraTipSelected = Math.Min(index, _ctx.BrushPreset.ExtraTips.Count - 2);
        EditBrush(p => p with { ExtraTips = new BrushList<BrushTip>(p.ExtraTips.Where((_, i) => i != index)) });
    }

    /// <summary>추가 모양 칸들을 지금 브러시에 맞춘다(모양이 바뀌었거나 <paramref name="force"/>일 때만 다시 만듦).</summary>
    private void RefreshExtraTips(BrushPreset p, bool force = false)
    {
        var tips = p.ExtraTips;
        if (_brushExtraTipSelected >= tips.Count) _brushExtraTipSelected = tips.Count - 1;
        _brushExtraTipAdd.IsEnabled = tips.Count < BrushPreset.MaxExtraTips;
        _brushExtraTipRemove.IsEnabled = _brushExtraTipSelected >= 0;
        if (!force && Equals(_brushExtraTipsShown, tips)) return;
        _brushExtraTipsShown = tips;
        _brushExtraTips.Children.Clear();
        for (int i = 0; i < tips.Count; i++)
        {
            int index = i;
            var tile = new Button
            {
                Content = new StampView { Image = tips[i].Image, Width = 18, Height = 18 },
                Padding = new Thickness(2),
                Margin = new Thickness(1),
                MinWidth = 0,
                MinHeight = 0,
                Focusable = false,
                BorderThickness = new Thickness(i == _brushExtraTipSelected ? 2 : 1),
                BorderBrush = i == _brushExtraTipSelected ? AppTheme.AccentBrush : AppTheme.BorderBrush,
            }.Tip(UiStrings.Brush_ExtraTipsTip);
            tile.Click += (_, _) =>
            {
                _brushExtraTipSelected = index;
                RefreshExtraTips(_ctx.BrushPreset, force: true);
            };
            _brushExtraTips.Children.Add(tile);
        }
    }

    /// <summary>무늬 줄 아래의 무늬 변형 줄(크기·각도·뒤집기)과 그림 무늬의 그림 고르기.</summary>
    private Control BuildBrushTextureRows()
    {
        _brushTextureScale = BrushNum(1, BrushPreset.MaxTextureScale, "brush.preset.textureScale", UiStrings.Brush_TextureScaleTip, (p, v) => p with { TextureScale = v },
            1, 2, 3, 4, 6, 8);
        _brushTextureAngle = BrushNum(0, 179, "brush.preset.textureAngle", UiStrings.Brush_TextureAngleTip, (p, v) => p with { TextureAngle = v },
            0, 15, 30, 45, 60, 90, 120, 135);
        _brushTextureInvert = Check(UiStrings.Brush_TextureInvert, UiStrings.Brush_TextureInvertTip, v => EditBrush(p => p with { TextureInvert = v }));
        _brushTextureImageRow = new BrushTipPicker(_ctx, () => Owner, (l, c) => FormRow(l, c), tip => EditBrush(p => p with { TextureImage = tip }), null, ShowStatus,
            UiStrings.Brush_TextureImagePick);
        // 무늬 변형 예시는 무늬를 켠 채로(없으면 가로 줄), 크기 12px·밀도 40%
        static BrushPreset Textured(BrushPreset p) => (p.Texture == BrushTexture.None ? p with { Texture = BrushTexture.HorizontalLines } : p)
            with { Size = Math.Max(p.Size, 12), Density = p.Density == 100 ? 40 : p.Density };
        string also = Also(SizeText(12), UiStrings.Brush_Density + " 40%");
        return new StackPanel
        {
            Spacing = 2,
            Children =
            {
                FormRow(UiStrings.Brush_TextureScale, _brushTextureScale, "×",
                    Demo(UiStrings.Brush_TextureScaleTip, UiStrings.Brush_TextureScale, (p, v) => p with { TextureScale = v }, [1, 2, 4], v => Count(v) + "×", Textured, also)),
                FormRow(UiStrings.Brush_TextureAngle, _brushTextureAngle, "°",
                    Demo(UiStrings.Brush_TextureAngleTip, UiStrings.Brush_TextureAngle, (p, v) => p with { TextureAngle = v }, [0, 30, 60, 90, 135], Deg, Textured, also)),
                Ui.Row(_brushTextureInvert, Demo(UiStrings.Brush_TextureInvertTip, UiStrings.Brush_TextureInvert, (p, v) => p with { TextureInvert = v != 0 }, [0, 1], OnOff,
                    Textured, also)),
                _brushTextureImageRow,
            },
        };
    }

    // ───────────── 이중 브러시 ─────────────

    private void BuildBrushDualBox()
    {
        _brushDualMode = BrushCombo(DualModeNames, UiStrings.Brush_DualModeTip, (p, i) => p with { DualMode = (BrushDualMode)i });
        _brushDualShape = BrushCombo([.. BrushShapes.Select(s => s.Text)], UiStrings.Brush_DualShapeTip, (p, i) => p with { DualShape = BrushShapes[i].Shape });
        _brushDualSize = BrushNum(1, 32, "brush.preset.dualSize", UiStrings.Brush_DualSizeTip, (p, v) => p with { DualSize = v }, 1, 2, 3, 4, 6, 8, 12, 16);
        _brushDualScatter = BrushNum(0, BrushPreset.MaxPositionJitter, "brush.preset.jitterPos", UiStrings.Brush_DualScatterTip, (p, v) => p with { DualScatter = v },
            0, 1, 2, 3, 4, 6, 8, 12, 16);
        _brushDualCount = BrushNum(1, BrushPreset.MaxDualCount, "brush.preset.dualCount", UiStrings.Brush_DualCountTip, (p, v) => p with { DualCount = v },
            1, 2, 3, 4, 6, 8);
        // 이중 브러시 예시는 켠 채로(꺼져 있으면 겹친 곳만), 크기 12px 이상
        static BrushPreset Dual(BrushPreset p) => (p.DualMode == BrushDualMode.Off ? p with { DualMode = BrushDualMode.Intersect } : p) with { Size = Math.Max(p.Size, 12) };
        string also = Also(SizeText(12));
        _brushDualRows = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                FormRow(UiStrings.Brush_Shape, _brushDualShape, null,
                    Demo(UiStrings.Brush_DualShapeTip, UiStrings.Brush_Shape, (p, v) => p with { DualShape = BrushShapes[v].Shape }, [.. Enumerable.Range(0, BrushShapes.Length)],
                        v => BrushShapes[v].Text, p => Dual(p) with { DualSize = Math.Max(p.DualSize, 5) }, Also(SizeText(12), UiStrings.Brush_DualSize + " 5px"))),
                FormRow(UiStrings.Brush_DualSize, _brushDualSize, "px",
                    Demo(UiStrings.Brush_DualSizeTip, UiStrings.Brush_DualSize, (p, v) => p with { DualSize = v }, [2, 4, 8], Px, Dual, also)),
                FormRow(UiStrings.Brush_Scatter, _brushDualScatter, "px",
                    Demo(UiStrings.Brush_DualScatterTip, UiStrings.Brush_Scatter, (p, v) => p with { DualScatter = v }, [0, 3, 8], Px, Dual, also)),
                FormRow(UiStrings.Brush_Count, _brushDualCount, null,
                    Demo(UiStrings.Brush_DualCountTip, UiStrings.Brush_Count, (p, v) => p with { DualCount = v }, [1, 3, 8], Count, Dual, also)),
            },
        };
        _brushDualBox = InfoGroup(UiStrings.Brush_DualGroup, UiStrings.Brush_DualInfo, Ui.Stack(
            FormRow(UiStrings.Brush_DualMode, _brushDualMode, null,
                Demo(UiStrings.Brush_DualModeTip, UiStrings.Brush_DualMode, (p, v) => p with { DualMode = (BrushDualMode)v }, [.. Enumerable.Range(0, DualModeNames.Length)],
                    v => DualModeNames[v], Bigger(12), also)),
            _brushDualRows));
    }

    // ───────────── 색: 섞기 모드 · 물감 섞기 ─────────────

    /// <summary>색·불투명도 묶음에 넣는 섞기 모드 줄과 물감 섞기 줄(예시는 색 띠 위에 그음).</summary>
    private (Control Blend, Control Mix) BuildBrushBlendRows()
    {
        _brushBlend = BrushCombo(BlendNames, UiStrings.Brush_BlendTip, (p, i) => p with { Blend = (BrushBlend)i });
        _brushMix = BrushNum(0, 100, "brush.preset.mix", UiStrings.Brush_MixTip, (p, v) => p with { Mix = v }, 0, 10, 25, 50, 75, 90, 100);
        var blend = FormRow(UiStrings.Brush_Blend, _brushBlend, null,
            Demo(UiStrings.Brush_BlendTip, UiStrings.Brush_Blend, (p, v) => p with { Blend = (BrushBlend)v }, [.. Enumerable.Range(0, BlendNames.Length)], v => BlendNames[v],
                Bigger(10), Also(SizeText(10)), BrushSettingDemo.OnColors));
        var mix = FormRow(UiStrings.Brush_Mix, _brushMix, "%",
            Demo(UiStrings.Brush_MixTip, UiStrings.Brush_Mix, (p, v) => p with { Mix = v }, [0, 30, 60, 90], Pct, Bigger(10), Also(SizeText(10)), BrushSettingDemo.OnColors));
        return (blend, mix);
    }

    // ───────────── 겹쳐 칠하기 ─────────────

    private void BuildBrushBuildUpBox()
    {
        _brushBuildUp = Check(UiStrings.Brush_BuildUp, UiStrings.Brush_BuildUpTip, v => EditBrush(p => p with { BuildUp = v }));
        _brushFlow = BrushNum(1, 100, "brush.preset.flow", UiStrings.Brush_FlowTip, (p, v) => p with { Flow = v }, 5, 10, 20, 30, 50, 75, 100);
        _brushAirbrush = Check(UiStrings.Brush_Airbrush, UiStrings.Brush_AirbrushTip, v => EditBrush(p => p with { Airbrush = v }));
        _brushAirbrushRate = BrushNum(1, 60, "brush.preset.airbrushRate", UiStrings.Brush_AirbrushRateTip, (p, v) => p with { AirbrushRate = v }, 5, 10, 20, 30, 45, 60);
        // 에어브러시 예시: 겹쳐 진해지기·흐름 20%·위치 흔들림 2px로 획 가운데에서 1초 멈춤
        static BrushPreset Sprayed(BrushPreset p) => p with
        {
            BuildUp = true, Flow = Math.Min(p.Flow, 20), Size = Math.Max(p.Size, 8), PositionJitter = Math.Max(p.PositionJitter, 2),
        };
        string sprayAlso = Also(UiStrings.Brush_DemoHold, UiStrings.Brush_BuildUp, UiStrings.Brush_Flow + " 20%", SizeText(8));
        _brushFlowRow = FormRow(UiStrings.Brush_Flow, _brushFlow, "%",
            Demo(UiStrings.Brush_FlowTip, UiStrings.Brush_Flow, (p, v) => p with { Flow = v }, [10, 30, 60, 100], Pct,
                p => p with { BuildUp = true, Size = Math.Max(p.Size, 8) }, Also(UiStrings.Brush_BuildUp, SizeText(8))));
        _brushAirbrushRateRow = FormRow(UiStrings.Brush_AirbrushRate, _brushAirbrushRate, UiStrings.Brush_PerSecond,
            Demo(UiStrings.Brush_AirbrushRateTip, UiStrings.Brush_AirbrushRate, (p, v) => p with { AirbrushRate = v }, [5, 20, 60], v => Count(v) + " " + UiStrings.Brush_PerSecond,
                p => Sprayed(p) with { Airbrush = true }, sprayAlso, BrushSettingDemo.Held));
        _brushBuildUpBox = InfoGroup(UiStrings.Brush_BuildUpGroup, UiStrings.Brush_BuildUpInfo, Ui.Stack(
            Ui.Row(_brushBuildUp, Demo(UiStrings.Brush_BuildUpTip, UiStrings.Brush_BuildUp, (p, v) => p with { BuildUp = v != 0 }, [0, 1], OnOff,
                p => p with { Flow = Math.Min(p.Flow, 30), Size = Math.Max(p.Size, 8) }, Also(UiStrings.Brush_Flow + " 30%", SizeText(8)))),
            _brushFlowRow,
            Ui.Row(_brushAirbrush, Demo(UiStrings.Brush_AirbrushTip, UiStrings.Brush_Airbrush, (p, v) => p with { Airbrush = v != 0 }, [0, 1], OnOff,
                Sprayed, sprayAlso, BrushSettingDemo.Held)),
            _brushAirbrushRateRow));
    }

    // ───────────── 입력 연결 ─────────────

    /// <summary>입력 연결 묶음의 예시 연결(차례로 보임 — 0번은 연결 없음).</summary>
    private static readonly BrushDynamic?[] LinkSamples =
    [
        null,
        new() { Input = BrushInputKind.Fade, Target = BrushTarget.Size, Min = 0, Max = 100, Length = 80 },
        new() { Input = BrushInputKind.Pressure, Target = BrushTarget.Opacity, Min = 10, Max = 100 },
        new() { Input = BrushInputKind.Distance, Target = BrushTarget.Hue, Min = -180, Max = 180, Length = 96 },
        new() { Input = BrushInputKind.Random, Target = BrushTarget.Size, Min = 30, Max = 100 },
    ];

    private void BuildBrushLinkBox()
    {
        _brushLinkAdd = Ui.ActionButton(VectorIcon.Plus, UiStrings.Brush_LinkAdd, (_, _) => EditBrush(p => p.Dynamics.Count >= BrushPreset.MaxDynamics ? p
            : p with { Dynamics = new BrushList<BrushDynamic>([.. p.Dynamics, new BrushDynamic { Input = BrushInputKind.Pressure, Target = BrushTarget.Size, Min = 20, Max = 100 }]) }))
            .Tip(UiStrings.Brush_LinkAddTip);
        _brushLinkAdd.Focusable = false;
        _brushLinkAdd.HorizontalAlignment = HorizontalAlignment.Left;
        _brushLinkEmpty = Dim(UiStrings.Brush_LinkEmpty);
        _brushLinkEmpty.TextWrapping = TextWrapping.Wrap;
        _brushLinkEmpty.MaxWidth = 300;
        _brushLinkEmpty.HorizontalAlignment = HorizontalAlignment.Left;
        var badge = Ui.InfoBadge(UiStrings.Brush_LinkInfo, () => new BrushSettingDemo(UiStrings.Brush_LinkDemo, () => _ctx.BrushPreset,
            (p, v) => p with { Dynamics = LinkSamples[v] is { } d ? new BrushList<BrushDynamic>([d]) : BrushList<BrushDynamic>.Empty },
            [.. Enumerable.Range(0, LinkSamples.Length)],
            v => LinkSamples[v] is { } d ? InputNames[(int)d.Input] + " → " + TargetNames[(int)d.Target] : UiStrings.Brush_DemoOff,
            p => p with { Size = Math.Max(p.Size, 8), Spacing = Math.Max(p.Spacing, 3) }, Also(SizeText(8), UiStrings.Brush_Spacing + " 3px")));
        _brushLinkBox = InfoGroup(UiStrings.Brush_LinkGroup, badge, Ui.Stack(_brushLinkEmpty, _brushLinks, _brushLinkAdd));
    }

    /// <summary>입력 연결 한 줄의 컨트롤(차례 <see cref="Index"/>의 연결을 고침).</summary>
    private sealed class BrushLinkRow
    {
        public required Border Root { get; init; }
        public required ComboBox Input { get; init; }
        public required ComboBox Target { get; init; }
        public required NumericUpDown Min { get; init; }
        public required NumericUpDown Max { get; init; }
        public required NumericUpDown Length { get; init; }
        public required TextBlock MinUnit { get; init; }
        public required TextBlock MaxUnit { get; init; }
        public required Control[] LengthCells { get; init; }
        public required BrushCurveEditor Curve { get; init; }
    }

    /// <summary>
    /// 연결 한 줄(테두리 안): 입력 · 값 칸, 곡선 칸(64px)과 그 옆 최소·최대(값마다 단위)·길이(거리·점점 입력만) 칸, 곡선 모양 메뉴·연결 빼기 단추.
    /// </summary>
    private BrushLinkRow NewLinkRow(int index)
    {
        var input = BrushCombo(InputNames, UiStrings.Brush_LinkInputTip, null);
        input.SelectionChanged += (_, _) =>
        {
            if (!_updating && input.SelectedIndex >= 0) EditLink(index, d => d with { Input = (BrushInputKind)input.SelectedIndex });
        };
        var target = BrushCombo(TargetNames, UiStrings.Brush_LinkTargetTip, null);
        target.SelectionChanged += (_, _) =>
        {
            if (_updating || target.SelectedIndex < 0) return;
            var t = (BrushTarget)target.SelectedIndex;
            var (lo, hi) = LinkDefault(t);
            EditLink(index, d => d.Target == t ? d : d with { Target = t, Min = lo, Max = hi });
        };
        var min = NumBox(-180, 200, v => EditLink(index, d => d with { Min = v })).RecentKey("brush.link.value");
        min.Tip(UiStrings.Brush_LinkMinTip);
        var max = NumBox(-180, 200, v => EditLink(index, d => d with { Max = v })).RecentKey("brush.link.value");
        max.Tip(UiStrings.Brush_LinkMaxTip);
        var length = NumBox(BrushDynamic.MinLength, BrushDynamic.MaxLength, v => EditLink(index, d => d with { Length = v }))
            .Presets(16, 32, 64, 128, 256, 512, 1024).Unit("px").RecentKey("brush.link.length");
        length.Tip(UiStrings.Brush_LinkLengthTip);
        // 작은 칸은 보기만 — 누르면 크게 열어 고친다
        var curve = new BrushCurveEditor { VerticalAlignment = VerticalAlignment.Top, Interactive = false }.Tip(UiStrings.Brush_LinkCurveOpenTip);
        curve.Opened += () => OpenLinkCurve(index, curve);
        var presets = Ui.ActionButton(VectorIcon.ChartSpline, UiStrings.Brush_LinkCurvePresets).Tip(UiStrings.Brush_LinkCurvePresetsTip);
        presets.Focusable = false;
        presets.Click += (_, _) => PopupMenus.Show(presets, CurvePresetMenu(index), PlacementMode.BottomEdgeAlignedLeft);
        var remove = Ui.ActionButton(VectorIcon.Trash, UiStrings.Brush_LinkRemove, (_, _) => EditBrush(p => index < p.Dynamics.Count
            ? p with { Dynamics = new BrushList<BrushDynamic>(p.Dynamics.Where((_, i) => i != index)) } : p)).Tip(UiStrings.Brush_LinkRemoveTip);
        remove.Focusable = false;

        // 곡선 옆 칸: 최소 · 최대 · 길이(이름 | 값 | 단위)
        var minUnit = Ui.Label("%");
        var maxUnit = Ui.Label("%");
        var lengthLabel = Ui.Label(UiStrings.Brush_LinkLength);
        var lengthUnit = Ui.Label("px");
        var values = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto) },
            RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto) },
            VerticalAlignment = VerticalAlignment.Top,
        };
        void Cell(Control c, int column, int row)
        {
            c.VerticalAlignment = VerticalAlignment.Center;
            if (column == 0) c.Margin = new Thickness(3, 0, 4, 0);
            Grid.SetColumn(c, column);
            Grid.SetRow(c, row);
            values.Children.Add(c);
        }
        Cell(Ui.Label(UiStrings.Brush_LinkMin), 0, 0);
        Cell(min, 1, 0);
        Cell(minUnit, 2, 0);
        Cell(Ui.Label(UiStrings.Brush_LinkMax), 0, 1);
        Cell(max, 1, 1);
        Cell(maxUnit, 2, 1);
        Cell(lengthLabel, 0, 2);
        Cell(length, 1, 2);
        Cell(lengthUnit, 2, 2);
        var buttons = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Top, Children = { presets, remove } };
        var root = new Border
        {
            BorderBrush = AppTheme.BorderBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(2, 3),
            Child = new StackPanel
            {
                Spacing = 2,
                Children =
                {
                    FormRow(UiStrings.Brush_LinkInput, input),
                    FormRow(UiStrings.Brush_LinkTarget, target),
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness(3, 2, 0, 0), Children = { curve, values, buttons } },
                },
            },
        };
        return new BrushLinkRow
        {
            Root = root, Input = input, Target = target, Min = min, Max = max, Length = length, MinUnit = minUnit, MaxUnit = maxUnit,
            LengthCells = [lengthLabel, length, lengthUnit], Curve = curve,
        };
    }

    /// <summary>연결 하나를 고친다(범위는 <see cref="BrushDynamic.Normalized"/>가 맞춤).</summary>
    private void EditLink(int index, Func<BrushDynamic, BrushDynamic> change)
        => EditBrush(p => index < p.Dynamics.Count
            ? p with { Dynamics = new BrushList<BrushDynamic>(p.Dynamics.Select((d, i) => i == index ? change(d) : d)) }
            : p);

    /// <summary>곡선 모양 메뉴: 고르면 그 연결의 곡선을 바꾼다.</summary>
    private List<object> CurvePresetMenu(int index)
    {
        var items = new List<object>(CurvePresets.Length);
        foreach (var (name, points) in CurvePresets)
        {
            var item = new MenuItem { Header = name };
            item.Click += (_, _) => EditLink(index, d => d with { Curve = BrushCurve.From(points) });
            items.Add(item);
        }
        return items;
    }

    /// <summary>
    /// 곡선을 크게 열어 고치는 풍선(작은 곡선 칸 옆): 제목(입력 → 값), 큰 곡선 칸(세로 = 값 최대·최소, 가로 = 입력 0 → 1), 곡선 모양 단추들, 쓰는 법.
    /// 점을 놓을 때마다 바로 브러시에 들어간다. 풍선 밖을 누르면 닫힌다.
    /// </summary>
    private void OpenLinkCurve(int index, Control anchor)
    {
        if (index >= _ctx.BrushPreset.Dynamics.Count) return;
        var d = _ctx.BrushPreset.Dynamics[index];
        string unit = LinkUnit(d.Target);
        var big = new BrushCurveEditor { Width = 240, Height = 240, PointRadius = 4.5, Curve = d.Curve };
        big.Changed += c => EditLink(index, x => x with { Curve = c });

        TextBlock Axis(string text, HorizontalAlignment h, VerticalAlignment v) => new()
        {
            Text = text, FontSize = AppTheme.SmallFontSize, Foreground = AppTheme.DimTextBrush, HorizontalAlignment = h, VerticalAlignment = v,
        };
        // 칸 왼쪽: 위 최대 · 가운데 값 이름 · 아래 최소, 칸 아래: 0 · 입력 이름 · 1
        var left = new Grid { Width = 56, Margin = new Thickness(0, 0, 6, 0) };
        left.Children.Add(Axis($"{d.Max}{unit}", HorizontalAlignment.Right, VerticalAlignment.Top));
        left.Children.Add(new TextBlock
        {
            Text = TargetNames[(int)d.Target], TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Right,
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
        });
        left.Children.Add(Axis($"{d.Min}{unit}", HorizontalAlignment.Right, VerticalAlignment.Bottom));
        var bottom = new Grid { Width = 240, Margin = new Thickness(62, 2, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        bottom.Children.Add(Axis("0", HorizontalAlignment.Left, VerticalAlignment.Top));
        bottom.Children.Add(new TextBlock { Text = InputNames[(int)d.Input], HorizontalAlignment = HorizontalAlignment.Center });
        bottom.Children.Add(Axis("1", HorizontalAlignment.Right, VerticalAlignment.Top));

        var presets = new WrapPanel { Orientation = Orientation.Horizontal, MaxWidth = 310 };
        foreach (var (name, points) in CurvePresets)
        {
            var shape = BrushCurve.From(points);
            var b = Ui.Button(name, (_, _) =>
            {
                big.Curve = shape;
                EditLink(index, x => x with { Curve = shape });
            });
            b.Padding = new Thickness(6, 1);
            presets.Children.Add(b);
        }
        var content = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                new TextBlock { Text = $"{InputNames[(int)d.Input]} → {TargetNames[(int)d.Target]}", FontWeight = FontWeight.Bold },
                new StackPanel { Orientation = Orientation.Horizontal, Children = { left, big } },
                bottom,
                presets,
                new TextBlock
                {
                    Text = UiStrings.Brush_LinkCurveTip, TextWrapping = TextWrapping.Wrap, MaxWidth = 310,
                    Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize,
                },
            },
        };
        new Flyout { Placement = PlacementMode.LeftEdgeAlignedTop, Content = content }.ShowAt(anchor);
    }

    /// <summary>곡선 모양(이름, 점).</summary>
    private static (string Name, (int X, int Y)[] Points)[] CurvePresets =>
    [
        (UiStrings.Brush_LinkCurveLinear, [(0, 0), (100, 100)]),
        (UiStrings.Brush_LinkCurveEaseIn, [(0, 0), (40, 12), (70, 40), (100, 100)]),
        (UiStrings.Brush_LinkCurveEaseOut, [(0, 0), (30, 60), (60, 88), (100, 100)]),
        (UiStrings.Brush_LinkCurveS, [(0, 0), (25, 8), (50, 50), (75, 92), (100, 100)]),
        (UiStrings.Brush_LinkCurveReverse, [(0, 100), (100, 0)]),
        (UiStrings.Brush_LinkCurveHill, [(0, 0), (50, 100), (100, 0)]),
        (UiStrings.Brush_LinkCurveSteps, [(0, 0), (24, 0), (25, 33), (49, 33), (50, 67), (74, 67), (75, 100), (100, 100)]),
    ];

    /// <summary>값을 바꿨을 때의 처음 최소·최대(값마다 잘 보이는 폭).</summary>
    private static (int Min, int Max) LinkDefault(BrushTarget target) => target switch
    {
        BrushTarget.Angle => (-45, 45),
        BrushTarget.Hue => (-30, 30),
        BrushTarget.Scatter => (0, 6),
        BrushTarget.Saturation or BrushTarget.Brightness => (-30, 30),
        BrushTarget.ColorMix => (0, 100),
        _ => (20, 100),
    };

    /// <summary>값마다 최소·최대의 단위(곱하는 % · 더하는 ° · px · 더하는 %p).</summary>
    private static string LinkUnit(BrushTarget target) => target switch
    {
        BrushTarget.Angle or BrushTarget.Hue => "°",
        BrushTarget.Scatter => "px",
        BrushTarget.Saturation or BrushTarget.Brightness => "%p",
        _ => "%",
    };

    /// <summary>연결 줄들을 지금 브러시에 맞춘다(수가 바뀌면 줄을 더하거나 빼고, 줄은 값만 고침 — 곡선을 끄는 중에도 줄이 그대로).</summary>
    private void RefreshBrushLinks(BrushPreset p)
    {
        var links = p.Dynamics;
        while (_brushLinkRows.Count < links.Count)
        {
            var row = NewLinkRow(_brushLinkRows.Count);
            _brushLinkRows.Add(row);
            _brushLinks.Children.Add(row.Root);
        }
        while (_brushLinkRows.Count > links.Count)
        {
            _brushLinkRows.RemoveAt(_brushLinkRows.Count - 1);
            _brushLinks.Children.RemoveAt(_brushLinks.Children.Count - 1);
        }
        for (int i = 0; i < links.Count; i++)
        {
            var d = links[i];
            var row = _brushLinkRows[i];
            var (lo, hi) = BrushDynamic.Range(d.Target);
            string unit = LinkUnit(d.Target);
            row.Input.SelectedIndex = (int)d.Input;
            row.Target.SelectedIndex = (int)d.Target;
            foreach (var num in new[] { row.Min, row.Max })
            {
                num.Minimum = lo;
                num.Maximum = hi;
                num.Unit(unit);
            }
            row.Min.Value = d.Min;
            row.Max.Value = d.Max;
            row.MinUnit.Text = row.MaxUnit.Text = unit;
            row.Length.Value = d.Length;
            bool length = d.Input is BrushInputKind.Distance or BrushInputKind.Fade;
            foreach (var c in row.LengthCells) c.IsVisible = length;
            row.Curve.Curve = d.Curve;
        }
        _brushLinkAdd.IsEnabled = links.Count < BrushPreset.MaxDynamics;
        _brushLinkEmpty.IsVisible = links.Count == 0;
        _brushLinks.IsVisible = links.Count > 0;
    }

    // ───────────── 지금 브러시 → 화면 ─────────────

    /// <summary>더 깊은 설정 값과 줄 보이기를 지금 브러시에 맞춘다(<see cref="RefreshBrush"/>의 갱신 중에 부름).</summary>
    private void RefreshBrushMore(BrushPreset p)
    {
        _brushEngine.SelectedIndex = (int)p.Engine;
        _brushHairs.Value = p.Hairs;
        _brushInkLength.Value = p.InkLength;
        _brushReach.Value = p.Reach;
        _brushSketchDensity.Value = p.SketchDensity;
        ((TextBlock)_brushHairsRow.Children[0]).Text = HairsName(p.Engine);
        ((TextBlock)_brushReachRow.Children[0]).Text = ReachName(p.Engine);
        _brushHairsRow.IsVisible = p.Engine is BrushEngine.Bristle or BrushEngine.Ribbon or BrushEngine.Particle;
        _brushInkLengthRow.IsVisible = p.Engine == BrushEngine.Bristle;
        _brushReachRow.IsVisible = p.Engine is BrushEngine.Sketch or BrushEngine.Particle;
        _brushSketchDensityRow.IsVisible = p.Engine == BrushEngine.Sketch;

        _brushExtraTipsRow.IsVisible = p.Tip is not null;
        if (p.Tip is not null) RefreshExtraTips(p);
        _brushTipOrder.SelectedIndex = (int)p.TipOrder;
        _brushTipOrderRow.IsVisible = p.Tip is not null && p.ExtraTips.Count > 0;
        _brushTextureRows.IsVisible = p.Texture != BrushTexture.None;
        _brushTextureScale.Value = p.TextureScale;
        _brushTextureAngle.Value = p.TextureAngle;
        _brushTextureInvert.IsChecked = p.TextureInvert;
        _brushTextureImageRow.IsVisible = p.Texture == BrushTexture.Image;
        if (_brushTextureImageRow.IsVisible) _brushTextureImageRow.Show(p.TextureImage, false);

        _brushDualMode.SelectedIndex = (int)p.DualMode;
        _brushDualRows.IsVisible = p.DualMode != BrushDualMode.Off;
        _brushDualShape.SelectedIndex = Array.FindIndex(BrushShapes, s => s.Shape == p.DualShape);
        _brushDualSize.Value = p.DualSize;
        _brushDualScatter.Value = p.DualScatter;
        _brushDualCount.Value = p.DualCount;

        _brushBlend.SelectedIndex = (int)p.Blend;
        _brushMix.Value = p.Mix;

        _brushBuildUp.IsChecked = p.BuildUp;
        _brushFlow.Value = p.Flow;
        _brushFlowRow.IsVisible = p.BuildUp;
        _brushAirbrush.IsChecked = p.Airbrush;
        _brushAirbrushRate.Value = p.AirbrushRate;
        _brushAirbrushRateRow.IsVisible = p.Airbrush;

        RefreshBrushLinks(p);
    }

    // ───────────── 만들기 도우미 ─────────────

    /// <summary>
    /// 고른 브러시의 고르기 칸(폭 150, 긴 글은 말줄임). <paramref name="set"/>이 있으면 바꾸면 바로 브러시에 넣는다(없으면 부르는 쪽이 연결).
    /// </summary>
    private ComboBox BrushCombo(string[] names, string tip, Func<BrushPreset, int, BrushPreset>? set)
    {
        var c = Ui.Combo(150, names);
        c.ItemTemplate = new FuncDataTemplate<string>((s, _) => new TextBlock { Text = s, TextTrimming = TextTrimming.CharacterEllipsis });
        c.Tip(tip);
        if (set is not null)
            c.SelectionChanged += (_, _) =>
            {
                if (!_updating && c.SelectedIndex >= 0) EditBrush(p => set(p, c.SelectedIndex));
            };
        return c;
    }

    /// <summary><see cref="Demo"/>와 같되 이름이 지금 브러시에 따라 바뀌는 줄(풍선이 뜰 때 이름을 정함).</summary>
    private InfoBadge DemoNamed(string tip, Func<string> name, Func<BrushPreset, int, BrushPreset> apply, int[] values, Func<int, string> text,
        Func<BrushPreset, BrushPreset>? prepare = null, string? also = null)
        => Ui.InfoBadge(tip, () => new BrushSettingDemo(name(), () => _ctx.BrushPreset, apply, values, text, prepare, also));

    private static string Count(int v) => v.ToString(CultureInfo.CurrentCulture);

    /// <summary>엔진 칸의 글(차례 = <see cref="BrushEngine"/>).</summary>
    private static string[] EngineNames =>
        [UiStrings.Brush_EngineStamp, UiStrings.Brush_EngineBristle, UiStrings.Brush_EngineRibbon, UiStrings.Brush_EngineSketch, UiStrings.Brush_EngineParticle];

    /// <summary>모양 순서 칸의 글(차례 = <see cref="BrushTipOrder"/>).</summary>
    private static string[] TipOrderNames => [UiStrings.Brush_TipOrderSequence, UiStrings.Brush_TipOrderRandom];

    /// <summary>이중 브러시 방식 칸의 글(차례 = <see cref="BrushDualMode"/>).</summary>
    private static string[] DualModeNames => [UiStrings.Brush_DualOff, UiStrings.Brush_DualIntersect, UiStrings.Brush_DualSubtract];

    /// <summary>섞기 모드 칸의 글(차례 = <see cref="BrushBlend"/>).</summary>
    private static string[] BlendNames =>
    [
        UiStrings.Brush_BlendNormal, UiStrings.Brush_BlendMultiply, UiStrings.Brush_BlendScreen, UiStrings.Brush_BlendOverlay, UiStrings.Brush_BlendAdd,
        UiStrings.Brush_BlendDarken, UiStrings.Brush_BlendLighten, UiStrings.Brush_BlendBehind, UiStrings.Brush_BlendRecolor,
    ];

    /// <summary>연결 입력 칸의 글(차례 = <see cref="BrushInputKind"/>).</summary>
    private static string[] InputNames =>
    [
        UiStrings.Brush_InputPressure, UiStrings.Brush_InputSpeed, UiStrings.Brush_InputDistance, UiStrings.Brush_InputFade, UiStrings.Brush_InputDirection,
        UiStrings.Brush_InputRandom, UiStrings.Brush_InputTilt, UiStrings.Brush_InputTiltDirection, UiStrings.Brush_InputTwist,
    ];

    /// <summary>연결 값 칸의 글(차례 = <see cref="BrushTarget"/>).</summary>
    private static string[] TargetNames =>
    [
        UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_CAF69A1BB7, UiStrings.Brush_Opacity, UiStrings.Brush_Flow, UiStrings.Brush_Angle, UiStrings.Brush_Roundness,
        UiStrings.Brush_Scatter, UiStrings.Brush_JitterHue, UiStrings.Brush_JitterSaturation, UiStrings.Brush_JitterBrightness, UiStrings.Brush_TargetColorMix,
    ];
}
