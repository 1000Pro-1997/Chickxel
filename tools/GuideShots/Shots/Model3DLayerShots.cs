using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Chickxel.App;
using Chickxel.App.Localization;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;
using static GuideShots.ScreenDemo;
using Point = Avalonia.Point;
using Vector = Avalonia.Vector;

namespace GuideShots;

/// <summary>
/// 3D 오브젝트 레이어(3D 장 'model-layer' 쪽, 타임라인 장의 보라 3D 줄): 하늘·잔디 배경 위에 병아리 모델(<see cref="ModelSample.Chick"/>)을 3D 오브젝트 레이어로 넣은 문서.
/// 번호는 쪽(h3)마다 이어진다.
/// </summary>
internal static class Model3DLayerShots
{
    private const int DocW = 80, DocH = 64, LayerSize = 48, Zoom = 5;
    // TimelinePanel.TimelineGrid의 배치(ScreenTimelineShots와 같음): 이름 칸 폭, 태그 띠·머리글 높이, 셀 크기.
    private const int NameW = 270, TagH = 20, HeadH = 30, CellH = 36, CellW = 42;

    private static PixelCanvas Canvas(MainForm m) => ShotKit.Get<PixelCanvas>(m, "_canvas");

    /// <summary>하늘(위)·잔디(아래) 배경 PNG.</summary>
    private static string Backdrop(ShotKit k)
    {
        var img = new PixelImage(DocW, DocH);
        for (int y = 0; y < DocH; y++)
            for (int x = 0; x < DocW; x++)
            {
                Color32 c = y >= DocH - 12
                    ? ((x + y) % 7 == 0 ? new Color32(78, 150, 72) : new Color32(98, 172, 84))
                    : new Color32((byte)(150 + y), (byte)(196 + y / 2), 236);
                img.Pixels[y * DocW + x] = c;
            }
        var path = Path.Combine(k.WorkDir, "Scene.png");
        PngIO.Save(img, path);
        return path;
    }

    /// <summary>
    /// 배경 문서(4프레임)를 열고 병아리 3D 오브젝트 레이어를 넣어 고른 메인 창. 프레임 2~4는 병아리가 세로축으로 45°씩 더 돈다.
    /// 파일·팔레트 칸을 접고(도구 막대 바로 옆이 캔버스) 캔버스를 <see cref="Zoom"/>배로.
    /// </summary>
    private static (MainForm M, Layer Layer) Open(ShotKit k, int width = 1000, int height = 820, int bottom = 200)
    {
        App.Settings.BottomHeight = bottom;
        App.Settings.ShowPivot = false;
        var m = k.Main(Backdrop(k), width: width, height: height);
        ToolFileHelp.HideFiles(k, m);
        ShotKit.Call(m, "SetPaletteVisible", false, false);
        var ctx = Ctx(m);
        var p = Project(m);
        ctx.Structural(() =>
        {
            p.SetLayerProperties(0, name: "Background");
            for (int i = 0; i < 3; i++) p.DuplicateFrame(0);
        });
        var settings = new ModelRenderSettings { Width = LayerSize, Height = LayerSize, OutlineOuter = true };
        var model = ModelObject.Create(ModelSource.FromFile(ModelSample.Chick(k.WorkDir)), settings);
        Layer? layer = null;
        ctx.Structural(() => layer = p.AddModelLayer(model, new System.Drawing.Size(LayerSize, LayerSize), name: "chick",
            offset: new System.Drawing.Point((DocW - LayerSize) / 2, DocH - LayerSize - 6)));
        int li = p.IndexOf(layer!);
        for (int f = 1; f < p.Frames.Count; f++)
        {
            ctx.SetCurrent(li, f);
            float yaw = 45 * f;
            ctx.EditModelTransforms((_, t) => t with { Rotation = new Vector3(0, yaw, 0) });
        }
        ctx.SetCurrent(li, 0);
        ShotKit.Call(m, "UpdateToolUi");
        // 3D 레이어를 고르면 캔버스가 그 레이어 화면(레이어 크기에 맞춤)이 되므로 가라앉은 뒤 확대를 맞춘다
        k.Settle(500);
        Canvas(m).SetZoom(Zoom);
        k.Settle(300);
        return (m, layer!);
    }

