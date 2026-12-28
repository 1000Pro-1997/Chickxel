using Avalonia.VisualTree;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.App.Localization;

namespace Chickxel.App;

/// <summary>
/// 새 프로젝트: 캔버스 가로·세로, 배경(투명/보조색),
/// 파일 브라우저에서 만들 때는 파일 이름도. 클립보드에 그림이 있으면 그 그림을 첫 레이어에 붙여넣고 시작할 수 있다(캔버스 크기를 그림 크기로 맞춤).
/// </summary>
public sealed class NewImageDialog : DialogBase
{
    private readonly SizeField _size;
    private readonly CheckBox _transparent;
    private readonly CheckBox? _paste;
    private readonly PixelImage? _clipboard;
    private readonly TextBox? _name;

    /// <param name="clipboard">클립보드 그림(없거나 너무 크면 null — 붙여넣기 줄을 보이지 않음).</param>
    public NewImageDialog(int width, int height, string? fileName = null, PixelImage? clipboard = null) : base(UiStrings.S_Dialogs_NewImageDialog_7A2F4AE34E, UiStrings.S_Dialogs_NewImageDialog_7D347172F9)
    {
        // 대상 도움말(F1): 창 = "새 프로젝트", 줄마다 설정 표의 ①~④ 줄, 파일 이름 줄 = 파일 브라우저의 새 파일 만들기
        const string page = "start-new-project";
        this.HelpAt(page);
        _size = new SizeField(1, PixelImage.MaxSize, width, height, 80).Presets(Ui.SpriteSizes).RecentKey("canvas.size");
        _transparent = Ui.Check(UiStrings.S_Dialogs_NewImageDialog_1BD6059500, true);
        if (fileName is not null)
        {
            _name = Ui.Text(fileName, 220);
            Body.Children.Add(Ui.Row(Ui.Label(UiStrings.S_Dialogs_NewImageDialog_BF763338DC), _name, Ui.Label(SpriteProject.FileExtension))
                .HelpAt("screen-file-browser", anchor: "New file and new folder"));
        }
        if (clipboard is not null)
        {
            // 클립보드 그림: 켜면 캔버스를 그림 크기로 맞춘다(바꿀 수 있음 — 그림은 왼쪽 위에 놓임).
            _clipboard = clipboard;
            _paste = Ui.Check(UiStrings.FormatNewImage_PasteClipboard(width: clipboard.Width, height: clipboard.Height));
            ToolTip.SetTip(_paste, UiStrings.NewImage_PasteClipboardTip);
            var thumb = new Image
            {
                Source = ImageUtil.ToBitmap(clipboard),
                MaxWidth = 48, MaxHeight = 48, Stretch = Avalonia.Media.Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center,
            };
            RenderOptions.SetBitmapInterpolationMode(thumb, Avalonia.Media.Imaging.BitmapInterpolationMode.None);
            _paste.IsCheckedChanged += (_, _) =>
            {
                if (_paste.On()) _size.Size = new PixelSize(clipboard.Width, clipboard.Height);
            };
            Body.Children.Add(Ui.Row(thumb, _paste).HelpAt(page, anchor: "Paste the clipboard image"));
        }
        Body.Children.Add(Ui.Row(Ui.Label(UiStrings.S_Dialogs_NewImageDialog_3231BB27CA), _size)
            .HelpAt(page, anchor: "Canvas"));
        var presets = Ui.Row().HelpAt(page, anchor: "Canvas");
        foreach (var (pw, ph) in new[] { (16, 16), (32, 32), (16, 32), (64, 64), (128, 128), (256, 256) })
            presets.Children.Add(Ui.Button($"{pw}×{ph}", (_, _) => _size.Size = new PixelSize(pw, ph)));
        Body.Children.Add(presets);
        Body.Children.Add(_transparent.HelpAt(page, anchor: "Transparent background"));
        Body.Children.Add(Ui.Label(UiStrings.S_Dialogs_NewImageDialog_8376337E30).HelpAt(page, anchor: "Transparent background"));
        OkButton.Click += (_, _) =>
        {
            if (_name is not null && (FileName.Length == 0 || FileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
            {
                Ui.Error(this, UiStrings.S_Dialogs_NewImageDialog_E71C7CF793);
                DialogResult = DialogResult.None;
                return;
            }
        };
    }

    public int ImageWidth => _size.Size.Width;
    public int ImageHeight => _size.Size.Height;
    public bool Transparent => _transparent.On();
    /// <summary>첫 레이어에 붙여넣을 클립보드 그림(고르지 않았으면 null).</summary>
    public PixelImage? PasteImage => _paste?.On() == true ? _clipboard : null;
    public string FileName => _name?.Text?.Trim() ?? "";
}

/// <summary>부위 추가: 이름 + 크기(부위 캔버스).</summary>
public sealed class NewPartDialog : DialogBase
{
    private readonly TextBox _name;
    private readonly SizeField _size;

    public NewPartDialog(string name, int width, int height) : base(UiStrings.S_Dialogs_NewPartDialog_2F37A51A37, UiStrings.S_Dialogs_NewPartDialog_961BAAAD27)
    {
        // 대상 도움말(F1): 창 = "만들기"의 부위 추가 창 그림, 이름 줄 ⑤·크기 줄 ⑥, 아래 안내 = 새 부위가 놓이는 자리 문단
        this.HelpAt("parts-create", shot: "parts-create-3");
        _name = Ui.Text(name, 200);
        _size = new SizeField(1, PixelImage.MaxSize, width, height, 80).Presets(Ui.PartSizes).RecentKey("part.size");
        var names = Ui.Row(Ui.Label(UiStrings.S_Dialogs_NewPartDialog_A37D1FAE04), _name).HelpAt("parts-create", anchor: "⑤");
        foreach (var n in new[] { UiStrings.S_Dialogs_NewPartDialog_2C2DA45F93, UiStrings.S_Dialogs_NewPartDialog_24E2B88EB7, UiStrings.S_Dialogs_NewPartDialog_EA5F33CDE6, UiStrings.S_Dialogs_NewPartDialog_FE7511726E })
            names.Children.Add(Ui.Button(n, (_, _) => _name.Text = n));
        Body.Children.Add(names);
        Body.Children.Add(Ui.Row(Ui.Label(UiStrings.SizeField_Size), _size).HelpAt("parts-create", anchor: "⑥"));
        var presets = Ui.Row().HelpAt("parts-create", anchor: "⑥");
        foreach (var (pw, ph) in new[] { (8, 8), (8, 5), (16, 16), (16, 32), (32, 32) })
            presets.Children.Add(Ui.Button($"{pw}×{ph}", (_, _) => _size.Size = new PixelSize(pw, ph)));
        Body.Children.Add(presets);
        Body.Children.Add(Ui.Label(UiStrings.S_Dialogs_NewPartDialog_A409FD6D21).HelpAt("parts-create", anchor: "A new child layer goes in as the parent's top child"));
        Opened += (_, _) => { _name.Focus(); _name.SelectAll(); };
    }

    public string PartName => _name.Text?.Trim() ?? "";
    public int PartWidth => _size.Size.Width;
    public int PartHeight => _size.Size.Height;
}

/// <summary>부위 위치: 프레임 캔버스 안 왼쪽 위 X·Y(밖으로 나가도 됨).</summary>
public sealed class PartOffsetDialog : DialogBase
{
    private readonly NumericUpDown _x, _y;

    public PartOffsetDialog(string partName, Point offset) : base(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_Dialogs_PartOffsetDialog_24B8E24EE4,partName))
    {
        // 프레임 캔버스 안의 왼쪽 위 위치: 흔한 칸 경계 위주, 조금 밖으로 내민 음수도
        decimal[] positions = [-8, -4, 0, 2, 4, 8, 12, 16, 24, 32, 48, 64];
        // 대상 도움말(F1): 창 = "프레임마다 위치 바꾸기"의 위치… 항목, X·Y 줄 = "그리기"의 위치를 숫자로 정하기
        this.HelpAt("parts-frame-position", anchor: "The layer's right-click Position");
        _x = Ui.Num(-PixelImage.MaxSize, PixelImage.MaxSize, offset.X, 80).Presets(positions).Unit("px").RecentKey("part.position");
        _y = Ui.Num(-PixelImage.MaxSize, PixelImage.MaxSize, offset.Y, 80).Presets(positions).Unit("px").RecentKey("part.position");
        Body.Children.Add(Ui.Label(UiStrings.S_Dialogs_PartOffsetDialog_0C8997B97B));
        Body.Children.Add(Ui.Row(Ui.Label("X"), _x, Ui.Label("Y"), _y, Ui.Label("px")).HelpAt("parts-draw", anchor: "Set the position numerically"));
    }

    public Point Offset => new((int)_x.NumValue(), (int)_y.NumValue());
}

/// <summary>PNG 가져오기: 칸이 모두 같은 크기일 때 부위 / 애니메이션 프레임 중 고르기.</summary>
public sealed class ImportKindDialog : DialogBase
{
    public ImportKindDialog(string fileName, int sliceCount, Size sliceSize) : base(UiStrings.S_Dialogs_ImportKindDialog_E1ED0FF7D0, UiStrings.S_Dialogs_ImportKindDialog_5EAAD1D0AB)
    {
        // 대상 도움말(F1): 창 = "PNG 열기"의 ①·② 그림, 부위로 = 고르기 항목, 애니메이션 프레임으로 = 프레임으로 가져오기 항목
        const string page = "files-png-import";
        this.HelpAt(page, shot: "files-png-import");
        Body.Children.Add(Ui.Label(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_Dialogs_ImportKindDialog_F7F2CAA9B5,fileName,sliceCount,sliceSize.Width,sliceSize.Height), bold: true));
        Body.Children.Add(Ui.Label(UiStrings.S_Dialogs_ImportKindDialog_0162B199AF));
        Body.Children.Add(Ui.Label(UiStrings.S_Dialogs_ImportKindDialog_6C0B0B1FB9).HelpAt(page, anchor: "you're asked to choose"));
        Body.Children.Add(Ui.Label(UiStrings.S_Dialogs_ImportKindDialog_C65D508A8F).HelpAt(page, anchor: "Importing as animation frames"));
        SetButtonResult(OkButton, DialogResult.Yes);
        OkButton.Width = 110;
        OkButton.HelpAt(page, anchor: "you're asked to choose");
        var anim = AddButton(UiStrings.S_Dialogs_ImportKindDialog_F16B548693, DialogResult.No).HelpAt(page, anchor: "Importing as animation frames");
        anim.Width = 150;
    }

