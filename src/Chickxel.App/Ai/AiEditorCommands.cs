using Chickxel.App.Localization;
using Chickxel.Core.Edit;
using Chickxel.Core.Model;
using ImageAnchor = Chickxel.Core.Model.Anchor;

namespace Chickxel.App.Ai;

/// <summary>인자·상태 오류(사용자에게 그대로 보여 줄 한국어 문구). <see cref="PixelTools"/>가 "도구이름: 문구" 오류 결과로 바꾼다.</summary>
internal sealed class ToolError(string message) : Exception(message);

/// <summary>픽셀을 고칠 셀(검증 끝난 프레임·레이어와 그 크기 — 위치 레이어면 그 크기).</summary>
internal readonly record struct CelTarget(SpriteProject Project, int Frame, int Layer, int Width, int Height);

/// <summary>
/// AI 도구의 편집 명령 층: 검증이 끝난 값(번호·색·좌표·레이어)을 받아 <see cref="EditorContext"/>·<see cref="SpriteProject"/>를 고친다.
/// 도구 설명·인자 읽기·결과 JSON은 <see cref="PixelTools"/>가 맡는다. 상태 때문에 못 하는 일(잠금·그리는 중)은 <see cref="ToolError"/>로 알린다.
/// 바꾸는 명령은 실행취소 기록을 하나("AI: 도구이름") 남기고 고친 프레임·레이어를 현재로 만든다.
/// 잠긴 레이어(잠긴 조상 아래 레이어 포함)는 편집 범위와 관계없이 고치지 않는다.
/// </summary>
internal sealed class AiEditorCommands(IAiHost host)
{
    private static readonly string NoProject = UiStrings.PixelTools_NoProject;

    private EditorContext Ctx => host.Context;

    /// <summary>실행취소 기록 이름.</summary>
    public static string Label(string tool) => "AI: " + tool;

    public SpriteProject RequireProject() => Ctx.Project ?? throw new ToolError(NoProject);

    /// <summary>바꾸는 도구 시작: 떠 있는 선택을 내려놓는다. 사용자가 그리는 중이면 거부한다.</summary>
    public SpriteProject BeginMutation()
    {
        var p = RequireProject();
        Ctx.CommitFloating();
        if (p.IsStrokeActive) throw new ToolError(UiStrings.S_PixelTools_BeginMutation_F25614FB73);
        return p;
    }

    /// <summary>잠긴 레이어(잠긴 조상 아래 레이어 포함)면 도구 오류 — 잠긴 레이어는 편집 범위와 관계없이 고치지 않는다.</summary>
    public static void RequireUnlocked(SpriteProject p, int index)
    {
        if (p.IsLayerLocked(index))
            throw new ToolError(UiStrings.FormatAi_Locked_Layer(index: index, name: p.Layers[index].Name));
    }

    /// <summary>
    /// 자동 배치 부모의 자식 배치를 다시 계산하게 될 변경이면, 그 부모나 자식이 잠겨 있을 때 거부한다(다시 배치하면 잠긴 레이어가 옮겨질 수 있음).
    /// 자동 배치가 꺼진 부모는 통과.
    /// </summary>
    public static void RequireLayoutKeepsLocked(SpriteProject p, Layer parent)
    {
        if (parent.AutoLayout is null) return;
        foreach (var child in p.ChildrenOf(parent))
            if (p.IsLayerLocked(child))
                throw new ToolError(UiStrings.FormatAi_Locked_AutoLayout(parent: parent.Name, index: p.IndexOf(child), name: child.Name));
    }

    /// <summary>새 자식을 받을 부모 검사: 부모가 잠겼거나 다시 배치하면 잠긴 자식이 옮겨지면 거부한다(null = 맨 위 단계, 통과).</summary>
    public static void RequireParentOpen(SpriteProject p, Layer? parent)
    {
        if (parent is null) return;
        RequireUnlocked(p, p.IndexOf(parent));
        RequireLayoutKeepsLocked(p, parent);
    }

