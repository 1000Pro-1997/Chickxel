using System.Drawing;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Chickxel.Core.Model;

namespace Chickxel.Core.IO;

// 영역(히트박스·액션 포인트)과 사용자 데이터를 엔진 파일에 싣기: Aseprite 형식 JSON의 meta.slices·data, Unity 프리팹·클립의 BoxCollider2D·빈 오브젝트,
// Godot 씬의 Area2D·Marker2D. 영역·사용자 데이터가 없는 문서의 결과는 이 기능이 없을 때와 같다.
public static partial class ProjectExport
{
    // ───────────── JSON(Aseprite 형식) ─────────────

    /// <summary>
    /// <c>meta.layers</c>(사용자 데이터가 있는 레이어가 있을 때만 — 모든 레이어의 이름·불투명도·부모(<c>group</c>)·<c>data</c>)와
    /// <c>meta.slices</c>(영역이 있을 때만)를 쓴다. Aseprite가 만든 JSON과 같은 꼴이다:
    /// 슬라이스마다 <c>name</c>·<c>color</c>(<c>#rrggbbaa</c>)·<c>data</c>(있을 때)·<c>keys</c>[{<c>frame</c>, <c>bounds</c>, <c>center</c>?, <c>pivot</c>?}].
    /// <para>
    /// 좌표는 원래 프레임(캔버스) 기준 × 시트 배율이고 잘라 내기(trim)와는 관계없다(Aseprite <c>--scale</c>·<c>--trim</c>과 같음 — 칸의 <c>spriteSourceSize</c>를 빼면 칸 안 자리).
    /// <c>frame</c>은 이 JSON의 칸 차례 번호이고, 칸 차례로 보아 모양이 바뀌는 칸마다 키를 쓴다. 영역이 없어지는 칸은 크기 0인 <c>bounds</c>,
    /// 점은 한 칸(배율 × 배율) <c>bounds</c>에 <c>pivot</c> (0, 0)이다.
    /// </para>
    /// </summary>
    private static void WriteAnnotationMeta(Utf8JsonWriter w, SpriteProject project, SheetResult sheet)
    {
        if (project.Layers.Any(l => l.UserData.Length > 0))
        {
            w.WriteStartArray("layers");
            foreach (var layer in project.Layers)
            {
                w.WriteStartObject();
                w.WriteString("name", layer.Name);
                if (layer.Parent is { } parent) w.WriteString("group", parent.Name);
                w.WriteNumber("opacity", layer.Opacity);
                if (layer.UserData.Length > 0) w.WriteString("data", layer.UserData);
                w.WriteEndObject();
            }
            w.WriteEndArray();
        }
        if (project.Regions.Count == 0) return;
        int scale = Math.Max(1, sheet.Scale);
        w.WriteStartArray("slices");
        foreach (var region in project.Regions)
        {
            w.WriteStartObject();
            w.WriteString("name", region.Name);
            var c = region.Color;
            if (c.A > 0) w.WriteString("color", string.Create(CultureInfo.InvariantCulture, $"#{c.R:x2}{c.G:x2}{c.B:x2}{c.A:x2}"));
            if (region.UserData.Length > 0) w.WriteString("data", region.UserData);
            var keys = new List<(int Frame, RegionShape? Shape)>();
            RegionShape? shown = null;
            for (int i = 0; i < sheet.Entries.Count; i++)
            {
                var shape = region.ShapeAt(sheet.Entries[i].FrameIndex);
                if (shape == shown) continue;
                keys.Add((i, shape));
                shown = shape;
            }
            if (keys.Count > 0)
            {
                w.WriteStartArray("keys");
                foreach (var (frame, shape) in keys)
                {
                    w.WriteStartObject();
                    w.WriteNumber("frame", frame);
                    if (shape is not { } s) WriteRect(w, "bounds", 0, 0, 0, 0);
                    else if (region.Kind == RegionKind.Point)
                    {
                        WriteRect(w, "bounds", s.Bounds.X * scale, s.Bounds.Y * scale, scale, scale);
                        WritePoint(w, "pivot", 0, 0);
                    }
                    else
                    {
                        WriteRect(w, "bounds", s.Bounds.X * scale, s.Bounds.Y * scale, s.Bounds.Width * scale, s.Bounds.Height * scale);
                        if (s.Center is { } center) WriteRect(w, "center", center.X * scale, center.Y * scale, center.Width * scale, center.Height * scale);
                        if (s.Pivot is { } pivot) WritePoint(w, "pivot", pivot.X * scale, pivot.Y * scale);
                    }
                    w.WriteEndObject();
                }
                w.WriteEndArray();
            }
            w.WriteEndObject();
        }
        w.WriteEndArray();
    }

