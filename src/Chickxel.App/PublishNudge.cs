using Chickxel.App.Localization;

namespace Chickxel.App;

/// <summary>
/// 기능 제작 쪽마다의 올리기 단추 반짝임: 새로 만든 것(아직 상점에 올리지 않은 것)을 저장하면 단추가 공용 강조 반짝임(<see cref="Sparkle"/>)으로 반짝이고
/// 풍선이 올리기를 권한다(<see cref="UiStrings.Maker_PublishNudgeTip"/>). 누르거나 반짝임이 끝나면 원래 풍선으로 돌아간다. 한 항목은 이번 실행에서 한 번만 권한다.
/// </summary>
internal sealed class PublishNudge
{
    private readonly Button _button;
    private readonly string _tip;
    private readonly Sparkle _sparkle;
    /// <summary>이번 실행에서 이미 권한 항목(에셋·브러시 이름표).</summary>
    private readonly HashSet<string> _invited = new(StringComparer.Ordinal);

    /// <param name="button">올리기 단추(내용을 반짝임으로 감쌈).</param>
    /// <param name="tip">평소 풍선 도움말.</param>
    public PublishNudge(Button button, string tip)
    {
        _button = button;
        _tip = tip;
        _sparkle = Sparkle.Wrap(button);
        _sparkle.Stopped += () => _button.Tip(_tip);
        button.Click += (_, _) => _sparkle.Stop();
    }

    /// <summary>반짝이는 중인지.</summary>
    public bool IsSparkling => _sparkle.IsSparkling;

    /// <summary>
    /// 항목 <paramref name="id"/>를 저장했다: 아직 올리지 않았고(<paramref name="published"/>가 false) 이번 실행에서 처음이면 반짝여 올리기를 권한다.
    /// </summary>
    public void Saved(string id, bool published)
    {
        if (published || !_button.IsEnabled || !_invited.Add(id)) return;
        _sparkle.Start();
        _button.Tip(UiStrings.Maker_PublishNudgeTip);
    }

    /// <summary>반짝임을 바로 멈춘다(다른 항목으로 바꿈 등).</summary>
    public void Stop() => _sparkle.Stop();
}
