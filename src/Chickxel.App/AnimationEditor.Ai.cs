using Chickxel.Core.Animation;
using Chickxel.Core.Model;

namespace Chickxel.App;

// AI 도구(MCP — Ai/PixelTools.Animation)가 쓰는 애니메이션 탭 명령: 대화상자 없이 장면을 읽고 고친다. 고치는 명령은 실행 취소 한 단계로 남기고
// 계층·무대·타임라인·인스펙터를 다시 그린다(사용자가 손으로 고친 것과 같음).
internal sealed partial class AnimationEditor
{
    /// <summary>저장한 애니메이션 파일 경로(없으면 null).</summary>
    internal string? ScenePath => _path;

    /// <summary>고른 오브젝트 id(없으면 null).</summary>
    internal string? SelectedId => _selectedId;

    /// <summary>장면을 고친다(실행 취소 한 단계, 다시 그림). <paramref name="select"/>가 있으면 그 오브젝트를 고른다.</summary>
    internal void AiEdit(Action mutate, AnimObject? select = null)
    {
        PushUndo();
        mutate();
        Edited();
        if (select is not null) Select(select);
    }

    /// <summary>
    /// 파일(그림·움직이는 그림·Chickxel 문서)을 오브젝트로 넣는다(묻는 창 없이 기본 설정으로 읽음, 실행 취소 한 단계). 넣은 오브젝트(뿌리부터, 계층 차례) —
    /// 못 읽으면 null.
    /// </summary>
    internal List<AnimObject>? AiAddFile(string path)
    {
        if (_loadFile(this, path, false) is not { } loaded || ImportObjects(loaded) is not { Count: > 0 } objects) return null;
        AddImported(objects, loaded.Project, path);
        return objects;
    }

    /// <summary>열린 문서 탭들(이름·문서 — 넣을 수 있는 것).</summary>
    internal IReadOnlyList<AnimationSource> AiDocuments() => _documents();

    /// <summary>열린 문서를 레이어 그대로 오브젝트로 넣는다(실행 취소 한 단계). 넣은 오브젝트(없으면 빈 목록).</summary>
    internal List<AnimObject> AiAddDocument(AnimationSource source)
    {
        var objects = AnimProjectImport.FromProject(source.Project());
        if (objects.Count > 0) AddImported(objects, source.Project(), source.Name);
        return objects;
    }

    /// <summary>겹치지 않는 오브젝트 이름(<paramref name="name"/>이 비면 기본 이름).</summary>
    internal string AiUniqueName(string? name) => UniqueName(name ?? "");

    /// <summary>지금 프레임을 옮긴다(재생은 멈춤).</summary>
    internal void AiSetFrame(int frame) => SetFrame(frame);

    /// <summary>오브젝트를 고른다(null = 고르지 않음).</summary>
    internal void AiSelect(AnimObject? o) => Select(o);

    /// <summary>
    /// 모든 프레임에서 그림이 닿는 범위(그림으로 만들 때와 같은 자리 — <see cref="AnimRenderer.ContentBounds"/>)에 프레임 하나를 그린다(배율 1, 픽셀 그대로).
    /// 보이는 그림이 없으면 null.
    /// </summary>
    internal (PixelImage Image, System.Drawing.Rectangle Area)? AiRender(int frame, System.Drawing.Rectangle? area = null)
    {
        if ((area ?? AnimRenderer.ContentBounds(_scene, snap: true)) is not { } bounds) return null;
        var image = new PixelImage(bounds.Width, bounds.Height);
        AnimRenderer.Render(_scene, frame, image, AnimView.Of(bounds, 1), 1, snap: true);
        return (image, bounds);
    }

    /// <summary>
    /// '새 탭으로 만들기'를 묻는 창 없이: 모든 프레임을 내보내기 배율로 그려 새 문서 탭으로 연다. (프레임 수, 너비, 높이) — 그릴 것이 없거나 너무 크면 오류 글.
    /// </summary>
    internal (int Frames, int Width, int Height)? AiExport(out string? error)
    {
        error = null;
        var scene = _scene.Clone();
        if (scene.Objects.Count == 0 || AnimRenderer.ContentBounds(scene, snap: true) is not { } area)
        {
            error = Localization.UiStrings.Anim_ExportEmpty;
            return null;
        }
        int scale = scene.ExportScale, w = area.Width * scale, h = area.Height * scale;
        if (w > PixelImage.MaxSize || h > PixelImage.MaxSize)
        {
            error = string.Format(System.Globalization.CultureInfo.CurrentCulture, Localization.UiStrings.Anim_ExportTooLarge, PixelImage.MaxSize);
            return null;
        }
        var view = AnimView.Of(area, scale);
        var frames = new List<PixelImage>(scene.Length);
        for (int f = 0; f < scene.Length; f++)
        {
            var image = new PixelImage(w, h);
            AnimRenderer.Render(scene, f, image, view, scene.ExportSmooth ? 3 : 1, snap: true);
            frames.Add(image);
        }
        int ms = (int)Math.Round(1000.0 / scene.Fps);
        var name = _path is null ? Localization.UiStrings.Anim_Title : Path.GetFileNameWithoutExtension(_path);
        _openAsDocument(frames, [.. Enumerable.Repeat(Math.Max(1, ms), frames.Count)], name);
        return (frames.Count, w, h);
    }
}
