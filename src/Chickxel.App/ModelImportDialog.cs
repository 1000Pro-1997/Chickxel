using Avalonia.Platform.Storage;
using Chickxel.App.Localization;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;

namespace Chickxel.App;

/// <summary>
/// 3D 모델 가져오기 설정(그려서 프레임으로 — <see cref="ModelFrames"/>): 왼쪽 미리보기(나올 크기 그대로 그려 크게 보임, 끌기 = 돌리기, 휠 = 확대, 아래 프레임 막대·재생),
/// 오른쪽 위 프리셋(기본 제공 + 저장한 것 — 고르면 아래 값을 모두 바꿈, 지금 값 저장·지우기), 크기·보는 각도·보기 방식·빛·명암 단계·가장자리·텍스처,
/// 픽셀 다듬기(반투명 없애기·색 수)·외곽선(겉·안쪽 겹침·각진 곳, 두께·색), 프레임(한 장 / 한 바퀴 돌려 보기 / 애니메이션).
/// 고친 설정은 앱을 끌 때까지 다음 모델의 처음 값이 된다.
/// 모델 없이 열 수도 있다(파일 > 3D 모델 열기…): 모델 파일을 창에 끌어 놓거나 '모델 열기…'로 고르면 읽어 들이고, 그 전에는 가져오기 단추가 꺼져 있다.
/// 이미 모델이 있어도 다른 모델을 끌어 놓거나 골라 바꿀 수 있다(설정은 그대로).
/// '3D 모델' 탭으로 맡겨 열면 오른쪽 끝에 AI 칸을 열 수 있다 — AI가 부탁받은 모델을 직접 만들어 여기에 불러온다(<c>ModelImportDialog.Ai.cs</c>).
/// </summary>
public sealed partial class ModelImportDialog : DialogBase
{
    /// <summary>마지막으로 쓴 설정(다음에 여는 모델의 처음 값 — 애니메이션 번호는 빼고). 처음은 기본 프리셋(<see cref="ModelPresets.Standard"/>).</summary>
    private static ModelRenderSettings _lastRender = ModelPresets.Standard.Render;
    private static ModelFrameOptions _lastFrames = ModelPresets.Standard.Frames;

    /// <summary>사용자 프리셋 파일(설정 파일과 같은 폴더).</summary>
    public static string PresetPath => Path.Combine(Path.GetDirectoryName(AppSettings.FilePath)!, ModelPresets.FileName);

    /// <summary>
    /// 그릴 장면 = 읽은 장면(<see cref="_baseScene"/>)에 원본 색 바꾸기(<see cref="_colorMap"/>)를 입힌 것(<see cref="Scene"/> — 가져오기도 이것으로 그림).
    /// 아직 모델을 열지 않았으면 null.
    /// </summary>
    private ModelScene? _scene;
    /// <summary>읽은 장면(애니메이션을 불러오면 그 애니메이션을 붙인 새 장면으로 바뀜) — 색을 바꾸기 전.</summary>
    private ModelScene? _baseScene;
    /// <summary>원본 색 바꾸기: 원래 바탕 색 → 새 색(모델을 바꾸면 비움).</summary>
    private readonly Dictionary<Color32, Color32> _colorMap = [];
    /// <summary>원본 모델이 쓰는 바탕 색(바꾸기 전, 많이 쓴 색부터 — <see cref="ModelColors.Used"/>).</summary>
    private IReadOnlyList<Color32> _sourceColors = [];
    /// <summary>원본 칸 아래: 원본 모델 색 수와 색 칸(바꾼 색은 새 색으로 보임). 누르면 쓰인 곳 표시, 우클릭 = 색 바꾸기 메뉴.</summary>
    private readonly TextBlock _sourceLabel = Ui.Label("");
    private readonly ColorSwatches _sourceSwatches = new() { Width = 332 };
    private readonly StackPanel _sourceRow;
    /// <summary>쓰인 곳을 보일 원래 색(null = 표시 안 함).</summary>
    private Color32? _highlight;
    /// <summary>마지막 원본 칸 그림·그 바탕 색 층·픽셀 결과(쓰인 곳 표시를 다시 그릴 때).</summary>
    private PixelImage? _lastOriginal, _lastPixel;
    private Color32[] _lastAlbedo = [];
    private string _fileName;
    /// <summary>애니메이션 불러오기·모델 열기 창의 처음 폴더(모델 파일의 폴더).</summary>
    private string? _folder;
    private readonly TextBlock _summary;
    /// <summary>모델을 읽을 때 난 주의 사항(없으면 숨김).</summary>
    private readonly TextBlock _warnings;
    /// <summary>미리보기 위 안내: 모델이 없으면 끌어 놓기·열기 안내, 끌어 오는 중이면 강조.</summary>
    private readonly Border _dropHint;
    private readonly Button _importAnim;
    private readonly NumericUpDown _yaw, _pitch, _roll, _zoom, _fov, _lightYaw, _lightPitch, _ambient, _light, _steps, _turnFrames, _fps, _maxFrames;
    private readonly SizeField _size;
    private readonly NumericUpDown _colors, _crease, _colorEdge, _outlineWidth, _darken, _hueShift, _edgeLight;
    private readonly ComboBox _projection, _smooth, _mode, _clip, _outlineColorMode, _outlineObjects, _preset;
    private readonly CheckBox _textures, _hardAlpha, _outer, _outside, _inner, _creaseOn, _colorEdgeOn;
    /// <summary>가장자리 다듬기 옆 '대표 색', 색 수 옆 '외톨이 픽셀 없애기', 외곽선 모양의 'L자 없애기'.</summary>
    private readonly CheckBox _dominant, _strays, _cleanCorners;
    /// <summary>명암 단계 옆 '디더링'·'흔들림 막기', 외곽선의 '한 프레임 선 지우기', 픽셀 다듬기의 '볼록한 모서리 밝게'.</summary>
    private readonly CheckBox _dither, _stableShade, _stableLines, _edgeLightOn;
    /// <summary>돌려 보기 옆 '자유 회전': 켜면 미리보기 막대가 프레임 대신 0~359° 회전(1°씩) — 가져오는 프레임은 그대로.</summary>
    private readonly CheckBox _freeTurn;
    /// <summary>자유 회전 중 막대 옆 각도.</summary>
    private readonly TextBlock _turnAngle = Ui.Label("");
    /// <summary>자유 회전을 재생할 때 1°씩 넘기는 간격.</summary>
    private const int FreeTurnTickMs = 30;
    /// <summary>빛 앞뒤(정면에서 잰 각도: 0° = 카메라 쪽 정면, 90° = 옆, 180° = 뒤) — 빛 가로·세로 값과 뒤쪽 여부를 함께 바꾼다.</summary>
    private readonly Slider _lightDepth;
    private readonly TextBlock _lightDepthValue;
    /// <summary>빛이 카메라 뒤쪽 반구에 있는지(<see cref="ModelRenderSettings.LightBack"/>).</summary>
    private bool _lightBehind;
    /// <summary>
    /// 빛 자리: 빛은 화면을 뚫고 나가는 원기둥(반지름 = 노란 원, 늘 같은 크기) 위·안에 놓인다. <see cref="_lightPlane"/> = 앞뒤 막대 자리
    /// (0 = 원기둥 앞 끝, 90 = 모델 가운데 높이의 옆, 180 = 뒤 끝), 노란 원 안 자리 = 가운데에서 떨어진 비율 <see cref="_lightFraction"/>(0 = 가운데, 1 = 테두리)과
    /// 화면 안 방향 <see cref="_lightTurn"/>(라디안, 오른쪽 = 0 · 위 = π/2). 빛 방향 = 모델 가운데에서 그 자리 쪽(<see cref="ModelPreview.LightAngles"/>).
    /// 방향이 없을 때(옆 높이의 가운데) 쓰려고 마지막 방향을 둔다.
    /// </summary>
    private double _lightPlane = 45, _lightFraction = 1, _lightTurn = Math.PI / 2;
    /// <summary><see cref="PlaceLight"/>가 마지막으로 넣은 빛 가로·세로·뒤쪽 — 숫자 칸·프리셋으로 빛이 바뀌었는지 알아본다(바뀌면 그 방향의 테두리 자리로).</summary>
    private (decimal Yaw, decimal Pitch, bool Back) _placed = (decimal.MinValue, 0, false);
    private readonly Button _outlineColor, _deletePreset;
    private Color32 _outlineColorValue;
    private List<ModelPreset> _userPresets = [];
    private readonly ModelPreview _preview;
    private readonly Slider _frame;
    private readonly Button _play;
    private readonly TextBlock _estimate;
    private readonly DispatcherTimer _player;
    /// <summary>미리보기를 그리는 중 / 그리는 동안 값이 또 바뀌어 끝나면 다시 그려야 함 / 다시 그리기를 이미 부탁해 둠(같은 틱의 변경을 한 번으로).</summary>
    private bool _rendering, _renderAgain, _renderQueued;
    /// <summary>픽셀 결과 칸 아래: 지금 프레임에 쓴 색 수와 색 칸(많이 쓴 색부터).</summary>
    private readonly TextBlock _usedLabel = Ui.Label("");
    private readonly ColorSwatches _usedColors = new() { Width = 332 };
    private readonly StackPanel _usedRow;
    /// <summary>색 칸에 보일 최대 수(넘으면 앞쪽만 — 수는 그대로 다 셈).</summary>
    private const int MaxShownColors = 256;
    private CancellationTokenSource? _renderCts;
    /// <summary>지금 모델·프레임 설정의 자세와 맞춤 범위(모델이나 프레임 설정이 바뀔 때만 다시 — 그리기 설정과는 상관없음).</summary>
    private (ModelScene Scene, ModelFrameOptions Options, IReadOnlyList<ModelFrame> Frames, PosedMesh[] Poses, ModelBounds Fit)? _posed;
    /// <summary>값을 한꺼번에 바꾸는 중(프리셋 불러오기·맞추기) — 칸마다 다시 그리지 않게.</summary>
    private bool _syncing;

    /// <summary>가장자리 다듬기 단계(콤보 순서): 끔 = 1, 2×2, 4×4, 8×8 표본.</summary>
    private static readonly int[] SmoothLevels = [1, 2, 4, 8];

