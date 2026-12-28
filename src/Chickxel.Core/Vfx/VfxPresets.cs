using Chickxel.Core.Model;

namespace Chickxel.Core.Vfx;

/// <summary>
/// 프리셋 하나: 고정 id(소문자-줄표), 영어 이름(효과 이름), 분류, 새 효과를 만드는 함수(부를 때마다 새 객체),
/// 미리보기에서 효과를 움직일 길(만든 효과의 <see cref="VfxEffect.PreviewMotion"/>과 같음 — 궤적·이동 먼지·잔상은 움직여야 보임).
/// </summary>
public sealed record VfxPreset(string Id, string EnglishName, string Category, Func<VfxEffect> Create, VfxMotion Motion = VfxMotion.None);

/// <summary>
/// 기본 제공 VFX 프리셋(32px 캐릭터에 맞춘 크기, 16 픽셀/유닛). 방출기 여럿을 겹친 픽셀아트 게임 효과들 —
/// Sprite Fusion 픽셀아트 VFX 목록의 종류·타이밍·색 계단(흰 → 노랑 → 주황 → 빨강 → 어둠 등)을 참고해 새로 만든 값.
/// 효과 위치(0,0)는 터지는 효과는 가운데, 캐릭터에 붙는 효과(회복·오라·빛기둥·대시)는 발밑, 날씨는 화면 가운데.
/// </summary>
public static partial class VfxPresets
{
    public const string Combat = "Combat", Elements = "Elements", Magic = "Magic", Feedback = "Feedback", Environment = "Environment";

    public static IReadOnlyList<VfxPreset> All { get; } =
    [
        new("explosion", "Explosion", Combat, Explosion),
        new("hit-sparks", "Hit Sparks", Combat, HitSparks),
        new("slash", "Sword Slash", Combat, Slash),
        new("muzzle-flash", "Muzzle Flash", Combat, MuzzleFlash),
        new("blood-splatter", "Blood Splatter", Combat, BloodSplatter),
        new("dash-dust", "Dash Dust", Combat, DashDust),
        Moving("sword-trail", "Sword Trail", Combat, SwordTrail, VfxMotion.Swing),
        Moving("dash-afterimage", "Dash Afterimage", Combat, DashAfterimage, VfxMotion.Dash),
        new("fire", "Fire", Elements, Fire),
        new("lightning", "Lightning Burst", Elements, Lightning),
        new("frost-nova", "Frost Nova", Elements, FrostNova),
        new("poison-cloud", "Poison Cloud", Elements, PoisonCloud),
        Moving("footstep-sparks", "Footstep Sparks", Elements, FootstepSparks, VfxMotion.Walk),
        new("energy-charge", "Energy Charge", Magic, EnergyCharge),
        new("shield-pulse", "Shield Pulse", Magic, ShieldPulse),
        new("black-hole", "Black Hole", Magic, BlackHole),
        new("holy-pillar", "Holy Light Pillar", Magic, HolyPillar),
        Moving("magic-trail", "Magic Trail", Magic, MagicTrail, VfxMotion.Circle),
        new("heal", "Heal", Feedback, Heal),
        new("power-up", "Power-Up Aura", Feedback, PowerUp),
        new("pickup-sparkle", "Pickup Sparkle", Feedback, PickupSparkle),
        new("sparkle-glint", "Sparkle Glint", Feedback, SparkleGlint),
        new("rain", "Rain", Environment, Rain),
        new("snow", "Snow", Environment, Snow),
        new("smoke", "Smoke", Environment, Smoke),
        new("embers", "Embers", Environment, Embers),
        new("fireflies", "Fireflies", Environment, Fireflies),
        new("falling-leaves", "Falling Leaves", Environment, FallingLeaves),
        new("bubbles", "Bubbles", Environment, Bubbles),
        Moving("run-dust", "Run Dust", Environment, RunDust, VfxMotion.Walk),
    ];

    /// <summary>움직임 프리셋: 만든 효과의 미리보기 길을 프리셋의 길로 정한다.</summary>
    private static VfxPreset Moving(string id, string englishName, string category, Func<VfxEffect> create, VfxMotion motion)
        => new(id, englishName, category, () =>
        {
            var fx = create();
            fx.PreviewMotion = motion;
            return fx;
        }, motion);

    public static VfxPreset? Find(string id) => All.FirstOrDefault(p => p.Id == id);

    // ── 만들기 도우미

    private const string Dot = "builtin:dot", Pixel = "builtin:pixel", Circle = "builtin:circle", Soft = "builtin:soft", Star = "builtin:star",
        Streak = "builtin:streak", Leaf = "builtin:leaf";

    private static VfxEffect Fx(string name, double duration, bool loop, string[] textures, params VfxEmitter[] emitters) => new()
    {
        Name = name,
        Duration = duration,
        Loop = loop,
        PixelsPerUnit = 16,
        Emitters = [.. emitters],
        Textures = [.. textures.Select(Tex)],
    };

    /// <summary>방출기: 기본은 초당 방출 없음, 속력 0, 모든 방향, 수명 0.5초 — 나머지는 <paramref name="set"/>이 정한다.</summary>
    private static VfxEmitter E(string name, string texture, Action<VfxEmitter> set)
    {
        var e = new VfxEmitter
        {
            Name = name,
            Texture = texture,
            Rate = 0,
            Speed = new(0),
            Spread = 180,
            Lifetime = new(0.5),
        };
        set(e);
        return e;
    }

    /// <summary>0xRRGGBBAA 색.</summary>
    private static Color32 C(uint rgba) => new((byte)(rgba >> 24), (byte)(rgba >> 16), (byte)(rgba >> 8), (byte)rgba);

    private static VfxGradient G(params (double T, uint Rgba)[] keys) => new() { Keys = [.. keys.Select(k => new VfxColorKey(k.T, C(k.Rgba)))] };

    private static VfxGradient Solid(uint rgba) => VfxGradient.Solid(C(rgba));

    private static VfxCurve K(params (double T, double V)[] keys) => new() { Keys = [.. keys.Select(k => new VfxKey(k.T, k.V))] };

    private static VfxRange R(double min, double max) => new(min, max);

    private static VfxShape CircleShape(double r, double ox = 0, double oy = 0) => new() { Kind = VfxShapeKind.Circle, Radius = r, OffsetX = ox, OffsetY = oy };

    private static VfxShape RingShape(double r, double thickness = 0, double ox = 0, double oy = 0)
        => new() { Kind = VfxShapeKind.Ring, Radius = r, Thickness = thickness, OffsetX = ox, OffsetY = oy };

    private static VfxShape BoxShape(double w, double h, double ox = 0, double oy = 0) => new() { Kind = VfxShapeKind.Box, Width = w, Height = h, OffsetX = ox, OffsetY = oy };

    private static VfxShape LineShape(double w, double ox = 0, double oy = 0) => new() { Kind = VfxShapeKind.Line, Width = w, OffsetX = ox, OffsetY = oy };

    private static VfxShape PointShape(double ox = 0, double oy = 0) => new() { Kind = VfxShapeKind.Point, OffsetX = ox, OffsetY = oy };

    /// <summary>처음 잠깐 나타나고 끝에 사라지는 알파(색은 흰색 — 처음 색이 그대로).</summary>
    private static VfxGradient InOut(double fadeIn = 0.15, double fadeOut = 0.7) => G((0, 0xFFFFFF00), (fadeIn, 0xFFFFFFFF), (fadeOut, 0xFFFFFFFF), (1, 0xFFFFFF00));

