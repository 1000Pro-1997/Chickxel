using System.Globalization;
using System.Text;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Animation;

// Godot 4: 씬(.tscn) 하나 — 맨 위 Node2D {name} 아래 장면 계층(Node2D·Sprite2D), AnimationPlayer(애니메이션마다 하나 — 하나뿐이면 이름 {name}, 첫 것이 자동 재생).
// Godot 2D는 우리와 같은 픽셀 단위·y 아래·시계 방향 + 회전이라 도 → 라디안만 바꾼다.
// 2D 노드에 없는 값은 버린다: 위치 Z, 회전 X·Y(원근·기울기 — 엔진에서는 평면 그대로). 위치 Z가 정하는 그리는 차례만 z_index로 옮긴다.
// AnimationPlayer는 애니메이션에 트랙이 없는 값을 앞 애니메이션이 남긴 대로 두므로, 어느 애니메이션이든 바뀌는 값은 모든 애니메이션에 트랙을 둔다.
public static partial class AnimEngineExport
{
    private const string AnimationPlayerName = "AnimationPlayer";

    /// <summary>아틀라스 텍스처의 리소스 id(가져올 때 치킥셀이 내보낸 씬인지 이것으로 알아봄 — <see cref="AnimEngineImport"/>).</summary>
    internal const string GodotAtlasId = "1_atlas";

    /// <summary>값 트랙으로 옮기는 속성: 노드 속성 경로와 곱할 수.</summary>
    private static readonly (AnimProperty Property, string Path, double Scale)[] GodotProperties =
    [
        (AnimProperty.PositionX, "position:x", 1),
        (AnimProperty.PositionY, "position:y", 1),
        (AnimProperty.RotationZ, "rotation", Math.PI / 180),
        (AnimProperty.ScaleX, "scale:x", 1),
        (AnimProperty.ScaleY, "scale:y", 1),
    ];