    /// <summary>오류 문구용 레이어 목록: 3 "Head", 5 "Body".</summary>
    public static string LayerList(SpriteProject p, IEnumerable<Layer> layers)
        => string.Join(", ", layers.Select(l => $"{p.IndexOf(l)} \"{l.Name}\""));

    /// <summary>읽기/쓰기 대상 크기: 위치 레이어면 그 크기, 아니면 캔버스(프레임) 크기.</summary>
    public static (int Width, int Height) SourceSize(SpriteProject p, int? layer)
        => layer is { } l && p.Layers[l].IsPart ? (p.Layers[l].PartSize.Width, p.Layers[l].PartSize.Height) : (p.Width, p.Height);

    /// <summary>읽기 원본: 레이어를 고르면 그 레이어 자신의 셀(빈 셀이면 투명, 자식은 빼고), 아니면 보이는 레이어 합성.</summary>
    public static PixelImage Source(SpriteProject p, int frame, int? layer)
    {
        if (layer is not { } l) return p.Flatten(frame);
        if (p.GetCel(l, frame) is { } cel) return cel;
        var (w, h) = SourceSize(p, l);
        return new PixelImage(w, h);
    }

    // ───────────── 픽셀 ─────────────

    /// <summary>픽셀 도구의 대상 셀: 잠금을 검사한다(숨긴 레이어에는 그릴 수 있다 — 앱과 같음).</summary>
    public static CelTarget EditableCel(SpriteProject p, int frame, int layer)
    {
        RequireUnlocked(p, layer);
        var (w, h) = SourceSize(p, layer);
        return new CelTarget(p, frame, layer, w, h);
    }

    /// <summary>대상 셀을 현재로 만들고 스트로크 하나로 <paramref name="edit"/>을 실행해 기록한다(<see cref="EditorContext.RunCelEdit{T}"/>). 바뀐 픽셀 수를 돌려준다.</summary>
    private int Stroke(string tool, CelTarget t, Func<PixelImage, int> edit) => Ctx.RunCelEdit(t.Layer, t.Frame, Label(tool), edit);

