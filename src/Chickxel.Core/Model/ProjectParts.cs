using System.Drawing;
using Chickxel.Core.Scene3D;
using Chickxel.Core.Tiles;

namespace Chickxel.Core.Model;

/// <summary>프로젝트에서 바뀐 부분(여러 개 조합 가능).</summary>
[Flags]
public enum ProjectChange
{
    None = 0,
    /// <summary>셀 픽셀 내용.</summary>
    Pixels = 1,
    /// <summary>레이어 목록·속성(이름·보이기·잠금·불투명도·순서·나무·크기·자리·피벗·스킨).</summary>
    Layers = 2,
    /// <summary>프레임 목록·속성(길이·피벗·이름·순서).</summary>
    Frames = 4,
    Tags = 8,
    /// <summary>캔버스 크기.</summary>
    Canvas = 16,
    /// <summary>Unity·내보내기 설정.</summary>
    Settings = 32,
    /// <summary>파일 경로(다른 이름으로 저장 등).</summary>
    Path = 64,
    /// <summary>영역 목록(히트박스·액션 포인트)과 그 키.</summary>
    Regions = 128,
    All = Pixels | Layers | Frames | Tags | Canvas | Settings | Path | Regions,
}

public sealed class ProjectChangedEventArgs(ProjectChange change) : EventArgs
{
    public ProjectChange Change { get; } = change;
}

/// <summary>레이어 종류.</summary>
public enum LayerKind
{
    /// <summary>일반 레이어: 셀이 캔버스 크기이고 (0,0)에 그려진다. 나무에 들 수 없다(부모·자식이 되면 먼저 <see cref="Part"/>로 바뀜).</summary>
    Normal,
    /// <summary>
    /// 자리 있는 레이어(예전 "부위"): 자기 크기의 셀을 프레임마다 갖고, 자리(<see cref="Layer.PartOffset"/> + 그 프레임에서 옮긴 거리)에 그려진다.
    /// 레이어 나무(부모·자식)에 드는 것은 이 종류뿐이다. 셀이 없는 것이 "빈 레이어"(예전 그룹 자리).
    /// </summary>
    Part,
    /// <summary>타일맵 레이어: 셀이 없고, 타일셋의 타일을 칸에 찍은 맵(<see cref="Layer.Tiles"/>)을 그린다. 모든 프레임이 같은 맵을 쓴다. 늘 최상위(부모·자식 없음).</summary>
    Tilemap,
}

/// <summary>
/// 레이어. 순서는 <see cref="SpriteProject.Layers"/>에서 0번이 맨 아래. 레이어 나무: 레이어의 자손은 그 레이어 바로 아래 번호들에 이어 붙어 있고
/// (형제끼리는 목록 순서), 그리는 차례는 부모 자신의 그림이 아래, 그 위에 자식 덩어리들이다.
/// 종류·부모·자리 속성은 <see cref="SpriteProject"/>의 메서드로만 바뀐다(실행취소됨).
/// </summary>
public sealed class Layer
{
    public Layer(string name) => Name = name;

    public string Name { get; set; }
    /// <summary>자신의 보이기(조상 중 하나라도 숨겨져 있으면 실제로는 안 보임 — <see cref="SpriteProject.IsLayerVisible(Layer)"/>).</summary>
    public bool Visible { get; set; } = true;
    /// <summary>자신의 잠금(조상 중 하나라도 잠겨 있으면 실제로 잠김 — <see cref="SpriteProject.IsLayerLocked(Layer)"/>). 잠긴 레이어에는 그릴 수 없다.</summary>
    public bool Locked { get; set; }
    /// <summary>불투명도 0~255. 자식이 있으면 자손까지 합친 그림에 한 번 입힌다.</summary>
    public byte Opacity { get; set; } = 255;
    /// <summary>블렌드 모드: 이 레이어(자식이 있으면 자손까지 합친 그림)가 그 아래 합성 결과와 섞이는 식. 마스크 레이어에서는 쓰이지 않는다.</summary>
    public LayerBlendMode BlendMode { get; set; }
    /// <summary>
    /// 아래 레이어에 클리핑: 같은 부모 아래에서 바로 밑의 클리핑하지 않은 형제(맨 아래 자식이면 부모 자신의 그림)가 그려진 자리(알파) 안에서만 보인다.
    /// 연달아 클리핑한 레이어들은 같은 바탕을 쓰고, 바탕을 숨기면 함께 숨는다. 밑에 바탕이 될 레이어가 없으면(최상위 맨 아래) 그대로 그린다. 마스크 레이어에서는 쓰이지 않는다.
    /// </summary>
    public bool ClipToBelow { get; set; }
    /// <summary>
    /// 마스크 레이어: 자신은 그려지지 않고, 같은 부모 아래 바로 밑의 마스크가 아닌 형제(와 그 자손 — 맨 아래 자식이면 부모 자신의 그림)의 알파에 이 레이어 그림의 알파를 곱한다.
    /// <see cref="Opacity"/>는 마스크 세기(낮출수록 덜 가림), 숨기면 가리지 않는다. 그 프레임에 그림이 없는(모두 투명한) 마스크도 가리지 않는다.
    /// </summary>
    public bool IsMask { get; set; }
    /// <summary>블렌드 모드·클리핑·마스크 중 하나라도 쓰는지(기본값이 아님).</summary>
    public bool HasBlending => BlendMode != LayerBlendMode.Normal || ClipToBelow || IsMask;
    /// <summary>블렌드 모드·클리핑·마스크 설정이 <paramref name="other"/>와 같은지.</summary>
    public bool SameBlending(Layer other) => BlendMode == other.BlendMode && ClipToBelow == other.ClipToBelow && IsMask == other.IsMask;

    public LayerKind Kind { get; internal set; }
    /// <summary>나무의 부모(자리 있는 레이어 <see cref="LayerKind.Part"/>). 최상위면 null.</summary>
    public Layer? Parent { get; internal set; }
    public bool IsPart => Kind == LayerKind.Part;
    public bool IsTilemap => Kind == LayerKind.Tilemap;
    /// <summary>타일맵 레이어: 쓰는 타일셋(이름표)·맵·격자 원점. 그 밖에는 null. 바꿀 때는 <see cref="SpriteProject"/>의 타일 메서드로(실행취소됨).</summary>
    public TilemapData? Tiles { get; internal set; }
    /// <summary>
    /// 3D 오브젝트 레이어의 모델(자리 있는 레이어만, 그 밖에는 null). 셀은 프레임마다 모델을 그 프레임의 변형(<see cref="Frame.ModelPoses"/>)으로 그린 그림이고
    /// (2D 픽셀로 합성·내보냄), 직접 그릴 수 없다. 바꿀 때는 <see cref="SpriteProject"/>의 3D 메서드로(실행취소됨).
    /// </summary>
    public ModelObject? Model { get; internal set; }
    /// <summary>3D 오브젝트 레이어인지(<see cref="Model"/>이 있음).</summary>
    public bool IsModel => Model is not null;
    /// <summary>자식이 있는 레이어: 타임라인에서 자식 줄을 접었는지(파일에 저장, 실행취소·수정됨 표시 없음).</summary>
    public bool Collapsed { get; internal set; }
    /// <summary>타임라인에서 효과 줄(효과마다 한 줄)을 접어 두었는지(파일에 저장, 실행취소·수정됨 표시 없음).</summary>
    public bool EffectsCollapsed { get; internal set; }
    /// <summary>
    /// 자식 자동 배치 설정(null = 끔, 자리 있는 레이어만). 켜져 있으면 바로 아래 자식들의 자리를 <see cref="SpriteProject"/>가 편집마다 다시 계산하고
    /// (자식은 자손째 옮겨 감), 그 자식들을 손으로 옮길 수 없다(먼저 끄기). 바꿀 때는 <see cref="SpriteProject.SetChildLayout"/>로(실행취소됨).
    /// </summary>
    public GroupLayout? AutoLayout { get; internal set; }
    /// <summary>부모가 자동 배치 중이라 자리를 손으로 바꿀 수 없는지.</summary>
    public bool IsAutoLaidOut => IsPart && Parent is { AutoLayout: not null };

