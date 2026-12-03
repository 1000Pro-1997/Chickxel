using Chickxel.Core.Edit;
using Chickxel.Core.Model;
using Chickxel.App.Localization;

namespace Chickxel.App;

public sealed partial class ToolOptionsPanel
{
    /// <summary>
    /// 도구 설정 "캔버스 크기" 묶음(Ctrl+Alt+C, 부위 화면에서 시작하면 "부위 크기"): 캔버스 가로 × 세로와 중심 기준, 모든 그림에 맞추기, 9-slice,
    /// 그림 가로 × 세로(%·사슬 = 원래 그림 비율 유지)·위치, 그림 기준점 9방향, 특수 비율(작은 창), 뒤집기, 확인/취소.
    /// 숫자는 캔버스 손잡이와 함께 움직인다(<see cref="Refresh"/>).
    /// </summary>
    private sealed class CanvasResizeOptions
    {
        private readonly EditorContext _ctx;
        /// <summary>특수 비율 창의 주인.</summary>
        private readonly Visual _owner;
        /// <summary>상태 표시줄에 보일 글(뒤집기·맞추기 결과).</summary>
        private readonly Action<string> _status;
        private bool _updating;
        /// <summary>캔버스 크기 묶음 제목(부위 화면에서 시작하면 "부위 크기").</summary>
        private readonly TextBlock _crTitle;
        private readonly NumericUpDown _crX, _crY;
        /// <summary>새 캔버스 가로 × 세로(사슬 = 지금 캔버스 비율 유지, 기본 끔).</summary>
        private readonly SizeField _crCanvas;
        /// <summary>그림 가로 × 세로(사슬 = 원래 그림 비율 유지, 기본 켬 — 특수 비율로 다른 비율로 늘이면 꺼짐).</summary>
        private readonly SizeField _crImage;
        private readonly TextBlock _crWidthPercent, _crHeightPercent;
        private readonly CheckBox _crFromCenter, _crSlice;
        private readonly ComboBox _crSliceFill;
        private readonly AnchorPicker _crAnchor = new();
        private readonly StackPanel _crSliceRow;
        /// <summary>특수 비율 단추.</summary>
        private readonly Button _crRatio;
        /// <summary>캔버스 크기 모드의 좌우·상하 뒤집기 단추(바로 적용 — 캔버스 전체).</summary>
        private readonly Button _crFlipH, _crFlipV;
        private readonly Button _crApply;

        /// <summary>캔버스 크기 묶음 상자(캔버스 크기 모드일 때만 보임).</summary>
        public GroupBox Box { get; }

