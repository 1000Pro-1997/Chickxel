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
        if (chosen.Count > 0) _copied = [.. chosen.Select(o => o.Clone())];
    }

    /// <summary>복사하고 지운다(Ctrl+X — 한 번에 되돌림).</summary>
    internal void CutSelected()
    {
        CopySelected();
        RemoveSelected();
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