    /// <summary>자리 있는 레이어: 셀 크기(셀은 정확히 이 크기).</summary>
    public Size PartSize { get; internal set; }
    /// <summary>
    /// 자리 있는 레이어: 프레임 캔버스 안 왼쪽 위 자리(캔버스 좌표, 부모와 관계없는 절대 자리 — 프레임마다 옮긴 거리 <see cref="Frame.PartShifts"/>를 더한 것이
    /// 그 프레임의 자리, 캔버스 밖으로 나가도 됨). 프레임의 실제 자리는 <see cref="SpriteProject.GetPartOffset"/>로 읽는다.
    /// </summary>
    public Point PartOffset { get; internal set; }
    /// <summary>자리 있는 레이어: 캔버스 안 영역(기준 자리 — 프레임의 영역은 <see cref="SpriteProject.GetPartRect"/>).</summary>
    public Rectangle PartRect => new(PartOffset, PartSize);
    /// <summary>
    /// 레이어 피벗(0~1, 아래 왼쪽 원점) — 그 프레임만의 피벗(<see cref="Frame.LayerPivots"/>)이 없는 프레임에 쓴다. 레이어 효과의 피벗이며,
    /// 자리 있는 레이어는 자기 셀 기준(레이어 아틀라스 내보내기 피벗), 일반 레이어는 캔버스 기준(<see cref="SpriteSettings.DefaultPivot"/>와 같은 공간)이다.
    /// 프레임의 실제 피벗은 <see cref="SpriteProject.GetLayerPivot"/>로 읽는다.
    /// </summary>
    public Pivot Pivot { get; internal set; } = Pivot.Center;
    /// <summary>자리 있는 레이어: 레이어 아틀라스 내보내기 9-slice 테두리(px).</summary>
    public SpriteBorder PartBorder { get; internal set; }
    /// <summary>자리 있는 레이어: 가져온 시트에서의 원래 칸(왼쪽 위 원점). "원래 위치 유지" 내보내기에 쓴다. 없으면 null.</summary>
    public Rectangle? PartSourceRect { get; internal set; }
    /// <summary>사용자 데이터(게임 코드가 읽을 자유로운 글, 없으면 빈 글). 바꿀 때는 <see cref="SpriteProject.SetLayerUserData"/>로.</summary>
    public string UserData { get; internal set; } = "";

    /// <summary>
    /// 레이어 효과(앞에서부터 차례로 적용, 비파괴 — 셀 픽셀은 그대로). 효과마다 적용 대상이 있다(<see cref="LayerEffect.IncludeChildren"/>):
    /// 자기 셀에만, 또는 자손까지 합친 그림에(자식이 있을 때만 — 없으면 자기 셀). 바꿀 때는 <see cref="SpriteProject.SetLayerEffects"/>로.
    /// </summary>
    public IReadOnlyList<LayerEffect> Effects { get; internal set; } = [];

    /// <summary>켜진 효과가 하나라도 있는지(어느 프레임이든).</summary>
    public bool HasActiveEffects => Edit.LayerEffects.AnyEnabled(Effects);

    /// <summary>프레임 <paramref name="frameIndex"/>에 입혀질(켜져 있고 프레임 범위 안인) 효과가 있는지.</summary>
    public bool HasActiveEffectsAt(int frameIndex) => Edit.LayerEffects.AnyActive(Effects, frameIndex);

    private sealed record EffectSplit(IReadOnlyList<LayerEffect> Of, IReadOnlyList<LayerEffect> Own, IReadOnlyList<LayerEffect> Subtree);

    private EffectSplit? _split;

    /// <summary>
    /// 효과 목록을 적용 대상(<see cref="LayerEffect.IncludeChildren"/>)대로 나눈 것 — 자식이 있을 때 쓴다. 같은 목록이면 늘 같은 객체를 돌려주고
    /// (렌더 캐시 열쇠가 목록 객체를 보므로), 자손까지 효과가 없으면 자기 셀 쪽이 <see cref="Effects"/> 그대로다.
    /// </summary>
    internal (IReadOnlyList<LayerEffect> Own, IReadOnlyList<LayerEffect> Subtree) SplitEffects()
    {
        var effects = Effects;
        var split = _split;
        if (split is null || !ReferenceEquals(split.Of, effects))
        {
            split = effects.Any(e => e.IncludeChildren)
                ? new EffectSplit(effects, effects.Where(e => !e.IncludeChildren).ToArray(), effects.Where(e => e.IncludeChildren).ToArray())
                : new EffectSplit(effects, effects, Array.Empty<LayerEffect>());
            _split = split;
        }
        return (split.Own, split.Subtree);
    }

    /// <summary>레이어의 첫 스킨 기본 이름(새 레이어·스킨이 없던 예전 파일, 화면 언어를 따름 — 이미 저장된 이름은 바꾸지 않음).</summary>
    public static string DefaultSkinName => Localization.DomainStrings.Project_BaseSkinName;

    private readonly List<Skin> _skins = new();
    private Skin? _activeSkin;

    /// <summary>
    /// 이 레이어의 스킨 목록(일반·자리 있는 레이어는 적어도 하나, 첫 스킨 = 기본). 스킨끼리는 서로 바뀌고(교체형), 지금 스킨(<see cref="ActiveSkin"/>)만 보인다.
    /// 비어 있던 레이어는 처음 볼 때 "기본" 스킨 하나를 만든다. 타일맵이면 빈 목록. 바꿀 때는 <see cref="SpriteProject"/>의 스킨 메서드로.
    /// 스킨이 하나뿐이면 화면에 스킨 칩을 보이지 않는다.
    /// </summary>
    public IReadOnlyList<Skin> Skins => IsTilemap ? Array.Empty<Skin>() : SkinList;

