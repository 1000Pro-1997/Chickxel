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

    public BrushColorSource ColorSource { get; init; }
    /// <summary>획 따라 색 바꾸기에서 한 색에서 다른 색까지의 길이(px).</summary>
    public int ColorPeriod { get; init; } = 32;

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
            ColorSource = Enum.IsDefined(ColorSource) ? ColorSource : BrushColorSource.Primary,
            ColorPeriod = Math.Clamp(ColorPeriod, MinColorPeriod, MaxColorPeriod),
        };
    }

    /// <summary>획을 마친 뒤 다시 칠해야 하는지(끝 가늘게는 획 길이를 알아야 정해진다).</summary>
    public bool NeedsFinish => EndTaper > 0;

    /// <summary>
    /// 처음 쓰는 사람에게 주는 기본 브러시(이름은 <paramref name="names"/> 차례: 둥근 브러시, 가늘어지는 펜, 스프레이, 질감 붓, 부드러운 붓, 색 흩뿌리기).
    /// </summary>
    public static IReadOnlyList<BrushPreset> Defaults(IReadOnlyList<string> names) =>
    [
        new() { Name = names[0], Shape = BrushShape.Circle, Size = 3 },
        new() { Name = names[1], Shape = BrushShape.Circle, Size = 3, StartTaper = 12, EndTaper = 16, PressureSize = 80 },
        new() { Name = names[2], Shape = BrushShape.Circle, Size = 9, Spacing = 2, Texture = BrushTexture.Noise, Density = 18, PositionJitter = 2 },
        new() { Name = names[3], Shape = BrushShape.Square, Size = 6, Texture = BrushTexture.Ordered, Density = 50 },
        new() { Name = names[4], Shape = BrushShape.Circle, Size = 8, Opacity = 70, Softness = 70, PressureOpacity = 60 },
        new() { Name = names[5], Shape = BrushShape.Diamond, Size = 3, Spacing = 4, PositionJitter = 3, SizeJitter = 50, HueJitter = 20, BrightnessJitter = 15 },
    ];
}
