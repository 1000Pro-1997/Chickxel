using System.Runtime.CompilerServices;
using Chickxel.App.Localization;
using Chickxel.Core.Edit;
using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;

namespace Chickxel.App;

public sealed partial class MainForm
{
    /// <summary>문서마다 픽셀로 3D 만들기에서 그린 것(앱을 끌 때까지 — 오래 두려면 창에서 파일로 저장).</summary>
    private readonly ConditionalWeakTable<SpriteProject, PixelModel> _pixelModels = new();
    /// <summary>문서 없이 연 픽셀로 3D 만들기에서 그린 것.</summary>
    private PixelModel? _loosePixelModel;

    /// <summary>
    /// 3D > 픽셀로 3D 만들기…(·'픽셀로 3D' 탭): 작업 화면 탭(또는 따로 뜬 창)에 연다 — 처음이면 빈 캔버스(지금 문서 그림은 가져오지 않음 —
    /// '그리기 탭에 열린 그림 가져오기'로 고름), 그 문서에서 전에 만들던 모델이 있으면 그것. 이미 열려 있으면 그것을 앞으로.
    /// '3D로 그리기'는 '3D 모델' 탭으로 넘긴다(만들기는 탭에 그대로 — 연습 예제만 닫음). 닫을 때 그린 모델을 그 문서에 남긴다.
    /// </summary>
    private void ShowPixelModel() => ShowPixelModel(null);

    private void ShowPixelModel(bool? docked)
    {
        if (WorkspaceTool(Workspace.PixelModel) is DialogBase open)
        {
            if (docked == true) open.DockIn();
            else open.BringToFront();
            return;
        }
        bool practice = TutorialSpotlight.CurrentStepId == TutorialPixelModelOpenStep;
        if (!practice) _ctx.CommitFloating();
        var project = practice ? null : _ctx.Project;
        PixelModel? model = practice ? new PixelModel(new PixelImage(24, 24), 16)
            : project is null ? _loosePixelModel : _pixelModels.TryGetValue(project, out var kept) ? kept : null;
        // 처음이면 빈 정면(16×16, 깊이 16)
        model ??= new PixelModel(new PixelImage(16, 16), 16);
        string name = practice ? UiStrings.Tutorial_ExampleTitle
            : project is null ? "pixel-3d" : Path.GetFileNameWithoutExtension(project.DisplayName) + "-3d";
        var dlg = new PixelModelDialog(model, practice ? new Color32(255, 150, 64, 255) : _ctx.Primary, _ctx.RecentColors, _colors.Palettes, _colors.PickerMode, ToolKeyText,
            practice ? null : PixelModelDocuments, RunCanvasShortcut, practice ? null : d => ExportPixelModel(d, name), practice ? null : d => AddPixelModelLayer(d, name));
        if (!practice)
        {
            // 색(기본·보조·최근 색)과 팔레트는 그리기 화면과 실시간으로 같이 쓴다. 닫으면 그린 모델을 문서에 남긴다.
            var unlink = LinkColors(dlg.EditorContext, dlg.ColorPanel);
            dlg.Closed += (_, _) =>
            {
                unlink();
                if (project is null) _loosePixelModel = dlg.Model;
                else _pixelModels.AddOrUpdate(project, dlg.Model);
            };
        }
        // '3D로 그리기'는 '3D 모델' 작업 화면으로 넘기고 이 창은 그대로(튜토리얼 연습 예제만 닫음)
        dlg.Host(this, Workspace.PixelModel, r =>
        {
            if (r != DialogResult.OK) return true;
            RenderPixelModel(dlg, name);
            return practice;
        }, docked);
    }

    /// <summary>
    /// 그리기 화면의 캔버스 단축키(사용자가 바꾼 키 포함 — 도구 고르기, 선택 칸 돌리기, 선, 브러시 크게·작게, 기본색↔보조색, 도형 채움, 같은 색 전체 채우기,
    /// 픽셀 퍼펙트, 대칭)를 다른 캔버스의 편집 상태(<paramref name="ctx"/> — 픽셀로 3D)에 적용한다. <paramref name="allowed"/>에 없는 도구는 넘긴다. 처리했으면 true.
    /// </summary>
    private bool RunCanvasShortcut(KeyEventArgs e, EditorContext ctx, Func<ToolKind, bool> allowed)
    {
        var chord = new KeyChord(e.Key, Shortcuts.ChordMods(e.KeyModifiers));
        foreach (var c in _commands)
            if (c.Keys.Contains(chord) && CanvasShortcut(c.Info.Id, ctx, allowed) is { } run)
            {
                run();
                return true;
            }
        return false;
    }

