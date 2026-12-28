using Chickxel.Core.Model;

namespace Chickxel.Core.Vfx;

// 게임 엔진으로 내보내는 파티클 VFX. Unity 파티클 시스템(Shuriken)과 Godot 4 GPUParticles2D가 함께 가진 기능만 둔다.
// 좌표·속도는 픽셀(px), y는 위가 +(수학 좌표 — Unity와 같음, Godot·화면으로 갈 때 뒤집음). 각도는 도(°), 0 = 오른쪽, 90 = 위, 반시계가 +.
// 시간은 초. 값 범위(VfxRange)는 파티클마다 Min~Max 사이에서 무작위로 고른다.

/// <summary>최솟값~최댓값(파티클마다 그 사이 무작위). Min = Max면 한 값.</summary>
public readonly record struct VfxRange(double Min, double Max)
{
    public VfxRange(double value) : this(value, value) { }

    public bool IsConstant => Min == Max;

    /// <summary>0~1 무작위 수 <paramref name="u"/>로 범위 안의 값.</summary>
    public double At(double u) => Min + (Max - Min) * u;

    public VfxRange Clamp(double low, double high)
    {
        double a = Math.Clamp(Finite(Min), low, high), b = Math.Clamp(Finite(Max), low, high);
        return a <= b ? new VfxRange(a, b) : new VfxRange(b, a);
    }

    private static double Finite(double v) => double.IsFinite(v) ? v : 0;
}

/// <summary>곡선의 점 하나: 수명 비율 <see cref="T"/>(0~1)에서 값 <see cref="V"/>.</summary>
public readonly record struct VfxKey(double T, double V);

/// <summary>수명(0~1)에 따라 바뀌는 값: 점 사이는 곧게 잇는다(엔진에는 직선 접선으로 내보냄). 점은 T 차례, 최대 <see cref="MaxKeys"/>개.</summary>
public sealed class VfxCurve
{
    public const int MaxKeys = 8;

    public List<VfxKey> Keys { get; set; } = [new(0, 1), new(1, 1)];

    public static VfxCurve Constant(double v) => new() { Keys = [new(0, v), new(1, v)] };
    public static VfxCurve Line(double from, double to) => new() { Keys = [new(0, from), new(1, to)] };

    public double Evaluate(double t)
    {
        var k = Keys;
        if (k.Count == 0) return 1;
        if (t <= k[0].T) return k[0].V;
        for (int i = 1; i < k.Count; i++)
        {
            if (t > k[i].T) continue;
            var (a, b) = (k[i - 1], k[i]);
            double f = b.T == a.T ? 1 : (t - a.T) / (b.T - a.T);
            return a.V + (b.V - a.V) * f;
        }
        return k[^1].V;
    }

    public bool IsConstantOne => Keys.All(k => k.V == 1);

    public VfxCurve Clone() => new() { Keys = [.. Keys] };
}

/// <summary>그라데이션의 정지점: 위치 <see cref="T"/>(0~1)와 색(알파 포함).</summary>
public readonly record struct VfxColorKey(double T, Color32 Color);

/// <summary>색 그라데이션(알파 포함, 정지점 사이 RGBA를 곧게 섞음). 정지점은 T 차례, 최대 <see cref="MaxKeys"/>개(Unity 그라데이션 한도).</summary>
public sealed class VfxGradient
{
    public const int MaxKeys = 8;

    public List<VfxColorKey> Keys { get; set; } = [new(0, Color32.White), new(1, Color32.White)];

    public static VfxGradient Solid(Color32 c) => new() { Keys = [new(0, c), new(1, c)] };
    public static VfxGradient Of(params VfxColorKey[] keys) => new() { Keys = [.. keys] };

    public Color32 Evaluate(double t)
    {
        var k = Keys;
        if (k.Count == 0) return Color32.White;
        if (t <= k[0].T) return k[0].Color;
        for (int i = 1; i < k.Count; i++)
        {
            if (t > k[i].T) continue;
            var (a, b) = (k[i - 1], k[i]);
            double f = b.T == a.T ? 1 : (t - a.T) / (b.T - a.T);
            return Lerp(a.Color, b.Color, f);
        }
        return k[^1].Color;
    }

    public static Color32 Lerp(Color32 a, Color32 b, double f)
    {
        static byte L(byte x, byte y, double f) => (byte)Math.Clamp(Math.Round(x + (y - x) * f), 0, 255);
        return new Color32(L(a.R, b.R, f), L(a.G, b.G, f), L(a.B, b.B, f), L(a.A, b.A, f));
    }

