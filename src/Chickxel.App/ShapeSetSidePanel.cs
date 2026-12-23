using Chickxel.App.Localization;
using Chickxel.Core.Assets;
using Chickxel.Core.IO;

namespace Chickxel.App;

/// <summary>
/// 그리기 화면 맨 왼쪽 칸(파일 브라우저 자리)에 모양 펜 세트를 캔버스에서 고치는 동안 보이는 세트 목록(<see cref="MainForm"/>이 파일 브라우저와 바꿔 끼움).
/// 내 세트, 그다음 받은 세트(들어온 길 아이콘)를 첫 모양 썸네일 + 이름으로 늘어놓고 지금 고치는 세트를 고른 채로 둔다. 다른 세트를 누르면 그 세트를 캔버스에서 고친다
/// (이미 연 세트면 그 탭으로, 받은 세트는 내 세트로 복사해서 — <see cref="MainForm.EditShapeSetOnCanvas"/>). 오른쪽 버튼 = 세트 메뉴(<see cref="ShapeSetActions.Menu"/>). 아래 단추: 새 세트(만들어 바로 고침)·기능 제작의 모양 펜 쪽 열기.
/// </summary>
internal sealed class ShapeSetSidePanel : UserControl
{
    private readonly EditorContext _ctx;
    private readonly Action<string> _edit;
    private readonly ListBox _list = new();
    private string? _editing;
    private bool _updating;

    /// <param name="edit">세트(이름표)를 캔버스에서 고친다.</param>
    public ShapeSetSidePanel(EditorContext ctx, Action<string> edit)
    {
        _ctx = ctx;
        _edit = edit;
        _list.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<StampSet>((s, _) => s is null ? null : Item(s));
        _list.SelectionChanged += (_, _) =>
        {
            if (_updating || _list.SelectedItem is not StampSet set || set.Id == _editing) return;
            // 고르기 처리 중에 탭을 바꾸면 목록이 다시 채워지므로 다음 차례에
            Dispatcher.UIThread.Post(() => _edit(set.Id));
        };
        AssetMenu.Attach<StampSet>(_list, set => TopLevel.GetTopLevel(this) is Window owner
            ? ShapeSetActions.Menu(() => owner, _ctx, set, s => Dispatcher.UIThread.Post(() => _edit(s.Id)))
            : []);
        AppAssets.WarmLatest();
        var newSet = Ui.ActionButton(VectorIcon.Plus, UiStrings.ShapeSide_NewSet, (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is Window owner && ShapeSetActions.New(owner, _ctx) is { } set) _edit(set.Id);
        }).Tip(UiStrings.ShapePen_NewSetTip);
        var maker = Ui.Button(VectorIcon.Sparkles, UiStrings.ShapeSide_OpenMaker, (_, _) => EffectMakerWindow.OpenPage(MakerPage.ShapeSets))
            .Tip(UiStrings.ShapeSide_OpenMakerTip);
        var buttons = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4), Children = { newSet, maker } };
        var hint = new TextBlock
        {
            Text = UiStrings.ShapeSide_Hint, TextWrapping = TextWrapping.Wrap, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize,
            Margin = new Thickness(6, 4),
        };
        var root = new DockPanel();
        var header = Ui.Header(UiStrings.ShapeSide_Title);
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(hint, Dock.Top);
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.AddRange([header, hint, buttons, _list]);
        Content = root;
        Background = AppTheme.PanelBrush;
        this.HelpAt("screen-shape-set-maker");
        _ctx.ShapeSetsChanged += (_, _) => Refresh();
        _ctx.InstalledShapeSetsChanged += (_, _) => Refresh();
    }

    /// <summary>지금 캔버스에서 고치는 세트(이름표)를 고른 채로 목록을 다시 채운다.</summary>
    public void Show(string setId)
    {
        _editing = setId;
        Refresh();
    }

    private void Refresh()
    {
        if (!IsVisible && _list.ItemsSource is not null) return;
        _updating = true;
        try
        {
            var sets = _ctx.AllShapeSets.ToList();
            _list.ItemsSource = sets;
            _list.SelectedItem = sets.FirstOrDefault(s => s.Id == _editing);
        }
        finally { _updating = false; }
    }

    /// <summary>목록 한 줄: 첫 모양 썸네일 + (받은 세트는 들어온 길 아이콘) + 이름.</summary>
    private Control Item(StampSet set)
    {
        var row = Ui.Row(new ToolOptionsPanel.StampView { Image = set.Shapes.FirstOrDefault(), Width = 24, Height = 24 },
            new TextBlock { Text = set.DisplayName, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        if (_ctx.IsInstalledShapeSet(set) && AppAssets.Catalog.Find(set.Id) is { } entry)
        {
            row.Children.Insert(1, Ui.Icon(entry.Source == AssetSources.File ? VectorIcon.Package : VectorIcon.Globe, 12));
            ToolTip.SetTip(row, AppAssets.SourceText(entry.Source));
        }
        return row;
    }
}
