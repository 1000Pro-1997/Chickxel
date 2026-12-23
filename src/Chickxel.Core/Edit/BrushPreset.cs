namespace Chickxel.Core.Edit;

/// <summary>브러시 도장 안쪽을 다 칠하지 않고 일부만 칠하는 무늬(밀도 <see cref="BrushPreset.Density"/>만큼).</summary>
public enum BrushTexture
{
    /// <summary>도장 전체를 칠한다.</summary>
    None = 0,
    /// <summary>도장마다 달라지는 무작위 점(스프레이).</summary>
    Noise = 1,
    /// <summary>캔버스에 고정된 4×4 Bayer 무늬(겹쳐 칠해도 같은 칸 — 픽셀 아트 질감).</summary>
    Ordered = 2,
    /// <summary>캔버스에 고정된 가로 줄(밀도 25% = 4줄마다 한 줄, 50% = 한 줄 건너 한 줄 …).</summary>
    HorizontalLines = 3,
    /// <summary>캔버스에 고정된 세로 줄.</summary>
    VerticalLines = 4,
    /// <summary>캔버스에 고정된 빗금(왼쪽 아래 → 오른쪽 위).</summary>
    DiagonalLines = 5,
    /// <summary>캔버스에 고정된 격자(가로·세로 줄이 함께).</summary>
    Grid = 6,
    /// <summary>캔버스에 고정된 망점(4×4 칸마다 가운데부터 커지는 점 — 만화 톤).</summary>
    Halftone = 7,
    /// <summary>캔버스 칸마다 고정된 무작위 점(종이 결 — 겹쳐 칠해도 같은 칸).</summary>
    Grain = 8,
    /// <summary>그림 무늬(<see cref="BrushPreset.TextureImage"/>를 캔버스에 바둑판처럼 깔고 밝고 진한 칸일수록 칠함 — 밀도가 낮을수록 진한 칸만).</summary>
    Image = 9,
}

/// <summary>브러시 도장의 색을 고르는 방법.</summary>
public enum BrushColorSource
{
    /// <summary>누른 버튼의 색(왼쪽 = 기본색, 오른쪽 = 보조색).</summary>
    Primary = 0,
    /// <summary>누른 버튼의 반대 색(왼쪽 = 보조색).</summary>
    Secondary = 1,
    /// <summary>도장마다 두 색 중 무작위.</summary>
    Random = 2,
    /// <summary>획을 따라 두 색 사이를 오간다(<see cref="BrushPreset.ColorPeriod"/>px마다 한 번 건너감).</summary>
    AlongStroke = 3,
    /// <summary>도장마다 두 색 사이의 무작위 섞임.</summary>
    RandomBlend = 4,
    /// <summary>획을 따라 색조가 한 바퀴씩 돈다(<see cref="BrushPreset.ColorPeriod"/>px에 한 바퀴, 기본색의 채도·명도 — 회색이면 선명한 색으로).</summary>
    Rainbow = 5,
    /// <summary>획 처음 기본색에서 <see cref="BrushPreset.ColorPeriod"/>px 동안 보조색으로 한 번 바뀌고 그 뒤로는 보조색.</summary>
    AlongOnce = 6,
}

/// <summary>획 따라 두 색이 바뀌는 모양(<see cref="BrushColorSource.AlongStroke"/>·<see cref="BrushColorSource.AlongOnce"/>).</summary>
public enum BrushColorCurve
{
    /// <summary>고르게 오간다(기본색 → 보조색 → 기본색 …, 한 번 바뀜은 고르게).</summary>
    PingPong = 0,
    /// <summary>부드럽게 오간다(양 끝에서 천천히 — 물결).</summary>
    Smooth = 1,
    /// <summary>한쪽으로 되풀이(기본색 → 보조색, 다시 기본색에서 뚝 시작).</summary>
    Repeat = 2,
    /// <summary>딱딱 바뀐다(섞지 않고 두 색 띠 — 줄무늬).</summary>
    Step = 3,
}

/// <summary>가장자리 흐림이 옅어지는 모양.</summary>
public enum BrushSoftEdge
{
    /// <summary>가운데에서 가장자리까지 고르게 옅어짐.</summary>
    Linear = 0,
    /// <summary>양 끝에서 천천히 바뀌는 부드러운 흐림.</summary>
    Smooth = 1,
    /// <summary>가운데는 진하고 가장자리 가까이에서만 옅어짐.</summary>
    Edge = 2,
    /// <summary>반투명 대신 캔버스에 고정된 점(4×4 Bayer)으로 성글어짐 — 칠한 칸은 늘 불투명(픽셀 아트).</summary>
    Dither = 3,
}

