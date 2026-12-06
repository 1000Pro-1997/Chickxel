using Chickxel.App.Localization;
using Chickxel.Core.Edit;
using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;

namespace Chickxel.App;

// 3D 도형 도구(베타): 정면 캔버스에서 끌어 고른 상자에 구·원기둥 같은 3D 도형을 더한다(PixelModel.Primitives — 캔버스 그림과 따로 쌓임).
// 켜면 도구 막대의 다른 도구 대신 캔버스 끌기가 사각형 고르기가 되고, 도구 설정 자리에 도형 설정(모양 · 도형 목록 · 자리·크기)이 보인다.
public sealed partial class PixelModelDialog
{
    /// <summary>방향 콤보 순서 = <see cref="PixelModelDirection"/> 값 순서.</summary>
    private static string[] DirectionNames =>
        [UiStrings.PixelModel_FaceTop, UiStrings.PixelModel_FaceBottom, UiStrings.PixelModel_FaceLeft, UiStrings.PixelModel_FaceRight, UiStrings.PixelModel_Front, UiStrings.PixelModel_FaceBack];

    /// <summary>모양 단추(순서 = <see cref="PixelModelPrimitiveKind"/> 값 순서): 아이콘, 이름.</summary>
    private static (VectorIcon Icon, string Name)[] KindDefs =>
    [
        (VectorIcon.Cube, UiStrings.PixelModel_KindBox), (VectorIcon.Sphere, UiStrings.PixelModel_KindSphere),
        (VectorIcon.Hemisphere, UiStrings.PixelModel_KindHemisphere), (VectorIcon.Cylinder, UiStrings.PixelModel_KindCylinder),
        (VectorIcon.Cone, UiStrings.PixelModel_KindCone), (VectorIcon.Pyramid, UiStrings.PixelModel_KindPyramid),
        (VectorIcon.Torus, UiStrings.PixelModel_KindTorus), (VectorIcon.Prism, UiStrings.PixelModel_KindPrism),
        (VectorIcon.Polyhedron, UiStrings.PixelModel_KindPolyhedron), (VectorIcon.Capsule, UiStrings.PixelModel_KindCapsule),
        (VectorIcon.Pipe, UiStrings.PixelModel_KindPipe),
    ];

    /// <summary>정다면체 콤보 순서 = <see cref="PixelModelPrimitive.SolidFaceCounts"/> 순서.</summary>
    private static string[] SolidNames =>
    [
        UiStrings.PixelModel_SolidTetrahedron, UiStrings.PixelModel_SolidOctahedron, UiStrings.PixelModel_SolidDodecahedron, UiStrings.PixelModel_SolidIcosahedron,
    ];

    private ToggleButton _shapeTool = null!;
    private Control _shapePanel = null!;
    private ComboBox _shapeDirection = null!, _shapeSolid = null!;
    /// <summary>모양·방향 미리보기(방향 칸 옆).</summary>
    private readonly ShapeDirectionPreview _shapePreview = new();
    /// <summary>모양 칸에서 고른 모양(단추 하나가 켜짐).</summary>
    private PixelModelPrimitiveKind _shapeKind = PixelModelPrimitiveKind.Sphere;
    private Button[] _shapeKindButtons = [];
    private NumericUpDown _shapeTop = null!, _shapeTube = null!, _shapeSides = null!, _shapeRound = null!, _shapeX = null!, _shapeY = null!, _shapeZ = null!, _shapeThickness = null!;
    private SizeField _shapeSize = null!;
    private ListBox _shapeList = null!;
    private TextBlock _shapeEmpty = null!;
    private Button _shapeDelete = null!, _shapeRecolor = null!;
    private GroupBox _shapeLook = null!, _shapePlace = null!;
    private ScrollViewer _shapeSettingsScroll = null!;
    /// <summary>도형 목록에서 고른 도형(없으면 −1). 모양 칸을 바꾸면 이 도형을 고치고, 새로 끌어 만드는 도형도 모양 칸 값을 쓴다.</summary>
    private int _selectedShape = -1;
    /// <summary>고른 도형 값을 칸에 옮기는 중(칸 바뀜 알림을 도형에 되쓰지 않음).</summary>
    private bool _shapeSyncing;

    private bool ShapeToolOn => _shapeTool.IsChecked == true;