    // 불 색 계단: 흰 → 옅은 노랑 → 노랑 → 주황 → 빨강 → 연기 → 사라짐
    private static VfxGradient FireRamp() => G((0, 0xFFFFFFFF), (0.1, 0xFFF4A3FF), (0.24, 0xFFD23FFF), (0.42, 0xFF8C1AFF), (0.6, 0xE83B2AFF), (0.8, 0x5A5363D0), (1, 0x2E2A3500));

    // 불티 색: 노랑 → 주황 → 빨강 → 사라짐
    private static VfxGradient SparkRamp() => G((0, 0xFFFFFFFF), (0.25, 0xFFE070FF), (0.6, 0xFF8C1AFF), (1, 0xE83B2A00));

    // ── 전투

    private static VfxEffect Explosion() => Fx("Explosion", 1.2, false, [PuffId, WaveId],
        E("Smoke", PuffId, e =>
        {
            e.Bursts = [new(0.12, 9)];
            e.Shape = CircleShape(10, 0, 4);
            e.Speed = R(8, 26);
            e.GravityY = 22;
            e.Drag = 1.5;
            e.Lifetime = R(0.8, 1.1);
            e.StartSize = R(1.1, 1.6);
            e.SizeOverLife = K((0, 0.6), (0.4, 1), (1, 1.15));
            e.StartColor = G((0, 0x9A93A3FF), (1, 0x77707FFF));
            e.ColorOverLife = G((0, 0xFFFFFF00), (0.15, 0xFFFFFFDC), (0.6, 0xD8D8D8A0), (1, 0xA0A0A000));
        }),
        E("Fireball", PuffId, e =>
        {
            e.Bursts = [new(0, 18)];
            e.Shape = CircleShape(6);
            e.Speed = R(20, 65);
            e.Drag = 4.5;
            e.GravityY = 30;
            e.Lifetime = R(0.5, 0.85);
            e.StartSize = R(1.3, 1.9);
            e.SizeOverLife = K((0, 0.7), (0.3, 1.15), (1, 1));
            e.ColorOverLife = FireRamp();
            e.Order = 2;
        }),
        E("Shockwave", WaveId, e =>
        {
            e.Bursts = [new(0, 1)];
            e.Lifetime = new(0.32);
            e.StartSize = new(2.2);
            e.ColorOverLife = G((0, 0xFFF4A3FF), (0.5, 0xFFB040C0), (1, 0xFF8C1A00));
            e.Blend = VfxBlend.Additive;
            e.Order = 3;
        }),
        E("Debris", Streak, e =>
        {
            e.Bursts = [new(0, 18)];
            e.Shape = CircleShape(4);
            e.Speed = R(100, 190);
            e.Drag = 3;
            e.GravityY = -140;
            e.Lifetime = R(0.3, 0.6);
            e.AlignToVelocity = true;
            e.StartSize = R(0.8, 1.3);
            e.ColorOverLife = SparkRamp();
            e.Blend = VfxBlend.Additive;
            e.Order = 4;
        }),
        E("Embers", Pixel, e =>
        {
            e.Bursts = [new(0.05, 12)];
            e.Shape = CircleShape(10);
            e.Speed = R(30, 80);
            e.Drag = 1.2;
            e.GravityY = -50;
            e.NoiseStrength = 25;
            e.NoiseFrequency = 2;
            e.Lifetime = R(0.6, 1);
            e.StartSize = R(0.5, 1);
            e.ColorOverLife = SparkRamp();
            e.Blend = VfxBlend.Additive;
            e.Order = 4;
        }),
        E("Flash", Soft, e =>
        {
            e.Bursts = [new(0, 1)];
            e.Lifetime = new(0.14);
            e.StartSize = new(3.6);
            e.SizeOverLife = K((0, 0.7), (1, 1.4));
            e.ColorOverLife = G((0, 0xFFFFFFFF), (1, 0xFFF4A300));
            e.Blend = VfxBlend.Additive;
            e.Order = 5;
        }));

    private static VfxEffect HitSparks() => Fx("Hit Sparks", 0.5, false, [WaveId],
        E("Ring", WaveId, e =>
        {
            e.Bursts = [new(0, 1)];
            e.Lifetime = new(0.2);
            e.StartSize = new(0.9);
            e.ColorOverLife = G((0, 0xFFFFFFE0), (1, 0xFFE07000));
            e.Blend = VfxBlend.Additive;
        }),
        E("Sparks", Streak, e =>
        {
            e.Bursts = [new(0, 14)];
            e.Speed = R(120, 220);
            e.Drag = 6;
            e.Lifetime = R(0.18, 0.35);
            e.AlignToVelocity = true;
            e.StartSize = R(1, 1.5);
            e.ColorOverLife = G((0, 0xFFFFFFFF), (0.4, 0xFFE070FF), (1, 0xFF8C1A00));
            e.Blend = VfxBlend.Additive;
            e.Order = 1;
        }),
        E("Chips", Pixel, e =>
        {
            e.Bursts = [new(0, 8)];
            e.Speed = R(60, 120);
            e.GravityY = -220;
            e.Lifetime = R(0.3, 0.45);
            e.StartSize = R(0.5, 1);
            e.ColorOverLife = G((0, 0xFFF4A3FF), (0.6, 0xFFB040FF), (1, 0xFF8C1A00));
            e.Order = 1;
        }),
        E("Flash", Star, e =>
        {
            e.Bursts = [new(0, 1)];
            e.Lifetime = new(0.15);
            e.StartSize = new(3);
            e.SizeOverLife = K((0, 1.2), (1, 0.4));
            e.ColorOverLife = G((0, 0xFFFFFFFF), (1, 0xFFF4A3A0));
            e.Blend = VfxBlend.Additive;
            e.Order = 2;
        }));

    private static VfxEffect Slash() => Fx("Sword Slash", 0.4, false, [SweepId],
        E("Arc", SweepId, e =>
        {
            e.Bursts = [new(0, 1)];
            e.Lifetime = new(0.26);
            e.StartSize = new(1.25);
            e.ColorOverLife = G((0, 0xFFFFFFFF), (0.5, 0xDFF6FFFF), (1, 0x9FE4FFC0));
            e.Order = 1;
        }),
        E("Echo", SweepId, e =>
        {
            e.Bursts = [new(0.03, 1)];
            e.Lifetime = new(0.26);
            e.StartSize = new(1.5);
            e.StartColor = Solid(0x7FD8FFFF);
            e.ColorOverLife = G((0, 0xFFFFFF90), (1, 0xFFFFFF00));
            e.Blend = VfxBlend.Additive;
        }),
        E("Sparks", Pixel, e =>
        {
            e.Bursts = [new(0.1, 6)];
            e.Shape = PointShape(9, -15);
            e.Direction = -70;
            e.Spread = 40;
            e.Speed = R(70, 140);
            e.Drag = 5;
            e.GravityY = -120;
            e.Lifetime = R(0.18, 0.3);
            e.StartSize = R(0.5, 1);
            e.ColorOverLife = G((0, 0xFFFFFFFF), (1, 0x9FE4FF00));
            e.Blend = VfxBlend.Additive;
            e.Order = 2;
        }));

