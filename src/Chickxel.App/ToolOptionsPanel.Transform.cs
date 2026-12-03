using Chickxel.Core.Edit;
using Chickxel.Core.Model;
using Chickxel.App.Localization;

namespace Chickxel.App;

public sealed partial class ToolOptionsPanel
{
    /// <summary>
    /// 도구 설정 "변형" 묶음(Ctrl+T 지금 셀 · Alt+Shift+C 레이어 전체 — 제목·설명만 바뀜): 각도·가로·세로 %·중심 X/Y·상자 크기·뒤집기·리샘플링·9-slice·적용/취소.
    /// 숫자는 캔버스 손잡이와 함께 움직인다(<see cref="Refresh"/>).
    /// </summary>
    private sealed class TransformOptions
    {
        private readonly EditorContext _ctx;
        private bool _updating;
        private readonly NumericUpDown _tfAngle, _tfScaleX, _tfScaleY, _tfX, _tfY;
        /// <summary>상자 가로 × 세로(여백, 사슬 = 지금 상자 비율 유지).</summary>
        private readonly SizeField _tfBox;
        private readonly ComboBox _tfResample;
        private readonly TextBlock _tfInfo;
        /// <summary>9-slice로 늘리기(레이어 전체 변형에서 테두리가 있는 부위를 선택 없이 바꿀 때만 보임 — 캔버스 크기 모드와 같은 설정).</summary>
        private readonly CheckBox _tfSlice;
        private readonly ComboBox _tfSliceFill;
        private readonly StackPanel _tfSliceRow;
        private readonly TextBlock _tfTitle;
        private readonly Control _tfHelp;

        /// <summary>변형 묶음 상자(변형 중일 때만 보임).</summary>
        public GroupBox Box { get; }