    private static void WritePoint(Utf8JsonWriter w, string name, int x, int y)
    {
        w.WriteStartObject(name);
        w.WriteNumber("x", x);
        w.WriteNumber("y", y);
        w.WriteEndObject();
    }

    // ───────────── Unity 프리팹·클립 ─────────────

    /// <summary>
    /// 프리팹의 영역 오브젝트 하나(맨 위 오브젝트의 자식, 경로 = 이름)와 프레임마다의 값(맨 위 오브젝트 기준 유닛, y 위로).
    /// 상자는 값 = (가운데 x, y, 가로, 세로) — BoxCollider2D의 <c>m_Offset</c>·<c>m_Size</c>, 점은 (x, y) — 오브젝트 위치. 그 프레임에 영역이 없으면 null.
    /// <paramref name="Home"/>·<paramref name="HomeOn"/>은 프리팹에 적은 값(첫 프레임 — 그 프레임에 없으면 처음 나타나는 모양을 꺼 둠).
    /// </summary>
    private sealed record UnityRegion(Region Region, string Path, Func<int, float[]?> At, float[] Home, bool HomeOn);

    /// <summary>
    /// 영역마다 맨 위 오브젝트 아래에 자식을 더한다(어느 프레임에도 나타나지 않는 영역은 뺌): 상자는 트리거 BoxCollider2D를 단 오브젝트(자리 0 — 상자는 <c>m_Offset</c>·<c>m_Size</c>),
    /// 점은 그 자리의 빈 오브젝트. 좌표는 스프라이트와 같게 픽셀 ÷ PPU, y 위로, 그 프레임의 캔버스 피벗(= 스프라이트 피벗 = 맨 위 오브젝트 자리) 기준이다.
    /// 이름은 맨 위 오브젝트의 다른 자식과 겹치지 않게 한다.
    /// </summary>
    private static List<UnityRegion> AddUnityRegions(SpriteProject project, ref UnityAssetWriter.Node root, int firstFrame, bool single)
    {
        var list = new List<UnityRegion>();
        if (project.Regions.Count == 0) return list;
        float ppu = project.Sprite.PixelsPerUnit;
        var used = root.Children.Select(c => c.Name).ToHashSet(StringComparer.Ordinal);
        var nodes = new List<UnityAssetWriter.Node>(root.Children);
        foreach (var region in project.Regions)
        {
            // Single 모드는 스프라이트 하나가 모든 프레임이라 영역도 그 프레임의 모양
            float[]? At(int f)
            {
                if (single) f = firstFrame;
                if (region.ShapeAt(f) is not { } s) return null;
                var (ox, oy) = project.GetFramePivot(f).ToLocalPixel(project.Width, project.Height);
                var b = s.Bounds;
                return region.Kind == RegionKind.Point
                    ? [(b.X - ox) / ppu, -(b.Y - oy) / ppu]
                    : [(b.X + b.Width / 2f - ox) / ppu, -(b.Y + b.Height / 2f - oy) / ppu, b.Width / ppu, b.Height / ppu];
            }
            var home = At(firstFrame);
            bool on = home is not null;
            for (int f = 0; home is null && f < project.Frames.Count; f++) home = At(f);
            if (home is null) continue;
            var name = Unique(used, CleanSpriteName(region.Name));
            list.Add(new UnityRegion(region, name, At, home, on));
            nodes.Add(region.Kind == RegionKind.Point
                ? new UnityAssetWriter.Node(name, on, home[0], home[1], false, null, 0, [])
                : new UnityAssetWriter.Node(name, true, 0, 0, false, null, 0, [], Collider: new UnityAssetWriter.BoxCollider(home[0], home[1], home[2], home[3], on)));
        }
        root = root with { Children = nodes };
        return list;
    }