    /// <summary>고른 가져오기 방식(취소하면 null).</summary>
    public static ImportMode? Ask(Visual? owner, string fileName, int sliceCount, Size sliceSize)
    {
        var dlg = new ImportKindDialog(fileName, sliceCount, sliceSize);
        return dlg.ShowDialog(owner) switch
        {
            DialogResult.Yes => ImportMode.Parts,
            DialogResult.No => ImportMode.Frames,
            _ => null,
        };
    }
}

/// <summary>부위 크기 바꾸기: 새 크기 + 기존 그림 기준점(9방향). 캔버스 크기는 캔버스 크기 모드(Ctrl+Alt+C)로 바꾼다.</summary>
public sealed class ResizeDialog : DialogBase
{
    private readonly SizeField _size;
    private readonly AnchorPicker _anchor = new();

    public ResizeDialog(int width, int height, string title) : base(title)
    {
        // 대상 도움말(F1): 부위 크기 창(부위에만 쓰임) — 창·크기 줄 = "그리기(부위 선택)"의 크기 바꾸기 항목, 기준점 = ⑥ 9방향 기준점 그림
        this.HelpAt("parts-draw", anchor: "Resize: Frame·Layer");
        _size = new SizeField(1, PixelImage.MaxSize, width, height, 80).Presets(Ui.SpriteSizes).RecentKey("canvas.size");
        Body.Children.Add(Ui.Label(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_Dialogs_ResizeDialog_EA62E1C6CB,width,height)));
        Body.Children.Add(Ui.Row(Ui.Label(UiStrings.SizeField_Size), _size).HelpAt("parts-draw", anchor: "Resize: Frame·Layer"));
        Body.Children.Add(Ui.Label(UiStrings.S_Dialogs_ResizeDialog_497FE1221E).HelpAt("parts-draw", shot: "parts-draw-4"));
        Body.Children.Add(_anchor.HelpAt("parts-draw", shot: "parts-draw-4"));
    }

    public int NewWidth => _size.Size.Width;
    public int NewHeight => _size.Size.Height;
    public Chickxel.Core.Model.Anchor ImageAnchor => _anchor.Value;
}

/// <summary>기준점 9방향 단추(라디오처럼 하나만 눌림).</summary>
public sealed class AnchorPicker : Grid
{
    private readonly ToggleButton[] _buttons = new ToggleButton[9];

    public AnchorPicker(Chickxel.Core.Model.Anchor value = Chickxel.Core.Model.Anchor.Center)
    {
        ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto");
        RowDefinitions = new RowDefinitions("Auto,Auto,Auto");
        Background = AppTheme.PanelBrush;
        HorizontalAlignment = HorizontalAlignment.Left;
        Value = value;
        VectorIcon[] arrows =
        [
            VectorIcon.ArrowUpLeft, VectorIcon.ArrowUp, VectorIcon.ArrowUpRight,
            VectorIcon.ArrowLeft, VectorIcon.Dot, VectorIcon.ArrowRight,
            VectorIcon.ArrowDownLeft, VectorIcon.ArrowDown, VectorIcon.ArrowDownRight,
        ];
        for (int i = 0; i < 9; i++)
        {
            int index = i;
            var b = new ToggleButton
            {
                Content = i == 4 ? Ui.Icon(VectorIcon.Dot, 14, filled: true) : Ui.Icon(arrows[i], 14),
                Width = 32,
                Height = 28,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(1),
                IsChecked = i == (int)value,
            };
            // 라디오처럼: 하나만 눌려 있고, 눌린 걸 다시 눌러도 꺼지지 않는다.
            b.Click += (_, _) =>
            {
                Value = (Chickxel.Core.Model.Anchor)index;
                for (int k = 0; k < 9; k++) _buttons[k].IsChecked = k == index;
                Changed?.Invoke(this, EventArgs.Empty);
            };
            Grid.SetColumn(b, i % 3);
            Grid.SetRow(b, i / 3);
            _buttons[i] = b;
            Children.Add(b);
        }
    }

    public Chickxel.Core.Model.Anchor Value { get; private set; }

    /// <summary>눌린 단추만 바꾼다(<see cref="Changed"/> 없음). null = 아무것도 눌리지 않음(<see cref="Value"/>는 그대로).</summary>
    public void Show(Chickxel.Core.Model.Anchor? value)
    {
        if (value is { } v) Value = v;
        for (int k = 0; k < 9; k++) _buttons[k].IsChecked = k == (int?)value;
    }

    public event EventHandler? Changed;
}

/// <summary>
/// 시트 한 장을 격자(칸 크기/칸 수) 또는 자동(덩어리)으로 나눠 프레임으로 만드는 설정. 왼쪽 미리보기에 자를 칸을 그림 위에 바로 그리고(칸 번호 = 프레임 차례,
/// 칸 밖은 흐리게), 오른쪽에는 고른 방식에 쓰는 설정만 그 방식 이름의 묶음 상자로 보인다. 열 때 그림에서 칸 크기(또는 덩어리마다)를 짐작해 채운다
/// (<see cref="Chickxel.Core.Slicing.SheetDetector"/>).
/// </summary>
public sealed class SplitFramesDialog : DialogBase
{
    private readonly ComboBox _method;
    private readonly SizeField _cellSize;
    private readonly NumericUpDown _offX, _offY, _padX, _padY, _cols, _rows, _minSize;
    private readonly CheckBox _skipEmpty;
    private readonly TextBlock _result;
    private readonly SlicePreview _preview;
    private readonly Control[] _groups;
    private readonly Chickxel.Core.Model.PixelImage _image;