/// <summary>
/// 사용자 브러시(브러시 도구의 프리셋 하나): 도장 모양·크기·간격·무늬, 불투명도·가장자리 흐림, 시작·끝 가늘게(force fade), 필압·속도에 따른 크기·불투명도,
/// 흔들림(위치·크기·색조·채도·명도), 색 고르기. 값은 <see cref="Normalized"/>로 범위 안에 맞춘다. 그리기는 <see cref="BrushStroke"/>.
/// </summary>
public sealed record BrushPreset
{
    public const int MaxSpacing = 64;
    public const int MaxTaper = 512;
    public const int MaxPositionJitter = 32;
    public const int MaxHueJitter = 180;
    public const int MinColorPeriod = 2, MaxColorPeriod = 512;
    public const int MaxAngle = 359;
    public const int MinRoundness = 5;
    public const int MaxCount = 16;
    public const int MaxNameLength = 100;

    /// <summary>바뀌지 않는 이름표(GUID, 받은 브러시는 에셋 ID).</summary>
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public string Name { get; init; } = "";

    public BrushShape Shape { get; init; } = BrushShape.Circle;
    /// <summary>커스텀 모양(null = <see cref="Shape"/>의 사각·원·마름모). 있으면 이 그림을 도장 크기에 맞춰 찍는다(가장자리 흐림은 쓰지 않음).</summary>
    public BrushTip? Tip { get; init; }
    /// <summary>커스텀 모양의 불투명도를 덮는 정도로 쓸지(끄면 칸이 있으면 꽉 칠함).</summary>
    public bool TipAlpha { get; init; } = true;
    /// <summary>도장 한 변(px, 1~<see cref="BrushFootprint.MaxSize"/>) — 가늘게·필압·속도·흔들림은 여기서 줄이거나 늘린다.</summary>
    public int Size { get; init; } = 3;
    /// <summary>도장 사이 거리(px, 1 = 이어진 선).</summary>
    public int Spacing { get; init; } = 1;
    public BrushTexture Texture { get; init; }
    /// <summary>무늬를 쓸 때 칠하는 칸의 비율(%, 1~100).</summary>
    public int Density { get; init; } = 100;

    /// <summary>불투명도(%, 1~100). 한 획 안에서 겹쳐 칠해도 더 진해지지 않는다.</summary>
    public int Opacity { get; init; } = 100;
    /// <summary>가장자리 흐림(%, 0 = 또렷, 100 = 가운데에서 가장자리까지 옅어짐).</summary>
    public int Softness { get; init; }
    /// <summary>가장자리 흐림이 옅어지는 모양.</summary>
    public BrushSoftEdge SoftEdge { get; init; }

    /// <summary>도장 각도(°, 0~<see cref="MaxAngle"/>, 시계 방향). 둥근 도장은 <see cref="Roundness"/>로 납작하게 했을 때 보인다.</summary>
    public int Angle { get; init; }
    /// <summary>도장을 획 방향으로 돌린다(<see cref="Angle"/>은 그 방향에서 더 돌리는 값).</summary>
    public bool FollowStroke { get; init; }
    /// <summary>도장 둥글기(%, <see cref="MinRoundness"/>~100): 100 = 그대로, 낮을수록 세로로 납작(붓끝·펜촉).</summary>
    public int Roundness { get; init; } = 100;
    /// <summary>한 자리에 찍는 도장 수(1~<see cref="MaxCount"/>) — 위치 흔들림과 함께 쓰면 흩뿌림.</summary>
    public int Count { get; init; } = 1;

    /// <summary>획 처음 이 길이(px) 동안 가늘었다가 굵어진다(0 = 끔).</summary>
    public int StartTaper { get; init; }
    /// <summary>획 끝 이 길이(px) 동안 가늘어진다(0 = 끔, 획을 마치면 다시 칠함).</summary>
    public int EndTaper { get; init; }
    /// <summary>가장 가는 끝의 크기(크기의 %, 0~100).</summary>
    public int TaperMinSize { get; init; }
    /// <summary>가늘어지는 곳은 불투명도도 같이 옅게.</summary>
    public bool TaperOpacity { get; init; }