    /// <param name="path">모델 파일 경로(<paramref name="scene"/>을 읽어 온 파일, 모델 없이 열거나 앱에서 만든 장면(픽셀로 3D 만들기)이면 null — 장면 이름으로 부름).</param>
    /// <param name="scene">읽은 장면(null이면 모델 없이 열고 끌어 놓기·'모델 열기…'를 기다림).</param>
    /// <param name="folder">모델이 없을 때 '모델 열기…' 창의 처음 폴더.</param>
    public ModelImportDialog(string? path, ModelScene? scene, string? folder = null) : base(UiStrings.Model_Title, UiStrings.Model_Import)
    {
        _sourceSwatches.CellClicked += (_, i) => ToggleHighlight(i);
        _sourceSwatches.CellRightClicked += SourceColorMenu;
        _sourceSwatches.TipFor = SourceColorTip;
        _sourceRow = new StackPanel
        {
            Spacing = 2,
            IsVisible = false,
            Children = { Ui.Row(_sourceLabel, Ui.InfoBadge(UiStrings.Model_SourceColorsInfo)), _sourceSwatches },
        };
        SetScene(scene, resetColors: true);
        ModelPath = path;
        // 파일 없이 받은 장면(픽셀로 3D 만들기)은 장면 이름으로 부른다
        _fileName = path is null ? scene?.Name ?? "" : Path.GetFileName(path);
        _folder = path is null ? folder : Path.GetDirectoryName(path);
        _size = new SizeField(1, 2048, 128, 128, 70).Presets(Ui.SpriteSizes).RecentKey("model.size");
        _yaw = Ui.Num(-360, 360, 0, 70, decimals: 1, increment: 15).Unit("°");
        _pitch = Ui.Num(-90, 90, 0, 70, decimals: 1, increment: 5).Unit("°");
        _roll = Ui.Num(-180, 180, 0, 70, decimals: 1, increment: 15).Unit("°");
        _projection = Ui.Combo(120, UiStrings.Model_Orthographic, UiStrings.Model_Perspective);
        _fov = Ui.Num(5, 120, 35, 60, increment: 5).Unit("°").Tip(UiStrings.Model_FovTip);
        _zoom = Ui.Num(10, 1000, 100, 70, increment: 10).Unit("%").Tip(UiStrings.Model_ZoomTip);
        _lightYaw = Ui.Num(-90, 90, 0, 70, increment: 15).Unit("°");
        _lightPitch = Ui.Num(-90, 90, 0, 70, increment: 15).Unit("°");
        _lightDepth = new Slider { Minimum = 0, Maximum = 180, Width = 180, VerticalAlignment = VerticalAlignment.Center };
        _lightDepth.Tip(UiStrings.Model_LightDepthTip);
        _lightDepthValue = Ui.Label("");
        _lightDepthValue.MinWidth = 40;
        _ambient = Ui.Num(0, 100, 40, 60, increment: 5).Unit("%");
        _light = Ui.Num(0, 200, 80, 60, increment: 10).Unit("%");
        _steps = Ui.Num(0, 16, 0, 60).Tip(UiStrings.Model_StepsTip);
        _dither = Ui.Check(UiStrings.Model_ShadeDither).Tip(UiStrings.Model_ShadeDitherTip);
        _stableShade = Ui.Check(UiStrings.Model_StableShading).Tip(UiStrings.Model_StableShadingTip);
        _hueShift = Ui.Num(0, 100, 0, 60, increment: 10).Presets(0, 20, 40, 60).Unit("%").Tip(UiStrings.Model_HueShiftTip);
        _edgeLightOn = Ui.Check(UiStrings.Model_EdgeHighlight).Tip(UiStrings.Model_EdgeHighlightTip);
        _edgeLight = Ui.Num(5, 100, 25, 60, increment: 5).Presets(10, 25, 40, 60).Unit("%").Tip(UiStrings.Model_EdgeHighlightTip);
        _stableLines = Ui.Check(UiStrings.Model_StableLines).Tip(UiStrings.Model_StableLinesTip);
        _smooth = Ui.Combo(120, UiStrings.Model_SmoothOff, "2×2", "4×4", "8×8").Tip(UiStrings.Model_SmoothTip);
        _textures = Ui.Check(UiStrings.Model_Textures, true);
        _dominant = Ui.Check(UiStrings.Model_Dominant).Tip(UiStrings.Model_DominantTip);

        _hardAlpha = Ui.Check(UiStrings.Model_HardAlpha).Tip(UiStrings.Model_HardAlphaTip);
        _colors = Ui.Num(0, 64, 0, 60).Presets(0, 4, 8, 12, 16, 24, 32).Tip(UiStrings.Model_ColorsTip);
        _strays = Ui.Check(UiStrings.Model_StrayPixels).Tip(UiStrings.Model_StrayPixelsTip);
        _outer = Ui.Check(UiStrings.Model_OutlineOuter).Tip(UiStrings.Model_OutlineOuterTip);
        _outside = Ui.Check(UiStrings.Model_OutlineOutside, true).Tip(UiStrings.Model_OutlineOutsideTip);
        _inner = Ui.Check(UiStrings.Model_OutlineInner).Tip(UiStrings.Model_OutlineInnerTip);
        _cleanCorners = Ui.Check(UiStrings.Model_OutlineCleanCorners).Tip(UiStrings.Model_OutlineCleanCornersTip);
        _creaseOn = Ui.Check(UiStrings.Model_OutlineCrease).Tip(UiStrings.Model_OutlineCreaseTip);
        _crease = Ui.Num(1, 179, 60, 60, increment: 5).Unit("°").Tip(UiStrings.Model_OutlineCreaseTip);
        _colorEdgeOn = Ui.Check(UiStrings.Model_OutlineColorEdge).Tip(UiStrings.Model_OutlineColorEdgeTip);
        _colorEdge = Ui.Num(1, 100, 15, 60, increment: 5).Presets(5, 10, 15, 25, 40).Tip(UiStrings.Model_OutlineColorEdgeTip);
        // 순서 = ModelOutlineObjects 값 순서
        _outlineObjects = Ui.Combo(200, UiStrings.Model_OutlineObjectsOff, UiStrings.Model_OutlineObjectsNodes, UiStrings.Model_OutlineObjectsConnected)
            .Tip(UiStrings.Model_OutlineObjectsTip);
        _outlineWidth = Ui.Num(1, 3, 1, 50).Unit("px");
        _outlineColorMode = Ui.Combo(145, UiStrings.Model_OutlineFixed, UiStrings.Model_OutlineDarken).Tip(UiStrings.Model_OutlineColorTip);
        _outlineColor = Ui.Button("", (_, _) => PickOutlineColor()).Tip(UiStrings.Model_OutlineColorPick);
        _darken = Ui.Num(0, 100, 50, 60, increment: 5).Unit("%").Tip(UiStrings.Model_OutlineDarkenTip);

        // 애니메이션이 없으면 그 방식은 목록에 넣지 않는다(한 장·돌려 보기만 — 애니메이션을 불러오면 더함, FillClips).
        _mode = Ui.Combo(170, UiStrings.Model_ModeStill, UiStrings.Model_ModeTurntable);
        _turnFrames = Ui.Num(1, ModelFrameOptions.MaxTurntableFrames, 8, 60).Presets(4, 8, 16, 32).Tip(UiStrings.Model_TurntableTip);
        _freeTurn = Ui.Check(UiStrings.Model_FreeTurn).Tip(UiStrings.Model_FreeTurnTip);
        _clip = Ui.Combo(200);
        _importAnim = Ui.Button(UiStrings.Model_ImportAnimation, (_, _) => Dispatcher.UIThread.Post(ImportAnimations)).Tip(UiStrings.Model_ImportAnimationTip);
        FillClips(0);
        _fps = Ui.Num((decimal)ModelFrameOptions.MinFps, (decimal)ModelFrameOptions.MaxFps, 12, 60, decimals: 1).Presets(6, 8, 10, 12, 15, 24, 30);
        _maxFrames = Ui.Num(1, ModelFrameOptions.MaxFramesLimit, 120, 70).Presets(16, 32, 60, 120, 240);

        _preset = new ComboBox { Width = 230, Margin = new Thickness(3), PlaceholderText = UiStrings.Model_PresetPick };
        _preset.Tip(UiStrings.Model_PresetTip);
        var savePreset = Ui.Button(UiStrings.Model_PresetSave, (_, _) => Dispatcher.UIThread.Post(SavePreset)).Tip(UiStrings.Model_PresetSaveTip);
        _deletePreset = Ui.Button(UiStrings.Model_PresetDelete, (_, _) => DeletePreset()).Tip(UiStrings.Model_PresetDeleteTip);

        _preview = new ModelPreview { Width = 664, Height = 330 };
        _dropHint = new Border
        {
            Background = AppTheme.Brush(Color.FromArgb(200, 32, 32, 36)),
            BorderThickness = new Thickness(2),
            IsHitTestVisible = false,
            Child = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Spacing = 8,
                Children =
                {
                    new IconView(VectorIcon.Cube, AppTheme.DimTextBrush) { Width = 40, Height = 40, HorizontalAlignment = HorizontalAlignment.Center },
                    new TextBlock
                    {
                        Text = UiStrings.Model_DropHint, Foreground = AppTheme.TextBrush, TextWrapping = TextWrapping.Wrap,
                        TextAlignment = TextAlignment.Center, MaxWidth = 420,
                    },
                },
            },
        };
        // 끄는 쪽으로 모델이 돈다: 오른쪽으로 끌면 모델 앞이 오른쪽으로(카메라 가로 각도는 줄어듦), 아래로 끌면 앞이 아래로(위에서 보게)
        _preview.Rotated += (dx, dy) =>
        {
            _yaw.Value = Wrap((double)_yaw.NumValue() - dx * 0.5);
            _pitch.Value = (decimal)Math.Clamp((double)_pitch.NumValue() + dy * 0.5, -90, 90);
        };
        _preview.Rolled += degrees => _roll.Value = Wrap((double)_roll.NumValue() + degrees);
        _preview.Faced += (yaw, pitch) =>
        {
            _yaw.Value = (decimal)yaw;
            _pitch.Value = (decimal)pitch;
            _roll.Value = 0;
        };
        // 해 손잡이 = 지금 앞뒤에서 화면과 나란한 원(노란 원)을 평면으로 보고 그 안 아무 데나, 세로 막대 = 그 원의 앞뒤(설정 칸 '빛 앞뒤'와 같음)
        _preview.LightMoved += MoveLight;
        _preview.LightDepthMoved += SetLightDepth;
        // 끄는 동안은 원본 칸을 가볍게 그리고, 놓으면 제대로 다시 그린다
        _preview.DragEnded += Schedule;
        _frame = new Slider { Minimum = 0, Maximum = 0, Width = 300, IsSnapToTickEnabled = true, TickFrequency = 1, VerticalAlignment = VerticalAlignment.Center };
        _play = Ui.IconButton(VectorIcon.Play, UiStrings.Model_PlayTip, (_, _) => TogglePlay());
        var previewHint = Dim(Ui.Label(UiStrings.Model_PreviewHint));
        previewHint.TextWrapping = TextWrapping.Wrap;
        previewHint.MaxWidth = 664;
        var pixelLabel = Ui.Label(UiStrings.Model_PixelResult);
        Grid.SetColumn(pixelLabel, 1);
        // 두 칸 아래 색 줄: 왼쪽 원본 모델 색, 오른쪽 이 프레임에 쓴 색
        _usedRow = new StackPanel { Spacing = 2, IsVisible = false, Children = { _usedLabel, _usedColors } };
        Grid.SetColumn(_usedRow, 1);
        var previewBox = new StackPanel
        {
            Spacing = 4,
            Children =
            {
                new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("332,332"),
                    Children =
                    {
                        Ui.Label(UiStrings.Model_Original),
                        pixelLabel,
                    },
                },
                new Border { BorderBrush = AppTheme.BorderBrush, BorderThickness = new Thickness(1), Child = new Panel { Children = { _preview, _dropHint } } },
                new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("333,332"),
                    Children = { _sourceRow, _usedRow },
                },
                previewHint,
                Ui.Row(_play, _frame, _turnAngle),
            },
        };

        // 비슷한 설정끼리 묶음 상자로: 출력(미리보기 아래) · 카메라 · 빛 · 픽셀 다듬기 · 외곽선(오른쪽). 오른쪽 상자들은 줄 이름 칸이 같은 폭(SharedSizeGroup).
        Grid Rows(params (string Label, Control Content)[] rows)
        {
            var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto) { SharedSizeGroup = "label" }, new ColumnDefinition(GridLength.Star) } };
            foreach (var (label, content) in rows)
            {
                int row = grid.RowDefinitions.Count;
                grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                var l = Ui.Label(label);
                l.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetRow(l, row);
                Grid.SetRow(content, row);
                Grid.SetColumn(content, 1);
                content.HorizontalAlignment = HorizontalAlignment.Left;
                grid.Children.Add(l);
                grid.Children.Add(content);
            }
            return grid;
        }
        GroupBox Box(string title, params (string, Control)[] rows) => Ui.Foldable(Ui.Group(title, Rows(rows)));
        // 출력 상자는 미리보기 아래 빈자리에 — 두 칸 높이가 비슷해져 창이 길어지지 않는다.
        var output = _outputBox = Box(UiStrings.Model_GroupOutput,
            (UiStrings.Model_Size, _size),
            (UiStrings.Model_Frames, _mode),
            (UiStrings.Model_Turntable, Ui.Row(_turnFrames, _freeTurn)),
            (UiStrings.Model_Clip, Ui.Row(_clip, _importAnim)),
            (UiStrings.Model_Fps, Ui.Row(_fps, Ui.Label(UiStrings.Model_MaxFrames), _maxFrames)));
        Grid.SetIsSharedSizeScope(output, true);
        previewBox.Children.Add(output);
        var groups = _settingsGroups = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                Rows((UiStrings.Model_Preset, Ui.Row(_preset, savePreset, _deletePreset))),
                Box(UiStrings.Model_GroupCamera,
                    (UiStrings.Model_Angle, Ui.Row(Ui.Label(UiStrings.Model_Yaw), _yaw, Ui.Label(UiStrings.Model_Pitch), _pitch, Ui.Label(UiStrings.Model_Roll), _roll)),
                    (UiStrings.Model_Projection, Ui.Row(_projection, Ui.Label(UiStrings.Model_Fov), _fov)),
                    (UiStrings.Model_Zoom, Ui.Row(_zoom, Ui.Button(UiStrings.Model_Fit, (_, _) => _zoom.Value = 100)))),
                Box(UiStrings.Model_GroupLight,
                    (UiStrings.Model_Light, Ui.Row(Ui.Label(UiStrings.Model_Yaw), _lightYaw, Ui.Label(UiStrings.Model_Pitch), _lightPitch)),
                    (UiStrings.Model_LightDepth, Ui.Row(Ui.Label(UiStrings.Model_LightFront), _lightDepth, Ui.Label(UiStrings.Model_LightBehind), _lightDepthValue)),
                    (UiStrings.Model_Brightness, Ui.Row(Ui.Label(UiStrings.Model_Ambient), _ambient, Ui.Label(UiStrings.Model_LightStrength), _light)),
                    (UiStrings.Model_Steps, Ui.Row(_steps, _dither, _stableShade)),
                    (UiStrings.Model_HueShift, _hueShift)),
                Box(UiStrings.Model_PixelTidy,
                    (UiStrings.Model_Smooth, Ui.Row(_smooth, _dominant, _textures)),
                    (UiStrings.Model_Colors, Ui.Row(_colors, _hardAlpha, _strays)),
                    (string.Empty, Ui.Row(_edgeLightOn, _edgeLight))),
                Box(UiStrings.Model_Outline,
                    (UiStrings.Model_OutlineShape, Ui.Row(_outer, _outside, _inner)),
                    (UiStrings.Model_OutlineObjects, _outlineObjects),
                    (UiStrings.Model_OutlineSurface, Ui.Row(_creaseOn, _crease, _colorEdgeOn, _colorEdge)),
                    (UiStrings.Model_OutlineLook, Ui.Row(Ui.Label(UiStrings.Model_OutlineWidth), _outlineWidth, _outlineColorMode, _outlineColor, _darken)),
                    (string.Empty, Ui.Row(_cleanCorners, _stableLines))),
            },
        };
        Grid.SetIsSharedSizeScope(groups, true);

        _summary = Dim(Ui.Label(""));
        _summary.TextWrapping = TextWrapping.Wrap;
        _summary.MaxWidth = 480;
        var openModel = Ui.Button(VectorIcon.FolderOpen, UiStrings.Model_OpenModel, (_, _) => Dispatcher.UIThread.Post(PickModel)).Tip(UiStrings.Model_OpenModelTip);
        _estimate = Ui.Label("");
        _estimate.FontWeight = FontWeight.SemiBold;
        _warnings = Ui.Label("");
        _warnings.Foreground = AppTheme.WarningBrush;
        _warnings.TextWrapping = TextWrapping.Wrap;
        _warnings.MaxWidth = 480;
        // '모델 열기…' 줄 오른쪽 = AI 단추(오른쪽 끝에 AI 칸을 엶 — ModelImportDialog.Ai.cs)
        var settings = new StackPanel { Spacing = 6, Width = 490, Children = { BuildAi(Ui.Row(openModel)), _summary, groups, _estimate, _warnings } };
        // 받은 너비가 모자라면(본 창 탭 안에서 AI 칸을 열었을 때 등) 설정 칸은 그대로 두고 왼쪽 미리보기 칸을 그 비율로 줄여 그린다 — 오른쪽이 잘려 가려지지 않게
        Body.Children.Add(new PreviewRow
        {
            Children = { new Viewbox { StretchDirection = StretchDirection.DownOnly, VerticalAlignment = VerticalAlignment.Top, Child = previewBox }, settings },
        });
        ShowModelState();

        // 모델 파일 끌어 놓기(창 어디든 — 본 창 탭 안이면 그 탭 어디든): 놓으면 그 모델을 읽어 바꾼다(여러 개면 첫 것)
        DragDrop.SetAllowDrop(this, true);
        AddRootHandler(DragDrop.DragEnterEvent, OnModelDragOver);
        AddRootHandler(DragDrop.DragOverEvent, OnModelDragOver);
        AddRootHandler(DragDrop.DragLeaveEvent, (_, _) => ShowDropTarget(false));
        AddRootHandler(DragDrop.DropEvent, OnModelDrop);

        _player = new DispatcherTimer();
        _player.Tick += (_, _) => _frame.Value = _frame.Value >= _frame.Maximum ? 0 : _frame.Value + 1;

        Load(_lastRender, _lastFrames);
        _userPresets = PresetWorkflow.Load(this, () => ModelPresets.Load(PresetPath));
        FillPresets(null);
        _preset.SelectionChanged += (_, _) =>
        {
            if (_syncing || _preset.SelectedItem is not ComboBoxItem { Tag: ModelPreset p }) return;
            Load(p.Render, p.Frames);
            _deletePreset.IsEnabled = !p.BuiltIn;
        };

        _size.Changed += (_, _) => Sync();
        foreach (var n in new[] { _yaw, _pitch, _roll, _zoom, _fov, _lightYaw, _lightPitch, _ambient, _light, _steps, _turnFrames, _fps, _maxFrames,
                     _colors, _crease, _colorEdge, _outlineWidth, _darken, _hueShift, _edgeLight })
            n.ValueChanged += (_, _) => Sync();
        foreach (var c in new[] { _projection, _smooth, _mode, _clip, _outlineColorMode, _outlineObjects }) c.SelectionChanged += (_, _) => Sync();
        foreach (var c in new[] { _textures, _hardAlpha, _outer, _outside, _inner, _creaseOn, _colorEdgeOn, _dominant, _strays, _cleanCorners,
                     _dither, _stableShade, _stableLines, _edgeLightOn })
            c.IsCheckedChanged += (_, _) => Sync();
        _freeTurn.IsCheckedChanged += (_, _) =>
        {
            // 막대 자리를 같은 각도로 옮긴다(프레임 k ↔ k × 360 / N°)
            int n = Math.Max(1, (int)_turnFrames.NumValue());
            double target = _freeTurn.On() ? Math.Round(_frame.Value * 360.0 / n) % 360 : Math.Round(_frame.Value * n / 360.0) % n;
            Sync();
            _frame.Value = Math.Min(target, _frame.Maximum);
        };
        _lightDepth.PropertyChanged += (_, e) =>
        {
            if (e.Property == RangeBase.ValueProperty && !_syncing) SetLightDepth(_lightDepth.Value);
        };
        _frame.PropertyChanged += (_, e) =>
        {
            if (e.Property != RangeBase.ValueProperty) return;
            _turnAngle.Text = $"{_frame.Value:0}°";
            Schedule();
        };
        Closed += (_, _) =>
        {
            _player.Stop();
            _renderCts?.Cancel();
        };
        Sync();
    }

    /// <summary>자유 회전 중인지(돌려 보기이고 '자유 회전'을 켬).</summary>
    private bool FreeTurn => _freeTurn.On() && (ModelFrameMode)Math.Clamp(_mode.SelectedIndex, 0, 2) == ModelFrameMode.Turntable;

    /// <summary>고른 그리기 설정.</summary>
    public ModelRenderSettings RenderSettings => new()
    {
        Width = _size.Size.Width,
        Height = _size.Size.Height,
        Yaw = (float)_yaw.NumValue(),
        Pitch = (float)_pitch.NumValue(),
        Roll = (float)_roll.NumValue(),
        Projection = _projection.SelectedIndex == 1 ? ModelProjection.Perspective : ModelProjection.Orthographic,
        FieldOfView = (float)_fov.NumValue(),
        Zoom = (float)_zoom.NumValue() / 100f,
        LightYaw = (float)_lightYaw.NumValue(),
        LightPitch = (float)_lightPitch.NumValue(),
        LightBack = _lightBehind,
        Ambient = (float)_ambient.NumValue() / 100f,
        LightStrength = (float)_light.NumValue() / 100f,
        ShadeSteps = (int)_steps.NumValue() == 1 ? 0 : (int)_steps.NumValue(),
        ShadeDither = _dither.On(),
        StableShading = _stableShade.On(),
        HueShift = (float)_hueShift.NumValue() / 100f,
        Supersample = SmoothLevels[Math.Clamp(_smooth.SelectedIndex, 0, SmoothLevels.Length - 1)],
        DominantSamples = _dominant.On(),
        Textures = _textures.On(),
        HardAlpha = _hardAlpha.On(),
        Colors = (int)_colors.NumValue() == 1 ? 2 : (int)_colors.NumValue(),
        RemoveStrayPixels = _strays.On(),
        OutlineOuter = _outer.On(),
        OutlineOutside = _outside.On(),
        OutlineInner = _inner.On(),
        OutlineCrease = _creaseOn.On() ? (float)_crease.NumValue() : 0,
        OutlineColorEdge = _colorEdgeOn.On() ? (float)_colorEdge.NumValue() : 0,
        OutlineObjects = (ModelOutlineObjects)Math.Max(0, _outlineObjects.SelectedIndex),
        OutlineWidth = (int)_outlineWidth.NumValue(),
        OutlineColorMode = _outlineColorMode.SelectedIndex == 1 ? ModelOutlineColor.Darken : ModelOutlineColor.Fixed,
        OutlineColor = _outlineColorValue,
        OutlineDarken = (float)_darken.NumValue() / 100f,
        OutlineCleanCorners = _cleanCorners.On(),
        EdgeHighlight = _edgeLightOn.On() ? (float)_edgeLight.NumValue() / 100f : 0,
        StableLines = _stableLines.On(),
    };

    /// <summary>고른 프레임 설정.</summary>
    public ModelFrameOptions FrameOptions => new()
    {
        Mode = (ModelFrameMode)Math.Clamp(_mode.SelectedIndex, 0, 2),
        TurntableFrames = (int)_turnFrames.NumValue(),
        Animation = Math.Max(0, _clip.SelectedIndex),
        Fps = (double)_fps.NumValue(),
        MaxFrames = (int)_maxFrames.NumValue(),
    };

    /// <summary>창을 닫을 때(가져오기) 고른 설정을 다음 모델의 처음 값으로 기억한다.</summary>
    public void Remember()
    {
        _lastRender = RenderSettings;
        _lastFrames = FrameOptions;
    }

    /// <summary>그릴 장면(불러온 애니메이션까지 붙은 것 — 가져오기는 이 장면으로 그린다). 모델을 연 뒤에만(가져오기 단추가 그때 켜짐).</summary>
    public ModelScene Scene => _scene ?? throw new InvalidOperationException("no model");

    /// <summary>모델(파일에서 읽었거나 앱에서 만든 장면)이 있는지.</summary>
    public bool HasModel => _scene is not null;

    /// <summary>지금 연 모델 파일(모델 없이 열고 아직 고르지 않았으면 null).</summary>
    public string? ModelPath { get; private set; }

    // ───────────── 모델 열기·끌어 놓기 ─────────────

    /// <summary>끌어 온 것 중 첫 3D 모델 파일.</summary>
    private static string? DroppedModel(DragEventArgs e)
        => e.DataTransfer.TryGetFiles()?.Select(f => f.TryGetLocalPath()).OfType<string>().FirstOrDefault(ModelLoader.IsModelFile);

    private void OnModelDragOver(object? sender, DragEventArgs e)
    {
        e.Handled = true;
        bool ok = DroppedModel(e) is not null;
        e.DragEffects = ok ? DragDropEffects.Copy : DragDropEffects.None;
        ShowDropTarget(ok);
    }

    private void OnModelDrop(object? sender, DragEventArgs e)
    {
        e.Handled = true;
        ShowDropTarget(false);
        if (DroppedModel(e) is not { } path) return;
        e.DragEffects = DragDropEffects.Copy;
        // 끌어 놓기가 끝난 뒤에 읽는다(진행 창이 끌기 도중에 뜨지 않게)
        Dispatcher.UIThread.Post(() => LoadModel(path));
    }

    /// <summary>끌어 오는 중이면 미리보기 위에 안내를 강조 테두리로 보인다(모델이 있으면 그 위에 잠깐 덮음).</summary>
    private void ShowDropTarget(bool on)
    {
        _dropHint.BorderBrush = on ? AppTheme.AccentBrush : null;
        _dropHint.IsVisible = on || _scene is null;
    }

    /// <summary>'모델 열기…': 3D 모델 파일을 골라 읽는다.</summary>
    private void PickModel()
    {
        var paths = Ui.OpenFiles(this, UiStrings.Model_OpenModel, _folder,
            new FileFilter(MainStrings.Open_FilterModels, MediaFormats.Patterns(MediaFormats.ModelExtensions)));
        if (paths.Count > 0) LoadModel(paths[0]);
    }

    /// <summary>모델 파일을 읽어(진행 창) 지금 모델로 바꾼다 — 설정은 그대로, 애니메이션 목록·요약·주의 사항·미리보기만 새 모델로. 읽지 못하면 알리고 그대로.</summary>
    private void LoadModel(string path)
    {
        var name = Path.GetFileName(path);
        ModelScene? scene;
        try
        {
            scene = ProgressDialog<ModelScene>.Run(this, UiStrings.Model_LoadingTitle, UiStrings.FormatModel_Loading(name: name), 0, (_, _) => ModelLoader.Load(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {
            Ui.Error(this, MainStrings.FormatMessage_358(full: path, message: ex.Message));
            return;
        }
        if (scene is null) return;
        UseScene(scene, path);
    }

    /// <summary>
    /// 앱에서 만든 장면(픽셀로 3D 만들기 → 3D로 그리기)으로 바꾸고 그 창의 그리기 설정·맞춤 범위로 시작한다(<see cref="ApplyLook"/>).
    /// 파일이 없으므로 <see cref="ModelPath"/>는 null, 장면 이름으로 부른다. 이미 열린 창이면 보던 모델 대신 이 장면.
    /// </summary>
    public void ShowScene(ModelScene scene, ModelRenderSettings look, ModelBounds fit)
    {
        UseScene(scene, null);
        ApplyLook(look, fit);
    }

    /// <summary>지금 모델을 바꾼다 — 설정은 그대로, 애니메이션 목록·요약·주의 사항·미리보기만 새 모델로. 파일(<paramref name="path"/>)이면 맞춤 범위는 모델 범위로 돌린다.</summary>
    private void UseScene(ModelScene scene, string? path)
    {
        StopPlay();
        SetScene(scene, resetColors: true);
        ModelPath = path;
        _fileName = path is null ? scene.Name : Path.GetFileName(path);
        if (path is not null)
        {
            _folder = Path.GetDirectoryName(path);
            FitOverride = null;
        }
        _posed = null;
        FillClips(0);
        ShowModelState();
        Sync();
    }

    /// <summary>모델 유무에 맞춰 요약·주의 사항·끌어 놓기 안내·가져오기·애니메이션 불러오기 단추를 맞춘다.</summary>
    private void ShowModelState()
    {
        UpdateSummary();
        var warnings = _scene?.Warnings.Distinct().ToList() ?? [];
        _warnings.Text = warnings.Count > 0 ? UiStrings.FormatModel_Warnings(list: string.Join(" · ", warnings)) : "";
        _warnings.IsVisible = warnings.Count > 0;
        ShowDropTarget(false);
        OkButton.IsEnabled = _importAnim.IsEnabled = _scene is not null;
    }

    private void UpdateSummary() => _summary.Text = _scene is not { } scene ? UiStrings.Model_NoModel
        : UiStrings.FormatModel_Summary(name: _fileName, triangles: CountTriangles(scene), materials: scene.Materials.Count, animations: scene.Animations.Count);

    /// <summary>애니메이션 목록을 지금 장면으로 다시 채우고 <paramref name="select"/>번을 고른다. 애니메이션이 있으면 프레임 방식에 '애니메이션'을 더한다.</summary>
    private void FillClips(int select)
    {
        bool was = _syncing;
        _syncing = true;
        _clip.Items.Clear();
        int count = _scene?.Animations.Count ?? 0;
        for (int i = 0; i < count; i++)
        {
            var a = _scene!.Animations[i];
            var seconds = a.Duration.ToString("0.##");
            _clip.Items.Add(string.IsNullOrWhiteSpace(a.Name)
                ? UiStrings.FormatModel_ClipUnnamed(number: i + 1, seconds: seconds)
                : UiStrings.FormatModel_ClipNamed(name: a.Name, seconds: seconds));
        }
        if (count > 0)
        {
            _clip.SelectedIndex = Math.Clamp(select, 0, count - 1);
            if (_mode.ItemCount < 3) _mode.Items.Add(UiStrings.Model_ModeAnimation);
        }
        else if (_mode.ItemCount >= 3)
        {
            // 애니메이션 없는 모델로 바꿈: 그 방식을 빼고(골라 두었으면 한 장으로)
            if (_mode.SelectedIndex == (int)ModelFrameMode.Animation) _mode.SelectedIndex = (int)ModelFrameMode.Still;
            _mode.Items.RemoveAt((int)ModelFrameMode.Animation);
        }
        _syncing = was;
    }

    /// <summary>
    /// '불러오기…': 고른 FBX·glTF 파일들의 애니메이션을 뼈 이름이 같은 뼈에 붙인다(<see cref="ModelAnimationImport.Attach"/> — 믹사모의 Without Skin FBX 등).
    /// 하나라도 붙으면 프레임 방식을 애니메이션으로 바꾸고 처음 붙인 애니메이션을 고른다. 못 붙인 파일과 주의 사항은 한 번에 알린다.
    /// </summary>
    private void ImportAnimations()
    {
        var paths = Ui.OpenFiles(this, UiStrings.Model_ImportAnimation, _folder,
            new FileFilter(MainStrings.Open_FilterModels, MediaFormats.Patterns(MediaFormats.ModelExtensions)));
        if (paths.Count == 0) return;
        if (_baseScene is not { } scene) return;
        int first = scene.Animations.Count;
        // 파일 읽기·붙이기는 진행 창을 띄워 다른 스레드에서(모델 열기와 같이 — 큰 파일에도 창이 멈추지 않음). 취소하거나 그새 모델이 바뀌었으면 그대로.
        var import = ProgressDialog<AttachedAnimations>.Run(this, UiStrings.Model_LoadingTitle,
            UiStrings.FormatModel_Loading(name: string.Join(", ", paths.Select(p => Path.GetFileName(p)))), 0, (_, ct) => AttachAnimations(scene, paths, ct));
        if (import is null || !ReferenceEquals(_baseScene, scene)) return;
        if (import.Added > 0)
        {
            SetScene(import.Scene, resetColors: false);
            _posed = null;
            FillClips(first);
            _mode.SelectedIndex = (int)ModelFrameMode.Animation;
            UpdateSummary();
            Sync();
        }
        if (import.Notes.Count > 0 || import.Added == 0)
            Ui.Warn(this, UiStrings.FormatModel_ImportAnimationResult(added: import.Added, files: paths.Count) + (import.Notes.Count > 0 ? "\n\n" + string.Join("\n", import.Notes) : ""));
    }

    /// <summary>'불러오기…' 결과: 애니메이션을 붙인 장면, 붙인 수, 파일별 알림.</summary>
    private sealed record AttachedAnimations(ModelScene Scene, int Added, List<string> Notes);

    /// <summary><paramref name="paths"/>의 애니메이션을 차례로 <paramref name="scene"/>에 붙인다(읽지 못한 파일은 알림에 남기고 넘어감).</summary>
    private static AttachedAnimations AttachAnimations(ModelScene scene, IReadOnlyList<string> paths, CancellationToken ct)
    {
        var notes = new List<string>();
        int added = 0;
        foreach (var path in paths)
        {
            ct.ThrowIfCancellationRequested();
            var name = Path.GetFileName(path);
            try
            {
                var source = ModelLoader.LoadAnimations(path);
                var result = ModelAnimationImport.Attach(scene, source, Path.GetFileNameWithoutExtension(path));
                scene = result.Scene;
                added += result.Added;
                foreach (var w in result.Warnings.Distinct()) notes.Add(name + ": " + w);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                notes.Add(name + ": " + ex.Message);
            }
        }
        return new AttachedAnimations(scene, added, notes);
    }

    /// <summary>
    /// 다른 창에서 정한 그리기 설정(크기·보는 각도·빛·밝기·픽셀 다듬기·외곽선 — 픽셀로 3D 만들기 → 3D로 그리기)으로 바꾸고,
    /// <paramref name="fit"/>이 있으면 모델 범위 대신 그 범위에 카메라를 맞춘다(그 창 미리보기와 같은 그림). 프레임 설정은 그대로.
    /// </summary>
    public void ApplyLook(ModelRenderSettings look, ModelBounds? fit = null)
    {
        ArgumentNullException.ThrowIfNull(look);
        FitOverride = fit;
        _posed = null;
        Load(look, FrameOptions);
    }

    /// <summary>3D 오브젝트 레이어용으로 연 창(<see cref="ForLayer"/>) — 한 장(멈춘 모습)만 그린다.</summary>
    private bool _forLayer;

    /// <summary>
    /// 3D 오브젝트 레이어용으로 쓴다: 가져오기 단추 글을 <paramref name="okText"/>로 바꾸고, 프레임 줄(방식·돌려 보기·애니메이션·초당 프레임)을 숨겨
    /// 한 장(멈춘 모습)으로만 미리 본다 — 움직임은 레이어의 프레임마다 변형으로 준다.
    /// </summary>
    public void ForLayer(string okText)
    {
        _forLayer = true;
        OkButton.Content = okText;
        // 글이 길어도 잘리지 않게(기본 단추는 너비가 정해져 있음)
        OkButton.Width = double.NaN;
        OkButton.MinWidth = 90;
        _mode.SelectedIndex = (int)ModelFrameMode.Still;
        foreach (var c in new Control[] { _mode, _turnFrames, _clip, _fps })
        {
            // 줄의 내용 칸(Ui.Row로 묶였으면 그 묶음)과 같은 줄의 이름 칸을 숨긴다
            Control cell = c;
            while (cell.Parent is Control parent and not Grid) cell = parent;
            if (cell.Parent is not Grid grid) continue;
            int row = Grid.GetRow(cell);
            foreach (var child in grid.Children)
                if (Grid.GetRow(child) == row) child.IsVisible = false;
        }
    }

    /// <summary>카메라를 맞출 범위(null = 모델의 모든 자세를 담는 범위 — <see cref="ModelFrames.Fit"/>).</summary>
    public ModelBounds? FitOverride { get; private set; }

    /// <summary>값을 모두 칸에 넣는다(프리셋·처음 값 — 애니메이션 방식인데 이 모델에 애니메이션이 없으면 한 장).</summary>
    private void Load(ModelRenderSettings r, ModelFrameOptions f)
    {
        _syncing = true;
        static decimal Clamp(NumericUpDown n, double v) => Math.Clamp((decimal)v, n.Minimum, n.Maximum);
        _size.Size = new PixelSize((int)r.Width, (int)r.Height);
        _yaw.Value = Clamp(_yaw, r.Yaw);
        _pitch.Value = Clamp(_pitch, r.Pitch);
        _roll.Value = Clamp(_roll, r.Roll);
        _projection.SelectedIndex = r.Projection == ModelProjection.Perspective ? 1 : 0;
        _fov.Value = Clamp(_fov, r.FieldOfView);
        _zoom.Value = Clamp(_zoom, Math.Round(r.Zoom * 100));
        double lightYaw = r.LightYaw;
        bool lightBack = r.LightBack;
        if (lightYaw > 90) { lightYaw = 180 - lightYaw; lightBack = !lightBack; }
        if (lightYaw < -90) { lightYaw = -180 - lightYaw; lightBack = !lightBack; }
        _lightYaw.Value = Clamp(_lightYaw, lightYaw);
        _lightPitch.Value = Clamp(_lightPitch, r.LightPitch);
        _lightBehind = lightBack;
        _ambient.Value = Clamp(_ambient, Math.Round(r.Ambient * 100));
        _light.Value = Clamp(_light, Math.Round(r.LightStrength * 100));
        _steps.Value = Clamp(_steps, r.ShadeSteps);
        _smooth.SelectedIndex = Math.Max(0, Array.IndexOf(SmoothLevels, r.Supersample));
        _textures.IsChecked = r.Textures;
        _dominant.IsChecked = r.DominantSamples;
        _hardAlpha.IsChecked = r.HardAlpha;
        _strays.IsChecked = r.RemoveStrayPixels;
        _colors.Value = Clamp(_colors, r.Colors);
        _outer.IsChecked = r.OutlineOuter;
        _outside.IsChecked = r.OutlineOutside;
        _inner.IsChecked = r.OutlineInner;
        _creaseOn.IsChecked = r.OutlineCrease > 0;
        if (r.OutlineCrease > 0) _crease.Value = Clamp(_crease, r.OutlineCrease);
        _colorEdgeOn.IsChecked = r.OutlineColorEdge > 0;
        if (r.OutlineColorEdge > 0) _colorEdge.Value = Clamp(_colorEdge, r.OutlineColorEdge);
        _outlineObjects.SelectedIndex = (int)r.OutlineObjects;
        _outlineWidth.Value = Clamp(_outlineWidth, r.OutlineWidth);
        _outlineColorMode.SelectedIndex = r.OutlineColorMode == ModelOutlineColor.Darken ? 1 : 0;
        SetOutlineColor(r.OutlineColor);
        _darken.Value = Clamp(_darken, Math.Round(r.OutlineDarken * 100));
        _cleanCorners.IsChecked = r.OutlineCleanCorners;
        _dither.IsChecked = r.ShadeDither;
        _stableShade.IsChecked = r.StableShading;
        _hueShift.Value = Clamp(_hueShift, Math.Round(r.HueShift * 100));
        _edgeLightOn.IsChecked = r.EdgeHighlight > 0;
        if (r.EdgeHighlight > 0) _edgeLight.Value = Clamp(_edgeLight, Math.Round(r.EdgeHighlight * 100));
        _stableLines.IsChecked = r.StableLines;
        var mode = _forLayer || f.Mode == ModelFrameMode.Animation && (_scene?.Animations.Count ?? 0) == 0 ? ModelFrameMode.Still : f.Mode;
        _mode.SelectedIndex = (int)mode;
        _turnFrames.Value = Clamp(_turnFrames, f.TurntableFrames);
        _fps.Value = Clamp(_fps, f.Fps);
        _maxFrames.Value = Clamp(_maxFrames, f.MaxFrames);
        _syncing = false;
        Sync();
    }

    /// <summary>프리셋 목록: 기본 제공 뒤에 저장한 것. <paramref name="select"/> 이름이 있으면 그것을 고른 채로(값은 바꾸지 않음).</summary>
    private void FillPresets(string? select)
    {
        _syncing = true;
        _preset.Items.Clear();
        foreach (var p in ModelPresets.BuiltIns.Concat(_userPresets))
        {
            var item = new ComboBoxItem { Content = p.Name, Tag = p };
            _preset.Items.Add(item);
            if (p.Name == select) _preset.SelectedItem = item;
        }
        _deletePreset.IsEnabled = _preset.SelectedItem is ComboBoxItem { Tag: ModelPreset { BuiltIn: false } };
        _syncing = false;
    }

    /// <summary>지금 값을 이름 붙여 저장한다(같은 이름의 저장한 프리셋은 덮어씀, 기본 제공 이름은 알리고 다시 물음).</summary>
    private void SavePreset()
    {
        string suggestion = _preset.SelectedItem is ComboBoxItem { Tag: ModelPreset { BuiltIn: false } current } ? current.Name : "";
        if (PresetWorkflow.AskName(this, UiStrings.Model_PresetSave, UiStrings.Model_PresetName, suggestion,
                n => ModelPresets.BuiltIns.Any(b => b.Name == n) ? UiStrings.Model_PresetBuiltInName : null, _userPresets.Select(p => p.Name)) is not { } name) return;
        var preset = new ModelPreset { Name = name, Render = RenderSettings, Frames = FrameOptions with { Animation = 0 } };
        StorePresets(_userPresets.Where(p => p.Name != name).Append(preset).ToList(), name);
    }

    private void DeletePreset()
    {
        if (_preset.SelectedItem is not ComboBoxItem { Tag: ModelPreset { BuiltIn: false } current }) return;
        if (!PresetWorkflow.ConfirmDelete(this, UiStrings.FormatModel_PresetDeleteAsk(name: current.Name), UiStrings.Model_PresetDelete)) return;
        StorePresets(_userPresets.Where(p => p.Name != current.Name).ToList(), null);
    }

    /// <summary>저장한 프리셋 목록을 파일에 쓰고(못 쓰면 알리고 그대로 둠) 목록 칸을 다시 채운다(<paramref name="select"/>를 고른 채로).</summary>
    private void StorePresets(List<ModelPreset> list, string? select)
    {
        if (!PresetWorkflow.TrySave(this, () => ModelPresets.Save(PresetPath, list))) return;
        _userPresets = list;
        FillPresets(select);
    }

    private void PickOutlineColor()
    {
        if (Ui.PickColor(this, _outlineColorValue, UiStrings.Model_OutlineColorPick) is { } c)
        {
            SetOutlineColor(c.WithAlpha(255));
            Sync();
        }
    }

    private void SetOutlineColor(Color32 c)
    {
        _outlineColorValue = c;
        _outlineColor.Content = new Border
        {
            Width = 28,
            Height = 14,
            CornerRadius = new CornerRadius(2),
            BorderBrush = AppTheme.BorderBrush,
            BorderThickness = new Thickness(1),
            Background = new SolidColorBrush(c.ToColor()),
        };
    }

    private static decimal Wrap(double degrees)
    {
        degrees %= 360;
        if (degrees > 180) degrees -= 360;
        if (degrees < -180) degrees += 360;
        return (decimal)Math.Round(degrees, 1);
    }

    private static int CountTriangles(ModelScene scene)
    {
        long n = 0;
        foreach (var node in scene.Nodes)
            if (node.Mesh >= 0 && node.Mesh < scene.Meshes.Count)
                foreach (var p in scene.Meshes[node.Mesh].Primitives) n += p.Indices.Length / 3;
        return (int)Math.Min(n, int.MaxValue);
    }

    private void Sync()
    {
        if (_syncing) return;
        _syncing = true;
        var mode = (ModelFrameMode)Math.Clamp(_mode.SelectedIndex, 0, 2);
        _turnFrames.IsEnabled = _freeTurn.IsEnabled = mode == ModelFrameMode.Turntable;
        _clip.IsEnabled = _fps.IsEnabled = _maxFrames.IsEnabled = mode == ModelFrameMode.Animation;
        _fov.IsEnabled = _projection.SelectedIndex == 1;
        bool outline = _outer.On() || _inner.On() || _creaseOn.On() || _colorEdgeOn.On() || _outlineObjects.SelectedIndex > 0;
        _outside.IsEnabled = _outer.On();
        _crease.IsEnabled = _creaseOn.On();
        _colorEdge.IsEnabled = _colorEdgeOn.On();
        _outlineWidth.IsEnabled = _outlineColorMode.IsEnabled = outline;
        _outlineColor.IsEnabled = outline && _outlineColorMode.SelectedIndex == 0;
        _darken.IsEnabled = outline && _outlineColorMode.SelectedIndex == 1;
        _cleanCorners.IsEnabled = outline && !(_outer.On() && _outlineWidth.NumValue() > 1);
        _dominant.IsEnabled = _smooth.SelectedIndex > 0;
        _strays.IsEnabled = _colors.NumValue() > 0;
        bool banded = _steps.NumValue() >= 2;
        _dither.IsEnabled = banded;
        _stableShade.IsEnabled = banded && mode == ModelFrameMode.Animation;
        _stableLines.IsEnabled = outline && mode == ModelFrameMode.Animation;
        _edgeLight.IsEnabled = _edgeLightOn.On();
        var o = FrameOptions;
        IReadOnlyList<ModelFrame> frames = _scene is null ? [] : ModelFrames.Plan(_scene, o);
        bool free = FreeTurn;
        _frame.Maximum = free ? 359 : Math.Max(0, frames.Count - 1);
        if (_frame.Value > _frame.Maximum) _frame.Value = _frame.Maximum;
        _frame.IsEnabled = _play.IsEnabled = free || frames.Count > 1;
        if (!free && frames.Count <= 1) StopPlay();
        _player.Interval = TimeSpan.FromMilliseconds(free ? FreeTurnTickMs : ModelFrames.DurationMs(o));
        _turnAngle.IsVisible = free;
        _turnAngle.Text = $"{_frame.Value:0}°";
        var r = RenderSettings;
        _preview.SetOrientation(r);
        SyncLightPlane(r);
        _preview.SetLightPlane(_lightPlane, _lightFraction, _lightTurn);
        _lightDepth.Value = _lightPlane;
        // 막대는 원기둥 위 앞뒤 자리, 숫자는 빛이 정면에서 실제로 돌아간 각도
        _lightDepthValue.Text = $"{LightDepthOf(r):0}°";
        _estimate.Text = _scene is null ? "" : UiStrings.FormatModel_Estimate(frames: frames.Count, width: r.Width, height: r.Height, ms: ModelFrames.DurationMs(o));
        _syncing = false;
        Schedule();
    }

    /// <summary>빛이 정면(카메라 쪽)에서 몇 도 돌아가 있는지: 0° = 정면, 90° = 옆, 180° = 정뒤(빛 가로·세로·뒤쪽 여부로 잼).</summary>
    private static double LightDepthOf(ModelRenderSettings r)
    {
        double ly = r.LightYaw * Math.PI / 180, lp = r.LightPitch * Math.PI / 180;
        double z = (r.LightBack ? -1 : 1) * Math.Cos(ly) * Math.Cos(lp);
        return Math.Acos(Math.Clamp(z, -1, 1)) * 180 / Math.PI;
    }

    /// <summary>
    /// 빛이 원기둥 자리(<see cref="PlaceLight"/>)가 아닌 곳에서 바뀌었으면(숫자 칸·프리셋·처음 값) 그 빛 방향의 원기둥 자리로 맞춘다
    /// (<see cref="ModelPreview.LightPlace"/> — 옆에 가까우면 해를 테두리에, 앞·뒤에 가까우면 막대를 끝에).
    /// </summary>
    private void SyncLightPlane(ModelRenderSettings r)
    {
        var now = (_lightYaw.NumValue(), _lightPitch.NumValue(), _lightBehind);
        if (now == _placed) return;
        _placed = now;
        var (plane, fraction, turn) = ModelPreview.LightPlace(r.LightYaw, r.LightPitch, r.LightBack);
        _lightPlane = plane;
        _lightFraction = fraction;
        if (turn is { } t) _lightTurn = t;
    }

    /// <summary>앞뒤 막대: 빛을 원기둥 위 앞뒤 <paramref name="degrees"/>(0 = 앞 끝, 90 = 옆, 180 = 뒤 끝)로 옮긴다 — 노란 원과 해 자리는 그대로.</summary>
    private void SetLightDepth(double degrees)
    {
        _lightPlane = Math.Clamp(degrees, 0, 180);
        PlaceLight();
    }

    /// <summary>
    /// 해 손잡이: 노란 원(늘 같은 크기)을 평면으로 보고 그 안 아무 데나 놓는다(<paramref name="x"/>·<paramref name="y"/> = 노란 원 반지름으로 나눈 화면 자리, 오른쪽·위 +).
    /// 원 밖으로 끌면 테두리에 붙는다. 앞뒤는 막대가 정한다.
    /// </summary>
    private void MoveLight(double x, double y)
    {
        ModelPreview.MoveSun(x, y, ref _lightFraction, ref _lightTurn);
        PlaceLight();
    }

    /// <summary>빛을 원기둥 자리(앞뒤 <see cref="_lightPlane"/>, 원 안 <see cref="_lightFraction"/>·<see cref="_lightTurn"/>) 쪽으로 두고 빛 가로·세로 값과 뒤쪽 여부를 맞춘다.</summary>
    private void PlaceLight()
    {
        // 옆 높이에서 원 가운데는 모델 가운데라 방향이 없다 — 그대로 둔다.
        if (ModelPreview.LightAngles(_lightPlane, _lightFraction, _lightTurn) is not { } angles) return;
        var (yaw, pitch, back) = angles;
        _syncing = true;
        _lightYaw.Value = Math.Clamp((decimal)Math.Round(yaw, 1), _lightYaw.Minimum, _lightYaw.Maximum);
        _lightPitch.Value = Math.Clamp((decimal)Math.Round(pitch, 1), _lightPitch.Minimum, _lightPitch.Maximum);
        _lightBehind = back;
        _placed = (_lightYaw.NumValue(), _lightPitch.NumValue(), _lightBehind);
        _syncing = false;
        Sync();
    }

    /// <summary>
    /// 미리보기를 다시 그리게 한다. 같은 틱의 변경은 한 번으로 모으고, 그리는 중이면 끝난 뒤 지금 값으로 한 번 더 그린다
    /// (그리던 것을 버리지 않아 끄는 동안에도 끝난 그림이 계속 나온다 — 끄기마다 처음부터 다시 그리면 손을 멈출 때까지 아무것도 안 보임).
    /// </summary>
    private void Schedule()
    {
        if (_renderQueued) return;
        _renderQueued = true;
        Dispatcher.UIThread.Post(() =>
        {
            _renderQueued = false;
            if (_rendering) _renderAgain = true;
            else RenderPreview();
        }, DispatcherPriority.Background);
    }

    /// <summary>
    /// 지금 설정·프레임 막대 자리의 프레임을 다른 스레드에서 그려 미리보기에 보인다. 원본 칸은 미리보기를 끄는 동안 2×2 표본(가볍게),
    /// 아니면 4×4 표본으로 그린다(놓으면 <see cref="ModelPreview.DragEnded"/>로 다시 그림).
    /// </summary>
    private void RenderPreview()
    {
        if (_scene is not { } scene) return;
        _renderCts ??= new CancellationTokenSource();
        var cts = _renderCts;
        var options = FrameOptions;
        var settings = RenderSettings;
        int index = (int)_frame.Value;
        bool free = FreeTurn;
        int originalSamples = _preview.Dragging ? 2 : 4;
        var fitOverride = FitOverride;
        var posed = _posed is { } p && p.Options == options && ReferenceEquals(p.Scene, scene) ? p : ((ModelScene, ModelFrameOptions, IReadOnlyList<ModelFrame>, PosedMesh[], ModelBounds)?)null;
        _rendering = true;
        Task.Run(() =>
        {
            string? error = null;
            (ModelScene, ModelFrameOptions, IReadOnlyList<ModelFrame>, PosedMesh[], ModelBounds)? done = null;
            PixelImage? original = null, image = null;
            Color32[] albedo = [];
            ModelRenderSettings view = settings;
            IReadOnlyList<Color32> used = [];
            int usedCount = 0;
            try
            {
                var (s, o, frames, poses, fit) = posed ?? Pose(scene, options, fitOverride, cts.Token);
                var (pixel, originalLayers, shown) = RenderFrame(poses, frames, fit, settings, index, free, PreviewSide, originalSamples, cts.Token);
                view = shown;
                image = pixel;
                (used, usedCount) = UsedColors(image);
                original = originalLayers.Image;
                // 쓰인 곳 표시용: 덮인 픽셀만 바탕 색, 나머지는 투명
                albedo = originalLayers.Albedo;
                for (int k = 0; k < albedo.Length; k++)
                    if (originalLayers.Coverage[k] < 128) albedo[k] = Color32.Transparent;
                done = (s, o, frames, poses, fit);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex) when (ex is InvalidDataException or ArgumentException or InvalidOperationException)
            {
                error = ex.Message;
            }
            Dispatcher.UIThread.Post(() =>
            {
                _rendering = false;
                if (cts.IsCancellationRequested) return;
                if (error is not null) _estimate.Text = error;
                if (done is { } d && original is not null && image is not null)
                {
                    // 그리는 동안 맞춤 범위가 바뀌었으면(ApplyLook) 옛 범위의 자세는 남기지 않는다(그림만 보이고 곧 다시 그림).
                    if (fitOverride == FitOverride) _posed = d;
                    _preview.SetOrientation(view);
                    _lastOriginal = original;
                    _lastPixel = image;
                    _lastAlbedo = albedo;
                    ShowPreviewImages();
                    _usedColors.SetColors(used);
                    _usedLabel.Text = string.Format(System.Globalization.CultureInfo.CurrentCulture, UiStrings.Model_UsedColors, usedCount);
                    _usedRow.IsVisible = true;
                }
                if (_renderAgain)
                {
                    _renderAgain = false;
                    RenderPreview();
                }
            });
        });
    }

    /// <summary>미리보기 원본 칸의 긴 변(DIP = 그리는 픽셀).</summary>
    private const int PreviewSide = 330;

    /// <summary>
    /// 프레임 막대 자리 <paramref name="index"/>의 자세를 그린다: 픽셀 결과(출력 크기·픽셀 다듬기·외곽선 그대로)와, 같은 자세·카메라·빛으로 출력 다듬기 전에
    /// 긴 변 <paramref name="smoothSide"/>로 따로 부드럽게 그린 원본 층(긴 변을 제한해 큰 출력 크기에서도 비용이 일정). 자유 회전이면 첫 자세를 막대 각도(°)만큼 돌려 본다
    /// (돌려 보기 자세는 모두 같음). 돌려준 보기 설정은 그 프레임의 가로 각도를 더한 것.
    /// </summary>
    private static (PixelImage Pixel, ModelRenderLayers Original, ModelRenderSettings View) RenderFrame(PosedMesh[] poses, IReadOnlyList<ModelFrame> frames, ModelBounds fit,
        ModelRenderSettings settings, int index, bool free, int smoothSide, int originalSamples, CancellationToken ct)
    {
        int i = free ? 0 : Math.Clamp(index, 0, frames.Count - 1);
        var view = settings with { Yaw = settings.Yaw + (free ? index : frames[i].YawOffset) };
        var pixel = ModelRenderer.Render(poses[i], view, fit, ct);
        double scale = (double)smoothSide / Math.Max(settings.Width, settings.Height);
        var original = ModelRenderer.RenderLayers(poses[i], view with
        {
            Width = Math.Max(1, (int)Math.Round(settings.Width * scale)), Height = Math.Max(1, (int)Math.Round(settings.Height * scale)),
            Supersample = originalSamples, ShadeSteps = 0, DominantSamples = false, HueShift = 0, EdgeHighlight = 0,
            HardAlpha = false, Colors = 0, OutlineOuter = false, OutlineInner = false, OutlineCrease = 0, OutlineColorEdge = 0,
            OutlineObjects = ModelOutlineObjects.Off,
        }, fit, ct);
        return (pixel, original, view);
    }

    private static (ModelScene, ModelFrameOptions, IReadOnlyList<ModelFrame>, PosedMesh[], ModelBounds) Pose(ModelScene scene, ModelFrameOptions options,
        ModelBounds? fit, CancellationToken ct)
    {
        var frames = ModelFrames.Plan(scene, options);
        var poses = ModelFrames.Pose(scene, frames, ct);
        return (scene, options, frames, poses, fit ?? ModelFrames.Fit(poses));
    }

    /// <summary>그림에 쓴 색(완전히 투명한 픽셀은 빼고): 많이 쓴 색부터 앞 <see cref="MaxShownColors"/>개와 전체 색 수.</summary>
    private static (IReadOnlyList<Color32> Colors, int Count) UsedColors(PixelImage image)
    {
        var counts = new Dictionary<Color32, int>();
        foreach (var c in image.Pixels)
            if (c.A > 0) counts[c] = counts.GetValueOrDefault(c) + 1;
        return ([.. counts.OrderByDescending(p => p.Value).Take(MaxShownColors).Select(p => p.Key)], counts.Count);
    }

    // ───────────── 원본 모델 색(쓰인 곳 표시·바꾸기) ─────────────

    /// <summary>읽은 장면을 바꾼다. <paramref name="resetColors"/>면 색 바꾸기·쓰인 곳 표시를 비우고, 아니면 새 장면에 없는 색만 뺀다.</summary>
    private void SetScene(ModelScene? scene, bool resetColors)
    {
        _baseScene = scene;
        if (resetColors)
        {
            _colorMap.Clear();
            _highlight = null;
        }
        _sourceColors = scene is null ? [] : ModelColors.Used(scene);
        var known = _sourceColors.ToHashSet();
        foreach (var gone in _colorMap.Keys.Where(k => !known.Contains(k)).ToList()) _colorMap.Remove(gone);
        if (_highlight is { } h && !known.Contains(h)) _highlight = null;
        ApplyColors();
    }

    /// <summary>색 바꾸기를 입힌 그릴 장면을 만들고(자세는 다시) 원본 색 칸을 맞춘다.</summary>
    private void ApplyColors()
    {
        _scene = _baseScene is null ? null : ModelColors.Recolor(_baseScene, _colorMap);
        _posed = null;
        var shown = _sourceColors.Take(MaxShownColors).Select(c => _colorMap.GetValueOrDefault(c, c)).ToList();
        _sourceSwatches.SetColors(shown);
        _sourceSwatches.SelectedIndex = _highlight is { } h ? IndexOfSource(h) : -1;
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        _sourceLabel.Text = _colorMap.Count == 0
            ? string.Format(culture, UiStrings.Model_SourceColors, _sourceColors.Count)
            : string.Format(culture, UiStrings.Model_SourceColorsChanged, _sourceColors.Count, _colorMap.Count);
        _sourceRow.IsVisible = _sourceColors.Count > 0;
    }

    private int IndexOfSource(Color32 c)
    {
        for (int i = 0; i < _sourceColors.Count && i < MaxShownColors; i++)
            if (_sourceColors[i] == c) return i;
        return -1;
    }

    private string SourceColorTip(int i)
    {
        var c = _sourceColors[i];
        return _colorMap.TryGetValue(c, out var to) ? $"{c.ToHex()} → {to.ToHex()}" : c.ToHex();
    }

    /// <summary>색 칸 누르기: 그 색이 쓰인 곳을 원본 칸에 보인다(같은 칸을 다시 누르면 끔).</summary>
    private void ToggleHighlight(int i)
    {
        var c = _sourceColors[i];
        _highlight = _highlight == c ? null : c;
        _sourceSwatches.SelectedIndex = _highlight is null ? -1 : i;
        ShowPreviewImages();
    }

    /// <summary>색 칸 우클릭: 색 바꾸기… · 원래 색으로 · 모든 색 원래대로.</summary>
    private void SourceColorMenu(int i, PointerPressedEventArgs e)
    {
        var c = _sourceColors[i];
        PopupMenus.Show(_sourceSwatches,
        [
            Item(UiStrings.Model_SourceColorChange, VectorIcon.Brush, () => Dispatcher.UIThread.Post(() => ChangeSourceColor(c))),
            Item(UiStrings.Model_SourceColorReset, VectorIcon.Undo2, () => SetSourceColor(c, null), _colorMap.ContainsKey(c)),
            new Separator(),
            Item(UiStrings.Model_SourceColorResetAll, VectorIcon.Refresh, () =>
            {
                _colorMap.Clear();
                ApplyColors();
                Schedule();
            }, _colorMap.Count > 0),
        ], e);

        static MenuItem Item(string text, VectorIcon icon, Action action, bool enabled = true)
        {
            var item = new MenuItem { Header = text, Icon = Ui.Icon(icon, 14), IsEnabled = enabled };
            item.Click += (_, _) => action();
            return item;
        }
    }

    /// <summary>색 고르기 창으로 원래 색 <paramref name="original"/>을 바꾼다 — 고르는 동안 미리보기에 바로 보이고, 취소하면 전으로. 그 색이 쓰인 곳도 함께 보인다.</summary>
    private void ChangeSourceColor(Color32 original)
    {
        Color32? before = _colorMap.TryGetValue(original, out var b) ? b : null;
        _highlight = original;
        var picked = Ui.PickColor(this, before ?? original, UiStrings.Model_SourceColorChange, c => SetSourceColor(original, c));
        SetSourceColor(original, picked ?? before);
    }

    /// <summary>원래 색 <paramref name="original"/>을 <paramref name="to"/>로(null이거나 원래 색과 같으면 바꾸기를 뺌) 바꾸고 다시 그린다.</summary>
    private void SetSourceColor(Color32 original, Color32? to)
    {
        // 투명도(알파)도 그대로 — 알파가 255보다 작으면 그 부분이 반투명으로 그려진다
        if (to is { } c && c != original) _colorMap[original] = c;
        else _colorMap.Remove(original);
        ApplyColors();
        Schedule();
    }

    /// <summary>마지막으로 그린 두 칸을 보인다 — 쓰인 곳을 보일 색이 있으면 원본 칸에 표시를 얹어서.</summary>
    private void ShowPreviewImages()
    {
        if (_lastOriginal is not { } original || _lastPixel is not { } pixel) return;
        _preview.Show(_highlight is { } h && _lastAlbedo.Length == original.Pixels.Length
            ? Highlighted(original, _lastAlbedo, _colorMap.GetValueOrDefault(h, h))
            : original, pixel);
    }

    /// <summary>
    /// 바탕 색이 <paramref name="color"/>(그린 값의 반올림 차 ±2 안)인 픽셀만 그대로 두고 나머지 모델 픽셀은 어둡게, 그 둘레(상하좌우로 맞닿은 어두운 픽셀)는 강조색으로.
    /// </summary>
    private static PixelImage Highlighted(PixelImage image, Color32[] albedo, Color32 color)
    {
        int w = image.Width, h = image.Height;
        var hit = new bool[albedo.Length];
        for (int i = 0; i < hit.Length; i++)
        {
            var a = albedo[i];
            hit[i] = a.A != 0 && Math.Abs(a.R - color.R) <= 2 && Math.Abs(a.G - color.G) <= 2 && Math.Abs(a.B - color.B) <= 2;
        }
        var result = image.Clone();
        var px = result.Pixels;
        var accent = new Color32(AppTheme.AccentColor.R, AppTheme.AccentColor.G, AppTheme.AccentColor.B);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                if (hit[i] || px[i].A == 0) continue;
                bool edge = (x > 0 && hit[i - 1]) || (x < w - 1 && hit[i + 1]) || (y > 0 && hit[i - w]) || (y < h - 1 && hit[i + w]);
                var c = px[i];
                px[i] = edge ? accent.WithAlpha(c.A) : new Color32((byte)(c.R * 0.3 + 18 * 0.7), (byte)(c.G * 0.3 + 18 * 0.7), (byte)(c.B * 0.3 + 22 * 0.7), c.A);
            }
        return result;
    }

    private void TogglePlay()
    {
        if (_player.IsEnabled) StopPlay();
        else
        {
            _player.Start();
            SetPlayIcon(VectorIcon.Pause);
        }
    }

    private void StopPlay()
    {
        _player.Stop();
        SetPlayIcon(VectorIcon.Play);
    }

    private void SetPlayIcon(VectorIcon icon)
    {
        var iv = Ui.Icon(icon, 14);
        iv.Margin = new Thickness(0, 1);
        _play.Content = iv;
    }

    private static TextBlock Dim(TextBlock label)
    {
        label.Foreground = AppTheme.DimTextBrush;
        return label;
    }

    /// <summary>
    /// 미리보기 칸(첫 자식)과 설정 칸(둘째 자식)을 <see cref="Gap"/> 사이를 두고 나란히 놓는다. 설정 칸은 늘 제 너비이고, 미리보기 칸은 받은 너비에서 남는 만큼만
    /// 받는다(<see cref="Viewbox"/>면 그만큼 줄어 그려짐). 너비 제한이 없으면 둘 다 제 너비.
    /// </summary>
    private sealed class PreviewRow : Panel
    {
        private const double Gap = 12;

        protected override Avalonia.Size MeasureOverride(Avalonia.Size availableSize)
        {
            if (Children.Count < 2) return default;
            Control left = Children[0], right = Children[1];
            right.Measure(availableSize);
            double room = double.IsFinite(availableSize.Width) ? Math.Max(0, availableSize.Width - Gap - right.DesiredSize.Width) : double.PositiveInfinity;
            left.Measure(new Avalonia.Size(room, availableSize.Height));
            return new Avalonia.Size(left.DesiredSize.Width + Gap + right.DesiredSize.Width, Math.Max(left.DesiredSize.Height, right.DesiredSize.Height));
        }

        protected override Avalonia.Size ArrangeOverride(Avalonia.Size finalSize)
        {
            if (Children.Count < 2) return finalSize;
            Control left = Children[0], right = Children[1];
            left.Arrange(new Rect(0, 0, left.DesiredSize.Width, finalSize.Height));
            right.Arrange(new Rect(left.DesiredSize.Width + Gap, 0, right.DesiredSize.Width, finalSize.Height));
            return finalSize;
        }
    }

    /// <summary>
    /// 두 결과가 같은 프레임을 보며, 왼쪽에 카메라 고리·축·빛 핸들을 겹쳐 그린다. X·Y 고리는 모델 공간의 원(X축·Y축 둘레)을 지금 보는 방향으로 비춰 그려
    /// 모델을 돌리면 함께 돌고(카메라 쪽 반은 진하게, 뒤쪽 반은 흐리게), 바깥 Z 고리는 화면 회전이라 화면에 붙어 있다.
    /// </summary>
    internal sealed class ModelPreview : Control
    {
        private const double Pane = 330;
        private static readonly Avalonia.Point Center = new(Pane / 2, Pane / 2);
        private static readonly Avalonia.Point AxisCenter = new(43, Pane - 44);
        /// <summary>
        /// 노란 원(빛 원기둥을 화면에서 본 둘레 — 늘 같은 크기): 해 손잡이 자리 = 빛 자리의 화면 성분(가운데 = 원기둥 축, 테두리 = 원기둥 겉).
        /// 왼쪽 세로 막대가 원기둥 위의 앞뒤(앞 끝 ~ 옆 ~ 뒤 끝)를 정한다.
        /// </summary>
        private const double LightRadius = 148;
        /// <summary>빛 앞뒤 세로 막대(원본 칸 왼쪽 가장자리): x와 위(앞, 0°)·아래(뒤, 180°) 끝.</summary>
        private const double DepthX = 9, DepthTop = 46, DepthBottom = 236;
        /// <summary>노란 원(앞쪽 반이면 실선, 뒤쪽 반이면 점선).</summary>
        private static readonly Pen ConstraintPen = new(new SolidColorBrush(Color.FromArgb(230, 255, 211, 91)), 2);
        private static readonly Pen ConstraintBackPen = new(new SolidColorBrush(Color.FromArgb(200, 255, 211, 91)), 2) { DashStyle = new DashStyle([5, 4], 0) };
        private static readonly Pen DepthTrackPen = new(new SolidColorBrush(Color.FromArgb(150, 220, 230, 240)), 3) { LineCap = PenLineCap.Round };
        private static readonly Pen RingPen = new(new SolidColorBrush(Color.FromArgb(105, 210, 220, 230)), 1.5);
        private static readonly Pen RearRingPen = new(new SolidColorBrush(Color.FromArgb(40, 210, 220, 230)), 1.5);
        private static readonly Pen RearHoverPen = new(new SolidColorBrush(Color.FromArgb(110, 112, 189, 255)), 2);
        /// <summary>X·Y 고리 반지름과 그릴 때 나누는 토막 수.</summary>
        private const double RingRadius = 112;
        private const int RingSegments = 72;
        private static readonly Pen HoverPen = new(new SolidColorBrush(Color.FromArgb(240, 112, 189, 255)), 3);
        private static readonly Pen AxisPen = new(new SolidColorBrush(Color.FromArgb(210, 220, 230, 240)), 1.5);
        private static readonly Pen SunPen = new(new SolidColorBrush(Color.FromRgb(255, 211, 91)), 2);
        private static readonly IBrush SunBrush = new SolidColorBrush(Color.FromRgb(255, 211, 91));
        private static readonly Cursor OrbitCursor = new(StandardCursorType.SizeAll);
        private static readonly Cursor HandleCursor = new(StandardCursorType.Hand);
        private static readonly System.Numerics.Vector3[] Axes =
            [System.Numerics.Vector3.UnitX, System.Numerics.Vector3.UnitY, System.Numerics.Vector3.UnitZ];
        private static readonly string[] AxisLabels = ["X", "Y", "Z"];
        private static readonly string[,] AxisHits =
        {
            { "axis:0:-1", "axis:1:-1", "axis:2:-1" },
            { "axis:0:1", "axis:1:1", "axis:2:1" },
        };
        private static readonly IBrush[] FrontAxisBrushes =
        [
            new SolidColorBrush(Color.FromRgb(251, 113, 110)),
            new SolidColorBrush(Color.FromRgb(117, 214, 139)),
            new SolidColorBrush(Color.FromRgb(104, 165, 255)),
        ];
        private static readonly IBrush[] BackAxisBrushes =
        [
            new SolidColorBrush(Color.FromArgb(140, 251, 113, 110)),
            new SolidColorBrush(Color.FromArgb(140, 117, 214, 139)),
            new SolidColorBrush(Color.FromArgb(140, 104, 165, 255)),
        ];
        private WriteableBitmap? _original, _pixel;
        private Avalonia.Point? _drag;
        private string _active = "", _hover = "";
        private double _lastRollAngle;
        /// <summary>보기 확대(1 = 칸에 맞춤)와 옮김(칸 좌표) — 두 칸이 같이 쓴다. 휠로 바꾸고, 확대 중 오른쪽·가운데 끌기로 옮긴다.</summary>
        private double _viewScale = 1;
        private Vector _viewOffset;
        private Avalonia.Point? _pan;
        private ModelRenderSettings _orientation = new();
        /// <summary>빛 앞뒤 막대 자리(0~180)와 노란 원 안 자리(비율 0~1, 방향 라디안) — 창이 <see cref="SetLightPlane"/>로 넣는다.</summary>
        private double _lightPlane = 45, _lightFraction = 1, _lightTurn = Math.PI / 2;
        private System.Numerics.Vector3 _right, _up, _back;

        public event Action<double, double>? Rotated;
        public event Action<double>? Rolled;
        public event Action<double, double>? Faced;
        /// <summary>해 손잡이를 끎: 노란 원 반지름으로 나눈 화면 자리(x 오른쪽 · y 위 +, 노란 원 안을 평면으로).</summary>
        public event Action<double, double>? LightMoved;
        /// <summary>빛 앞뒤 막대를 끎(정면에서 잰 각도 0~180°).</summary>
        public event Action<double>? LightDepthMoved;
        /// <summary>끌기(돌리기·고리·해)를 마침 — 가볍게 그리던 미리보기를 제대로 다시 그릴 때.</summary>
        public event Action? DragEnded;

        /// <summary>지금 미리보기를 끌고 있는지.</summary>
        public bool Dragging => _drag is not null;

        /// <summary>칸 하나만(픽셀 그림 — 픽셀로 3D 만들기). 고리·축·빛 손잡이는 그 칸에 그대로.</summary>
        public bool SinglePane { get; init; }

        public ModelPreview()
        {
            ClipToBounds = true;
            Cursor = OrbitCursor;
            SetOrientation(_orientation);
        }

        /// <summary>빛 단면(노란 원)과 그 안 해 자리를 넣는다(해·노란 원·앞뒤 막대 손잡이를 그릴 때 씀).</summary>
        public void SetLightPlane(double plane, double fraction, double turn)
        {
            _lightPlane = plane;
            _lightFraction = fraction;
            _lightTurn = turn;
            InvalidateVisual();
        }

        public void SetOrientation(ModelRenderSettings settings)
        {
            _orientation = settings;
            float yaw = settings.Yaw * MathF.PI / 180, pitch = settings.Pitch * MathF.PI / 180;
            _back = new System.Numerics.Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch));
            var right = new System.Numerics.Vector3(MathF.Cos(yaw), 0, -MathF.Sin(yaw));
            var up = System.Numerics.Vector3.Normalize(System.Numerics.Vector3.Cross(_back, right));
            float roll = settings.Roll * MathF.PI / 180;
            _right = right * MathF.Cos(roll) + up * MathF.Sin(roll);
            _up = up * MathF.Cos(roll) - right * MathF.Sin(roll);
            InvalidateVisual();
        }

        private static WriteableBitmap Copy(PixelImage image, WriteableBitmap? bitmap)
        {
            if (bitmap is { } old && old.PixelSize.Width == image.Width && old.PixelSize.Height == image.Height)
            {
                ImageUtil.CopyToBitmap(image, old);
                return old;
            }
            bitmap?.Dispose();
            return ImageUtil.ToBitmap(image);
        }

        public void Show(PixelImage original, PixelImage pixel)
        {
            _original = Copy(original, _original);
            _pixel = Copy(pixel, _pixel);
            InvalidateVisual();
        }

        /// <summary>한 칸 미리보기(<see cref="SinglePane"/>)의 그림.</summary>
        public void Show(PixelImage image)
        {
            _original = Copy(image, _original);
            InvalidateVisual();
        }

        /// <summary>
        /// 빛 자리(앞뒤 막대 <paramref name="plane"/> 0~180 — 원기둥 앞 끝 ~ 뒤 끝, 노란 원 안 비율 <paramref name="fraction"/>·방향 <paramref name="turn"/>)의
        /// 빛 가로·세로 각도(도)와 뒤쪽 여부. 빛은 원기둥(반지름 1, 앞뒤 −1~1) 위 자리 쪽이라, 테두리에 둔 해는 앞 끝에서 정면과 45°, 가운데 막대에서 옆(90°).
        /// 옆 높이(90)에서 원 가운데처럼 방향이 없으면 null.
        /// </summary>
        public static (double Yaw, double Pitch, bool Back)? LightAngles(double plane, double fraction, double turn)
        {
            var dir = new System.Numerics.Vector3((float)(fraction * Math.Cos(turn)), (float)(fraction * Math.Sin(turn)), (float)CylinderDepth(plane));
            if (dir.Length() < 1e-3f) return null;
            dir = System.Numerics.Vector3.Normalize(dir);
            return (Math.Atan2(dir.X, Math.Abs(dir.Z)) * 180 / Math.PI, Math.Asin(Math.Clamp(dir.Y, -1, 1)) * 180 / Math.PI, dir.Z < 0);
        }

        /// <summary>앞뒤 막대 자리(0~180) → 원기둥 위 앞뒤(1 = 앞 끝, 0 = 옆, −1 = 뒤 끝).</summary>
        private static double CylinderDepth(double plane) => 1 - Math.Clamp(plane, 0, 180) / 90;

        /// <summary>
        /// <see cref="LightAngles"/>의 거꾸로: 빛 방향(가로·세로 각도, 뒤쪽 여부)을 원기둥 위 자리로 — 해를 테두리에 두거나(옆에 가까우면) 막대를 끝에 둔다(앞·뒤에 가까우면).
        /// </summary>
        public static (double Plane, double Fraction, double? Turn) LightPlace(double yaw, double pitch, bool back)
        {
            double ly = yaw * Math.PI / 180, lp = pitch * Math.PI / 180;
            double x = Math.Sin(ly) * Math.Cos(lp), y = Math.Sin(lp), z = (back ? -1 : 1) * Math.Cos(ly) * Math.Cos(lp);
            double r = Math.Sqrt(x * x + y * y), scale = 1 / Math.Max(1e-9, Math.Max(r, Math.Abs(z)));
            return ((1 - z * scale) * 90, Math.Min(1, r * scale), r > 1e-6 ? Math.Atan2(y, x) : null);
        }

        /// <summary>해 손잡이를 (<paramref name="x"/>, <paramref name="y"/>)(노란 원 반지름으로 나눈 화면 자리)로 끌 때 노란 원 안 비율·방향 — 원 밖이면 테두리에 붙는다.</summary>
        public static void MoveSun(double x, double y, ref double fraction, ref double turn)
        {
            double r = Math.Sqrt(x * x + y * y);
            fraction = Math.Min(1, r);
            if (r > 1e-6) turn = Math.Atan2(y, x);
        }

        /// <summary>칸 하나에 맞춘 그림의 화면 사각형(보기 확대·옮김 포함).</summary>
        private Rect ImageDest(PixelSize size, double left)
        {
            double fit = Math.Min(Pane / size.Width, Pane / size.Height) * _viewScale;
            double baseX = (Pane - size.Width * fit / _viewScale) / 2 * _viewScale, baseY = (Pane - size.Height * fit / _viewScale) / 2 * _viewScale;
            return new Rect(left + baseX + _viewOffset.X, baseY + _viewOffset.Y, size.Width * fit, size.Height * fit);
        }

        /// <summary>칸 하나에 그림을 맞춰 그리고 보기 확대·옮김을 입힌다(칸 밖은 잘림). 픽셀 결과는 계단 그대로.</summary>
        private void DrawImage(DrawingContext g, WriteableBitmap? bmp, double left, bool pixel)
        {
            if (bmp is null) return;
            var size = bmp.PixelSize;
            var dest = ImageDest(size, left);
            using (g.PushClip(new Rect(left, 0, Pane, Pane)))
            {
                AppTheme.DrawChecker(g, dest, 8);
                if (pixel)
                {
                    using (ImageUtil.Pixelated(g))
                        g.DrawImage(bmp, new Rect(0, 0, size.Width, size.Height), dest);
                }
                else g.DrawImage(bmp, new Rect(0, 0, size.Width, size.Height), dest);
            }
        }

        public override void Render(DrawingContext g)
        {
            g.FillRectangle(AppTheme.BackBrush, new Rect(Bounds.Size));
            DrawImage(g, _original, 0, SinglePane);
            DrawHighlight(g);
            DrawLabels(g);
            if (!SinglePane)
            {
                DrawImage(g, _pixel, Pane + 4, true);
                g.DrawLine(AxisPen, new Avalonia.Point(Pane + 2, 0), new Avalonia.Point(Pane + 2, Pane));
            }
            if (_hover.Length != 0 || _active.Length != 0)
            {
                // X = pitch, Y = yaw, Z = roll. X·Y 고리는 모델과 함께 돌고, 바깥 Z 고리는 화면에 붙어 있다.
                g.DrawEllipse(null, _hover == "roll" || _active == "roll" ? HoverPen : RingPen, Center, 137, 137);
                DrawRing(g, 1, "yaw", "Y");
                DrawRing(g, 0, "pitch", "X");
                AppTheme.DrawText(g, "Z", new Avalonia.Point(Center.X - 4, Center.Y - 148), Brushes.White, 11, bold: true);
            }
            DrawAxes(g);
            DrawSun(g);
            DrawDepth(g);
        }

        private static readonly Pen HighlightPen = new(new SolidColorBrush(Color.FromRgb(255, 211, 91)), 1.5);
        /// <summary>한 칸 미리보기 그림 위에 겹쳐 그릴 선(그림 픽셀 좌표)과 선마다 펜 — 캔버스에서 가리키는 칸의 상자, 고른 면의 테두리.</summary>
        private IReadOnlyList<(System.Numerics.Vector2 A, System.Numerics.Vector2 B)> _highlight = [];
        private IPen[] _highlightPens = [];

        /// <summary>그림 위에 겹칠 선들(그림 픽셀 좌표, 빈 목록 = 없음)과 선마다 색(null = 노랑).</summary>
        public void SetHighlight(IReadOnlyList<(System.Numerics.Vector2 A, System.Numerics.Vector2 B, Color? Color)> lines)
        {
            var pens = new Dictionary<Color, IPen>();
            _highlight = [.. lines.Select(l => (l.A, l.B))];
            _highlightPens = [.. lines.Select(l => l.Color is { } c ? pens.TryGetValue(c, out var p) ? p : pens[c] = new Pen(new SolidColorBrush(c), 1.5) : HighlightPen)];
            InvalidateVisual();
        }

        /// <summary>그림 위에 겹칠 이름표(그림 픽셀 좌표 = 가운데, 글, 테두리 색) — 몫 창이 열린 동안 나눠 맡는 면 이름과 칸 수.</summary>
        private IReadOnlyList<(System.Numerics.Vector2 At, string Text, Color Color)> _labels = [];

        /// <summary>그림 위에 겹칠 이름표(그림 픽셀 좌표, 빈 목록 = 없음).</summary>
        public void SetLabels(IReadOnlyList<(System.Numerics.Vector2 At, string Text, Color Color)> labels)
        {
            if (labels.Count == 0 && _labels.Count == 0) return;
            _labels = labels;
            InvalidateVisual();
        }

        private void DrawLabels(DrawingContext g)
        {
            if (_labels.Count == 0 || _original is null) return;
            var size = _original.PixelSize;
            var dest = ImageDest(size, 0);
            double sx = dest.Width / size.Width, sy = dest.Height / size.Height;
            using (g.PushClip(new Rect(0, 0, Pane, Pane)))
                foreach (var (at, text, color) in _labels)
                {
                    var ft = AppTheme.Text(text, Brushes.White, 11, bold: true);
                    double w = ft.WidthIncludingTrailingWhitespace + 8, h = ft.Height + 2;
                    var box = new Rect(dest.X + at.X * sx - w / 2, dest.Y + at.Y * sy - h / 2, w, h);
                    g.DrawRectangle(new SolidColorBrush(Color.FromArgb(200, 20, 20, 24)), new Pen(new SolidColorBrush(color), 1.5), box, 3, 3);
                    g.DrawText(ft, new Avalonia.Point(box.X + 4, box.Y + 1));
                }
        }

        private void DrawHighlight(DrawingContext g)
        {
            if (_highlight.Count == 0 || _original is null) return;
            var size = _original.PixelSize;
            var dest = ImageDest(size, 0);
            double sx = dest.Width / size.Width, sy = dest.Height / size.Height;
            using (g.PushClip(new Rect(0, 0, Pane, Pane)))
                for (int i = 0; i < _highlight.Count; i++)
                {
                    var (a, b) = _highlight[i];
                    g.DrawLine(_highlightPens[i], new Avalonia.Point(dest.X + a.X * sx, dest.Y + a.Y * sy), new Avalonia.Point(dest.X + b.X * sx, dest.Y + b.Y * sy));
                }
        }

        /// <summary>
        /// 축 <paramref name="axis"/>(0 = X, 1 = Y) 둘레 고리의 <paramref name="t"/>(라디안) 자리: 모델 공간 원 위 점을 지금 보는 방향으로 비춘 화면 자리와,
        /// 그 점이 카메라 쪽 반에 있는지.
        /// </summary>
        private (Avalonia.Point Point, bool Front) RingPoint(int axis, double t)
        {
            var (u, w) = axis == 0
                ? (System.Numerics.Vector3.UnitY, System.Numerics.Vector3.UnitZ)
                : (System.Numerics.Vector3.UnitZ, System.Numerics.Vector3.UnitX);
            var v = u * (float)Math.Cos(t) + w * (float)Math.Sin(t);
            return (new Avalonia.Point(Center.X + RingRadius * System.Numerics.Vector3.Dot(v, _right), Center.Y - RingRadius * System.Numerics.Vector3.Dot(v, _up)),
                System.Numerics.Vector3.Dot(v, _back) >= 0);
        }

        /// <summary>X·Y 고리 하나: 토막마다 카메라 쪽이면 진하게, 뒤쪽이면 흐리게(가리키거나 끄는 중이면 파랗게). 이름은 Y 고리 오른쪽 끝·X 고리 위쪽 끝에.</summary>
        private void DrawRing(DrawingContext g, int axis, string id, string label)
        {
            bool lit = _hover == id || _active == id;
            var prev = RingPoint(axis, 0);
            var labelAt = prev.Point;
            for (int i = 1; i <= RingSegments; i++)
            {
                var next = RingPoint(axis, i * 2 * Math.PI / RingSegments);
                bool front = prev.Front || next.Front;
                g.DrawLine(front ? lit ? HoverPen : RingPen : lit ? RearHoverPen : RearRingPen, prev.Point, next.Point);
                if (axis == 1 ? next.Point.X > labelAt.X : next.Point.Y < labelAt.Y) labelAt = next.Point;
                prev = next;
            }
            var at = axis == 1 ? new Avalonia.Point(labelAt.X + 4, labelAt.Y - 8) : new Avalonia.Point(labelAt.X - 4, labelAt.Y - 18);
            AppTheme.DrawText(g, label, at, Brushes.White, 11, bold: true);
        }

        /// <summary>점이 X·Y 고리(비춘 모양) 가까이인지.</summary>
        private bool NearRing(int axis, Avalonia.Point p)
        {
            var prev = RingPoint(axis, 0).Point;
            for (int i = 1; i <= RingSegments; i++)
            {
                var next = RingPoint(axis, i * 2 * Math.PI / RingSegments).Point;
                if (SegmentDistance(p, prev, next) < 7) return true;
                prev = next;
            }
            return false;
        }

        private static double SegmentDistance(Avalonia.Point p, Avalonia.Point a, Avalonia.Point b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y, len = dx * dx + dy * dy;
            double t = len <= 0 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / len, 0, 1);
            return Distance(p, new Avalonia.Point(a.X + t * dx, a.Y + t * dy));
        }

        private Avalonia.Point AxisPoint(System.Numerics.Vector3 axis, double length)
        {
            return new Avalonia.Point(AxisCenter.X + length * System.Numerics.Vector3.Dot(axis, _right),
                AxisCenter.Y - length * System.Numerics.Vector3.Dot(axis, _up));
        }

        private void DrawAxes(DrawingContext g)
        {
            var axes = Axes;
            var back = _back;
            // 뒤쪽 끝을 먼저 칠해 앞쪽 끝이 눌러 보기에도 앞에 오게 한다.
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < axes.Length; i++)
                {
                    var axis = axes[i] * side;
                    var tip = AxisPoint(axis, side > 0 ? 27 : 18);
                    if (System.Numerics.Vector3.Dot(axis, back) > 0)
                        g.DrawLine(AxisPen, AxisCenter, tip);
                    bool rear = System.Numerics.Vector3.Dot(axis, back) < 0;
                    var brush = rear ? null : side > 0 ? FrontAxisBrushes[i] : BackAxisBrushes[i];
                    g.DrawEllipse(brush, _hover == AxisHits[side > 0 ? 1 : 0, i] ? HoverPen : AxisPen,
                        tip, side > 0 ? 9 : 6, side > 0 ? 9 : 6);
                    if (side > 0) AppTheme.DrawText(g, AxisLabels[i], new Avalonia.Point(tip.X - 4, tip.Y - 8), Brushes.White, 11, bold: true);
                }
        }

        /// <summary>해 손잡이 자리: 노란 원 가운데에서 비율 × 방향.</summary>
        private Avalonia.Point SunPoint()
        {
            double ring = LightRadius * _lightFraction;
            return new Avalonia.Point(Center.X + ring * Math.Cos(_lightTurn), Center.Y - ring * Math.Sin(_lightTurn));
        }

        /// <summary>앞뒤 막대 자리(0 = 원기둥 앞 끝, 90 = 옆, 180 = 뒤 끝).</summary>
        private double LightDepth() => _lightPlane;

        /// <summary>
        /// 해 손잡이와 노란 원: 가리키거나 끄는 동안 노란 원(빛 원기둥 둘레 — 앞뒤 막대와 상관없이 늘 같은 크기, 앞쪽 반이면 실선·뒤쪽 반이면 점선)이 보이고,
        /// 해는 그 원 안 아무 데나 놓인다(가운데 = 원기둥 축 = 정면·옆·정뒤 쪽, 테두리 = 원기둥 겉). 막대를 움직여도 원과 해 자리는 그대로이고 빛만 앞뒤로 간다.
        /// </summary>
        private void DrawSun(DrawingContext g)
        {
            var p = SunPoint();
            bool lit = _hover is "sun" or "depth" || _active is "sun" or "depth";
            if (lit) g.DrawEllipse(null, LightDepth() <= 90 ? ConstraintPen : ConstraintBackPen, Center, LightRadius, LightRadius);
            for (int n = 0; n < 8; n++)
            {
                double a = n * Math.PI / 4;
                g.DrawLine(SunPen, new Avalonia.Point(p.X + 10 * Math.Cos(a), p.Y + 10 * Math.Sin(a)),
                    new Avalonia.Point(p.X + 14 * Math.Cos(a), p.Y + 14 * Math.Sin(a)));
            }
            g.DrawEllipse(_lightPlane > 90 ? AppTheme.BackBrush : SunBrush,
                _hover == "sun" || _active == "sun" ? HoverPen : SunPen, p, 8, 8);
        }

        /// <summary>빛 앞뒤 세로 막대: 위 '앞'(0°) ~ 아래 '뒤'(180°), 손잡이는 지금 앞뒤(뒤쪽 반이면 속이 빔).</summary>
        private void DrawDepth(DrawingContext g)
        {
            bool lit = _hover == "depth" || _active == "depth";
            g.DrawLine(DepthTrackPen, new Avalonia.Point(DepthX, DepthTop), new Avalonia.Point(DepthX, DepthBottom));
            AppTheme.DrawText(g, UiStrings.Model_LightFront, new Avalonia.Point(DepthX - 5, DepthTop - 20), Brushes.White, 10, bold: true);
            AppTheme.DrawText(g, UiStrings.Model_LightBehind, new Avalonia.Point(DepthX - 5, DepthBottom + 5), Brushes.White, 10, bold: true);
            double depth = LightDepth();
            var knob = new Avalonia.Point(DepthX, DepthTop + (DepthBottom - DepthTop) * depth / 180);
            g.DrawEllipse(depth > 90 ? AppTheme.BackBrush : SunBrush, lit ? HoverPen : SunPen, knob, 6, 6);
        }

        private double DepthAt(double y) => Math.Clamp((y - DepthTop) / (DepthBottom - DepthTop), 0, 1) * 180;

        private static double Distance(Avalonia.Point a, Avalonia.Point b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

        private string Hit(Avalonia.Point p)
        {
            if (p.X < 0 || p.X >= Pane || p.Y < 0 || p.Y >= Pane) return "";
            if (Distance(p, SunPoint()) <= 17) return "sun";
            if (p.X <= DepthX + 12 && p.Y >= DepthTop - 10 && p.Y <= DepthBottom + 10) return "depth";
            var axes = Axes;
            var back = _back;
            // When opposite endpoints overlap, the one toward the camera wins.
            for (int facing = 1; facing >= -1; facing -= 2)
                for (int side = 1; side >= -1; side -= 2)
                    for (int i = 0; i < axes.Length; i++)
                        if ((System.Numerics.Vector3.Dot(axes[i] * side, back) >= 0 ? 1 : -1) == facing
                            && Distance(p, AxisPoint(axes[i] * side, side > 0 ? 27 : 18)) < 11)
                            return AxisHits[side > 0 ? 1 : 0, i];
            double dx = p.X - Center.X, dy = p.Y - Center.Y;
            if (Math.Abs(Math.Sqrt(dx * dx + dy * dy) - 137) <= 8) return "roll";
            if (NearRing(1, p)) return "yaw";
            if (NearRing(0, p)) return "pitch";
            return "orbit";
        }

        /// <summary>해 끌기: 커서 자리를 노란 원 반지름으로 나눠 알린다(창이 원 안으로 맞춤 — 원 크기는 늘 같음).</summary>
        private void MoveSun(Avalonia.Point p) => LightMoved?.Invoke((p.X - Center.X) / LightRadius, (Center.Y - p.Y) / LightRadius);

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            var props = e.GetCurrentPoint(this).Properties;
            // 확대해 본 뒤 오른쪽·가운데 끌기 = 보기 옮기기
            if ((props.IsRightButtonPressed || props.IsMiddleButtonPressed) && _viewScale > 1)
            {
                _pan = e.GetPosition(this);
                e.Pointer.Capture(this);
                e.Handled = true;
                return;
            }
            if (!props.IsLeftButtonPressed) return;
            var p = e.GetPosition(this);
            var hit = Hit(p);
            if (hit.Length == 0) return;
            if (hit.StartsWith("axis:", StringComparison.Ordinal))
            {
                int axis = hit[5] - '0', side = hit[7] == '-' ? -1 : 1;
                Faced?.Invoke(axis == 0 ? 90 * side : axis == 2 && side < 0 ? 180 : 0,
                    axis == 1 ? 90 * side : 0);
            }
            else
            {
                _active = hit;
                _drag = p;
                _lastRollAngle = Math.Atan2(p.Y - Center.Y, p.X - Center.X);
                if (hit == "sun") MoveSun(p);
                else if (hit == "depth") LightDepthMoved?.Invoke(DepthAt(p.Y));
                e.Pointer.Capture(this);
            }
            e.Handled = true;
            InvalidateVisual();
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            var p = e.GetPosition(this);
            if (_pan is { } from)
            {
                _viewOffset = ClampOffset(_viewOffset + (p - from), _viewScale);
                _pan = p;
                InvalidateVisual();
                return;
            }
            if (_drag is { } last)
            {
                if (_active == "sun") MoveSun(p);
                else if (_active == "depth") LightDepthMoved?.Invoke(DepthAt(p.Y));
                else if (_active == "roll")
                {
                    double angle = Math.Atan2(p.Y - Center.Y, p.X - Center.X);
                    double delta = (angle - _lastRollAngle) * 180 / Math.PI;
                    if (delta > 180) delta -= 360;
                    if (delta < -180) delta += 360;
                    Rolled?.Invoke(delta);
                    _lastRollAngle = angle;
                }
                else if (_active == "yaw") Rotated?.Invoke(p.X - last.X, 0);
                else if (_active == "pitch") Rotated?.Invoke(0, p.Y - last.Y);
                else Rotated?.Invoke(p.X - last.X, p.Y - last.Y);
                _drag = p;
            }
            else
            {
                string hover = Hit(p);
                if (_hover != hover)
                {
                    _hover = hover;
                    Cursor = hover is "roll" or "yaw" or "pitch" or "sun" or "depth" || hover.StartsWith("axis:", StringComparison.Ordinal)
                        ? HandleCursor : OrbitCursor;
                    InvalidateVisual();
                }
            }
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);
            bool dragged = _drag is not null;
            _drag = null;
            _pan = null;
            _active = "";
            e.Pointer.Capture(null);
            InvalidateVisual();
            if (dragged) DragEnded?.Invoke();
        }

        /// <summary>휠 = 보기 확대·축소(캔버스처럼 커서 자리 기준, 두 칸이 같이 — 1배에서 16배). 출력 확대 설정은 바꾸지 않는다.</summary>
        protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
        {
            base.OnPointerWheelChanged(e);
            var p = e.GetPosition(this);
            var at = new Vector(p.X >= Pane + 4 ? p.X - (Pane + 4) : Math.Min(p.X, Pane), p.Y);
            double scale = Math.Clamp(_viewScale * (e.Delta.Y > 0 ? 1.25 : 0.8), 1, 16);
            if (scale <= 1.001)
            {
                _viewScale = 1;
                _viewOffset = default;
            }
            else
            {
                // 커서 아래 자리가 그대로 있도록: 화면 = 칸 맞춤 자리 × 배율 + 옮김
                _viewOffset = ClampOffset(at - (at - _viewOffset) * (scale / _viewScale), scale);
                _viewScale = scale;
            }
            InvalidateVisual();
            e.Handled = true;
        }

        /// <summary>확대한 그림이 칸 밖으로 빠져 빈 곳이 보이지 않게 옮김을 가둔다.</summary>
        private static Vector ClampOffset(Vector offset, double scale)
            => new(Math.Clamp(offset.X, Pane * (1 - scale), 0), Math.Clamp(offset.Y, Pane * (1 - scale), 0));

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnDetachedFromVisualTree(e);
            _original?.Dispose();
            _pixel?.Dispose();
            _original = _pixel = null;
        }
    }
}
