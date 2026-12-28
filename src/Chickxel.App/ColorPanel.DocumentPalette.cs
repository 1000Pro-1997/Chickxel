using System.Globalization;
using Chickxel.Core.Edit;
using Chickxel.Core.Model;
using Chickxel.App.Localization;

namespace Chickxel.App;

// 문서 팔레트 구역: 문서(SpriteProject)에 저장되는 팔레트를 팔레트 열 맨 위에 보인다(인덱스 색 모드이거나 문서 팔레트에 색이 있을 때만).
// 칸 누르기는 다른 팔레트와 같고(왼쪽 = 기본색, 오른쪽 = 보조색), 두 번 누르면 그 칸의 색을 고치고, 끌면 순서를 바꾼다. 고친 것은 모두 문서의 실행취소 한 단계다
// (앱 팔레트의 실행취소 기록과는 따로). 인덱스 색 모드에서는 기본색·보조색이 팔레트 밖 색이면 색 칸 아래에 그릴 때 어떤 색이 되는지 알린다.
public sealed partial class ColorPanel
{
    /// <summary>쓰인 픽셀 수를 풍선에 보이는 한도(저장된 셀 픽셀 수). 넘으면 세지 않는다(풍선이 뜰 때마다 UI 스레드에서 세므로) — 팔레트 정리 창은 늘 센다.</summary>
    private const long UsageTipPixelLimit = 16_000_000;

    private PaletteSection _doc = null!;
    private StackPanel _snapNote = null!;
    private bool _docCollapsed;
    /// <summary>풍선용 쓰인 픽셀 수(그 프로젝트의 그 변경 번호일 때 센 것). 셀 수 없이 크면 Counts가 null.</summary>
    private (SpriteProject Project, long Stamp, long[]? Counts)? _usage;
    /// <summary>끌어 순서를 바꾸는 중: 누른 칸(팔레트 번호)과 누른 자리. 조금 움직이기 전에는 끌기가 아니다.</summary>
    private (int Index, Avalonia.Point At, bool Moved)? _docDrag;

    /// <summary>문서 팔레트 구역이 보이는지(보이면 투명 칸은 그 구역 맨 앞에 둔다).</summary>
    private bool DocumentPaletteShown => _doc is { IsVisible: true };