    public SplitFramesDialog(Chickxel.Core.Model.PixelImage image, int cellW, int cellH) : base(UiStrings.S_Dialogs_SplitFramesDialog_AA00952270, UiStrings.S_Dialogs_SplitFramesDialog_CC55D4341C)
    {
        _image = image;
        // 대상 도움말(F1): 창 = "PNG 열기"의 칸 정보 없는 시트 나누기, 방식 = ④ 그림, 칸 크기·칸 수·자동 최소 크기 줄 = ⑤~⑦ 그림
        this.HelpAt("files-png-import", anchor: "Splitting sheets without cell information");
        string[] methods = [UiStrings.S_Dialogs_SplitFramesDialog_E531B3BF12, UiStrings.S_Dialogs_SplitFramesDialog_6D54D43F1D, UiStrings.S_Dialogs_SplitFramesDialog_08AC8DBD4F];
        _method = Ui.Combo(170, methods).HelpAt("files-png-import", shot: "files-png-import-3");
        _method.SelectedIndex = 0;
        decimal[] counts = [1, 2, 3, 4, 5, 6, 8, 10, 12, 16];
        _cellSize = new SizeField(1, image.Width, Math.Min(cellW, image.Width), Math.Min(cellH, image.Height), 60, maxHeight: image.Height)
            .Presets(Ui.SpriteSizes).RecentKey("cell.size");
        _offX = Ui.Num(0, image.Width - 1, 0, 60).Presets(Ui.Spacings).Unit("px").RecentKey("sheet.margin");
        _offY = Ui.Num(0, image.Height - 1, 0, 60).Presets(Ui.Spacings).Unit("px").RecentKey("sheet.margin");
        _padX = Ui.Num(0, image.Width, 0, 60).Presets(Ui.Spacings).Unit("px").RecentKey("sheet.spacing");
        _padY = Ui.Num(0, image.Height, 0, 60).Presets(Ui.Spacings).Unit("px").RecentKey("sheet.spacing");
        _cols = Ui.Num(1, image.Width, Math.Max(1, image.Width / Math.Max(1, cellW)), 60).Presets(counts).Unit(UiStrings.S_Dialogs_SplitFramesDialog_C156C2AE58).RecentKey("sheet.count");
        _rows = Ui.Num(1, image.Height, Math.Max(1, image.Height / Math.Max(1, cellH)), 60).Presets(counts).Unit(UiStrings.S_Dialogs_SplitFramesDialog_C156C2AE58).RecentKey("sheet.count");
        _minSize = Ui.Num(1, 1024, 2, 60).Presets(1, 2, 3, 4, 6, 8, 12, 16, 24, 32).Unit("px").RecentKey("autoslice.min");
        _skipEmpty = Ui.Check(UiStrings.S_Dialogs_SplitFramesDialog_B6C30C0EF4, true);
        _result = Ui.Label("", bold: true);
        _preview = new SlicePreview(image);
        Closed += (_, _) => _preview.Dispose();

        // 방식마다 그 방식에 쓰는 줄만(이름 칸 폭은 상자끼리 맞춤)
        Grid Rows(params (string Label, Control Content)[] rows)
        {
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), RowSpacing = 4, ColumnSpacing = 6 };
            grid.ColumnDefinitions[0].SharedSizeGroup = "SplitLabel";
            for (int i = 0; i < rows.Length; i++)
            {
                grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                var label = Ui.Label(rows[i].Label);
                label.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetRow(label, i);
                Grid.SetRow(rows[i].Content, i);
                Grid.SetColumn(rows[i].Content, 1);
                grid.Children.Add(label);
                grid.Children.Add(rows[i].Content);
            }
            return grid;
        }
        _groups =
        [
            Ui.Group(methods[0], Rows(
                (UiStrings.SizeField_CellSize, _cellSize),
                (UiStrings.S_Dialogs_SplitFramesDialog_9C87DD306F, Ui.Row(_offX, Ui.Label("Y"), _offY)),
                (UiStrings.S_Dialogs_SplitFramesDialog_DC3CD0F4DA, Ui.Row(_padX, Ui.Label("Y"), _padY)))).HelpAt("files-png-import", shot: "files-png-import-4"),
            Ui.Group(methods[1], Rows(
                (UiStrings.S_Dialogs_SplitFramesDialog_D213350F0D, _cols),
                (UiStrings.S_Dialogs_SplitFramesDialog_7F8BCA446D, _rows))).HelpAt("files-png-import", shot: "files-png-import-5"),
            Ui.Group(methods[2], Rows(
                (UiStrings.S_Dialogs_SplitFramesDialog_36ABCCA237, _minSize))).HelpAt("files-png-import", shot: "files-png-import-6"),
        ];
        var settings = new StackPanel { Spacing = 4, Width = 300 };
        var intro = Ui.Label(string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.S_Dialogs_SplitFramesDialog_B7C2E8311F, image.Width, image.Height));
        intro.TextWrapping = TextWrapping.Wrap;
        settings.Children.Add(intro);
        var detect = Ui.Button(VectorIcon.Sparkles, UiStrings.SplitFrames_Detect, (_, _) => Detect()).Tip(UiStrings.SplitFrames_DetectTip);
        settings.Children.Add(Ui.Row(_method, detect));
        settings.Children.AddRange(_groups);
        settings.Children.Add(_skipEmpty);
        Grid.SetIsSharedSizeScope(settings, true);

        var left = new StackPanel { Spacing = 4 };
        left.Children.Add(new Border { Child = _preview, BorderBrush = AppTheme.BorderBrush, BorderThickness = new Thickness(1) });
        left.Children.Add(_result);
        var layout = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto"), ColumnSpacing = 12 };
        Grid.SetColumn(settings, 1);
        layout.Children.Add(left);
        layout.Children.Add(settings);
        Body.Children.Add(layout);

        _cellSize.Changed += (_, _) => UpdateResult();
        foreach (var n in new[] { _offX, _offY, _padX, _padY, _cols, _rows, _minSize })
            n.ValueChanged += (_, _) => UpdateResult();
        _method.SelectionChanged += (_, _) => UpdateResult();
        _skipEmpty.IsCheckedChanged += (_, _) => UpdateResult();
        // 그림을 보고 나누는 법을 짐작해 채워 연다(못 찾으면 받은 칸 크기 그대로)
        if (Chickxel.Core.Slicing.SheetDetector.Guess(image) is { } guess) Apply(guess);
        UpdateResult();
        OkButton.Click += (_, _) =>
        {
            if (Rects.Count > 0) return;
            Ui.Error(this, UiStrings.S_Dialogs_SplitFramesDialog_7AE557EFFF);
            DialogResult = DialogResult.None;
        };
    }

    /// <summary>'자동 찾기': 그림에서 나누는 법을 다시 짐작해 채운다(<see cref="Apply"/>). 못 찾으면 알림만. 채운 뒤 미리보기를 보고 고쳐서 나누면 된다.</summary>
    private void Detect()
    {
        if (Chickxel.Core.Slicing.SheetDetector.Guess(_image) is not { } guess)
        {
            Ui.Info(this, UiStrings.SplitFrames_DetectNone);
            return;
        }
        Apply(guess);
        UpdateResult();
    }

    /// <summary>
    /// 짐작한 나누는 법을 채운다: 칸 단위 격자가 기본 — 여백·간격 없이 칸 수만으로 나뉘면 '격자 – 칸 수', 여백·간격을 조금 조절했으면 '격자 – 칸 크기'
    /// (칸 크기·여백·간격, 두 방식 숫자를 함께 맞춤). 격자를 못 찾은 들쭉날쭉한 시트만 '자동(덩어리마다)'.
    /// </summary>
    private void Apply(Chickxel.Core.Slicing.SheetGuess guess)
    {
        if (guess.Grid is not { } grid)
        {
            _method.SelectedIndex = 2;
            return;
        }
        _cellSize.Size = new PixelSize(grid.CellW, grid.CellH);
        _offX.Value = grid.OffsetX;
        _offY.Value = grid.OffsetY;
        _padX.Value = grid.PadX;
        _padY.Value = grid.PadY;
        _cols.Value = guess.Columns;
        _rows.Value = guess.Rows;
        _method.SelectedIndex = guess.ByCount(_image.Width, _image.Height) ? 1 : 0;
    }

    /// <summary>나눌 칸들(위→아래, 왼쪽→오른쪽).</summary>
    public List<Rectangle> Rects
    {
        get
        {
            switch (_method.SelectedIndex)
            {
                case 1:
                    return Chickxel.Core.Slicing.CountSlicer.Slice(_image, (int)_cols.NumValue(), (int)_rows.NumValue(), _skipEmpty.On());
                case 2:
                    return Chickxel.Core.Slicing.AutoSlicer.Slice(_image, (int)_minSize.NumValue());
                default:
                    var grid = new Chickxel.Core.Model.GridSettings
                    {
                        CellW = _cellSize.Size.Width, CellH = _cellSize.Size.Height,
                        OffsetX = (int)_offX.NumValue(), OffsetY = (int)_offY.NumValue(),
                        PadX = (int)_padX.NumValue(), PadY = (int)_padY.NumValue(),
                    };
                    return Chickxel.Core.Slicing.GridSlicer.Slice(_image, grid, _skipEmpty.On());
            }
        }
    }

    private void UpdateResult()
    {
        int method = Math.Max(0, _method.SelectedIndex);
        for (int i = 0; i < _groups.Length; i++) _groups[i].IsVisible = i == method;
        // 자동은 덩어리만 자르므로 빈 칸이 없음
        _skipEmpty.IsVisible = method != 2;
        var rects = Rects;
        _preview.Show(rects);
        _result.Text = rects.Count == 0
            ? UiStrings.S_Dialogs_UpdateResult_0CE7149528
            : string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_Dialogs_UpdateResult_7A4F61BFA8,rects.Count,rects.Max(r => r.Width),rects.Max(r => r.Height));
    }

    /// <summary>나눌 그림 위에 자를 칸(강조색 테두리 + 프레임 차례 번호)을 그린다. 칸 밖은 흐리게.</summary>
    private sealed class SlicePreview : Control, IDisposable
    {
        private const double MaxWidth = 420, MaxHeight = 380, Pad = 6;
        /// <summary>칸이 이보다 많으면 칸마다 밝게 다시 그리지 않고 테두리만(느려지지 않게).</summary>
        private const int HighlightLimit = 400;
        private static readonly IPen CellPen = new Pen(AppTheme.AccentBrush, 1);
        private static readonly Typeface NumberFace = new(FontFamily.Default, FontStyle.Normal, FontWeight.Bold);

        private readonly Bitmap _bitmap;
        private readonly int _w, _h;
        private readonly double _scale;
        private List<System.Drawing.Rectangle> _rects = [];

        public SlicePreview(Chickxel.Core.Model.PixelImage image)
        {
            _w = image.Width;
            _h = image.Height;
            _bitmap = ImageUtil.ToBitmap(image);
            // 작은 시트는 정수배로 키워 픽셀이 고르게, 큰 시트는 칸에 맞게 줄임
            double fit = Math.Min((MaxWidth - 2 * Pad) / _w, (MaxHeight - 2 * Pad) / _h);
            _scale = fit >= 1 ? Math.Floor(fit) : fit;
            Width = _w * _scale + 2 * Pad;
            Height = _h * _scale + 2 * Pad;
            ClipToBounds = true;
        }

        public void Dispose() => _bitmap.Dispose();

        public void Show(List<System.Drawing.Rectangle> rects)
        {
            _rects = rects;
            InvalidateVisual();
        }

        public override void Render(DrawingContext g)
        {
            g.FillRectangle(AppTheme.PanelBrush, new Rect(Bounds.Size));
            var area = new Rect(Pad, Pad, _w * _scale, _h * _scale);
            AppTheme.DrawChecker(g, area, Math.Clamp(_scale * 2, 4, 8));
            var source = new Rect(0, 0, _w, _h);
            Rect ToScreen(System.Drawing.Rectangle r) => new(Pad + r.X * _scale, Pad + r.Y * _scale, r.Width * _scale, r.Height * _scale);
            bool highlight = _rects.Count <= HighlightLimit;
            using (ImageUtil.Pixelated(g))
            {
                using (g.PushOpacity(highlight ? 0.3 : 1)) g.DrawImage(_bitmap, source, area);
                if (highlight)
                    foreach (var r in _rects)
                        using (g.PushClip(ToScreen(r))) g.DrawImage(_bitmap, source, area);
            }
            for (int i = 0; i < _rects.Count; i++)
            {
                var cell = ToScreen(_rects[i]);
                g.DrawRectangle(null, CellPen, cell.Deflate(0.5));
                // 프레임 차례: 칸이 글자보다 넉넉할 때만
                if (!highlight || cell.Width < 14 || cell.Height < 12) continue;
                var text = new FormattedText((i + 1).ToString(global::System.Globalization.CultureInfo.InvariantCulture), global::System.Globalization.CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight, NumberFace, 9, Brushes.White);
                var box = new Rect(cell.X + 1, cell.Y + 1, text.Width + 4, text.Height);
                g.FillRectangle(AppTheme.AccentBrush, box);
                g.DrawText(text, new Avalonia.Point(box.X + 2, box.Y));
            }
        }
    }
}

