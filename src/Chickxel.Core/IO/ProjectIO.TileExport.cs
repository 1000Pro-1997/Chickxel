using Chickxel.Core.Model;

namespace Chickxel.Core.IO;

// 타일맵 내보내기 설정(ExportSettings.ExportTilemap·TilePadding·TileExtrude, 엔진 Tiled)을 프로젝트 파일에 적고 읽는다.
public static partial class ProjectIO
{
    /// <summary>
    /// 내보내기 설정의 타일맵 항목(<c>export.tiles</c>, 없으면 꺼짐). 엔진 Tiled는 예전 버전이 모르는 값이라 <c>engine</c>에는 None으로 쓰고
    /// 여기 <see cref="Tiled"/>에 적는다 — 예전 버전은 이 항목을 건너뛰고 이미지만 내보낸다.
    /// </summary>
    internal sealed class TileExportDto
    {
        /// <summary>엔진이 Tiled.</summary>
        public bool? Tiled { get; set; }
        /// <summary>Unity·Godot에서 타일맵도 내보내기.</summary>
        public bool? Map { get; set; }
        /// <summary>타일 시트 칸 둘레 여백(px).</summary>
        public int Padding { get; set; }
        /// <summary>여백을 칸 가장자리 픽셀로 채우기.</summary>
        public bool? Extrude { get; set; }

        /// <summary>파일의 <c>engine</c>에 쓸 값(Tiled는 None).</summary>
        public static ExportEngine FileEngine(ExportEngine engine) => engine == ExportEngine.Tiled ? ExportEngine.None : engine;

        public static TileExportDto? From(ExportSettings x)
            => x.Engine != ExportEngine.Tiled && !x.ExportTilemap && x.TilePadding == 0 && !x.TileExtrude
                ? null
                : new TileExportDto
                {
                    Tiled = x.Engine == ExportEngine.Tiled ? true : null,
                    Map = x.ExportTilemap ? true : null,
                    Padding = x.TilePadding,
                    Extrude = x.TileExtrude ? true : null,
                };

        /// <summary>읽은 항목을 설정에 적용한다(<paramref name="dto"/>가 없으면 꺼짐). 엔진은 먼저 적용돼 있어야 한다.</summary>
        public static void Apply(ExportSettings x, TileExportDto? dto)
        {
            if (dto?.Tiled == true) x.Engine = ExportEngine.Tiled;
            x.ExportTilemap = dto?.Map == true;
            x.TilePadding = dto?.Padding ?? 0;
            x.TileExtrude = dto?.Extrude == true;
        }
    }
}
