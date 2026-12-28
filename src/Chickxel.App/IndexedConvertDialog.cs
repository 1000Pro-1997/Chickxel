using System.Globalization;
using Chickxel.Core.Edit;
using Chickxel.Core.Model;
using Chickxel.App.Localization;

namespace Chickxel.App;

/// <summary>
/// 인덱스 색 모드로 바꾸기: 팔레트 출처(그림의 색 그대로 — 256색 이하일 때 / 색 줄이기: 목표 색 수 / 문서 팔레트 그대로 / 앱 팔레트 하나)와
/// 디더링(없음 / Bayer 4×4 — 팔레트 색으로 변환 창과 같은 것)을 고르고, 현재 프레임의 전·후 미리보기와 색 수(그림의 색 → 팔레트)를 보인다.
/// 문서 전체(모든 레이어·프레임·스킨)를 바꾸고 실행취소 한 단계다(<see cref="SpriteProject.ConvertToIndexed"/>).
/// </summary>
public sealed class IndexedConvertDialog : DialogBase
{
    private const int DefaultReduceCount = 16;

    private readonly EditorContext _ctx;
    private readonly SpriteProject _project;
    /// <summary>그림에 쓰인 색(많이 쓰인 순, 알파 문턱으로 불투명하게 본 것).</summary>
    private readonly List<Color32> _used;
    /// <summary>문서 팔레트로 쓸 수 있는 앱 팔레트(다듬어서 1~256색인 것).</summary>
    private readonly List<(string Name, Color32[] Colors)> _apps;
    private readonly RadioButton _exact, _reduce, _document, _app, _noDither, _bayer;
    private readonly NumericUpDown _count;
    private readonly ComboBox _appList;
    private readonly PaletteConvertDialog.ImageView _before, _after;
    private readonly SwatchGrid _swatches;
    private readonly TextBlock _summary;
    private readonly UiDebouncer _countChanged;
    /// <summary>색 수 → 줄인 팔레트(k-평균이 느릴 수 있어 기억해 둠).</summary>
    private readonly Dictionary<int, Color32[]> _reduced = new();
    /// <summary>지금 고른 팔레트·디더링으로 셀 → 바꾼 사본(바뀐 것이 없으면 null). 고른 것이 바뀌면 비운다.</summary>
    private readonly Dictionary<PixelImage, PixelImage?> _converted = new(ReferenceEqualityComparer.Instance);

    private IndexedConvertDialog(EditorContext ctx, SpriteProject project, List<Color32> used, List<(string Name, Color32[] Colors)> apps)
        : base(UiStrings.IndexedConvert_Title, UiStrings.IndexedConvert_Ok)
    {
        _ctx = ctx;
        _project = project;
        _used = used;
        _apps = apps;
        int max = SpriteProject.MaxPaletteColors;
        bool exactOk = used.Count is > 0 and <= SpriteProject.MaxPaletteColors;

        _exact = Radio("source", used.Count == 0 ? UiStrings.IndexedConvert_ExactNone
            : exactOk ? UiStrings.FormatIndexedConvert_Exact(count: used.Count)
            : UiStrings.FormatIndexedConvert_ExactTooMany(count: used.Count, max: max));
        _exact.IsEnabled = exactOk;
        _reduce = Radio("source", UiStrings.IndexedConvert_Reduce);
        _reduce.IsEnabled = used.Count > 0;
        _count = Ui.Num(2, max, Math.Min(DefaultReduceCount, Math.Max(2, used.Count)), 70);
        _document = Radio("source", UiStrings.FormatIndexedConvert_Document(count: project.Palette.Count));
        _document.IsVisible = project.Palette.Count > 0;
        _app = Radio("source", UiStrings.IndexedConvert_App);
        _app.IsEnabled = apps.Count > 0;
        _appList = Ui.Combo(200, [.. apps.Select(a => UiStrings.FormatDocPalette_FromAppItem(name: a.Name, count: a.Colors.Length))]);
        _appList.IsEnabled = apps.Count > 0;
        (exactOk ? _exact : _reduce.IsEnabled ? _reduce : _document.IsVisible ? _document : _app).IsChecked = true;

        _noDither = Radio("dither", UiStrings.S_PaletteConvertDialog_PaletteConvertDialog_541E54A55D);
        _bayer = Radio("dither", UiStrings.S_PaletteConvertDialog_PaletteConvertDialog_BDEC5A51EB);
        _noDither.IsChecked = true;

        _before = new PaletteConvertDialog.ImageView(UiStrings.S_PaletteConvertDialog_PaletteConvertDialog_8D277CDF45);
        _after = new PaletteConvertDialog.ImageView(UiStrings.S_PaletteConvertDialog_PaletteConvertDialog_487B63AF2E);
        _swatches = new SwatchGrid { Cell = 12, ShowMarks = false, FillHeight = true, Margin = new Thickness(2, 4, 2, 0), Width = 480, IsHitTestVisible = false };
        _summary = new TextBlock { Foreground = AppTheme.TextBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 4, 0) };