        public CanvasResizeOptions(EditorContext ctx, Visual owner, Action<string> status)
        {
            _ctx = ctx;
            _owner = owner;
            _status = status;
            // 그림 사슬(기본 켬): 그림 가로·세로 한쪽을 고치면 다른 쪽을 원래 그림 비율로 맞춘다.
            _crImage = SizeBox(56, UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_FE3628272B, UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_CD5D0492CE, () => _updating,
                    (w, h) => SetImage(i => i with { Width = w ?? i.Width, Height = h ?? i.Height }))
                .RecentKey("canvas.size").LinkTip(UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_2CD545CAF3);
            _crImage.RatioSource = () => _ctx.CanvasResizeSource is { Width: > 0, Height: > 0 } s ? (double)s.Width / s.Height : null;
            _crRatio = Ui.IconButton(VectorIcon.Ratio, UiStrings.CanvasRatio_ButtonTip, (_, _) => ApplyCanvasRatio(), size: 16);
            _crRatio.Focusable = false;
            _crFromCenter = Ui.Check(UiStrings.CanvasResize_FromCenter, false).Tip(UiStrings.CanvasResize_FromCenterTip);
            _crFromCenter.Focusable = false;
            _crFromCenter.IsCheckedChanged += (_, _) => { if (!_updating) _ctx.CanvasResizeFromCenter = _crFromCenter.On(); };
            // 9-slice로 늘리기(기본 켬): 쓸 테두리가 없으면 끄고 풍선으로 까닭을 보인다.
            _crSlice = Ui.Check(UiStrings.CanvasResize_NineSlice, true);
            _crSlice.Focusable = false;
            ToolTip.SetShowOnDisabled(_crSlice, true);
            _crSlice.IsCheckedChanged += (_, _) => { if (!_updating) _ctx.CanvasResizeNineSlice = _crSlice.On(); };
            _crSliceFill = Ui.Combo(90, UiStrings.CanvasResize_FillStretch, UiStrings.CanvasResize_FillTile);
            _crSliceFill.Tip(UiStrings.CanvasResize_FillTip);
            _crSliceFill.SelectionChanged += (_, _) =>
            {
                if (!_updating && _crSliceFill.SelectedIndex >= 0) _ctx.CanvasResizeSliceFill = (NineSliceFill)_crSliceFill.SelectedIndex;
            };
            _crCanvas = SizeBox(56, UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_74D4C14CA4, UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_F4AD01A341, () => _updating,
                SetCanvasSize).RecentKey("canvas.size");
            _crX = Num(-PixelImage.MaxSize, UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_63B49FC3F3,
                v => SetImage(i => i with { X = v }))
                .Presets(Ui.Offsets).Unit("px").RecentKey("offset");
            _crY = Num(-PixelImage.MaxSize, UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_1C39223AA7,
                v => SetImage(i => i with { Y = v }))
                .Presets(Ui.Offsets).Unit("px").RecentKey("offset");
            _crWidthPercent = Dim("");
            _crHeightPercent = Dim("");
            _crAnchor.Tip(UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_A61B0CA3D3);
            _crAnchor.Changed += (_, _) =>
            {
                if (_updating) return;
                var c = _ctx.CanvasResizeCanvas;
                var (x, y) = PixelImage.AnchorOffset(_ctx.CanvasResizeImage.Width, _ctx.CanvasResizeImage.Height, c.Width, c.Height, _crAnchor.Value);
                SetImage(i => i with { X = x, Y = y });
            };
            _crApply = Ui.Button(UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_666F59D00B, (_, _) => _ctx.CommitCanvasResize()).Tip(UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_E905102901);
            var crCancel = Ui.Button(UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_BDB140E2ED, (_, _) => _ctx.CancelCanvasResize()).Tip(UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_495785D5E4);
            _crFlipH = Ui.IconButton(VectorIcon.FlipLeftRight, UiStrings.CanvasResize_FlipHorizontalTip, (_, _) => Flip(true), size: 16);
            _crFlipV = Ui.IconButton(VectorIcon.FlipUpDown, UiStrings.CanvasResize_FlipVerticalTip, (_, _) => Flip(false), size: 16);
            _crFlipH.Focusable = _crFlipV.Focusable = false;
            _crSliceRow = Ui.Row(_crSlice, _crSliceFill);
            // 모든 그림에 맞추기: 모든 레이어·프레임 그림(캔버스 밖 그림 포함)을 다 담는 가장 작은 캔버스로(그림은 늘이지 않음, 적용은 확인).
            var crFit = Ui.Button(VectorIcon.Maximize2, UiStrings.CanvasResize_Fit, (_, _) =>
            {
                if (_ctx.FitCanvasResizeToContent() is { } message) _status(message);
            }).Tip(UiStrings.CanvasResize_FitTip);
            crFit.Focusable = false;
            Box = InfoGroup(UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_EDE86CE801, UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_8CE505E7D6, Ui.Stack(
                Ui.Row(Ui.Label(UiStrings.S_Dialogs_NewImageDialog_3231BB27CA), _crCanvas),
                crFit,
                _crFromCenter,
                _crSliceRow,
                Ui.Row(Ui.Label(UiStrings.CanvasResize_Image), _crImage, _crRatio),
                Ui.Row(_crWidthPercent, Dim("×"), _crHeightPercent),
                Ui.Row(Ui.Label(UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_CD2CB5A3E8), _crX, Ui.Label("Y"), _crY),
                Ui.Row(Ui.Label(UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_2B00AF339B), _crAnchor),
                Ui.Row(Ui.Label(UiStrings.CanvasResize_Flip), _crFlipH, _crFlipV),
                Ui.Row(_crApply, crCancel)));
            _crTitle = (TextBlock)((StackPanel)((StackPanel)Box.Child!).Children[0]).Children[0];
        }

