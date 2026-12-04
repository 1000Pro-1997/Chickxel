using System.Numerics;
using Chickxel.App.Localization;
using Chickxel.Core.Scene3D;

namespace Chickxel.App;

// 도구 설정의 3D 오브젝트 묶음: 3D 오브젝트 레이어를 고르면 픽셀 도구 묶음 대신 보인다 — 맨 위 '적용할 프레임'(고칠 때 바꿀 프레임), 지금 프레임의 위치·회전·크기 X·Y·Z
// (숫자로 고치면 고친 값만 적용할 프레임마다 넣고 바로 다시 그림), 회전·크기 중심(모든 프레임에 같음), 변형 초기화·앞 프레임 값 가져오기, 모델·그리기 설정을 고치는 '3D 설정…'.
public sealed partial class ToolOptionsPanel
{
    private GroupBox _modelBox = null!;
    private NumericUpDown _modelPosX = null!, _modelPosY = null!, _modelPosZ = null!, _modelRotX = null!, _modelRotY = null!, _modelRotZ = null!;
    private NumericUpDown _modelScaleX = null!, _modelScaleY = null!, _modelScaleZ = null!, _modelPivotX = null!, _modelPivotY = null!, _modelPivotZ = null!;
    private Button _modelCopyPrevious = null!;
    private ComboBox _modelScope = null!, _modelLight = null!;
    /// <summary>숫자 칸에 보인 변형(반올림한 값) — 고친 칸만 골라 적용할 프레임에 넣으려고.</summary>
    private ModelTransform _modelShown = ModelTransform.Identity;

    /// <summary>'3D 설정…': 현재 3D 오브젝트 레이어의 모델·그리기 설정 창을 열어 달라는 요청.</summary>
    public event Action? ModelSettingsRequested;

    private GroupBox BuildModelOptions()
    {
        NumericUpDown Position() => Ui.Num(-10000, 10000, 0, 0, decimals: 2, increment: 0.1m);
        NumericUpDown Angle() => Ui.Num(-180, 180, 0, 0, decimals: 1, increment: 15).Unit("°");
        NumericUpDown Scale() => Ui.Num((decimal)(ModelTransform.MinScale * 100), (decimal)(ModelTransform.MaxScale * 100), 100, 0, increment: 10).Unit("%");
        _modelPosX = Position();
        _modelPosY = Position();
        _modelPosZ = Position();
        _modelRotX = Angle();
        _modelRotY = Angle();
        _modelRotZ = Angle();
        _modelScaleX = Scale();
        _modelScaleY = Scale();
        _modelScaleZ = Scale();
        _modelPivotX = Position();
        _modelPivotY = Position();
        _modelPivotZ = Position();
        foreach (var n in TransformNumbers())
            n.ValueChanged += (_, _) => { if (!_updating) ApplyModelNumbers(); };
        foreach (var n in new[] { _modelPivotX, _modelPivotY, _modelPivotZ })
            n.ValueChanged += (_, _) => { if (!_updating) ApplyModelPivot(); };
        var reset = Ui.Button(VectorIcon.Undo2, UiStrings.Model3D_ResetTransform, (_, _) => _ctx.EditModelTransforms((_, _) => ModelTransform.Identity))
            .Tip(UiStrings.Model3D_ResetTransformTip);
        reset.Focusable = false;
        _modelCopyPrevious = Ui.Button(UiStrings.Model3D_CopyPrevious, (_, _) => CopyPreviousModelTransform()).Tip(UiStrings.Model3D_CopyPreviousTip);
        _modelCopyPrevious.Focusable = false;
        var settings = Ui.Button(VectorIcon.Cube, UiStrings.Model3D_Settings, (_, _) => ModelSettingsRequested?.Invoke()).Tip(UiStrings.Model3D_SettingsTip);
        settings.Focusable = false;
        // 이름 | 고르는 칸 한 줄(묶음 폭에 맞춰 늘어남)
        static Grid LabeledRow(string label, string tip, ComboBox combo, Thickness margin)
        {
            combo.Width = double.NaN;
            combo.HorizontalAlignment = HorizontalAlignment.Stretch;
            combo.Tip(tip);
            var name = Ui.Label(label).Tip(tip);
            name.VerticalAlignment = VerticalAlignment.Center;
            name.Margin = new Thickness(0, 0, 4, 0);
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Margin = margin };
            Grid.SetColumn(combo, 1);
            row.Children.Add(name);
            row.Children.Add(combo);
            return row;
        }
        // 적용할 프레임(지금 프레임만 · 모든 프레임 · 여기부터 끝까지 · 처음부터 여기까지 — ModelFrameScope 차례)
        _modelScope = Ui.Combo(0, UiStrings.Model3D_ScopeCurrent, UiStrings.Model3D_ScopeAll, UiStrings.Model3D_ScopeFromHere, UiStrings.Model3D_ScopeUpToHere);
        _modelScope.SelectedIndex = (int)_ctx.ModelScope;
        _modelScope.SelectionChanged += (_, _) => { if (_modelScope.SelectedIndex >= 0) _ctx.ModelScope = (ModelFrameScope)_modelScope.SelectedIndex; };
        var scope = LabeledRow(UiStrings.Model3D_Scope, UiStrings.Model3D_ScopeTip, _modelScope, new Thickness(0, 0, 0, 4));
        // 빛 쓰는 방식(이 레이어 빛 · 문서 공통 빛 · 빛 없음 — ModelLightMode 차례)
        _modelLight = Ui.Combo(0, UiStrings.Model3D_LightOwn, UiStrings.Model3D_LightGlobal, UiStrings.Model3D_LightNone);
        _modelLight.SelectionChanged += (_, _) =>
        {
            if (!_updating && _modelLight.SelectedIndex >= 0) _ctx.SetCurrentModelLightMode((ModelLightMode)_modelLight.SelectedIndex);
        };
        var light = LabeledRow(UiStrings.Model3D_LightMode, UiStrings.Model3D_LightModeTip, _modelLight, new Thickness(0, 4, 0, 0));

