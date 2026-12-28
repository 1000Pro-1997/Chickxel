using Chickxel.App.Localization;
using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>
/// 사용자 데이터 고치기(레이어): 게임 코드가 읽을 자유로운 글을 여러 줄로 적는다(Aseprite 형식 JSON의 <c>data</c>로 내보냄).
/// 입력란의 Enter는 줄 바꿈이고, 확인은 단추로만 한다.
/// </summary>
public sealed class UserDataDialog : DialogBase
{
    private readonly TextBox _text;

    public UserDataDialog(string title, string value) : base(title)
    {
        _text = new TextBox
        {
            Text = value,
            Width = 360,
            Height = 120,
            Margin = new Thickness(3),
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MaxLength = Region.MaxUserDataLength,
        };
        var prompt = Ui.Label(UiStrings.UserData_Prompt);
        prompt.TextWrapping = TextWrapping.Wrap;
        prompt.MaxWidth = 360;
        Body.Children.Add(prompt);
        Body.Children.Add(_text);
        Opened += (_, _) => _text.Focus();
    }

    public string Value => _text.Text ?? "";

    /// <summary>글을 받는다(비우고 확인하면 빈 글 = 없앰). 취소하면 null.</summary>
    public static string? Ask(Visual? owner, string title, string value)
    {
        var dlg = new UserDataDialog(title, value);
        return dlg.ShowDialog(owner) == DialogResult.OK ? dlg.Value : null;
    }
}
