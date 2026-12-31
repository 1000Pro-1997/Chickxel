using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using Chickxel.App;
using Chickxel.Core.Assets;
using static GuideShots.ScreenDemo;

namespace GuideShots;

/// <summary>
/// VFX 장(가이드 <c>vfx</c>): 기능 제작의 VFX 쪽(따로 뜬 기능 제작 창 안), 미리보기 막대, VFX 내보내기 창.
/// 기본 VFX(받은 공식 VFX)를 열어 찍고, AI 칸은 닫는다. 형식이 internal이라 VFX 화면은 리플렉션으로 다룬다.
/// </summary>
internal static class VfxGuideShots
{
    /// <summary>기능 제작을 따로 뜬 창으로 열고 VFX 쪽을 보인 뒤 기본 VFX <paramref name="preset"/>을 연다.</summary>
    private static (MainForm Main, EffectMakerWindow Maker, object Vfx) OpenVfx(ShotKit k, string preset)
    {
        var main = k.Main();
        EffectMakerWindow.Open(main, Ctx(main), docked: false);
        k.Settle(300);
        var maker = k.Windows.OfType<EffectMakerWindow>().Single();
        ShotKit.Get<ToggleButton>(maker, "_aiToggle").IsChecked = false;
        k.Settle(200);
        ShotKit.Call(maker, "ShowPage", (int)MakerPage.Vfx);
        k.Settle(800);
        var vfx = ShotKit.Get<object>(main, "CurrentVfxWorkspace");
        ShotKit.Get<ToggleButton>(vfx, "_aiToggle").IsChecked = false;
        k.Settle(300);
        // 목록에서 고른다(사용자가 누른 것과 같은 길)
        var list = ShotKit.Get<ListBox>(vfx, "_list");
        var entry = list.Items.OfType<AssetEntry>().FirstOrDefault(e => e.Id == OfficialVfx.Prefix + preset || e.Id == OfficialVfx.Prefix + preset + "." + preset)
            ?? throw new InvalidOperationException("VFX not in list: " + preset + " (" + string.Join(", ", list.Items.OfType<AssetEntry>().Select(e => e.Id)) + ")");
        list.SelectedItem = entry;
        k.Settle(1200);
        return (main, maker, vfx);
    }

    /// <summary>
    /// VFX 쪽 전체: 기본 VFX "Explosion"을 연 모습.
    /// ① VFX 목록 ② 방출기 목록 ③ 미리보기 막대 ④ 미리보기 ⑤ 설정 ⑥ 내보내기 단추.
    /// </summary>
    [Shot("vfx-page")]
    public static void Page(ShotKit k)
    {
        var (_, maker, vfx) = OpenVfx(k, "explosion");
        var list = ShotKit.Get<ListBox>(vfx, "_list");
        var emitters = ShotKit.Get<ListBox>(vfx, "_emitters");
        var preview = ShotKit.Get<Control>(vfx, "_preview");
        var center = (DockPanel)preview.Parent!.Parent!;
        var bar = center.Children[0];
        var panel = ShotKit.Get<Control>(vfx, "_panel");
        var settings = panel.FindAncestorOfType<ScrollViewer>() ?? panel;
        var export = ShotKit.FindText(maker, "Export…", ancestorControl: true);
        k.Save(maker, marks: [list.Parent!.Parent as Control ?? list, emitters.Parent!.Parent as Control ?? emitters, bar, preview.Parent as Control ?? preview, settings, export]);
    }

    /// <summary>
    /// 미리보기 막대와 미리보기: 기본 VFX "Sword Trail"(휘두르기 — 병아리가 롱소드를 휘두르며 리본이 그려짐).
    /// ① 모습 고르기 ② 재생 ③ 보기 ④ 움직임 미리보기 ⑤ 참고 그림 ⑥ 파티클 수·시간.
    /// </summary>
    [Shot("vfx-preview")]
    public static void Preview(ShotKit k)
    {
        var (_, maker, vfx) = OpenVfx(k, "sword-trail");
        k.Settle(700);
        var preview = ShotKit.Get<Control>(vfx, "_preview");
        var center = (DockPanel)preview.Parent!.Parent!;
        var bar = (Panel)center.Children[0];
        Control At(int i) => bar.Children[i];
        // 막대 차례: 모습, |, 재생, 처음부터, 되풀이, |, 배율, 바탕, 격자, 원점, |, 움직임 아이콘, 움직임, 소품, 빠르기, |, 참고 그림, x, y, 정보박스, 파티클 수
        Rect Span(int from, int to)
        {
            var a = ShotKit.Bounds(At(from), maker);
            var b = ShotKit.Bounds(At(to), maker);
            return a.Union(b).Inflate(2);
        }
        var readout = ShotKit.Get<Control>(vfx, "_readout");
        k.SaveControl(center, marks: [Span(0, 0), Span(2, 4), Span(6, 9), Span(12, 14), Span(16, 19), readout]);
    }

    /// <summary>
    /// VFX 내보내기 창: 기본 VFX "Dash Afterimage"를 Unity로, 픽셀 버전을 켠 모습(잔상 방출기 때문에 달라지는 점 상자가 보임). 폴더는 예시 Unity 프로젝트의 Assets/VFX.
    /// ① 대상 ② 위치 ③ 픽셀 버전 ④ 만들 파일 ⑤ 달라지는 점.
    /// </summary>
    [Shot("vfx-export")]
    public static void Export(ShotKit k)
    {
        var (_, _, vfx) = OpenVfx(k, "dash-afterimage");
        // 예시 Unity 프로젝트(ProjectSettings가 있어 Assets 안으로 보임)
        Directory.CreateDirectory(Path.Combine(k.WorkDir, "ProjectSettings"));
        string folder = Path.Combine(k.WorkDir, "Assets", "VFX");
        Directory.CreateDirectory(folder);
        k.Dialog(() => ShotKit.Call(vfx, "Export"), w =>
        {
            var text = ShotKit.Get<TextBox>(w, "_folder");
            text.Text = folder;
            k.Settle(300);
            var groups = ShotKit.All<GroupBox>(w).Where(g => g.IsVisible).ToList();
            k.Save(w, marks: [.. groups.Take(5)]);
        });
    }
}