    /// <summary>캔버스 좌표 → 창 좌표.</summary>
    private static Point ToWindow(MainForm m, Point canvas) => Canvas(m).TranslatePoint(canvas, m) ?? throw new InvalidOperationException("canvas not attached");

    /// <summary>돌리기 손잡이 가운데(캔버스 좌표)와 손잡이 객체.</summary>
    private static (Point Center, object Orbit) OrbitOf(MainForm m, Layer layer)
    {
        var c = Canvas(m);
        var p = Project(m);
        var center = (Point?)ShotKit.Call(c, "SyncOrbit", layer, p.GetModelTransform(layer, Ctx(m).CurrentFrame), null) ?? throw new InvalidOperationException("no orbit");
        return (center, ShotKit.Get<object>(c, "_orbit"));
    }

    /// <summary>돌리기 손잡이에서 <paramref name="id"/>(yaw · pitch · roll · axis:…)에 닿는 캔버스 점 하나(가운데에서 <paramref name="angle"/> 방향 쪽 먼저).</summary>
    private static Point FindHit(MainForm m, Layer layer, string id, double angle)
    {
        var (center, orbit) = OrbitOf(m, layer);
        for (double turn = 0; turn < Math.PI; turn += 0.05)
            foreach (double a in new[] { angle + turn, angle - turn })
                for (double r = 60; r <= 165; r += 1)
                {
                    var pt = new Point(center.X + r * Math.Cos(a), center.Y - r * Math.Sin(a));
                    if ((string)ShotKit.Call(orbit, "Hit", pt, center)! == id) return pt;
                }
        throw new InvalidOperationException("no hit " + id);
    }

    /// <summary>도구를 바꾸고 화면이 가라앉기를 기다린다.</summary>
    private static void UseTool(ShotKit k, MainForm m, ModelTool tool)
    {
        Ctx(m).ModelTool = tool;
        ShotKit.Call(m, "UpdateToolUi");
        k.Settle(400);
    }

    /// <summary>레이어 영역(점선)의 창 좌표 — 3D 레이어를 고르면 캔버스가 그 레이어 화면이라 레이어 왼쪽 위가 0,0.</summary>
    private static Rect LayerRect(MainForm m, Layer layer)
        => new(ToolFileHelp.At(m, 0, 0), ToolFileHelp.At(m, layer.PartSize.Width, layer.PartSize.Height));