        // 이름 | X 칸 | Y 칸 | Z 칸 — 숫자 칸은 묶음 폭을 셋이 나눠 가져 패널 밖으로 넘치지 않게
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*,Auto,*,Auto,*"), RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto") };
        void Line(int row, string label, NumericUpDown x, NumericUpDown y, NumericUpDown z, string? tip = null)
        {
            var l = Ui.Label(label);
            l.VerticalAlignment = VerticalAlignment.Center;
            l.Margin = new Thickness(0, 0, 4, 0);
            if (tip is not null) l.Tip(tip);
            Grid.SetRow(l, row);
            grid.Children.Add(l);
            int column = 1;
            foreach (var (name, n) in new[] { ("X", x), ("Y", y), ("Z", z) })
            {
                var axis = Ui.Label(name);
                axis.VerticalAlignment = VerticalAlignment.Center;
                axis.Margin = new Thickness(column == 1 ? 0 : 2, 0, 0, 0);
                n.Width = double.NaN;
                n.MinWidth = 0;
                n.HorizontalAlignment = HorizontalAlignment.Stretch;
                n.Margin = new Thickness(2, 2, 0, 2);
                if (tip is not null) n.Tip(tip);
                Grid.SetRow(axis, row);
                Grid.SetColumn(axis, column);
                Grid.SetRow(n, row);
                Grid.SetColumn(n, column + 1);
                grid.Children.Add(axis);
                grid.Children.Add(n);
                column += 2;
            }
        }
        Line(0, UiStrings.Model3D_Position, _modelPosX, _modelPosY, _modelPosZ);
        Line(1, UiStrings.Model3D_Rotation, _modelRotX, _modelRotY, _modelRotZ);
        Line(2, UiStrings.Model3D_Scale, _modelScaleX, _modelScaleY, _modelScaleZ);
        Line(3, UiStrings.Model3D_Pivot, _modelPivotX, _modelPivotY, _modelPivotZ, UiStrings.Model3D_PivotTip);
        _modelBox = InfoGroup(UiStrings.Model3D_OptionsTitle, UiStrings.Model3D_OptionsInfo, Ui.Stack(scope, grid, light, Ui.Row(reset, _modelCopyPrevious), settings));
        _ctx.ProjectChanged += (_, _) => { if (_modelBox.IsVisible) RefreshModel(); };
        return _modelBox;
    }

    /// <summary>지금 프레임 변형 숫자 칸(위치·회전·크기).</summary>
    private NumericUpDown[] TransformNumbers()
        => [_modelPosX, _modelPosY, _modelPosZ, _modelRotX, _modelRotY, _modelRotZ, _modelScaleX, _modelScaleY, _modelScaleZ];

    /// <summary>3D 도구 이름(제목).</summary>
    internal static string ModelToolName(ModelTool tool) => tool switch
    {
        ModelTool.Move => UiStrings.Model3D_ToolMove,
        ModelTool.Rotate => UiStrings.Model3D_ToolRotate,
        ModelTool.Scale => UiStrings.Model3D_ToolScale,
        _ => UiStrings.Model3D_ToolPivot,
    };

    /// <summary>3D 도구 쓰는 법(한두 문장).</summary>
    internal static string ModelToolHint(ModelTool tool) => tool switch
    {
        ModelTool.Move => UiStrings.Model3D_ToolMoveHint,
        ModelTool.Rotate => UiStrings.Model3D_ToolRotateHint,
        ModelTool.Scale => UiStrings.Model3D_ToolScaleHint,
        _ => UiStrings.Model3D_ToolPivotHint,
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
            _modelScaleX.Value = Clamp(_modelScaleX, t.Scale.X * 100);
            _modelScaleY.Value = Clamp(_modelScaleY, t.Scale.Y * 100);
            _modelScaleZ.Value = Clamp(_modelScaleZ, t.Scale.Z * 100);
            var pivot = _ctx.CurrentModelLayer?.Model?.Pivot ?? Vector3.Zero;
            _modelPivotX.Value = Clamp(_modelPivotX, pivot.X);
            _modelPivotY.Value = Clamp(_modelPivotY, pivot.Y);
            _modelPivotZ.Value = Clamp(_modelPivotZ, pivot.Z);
            _modelShown = FromNumbers();
            bool locked = _ctx.Project is { } p && p.IsLayerLocked(_ctx.CurrentLayer);
            foreach (var n in TransformNumbers().Concat([_modelPivotX, _modelPivotY, _modelPivotZ])) n.IsEnabled = !locked;
            _modelCopyPrevious.IsEnabled = !locked && _ctx.CurrentFrame > 0;
            _modelScope.SelectedIndex = (int)_ctx.ModelScope;
            _modelLight.SelectedIndex = (int)(_ctx.CurrentModelLayer?.Model?.Render.LightMode ?? ModelLightMode.Own);
            _modelLight.IsEnabled = !locked;
        }
        finally
        {
            _updating = was;
        }

        static decimal Clamp(NumericUpDown n, float v) => Math.Clamp((decimal)Math.Round(v, 2), n.Minimum, n.Maximum);
    }

    /// <summary>숫자 칸의 변형(위치·회전·크기 %).</summary>
    private ModelTransform FromNumbers()
    {
        static float F(NumericUpDown n) => (float)n.NumValue();
        return new ModelTransform(new Vector3(F(_modelPosX), F(_modelPosY), F(_modelPosZ)), new Vector3(F(_modelRotX), F(_modelRotY), F(_modelRotZ)),
            new Vector3(F(_modelScaleX), F(_modelScaleY), F(_modelScaleZ)) / 100);
    }

    /// <summary>고친 숫자 칸만(보이던 값과 다른 칸) 적용할 프레임마다 그 값으로 넣는다 — 다른 칸은 프레임마다 제 값 그대로.</summary>
    private void ApplyModelNumbers()
    {
        var (was, now) = (_modelShown, FromNumbers());
        _modelShown = now;
        static Vector3 Pick(Vector3 mine, Vector3 was, Vector3 now)
            => new(now.X != was.X ? now.X : mine.X, now.Y != was.Y ? now.Y : mine.Y, now.Z != was.Z ? now.Z : mine.Z);
        _ctx.EditModelTransforms((_, t) => new ModelTransform(Pick(t.Position, was.Position, now.Position), Pick(t.Rotation, was.Rotation, now.Rotation),
            Pick(t.Scale, was.Scale, now.Scale)));
    }

    private void ApplyModelPivot()
    {
        static float F(NumericUpDown n) => (float)n.NumValue();
        _ctx.SetCurrentModelPivot(new Vector3(F(_modelPivotX), F(_modelPivotY), F(_modelPivotZ)));
    }

    /// <summary>앞 프레임의 변형을 적용할 프레임에 넣는다(프레임 사이를 채우지 않으므로 이어서 움직일 때 쓴다).</summary>
    private void CopyPreviousModelTransform()
    {
        if (_ctx.Project is not { } p || _ctx.CurrentModelLayer is not { } layer || _ctx.CurrentFrame <= 0) return;
        var previous = p.GetModelTransform(layer, _ctx.CurrentFrame - 1);
        _ctx.EditModelTransforms((_, _) => previous);
    }
}
