using System.Reflection;
using Avalonia.Controls;
using Chickxel.App;

namespace GuideShots;

/// <summary>색 바꾸기용 내보내기 예시(정보 풍선과 같은 그림): 원래 색 → 내보낸 흰색 명암 → 빨강·파랑을 곱한 모습.</summary>
internal static class ExportTintShots
{
    [Shot("screen-export-tint")]
    public static void TintExample(ShotKit k)
    {
        var example = (Control)typeof(SheetExportPages).GetMethod("TintBaseExample", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, null)!;
        var w = new Window
        {
            Width = 420,
            Height = 160,
            Background = AppTheme.PanelBrush,
            Content = new Border { Padding = new Avalonia.Thickness(12), Child = example, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top },
        };
        w.Show();
        try
        {
            k.Settle(400);
            k.SaveControl(example, "screen-export-tint");
        }
        finally
        {
            w.Close();
        }
    }
}