/// <summary>색 칸 + HEX 입력. 색 칸을 누르면 공용 색 편집기와 메인 팔레트가 팝업으로 열린다.</summary>
public sealed class ColorField : StackPanel
{
    private readonly SwatchBox _swatch;
    private readonly TextBox _hex;
    private Color32 _color;
    private bool _opaque;

    /// <param name="hexWidth">HEX 입력 칸 너비(좁은 줄에 여럿 놓을 때 줄임).</param>
    public ColorField(Color32 color, int hexWidth = 90)
    {
        Orientation = Orientation.Horizontal;
        Margin = new Thickness(0);
        Background = Brushes.Transparent;
        _swatch = new SwatchBox(this) { Width = 28, Height = 22, Margin = new Thickness(3), Cursor = new Cursor(StandardCursorType.Hand) };
        _swatch.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(_swatch).Properties.IsLeftButtonPressed) return;
            e.Handled = true;
            var editor = new ColorPickerEditor(Color) { Opaque = _opaque };
            editor.ColorChanged += (_, _) => Color = editor.Color;
            var flyout = new Flyout
            {
                Content = new Border { Width = 466, Padding = new Thickness(8), Child = editor },
            };
            flyout.FlyoutPresenterClasses.Add("color-picker");
            PopupMenus.Show(_swatch, flyout);
        };
        _hex = Ui.Text("", hexWidth);
        _hex.LostFocus += (_, _) => { if (Color32.TryParseHex((_hex.Text ?? "").Trim(), out var c)) Color = c; else _hex.Text = _color.ToHex(); };
        Children.Add(_swatch);
        Children.Add(_hex);
        Color = color;
    }

    /// <summary>팝업, HEX 입력 또는 코드에서 색이 바뀌었다.</summary>
    public event EventHandler? ColorChanged;

    public Color32 Color
    {
        get => Color32.TryParseHex((_hex.Text ?? "").Trim(), out var c) ? _opaque ? c.WithAlpha(255) : c : _color;
        set
        {
            if (_opaque) value = value.WithAlpha(255);
            bool changed = _color != value;
            _color = value;
            _hex.Text = value.ToHex();
            _swatch.InvalidateVisual();
            if (changed) ColorChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>알파를 고르지 않는 색: 늘 알파 255로 맞추고 색 편집기의 알파 막대·A 칸을 숨긴다.</summary>
    public bool Opaque
    {
        get => _opaque;
        set
        {
            _opaque = value;
            if (value) Color = _color;
        }
    }

    /// <summary>테두리 있는 색 칸(투명 부분은 체커).</summary>
    private sealed class SwatchBox(ColorField owner) : Control
    {
        public override void Render(DrawingContext g)
        {
            var r = new Rect(Bounds.Size);
            ImageUtil.DrawSwatch(g, r, owner._color);
            g.DrawRectangle(null, AppTheme.Pen(AppTheme.BorderColor), r.Deflate(0.5));
        }
    }
}

/// <summary>색 바꾸기: 한 색을 다른 색으로(선택 영역 / 현재 셀).</summary>
public sealed class ReplaceColorDialog : DialogBase
{
    private readonly ColorField _from, _to;
    private readonly CheckBox _selectionOnly;

    public ReplaceColorDialog(Color32 from, Color32 to, bool hasSelection) : base(UiStrings.S_Dialogs_ReplaceColorDialog_D512F65023, UiStrings.S_Dialogs_ReplaceColorDialog_EDA3D827F9)
    {
        // 대상 도움말(F1): 창 = "그리기 기본"의 편집 메뉴 표 ⑥ 색 바꾸기 줄, 선택 영역만 = 선택 도구의 색 바꾸기 문장
        this.HelpAt("tools-basics", anchor: "Replace color");
        _from = new ColorField(from);
        _to = new ColorField(to);
        _selectionOnly = Ui.Check(UiStrings.S_Dialogs_ReplaceColorDialog_0B7DF97295, hasSelection).HelpAt("tools-select-edit", anchor: "window offers Selection only");
        _selectionOnly.IsEnabled = hasSelection;
        Body.Children.Add(Ui.Row(Ui.Label(UiStrings.S_Dialogs_ReplaceColorDialog_B456BDF62D), _from));
        Body.Children.Add(Ui.Row(Ui.Label(UiStrings.S_Dialogs_ReplaceColorDialog_D361ED4C0A), _to));
        Body.Children.Add(_selectionOnly);
        Body.Children.Add(Ui.Label(UiStrings.S_Dialogs_ReplaceColorDialog_8D2F0F6870));
    }

    public Color32 From => _from.Color;
    public Color32 To => _to.Color;
    public bool SelectionOnly => _selectionOnly.On();
}

/// <summary>격자 설정: 픽셀 격자 색, 타일 격자 크기·색.</summary>
public sealed class GridSettingsDialog : DialogBase
{
    private readonly ColorField _pixelColor, _tileColor;
    private readonly SizeField _tileSize;

    public GridSettingsDialog(Color32 pixelColor, Size tile, Color32 tileColor) : base(UiStrings.S_Dialogs_GridSettingsDialog_100AEB4ECD)
    {
        // 대상 도움말(F1): 창 = "보기 옵션"의 격자 설정… 문단, 픽셀 격자·타일 격자 부분 = 보기 옵션 표의 ⑧·⑨ 줄
        const string page = "screen-top-bar-view";
        this.HelpAt(page, anchor: "sets the grid colors and tile size");
        _pixelColor = new ColorField(pixelColor);
        _tileColor = new ColorField(tileColor);
        _tileSize = new SizeField(1, 4096, tile.Width, tile.Height, 64).Presets(Ui.TileSizes).RecentKey("tile.size");
        Body.Children.Add(Ui.Label(UiStrings.S_Dialogs_GridSettingsDialog_32C718E6B0, bold: true).HelpAt(page, anchor: "Pixel grid"));
        Body.Children.Add(Ui.Row(Ui.Label(UiStrings.S_Dialogs_GridSettingsDialog_0F749AB890), _pixelColor).HelpAt(page, anchor: "Pixel grid"));
        Body.Children.Add(Ui.Label(UiStrings.S_Dialogs_GridSettingsDialog_1E51753746, bold: true).HelpAt(page, anchor: "Tile grid"));
        Body.Children.Add(Ui.Row(Ui.Label(UiStrings.SizeField_Size), _tileSize).HelpAt(page, anchor: "Tile grid"));
        Body.Children.Add(Ui.Row(Ui.Label(UiStrings.S_Dialogs_GridSettingsDialog_0F749AB890), _tileColor).HelpAt(page, anchor: "Tile grid"));
        Body.Children.Add(Ui.Label(UiStrings.S_Dialogs_GridSettingsDialog_356D2B7E9E));
    }

    public Color32 PixelGridColor => _pixelColor.Color;
    public Color32 TileGridColor => _tileColor.Color;
    public Size TileSize => new(_tileSize.Size.Width, _tileSize.Size.Height);
}

/// <summary>
/// 한 줄 입력(선택 목록 제안 포함 가능) — 이름 정하는 곳에 쓴다. 사용자가 따로 정한 예외로, 입력칸에서 Enter = 확인이고 확인 단추는 강조색(파란색)이다
/// (제안 목록이 펼쳐져 있으면 Enter는 목록에서 고르기만 한다).
/// </summary>
public sealed class InputDialog : DialogBase
{
    private readonly AutoCompleteBox _box;

    public InputDialog(string title, string prompt, string value, IEnumerable<string>? suggestions = null) : base(title)
    {
        _box = new AutoCompleteBox
        {
            Width = 280,
            MinimumPrefixLength = 0,
            FilterMode = AutoCompleteFilterMode.ContainsOrdinal,
            ItemsSource = suggestions?.ToList(),
            Text = value,
        };
        Body.Children.Add(Ui.Label(prompt));
        Body.Children.Add(_box);
        OkButton.Background = AppTheme.AccentBrush;
        OkButton.Foreground = Brushes.White;
        OkButton.FontWeight = FontWeight.Bold;
        OkButton.HorizontalContentAlignment = HorizontalAlignment.Center;
        // 입력칸의 Enter = 확인(제안 목록이 펼쳐져 있으면 AutoCompleteBox가 목록에서 고르게 둔다). 안쪽 TextBox가 Enter를 먼저 가져가므로 내려가는 길(Tunnel)에서 받는다.
        // 한글 조합 중 Enter는 입력기가 가져가 여기 오지 않는다.
        _box.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key != Key.Enter || _box.IsDropDownOpen || e.KeyModifiers != KeyModifiers.None) return;
            e.Handled = true;
            DialogResult = DialogResult.OK;
        }, RoutingStrategies.Tunnel);
        Opened += (_, _) =>
        {
            // 안쪽 TextBox에 바로 포커스를 주고 글자를 모두 고른다. AutoCompleteBox에 먼저 주면 Avalonia가 입력기를 바깥 상자에 붙여
            // 한/영 전환·한글 조합이 안 된다(ImeRefresh가 되살리지만 처음부터 맞게).
            if (_box.GetVisualDescendants().OfType<TextBox>().FirstOrDefault() is { } tb) { tb.Focus(); tb.SelectAll(); }
            else _box.Focus();
        };
    }

    public string Value => _box.Text?.Trim() ?? "";

    /// <summary>입력을 받는다. 취소하거나 비었으면 null.</summary>
    public static string? Ask(Visual? owner, string title, string prompt, string value, IEnumerable<string>? suggestions = null)
    {
        var dlg = new InputDialog(title, prompt, value, suggestions);
        return dlg.ShowDialog(owner) == DialogResult.OK && dlg.Value.Length > 0 ? dlg.Value : null;
    }
}

