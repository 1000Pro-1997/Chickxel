using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Chickxel.App.Localization;
using Chickxel.Core.Vfx;

namespace Chickxel.App;

/// <summary>
/// VFX 모습 고르기(Chickxel · Unity · Godot — 미리보기가 그 엔진으로 내보낸 효과가 보이는 대로 흉내 냄): 하나만 눌리는 글자 단추 셋 + 정보박스.
/// 앱 설정 하나(<see cref="AppSettings.VfxLook"/>)를 VFX 탭·애니메이션 탭이 함께 쓰고, 한쪽에서 바꾸면 화면에 붙은 다른 고르기도 따라 바뀐다.
/// </summary>
internal static class VfxLookPicker
{
    private static event Action? Changed;

    public static VfxLook Current => App.Settings.VfxLook;

    private static void Set(VfxLook look)
    {
        if (App.Settings.VfxLook == look) return;
        App.Settings.VfxLook = look;
        App.Settings.Save();
        Changed?.Invoke();
    }

    /// <summary>
    /// 고르기 막대. <paramref name="apply"/>는 모습이 바뀔 때(어느 탭에서 바꿨든)와 화면에 붙을 때 지금 모습으로 불린다 — 화면에 붙어 있는 동안만 듣는다.
    /// </summary>
    public static Control Create(Action<VfxLook> apply)
    {
        var looks = Enum.GetValues<VfxLook>();
        var buttons = new ToggleButton[looks.Length];
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        void Sync()
        {
            for (int i = 0; i < buttons.Length; i++) buttons[i].IsChecked = looks[i] == Current;
            apply(Current);
        }
        for (int i = 0; i < looks.Length; i++)
        {
            var look = looks[i];
            var button = new ToggleButton
            {
                Content = look.ToString(),
                Padding = new Thickness(6, 2),
                MinHeight = 0,
                Focusable = false,
                VerticalAlignment = VerticalAlignment.Center,
            }.Tip(look switch
            {
                VfxLook.Unity => UiStrings.VfxLook_UnityTip,
                VfxLook.Godot => UiStrings.VfxLook_GodotTip,
                _ => UiStrings.VfxLook_ChickxelTip,
            });
            // 눌린 단추를 다시 눌러도 눌린 채(하나는 늘 골라져 있음)
            button.Click += (_, _) =>
            {
                Set(look);
                Sync();
            };
            buttons[i] = button;
            row.Children.Add(button);
        }
        var badge = Ui.InfoBadge(UiStrings.VfxLook_Info);
        badge.VerticalAlignment = VerticalAlignment.Center;
        badge.Margin = new Thickness(3, 0, 0, 0);
        row.Children.Add(badge);
        Action handler = Sync;
        row.AttachedToVisualTree += (_, _) =>
        {
            Changed += handler;
            Sync();
        };
        row.DetachedFromVisualTree += (_, _) => Changed -= handler;
        return row;
    }
}
