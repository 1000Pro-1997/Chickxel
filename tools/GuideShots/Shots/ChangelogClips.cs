using Point = System.Drawing.Point;
using Rectangle = System.Drawing.Rectangle;
using Avalonia;
using Avalonia.Controls;
using Chickxel.App;
using Chickxel.Core.Animation;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Vfx;

namespace GuideShots;

/// <summary>
/// 업데이트 내역(<c>docs/assets/changelog/</c>)에만 쓰는 움짤. 샷 id는 <c>clip-changelog-</c> + 결과 파일 이름
/// (예: <c>clip-changelog-anim-vfx</c> → <c>docs/assets/changelog/anim-vfx.gif</c>).
/// </summary>
internal static class ChangelogClips
{
    /// <summary>
    /// 애니메이션 탭의 VFX 효과(<c>anim-vfx.gif</c>): 기사 병아리의 공격 애니메이션(<see cref="AttackScene"/>)을 무대에서 장면 프레임마다 찍는다(두 바퀴, 초당 24 프레임).
    /// 그림이 작으므로 무대는 8배(정수 배 — 픽셀이 또렷하게)로 두고, 움직임과 효과가 닿는 범위 전체에 둘레 여백을 둔 만큼만 자른다.
    /// </summary>
    [Shot("clip-changelog-anim-vfx")]
    public static void AnimVfx(ShotKit k)
    {
        var (main, ed, scene) = AttackScene(k);
        var crop = StageView(main, ed, scene);
        int frameMs = 1000 / scene.Fps;
        using var rec = new ClipRecorder(k, main, crop, frameMs: frameMs) { Cursor = ClipCursor.None };
        for (int loop = 0; loop < 2; loop++)
            for (int f = 0; f < scene.Length; f++)
            {
                ShotKit.Call(ed, "SetFrame", f);
                rec.Hold(frameMs);
            }
        rec.Save("docs/assets/changelog/anim-vfx", ClipFormat.Gif);
    }

    /// <summary>무대 배율(정수 배 — 픽셀이 또렷하게)과 움직임·효과 범위 둘레에 둘 여백(장면 픽셀).</summary>
    private const int StageZoom = 8, StageMargin = 3;

    /// <summary>
    /// 무대를 <see cref="StageZoom"/>배로 두고 모든 프레임에서 그림·효과가 닿는 범위가 무대 가운데에 오게 옮긴 뒤, 그 범위에 여백을 둔 사각형(창 좌표)을 돌려준다.
    /// </summary>
    internal static Rect StageView(MainForm main, Window ed, AnimScene scene)
    {
        var stage = AnimationShots.Stage(ed);
        // 모든 프레임에서 그림·효과가 닿는 장면 사각형(장면 픽셀)
        var area = AnimRenderer.ContentBounds(scene, snap: true) ?? throw new InvalidOperationException("empty scene");
        var sb = ShotKit.Bounds(stage, main);
        // 장면 원점이 놓일 무대 안 자리(정수 픽셀): 범위 가운데가 무대 가운데에 오게
        double ox = Math.Round(sb.Width / 2 - (area.X + area.Width / 2.0) * StageZoom), oy = Math.Round(sb.Height / 2 - (area.Y + area.Height / 2.0) * StageZoom);
        ShotKit.Set(stage, "_zoom", (double)StageZoom);
        ShotKit.Set(stage, "_pan", new Vector(ox - sb.Width / 2, oy - sb.Height / 2));
        stage.InvalidateVisual();
        return new Rect(sb.X + ox + (area.X - StageMargin) * StageZoom, sb.Y + oy + (area.Y - StageMargin) * StageZoom,
            (area.Width + 2 * StageMargin) * StageZoom, (area.Height + 2 * StageMargin) * StageZoom).Intersect(sb);
    }

    /// <summary>기사 병아리 문서의 캔버스 크기와 병아리(투구 포함 14×16)의 왼쪽 위 자리.</summary>
    private const int CanvasW = 24, CanvasH = 20, ChickX = 3, ChickY = 2;

    /// <summary>검 그림의 손잡이 자리(그림 픽셀) — 검 오브젝트의 피벗.</summary>
    private const float GripX = 2, GripY = 11;

