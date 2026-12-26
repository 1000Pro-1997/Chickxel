namespace Chickxel.Core.Vfx;

// 움직임 효과(궤적·이동 먼지·잔상): 효과의 자리가 움직여야 보이는 프리셋. 효과 자리 = 칼은 손(쥔 점), 나머지는 발밑.
// 칼 궤적의 리본·불꽃 옮김 13px = 기본 소품(VfxPreviewProps.Default, 롱소드)의 칼끝 — 휘두르기 미리보기에서 궤적이 칼끝을 따른다.
// 걷기 효과의 거리당 방출은 미리보기 병아리(16px — 걷기 초당 32px)의 걸음에 맞춘 양.
public static partial class VfxPresets
{
    /// <summary>리본 방출기(효과 자리 + 옮김이 지나온 길을 띠로).</summary>
    private static VfxEmitter Ribbon(string name, Action<VfxEmitter> set) => E(name, Dot, e =>
    {
        e.Kind = VfxEmitterKind.Ribbon;
        set(e);
    });

    private static VfxEffect SwordTrail() => Fx("Sword Trail", 1, true, [],
        Ribbon("Glow", e =>
        {
            e.Shape = PointShape(13);
            e.TrailLifetime = 0.2;
            e.TrailWidth = 13;
            e.StartColor = Solid(0x6FB8FFFF);
            e.ColorOverLife = G((0, 0xFFFFFF90), (1, 0xFFFFFF00));
            e.Blend = VfxBlend.Additive;
        }),
        Ribbon("Blade Trail", e =>
        {
            e.Shape = PointShape(13);
            e.TrailLifetime = 0.16;
            e.TrailWidth = 8;
            e.ColorOverLife = G((0, 0xFFFFFFFF), (0.2, 0xFFF6D8FF), (0.45, 0xA8E4FFE0), (0.75, 0x4A8BFFA0), (1, 0x2A4AFF00));
            e.Order = 1;
        }),
        E("Sparks", Pixel, e =>
        {
            e.RateOverDistance = 0.4;
            e.MaxParticles = 60;
            e.Shape = PointShape(13);
            e.Direction = -90;
            e.Spread = 35;
            e.Speed = R(40, 90);
            e.Drag = 4;
            e.GravityY = -120;
            e.Lifetime = R(0.2, 0.35);
            e.StartSize = R(0.5, 1);
            e.ColorOverLife = G((0, 0xFFFFFFFF), (0.5, 0x9FE4FFFF), (1, 0x4A8BFF00));
            e.Blend = VfxBlend.Additive;
            e.Order = 2;
        }));

    private static VfxEffect DashAfterimage() => Fx("Dash Afterimage", 1, true, [PuffId],
        E("Afterimage", VfxBuiltinTextures.Actor, e =>
        {
            e.RateOverDistance = 0.1;
            e.MaxParticles = 40;
            e.Spread = 0;
            e.Lifetime = new(0.28);
            e.StartColor = Solid(0x7FE8FFFF);
            e.ColorOverLife = G((0, 0xFFFFFFB0), (1, 0xFFFFFF00));
            e.Order = -1;
        }),
        E("Dust", PuffId, e =>
        {
            e.RateOverDistance = 0.08;
            e.MaxParticles = 40;
            e.Shape = LineShape(8, 0, 2);
            e.Direction = 160;
            e.Spread = 20;
            e.Speed = R(15, 35);
            e.Drag = 3;
            e.GravityY = 10;
            e.Lifetime = R(0.35, 0.55);
            e.StartSize = R(0.35, 0.6);
            e.SizeOverLife = K((0, 0.6), (1, 1.2));
            e.StartColor = G((0, 0xE8DCC8FF), (1, 0xC9B79CFF));
            e.ColorOverLife = G((0, 0xFFFFFFFF), (0.6, 0xE0E0E0C0), (1, 0xB0B0B000));
            e.Order = 1;
        }),
        E("Speed Lines", Streak, e =>
        {
            e.RateOverDistance = 0.06;
            e.MaxParticles = 30;
            e.Shape = BoxShape(4, 18, -6, 12);
            e.Direction = 180;
            e.Spread = 0;
            e.Speed = R(60, 100);
            e.Lifetime = R(0.12, 0.2);
            e.AlignToVelocity = true;
            e.StartSize = R(1.5, 2.5);
            e.StartColor = Solid(0xBFF4FFFF);
            e.ColorOverLife = G((0, 0xFFFFFFD0), (1, 0xFFFFFF00));
            e.Blend = VfxBlend.Additive;
            e.Order = 2;
        }));

