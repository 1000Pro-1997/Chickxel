using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using Chickxel.App.Localization;
using Chickxel.Core.Assets;
using Chickxel.Core.Edit;
using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>
/// 기능 제작의 "브러시" 쪽: 브러시 도구의 브러시(<see cref="BrushPreset"/>)를 한 화면에서 고르고 고치고 시험하고 올린다.
/// 왼쪽 = 브러시 목록(내 브러시, 그다음 받은 브러시 — 줄마다 작은 획 미리보기, 오른쪽 버튼 메뉴 = 이름 바꾸기·복제·내보내기·올리기·최신 버전으로 업데이트·관리자에서 보기·삭제)과 새로·복제·가져오기·관리, 가운데 = 시험 칸(고른 브러시로 그어 봄 — 그림에 남지 않음),
/// 오른쪽 = 브러시 값 묶음(도구 설정과 같은 칸 — <see cref="ToolOptionsPanel"/>의 브러시 제작 모양)과 이름 바꾸기·내보내기·올리기.
/// 브러시는 고칠 때마다 내 브러시 모음에 저절로 저장되고(<see cref="EditorContext.EditBrushPreset"/>), 고르면 브러시 도구의 브러시도 바뀐다.
/// 받은 브러시도 고칠 수 있다 — 처음 고칠 때 원본은 그대로 두고 "이름 사본" 내 브러시로 복사해 고친다.
/// 이 쪽에서 새로 만든(새로·복제·가져오기) 브러시를 처음 고치면 올리기 단추가 반짝여 올리기를 권한다(<see cref="PublishNudge"/>).
/// </summary>
internal sealed class BrushMakerView : UserControl
{
    private readonly EditorContext _ctx;
    private readonly Func<Window> _owner;
    private readonly ListBox _list = new() { MinHeight = 120 };
    private readonly TestPad _pad;
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, MaxWidth = 300, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize };
    private readonly TextBlock _readOnly;
    private readonly Button _rename, _export, _publish, _duplicate;
    private readonly PublishNudge _nudge;
    private bool _updating, _shutDown, _aiLoading;
    private readonly Func<MainForm?> _main;
    private const double AiPanelWidth = 380;
    /// <summary>AI 칸 자리(미끄러져 열림). 칸은 처음 열 때 만들고 창을 닫을 때까지 둔다(대화·세션 유지).</summary>
    private readonly SlidePanel _aiHost = new() { PanelWidth = AiPanelWidth, Padding = new Thickness(8, 0, 0, 0) };
    private Ai.ToolAiPanel? _aiPanel;
    /// <summary>이 쪽에서 새로 만들어 아직 고치지 않은 브러시와 만든 때의 값(처음 고치면 올리기를 권함).</summary>
    private (string Id, BrushPreset Made)? _fresh;

    /// <summary>"AI" 단추(켜짐 = 오른쪽 AI 칸 열림 — 탭 안에서는 숨기고 위 막대 AI 단추가 이것을 켜고 끔).</summary>
    internal ToggleButton AiToggle { get; }
    /// <summary>올리기 단추(내 브러시일 때만 켜짐 — 메뉴 줄 갤러리 단추가 대신 누름).</summary>
    internal Button PublishButton => _publish;

    /// <summary>AI 칸을 열거나 닫았다(위 막대 AI 단추를 맞춤).</summary>
    internal event Action? AiChanged;

    public BrushMakerView(EditorContext ctx, Func<Window> owner, Func<MainForm?> main)
    {
        _ctx = ctx;
        _owner = owner;
        _main = main;
        _pad = new TestPad(this);

        // ── 왼쪽: 브러시 목록
        _list.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<BrushPreset>((p, _) => p is null ? null : Item(p));
        _list.SelectionChanged += (_, _) =>
        {
            if (!_updating && _list.SelectedItem is BrushPreset p) _ctx.BrushPresetId = p.Id;
        };
        AssetMenu.Attach<BrushPreset>(_list, p =>
        {
            _ctx.BrushPresetId = p.Id;
            return BrushMenu(p);
        });
        var newBrush = Ui.ActionButton(VectorIcon.Plus, UiStrings.BrushMaker_New, (_, _) => Made(BrushActions.New(_owner(), _ctx))).Tip(UiStrings.Brush_NewTip);
        _duplicate = Ui.ActionButton(VectorIcon.Copy, UiStrings.BrushMaker_Duplicate, (_, _) => Duplicate()).Tip(UiStrings.BrushMaker_DuplicateTip);
        var import = Ui.ActionButton(VectorIcon.Download, UiStrings.BrushMaker_Import, (_, _) => Import()).Tip(UiStrings.BrushMaker_ImportTip);
        var manage = Ui.Button(VectorIcon.Package, UiStrings.Brush_Manage, (_, _) => AssetManagerWindow.OpenBrushes(_owner(), _ctx.BrushPresetId)).Tip(UiStrings.Brush_ManageTip);
        var listButtons = new WrapPanel { Orientation = Orientation.Horizontal, Children = { newBrush, _duplicate, import, manage } };
        var listPanel = new DockPanel();
        DockPanel.SetDock(listButtons, Dock.Bottom);
        listPanel.Children.Add(listButtons);
        listPanel.Children.Add(_list);
        var left = BrushTipMakerView.FillGroup(UiStrings.BrushMaker_ListTitle, listPanel);
        left.Width = 230;

        // ── 가운데: 시험 칸
        var clear = Ui.Button(VectorIcon.Eraser, UiStrings.TipMaker_Clear, (_, _) => _pad.Clear());
        var padTools = Ui.Row(clear, Ui.InfoBadge(UiStrings.BrushMaker_PadInfo));
        var padPanel = new DockPanel();
        DockPanel.SetDock(padTools, Dock.Bottom);
        padPanel.Children.Add(padTools);
        padPanel.Children.Add(_pad);
        var center = BrushTipMakerView.FillGroup(UiStrings.BrushMaker_PadTitle, padPanel);
        center.Margin = new Thickness(8, 0);

        // ── 오른쪽: 브러시 값(도구 설정과 같은 칸)과 이름·파일·올리기
        var settings = new ToolOptionsPanel(ctx, brushMaker: true);
        settings.StatusMessage += (_, message) => ShowStatus(message);
        _readOnly = new TextBlock
        {
            Text = UiStrings.BrushMaker_ReadOnlyNote, TextWrapping = TextWrapping.Wrap, MaxWidth = 300, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize,
        };
        _rename = Ui.ActionButton(VectorIcon.Pencil, UiStrings.BrushMaker_Rename, (_, _) =>
        {
            if (Mine is { } p) BrushActions.Rename(_owner(), _ctx, p);
        }).Tip(UiStrings.Brush_RenameTip);
        _export = Ui.ActionButton(VectorIcon.Upload, UiStrings.BrushMaker_Export, (_, _) =>
        {
            if (Mine is { } p && BrushActions.Export(_owner(), p) is { } path) ShowStatus(UiStrings.FormatBrushMaker_Exported(path: path));
        }).Tip(UiStrings.Brush_ExportTip);
        _publish = Ui.ActionButton(VectorIcon.Globe, UiStrings.Brush_Publish, async (_, _) =>
        {
            if (Mine is { } p) await BrushActions.PublishAsync(_owner(), _ctx, p);
        }).Tip(UiStrings.Brush_PublishTip);
        _nudge = new PublishNudge(_publish, UiStrings.Brush_PublishTip);
        var share = Ui.Group(UiStrings.BrushMaker_ShareTitle, Ui.Stack(_readOnly, new WrapPanel { Orientation = Orientation.Horizontal, Children = { _rename, _export, _publish } }, _status));
        var right = new DockPanel { Width = 340 };
        DockPanel.SetDock(share, Dock.Bottom);
        right.Children.Add(share);
        right.Children.Add(settings);

        AiToggle = new ToggleButton { Content = Ui.IconLabel(VectorIcon.Bot, UiStrings.EffectMakerAi_Button), Padding = new Thickness(8, 1), HorizontalAlignment = HorizontalAlignment.Right }
            .Tip(UiStrings.BrushMakerAi_ButtonTip);
        AiToggle.IsCheckedChanged += (_, _) =>
        {
            ShowAiPanel(AiToggle.On());
            AiChanged?.Invoke();
        };
        AiPanelMemory.Track(AiToggle, AiPanelMemory.BrushMaker);
        DockPanel.SetDock(AiToggle, Dock.Top);
        right.Children.Insert(0, AiToggle);

        var columns = new DockPanel();
        DockPanel.SetDock(left, Dock.Left);
        DockPanel.SetDock(_aiHost, Dock.Right);
        DockPanel.SetDock(right, Dock.Right);
        columns.Children.AddRange([left, _aiHost, right, center]);
        Content = new Border { Padding = new Thickness(10), Child = columns };
        this.HelpAt("screen-brush-maker");

        _ctx.BrushesChanged += OnBrushesChanged;
        _ctx.ToolOptionsChanged += OnOptionsChanged;
        RefreshList();
        AppAssets.WarmLatest();
    }

    /// <summary>고른 브러시가 내 브러시면 그 브러시(받은 브러시면 null — 이름 바꾸기·내보내기·올리기는 내 브러시만, 값은 고치면 사본으로 복사됨).</summary>
    private BrushPreset? Mine => _ctx.IsInstalledBrush(_ctx.BrushPreset) ? null : _ctx.BrushPreset;

    /// <summary>시험 칸에 칠할 브러시와 색(지금 브러시·기본색·보조색).</summary>
    internal (BrushPreset Preset, Color32 Primary, Color32 Secondary) Ink
        => (_ctx.BrushPreset,
            _ctx.Primary.A == 0 ? BrushPreview.DefaultPrimary : _ctx.Primary,
            _ctx.Secondary.A == 0 ? BrushPreview.DefaultSecondary : _ctx.Secondary);

    /// <summary>목록 한 줄: 이름(받은 브러시는 앞에 들어온 길 아이콘)과 아래 작은 획 미리보기.</summary>
    private Control Item(BrushPreset preset)
    {
        var name = Ui.Row(new TextBlock { Text = preset.Name, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        if (_ctx.IsInstalledBrush(preset) && AppAssets.Catalog.Find(preset.Id) is { } entry)
        {
            name.Children.Insert(0, Ui.Icon(entry.Source == AssetSources.File ? VectorIcon.Package : VectorIcon.Globe, 12));
            ToolTip.SetTip(name, AppAssets.SourceText(entry.Source));
        }
        var stroke = new ToolOptionsPanel.StampView { Image = BrushPreview.Render(preset, 96, 18), Width = 160, Height = 30, HorizontalAlignment = HorizontalAlignment.Left };
        return new StackPanel { Children = { name, stroke } };
    }

    private void OnBrushesChanged(object? sender, EventArgs e)
    {
        if (_shutDown) return;
        // 이 쪽에서 새로 만든 브러시를 처음 고침 = 새로 만든 브러시를 저장함(브러시는 고칠 때마다 저장됨)
        if (_fresh is { } fresh && _ctx.Brushes.Find(fresh.Id) is { } now && now != fresh.Made)
        {
            _fresh = null;
            _nudge.Saved(now.Id, published: BrushActions.Snapshot(now)?.Store is not null);
        }
        RefreshList();
    }

    private void OnOptionsChanged(object? sender, EventArgs e)
    {
        if (_shutDown) return;
        SyncSelection();
        _pad.InvalidateVisual();
    }

    /// <summary>목록을 다시 채운다(모음·받은 브러시가 바뀌었을 때).</summary>
    private void RefreshList()
    {
        _updating = true;
        try { _list.ItemsSource = _ctx.AllBrushes.ToList(); }
        finally { _updating = false; }
        SyncSelection();
    }

    /// <summary>목록의 고른 줄과 단추를 지금 브러시에 맞춘다.</summary>
    private void SyncSelection()
    {
        var current = _ctx.BrushPreset;
        _updating = true;
        try { _list.SelectedItem = _list.Items.OfType<BrushPreset>().FirstOrDefault(p => p.Id == current.Id); }
        finally { _updating = false; }
        bool mine = Mine is not null;
        _readOnly.IsVisible = !mine;
        _rename.IsEnabled = _export.IsEnabled = _publish.IsEnabled = mine;
    }

    /// <summary>이 쪽에서 새로 만든 브러시(취소면 null): 처음 고치면 올리기를 권하도록 기억한다.</summary>
    private void Made(BrushPreset? preset)
    {
        if (preset is null) return;
        _nudge.Stop();
        _fresh = (preset.Id, _ctx.Brushes.Find(preset.Id) ?? preset);
        ShowStatus(UiStrings.FormatBrushMaker_Made(name: preset.Name));
    }

    /// <summary>고른 브러시를 "이름 사본"으로 복제해 고른다.</summary>
    private void Duplicate()
    {
        var source = _ctx.BrushPreset;
        Made(BrushActions.Add(_ctx, source with { Name = UiStrings.FormatTipMaker_CopyName(name: source.Name) }));
    }

    private void Import()
    {
        var paths = Ui.OpenFiles(_owner(), UiStrings.BrushMaker_ImportTip, null, BrushActions.FileFilter);
        if (paths.Count == 0) return;
        var imported = BrushActions.Import(_owner(), _ctx, paths);
        if (imported.Count > 0) Made(imported[^1]);
    }

    private void ShowStatus(string text) => _status.Text = text;

    /// <summary>
    /// 목록 줄의 오른쪽 버튼 메뉴. 내 브러시: 이름 바꾸기·복제·내보내기·올리기·관리자에서 보기·삭제.
    /// 받은 브러시: 복제·(상점에서 온 것이면) 최신 버전으로 업데이트 또는 최신 버전 표시·관리자에서 보기·삭제(받은 에셋을 지움).
    /// </summary>
    private List<object> BrushMenu(BrushPreset preset)
    {
        bool mine = _ctx.Brushes.Find(preset.Id) is not null;
        var items = new List<object>();
        if (mine) items.Add(AssetMenu.Item(VectorIcon.Pencil, UiStrings.BrushMaker_Rename, () => BrushActions.Rename(_owner(), _ctx, preset)));
        items.Add(AssetMenu.Item(VectorIcon.Copy, UiStrings.BrushMaker_Duplicate, Duplicate));
        var entry = mine ? null : AppAssets.Catalog.Find(preset.Id);
        if (mine)
        {
            items.Add(AssetMenu.Item(VectorIcon.Upload, UiStrings.BrushMaker_Export, () =>
            {
                if (BrushActions.Export(_owner(), preset) is { } path) ShowStatus(UiStrings.FormatBrushMaker_Exported(path: path));
            }));
            items.Add(AssetMenu.Item(VectorIcon.Globe, UiStrings.Brush_Publish, async () => await BrushActions.PublishAsync(_owner(), _ctx, preset)));
        }
        else if (entry is not null && AssetMenu.Update(_owner, entry, ShowStatus) is { } update) items.Add(update);
        items.Add(new Separator());
        items.Add(AssetMenu.Item(VectorIcon.Package, UiStrings.EffectPreset_ShowInManager, () => AssetManagerWindow.OpenBrushes(_owner(), preset.Id)));
        items.Add(AssetMenu.Item(VectorIcon.Trash, UiStrings.Brush_Delete, () =>
        {
            if (mine) BrushActions.Delete(_owner(), _ctx, preset);
            else if (entry is not null) AssetMenu.Delete(_owner(), entry, UiStrings.Brush_DeleteOfficialNote);
        }));
        return items;
    }

    /// <summary>고른 브러시(AI 도구가 읽음).</summary>
    internal BrushPreset Brush => _ctx.BrushPreset;

    /// <summary>고른 브러시가 받은 브러시인지(고치면 내 브러시 사본으로 복사됨).</summary>
    internal bool IsReceived => _ctx.IsInstalledBrush(_ctx.BrushPreset);

    /// <summary>
    /// AI가 정한 브러시 값과 이름(<c>set_brush_maker</c>): 브러시 고치기 한 번(<see cref="EditorContext.EditBrushPreset"/> — 받은 브러시는 사본으로)으로 넣고,
    /// 이름이 있으면 이름 바꾸기와 같이 바꾼다. 바뀐 뒤의 고른 브러시를 돌려준다.
    /// </summary>
    internal BrushPreset SetFromAi(BrushPreset preset, string? name)
    {
        _ctx.EditBrushPreset(_ => preset);
        var current = _ctx.BrushPreset;
        if (name is { Length: > 0 } && name != current.Name && _ctx.Brushes.Find(current.Id) is not null)
        {
            _ctx.Brushes.Replace(current with { Name = _ctx.Brushes.UniqueName(name, current.Id) });
            _ctx.NotifyBrushesEdited();
        }
        return _ctx.BrushPreset;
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
        _aiPanel = Ai.ToolAiPanel.ForBrushMaker(mcp, ((Ai.IAiHost)main).Settings, main.ShowAiChat, () => AiToggle.IsChecked = false, CanvasImage,
            () => BrushPreview.Render(_ctx.BrushPreset, 160, 48));
        _aiHost.Child = _aiPanel;
        if (_aiHost.IsOpen) _aiPanel.Activate();
    }

    /// <summary>열린 문서의 지금 프레임 합성(없으면 null) — AI 칸의 "캔버스 첨부".</summary>
    private PixelImage? CanvasImage()
        => _ctx.Project is { Frames.Count: > 0 } p ? p.Flatten(Math.Clamp(_ctx.CurrentFrame, 0, p.Frames.Count - 1)) : null;

    /// <summary>닫을 때: AI 프로세스를 끝내고 브러시 알림을 뗀다.</summary>
    internal void Shutdown()
    {
        _shutDown = true;
        _ctx.BrushesChanged -= OnBrushesChanged;
        _ctx.ToolOptionsChanged -= OnOptionsChanged;
        _aiPanel?.Shutdown();
    }

    /// <summary>
    /// 시험 칸: 체커 위 작은 그림(<see cref="PadWidth"/> × <see cref="PadHeight"/>)을 칸에 맞는 정수 배율로 그리고, 왼쪽 단추로 끌면 지금 브러시로 칠한다
    /// (오른쪽 단추 = 기본색·보조색 맞바꿈 — 그림 칸과 같음). 펜이면 필압, 끄는 빠르기를 브러시 엔진에 넘긴다. 획은 놓을 때까지 처음부터 다시 칠해 끝 가늘게도 보인다.
    /// </summary>
    private sealed class TestPad(BrushMakerView view) : Control
    {
        private const int PadWidth = 192, PadHeight = 120;
        private PixelImage _image = new(PadWidth, PadHeight);
        /// <summary>획을 시작할 때의 그림(획은 이 위에 처음부터 다시 칠함).</summary>
        private PixelImage? _base;
        private BrushStroke? _stroke;
        private Color32 _primary, _secondary;
        private (Avalonia.Point Screen, ulong Ms)? _last;
        private double _speed;
        private Avalonia.Media.Imaging.WriteableBitmap? _bitmap;
        private bool _bitmapStale = true;

        public void Clear()
        {
            _image = new PixelImage(PadWidth, PadHeight);
            _bitmapStale = true;
            InvalidateVisual();
        }

        private (double Cell, Avalonia.Point Origin) Layout()
        {
            double cell = Math.Max(1, Math.Floor(Math.Min(Bounds.Width / PadWidth, Bounds.Height / PadHeight)));
            return (cell, new Avalonia.Point(Math.Floor((Bounds.Width - cell * PadWidth) / 2), Math.Floor((Bounds.Height - cell * PadHeight) / 2)));
        }

        public override void Render(DrawingContext g)
        {
            g.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
            if (_bitmapStale || _bitmap is null)
            {
                _bitmap?.Dispose();
                _bitmap = ImageUtil.ToBitmap(_image);
                _bitmapStale = false;
            }
            var (cell, o) = Layout();
            ImageUtil.DrawFitted(g, _bitmap, new System.Drawing.Rectangle(0, 0, PadWidth, PadHeight), new Rect(o.X, o.Y, cell * PadWidth, cell * PadHeight), checker: true);
        }

        private Avalonia.Point ToImage(Avalonia.Point p)
        {
            var (cell, o) = Layout();
            return new Avalonia.Point((p.X - o.X) / cell, (p.Y - o.Y) / cell);
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            var point = e.GetCurrentPoint(this);
            if (!point.Properties.IsLeftButtonPressed && !point.Properties.IsRightButtonPressed) return;
            e.Handled = true;
            var (preset, primary, secondary) = view.Ink;
            bool swap = point.Properties.IsRightButtonPressed;
            (_primary, _secondary) = swap ? (secondary, primary) : (primary, secondary);
            _stroke = new BrushStroke(preset, (uint)Environment.TickCount);
            _base = _image.Clone();
            _speed = 0;
            _last = (point.Position, e.Timestamp);
            e.Pointer.Capture(this);
            Extend(point, e.Pointer);
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            if (_stroke is null) return;
            var point = e.GetCurrentPoint(this);
            if (_last is { } last && e.Timestamp > last.Ms)
            {
                var d = point.Position - last.Screen;
                _speed = _speed * 0.6 + Math.Sqrt(d.X * d.X + d.Y * d.Y) / (e.Timestamp - last.Ms) * 0.4;
            }
            _last = (point.Position, e.Timestamp);
            Extend(point, e.Pointer);
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            if (_stroke is null) return;
            _stroke = null;
            _base = null;
            _last = null;
            e.Pointer.Capture(null);
        }

        /// <summary>획을 포인터 자리까지 잇고 처음부터 다시 칠한다(끝 가늘게는 지금까지의 길이로).</summary>
        private void Extend(PointerPoint point, IPointer pointer)
        {
            if (_stroke is not { } stroke || _base is null) return;
            var at = ToImage(point.Position);
            float pressure = pointer.Type == PointerType.Pen ? Math.Clamp(point.Properties.Pressure, 0f, 1f) : 1f;
            if (stroke.MoveTo(new BrushInput(at.X, at.Y, pressure, _speed)) == 0 && stroke.Dabs.Count > 0) return;
            var image = _base.Clone();
            BrushPaint.Paint(image, stroke, _primary, _secondary);
            _image = image;
            _bitmapStale = true;
            InvalidateVisual();
        }
    }
}
