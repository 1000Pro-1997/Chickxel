using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Chickxel.App.Localization;

namespace Chickxel.App;

/// <summary>
/// 애니메이션을 Unity로 내보낼 때 원본에서 찾지 못한 그림이 있으면 뜨는 창: 원본 파일마다 무엇을 다시 내보내고·Unity로 바꾸고·새로 만드는지, 그대로 쓰는 파일,
/// 원본과 달라 애니메이션 쪽 그림으로 가는 오브젝트를 고르기 전에 보여 준다. 결과: OK = 원본에 내보내기(권하는 쪽이라 색칠한 단추), No = 여기에 모으기, Cancel = 내보내지 않음.
/// 크기는 고정이고 내용이 길면 본문이 세로로 스크롤된다.
/// </summary>
internal sealed class UnitySourceDialog : DialogBase
{
    public UnitySourceDialog(IReadOnlyList<AnimationEditor.SourceDoc> docs, string atlasName, IReadOnlyList<string> atlasIfExport, IReadOnlyList<string> atlasIfGather)
        : base(UiStrings.Anim_FormatUnity, UiStrings.Anim_UnitySourceExport)
    {
        SizeToContent = SizeToContent.Manual;
        Width = 760;
        Height = 600;
        var content = new StackPanel { Spacing = 2, Margin = new Thickness(0, 0, 12, 0) };
        Grid.SetIsSharedSizeScope(content, true);
        content.Children.Add(Wrapped(UiStrings.Anim_UnitySourceIntro));

        // ── 원본에 내보내기: 원본마다 할 일 ──
        var export = new StackPanel { Spacing = 2 };
        foreach (var d in docs.Where(d => d.Actions.Count > 0 || d.Changed.Count > 0))
        {
            export.Children.Add(Ui.Label(Path.GetFileName(d.Path), bold: true));
            var rows = new List<(string Step, string Text)>();
            foreach (var a in d.Actions)
            {
                var files = string.Join(", ", a.Files.Select(Path.GetFileName));
                rows.Add(a.Step switch
                {
                    AnimationEditor.SourceStep.Refresh => (UiStrings.Anim_UnitySourceRefresh, Format(UiStrings.Anim_UnitySourceRefreshText, files)),
                    AnimationEditor.SourceStep.Convert => (UiStrings.Anim_UnitySourceConvert, Format(UiStrings.Anim_UnitySourceConvertText, files)),
                    AnimationEditor.SourceStep.Widen => (UiStrings.Anim_UnitySourceWiden, Format(UiStrings.Anim_UnitySourceWidenText, files)),
                    _ => (UiStrings.Anim_UnitySourceCreate, Format(UiStrings.Anim_UnitySourceCreateText, files)),
                });
            }
            if (d.Changed.Count > 0) rows.Add((UiStrings.Anim_UnitySourceDiffers, Format(UiStrings.Anim_UnitySourceDiffersText, string.Join(", ", d.Changed))));
            if (d.Actions.Count > 0)
                rows.Add((UiStrings.Anim_UnitySourceSave, d.Open ? UiStrings.Anim_UnitySourceSaveOpen : UiStrings.Anim_UnitySourceSaveFile));
            export.Children.Add(Rows(rows));
        }
        // 애니메이션 쪽 그림은 원본 파일들과 따로 — 제목 줄을 둬 마지막 원본 파일의 줄로 보이지 않게
        export.Children.Add(Ui.Label(UiStrings.Anim_UnitySourceAtlas, bold: true));
        export.Children.Add(Rows([("", AtlasText(atlasName, atlasIfExport))]));
        content.Children.Add(Ui.Group(UiStrings.Anim_UnitySourceExportGroup, export));

        // ── 여기에 모으기 ──
        content.Children.Add(Ui.Group(UiStrings.Anim_UnitySourceGatherGroup, Rows([
            (UiStrings.Anim_UnitySourceSave, UiStrings.Anim_UnitySourceGatherKeep),
            (UiStrings.Anim_UnitySourceAtlas, AtlasText(atlasName, atlasIfGather)),
        ])));

        // ── 원본 그대로 쓰는 파일(이미 다 찾은 원본) ──
        var reused = docs.Where(d => d.Reused.Count > 0).ToList();
        if (reused.Count > 0)
            content.Children.Add(Ui.Group(UiStrings.Anim_UnitySourceReusedGroup,
                Rows([.. reused.Select(d => (Path.GetFileName(d.Path), string.Join(", ", d.Reused.Select(Path.GetFileName))))])));

        var gather = AddButton(UiStrings.Anim_UnitySourceGather, DialogResult.No);
        foreach (var b in new[] { OkButton, gather })
        {
            b.Width = double.NaN;
            b.MinWidth = 90;
        }
        // 원본에 내보내기를 권함(새 파일을 덜 만들고 원본 스프라이트를 가리킴) — 색칠한 단추
        OkButton.Background = AppTheme.AccentBrush;
        OkButton.Foreground = Brushes.White;
        OkButton.FontWeight = FontWeight.Bold;
        // 원본에 할 일이 없으면(모두 원본과 그림이 다름) 원본에 내보내기는 아무것도 바꾸지 않으므로 숨김
        OkButton.IsVisible = docs.Any(d => d.Actions.Count > 0);

        // 본문은 창 높이 안에서 세로 스크롤(고정 크기 창 — DialogBase의 본문 자리를 이 스크롤로 바꿈)
        var root = (DockPanel)Content!;
        root.Children.Remove((Control)Body.Parent!);
        root.Children.Add(new ScrollViewer
        {
            Content = content,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        });
    }

    private static string Format(string format, params object[] args) => string.Format(CultureInfo.CurrentCulture, format, args);

    private static string AtlasText(string atlasName, IReadOnlyList<string> objects)
        => objects.Count == 0
            ? Format(UiStrings.Anim_UnitySourceAtlasNone, atlasName + ".png")
            : Format(UiStrings.Anim_UnitySourceAtlasSome, atlasName + ".png", string.Join(", ", objects.Distinct()));

    private static TextBlock Wrapped(string text) => new()
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
        Foreground = AppTheme.TextBrush,
        Margin = new Thickness(3, 3, 3, 6),
    };

    /// <summary>"할 일 | 내용" 줄들(할 일 칸 폭은 창 전체에서 맞춤, 내용은 창 폭에서 줄 바꿈).</summary>
    private static Grid Rows(IReadOnlyList<(string Step, string Text)> rows)
    {
        var grid = new Grid { Margin = new Thickness(8, 0, 0, 4) };
        grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto) { SharedSizeGroup = "step" });
        grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        for (int i = 0; i < rows.Count; i++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var step = new TextBlock { Text = rows[i].Step, Foreground = AppTheme.DimTextBrush, Margin = new Thickness(3, 2, 12, 2), VerticalAlignment = VerticalAlignment.Top };
            var text = new TextBlock
            {
                Text = rows[i].Text,
                TextWrapping = TextWrapping.Wrap,
                Foreground = AppTheme.TextBrush,
                Margin = new Thickness(3, 2, 3, 2),
            };
            Grid.SetRow(step, i);
            Grid.SetRow(text, i);
            Grid.SetColumn(text, 1);
            grid.Children.Add(step);
            grid.Children.Add(text);
        }
        return grid;
    }
}
