using System.Globalization;
using System.Text;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Animation;

// Godot 4: 씬(.tscn) 하나 — 맨 위 Node2D {name} 아래 장면 계층(Node2D·Sprite2D), AnimationPlayer(애니메이션마다 하나 — 하나뿐이면 이름 {name}, 첫 것이 자동 재생).
// Godot 2D는 우리와 같은 픽셀 단위·y 아래·시계 방향 + 회전이라 도 → 라디안만 바꾼다.
// 2D 노드에 없는 값은 버린다: 위치 Z, 회전 X·Y(원근·기울기 — 엔진에서는 평면 그대로).
public static partial class AnimEngineExport
{
    private const string AnimationPlayerName = "AnimationPlayer";

    /// <summary>값 트랙으로 옮기는 속성: 노드 속성 경로와 곱할 수.</summary>
    private static readonly (AnimProperty Property, string Path, double Scale)[] GodotProperties =
    [
        (AnimProperty.PositionX, "position:x", 1),
        (AnimProperty.PositionY, "position:y", 1),
        (AnimProperty.RotationZ, "rotation", Math.PI / 180),
        (AnimProperty.ScaleX, "scale:x", 1),
        (AnimProperty.ScaleY, "scale:y", 1),
    ];

    private static void ExportGodot(List<Take> takes, string folder, string name)
    {
        foreach (var take in takes) take.Items = BuildTree(take.Scene, GodotName, AnimationPlayerName);
        var atlas = AnimAtlas.Build(takes.SelectMany(t => t.Items).Select(i => i.Object), pivotInKey: false);
        var png = Path.Combine(folder, name + PngExtension);
        var tscn = Path.Combine(folder, name + ProjectExport.GodotSceneExtension);
        WritePngIfChanged(atlas.Image, png);

        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture, $"[gd_scene load_steps={atlas.Sprites.Count + takes.Count + 3} format=3]\n\n");
        sb.Append(CultureInfo.InvariantCulture, $"[ext_resource type=\"Texture2D\" path={ProjectExport.GodotString(ProjectExport.GodotPath(tscn, png))} id=\"1_atlas\"]\n\n");
        for (int i = 0; i < atlas.Sprites.Count; i++)
        {
            var r = atlas.Sprites[i].Rect;
            sb.Append(CultureInfo.InvariantCulture, $"[sub_resource type=\"AtlasTexture\" id=\"{AtlasId(i)}\"]\n");
            sb.Append("atlas = ExtResource(\"1_atlas\")\n");
            sb.Append(CultureInfo.InvariantCulture, $"region = Rect2({r.X}, {r.Y}, {r.Width}, {r.Height})\n\n");
        }

