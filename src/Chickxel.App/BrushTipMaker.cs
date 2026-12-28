using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Chickxel.App.Localization;
using Chickxel.Core.Assets;
using Chickxel.Core.Edit;
using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>
/// 기능 제작의 "붓 모양" 쪽: 브러시 모양(커스텀 도장 — <see cref="BrushTip"/>)을 칸마다 그리거나 AI 칸(<see cref="Ai.ToolAiPanel.ForTipMaker"/>)에 부탁해 만든다.
/// 왼쪽 = 받은·만든 모양 목록(고르면 그 모양을 고쳐 씀 — 받은 모양은 저장하면 내 모양으로 새로), 가운데 = 그리기 칸(왼쪽 단추 칠하기, 오른쪽 단추 지우기,
/// 진하기 = 칠하는 칸의 불투명도), 오른쪽 = 획 미리보기와 저장·연필에 쓰기·올리기. AI는 <c>get_brush_tip_maker</c>·<c>set_brush_tip_maker</c>로 이 칸만 읽고 바꾼다.
/// </summary>
internal sealed class BrushTipMakerView : UserControl
{
    private const double AiPanelWidth = 380;
    private const int DefaultSide = 16;

    private readonly EditorContext _ctx;
    private readonly Func<Window> _owner;
    private readonly Func<MainForm?> _main;
    private readonly TipEditCanvas _canvas;
    private readonly SizeField _size;
    private readonly NumericUpDown _strength;
    private readonly TextBox _name;
    private readonly ListBox _list = new() { MinHeight = 120 };
    private readonly ToolOptionsPanel.StampView _stroke = new() { Width = 288, Height = 144, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly ToolOptionsPanel.StampView _actual = new() { Width = 64, Height = 64, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, MaxWidth = 280, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize };
    private readonly TextBlock _actualSize;
    private readonly PublishNudge _nudge;
    private readonly Button _undo;
    private readonly SlidePanel _aiHost = new() { PanelWidth = AiPanelWidth, Padding = new Thickness(8, 0, 0, 0) };
    private Ai.ToolAiPanel? _aiPanel;
    private bool _aiLoading, _shutDown, _updating;
    private readonly List<PixelImage> _history = [];

    /// <summary>지금 그리는 그림(투명한 둘레 포함 — 저장할 때 잘라 냄).</summary>
    internal PixelImage Image { get; private set; } = new(DefaultSide, DefaultSide);

    /// <summary>고치는 내 모양 에셋 ID(새 모양·받은 모양이면 null — 저장하면 새로 생김).</summary>
    internal string? AssetId { get; private set; }

    /// <summary>지금 이름 칸.</summary>
    internal string TipName => _name.Text?.Trim() ?? "";

    /// <summary>마지막 저장 뒤 바뀐 것이 있는지.</summary>
    internal bool Dirty { get; private set; }

    /// <summary>AI 칸 단추(따로 뜬 창일 때만 보임 — 본 창 탭 안에서는 위 막대 AI 단추가 엶).</summary>
    internal ToggleButton AiToggle { get; }
    /// <summary>올리기 단추(메뉴 줄 갤러리 단추가 대신 누름).</summary>
    internal Button PublishButton { get; }

    /// <summary>AI 칸이 열리고 닫힐 때(위 막대 AI 단추 색).</summary>
    internal event Action? AiChanged;

    public BrushTipMakerView(EditorContext ctx, Func<Window> owner, Func<MainForm?> main)
    {
        _ctx = ctx;
        _owner = owner;
        _main = main;
        _canvas = new TipEditCanvas(this);

        // ── 왼쪽: 모양 목록
        _list.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<AssetEntry>((e, _) => e is null ? null : Ui.Row(
            new ToolOptionsPanel.StampView { Image = e.BrushTip!.Image, Width = 20, Height = 20 },
            new TextBlock { Text = e.DisplayName, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }));
        _list.SelectionChanged += (_, _) =>
        {
            if (!_updating && _list.SelectedItem is AssetEntry entry) OpenEntry(entry);
        };
        AssetMenu.Attach<AssetEntry>(_list, TipMenu);
        AppAssets.WarmLatest();
        var newTip = Ui.ActionButton(VectorIcon.Plus, UiStrings.TipMaker_New, (_, _) => NewTip()).Tip(UiStrings.TipMaker_NewTip);
        var fromCel = Ui.Button(VectorIcon.Image, UiStrings.TipMaker_FromCel, (_, _) => FromCel()).Tip(UiStrings.TipMaker_FromCelTip);
        var manage = Ui.Button(VectorIcon.Package, UiStrings.BrushTip_Manage, (_, _) => AssetManagerWindow.OpenBrushes(_owner(), null)).Tip(UiStrings.BrushTip_ManageTip);
        var listButtons = new WrapPanel { Orientation = Orientation.Horizontal, Children = { newTip, fromCel, manage } };
        var listPanel = new DockPanel();
        DockPanel.SetDock(listButtons, Dock.Bottom);
        listPanel.Children.Add(listButtons);
        listPanel.Children.Add(_list);
        var left = FillGroup(UiStrings.TipMaker_ListTitle, listPanel);
        left.Width = 230;

        // ── 가운데: 그리기 칸과 크기·진하기·되돌리기
        _size = new SizeField(1, BrushTip.MaxSide, DefaultSide, DefaultSide, link: false);
        _size.Changed += (_, _) => Resize(_size.Size);
        _strength = Ui.Num(1, 100, 100, 64).Presets(10, 25, 33, 50, 66, 75, 100).Unit("%").Tip(UiStrings.TipMaker_StrengthTip);
        _undo = Ui.ActionButton(VectorIcon.Undo2, UiStrings.TipMaker_Undo, (_, _) => Undo()).Tip(UiStrings.TipMaker_UndoTip);
        var clear = Ui.Button(VectorIcon.Eraser, UiStrings.TipMaker_Clear, (_, _) =>
        {
            Remember();
            SetImage(new PixelImage(Image.Width, Image.Height));
        });
        // 불투명도: 게이지(누르기·끌기·휠) + 숫자 칸 + 자주 쓰는 값 단추. 칸에 초점이 있을 때 숫자 키 1~9·0 = 10~90·100%.
        var gauge = new OpacityGauge(_strength).Tip(UiStrings.TipMaker_StrengthGaugeTip);
        var quick = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        foreach (int percent in (int[])[10, 25, 50, 75, 100])
        {
            var b = Ui.Button(percent + "%", (_, _) => _strength.Value = percent);
            b.Padding = new Thickness(5, 1);
            b.MinWidth = 0;
            quick.Children.Add(b);
        }
        var tools = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { Ui.Label(UiStrings.TipMaker_Size), _size, _undo, clear, Ui.InfoBadge(UiStrings.TipMaker_DrawInfo) },
        };
        var opacity = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { Ui.Label(UiStrings.TipMaker_Strength), gauge, _strength, quick },
        };
        foreach (var c in tools.Children.Concat(opacity.Children)) c.VerticalAlignment = VerticalAlignment.Center;
        var bottom = new StackPanel { Spacing = 4, Children = { opacity, tools } };
        var drawPanel = new DockPanel();
        DockPanel.SetDock(bottom, Dock.Bottom);
        drawPanel.Children.Add(bottom);
        drawPanel.Children.Add(_canvas);
        var center = FillGroup(UiStrings.TipMaker_DrawTitle, drawPanel);
        center.Margin = new Thickness(8, 0);