    [Shot("model-layer")]
    public static void Layer3D(ShotKit k)
    {
        var (m, layer) = Open(k);
        var tools = ShotKit.Get<Control>(m, "_modelToolBar");

        // 1: 3D 옮기기 — 도구 막대의 3D 도구, 레이어 점선, 축 화살표와 가운데 네모
        UseTool(k, m, ModelTool.Move);
        var sprite = LayerRect(m, layer).Inflate(new Thickness(0, 50, 60, 40));
        var cw = ToWindow(m, OrbitOf(m, layer).Center);
        var bar = ShotKit.Bounds(tools, m);
        const double arm = 56 + 10; // Gizmo.Arm(축 화살표 길이) + 촉
        // 번호 동그라미가 3D 옮기기 단추를 가리지 않게 표시를 위로 늘리고 그만큼 위를 더 담는다
        var crop = new Rect(new Point(bar.X - 8, bar.Y - 24), new Point(sprite.Right, Math.Max(bar.Bottom + 8, sprite.Bottom)));
        k.Save(m, "model-layer", crop: crop, marks:
        [
            bar.Inflate(new Thickness(2, 20, 2, 2)),
            LayerRect(m, layer).Inflate(2),
            new Rect(cw.X - arm, cw.Y - arm, arm * 2, arm * 2),
        ]);

        // 2: 3D 돌리기 — 공용 돌리기 고리·축 표시·해·앞뒤 막대
        UseTool(k, m, ModelTool.Rotate);
        var (center, orbit) = OrbitOf(m, layer);
        cw = ToWindow(m, center);
        Rect At(double dx, double dy, double w, double h) => new(cw.X + dx, cw.Y + dy, w, h);
        var yaw = ToWindow(m, FindHit(m, layer, "yaw", 0));
        var roll = ToWindow(m, FindHit(m, layer, "roll", Math.PI / 4));
        var pitch = ToWindow(m, FindHit(m, layer, "pitch", -Math.PI / 3));
        var sun = ToWindow(m, (Point)ShotKit.Call(orbit, "SunPoint", center)!);
        var around = new Rect(cw.X - 190, cw.Y - 172, 352, 344);
        k.Save(m, "model-layer-2", crop: around, marks:
        [
            new Rect(yaw.X - 12, yaw.Y - 12, 24, 24),
            new Rect(pitch.X - 12, pitch.Y - 12, 24, 24),
            new Rect(roll.X - 12, roll.Y - 12, 24, 24),
            At(-122 - 34, 121 - 34, 68, 68),
            new Rect(sun.X - 16, sun.Y - 16, 32, 32),
            At(-156 - 22, -119 - 30, 44, 71 + 119 + 46),
        ], firstNumber: 4);

        // 3: 도구 설정의 3D 오브젝트 묶음
        var opts = ToolFileHelp.Options(m);
        Rect Of(string field) => ShotKit.Bounds(ShotKit.Get<Control>(opts, field), m);
        var box = ShotKit.Get<Control>(opts, "_modelBox");
        var reset = ShotKit.FindText(box, UiStrings.Model3D_ResetTransform, ancestorControl: true);
        var settings = ShotKit.FindText(box, UiStrings.Model3D_Settings, ancestorControl: true);
        k.SaveControl(box, "model-layer-3", marks:
        [
            Of("_modelScope").Inflate(1),
            Of("_modelPosX").Union(Of("_modelPivotZ")),
            Of("_modelLight").Inflate(1),
            ShotKit.Bounds(reset, m).Union(Of("_modelCopyPrevious")),
            ShotKit.Bounds(settings, m),
        ], firstNumber: 10);

        // 4: 타임라인 레이어 이름 우클릭 — 3D 모델 다시 열기 · 픽셀 레이어로 바꾸기
        var name = GridRect(m, 0, RowY(0), NameW, CellH);
        var at = At2(m, 60, RowY(0) + CellH / 2.0);
        k.Click(m, at);
        k.Click(m, at, MouseButton.Right, settleMs: 450);
        var reopen = MenuItemOf(UiStrings.Model3D_MenuReopen);
        var convert = MenuItemOf(UiStrings.Model3D_MenuToPixels);
        var area = name;
        if (ScreenTimelineShots.PopupArea(m) is { } menu) area = area.Union(menu);
        k.Save(m, "model-layer-4", crop: area.Inflate(12).Intersect(new Rect(m.ClientSize)), marks:
        [
            ScreenTimelineShots.PadLeft(ScreenTimelineShots.InWindow(m, reopen), 26),
            ScreenTimelineShots.PadLeft(ScreenTimelineShots.InWindow(m, convert), 26),
        ], firstNumber: 15);
        PopupMenus.CloseAll();
        k.Settle(200);
    }

    /// <summary>
    /// 타임라인의 3D 오브젝트 레이어 줄(옅은 보라 바탕·보라 정육면체 아이콘, 번호 없음 — 타임라인 기본 그림의 번호와 별개): 4번째 프레임 셀은 지워 둠(그 프레임에서만 안 보임).
    /// </summary>
    [Shot("screen-timeline-model3d")]
    public static void TimelineRow(ShotKit k)
    {
        var (m, _) = Open(k, bottom: 260);
        // 4번째 프레임 3D 셀을 골라 Delete — 그 프레임에서만 비고 변형 값은 남는다
        k.Click(m, At2(m, NameW + 3 * CellW + CellW / 2.0, RowY(0) + CellH / 2.0));
        k.Key(m, Key.Delete);
        k.Click(m, At2(m, NameW + CellW / 2.0, RowY(0) + CellH / 2.0));
        k.Settle(300);
        k.Save(m, crop: GridRect(m, 0, TagH, NameW + 4 * CellW, HeadH + 2 * CellH).Inflate(new Thickness(6, 6, 6, 6)));
    }