    public bool IsSolidWhite => Keys.All(k => k.Color == Color32.White);

    public VfxGradient Clone() => new() { Keys = [.. Keys] };
}

/// <summary>파티클이 태어나는 자리의 모양.</summary>
public enum VfxShapeKind
{
    /// <summary>한 점.</summary>
    Point,
    /// <summary>원 안(반지름 <see cref="VfxShape.Radius"/>).</summary>
    Circle,
    /// <summary>원 둘레(띠 두께 <see cref="VfxShape.Thickness"/> 비율, 0 = 선).</summary>
    Ring,
    /// <summary>사각형 안(<see cref="VfxShape.Width"/>×<see cref="VfxShape.Height"/>).</summary>
    Box,
    /// <summary>가로 선(길이 <see cref="VfxShape.Width"/>, <see cref="VfxShape.Angle"/>로 기울임).</summary>
    Line,
}

/// <summary>태어나는 자리: 모양과 크기, 중심에서 옮긴 거리, 돌린 각도.</summary>
public sealed class VfxShape
{
    public VfxShapeKind Kind { get; set; } = VfxShapeKind.Point;
    public double Radius { get; set; } = 8;
    /// <summary>고리의 띠 두께(반지름에 대한 비율 0~1, 0 = 둘레 선만).</summary>
    public double Thickness { get; set; }
    /// <summary>원·고리의 호(°, 360 = 한 바퀴). 0°(오른쪽)부터 반시계로.</summary>
    public double Arc { get; set; } = 360;
    public double Width { get; set; } = 16;
    public double Height { get; set; } = 16;
    public double OffsetX { get; set; }
    public double OffsetY { get; set; }
    /// <summary>모양을 돌린 각도(°, 상자·선·호의 시작).</summary>
    public double Angle { get; set; }

    public VfxShape Clone() => (VfxShape)MemberwiseClone();
}

/// <summary>순간 방출: 시작부터 <see cref="Time"/>초에 <see cref="Count"/>개를 한꺼번에.</summary>
public readonly record struct VfxBurst(double Time, int Count);

/// <summary>파티클 그림의 섞기 방식.</summary>
public enum VfxBlend
{
    /// <summary>보통(알파로 덮음).</summary>
    Alpha,
    /// <summary>더하기(빛나는 불꽃·번쩍임).</summary>
    Additive,
}

/// <summary>그림 프레임을 넘기는 방식(그림에 프레임이 여럿일 때).</summary>
public enum VfxFrameMode
{
    /// <summary>수명 동안 처음 → 끝 프레임을 한 번.</summary>
    OverLifetime,
    /// <summary>초당 <see cref="VfxEmitter.FrameRate"/> 프레임으로 되풀이.</summary>
    Fps,
    /// <summary>태어날 때 무작위 한 프레임으로 고정.</summary>
    Random,
}

/// <summary>하위 방출이 일어나는 때.</summary>
public enum VfxSubTrigger
{
    /// <summary>부모 파티클이 사라질 때 그 자리에서.</summary>
    Death,
    /// <summary>부모 파티클이 태어날 때.</summary>
    Birth,
}

/// <summary>방출기 종류.</summary>
public enum VfxEmitterKind
{
    /// <summary>파티클 무리(보통).</summary>
    Particles,
    /// <summary>
    /// 리본(칼 휘두른 자국·이동 궤적): 효과의 자리(+ 모양 옮김)가 지나온 길을 <see cref="VfxEmitter.TrailLifetime"/>초만큼 띠로 그린다.
    /// 굵기 <see cref="VfxEmitter.TrailWidth"/>(앞) → 0(끝), 색 = 처음 색 × 수명에 따른 색(앞 0 → 끝 1). 파티클 설정(방출·속도·힘·그림)은 쓰지 않는다.
    /// Unity = TrailRenderer, Godot = Line2D(지나온 자리를 적는 짧은 스크립트).
    /// </summary>
    Ribbon,
}

/// <summary>방출기 하나(Unity 자식 ParticleSystem · Godot GPUParticles2D 노드 하나).</summary>
public sealed class VfxEmitter
{
    public const int MaxParticlesLimit = 5000;

    public string Name { get; set; } = "Emitter";
    public bool Enabled { get; set; } = true;
    public VfxEmitterKind Kind { get; set; } = VfxEmitterKind.Particles;