    /// <summary>명령 id가 편집 상태만 바꾸는 캔버스 명령이면 그 일을 <paramref name="ctx"/>에 하는 동작(아니면 null).</summary>
    private static Action? CanvasShortcut(string id, EditorContext ctx, Func<ToolKind, bool> allowed)
    {
        foreach (var d in ToolDefs)
            if (id == $"도구/{d.Id}") return allowed(d.Tool) ? () => ctx.Tool = d.Tool : null;
        return id switch
        {
            $"도구/{SelectCycleName}" => () =>
            {
                // 선택 칸: 선택 도구가 아니면 사각 선택, 이미 선택 도구면 다음 선택 도구
                var group = ToolSlotTools(allowed).FirstOrDefault(s => s.Any(t => t.Tool == ToolKind.Select));
                if (group is null) return;
                int i = group.Select(t => t.Tool).ToList().IndexOf(ctx.Tool);
                ctx.Tool = group[i < 0 ? 0 : (i + 1) % group.Count].Tool;
            },
            "도구/선" when allowed(ToolKind.Shape) => () =>
            {
                ctx.Tool = ToolKind.Shape;
                ctx.ShapeKind = ShapeKind.Line;
            },
            "도구/브러시 크게" => () => ctx.BrushSize++,
            "도구/브러시 작게" => () => ctx.BrushSize--,
            "도구/기본색 ↔ 보조색" => ctx.SwapColors,
            "도구/도형 채움" => () => ctx.ShapeFilled = !ctx.ShapeFilled,
            "도구/채우기: 같은 색 전체" => () => ctx.FillContiguous = !ctx.FillContiguous,
            "도구/픽셀 퍼펙트" => () => ctx.PixelPerfect = !ctx.PixelPerfect,
            "도구/좌우 대칭 그리기" => () => ctx.MirrorX = !ctx.MirrorX,
            "도구/상하 대칭 그리기" => () => ctx.MirrorY = !ctx.MirrorY,
            _ => null,
        };
    }

    /// <summary>
    /// 다른 편집 상태(<paramref name="other"/> — 픽셀로 3D 만들기)와 메인 편집기의 기본·보조색, 최근 색, 팔레트를 실시간으로 맞춘다(어느 쪽에서 바꿔도 다른 쪽에 바로).
    /// 처음에는 메인 쪽 값으로 맞춘다. 팔레트 고침의 실행 취소 기록은 고친 쪽에만 남는다. 돌려준 것을 부르면 끊는다.
    /// </summary>
    private Action LinkColors(EditorContext other, ColorPanel otherPanel)
    {
        bool syncing = false;
        void Sync(Action copy)
        {
            if (syncing) return;
            syncing = true;
            try { copy(); }
            finally { syncing = false; }
        }
        static void CopyColors(EditorContext from, EditorContext to)
        {
            to.Primary = from.Primary;
            to.Secondary = from.Secondary;
        }
        static void CopyRecent(EditorContext from, EditorContext to)
        {
            var colors = from.RecentColors.ToList();
            to.RecentColors.Clear();
            for (int i = colors.Count - 1; i >= 0; i--) to.PushRecentColor(colors[i]);
        }
        EventHandler mainColors = (_, _) => Sync(() => CopyColors(_ctx, other));
        EventHandler otherColors = (_, _) => Sync(() => CopyColors(other, _ctx));
        EventHandler mainRecent = (_, _) => Sync(() => CopyRecent(_ctx, other));
        EventHandler otherRecent = (_, _) => Sync(() => CopyRecent(other, _ctx));
        // 팔레트: 펼침·활성 팔레트는 받는 쪽 것을 지킨다(RestorePalettes). 메인 쪽은 그 알림으로 설정에 저장된다.
        EventHandler mainPalettes = (_, _) => Sync(() => otherPanel.RestorePalettes(_colors.Palettes));
        EventHandler otherPalettes = (_, _) => Sync(() => _colors.RestorePalettes(otherPanel.Palettes));
        Sync(() =>
        {
            CopyColors(_ctx, other);
            CopyRecent(_ctx, other);
        });
        _ctx.ColorsChanged += mainColors;
        other.ColorsChanged += otherColors;
        _ctx.RecentColorsChanged += mainRecent;
        other.RecentColorsChanged += otherRecent;
        _colors.PalettesChanged += mainPalettes;
        otherPanel.PalettesChanged += otherPalettes;
        return () =>
        {
            _ctx.ColorsChanged -= mainColors;
            other.ColorsChanged -= otherColors;
            _ctx.RecentColorsChanged -= mainRecent;
            other.RecentColorsChanged -= otherRecent;
            _colors.PalettesChanged -= mainPalettes;
            otherPanel.PalettesChanged -= otherPalettes;
        };
    }