        var sources = new StackPanel { Spacing = 2 };
        sources.Children.Add(_exact);
        sources.Children.Add(Ui.Row(_reduce, _count));
        sources.Children.Add(_document);
        sources.Children.Add(Ui.Row(_app, _appList));
        Body.Children.Add(Ui.Group(UiStrings.IndexedConvert_PaletteGroup, sources));
        Body.Children.Add(Ui.Group(UiStrings.S_PaletteConvertDialog_PaletteConvertDialog_3E84BC3FF1, new StackPanel { Spacing = 2, Children = { _noDither, _bayer } }));
        Body.Children.Add(Ui.Row(_before, _after));
        Body.Children.Add(_swatches);
        var summaryRow = Ui.Row(_summary, Ui.InfoBadge(UiStrings.IndexedConvert_Info));
        summaryRow.Margin = new Thickness(0, 4, 0, 0);
        Body.Children.Add(summaryRow);

        _countChanged = new UiDebouncer(TimeSpan.FromMilliseconds(350), Refresh);
        foreach (var r in new[] { _exact, _reduce, _document, _app, _noDither, _bayer })
            // 같은 묶음의 다른 단추가 아직 꺼지기 전에 불리므로, 한 묶음의 바뀜이 다 끝난 뒤에 미리보기를 고친다.
            r.IsCheckedChanged += (_, _) => { if (r.On()) Dispatcher.UIThread.Post(Refresh); };
        _count.ValueChanged += (_, _) =>
        {
            // 숫자를 만지면 그 출처를 고른 것이다. 색 줄이기는 느릴 수 있어 입력이 멎은 뒤 계산한다.
            if (_reduce.IsEnabled && !_reduce.On()) _reduce.IsChecked = true;
            else _countChanged.Restart();
        };
        _appList.SelectionChanged += (_, _) =>
        {
            if (!_app.On()) _app.IsChecked = true;
            else Refresh();
        };
        Closed += (_, _) => _countChanged.Cancel();
        _before.SetImage(_project.Flatten(_ctx.CurrentFrame));
        Refresh();
    }

    private PaletteDither Dither => _bayer.On() ? PaletteDither.Bayer4 : PaletteDither.None;

    /// <summary>지금 고른 출처의 팔레트(다듬은 것).</summary>
    private Color32[] Palette()
    {
        if (_exact.On()) return [.. _used];
        if (_reduce.On())
        {
            int n = (int)_count.NumValue();
            if (!_reduced.TryGetValue(n, out var colors)) _reduced[n] = colors = [.. _project.ReducedColors(n)];
            return colors;
        }
        if (_document.On()) return [.. _project.Palette];
        return _apps[Math.Clamp(_appList.SelectedIndex, 0, _apps.Count - 1)].Colors;
    }

    /// <summary>
    /// 인덱스 색 모드로 바꾸기 창을 띄우고 고른 대로 바꾼다. 상태 표시줄에 보일 문구를 돌려준다(취소했거나 프로젝트가 없으면 null).
    /// 팔레트로 쓸 색이 하나도 없으면(빈 그림 + 문서·앱 팔레트 없음) 알리고 null.
    /// </summary>
    public static string? Run(EditorContext ctx, Visual? owner, IReadOnlyList<NamedPalette> appPalettes)
    {
        if (ctx.Project is not { } p) return null;
        ctx.CommitFloating();
        var used = p.UsedColors();
        var apps = appPalettes
            .Select(a => (a.Name, Colors: IndexedPalette.Normalize(a.Colors)))
            .Where(a => a.Colors.Length is > 0 and <= SpriteProject.MaxPaletteColors)
            .ToList();
        if (used.Count == 0 && p.Palette.Count == 0 && apps.Count == 0)
        {
            Ui.Info(owner, UiStrings.IndexedConvert_NoSource, UiStrings.IndexedConvert_Title);
            return null;
        }
        var dlg = new IndexedConvertDialog(ctx, p, used, apps);
        if (dlg.ShowDialog(owner) != DialogResult.OK || ctx.Project != p) return null;
        var palette = dlg.Palette();
        var dither = dlg.Dither;
        try
        {
            ctx.Structural(() => p.ConvertToIndexed(palette, dither));
        }
        catch (ArgumentException ex)
        {
            Ui.Info(owner, ex.Message, UiStrings.IndexedConvert_Title);
            return null;
        }
        return UiStrings.FormatIndexedConvert_Done(count: p.Palette.Count);
    }

    /// <summary>고른 팔레트·디더링으로 미리보기(현재 프레임)·팔레트 칸·색 수를 고친다.</summary>
    private void Refresh()
    {
        _countChanged.Cancel();
        var colors = Palette();
        _swatches.SetColors(colors);
        _summary.Text = UiStrings.FormatIndexedConvert_Summary(
            before: _used.Count.ToString("N0", CultureInfo.CurrentCulture), after: colors.Length.ToString("N0", CultureInfo.CurrentCulture));
        OkButton.IsEnabled = colors.Length > 0;
        if (colors.Length == 0) return;
        var target = new IndexedPalette(colors);
        var dither = Dither;
        _converted.Clear();
        var after = new PixelImage(_project.Width, _project.Height);
        // 타일맵 레이어는 셀이 아니라 타일셋을 그리므로 바뀌지 않는다(실제 변환과 같게).
        _project.FlattenInto(after, _ctx.CurrentFrame, celMap: (layer, image) =>
        {
            if (layer.IsTilemap) return image;
            if (!_converted.TryGetValue(image, out var result)) _converted[image] = result = target.Converted(image, dither);
            return result ?? image;
        });
        _after.SetImage(after);
    }

    private static RadioButton Radio(string group, string text)
        => new() { GroupName = group, Content = text, Foreground = AppTheme.TextBrush };
}