    // ── 때와 방출
    /// <summary>효과가 시작되고 나서 이 방출기가 시작할 때까지(초). 반복하는 효과도 처음 한 번만 기다린다.</summary>
    public double Delay { get; set; }
    /// <summary>초당 방출 수(효과 길이 동안).</summary>
    public double Rate { get; set; } = 10;
    public List<VfxBurst> Bursts { get; set; } = [];
    /// <summary>
    /// 효과의 자리가 1px 움직일 때마다 방출 수(0 = 끔) — 걸을 때 먼지·이동 잔상. 초당 방출과 더해진다.
    /// Unity = Rate over Distance(월드 공간에서만), Godot은 없음(시간으로만 방출 — 내보내기 안내에 적힘).
    /// </summary>
    public double RateOverDistance { get; set; }
    /// <summary>한꺼번에 살아 있을 수 있는 최대 수.</summary>
    public int MaxParticles { get; set; } = 200;
    public VfxRange Lifetime { get; set; } = new(0.6, 1.0);
    /// <summary>켜면 파티클이 월드에 남는다(효과를 옮기면 꼬리처럼 뒤에 남음). 끄면 효과를 따라 함께 움직인다.</summary>
    public bool WorldSpace { get; set; } = true;

    // ── 모양과 처음 움직임
    public VfxShape Shape { get; set; } = new();
    /// <summary>나아갈 방향(°, 0 = 오른쪽, 90 = 위).</summary>
    public double Direction { get; set; } = 90;
    /// <summary>방향에서 양쪽으로 퍼지는 각(°, 0~180 — 180 = 모든 방향).</summary>
    public double Spread { get; set; } = 15;
    /// <summary>처음 속력(px/s) — 방향 쪽으로.</summary>
    public VfxRange Speed { get; set; } = new(30, 60);
    /// <summary>모양 중심에서 바깥으로의 처음 속력(px/s, 음수 = 안쪽).</summary>
    public VfxRange RadialSpeed { get; set; } = new(0);

    // ── 힘
    /// <summary>늘 주는 가속(px/s², y 위 +). 중력은 GravityY 음수.</summary>
    public double GravityX { get; set; }
    public double GravityY { get; set; }
    /// <summary>중심에서 바깥으로의 가속(px/s², 음수 = 끌어당김).</summary>
    public VfxRange RadialAccel { get; set; } = new(0);
    /// <summary>중심을 도는 방향 가속(px/s², + = 반시계).</summary>
    public VfxRange TangentialAccel { get; set; } = new(0);
    /// <summary>공기 저항(1/s): 매초 속도가 e^(−값)배로 준다.</summary>
    public double Drag { get; set; }
    /// <summary>흔들림 세기(px/s, 0 = 끔)와 빈도(1/s, 클수록 잘게).</summary>
    public double NoiseStrength { get; set; }
    public double NoiseFrequency { get; set; } = 1;

    // ── 회전과 크기
    public VfxRange StartRotation { get; set; } = new(0);
    /// <summary>회전 속도(°/s, + = 반시계).</summary>
    public VfxRange AngularVelocity { get; set; } = new(0);
    /// <summary>켜면 그림이 나아가는 방향으로 돈다(시작 회전·회전 속도 대신).</summary>
    public bool AlignToVelocity { get; set; }
    /// <summary>처음 크기 배율(1 = 그림 원래 픽셀 크기).</summary>
    public VfxRange StartSize { get; set; } = new(1);
    /// <summary>수명에 따른 크기 배율(처음 크기에 곱함).</summary>
    public VfxCurve SizeOverLife { get; set; } = VfxCurve.Constant(1);

    // ── 색
    /// <summary>처음 색: 태어날 때 이 그라데이션에서 무작위 한 자리(한 색이면 두 점 같은 색).</summary>
    public VfxGradient StartColor { get; set; } = VfxGradient.Solid(Color32.White);
    /// <summary>수명에 따른 색(처음 색에 곱함 — 알파로 사라지기).</summary>
    public VfxGradient ColorOverLife { get; set; } = VfxGradient.Of(new(0, Color32.White), new(1, new Color32(255, 255, 255, 0)));

    // ── 그림
    /// <summary>
    /// 그림 id(<see cref="VfxEffect.Textures"/>의 id 또는 기본 그림 <c>builtin:…</c> — <see cref="VfxBuiltinTextures"/>).
    /// <see cref="VfxBuiltinTextures.Actor"/>면 효과가 붙은 대상의 지금 그림(애니메이션 오브젝트·VFX 탭 참고 그림 — <see cref="VfxSimulation.Actor"/>)을
    /// 태어날 때 떠서 쓴다 → 잔상. 엔진 내보내기에는 없는 기능이라 그 방출기는 빠진다(내보내기 안내).
    /// </summary>
    public string Texture { get; set; } = "builtin:dot";
    public VfxFrameMode FrameMode { get; set; } = VfxFrameMode.OverLifetime;
    public double FrameRate { get; set; } = 12;
    public VfxBlend Blend { get; set; } = VfxBlend.Alpha;
    /// <summary>그리는 차례(클수록 위).</summary>
    public int Order { get; set; }