    /// <summary>스킨 목록 원본(비어 있으면 "기본"을 만든다).</summary>
    internal List<Skin> SkinList
    {
        get
        {
            if (_skins.Count == 0) _skins.Add(new Skin(DefaultSkinName));
            return _skins;
        }
    }

    /// <summary>
    /// 지금 보이는(편집·재생·합성하는) 스킨. 보기 상태라 실행취소 대상이 아니다 — <see cref="SpriteProject.SetActiveSkin"/>로 바꾼다. 타일맵이면 null.
    /// </summary>
    public Skin? ActiveSkin => IsTilemap ? null : _activeSkin is { } s && _skins.Contains(s) ? s : SkinList[0];

    /// <summary>첫 스킨(기본 스킨). 타일맵이면 null.</summary>
    public Skin? BaseSkin => IsTilemap ? null : SkinList[0];

    /// <summary>지금 고른 스킨 값 그대로(목록에 없을 수도 있음, 실행취소 복원용).</summary>
    internal Skin? ActiveSkinRaw => _activeSkin;

    internal void SetActiveSkinRaw(Skin? skin) => _activeSkin = skin;

    /// <summary>스킨 목록을 통째로 바꾼다(비어 있으면 그대로 두지 않고 다음에 볼 때 "기본"이 생김).</summary>
    internal void ReplaceSkinsRaw(IEnumerable<Skin> skins)
    {
        var list = skins.ToList();
        _skins.Clear();
        _skins.AddRange(list);
    }

    public override string ToString() => Name;
}

/// <summary>
/// 스킨(교체 변형): 레이어 하나의 이름 붙은 그림 한 벌(의상·체형 등). 레이어의 크기·자리·피벗·테두리는 모든 스킨이 같이 쓰고 셀만 스킨마다 따로다.
/// 스킨의 빈 셀은 빈 칸으로 보인다(다른 스킨 셀로 채우지 않음). 이름은 그 레이어 안에서 겹치지 않는다. 여러 레이어의 스킨 묶음은 <see cref="SkinPreset"/>.
/// </summary>
public sealed class Skin
{
    internal Skin(string name) => Name = name;

    public string Name { get; internal set; }

    public override string ToString() => Name;
}

/// <summary>스킨 프리셋 항목: 레이어에 입힐 스킨.</summary>
public readonly record struct SkinPresetEntry(Layer Layer, Skin Skin);

/// <summary>
/// 스킨 프리셋: 이름 붙은 "레이어마다 입힐 스킨" 묶음. 입히면 담긴 레이어의 지금 스킨만 바뀌고 나머지 레이어는 그대로라 여러 프리셋을 겹쳐 입힐 수 있다.
/// 레이어·스킨을 객체로 가리키므로 이름을 바꿔도 따라가고, 지운 레이어·스킨을 가리키는 항목은 입히기·합성할 때 건너뛴다(실행취소로 되살리면 다시 쓰임).
/// 이름·내용은 <see cref="SpriteProject"/>의 스킨 프리셋 메서드로만 바뀐다(실행취소됨).
/// </summary>
public sealed class SkinPreset
{
    internal SkinPreset(string name, IReadOnlyList<SkinPresetEntry> entries)
    {
        Name = name;
        Entries = entries;
    }

    public string Name { get; internal set; }

    /// <summary>레이어마다 입힐 스킨(레이어마다 하나, 등록한 차례).</summary>
    public IReadOnlyList<SkinPresetEntry> Entries { get; internal set; }

    public override string ToString() => Name;
}

/// <summary>프레임: 길이와 선택적인 피벗·칸 이름 재정의.</summary>
public sealed class Frame
{
    public const int DefaultDurationMs = 100;

    private int _durationMs = DefaultDurationMs;

    /// <summary>표시 시간(ms, 최소 1).</summary>
    public int DurationMs
    {
        get => _durationMs;
        set => _durationMs = Math.Max(1, value);
    }

    /// <summary>이 프레임만의 피벗(캔버스 기준 0~1, 아래 왼쪽 원점). null이면 프로젝트 기본 피벗.</summary>
    public Pivot? Pivot { get; set; }

    /// <summary>
    /// 레이어마다 이 프레임만의 피벗(그 레이어의 공간 — 부위는 부위 기준, 그 밖에는 캔버스 기준 0~1, 아래 왼쪽 원점). 없는 레이어는 그 레이어의 피벗(<see cref="Layer.Pivot"/>)을 쓴다.
    /// 읽을 때는 <see cref="SpriteProject.GetLayerPivot"/>, 바꿀 때는 <see cref="SpriteProject.SetLayerFramePivot"/>로. 지운 레이어의 항목은 남아도 쓰이지 않는다.
    /// </summary>
    internal Dictionary<Layer, Pivot> LayerPivots { get; } = [];

    /// <summary>
    /// 부위마다 이 프레임에서 기준 위치(<see cref="Layer.PartOffset"/>)에서 옮긴 거리(px, 0이 아닌 것만). 거리로 담으므로 기준 위치를 바꾸면(부위 옮기기·크기·자동 배치)
    /// 이 프레임도 같이 따라간다. 읽을 때는 <see cref="SpriteProject.GetPartOffset"/>, 바꿀 때는 <see cref="SpriteProject.MovePartFrom"/>로.
    /// </summary>
    internal Dictionary<Layer, Point> PartShifts { get; } = [];

    /// <summary>
    /// 3D 오브젝트 레이어마다 이 프레임의 변형(없으면 <see cref="ModelTransform.Identity"/>). 프레임마다 따로이고 사이를 채우지 않는다.
    /// 읽을 때는 <see cref="SpriteProject.GetModelTransform"/>, 바꿀 때는 <see cref="SpriteProject.SetModelTransforms"/>로.
    /// </summary>
    internal Dictionary<Layer, ModelTransform> ModelPoses { get; } = [];

    /// <summary>내보낼 때 쓸 칸 이름. null이면 이름 규칙(<c>{태그}_{번호}</c> / <c>{파일}_{프레임}</c>).</summary>
    public string? Name { get; set; }

    /// <summary>편집 하나가 끝날 때까지만: 이 프레임이 사본이면 그 원본(영역 키가 프레임을 따라가는 데 씀 — <see cref="SpriteProject"/>가 편집 끝에 비움).</summary>
    internal Frame? CopiedFrom { get; set; }
}

/// <summary>태그 재생 방향.</summary>
public enum TagDirection
{
    /// <summary>정방향: From → To.</summary>
    Forward,
    /// <summary>역방향: To → From.</summary>
    Reverse,
    /// <summary>왕복: From → To → From(양 끝은 한 번씩).</summary>
    PingPong,
}

/// <summary>태그(=애니메이션): 이름 + 연속한 프레임 범위 [From, To] + 방향·반복·색.</summary>
public sealed class AnimationTag
{
    public AnimationTag(string name, int from, int to)
    {
        Name = name;
        From = from;
        To = to;
    }