    /// <summary>도구 막대 아래 3D 도형 단추와 도구 설정 자리에 들어갈 도형 설정을 만든다.</summary>
    private (ToggleButton Button, Control Panel) BuildShapeTool()
    {
        _shapeFoot = BuildShapeFoot();
        _shapeTool = new ToggleButton
        {
            Content = new IconView(VectorIcon.Cube) { Width = ToolIconSize, Height = ToolIconSize },
            Padding = new Thickness(2),
            Margin = new Thickness(1),
            MinWidth = 0,
            MinHeight = 0,
            HorizontalAlignment = HorizontalAlignment.Center,
            Focusable = false,
        }.Tip(UiStrings.PixelModel_Shape3DTip);
        _shapeTool.IsCheckedChanged += (_, _) => ApplyShapeTool();

        var kindRow = new WrapPanel { Orientation = Orientation.Horizontal };
        _shapeKindButtons = new Button[KindDefs.Length];
        for (int i = 0; i < KindDefs.Length; i++)
        {
            var kind = (PixelModelPrimitiveKind)i;
            var b = Ui.Button("", (_, _) => SetShapeKind(kind), 30);
            b.Height = 26;
            b.Padding = new Thickness(0);
            b.Margin = new Thickness(1);
            b.Focusable = false;
            b.HorizontalContentAlignment = HorizontalAlignment.Center;
            b.VerticalContentAlignment = VerticalAlignment.Center;
            b.Content = Ui.Icon(KindDefs[i].Icon, 16);
            b.Tip(KindDefs[i].Name);
            _shapeKindButtons[i] = b;
            kindRow.Children.Add(b);
        }
        ShowShapeKind();
        _shapeDirection = Ui.Combo(130, DirectionNames).Tip(UiStrings.PixelModel_ShapeDirectionTip);
        _shapeDirection.SelectedIndex = (int)PixelModelDirection.Up;
        _shapeTop = Ui.Num(0, 100, 0, 60, increment: 10).Presets(0, 25, 50, 75).Unit("%").Tip(UiStrings.PixelModel_ShapeTopTip);
        _shapeTube = Ui.Num(10, 100, 40, 60, increment: 10).Presets(20, 30, 40, 60, 80).Unit("%").Tip(UiStrings.PixelModel_ShapeTubeTip);
        _shapeSides = Ui.Num(PixelModelPrimitive.MinSides, PixelModelPrimitive.MaxSides, 4, 60).Presets(3, 4, 5, 6, 8).Tip(UiStrings.PixelModel_ShapeSidesTip);
        _shapeRound = Ui.Num(0, 100, 0, 60, increment: 10).Presets(0, 25, 50, 100).Unit("%").Tip(UiStrings.PixelModel_ShapeRoundTip);
        _shapeSolid = Ui.Combo(130, SolidNames).Tip(UiStrings.PixelModel_ShapeSolidTip);
        _shapeSolid.SelectedIndex = Array.IndexOf(PixelModelPrimitive.SolidFaceCounts, new PixelModelPrimitive().Faces);
        _shapeDirection.SelectionChanged += (_, _) => ShapeLookChanged();
        _shapeTop.ValueChanged += (_, _) => ShapeLookChanged();
        _shapeTube.ValueChanged += (_, _) => ShapeLookChanged();
        _shapeSides.ValueChanged += (_, _) => ShapeLookChanged();
        _shapeRound.ValueChanged += (_, _) => ShapeLookChanged();
        _shapeSolid.SelectionChanged += (_, _) => ShapeLookChanged();

        _shapeList = new ListBox { Height = 120, AutoScrollToSelectedItem = false };
        _shapeList.SelectionChanged += (_, _) =>
        {
            if (_shapeSyncing) return;
            SelectShape(_shapeList.SelectedItem is ListBoxItem { Tag: int i } ? i : -1);
            if (_movingShape >= 0 && _selectedShape != _movingShape) Dispatcher.UIThread.Post(StopMoveShape);
        };
        _shapeEmpty = Ui.Label(UiStrings.PixelModel_ShapeListEmpty);
        _shapeEmpty.Foreground = AppTheme.DimTextBrush;
        _shapeEmpty.TextWrapping = TextWrapping.Wrap;
        _shapeDelete = Ui.Button(VectorIcon.Trash, UiStrings.PixelModel_ShapeDelete, (_, _) => DeleteShape());
        _shapeRecolor = Ui.Button(VectorIcon.PaintBucket, UiStrings.PixelModel_ShapeRecolor, (_, _) => EditShape(s => s with { Color = _ctx.Primary }))
            .Tip(UiStrings.PixelModel_ShapeRecolorTip);

        _shapeX = Ui.Num(-PixelModel.MaxSize, PixelModel.MaxSize * 3, 0, 60);
        _shapeY = Ui.Num(-PixelModel.MaxSize, PixelModel.MaxSize * 3, 0, 60);
        _shapeSize = new SizeField(1, PixelModel.MaxSize, 8, 8, 60, unit: null, linked: false);
        _shapeZ = Ui.Num(-PixelModel.MaxSize, PixelModel.MaxSize * 3, 0, 60).Tip(UiStrings.PixelModel_ShapeCenterDepthTip);
        _shapeThickness = Ui.Num(1, PixelModel.MaxSize, 8, 60).Tip(UiStrings.PixelModel_ShapeThicknessTip);
        _shapeX.ValueChanged += (_, _) => EditShape(s => s with { X = (int)_shapeX.NumValue() - s.Width / 2 });
        _shapeY.ValueChanged += (_, _) => EditShape(s => s with { Y = (int)_shapeY.NumValue() - s.Height / 2 });
        _shapeSize.Changed += (_, _) => EditShape(s => ResizeShape(s, _shapeSize.Size.Width, _shapeSize.Size.Height, s.Thickness));
        _shapeZ.ValueChanged += (_, _) => EditShape(s => s with { Z = (int)_shapeZ.NumValue() - s.Thickness / 2 });
        _shapeThickness.ValueChanged += (_, _) => EditShape(s => ResizeShape(s, s.Width, s.Height, (int)_shapeThickness.NumValue()));

        _shapeLook = Ui.Group(UiStrings.PixelModel_ShapeLook, ShapeRows(
            (UiStrings.PixelModel_ShapeKind, kindRow),
            (UiStrings.PixelModel_ShapeDirection, Ui.Row(_shapeDirection, _shapePreview)),
            (UiStrings.PixelModel_ShapeTop, _shapeTop),
            (UiStrings.PixelModel_ShapeTube, _shapeTube),
            (UiStrings.PixelModel_ShapeSides, _shapeSides),
            (UiStrings.PixelModel_ShapeRounding, _shapeRound),
            (UiStrings.PixelModel_ShapeSolid, _shapeSolid)));
        var listBox = Ui.Group(UiStrings.PixelModel_ShapeList, Ui.Stack(_shapeList, _shapeEmpty, Ui.Row(_shapeRecolor, _shapeDelete)));
        _shapePlace = Ui.Group(UiStrings.PixelModel_ShapePlace, ShapeRows(
            (UiStrings.PixelModel_ShapeCenter + " X", _shapeX),
            (UiStrings.PixelModel_ShapeCenter + " Y", _shapeY),
            (UiStrings.PixelModel_ShapeCenter + " Z", _shapeZ),
            (UiStrings.PixelModel_ShapeSize, _shapeSize),
            (UiStrings.PixelModel_ShapeThickness, _shapeThickness)));
        var body = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto"), Children = { _shapeLook, _shapePlace, listBox } };
        Grid.SetRow(_shapePlace, 1);
        Grid.SetRow(listBox, 2);
        Grid.SetIsSharedSizeScope(body, true);

        var title = Ui.Label(string.Format(System.Globalization.CultureInfo.CurrentCulture, UiStrings.S_ToolOptionsPanel_Refresh_2AA5BFEE57, UiStrings.PixelModel_Shape3D), bold: true);
        var beta = new Border
        {
            Background = AppTheme.AccentBrush,
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(5, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = UiStrings.PixelModel_Beta, Foreground = Brushes.White, FontSize = 11, FontWeight = FontWeight.Bold },
        };
        var header = new Border
        {
            Height = 24,
            Background = AppTheme.BackBrush,
            Padding = new Thickness(6, 0, 0, 0),
            Child = Ui.Row(title, beta, Ui.InfoBadge(UiStrings.PixelModel_Shape3DInfo)),
        };
        DockPanel.SetDock(header, Dock.Top);
        _shapeSettingsScroll = Ui.ScrollHost(body);
        var panel = new DockPanel { Children = { header, _shapeSettingsScroll } };
        UpdateShapeList();
        return (_shapeTool, new Border { BorderBrush = AppTheme.BorderBrush, BorderThickness = new Thickness(1), Child = panel, IsVisible = false });
    }