    // ── 꼬리
    /// <summary>파티클 뒤에 꼬리(지나온 자리)를 그린다.</summary>
    public bool Trail { get; set; }
    /// <summary>꼬리 길이(초 — 이만큼 전 자리까지).</summary>
    public double TrailLifetime { get; set; } = 0.15;
    /// <summary>꼬리 굵기(px, 앞쪽 — 끝으로 가며 0).</summary>
    public double TrailWidth { get; set; } = 2;

    // ── 하위 방출
    /// <summary>이 방출기 파티클마다 다른 방출기를 터뜨린다(그 방출기의 이름, 비우면 끔). 대상 방출기는 스스로 방출하지 않고 여기서만 터진다.</summary>
    public string SubEmitter { get; set; } = "";
    public VfxSubTrigger SubTrigger { get; set; } = VfxSubTrigger.Death;
    public int SubCount { get; set; } = 5;

    public VfxEmitter Clone()
    {
        var c = (VfxEmitter)MemberwiseClone();
        c.Bursts = [.. Bursts];
        c.Shape = Shape.Clone();
        c.SizeOverLife = SizeOverLife.Clone();
        c.StartColor = StartColor.Clone();
        c.ColorOverLife = ColorOverLife.Clone();
        return c;
    }
}

/// <summary>VFX 안에 넣은 그림: 프레임들을 가로 <see cref="Columns"/>칸으로 늘어놓은 시트(프레임 크기 <see cref="FrameWidth"/>×<see cref="FrameHeight"/>).</summary>
public sealed class VfxTexture
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public int FrameWidth { get; set; }
    public int FrameHeight { get; set; }
    public int Columns { get; set; } = 1;
    public int Rows { get; set; } = 1;
    public int FrameCount { get; set; } = 1;
    public PixelImage Sheet { get; set; } = new(1, 1);
    /// <summary>프레임 안의 중심점(px, 왼쪽 위 원점·아래로 +y). NaN = 프레임 한가운데. 파티클 자리에 이 점이 놓이고 이 점을 축으로 돈다.</summary>
    public double PivotX { get; set; } = double.NaN;
    public double PivotY { get; set; } = double.NaN;

    /// <summary>프레임 <paramref name="i"/>의 시트 안 왼쪽 위.</summary>
    public (int X, int Y) FrameOrigin(int i) => (i % Columns * FrameWidth, i / Columns * FrameHeight);

    /// <summary>프레임 그림들로 시트를 만든다(같은 크기여야 함).</summary>
    public static VfxTexture FromFrames(string id, string name, IReadOnlyList<PixelImage> frames)
    {
        if (frames.Count == 0) throw new ArgumentException("no frames", nameof(frames));
        int w = frames[0].Width, h = frames[0].Height;
        int cols = (int)Math.Ceiling(Math.Sqrt(frames.Count)), rows = (frames.Count + cols - 1) / cols;
        var sheet = new PixelImage(w * cols, h * rows);
        for (int i = 0; i < frames.Count; i++)
        {
            var f = frames[i];
            if (f.Width != w || f.Height != h) throw new ArgumentException("frame sizes differ", nameof(frames));
            int ox = i % cols * w, oy = i / cols * h;
            for (int y = 0; y < h; y++) Array.Copy(f.Pixels, y * w, sheet.Pixels, (oy + y) * sheet.Width + ox, w);
        }
        return new VfxTexture { Id = id, Name = name, FrameWidth = w, FrameHeight = h, Columns = cols, Rows = rows, FrameCount = frames.Count, Sheet = sheet };
    }

    /// <summary>프레임 <paramref name="i"/>를 떼어 낸 그림.</summary>
    public PixelImage Frame(int i)
    {
        var img = new PixelImage(FrameWidth, FrameHeight);
        var (ox, oy) = FrameOrigin(Math.Clamp(i, 0, FrameCount - 1));
        for (int y = 0; y < FrameHeight; y++) Array.Copy(Sheet.Pixels, (oy + y) * Sheet.Width + ox, img.Pixels, y * FrameWidth, FrameWidth);
        return img;
    }

    public VfxTexture Clone()
    {
        var c = (VfxTexture)MemberwiseClone();
        c.Sheet = Sheet.Clone();
        return c;
    }
}