    public string Name { get; set; }
    /// <summary>시작 프레임 번호(포함).</summary>
    public int From { get; set; }
    /// <summary>끝 프레임 번호(포함).</summary>
    public int To { get; set; }
    public TagDirection Direction { get; set; } = TagDirection.Forward;
    public bool Loop { get; set; } = true;
    /// <summary>타임라인 띠 색.</summary>
    public Color32 Color { get; set; } = DefaultColors[0];
    /// <summary>사용자 데이터(게임 코드가 읽을 자유로운 글, 없으면 빈 글). 바꿀 때는 <see cref="SpriteProject.SetTagUserData"/>로.</summary>
    public string UserData { get; set; } = "";

    public int Count => To - From + 1;

    public bool Contains(int frameIndex) => frameIndex >= From && frameIndex <= To;

    /// <summary>
    /// 재생 순서의 프레임 번호들. 정방향 From..To, 역방향 To..From, 왕복 From..To..From+1(양 끝 한 번씩).
    /// </summary>
    public List<int> GetPlaybackOrder()
    {
        var order = new List<int>(Count * 2);
        switch (Direction)
        {
            case TagDirection.Reverse:
                for (int i = To; i >= From; i--) order.Add(i);
                break;
            case TagDirection.PingPong:
                for (int i = From; i <= To; i++) order.Add(i);
                for (int i = To - 1; i > From; i--) order.Add(i);
                break;
            default:
                for (int i = From; i <= To; i++) order.Add(i);
                break;
        }
        return order;
    }

    public AnimationTag Clone() => new(Name, From, To) { Direction = Direction, Loop = Loop, Color = Color, UserData = UserData };

    public override string ToString() => $"{Name} [{From}..{To}]";

    /// <summary>새 태그에 차례로 쓰는 색.</summary>
    public static IReadOnlyList<Color32> DefaultColors { get; } =
    [
        new(0x4F, 0x8E, 0xF7), new(0xF2, 0x8B, 0x3C), new(0x5C, 0xC0, 0x6B), new(0xE0, 0x55, 0x6B),
        new(0xA0, 0x6C, 0xE8), new(0x3C, 0xC4, 0xC4), new(0xE8, 0xC8, 0x3C), new(0x9A, 0x9A, 0x9A),
    ];
}

/// <summary>시트 배치 방식(프레임 시트·부위 아틀라스 공통).</summary>
public enum SheetLayout
{
    /// <summary>격자: <see cref="SheetOptions.Order"/>의 정렬 기준·줄바꿈 단위와 칸 수(<see cref="SheetOptions.Grid"/>)대로 줄·열에 놓는다.</summary>
    Grid,
    /// <summary>자동 배치: 빈틈이 적게 채워 넣는다(최대 가로·넣는 순서를 씀, 넣는 순서의 "목록 순서"는 정렬 기준대로).</summary>
    Packed,
}

/// <summary>격자 칸 수 정하기(격자 배치).</summary>
public enum SheetGrid
{
    /// <summary>자동: 시트의 긴 변(가로·세로 중 큰 값)이 가장 작게, 같으면 넓이(빈 칸)가 가장 작게, 그래도 같으면 가로로 넓게.</summary>
    Auto,
    /// <summary>가로 N칸: 한 줄에 N칸씩(넘치면 다음 줄).</summary>
    Columns,
    /// <summary>세로 N칸: 전체 줄 수가 N 이하가 되는 가장 적은 가로 칸 수(그룹이 N개보다 많으면 줄바꿈 없이).</summary>
    Rows,
}

/// <summary>격자 정렬 기준 하나.</summary>
public enum GridKey
{
    /// <summary>부위(타임라인 위 그룹·위 부위부터). 프레임 시트에는 없는 축이라 건너뛴다.</summary>
    Part,
    /// <summary>스킨(부위 아틀라스 = 그룹 안 스킨 번호, 프레임 시트 = 내보낼 스킨 항목 순서).</summary>
    Skin,
    /// <summary>
    /// 태그(태그 순서, 태그 없는 프레임은 끝). 있으면 프레임 기준은 태그 안 번호가 된다. 프레임 시트는 여러 태그에 든 프레임을 태그마다 넣고,
    /// 부위 아틀라스는 첫 태그에만 넣는다(같은 스프라이트를 두 번 만들지 않음).
    /// </summary>
    Tag,
    /// <summary>프레임 번호(같은 번호는 같은 열 — 빈 칸은 비워 둠).</summary>
    Frame,
}

/// <summary>
/// 격자 정렬·묶음: 정렬 기준(1차, 2차 …) 순서와 줄바꿈 단위(앞에서 몇 개 기준이 같은 칸끼리 한 줄로 묶어 새 줄에서 시작할지, 0 = 줄바꿈 없이 이어서).
/// 줄 안의 자리는 나머지 기준으로 정하고 같은 값은 같은 열(프레임 기준은 프레임 번호 그대로라 빈 프레임 칸은 비움). 위치만 바뀌고 칸(스프라이트) 이름은 그대로다.
/// 프레임 시트에는 부위 축이 없으므로 부위 기준은 건너뛴다(줄바꿈 단위도 남은 기준 기준으로 줄어듦).
/// </summary>
public sealed record GridOrder
{
    public GridOrder(IReadOnlyList<GridKey> keys, int rowBreak)
    {
        Keys = keys;
        RowBreak = rowBreak;
    }

    public IReadOnlyList<GridKey> Keys { get; }

    /// <summary>앞에서 이만큼의 기준이 같은 칸끼리 한 줄(그 묶음마다 새 줄). 0 = 모두 이어서(칸 수로만 줄바꿈).</summary>
    public int RowBreak { get; }

    /// <summary>부위 → 스킨 → 프레임, 부위 × 스킨마다 한 줄(프레임 시트: 스킨 항목마다 한 줄 — 기본값).</summary>
    public static GridOrder ByPart { get; } = new([GridKey.Part, GridKey.Skin, GridKey.Frame], 2);

    /// <summary>부위 → 스킨 → 태그 → 태그 안 프레임, 부위 × 스킨 × 태그마다 한 줄(프레임 시트: 태그마다 한 줄).</summary>
    public static GridOrder ByPartTag { get; } = new([GridKey.Part, GridKey.Skin, GridKey.Tag, GridKey.Frame], 3);

    /// <summary>프레임 → 부위 → 스킨, 프레임마다 한 줄.</summary>
    public static GridOrder ByFrame { get; } = new([GridKey.Frame, GridKey.Part, GridKey.Skin], 1);

    /// <summary>
    /// 바로잡는다: 부위·스킨·프레임이 한 번씩(빠진 것은 끝에), 태그는 있으면 한 번 프레임 바로 앞, 줄바꿈 단위는 0 ~ 기준 수 − 1.
    /// </summary>
    public GridOrder Normalized()
    {
        var keys = new List<GridKey>();
        foreach (var k in Keys)
            if (k != GridKey.Tag && !keys.Contains(k)) keys.Add(k);
        foreach (var k in (GridKey[])[GridKey.Part, GridKey.Skin, GridKey.Frame])
            if (!keys.Contains(k)) keys.Add(k);
        if (Keys.Contains(GridKey.Tag)) keys.Insert(keys.IndexOf(GridKey.Frame), GridKey.Tag);
        var normalized = new GridOrder(keys, Math.Clamp(RowBreak, 0, keys.Count - 1));
        return normalized == this ? this : normalized;
    }