/// <summary>기본 단축키 목록(도움말 메뉴).</summary>
public sealed class ShortcutHelpDialog : DialogBase
{
    public static readonly (string Group, string Key, string Action)[] Shortcuts =
    [
        (UiStrings.S_Dialogs_Shortcuts_7D7F9ACF6D, "Ctrl+N", UiStrings.S_Dialogs_Shortcuts_EFEB5D2162),
        (UiStrings.S_Dialogs_Shortcuts_7D7F9ACF6D, "Ctrl+O", UiStrings.S_Dialogs_Shortcuts_6760ED067E),
        (UiStrings.S_Dialogs_Shortcuts_7D7F9ACF6D, "Ctrl+Shift+O", UiStrings.S_Dialogs_Shortcuts_2B9CAB397B),
        (UiStrings.S_Dialogs_Shortcuts_7D7F9ACF6D, "Ctrl+Shift+U", UiStrings.S_Dialogs_Shortcuts_DB4E346999),
        (UiStrings.S_Dialogs_Shortcuts_7D7F9ACF6D, "Ctrl+S", UiStrings.S_Dialogs_Shortcuts_45F476C257),
        (UiStrings.S_Dialogs_Shortcuts_7D7F9ACF6D, "Ctrl+Shift+S", UiStrings.S_Dialogs_Shortcuts_8B17B51BE3),
        (UiStrings.S_Dialogs_Shortcuts_7D7F9ACF6D, "Ctrl+E", UiStrings.S_Dialogs_Shortcuts_0B183E4E8D),
        (UiStrings.S_Dialogs_Shortcuts_7D7F9ACF6D, "Ctrl+W", UiStrings.S_Dialogs_Shortcuts_8980D9A859),
        (UiStrings.S_Dialogs_Shortcuts_145FCAB3DD, "Ctrl+Z", UiStrings.S_Dialogs_Shortcuts_91284AEEDC),
        (UiStrings.S_Dialogs_Shortcuts_145FCAB3DD, "Ctrl+Y / Ctrl+Shift+Z", UiStrings.S_Dialogs_Shortcuts_E4A0BFBB0C),
        (UiStrings.S_Dialogs_Shortcuts_145FCAB3DD, "Ctrl+,", UiStrings.S_Dialogs_Shortcuts_1565A446F4),
        (UiStrings.S_Dialogs_Shortcuts_145FCAB3DD, "Ctrl+X / Ctrl+C / Ctrl+V", UiStrings.S_Dialogs_Shortcuts_F5FA573A5A),
        (UiStrings.S_Dialogs_Shortcuts_145FCAB3DD, Platform.IsMac ? "Delete / ⌫" : "Delete", UiStrings.S_Dialogs_Shortcuts_7E84FD5492),
        (UiStrings.S_Dialogs_Shortcuts_145FCAB3DD, "Ctrl+A / Ctrl+D", UiStrings.S_Dialogs_Shortcuts_5FC87736AC),
        (UiStrings.S_Dialogs_Shortcuts_145FCAB3DD, "Enter / Esc", UiStrings.S_Dialogs_Shortcuts_38B69F2A2F),
        (UiStrings.S_Dialogs_Shortcuts_145FCAB3DD, "Shift+H / Shift+V", UiStrings.S_Dialogs_Shortcuts_B672785A4E),
        (UiStrings.S_Dialogs_Shortcuts_145FCAB3DD, "Ctrl+R / Ctrl+Shift+R", UiStrings.S_Dialogs_Shortcuts_662DA22B3A),
        (UiStrings.S_Dialogs_Shortcuts_145FCAB3DD, "Ctrl+T", UiStrings.S_Dialogs_Shortcuts_E1937C2A7E),
        (UiStrings.S_Dialogs_Shortcuts_145FCAB3DD, UiStrings.S_Dialogs_Shortcuts_E1C05D9B32, UiStrings.S_Dialogs_Shortcuts_52A2CB03ED),
        (UiStrings.S_Dialogs_Shortcuts_145FCAB3DD, UiStrings.S_Dialogs_Shortcuts_277551CED2, UiStrings.S_Dialogs_Shortcuts_FAE04D0081),
        (UiStrings.S_Dialogs_Shortcuts_145FCAB3DD, UiStrings.S_Dialogs_Shortcuts_BD86C3C490, UiStrings.S_Dialogs_Shortcuts_E014D4B8B3),
        (UiStrings.S_Dialogs_Shortcuts_145FCAB3DD, "Ctrl+Alt+O", UiStrings.S_Dialogs_Shortcuts_669BA7D949),
        (UiStrings.S_Dialogs_Shortcuts_145FCAB3DD, "Ctrl+Alt+R", UiStrings.S_Dialogs_Shortcuts_5F294C19DF),
        (UiStrings.S_Dialogs_Shortcuts_145FCAB3DD, "Ctrl+Alt+C", UiStrings.S_Dialogs_Shortcuts_F869736C79),
        (UiStrings.S_Dialogs_Shortcuts_145FCAB3DD, "Alt+Shift+C", UiStrings.LayerTransform_Shortcut),
        (UiStrings.S_Dialogs_Shortcuts_A069FAB880, "Shift+Enter", UiStrings.S_Dialogs_Shortcuts_E5B5E47196),
        (UiStrings.S_Dialogs_Shortcuts_A069FAB880, ", / .", UiStrings.S_Dialogs_Shortcuts_864C7AA661),
        (UiStrings.S_Dialogs_Shortcuts_A069FAB880, "Home / End", UiStrings.S_Dialogs_Shortcuts_D49FC130EF),
        (UiStrings.S_Dialogs_Shortcuts_A069FAB880, "Alt+N / Alt+D", UiStrings.S_Dialogs_Shortcuts_1B6FD3C420),
        (UiStrings.S_Dialogs_Shortcuts_0DA3C79665, "Shift+N", UiStrings.S_Dialogs_Shortcuts_F141C62B2F),
        (UiStrings.S_Dialogs_Shortcuts_0DA3C79665, "Ctrl+Shift+N", UiStrings.S_Dialogs_Shortcuts_E485ABF61D),
        (UiStrings.S_Dialogs_Shortcuts_0DA3C79665, "Shift+P", UiStrings.S_Dialogs_Shortcuts_CD3EC97621),
        (UiStrings.S_Dialogs_Shortcuts_0DA3C79665, UiStrings.S_Dialogs_Shortcuts_C171BDC125, UiStrings.S_Dialogs_Shortcuts_B509609DFC),
        (UiStrings.S_Dialogs_Shortcuts_0DA3C79665, UiStrings.S_Dialogs_Shortcuts_1C35C1C5A5, UiStrings.S_Dialogs_Shortcuts_846D4758F6),
        (UiStrings.S_Dialogs_Shortcuts_5BC0EB1C9D, UiStrings.S_Dialogs_Shortcuts_1801ED1758, UiStrings.S_Dialogs_Shortcuts_57366E3F77),
        (UiStrings.S_Dialogs_Shortcuts_5BC0EB1C9D, UiStrings.S_Dialogs_Shortcuts_D9CD891666, UiStrings.S_Dialogs_Shortcuts_7CE7A346C0),
        (UiStrings.S_Dialogs_Shortcuts_5BC0EB1C9D, UiStrings.S_Dialogs_Shortcuts_1D4D69FEBB, UiStrings.S_Dialogs_Shortcuts_76C0AB65F2),
        (UiStrings.S_Dialogs_Shortcuts_5BC0EB1C9D, UiStrings.S_Dialogs_Shortcuts_744D097883, UiStrings.S_Dialogs_Shortcuts_778F677E82),
        (UiStrings.S_Dialogs_Shortcuts_5BC0EB1C9D, "Ctrl+C / Ctrl+X / Ctrl+V", UiStrings.S_Dialogs_Shortcuts_DD21ABD0E2),
        (UiStrings.S_Dialogs_Shortcuts_5BC0EB1C9D, UiStrings.S_Dialogs_Shortcuts_551C1C1477, UiStrings.S_Dialogs_Shortcuts_4433121F4C),
        (UiStrings.S_Dialogs_Shortcuts_5BC0EB1C9D, UiStrings.Shortcuts_NextLayerRowButtons, UiStrings.Shortcuts_NextLayerRowActions),
        (UiStrings.S_Dialogs_Shortcuts_5BC0EB1C9D, UiStrings.S_Dialogs_Shortcuts_6FA30CF6A4, UiStrings.S_Dialogs_Shortcuts_3DBB46587D),
        (UiStrings.S_Dialogs_Shortcuts_BF8A231C98, UiStrings.S_Dialogs_Shortcuts_BA96D2C3EB, UiStrings.S_Dialogs_Shortcuts_699BE4B36E),
        (UiStrings.S_Dialogs_Shortcuts_BF8A231C98, UiStrings.S_Dialogs_Shortcuts_6AF34AD7B6, UiStrings.S_Dialogs_Shortcuts_1C2B1A1E5E),
        (UiStrings.S_Dialogs_Shortcuts_A069FAB880, UiStrings.S_Dialogs_Shortcuts_89EBA10751, UiStrings.S_Dialogs_Shortcuts_F50A780EEA),
        (UiStrings.S_Dialogs_Shortcuts_6657ADE48E, "B", UiStrings.S_Dialogs_Shortcuts_8DDFCADA9D),
        (UiStrings.S_Dialogs_Shortcuts_6657ADE48E, "E", UiStrings.S_Dialogs_Shortcuts_25E99AD68A),
        (UiStrings.S_Dialogs_Shortcuts_6657ADE48E, "G", UiStrings.S_Dialogs_Shortcuts_946C7D8FC7),
        (UiStrings.S_Dialogs_Shortcuts_6657ADE48E, "F", UiStrings.S_Dialogs_Shortcuts_0432F72DFF),
        (UiStrings.S_Dialogs_Shortcuts_6657ADE48E, UiStrings.S_Dialogs_Shortcuts_38E4E2F3CE, UiStrings.S_Dialogs_Shortcuts_F8F7C54D54),
        (UiStrings.S_Dialogs_Shortcuts_6657ADE48E, "L", UiStrings.S_Dialogs_Shortcuts_63ADB1FB8F),
        (UiStrings.S_Dialogs_Shortcuts_6657ADE48E, "R", UiStrings.S_Dialogs_Shortcuts_DAEB4ED541),
        (UiStrings.S_Dialogs_Shortcuts_6657ADE48E, "T", UiStrings.Shortcuts_TextTool),
        (UiStrings.S_Dialogs_Shortcuts_6657ADE48E, "U", UiStrings.S_Dialogs_Shortcuts_094D63C9FA),
        (UiStrings.S_Dialogs_Shortcuts_6657ADE48E, "M", UiStrings.S_Dialogs_Shortcuts_7E24CFF354),
        (UiStrings.S_Dialogs_Shortcuts_6657ADE48E, "Q", UiStrings.S_Dialogs_Shortcuts_2C42C899BE),
        (UiStrings.S_Dialogs_Shortcuts_6657ADE48E, "W", UiStrings.S_Dialogs_Shortcuts_EDD59A4672),
        (UiStrings.S_Dialogs_Shortcuts_6657ADE48E, UiStrings.S_Dialogs_Shortcuts_FCF789E683, UiStrings.S_Dialogs_Shortcuts_90C65F584D),
        (UiStrings.S_Dialogs_Shortcuts_6657ADE48E, UiStrings.S_Dialogs_Shortcuts_50CAA43D24, UiStrings.S_Dialogs_Shortcuts_4A05EA78E2),
        (UiStrings.S_Dialogs_Shortcuts_6657ADE48E, "D", UiStrings.S_Dialogs_Shortcuts_BFE4A309E1),
        (UiStrings.S_Dialogs_Shortcuts_6657ADE48E, "C", UiStrings.S_Dialogs_Shortcuts_F2DB2601F2),
        (UiStrings.S_Dialogs_Shortcuts_6657ADE48E, "K", UiStrings.S_Dialogs_Shortcuts_F892032BCA),
        (UiStrings.S_Dialogs_Shortcuts_6657ADE48E, "[ / ]", UiStrings.S_Dialogs_Shortcuts_A2ACEFDBE7),
        (UiStrings.S_Dialogs_Shortcuts_6657ADE48E, "P", UiStrings.S_Dialogs_Shortcuts_113C7D14A1),
        (UiStrings.S_Dialogs_Shortcuts_6657ADE48E, "X", UiStrings.S_Dialogs_Shortcuts_6759557E42),
        (UiStrings.S_Dialogs_Shortcuts_6657ADE48E, "Shift+X / Shift+Y", UiStrings.S_Dialogs_Shortcuts_0963C5F4ED),
        (UiStrings.S_Dialogs_Shortcuts_6657ADE48E, UiStrings.S_Dialogs_Shortcuts_8E216B788D, UiStrings.S_Dialogs_Shortcuts_1F0C6D3C83),
        (UiStrings.S_Dialogs_Shortcuts_CBA6A95A08, UiStrings.S_Dialogs_Shortcuts_6DB7F163BF, UiStrings.S_Dialogs_Shortcuts_45DD7D9C62),
        (UiStrings.S_Dialogs_Shortcuts_6657ADE48E, UiStrings.S_Dialogs_Shortcuts_FEE4BB43A7, UiStrings.S_Dialogs_Shortcuts_9A0AAD2E25),
        (UiStrings.S_Dialogs_Shortcuts_CBA6A95A08, UiStrings.S_Dialogs_Shortcuts_033B73C2A4, UiStrings.S_Dialogs_Shortcuts_D663A4CCA6),
        (UiStrings.S_Dialogs_Shortcuts_CBA6A95A08, UiStrings.S_Dialogs_Shortcuts_D1CD5B98A5, UiStrings.S_Dialogs_Shortcuts_30B9A84541),
        (UiStrings.S_Dialogs_Shortcuts_CBA6A95A08, "Ctrl+0 / Ctrl+1", UiStrings.S_Dialogs_Shortcuts_5DB5D4EBD4),
        (UiStrings.S_Dialogs_Shortcuts_CBA6A95A08, "Ctrl+= / Ctrl+-", UiStrings.S_Dialogs_Shortcuts_48AD2BB98E),
        (UiStrings.S_Dialogs_Shortcuts_CBA6A95A08, "Ctrl+G / Ctrl+Shift+G", UiStrings.S_Dialogs_Shortcuts_BC827F884D),
        (UiStrings.S_Dialogs_Shortcuts_CBA6A95A08, "Ctrl+Shift+T", UiStrings.S_Dialogs_Shortcuts_42916C914B),
        (UiStrings.S_Dialogs_Shortcuts_CBA6A95A08, "Ctrl+J", UiStrings.S_Dialogs_Shortcuts_821AC00B5A),
        (UiStrings.S_Dialogs_Shortcuts_CBA6A95A08, "F8", UiStrings.S_Dialogs_Shortcuts_BC85BDFD60),
        (UiStrings.S_Dialogs_Shortcuts_249FBBC3DD, "F5", UiStrings.S_Dialogs_Shortcuts_39DA072B09),
        ("AI", "Ctrl+L", UiStrings.S_Dialogs_Shortcuts_D8744C6D64),
        (UiStrings.S_Dialogs_Shortcuts_8FC1214E44, "F1", UiStrings.Help_SelectTarget),
        (UiStrings.S_Dialogs_Shortcuts_3577B85684, UiStrings.S_Dialogs_Shortcuts_F0B0D29737, UiStrings.S_Dialogs_Shortcuts_C65D718314),
    ];

