using System.Numerics;
using Chickxel.App.Localization;
using Chickxel.Core.Scene3D;

namespace Chickxel.App;

// 도구 설정의 3D 오브젝트 묶음: 3D 오브젝트 레이어를 고르면 픽셀 도구 묶음 대신 보인다 — 지금 프레임의 위치·회전·크기(숫자로 고치면 바로 다시 그림),
// 변형 초기화·앞 프레임 값 가져오기, 모델·그리기 설정을 고치는 '3D 설정…'.
public sealed partial class ToolOptionsPanel
{
    private GroupBox _modelBox = null!;
    private NumericUpDown _modelPosX = null!, _modelPosY = null!, _modelPosZ = null!, _modelRotX = null!, _modelRotY = null!, _modelRotZ = null!, _modelScale = null!;
    private Button _modelCopyPrevious = null!;

    /// <summary>'3D 설정…': 현재 3D 오브젝트 레이어의 모델·그리기 설정 창을 열어 달라는 요청.</summary>
    public event Action? ModelSettingsRequested;

    private GroupBox BuildModelOptions()
    {
        NumericUpDown Position() => Ui.Num(-10000, 10000, 0, 62, decimals: 2, increment: 0.1m);
        NumericUpDown Angle() => Ui.Num(-180, 180, 0, 58, decimals: 1, increment: 15).Unit("°");
        _modelPosX = Position();
        _modelPosY = Position();
        _modelPosZ = Position();
        _modelRotX = Angle();
        _modelRotY = Angle();
        _modelRotZ = Angle();
        _modelScale = Ui.Num((decimal)(ModelTransform.MinScale * 100), (decimal)(ModelTransform.MaxScale * 100), 100, 62, increment: 10).Unit("%");
        foreach (var n in new[] { _modelPosX, _modelPosY, _modelPosZ, _modelRotX, _modelRotY, _modelRotZ, _modelScale })
            n.ValueChanged += (_, _) => { if (!_updating) ApplyModelNumbers(); };
        var reset = Ui.Button(VectorIcon.Undo2, UiStrings.Model3D_ResetTransform, (_, _) => _ctx.SetCurrentModelTransform(ModelTransform.Identity))
            .Tip(UiStrings.Model3D_ResetTransformTip);
        reset.Focusable = false;
        _modelCopyPrevious = Ui.Button(UiStrings.Model3D_CopyPrevious, (_, _) => CopyPreviousModelTransform()).Tip(UiStrings.Model3D_CopyPreviousTip);
        _modelCopyPrevious.Focusable = false;
        var settings = Ui.Button(VectorIcon.Cube, UiStrings.Model3D_Settings, (_, _) => ModelSettingsRequested?.Invoke()).Tip(UiStrings.Model3D_SettingsTip);
        settings.Focusable = false;

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto,Auto") };
        void Line(int row, string label, Control content)
        {
            var l = Ui.Label(label);
            l.VerticalAlignment = VerticalAlignment.Center;
            l.Margin = new Thickness(0, 0, 6, 0);
            Grid.SetRow(l, row);
            Grid.SetRow(content, row);
            Grid.SetColumn(content, 1);
            grid.Children.Add(l);
            grid.Children.Add(content);
        }
        Line(0, UiStrings.Model3D_Position, Ui.Row(Ui.Label("X"), _modelPosX, Ui.Label("Y"), _modelPosY, Ui.Label("Z"), _modelPosZ));
        Line(1, UiStrings.Model3D_Rotation, Ui.Row(Ui.Label("X"), _modelRotX, Ui.Label("Y"), _modelRotY, Ui.Label("Z"), _modelRotZ));
        Line(2, UiStrings.Model3D_Scale, _modelScale);
        _modelBox = InfoGroup(UiStrings.Model3D_OptionsTitle, UiStrings.Model3D_OptionsInfo, Ui.Stack(grid, Ui.Row(reset, _modelCopyPrevious), settings));
        _ctx.ProjectChanged += (_, _) => { if (_modelBox.IsVisible) RefreshModel(); };
        return _modelBox;
    }