    private static VfxEffect MuzzleFlash() => Fx("Muzzle Flash", 0.3, false, [MuzzleId, PuffId],
        E("Smoke", PuffId, e =>
        {
            e.Bursts = [new(0.04, 3)];
            e.Shape = PointShape(10);
            e.Direction = 0;
            e.Spread = 30;
            e.Speed = R(15, 40);
            e.Drag = 3;
            e.GravityY = 20;
            e.Lifetime = R(0.4, 0.6);
            e.StartSize = R(0.45, 0.65);
            e.SizeOverLife = K((0, 0.7), (1, 1.3));
            e.StartColor = Solid(0xB0AAB8FF);
            e.ColorOverLife = G((0, 0xFFFFFF00), (0.2, 0xFFFFFFA0), (1, 0xFFFFFF00));
        }),
        E("Flame", MuzzleId, e =>
        {
            e.Bursts = [new(0, 1)];
            e.Shape = PointShape(9);
            e.Lifetime = new(0.15);
            e.StartSize = new(1.2);
            e.ColorOverLife = Solid(0xFFFFFFFF);
            e.Order = 2;
        }),
        E("Glow", Soft, e =>
        {
            e.Bursts = [new(0, 1)];
            e.Shape = PointShape(4);
            e.Lifetime = new(0.09);
            e.StartSize = new(1.8);
            e.ColorOverLife = G((0, 0xFFF4A3FF), (1, 0xFF8C1A00));
            e.Blend = VfxBlend.Additive;
            e.Order = 3;
        }),
        E("Sparks", Streak, e =>
        {
            e.Bursts = [new(0, 6)];
            e.Shape = PointShape(8);
            e.Direction = 0;
            e.Spread = 22;
            e.Speed = R(160, 280);
            e.Drag = 6;
            e.Lifetime = R(0.08, 0.18);
            e.AlignToVelocity = true;
            e.ColorOverLife = SparkRamp();
            e.Blend = VfxBlend.Additive;
            e.Order = 1;
        }));

    private static VfxEffect BloodSplatter() => Fx("Blood Splatter", 0.8, false, [],
        E("Mist", Soft, e =>
        {
            e.Bursts = [new(0, 6)];
            e.Direction = 30;
            e.Spread = 50;
            e.Speed = R(20, 50);
            e.Drag = 3;
            e.Lifetime = R(0.3, 0.45);
            e.StartSize = R(0.9, 1.4);
            e.StartColor = Solid(0xD0202EFF);
            e.ColorOverLife = G((0, 0xFFFFFFA0), (1, 0x80808000));
        }),
        E("Drops", Circle, e =>
        {
            e.Bursts = [new(0, 14)];
            e.Direction = 35;
            e.Spread = 45;
            e.Speed = R(60, 150);
            e.Drag = 0.5;
            e.GravityY = -340;
            e.Lifetime = R(0.4, 0.7);
            e.StartSize = R(0.4, 0.8);
            e.SizeOverLife = K((0, 1), (1, 0.6));
            e.StartColor = G((0, 0xE0202EFF), (1, 0x8A0A1EFF));
            e.ColorOverLife = G((0, 0xFFFFFFFF), (0.75, 0xFFFFFFFF), (1, 0xFFFFFF00));
            e.Order = 1;
        }),
        E("Spray", Pixel, e =>
        {
            e.Bursts = [new(0, 12)];
            e.Direction = 35;
            e.Spread = 55;
            e.Speed = R(90, 200);
            e.GravityY = -420;
            e.Lifetime = R(0.3, 0.55);
            e.StartSize = R(0.5, 1);
            e.StartColor = G((0, 0xFF3A44FF), (1, 0xB0102AFF));
            e.ColorOverLife = G((0, 0xFFFFFFFF), (0.7, 0xFFFFFFFF), (1, 0xFFFFFF00));
            e.Trail = true;
            e.TrailLifetime = 0.06;
            e.TrailWidth = 1.5;
            e.Order = 2;
        }));

    private static VfxEffect DashDust() => Fx("Dash Dust", 0.4, false, [PuffId],
        E("Puffs", PuffId, e =>
        {
            e.Bursts = [new(0, 3), new(0.08, 3), new(0.16, 2)];
            e.Shape = LineShape(10, -4, 3);
            e.Direction = 165;
            e.Spread = 15;
            e.Speed = R(30, 70);
            e.Drag = 4;
            e.GravityY = 12;
            e.Lifetime = R(0.35, 0.55);
            e.StartSize = R(0.45, 0.8);
            e.SizeOverLife = K((0, 0.6), (1, 1.2));
            e.StartColor = G((0, 0xE8DCC8FF), (1, 0xC9B79CFF));
            e.ColorOverLife = G((0, 0xFFFFFFFF), (0.6, 0xE0E0E0C0), (1, 0xB0B0B000));
        }),
        E("Pebbles", Pixel, e =>
        {
            e.Bursts = [new(0, 6)];
            e.Shape = LineShape(8, -2, 1);
            e.Direction = 135;
            e.Spread = 25;
            e.Speed = R(50, 100);
            e.GravityY = -300;
            e.Lifetime = R(0.3, 0.45);
            e.StartSize = R(0.5, 1);
            e.StartColor = Solid(0xA89880FF);
            e.ColorOverLife = G((0, 0xFFFFFFFF), (0.7, 0xFFFFFFFF), (1, 0xFFFFFF00));
            e.Order = 1;
        }),
        E("Lines", Streak, e =>
        {
            e.Bursts = [new(0, 4), new(0.1, 3)];
            e.Shape = BoxShape(6, 22, -8, 14);
            e.Direction = 180;
            e.Spread = 0;
            e.Speed = R(160, 240);
            e.Lifetime = R(0.12, 0.2);
            e.AlignToVelocity = true;
            e.StartSize = R(1.5, 2.5);
            e.ColorOverLife = G((0, 0xFFFFFFD0), (1, 0xFFFFFF00));
            e.Order = 2;
        }));

    // ── 원소

    private static VfxEffect Fire() => Fx("Fire", 1, true, [FlameId, PuffId],
        E("Smoke", PuffId, e =>
        {
            e.Rate = 3;
            e.Shape = LineShape(6, 0, 20);
            e.Direction = 90;
            e.Spread = 10;
            e.Speed = R(10, 18);
            e.GravityY = 5;
            e.NoiseStrength = 6;
            e.Lifetime = R(1, 1.6);
            e.StartSize = R(0.5, 0.8);
            e.SizeOverLife = K((0, 0.6), (1, 1.4));
            e.StartColor = Solid(0x5A5363FF);
            e.ColorOverLife = G((0, 0xFFFFFF00), (0.2, 0xFFFFFF70), (1, 0xA0A0A000));
        }),
        E("Flames", FlameId, e =>
        {
            e.Rate = 22;
            e.Shape = LineShape(10, 0, 2);
            e.Direction = 90;
            e.Spread = 6;
            e.Speed = R(16, 28);
            e.GravityY = 10;
            e.NoiseStrength = 10;
            e.NoiseFrequency = 2;
            e.Lifetime = R(0.5, 0.8);
            e.StartSize = R(0.9, 1.3);
            e.SizeOverLife = K((0, 0.9), (0.25, 1.05), (1, 0.3));
            e.FrameMode = VfxFrameMode.Fps;
            e.FrameRate = 10;
            e.ColorOverLife = G((0, 0xFFFFFFFF), (0.6, 0xFFD8A0FF), (1, 0xFF705000));
            e.Order = 2;
        }),
        E("Glow", Soft, e =>
        {
            e.Rate = 6;
            e.Shape = PointShape(0, 5);
            e.Direction = 90;
            e.Spread = 10;
            e.Speed = R(4, 10);
            e.Lifetime = new(0.5);
            e.StartSize = R(1.6, 2);
            e.ColorOverLife = G((0, 0xFFF4A378), (1, 0xFF8C1A00));
            e.Blend = VfxBlend.Additive;
            e.Order = 3;
        }),
        E("Embers", Dot, e =>
        {
            e.Rate = 6;
            e.Shape = LineShape(12, 0, 8);
            e.Direction = 90;
            e.Spread = 20;
            e.Speed = R(25, 45);
            e.NoiseStrength = 25;
            e.NoiseFrequency = 1.5;
            e.Lifetime = R(0.8, 1.4);
            e.ColorOverLife = SparkRamp();
            e.Blend = VfxBlend.Additive;
            e.Order = 4;
        }));

