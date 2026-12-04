using Chickxel.App.Localization;
using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;

namespace Chickxel.App;

public sealed partial class MainForm
{
    private const string TutorialPixelModelOpenStep = "pixelmodel.open";
    private const string PixelModelCommand = "3D/픽셀로 3D 만들기…";

    /// <summary>튜토리얼이 보는 도구: 떠 있는 창(모달·따로 뜬 창), 없으면 지금 보고 있는 작업 화면 탭의 도구.</summary>
    private T? VisibleTutorialWindow<T>() where T : DialogBase
        => OwnedWindows.OfType<T>().FirstOrDefault(w => w.IsVisible) ?? _slots.Values.Select(s => s.Tool).OfType<T>().FirstOrDefault(t => t.IsOnScreen);

    /// <summary>튜토리얼 예제 도구를 닫는다(작업 화면 탭 안이면 탭도).</summary>
    private static void CloseTutorialWindow(DialogBase? tool)
    {
        if (tool is null) return;
        if (tool.IsHosted) tool.CloseHosted();
        else tool.Close();
    }

    private List<TutorialStep> PixelModelTutorial()
    {
        PixelModelDialog? D() => VisibleTutorialWindow<PixelModelDialog>();
        PixelModelDialog? editor = null;
        ModelImportDialog? import = null;
        ModelImportDialog? I()
        {
            var visible = VisibleTutorialWindow<ModelImportDialog>();
            if (visible is not null) import = visible;
            return visible;
        }
        Control Focus(Func<PixelModelDialog, Control> target) => D() is { } d ? target(d) : I()?.TutorialImport ?? _canvas;
        bool HasSphere(PixelModelDialog d) => d.Model.Primitives.Count > 0;
        string EditShapeHint() => UiStrings.FormatTutorial_Pm_EditShape(edit: UiStrings.PixelModel_ShapeEdit);
        PixelModelPrimitive? sphereBefore = null;
        PixelImage? frontBefore = null;
        int depthBefore = 0;
        var original = _ctx.Project;

        return
        [
            new()
            {
                Id = TutorialPixelModelOpenStep,
                Text = () => UiStrings.FormatTutorial_Pm_Open(tab: UiStrings.Workspace_PixelModel),
                // 위 막대의 '픽셀로 3D' 탭(메뉴 3D > 픽셀로 3D 만들기…와 같음)
                Target = () => (Control?)D()?.TutorialPreview ?? I()?.TutorialImport ?? WorkspaceTabOf(Workspace.PixelModel),
                Done = () => D() is not null,
                Required = true,
                AutoAdvance = true,
            },
            new()
            {
                Id = "pixelmodel.circle",
                Enter = () => D()?.TutorialUseFilledEllipse(),
                Text = () => UiStrings.FormatTutorial_Pm_Circle(tool: UiStrings.Shape_Ellipse),
                Target = () => Focus(d => d.TutorialCanvas),
                Done = () => D()?.TutorialFront.GetOpaqueBounds().Width > 0,
                Required = true,
                AutoAdvance = true,
            },
            new()
            {
                Id = "pixelmodel.depth",
                Enter = () => depthBefore = D()?.Model.Depth ?? 0,
                Text = () => UiStrings.FormatTutorial_Pm_Depth(depth: UiStrings.PixelModel_Depth),
                Target = () => Focus(d => d.TutorialDepth),
                KeepClear = () => D() is { } d ? (d.TutorialPreview, new Rect(d.TutorialPreview.Bounds.Size)) : null,
                Done = () => D() is { } d && d.Model.Depth != depthBefore,
                Required = true,
            },
            new()
            {
                Id = "pixelmodel.sphere",
                Text = () => UiStrings.FormatTutorial_Pm_Sphere(tool: UiStrings.PixelModel_Shape3D, sphere: UiStrings.PixelModel_KindSphere),
                Target = () => Focus(d => d.TutorialShapeToolOn || HasSphere(d) ? d.TutorialCanvas : d.TutorialShapeTool),
                Done = () => D() is { } d && HasSphere(d),
                Required = true,
                AutoAdvance = true,
            },
            new()
            {
                Id = "pixelmodel.move",
                Enter = () => sphereBefore = D()?.Model.Primitives.FirstOrDefault(),
                Clips = [new("pixelmodel-move")],
                Text = () => D()?.TutorialMovingShape == true ? UiStrings.Tutorial_Pm_Move : EditShapeHint(),
                Target = () => Focus(d => d.TutorialMovingShape ? d.TutorialCanvas : d.TutorialShapeList),
                Done = () => D()?.Model.Primitives.FirstOrDefault() is { } after && sphereBefore is { } before
                    && (after.X != before.X || after.Y != before.Y || after.Z != before.Z),
                Required = true,
            },
            new()
            {
                Id = "pixelmodel.position",
                Text = () => D()?.TutorialMovingShape == true
                    ? UiStrings.FormatTutorial_Pm_Position(group: UiStrings.PixelModel_ShapePlace)
                    : EditShapeHint(),
                // 다른 면에서 '이전'으로 돌아온 경우에는 연필 단추로 편집을 다시 연다.
                Target = () => Focus(d => d.TutorialMovingShape ? d.TutorialShapePosition : d.TutorialShapeList),
            },
            new()
            {
                Id = "pixelmodel.face",
                Enter = () => D()?.TutorialFinishMovingShape(),
                Text = () => UiStrings.FormatTutorial_Pm_Face(pencil: MainStrings.Tool_Pencil_Name, eraser: MainStrings.Tool_Eraser_Name),
                Target = () => Focus(d => d.TutorialOnSide ? d.TutorialCanvas : d.TutorialViews),
                PassThrough = true,
                Done = () => D()?.TutorialOnSide == true,
                Required = true,
            },
            new()
            {
                Id = "pixelmodel.drawing",
                Enter = () =>
                {
                    D()?.TutorialUsePencil();
                    frontBefore = D()?.TutorialFront.Clone();
                },
                Clips = [new("pixelmodel-slope")],
                Text = () => UiStrings.FormatTutorial_Pm_Drawing(drawing: UiStrings.PixelModel_ShapeNone, front: UiStrings.PixelModel_Front,
                    pencil: MainStrings.Tool_Pencil_Name, shape: MainStrings.Tool_Shape_Name, line: UiStrings.Shape_Line),
                Target = () => Focus(d => d.TutorialShapeSelected ? d.TutorialShapeList : d.TutorialOnFront ? d.TutorialCanvas : d.TutorialViews),
                KeepClear = () => D()?.TutorialShapeOptions is { } panel ? (panel, new Rect(panel.Bounds.Size)) : null,
                PassThrough = true,
                Done = () => D() is { TutorialShapeSelected: false, TutorialOnFront: true } d
                    && frontBefore is not null && !d.TutorialFront.ContentEquals(frontBefore),
                Required = true,
            },
            new()
            {
                // 둘러보기: 미리보기 아래 '3D 원본'과 왼쪽 아래 빛 묶음(빛 방식)
                Id = "pixelmodel.look",
                Text = () => UiStrings.FormatTutorial_Pm_Look(smooth: UiStrings.PixelModel_SmoothView, light: UiStrings.Model_GroupLight),
                Target = () => Focus(d => d.TutorialSmoothView),
                PassThrough = true,
            },
            new()
            {
                Id = "pixelmodel.render",
                Enter = () => editor = D(),
                Text = () => UiStrings.FormatTutorial_Pm_Render(button: D()?.TutorialRenderText ?? UiStrings.PixelModel_Render),
                Target = () => Focus(d => d.TutorialRender),
                Done = () => editor is { DialogResult: DialogResult.OK },
                Required = true,
                AutoAdvance = true,
            },
            new()
            {
                Id = "pixelmodel.import",
                Text = () => UiStrings.FormatTutorial_Md_Import(button: I()?.TutorialImportText ?? UiStrings.Model_Import),
                Target = () => I()?.TutorialImport ?? _canvas,
                Done = () => import is { IsVisible: false, DialogResult: DialogResult.OK },
                Required = true,
                AutoAdvance = true,
            },
            new()
            {
                Id = "pixelmodel.done",
                Text = () => ReferenceEquals(_ctx.Project, original) ? UiStrings.Tutorial_Pm_RenderCanceled : UiStrings.Tutorial_Pm_Done,
                Target = () => _canvas,
            },
        ];
    }
}
