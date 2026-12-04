using Chickxel.Core.Edit;
using Chickxel.Core.Model;

namespace Chickxel.App;

public sealed partial class PixelModelDialog
{
    internal Control TutorialCanvas => _canvas;
    internal Control TutorialPreview => _preview;
    internal Control TutorialDepth => _depth;
    internal Control TutorialViews => _net.IsVisible ? _net : _list;
    internal Control TutorialShapeTool => _shapeTool;
    internal Control TutorialShapeList => _shapeFootList;
    internal Control TutorialShapePosition => _shapePlace;
    internal Control? TutorialShapeOptions => _ctx.Tool == ToolKind.Shape ? _toolOptionsHost : null;
    internal Control TutorialRender => OkButton;
    internal string TutorialRenderText => OkButton.Content as string ?? Localization.UiStrings.PixelModel_Render;
    internal Control TutorialSmoothView => _smoothView;

    internal PixelImage TutorialFront => _committed.Front;
    internal bool TutorialOnFront => SelectedFace is null;
    internal bool TutorialOnSide => SelectedFace is not null && HasShapeView;
    internal bool TutorialShapeToolOn => ShapeToolOn;
    internal bool TutorialMovingShape => _movingShape >= 0;
    internal bool TutorialShapeSelected => _selectedShape >= 0;

    internal void TutorialUseFilledEllipse()
    {
        _ctx.ShapeKind = ShapeKind.Ellipse;
        _ctx.ShapeFilled = true;
        _ctx.Tool = ToolKind.Shape;
    }

    internal void TutorialFinishMovingShape() => StopMoveShape();
    internal void TutorialUsePencil() => _ctx.Tool = ToolKind.Pencil;
}