    private static VfxEffect Lightning() => Fx("Lightning Burst", 0.45, false, [BoltId],
        E("Crackle", Pixel, e =>
        {
            e.Rate = 60;
            e.Shape = CircleShape(14);
            e.Lifetime = R(0.05, 0.1);
            e.StartSize = R(0.5, 1);
            e.StartColor = G((0, 0xFFFFFFFF), (1, 0xCFF4FFFF));
            e.ColorOverLife = G((0, 0xFFFFFFFF), (1, 0x7FD8FF00));
            e.Blend = VfxBlend.Additive;
        }),
        E("Bolts", BoltId, e =>
        {
            e.Bursts = [new(0, 5), new(0.12, 3), new(0.26, 2)];
            e.Shape = RingShape(14);
            e.RadialSpeed = R(20, 40);
            e.Lifetime = R(0.08, 0.15);
            e.AlignToVelocity = true;
            e.FrameMode = VfxFrameMode.Random;
            e.ColorOverLife = G((0, 0xFFFFFFFF), (0.5, 0xCFF4FFFF), (1, 0x7FD8FF00));
            e.Blend = VfxBlend.Additive;
            e.Order = 2;
        }),
        E("Sparks", Streak, e =>
        {
            e.Bursts = [new(0, 14), new(0.12, 8)];
            e.Speed = R(100, 200);
            e.Drag = 6;
            e.Lifetime = R(0.15, 0.35);
            e.AlignToVelocity = true;
            e.ColorOverLife = G((0, 0xFFFFFFFF), (0.4, 0x7FD8FFFF), (1, 0x3F6FE800));
            e.Blend = VfxBlend.Additive;
            e.Order = 1;
        }),
        E("Flash", Soft, e =>
        {
            e.Bursts = [new(0, 1), new(0.12, 1)];
            e.Lifetime = new(0.1);
            e.StartSize = new(4);
            e.ColorOverLife = G((0, 0xCFEFFFE0), (1, 0x3FA3E800));
            e.Blend = VfxBlend.Additive;
            e.Order = 3;
        }));

    private static VfxEffect FrostNova() => Fx("Frost Nova", 0.9, false, [WaveId, IcicleId, TwinkleId],
        E("Dust", Pixel, e =>
        {
            e.Bursts = [new(0, 22)];
            e.Shape = RingShape(6);
            e.RadialSpeed = R(40, 110);
            e.Drag = 3;
            e.Lifetime = R(0.4, 0.8);
            e.StartSize = R(0.5, 1);
            e.StartColor = G((0, 0xFFFFFFFF), (1, 0x9FE4FFFF));
            e.ColorOverLife = G((0, 0xFFFFFFFF), (0.6, 0xCFF4FFFF), (1, 0x7FD8FF00));
        }),
        E("Ring", WaveId, e =>
        {
            e.Bursts = [new(0, 1)];
            e.Lifetime = new(0.45);
            e.StartSize = new(2);
            e.ColorOverLife = G((0, 0xFFFFFFFF), (0.5, 0xCFF4FFFF), (1, 0x7FD8FF00));
            e.Order = 1;
        }),
        E("Shards", IcicleId, e =>
        {
            e.Bursts = [new(0, 16)];
            e.Shape = RingShape(4);
            e.RadialSpeed = R(90, 150);
            e.Drag = 3.5;
            e.Lifetime = R(0.45, 0.7);
            e.AlignToVelocity = true;
            e.StartColor = G((0, 0xFFFFFFFF), (1, 0x9FE4FFFF));
            e.ColorOverLife = G((0, 0xFFFFFFFF), (0.7, 0xFFFFFFFF), (1, 0x7FD8FF00));
            e.Order = 2;
        }),
        E("Glints", TwinkleId, e =>
        {
            e.Bursts = [new(0.05, 8)];
            e.Shape = CircleShape(22);
            e.Speed = R(4, 10);
            e.Lifetime = R(0.4, 0.6);
            e.StartColor = G((0, 0xFFFFFFFF), (1, 0xCFF4FFFF));
            e.ColorOverLife = Solid(0xFFFFFFFF);
            e.Blend = VfxBlend.Additive;
            e.Order = 3;
        }),
        E("Flash", Soft, e =>
        {
            e.Bursts = [new(0, 1)];
            e.Lifetime = new(0.12);
            e.StartSize = new(3);
            e.ColorOverLife = G((0, 0xFFFFFFFF), (1, 0xCFF4FF00));
            e.Blend = VfxBlend.Additive;
            e.Order = 4;
        }));

    private static VfxEffect PoisonCloud() => Fx("Poison Cloud", 2, true, [PuffId, SmallBubbleId],
        E("Cloud", PuffId, e =>
        {
            e.Rate = 6;
            e.Shape = CircleShape(12);
            e.Speed = R(3, 8);
            e.GravityY = 3;
            e.NoiseStrength = 6;
            e.Lifetime = R(1.6, 2.2);
            e.StartSize = R(0.9, 1.4);
            e.SizeOverLife = K((0, 0.5), (0.4, 1), (1, 1.1));
            e.StartColor = G((0, 0x7FD83AFF), (1, 0x3E9E3AFF));
            e.ColorOverLife = G((0, 0xFFFFFF00), (0.25, 0xFFFFFFC8), (0.7, 0xC0D0C0A0), (1, 0x80908000));
        }),
        E("Bubbles", SmallBubbleId, e =>
        {
            e.Rate = 3;
            e.Shape = BoxShape(24, 8);
            e.Direction = 90;
            e.Spread = 10;
            e.Speed = R(10, 18);
            e.NoiseStrength = 8;
            e.Lifetime = R(0.8, 1.2);
            e.ColorOverLife = G((0, 0xFFFFFF00), (0.1, 0xFFFFFFFF), (1, 0xFFFFFFFF));
            e.StartColor = Solid(0xB8FF6AFF);
            e.SubEmitter = "Pop";
            e.SubCount = 4;
            e.Order = 1;
        }),
        E("Pop", Dot, e =>
        {
            e.Speed = R(15, 25);
            e.Lifetime = R(0.15, 0.25);
            e.StartColor = Solid(0xE9FF8AFF);
            e.Order = 1;
        }),
        E("Motes", Dot, e =>
        {
            e.Rate = 8;
            e.Shape = CircleShape(16);
            e.Speed = R(2, 6);
            e.NoiseStrength = 10;
            e.Lifetime = R(0.8, 1.2);
            e.StartColor = G((0, 0xE9FF8AFF), (1, 0xA6E83AFF));
            e.ColorOverLife = InOut(0.3, 0.6);
            e.Blend = VfxBlend.Additive;
            e.Order = 2;
        }));

    // ── 마법