    /// <summary>필압이 크기에 주는 영향(%, 0 = 없음, 100 = 살짝 누르면 아주 가늘게). 마우스는 늘 꽉 누른 것으로 본다.</summary>
    public int PressureSize { get; init; }
    /// <summary>필압이 불투명도에 주는 영향(%, 0~100).</summary>
    public int PressureOpacity { get; init; }
    /// <summary>속도가 크기에 주는 영향(%, −100~100): 양수 = 빠르면 굵게, 음수 = 빠르면 가늘게.</summary>
    public int SpeedSize { get; init; }

    /// <summary>도장 위치 흔들림(px, 0~<see cref="MaxPositionJitter"/>).</summary>
    public int PositionJitter { get; init; }
    /// <summary>도장 크기 흔들림(%, 0~100 — 이만큼까지 작아짐).</summary>
    public int SizeJitter { get; init; }
    /// <summary>색조 흔들림(°, 0~<see cref="MaxHueJitter"/>).</summary>
    public int HueJitter { get; init; }
    /// <summary>채도 흔들림(%p, 0~100).</summary>
    public int SaturationJitter { get; init; }
    /// <summary>명도 흔들림(%p, 0~100).</summary>
    public int BrightnessJitter { get; init; }
    /// <summary>각도 흔들림(°, 0~180 — 도장마다 이만큼까지 무작위로 돌림).</summary>
    public int AngleJitter { get; init; }
    /// <summary>불투명도 흔들림(%, 0~100 — 도장마다 이만큼까지 옅어짐).</summary>
    public int OpacityJitter { get; init; }
    /// <summary>도장마다 무작위로 좌우 뒤집기(커스텀 모양·납작하게 돌린 도장에서 보임).</summary>
    public bool FlipJitter { get; init; }

    public BrushColorSource ColorSource { get; init; }
    /// <summary>획 따라 색 바꾸기에서 한 색에서 다른 색까지의 길이(px).</summary>
    public int ColorPeriod { get; init; } = 32;
    /// <summary>획 따라 두 색이 바뀌는 모양(오감·부드럽게·되풀이·딱딱).</summary>
    public BrushColorCurve ColorCurve { get; init; }
    /// <summary>
    /// 보조색 쪽 불투명도(%, 1~100 — <see cref="Opacity"/>에 곱함): 두 색을 쓰는 방법(두 색 중 무작위·획 따라·두 색 사이)에서 보조색에 가까울수록 이만큼까지 옅어진다.
    /// 100이면 두 색 모두 같은 불투명도.
    /// </summary>
    public int SecondaryOpacity { get; init; } = 100;

    // ── 겹쳐 칠하기
    /// <summary>흐름(%, 1~100): 겹쳐 진해지기(<see cref="BuildUp"/>)에서 도장 하나가 칠하는 진하기 — 겹칠수록 <see cref="Opacity"/>까지 쌓인다.</summary>
    public int Flow { get; init; } = 100;
    /// <summary>한 획 안에서 겹쳐 칠하면 진해진다(끄면 칸마다 가장 진한 한 번만 — 기본).</summary>
    public bool BuildUp { get; init; }
    /// <summary>에어브러시: 누르고 멈춰 있어도 그 자리에 계속 뿌린다(<see cref="AirbrushRate"/>번/초).</summary>
    public bool Airbrush { get; init; }
    public int AirbrushRate { get; init; } = 20;

    // ── 섞기
    /// <summary>섞기 모드(곱하기·스크린 등).</summary>
    public BrushBlend Blend { get; init; }
    /// <summary>물감 섞기(%, 0~100): 캔버스 색을 묻혀 가며 칠한다(높을수록 밑색이 많이 섞이고 오래 끌림).</summary>
    public int Mix { get; init; }

    // ── 무늬 변형(캔버스에 고정된 무늬 · 그림 무늬)
    /// <summary>무늬 크기 배율(1~8).</summary>
    public int TextureScale { get; init; } = 1;
    /// <summary>무늬 각도(°, 0~179 — 가로 줄을 돌리면 해칭).</summary>
    public int TextureAngle { get; init; }
    /// <summary>무늬 뒤집기(칠하던 칸과 빼던 칸을 맞바꿈).</summary>
    public bool TextureInvert { get; init; }
    /// <summary>그림 무늬(<see cref="BrushTexture.Image"/>)의 그림.</summary>
    public BrushTip? TextureImage { get; init; }

