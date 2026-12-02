using Avalonia.Input;
using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>
/// 그림 카드 묶음 메뉴 항목(스킨 칩 메뉴의 미리보기, 픽셀로 3D의 '그리기 탭에 열린 그림 가져오기'): 카드마다 그림(가까운 픽셀로 칸에 맞춤) + 이름,
/// 고른 것은 강조 테두리. 카드를 누르면 메뉴를 닫고 그 일을 한다. 고를 수 없는 카드(<see cref="Card.Pick"/>가 null)는 흐리게(풍선에 까닭).
/// 메뉴 항목 하나로 넣되 모양은 카드 묶음만(항목 강조 없음).
/// </summary>
internal static class PreviewCards
{
    public sealed record Card(string Title, PixelImage? Image, Action? Pick, bool Active = false, string? Tip = null);

    public static MenuItem Grid(IReadOnlyList<Card> cards, int thumb = 48, int columns = 6)
    {
        double cardWidth = thumb + 12;
        var grid = new WrapPanel { Orientation = Orientation.Horizontal, MaxWidth = columns * (cardWidth + 4), Margin = new Thickness(4, 2) };
        foreach (var c in cards)
        {
            var image = new Image { Source = ImageUtil.MakeThumbnail(c.Image ?? new PixelImage(1, 1), thumb), Width = thumb, Height = thumb };
            RenderOptions.SetBitmapInterpolationMode(image, BitmapInterpolationMode.None);
            bool enabled = c.Pick is not null;
            var card = new Border
            {
                Width = cardWidth,
                Margin = new Thickness(2),
                Padding = new Thickness(4, 4, 4, 2),
                CornerRadius = new CornerRadius(3),
                BorderThickness = new Thickness(c.Active ? 2 : 1),
                BorderBrush = c.Active ? AppTheme.AccentBrush : AppTheme.BorderBrush,
                Background = Brushes.Transparent,
                Opacity = enabled ? 1 : 0.45,
                Cursor = enabled ? new Cursor(StandardCursorType.Hand) : Cursor.Default,
                Child = new StackPanel
                {
                    Children =
                    {
                        image,
                        new TextBlock
                        {
                            Text = c.Title,
                            FontSize = AppTheme.SmallFontSize,
                            Foreground = c.Active ? AppTheme.TextBrush : AppTheme.DimTextBrush,
                            FontWeight = c.Active ? FontWeight.Bold : FontWeight.Normal,
                            TextTrimming = TextTrimming.CharacterEllipsis,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            Margin = new Thickness(0, 2, 0, 0),
                        },
                    },
                },
            }.Tip(c.Tip ?? c.Title);
            ToolTip.SetShowOnDisabled(card, true);
            if (c.Pick is { } pick)
            {
                card.PointerEntered += (_, _) => card.Background = AppTheme.HoverBrush;
                card.PointerExited += (_, _) => card.Background = Brushes.Transparent;
                card.PointerReleased += (_, e) =>
                {
                    if (e.InitialPressMouseButton != MouseButton.Left) return;
                    PopupMenus.CloseAll();
                    Dispatcher.UIThread.Post(pick);
                };
            }
            grid.Children.Add(card);
        }
        return new MenuItem { Template = new Avalonia.Controls.Templates.FuncControlTemplate<MenuItem>((_, _) => grid), Focusable = false };
    }
}
