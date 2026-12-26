using System.Text.Json.Nodes;
using Chickxel.Core.Model;

namespace Chickxel.Core.Vfx;

/// <summary>
/// AI 도구가 VFX를 고칠 때 쓰는 JSON 도우미: 방출기 일부 키 합치기·이름 바꾸기, 글자 줄로 그린 작은 파티클 그림 읽기.
/// 결과는 늘 <see cref="VfxJson.Read"/>로 다시 읽어 맞춘다(여기서는 형식만 다룸).
/// </summary>
public static class VfxAiEdit
{
    /// <summary>글자 그림 한 변 최대(px).</summary>
    public const int MaxTextureSide = 64;
    /// <summary>글자 그림 프레임 수 최대.</summary>
    public const int MaxTextureFrames = 16;
    /// <summary>투명 칸 글자.</summary>
    public const char Transparent = '.';

    /// <summary>
    /// 방출기 JSON에 <paramref name="values"/>의 키를 덮어쓴 새 객체. <c>shape</c>는 그 안의 키만 합치고, 값이 null인 키는 지워 기본값으로 돌린다.
    /// </summary>
    public static JsonObject MergeEmitter(JsonObject emitter, JsonObject values)
    {
        var merged = (JsonObject)emitter.DeepClone();
        foreach (var (key, value) in values)
        {
            if (value is null) merged.Remove(key);
            else if (key == "shape" && value is JsonObject shape && merged["shape"] is JsonObject current)
                foreach (var (k, v) in shape)
                {
                    if (v is null) current.Remove(k);
                    else current[k] = v.DeepClone();
                }
            else merged[key] = value.DeepClone();
        }
        return merged;
    }

    /// <summary>효과 JSON의 방출기 배열에서 <paramref name="oldName"/>을 가리키는 하위 방출 이름을 <paramref name="newName"/>으로 바꾼다.</summary>
    public static void RenameSubEmitterRefs(JsonArray emitters, string oldName, string newName)
    {
        foreach (var e in emitters)
            if (e is JsonObject o && o["subEmitter"] is JsonValue v && v.TryGetValue<string>(out var s) && s == oldName)
                o["subEmitter"] = newName;
    }

    /// <summary>
    /// 글자 줄 프레임(<paramref name="frames"/> — 프레임마다 같은 길이의 줄 배열)과 글자 → 색 표(<paramref name="palette"/>, '.' = 투명)로 그림을 만든다.
    /// 중심점(<paramref name="pivotX"/>, <paramref name="pivotY"/> — 프레임 px, 왼쪽 위 원점·아래 +y)은 NaN이면 한가운데.
    /// 틀리면 <see cref="ArgumentException"/>(까닭은 영어 — AI가 읽음).
    /// </summary>
    public static VfxTexture ParseTexture(string id, string name, JsonArray frames, JsonObject palette, double pivotX = double.NaN, double pivotY = double.NaN)
    {
        if (string.IsNullOrWhiteSpace(id) || id.StartsWith(VfxBuiltinTextures.Prefix, StringComparison.Ordinal) || id == VfxBuiltinTextures.Actor || id.Length > 64)
            throw new ArgumentException($"texture id must be 1-64 characters, must not start with '{VfxBuiltinTextures.Prefix}' and must not be '{VfxBuiltinTextures.Actor}'");
        var colors = new Dictionary<char, Color32> { [Transparent] = Color32.Transparent };
        foreach (var (key, value) in palette)
        {
            if (key.Length != 1) throw new ArgumentException($"palette key '{key}' must be a single character");
            if (key[0] == Transparent) throw new ArgumentException($"'{Transparent}' is always transparent; do not put it in the palette");
            if (value is not JsonValue v || !v.TryGetValue<string>(out var hex) || !Color32.TryParseHex(hex, out var c))
                throw new ArgumentException($"palette '{key}': color must be \"#RRGGBB\" or \"#RRGGBBAA\"");
            colors[key[0]] = c;
        }
        if (frames.Count is 0 or > MaxTextureFrames) throw new ArgumentException($"frames: give 1-{MaxTextureFrames} frames");
        var images = new List<PixelImage>(frames.Count);
        int w = 0, h = 0;
        for (int f = 0; f < frames.Count; f++)
        {
            if (frames[f] is not JsonArray rows || rows.Count == 0) throw new ArgumentException($"frame {f}: must be a non-empty array of row strings");
            var lines = new List<string>(rows.Count);
            foreach (var r in rows)
                lines.Add(r is JsonValue rv && rv.TryGetValue<string>(out var line) ? line : throw new ArgumentException($"frame {f}: rows must be strings"));
            if (f == 0)
            {
                h = lines.Count;
                w = lines[0].Length;
                if (w is 0 or > MaxTextureSide || h > MaxTextureSide) throw new ArgumentException($"texture size {w}x{h}: each side must be 1-{MaxTextureSide}");
            }
            if (lines.Count != h || lines.Any(l => l.Length != w)) throw new ArgumentException($"frame {f}: every frame must be {h} rows of {w} characters");
            var img = new PixelImage(w, h);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    img[x, y] = colors.TryGetValue(lines[y][x], out var c) ? c : throw new ArgumentException($"frame {f} row {y}: character '{lines[y][x]}' is not in the palette");
            images.Add(img);
        }
        var name2 = string.IsNullOrWhiteSpace(name) ? id : name.Trim();
        var texture = VfxTexture.FromFrames(id, name2.Length > 64 ? name2[..64] : name2, images);
        if (!double.IsNaN(pivotX) && !(pivotX >= 0 && pivotX <= w) || !double.IsNaN(pivotY) && !(pivotY >= 0 && pivotY <= h))
            throw new ArgumentException($"pivot must lie inside the {w}x{h} frame (0..{w}, 0..{h}); omit it for the centre");
        texture.PivotX = pivotX;
        texture.PivotY = pivotY;
        return texture;
    }
}
