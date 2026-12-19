namespace Chickxel.App;

/// <summary>
/// 캔버스 편집 화면의 공용 배치(그리기 화면과 픽셀로 3D가 같이 씀):
/// <c>[왼쪽 칸] | [도구 막대][팔레트·색] | [캔버스 / 아래 칸] | [미리보기 / 도구 설정]</c>. 칸 사이는 끌어서 크기를 바꾸는 나눔 막대이고,
/// 왼쪽·팔레트·오른쪽 칸의 폭과 아래 칸·미리보기의 높이는 고정(창 크기가 바뀌어도 그대로), 캔버스가 남는 자리를 채운다.
/// 화면마다 다른 것은 왼쪽 칸(파일 · 캔버스 목록), 아래 칸(타임라인 · 곧은 선과 3D 도형), 미리보기(2D · 3D)와 도구 막대에 넣는 도구뿐이다.
/// </summary>
internal sealed class EditorLayout
{
    public const int SplitterSize = 3;
    public const int MinPanelSize = 25;

    /// <summary>맨 바깥(왼쪽 칸 | 나머지).</summary>
    public Grid Root => SplitLeft;
    public Grid SplitLeft { get; }
    public Grid SplitPalette { get; }
    public Grid SplitRight { get; }
    public Grid SplitBottom { get; }
    public Grid SplitRightDock { get; }
    public ColumnDefinition LeftColumn { get; }
    public ColumnDefinition PaletteColumn { get; }
    public ColumnDefinition RightColumn { get; }
    public RowDefinition BottomRow { get; }
    public RowDefinition PreviewRow { get; }
    public GridSplitter LeftSplitter { get; }
    public GridSplitter PaletteSplitter { get; }
    public GridSplitter PreviewSplitter { get; }

    /// <summary>접을 수 있는 왼쪽 칸·팔레트 칸(<see cref="SetLeftShown"/>·<see cref="SetPaletteShown"/>).</summary>
    private readonly Fold _leftFold, _paletteFold;

    public EditorLayout(Control left, Control toolBar, Control palette, Control canvas, Control bottom, Control preview, Control toolOptions, EditorLayoutSizes sizes)
    {
        (SplitRightDock, PreviewRow, PreviewSplitter) = MakeRowSplit(preview, toolOptions, fixedFirst: true, sizes.Preview);
        // 미리보기·도구 설정 사이 막대는 잡기 쉽게 위아래로 3px씩 더 넓힌다(보이는 선은 가운데 3px — 바깥은 패널 색).
        PreviewSplitter.Height = PreviewSplitter.MinHeight = SplitterSize + 6;
        PreviewSplitter.BorderThickness = new Thickness(0, 3);
        PreviewSplitter.BorderBrush = AppTheme.PanelBrush;
        (SplitBottom, BottomRow, _) = MakeRowSplit(canvas, bottom, fixedFirst: false, sizes.Bottom);
        (SplitRight, RightColumn, _) = MakeColumnSplit(SplitBottom, SplitRightDock, fixedFirst: false, sizes.Right);
        (SplitPalette, PaletteColumn, PaletteSplitter) = MakeColumnSplit(palette, SplitRight, fixedFirst: true, sizes.Palette);
        var work = new DockPanel { Background = AppTheme.BackBrush };
        DockPanel.SetDock(toolBar, Dock.Left);
        work.Children.Add(toolBar);
        work.Children.Add(SplitPalette);
        (SplitLeft, LeftColumn, LeftSplitter) = MakeColumnSplit(left, work, fixedFirst: true, sizes.Left);
        _leftFold = new Fold(LeftColumn, SplitLeft, left, LeftSplitter) { Saved = sizes.Left };
        _paletteFold = new Fold(PaletteColumn, SplitPalette, palette, PaletteSplitter) { Saved = sizes.Palette };
    }

    /// <summary>왼쪽 칸이 펴져 있는지.</summary>
    public bool LeftShown => _leftFold.Shown;

    /// <summary>팔레트 칸이 펴져 있는지.</summary>
    public bool PaletteShown => _paletteFold.Shown;

    /// <summary>왼쪽 칸을 접거나 편다(<paramref name="animate"/>면 폭이 부드럽게 줄고 늘어남 — 그리기 화면의 파일 칸처럼). 접힌 동안 폭은 기억해 두었다가 펼 때 쓴다.</summary>
    public void SetLeftShown(bool shown, bool animate = false) => _leftFold.Set(shown, animate);