    /// <summary>
    /// 클립에 영역 곡선을 더한다(모두 계단 — 상수 탄젠트): 상자는 BoxCollider2D의 <c>m_Offset.x·y</c>·<c>m_Size.x·y</c>·<c>m_Enabled</c>,
    /// 점은 오브젝트 위치와 <c>m_IsActive</c>. 프리팹 값과 다른 프레임이 있는 값만 쓰고, 영역이 없는 프레임은 끄고 값은 앞 프레임 그대로 둔다.
    /// </summary>
    private static UnityAssetWriter.Clip WithRegionCurves(SpriteProject project, UnityAssetWriter.Clip clip, IReadOnlyList<int> frames, IReadOnlyList<UnityRegion> regions)
    {
        if (regions.Count == 0 || frames.Count == 0) return clip;
        var starts = new float[frames.Count];
        int ms = 0;
        for (int i = 0; i < frames.Count; i++)
        {
            starts[i] = ms / 1000f;
            ms += project.Frames[frames[i]].DurationMs;
        }
        var floats = new List<UnityAssetWriter.FloatCurve>(clip.Floats ?? []);
        var positions = new List<UnityAssetWriter.PositionCurve>(clip.Positions);
        const int GameObjectClass = 1, BoxCollider2DClass = 61;
        foreach (var r in regions)
        {
            // 프레임마다 값(없는 프레임은 앞 값 그대로)과 켜짐
            var values = new float[frames.Count][];
            var on = new bool[frames.Count];
            var last = r.Home;
            for (int i = 0; i < frames.Count; i++)
            {
                var v = r.At(frames[i]);
                on[i] = v is not null;
                values[i] = last = v ?? last;
            }
            void Float(string attribute, int classId, Func<int, float> at, float home)
            {
                if (Enumerable.Range(0, frames.Count).All(i => MathF.Abs(at(i) - home) < 1e-5f)) return;
                var keys = new List<UnityAssetWriter.CurveKey>();
                for (int i = 0; i < frames.Count; i++)
                    if (i == 0 || MathF.Abs(at(i) - at(i - 1)) >= 1e-5f)
                        keys.Add(new UnityAssetWriter.CurveKey(starts[i], at(i), float.PositiveInfinity, float.PositiveInfinity));
                floats.Add(new UnityAssetWriter.FloatCurve(r.Path, attribute, classId, keys));
            }
            if (r.Region.Kind == RegionKind.Point)
            {
                var home = new PointF(r.Home[0], r.Home[1]);
                var at = values.Select(v => new PointF(v[0], v[1])).ToList();
                if (!at.All(p => Near(p, home)))
                {
                    var moves = new List<(float, float, float)>();
                    for (int i = 0; i < frames.Count; i++)
                        if (i == 0 || !Near(at[i], at[i - 1])) moves.Add((starts[i], at[i].X, at[i].Y));
                    positions.Add(new UnityAssetWriter.PositionCurve(r.Path, moves));
                }
                Float("m_IsActive", GameObjectClass, i => on[i] ? 1 : 0, r.HomeOn ? 1 : 0);
            }
            else
            {
                Float("m_Offset.x", BoxCollider2DClass, i => values[i][0], r.Home[0]);
                Float("m_Offset.y", BoxCollider2DClass, i => values[i][1], r.Home[1]);
                Float("m_Size.x", BoxCollider2DClass, i => values[i][2], r.Home[2]);
                Float("m_Size.y", BoxCollider2DClass, i => values[i][3], r.Home[3]);
                Float("m_Enabled", BoxCollider2DClass, i => on[i] ? 1 : 0, r.HomeOn ? 1 : 0);
            }
        }
        // 클립 길이 = 프레임 길이 합(영역 곡선은 끝 키를 따로 두지 않으므로 길이를 적어 준다)
        return clip with { Positions = positions, Floats = floats, Duration = ms / 1000f };
    }

    // ───────────── Godot 씬 ─────────────