    /// <summary>
    /// 이 시트에 쓰는 기준과 줄바꿈 단위: <paramref name="hasParts"/>가 false(프레임 시트)면 부위 기준을 빼고, 줄바꿈 단위는 앞쪽 기준 중 남은 수.
    /// </summary>
    public (IReadOnlyList<GridKey> Keys, int RowBreak) For(bool hasParts)
    {
        if (hasParts) return (Keys, RowBreak);
        var keys = Keys.Where(k => k != GridKey.Part).ToList();
        return (keys, Keys.Take(RowBreak).Count(k => k != GridKey.Part));
    }

    public bool Equals(GridOrder? other) => other is not null && RowBreak == other.RowBreak && Keys.SequenceEqual(other.Keys);

    public override int GetHashCode()
    {
        var h = new HashCode();
        h.Add(RowBreak);
        foreach (var k in Keys) h.Add(k);
        return h.ToHashCode();
    }

    public override string ToString() => Chickxel.Core.Localization.DomainStrings.FormatNaming_Rows(keys: string.Join(" → ", Keys), row: RowBreak);
}

/// <summary>칸(스프라이트) 이름 규칙(프레임 시트·부위 아틀라스 공통).</summary>
public enum SpriteNaming
{
    /// <summary>
    /// 프레임 번호: 프레임 시트 <c>{시트}_{프레임}</c>, 부위 아틀라스 프레임 0 = <c>{부위}</c>, 그다음 <c>{부위}_{프레임}</c>(프레임을 늘려도 이름이 그대로).
    /// </summary>
    FrameNumber,
    /// <summary>태그 기준: 프레임 시트 <c>{태그}_{태그 안 번호}</c>, 부위 아틀라스 <c>{부위}_{태그}_{태그 안 번호}</c>. 태그 없는 프레임은 프레임 번호 규칙.</summary>
    ByTag,
}

/// <summary>내보낼 스킨: 지금 보이는 것만 / 고른 스킨(과 착장 프리셋).</summary>
public enum SkinSource
{
    /// <summary>
    /// 지금 착장만: 프레임 시트는 지금 착장(레이어마다 지금 스킨) 합성 한 벌, 레이어 아틀라스는 레이어마다 지금 보이는 스킨.
    /// </summary>
    Current,
    /// <summary>
    /// 고른 스킨: 체크한 스킨(<see cref="SheetOptions.ExcludedSkins"/>에 없는 것)과 스킨 프리셋(<see cref="SheetOptions.Presets"/>, 프레임 시트만).
    /// 프레임 시트는 레이어의 첫 스킨이 아닌 스킨마다 "그 레이어만 그 스킨, 나머지는 지금 착장" 합성 한 벌, 프리셋마다 "지금 착장에 프리셋을 입힌" 합성 한 벌씩
    /// (스킨마다 따로 파일이 아니면 한 이미지에 모두).
    /// </summary>
    Selected,
}

/// <summary>자동 배치에서 넣는 순서.</summary>
public enum AtlasPackOrder
{
    /// <summary>목록 순서대로(정렬 기준대로).</summary>
    KeepOrder,
    /// <summary>큰 것(넓이)부터.</summary>
    LargestFirst,
}

/// <summary>내보낼 이미지 파일 형식(Unity가 가져올 수 있는 것들).</summary>
public enum ExportImageFormat
{
    /// <summary>PNG(무손실, 투명 유지) — 기본.</summary>
    Png,
    /// <summary>JPG(손실 압축, 투명 없음 — 투명한 곳은 흰색).</summary>
    Jpg,
    /// <summary>TGA(무손실 32비트, 투명 유지).</summary>
    Tga,
    /// <summary>BMP(무손실 32비트, 투명 유지).</summary>
    Bmp,
}

public static class ExportImageFormatExtensions
{
    /// <summary>점을 포함한 파일 확장자(".png" 등).</summary>
    public static string Extension(this ExportImageFormat format) => format switch
    {
        ExportImageFormat.Jpg => ".jpg",
        ExportImageFormat.Tga => ".tga",
        ExportImageFormat.Bmp => ".bmp",
        _ => ".png",
    };
}

/// <summary>
/// 시트 설정 한 벌: 프레임 시트와 부위 아틀라스에 똑같이 적용된다(<see cref="ExportSettings.Common"/>, 부위 아틀라스만 다르게 하려면 <see cref="ExportSettings.PartsOverride"/>).
/// 한쪽에 없는 축(프레임 시트의 부위)은 건너뛴다. 목록 값은 바꿀 때 새 목록으로 바꿔 넣는다.
/// </summary>
public sealed class SheetOptions
{
    private int _gridCount = 4;
    private int _spacing = 1;
    private int _maxWidth;
    private int _scale = 1;
    private GridOrder _order = GridOrder.ByPart;

    /// <summary>"가로 N칸"·"세로 N칸"의 최대 N.</summary>
    public const int MaxGridCount = 1024;

    /// <summary><see cref="Scale"/>의 최대값.</summary>
    public const int MaxScale = 16;

    /// <summary>배치(격자 / 자동 배치).</summary>
    public SheetLayout Layout { get; set; } = SheetLayout.Grid;

    /// <summary>정렬 기준과 줄바꿈 단위(넣을 때 바로잡음, <see cref="GridOrder.Normalized"/>). 기본 = 부위 → 스킨 → 프레임, 부위 × 스킨마다 한 줄.</summary>
    public GridOrder Order
    {
        get => _order;
        set => _order = value.Normalized();
    }

    /// <summary>격자 칸 수 정하기.</summary>
    public SheetGrid Grid { get; set; } = SheetGrid.Auto;

    /// <summary>"가로 N칸"·"세로 N칸"의 N(1 이상).</summary>
    public int GridCount
    {
        get => _gridCount;
        set => _gridCount = Math.Clamp(value, 1, MaxGridCount);
    }

    /// <summary>칸 사이 간격(px, 새 프로젝트 기본 1 — Unity에서 옆 칸 색이 번지지 않게).</summary>
    public int Spacing
    {
        get => _spacing;
        set => _spacing = Math.Max(0, value);
    }

    /// <summary>칸마다 투명한 테두리를 잘라낸다(피벗은 같은 지점을, 9-slice 테두리는 같은 선을 가리키도록 보정).</summary>
    public bool Trim { get; set; }

    /// <summary>시트 가로·세로를 2의 거듭제곱으로 맞춘다.</summary>
    public bool PowerOfTwo { get; set; }