    /// <summary>"이름 | 내용" 줄(이름 칸 폭은 도형 설정 상자끼리 맞춤).</summary>
    private static Grid ShapeRows(params (string Label, Control Content)[] rows)
    {
        var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto) { SharedSizeGroup = "shapeLabel" }, new ColumnDefinition(GridLength.Star) }, RowSpacing = 2 };
        foreach (var (label, content) in rows)
        {
            int row = grid.RowDefinitions.Count;
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var l = Ui.Label(label);
            l.VerticalAlignment = VerticalAlignment.Center;
            l.Margin = new Thickness(0, 0, 6, 0);
            Grid.SetRow(l, row);
            Grid.SetRow(content, row);
            Grid.SetColumn(content, 1);
            content.HorizontalAlignment = HorizontalAlignment.Left;
            grid.Children.Add(l);
            grid.Children.Add(content);
        }
        return grid;
    }

    /// <summary>3D 도형 단추를 켜고 끈 뒤: 캔버스 끌기·도구 설정 자리를 바꾸고, 켜면 정면 캔버스로 간다(도형은 정면 좌표).</summary>
    private void ApplyShapeTool()
    {
        bool on = ShapeToolOn;
        if (on) StopMoveShape();
        _canvas.BoxPicked = on ? AddShape : null;
        // 끄는 동안 지금 모양 설정의 도형을 정면에 비춘 모양으로 보인다
        _canvas.BoxPreview = on ? box => Silhouette(NewShape(box), _model.Width, _model.Height) : null;
        SyncShapePanel();
        if (on)
        {
            foreach (var slot in _toolSlots) slot.IsChecked = false;
            if (_selected != -1) _list.SelectedIndex = 0;
        }
        else SyncTools();
        UpdateShapeGuide();
    }

    private void SyncShapePanel()
    {
        bool editing = _movingShape >= 0;
        bool visible = ShapeToolOn || editing;
        Grid.SetRow(_shapeLook, editing ? 1 : 0);
        Grid.SetRow(_shapePlace, editing ? 0 : 1);
        if (visible) _shapeSettingsScroll.Offset = default;
        _toolOptionsHost.IsVisible = !visible;
        _shapePanel.IsVisible = visible;
    }

    /// <summary>3D 도형 도구를 끈다(다른 도구를 고르거나 면 캔버스를 열 때).</summary>
    private void StopShapeTool()
    {
        if (ShapeToolOn) _shapeTool.IsChecked = false;
        StopMoveShape();
    }

    /// <summary>정면 캔버스에서 끌어 고른 상자에 지금 모양 설정으로 도형을 더한다(두께는 가로·세로 평균, 깊이 가운데, 색은 지금 색).</summary>
    private void AddShape(Rectangle box)
    {
        if (!box.IntersectsWith(new Rectangle(0, 0, _model.Width, _model.Height))) return;
        var shape = NewShape(box);
        PushUndo();
        _model.Primitives.Add(shape);
        // 새 도형은 선택하지 않아 연필로 정면과 도형을 모두 계속 그릴 수 있다.
        _selectedShape = -1;
        ModelEdited(listChanged: false, refreshCanvas: false, primitiveFacesChanged: _model.Primitives.Count == 1);
        if (_ctx.Tool == ToolKind.Pencil) StopShapeTool();
        else _ctx.Tool = ToolKind.Pencil; // ToolChanged에서 도형 도구를 끈다.
    }

    /// <summary>끌어 고른 상자에 지금 모양 칸 값으로 만들 도형(두께는 가로·세로 평균, 깊이 가운데, 색은 지금 색).</summary>
    private PixelModelPrimitive NewShape(Rectangle box)
    {
        int thickness = Math.Clamp((box.Width + box.Height + 1) / 2, 1, _model.Depth);
        return ReadLook(new PixelModelPrimitive
        {
            X = box.X,
            Y = box.Y,
            Width = box.Width,
            Height = box.Height,
            Z = (_model.Depth - thickness) / 2,
            Thickness = thickness,
            Color = _ctx.Primary,
        });
    }

    /// <summary>모양 칸의 값(모양·방향·끝면·관 굵기·변 수·둥글기·정다면체)을 <paramref name="shape"/>에 넣는다.</summary>
    private PixelModelPrimitive ReadLook(PixelModelPrimitive shape) => shape with
    {
        Kind = _shapeKind,
        Direction = (PixelModelDirection)Math.Max(0, _shapeDirection.SelectedIndex),
        Top = (int)_shapeTop.NumValue(),
        Tube = (int)_shapeTube.NumValue(),
        Sides = (int)_shapeSides.NumValue(),
        Round = (int)_shapeRound.NumValue(),
        Faces = PixelModelPrimitive.SolidFaceCounts[Math.Clamp(_shapeSolid.SelectedIndex, 0, PixelModelPrimitive.SolidFaceCounts.Length - 1)],
    };

    /// <summary>모양 칸이 바뀜: 쓰는 칸만 켜고, 고른 도형이 있으면 그 도형에 적용.</summary>
    private void ShapeLookChanged()
    {
        UpdateShapeLookEnabled();
        EditShape(ReadLook);
    }

    private void UpdateShapeLookEnabled()
    {
        var kind = _shapeKind;
        _shapeDirection.IsEnabled = kind is not (PixelModelPrimitiveKind.Box or PixelModelPrimitiveKind.Sphere);
        _shapeTop.IsEnabled = kind is PixelModelPrimitiveKind.Cone or PixelModelPrimitiveKind.Pyramid;
        _shapeTube.IsEnabled = kind is PixelModelPrimitiveKind.Torus or PixelModelPrimitiveKind.Pipe;
        _shapeSides.IsEnabled = kind is PixelModelPrimitiveKind.Prism or PixelModelPrimitiveKind.Pyramid;
        _shapeRound.IsEnabled = kind is PixelModelPrimitiveKind.Box or PixelModelPrimitiveKind.Prism;
        _shapeSolid.IsEnabled = kind == PixelModelPrimitiveKind.Polyhedron;
        _shapePreview.Shape = ReadLook(new PixelModelPrimitive());
    }

    /// <summary>모양 단추를 눌렀음: 그 모양을 켜고 고른 도형에 적용.</summary>
    private void SetShapeKind(PixelModelPrimitiveKind kind)
    {
        if (_shapeKind == kind) return;
        _shapeKind = kind;
        ShowShapeKind();
        ShapeLookChanged();
    }

    /// <summary>고른 모양 단추만 강조색으로.</summary>
    private void ShowShapeKind()
    {
        for (int i = 0; i < _shapeKindButtons.Length; i++)
            _shapeKindButtons[i].Background = i == (int)_shapeKind ? AppTheme.AccentBrush : AppTheme.InputBrush;
    }

    /// <summary>고른 도형을 바꾼다(실행 취소 한 단계, 고른 도형이 없거나 값을 옮기는 중이면 아무것도 안 함).</summary>
    private void EditShape(Func<PixelModelPrimitive, PixelModelPrimitive> change)
    {
        if (_shapeSyncing || _selectedShape < 0 || _selectedShape >= _model.Primitives.Count) return;
        var before = _model.Primitives[_selectedShape];
        var after = change(before);
        if (after == before) return;
        PushUndo();
        _model.Primitives[_selectedShape] = after;
        ModelEdited(listChanged: false, refreshCanvas: false);
        UpdateShapeGuide();
        UpdateNet();
    }

    private void DeleteShape()
    {
        if (_selectedShape < 0 || _selectedShape >= _model.Primitives.Count) return;
        StopMoveShape();
        PushUndo();
        _model.Primitives.RemoveAt(_selectedShape);
        _selectedShape = -1;
        bool remaining = _model.Primitives.Count != 0;
        ModelEdited(listChanged: false, refreshCanvas: !remaining, primitiveFacesChanged: !remaining);
    }

    /// <summary>도형 목록을 지금 모델로 다시 채우고(고른 도형 유지) 고른 도형 값을 칸에 옮긴다.</summary>
    private void UpdateShapeList()
    {
        var shapes = _model.Primitives;
        if (_selectedShape >= shapes.Count) _selectedShape = shapes.Count - 1;
        Border Swatch(PixelModelPrimitive s) => new()
        {
            Width = 12,
            Height = 12,
            Background = new SolidColorBrush(Color.FromRgb(s.Color.R, s.Color.G, s.Color.B)),
            BorderBrush = AppTheme.BorderBrush,
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
        };
        _shapeSyncing = true;
        try
        {
            _shapeList.Items.Clear();
            _shapeFootList.Items.Clear();
            // 캔버스 아래 목록 맨 위: 고르지 않음(빈 칸 — 누르면 고른 도형을 풂)
            _shapeFootList.Items.Add(new ListBoxItem
            {
                Tag = -1,
                Padding = new Thickness(6, 1),
                Content = Ui.Row(new Border { Width = 12, Height = 12, BorderBrush = AppTheme.DimTextBrush, BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center },
                    Ui.Label(UiStrings.PixelModel_ShapeNone)),
            }.Tip(UiStrings.PixelModel_ShapeNoneTip));
            for (int i = 0; i < shapes.Count; i++)
            {
                var s = shapes[i];
                var text = UiStrings.FormatPixelModel_ShapeItem(kind: KindDefs[(int)s.Kind].Name, width: s.Width, height: s.Height, depth: s.Thickness);
                _shapeList.Items.Add(new ListBoxItem { Tag = i, Content = Ui.Row(Swatch(s), Ui.Label(text)) });
                // 캔버스 아래 목록: 도형 중심과 모양을 편집하는 연필·지우기 단추.
                int index = i;
                var delete = Ui.IconButton(VectorIcon.Trash, UiStrings.PixelModel_ShapeDelete, (_, _) =>
                {
                    _selectedShape = index;
                    DeleteShape();
                });
                var move = new ToggleButton
                {
                    Content = new IconView(VectorIcon.Pencil) { Width = 16, Height = 16 },
                    IsChecked = index == _movingShape,
                    Focusable = false,
                    Margin = new Thickness(0, 0, 4, 0),
                }.Tip(UiStrings.PixelModel_ShapeMoveTip);
                Avalonia.Automation.AutomationProperties.SetName(move, UiStrings.PixelModel_ShapeEdit);
                // 목록을 다시 만드므로 단추 알림이 끝난 뒤에
                move.Click += (_, _) => Dispatcher.UIThread.Post(() => ToggleMoveShape(index));
                var buttons = Ui.Row(move, delete);
                var row = new DockPanel();
                DockPanel.SetDock(buttons, Dock.Right);
                row.Children.Add(buttons);
                row.Children.Add(Ui.Row(Swatch(s), Ui.Label(text)));
                _shapeFootList.Items.Add(new ListBoxItem { Tag = i, Content = row, Padding = new Thickness(6, 1) });
            }
            _shapeList.SelectedIndex = _selectedShape;
            _shapeFootList.SelectedIndex = _selectedShape + 1;
        }
        finally
        {
            _shapeSyncing = false;
        }
        _shapeList.IsVisible = _shapeFootList.IsVisible = shapes.Count > 0;
        _shapeEmpty.IsVisible = _shapeFootEmpty.IsVisible = shapes.Count == 0;
        _shapeFootLead.IsVisible = shapes.Count > 0;
        LoadShape();
    }

    private GroupBox _shapeFoot = null!;
    private ListBox _shapeFootList = null!;
    private TextBlock _shapeFootEmpty = null!;
    private Control _shapeFootLead = null!;

    /// <summary>
    /// 캔버스 아래 '3D 도형' 묶음(곧은 선 묶음 옆): 맨 위 '고르지 않음' 줄과 도형 목록 — 고르면 그 도형을 고르고(노란 테두리) 값 칸이 그 도형에,
    /// 줄마다 옮기기(연필)·지우기 단추.
    /// </summary>
    private GroupBox BuildShapeFoot()
    {
        _shapeFootList = new ListBox { Height = 104 };
        // 목록을 다시 만들지 않는다(선택 바뀜 알림 안에서 항목을 비우면 Avalonia가 무너짐) — 고른 도형만 맞춤
        _shapeFootList.SelectionChanged += (_, _) =>
        {
            if (_shapeSyncing || _shapeFootList.SelectedItem is not ListBoxItem { Tag: int i }) return;
            SelectShape(i);
            // 다른 줄을 고르면 옮기기를 끈다(목록을 다시 만드므로 알림이 끝난 뒤에)
            if (_movingShape >= 0 && i != _movingShape) Dispatcher.UIThread.Post(StopMoveShape);
        };
        _shapeFootEmpty = Ui.Label(UiStrings.PixelModel_ShapeListEmpty);
        _shapeFootEmpty.Foreground = AppTheme.DimTextBrush;
        _shapeFootEmpty.TextWrapping = TextWrapping.Wrap;
        _shapeFootLead = Ui.Row(Ui.Label(UiStrings.PixelModel_ShapeFootLead), Ui.InfoBadge(UiStrings.PixelModel_PaintShapesTip));
        return Ui.Group(UiStrings.PixelModel_Shape3D, new StackPanel
        {
            Spacing = 2,
            Children = { _shapeFootLead, _shapeFootEmpty, _shapeFootList },
        });
    }

    /// <summary>도형을 고른다(−1 = 고르지 않음 — 두 목록의 선택을 맞추고 값 칸·캔버스 테두리를 바꿈, 목록은 다시 만들지 않음).</summary>
    private void SelectShape(int index)
    {
        _selectedShape = index;
        _shapeSyncing = true;
        try
        {
            _shapeList.SelectedIndex = index;
            _shapeFootList.SelectedIndex = index + 1;
        }
        finally
        {
            _shapeSyncing = false;
        }
        LoadShape();
        UpdateShapeLayer();
        UpdateShapeGuide();
    }

    // ───────────── 도형 옮기기 ─────────────

    /// <summary>옮기는 중인 도형(목록의 연필 단추 — 없으면 −1).</summary>
    private int _movingShape = -1;

    /// <summary>연필 단추로 중심 좌표와 모양을 편집하거나, 지금 보는 면에서 중심을 옮긴다.</summary>
    private void ToggleMoveShape(int index)
    {
        if (_movingShape == index || index >= _model.Primitives.Count)
        {
            StopMoveShape();
            return;
        }
        StopShapeTool();
        if (!HasShapeView) _list.SelectedIndex = 0;
        _movingShape = index;
        SelectShape(index);
        _canvas.CellDragPreview = (a, b) => MovingShape is { } s && _project is { } p
            ? Silhouette(Moved(s, a, b), p.Width, p.Height, ShapeView) : null;
        _canvas.CellDragCenter = (a, b) => MovingShape is { } s
            ? ProjectCenterMark(a is { } from && b is { } to ? Moved(s, from, to) : s) : null;
        _canvas.CellDragged = (a, b) =>
        {
            if (MovingShape is null) return;
            _selectedShape = _movingShape;
            EditShape(s => Moved(s, a, b));
        };
        foreach (var slot in _toolSlots) slot.IsChecked = false;
        SyncShapePanel();
        _canvas.Focus();
        UpdateShapeList();
    }

    private PixelModelPrimitive? MovingShape => (uint)_movingShape < (uint)_model.Primitives.Count
        ? _model.Primitives[_movingShape] : null;

    private PixelModelSide ShapeView => SelectedFace?.Side ?? PixelModelSide.Front;
    private bool HasShapeView => SelectedFace is null or { IsInner: false, Layer: 0 };

    /// <summary>도형 옮기기를 끈다.</summary>
    private void StopMoveShape()
    {
        if (_movingShape < 0) return;
        _movingShape = -1;
        _canvas.CellDragged = null;
        _canvas.CellDragPreview = null;
        _canvas.CellDragCenter = null;
        _canvas.InvalidateVisual();
        SyncShapePanel();
        if (!ShapeToolOn) SyncTools();
        UpdateShapeList();
    }

    private System.Drawing.Point ProjectCenter(PixelModelPrimitive s)
        => Project(ShapeView, s.X + s.Width / 2, s.Y + s.Height / 2, s.Z + s.Thickness / 2, _project!.Width, _project.Height);

    private Avalonia.Point ProjectCenterMark(PixelModelPrimitive s)
    {
        double x = s.X + s.Width / 2.0, y = s.Y + s.Height / 2.0, z = s.Z + s.Thickness / 2.0;
        return ShapeView switch
        {
            PixelModelSide.Left => new(_project!.Width - z, y),
            PixelModelSide.Right => new(z, y),
            PixelModelSide.Top => new(x, _project!.Height - z),
            PixelModelSide.Bottom => new(x, z),
            PixelModelSide.Back => new(_project!.Width - x, y),
            _ => new(x, y),
        };
    }

    /// <summary>누른 칸으로 중심을 옮기거나 끈 만큼 옮긴다. 보고 있는 축의 깊이는 유지한다.</summary>
    private PixelModelPrimitive Moved(PixelModelPrimitive s, System.Drawing.Point from, System.Drawing.Point to)
    {
        var origin = from == to ? ProjectCenter(s) : from;
        int dx = to.X - origin.X, dy = to.Y - origin.Y;
        return ShapeView switch
        {
            PixelModelSide.Left => s with { Z = s.Z - dx, Y = s.Y + dy },
            PixelModelSide.Right => s with { Z = s.Z + dx, Y = s.Y + dy },
            PixelModelSide.Top => s with { X = s.X + dx, Z = s.Z - dy },
            PixelModelSide.Bottom => s with { X = s.X + dx, Z = s.Z + dy },
            PixelModelSide.Back => s with { X = s.X - dx, Y = s.Y + dy },
            _ => s with { X = s.X + dx, Y = s.Y + dy },
        };
    }

    private static PixelModelPrimitive ResizeShape(PixelModelPrimitive s, int width, int height, int depth)
        => s with
        {
            X = s.X + s.Width / 2 - width / 2, Width = width,
            Y = s.Y + s.Height / 2 - height / 2, Height = height,
            Z = s.Z + s.Thickness / 2 - depth / 2, Thickness = depth,
        };

    /// <summary>고른 도형의 값을 칸에 옮긴다(없으면 자리·크기 상자와 지우기·색 단추를 끔).</summary>
    private void LoadShape()
    {
        bool has = _selectedShape >= 0 && _selectedShape < _model.Primitives.Count;
        _shapePlace.IsEnabled = _shapeDelete.IsEnabled = _shapeRecolor.IsEnabled = has;
        if (has)
        {
            var s = _model.Primitives[_selectedShape];
            _shapeSyncing = true;
            try
            {
                _shapeKind = s.Kind;
                ShowShapeKind();
                _shapeDirection.SelectedIndex = (int)s.Direction;
                _shapeTop.Value = s.Top;
                _shapeTube.Value = s.Tube;
                _shapeSides.Value = s.Sides;
                _shapeRound.Value = s.Round;
                _shapeSolid.SelectedIndex = Math.Max(0, Array.IndexOf(PixelModelPrimitive.SolidFaceCounts, s.Faces));
                _shapeX.Value = s.X + s.Width / 2;
                _shapeY.Value = s.Y + s.Height / 2;
                _shapeSize.Size = new PixelSize(s.Width, s.Height);
                _shapeZ.Value = s.Z + s.Thickness / 2;
                _shapeThickness.Value = s.Thickness;
            }
            finally
            {
                _shapeSyncing = false;
            }
        }
        UpdateShapeLookEnabled();
    }

    private static System.Drawing.Point Project(PixelModelSide side, int x, int y, int z, int width, int height) => side switch
    {
        PixelModelSide.Left => new(width - 1 - z, y),
        PixelModelSide.Right => new(z, y),
        PixelModelSide.Top => new(x, height - 1 - z),
        PixelModelSide.Bottom => new(x, z),
        PixelModelSide.Back => new(width - 1 - x, y),
        _ => new(x, y),
    };

    private static (int X, int Y, int Z) ShapeRay(PixelModelSide side, int x, int y, int width, int height, int depth) => side switch
    {
        PixelModelSide.Left => (depth, y, width - 1 - x),
        PixelModelSide.Right => (depth, y, x),
        PixelModelSide.Top => (x, depth, height - 1 - y),
        PixelModelSide.Bottom => (x, depth, y),
        PixelModelSide.Back => (width - 1 - x, y, depth),
        _ => (x, y, depth),
    };

    private static Rectangle ProjectedBounds(PixelModelPrimitive s, PixelModelSide side, int width, int height)
    {
        var a = Project(side, s.X, s.Y, s.Z, width, height);
        var b = Project(side, s.X + s.Width - 1, s.Y + s.Height - 1, s.Z + s.Thickness - 1, width, height);
        var bounds = Rectangle.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X) + 1, Math.Max(a.Y, b.Y) + 1);
        return Rectangle.Intersect(bounds, new Rectangle(0, 0, width, height));
    }

    private static bool ReverseView(PixelModelSide side) => side is PixelModelSide.Right or PixelModelSide.Bottom or PixelModelSide.Back;

    /// <summary>투영 광선이 처음 만나는 도형 칸. 지금 보는 방향에서 뚫은 광선이면 메울 자리를 알려 준다.</summary>
    private static bool ShapeHit(PixelModelPrimitive s, PixelModelSide side, int x, int y, int width, int height, out int depth, out bool hole)
    {
        var (start, length) = side switch
        {
            PixelModelSide.Left or PixelModelSide.Right => (s.X, s.Width),
            PixelModelSide.Top or PixelModelSide.Bottom => (s.Y, s.Height),
            _ => (s.Z, s.Thickness),
        };
        bool reverse = ReverseView(side);
        for (int i = 0; i < length; i++)
        {
            depth = reverse ? start + length - 1 - i : start + i;
            var (vx, vy, vz) = ShapeRay(side, x, y, width, height, depth);
            if (!s.Covers(vx, vy, vz)) continue;
            hole = s.ProjectionHoleAt(side, vx, vy, vz);
            if (hole || !s.IsCut(vx, vy, vz)) return true;
        }
        depth = 0;
        hole = false;
        return false;
    }

    private static PixelMask? Silhouette(PixelModelPrimitive s, int width, int height, PixelModelSide side = PixelModelSide.Front)
    {
        var bounds = ProjectedBounds(s, side, width, height);
        var bits = new bool[bounds.Width * bounds.Height];
        bool any = false;
        for (int y = bounds.Top; y < bounds.Bottom; y++)
            for (int x = bounds.Left; x < bounds.Right; x++)
                if (ShapeHit(s, side, x, y, width, height, out _, out bool hole) && !hole)
                    any = bits[(y - bounds.Top) * bounds.Width + x - bounds.Left] = true;
        return any ? new PixelMask(bounds, bits) : null;
    }

    /// <summary>도형마다 지금 보는 쪽 테두리(고른 도형은 노랑). <paramref name="onlySelected"/>면 고른 도형 것만.</summary>
    private List<(PixelMask, Color)> ShapeOutlines(int width, int height, bool onlySelected = false)
    {
        var list = new List<(PixelMask, Color)>();
        for (int i = 0; i < _model.Primitives.Count; i++)
            if ((!onlySelected || i == _selectedShape) && Silhouette(_model.Primitives[i], width, height, ShapeView) is { } mask)
                list.Add((mask, i == _selectedShape ? AppTheme.FavoriteColor : Color.FromRgb(235, 235, 240)));
        return list;
    }

    // ───────────── 도형 칠하기 ─────────────

    /// <summary>캔버스 그림이 도형 아래로 비치게 한다.</summary>
    private const byte ShapeLayerOpacity = 180;
    private int _shapeLayer = -1;
    private PixelImage? _shapeComposite;
    private PixelMask? _shapePaintMask;
    private PixelModelPrimitive? ChosenShape => (uint)_selectedShape < (uint)_model.Primitives.Count
        ? _model.Primitives[_selectedShape] : null;
    private bool PaintingShape => _shapeLayer >= 0 && ChosenShape is not null;

    /// <summary>도형을 골랐을 때 다른 도형 칸의 불투명도(옅게).</summary>
    private const byte SelectedOthersAlpha = 60;

    /// <summary>보이는 도형을 합성하고, 고른 도형이 있으면 그 도형의 편집 범위만 따로 반환한다.</summary>
    private (PixelImage Image, PixelMask? PaintMask) ShapePixels(PixelModelSide side, int width, int height, int selected = -1)
    {
        var image = new PixelImage(width, height);
        bool hasSelection = (uint)selected < (uint)_model.Primitives.Count;
        var paintBounds = hasSelection ? ProjectedBounds(_model.Primitives[selected], side, width, height) : Rectangle.Empty;
        var paintable = hasSelection ? new bool[paintBounds.Width * paintBounds.Height] : null;
        bool canPaint = false;
        var distance = new int[width * height];
        Array.Fill(distance, int.MaxValue);
        bool reverse = ReverseView(side);
        for (int i = 0; i < _model.Primitives.Count; i++)
            if (i != selected) PaintProjection(i, chosen: false);
        if (hasSelection) PaintProjection(selected, chosen: true);
        return (image, canPaint ? new PixelMask(paintBounds, paintable) : null);

        void PaintProjection(int index, bool chosen)
        {
            var s = _model.Primitives[index];
            var bounds = ProjectedBounds(s, side, width, height);
            for (int y = bounds.Top; y < bounds.Bottom; y++)
                for (int x = bounds.Left; x < bounds.Right; x++)
                {
                    if (!ShapeHit(s, side, x, y, width, height, out int depth, out bool hole)) continue;
                    if (!chosen && hole) continue;
                    int k = y * width + x;
                    int rank = reverse ? -depth : depth;
                    if (chosen)
                    {
                        paintable![(y - paintBounds.Top) * paintBounds.Width + x - paintBounds.Left] = true;
                        canPaint = true;
                    }
                    else
                    {
                        if (rank > distance[k]) continue;
                        distance[k] = rank;
                    }
                    if (hole)
                    {
                        image.Pixels[k] = Color32.Transparent;
                        continue;
                    }
                    var (vx, vy, vz) = ShapeRay(side, x, y, width, height, depth);
                    var color = s.ColorAt(side, vx, vy, vz);
                    image.Pixels[k] = hasSelection && !chosen ? color.WithAlpha(SelectedOthersAlpha) : color;
                }
        }
    }

    /// <summary>지금 보는 면의 도형을 합성한다. 편집 레이어와 마스크는 목록에서 고른 도형으로만 정한다.</summary>
    private void UpdateShapeLayer()
    {
        if (_shapeLayer < 0 || _project is not { } p || p.IsStrokeActive || _ctx.Project != p) return;
        bool painting = PaintingShape;
        int layer = painting ? _shapeLayer : _drawLayer;
        bool layerChanged = _ctx.CurrentLayer != layer;
        var shapeLayer = p.Layers[_shapeLayer];
        var now = p.GetCel(_shapeLayer, 0);
        _syncing = true;
        try
        {
            if (layerChanged) _ctx.SetCurrentLayer(layer);
            if (_model.Primitives.Count == 0)
            {
                _shapePaintMask = null;
                _shapeComposite = null;
                shapeLayer.Locked = true;
                if (now is not null)
                {
                    p.SetCel(_shapeLayer, 0, null);
                    p.History.Clear();
                }
            }
            else
            {
                var (image, mask) = ShapePixels(ShapeView, p.Width, p.Height, _selectedShape);
                _shapePaintMask = mask;
                _shapeComposite = painting ? image : null;
                shapeLayer.Locked = mask is null;
                bool empty = image.IsRegionEmpty(image.Bounds);
                if (now is null ? !empty : !now.ContentEquals(image))
                {
                    p.SetCel(_shapeLayer, 0, empty ? null : painting ? image.Clone() : image);
                    p.History.Clear();
                }
            }
        }
        finally
        {
            _syncing = false;
        }
        if (layerChanged) ApplyColorOnly();
    }

    /// <summary>도형 레이어의 변경은 고른 도형과 그 편집 범위에만 반영한다.</summary>
    private bool ReadShapeLayer()
    {
        if (_shapeLayer < 0 || ChosenShape is not { } shape || _project is not { } p
            || _shapeComposite is not { } before || _shapePaintMask is not { } mask
            || before.Width != p.Width || before.Height != p.Height) return false;
        var cel = p.GetCel(_shapeLayer, 0);
        List<(int X, int Y, int Z, Color32 Color)>? edits = null;
        var side = ShapeView;
        int depth = side switch
        {
            PixelModelSide.Left or PixelModelSide.Right => shape.X,
            PixelModelSide.Top or PixelModelSide.Bottom => shape.Y,
            _ => shape.Z,
        };
        var bounds = ProjectedBounds(shape, side, p.Width, p.Height);
        for (int y = bounds.Top; y < bounds.Bottom; y++)
            for (int x = bounds.Left; x < bounds.Right; x++)
            {
                if (!mask.Contains(x, y)) continue;
                var c = cel?.Get(x, y) ?? Color32.Transparent;
                if (c == before.Get(x, y)) continue;
                var (vx, vy, vz) = ShapeRay(side, x, y, p.Width, p.Height, depth);
                (edits ??= []).Add((vx, vy, vz, c));
                before.Set(x, y, c);
            }
        if (edits is null) return false;
        _model.Primitives[_selectedShape] = shape.EditProjection(side, edits);
        return true;
    }

    private void ReadShapeStroke(bool commit)
    {
        bool changed = ReadShapeLayer();
        if (!commit)
        {
            if (changed) ScheduleBuild();
            return;
        }
        if (!changed && _committed.Primitives.SequenceEqual(_model.Primitives))
        {
            UpdateShapeLayer();
            ApplyColorOnly();
            return;
        }
        PushUndo(_committed);
        bool removed = RemoveEmptyChosenShape();
        bool facesChanged = removed && _model.Primitives.Count == 0;
        ModelEdited(listChanged: false, refreshCanvas: facesChanged, primitiveFacesChanged: facesChanged);
        if (!facesChanged) UpdateShapeGuide();
    }

    /// <summary>고른 도형의 마지막 칸을 지웠으면 그 도형만 뺀다.</summary>
    private bool RemoveEmptyChosenShape()
    {
        if (ChosenShape is not { } s || s.Holes is null && s.HorizontalHoles is null && s.VerticalHoles is null) return false;
        for (int y = s.Y; y < s.Y + s.Height; y++)
            for (int x = s.X; x < s.X + s.Width; x++)
                for (int z = s.Z; z < s.Z + s.Thickness; z++)
                    if (s.Contains(x, y, z)) return false;
        int index = _selectedShape;
        _model.Primitives.RemoveAt(index);
        _selectedShape = -1;
        if (_movingShape == index) StopMoveShape();
        return true;
    }
}
