using System.Drawing;

namespace Chickxel.Core.Model;

// 다른 편집기 문서 가져오기용 내부 구성(실행취소 기록 없이 — 막 만든 프로젝트에만 쓴다): 캔버스 밖으로 나간 셀 놓기, 링크 셀, 링크 묶음 색.
public sealed partial class SpriteProject
{
    /// <summary>
    /// 일반 레이어의 첫 스킨 셀을 캔버스 좌표 <paramref name="origin"/>에 놓인 <paramref name="image"/>로 채운다(<see cref="SetFullCel"/>과 같은 나눔):
    /// 캔버스 안은 셀, 밖으로 나간 픽셀은 캔버스 밖 그림(남기는 범위 안). 캔버스 안이 비면 셀은 두지 않는다. 캔버스에 꼭 맞는 그림은 복사하지 않고 그대로 셀로 쓴다.
    /// </summary>
    internal void SetFullCelRaw(Layer layer, Frame frame, PixelImage image, Point origin)
    {
        var key = new CelKey(layer, frame, null);
        if (origin.IsEmpty && image.Size == Size)
        {
            if (HasContent(image)) _cels[key] = image;
            return;
        }
        var (cel, overflow) = Split(image, origin, Size);
        if (HasContent(cel)) _cels[key] = cel;
        SetOverflow(key, overflow);
    }

    /// <summary>
    /// 첫 스킨 셀을 링크한다: <paramref name="to"/> 프레임이 <paramref name="from"/> 프레임의 셀 그림(일반 레이어면 캔버스 밖 그림도)을 같이 쓴다.
    /// <paramref name="from"/>에 셀이 없으면(캔버스 안이 빈 셀) 캔버스 밖 그림만 같아진다.
    /// </summary>
    internal void ShareCelRaw(Layer layer, Frame from, Frame to)
    {
        var source = new CelKey(layer, from, null);
        var target = new CelKey(layer, to, null);
        if (_cels.TryGetValue(source, out var image)) _cels[target] = image;
        if (_overflow.TryGetValue(source, out var overflow)) _overflow[target] = overflow;
    }

    /// <summary>
    /// 레이어의 링크 묶음(첫 스킨)마다 아직 색이 없으면 색을 붙인다(묶음의 첫 프레임 차례대로 그 행에서 쓰지 않은 첫 색 — <see cref="LinkCels"/>와 같은 규칙).
    /// </summary>
    internal void ColorLinksRaw(Layer layer)
    {
        foreach (var (image, _) in LinkGroupsOf(layer, null))
            if (ColorOf(image) < 0) Tagged(image, NextLinkColor(layer, null));
    }

    /// <summary>
    /// 영역 하나를 목록 끝에 넣는다: 이름은 겹치지 않게(<see cref="UniqueRegionName"/>), 키·모양은 바르게 고치고(<see cref="Region.Normalized"/> — 프레임 범위 밖 키는 버림),
    /// 모양이 나오기 전의 '없음' 키는 뺀다. 어느 프레임에도 모양이 없거나 영역 수 한도(<see cref="Region.MaxCount"/>)를 넘으면 넣지 않고 null.
    /// </summary>
    internal Region? AddRegionRaw(Region region)
    {
        if (_regions.Count >= Region.MaxCount) return null;
        var next = (region with { Name = UniqueRegionName(region.Name) }).Normalized(_frames.Count);
        int first = 0;
        while (first < next.Keys.Count && next.Keys[first].Shape is null) first++;
        if (first == next.Keys.Count) return null;
        if (first > 0) next = next with { Keys = next.Keys.Skip(first).ToArray() };
        _regions = [.. _regions, next];
        return next;
    }
}