    /// <summary>3D 도구 이름(제목).</summary>
    internal static string ModelToolName(ModelTool tool) => tool switch
    {
        ModelTool.Move => UiStrings.Model3D_ToolMove,
        ModelTool.Rotate => UiStrings.Model3D_ToolRotate,
        _ => UiStrings.Model3D_ToolScale,
    };

    /// <summary>3D 도구 쓰는 법(한두 문장).</summary>
    internal static string ModelToolHint(ModelTool tool) => tool switch
    {
        ModelTool.Move => UiStrings.Model3D_ToolMoveHint,
        ModelTool.Rotate => UiStrings.Model3D_ToolRotateHint,
        _ => UiStrings.Model3D_ToolScaleHint,
    };

    /// <summary>3D 오브젝트 레이어 화면이면 3D 묶음만 보이고 true.</summary>
    private bool RefreshModelMode()
    {
        bool model = _ctx.IsModelSelected && !_ctx.IsTransforming && !_ctx.IsCanvasResizing;
        _modelBox.IsVisible = model;
        if (!model) return false;
        foreach (var box in new Control[] { _shapeBox, _brushBox, _pencilGradientBox, _shapePenBox, _curvePenBox, _fillBox, _gradientBox, _pickerBox, _dodgeBox, _eraserBox,
                     _ditherBox, _textBox, _optionsBox, _mirrorBox, _frameRangeBox, _layerRangeBox, _pivotBox, _sliceBox, _hint })
            box.IsVisible = false;
        _title.Text = string.Format(System.Globalization.CultureInfo.CurrentCulture, UiStrings.S_ToolOptionsPanel_Refresh_2AA5BFEE57, ModelToolName(_ctx.ModelTool));
        RefreshModel();
        return true;
    }

    /// <summary>숫자 칸을 지금 프레임 변형으로 맞춘다.</summary>
    private void RefreshModel()
    {
        var t = _ctx.CurrentModelTransform;
        bool was = _updating;
        _updating = true;
        try
        {
            _modelPosX.Value = Clamp(_modelPosX, t.Position.X);
            _modelPosY.Value = Clamp(_modelPosY, t.Position.Y);
            _modelPosZ.Value = Clamp(_modelPosZ, t.Position.Z);
            _modelRotX.Value = Clamp(_modelRotX, t.Rotation.X);
            _modelRotY.Value = Clamp(_modelRotY, t.Rotation.Y);
            _modelRotZ.Value = Clamp(_modelRotZ, t.Rotation.Z);
            _modelScale.Value = Clamp(_modelScale, t.Scale * 100);
            bool locked = _ctx.Project is { } p && p.IsLayerLocked(_ctx.CurrentLayer);
            foreach (var n in new[] { _modelPosX, _modelPosY, _modelPosZ, _modelRotX, _modelRotY, _modelRotZ, _modelScale }) n.IsEnabled = !locked;
            _modelCopyPrevious.IsEnabled = !locked && _ctx.CurrentFrame > 0;
        }
        finally
        {
            _updating = was;
        }

        static decimal Clamp(NumericUpDown n, float v) => Math.Clamp((decimal)Math.Round(v, 2), n.Minimum, n.Maximum);
    }

    private void ApplyModelNumbers()
    {
        static float F(NumericUpDown n) => (float)n.NumValue();
        var t = new ModelTransform(new Vector3(F(_modelPosX), F(_modelPosY), F(_modelPosZ)), new Vector3(F(_modelRotX), F(_modelRotY), F(_modelRotZ)), F(_modelScale) / 100);
        _ctx.SetCurrentModelTransform(t);
    }

    /// <summary>앞 프레임의 변형을 지금 프레임에 넣는다(프레임 사이를 채우지 않으므로 이어서 움직일 때 쓴다).</summary>
    private void CopyPreviousModelTransform()
    {
        if (_ctx.Project is not { } p || _ctx.CurrentModelLayer is not { } layer || _ctx.CurrentFrame <= 0) return;
        _ctx.SetCurrentModelTransform(p.GetModelTransform(layer, _ctx.CurrentFrame - 1));
    }
}