    /// <summary>
    /// 마스코트(<c>docs/assets/mascot/</c>)로 만든 기사 병아리 문서를 예시 폴더에 저장하고 그 경로를 돌려준다: 빈 부모 레이어 Character 아래 Body(기본 병아리 14×13)·
    /// Helmet(기사 병아리 그림의 투구 줄 — 병아리를 3픽셀 내려 그 위에 씌움), 빈 부모 레이어 Gear 아래 Sword(<see cref="DrawSword"/>, 기사 병아리처럼 오른쪽 옆에 세워 듦).
    /// </summary>
    internal static string ChickDocument(ShotKit k)
    {
        string Mascot(string name) => Path.Combine(ShotKit.Root, "docs", "assets", "mascot", name + ".png");
        var body = PngIO.Load(Mascot("chick-original"));
        // 기사 병아리 = 기본 병아리를 3픽셀 내리고 위 7줄에 투구, 오른쪽에 검: 투구만 잘라 쓴다(검은 따로 그림)
        var helmet = PngIO.Load(Mascot("chick-knight")).Crop(new Rectangle(0, 0, body.Width, 7));
        var sword = DrawSword();
        var p = new SpriteProject(CanvasW, CanvasH);
        var group = p.AddPart(null, "Character", CanvasW, CanvasH, Point.Empty);
        Fill(p, p.AddPart(group, "Body", body.Width, body.Height, new Point(ChickX, ChickY + 3)), body);
        Fill(p, p.AddPart(group, "Helmet", helmet.Width, helmet.Height, new Point(ChickX, ChickY)), helmet);
        var gear = p.AddPart(null, "Gear", CanvasW, CanvasH, Point.Empty);
        // 검: 날밑이 몸 오른쪽 테두리 바로 옆(마스코트와 같은 높이)에 오게
        Fill(p, p.AddPart(gear, "Sword", sword.Width, sword.Height, new Point(ChickX + body.Width, ChickY + 1)), sword);
        p.DeleteLayer(p.IndexOf(p.Layers.First(l => l.Kind == LayerKind.Normal)));
        var path = Path.Combine(k.WorkDir, "chick knight" + SpriteProject.FileExtension);
        ProjectIO.Save(p, path, null);
        return path;
    }

    private static void Fill(SpriteProject p, Layer part, PixelImage image) => p.SetCel(p.IndexOf(part), 0, image);