    // ── 모양 여럿
    /// <summary>커스텀 모양(<see cref="Tip"/>) 뒤에 번갈아 찍을 모양들(8개까지).</summary>
    public BrushList<BrushTip> ExtraTips { get; init; } = BrushList<BrushTip>.Empty;
    public BrushTipOrder TipOrder { get; init; }

    // ── 이중 브러시
    public BrushDualMode DualMode { get; init; }
    public BrushShape DualShape { get; init; } = BrushShape.Circle;
    /// <summary>두 번째 도장 크기(px, 1~32).</summary>
    public int DualSize { get; init; } = 4;
    /// <summary>두 번째 도장 흩뿌림(px, 0~32).</summary>
    public int DualScatter { get; init; } = 3;
    /// <summary>도장 하나마다 두 번째 도장 수(1~8).</summary>
    public int DualCount { get; init; } = 3;

    // ── 입력 → 값 연결(8개까지)
    public BrushList<BrushDynamic> Dynamics { get; init; } = BrushList<BrushDynamic>.Empty;

    // ── 엔진
    public BrushEngine Engine { get; init; }
    /// <summary>털·입자 수(2~48).</summary>
    public int Hairs { get; init; } = 12;
    /// <summary>털 붓에서 털이 마르는 길이(px, 0 = 마르지 않음 — 털마다 이 길이의 절반~전부).</summary>
    public int InkLength { get; init; }
    /// <summary>스케치 선이 닿는 거리·입자가 날아가는 거리(px, 2~128).</summary>
    public int Reach { get; init; } = 24;
    /// <summary>스케치 선 밀도(%, 1~100).</summary>
    public int SketchDensity { get; init; } = 30;

    public const int MaxExtraTips = 8, MaxDynamics = 8, MaxHairs = 48, MaxReach = 128, MaxInkLength = 2048, MaxTextureScale = 8, MaxDualCount = 8;

    /// <summary>모든 값을 범위 안으로 맞춘 사본(정의되지 않은 열거 값은 기본값, 이름은 앞뒤 공백을 떼고 <see cref="MaxNameLength"/>자까지).</summary>
    public BrushPreset Normalized()
    {
        var name = (Name ?? "").Trim();
        if (name.Length > MaxNameLength) name = name[..MaxNameLength];
        return this with
        {
            Id = string.IsNullOrWhiteSpace(Id) ? Guid.NewGuid().ToString("N") : Id,
            Name = name,
            Shape = Enum.IsDefined(Shape) ? Shape : BrushShape.Circle,
            Size = Math.Clamp(Size, 1, BrushFootprint.MaxSize),
            Spacing = Math.Clamp(Spacing, 1, MaxSpacing),
            Texture = Enum.IsDefined(Texture) ? Texture : BrushTexture.None,
            Density = Math.Clamp(Density, 1, 100),
            Opacity = Math.Clamp(Opacity, 1, 100),
            Softness = Math.Clamp(Softness, 0, 100),
            StartTaper = Math.Clamp(StartTaper, 0, MaxTaper),
            EndTaper = Math.Clamp(EndTaper, 0, MaxTaper),
            TaperMinSize = Math.Clamp(TaperMinSize, 0, 100),
            PressureSize = Math.Clamp(PressureSize, 0, 100),
            PressureOpacity = Math.Clamp(PressureOpacity, 0, 100),
            SpeedSize = Math.Clamp(SpeedSize, -100, 100),
            PositionJitter = Math.Clamp(PositionJitter, 0, MaxPositionJitter),
            SizeJitter = Math.Clamp(SizeJitter, 0, 100),
            HueJitter = Math.Clamp(HueJitter, 0, MaxHueJitter),
            SaturationJitter = Math.Clamp(SaturationJitter, 0, 100),
            BrightnessJitter = Math.Clamp(BrightnessJitter, 0, 100),
            Angle = ((Angle % 360) + 360) % 360,
            Roundness = Math.Clamp(Roundness, MinRoundness, 100),
            Count = Math.Clamp(Count, 1, MaxCount),
            AngleJitter = Math.Clamp(AngleJitter, 0, 180),
            OpacityJitter = Math.Clamp(OpacityJitter, 0, 100),
            ColorSource = Enum.IsDefined(ColorSource) ? ColorSource : BrushColorSource.Primary,
            ColorPeriod = Math.Clamp(ColorPeriod, MinColorPeriod, MaxColorPeriod),
            ColorCurve = Enum.IsDefined(ColorCurve) ? ColorCurve : BrushColorCurve.PingPong,
            SecondaryOpacity = Math.Clamp(SecondaryOpacity, 1, 100),
            SoftEdge = Enum.IsDefined(SoftEdge) ? SoftEdge : BrushSoftEdge.Linear,
            Flow = Math.Clamp(Flow, 1, 100),
            AirbrushRate = Math.Clamp(AirbrushRate, 1, 60),
            Blend = Enum.IsDefined(Blend) ? Blend : BrushBlend.Normal,
            Mix = Math.Clamp(Mix, 0, 100),
            TextureScale = Math.Clamp(TextureScale, 1, MaxTextureScale),
            TextureAngle = ((TextureAngle % 180) + 180) % 180,
            ExtraTips = ExtraTips is null ? BrushList<BrushTip>.Empty
                : ExtraTips.Count > MaxExtraTips ? new BrushList<BrushTip>(ExtraTips.Take(MaxExtraTips)) : ExtraTips,
            TipOrder = Enum.IsDefined(TipOrder) ? TipOrder : BrushTipOrder.Sequence,
            DualMode = Enum.IsDefined(DualMode) ? DualMode : BrushDualMode.Off,
            DualShape = Enum.IsDefined(DualShape) ? DualShape : BrushShape.Circle,
            DualSize = Math.Clamp(DualSize, 1, BrushFootprint.MaxSize),
            DualScatter = Math.Clamp(DualScatter, 0, MaxPositionJitter),
            DualCount = Math.Clamp(DualCount, 1, MaxDualCount),
            Dynamics = Dynamics is null ? BrushList<BrushDynamic>.Empty : new BrushList<BrushDynamic>(Dynamics.Take(MaxDynamics).Select(d => d.Normalized())),
            Engine = Enum.IsDefined(Engine) ? Engine : BrushEngine.Stamp,
            Hairs = Math.Clamp(Hairs, 2, MaxHairs),
            InkLength = Math.Clamp(InkLength, 0, MaxInkLength),
            Reach = Math.Clamp(Reach, 2, MaxReach),
            SketchDensity = Math.Clamp(SketchDensity, 1, 100),
        };
    }

