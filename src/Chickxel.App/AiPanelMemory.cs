namespace Chickxel.App;

/// <summary>
/// 도구 AI 칸(기능 제작의 효과·붓 모양·브러시, 3D 모델, VFX)을 열어 둘지 기억한다: 처음에는 열린 채로 시작하고, 사용자가 닫으면 그것을 기억해
/// 다음에 그 도구를 열 때도 닫힌 채(다시 열면 다시 열린 채)로 시작한다(<see cref="AppSettings.AiPanelsClosed"/>). 열고 닫는 길(AI 단추·위 막대 AI 단추·칸의 닫기)은
/// 모두 그 칸의 AI 단추를 켜고 끄므로 단추 하나만 지켜본다. AI 서버를 시작하지 못해 저절로 닫는 것은 <see cref="CloseQuietly"/>로 — 기억하지 않는다.
/// </summary>
internal static class AiPanelMemory
{
    public const string EffectMaker = "EffectMaker", TipMaker = "TipMaker", BrushMaker = "BrushMaker", ModelMaker = "ModelMaker", Vfx = "Vfx";

    /// <summary>저절로 닫는 중인 단추(그 바뀜은 기억하지 않음).</summary>
    private static readonly HashSet<ToggleButton> s_quiet = [];

    /// <summary>그 칸을 열어 두고 시작할지(사용자가 닫아 두지 않았으면 true).</summary>
    public static bool ShouldOpen(string key) => App.Settings.AiPanelsClosed?.Contains(key) != true;

    /// <summary>AI 단추를 켜고 끌 때마다 열림·닫힘을 기억한다.</summary>
    public static void Track(ToggleButton toggle, string key)
    {
        toggle.IsCheckedChanged += (_, _) =>
        {
            if (s_quiet.Contains(toggle)) return;
            bool open = toggle.IsChecked == true;
            if (open == ShouldOpen(key)) return;
            var settings = App.Settings;
            if (open) settings.AiPanelsClosed?.Remove(key);
            else (settings.AiPanelsClosed ??= []).Add(key);
            settings.Save();
        };
    }

    /// <summary>기억을 바꾸지 않고 칸을 닫는다(AI 서버를 시작하지 못함 등).</summary>
    public static void CloseQuietly(ToggleButton toggle)
    {
        s_quiet.Add(toggle);
        try
        {
            toggle.IsChecked = false;
        }
        finally
        {
            s_quiet.Remove(toggle);
        }
    }
}