    /// <summary>팔레트 칸을 접거나 편다(<see cref="SetLeftShown"/>와 같음).</summary>
    public void SetPaletteShown(bool shown, bool animate = false) => _paletteFold.Set(shown, animate);

    /// <summary>접을 수 있는 고정 폭 칸: 접으면 폭 0과 나눔 막대 숨김, 펴면 접기 전 폭(최소 폭도 되돌림).</summary>
    internal sealed class Fold(ColumnDefinition column, Grid grid, Control content, GridSplitter splitter)
    {
        public int Saved;
        public bool Shown = true;
        private double _minWidth = MinPanelSize;
        private DispatcherTimer? _animation;

        /// <summary>지금 폭(접혀 있으면 펼 때의 폭 — 저장용).</summary>
        public int Width => Shown && _animation is null ? (int)Math.Round(column.ActualWidth) : Saved;

        public void Set(bool shown, bool animate)
        {
            if (shown == Shown && _animation is null) return;
            if (!shown && Shown && _animation is null)
            {
                if (column.ActualWidth > 0) Saved = (int)Math.Round(column.ActualWidth);
                _minWidth = column.MinWidth;
            }
            Shown = shown;
            _animation?.Stop();
            _animation = null;
            double target = shown ? ClampSplit(Saved, grid.Bounds.Width) : 0;
            void Finish()
            {
                content.IsVisible = shown;
                splitter.IsVisible = shown;
                column.MinWidth = shown ? _minWidth : 0;
                column.Width = new GridLength(shown ? target : 0);
            }
            if (!animate || grid.Bounds.Width <= 0)
            {
                Finish();
                return;
            }
            // 움직이는 동안은 칸을 보이게 두고 최소 폭을 풀어 0까지 줄 수 있게 한다(안의 내용은 잘려 보임).
            content.IsVisible = true;
            content.ClipToBounds = true;
            splitter.IsVisible = true;
            column.MinWidth = 0;
            double from = column.ActualWidth;
            var start = DateTime.UtcNow;
            const double DurationMs = 180;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(15) };
            timer.Tick += (_, _) =>
            {
                double t = Math.Min(1, (DateTime.UtcNow - start).TotalMilliseconds / DurationMs);
                column.Width = new GridLength(Math.Max(0, from + (target - from) * (1 - Math.Pow(1 - t, 3))));
                if (t < 1) return;
                timer.Stop();
                if (ReferenceEquals(_animation, timer)) _animation = null;
                Finish();
            };
            _animation = timer;
            timer.Start();
        }
    }

    /// <summary>지금 칸 크기(저장용 — 접힌 칸은 펼 때의 폭).</summary>
    public EditorLayoutSizes Sizes => new(
        _leftFold.Width, _paletteFold.Width, (int)Math.Round(RightColumn.ActualWidth),
        (int)Math.Round(BottomRow.ActualHeight), (int)Math.Round(PreviewRow.ActualHeight));

    /// <summary>칸 크기를 정한다(배치가 끝나 전체 크기를 안 뒤 — 각 칸이 전체 안에 들어가게 맞춤).</summary>
    public void Apply(EditorLayoutSizes s)
    {
        SetSplit(LeftColumn, SplitLeft, s.Left);
        SetSplit(PaletteColumn, SplitPalette, s.Palette);
        SetSplit(RightColumn, SplitRight, s.Right);
        SetSplit(BottomRow, SplitBottom, s.Bottom);
        SetSplit(PreviewRow, SplitRightDock, s.Preview);
    }

    /// <summary>
    /// 왼쪽 끝 세로 도구 막대 틀(점 그림 도구 아이콘 32px): <paramref name="tools"/> 아래 끝에 <paramref name="bottom"/>(저장·되돌리기 등)이 붙는다.
    /// 도구 칸이 <see cref="ToolColumns"/>면 높이가 모자랄 때 두 줄(열)로 늘어놓고, 아니면 도구 칸만 스크롤된다.
    /// </summary>
    public static Border ToolBar(Control tools, Control? bottom = null)
    {
        var bar = new DockPanel { LastChildFill = true };
        if (bottom is not null)
        {
            DockPanel.SetDock(bottom, Dock.Bottom);
            bar.Children.Add(bottom);
        }
        bar.Children.Add(tools is ToolColumns ? tools
            : new ScrollViewer { Content = tools, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
        return new Border
        {
            Background = AppTheme.PanelBrush,
            BorderBrush = AppTheme.BorderBrush,
            BorderThickness = new Thickness(0, 0, 1, 0),
            Padding = new Thickness(2, 4, 2, 4),
            MinWidth = Icons.Size + 14,
            Child = bar,
        };
    }

    // ───────────── 나눔 막대(Grid + GridSplitter): 고정되는 쪽의 열/행만 픽셀 크기, 나머지는 * ─────────────

    public static GridSplitter Splitter(GridResizeDirection direction)
    {
        var sp = new GridSplitter
        {
            ResizeDirection = direction,
            Background = AppTheme.BorderBrush,
            Focusable = false,
        };
        if (direction == GridResizeDirection.Columns) { sp.Width = SplitterSize; sp.MinWidth = SplitterSize; }
        else { sp.Height = SplitterSize; sp.MinHeight = SplitterSize; }
        return sp;
    }

    /// <summary>좌우로 나눈 칸. <paramref name="fixedFirst"/>면 왼쪽, 아니면 오른쪽이 고정 너비(창 크기가 바뀌어도 그대로).</summary>
    public static (Grid Grid, ColumnDefinition Fixed, GridSplitter Splitter) MakeColumnSplit(Control a, Control b, bool fixedFirst, int size)
    {
        var fixedCol = new ColumnDefinition(new GridLength(size)) { MinWidth = MinPanelSize };
        var starCol = new ColumnDefinition(1, GridUnitType.Star) { MinWidth = MinPanelSize };
        var grid = new Grid { Background = AppTheme.PanelBrush };
        grid.ColumnDefinitions.Add(fixedFirst ? fixedCol : starCol);
        grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        grid.ColumnDefinitions.Add(fixedFirst ? starCol : fixedCol);
        var sp = Splitter(GridResizeDirection.Columns);
        Grid.SetColumn(a, 0);
        Grid.SetColumn(sp, 1);
        Grid.SetColumn(b, 2);
        grid.Children.Add(a);
        grid.Children.Add(sp);
        grid.Children.Add(b);
        return (grid, fixedCol, sp);
    }

    /// <summary>위아래로 나눈 칸. <paramref name="fixedFirst"/>면 위, 아니면 아래가 고정 높이.</summary>
    public static (Grid Grid, RowDefinition Fixed, GridSplitter Splitter) MakeRowSplit(Control a, Control b, bool fixedFirst, int size)
    {
        var fixedRow = new RowDefinition(new GridLength(size)) { MinHeight = MinPanelSize };
        var starRow = new RowDefinition(1, GridUnitType.Star) { MinHeight = MinPanelSize };
        var grid = new Grid { Background = AppTheme.PanelBrush };
        grid.RowDefinitions.Add(fixedFirst ? fixedRow : starRow);
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        grid.RowDefinitions.Add(fixedFirst ? starRow : fixedRow);
        var sp = Splitter(GridResizeDirection.Rows);
        Grid.SetRow(a, 0);
        Grid.SetRow(sp, 1);
        Grid.SetRow(b, 2);
        grid.Children.Add(a);
        grid.Children.Add(sp);
        grid.Children.Add(b);
        return (grid, fixedRow, sp);
    }

    /// <summary>고정 칸 크기를 나눔 전체 크기 안으로 맞춰 정한다(아직 배치 전이면 그대로).</summary>
    public static double ClampSplit(double value, double total)
    {
        double max = total - MinPanelSize - SplitterSize;
        return max <= MinPanelSize ? Math.Max(MinPanelSize, value) : Math.Clamp(value, MinPanelSize, max);
    }

    public static void SetSplit(ColumnDefinition col, Grid grid, int width)
        => col.Width = new GridLength(ClampSplit(width, grid.Bounds.Width));

    public static void SetSplit(RowDefinition row, Grid grid, int height)
        => row.Height = new GridLength(ClampSplit(height, grid.Bounds.Height));
}

/// <summary>공용 편집 화면의 칸 크기: 왼쪽·팔레트·오른쪽 칸 폭, 아래 칸·미리보기 높이.</summary>
internal readonly record struct EditorLayoutSizes(int Left, int Palette, int Right, int Bottom, int Preview);