    /// <summary>획을 마친 뒤 다시 칠해야 하는지(끝 가늘게는 획 길이를 알아야 정해진다).</summary>
    public bool NeedsFinish => EndTaper > 0;

    /// <summary>도장을 돌리거나 납작하게·뒤집어 찍는지(아니면 픽셀 아트 도장 모양을 그대로 씀).</summary>
    public bool Transforms => Angle != 0 || FollowStroke || AngleJitter > 0 || Roundness < 100 || FlipJitter
        || Dynamics.Any(d => d.Target is BrushTarget.Angle or BrushTarget.Roundness);

    /// <summary>
    /// 처음 쓰는 사람에게 주는 기본 브러시(이름은 <paramref name="names"/> 차례: 둥근 브러시, 가늘어지는 펜, 스프레이, 질감 붓, 부드러운 붓, 색 흩뿌리기, 납작 펜).
    /// </summary>
    public static IReadOnlyList<BrushPreset> Defaults(IReadOnlyList<string> names) =>
    [
        new() { Name = names[0], Shape = BrushShape.Circle, Size = 3 },
        new() { Name = names[1], Shape = BrushShape.Circle, Size = 3, StartTaper = 12, EndTaper = 16, PressureSize = 80 },
        new() { Name = names[2], Shape = BrushShape.Circle, Size = 9, Spacing = 2, Texture = BrushTexture.Noise, Density = 18, PositionJitter = 2 },
        new() { Name = names[3], Shape = BrushShape.Square, Size = 6, Texture = BrushTexture.Ordered, Density = 50 },
        new() { Name = names[4], Shape = BrushShape.Circle, Size = 8, Opacity = 70, Softness = 70, PressureOpacity = 60 },
        new() { Name = names[5], Shape = BrushShape.Diamond, Size = 3, Spacing = 4, PositionJitter = 3, SizeJitter = 50, HueJitter = 20, BrightnessJitter = 15 },
        new() { Name = names[6], Shape = BrushShape.Circle, Size = 9, Roundness = 25, Angle = 45, PressureSize = 40 },
    ];
}