    /// <summary>
    /// 검(4×13, 마스코트 색): 움직일 때도 보이게 마스코트의 1픽셀 날보다 굵은 2픽셀 날(밝은 줄 + 강철 줄), 금색 날밑, 나무 손잡이, 금색 끝.
    /// </summary>
    internal static PixelImage DrawSword()
    {
        string[] rows =
        [
            ".h..",
            ".hs.", ".hs.", ".hs.", ".hs.", ".hs.", ".hs.", ".hs.", ".hs.",
            "gggg",
            ".ww.", ".ww.",
            ".gg.",
        ];
        var img = new PixelImage(4, rows.Length);
        for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < 4; x++)
                if (rows[y][x] != '.')
                    img.Set(x, y, rows[y][x] switch
                    {
                        'h' => new Color32(0xFF, 0xFA, 0xF0),
                        's' => new Color32(0xC9, 0xD6, 0xEA),
                        'g' => new Color32(0xF0, 0xB4, 0x29),
                        _ => new Color32(0x8A, 0x5A, 0x32),
                    });
        return img;
    }

    /// <summary>
    /// 기사 병아리(<see cref="ChickDocument"/>)를 애니메이션 탭에 레이어 그대로 넣고 공격 한 번을 짠 장면: 초당 24 프레임, 48 프레임. 검을 들며 뒤로 살짝 물러났다가(0~6·8)
    /// 앞으로 뛰며 검을 시계 방향으로 내려치고(6~16), 멈췄다가(16~30) 제자리로 돌아온다(30~44). 떨어지는 동안 투구가 살짝 뜬다.
    /// 효과 셋(기본 VFX를 작은 병아리에 맞게 줄인 사본): 칼끝의 칼 궤적, 내려친 자리의 타격 불꽃, 내려선 발밑의 먼지.
    /// 오브젝트: Character(빈 부모) > Body·Helmet·Gear(빈 부모) > Sword. 애니메이션은 'attack' 하나. 무대는 움직임 전체가 보이게 맞춰 둔다(<see cref="StageView"/>).
    /// </summary>
    internal static (MainForm Main, Window Ed, AnimScene Scene) AttackScene(ShotKit k)
    {
        var path = ChickDocument(k);
        App.Settings.FilesVisible = true;
        App.Settings.AnimFilesVisible = false;
        App.Settings.AnimEffectsVisible = false;
        App.Settings.AnimPreviewInStage = false;
        App.Settings.AnimPreviewFolded = false;
        var main = k.Main(path, k.WorkDir, 1600, 900);
        var workspace = Enum.Parse(typeof(MainForm).Assembly.GetType("Chickxel.App.MainForm+Workspace", throwOnError: true)!, "Animation");
        ShotKit.Call(main, "OpenWorkspace", workspace);
        k.Settle(500);
        var ed = (Window)ShotKit.Call(main, "WorkspaceTool", workspace)!;
        ShotKit.Call(ed, "AddFiles", (IReadOnlyList<string>)new List<string> { path }, null);
        k.Settle(300);
        var scene = ShotKit.Get<AnimScene>(ed, "Scene");
        scene.Fps = 24;
        scene.Action.Name = "attack";
        AnimObject Obj(string name) => AnimationShots.Obj(scene, name);
        void Key(string name, AnimProperty p, params (int Frame, float Delta, AnimEase Ease)[] keys)
        {
            var o = Obj(name);
            float baseValue = o.BaseValue(p);
            foreach (var (f, d, _) in keys) o.Set(p, baseValue + d, f);
            var track = o.Tracks[p];
            foreach (var (f, _, ease) in keys) track.Set(track.At(f)!.Value with { Ease = ease });
        }
        // 장비(Sword의 부모)를 Character 아래로: 검이 몸과 함께 움직이게
        Obj("Gear").ParentId = Obj("Character").Id;
        // 검의 피벗을 손잡이로 옮기고 그림은 제자리에 둔다: 손잡이를 축으로 돌고, 칼 궤적은 피벗에서 가장 먼 픽셀(칼끝)에 붙는다
        var sword = Obj("Sword");
        float dx = GripX - sword.PivotX, dy = GripY - sword.PivotY;
        sword.PivotX += dx;
        sword.PivotY += dy;
        sword.Values[AnimProperty.PositionX] = sword.BaseValue(AnimProperty.PositionX) + dx;
        sword.Values[AnimProperty.PositionY] = sword.BaseValue(AnimProperty.PositionY) + dy;

        Key("Character", AnimProperty.PositionX,
            (0, -7, AnimEase.EaseOut), (6, -10, AnimEase.EaseInOut), (16, 7, AnimEase.Linear), (30, 7, AnimEase.EaseInOut), (44, -7, AnimEase.Linear), (47, -7, AnimEase.Linear));
        Key("Character", AnimProperty.PositionY,
            (0, 0, AnimEase.Linear), (6, 0, AnimEase.EaseOut), (11, -5, AnimEase.EaseIn), (16, 0, AnimEase.Linear),
            (30, 0, AnimEase.EaseOut), (37, -2, AnimEase.EaseIn), (44, 0, AnimEase.Linear));
        // 투구: 떨어질 때 살짝 떴다가 내려서며 제자리로(그 아래 머리가 보임)
        Key("Helmet", AnimProperty.PositionY,
            (0, 0, AnimEase.Linear), (11, 0, AnimEase.EaseOut), (15, -1, AnimEase.EaseIn), (18, 0, AnimEase.Linear));
        // 검: 위로 들며 뒤로 살짝 젖혔다가(시계 반대 방향 — 얼굴을 가리지 않을 만큼만) 앞으로 내려치고(시계 방향) 살짝 되튄 뒤 제자리로
        Key("Gear", AnimProperty.PositionY,
            (0, 0, AnimEase.EaseInOut), (8, -3, AnimEase.EaseIn), (16, 0, AnimEase.Linear));
        Key("Sword", AnimProperty.RotationZ,
            (0, 0, AnimEase.EaseInOut), (8, -20, AnimEase.EaseIn), (16, 105, AnimEase.EaseOut), (20, 97, AnimEase.Linear), (30, 97, AnimEase.EaseInOut), (44, 0, AnimEase.Linear));

        var tip = AnimWeaponTip.Offset(sword);
        // 기본 VFX의 사본을 작은 병아리(14×16)에 맞게 줄인다(방출기 이름으로 골라 고침)
        VfxEffect Preset(string id, params (string Emitter, Action<VfxEmitter> Tune)[] tunes)
        {
            var fx = VfxPresets.All.First(p => p.Id == id).Create();
            foreach (var (name, tune) in tunes) tune(fx.Emitters.First(e => e.Name == name));
            return fx;
        }
        // 내려치는 동안 칼 궤적(그림 앞에): 앱에서 검에 끌어다 놓을 때처럼 리본이 칼끝을 지나게 리본 옮김만큼 뺀 자리에 붙인다
        var trail = Preset("sword-trail", ("Glow", e => e.TrailWidth = 9), ("Blade Trail", e => e.TrailWidth = 5), ("Sparks", e => e.RateOverDistance = 0.25));
        var ribbon = trail.Emitters.First(e => e.Kind == VfxEmitterKind.Ribbon).Shape;
        scene.Action.Effects.Add(new AnimEffect
        {
            Kind = AnimEffectKind.Vfx, ObjectId = sword.Id, From = 8, To = 16, Front = true,
            OffsetX = tip.X - ribbon.OffsetX, OffsetY = tip.Y + ribbon.OffsetY, Vfx = trail,
        });
        // 다 내려친 때(16 프레임) 칼끝 자리에서 타격 불꽃: 돌지 않는 Body에 붙인다(불꽃이 검의 되튐을 따라 돌지 않게)
        var body = Obj("Body");
        var tipScene = System.Numerics.Vector3.Transform(new System.Numerics.Vector3(sword.PivotX + tip.X, sword.PivotY + tip.Y, 0), scene.WorldMatrix(sword, 16));
        System.Numerics.Matrix4x4.Invert(scene.WorldMatrix(body, 16), out var toBody);
        var hit = System.Numerics.Vector3.Transform(tipScene, toBody);
        scene.Action.Effects.Add(new AnimEffect
        {
            Kind = AnimEffectKind.Vfx, ObjectId = body.Id, From = 16, To = 17, Front = true,
            OffsetX = Math.Round(hit.X - body.PivotX), OffsetY = Math.Round(hit.Y - body.PivotY),
            Vfx = Preset("hit-sparks",
                ("Ring", e => e.StartSize = new(0.5)),
                ("Sparks", e =>
                {
                    e.Bursts = [new(0, 10)];
                    e.Speed = new(50, 90);
                    e.StartSize = new(0.7, 1);
                }),
                ("Chips", e =>
                {
                    e.Speed = new(30, 60);
                    e.GravityY = -150;
                    e.Lifetime = new(0.2, 0.32);
                }),
                ("Flash", e => e.StartSize = new(1.8))),
        });
        // 내려선 때 발밑(Body 그림 아래 가운데)에서 먼지(몸 뒤에 — 얼굴을 가리지 않게)
        scene.Action.Effects.Add(new AnimEffect
        {
            Kind = AnimEffectKind.Vfx, ObjectId = body.Id, From = 16, To = 20, Front = false,
            OffsetX = body.Frames[0].Width / 2.0 - body.PivotX, OffsetY = body.Frames[0].Height - 1 - body.PivotY,
            Vfx = Preset("dash-dust",
                ("Puffs", e =>
                {
                    e.Shape = new VfxShape { Kind = VfxShapeKind.Line, Width = 6, OffsetX = -3, OffsetY = 2 };
                    e.Speed = new(20, 45);
                    e.StartSize = new(0.3, 0.5);
                }),
                ("Pebbles", e =>
                {
                    e.Shape = new VfxShape { Kind = VfxShapeKind.Line, Width = 5, OffsetX = -2, OffsetY = 1 };
                    e.Speed = new(30, 60);
                    e.GravityY = -200;
                }),
                ("Lines", e =>
                {
                    e.Shape = new VfxShape { Kind = VfxShapeKind.Box, Width = 4, Height = 8, OffsetX = -6, OffsetY = 5 };
                    e.Speed = new(60, 100);
                    e.StartSize = new(0.7, 1.1);
                })),
        });
        ShotKit.Call(ed, "RefreshAll");
        ShotKit.Call(ed, "Select", (AnimObject?)null);
        ShotKit.Call(ed, "SetFrame", 0);
        k.Settle(300);
        StageView(main, ed, scene);
        k.Settle(300);
        return (main, ed, scene);
    }
}