    private static VfxEffect EnergyCharge() => Fx("Energy Charge", 1.2, true, [],
        E("Inflow", Streak, e =>
        {
            e.Rate = 30;
            e.Shape = RingShape(30, 0.2);
            e.RadialSpeed = R(-70, -50);
            e.RadialAccel = new(-60);
            e.Lifetime = R(0.4, 0.5);
            e.AlignToVelocity = true;
            e.StartColor = G((0, 0xCFF4FFFF), (1, 0x5FC8FFFF));
            e.ColorOverLife = InOut(0.3, 0.75);
            e.Blend = VfxBlend.Additive;
        }),
        E("Swirl", Pixel, e =>
        {
            e.Rate = 16;
            e.Shape = RingShape(20);
            e.RadialAccel = new(-220);
            e.TangentialAccel = new(300);
            e.Lifetime = R(0.4, 0.6);
            e.StartSize = new(0.5);
            e.StartColor = Solid(0x9FE4FFFF);
            e.ColorOverLife = G((0, 0xFFFFFF00), (0.3, 0xFFFFFFFF), (1, 0x3FA3E800));
            e.Trail = true;
            e.TrailLifetime = 0.1;
            e.TrailWidth = 1;
            e.Blend = VfxBlend.Additive;
            e.Order = 1;
        }),
        E("Orb", Soft, e =>
        {
            e.Rate = 6;
            e.Lifetime = new(0.5);
            e.StartSize = R(1.2, 1.6);
            e.SizeOverLife = K((0, 0.7), (0.5, 1.1), (1, 0.7));
            e.ColorOverLife = G((0, 0xFFFFFFC8), (1, 0x7FD8FF00));
            e.Blend = VfxBlend.Additive;
            e.Order = 2;
        }),
        E("Core", Circle, e =>
        {
            e.Rate = 8;
            e.Lifetime = new(0.25);
            e.StartSize = new(1.2);
            e.ColorOverLife = G((0, 0xFFFFFFFF), (1, 0xCFF4FF00));
            e.Blend = VfxBlend.Additive;
            e.Order = 3;
        }));

    private static VfxEffect ShieldPulse() => Fx("Shield Pulse", 1.2, true, [ShieldId, ThinRingId, TwinkleId],
        E("Shield", ShieldId, e =>
        {
            e.Bursts = [new(0, 1)];
            e.Lifetime = new(1.22);
            e.StartSize = new(1.25);
            e.SizeOverLife = K((0, 1), (0.5, 1.04), (1, 1));
            e.StartColor = Solid(0x7FD8FFFF);
            e.ColorOverLife = G((0, 0xFFFFFFFF), (0.5, 0xE0F4FFD0), (1, 0xFFFFFFFF));
        }),
        E("Pulse", ThinRingId, e =>
        {
            e.Bursts = [new(0, 1), new(0.6, 1)];
            e.Lifetime = new(0.6);
            e.StartSize = new(1.25);
            e.SizeOverLife = K((0, 1), (1, 1.5));
            e.StartColor = Solid(0xCFF4FFFF);
            e.ColorOverLife = G((0, 0xFFFFFFE0), (1, 0x7FD8FF00));
            e.Blend = VfxBlend.Additive;
            e.Order = 1;
        }),
        E("Glints", TwinkleId, e =>
        {
            e.Rate = 4;
            e.Shape = RingShape(19);
            e.Lifetime = new(0.4);
            e.ColorOverLife = G((0, 0xFFFFFFFF), (1, 0x9FE4FFFF));
            e.Blend = VfxBlend.Additive;
            e.Order = 2;
        }),
        E("Motes", Dot, e =>
        {
            e.Rate = 10;
            e.Shape = RingShape(18, 0.3);
            e.Direction = 90;
            e.Spread = 10;
            e.Speed = R(8, 16);
            e.Lifetime = R(0.5, 0.8);
            e.StartColor = Solid(0xCFF4FFFF);
            e.ColorOverLife = InOut(0.2, 0.6);
            e.Blend = VfxBlend.Additive;
            e.Order = 2;
        }));

    private static VfxEffect BlackHole() => Fx("Black Hole", 2, true, [HaloId],
        E("Disk", Soft, e =>
        {
            e.Rate = 2;
            e.Lifetime = new(1.5);
            e.StartSize = R(4.5, 5.5);
            e.StartColor = Solid(0x6A1FB0FF);
            e.ColorOverLife = G((0, 0xFFFFFF00), (0.5, 0xFFFFFF50), (1, 0xFFFFFF00));
            e.Blend = VfxBlend.Additive;
            e.Order = -1;
        }),
        E("Debris", Streak, e =>
        {
            e.Rate = 8;
            e.Shape = RingShape(52, 0.15);
            e.RadialAccel = new(-320);
            e.TangentialAccel = new(300);
            e.Drag = 3;
            e.Lifetime = R(0.6, 0.8);
            e.AlignToVelocity = true;
            e.StartColor = Solid(0x9E7ABFFF);
            e.ColorOverLife = InOut(0.2, 0.8);
        }),
        E("Swirl", Pixel, e =>
        {
            e.Rate = 50;
            e.MaxParticles = 300;
            e.Shape = RingShape(42, 0.2);
            e.RadialAccel = R(-480, -420);
            e.TangentialAccel = R(500, 600);
            e.Drag = 4;
            e.Lifetime = R(0.45, 0.6);
            e.StartSize = new(0.5);
            e.ColorOverLife = G((0, 0x6A1FB000), (0.2, 0xB04DFFFF), (0.8, 0xE59BFFFF), (1, 0xFFFFFF00));
            e.Trail = true;
            e.TrailLifetime = 0.15;
            e.TrailWidth = 1.5;
            e.Blend = VfxBlend.Additive;
            e.Order = 1;
        }),
        E("Core", Soft, e =>
        {
            e.Bursts = [new(0, 1)];
            e.Lifetime = new(2.05);
            e.StartSize = new(2.2);
            e.SizeOverLife = K((0, 1), (0.5, 1.06), (1, 1));
            e.StartColor = Solid(0x0D0614FF);
            e.ColorOverLife = Solid(0xFFFFFFFF);
            e.Order = 10;
        }),
        E("Rim", HaloId, e =>
        {
            e.Bursts = [new(0, 1)];
            e.Lifetime = new(2.05);
            e.SizeOverLife = K((0, 1), (0.5, 1.06), (1, 1));
            e.StartColor = Solid(0xB04DFFFF);
            e.ColorOverLife = G((0, 0xFFFFFFFF), (0.5, 0xE59BFFFF), (1, 0xFFFFFFFF));
            e.Blend = VfxBlend.Additive;
            e.Order = 11;
        }));

    private static VfxEffect HolyPillar() => Fx("Holy Light Pillar", 0.8, false, [BeamId, GroundRingId, TwinkleId],
        E("Ground", GroundRingId, e =>
        {
            e.Bursts = [new(0, 1)];
            e.Lifetime = new(0.6);
            e.StartColor = Solid(0xFFE070FF);
            e.ColorOverLife = G((0, 0xFFFFFFFF), (1, 0xFFB83000));
            e.Blend = VfxBlend.Additive;
        }),
        E("Beam", BeamId, e =>
        {
            e.Bursts = [new(0, 1)];
            e.Shape = PointShape(0, 32);
            e.Lifetime = new(0.9);
            e.StartColor = Solid(0xFFF6C9FF);
            e.ColorOverLife = G((0, 0xFFFFFFFF), (0.7, 0xFFE070E0), (1, 0xFFB83000));
            e.Blend = VfxBlend.Additive;
            e.Order = 1;
        }),
        E("Rays", Streak, e =>
        {
            e.Rate = 40;
            e.Shape = BoxShape(14, 4, 0, 2);
            e.Direction = 90;
            e.Spread = 0;
            e.Speed = R(120, 200);
            e.Lifetime = R(0.2, 0.32);
            e.AlignToVelocity = true;
            e.StartSize = R(1, 1.5);
            e.ColorOverLife = G((0, 0xFFFFFFFF), (1, 0xFFE07000));
            e.Blend = VfxBlend.Additive;
            e.Order = 2;
        }),
        E("Motes", TwinkleId, e =>
        {
            e.Rate = 10;
            e.Shape = BoxShape(30, 50, 0, 25);
            e.Direction = 90;
            e.Spread = 0;
            e.Speed = R(10, 20);
            e.Lifetime = R(0.4, 0.6);
            e.StartColor = Solid(0xFFF6C9FF);
            e.ColorOverLife = Solid(0xFFFFFFFF);
            e.Blend = VfxBlend.Additive;
            e.Order = 3;
        }),
        E("Flash", Circle, e =>
        {
            e.Bursts = [new(0, 1)];
            e.Shape = PointShape(0, 4);
            e.Lifetime = new(0.15);
            e.StartSize = new(2.6);
            e.SizeOverLife = K((0, 1), (1, 0.4));
            e.ColorOverLife = G((0, 0xFFFFFFFF), (0.5, 0xFFF6C9FF), (1, 0xFFE07000));
            e.Blend = VfxBlend.Additive;
            e.Order = 4;
        }));

