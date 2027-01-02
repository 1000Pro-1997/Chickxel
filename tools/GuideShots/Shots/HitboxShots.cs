using Avalonia;
using Avalonia.Controls;
using Chickxel.App;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using SdPoint = System.Drawing.Point;
using SdRect = System.Drawing.Rectangle;

namespace GuideShots;

/// <summary>히트박스 쪽 그림과 도구 막대의 캔버스 크기·레이어 전체 변형 단추.</summary>
public static class HitboxShots
{
    /// <summary>기사 병아리가 검을 앞으로 뻗은 공격 프레임: ① 검 자리의 상자 ② 검 끝의 액션 포인트 ③ 도구 설정의 히트박스 묶음.</summary>
    [Shot("screen-regions")]
    public static void Regions(ShotKit k)
    {
        var m = k.Main(AttackDocument(k), width: 1400, height: 900);
        ShotKit.Call(m, "SetPixelGrid", false);
        var ctx = ToolFileHelp.Ctx(m);
        ctx.SetCurrent(0, 1);
        ctx.ShowPivotOff(m);
        ToolFileHelp.Tool(k, "영역");
        ctx.SelectRegion(0);
        k.Settle(400);
        Rect Px(double x, double y, double w, double h) => new(ToolFileHelp.At(m, x, y), ToolFileHelp.At(m, x + w, y + h));
        var tip = ToolFileHelp.At(m, TipX, TipY);
        k.Save(m, crop: ToolFileHelp.CanvasAndOptions(m, 24), marks:
        [
            Px(Blade.X, Blade.Y, Blade.Width, Blade.Height).Inflate(new Thickness(8, 26, 8, 8)),
            new Rect(tip.X - 14, tip.Y - 22, 86, 38),
            ToolFileHelp.OptionsRect(m, 0),
        ]);
    }

    /// <summary>도구 막대 아래쪽: ⑧ 캔버스 크기 ⑨ 레이어 전체 변형(쪽 첫 그림의 ①~⑦에 이어서).</summary>
    [Shot("screen-toolbar-size")]
    public static void SizeButtons(ShotKit k)
    {
        var m = k.Main(ToolFileHelp.Sample(k), width: 1400, height: 1040);
        k.Settle(300);
        Rect B(string name) => ShotKit.Bounds(ShotKit.Get<Control>(m, name), m);
        var (canvas, layer) = (B("_tbCanvasSize"), B("_tbLayerSize"));
        var slot = ShotKit.Bounds(ShotKit.Get<List<ToolSlotButton>>(m, "_toolSlots")[^3], m);
        static Rect Side(Rect r) => r.Inflate(new Thickness(18, 1, 1, 1));
        k.Save(m, crop: new Rect(canvas.X - 34, slot.Y - 6, canvas.Width + 68, B("_tbRevert").Bottom - slot.Y + 14),
            marks: [Side(canvas), Side(layer)], firstNumber: 8);
    }

    private static readonly SdRect Blade = new(20, 9, 11, 6);
    private const int TipX = 30, TipY = 12;

    private static void ShowPivotOff(this EditorContext _, MainForm m) => ShotKit.Get<PixelCanvas>(m, "_canvas").ShowPivot = false;

    /// <summary>두 프레임(서 있기·공격) 기사 병아리 문서. 마스코트 몸·투구에 직접 그린 검(<see cref="ChangelogClips.DrawSword"/>)을 세우고, 공격 프레임에서는 눕힌다.</summary>
    private static string AttackDocument(ShotKit k)
    {
        string Mascot(string name) => Path.Combine(ShotKit.Root, "docs", "assets", "mascot", name + ".png");
        var body = PngIO.Load(Mascot("chick-original"));
        var helmet = PngIO.Load(Mascot("chick-knight")).Crop(new SdRect(0, 0, body.Width, 7));
        var sword = ChangelogClips.DrawSword();
        var p = new SpriteProject(34, 20);
        p.AddFrame(1);
        for (int f = 0; f < 2; f++)
        {
            var img = new PixelImage(34, 20);
            Put(img, body, new SdPoint(3, 5));
            Put(img, helmet, new SdPoint(3, 2));
            if (f == 0) Put(img, sword, new SdPoint(17, 3));
            else
                for (int y = 0; y < sword.Height; y++)
                    for (int x = 0; x < sword.Width; x++)
                        if (sword.Get(x, y) is { A: > 0 } c) img.Set(17 + sword.Height - 1 - y, 10 + x, c);
            p.SetCel(0, f, img);
        }
        p.AddRegion("attack", RegionKind.Box, 1, new RegionShape(Blade));
        p.AddRegion("sword tip", RegionKind.Point, 1, RegionShape.At(TipX, TipY));
        var path = Path.Combine(k.WorkDir, "chick knight" + SpriteProject.FileExtension);
        ProjectIO.Save(p, path, null);
        return path;
    }

    private static void Put(PixelImage to, PixelImage from, SdPoint at)
    {
        for (int y = 0; y < from.Height; y++)
            for (int x = 0; x < from.Width; x++)
                if (from.Get(x, y) is { A: > 0 } c) to.Set(at.X + x, at.Y + y, c);
    }
}
