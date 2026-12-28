using System.Drawing;
using Chickxel.Core.Model;

namespace Chickxel.Core.IO;

// project.json의 영역 목록(ProjectDto.Regions — 없어도 되는 필드라 파일 버전은 그대로, 예전 판은 읽지 않고 버림). 실행취소 기록도 같은 꼴을 쓴다.
public static partial class ProjectIO
{
    /// <summary>읽은 프로젝트에 레이어 사용자 데이터(파일 레이어 차례)와 영역 목록을 넣는다(프레임을 모두 읽은 뒤).</summary>
    private static void ReadAnnotations(SpriteProject p, ProjectDto dto, FileIndex files, ICollection<string>? warnings)
    {
        var layers = dto.Layers ?? [];
        for (int i = 0; i < layers.Count && i < files.Layers.Count; i++)
            files.Layers[i].UserData = Region.TrimUserData(layers[i].UserData);
        p.SetRegionsRaw(RegionDto.Read(dto.Regions, p.Frames.Count, warnings));
    }

    /// <summary>영역 하나: 이름, 종류(<c>"point"</c> = 점, 없으면 상자), 색(#RRGGBB), 사용자 데이터, 키.</summary>
    internal sealed class RegionDto
    {
        public string Name { get; set; } = "";
        public string? Kind { get; set; }
        public string? Color { get; set; }
        public string? Data { get; set; }
        public List<RegionKeyDto>? Keys { get; set; }

        private const string PointKind = "point";

        /// <summary>영역 목록 → 파일 꼴(없으면 null).</summary>
        public static List<RegionDto>? From(IReadOnlyList<Region> regions) => regions.Count == 0 ? null : regions.Select(r => new RegionDto
        {
            Name = r.Name,
            Kind = r.Kind == RegionKind.Point ? PointKind : null,
            Color = r.Color.ToHex(),
            Data = r.UserData.Length > 0 ? r.UserData : null,
            Keys = r.Keys.Select(k => new RegionKeyDto
            {
                Frame = k.Frame,
                Bounds = k.Shape is not { } s ? null
                    : r.Kind == RegionKind.Point ? [s.Bounds.X, s.Bounds.Y]
                    : [s.Bounds.X, s.Bounds.Y, s.Bounds.Width, s.Bounds.Height],
                Center = k.Shape?.Center is { } c ? [c.X, c.Y, c.Width, c.Height] : null,
                Pivot = k.Shape?.Pivot is { } p ? [p.X, p.Y] : null,
            }).ToList(),
        }).ToList();

        /// <summary>
        /// 파일 꼴 → 영역 목록. 선언된 값을 믿지 않는다: 한도(<see cref="Region.MaxCount"/>)를 넘는 영역·이름 없는 영역·프레임 밖 키·모양이 틀린 키는 버리고
        /// (<paramref name="warnings"/>에 알림), 이름은 겹치지 않게, 좌표·글 길이는 한도 안으로 고친다.
        /// </summary>
        public static IReadOnlyList<Region> Read(List<RegionDto>? dtos, int frameCount, ICollection<string>? warnings)
        {
            if (dtos is not { Count: > 0 }) return [];
            var list = new List<Region>(Math.Min(dtos.Count, Region.MaxCount));
            var names = new HashSet<string>(StringComparer.Ordinal);
            int dropped = 0;
            foreach (var d in dtos)
            {
                var name = (d?.Name ?? "").Trim();
                if (name.Length > Region.MaxNameLength) name = name[..Region.MaxNameLength].TrimEnd();
                if (d is null || name.Length == 0 || list.Count >= Region.MaxCount)
                {
                    dropped++;
                    continue;
                }
                if (!names.Add(name)) names.Add(name = SpriteProject.NextNumberedName(name, names.Contains));
                var kind = string.Equals(d.Kind, PointKind, StringComparison.OrdinalIgnoreCase) ? RegionKind.Point : RegionKind.Box;
                var keys = new List<RegionKey>();
                foreach (var k in d.Keys ?? [])
                {
                    if (k is null || k.Frame < 0 || k.Frame >= frameCount)
                    {
                        dropped++;
                        continue;
                    }
                    if (k.Bounds is null) keys.Add(new RegionKey(k.Frame, null));
                    else if (k.Bounds is [var x, var y] && kind == RegionKind.Point) keys.Add(new RegionKey(k.Frame, RegionShape.At(x, y)));
                    else if (k.Bounds is [var bx, var by, var bw, var bh])
                        keys.Add(new RegionKey(k.Frame, new RegionShape(new Rectangle(bx, by, bw, bh),
                            k.Center is [var cx, var cy, var cw, var ch] ? new Rectangle(cx, cy, cw, ch) : null,
                            k.Pivot is [var px, var py] ? new Point(px, py) : null)));
                    else dropped++;
                }
                list.Add(new Region(name, kind)
                {
                    Color = Color32.TryParseHex(d.Color, out var color) ? color : Region.DefaultColors[list.Count % Region.DefaultColors.Count],
                    UserData = d.Data ?? "",
                    Keys = keys,
                }.Normalized(frameCount));
            }
            if (dropped > 0) warnings?.Add(Chickxel.Core.Localization.DomainStrings.FormatRegion_BadFileEntries(count: dropped));
            return list;
        }
    }

    /// <summary>영역 키: 프레임 번호와 모양 — 상자 <c>[x, y, w, h]</c>, 점 <c>[x, y]</c>, 없으면 '없음' 키. 가운데 칸 <c>[x, y, w, h]</c>·피벗 <c>[x, y]</c>는 상자 왼쪽 위 기준.</summary>
    internal sealed class RegionKeyDto
    {
        public int Frame { get; set; }
        public int[]? Bounds { get; set; }
        public int[]? Center { get; set; }
        public int[]? Pivot { get; set; }
    }
}