    public ShortcutHelpDialog() : base(UiStrings.S_Dialogs_ShortcutHelpDialog_40F6EB91B0)
    {
        // 대상 도움말(F1): 창 = "단축키 바꾸기"의 단축키 목록 그림이 있는 소제목, 표의 줄 = 그 묶음의 단축키 쪽(줄 전체를 두름 — 글자는 누르기를 통과시킴)
        this.HelpAt("shortcuts-customize", anchor: "Checking changed keys");
        CloseOnly();
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("70,200,270") };
        int row = 0;
        void AddRow(string a, string b, string c, bool bold, IBrush? back, HelpTarget? help)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var bg = new Border { Background = back ?? Brushes.Transparent };
            if (help is { } h) bg.HelpAt(h.PageId, h.Shot, h.Anchor);
            Grid.SetRow(bg, row);
            Grid.SetColumnSpan(bg, 3);
            grid.Children.Add(bg);
            string[] texts = [a, b, c];
            for (int col = 0; col < 3; col++)
            {
                var t = Ui.Label(texts[col], bold);
                t.Margin = new Thickness(4, 2);
                t.TextWrapping = TextWrapping.Wrap;
                t.IsHitTestVisible = false;
                Grid.SetRow(t, row);
                Grid.SetColumn(t, col);
                grid.Children.Add(t);
            }
            row++;
        }
        Body.Children.Add(Ui.Label(UiStrings.S_Dialogs_ShortcutHelpDialog_66FDB77042));
        AddRow(UiStrings.S_Dialogs_ShortcutHelpDialog_12C51EAE62, UiStrings.S_Dialogs_ShortcutHelpDialog_378916AAF8, UiStrings.S_Dialogs_ShortcutHelpDialog_DF90340663, true, AppTheme.PanelBrush, null);
        foreach (var (group, key, action) in Shortcuts)
            AddRow(group, Ui.Shortcut(key), Ui.Shortcut(action), false, null, HelpFor(group, key));
        Body.Children.Add(new ScrollViewer
        {
            Content = grid,
            Width = 560,
            Height = 520,
            Background = AppTheme.InputBrush,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        });
    }

    /// <summary>단축키 목록 한 줄(묶음 <paramref name="group"/>, 키 <paramref name="key"/>)을 설명하는 "단축키" 장의 쪽.</summary>
    private static HelpTarget HelpFor(string group, string key)
    {
        if (group == UiStrings.S_Dialogs_Shortcuts_7D7F9ACF6D) return new("shortcuts-file");
        // 편집 묶음 가운데 뒤집기·회전·변형·외곽선·색 바꾸기·크기·환경 설정은 "변형과 이미지" 쪽에 있다.
        if (group == UiStrings.S_Dialogs_Shortcuts_145FCAB3DD)
            return new(key is "Shift+H / Shift+V" or "Ctrl+R / Ctrl+Shift+R" or "Ctrl+T" or "Ctrl+Alt+O" or "Ctrl+Alt+R" or "Ctrl+Alt+C" or "Alt+Shift+C" or "Ctrl+,"
                ? "shortcuts-transform" : "shortcuts-edit");
        if (group == UiStrings.S_Dialogs_Shortcuts_6657ADE48E) return new("shortcuts-tools");
        if (group == UiStrings.S_Dialogs_Shortcuts_CBA6A95A08) return new("shortcuts-view");
        if (group == UiStrings.S_Dialogs_Shortcuts_249FBBC3DD) return new("shortcuts-view", Anchor: "Movement test");
        if (group == UiStrings.S_Dialogs_Shortcuts_3577B85684) return new("tools-basics", Anchor: "Mouse buttons");
        if (group == "AI" || group == UiStrings.S_Dialogs_Shortcuts_8FC1214E44) return new("shortcuts-ai-help");
        // 프레임·레이어·타임라인·부위
        return new("shortcuts-timeline");
    }
}