    // ── 알림

    private static VfxEffect Heal() => Fx("Heal", 1, false, [CrossId, TwinkleId, GroundRingId],
        E("Glow", Soft, e =>
        {
            e.Bursts = [new(0, 1)];
            e.Shape = PointShape(0, 14);
            e.Lifetime = new(0.7);
            e.StartSize = new(3);
            e.StartColor = Solid(0x9CFF8AFF);
            e.ColorOverLife = G((0, 0xFFFFFF40), (1, 0xFFFFFF00));
            e.Blend = VfxBlend.Additive;
            e.Order = -1;
        }),
        E("Ground", GroundRingId, e =>
        {
            e.Bursts = [new(0, 1)];
            e.Lifetime = new(0.6);
            e.StartColor = Solid(0x9CFF8AFF);
            e.ColorOverLife = G((0, 0xFFFFFFE0), (1, 0x46D96A00));
            e.Blend = VfxBlend.Additive;
        }),
        E("Rise", Streak, e =>
        {
            e.Rate = 12;
            e.Shape = BoxShape(24, 4, 0, 2);
            e.Direction = 90;
            e.Spread = 0;
            e.Speed = R(40, 70);
            e.Lifetime = R(0.4, 0.6);
            e.AlignToVelocity = true;
            e.StartColor = Solid(0xCFFFC0FF);
            e.ColorOverLife = InOut(0.2, 0.6);
            e.Blend = VfxBlend.Additive;
            e.Order = 1;
        }),
        E("Crosses", CrossId, e =>
        {
            e.Bursts = [new(0, 3), new(0.2, 2), new(0.4, 2)];
            e.Shape = BoxShape(28, 16, 0, 10);
            e.Direction = 90;
            e.Spread = 0;
            e.Speed = R(20, 30);
            e.Drag = 1;
            e.Lifetime = R(0.6, 0.8);
            e.SizeOverLife = K((0, 0.4), (0.15, 1.2), (0.3, 1), (1, 0.8));
            e.StartColor = G((0, 0x9CFF8AFF), (1, 0x46D96AFF));
            e.ColorOverLife = G((0, 0xFFFFFFFF), (0.75, 0xFFFFFFFF), (1, 0xFFFFFF00));
            e.Order = 3;
        }),
        E("Sparkles", TwinkleId, e =>
        {
            e.Rate = 14;
            e.Shape = BoxShape(30, 30, 0, 14);
            e.Direction = 90;
            e.Spread = 0;
            e.Speed = R(10, 20);
            e.Lifetime = R(0.4, 0.6);
            e.StartColor = G((0, 0xE8FFE0FF), (1, 0x9CFF8AFF));
            e.ColorOverLife = Solid(0xFFFFFFFF);
            e.Blend = VfxBlend.Additive;
            e.Order = 2;
        }));

    private static VfxEffect PowerUp() => Fx("Power-Up Aura", 1, true, [AuraFlameId, GroundRingId],
        E("Ground", GroundRingId, e =>
        {
            e.Bursts = [new(0, 1)];
            e.Lifetime = new(0.6);
            e.StartColor = Solid(0xFFE070FF);
            e.ColorOverLife = G((0, 0xFFFFFFC8), (1, 0xFFB83000));
            e.Blend = VfxBlend.Additive;
        }),
        E("Aura", AuraFlameId, e =>
        {
            e.Rate = 30;
            e.Shape = BoxShape(26, 6, 0, 3);
            e.Direction = 90;
            e.Spread = 4;
            e.Speed = R(30, 50);
            e.Lifetime = R(0.4, 0.6);
            e.StartSize = R(0.8, 1.1);
            e.SizeOverLife = K((0, 0.8), (0.3, 1), (1, 0.3));
            e.FrameMode = VfxFrameMode.Fps;
            e.FrameRate = 12;
            e.ColorOverLife = G((0, 0xFFE070FF), (0.5, 0xFFB830FF), (1, 0xC77B1A00));
            e.Blend = VfxBlend.Additive;
            e.Order = 1;
        }),
        E("Streaks", Streak, e =>
        {
            e.Rate = 16;
            e.Shape = BoxShape(30, 30, 0, 14);
            e.Direction = 90;
            e.Spread = 0;
            e.Speed = R(60, 100);
            e.Lifetime = R(0.2, 0.35);
            e.AlignToVelocity = true;
            e.StartColor = Solid(0xFFF6C9FF);
            e.ColorOverLife = InOut(0.2, 0.6);
            e.Blend = VfxBlend.Additive;
            e.Order = 2;
        }),
        E("Sparks", Dot, e =>
        {
            e.Rate = 10;
            e.Shape = BoxShape(30, 10, 0, 5);
            e.Direction = 90;
            e.Spread = 20;
            e.Speed = R(30, 60);
            e.NoiseStrength = 20;
            e.NoiseFrequency = 2;
            e.Lifetime = R(0.5, 0.8);
            e.ColorOverLife = G((0, 0xFFFFFFFF), (1, 0xFFE07000));
            e.Blend = VfxBlend.Additive;
            e.Order = 3;
        }));

    private static VfxEffect PickupSparkle() => Fx("Pickup Sparkle", 0.6, false, [TwinkleId, WaveId],
        E("Ring", WaveId, e =>
        {
            e.Bursts = [new(0, 1)];
            e.Lifetime = new(0.3);
            e.StartSize = new(1);
            e.StartColor = Solid(0xFFF6C9FF);
            e.ColorOverLife = G((0, 0xFFFFFFE0), (1, 0xFFE07000));
            e.Blend = VfxBlend.Additive;
        }),
        E("Burst", TwinkleId, e =>
        {
            e.Bursts = [new(0, 8)];
            e.Shape = RingShape(4);
            e.RadialSpeed = R(50, 80);
            e.Drag = 4;
            e.Lifetime = R(0.4, 0.6);
            e.ColorOverLife = G((0, 0xFFFFFFFF), (1, 0xFFE070FF));
            e.Blend = VfxBlend.Additive;
            e.Order = 1;
        }),
        E("Rise", TwinkleId, e =>
        {
            e.Bursts = [new(0.1, 5)];
            e.Shape = CircleShape(10);
            e.Direction = 90;
            e.Spread = 0;
            e.Speed = R(15, 30);
            e.Lifetime = R(0.5, 0.7);
            e.StartColor = Solid(0xFFF6C9FF);
            e.ColorOverLife = Solid(0xFFFFFFFF);
            e.Blend = VfxBlend.Additive;
            e.Order = 1;
        }),
        E("Glitter", Dot, e =>
        {
            e.Rate = 15;
            e.Shape = CircleShape(14);
            e.Lifetime = R(0.2, 0.3);
            e.ColorOverLife = G((0, 0xFFFFFFFF), (1, 0xFFE07000));
            e.Blend = VfxBlend.Additive;
            e.Order = 2;
        }),
        E("Flash", Circle, e =>
        {
            e.Bursts = [new(0, 1)];
            e.Lifetime = new(0.12);
            e.StartSize = new(2);
            e.SizeOverLife = K((0, 1), (1, 0.4));
            e.StartColor = Solid(0xFFF6C9FF);
            e.ColorOverLife = G((0, 0xFFFFFFFF), (0.5, 0xFFFFFFFF), (1, 0xFFE07000));
            e.Blend = VfxBlend.Additive;
            e.Order = 3;
        }));