        public TransformOptions(EditorContext ctx)
        {
            _ctx = ctx;
            _tfAngle = TransformNum(-180, 180, UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_DF32263ADE,
                v => _ctx.SetTransformParams(_ctx.RotatedAboutPivot(_ctx.TransformParams, v)))
                .Presets(-180, -135, -90, -45, -30, -15, 0, 15, 30, 45, 90, 180).Unit("°").RecentKey("transform.angle");
            // 0%는 적용하지 않으므로 목록에 없음(−100% = 뒤집기).
            decimal[] scales = [-200, -100, 25, 50, 75, 100, 150, 200, 300, 400, 800];
            _tfScaleX = TransformNum(-3200, 3200, UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_F91C1F9AF4,
                v => { if (v != 0) _ctx.SetTransformParams(_ctx.TransformParams with { ScaleX = v / 100 }); })
                .Presets(scales).Unit("%").RecentKey("transform.scale");
            _tfScaleY = TransformNum(-3200, 3200, UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_162B6458A5,
                v => { if (v != 0) _ctx.SetTransformParams(_ctx.TransformParams with { ScaleY = v / 100 }); })
                .Presets(scales).Unit("%").RecentKey("transform.scale");
            // 중심 X·Y 예시 값은 캔버스 크기에 맞춰 Refresh에서 정한다(0 · 1/4 · 1/2 · 3/4 · 끝).
            _tfX = TransformNum(-PixelImage.MaxSize, PixelImage.MaxSize, UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_704C85E278,
                v => _ctx.SetTransformParams(_ctx.TransformParams with { CenterX = v })).Unit("px").RecentKey("transform.center.x");
            _tfY = TransformNum(-PixelImage.MaxSize, PixelImage.MaxSize, UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_48CEA6539D,
                v => _ctx.SetTransformParams(_ctx.TransformParams with { CenterY = v })).Unit("px").RecentKey("transform.center.y");
            _tfResample = Ui.Combo(150, "RotSprite", UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_592987DB9E);
            _tfResample.Tip(UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_EA92356D34);
            _tfResample.SelectionChanged += (_, _) =>
            {
                if (_updating || _tfResample.SelectedIndex < 0) return;
                _ctx.TransformResample = (ResampleMode)_tfResample.SelectedIndex;
            };
            // 상자 가로 × 세로 = 여백(그림은 그대로 두고 상자 원본 사각형만 — 왼쪽 위 고정). 사슬은 지금 상자 비율을 지킨다.
            _tfBox = CanvasResizeOptions.SizeBox(60, UiStrings.Transform_BoxTip, UiStrings.Transform_BoxTip, () => _updating, SetBoxSize).RecentKey("transform.box");
            var tfFlipH = Ui.IconButton(VectorIcon.FlipLeftRight, UiStrings.Transform_FlipHorizontalTip, (_, _) => _ctx.FlipTransform(true), size: 16);
            var tfFlipV = Ui.IconButton(VectorIcon.FlipUpDown, UiStrings.Transform_FlipVerticalTip, (_, _) => _ctx.FlipTransform(false), size: 16);
            tfFlipH.Focusable = tfFlipV.Focusable = false;
            // 9-slice는 캔버스 크기 모드와 같은 설정을 쓴다.
            _tfSlice = Ui.Check(UiStrings.CanvasResize_NineSlice, true).Tip(UiStrings.Transform_NineSliceTip);
            _tfSlice.Focusable = false;
            _tfSlice.IsCheckedChanged += (_, _) => { if (!_updating) _ctx.CanvasResizeNineSlice = _tfSlice.On(); };
            _tfSliceFill = Ui.Combo(90, UiStrings.CanvasResize_FillStretch, UiStrings.CanvasResize_FillTile);
            _tfSliceFill.Tip(UiStrings.CanvasResize_FillTip);
            _tfSliceFill.SelectionChanged += (_, _) =>
            {
                if (!_updating && _tfSliceFill.SelectedIndex >= 0) _ctx.CanvasResizeSliceFill = (NineSliceFill)_tfSliceFill.SelectedIndex;
            };
            _tfSliceRow = Ui.Row(_tfSlice, _tfSliceFill);
            _tfInfo = Dim("");
            var tfApply = Ui.Button(UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_8D7A9F13B5, (_, _) => _ctx.CommitTransform()).Tip(UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_2077BDA76D);
            var tfCancel = Ui.Button(UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_BDB140E2ED, (_, _) => _ctx.CancelTransform()).Tip(UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_F1CB28FBF9);
            Box = InfoGroup(UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_E4C9B1697C, UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_BFD255FFEA, Ui.Stack(
                Ui.Row(Ui.Label(UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_51B15B9385), _tfAngle, Ui.Label("°")),
                Ui.Row(Ui.Label(UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_571538645F), _tfScaleX, Ui.Label("%"), Ui.Label(UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_A5A2849291), _tfScaleY, Ui.Label("%")),
                Ui.Row(Ui.Label(UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_CADA521CE3), _tfX, Ui.Label("Y"), _tfY),
                Ui.Row(Ui.Label(UiStrings.TextEffect_Box), _tfBox),
                Ui.Row(Ui.Label(UiStrings.CanvasResize_Flip), tfFlipH, tfFlipV),
                Ui.Row(Ui.Label(UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_652CB69BF4), _tfResample),
                _tfSliceRow,
                _tfInfo,
                Ui.Row(tfApply, tfCancel)));
            // InfoGroup 머리 줄 = (제목, 정보박스): 지금 셀 / 레이어 전체에 따라 바꾼다.
            var tfHead = (StackPanel)((StackPanel)Box.Child!).Children[0];
            _tfTitle = (TextBlock)tfHead.Children[0];
            _tfHelp = tfHead.Children[1];
        }

        /// <summary>변형 가이드 쪽(레이어 전체 = 레이어 크기, 지금 셀 = 변형).</summary>
        public string HelpPage => _ctx.IsLayerTransform ? "tools-layer-size" : "tools-transform";

        /// <summary>변형 값 숫자 칸(소수 한 자리, 좌우로 끌어 바꾸기). 바꾸면 바로 변형에 반영한다.</summary>
        private NumericUpDown TransformNum(int min, int max, string tip, Action<double> apply)
        {
            var num = Ui.Num(min, max, 0, 60, 1, 1m);
            num.FormatString = "0.#";
            num.Tip(tip);
            num.ValueChanged += (_, _) => { if (!_updating && num.Value is { } v) apply((double)v); };
            return num;
        }