/// <summary>
/// 레이어 블렌드·불투명도: 블렌드 모드, 불투명도(게이지 + 숫자 칸 — 단위는 퍼센트(0~100%)와 0~255 중에서 고르고, 고른 단위는 앱을 끝낼 때까지 기억),
/// 아래 레이어에 클리핑, 마스크 레이어로 쓰기. 값이 바뀔 때마다 <c>changed</c>로 알려 캔버스에 바로 보이게 한다(확인·취소는 부른 쪽이 처리).
/// 불투명도는 늘 0~255로 담고, 퍼센트는 보일 때만 바꿔 쓴다.
/// </summary>
public sealed class LayerBlendDialog : DialogBase
{
    private static bool s_percent = true;
    private readonly Slider _slider;
    private readonly NumericUpDown _number;
    private readonly ComboBox _mode;
    private readonly CheckBox _clip, _mask;
    private readonly TextBlock _maskNote;
    private readonly Action<LayerBlending> _changed;
    private bool _syncing;

    public LayerBlendDialog(LayerBlending initial, Action<LayerBlending> changed) : base(UiStrings.Blend_DialogTitle)
    {
        _changed = changed;
        Opacity255 = initial.Opacity;
        _mode = Ui.Combo(170, [.. LayerBlendUi.Modes.Select(LayerBlendUi.NameOf)]);
        _mode.SelectedIndex = Array.IndexOf(LayerBlendUi.Modes, initial.Mode);
        _mode.SelectionChanged += (_, _) => Notify();
        Body.Children.Add(Ui.Group(UiStrings.Blend_GroupBlend, Ui.Row(Ui.Label(UiStrings.Blend_ModeLabel), _mode, Ui.InfoBadge(UiStrings.Blend_ModeInfo))));

        _slider = new Slider { Width = 220, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(3, 0), IsSnapToTickEnabled = true, TickFrequency = 1 };
        _number = Ui.Num(0, 255, 0, 72);
        var unit = new TabStrip(TabStripKind.Segmented, "%", "0~255") { Focusable = false, IsTabStop = false, Margin = new Thickness(3, 0) };
        unit.SetTip(0, UiStrings.LayerOpacity_PercentTip).SetTip(1, UiStrings.LayerOpacity_ByteTip);
        unit.SelectedIndex = s_percent ? 0 : 1;
        unit.SelectionChanged += (_, _) =>
        {
            if (unit.SelectedIndex < 0) return;
            s_percent = unit.SelectedIndex == 0;
            ShowUnit();
        };
        _slider.ValueChanged += (_, _) => FromShown(_slider.Value);
        _number.ValueChanged += (_, _) => FromShown((double)_number.NumValue());
        var presets = Ui.Row();
        foreach (int percent in new[] { 100, 75, 50, 25 })
            presets.Children.Add(Ui.Button($"{percent}%", (_, _) => { Opacity255 = (byte)Math.Round(percent * 255 / 100.0); ShowValue(); Notify(); }));
        Body.Children.Add(Ui.Group(UiStrings.LayerOpacity_Label, Ui.Stack(Ui.Row(_slider, _number, unit), presets)));

        _clip = Ui.Check(UiStrings.Blend_MenuClip, initial.Clip);
        _mask = Ui.Check(UiStrings.Blend_MaskCheck, initial.Mask);
        _maskNote = new TextBlock
        {
            Text = UiStrings.Blend_MaskUnused, Foreground = AppTheme.DimTextBrush, TextWrapping = TextWrapping.Wrap, MaxWidth = 380, Margin = new Thickness(3, 2),
        };
        _clip.IsCheckedChanged += (_, _) => Notify();
        _mask.IsCheckedChanged += (_, _) =>
        {
            ShowMaskState();
            Notify();
        };
        Body.Children.Add(Ui.Group(UiStrings.Blend_GroupClipMask, Ui.Stack(
            Ui.Row(_clip, Ui.InfoBadge(UiStrings.Blend_ClipInfo)), Ui.Row(_mask, Ui.InfoBadge(UiStrings.Blend_MaskInfo)), _maskNote)));
        ShowMaskState();
        ShowUnit();
        Opened += (_, _) => _slider.Focus();
    }