    private static VfxEffect SparkleGlint() => Fx("Sparkle Glint", 1.5, true, [TwinkleId],
        E("Dust", Dot, e =>
        {
            e.Rate = 6;
            e.Shape = BoxShape(28, 28);
            e.Speed = R(2, 5);
            e.Lifetime = R(0.6, 1);
            e.ColorOverLife = G((0, 0xFFFFFF00), (0.4, 0xFFFFFFC8), (1, 0xFFFFFF00));
            e.Blend = VfxBlend.Additive;
        }),
        E("Glints", TwinkleId, e =>
        {
            e.Rate = 3;
            e.Shape = BoxShape(24, 24);
            e.Lifetime = R(0.4, 0.6);
            e.ColorOverLife = G((0, 0xFFFFFFFF), (1, 0xFFF6C9FF));
            e.Blend = VfxBlend.Additive;
            e.Order = 1;
        }),
        E("Big Glint", TwinkleId, e =>
        {
            e.Bursts = [new(0.2, 1)];
            e.Shape = PointShape(6, 6);
            e.Lifetime = new(0.45);
            e.StartSize = new(2);
            e.ColorOverLife = Solid(0xFFFFFFFF);
            e.Blend = VfxBlend.Additive;
            e.Order = 2;
        }));

    // ── 환경

    private static VfxEffect Rain() => Fx("Rain", 1, true, [],
        E("Far Drops", Streak, e =>
        {
            e.Rate = 40;
            e.Shape = LineShape(200, 10, 70);
            e.Direction = -100;
            e.Spread = 2;
            e.Speed = R(220, 250);
            e.Lifetime = new(0.6);
            e.AlignToVelocity = true;
            e.StartSize = new(0.7);
            e.StartColor = Solid(0x7088B0FF);
            e.ColorOverLife = Solid(0xFFFFFF90);
            e.Order = -1;
        }),
        E("Drops", Streak, e =>
        {
            e.Rate = 60;
            e.Shape = LineShape(200, 10, 70);
            e.Direction = -100;
            e.Spread = 2;
            e.Speed = R(290, 330);
            e.Lifetime = R(0.44, 0.5);
            e.AlignToVelocity = true;
            e.StartSize = R(1, 1.5);
            e.StartColor = Solid(0xA8C8FFFF);
            e.ColorOverLife = Solid(0xFFFFFFC0);
            e.SubEmitter = "Splash";
            e.SubCount = 3;
        }),
        E("Splash", Dot, e =>
        {
            e.MaxParticles = 300;
            e.Direction = 90;
            e.Spread = 60;
            e.Speed = R(25, 45);
            e.GravityY = -220;
            e.Lifetime = R(0.15, 0.25);
            e.StartColor = Solid(0xC8DCFFFF);
            e.ColorOverLife = G((0, 0xFFFFFFC8), (1, 0xFFFFFF00));
            e.Order = 1;
        }));

    private static VfxEffect Snow() => Fx("Snow", 2, true, [SnowflakeId],
        E("Far", Dot, e =>
        {
            e.Rate = 20;
            e.Shape = LineShape(180, 0, 70);
            e.Direction = -90;
            e.Spread = 15;
            e.Speed = R(10, 15);
            e.NoiseStrength = 10;
            e.NoiseFrequency = 0.8;
            e.Lifetime = R(5, 7);
            e.StartColor = Solid(0xB8C8E0FF);
            e.ColorOverLife = G((0, 0xFFFFFF00), (0.05, 0xFFFFFF96), (0.9, 0xFFFFFF96), (1, 0xFFFFFF00));
            e.Order = -1;
        }),
        E("Small", Pixel, e =>
        {
            e.Rate = 22;
            e.Shape = LineShape(180, 0, 70);
            e.Direction = -90;
            e.Spread = 15;
            e.Speed = R(20, 32);
            e.NoiseStrength = 18;
            e.NoiseFrequency = 0.8;
            e.Lifetime = R(3.5, 5);
            e.StartSize = R(0.5, 1);
            e.StartColor = Solid(0xE8F4FFFF);
            e.ColorOverLife = InOut(0.05, 0.9);
        }),
        E("Flakes", SnowflakeId, e =>
        {
            e.Rate = 8;
            e.Shape = LineShape(180, 0, 70);
            e.Direction = -90;
            e.Spread = 15;
            e.Speed = R(15, 25);
            e.NoiseStrength = 12;
            e.NoiseFrequency = 0.8;
            e.Lifetime = R(4, 6);
            e.ColorOverLife = InOut(0.05, 0.9);
            e.Order = 1;
        }));

    private static VfxEffect Smoke() => Fx("Smoke", 2, true, [PuffId],
        E("Wisps", Soft, e =>
        {
            e.Rate = 6;
            e.Shape = CircleShape(4);
            e.Direction = 90;
            e.Spread = 10;
            e.Speed = R(20, 30);
            e.GravityX = 8;
            e.NoiseStrength = 12;
            e.Lifetime = R(1.2, 1.6);
            e.StartSize = R(0.6, 0.9);
            e.StartColor = Solid(0x8A8494FF);
            e.ColorOverLife = G((0, 0xFFFFFF00), (0.2, 0xFFFFFF50), (1, 0xFFFFFF00));
            e.Order = -1;
        }),
        E("Puffs", PuffId, e =>
        {
            e.Rate = 5;
            e.Shape = CircleShape(4);
            e.Direction = 90;
            e.Spread = 10;
            e.Speed = R(18, 28);
            e.GravityX = 8;
            e.Drag = 0.3;
            e.NoiseStrength = 6;
            e.Lifetime = R(1.8, 2.4);
            e.StartSize = R(0.8, 1);
            e.SizeOverLife = K((0, 0.5), (1, 1.6));
            e.StartColor = G((0, 0x9A93A3FF), (1, 0x7A7385FF));
            e.ColorOverLife = G((0, 0xFFFFFF00), (0.1, 0xFFFFFFDC), (0.6, 0xFFFFFFA0), (1, 0xFFFFFF00));
        }),
        E("Dark", PuffId, e =>
        {
            e.Rate = 2;
            e.Shape = CircleShape(3);
            e.Direction = 90;
            e.Spread = 10;
            e.Speed = R(18, 26);
            e.GravityX = 8;
            e.NoiseStrength = 6;
            e.Lifetime = R(1.2, 1.6);
            e.StartSize = R(0.5, 0.7);
            e.SizeOverLife = K((0, 0.5), (1, 1.3));
            e.StartColor = Solid(0x5A5363FF);
            e.ColorOverLife = G((0, 0xFFFFFF00), (0.15, 0xFFFFFFC8), (1, 0xFFFFFF00));
            e.Order = 1;
        }));