    /// <summary>
    /// Godot 씬(<paramref name="sb"/> — AnimatedSprite2D 하나를 이미 쓴 것)에 영역 노드를 더한다(영역이 없으면 그대로):
    /// 상자는 <c>Area2D</c> + <c>CollisionShape2D</c>(<c>RectangleShape2D</c>), 점은 <c>Marker2D</c>, 사용자 데이터는 노드의 <c>metadata/user_data</c>.
    /// <para>
    /// 프레임 맞추기: AnimatedSprite2D는 SpriteFrames의 프레임을 스스로 넘기므로, 그 노드에 씬에 든 스크립트를 달아 <c>frame_changed</c>·<c>animation_changed</c> 때
    /// 지금 애니메이션·프레임의 값(<c>region_frames</c>: 애니메이션 이름 → 노드 이름 → 프레임마다 <c>Rect2</c>·<c>Vector2</c>·없으면 <c>null</c>)을 자식 노드에 옮긴다 —
    /// 게임 코드가 <c>play()</c>로 애니메이션을 바꾸거나 멈춰도 영역이 보이는 프레임과 맞는다. 좌표는 스프라이트와 같게 픽셀 × 시트 배율, 노드 원점(첫 프레임의 캔버스 피벗) 기준이다.
    /// 영역이 없는 프레임은 상자의 <c>disabled</c>를 켜고 점을 숨긴다.
    /// </para>
    /// </summary>
    private static void AppendGodotRegions(StringBuilder sb, SpriteProject project, IReadOnlyList<WrittenSheet> sheets, int scale, float px, float py)
    {
        if (project.Regions.Count == 0) return;
        var inSheets = sheets.SelectMany(s => s.File.Sheet.Entries).Select(e => e.FrameIndex).ToHashSet();
        var animations = EngineAnimations(project, inSheets);
        if (animations.Count == 0) return;
        string Value(Region region, int frame)
        {
            if (region.ShapeAt(frame) is not { } s) return "null";
            var b = s.Bounds;
            return region.Kind == RegionKind.Point
                ? string.Create(CultureInfo.InvariantCulture, $"Vector2({F(b.X * scale - px)}, {F(b.Y * scale - py)})")
                : string.Create(CultureInfo.InvariantCulture, $"Rect2({F(b.X * scale - px)}, {F(b.Y * scale - py)}, {b.Width * scale}, {b.Height * scale})");
        }
        var used = new HashSet<string>(StringComparer.Ordinal);
        var regions = project.Regions.Where(r => r.Keys.Any(k => k.Shape is not null)).Select(r => (Region: r, Name: Unique(used, GodotNodeName(r.Name)))).ToList();
        if (regions.Count == 0) return;
        int firstFrame = animations[0].Frames[0];

        var sub = new StringBuilder();
        sub.Append("[sub_resource type=\"GDScript\" id=\"GDScript_regions\"]\n");
        sub.Append("script/source = ").Append(GodotString(GodotRegionScript)).Append("\n\n");
        var nodes = new StringBuilder();
        int boxes = 0;
        foreach (var (region, name) in regions)
        {
            // 첫 프레임에 없으면 처음 나타나는 모양을 꺼 둔 채로 둔다
            var start = region.ShapeAt(firstFrame);
            var shape = start ?? region.Keys.First(k => k.Shape is not null).Shape!.Value;
            var b = shape.Bounds;
            nodes.Append('\n');
            if (region.Kind == RegionKind.Point)
            {
                nodes.Append(CultureInfo.InvariantCulture, $"[node name={GodotString(name)} type=\"Marker2D\" parent=\".\"]\n");
                if (start is null) nodes.Append("visible = false\n");
                nodes.Append(CultureInfo.InvariantCulture, $"position = Vector2({F(b.X * scale - px)}, {F(b.Y * scale - py)})\n");
                if (region.UserData.Length > 0) nodes.Append("metadata/user_data = ").Append(GodotString(region.UserData)).Append('\n');
                continue;
            }
            string id = string.Create(CultureInfo.InvariantCulture, $"RectangleShape2D_{boxes++}");
            sub.Append(CultureInfo.InvariantCulture, $"[sub_resource type=\"RectangleShape2D\" id=\"{id}\"]\n");
            sub.Append(CultureInfo.InvariantCulture, $"size = Vector2({b.Width * scale}, {b.Height * scale})\n\n");
            nodes.Append(CultureInfo.InvariantCulture, $"[node name={GodotString(name)} type=\"Area2D\" parent=\".\"]\n");
            if (region.UserData.Length > 0) nodes.Append("metadata/user_data = ").Append(GodotString(region.UserData)).Append('\n');
            nodes.Append('\n');
            nodes.Append(CultureInfo.InvariantCulture, $"[node name=\"CollisionShape2D\" type=\"CollisionShape2D\" parent={GodotString(name)}]\n");
            nodes.Append(CultureInfo.InvariantCulture, $"position = Vector2({F((b.X + b.Width / 2.0) * scale - px)}, {F((b.Y + b.Height / 2.0) * scale - py)})\n");
            nodes.Append(CultureInfo.InvariantCulture, $"shape = SubResource(\"{id}\")\n");
            if (start is null) nodes.Append("disabled = true\n");
            var c = region.Color;
            nodes.Append(CultureInfo.InvariantCulture, $"debug_color = Color({F(c.R / 255.0)}, {F(c.G / 255.0)}, {F(c.B / 255.0)}, 0.42)\n");
        }

        var data = new StringBuilder("{\n");
        for (int a = 0; a < animations.Count; a++)
        {
            data.Append(GodotString(animations[a].Name)).Append(": {\n");
            for (int r = 0; r < regions.Count; r++)
            {
                data.Append(GodotString(regions[r].Name)).Append(": [");
                data.AppendJoin(", ", animations[a].Frames.Select(f => Value(regions[r].Region, f)));
                data.Append(r + 1 < regions.Count ? "],\n" : "]\n");
            }
            data.Append(a + 1 < animations.Count ? "},\n" : "}\n");
        }
        data.Append('}');

        // 머리의 자원 수(ext 1 + 스크립트 1 + 상자 모양 + 1), 스프라이트 노드 앞에 sub_resource, 스프라이트 노드 끝에 스크립트와 값, 그 뒤에 자식 노드
        var text = sb.ToString();
        int node = text.IndexOf("[node ", StringComparison.Ordinal);
        sb.Clear();
        sb.Append(text, 0, node).Replace("[gd_scene load_steps=2 ", string.Create(CultureInfo.InvariantCulture, $"[gd_scene load_steps={boxes + 3} "));
        sb.Append(sub);
        sb.Append(text, node, text.Length - node);
        sb.Append("script = SubResource(\"GDScript_regions\")\n");
        sb.Append("region_frames = ").Append(data).Append('\n');
        sb.Append(nodes);
    }