        // ── 오른쪽: 미리보기, 저장
        _actualSize = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize };
        var preview = Ui.Group(UiStrings.TipMaker_PreviewTitle, Ui.Stack(_stroke, Ui.Row(_actual, _actualSize)));
        _name = new TextBox { Width = 200, Watermark = UiStrings.TipMaker_NameWatermark };
        // TextChanged는 다음 차례에 오므로(_updating으로 못 거름) 넣어 둔 이름과 다를 때만 고침으로 본다
        _name.TextChanged += (_, _) => { if (_name.Text != _loadedName) Dirty = true; };
        var save = Ui.Button(VectorIcon.Save, UiStrings.TipMaker_Save, (_, _) => Save()).Tip(UiStrings.TipMaker_SaveTip);
        var usePencil = Ui.Button(VectorIcon.Pencil, UiStrings.TipMaker_UsePencil, (_, _) => UseOnPencil()).Tip(UiStrings.TipMaker_UsePencilTip);
        var publish = PublishButton = Ui.ActionButton(VectorIcon.Globe, UiStrings.TipMaker_Publish, async (_, _) => await PublishAsync()).Tip(UiStrings.TipMaker_PublishTip);
        _nudge = new PublishNudge(publish, UiStrings.TipMaker_PublishTip);
        var saveBox = Ui.Group(UiStrings.TipMaker_SaveTitle, Ui.Stack(Ui.Row(Ui.Label(UiStrings.TipMaker_Name), _name),
            new WrapPanel { Orientation = Orientation.Horizontal, Children = { save, usePencil, publish } }, _status));
        var right = new StackPanel { Width = 310, Spacing = 8, Children = { preview, saveBox } };

        AiToggle = new ToggleButton { Content = Ui.IconLabel(VectorIcon.Bot, UiStrings.EffectMakerAi_Button), Padding = new Thickness(8, 1), HorizontalAlignment = HorizontalAlignment.Right }
            .Tip(UiStrings.TipMakerAi_ButtonTip);
        AiToggle.IsCheckedChanged += (_, _) =>
        {
            ShowAiPanel(AiToggle.On());
            AiChanged?.Invoke();
        };
        AiPanelMemory.Track(AiToggle, AiPanelMemory.TipMaker);
        right.Children.Insert(0, AiToggle);

        var columns = new DockPanel();
        DockPanel.SetDock(left, Dock.Left);
        DockPanel.SetDock(_aiHost, Dock.Right);
        DockPanel.SetDock(right, Dock.Right);
        columns.Children.AddRange([left, _aiHost, right, center]);
        Content = new Border { Padding = new Thickness(10), Child = columns };
        this.HelpAt("screen-brush-tip-maker");
        Focusable = true;
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Z && e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Source is not TextBox)
            {
                e.Handled = true;
                Undo();
            }
            else if (e.KeyModifiers == KeyModifiers.None && e.Source is not TextBox && DigitOf(e.Key) is { } digit)
            {
                e.Handled = true;
                _strength.Value = digit == 0 ? 100 : digit * 10;
            }
        };

        AppAssets.Changed += OnAssetsChanged;
        RefreshList();
        Updated();
    }

    /// <summary>숫자 키(위 줄·숫자 패드)의 숫자(아니면 null).</summary>
    private static int? DigitOf(Key key) => key switch
    {
        >= Key.D0 and <= Key.D9 => key - Key.D0,
        >= Key.NumPad0 and <= Key.NumPad9 => key - Key.NumPad0,
        _ => null,
    };

    /// <summary>묶음 상자(<see cref="Ui.Group"/>)인데 내용이 남은 높이를 다 채운다(목록·그리기 칸 — 기능 제작의 다른 쪽들도 씀).</summary>
    internal static GroupBox FillGroup(string title, Control content)
    {
        var group = Ui.Group(title, new Panel());
        var stack = (StackPanel)group.Child!;
        var header = stack.Children[0];
        stack.Children.Clear();
        var fill = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        fill.Children.Add(header);
        fill.Children.Add(content);
        group.Child = fill;
        return group;
    }

    private void OnAssetsChanged() => Dispatcher.UIThread.Post(() => { if (!_shutDown) RefreshList(); });

    /// <summary>모양 목록을 다시 채운다(지금 고치는 내 모양을 고른 채로).</summary>
    private void RefreshList()
    {
        _updating = true;
        try
        {
            var tips = AppAssets.Catalog.BrushTips.Where(e => e.BrushTip is not null).ToList();
            _list.ItemsSource = tips;
            _list.SelectedItem = AssetId is { } id ? tips.FirstOrDefault(e => e.Id == id) : null;
        }
        finally { _updating = false; }
    }

    /// <summary>목록의 모양을 연다: 내 모양이면 그 자리를 고치고, 받은 모양이면 고쳐 저장할 때 내 모양으로 새로 만든다.</summary>
    private void OpenEntry(AssetEntry entry)
    {
        Remember();
        AssetId = AppAssets.Catalog.IsReceivedAsIs(entry, AppAssets.MyHandle) || AssetCatalog.IsReceived(entry, AppAssets.MyHandle) ? null : entry.Id;
        SetName(AssetId is null ? UiStrings.FormatTipMaker_CopyName(name: entry.DisplayName) : entry.DisplayName);
        SetImage(entry.BrushTip!.Image.Clone(), dirty: false);
        ShowStatus(AssetId is null ? UiStrings.TipMaker_ReceivedNote : "");
    }

    /// <summary>
    /// 목록 줄의 오른쪽 버튼 메뉴: 연필에 쓰기, 내 모양은 올리기, 받은 모양은 내 에셋으로 복사·(상점에서 온 것이면) 최신 버전으로 업데이트, 그리고 에셋 관리자에서 보기·삭제.
    /// 고치던 내 모양을 지우면 새 모양으로 시작한다.
    /// </summary>
    private List<object> TipMenu(AssetEntry entry)
    {
        bool mine = AppAssets.IsMine(entry);
        var items = new List<object>
        {
            AssetMenu.Item(VectorIcon.MousePointerClick, UiStrings.TipMaker_UsePencil, () =>
            {
                _ctx.PencilTip = entry.BrushTip;
                ShowStatus(UiStrings.TipMaker_UsedOnPencil);
            }),
        };
        if (mine) items.Add(AssetMenu.Item(VectorIcon.Globe, UiStrings.Assets_Publish, async () => await AssetPublishDialog.RunAsync(_owner(), entry.Id)));
        else
        {
            items.Add(AssetMenu.Item(VectorIcon.Copy, UiStrings.Assets_CopyToPersonal, () => AppAssets.CopyAsMine(_owner(), entry)));
            if (AssetMenu.Update(_owner, entry, ShowStatus) is { } update) items.Add(update);
        }
        items.Add(new Separator());
        items.Add(AssetMenu.Item(VectorIcon.Package, UiStrings.EffectPreset_ShowInManager, () => AssetManagerWindow.OpenBrushes(_owner(), entry.Id)));
        items.Add(AssetMenu.Item(VectorIcon.Trash, UiStrings.Assets_Delete, () =>
        {
            if (AssetMenu.Delete(_owner(), entry) && AssetId == entry.Id) NewTip();
        }));
        return items;
    }

    private void NewTip()
    {
        Remember();
        AssetId = null;
        SetName(UiStrings.FormatBrushTip_NewName(number: AppAssets.Catalog.BrushTips.Count + 1));
        SetImage(new PixelImage(DefaultSide, DefaultSide), dirty: false);
        _list.SelectedItem = null;
        ShowStatus("");
    }

    /// <summary>열린 그림의 지금 셀(선택 영역이 있으면 그 안)을 가져온다 — 둘레를 잘라 한 변 64px까지.</summary>
    private void FromCel()
    {
        var source = _ctx.EditImage is null ? null : _ctx.Selection.HasSelection ? _ctx.Selection.Copy(_ctx.EditImageOrEmpty) : _ctx.EditImage;
        if (source is null || BrushTip.FromImage(source) is not { } tip)
        {
            ShowStatus(UiStrings.ShapePen_EmptyContent);
            return;
        }
        Remember();
        SetImage(tip.Image.Clone());
    }

    /// <summary>마지막으로 칸에 넣은 이름(<see cref="SetName"/>) — 이와 다를 때만 이름을 고친 것으로 본다.</summary>
    private string _loadedName = "";

    private void SetName(string name)
    {
        _loadedName = name;
        _updating = true;
        _name.Text = name;
        _updating = false;
    }

    /// <summary>바꾸기 전 그림을 되돌리기 목록에 넣는다.</summary>
    internal void Remember()
    {
        _history.Add(Image.Clone());
        if (_history.Count > 100) _history.RemoveAt(0);
        _undo.IsEnabled = true;
    }

    private void Undo()
    {
        if (_history.Count == 0) return;
        var previous = _history[^1];
        _history.RemoveAt(_history.Count - 1);
        SetImage(previous);
        _undo.IsEnabled = _history.Count > 0;
    }

    /// <summary>그림 크기를 바꾼다(왼쪽 위를 기준으로 남는 칸은 버리고 늘어난 칸은 투명).</summary>
    private void Resize(PixelSize size)
    {
        if (_updating || size.Width == Image.Width && size.Height == Image.Height) return;
        Remember();
        var image = new PixelImage(size.Width, size.Height);
        for (int y = 0; y < Math.Min(size.Height, Image.Height); y++)
            for (int x = 0; x < Math.Min(size.Width, Image.Width); x++)
                image.Pixels[y * size.Width + x] = Image.Pixels[y * Image.Width + x];
        SetImage(image);
    }

    /// <summary>그림을 바꾸고 칸·크기·미리보기를 맞춘다.</summary>
    internal void SetImage(PixelImage image, bool dirty = true)
    {
        Image = image;
        if (dirty) Dirty = true;
        else Dirty = false;
        _updating = true;
        _size.Size = new PixelSize(image.Width, image.Height);
        _updating = false;
        Updated();
    }

    /// <summary>AI가 쓴 그림과 이름(<c>set_brush_tip_maker</c>): 되돌리기 한 번으로 돌아간다.</summary>
    internal void SetFromAi(PixelImage image, string? name)
    {
        Remember();
        if (name is { Length: > 0 }) SetName(name);
        SetImage(image);
    }

    /// <summary>칸을 그린 뒤(한 획이 끝나면): 미리보기를 새로 그린다.</summary>
    internal void Updated()
    {
        _canvas.InvalidateVisual();
        _undo.IsEnabled = _history.Count > 0;
        var tip = BrushTip.FromImage(Image);
        _stroke.Image = tip is null ? null : BrushPreview.TipCard(tip, 144, 72);
        _actual.Image = tip?.Image;
        _actualSize.Text = tip is null ? UiStrings.TipMaker_ActualSize : UiStrings.FormatTipMaker_ActualSizeOf(width: tip.Image.Width, height: tip.Image.Height);
        _stroke.InvalidateVisual();
        _actual.InvalidateVisual();
    }

    /// <summary>칠할 때 쓰는 불투명도(진하기 %).</summary>
    internal byte PaintAlpha => (byte)Math.Round(_strength.NumValue() * 255 / 100);

    /// <summary>지금 그림의 모양(다 투명하면 null).</summary>
    internal BrushTip? CurrentTip => BrushTip.FromImage(Image);

    private void ShowStatus(string text) => _status.Text = text;

    /// <summary>내 모양으로 저장한다(고치던 내 모양이면 그 자리). 다 투명하거나 이름이 틀리면 알리고 멈춤. 저장하면 true.</summary>
    private bool Save()
    {
        if (CurrentTip is not { } tip)
        {
            ShowStatus(UiStrings.ShapePen_EmptyContent);
            return false;
        }
        string name = TipName.Length > 0 ? TipName : UiStrings.FormatBrushTip_NewName(number: AppAssets.Catalog.BrushTips.Count + 1);
        bool first = AssetId is null;
        AssetEntry? saved = null;
        if (!AppAssets.Try(_owner(), () => saved = AppAssets.Store.SaveBrushTip(AssetId, name, tip), UiStrings.Assets_ActionError) || saved is null) return false;
        AssetId = saved.Id;
        SetName(name);
        Dirty = false;
        RefreshList();
        ShowStatus(UiStrings.FormatTipMaker_Saved(name: name));
        if (first) _nudge.Saved(saved.Id, published: saved.Store is not null);
        return true;
    }

    /// <summary>연필 쪽 브러시의 커스텀 모양으로 넣는다(저장하지 않아도 됨).</summary>
    private void UseOnPencil()
    {
        if (CurrentTip is not { } tip)
        {
            ShowStatus(UiStrings.ShapePen_EmptyContent);
            return;
        }
        _ctx.PencilTip = tip;
        ShowStatus(UiStrings.TipMaker_UsedOnPencil);
    }

    /// <summary>올리기: 바뀐 것이 있거나 저장한 적 없으면 먼저 저장하고 에셋 올리기 창을 연다.</summary>
    private async Task PublishAsync()
    {
        if ((Dirty || AssetId is null) && !Save()) return;
        await AssetPublishDialog.RunAsync(_owner(), AssetId!);
    }

    // ───────────── AI 칸 ─────────────

    /// <summary>AI 칸을 열거나 닫는다(처음 열 때 편집기 MCP 서버를 시작하고 칸을 만듦 — 시작하지 못하면 닫음).</summary>
    private void ShowAiPanel(bool open)
    {
        if (open == _aiHost.IsOpen) return;
        if (open && _aiPanel is null && !_aiLoading)
        {
            if (_main() is not { } main)
            {
                AiPanelMemory.CloseQuietly(AiToggle);
                return;
            }
            _aiHost.Child = new Border { Background = AppTheme.PanelBrush, BorderBrush = AppTheme.BorderBrush, BorderThickness = new Thickness(1), Child = BusySpinner.Busy(UiStrings.EffectMakerAi_Preparing) };
            _ = LoadAiPanelAsync(main);
        }
        _aiHost.SetOpen(open);
        if (open) _aiPanel?.Activate();
    }

    private async Task LoadAiPanelAsync(MainForm main)
    {
        _aiLoading = true;
        Ai.McpServer? mcp;
        try { mcp = await main.EnsureAiServerAsync(_owner()); }
        finally { _aiLoading = false; }
        if (_shutDown || _aiPanel is not null) return;
        if (mcp is null)
        {
            _aiHost.Child = null;
            AiPanelMemory.CloseQuietly(AiToggle);
            return;
        }
        _aiPanel = Ai.ToolAiPanel.ForTipMaker(mcp, ((Ai.IAiHost)main).Settings, main.ShowAiChat, () => AiToggle.IsChecked = false, CanvasImage, () => CurrentTip?.Image);
        _aiHost.Child = _aiPanel;
        if (_aiHost.IsOpen) _aiPanel.Activate();
    }

    /// <summary>열린 문서의 지금 프레임 합성(없으면 null) — AI 칸의 "캔버스 첨부".</summary>
    private PixelImage? CanvasImage()
        => _ctx.Project is { Frames.Count: > 0 } p ? p.Flatten(Math.Clamp(_ctx.CurrentFrame, 0, p.Frames.Count - 1)) : null;

    /// <summary>닫을 때: AI 프로세스를 끝내고 에셋 알림을 뗀다.</summary>
    internal void Shutdown()
    {
        _shutDown = true;
        AppAssets.Changed -= OnAssetsChanged;
        _aiPanel?.Shutdown();
    }

    /// <summary>
    /// 그리기 칸: 그림을 칸에 맞는 정수 배율로 가운데에 그린다(어두운 체커 위 흰 칸, 불투명도대로). 왼쪽 단추로 칠하고 오른쪽 단추로 지우며,
    /// 끌면 칸 사이를 이어 칠한다. 한 획이 되돌리기 한 번.
    /// </summary>
    private sealed class TipEditCanvas(BrushTipMakerView view) : Control
    {
        private static readonly IBrush Dark = new SolidColorBrush(Color.FromRgb(0x2A, 0x2A, 0x2E));
        private static readonly IBrush Light = new SolidColorBrush(Color.FromRgb(0x36, 0x36, 0x3B));
        private static readonly IPen Grid = new Pen(new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)), 1);
        private static readonly IPen Frame = new Pen(new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)), 1);
        private PixelPoint? _last;
        private bool _erase;

        private (double Cell, Avalonia.Point Origin) Layout()
        {
            var img = view.Image;
            double cell = Math.Max(1, Math.Floor(Math.Min(Bounds.Width / img.Width, Bounds.Height / img.Height)));
            return (cell, new Avalonia.Point(Math.Floor((Bounds.Width - cell * img.Width) / 2), Math.Floor((Bounds.Height - cell * img.Height) / 2)));
        }

        public override void Render(DrawingContext g)
        {
            g.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
            var img = view.Image;
            var (cell, o) = Layout();
            for (int y = 0; y < img.Height; y++)
                for (int x = 0; x < img.Width; x++)
                {
                    var r = new Rect(o.X + x * cell, o.Y + y * cell, cell, cell);
                    g.FillRectangle(((x + y) & 1) == 0 ? Dark : Light, r);
                    var c = img.Pixels[y * img.Width + x];
                    if (c.A > 0) g.FillRectangle(new SolidColorBrush(Color.FromArgb(c.A, 255, 255, 255)), r);
                }
            if (cell >= 6)
            {
                for (int x = 1; x < img.Width; x++) g.DrawLine(Grid, new Avalonia.Point(o.X + x * cell + 0.5, o.Y), new Avalonia.Point(o.X + x * cell + 0.5, o.Y + img.Height * cell));
                for (int y = 1; y < img.Height; y++) g.DrawLine(Grid, new Avalonia.Point(o.X, o.Y + y * cell + 0.5), new Avalonia.Point(o.X + img.Width * cell, o.Y + y * cell + 0.5));
            }
            g.DrawRectangle(Frame, new Rect(o.X - 0.5, o.Y - 0.5, img.Width * cell + 1, img.Height * cell + 1));
        }

        private PixelPoint CellAt(Avalonia.Point p)
        {
            var (cell, o) = Layout();
            return new PixelPoint((int)Math.Floor((p.X - o.X) / cell), (int)Math.Floor((p.Y - o.Y) / cell));
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            var point = e.GetCurrentPoint(this);
            if (!point.Properties.IsLeftButtonPressed && !point.Properties.IsRightButtonPressed) return;
            e.Handled = true;
            view.Focus();
            _erase = point.Properties.IsRightButtonPressed;
            view.Remember();
            e.Pointer.Capture(this);
            var c = CellAt(point.Position);
            Paint(c, c);
            _last = c;
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            if (_last is not { } last) return;
            var c = CellAt(e.GetPosition(this));
            if (c == last) return;
            Paint(last, c);
            _last = c;
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            if (_last is null) return;
            _last = null;
            e.Pointer.Capture(null);
            view.Dirty = true;
            view.Updated();
        }

        /// <summary><paramref name="from"/>에서 <paramref name="to"/>까지 칸을 칠하거나 지운다.</summary>
        private void Paint(PixelPoint from, PixelPoint to)
        {
            var img = view.Image;
            var color = _erase ? Color32.Transparent : new Color32(255, 255, 255, view.PaintAlpha);
            foreach (var p in Raster.Line(new Point(from.X, from.Y), new Point(to.X, to.Y)))
                if (p.X >= 0 && p.Y >= 0 && p.X < img.Width && p.Y < img.Height) img.Pixels[p.Y * img.Width + p.X] = color;
            InvalidateVisual();
        }
    }
}