    private static VfxEffect Embers() => Fx("Embers", 2, true, [],
        E("Glow", Soft, e =>
        {
            e.Rate = 4;
            e.Shape = LineShape(120, 0, -40);
            e.Direction = 90;
            e.Spread = 20;
            e.Speed = R(15, 35);
            e.NoiseStrength = 30;
            e.NoiseFrequency = 1.2;
            e.Lifetime = R(2, 3);
            e.StartSize = R(0.6, 0.8);
            e.StartColor = Solid(0xFF8C1AFF);
            e.ColorOverLife = G((0, 0xFFFFFF00), (0.2, 0xFFFFFF5A), (1, 0xFFFFFF00));
            e.Blend = VfxBlend.Additive;
        }),
        E("Embers", Pixel, e =>
        {
            e.Rate = 14;
            e.Shape = LineShape(120, 0, -40);
            e.Direction = 90;
            e.Spread = 20;
            e.Speed = R(15, 35);
            e.NoiseStrength = 30;
            e.NoiseFrequency = 1.2;
            e.Lifetime = R(2, 3);
            e.StartSize = R(0.5, 1);
            e.ColorOverLife = G((0, 0xFFF4A300), (0.1, 0xFFD23FFF), (0.5, 0xFF8C1AFF), (0.85, 0xE83B2AFF), (1, 0x8C1C2400));
            e.Blend = VfxBlend.Additive;
            e.Order = 1;
        }),
        E("Sparks", Dot, e =>
        {
            e.Rate = 8;
            e.Shape = LineShape(120, 0, -40);
            e.Direction = 90;
            e.Spread = 25;
            e.Speed = R(40, 60);
            e.NoiseStrength = 20;
            e.Lifetime = R(0.8, 1.2);
            e.ColorOverLife = G((0, 0xFFFFFFFF), (1, 0xFFD23F00));
            e.Blend = VfxBlend.Additive;
            e.Order = 2;
        }));

    private static VfxEffect Fireflies() => Fx("Fireflies", 3, true, [FireflyId],
        E("Specks", Dot, e =>
        {
            e.Rate = 4;
            e.Shape = BoxShape(140, 80);
            e.Speed = R(0, 4);
            e.NoiseStrength = 10;
            e.NoiseFrequency = 0.6;
            e.Lifetime = R(2, 3);
            e.StartColor = Solid(0xC8FF6AFF);
            e.ColorOverLife = G((0, 0xFFFFFF00), (0.5, 0xFFFFFF60), (1, 0xFFFFFF00));
            e.Blend = VfxBlend.Additive;
        }),
        E("Fireflies", FireflyId, e =>
        {
            e.Rate = 2.5;
            e.Shape = BoxShape(140, 80);
            e.Speed = R(0, 6);
            e.NoiseStrength = 18;
            e.NoiseFrequency = 0.6;
            e.Lifetime = R(2.5, 3.5);
            e.ColorOverLife = G((0, 0xFFFFFF00), (0.15, 0xFFFFFFFF), (0.35, 0xFFFFFF50), (0.55, 0xFFFFFFFF), (0.8, 0xFFFFFF60), (1, 0xFFFFFF00));
            e.Blend = VfxBlend.Additive;
            e.Order = 1;
        }),
        E("Near", FireflyId, e =>
        {
            e.Rate = 0.7;
            e.Shape = BoxShape(120, 60);
            e.Speed = R(0, 8);
            e.NoiseStrength = 24;
            e.NoiseFrequency = 0.5;
            e.Lifetime = R(2.5, 3.5);
            e.StartSize = new(1.5);
            e.ColorOverLife = G((0, 0xFFFFFF00), (0.2, 0xFFFFFFFF), (0.45, 0xFFFFFF60), (0.7, 0xFFFFFFFF), (1, 0xFFFFFF00));
            e.Blend = VfxBlend.Additive;
            e.Order = 2;
        }));

    private static VfxEffect FallingLeaves() => Fx("Falling Leaves", 3, true, [TumbleLeafId],
        E("Seeds", Dot, e =>
        {
            e.Rate = 3;
            e.Shape = LineShape(160, 0, 50);
            e.Direction = -80;
            e.Spread = 20;
            e.Speed = R(8, 14);
            e.NoiseStrength = 20;
            e.NoiseFrequency = 0.6;
            e.Lifetime = R(4, 5);
            e.StartColor = Solid(0xF0E6C8FF);
            e.ColorOverLife = InOut(0.05, 0.9);
            e.Order = -1;
        }),
        E("Small Leaves", Leaf, e =>
        {
            e.Rate = 2;
            e.Shape = LineShape(160, 0, 55);
            e.Direction = -80;
            e.Spread = 15;
            e.Speed = R(20, 30);
            e.NoiseStrength = 20;
            e.NoiseFrequency = 0.5;
            e.Lifetime = R(3.5, 4.5);
            e.StartRotation = R(-40, 40);
            e.AngularVelocity = R(-60, 60);
            e.StartSize = new(0.8);
            e.StartColor = G((0, 0x8C5A2BFF), (1, 0xB5372AFF));
            e.ColorOverLife = InOut(0.05, 0.9);
        }),
        E("Leaves", TumbleLeafId, e =>
        {
            e.Rate = 2.5;
            e.Shape = LineShape(160, 0, 55);
            e.Direction = -80;
            e.Spread = 15;
            e.Speed = R(15, 25);
            e.GravityY = -4;
            e.NoiseStrength = 25;
            e.NoiseFrequency = 0.5;
            e.Lifetime = R(3.5, 4.5);
            e.StartRotation = R(-40, 40);
            e.AngularVelocity = R(-40, 40);
            e.FrameMode = VfxFrameMode.Fps;
            e.FrameRate = 6;
            e.StartColor = G((0, 0xE8C547FF), (0.35, 0xE8A33BFF), (0.7, 0xD9622BFF), (1, 0xB5372AFF));
            e.ColorOverLife = InOut(0.05, 0.9);
            e.Order = 1;
        }));

    private static VfxEffect Bubbles() => Fx("Bubbles", 2, true, [SmallBubbleId, BigBubbleId],
        E("Tiny", Dot, e =>
        {
            e.Rate = 8;
            e.Shape = LineShape(50, 0, -30);
            e.Direction = 90;
            e.Spread = 5;
            e.Speed = R(30, 45);
            e.NoiseStrength = 20;
            e.Lifetime = R(1.4, 1.8);
            e.StartColor = Solid(0xB8E8FFFF);
            e.ColorOverLife = InOut(0.1, 0.7);
            e.Order = -1;
        }),
        E("Small", SmallBubbleId, e =>
        {
            e.Rate = 6;
            e.Shape = LineShape(50, 0, -30);
            e.Direction = 90;
            e.Spread = 5;
            e.Speed = R(25, 40);
            e.NoiseStrength = 15;
            e.Lifetime = R(1.5, 2.2);
            e.StartColor = Solid(0xCFEFFFFF);
            e.ColorOverLife = InOut(0.1, 0.8);
        }),
        E("Bubbles", BigBubbleId, e =>
        {
            e.Rate = 3;
            e.Shape = LineShape(50, 0, -30);
            e.Direction = 90;
            e.Spread = 5;
            e.Speed = R(20, 30);
            e.NoiseStrength = 12;
            e.Lifetime = R(2, 2.6);
            e.StartColor = Solid(0xCFEFFFFF);
            e.ColorOverLife = G((0, 0xFFFFFF00), (0.1, 0xFFFFFFDC), (1, 0xFFFFFFDC));
            e.SubEmitter = "Pop";
            e.SubCount = 4;
            e.Order = 1;
        }),
        E("Pop", Dot, e =>
        {
            e.Speed = R(15, 25);
            e.Lifetime = R(0.12, 0.2);
            e.ColorOverLife = G((0, 0xFFFFFFC8), (1, 0xFFFFFF00));
            e.Order = 1;
        }));
}
