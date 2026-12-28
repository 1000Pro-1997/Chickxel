using System.Text.Json.Nodes;

namespace Chickxel.Core.Animation;

// 이벤트 마커(AnimAction.Events)를 애니메이션 파일에 적고 읽기: 애니메이션마다 "events" 배열(없으면 적지 않음 — 예전 파일은 마커 없음).
// 소리 파일 경로는 애니메이션 파일 폴더 기준 상대 경로로 적어(다른 컴퓨터·다른 폴더로 옮겨도 이어지게) 읽을 때 그 폴더 기준으로 되돌린다.
public static partial class AnimSceneFile
{
    private static JsonArray? EventsJson(IReadOnlyList<AnimEvent> events)
        => events.Count == 0 ? null : new JsonArray([.. events.Select(e => (JsonNode)new JsonObject
        {
            ["id"] = e.Id,
            ["frame"] = e.Frame,
            ["name"] = e.Name,
            ["kind"] = e.Kind == AnimEventKind.Event ? null : e.Kind.ToString(),
            // 값은 고른 종류 하나만
            ["text"] = e.ValueKind == AnimEventValueKind.Text ? e.Text : null,
            ["int"] = e.ValueKind == AnimEventValueKind.Int ? e.Int : null,
            ["float"] = e.ValueKind == AnimEventValueKind.Float ? e.Float : null,
            ["sound"] = e.Kind == AnimEventKind.Sound && e.Sound.Length > 0 ? e.Sound : null,
        })]);

    /// <summary>마커를 읽어 <paramref name="action"/>에 넣는다(프레임 차례로 — 모르는 종류는 보통 이벤트, 프레임은 0~<see cref="AnimEvent.MaxFrame"/>).</summary>
    private static void ReadEvents(JsonNode? node, AnimAction action)
    {
        if (node is not JsonArray list) return;
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in list)
        {
            if (item is not JsonObject x) continue;
            var e = new AnimEvent
            {
                // id가 없거나 겹치면 새로(고르기·끌기가 id로 찾음)
                Id = EventText(x["id"]) is { Length: > 0 } id && ids.Add(id) ? id : NewEventId(ids),
                Frame = (int)Math.Clamp(EventNumber(x["frame"]) ?? 0, 0, AnimEvent.MaxFrame),
                Name = EventText(x["name"]) ?? "",
                Kind = Enum.TryParse<AnimEventKind>(EventText(x["kind"]), out var kind) && Enum.IsDefined(kind) ? kind : AnimEventKind.Event,
                Sound = EventText(x["sound"]) ?? "",
            };
            if (EventText(x["text"]) is { } text) (e.ValueKind, e.Text) = (AnimEventValueKind.Text, text);
            else if (EventNumber(x["int"]) is { } i) (e.ValueKind, e.Int) = (AnimEventValueKind.Int, (int)Math.Clamp(i, int.MinValue, int.MaxValue));
            else if (EventNumber(x["float"]) is { } f && double.IsFinite(f)) (e.ValueKind, e.Float) = (AnimEventValueKind.Float, (float)f);
            action.AddEvent(e);
        }
    }

    private static string NewEventId(HashSet<string> ids)
    {
        string id;
        do id = Guid.NewGuid().ToString("N")[..12];
        while (!ids.Add(id));
        return id;
    }

    /// <summary>글 값(글이 아니면 null — 손상된 파일에서 예외를 내지 않음).</summary>
    private static string? EventText(JsonNode? node) => node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    /// <summary>수 값(수가 아니면 null).</summary>
    private static double? EventNumber(JsonNode? node)
    {
        if (node is not JsonValue v) return null;
        // 파일에서 읽은 값은 어떤 수든 double로, 메모리에서 만든 값은 넣은 형식 그대로만 꺼낼 수 있다
        double? n = v.TryGetValue<double>(out var d) ? d : v.TryGetValue<int>(out var i) ? i : v.TryGetValue<float>(out var f) ? f : v.TryGetValue<long>(out var l) ? l : null;
        return n is { } value && !double.IsNaN(value) ? value : null;
    }

    /// <summary>파일의 모든 소리 마커 경로를 <paramref name="map"/>으로 바꾼다.</summary>
    private static void MapSounds(JsonNode root, Func<string, string?> map)
    {
        if (root["actions"] is not JsonArray actions) return;
        foreach (var a in actions)
            if (a?["events"] is JsonArray events)
                foreach (var e in events.OfType<JsonObject>())
                    if (EventText(e["sound"]) is { Length: > 0 } sound) e["sound"] = map(sound);
    }

    /// <summary>저장: 소리 파일 경로를 애니메이션 파일(<paramref name="path"/>) 폴더 기준 상대 경로(<c>/</c> 구분)로. 다른 드라이브처럼 상대 경로가 없으면 그대로.</summary>
    private static void RelativeSounds(JsonNode root, string path)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (dir is null) return;
        MapSounds(root, sound =>
        {
            if (!Path.IsPathFullyQualified(sound)) return sound;
            var relative = Path.GetRelativePath(dir, sound);
            return Path.IsPathFullyQualified(relative) ? sound : relative.Replace('\\', '/');
        });
    }

    /// <summary>읽기: 상대 경로로 적힌 소리 파일을 애니메이션 파일(<paramref name="path"/>) 폴더 기준 전체 경로로.</summary>
    private static void ResolveSounds(AnimScene scene, string path)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (dir is null) return;
        foreach (var e in scene.Actions.SelectMany(a => a.Events))
        {
            if (e.Sound.Length == 0 || Path.IsPathFullyQualified(e.Sound)) continue;
            try { e.Sound = Path.GetFullPath(Path.Combine(dir, e.Sound.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar))); }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
                // 경로로 쓸 수 없는 글이면 적힌 그대로 둔다(내보낼 때 파일이 없다고 알림).
            }
        }
    }

    /// <summary>남에게 줄 파일: 소리 파일은 이름만(이 컴퓨터의 경로를 빼고 — 받은 쪽에서 같은 폴더에 두면 이어짐).</summary>
    private static void StripSoundFolders(JsonNode root)
        => MapSounds(root, sound => sound[(sound.LastIndexOfAny(['/', '\\']) + 1)..] is { Length: > 0 } name ? name : null);
}