        /// <summary>
        /// 캔버스 크기 모드·변형 상자의 크기 칸(정수 가로 × 세로 + 사슬, 좌우로 끌어 바꾸기). 고치면 바로 <paramref name="apply"/>에 반영한다:
        /// 사슬이 꺼졌으면 고친 쪽만(다른 쪽은 null), 켜졌으면 따라 바뀐 쪽까지 둘 다. <paramref name="updating"/>이 참이면(값을 보이는 중) 무시한다.
        /// </summary>
        public static SizeField SizeBox(int boxWidth, string widthTip, string heightTip, Func<bool> updating, Action<int?, int?> apply)
        {
            var field = new SizeField(1, PixelImage.MaxSize, 1, 1, boxWidth).Presets(Ui.SpriteSizes);
            field.WidthBox.Tip(widthTip);
            field.HeightBox.Tip(heightTip);
            field.Changed += (f, width) =>
            {
                if (updating() || (width ? f.WidthBox : f.HeightBox).Value is null) return;
                var size = f.Size;
                apply(width || f.Linked ? size.Width : null, !width || f.Linked ? size.Height : null);
            };
            return field;
        }

        /// <summary>모드 값을 크기 칸에 보인다. 이미 같으면 건드리지 않는다(사슬 비율을 반올림된 값으로 다시 잡지 않게).</summary>
        public static void ShowSize(SizeField field, int width, int height)
        {
            var size = new PixelSize(width, height);
            if (field.Size != size) field.Size = size;
        }

        /// <summary>캔버스 크기 모드 숫자 칸(정수, 좌우로 끌어 바꾸기). 바꾸면 바로 캔버스 크기 모드에 반영한다.</summary>
        private NumericUpDown Num(int min, string tip, Action<int> apply)
        {
            var num = Ui.Num(min, PixelImage.MaxSize, 1, 60);
            num.Tip(tip);
            num.ValueChanged += (_, _) => { if (!_updating && num.Value is { } v) apply((int)v); };
            return num;
        }

        /// <summary>캔버스는 그대로 두고 그림 사각형(새 캔버스 좌표)만 바꾼다.</summary>
        private void SetImage(Func<Rectangle, Rectangle> change)
            => _ctx.SetCanvasResize(_ctx.CanvasResizeCanvas, change(_ctx.CanvasResizeImage));

        /// <summary>뒤집기 단추(캔버스 크기 모드): 캔버스 전체를 바로 뒤집고 결과를 상태 표시줄로 알린다(모드는 이어짐).</summary>
        private void Flip(bool horizontal)
        {
            if (_ctx.FlipDuringResize(horizontal) is { } message) _status(message);
        }

        /// <summary>숫자 크기 변경: 중심 기준이면 캔버스 원점을 함께 옮기고 그림의 화면 위치는 유지한다.</summary>
        private void SetCanvasSize(int? width, int? height)
        {
            var image = _ctx.CanvasResizeImage;
            var c = _ctx.CanvasResizeCanvas;
            int x = _ctx.CanvasResizeFromCenter && width is not null ? (_ctx.CanvasResizeCenter2.X - width.Value) / 2 : c.X;
            int y = _ctx.CanvasResizeFromCenter && height is not null ? (_ctx.CanvasResizeCenter2.Y - height.Value) / 2 : c.Y;
            image.Offset(c.X - x, c.Y - y);
            _ctx.SetCanvasResize(new Rectangle(x, y, width ?? c.Width, height ?? c.Height), image);
        }

        /// <summary>원래 그림 비율로 그림 가로 <paramref name="width"/>에 맞는 세로(1 이상).</summary>
        private int RatioHeight(int width)
        {
            var s = _ctx.CanvasResizeSource;
            return Math.Max(1, (int)Math.Round((double)width * s.Height / s.Width));
        }

        /// <summary>원래 그림 비율로 그림 세로 <paramref name="height"/>에 맞는 가로(1 이상).</summary>
        private int RatioWidth(int height)
        {
            var s = _ctx.CanvasResizeSource;
            return Math.Max(1, (int)Math.Round((double)height * s.Width / s.Height));
        }

