using Chickxel.Core.Animation;

namespace Chickxel.App;

// 오브젝트 복사·잘라내기·붙여넣기·복제(유니티 계층 창처럼 — 자식까지 함께). 클립보드는 앱 안에서만(다른 애니메이션 파일로도 붙임).
internal sealed partial class AnimationEditor
{
    /// <summary>복사한 오브젝트(계층 차례 — 자손 포함, 그림은 나눠 씀). 붙일 때마다 새 id로 다시 복제한다.</summary>
    private static List<AnimObject>? _copied;

    /// <summary>고른 오브젝트와 그 자손(목록 차례). 고른 조상이 있는 것은 조상과 함께.</summary>
    private List<AnimObject> SelectionWithDescendants()
    {
        var ids = SelectedObjects.Select(o => o.Id).ToHashSet();
        for (bool grew = true; grew;)
        {
            grew = false;
            foreach (var o in _scene.Objects)
                if (o.ParentId is { } parent && ids.Contains(parent) && ids.Add(o.Id)) grew = true;
        }
        return [.. _scene.Tree().Select(t => t.Object).Where(o => ids.Contains(o.Id))];
    }

    /// <summary>고른 오브젝트를 자손까지 복사한다(Ctrl+C). 고른 것이 없으면 그대로.</summary>
    internal void CopySelected()
    {
        var chosen = SelectionWithDescendants();
        if (chosen.Count == 0) return;
        _copied = [.. chosen.Select(o => o.Clone())];
        _keysCopiedLast = false;
    }

    /// <summary>복사하고 지운다(Ctrl+X — 한 번에 되돌림).</summary>
    internal void CutSelected()
    {
        CopySelected();
        RemoveSelected();
    }

    // ───────────── 키 복사·붙여넣기 ─────────────

    /// <summary>복사한 키(오브젝트 id·이름, 값, 키 — 프레임은 복사한 것 중 가장 앞 키에서 센 거리).</summary>
    private static List<(string ObjectId, string ObjectName, AnimProperty Property, AnimKey Key)>? _copiedKeys;
    /// <summary>마지막 복사가 키인지(Ctrl+V가 키를 붙임 — 아니면 오브젝트).</summary>
    private static bool _keysCopiedLast;

    internal bool CanPasteKeys => _copiedKeys is { Count: > 0 } || _copiedEvents is { Count: > 0 };

    /// <summary>타임라인에서 고른 키를 모두 놓는다.</summary>
    internal void ClearKeySelection()
    {
        if (SelectedKeys.Count == 0) return;
        SelectedKeys.Clear();
        _timeline.InvalidateVisual();
    }

    /// <summary>Ctrl+C: 타임라인에서 고른 키·이벤트 마커가 있으면 그것, 없으면 고른 오브젝트.</summary>
    internal void Copy()
    {
        if (SelectedKeys.Count > 0 || SelectedEvents.Count > 0) CopyKeys();
        else CopySelected();
    }

    /// <summary>Ctrl+X: 고른 키가 있으면 키를 복사하고 지움, 없으면 오브젝트.</summary>
    internal void Cut()
    {
        if (SelectedKeys.Count == 0 && SelectedEvents.Count == 0)
        {
            CutSelected();
            return;
        }
        CopyKeys();
        DeleteSelectedKeysAndEvents();
    }

    /// <summary>Ctrl+V: 마지막에 복사한 것(키 — 지금 프레임에, 아니면 오브젝트)을 붙인다.</summary>
    internal void Paste()
    {
        if (_keysCopiedLast) PasteKeys();
        else PasteObjects();
    }

    /// <summary>고른 키와 이벤트 마커를 복사한다(값·모양·그림 재생 그대로, 프레임 사이 거리 그대로).</summary>
    internal void CopyKeys()
    {
        var list = new List<(string, string, AnimProperty, AnimKey)>();
        foreach (var k in SelectedKeys)
            if (_scene.Find(k.ObjectId) is { } o && o.TrackOf(k.Property)?.At(k.Frame) is { } key)
                list.Add((o.Id, o.Name, k.Property, key));
        var events = SelectedEventList();
        if (list.Count == 0 && events.Count == 0) return;
        int first = list.Select(x => x.Item4.Frame).Concat(events.Select(e => e.Frame)).Min();
        _copiedKeys = [.. list.Select(x => (x.Item1, x.Item2, x.Item3, x.Item4 with { Frame = x.Item4.Frame - first }))];
        _copiedEvents = [.. events.Select(e => e.Copy(e.Frame - first))];
        _keysCopiedLast = true;
    }