    /// <summary>움짤: 3D 돌리기 도구로 Y 고리(좌우)·X 고리(위아래)·바깥 Z 고리(둘레)·고리 밖(자유)을 끌고, 축 표시의 Y 끝을 눌러 위에서 본다.</summary>
    [Shot("clip-model-layer")]
    public static void Clip(ShotKit k)
    {
        var (m, layer) = Open(k);
        UseTool(k, m, ModelTool.Rotate);
        var cw = ToWindow(m, OrbitOf(m, layer).Center);
        var crop = new Rect(Math.Round(cw.X - 190), Math.Round(cw.Y - 172), 352, 344);
        using var rec = new ClipRecorder(k, m, crop, frameMs: 40);
        Point Hit(string id, double angle) => ToWindow(m, FindHit(m, layer, id, angle));
        rec.Place(cw + new Vector(120, 150));
        rec.Hold(600);
        // 1) Y 고리를 좌우로 — 세로축
        var yaw = Hit("yaw", 0);
        rec.Move(yaw, 500);
        rec.Hold(250);
        rec.Drag(yaw, yaw + new Vector(-90, 0), 1100);
        rec.Hold(500);
        // 2) X 고리를 위아래로 — 모델 X축
        var pitch = Hit("pitch", Math.PI / 2);
        rec.Move(pitch, 500);
        rec.Hold(250);
        rec.Drag(pitch, pitch + new Vector(0, 50), 900);
        rec.Hold(500);
        // 3) 바깥 Z 고리를 둘레로 — 화면 안
        var roll = Hit("roll", Math.PI / 3);
        rec.Move(roll, 500);
        rec.Hold(250);
        double r0 = Math.Atan2(-(roll.Y - cw.Y), roll.X - cw.X), radius = ((Vector)(roll - cw)).Length;
        var arc = Enumerable.Range(0, 25).Select(i => r0 - i * 0.03).Select(a => new Point(cw.X + radius * Math.Cos(a), cw.Y - radius * Math.Sin(a))).ToList();
        rec.Down();
        rec.Trace(arc, 900);
        rec.Up();
        rec.Hold(500);
        // 4) 고리 밖 — 자유 회전
        var free = cw + new Vector(80, 105);
        rec.Move(free, 500);
        rec.Hold(250);
        rec.Drag(free, free + new Vector(-70, -30), 1000);
        rec.Hold(500);
        // 5) 축 표시 Y 끝 — 위에서 본 방향
        var axis = Hit("axis:1:1", 3 * Math.PI / 4);
        rec.Move(axis, 600);
        rec.Hold(300);
        rec.Click(axis, 0, afterMs: 900);
        rec.Move(rec.Pointer + new Vector(40, 40), 400);
        rec.Hold(1500);
        // 하늘 그라데이션·고리가 프레임마다 바뀌어 무손실이면 너무 커진다
        rec.Save("docs/assets/guide/model-layer", ClipFormat.WebP, webpLossless: false, webpQuality: 88);
    }

    // ───────────── 타임라인 격자 ─────────────

    private static double RowY(int row) => TagH + HeadH + row * CellH;

    private static Point At2(MainForm m, double x, double y)
        => Named(ShotKit.Get<Control>(m, "_timeline"), "TimelineGrid").TranslatePoint(new Point(x, y), m) ?? throw new InvalidOperationException("grid not attached");

    private static Rect GridRect(MainForm m, double x, double y, double w, double h)
    {
        var p = At2(m, x, y);
        return new Rect(p.X, p.Y, w, h);
    }

    /// <summary>열린 메뉴에서 머리글이 <paramref name="header"/>인 항목.</summary>
    private static MenuItem MenuItemOf(string header)
    {
        foreach (var popup in ScreenTimelineShots.OpenPopups())
            if (popup.Child is Visual v)
                foreach (var item in ShotKit.All<MenuItem>(v))
                    if ((item.Header switch { string s => s, TextBlock t => t.Text, _ => item.Header?.ToString() })?.Replace("_", "") == header.Replace("_", ""))
                        return item;
        throw new InvalidOperationException("no menu item " + header);
    }
}