    private void InitDocumentPalette(DockPanel root)
    {
        _doc = new PaletteSection(UiStrings.DocPalette_Title, [], false, editable: true);
        var grid = _doc.Grid;
        grid.LeadingTransparent = true;
        grid.TipFor = DocumentSwatchTip;
        grid.SetMarks(_ctx.Primary, _ctx.Secondary);
        grid.ColorClicked += OnSwatchClicked;
        ToolTip.SetTip(_doc.Title, UiStrings.DocPalette_TitleTip);
        ToolTip.SetTip(_doc.MenuButton, UiStrings.DocPalette_MenuTip);
        _doc.ArrowButton.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(_doc.ArrowButton).Properties.IsLeftButtonPressed) return;
            e.Handled = true;
            _docCollapsed = !_docCollapsed;
            SyncDocumentPalette();
        };
        PopupMenus.Attach(_doc.Header, DocumentMenu);
        _doc.MenuButton.Click += (_, _) => PopupMenus.Show(_doc.MenuButton, DocumentMenu(), PlacementMode.BottomEdgeAlignedLeft);
        grid.DoubleTapped += (_, e) =>
        {
            int index = grid.CellAt(e.GetPosition(grid)) - 1;
            if (index < 0) return;
            e.Handled = true;
            Dispatcher.UIThread.Post(() => EditDocumentColor(index));
        };
        // 끌어 순서 바꾸기(칸 누르기는 격자가 먼저 처리해 Handled라 처리한 것도 받는다).
        grid.AddHandler(PointerPressedEvent, OnDocPressed, RoutingStrategies.Bubble, handledEventsToo: true);
        grid.AddHandler(PointerMovedEvent, OnDocMoved, RoutingStrategies.Bubble, handledEventsToo: true);
        grid.AddHandler(PointerReleasedEvent, OnDocReleased, RoutingStrategies.Bubble, handledEventsToo: true);
        grid.PointerCaptureLost += (_, _) => EndDocDrag();

        // 스크롤 영역: 문서 팔레트 구역 + 앱 팔레트들. 스크롤바가 겹치는 폭만큼 두 곳 모두 오른쪽을 비운다.
        _paletteHost.Content = null;
        _paletteHost.Content = new StackPanel { Orientation = Orientation.Vertical, Children = { _doc, _sectionsPanel } };
        _paletteHost.ScrollChanged += (_, _) =>
        {
            double gutter = _paletteHost.Extent.Height > _paletteHost.Viewport.Height + 0.5 ? PaletteScrollGutter : 0;
            if (_doc.Margin.Right != gutter) _doc.Margin = new Thickness(0, 0, gutter, 4);
        };

        _snapNote = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(6, 0, 4, 4), IsVisible = false };
        DockPanel.SetDock(_snapNote, Dock.Top);
        root.Children.Insert(root.Children.IndexOf(_slots) + 1, _snapNote);

        _ctx.ProjectReplaced += (_, _) => SyncDocumentPalette();
        _ctx.ProjectChanged += (_, _) => SyncDocumentPalette();
        _ctx.ColorsChanged += (_, _) =>
        {
            grid.SetMarks(_ctx.Primary, _ctx.Secondary);
            SyncSnapNote();
        };
        SyncDocumentPalette();
    }

    /// <summary>문서 팔레트 구역(머리글의 색 모드·색 수, 칸)과 팔레트 밖 색 알림을 지금 문서에 맞춘다.</summary>
    private void SyncDocumentPalette()
    {
        var p = _ctx.Project;
        bool shown = p is not null && (p.IsIndexed || p.Palette.Count > 0);
        bool changedVisibility = _doc.IsVisible != shown;
        _doc.IsVisible = shown;
        if (p is not null && shown)
        {
            if (!_doc.Grid.Colors.SequenceEqual(p.Palette)) _doc.Grid.SetColors(p.Palette);
            _doc.PaletteName = p.IsIndexed ? UiStrings.DocPalette_TitleIndexed : UiStrings.DocPalette_TitleRgb;
            _doc.Collapsed = _docCollapsed;
            _doc.Refresh(false);
        }
        // 투명 칸은 문서 팔레트 구역이 보이면 그 맨 앞에, 아니면 첫 앱 팔레트 맨 앞에.
        if (changedVisibility) LayoutSections();
        SyncSnapNote();
    }

    /// <summary>
    /// 인덱스 색 모드에서 기본색·보조색이 그대로 그려지지 않을 때(팔레트에 없는 색·반투명) 색 칸 아래에 그릴 때 되는 색을 알린다 — 고른 색과 그려지는 색이 달라 헷갈리지 않게.
    /// </summary>
    private void SyncSnapNote()
    {
        _snapNote.Children.Clear();
        if (_ctx.Project?.Indexed is { } palette)
        {
            AddSnapLine(palette, UiStrings.S_ColorPanel_ColorPanel_195645F007, _ctx.Primary);
            AddSnapLine(palette, UiStrings.S_ColorPanel_ColorPanel_0B93355BEE, _ctx.Secondary);
        }
        _snapNote.IsVisible = _snapNote.Children.Count > 0;
    }

    private void AddSnapLine(IndexedPalette palette, string name, Color32 color)
    {
        var drawn = palette.Snap(color);
        // 완전 투명(지우기)이나 팔레트 색 그대로면 알릴 것이 없다.
        if (drawn == color) return;
        var text = new TextBlock
        {
            Foreground = AppTheme.TextBrush,
            FontSize = AppTheme.SmallFontSize,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            Text = UiStrings.FormatDocPalette_SnapNote(name: name,
                result: drawn.A == 0
                    ? UiStrings.DocPalette_SnapTransparent
                    : UiStrings.FormatDocPalette_SnapSlot(color: drawn.ToHex(), index: palette.IndexOf(drawn).ToString(CultureInfo.CurrentCulture))),
        };
        var swatch = new Border
        {
            Width = 12,
            Height = 12,
            Margin = new Thickness(0, 0, 4, 0),
            BorderBrush = AppTheme.BorderBrush,
            BorderThickness = new Thickness(1),
            Background = drawn.A == 0 ? AppTheme.InputBrush : new SolidColorBrush(drawn.ToColor()),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var badge = Ui.InfoBadge(UiStrings.DocPalette_SnapTip);
        badge.Margin = new Thickness(4, 0, 0, 0);
        badge.VerticalAlignment = VerticalAlignment.Center;
        var line = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
        DockPanel.SetDock(swatch, Dock.Left);
        DockPanel.SetDock(badge, Dock.Right);
        line.Children.Add(swatch);
        line.Children.Add(badge);
        line.Children.Add(text);
        _snapNote.Children.Add(line);
    }

    /// <summary>문서 팔레트 칸의 풍선: 칸 번호(0부터 — 인덱스 PNG의 칸 번호와 같음)·색·쓰인 픽셀 수. 맨 앞 투명 칸은 기본 글.</summary>
    private string? DocumentSwatchTip(int cell)
    {
        int index = cell - 1;
        if (_ctx.Project is not { } p || index < 0 || index >= p.Palette.Count) return null;
        string index0 = index.ToString(CultureInfo.CurrentCulture), hex = p.Palette[index].ToHex();
        return DocumentUsage(p) is { } counts && index < counts.Length
            ? UiStrings.FormatDocPalette_SwatchTipUsed(index: index0, color: hex, count: counts[index].ToString("N0", CultureInfo.CurrentCulture))
            : UiStrings.FormatDocPalette_SwatchTip(index: index0, color: hex);
    }

    /// <summary>칸마다 쓰인 픽셀 수(문서가 바뀌면 다음에 물을 때 다시 셈). 문서가 너무 크면 null.</summary>
    private long[]? DocumentUsage(SpriteProject p)
    {
        if (_usage is { } u && ReferenceEquals(u.Project, p) && u.Stamp == p.ChangeStamp) return u.Counts;
        long pixels = 0;
        foreach (var (_, _, cel) in p.StoredCels) pixels += cel.Pixels.Length;
        var counts = pixels <= UsageTipPixelLimit ? p.PaletteUsage().Counts : null;
        _usage = (p, p.ChangeStamp, counts);
        return counts;
    }

    private Control[] DocumentMenu()
    {
        if (_ctx.Project is not { } p) return [];
        int picked = p.PaletteIndexOf(_ctx.Primary);
        bool hasPicked = _ctx.Primary.A != 0 && picked >= 0;
        var fromApp = new MenuItem { Header = UiStrings.DocPalette_FromApp, IsEnabled = _sections.Any(s => s.Grid.Colors.Count > 0) };
        foreach (var s in _sections.Where(s => s.Grid.Colors.Count > 0))
        {
            string name = s.PaletteName;
            Color32[] colors = [.. s.Grid.Colors];
            fromApp.Items.Add(Item(UiStrings.FormatDocPalette_FromAppItem(name: name, count: colors.Length), () => UseAsDocumentPalette(name, colors)));
        }
        return
        [
            Item(UiStrings.S_ColorPanel_SectionMenu_6B5F562A33, () => AddDocumentColor(CurrentColor), p.Palette.Count < SpriteProject.MaxPaletteColors),
            Item(UiStrings.DocPalette_EditColor, () => EditDocumentColor(picked), hasPicked),
            Item(UiStrings.S_ColorPanel_SectionMenu_E11BC26CCA, () => RemoveDocumentColor(picked), hasPicked && (!p.IsIndexed || p.Palette.Count > 1)),
            Item(UiStrings.S_ColorPanel_SectionMenu_99C40336CD, SortDocumentPalette, p.Palette.Count > 1),
            new Separator(),
            Item(UiStrings.DocPalette_Cleanup, CleanUpDocumentPalette, p.Palette.Count > 0),
            new Separator(),
            fromApp,
            Item(UiStrings.DocPalette_CopyToApp, CopyDocumentPaletteToApp, p.Palette.Count > 0),
            new Separator(),
            p.IsIndexed
                ? Item(UiStrings.DocPalette_ToRgb, ConvertDocumentToRgb)
                : Item(UiStrings.DocPalette_ToIndexed, ConvertDocumentToIndexed),
        ];
    }

    /// <summary>문서를 고치는 팔레트 동작 하나(떠 있는 선택을 먼저 내려놓음). 문서가 거절하면(가득 참·겹치는 색 등) 그 까닭을 알린다.</summary>
    private void EditDocument(Action<SpriteProject> edit)
    {
        if (_ctx.Project is not { } p) return;
        try
        {
            _ctx.Structural(() => edit(p));
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            Ui.Info(this, ex.Message, UiStrings.DocPalette_Title);
        }
    }

    private void AddDocumentColor(Color32 color)
    {
        // 투명은 팔레트 칸이 아니다(늘 쓸 수 있음).
        if (color.A == 0) return;
        EditDocument(p => p.AddPaletteColor(color));
    }

    private void RemoveDocumentColor(int index)
    {
        if (_ctx.Project is not { } p || index < 0 || index >= p.Palette.Count) return;
        EditDocument(d => d.RemovePaletteColors([index]));
    }

    private void SortDocumentPalette() => EditDocument(p => p.SetPalette(SortedColors(p.Palette), UiStrings.DocPalette_SortLabel));

    /// <summary>
    /// 칸의 색을 고친다(색 고르기 창): 인덱스 색 모드면 그 색 픽셀이 문서 전체에서 새 색으로 바뀐다(실행취소 한 단계). 다른 칸에 이미 있는 색을 고르면
    /// 두 칸을 합칠지 묻는다. 기본색·보조색이 예전 색이었으면 새 색을 따라간다.
    /// </summary>
    private void EditDocumentColor(int index)
    {
        if (_ctx.Project is not { } p || index < 0 || index >= p.Palette.Count) return;
        var old = p.Palette[index];
        if (Ui.PickColor(this, old, UiStrings.FormatDocPalette_EditColorTitle(index: index.ToString(CultureInfo.CurrentCulture))) is not { } picked) return;
        // 색 고르기 창이 떠 있는 동안 문서가 바뀌었으면(실행취소 등) 그만둔다.
        if (!ReferenceEquals(_ctx.Project, p) || index >= p.Palette.Count || p.Palette[index] != old) return;
        var next = picked.WithAlpha(255);
        if (next == old) return;
        int same = p.PaletteIndexOf(next);
        if (same >= 0)
        {
            if (Ui.Ask(this, UiStrings.FormatDocPalette_MergeAsk(color: next.ToHex(), index: same.ToString(CultureInfo.CurrentCulture)), UiStrings.DocPalette_Title,
                    MessageButtons.OKCancel, MessageIcon.Question) != DialogResult.OK) return;
            EditDocument(d => d.MergePaletteColors(index, same));
        }
        else EditDocument(d => d.SetPaletteColor(index, next));
        if (_ctx.Primary == old) _ctx.Primary = next;
        if (_ctx.Secondary == old) _ctx.Secondary = next;
    }

    private void CleanUpDocumentPalette()
    {
        if (_ctx.Project is null) return;
        _ctx.CommitFloating();
        new PaletteCleanupDialog(_ctx).ShowDialog(this);
    }

    /// <summary>앱 팔레트(이름·색)를 문서 팔레트로 가져온다(실행취소 한 단계). 인덱스 색 모드면 새 팔레트에 없는 색 픽셀이 가장 가까운 색이 되므로 먼저 묻는다.</summary>
    private void UseAsDocumentPalette(string name, IReadOnlyList<Color32> colors)
    {
        if (_ctx.Project is not { } p) return;
        var palette = IndexedPalette.Normalize(colors);
        if (palette.Length == 0)
        {
            Ui.Info(this, Chickxel.Core.Localization.DomainStrings.Palette_NoOpaqueColors, UiStrings.DocPalette_Title);
            return;
        }
        if (palette.Length > SpriteProject.MaxPaletteColors)
        {
            Ui.Info(this, UiStrings.FormatDocPalette_TooMany(name: name, count: palette.Length, max: SpriteProject.MaxPaletteColors), UiStrings.DocPalette_Title);
            return;
        }
        if (p.IsIndexed && Ui.Ask(this, UiStrings.FormatDocPalette_FromAppAsk(name: name, count: palette.Length), UiStrings.DocPalette_Title,
                MessageButtons.OKCancel, MessageIcon.Question) != DialogResult.OK) return;
        EditDocument(d => d.SetPalette(palette));
    }

    /// <summary>문서 팔레트를 앱 팔레트 하나(이름 = 문서 이름)로 복사한다.</summary>
    private void CopyDocumentPaletteToApp()
    {
        if (_ctx.Project is not { } p || p.Palette.Count == 0) return;
        AddPalette(Path.GetFileNameWithoutExtension(p.DisplayName), p.Palette);
        Message?.Invoke(this, UiStrings.FormatDocPalette_CopiedToApp(count: p.Palette.Count));
    }

    /// <summary>색 모드 바꾸기: RGB → 인덱스(전환 창에서 팔레트·디더링을 고름). 메뉴(편집 > 색 모드)와 문서 팔레트 메뉴가 같이 쓴다.</summary>
    public void ConvertDocumentToIndexed()
    {
        if (_ctx.Project is null) return;
        _ctx.CommitFloating();
        if (IndexedConvertDialog.Run(_ctx, this, [.. _sections.Select(s => new NamedPalette(s.PaletteName, [.. s.Grid.Colors]))]) is { } message)
            Message?.Invoke(this, message);
    }

    /// <summary>색 모드 바꾸기: 인덱스 → RGB(그림과 문서 팔레트는 그대로, 제한만 풂).</summary>
    public void ConvertDocumentToRgb()
    {
        if (_ctx.Project is not { IsIndexed: true }) return;
        EditDocument(p => p.ConvertToRgba());
        Message?.Invoke(this, UiStrings.DocPalette_NowRgb);
    }

    /// <summary>팔레트 정리 창(메뉴용).</summary>
    public void OpenPaletteCleanup() => CleanUpDocumentPalette();

    // ───────────── 끌어 순서 바꾸기 ─────────────

    private void OnDocPressed(object? sender, PointerPressedEventArgs e)
    {
        var grid = _doc.Grid;
        if (!e.GetCurrentPoint(grid).Properties.IsLeftButtonPressed || e.ClickCount > 1) return;
        int index = grid.CellAt(e.GetPosition(grid)) - 1;
        _docDrag = index >= 0 ? (index, e.GetPosition(grid), false) : null;
    }

    private void OnDocMoved(object? sender, PointerEventArgs e)
    {
        if (_docDrag is not { } drag) return;
        var grid = _doc.Grid;
        var at = e.GetPosition(grid);
        if (!drag.Moved)
        {
            if (Math.Abs(at.X - drag.At.X) < 4 && Math.Abs(at.Y - drag.At.Y) < 4) return;
            _docDrag = drag with { Moved = true };
            e.Pointer.Capture(grid);
        }
        // 맨 앞 투명 칸 앞으로는 놓지 않는다.
        grid.DropIndex = Math.Max(1, grid.InsertionAt(at));
    }

    private void OnDocReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_docDrag is not { Moved: true } drag)
        {
            _docDrag = null;
            return;
        }
        var grid = _doc.Grid;
        int insert = Math.Max(1, grid.InsertionAt(e.GetPosition(grid))) - 1;
        EndDocDrag();
        e.Pointer.Capture(null);
        // 끌던 칸을 뺀 뒤의 자리
        int to = insert > drag.Index ? insert - 1 : insert;
        if (to != drag.Index) EditDocument(p => p.MovePaletteColor(drag.Index, to));
    }

    private void EndDocDrag()
    {
        _docDrag = null;
        _doc.Grid.DropIndex = -1;
    }
}