    /// <summary>
    /// 결과 파일 배율(1~<see cref="MaxScale"/>, 최근접 — 픽셀을 그대로 키움). 칸을 잘라낸 뒤 키우고, 9-slice 테두리와 Unity PPU도 같은 배율을 곱해
    /// Unity에서 보이는 크기는 그대로다. 칸 사이 간격·최대 가로는 키운 결과 기준 px. 미리보기·움직임 테스트용 한 장짜리 시트에는 쓰지 않는다.
    /// </summary>
    public int Scale
    {
        get => _scale;
        set => _scale = Math.Clamp(value, 1, MaxScale);
    }

    /// <summary>자동 배치 최대 가로(px). 0이면 자동(전체 넓이의 제곱근 정도, 가장 넓은 칸 이상).</summary>
    public int MaxWidth
    {
        get => _maxWidth;
        set => _maxWidth = Math.Max(0, value);
    }

    /// <summary>자동 배치에서 넣는 순서.</summary>
    public AtlasPackOrder PackOrder { get; set; } = AtlasPackOrder.KeepOrder;

    /// <summary>태그마다 따로 파일(<c>{시트}_{태그}</c>, 태그 없는 프레임은 <c>{시트}_untagged</c>). 태그가 없거나 프레임 시트 Single 모드면 한 장.</summary>
    public bool SplitTags { get; set; }

    /// <summary>
    /// 스킨마다 따로 파일: 고른 스킨 항목마다(<see cref="SkinSource.Selected"/>) <c>{시트}@{스킨}</c>(첫 스킨 항목·부위 아틀라스 첫 스킨은 원래 이름).
    /// 끄면 한 이미지에 모두(프레임 시트 칸 이름 <c>{이름}@{스킨}</c>). 칸 이름은 파일마다 같다.
    /// </summary>
    public bool SplitSkins { get; set; }

    /// <summary>부위마다 따로 파일(<c>{부위 아틀라스}_{부위}</c>, 부위 아틀라스만 해당).</summary>
    public bool SplitParts { get; set; }

    /// <summary>칸 이름 규칙. 새 프로젝트는 태그 기준.</summary>
    public SpriteNaming Naming { get; set; } = SpriteNaming.ByTag;

    /// <summary>내보낼 스킨(지금 착장만 / 고른 스킨). 기본 = 지금 착장만.</summary>
    public SkinSource Skins { get; set; } = SkinSource.Current;

    /// <summary>
    /// 고른 스킨에서 뺄 스킨(체크 해제 — 레이어마다의 스킨 객체). 프레임 시트: 비면 스킨이 둘 이상인 레이어의 첫 스킨이 아닌 모든 스킨이 항목(지금 스킨 항목은 늘 있음).
    /// 레이어 아틀라스: 비면 아틀라스 레이어의 모든 스킨(첫 스킨 포함).
    /// </summary>
    public IReadOnlyList<Skin> ExcludedSkins { get; set; } = [];

    /// <summary>고른 스킨에 더할 착장 프리셋(프레임 시트만 — 착장마다 합성 한 벌, <c>@{착장}</c>). 지운 착장은 건너뛴다.</summary>
    public IReadOnlyList<SkinPreset> Presets { get; set; } = [];

    /// <summary>뺄 레이어(자손째 — 숨긴 것처럼): 프레임 시트 합성에서 빼고, 레이어 아틀라스에서도 그 레이어와 자손을 뺀다.</summary>
    public IReadOnlyList<Layer> ExcludedLayers { get; set; } = [];

    public SheetOptions Clone() => (SheetOptions)MemberwiseClone();

    /// <summary>다른 설정의 값을 모두 복사해 온다(목록은 바꿔 넣는 불변 목록이라 그대로 같이 씀).</summary>
    public void CopyFrom(SheetOptions other)
    {
        Layout = other.Layout;
        Order = other.Order;
        Grid = other.Grid;
        GridCount = other.GridCount;
        Spacing = other.Spacing;
        Trim = other.Trim;
        PowerOfTwo = other.PowerOfTwo;
        Scale = other.Scale;
        MaxWidth = other.MaxWidth;
        PackOrder = other.PackOrder;
        SplitTags = other.SplitTags;
        SplitSkins = other.SplitSkins;
        SplitParts = other.SplitParts;
        Naming = other.Naming;
        Skins = other.Skins;
        ExcludedSkins = other.ExcludedSkins;
        Presets = other.Presets;
        ExcludedLayers = other.ExcludedLayers;
    }
}

/// <summary>애니메이션 내보내기 형식(<see cref="AnimationExport"/>).</summary>
public enum AnimationExportFormat
{
    /// <summary>GIF 애니메이션.</summary>
    Gif,
    /// <summary>움직이는 PNG(APNG).</summary>
    Apng,
    /// <summary>프레임마다 PNG(폴더에 <c>{이름}_001.png</c> …).</summary>
    FramePngs,
}

/// <summary>
/// 내보내기 목록의 애니메이션 한 줄: 내보내기 창에서 GIF·APNG·프레임마다 PNG로 내보낸 설정과 대상. <see cref="OnSave"/>면 저장할 때도 다시 만든다
/// (<see cref="IO.AnimationExportWriter"/>). 내보내기 목록(<see cref="ExportSettings.Entries"/>)에 들어 실행취소·저장된다.
/// </summary>
public sealed class AnimationExport
{
    public AnimationExportFormat Format { get; set; }

    /// <summary>GIF·APNG = 파일, 프레임마다 PNG = 폴더. 프로젝트 파일 폴더 기준 상대 경로 또는 전체 경로.</summary>
    public string Path { get; set; } = "";

    /// <summary>범위 태그 이름(null = 모든 프레임). 그 태그가 없어지면 내보내지 않는다.</summary>
    public string? TagName { get; set; }

    /// <summary>배율(1~10, 최근접).</summary>
    public int Scale { get => _scale; set => _scale = Math.Clamp(value, 1, MaxScale); }
    private int _scale = 1;
    public const int MaxScale = 10;

    /// <summary>반복 횟수(0 = 무한). 프레임마다 PNG는 쓰지 않음.</summary>
    public int PlayCount { get; set; }

    /// <summary>배경색(null = 투명 — GIF는 알파 문턱, APNG·PNG는 알파 그대로).</summary>
    public Color32? Background { get; set; }

    /// <summary>재생 속도. 프레임마다 PNG는 쓰지 않음.</summary>
    public IO.GifTiming Timing { get; set; } = IO.GifTiming.Original;

    /// <summary>저장할 때도 이 내보내기를 다시 만든다.</summary>
    public bool OnSave { get; set; }

    /// <summary>
    /// 프레임마다 PNG를 인덱스 PNG로 쓴다(기본 켜짐). 문서가 인덱스 색 모드일 때만 쓰인다 — <see cref="IO.ProjectExport.IndexedPngPalette(SpriteProject, AnimationExport)"/>.
    /// </summary>
    public bool IndexedPng { get; set; } = true;

    public AnimationExport Clone() => (AnimationExport)MemberwiseClone();
}

