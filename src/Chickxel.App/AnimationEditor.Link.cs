using Avalonia.Threading;
using Chickxel.Core.Animation;
using Chickxel.Core.Model;

namespace Chickxel.App;

// 넣어 온 문서와 잇기: 문서(그리기 탭의 열린 문서·저장한 파일)에서 레이어 그림·피벗을 바꾸면 오브젝트에 가져오고, 여기서 피벗을 바꾸면 그 레이어 피벗에도 넣는다.
internal sealed partial class AnimationEditor
{
    private readonly Func<string, bool, SpriteProject?> _sourceProject;
    /// <summary>열려 있지 않은 문서 파일을 마지막으로 읽었을 때의 고친 시각(같으면 다시 읽지 않음).</summary>
    private readonly Dictionary<string, DateTime> _sourceStamps = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>그리기에서 고치는 동안 한꺼번에 가져오도록 잠깐 기다리는 타이머(떼어 낸 창 등 애니메이션이 보일 때).</summary>
    private readonly DispatcherTimer _sourceTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };

    /// <summary>그 오브젝트를 넣어 온 레이어 이름(예전 파일은 오브젝트 이름).</summary>
    private static string LayerName(AnimObject o) => o.SourceLayer ?? o.Name;

    /// <summary>그리기에서 문서를 고쳤다(메인 창이 알림): 애니메이션이 보이면 잠깐 뒤 가져온다(안 보이면 돌아올 때).</summary>
    internal void SourceChanged()
    {
        if (!IsOnScreen) return;
        _sourceTimer.Stop();
        _sourceTimer.Start();
    }

    /// <summary>
    /// 넣어 온 문서에서 레이어 그림·피벗을 다시 가져온다(<see cref="AnimScene.UpdateFromSource"/> — 위치·키는 그대로, 문서에서 피벗을 옮겼으면 그림은 제자리).
    /// 문서가 열려 있으면 그 탭의 지금 내용, 아니면 파일(고친 시각이 바뀌었을 때만 읽음). 바뀐 것이 있으면 고친 표시(실행취소 기록은 남기지 않음 — 문서 쪽 내용이라).
    /// </summary>
    internal void SyncSources()
    {
        bool changed = false;
        foreach (var group in _scene.Objects.Where(o => o.Source is not null).GroupBy(o => o.Source!))
        {
            var source = group.Key;
            var project = _sourceProject(source, false);
            if (project is null)
            {
                if (!SpriteProject.IsProjectFile(source) || !File.Exists(source)) continue;
                var stamp = File.GetLastWriteTimeUtc(source);
                if (_sourceStamps.TryGetValue(source, out var seen) && seen == stamp) continue;
                _sourceStamps[source] = stamp;
                if ((project = _loadFile(this, source, false)?.Project) is null) continue;
            }
            foreach (var o in group)
                if (project.Layers.FirstOrDefault(l => l.Name == LayerName(o)) is { } layer)
                    changed |= _scene.UpdateFromSource(o, AnimProjectImport.LayerImage(project, layer));
        }
        if (!changed) return;
        _dirty = true;
        UpdateTitle();
        RefreshAll();
    }

    /// <summary>
    /// 여기서 바꾼 피벗을 넣어 온 문서 레이어 피벗에도 넣는다(그 문서의 실행취소 한 단계 — 열려 있지 않은 문서 파일은 그리기 탭으로 열어서, 저장은 사용자가).
    /// 그 레이어가 첫 프레임에 따로 둔 피벗이 있으면 그 프레임부터 같은 만큼.
    /// </summary>
    internal void PushPivotToSource(AnimObject o)
    {
        if (o.Source is not { } source || o.SourceOrigin is null || _sourceProject(source, true) is not { } project
            || project.Layers.FirstOrDefault(l => l.Name == LayerName(o)) is not { } layer)
            return;
        var pivot = AnimProjectImport.LayerPivotOf(project, layer, o);
        var now = project.GetLayerPivot(layer, 0);
        if (Math.Abs(now.X - pivot.X) < 1e-5f && Math.Abs(now.Y - pivot.Y) < 1e-5f) return;
        int index = project.IndexOf(layer);
        if (project.HasLayerFramePivot(layer, 0)) project.SetLayerPivotFrom(index, 0, pivot);
        else project.SetLayerPivot(index, pivot);
    }
}