    /// <param name="vfx">써 둔 VFX: 엔진 파티클(<see cref="WriteGodotVfx"/>)은 주인 노드의 맨 앞 자식 씬 인스턴스로, 픽셀 프레임(<see cref="WritePixelVfx"/>)은
    /// 맨 위 노드 아래 Sprite2D로 넣는다.</param>
    /// <param name="events">이벤트 마커 계획(<see cref="PlanEvents"/> — 없으면 null): 받는 스크립트를 맨 위 노드에 달고 메서드·오디오 트랙을 넣는다.</param>
    private static void ExportGodot(List<Take> takes, string folder, string name, List<VfxPart> vfx, EventPlan? events = null)
    {
        bool sounds = events is { Sounds.Count: > 0 };
        foreach (var take in takes) take.Items = BuildTree(take.Scene, GodotName, sounds ? [AnimationPlayerName, GodotSoundPlayerName] : [AnimationPlayerName]);
        var atlas = AnimAtlas.Build(takes.SelectMany(t => t.Items).Select(i => i.Object), pivotInKey: false);
        var png = Path.Combine(folder, name + PngExtension);
        var tscn = Path.Combine(folder, name + ProjectExport.GodotSceneExtension);
        WritePngIfChanged(atlas.Image, png);

        // VFX 노드 이름(엔진 파티클: 주인의 자식과, 픽셀 프레임: 맨 위 노드의 자식과 겹치지 않게)
        var particles = vfx.Where(p => p.Godot is not null).ToList();
        var pixels = vfx.Where(p => p.Pixels is not null).ToList();
        var vfxNames = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var p in particles)
        {
            if (takes[0].Items.FirstOrDefault(i => i.Object.Id == p.OwnerId) is not { } owner) continue;
            if (!vfxNames.TryGetValue(owner.Path, out var used))
                vfxNames[owner.Path] = used = new HashSet<string>(owner.Children.Select(c => c.Name), StringComparer.Ordinal);
            p.NodeName = ProjectExport.Unique(used, p.Effect is null ? "VFX" : GodotName(p.Fx.Name));
        }
        var rootNames = new HashSet<string>(takes[0].Items.Where(i => i.Parent is null).Select(i => i.Name).Append(AnimationPlayerName), StringComparer.Ordinal);
        if (sounds) rootNames.Add(GodotSoundPlayerName);
        foreach (var p in pixels) p.NodeName = ProjectExport.Unique(rootNames, PixelNodeName(p, GodotName));

        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture,
            $"[gd_scene load_steps={atlas.Sprites.Count + takes.Count + vfx.Count + pixels.Sum(p => p.Pixels!.Rects.Count) + 3 + (events is null ? 0 : 1 + events.Sounds.Count)} format=3]\n\n");
        sb.Append(CultureInfo.InvariantCulture, $"[ext_resource type=\"Texture2D\" path={ProjectExport.GodotString(ProjectExport.GodotPath(tscn, png))} id=\"{GodotAtlasId}\"]\n");
        for (int i = 0; i < vfx.Count; i++)
            sb.Append(vfx[i].Pixels is { } px
                ? $"[ext_resource type=\"Texture2D\" path={ProjectExport.GodotString(ProjectExport.GodotPath(tscn, px.Png))} id=\"{VfxResourceId(i)}\"]\n"
                : $"[ext_resource type=\"PackedScene\" path={ProjectExport.GodotString(ProjectExport.GodotPath(tscn, vfx[i].Godot!.Path))} id=\"{VfxResourceId(i)}\"]\n");
        if (events is not null) WriteGodotEvents(sb, events, folder, tscn);
        sb.Append('\n');
        for (int i = 0; i < atlas.Sprites.Count; i++)
        {
            var r = atlas.Sprites[i].Rect;
            sb.Append(CultureInfo.InvariantCulture, $"[sub_resource type=\"AtlasTexture\" id=\"{AtlasId(i)}\"]\n");
            sb.Append("atlas = ExtResource(\"1_atlas\")\n");
            sb.Append(CultureInfo.InvariantCulture, $"region = Rect2({r.X}, {r.Y}, {r.Width}, {r.Height})\n\n");
        }
        // 픽셀 프레임 칸(VFX마다 그 아틀라스에서)
        for (int i = 0; i < pixels.Count; i++)
        {
            var px = pixels[i].Pixels!;
            for (int k = 0; k < px.Rects.Count; k++)
            {
                var r = px.Rects[k];
                sb.Append(CultureInfo.InvariantCulture, $"[sub_resource type=\"AtlasTexture\" id=\"{PixelAtlasId(i, k)}\"]\n");
                sb.Append(CultureInfo.InvariantCulture, $"atlas = ExtResource(\"{VfxResourceId(vfx.IndexOf(pixels[i]))}\")\n");
                sb.Append(CultureInfo.InvariantCulture, $"region = Rect2({r.X}, {r.Y}, {r.Width}, {r.Height})\n\n");
            }
        }

        // ── 애니메이션마다 Animation 리소스(첫 것이 자동 재생). 어느 애니메이션에서든 노드 값(첫 애니메이션 0프레임)과 달라지는 값은 모든 애니메이션에 트랙 ──
        //    픽셀 프레임 VFX가 있으면 그리는 차례는 프레임마다 치킥셀 차례 그대로(맨 위 아래 VFX 노드가 주인 바로 뒤·앞에 오게)
        var channels = takes.Select((t, a) =>
        {
            if (pixels.Count == 0) return GodotChannels(t, atlas);
            var ranks = PixelDrawRanks(t, pixels);
            var cs = GodotChannels(t, atlas, ranks);
            cs.AddRange(GodotPixelChannels(t, a, pixels, ranks));
            return cs;
        }).ToList();
        bool useZ = channels.Any(cs => cs.Any(c => c.Path.EndsWith(":z_index", StringComparison.Ordinal) && c.Keys.Any(k => k.Value != "0")));
        if (!useZ) foreach (var cs in channels) cs.RemoveAll(c => c.Path.EndsWith(":z_index", StringComparison.Ordinal));
        var start = channels[0].ToDictionary(c => c.Path, c => c.Keys[0].Value, StringComparer.Ordinal);
        var touched = new HashSet<string>(channels.SelectMany(cs => cs.Where(c => c.Keys.Count > 1 || c.Keys[0].Value != start.GetValueOrDefault(c.Path)).Select(c => c.Path)),
            StringComparer.Ordinal);
        var usedNames = new HashSet<string>(StringComparer.Ordinal);
        var animationNames = new List<string>();
        for (int a = 0; a < takes.Count; a++)
        {
            var take = takes[a];
            var animationName = ProjectExport.Unique(usedNames, GodotAnimationName(take.Name));
            animationNames.Add(animationName);
            double fps = Fps(take.Scene);
            int length = Length(take.Scene);
            sb.Append(CultureInfo.InvariantCulture, $"[sub_resource type=\"Animation\" id=\"Animation_{a + 1}\"]\n");
            sb.Append("resource_name = ").Append(ProjectExport.GodotString(animationName)).Append('\n');
            sb.Append("length = ").Append(Num(length / fps)).Append('\n');
            sb.Append("loop_mode = ").Append(take.Loop ? '1' : '0').Append('\n');
            sb.Append("step = ").Append(Num(1 / fps)).Append('\n');
            sb.Append(GodotTracks(take, a, channels[a].Where(c => touched.Contains(c.Path)), particles, events)).Append('\n');
        }
        sb.Append("[sub_resource type=\"AnimationLibrary\" id=\"AnimationLibrary_1\"]\n");
        sb.Append("_data = {\n")
            .AppendJoin(",\n", animationNames.Select((n, a) => ProjectExport.GodotString(n) + ": SubResource(\"Animation_" + (a + 1).ToString(CultureInfo.InvariantCulture) + "\")"))
            .Append("\n}\n\n");

        // ── 노드(첫 애니메이션의 0프레임 모습) ──
        var first = takes[0];
        var nodes = new StringBuilder();
        foreach (var item in first.Items)
        {
            var o = item.Object;
            float V(AnimProperty p) => o.Evaluate(p, 0);
            bool sprite = o.Frames.Count > 0;
            nodes.Append(CultureInfo.InvariantCulture,
                $"[node name={ProjectExport.GodotString(item.Name)} type=\"{(sprite ? "Sprite2D" : "Node2D")}\" parent={ProjectExport.GodotString(item.Parent?.Path ?? ".")}]\n");
            if (!NodeActiveAt(first.Scene, o, 0)) nodes.Append("visible = false\n");
            // 그리는 차례: 같은 z_index끼리는 계층 차례(우리와 같음), 깊이가 다르면 z_index(부모와 상관없는 값)
            if (useZ)
            {
                if (start[item.Path + ":z_index"] is var z && z != "0") nodes.Append("z_index = ").Append(z).Append('\n');
                nodes.Append("z_as_relative = false\n");
            }
            double alpha = Opacity(o, 0);
            if (alpha != 1) nodes.Append(CultureInfo.InvariantCulture, $"modulate = Color(1, 1, 1, {Num(alpha)})\n");
            if (V(AnimProperty.PositionX) != 0 || V(AnimProperty.PositionY) != 0)
                nodes.Append(CultureInfo.InvariantCulture, $"position = Vector2({Num(V(AnimProperty.PositionX))}, {Num(V(AnimProperty.PositionY))})\n");
            if (V(AnimProperty.RotationZ) != 0) nodes.Append(CultureInfo.InvariantCulture, $"rotation = {Num(V(AnimProperty.RotationZ) * Math.PI / 180)}\n");
            if (V(AnimProperty.ScaleX) != 1 || V(AnimProperty.ScaleY) != 1)
                nodes.Append(CultureInfo.InvariantCulture, $"scale = Vector2({Num(V(AnimProperty.ScaleX))}, {Num(V(AnimProperty.ScaleY))})\n");
            if (sprite)
            {
                // 그림: 노드 원점 = 피벗(offset = 잘라 낸 칸 자리 − 피벗)
                var look = GodotLook(first.Scene, atlas, o, 0);
                if (look.Sprite >= 0) nodes.Append(CultureInfo.InvariantCulture, $"texture = SubResource(\"{AtlasId(look.Sprite)}\")\n");
                nodes.Append("centered = false\n");
                nodes.Append(CultureInfo.InvariantCulture, $"offset = Vector2({Num(look.X)}, {Num(look.Y)})\n");
            }
            nodes.Append('\n');
            for (int i = 0; i < vfx.Count; i++)
                if (vfx[i].OwnerId == o.Id && vfx[i].Godot is not null) GodotVfxNode(nodes, vfx[i], VfxResourceId(i), item, first.Scene);
        }
        // 픽셀 프레임 VFX(맨 위 노드 아래 — 그림 왼쪽 위가 노드 자리)
        foreach (var p in pixels)
        {
            nodes.Append(CultureInfo.InvariantCulture, $"[node name={ProjectExport.GodotString(p.NodeName)} type=\"Sprite2D\" parent=\".\"]\n");
            if (start[p.NodeName + ":visible"] == "false") nodes.Append("visible = false\n");
            if (useZ)
            {
                if (start[p.NodeName + ":z_index"] is var z && z != "0") nodes.Append("z_index = ").Append(z).Append('\n');
                nodes.Append("z_as_relative = false\n");
            }
            if (start[p.NodeName + ":position"] is var position && position != "Vector2(0.0, 0.0)") nodes.Append("position = ").Append(position).Append('\n');
            if (start[p.NodeName + ":texture"] is var texture && texture != "null") nodes.Append("texture = ").Append(texture).Append('\n');
            nodes.Append("centered = false\n\n");
        }

        // 맨 위: 픽셀 그대로(Nearest — 자식이 물려받음)
        sb.Append(CultureInfo.InvariantCulture, $"[node name={ProjectExport.GodotString(GodotName(name))} type=\"Node2D\"]\n");
        sb.Append("texture_filter = 1\n");
        if (events is not null) sb.Append(CultureInfo.InvariantCulture, $"script = ExtResource(\"{GodotEventScriptId}\")\n");
        sb.Append('\n');
        sb.Append(nodes);
        if (sounds) sb.Append(CultureInfo.InvariantCulture, $"[node name=\"{GodotSoundPlayerName}\" type=\"AudioStreamPlayer\" parent=\".\"]\n\n");
        sb.Append(CultureInfo.InvariantCulture, $"[node name=\"{AnimationPlayerName}\" type=\"AnimationPlayer\" parent=\".\"]\n");
        sb.Append("libraries = {\n\"\": SubResource(\"AnimationLibrary_1\")\n}\n");
        sb.Append("autoplay = ").Append(ProjectExport.GodotString(animationNames[0])).Append('\n');
        UnityAssetWriter.WriteIfChanged(tscn, sb.ToString());
    }

    /// <summary>프레임 <paramref name="f"/>에 보이는 그림: 아틀라스 스프라이트(없으면 −1)와 offset(잘라 낸 칸 자리 − 피벗).</summary>
    private static (int Sprite, double X, double Y) GodotLook(AnimScene scene, AnimAtlas atlas, AnimObject o, int f)
        => atlas.At(o, FrameIndexAt(scene, o, f)) is { } p ? (p.Sprite, p.OffsetX - o.PivotX, p.OffsetY - o.PivotY) : (-1, -o.PivotX, -o.PivotY);

    /// <summary>애니메이션 하나에서 노드 속성 하나의 값: 경로(<c>노드:속성</c>), 갱신(0 이어 가기, 1 끊어 바꾸기), 키(바뀌지 않으면 0초에 하나 — 첫 키 값 = 0프레임 값).</summary>
    private sealed record GodotChannel(string Path, int Update, List<(double Time, double Transition, string Value)> Keys);

    /// <summary>
    /// 애니메이션 하나의 노드 값들(오브젝트마다 같은 차례): 위치·회전·크기, 켜짐(visible), 불투명도(modulate:a), 그리는 차례(z_index — 프레임마다 깊이의 순위,
    /// 깊이가 같으면 0 — <paramref name="ranks"/>가 있으면 그 순위(노드 경로마다)), 그림(texture·offset).
    /// </summary>
    private static List<GodotChannel> GodotChannels(Take take, AnimAtlas atlas, IReadOnlyDictionary<string, int[]>? ranks = null)
    {
        var scene = take.Scene;
        double fps = Fps(scene);
        int length = Length(scene);
        var list = new List<GodotChannel>();
        static List<(double, double, string)> One(string value) => [(0, 1, value)];
        // 프레임마다 깊이의 순위(작을수록 뒤 — 같은 깊이는 계층 차례로 Godot가 그림)
        var z = new Dictionary<AnimObject, int[]>();
        if (ranks is not null)
            foreach (var item in take.Items) z[item.Object] = ranks[item.Path];
        else
        {
            foreach (var item in take.Items) z[item.Object] = new int[length];
            for (int f = 0; f < length; f++)
            {
                var depths = take.Items.Select(i => DrawDepth(scene, i.Object, f)).ToList();
                var levels = depths.Distinct().Order().ToList();
                for (int i = 0; i < take.Items.Count; i++) z[take.Items[i].Object][f] = levels.IndexOf(depths[i]);
            }
        }
        foreach (var item in take.Items)
        {
            var o = item.Object;
            // 값: 키 그대로(모양 = transition — Godot ease(x, c))
            foreach (var (property, path, scale) in GodotProperties)
                list.Add(new(item.Path + ":" + path, 0, Moving(o, property, GodotExact, shapes: false) is { } track
                    ? [.. track.Keys.Select(k => (k.Frame / fps, Transition(k.Ease), Num(k.Value * scale)))]
                    : One(Num(o.Evaluate(property, 0) * scale))));
            // 켜짐: visible을 키마다 끊어 바꿈(VFX 오브젝트는 남은 파티클이 사라질 때까지 보임)
            list.Add(new(item.Path + ":visible", 1, ActiveKeys(scene, o) is { } active
                ? [.. active.Select(k => (k.Frame / fps, 1.0, k.On ? "true" : "false"))]
                : One(NodeActiveAt(scene, o, 0) ? "true" : "false")));
            // 불투명도: Godot modulate도 부모를 따라 곱해져 자기 값만. 0~1 밖 키가 있으면 프레임마다 자른 값을 직선으로
            var opacity = Moving(o, AnimProperty.Opacity, GodotExact, shapes: false);
            List<(double, double, string)> alpha = One(Num(Opacity(o, 0)));
            if (opacity is not null && OpacityInRange(opacity)) alpha = [.. opacity.Keys.Select(k => (k.Frame / fps, Transition(k.Ease), Num(k.Value)))];
            else if (opacity is not null && AnimCurves.Sampled(f => Opacity(o, f), length, fps) is var sampled && !AnimCurves.IsFlat(sampled))
                alpha = [.. sampled.Select(k => (k.Time, 1.0, Num(k.Value)))];
            list.Add(new(item.Path + ":modulate:a", 0, alpha));
            var order = z[o];
            list.Add(new(item.Path + ":z_index", 1, GodotSteps(length, fps, f => order[f].ToString(CultureInfo.InvariantCulture))));
            if (o.Frames.Count == 0) continue;

            // 그림·잘라 낸 자리(끊어 바꿈). 빈(모두 투명) 프레임은 offset을 바꾸지 않음
            var looks = new (int Sprite, double X, double Y)[length];
            for (int f = 0; f < length; f++)
            {
                var look = GodotLook(scene, atlas, o, f);
                looks[f] = look.Sprite < 0 && f > 0 ? (-1, looks[f - 1].X, looks[f - 1].Y) : look;
            }
            list.Add(new(item.Path + ":texture", 1, GodotSteps(length, fps, f => looks[f].Sprite < 0 ? "null" : $"SubResource(\"{AtlasId(looks[f].Sprite)}\")")));
            list.Add(new(item.Path + ":offset", 1, GodotSteps(length, fps, f => $"Vector2({Num(looks[f].X)}, {Num(looks[f].Y)})")));
        }
        return list;
    }

    /// <summary>프레임마다 값에서 바뀌는 곳만 키(끊어 바꿈 — 처음 키는 0초).</summary>
    private static List<(double Time, double Transition, string Value)> GodotSteps(int length, double fps, Func<int, string> at)
    {
        var keys = new List<(double, double, string)>();
        for (int f = 0; f < length; f++)
            if (at(f) is var v && (keys.Count == 0 || keys[^1].Item3 != v)) keys.Add((f / fps, 1, v));
        return keys;
    }

    /// <summary>애니메이션 하나의 트랙들(<paramref name="channels"/> — 쓸 노드 값들, VFX 때).</summary>
    private static StringBuilder GodotTracks(Take take, int action, IEnumerable<GodotChannel> channels, IReadOnlyList<VfxPart> vfx, EventPlan? events = null)
    {
        var tracks = new StringBuilder();
        int trackCount = 0;
        string T(string field) => $"tracks/{trackCount.ToString(CultureInfo.InvariantCulture)}/{field}";
        void Track(string path, int update, IReadOnlyList<(double Time, double Transition, string Value)> keys)
        {
            tracks.Append(T("type")).Append(" = \"value\"\n");
            tracks.Append(T("imported")).Append(" = false\n");
            tracks.Append(T("enabled")).Append(" = true\n");
            tracks.Append(T("path")).Append(" = NodePath(").Append(ProjectExport.GodotString(path)).Append(")\n");
            tracks.Append(T("interp")).Append(" = 1\n");
            // 마지막 키 뒤는 마지막 값 그대로(되풀이할 때 첫 키로 이어 가지 않음 — 우리 재생과 같게)
            tracks.Append(T("loop_wrap")).Append(" = false\n");
            tracks.Append(T("keys")).Append(" = {\n");
            tracks.Append("\"times\": PackedFloat32Array(").AppendJoin(", ", keys.Select(k => Num(k.Time))).Append("),\n");
            tracks.Append("\"transitions\": PackedFloat32Array(").AppendJoin(", ", keys.Select(k => Num(k.Transition))).Append("),\n");
            tracks.Append(CultureInfo.InvariantCulture, $"\"update\": {update},\n");
            tracks.Append("\"values\": [").AppendJoin(", ", keys.Select(k => k.Value)).Append("]\n");
            tracks.Append("}\n");
            trackCount++;
        }

        // 메서드 트랙(VFX 켜고 끄기): 노드 하나에 (시각, 메서드, 인자)
        void Method(string path, IReadOnlyList<(double Time, string Method, string Args)> keys)
        {
            if (keys.Count == 0) return;
            tracks.Append(T("type")).Append(" = \"method\"\n");
            tracks.Append(T("imported")).Append(" = false\n");
            tracks.Append(T("enabled")).Append(" = true\n");
            tracks.Append(T("path")).Append(" = NodePath(").Append(ProjectExport.GodotString(path)).Append(")\n");
            tracks.Append(T("interp")).Append(" = 1\n");
            tracks.Append(T("loop_wrap")).Append(" = true\n");
            tracks.Append(T("keys")).Append(" = {\n");
            tracks.Append("\"times\": PackedFloat32Array(").AppendJoin(", ", keys.Select(k => Num(k.Time))).Append("),\n");
            tracks.Append("\"transitions\": PackedFloat32Array(").AppendJoin(", ", keys.Select(_ => "1.0")).Append("),\n");
            tracks.Append("\"values\": [").AppendJoin(", ", keys.Select(k => $"{{\n\"args\": [{k.Args}],\n\"method\": &\"{k.Method}\"\n}}")).Append("]\n");
            tracks.Append("}\n");
            trackCount++;
        }
        // 오디오 트랙(소리 마커): 소리 노드에 (시각, 소리 파일)
        void Audio(string path, IReadOnlyList<(double Time, string Stream)> keys)
        {
            if (keys.Count == 0) return;
            tracks.Append(T("type")).Append(" = \"audio\"\n");
            tracks.Append(T("imported")).Append(" = false\n");
            tracks.Append(T("enabled")).Append(" = true\n");
            tracks.Append(T("path")).Append(" = NodePath(").Append(ProjectExport.GodotString(path)).Append(")\n");
            tracks.Append(T("interp")).Append(" = 1\n");
            tracks.Append(T("loop_wrap")).Append(" = true\n");
            tracks.Append(T("keys")).Append(" = {\n");
            tracks.Append("\"clips\": [").AppendJoin(", ", keys.Select(k => $"{{\n\"end_offset\": 0.0,\n\"start_offset\": 0.0,\n\"stream\": {k.Stream}\n}}")).Append("],\n");
            tracks.Append("\"times\": PackedFloat32Array(").AppendJoin(", ", keys.Select(k => Num(k.Time))).Append(")\n");
            tracks.Append("}\n");
            tracks.Append(T("use_blend")).Append(" = true\n");
            trackCount++;
        }
        foreach (var c in channels) Track(c.Path, c.Update, c.Keys);
        GodotVfxTracks(take, action, vfx, Track, Method);
        if (events is not null) GodotEventTracks(take, events, Method, Audio);
        return tracks;
    }

    private static string AtlasId(int sprite) => "AtlasTexture_" + sprite.ToString(CultureInfo.InvariantCulture);

    private static string VfxResourceId(int i) => (i + 2).ToString(CultureInfo.InvariantCulture) + "_vfx";

    /// <summary>
    /// 키 모양 → Godot transition(<c>ease(x, c)</c>): Linear 1, EaseIn 2(x², 정확), EaseOut 0.5(1 − (1 − x)², 정확), CubicIn 3(x³, 정확),
    /// CubicOut 1/3(1 − (1 − x)³, 정확), CubicInOut −3(앞뒤 반씩 3차, 정확), Step 0(다음 키까지 그대로).
    /// EaseInOut은 −2(앞뒤 반씩 2차 — 우리 3차 smoothstep과 진행 1/3·2/3에서 가장 달라 값 차의 약 3.7%, Godot transition으로는 정확히 나타낼 수 없음).
    /// 그 밖의 모양(<see cref="GodotExact"/>가 아님)은 프레임마다 키로 풀어 오므로 여기 오지 않는다.
    /// </summary>
    private static double Transition(AnimEase ease) => ease switch
    {
        AnimEase.EaseIn => 2,
        AnimEase.EaseOut => 0.5,
        AnimEase.EaseInOut => -2,
        AnimEase.CubicIn => 3,
        AnimEase.CubicOut => 1.0 / 3,
        AnimEase.CubicInOut => -3,
        AnimEase.Step => 0,
        _ => 1,
    };

    /// <summary>Godot transition으로 나타내는 모양(나머지는 프레임마다 키로 풂).</summary>
    private static bool GodotExact(AnimEase ease) => ease is AnimEase.Linear or AnimEase.EaseIn or AnimEase.EaseOut or AnimEase.EaseInOut or AnimEase.Step
        or AnimEase.CubicIn or AnimEase.CubicOut or AnimEase.CubicInOut;

    /// <summary>Godot 노드 이름: 쓸 수 없는 문자(<c>. : @ / " %</c>, 제어 문자)는 <c>_</c>, 비면 "Node".</summary>
    internal static string GodotName(string name)
    {
        var sb = new StringBuilder(name.Length);
        foreach (var ch in name)
            sb.Append(char.IsControl(ch) || ch is '.' or ':' or '@' or '/' or '"' or '%' ? '_' : ch);
        var s = sb.ToString().Trim();
        return s.Length == 0 ? "Node" : s;
    }

    /// <summary>Godot 애니메이션 이름: 쓸 수 없는 문자(<c>/ : , [</c>)는 <c>_</c>, 비면 "default".</summary>
    private static string GodotAnimationName(string name)
    {
        var s = new string(name.Select(ch => ch is '/' or ':' or ',' or '[' || char.IsControl(ch) ? '_' : ch).ToArray()).Trim();
        return s.Length == 0 ? "default" : s;
    }

    /// <summary>Godot 실수(늘 소수점 — 값 배열에서 정수로 읽혀 보간이 반올림되지 않게).</summary>
    internal static string Num(double v)
    {
        if (Math.Abs(v) < 1e-9) v = 0;
        return v.ToString("0.0#######", CultureInfo.InvariantCulture);
    }
}