/// <summary>
/// 내보내기 목록(<see cref="ExportSettings.Entries"/>)의 한 줄: 이미지 시트(<see cref="Sheet"/> — 프로젝트의 시트 설정과 같은 한 벌, 그 안의 목록은 쓰지 않음)
/// 또는 애니메이션(<see cref="Animation"/>) 중 하나. 같은 종류를 여러 줄(다른 이름·위치) 둘 수 있다.
/// </summary>
public sealed class ExportEntry
{
    private ExportEntry(ExportSettings? sheet, AnimationExport? animation)
    {
        Sheet = sheet;
        Animation = animation;
    }

    public static ExportEntry ForSheet(ExportSettings sheet) => new(sheet, null);
    public static ExportEntry ForAnimation(AnimationExport animation) => new(null, animation);

    public ExportSettings? Sheet { get; }
    public AnimationExport? Animation { get; }

    /// <summary>저장할 때도 이 줄을 다시 만든다(시트 = <see cref="ExportSettings.ExportOnSave"/>).</summary>
    public bool OnSave
    {
        get => Sheet?.ExportOnSave ?? Animation!.OnSave;
        set
        {
            if (Sheet is { } s) s.ExportOnSave = value;
            else Animation!.OnSave = value;
        }
    }

    public ExportEntry Clone() => new(Sheet?.Clone(), Animation?.Clone());
}

/// <summary>시트와 함께 쓸 게임 엔진 파일(<see cref="ExportSettings.Engine"/>).</summary>
public enum ExportEngine
{
    /// <summary>이미지만.</summary>
    None,
    /// <summary>Unity: 시트 <c>.meta</c>(스프라이트 자르기), 프리팹·애니메이션·Sprite Library.</summary>
    Unity,
    /// <summary>Godot 4: 프레임 시트로 SpriteFrames(<c>.tres</c>, 태그마다 애니메이션)와 AnimatedSprite2D 씬(<c>.tscn</c>).</summary>
    Godot,
    /// <summary>JSON 데이터(Aseprite 형식 — Phaser·PixiJS 등): 프레임 시트 파일마다 칸·태그를 적은 <c>.json</c>.</summary>
    Json,
    /// <summary>
    /// Tiled: 타일맵 레이어를 Tiled JSON 맵(<c>.tmj</c>)과 타일셋(<c>.tsj</c> + 타일 시트 PNG)으로. 프로젝트 파일에는 예전 버전이 읽을 수 있게 따로 적는다
    /// (<see cref="IO.ProjectIO"/>의 타일 내보내기 항목).
    /// </summary>
    Tiled,
}

/// <summary>
/// 저장 시 이미지 시트(프레임 시트·부위 아틀라스) + 게임 엔진 파일 내보내기 설정. 시트 설정은 <see cref="Common"/> 한 벌을 두 결과가 같이 쓰고,
/// <see cref="PartsOverride"/>가 있으면 부위 아틀라스만 그것을 쓴다("시트별 다르게" — 예전 파일을 같은 결과로 옮길 때 등).
/// </summary>
public sealed class ExportSettings
{
    private int _singleFrameIndex;

    /// <summary>프로젝트를 저장할 때 시트도 내보낼지.</summary>
    public bool ExportOnSave { get; set; } = true;

    /// <summary>내보낼 폴더. null이면 프로젝트 파일과 같은 폴더.</summary>
    public string? Folder { get; set; }

    /// <summary>프레임 시트 PNG 이름(확장자 없이). null이면 프로젝트 파일 이름.</summary>
    public string? FileName { get; set; }

    /// <summary>프레임(애니메이션) 시트를 내보낼지.</summary>
    public bool ExportFrames { get; set; } = true;

    /// <summary>
    /// 부위가 있으면 부위 아틀라스(부위 × 프레임마다 스프라이트 하나)도 내보낼지. 새 프로젝트 기본은 꺼짐(내보낼 결과 = 프레임 시트만).
    /// 저장된 파일은 저장된 값(이 값이 없던 예전 파일은 켜짐), PNG를 부위로 가져오면 켜짐.
    /// </summary>
    public bool ExportParts { get; set; }

    /// <summary>부위 아틀라스 PNG 이름(확장자 없이). null이면 <c>{프레임 시트 이름}_parts</c>.</summary>
    public string? PartsFileName { get; set; }

    /// <summary>내보낼 이미지 형식(프레임 시트·부위 아틀라스 공통).</summary>
    public ExportImageFormat ImageFormat { get; set; } = ExportImageFormat.Png;

    private int _jpegQuality = 90;

    /// <summary>JPG 품질 1~100.</summary>
    public int JpegQuality { get => _jpegQuality; set => _jpegQuality = Math.Clamp(value, 1, 100); }

    /// <summary>
    /// 색 바꾸기용으로 내보낸다(<see cref="Edit.TintBase"/>): 시트 그림을 밝기만 남긴 흰색 명암으로 바꾸고 가장 밝은 곳을 흰색으로 — 엔진에서 스프라이트 색(Unity SpriteRenderer.color,
    /// Godot modulate)을 고르면 그 색으로 칠해진다. 프레임 시트는 모든 프레임을 한 묶음, 레이어 아틀라스는 레이어마다 한 묶음으로 맞춘다. 프로젝트 그림은 그대로.
    /// </summary>
    public bool TintBase { get; set; }

    /// <summary>
    /// PNG 시트를 인덱스 PNG(팔레트 + 칸 번호)로 쓴다(기본 켜짐). 문서가 인덱스 색 모드이고 PNG이며 <see cref="TintBase"/>가 꺼져 있을 때만 쓰인다 —
    /// <see cref="IO.ProjectExport.IndexedPngPalette(SpriteProject, ExportSettings)"/>.
    /// </summary>
    public bool IndexedPng { get; set; } = true;

    /// <summary>두 결과가 같이 쓰는 시트 설정.</summary>
    public SheetOptions Common { get; private set; } = new();

    /// <summary>부위 아틀라스만 다른 시트 설정("시트별 다르게"). null이면 <see cref="Common"/>.</summary>
    public SheetOptions? PartsOverride { get; set; }

    /// <summary>프레임 시트가 쓰는 시트 설정(= <see cref="Common"/>).</summary>
    public SheetOptions Frames => Common;

    /// <summary>부위 아틀라스가 쓰는 시트 설정(<see cref="PartsOverride"/> ?? <see cref="Common"/>).</summary>
    public SheetOptions Parts => PartsOverride ?? Common;

    /// <summary>Single 모드에서 내보낼 프레임 번호(프레임 시트만).</summary>
    public int SingleFrameIndex
    {
        get => _singleFrameIndex;
        set => _singleFrameIndex = Math.Max(0, value);
    }

    /// <summary>시트와 함께 쓸 게임 엔진 파일(기본 없음 — 이미지만).</summary>
    public ExportEngine Engine { get; set; }

    /// <summary>Godot: SpriteFrames(<c>{시트}.tres</c>)와 함께 그것을 쓰는 AnimatedSprite2D 씬(<c>{시트}.tscn</c>)도 쓴다.</summary>
    public bool GodotScene { get; set; }

