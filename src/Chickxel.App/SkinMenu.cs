using Avalonia.Threading;
using Chickxel.App.Localization;
using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>
/// 스킨 고르기 메뉴(타임라인 레이어의 스킨 칩·애니메이션 오브젝트의 스킨 칩이 같이 씀): 스킨 목록(라디오) 또는 "미리보기로 보기"를 켜면 그림 카드 묶음,
/// 그 아래 미리보기 켜고 끄기(앱 설정 — 바꾸면 메뉴를 그 모양으로 다시 엶)와 덧붙일 항목.
/// </summary>
internal static class SkinMenu
{
    public const int Thumb = 48, Columns = 6;

    /// <summary>스킨 하나: 보일 이름(첫 스킨이면 "(기본)" 붙임은 부르는 쪽), 지금 입었는지, 고르면 할 일.</summary>
    public sealed record Choice(string Title, bool Active, Action Pick);

    /// <param name="choices">스킨들(차례대로).</param>
    /// <param name="thumbnails">미리보기 카드 그림(스킨 차례 — 미리보기를 켰을 때만 부름, 빈 스킨은 null).</param>
    /// <param name="reopen">미리보기를 켜고 끈 뒤 메뉴를 다시 여는 일.</param>
    /// <param name="extra">맨 아래 덧붙일 항목(스킨 설정… 등).</param>
    public static List<Control> Items(IReadOnlyList<Choice> choices, Func<IReadOnlyList<PixelImage?>> thumbnails, Action reopen, params Control[] extra)
    {
        bool preview = App.Settings.SkinMenuPreview;
        var items = new List<Control>();
        if (preview)
        {
            var thumbs = thumbnails();
            items.Add(PreviewCards.Grid([.. choices.Select((c, i) => new PreviewCards.Card(c.Title, i < thumbs.Count ? thumbs[i] : null, c.Pick, c.Active))], Thumb, Columns));
        }
        else
            foreach (var c in choices)
            {
                var item = new MenuItem { Header = Plain(c.Title), ToggleType = MenuItemToggleType.Radio, IsChecked = c.Active };
                item.Click += (_, _) => Dispatcher.UIThread.Post(c.Pick);
                items.Add(item);
            }
        items.Add(new Separator());
        var toggle = new MenuItem { Header = Plain(UiStrings.Timeline_SkinMenuPreview), ToggleType = MenuItemToggleType.CheckBox, IsChecked = preview };
        toggle.Click += (_, _) =>
        {
            App.Settings.SkinMenuPreview = !preview;
            Dispatcher.UIThread.Post(reopen);
        };
        items.Add(toggle);
        items.AddRange(extra);
        return items;
    }

    /// <summary>메뉴 글자를 그대로 보이는 머리글(스킨 이름의 '_'가 접근 키로 바뀌지 않게).</summary>
    public static TextBlock Plain(string text) => new() { Text = text };
}