    /// <summary>고른 불투명도(0~255).</summary>
    private byte Opacity255 { get; set; }

    /// <summary>지금 고른 값 한 벌.</summary>
    public LayerBlending Chosen
        => new(_mode.SelectedIndex >= 0 ? LayerBlendUi.Modes[_mode.SelectedIndex] : LayerBlendMode.Normal, _clip.On(), _mask.On(), Opacity255);

    private void Notify() => _changed(Chosen);

    /// <summary>마스크 레이어는 블렌드 모드·클리핑을 쓰지 않는다: 그 칸을 끄고 까닭을 보인다.</summary>
    private void ShowMaskState()
    {
        bool mask = _mask.On();
        _mode.IsEnabled = !mask;
        _clip.IsEnabled = !mask;
        _maskNote.IsVisible = mask;
    }

    /// <summary>단위를 바꿈: 게이지·숫자 칸의 범위를 그 단위로.</summary>
    private void ShowUnit()
    {
        _syncing = true;
        int max = s_percent ? 100 : 255;
        _slider.Maximum = max;
        _number.Maximum = max;
        _syncing = false;
        ShowValue();
    }

    private void ShowValue()
    {
        _syncing = true;
        double shown = s_percent ? Math.Round(Opacity255 * 100 / 255.0) : Opacity255;
        _slider.Value = shown;
        _number.Value = (decimal)shown;
        _syncing = false;
    }

    /// <summary>게이지나 숫자 칸에서 바꾼 값(지금 단위)을 0~255로 담고 다른 쪽에도 보인다.</summary>
    private void FromShown(double shown)
    {
        if (_syncing) return;
        Opacity255 = (byte)Math.Clamp(Math.Round(s_percent ? shown * 255 / 100.0 : shown), 0, 255);
        ShowValue();
        Notify();
    }
}