    private static VfxEffect RunDust() => Fx("Run Dust", 1, true, [PuffId],
        E("Puffs", PuffId, e =>
        {
            e.RateOverDistance = 0.2;
            e.MaxParticles = 40;
            e.Shape = LineShape(6, -3, 1);
            e.Direction = 150;
            e.Spread = 25;
            e.Speed = R(8, 20);
            e.Drag = 2.5;
            e.GravityY = 8;
            e.Lifetime = R(0.4, 0.6);
            e.StartSize = R(0.4, 0.7);
            e.SizeOverLife = K((0, 0.5), (1, 1.15));
            e.StartColor = G((0, 0xE8DCC8FF), (1, 0xC9B79CFF));
            e.ColorOverLife = G((0, 0xFFFFFF00), (0.15, 0xFFFFFFE0), (0.6, 0xE0E0E0A0), (1, 0xB0B0B000));
        }),
        E("Pebbles", Pixel, e =>
        {
            e.RateOverDistance = 0.1;
            e.MaxParticles = 30;
            e.Shape = LineShape(6, -2, 1);
            e.Direction = 120;
            e.Spread = 25;
            e.Speed = R(30, 60);
            e.GravityY = -260;
            e.Lifetime = R(0.25, 0.4);
            e.StartSize = R(0.5, 1);
            e.StartColor = Solid(0xA89880FF);
            e.ColorOverLife = G((0, 0xFFFFFFFF), (0.7, 0xFFFFFFFF), (1, 0xFFFFFF00));
            e.Order = 1;
        }));

    private static VfxEffect MagicTrail() => Fx("Magic Trail", 1, true, [],
        Ribbon("Glow", e =>
        {
            e.TrailLifetime = 0.35;
            e.TrailWidth = 9;
            e.StartColor = Solid(0xB050FFFF);
            e.ColorOverLife = G((0, 0xFFFFFFA0), (1, 0xFFFFFF00));
            e.Blend = VfxBlend.Additive;
        }),
        Ribbon("Core", e =>
        {
            e.TrailLifetime = 0.3;
            e.TrailWidth = 4;
            e.ColorOverLife = G((0, 0xFFFFFFFF), (0.3, 0xFFB8F8FF), (0.7, 0xC060FFC0), (1, 0x6020FF00));
            e.Blend = VfxBlend.Additive;
            e.Order = 1;
        }),
        E("Sparkles", Star, e =>
        {
            e.RateOverDistance = 0.12;
            e.MaxParticles = 60;
            e.Shape = CircleShape(3);
            e.Speed = R(5, 15);
            e.NoiseStrength = 10;
            e.NoiseFrequency = 2;
            e.Lifetime = R(0.4, 0.7);
            e.StartSize = R(0.4, 0.8);
            e.SizeOverLife = K((0, 1), (1, 0.2));
            e.StartColor = G((0, 0xFFE0FFFF), (1, 0xC0A0FFFF));
            e.ColorOverLife = G((0, 0xFFFFFFFF), (0.6, 0xFFFFFFC0), (1, 0xFFFFFF00));
            e.Blend = VfxBlend.Additive;
            e.Order = 2;
        }),
        E("Motes", Pixel, e =>
        {
            e.RateOverDistance = 0.1;
            e.MaxParticles = 60;
            e.Shape = CircleShape(4);
            e.Speed = R(3, 10);
            e.GravityY = 30;
            e.Lifetime = R(0.5, 0.9);
            e.StartSize = R(0.5, 1);
            e.StartColor = G((0, 0xE0A0FFFF), (1, 0x9060FFFF));
            e.ColorOverLife = G((0, 0xFFFFFFFF), (1, 0xFFFFFF00));
            e.Blend = VfxBlend.Additive;
            e.Order = 2;
        }));

    private static VfxEffect FootstepSparks() => Fx("Footstep Sparks", 1, true, [],
        E("Scorch Glow", Soft, e =>
        {
            e.RateOverDistance = 0.1;
            e.MaxParticles = 20;
            e.Shape = PointShape(0, 1);
            e.Lifetime = new(0.3);
            e.StartSize = R(0.8, 1.1);
            e.SizeOverLife = K((0, 1), (1, 0.6));
            e.StartColor = Solid(0xFF8C1AFF);
            e.ColorOverLife = G((0, 0xFFFFFFA0), (1, 0xFFFFFF00));
            e.Blend = VfxBlend.Additive;
        }),
        E("Embers", Pixel, e =>
        {
            e.RateOverDistance = 0.2;
            e.MaxParticles = 40;
            e.Shape = LineShape(10, 0, 1);
            e.Direction = 90;
            e.Spread = 30;
            e.Speed = R(10, 30);
            e.GravityY = 25;
            e.NoiseStrength = 15;
            e.NoiseFrequency = 2;
            e.Lifetime = R(0.5, 0.9);
            e.StartSize = R(0.5, 1);
            e.ColorOverLife = SparkRamp();
            e.Blend = VfxBlend.Additive;
            e.Order = 1;
        }),
        E("Sparks", Streak, e =>
        {
            e.RateOverDistance = 0.3;
            e.MaxParticles = 40;
            e.Shape = LineShape(8, 0, 1);
            e.Direction = 90;
            e.Spread = 50;
            e.Speed = R(50, 110);
            e.Drag = 3;
            e.GravityY = -200;
            e.Lifetime = R(0.2, 0.4);
            e.AlignToVelocity = true;
            e.StartSize = R(0.6, 1);
            e.ColorOverLife = SparkRamp();
            e.Blend = VfxBlend.Additive;
            e.Order = 2;
        }));
}