    /// <summary>
    /// 복사한 키를 지금 프레임부터 붙인다(같은 프레임의 키는 바꿔 씀, 실행 취소 한 단계). 한 오브젝트의 키였고 오브젝트를 골라 두었으면 고른 오브젝트에(다른 오브젝트로 옮겨 붙이기),
    /// 아니면 원래 오브젝트(없으면 같은 이름 오브젝트)에. 붙인 키를 고른다.
    /// </summary>
    internal void PasteKeys()
    {
        var copied = _copiedKeys ?? [];
        // 마커는 지금 애니메이션에(새 id로 — 여러 번 붙여도 따로)
        var events = (_copiedEvents ?? []).Where(e => e.Frame + Frame <= MaxFrame).Select(e => e.Copy(e.Frame + Frame)).ToList();
        bool oneObject = copied.Select(x => x.ObjectId).Distinct().Count() == 1;
        AnimObject? Target((string ObjectId, string ObjectName, AnimProperty, AnimKey) x)
            => oneObject && Selected is { } chosen ? chosen
                : _scene.Find(x.ObjectId) ?? _scene.Objects.FirstOrDefault(o => o.Name == x.ObjectName);
        var placed = copied.Select(x => (Object: Target(x), x.Property, Key: x.Key with { Frame = x.Key.Frame + Frame })).Where(x => x.Object is not null).ToList();
        if (placed.Count == 0 && events.Count == 0) return;
        Change(null, () =>
        {
            foreach (var (o, p, key) in placed)
            {
                if (!o!.Tracks.TryGetValue(p, out var track)) track = o.Tracks[p] = new AnimTrack();
                track.Set(key);
            }
            foreach (var e in events) _scene.Action.AddEvent(e);
        });
        SelectedEvents.Clear();
        SelectedEvents.UnionWith(events.Select(e => e.Id));
        RefreshInspector();
        SelectedKeys.Clear();
        foreach (var (o, p, key) in placed)
            if (o!.Id == _selectedId) SelectedKeys.Add(new KeyRef(o.Id, p, key.Frame));
        _timeline.InvalidateVisual();
    }

    internal bool CanPaste => _copied is { Count: > 0 };

    /// <summary>
    /// 복사한 오브젝트를 새 id로 붙인다(Ctrl+V): 복사한 것끼리의 부모·자식은 그대로, 맨 위 것은 원래 부모가 이 장면에 있으면 그 아래(없으면 맨 위 단계).
    /// 같은 이름이 있으면 뒤에 숫자. 고른 오브젝트가 있으면 그 자손 뒤에, 없으면 맨 뒤에 넣고 붙인 맨 위 것들을 고른다.
    /// </summary>
    internal void PasteObjects() => Paste(_copied);

    /// <summary>고른 것을 자손까지 그 자리에 복제한다(Ctrl+D — 클립보드는 그대로).</summary>
    internal void DuplicateSelected()
    {
        var chosen = SelectionWithDescendants();
        if (chosen.Count > 0) Paste(chosen);
    }

    private void Paste(IReadOnlyList<AnimObject>? source)
    {
        if (source is not { Count: > 0 }) return;
        var map = source.ToDictionary(o => o.Id, _ => Guid.NewGuid().ToString("N"));
        var copies = source.Select(o =>
        {
            var c = o.Clone(newId: true);
            map[o.Id] = c.Id;
            return c;
        }).ToList();
        var roots = new List<AnimObject>();
        for (int i = 0; i < copies.Count; i++)
        {
            var c = copies[i];
            if (c.ParentId is { } parent && map.TryGetValue(parent, out var mapped)) c.ParentId = mapped;
            else
            {
                c.ParentId = _scene.Find(c.ParentId) is null ? null : c.ParentId;
                c.Name = UniqueName(source[i].Name);
                roots.Add(c);
            }
        }
        // 넣을 자리: 고른 것(여럿이면 목록에서 마지막) 자손 뒤
        int at = _scene.Objects.Count;
        if (SelectedObjects.Count > 0)
        {
            var after = SelectionWithDescendants().Select(o => _scene.Objects.IndexOf(o)).DefaultIfEmpty(-1).Max();
            if (after >= 0) at = after + 1;
        }
        Change(null, () => _scene.Objects.InsertRange(at, copies));
        SetSelection(roots, roots[^1]);
    }
}