    /// <summary>
    /// 왼쪽 위가 (<paramref name="x0"/>, <paramref name="y0"/>)인 픽셀 블록을 칠한다: 줄의 글자를 <paramref name="legend"/>에서 찾고, 없는 글자는 그대로 둔다.
    /// 셀 밖 픽셀은 건너뛰고 센다.
    /// </summary>
    public (int Changed, int Outside) DrawRows(string tool, CelTarget t, int x0, int y0, string[] rows, IReadOnlyDictionary<char, Color32> legend)
    {
        int outside = 0;
        int changed = Stroke(tool, t, img =>
        {
            int n = 0;
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                for (int j = 0; j < row.Length; j++)
                {
                    if (!legend.TryGetValue(row[j], out var color)) continue;
                    int px = x0 + j, py = y0 + i;
                    if (!img.Contains(px, py)) { outside++; continue; }
                    if (img.Set(px, py, color)) n++;
                }
            }
            return n;
        });
        return (changed, outside);
    }

    /// <summary>픽셀 하나씩 칠한다(셀 밖은 건너뛰고 센다).</summary>
    public (int Changed, int Outside) SetPixels(string tool, CelTarget t, IReadOnlyList<(int X, int Y, Color32 Color)> pixels)
    {
        int outside = 0;
        int changed = Stroke(tool, t, img =>
        {
            int n = 0;
            foreach (var (x, y, color) in pixels)
            {
                if (!img.Contains(x, y)) { outside++; continue; }
                if (img.Set(x, y, color)) n++;
            }
            return n;
        });
        return (changed, outside);
    }

    /// <summary>선(<see cref="ShapeKind.Line"/>) 또는 두 점을 마주 보는 모서리로 한 사각형·타원(테두리 또는 채움)을 그린다.</summary>
    public int DrawShape(string tool, CelTarget t, ShapeKind shape, Point p1, Point p2, Color32 color, bool filled)
    {
        var box = Raster.RectFromPoints(p1, p2);
        var points = shape switch
        {
            ShapeKind.Line => Raster.Line(p1, p2),
            ShapeKind.Rectangle => filled ? Raster.RectFill(Rectangle.Intersect(box, new Rectangle(0, 0, t.Width, t.Height))) : Raster.RectOutline(box),
            _ => filled ? Raster.EllipseFill(box) : Raster.EllipseOutline(box),
        };
        return Stroke(tool, t, img => Raster.Plot(img, points, color));
    }

    /// <summary>다 그은 브러시 획을 셀에 칠한다(브러시 도구와 같은 엔진 — <see cref="BrushPaint"/>).</summary>
    public int PaintBrush(string tool, CelTarget t, BrushStroke stroke, Color32 primary, Color32 secondary)
        => Stroke(tool, t, img => BrushPaint.Paint(img, stroke, primary, secondary));

    public int Fill(string tool, CelTarget t, int x, int y, Color32 color, bool contiguous)
        => Stroke(tool, t, img => Raster.FloodFill(img, x, y, color, contiguous));

    /// <summary>셀의 사각형(셀 안으로 자른 것)을 투명하게.</summary>
    public int Clear(string tool, CelTarget t, Rectangle r)
        => Stroke(tool, t, img =>
        {
            int n = 0;
            for (int y = r.Top; y < r.Bottom; y++)
                for (int x = r.Left; x < r.Right; x++)
                    if (img.Set(x, y, Color32.Transparent)) n++;
            return n;
        });

    public int ReplaceColor(string tool, CelTarget t, Color32 from, Color32 to)
        => Stroke(tool, t, img => Raster.ReplaceColor(img, from, to));

    // ───────────── 프레임·태그 ─────────────

    /// <summary>프레임 <paramref name="after"/> 바로 뒤에 새 프레임(복제면 그 프레임 사본)을 넣고 현재로 만든다. 새 번호를 돌려준다.</summary>
    public int AddFrame(string tool, SpriteProject p, int after, bool duplicate, int? duration)
    {
        int index = after + 1;
        // 복제는 잠긴 레이어의 셀도 새 프레임에 복사한다 — 기존 그림은 그대로이고 새 프레임의 새 그림일 뿐이라 잠금과 부딪히지 않는다.
        p.Edit(Label(tool), ProjectChange.Frames | ProjectChange.Tags | ProjectChange.Pixels, () =>
        {
            if (duplicate) p.DuplicateFrame(after);
            else p.AddFrame(index);
            if (duration is { } d) p.SetFrameDuration(index, d);
        });
        Ctx.SetCurrent(Ctx.CurrentLayer, index);
        return index;
    }

    /// <summary>프레임을 지운다(마지막 하나·잠긴 레이어 그림이 있는 프레임은 거부). 새 현재 프레임을 돌려준다.</summary>
    public int DeleteFrame(string tool, SpriteProject p, int frame)
    {
        if (p.Frames.Count <= 1) throw new ToolError(UiStrings.S_PixelTools_DeleteFrame_26646ACB37);
        if (p.LockedLayersWithContent(frame) is { Count: > 0 } locked)
            throw new ToolError(UiStrings.FormatAi_Locked_DeleteFrame(frame: frame, layers: LayerList(p, locked)));
        p.Edit(Label(tool), ProjectChange.Frames | ProjectChange.Tags | ProjectChange.Pixels, () => p.DeleteFrame(frame));
        int current = Math.Min(frame, p.Frames.Count - 1);
        Ctx.SetCurrent(Ctx.CurrentLayer, current);
        return current;
    }

    public void SetFrameDuration(string tool, SpriteProject p, int frame, int duration)
    {
        if (p.Frames[frame].DurationMs != duration)
            p.Edit(Label(tool), ProjectChange.Frames, () => p.SetFrameDuration(frame, duration));
        Ctx.SetCurrent(Ctx.CurrentLayer, frame);
    }

    /// <summary>태그를 더하고 그 첫 프레임과 태그를 현재로 만든다.</summary>
    public AnimationTag AddTag(string tool, SpriteProject p, string name, int from, int to, TagDirection direction, bool loop)
    {
        var tag = p.Edit<AnimationTag>(Label(tool), ProjectChange.Tags, () => p.AddTag(name, from, to, direction, loop));
        Ctx.SetCurrent(Ctx.CurrentLayer, from);
        Ctx.SelectedTag = tag;
        return tag;
    }

    public void SetCurrent(int layer, int frame) => Ctx.SetCurrent(layer, frame);

    // ───────────── 레이어 나무 ─────────────

    /// <summary>맨 위에 빈 일반 레이어를 더하고 현재로 만든다.</summary>
    public (Layer Layer, int Index) AddLayer(string tool, SpriteProject p, string? name)
    {
        var layer = p.Edit<Layer>(Label(tool), ProjectChange.Layers, () => p.AddLayer(null, name));
        int index = p.IndexOf(layer);
        Ctx.SetCurrentLayer(index);
        return (layer, index);
    }

    /// <summary>
    /// 레이어 이름·보이기·불투명도·블렌드 모드·클리핑·마스크(null은 그대로)와 피벗(<paramref name="pivotEdit"/>)을 한 단계로 바꾸고 레이어(피벗 시작 프레임이 있으면 그 프레임도)를 현재로 만든다.
    /// 바뀔 것이 없으면 레이어만 현재로 만들고 false.
    /// </summary>
    public bool SetLayer(string tool, SpriteProject p, int index, string? name, bool? visible, int? opacity, Action? pivotEdit, int? pivotFrom,
        LayerBlendMode? blend = null, bool? clip = null, bool? mask = null)
    {
        var layer = p.Layers[index];
        bool properties = !((name is null || name.Trim() == layer.Name) && (visible is null || visible == layer.Visible)
                            && (opacity is null || opacity == layer.Opacity));
        bool blending = !((blend is null || blend == layer.BlendMode) && (clip is null || clip == layer.ClipToBelow) && (mask is null || mask == layer.IsMask));
        if (!properties && !blending && pivotEdit is null)
        {
            Ctx.SetCurrentLayer(index);
            return false;
        }
        RequireUnlocked(p, index);
        // 숨긴 자식을 빼고 배치하는 부모면 보이기를 바꾸면 다른 자식이 옮겨진다.
        if (visible is { } shown && shown != layer.Visible && layer.IsPart && layer.Parent is { AutoLayout.IncludeHidden: false } layoutGroup)
            RequireLayoutKeepsLocked(p, layoutGroup);
        p.Edit(Label(tool), ProjectChange.Layers | (pivotEdit is null ? ProjectChange.None : ProjectChange.Frames), () =>
        {
            if (properties) p.SetLayerProperties(index, name, visible, null, (byte?)opacity);
            if (blending) p.SetLayerBlending(index, blend, clip, mask);
            pivotEdit?.Invoke();
        });
        if (pivotFrom is { } from) Ctx.SetCurrent(index, from);
        else Ctx.SetCurrentLayer(index);
        return true;
    }

    /// <summary>빈 레이어(캔버스 크기, 왼쪽 위 (0,0)의 그림 없는 위치 레이어 — 자식을 담는 부모로 쓴다)를 더하고 현재로 만든다.</summary>
    public (Layer Layer, int Index) AddEmptyLayer(string tool, SpriteProject p, Layer? parent, string? name, int? slot)
    {
        var layer = p.Edit<Layer>(Label(tool), ProjectChange.Layers, () => p.AddPart(parent, name, p.Width, p.Height, Point.Empty, slot));
        int index = p.IndexOf(layer);
        Ctx.SetCurrentLayer(index);
        return (layer, index);
    }

    /// <summary>위치 레이어를 더하고 현재로 만든다(<paramref name="offset"/> null = 가운데 또는 부모의 자동 배치).</summary>
    public (Layer Layer, int Index) AddPart(string tool, SpriteProject p, Layer? parent, string name, int width, int height, Point? offset, int? slot)
    {
        var part = p.Edit<Layer>(Label(tool), ProjectChange.Layers | ProjectChange.Pixels, () => p.AddPart(parent, name, width, height, offset, slot));
        int index = p.IndexOf(part);
        Ctx.SetCurrentLayer(index);
        return (part, index);
    }

    /// <summary>레이어를 자식과 함께 옮길 수 있는지: 자기 자신·자손 아래로는 못 가고, 새 부모가 잠겼거나 옛·새 부모의 자동 배치가 잠긴 자식을 옮기면 거부.</summary>
    public static void RequireMovable(SpriteProject p, int index, Layer layer, Layer? parent)
    {
        if (parent is not null)
        {
            if (ReferenceEquals(parent, layer) || p.IsAncestorOf(layer, parent))
                throw new ToolError(UiStrings.FormatAiTree_MoveIntoItself(index: index, name: layer.Name));
            RequireParentOpen(p, parent);
        }
        if (layer.Parent is { } oldParent) RequireLayoutKeepsLocked(p, oldParent);
    }

    /// <summary>레이어를 (자식과 함께) 다른 부모 아래 <paramref name="slot"/> 자리로 옮기고 현재로 만든다. 새 번호를 돌려준다.</summary>
    public int MoveLayer(string tool, SpriteProject p, Layer layer, Layer? parent, int slot)
    {
        p.Edit(Label(tool), ProjectChange.Layers | ProjectChange.Pixels, () => p.MoveLayersTo([layer], parent, slot));
        int now = p.IndexOf(layer);
        Ctx.SetCurrentLayer(now);
        return now;
    }

    /// <summary>
    /// 위치 레이어의 크기(그림은 <paramref name="anchor"/>에 붙여 둠)·위치(자손도 같이 옮겨짐, 잠긴 자손이 있으면 거부)를 한 단계로 바꾸고 현재로 만든다.
    /// 자동 배치 자식의 위치 검사는 호출자가 먼저 한다.
    /// </summary>
    public void SetPart(string tool, SpriteProject p, int index, int? x, int? y, int? width, int? height, ImageAnchor anchor)
    {
        var part = p.Layers[index];
        // 위치를 옮기면 자손도 같이 옮겨진다: 잠긴 자손이 있으면 거부
        if (x is not null || y is not null)
            foreach (var d in p.DescendantsOf(part))
                RequireUnlocked(p, p.IndexOf(d));
        var size = part.PartSize;
        int newW = width ?? size.Width, newH = height ?? size.Height;
        bool resize = newW != size.Width || newH != size.Height;
        if (resize && part.IsAutoLaidOut) RequireLayoutKeepsLocked(p, part.Parent!);
        p.Edit(Label(tool), ProjectChange.Layers | ProjectChange.Pixels, () =>
        {
            if (resize) p.ResizePart(index, newW, newH, anchor);
            // 위치는 크기를 바꾼 뒤(기준점으로 조정된 위치) 위에 덮어쓴다.
            if (x is not null || y is not null)
            {
                var o = part.PartOffset;
                var target = new Point(x ?? o.X, y ?? o.Y);
                if (target != o) p.SetPartOffset(index, target);
            }
        });
        Ctx.SetCurrentLayer(index);
    }

    // ───────────── 스킨 · 스킨 프리셋 ─────────────

    /// <summary>레이어와 모든 자손에 같은 이름 스킨을 더하고(잠긴 자손이 있으면 거부) 그 이름의 스킨 프리셋을 저장한다. 레이어를 현재로 만든다.</summary>
    public SkinPreset AddSkinToSubtree(string tool, SpriteProject p, Layer layer, string? name, bool copy)
    {
        foreach (var d in p.DescendantsOf(layer)) RequireUnlocked(p, p.IndexOf(d));
        var preset = p.Edit<SkinPreset>(Label(tool), ProjectChange.Layers | ProjectChange.Pixels | ProjectChange.Settings,
            () => p.AddSkinToSubtree(layer, name, copy));
        Ctx.SetCurrentLayer(p.IndexOf(layer));
        return preset;
    }

    /// <summary>레이어에 스킨을 더한다(<paramref name="from"/>이 있으면 그 그림을 복사). 레이어를 현재로 만든다.</summary>
    public Skin AddSkin(string tool, SpriteProject p, Layer layer, string? name, Skin? from)
    {
        var skin = p.Edit<Skin>(Label(tool), ProjectChange.Layers | ProjectChange.Pixels, () => p.AddSkin(layer, name, from));
        Ctx.SetCurrentLayer(p.IndexOf(layer));
        return skin;
    }

    /// <summary>레이어의 보이는(고치는) 스킨을 고른다(실행취소 기록 없음).</summary>
    public void SetActiveSkin(Layer layer, Skin skin) => Ctx.SetActiveSkin(layer, skin);

    public void DeleteSkin(string tool, SpriteProject p, Layer layer, Skin skin)
        => p.Edit(Label(tool), ProjectChange.Layers | ProjectChange.Pixels, () => p.DeleteSkin(layer, skin));

    /// <summary>
    /// 스킨 이름(<paramref name="newName"/>)·위치(<paramref name="position"/>, 목록 안으로 자름)를 한 단계로 바꾼다(이름 → 위치 순, 중간에 실패하면 모델이 전부 되돌림).
    /// 이름을 바꿨는지와 옮긴 위치(안 옮겼으면 null)를 돌려준다.
    /// </summary>
    public (bool Renamed, int? MovedTo) EditSkin(string tool, SpriteProject p, Layer layer, Skin skin, string? newName, int? position)
    {
        bool renamed = false;
        int? movedTo = null;
        p.Edit(Label(tool), ProjectChange.Layers | ProjectChange.Pixels, () =>
        {
            if (newName is not null && newName != skin.Name)
            {
                p.RenameSkin(layer, skin, newName);
                renamed = true;
            }
            if (position is { } to)
            {
                int from = layer.Skins.ToList().IndexOf(skin), target = Math.Clamp(to, 0, layer.Skins.Count - 1);
                if (from != target)
                {
                    p.MoveSkin(layer, skin, target - from);
                    movedTo = target;
                }
            }
        });
        return (renamed, movedTo);
    }

    public SkinPreset SaveSkinPreset(string tool, SpriteProject p, string? name)
        => p.Edit<SkinPreset>(Label(tool), ProjectChange.Layers | ProjectChange.Settings, () => p.SaveSkinPreset(name));

    /// <summary>스킨 프리셋을 적용한다(잠긴 레이어의 스킨을 바꾸게 되면 거부, 실행취소 기록 없음). 없어진 항목 이름을 돌려준다.</summary>
    public IReadOnlyList<string> ApplySkinPreset(SpriteProject p, SkinPreset preset)
    {
        if (p.LockedLayersChangedBy(preset) is { Count: > 0 } locked)
            throw new ToolError(UiStrings.FormatAi_Locked_Preset(preset: preset.Name, layers: LayerList(p, locked)));
        IReadOnlyList<string> missing = [];
        Ctx.Structural(() => missing = p.ApplySkinPreset(preset));
        return missing;
    }

    // ───────────── 캔버스·색·파일 ─────────────

    /// <summary>캔버스 크기를 바꾼다(잠긴 레이어가 있으면 거부). 같은 크기면 아무것도 안 하고 false.</summary>
    public bool ResizeCanvas(string tool, SpriteProject p, int width, int height, ImageAnchor anchor)
    {
        if (p.Width == width && p.Height == height) return false;
        var locked = p.Layers.Where((_, i) => p.IsLayerLocked(i)).ToList();
        if (locked.Count > 0) throw new ToolError(UiStrings.FormatAi_Locked_ResizeCanvas(layers: LayerList(p, locked)));
        p.Edit(Label(tool), ProjectChange.Canvas | ProjectChange.Pixels | ProjectChange.Frames | ProjectChange.Layers | ProjectChange.Settings,
            () => p.ResizeCanvas(width, height, anchor));
        return true;
    }

    /// <summary>주·보조 그리기 색을 바꾼다(null은 그대로).</summary>
    public void SetColors(Color32? primary, Color32? secondary)
    {
        if (primary is { } pc) Ctx.Primary = pc;
        if (secondary is { } sc) Ctx.Secondary = sc;
    }

    /// <summary>떠 있는 선택을 내려놓고 열린 프로젝트를 저장한다.</summary>
    public bool SaveProject(out string message)
    {
        Ctx.CommitFloating();
        return host.SaveProject(out message);
    }
}