    /// <summary>
    /// '3D로 그리기': 만든 모델을 '3D 모델' 작업 화면(3D 모델 가져오기 — 탭 안이나 따로 뜬 창, 다른 도구와 같은 규칙)으로 넘기고 그 화면으로 간다.
    /// 만들기 미리보기와 같은 그림으로 시작한다(크기·각도·빛·다듬기·외곽선, 맞춤 범위 = 칸 상자). 이미 열려 있으면 보던 모델 대신 이 모델.
    /// 가져오기를 누르면 <see cref="ImportModel"/>이 그린 프레임을 새 문서 탭으로 연다. 픽셀로 3D 만들기 창은 그대로 둔다.
    /// </summary>
    private void RenderPixelModel(PixelModelDialog dlg, string name)
    {
        var scene = dlg.Model.Build().Scene(name);
        if (WorkspaceTool(Workspace.ModelImport) is ModelImportDialog open)
        {
            open.ShowScene(scene, dlg.Look, dlg.Fit, dlg.Model.Clone());
            open.BringToFront();
            return;
        }
        var import = new ModelImportDialog(null, scene, _browser.CurrentFolder ?? _settings.LastFolder);
        import.ApplyLook(dlg.Look, dlg.Fit);
        import.PixelSource = dlg.Model.Clone();
        import.ShowWorkspaceActions(AddModelImportLayer, AddModelImportPixels);
        import.Host(this, Workspace.ModelImport, r => r != DialogResult.OK || ImportModel(import));
    }

    /// <summary>
    /// '픽셀로 내보내기': 만들기 미리보기 그림 그대로(크기·각도·빛·다듬기·외곽선, 맞춤 범위 = 칸 상자) 한 장을 그려 새 문서 탭으로 열고 그리기 화면으로 간다.
    /// 만들기 창은 그대로 둔다(작업 화면 탭으로 돌아가 이어 고침).
    /// </summary>
    private void ExportPixelModel(PixelModelDialog dlg, string name)
    {
        var anim = ModelFrames.Render(dlg.Model.Build().Scene(name), dlg.Look, new ModelFrameOptions(), fit: dlg.Fit);
        var doc = SpriteProject.FromFrames(anim.Images, anim.DurationsMs, name);
        OpenInNewTab(new OpenDocument(doc, null));
        doc.IsDirty = true;
        ShowWorkspace(Workspace.Draw);
        ShowMessage(UiStrings.FormatPixelModel_Opened(frames: anim.FrameCount, width: anim.Width, height: anim.Height));
    }

    /// <summary>'문서 그림을 정면으로'가 고를 열린 문서 탭들(지금 문서는 지금 프레임, 다른 탭은 그 탭에서 마지막으로 본 프레임).</summary>
    private IReadOnlyList<DocumentFront> PixelModelDocuments()
    {
        var list = new List<DocumentFront>();
        foreach (var tab in _tabs.All)
        {
            if (tab.Doc is not { } doc) continue;
            var project = doc.Project;
            int frame = ReferenceEquals(project, _ctx.Project) ? _ctx.CurrentFrame : tab.View?.Frame ?? 0;
            list.Add(new DocumentFront(TabInfo(tab).Title, () => PixelModelFront(project, Math.Clamp(frame, 0, project.Frames.Count - 1))));
        }
        return list;
    }

    /// <summary>문서 한 프레임의 보이는 그림에서 빈 둘레를 잘라 낸 것(없거나 너무 크면 null과 알림 글).</summary>
    private static (PixelImage? Image, string? Error) PixelModelFront(SpriteProject p, int frame)
    {
        var flat = p.Flatten(frame);
        var bounds = flat.GetOpaqueBounds();
        if (bounds.Width <= 0 || bounds.Height <= 0) return (null, UiStrings.PixelModel_DocumentEmpty);
        if (bounds.Width > PixelModel.MaxSize || bounds.Height > PixelModel.MaxSize)
            return (null, UiStrings.FormatPixelModel_DocumentTooLarge(max: PixelModel.MaxSize, width: bounds.Width, height: bounds.Height));
        return (flat.Crop(bounds), null);
    }
}