        /// <summary>변형 상자 가로·세로(여백): 그림은 그대로 두고 상자 원본 사각형의 크기만 바꾼다(왼쪽 위 고정).</summary>
        private void SetBoxSize(int? width, int? height)
        {
            if (_ctx.TransformBox is not { } box) return;
            var r = box.Bounds;
            _ctx.SetTransformBox(r with { Width = width ?? r.Width, Height = height ?? r.Height });
        }

        /// <summary>제목·설명(정보박스)을 지금 셀(Ctrl+T) / 레이어 전체(Alt+Shift+C)에 맞춘다.</summary>
        public void RefreshTitle()
        {
            bool layer = _ctx.IsLayerTransform;
            _tfTitle.Text = layer ? UiStrings.LayerTransform_GroupTitle : UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_E4C9B1697C;
            ToolTip.SetTip(_tfHelp, layer ? UiStrings.LayerTransform_Info : UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_BFD255FFEA);
        }

        /// <summary>변형 값을 숫자 칸에 보인다(변형 중일 때만).</summary>
        public void Refresh()
        {
            if (!Box.IsVisible || _ctx.TransformBox is not { } box) return;
            var p = _ctx.TransformParams;
            bool wasUpdating = _updating;
            _updating = true;
            try
            {
                static decimal Num(double v, NumericUpDown n) => Math.Clamp((decimal)Math.Round(v, 1), n.Minimum, n.Maximum);
                _tfAngle.Value = Num(p.Angle, _tfAngle);
                _tfScaleX.Value = Num(p.ScaleX * 100, _tfScaleX);
                _tfScaleY.Value = Num(p.ScaleY * 100, _tfScaleY);
                _tfX.Value = Num(p.CenterX, _tfX);
                _tfY.Value = Num(p.CenterY, _tfY);
                _tfX.Presets(Quarters(Math.Max(1, _ctx.CanvasWidth)));
                _tfY.Presets(Quarters(Math.Max(1, _ctx.CanvasHeight)));
                _tfResample.SelectedIndex = (int)_ctx.TransformResample;
                var src = box.Bounds;
                CanvasResizeOptions.ShowSize(_tfBox, src.Width, src.Height);
                _tfSliceRow.IsVisible = _ctx.TransformSliceAvailable;
                _tfSlice.IsChecked = _ctx.CanvasResizeNineSlice;
                _tfSliceFill.IsEnabled = _ctx.CanvasResizeNineSlice;
                _tfSliceFill.SelectedIndex = (int)_ctx.CanvasResizeSliceFill;
                var dst = box.MappedBounds(p);
                bool fallback = _ctx.TransformResample == ResampleMode.RotSprite && (long)src.Width * src.Height > FreeTransform.MaxRotSpriteArea;
                _tfInfo.Text = string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ToolOptionsPanel_RefreshTransform_DB65681040,src.Width,src.Height,dst.Width,dst.Height)
                               + (fallback ? UiStrings.S_ToolOptionsPanel_RefreshTransform_08535E328B : "");
            }
            finally
            {
                _updating = wasUpdating;
            }
        }

        /// <summary>대상 도움말(F1): 변형 묶음 안의 컨트롤이면 그 가이드 자리, 아니면 null.</summary>
        public HelpTarget? HelpTargetFor(Control c)
        {
            bool Is(Control control) => ReferenceEquals(c, control);
            if (Is(_tfResample) || ReferenceEquals(c, _tfResample.Parent)) return new("tools-transform", Anchor: UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_652CB69BF4);
            if (Is(_tfSliceRow) || Is(_tfSlice) || Is(_tfSliceFill)) return new("tools-canvas-size", Anchor: UiStrings.CanvasResize_NineSlice);
            if (Is(Box)) return _ctx.IsLayerTransform ? new HelpTarget(HelpPage) : new HelpTarget("tools-transform", Anchor: "Entering numbers");
            return null;
        }
    }
}