    /// <summary>Godot 노드 이름으로 정리(<c>. : @ / " %</c>와 제어 문자는 <c>_</c>).</summary>
    private static string GodotNodeName(string name)
    {
        var sb = new StringBuilder(name.Length);
        foreach (var ch in name) sb.Append(char.IsControl(ch) || ch is '.' or ':' or '@' or '/' or '"' or '%' or '\\' ? '_' : ch);
        var s = sb.ToString().Trim();
        return s.Length == 0 ? "region" : s;
    }

    /// <summary>영역을 보이는 프레임에 맞추는 씬 내장 스크립트(GDScript, Godot 4).</summary>
    private const string GodotRegionScript =
        "extends AnimatedSprite2D\n" +
        "# Chickxel: keeps the region nodes (Area2D boxes, Marker2D points) in step with the shown frame.\n" +
        "# region_frames: animation name -> node name -> one value per frame (Rect2 box, Vector2 point, null = no region).\n" +
        "\n" +
        "@export var region_frames: Dictionary = {}\n" +
        "\n" +
        "func _ready() -> void:\n" +
        "\tframe_changed.connect(_apply_regions)\n" +
        "\tanimation_changed.connect(_apply_regions)\n" +
        "\t_apply_regions()\n" +
        "\n" +
        "func _apply_regions() -> void:\n" +
        "\tvar tracks: Dictionary = region_frames.get(String(animation), {})\n" +
        "\tfor key in tracks:\n" +
        "\t\tvar node := get_node_or_null(NodePath(String(key)))\n" +
        "\t\tif node == null:\n" +
        "\t\t\tcontinue\n" +
        "\t\tvar values: Array = tracks[key]\n" +
        "\t\tvar value: Variant = values[frame] if frame < values.size() else null\n" +
        "\t\tif node is Area2D:\n" +
        "\t\t\tvar box := node.get_child(0) as CollisionShape2D\n" +
        "\t\t\tbox.set_deferred(\"disabled\", value == null)\n" +
        "\t\t\tif value != null:\n" +
        "\t\t\t\tvar rect: Rect2 = value\n" +
        "\t\t\t\tbox.position = rect.get_center()\n" +
        "\t\t\t\t(box.shape as RectangleShape2D).size = rect.size\n" +
        "\t\telif node is Node2D:\n" +
        "\t\t\tvar marker := node as Node2D\n" +
        "\t\t\tmarker.visible = value != null\n" +
        "\t\t\tif value != null:\n" +
        "\t\t\t\tmarker.position = value\n";
}