    /// <summary>
    /// Unity·Godot: 타일맵 레이어를 엔진의 타일맵으로도 내보낸다(Unity = 타일 시트 스프라이트·Tile 에셋·Grid/Tilemap 프리팹, Godot = TileSet <c>.tres</c>·TileMapLayer 씬).
    /// Tiled(<see cref="ExportEngine.Tiled"/>)는 이 값과 상관없이 타일맵을 내보낸다 — <see cref="WritesTilemap"/>.
    /// </summary>
    public bool ExportTilemap { get; set; }

    private int _tilePadding;

    /// <summary>타일 시트의 칸 둘레 여백(px, 0~<see cref="Tiles.TileSheetOptions.MaxPadding"/>).</summary>
    public int TilePadding { get => _tilePadding; set => _tilePadding = Math.Clamp(value, 0, Tiles.TileSheetOptions.MaxPadding); }

    /// <summary>타일 시트의 칸 둘레 여백을 칸 가장자리 픽셀로 채운다(<see cref="TilePadding"/>이 1 이상일 때).</summary>
    public bool TileExtrude { get; set; }

    /// <summary>타일맵을 엔진·Tiled 파일로 내보내는 설정인지(타일맵 레이어가 있어야 실제로 나감).</summary>
    public bool WritesTilemap => Engine == ExportEngine.Tiled || ExportTilemap && Engine is ExportEngine.Unity or ExportEngine.Godot;

    /// <summary>타일 시트 여백 설정.</summary>
    public Tiles.TileSheetOptions TileSheet => new() { Padding = TilePadding, Extrude = TileExtrude };

    /// <summary>
    /// 원래 위치 유지(부위 아틀라스 자동 배치): 가져온 칸 안에 아직 들어가는 부위는 원래 위치(왼쪽 위)에 두고, 새로 생겼거나 커진 것만 빈 곳에 배치.
    /// </summary>
    public bool KeepImportedRects { get; set; } = true;

    /// <summary>
    /// 레이어 아틀라스 옆에 Unity Sprite Library Asset(<c>.spriteLib</c>, com.unity.2d.animation)을 같이 쓴다 — 기본 <c>{아틀라스}.spriteLib</c>(레이어마다 첫 스킨)와
    /// 스킨 프리셋마다 <c>{아틀라스}@{프리셋}.spriteLib</c>
    /// (부위 아틀라스가 켜져 있을 때, 스프라이트를 가리키려고 부위 아틀라스 <c>.meta</c>도 항상 씀).
    /// </summary>
    public bool WriteSpriteLibrary { get; set; }

    /// <summary>
    /// Unity 프리팹(<c>{시트}.prefab</c>)을 같이 쓴다: 자리 있는 레이어가 있으면 레이어 나무 그대로 중첩한 오브젝트(셀 있는 레이어는 SpriteRenderer — 레이어 아틀라스 스프라이트·자리·그리는 차례),
    /// 없으면 프레임 시트 스프라이트 하나. Unity(<see cref="Engine"/>)일 때만 — <see cref="WritesUnityAssets"/>.
    /// </summary>
    public bool WritePrefab { get; set; }

    /// <summary>
    /// Unity 애니메이션을 같이 쓴다: 태그마다 클립(<c>{시트}_{태그}.anim</c>, 태그가 없으면 <c>{시트}.anim</c> 하나 — 프레임마다 스프라이트·부위 자리)과
    /// 그 클립들을 상태로 담은 Animator Controller(<c>{시트}.controller</c>). 프리팹도 쓰면 프리팹 맨 위에 그 Animator를 단다.
    /// </summary>
    public bool WriteAnimations { get; set; }

    /// <summary>
    /// 내보내기 목록의 나머지 줄들(이미지 시트·GIF·APNG·프레임마다 PNG — 같은 종류 여러 줄 가능). 이 설정 자체(프로젝트의 시트)는 목록의 첫 줄이고
    /// <see cref="ExportFrames"/>·<see cref="ExportParts"/>가 모두 꺼져 있으면 목록에 없다. 줄의 시트 설정 안의 목록은 쓰지 않는다.
    /// </summary>
    public List<ExportEntry> Entries { get; private set; } = new();

    /// <summary>목록의 첫 줄(이 설정의 시트)이 있는지.</summary>
    public bool SheetListed => ExportFrames || ExportParts;

    /// <summary>목록의 애니메이션 줄들(차례대로).</summary>
    public IEnumerable<AnimationExport> Animations => Entries.Where(e => e.Animation is not null).Select(e => e.Animation!);

    /// <summary>이 설정과 목록의 다른 시트 줄들(시트 설정이 가리키는 레이어·착장을 정리할 때 등).</summary>
    public IEnumerable<ExportSettings> AllSheets => Entries.Where(e => e.Sheet is not null).Select(e => e.Sheet!).Prepend(this);

    /// <summary>프리팹이나 애니메이션을 쓰는지(Unity 파일일 때만 — 스프라이트를 가리키려고 시트 <c>.meta</c>도 항상 씀).</summary>
    public bool WritesUnityAssets => (WritePrefab || WriteAnimations) && Engine == ExportEngine.Unity;

    public ExportSettings Clone()
    {
        var copy = (ExportSettings)MemberwiseClone();
        copy.Common = Common.Clone();
        copy.PartsOverride = PartsOverride?.Clone();
        copy.Entries = Entries.Select(e => e.Clone()).ToList();
        return copy;
    }

    /// <summary>다른 설정의 값을 모두 복사해 온다(객체는 그대로).</summary>
    public void CopyFrom(ExportSettings other)
    {
        ExportOnSave = other.ExportOnSave;
        Folder = other.Folder;
        FileName = other.FileName;
        ExportFrames = other.ExportFrames;
        ExportParts = other.ExportParts;
        PartsFileName = other.PartsFileName;
        ImageFormat = other.ImageFormat;
        JpegQuality = other.JpegQuality;
        TintBase = other.TintBase;
        IndexedPng = other.IndexedPng;
        Common.CopyFrom(other.Common);
        PartsOverride = other.PartsOverride?.Clone();
        SingleFrameIndex = other.SingleFrameIndex;
        Engine = other.Engine;
        GodotScene = other.GodotScene;
        ExportTilemap = other.ExportTilemap;
        TilePadding = other.TilePadding;
        TileExtrude = other.TileExtrude;
        KeepImportedRects = other.KeepImportedRects;
        WriteSpriteLibrary = other.WriteSpriteLibrary;
        WritePrefab = other.WritePrefab;
        WriteAnimations = other.WriteAnimations;
        Entries = other.Entries.Select(e => e.Clone()).ToList();
    }

    /// <summary>목록의 다른 시트 줄로 쓸 사본: 값은 같고 목록은 비움.</summary>
    public ExportSettings CloneSheet()
    {
        var copy = Clone();
        copy.Entries = new();
        return copy;
    }
}
