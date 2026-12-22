using Avalonia.Media.Imaging;
using Chickxel.Core.Assets;
using Chickxel.Core.Community;
using Chickxel.App.Localization;

namespace Chickxel.App.Ai;

/// <summary>
/// AI가 권하는 상점 에셋 카드(채팅 입력란 위): 묻는 글, AI가 든 까닭, 미리보기, 요약, 받기·안 받기 단추, 그 아래 홈페이지에서 보기.
/// 단추를 눌러야만 답한다(Enter로 받지 않음).
/// </summary>
internal sealed class StoreOfferPanel : Border
{
    private readonly Action<bool?> _answer;
    private bool _answered;

    internal StoreOfferPanel(StoreAssetOffer offer, Action<bool?> answer)
    {
        _answer = answer;
        StyleCard(this);
        var entry = offer.Entry;
        bool brush = entry.Kinds.ContainsKey(AssetKinds.Brush);
        var title = new TextBlock
        {
            Text = UiStrings.FormatAiStore_OfferTitle(kind: brush ? UiStrings.AiStore_KindBrush : UiStrings.AiStore_KindEffect, name: entry.DisplayName),
            TextWrapping = TextWrapping.Wrap, FontWeight = FontWeight.SemiBold, Foreground = AppTheme.TextBrush,
        };
        var body = new StackPanel { Spacing = 6, Children = { title } };
        if (offer.Reason.Length > 0) body.Children.Add(Dim(offer.Reason));
        if (Preview(offer.Preview) is { } image) body.Children.Add(image);
        if (entry.DisplaySummary.Length > 0) body.Children.Add(Dim(entry.DisplaySummary));
        var download = Ui.Button(VectorIcon.Download, UiStrings.AiStore_Download, (_, _) => Answer(true));
        download.Classes.Add("accent");
        body.Children.Add(new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { download, Ui.Button(UiStrings.AiStore_NoThanks, (_, _) => Answer(false)) },
        });
        body.Children.Add(WebPageButton(entry.Id));
        Child = body;
    }

    private void Answer(bool? value)
    {
        if (_answered) return;
        _answered = true;
        IsEnabled = false;
        _answer(value);
    }

    /// <summary>패키지 미리보기(작은 그림은 정수 배로 키워 최대 256×128, 계단 그대로). 읽을 수 없으면 null.</summary>
    private static Control? Preview(byte[]? png)
    {
        if (png is null) return null;
        Bitmap bitmap;
        try { bitmap = new Bitmap(new MemoryStream(png)); }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or NotSupportedException or IOException) { return null; }
        double w = bitmap.PixelSize.Width, h = bitmap.PixelSize.Height;
        double scale = Math.Max(1, Math.Floor(Math.Min(256 / w, 128 / h)));
        if (w * scale > 256 || h * scale > 128) scale = Math.Min(256 / w, 128 / h);
        var image = new Image { Source = bitmap, Width = w * scale, Height = h * scale, HorizontalAlignment = HorizontalAlignment.Left };
        RenderOptions.SetBitmapInterpolationMode(image, BitmapInterpolationMode.None);
        return new Border { Background = AppTheme.InputBrush, CornerRadius = new CornerRadius(4), Padding = new Thickness(4), HorizontalAlignment = HorizontalAlignment.Left, Child = image };
    }

    /// <summary>홈페이지의 패키지 쪽을 여는 단추.</summary>
    internal static Control WebPageButton(string packageId)
    {
        var url = AppCommunity.Client.PackagePageUrl(packageId);
        var button = Ui.Button(VectorIcon.ExternalLink, UiStrings.AiStore_WebPage, (s, _) => AppCommunity.Open(s as Visual, url)).Tip(url.AbsoluteUri);
        button.HorizontalAlignment = HorizontalAlignment.Left;
        return button;
    }

    internal static void StyleCard(Border card)
    {
        card.Background = AppTheme.BackBrush;
        card.BorderBrush = AppTheme.BorderBrush;
        card.BorderThickness = new Thickness(1);
        card.CornerRadius = new CornerRadius(5);
        card.Padding = new Thickness(10, 8);
        card.Margin = new Thickness(8, 4);
    }

    internal static TextBlock Dim(string text) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize,
    };
}

/// <summary>
/// AI가 받은 에셋으로 다 그린 뒤 묻는 카드: "에셋이 마음에 드셨나요?" + 받은 에셋 이름, 좋아요(로그인 필요 — 받은 패키지마다 좋아요)·닫기.
/// </summary>
internal sealed class StoreFeedbackPanel : Border
{
    internal StoreFeedbackPanel(Window owner, IReadOnlyList<(string PackageId, string Name)> downloads, Action close)
    {
        StoreOfferPanel.StyleCard(this);
        var title = new TextBlock
        {
            Text = UiStrings.AiStore_FeedbackTitle, TextWrapping = TextWrapping.Wrap, FontWeight = FontWeight.SemiBold, Foreground = AppTheme.TextBrush,
        };
        var status = StoreOfferPanel.Dim("");
        status.IsVisible = false;
        Button? like = null;
        like = Ui.Button(VectorIcon.Heart, UiStrings.AiStore_Like, async (_, _) =>
        {
            like!.IsEnabled = false;
            if (await AppCommunity.RequireUserAsync(owner, UiStrings.AiStore_LikeSignIn) is null)
            {
                like.IsEnabled = true;
                return;
            }
            try
            {
                foreach (var (id, _) in downloads) await AppCommunity.Client.LikeAssetAsync(id, like: true);
                status.Text = UiStrings.AiStore_Liked;
                status.IsVisible = true;
            }
            catch (CommunityException ex)
            {
                status.Text = UiStrings.FormatAiStore_LikeFailed(error: ex.DisplayText);
                status.IsVisible = true;
                like.IsEnabled = true;
            }
        });
        like.Classes.Add("accent");
        Child = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                title,
                StoreOfferPanel.Dim(string.Join(", ", downloads.Select(d => d.Name))),
                new WrapPanel { Orientation = Orientation.Horizontal, Children = { like, Ui.Button(UiStrings.AiStore_Close, (_, _) => close()) } },
                status,
            },
        };
    }
}