        // ── 애니메이션마다 Animation 리소스(첫 것이 자동 재생) ──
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
            sb.Append(GodotTracks(take, atlas)).Append('\n');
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
            if (!o.IsActiveAt(0)) nodes.Append("visible = false\n");
            double alpha = Opacity(o, 0);
            if (alpha != 1) nodes.Append(CultureInfo.InvariantCulture, $"modulate = Color(1, 1, 1, {Num(alpha)})\n");
            if (V(AnimProperty.PositionX) != 0 || V(AnimProperty.PositionY) != 0)
                nodes.Append(CultureInfo.InvariantCulture, $"position = Vector2({Num(V(AnimProperty.PositionX))}, {Num(V(AnimProperty.PositionY))})\n");
            if (V(AnimProperty.RotationZ) != 0) nodes.Append(CultureInfo.InvariantCulture, $"rotation = {Num(V(AnimProperty.RotationZ) * Math.PI / 180)}\n");
            if (V(AnimProperty.ScaleX) != 1 || V(AnimProperty.ScaleY) != 1)
                nodes.Append(CultureInfo.InvariantCulture, $"scale = Vector2({Num(V(AnimProperty.ScaleX))}, {Num(V(AnimProperty.ScaleY))})\n");
            if (!sprite)
            {
                nodes.Append('\n');
                continue;
            }
            // 그림: 노드 원점 = 피벗(offset = 잘라 낸 칸 자리 − 피벗)
            var look = GodotLook(first.Scene, atlas, o, 0);
            if (look.Sprite >= 0) nodes.Append(CultureInfo.InvariantCulture, $"texture = SubResource(\"{AtlasId(look.Sprite)}\")\n");
            nodes.Append("centered = false\n");
            nodes.Append(CultureInfo.InvariantCulture, $"offset = Vector2({Num(look.X)}, {Num(look.Y)})\n\n");
        }

        // 맨 위: 픽셀 그대로(Nearest — 자식이 물려받음)
        sb.Append(CultureInfo.InvariantCulture, $"[node name={ProjectExport.GodotString(GodotName(name))} type=\"Node2D\"]\n");
        sb.Append("texture_filter = 1\n\n");
        sb.Append(nodes);
        sb.Append(CultureInfo.InvariantCulture, $"[node name=\"{AnimationPlayerName}\" type=\"AnimationPlayer\" parent=\".\"]\n");
        sb.Append("libraries = {\n\"\": SubResource(\"AnimationLibrary_1\")\n}\n");
        sb.Append("autoplay = ").Append(ProjectExport.GodotString(animationNames[0])).Append('\n');
        UnityAssetWriter.WriteIfChanged(tscn, sb.ToString());
    }

    /// <summary>프레임 <paramref name="f"/>에 보이는 그림: 아틀라스 스프라이트(없으면 −1)와 offset(잘라 낸 칸 자리 − 피벗).</summary>
    private static (int Sprite, double X, double Y) GodotLook(AnimScene scene, AnimAtlas atlas, AnimObject o, int f)
        => atlas.At(o, FrameIndexAt(scene, o, f)) is { } p ? (p.Sprite, p.OffsetX - o.PivotX, p.OffsetY - o.PivotY) : (-1, -o.PivotX, -o.PivotY);

    /// <summary>애니메이션 하나의 트랙들(값·불투명도·그림 바꾸기).</summary>
    private static StringBuilder GodotTracks(Take take, AnimAtlas atlas)
    {
        var scene = take.Scene;
        double fps = Fps(scene);
        int length = Length(scene);
        var tracks = new StringBuilder();
        int trackCount = 0;
        void Track(string path, int update, IReadOnlyList<(double Time, double Transition, string Value)> keys)
        {
            string T(string field) => $"tracks/{trackCount.ToString(CultureInfo.InvariantCulture)}/{field}";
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

        foreach (var item in take.Items)
        {
            var o = item.Object;
            // 값 트랙: 키 그대로(모양 = transition — Godot ease(x, c)), 바뀌지 않는 값은 트랙 없음
            foreach (var (property, path, scale) in GodotProperties)
                if (Moving(o, property, GodotExact, shapes: false) is { } track)
                    Track(item.Path + ":" + path, 0, track.Keys.Select(k => (k.Frame / fps, Transition(k.Ease), Num(k.Value * scale))).ToList());
            // 켜짐: visible을 키마다 끊어 바꿈
            if (ActiveKeys(o) is { } active)
                Track(item.Path + ":visible", 1, active.Select(k => (k.Frame / fps, 1.0, k.On ? "true" : "false")).ToList());
            // 불투명도: Godot modulate도 부모를 따라 곱해져 자기 값만. 0~1 밖 키가 있으면 프레임마다 자른 값을 직선으로
            if (Moving(o, AnimProperty.Opacity, GodotExact, shapes: false) is { } opacity)
            {
                if (OpacityInRange(opacity))
                    Track(item.Path + ":modulate:a", 0, opacity.Keys.Select(k => (k.Frame / fps, Transition(k.Ease), Num(k.Value))).ToList());
                else if (AnimCurves.Sampled(f => Opacity(o, f), length, fps) is var sampled && !AnimCurves.IsFlat(sampled))
                    Track(item.Path + ":modulate:a", 0, sampled.Select(k => (k.Time, 1.0, Num(k.Value))).ToList());
            }
            if (o.Frames.Count == 0) continue;

            // 프레임마다 그림·잘라 낸 자리가 바뀌면 texture·offset 트랙(끊어 바꿈)
            var changes = new List<(int Frame, (int Sprite, double X, double Y) Look)>();
            for (int f = 0; f < length; f++)
            {
                var look = GodotLook(scene, atlas, o, f);
                // 빈(모두 투명) 프레임은 offset을 바꾸지 않음
                if (look.Sprite < 0 && changes.Count > 0) look = (-1, changes[^1].Look.X, changes[^1].Look.Y);
                if (changes.Count == 0 || changes[^1].Look != look) changes.Add((f, look));
            }
            var first = changes[0].Look;
            if (changes.Count > 1)
            {
                if (changes.Any(c => c.Look.Sprite != first.Sprite))
                    Track(item.Path + ":texture", 1, changes.Select(c => (c.Frame / fps, 1.0,
                        c.Look.Sprite < 0 ? "null" : $"SubResource(\"{AtlasId(c.Look.Sprite)}\")")).ToList());
                if (changes.Any(c => c.Look.X != first.X || c.Look.Y != first.Y))
                    Track(item.Path + ":offset", 1, changes.Select(c => (c.Frame / fps, 1.0, $"Vector2({Num(c.Look.X)}, {Num(c.Look.Y)})")).ToList());
            }
        }
        return tracks;
    }

    private static string AtlasId(int sprite) => "AtlasTexture_" + sprite.ToString(CultureInfo.InvariantCulture);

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
    private static string GodotName(string name)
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
    private static string Num(double v)
    {
        if (Math.Abs(v) < 1e-9) v = 0;
        return v.ToString("0.0#######", CultureInfo.InvariantCulture);
    }
}