        /// <summary>
        /// 특수 비율 창: 확인하면 계산한 캔버스·그림 값을 캔버스 크기 모드에 넣는다(적용·취소는 모드에서). 그림 늘리기로 원래 그림과 다른 비율이 되면
        /// 그림 사슬(원래 그림 비율 유지)을 꺼 둔다(뒤에 그림 가로/세로를 고쳐도 원래 비율로 되돌아가지 않게).
        /// </summary>
        private void ApplyCanvasRatio()
        {
            // 기준점: 도구 설정에 눌려 보이는 것(그림이 9방향 중 하나에 맞을 때만, 여럿 맞으면 마지막으로 고른 것)
            var anchor = CanvasRatio.MatchAnchor(_ctx.CanvasResizeCanvas.Size, _ctx.CanvasResizeImage, _crAnchor.Value);
            if (CanvasRatioDialog.Run(_owner, _ctx, anchor) is not { } result) return;
            _ctx.SetCanvasResize(result.Canvas, result.Image);
            var i = _ctx.CanvasResizeImage;
            if (result.Fit == CanvasRatioFit.Stretch && RatioHeight(i.Width) != i.Height && RatioWidth(i.Height) != i.Width) _crImage.Linked = false;
        }

        /// <summary>캔버스 크기 모드 값을 숫자 칸·기준점에 보인다(모드일 때만). 그림 자리가 9방향 중 하나와 맞으면 그 단추가 눌린다.</summary>
        public void Refresh()
        {
            if (!Box.IsVisible || !_ctx.IsCanvasResizing) return;
            var c = _ctx.CanvasResizeCanvas;
            var i = _ctx.CanvasResizeImage;
            var s = _ctx.CanvasResizeSource;
            bool wasUpdating = _updating;
            _updating = true;
            try
            {
                var size = c.Size;
                ShowSize(_crCanvas, size.Width, size.Height);
                _crFromCenter.IsChecked = _ctx.CanvasResizeFromCenter;
                bool available = _ctx.CanvasResizeSliceAvailable;
                _crSlice.IsEnabled = available;
                // 부위 화면에서 시작했으면 부위 크기(제목만 바꾸고, 캔버스 전체를 뒤집는 단추는 끔)
                bool part = _ctx.CanvasResizeIsPart;
                _crTitle.Text = part ? UiStrings.CanvasResize_PartTitle : UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_EDE86CE801;
                _crFlipH.IsEnabled = _crFlipV.IsEnabled = !part;
                _crSlice.IsChecked = available && _ctx.CanvasResizeNineSlice;
                _crSlice.Tip(available ? UiStrings.CanvasResize_NineSliceTip : UiStrings.CanvasResize_NineSliceNone);
                _crSliceFill.IsEnabled = _ctx.CanvasResizeUsesSlice;
                _crSliceFill.SelectedIndex = (int)_ctx.CanvasResizeSliceFill;
                ShowSize(_crImage, i.Width, i.Height);
                _crX.Value = Math.Clamp(i.X, _crX.Minimum, _crX.Maximum);
                _crY.Value = Math.Clamp(i.Y, _crY.Minimum, _crY.Maximum);
                _crWidthPercent.Text = $"{i.Width * 100.0 / s.Width:0.#}%";
                _crHeightPercent.Text = $"{i.Height * 100.0 / s.Height:0.#}%";
                _crAnchor.Show(CanvasRatio.MatchAnchor(c.Size, i, _crAnchor.Value));
            }
            finally
            {
                _updating = wasUpdating;
            }
        }

        /// <summary>대상 도움말(F1): 캔버스 크기 묶음 안의 컨트롤이면 그 가이드 자리, 아니면 null.</summary>
        public HelpTarget? HelpTargetFor(Control c)
        {
            bool Is(Control control) => ReferenceEquals(c, control);
            if (Is(_crApply) || ReferenceEquals(c, _crApply.Parent)) return new("tools-canvas-size", Anchor: "Controls");
            if (Is(_crSliceRow) || Is(_crSlice) || Is(_crSliceFill)) return new("tools-canvas-size", Anchor: UiStrings.CanvasResize_NineSlice);
            if (Is(Box)) return new("tools-canvas-size", Anchor: UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_E39101186F);
            return null;
        }
    }
}