public sealed partial class SwatchGrid
{
    private int _dropIndex = -1;

    /// <summary>칸의 풍선 글(보이는 칸 번호 → 글). 없거나 null을 돌려주면 기본 글(색 값).</summary>
    public Func<int, string?>? TipFor { get; set; }

    /// <summary>끌어 놓을 자리 표시: 보이는 칸 번호 앞(칸 수 = 맨 끝 뒤), -1 = 없음.</summary>
    public int DropIndex
    {
        get => _dropIndex;
        set
        {
            if (_dropIndex == value) return;
            _dropIndex = value;
            InvalidateVisual();
        }
    }

    /// <summary>그 자리의 보이는 칸 번호(맨 앞 투명 칸 포함, 칸 밖이면 -1).</summary>
    public int CellAt(Avalonia.Point p) => IndexAt(p, Shown.Count);

    /// <summary>그 자리에서 가장 가까운 칸 사이(끌어 놓을 자리): 0 = 맨 앞, 칸 수 = 맨 끝 뒤.</summary>
    public int InsertionAt(Avalonia.Point p)
    {
        int count = Shown.Count, cols = Columns, step = Cell + 2;
        int rows = Math.Max(1, (count + cols - 1) / cols);
        int row = Math.Clamp((int)Math.Floor((p.Y - 1) / step), 0, rows - 1);
        int col = Math.Clamp((int)Math.Round((p.X - 1) / step), 0, cols);
        return Math.Clamp(row * cols + col, 0, count);
    }

    private void DrawDropMarker(DrawingContext g)
    {
        int count = Shown.Count;
        if (_dropIndex < 0 || count == 0) return;
        // 줄 끝 뒤(다음 줄 첫 칸 앞)는 앞 줄 마지막 칸의 오른쪽에 그린다.
        bool after = _dropIndex >= count || (_dropIndex % Columns == 0 && _dropIndex > 0);
        var cell = CellRect(after ? _dropIndex - 1 : _dropIndex);
        double x = after ? cell.Right + 1 : cell.Left - 1;
        g.DrawLine(PrimaryPen, new Avalonia.Point(x, cell.Top - 1), new Avalonia.Point(x, cell.Bottom + 1));
    }
}