/// <summary>미리보기·굽기에서 효과를 움직여 보는 길(끌지 않아도 궤적·먼지·잔상이 보이게).</summary>
public enum VfxMotion
{
    /// <summary>제자리.</summary>
    None,
    /// <summary>칼 휘두르기: 손 자리에서 칼 방향(회전)이 위 뒤 → 아래 앞으로 빠르게 돈다. 리본은 모양 옮김(칼 길이)으로 칼끝을 따른다.</summary>
    Swing,
    /// <summary>대시: 왼쪽에서 오른쪽으로 빠르게 미끄러졌다 멈춘다.</summary>
    Dash,
    /// <summary>원: 반시계로 계속 돈다(회전 = 나아가는 방향).</summary>
    Circle,
    /// <summary>걷기: 왼쪽에서 오른쪽으로 고르게 걷는다(병아리는 걸은 거리대로 다리를 움직임).</summary>
    Walk,
}

/// <summary>미리보기 병아리가 휘두르기(<see cref="VfxMotion.Swing"/>) 때 손에 드는 소품(미리보기 전용 — 내보내기와 상관없음, 그림은 <c>VfxPreviewProps</c>).</summary>
public enum VfxPreviewProp
{
    /// <summary>빈손.</summary>
    None,
    ShortSword,
    Sword,
    Katana,
    Axe,
    Spear,
    Staff,
}

/// <summary>VFX 하나: 방출기들(겹쳐 그림)과 그 그림들, 길이·반복, 내보낼 때의 픽셀/유닛.</summary>
public sealed class VfxEffect
{
    public const int MaxEmitters = 16;
    public const int MaxTextures = 32;
    /// <summary>휘두르기 미리보기의 기본 소품.</summary>
    public const VfxPreviewProp DefaultPreviewProp = VfxPreviewProp.Sword;

    public string Name { get; set; } = "VFX";
    /// <summary>한 바퀴 길이(초): 방출기가 초당 방출을 하는 시간이자 순간 방출 시각의 기준.</summary>
    public double Duration { get; set; } = 1;
    /// <summary>되풀이(불·오라·날씨) / 한 번(폭발·베기·피격).</summary>
    public bool Loop { get; set; } = true;
    /// <summary>엔진의 1유닛 = 몇 픽셀(Unity 스프라이트 Pixels Per Unit과 같게).</summary>
    public int PixelsPerUnit { get; set; } = 16;
    /// <summary>미리보기(VFX 탭·썸네일·패키지 미리보기)에서 효과를 움직일 길 — 궤적·이동 먼지·잔상은 움직여야 보인다. 엔진 내보내기에는 쓰지 않는다.</summary>
    public VfxMotion PreviewMotion { get; set; } = VfxMotion.None;
    /// <summary>미리보기 움직임의 빠르기(배, <see cref="VfxMotionPath.MinSpeed"/>~<see cref="VfxMotionPath.MaxSpeed"/>) — 미리보기 전용.</summary>
    public double PreviewSpeed { get; set; } = 1;
    /// <summary>휘두르기 미리보기에서 병아리가 드는 소품 — 미리보기 전용.</summary>
    public VfxPreviewProp PreviewProp { get; set; } = DefaultPreviewProp;
    public List<VfxEmitter> Emitters { get; set; } = [];
    public List<VfxTexture> Textures { get; set; } = [];

    public VfxEmitter? FindEmitter(string name) => Emitters.FirstOrDefault(e => e.Name == name);

    /// <summary>다른 방출기의 하위 방출 대상인지(그러면 스스로 방출하지 않음).</summary>
    public bool IsSubEmitterTarget(VfxEmitter e) => Emitters.Any(o => o != e && o.Enabled && o.SubEmitter == e.Name && e.Name.Length > 0);

    /// <summary>그림 id의 그림(넣은 그림 또는 기본 그림, 없으면 점).</summary>
    public VfxTexture ResolveTexture(string? id)
        => Textures.FirstOrDefault(t => t.Id == id) ?? VfxBuiltinTextures.Get(id) ?? VfxBuiltinTextures.Get(VfxBuiltinTextures.Dot)!;

    public VfxEffect Clone() => new()
    {
        Name = Name,
        Duration = Duration,
        Loop = Loop,
        PixelsPerUnit = PixelsPerUnit,
        PreviewMotion = PreviewMotion,
        PreviewSpeed = PreviewSpeed,
        PreviewProp = PreviewProp,
        Emitters = Emitters.Select(e => e.Clone()).ToList(),
        Textures = Textures.Select(t => t.Clone()).ToList(),
    };
}
