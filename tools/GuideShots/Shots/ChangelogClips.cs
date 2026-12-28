using Avalonia;
using Avalonia.Controls;
using Chickxel.App;
using Chickxel.Core.Animation;
using Chickxel.Core.Vfx;

namespace GuideShots;

/// <summary>
/// 업데이트 내역(<c>docs/assets/changelog/</c>)에만 쓰는 움짤. 샷 id는 <c>clip-changelog-</c> + 결과 파일 이름
/// (예: <c>clip-changelog-anim-vfx</c> → <c>docs/assets/changelog/anim-vfx.gif</c>).
/// </summary>
internal static class ChangelogClips
{
    /// <summary>
    /// 애니메이션 탭의 VFX 효과(<c>anim-vfx.gif</c>): 공격 애니메이션(<see cref="AttackScene"/>)을 무대에서 장면 프레임마다 찍는다(두 바퀴, 초당 24 프레임).
    /// 무대는 3배(정수 배 — 픽셀이 또렷하게)로 두고, 움직임과 효과가 닿는 범위 전체에 둘레 여백을 둔 만큼만 자른다.
    /// </summary>
    [Shot("clip-changelog-anim-vfx")]
    public static void AnimVfx(ShotKit k)
    {
        var (main, ed, scene) = AttackScene(k);
        var stage = AnimationShots.Stage(ed);
        const int zoom = 3, margin = 10;
        // 모든 프레임에서 그림·효과가 닿는 장면 사각형(장면 픽셀)
        var area = AnimRenderer.ContentBounds(scene, snap: true) ?? throw new InvalidOperationException("empty scene");
        var sb = ShotKit.Bounds(stage, main);
        // 장면 원점이 놓일 무대 안 자리(정수 픽셀): 범위 가운데가 무대 가운데에 오게
        double ox = Math.Round(sb.Width / 2 - (area.X + area.Width / 2.0) * zoom), oy = Math.Round(sb.Height / 2 - (area.Y + area.Height / 2.0) * zoom);
        ShotKit.Set(stage, "_zoom", (double)zoom);
        ShotKit.Set(stage, "_pan", new Vector(ox - sb.Width / 2, oy - sb.Height / 2));
        stage.InvalidateVisual();
        k.Settle(300);
        var crop = new Rect(sb.X + ox + (area.X - margin) * zoom, sb.Y + oy + (area.Y - margin) * zoom, (area.Width + 2 * margin) * zoom, (area.Height + 2 * margin) * zoom)
            .Intersect(sb);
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

    /// <summary>
    /// 애니메이션 장 예시(늑대귀 모험가)를 공격 한 번으로 다시 짠 장면: 초당 24 프레임, 48 프레임. 뒤로 살짝 물러났다가(0~6) 앞으로 뛰며 검을 내려치고(6~16),
    /// 멈췄다가(16~30) 제자리로 돌아온다(30~44). 효과 셋: 검 끝의 칼 궤적, 내려친 자리의 타격 불꽃, 내려선 발밑의 먼지.
    /// 애니메이션은 'attack' 하나만 남긴다.
    /// </summary>
    internal static (MainForm Main, Window Ed, AnimScene Scene) AttackScene(ShotKit k)
    {
        var (main, ed, scene) = AnimationShots.Open(k, select: null, frame: 0, files: false);
        // 예시의 키를 지우고 다시 둔다(키 없는 'walk' 애니메이션도 뺌)
        foreach (var o in scene.Objects) o.Tracks.Clear();
        for (int i = scene.Actions.Count - 1; i >= 0; i--)
            if (i != scene.ActiveAction) scene.RemoveAction(i);
        scene.Fps = 24;
        void Key(string name, AnimProperty p, params (int Frame, float Delta, AnimEase Ease)[] keys)
        {
            var o = AnimationShots.Obj(scene, name);
            float baseValue = o.BaseValue(p);
            foreach (var (f, d, _) in keys) o.Set(p, baseValue + d, f);
            var track = o.Tracks[p];
            foreach (var (f, _, ease) in keys) track.Set(track.At(f)!.Value with { Ease = ease });
        }
        // 장비(Weapon의 부모)를 Character 아래로: 검이 몸과 함께 움직이게
        AnimationShots.Obj(scene, "Gear").ParentId = AnimationShots.Obj(scene, "Character").Id;
        Key("Character", AnimProperty.PositionX,
            (0, -18, AnimEase.EaseOut), (6, -23, AnimEase.EaseInOut), (16, 18, AnimEase.Linear), (30, 18, AnimEase.EaseInOut), (44, -18, AnimEase.Linear), (47, -18, AnimEase.Linear));
        Key("Character", AnimProperty.PositionY,
            (0, 0, AnimEase.Linear), (6, 0, AnimEase.EaseOut), (11, -12, AnimEase.EaseIn), (16, 0, AnimEase.Linear),
            (30, 0, AnimEase.EaseOut), (37, -5, AnimEase.EaseIn), (44, 0, AnimEase.Linear));
        Key("Head", AnimProperty.RotationZ,
            (0, 0, AnimEase.EaseInOut), (7, -8, AnimEase.EaseInOut), (16, 7, AnimEase.EaseInOut), (30, 0, AnimEase.Linear));
        // 검: 뒤로 젖혔다가(시계 반대 방향) 앞으로 내려치고(시계 방향) 살짝 되튄 뒤 제자리로
        Key("Weapon", AnimProperty.RotationZ,
            (0, 0, AnimEase.EaseInOut), (8, -50, AnimEase.EaseIn), (16, 105, AnimEase.EaseOut), (20, 96, AnimEase.Linear), (30, 96, AnimEase.EaseInOut), (44, 0, AnimEase.Linear));

        var weapon = AnimationShots.Obj(scene, "Weapon");
        // 칼 궤적은 무기 끝(피벗에서 가장 먼 픽셀)에 붙인다: 피벗을 손잡이 끝(그림 오른쪽 아래)으로 옮기고 그림은 제자리에 둔다
        var sword = weapon.Frames[0];
        float dx = sword.Width - 2 - weapon.PivotX, dy = sword.Height - 2 - weapon.PivotY;
        weapon.PivotX += dx;
        weapon.PivotY += dy;
        weapon.Values[AnimProperty.PositionX] = weapon.BaseValue(AnimProperty.PositionX) + dx;
        weapon.Values[AnimProperty.PositionY] = weapon.BaseValue(AnimProperty.PositionY) + dy;
        var tip = AnimWeaponTip.Offset(weapon);
        VfxEffect Preset(string id) => VfxPresets.All.First(p => p.Id == id).Create();
        // 내려치는 동안 칼 궤적(그림 앞에 — 늑대 옷 위에서도 보이게)
        scene.Action.Effects.Add(new AnimEffect
        {
            Kind = AnimEffectKind.Vfx, ObjectId = weapon.Id, From = 8, To = 16, Front = true, OffsetX = tip.X, OffsetY = tip.Y, Vfx = Preset("sword-trail"),
        });
        // 다 내려친 때(16 프레임) 검 끝 자리에서 타격 불꽃: 돌지 않는 Body에 붙인다(불꽃이 검의 되튐을 따라 돌지 않게)
        var body = AnimationShots.Obj(scene, "Body");
        var tipScene = System.Numerics.Vector3.Transform(new System.Numerics.Vector3(weapon.PivotX + tip.X, weapon.PivotY + tip.Y, 0), scene.WorldMatrix(weapon, 16));
        System.Numerics.Matrix4x4.Invert(scene.WorldMatrix(body, 16), out var toBody);
        var hit = System.Numerics.Vector3.Transform(tipScene, toBody);
        scene.Action.Effects.Add(new AnimEffect
        {
            Kind = AnimEffectKind.Vfx, ObjectId = body.Id, From = 16, To = 17, Front = true,
            OffsetX = Math.Round(hit.X - body.PivotX), OffsetY = Math.Round(hit.Y - body.PivotY), Vfx = Preset("hit-sparks"),
        });
        // 내려선 때 발밑(Legs 그림 아래 가운데)에서 먼지
        var legs = AnimationShots.Obj(scene, "Legs");
        scene.Action.Effects.Add(new AnimEffect
        {
            Kind = AnimEffectKind.Vfx, ObjectId = legs.Id, From = 16, To = 20, Front = true,
            OffsetX = legs.Frames[0].Width / 2.0 - legs.PivotX, OffsetY = legs.Frames[0].Height - 1 - legs.PivotY, Vfx = Preset("dash-dust"),
        });
        ShotKit.Call(ed, "RefreshAll");
        ShotKit.Call(ed, "SetFrame", 0);
        k.Settle(300);
        return (main, ed, scene);
    }
}
