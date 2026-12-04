using Chickxel.App.Localization;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;

namespace Chickxel.App;

// 3D 오브젝트 레이어: 넣기(3D 모델 파일 · 픽셀로 3D 만들기), 다시 열기(모델·그리기 설정 고치기), 레이어를 고르면 도구 막대가 3D 도구(옮기기·돌리기·크기·중심)로 바뀜.
public sealed partial class MainForm
{
    /// <summary>3D 도구 막대 단추: 도구, 아이콘, 같은 단축키를 쓰는 픽셀 도구(없으면 단축키 없음).</summary>
    private static readonly (ModelTool Tool, VectorIcon Icon, ToolKind? Key)[] ModelToolDefs =
    [
        (ModelTool.Move, VectorIcon.Move, ToolKind.Move),
        (ModelTool.Rotate, VectorIcon.Rotate3d, null),
        (ModelTool.Scale, VectorIcon.Scale3d, null),
        (ModelTool.Pivot, VectorIcon.Crosshair, null),
    ];

    private StackPanel _modelToolBar = null!;
    private readonly Dictionary<ModelTool, ToggleButton> _modelButtons = new();
    private bool _modelModeShown;

    /// <summary>도구 막대의 3D 도구 단추(처음엔 숨김).</summary>
    private StackPanel BuildModelToolBar()
    {
        _modelToolBar = new StackPanel { Orientation = Orientation.Vertical, Spacing = 1, IsVisible = false };
        foreach (var (tool, icon, _) in ModelToolDefs)
        {
            var t = tool;
            var b = new ToggleButton
            {
                Content = new IconView(icon) { Width = Icons.Size, Height = Icons.Size },
                Padding = new Thickness(2),
                Margin = new Thickness(1),
                MinWidth = 0,
                MinHeight = 0,
                HorizontalAlignment = HorizontalAlignment.Center,
                Focusable = false,
            }.Tip(ModelToolTip(tool));
            b.Click += (_, _) => { _ctx.ModelTool = t; UpdateToolUi(); _canvas.Focus(); };
            _modelButtons[tool] = b;
            _modelToolBar.Children.Add(b);
        }
        return _modelToolBar;
    }

    /// <summary>3D 도구 단추 풍선: 이름 (단축키) + 쓰는 법.</summary>
    private string ModelToolTip(ModelTool tool)
    {
        var name = ToolOptionsPanel.ModelToolName(tool);
        var key = ModelToolDefs.First(d => d.Tool == tool).Key is { } k ? ToolKeyText(k) : "";
        return (key.Length > 0 ? $"{name} ({key})" : name) + "\n" + ToolOptionsPanel.ModelToolHint(tool);
    }

    /// <summary>
    /// 현재 레이어에 맞춰 화면을 바꾼다: 3D 오브젝트 레이어면 도구 막대 = 3D 도구, 픽셀 전용 메뉴는 흐림. 그 밖은 원래대로(타일맵 모드는 <see cref="UpdateTileMode"/>).
    /// </summary>
    private void UpdateModelMode()
    {
        bool model = _ctx.IsModelSelected;
        if (model) foreach (var mi in _pixelItems) mi.IsEnabled = false;
        _modelToolBar.IsVisible = model;
        if (model) foreach (var slot in _toolSlots) slot.IsVisible = false;
        else if (_modelModeShown && !_ctx.IsTilemapSelected) foreach (var slot in _toolSlots) slot.IsVisible = true;
        if (model == _modelModeShown) return;
        _modelModeShown = model;
        if (model)
        {
            _ctx.CommitFloating();
            foreach (var (tool, b) in _modelButtons) b.Tip(ModelToolTip(tool));
        }
    }

    /// <summary>3D 오브젝트 레이어면 3D 도구 단추·위 막대 도구 이름·안내를 맞추고 true.</summary>
    private bool UpdateModelToolUi()
    {
        if (!_ctx.IsModelSelected) return false;
        var tool = _ctx.ModelTool;
        foreach (var (t, b) in _modelButtons) b.IsChecked = t == tool;
        var name = ToolOptionsPanel.ModelToolName(tool);
        var key = ModelToolDefs.First(d => d.Tool == tool).Key is { } k ? ToolKeyText(k) : "";
        _cbToolName.Text = Ui.Shortcut(key.Length > 0 ? $"{name} ({key})" : name);
        _cbHint.Text = Ui.Shortcut(ToolOptionsPanel.ModelToolHint(tool));
        foreach (var (t, mi) in _toolMenuItems) mi.IsChecked = false;
        return true;
    }

    /// <summary>3D 오브젝트 레이어에서 도구 명령(단축키): 이동 도구 키 = 옮기기, 그 밖은 알림만.</summary>
    private void PickModelTool(ToolKind tool)
    {
        if (ModelToolDefs.FirstOrDefault(d => d.Key == tool) is { Key: not null } def) _ctx.ModelTool = def.Tool;
        else ShowMessage(string.Format(System.Globalization.CultureInfo.CurrentCulture, UiStrings.Model3D_ToolUnavailable, ToolName(tool)));
        UpdateToolUi();
    }

    /// <summary>
    /// 새 3D 오브젝트 레이어(3D 모델 파일): 3D 모델 창(모델 열기·끌어 놓기, 카메라·빛·픽셀 다듬기·외곽선·크기)을 열고, 고르면 모델 파일과 옆 파일을 프로젝트에 담아
    /// 레이어 자리 <paramref name="slot"/>에 넣는다(모든 프레임이 변형 없이 같은 그림으로 시작).
    /// </summary>
    private void AddModelLayerFromFile(int slot)
    {
        if (_ctx.Project is not { } p) return;
        _ctx.CommitFloating();
        var dlg = new ModelImportDialog(null, null, _browser.CurrentFolder ?? _settings.LastFolder);
        dlg.ForLayer(UiStrings.Model3D_AddLayerButton);
        if (dlg.ShowDialog(this) != DialogResult.OK || dlg.ModelPath is not { } path) return;
        var (settings, fit) = (dlg.RenderSettings, dlg.FitOverride);
        var size = new System.Drawing.Size(settings.Width, settings.Height);
        var built = BuildModelLayer(Path.GetFileName(path), (_, ct) =>
        {
            var model = ModelObject.Create(ModelSource.FromFile(path), settings, fit);
            return new ModelLayerBuild(model, [model.RenderFrame(ModelTransform.Identity, size, ct)]);
        });
        if (built is null || _ctx.Project != p) return;
        InsertModelLayer(p, built, size, slot);
    }

    /// <summary>
    /// '레이어로 넣기'(픽셀로 3D 만들기): 지금 모델을 그 창 미리보기 그대로(크기·각도·빛·다듬기·외곽선, 맞춤 범위 = 칸 상자) 지금 문서의 3D 오브젝트 레이어로 넣는다.
    /// 문서가 없으면 알림만.
    /// </summary>
    private void AddPixelModelLayer(PixelModelDialog dlg, string name)
    {
        if (_ctx.Project is not { } p)
        {
            Ui.Info(dlg, UiStrings.Model3D_NoDocument);
            return;
        }
        var look = dlg.Look;
        var size = new System.Drawing.Size(look.Width, look.Height);
        var model = ModelObject.Create(ModelSource.FromPixelModel(dlg.Model, name), look, dlg.Fit);
        var built = BuildModelLayer(name, (_, ct) => new ModelLayerBuild(model, [model.RenderFrame(ModelTransform.Identity, size, ct)]));
        if (built is null || _ctx.Project != p) return;
        InsertModelLayer(p, built, size, SlotAboveCurrent(p));
        ShowWorkspace(Workspace.Draw);
    }

    /// <summary>새 레이어 자리: 지금 레이어(그룹 안이면 맨 바깥 조상) 바로 위.</summary>
    private int SlotAboveCurrent(SpriteProject p)
        => p.IndexOf(p.AncestorsOf(p.Layers[_ctx.CurrentLayer]) is { Count: > 0 } up ? up[^1] : p.Layers[_ctx.CurrentLayer]) + 1;

    /// <summary>
    /// '3D 레이어로 넣기'('3D 모델' 탭): 지금 모델을 그 창 설정 그대로(크기·각도·빛·다듬기·외곽선, 맞춤 범위) 지금 문서의 3D 오브젝트 레이어로 넣는다 —
    /// 픽셀로 3D 만들기에서 넘어온 모델이면 그 모델로(다시 열면 그 창에서 고침), 모델 파일이면 그 파일과 옆 파일을, 그 밖의 장면은 GLB로 담는다. 문서가 없으면 알림만.
    /// </summary>
    private void AddModelImportLayer(ModelImportDialog dlg)
    {
        if (_ctx.Project is not { } p)
        {
            Ui.Info(dlg, UiStrings.Model3D_NoDocument);
            return;
        }
        var (settings, fit, path, pixel, scene) = (dlg.RenderSettings, dlg.FitOverride, dlg.ModelPath, dlg.PixelSource, dlg.Scene);
        var size = new System.Drawing.Size(settings.Width, settings.Height);
        string name = path is not null ? Path.GetFileNameWithoutExtension(path) : string.IsNullOrWhiteSpace(scene.Name) ? "model" : scene.Name;
        var built = BuildModelLayer(name, (_, ct) =>
        {
            var source = path is not null ? ModelSource.FromFile(path) : pixel is not null ? ModelSource.FromPixelModel(pixel, name) : ModelSource.FromScene(scene, name);
            var model = ModelObject.Create(source, settings, fit);
            return new ModelLayerBuild(model, [model.RenderFrame(ModelTransform.Identity, size, ct)]);
        });
        if (built is null || _ctx.Project != p) return;
        InsertModelLayer(p, built, size, SlotAboveCurrent(p));
        ShowWorkspace(Workspace.Draw);
    }

    /// <summary>
    /// '픽셀로 넣기'('3D 모델' 탭): 지금 설정(크기·각도·빛·다듬기·외곽선, 맞춤 범위)으로 멈춘 모습 한 장을 그려 새 문서 탭으로 열고 그리기 화면으로 간다(창은 그대로).
    /// </summary>
    private void AddModelImportPixels(ModelImportDialog dlg)
    {
        var (scene, settings, fit) = (dlg.Scene, dlg.RenderSettings, dlg.FitOverride);
        string name = dlg.ModelPath is { } path ? Path.GetFileNameWithoutExtension(path) : string.IsNullOrWhiteSpace(scene.Name) ? "model" : scene.Name;
        var anim = ProgressDialog<DecodedAnimation>.Run(dlg, UiStrings.Model_RenderingTitle, UiStrings.FormatModel_Rendering(name: name), 1,
            (progress, token) => ModelFrames.Render(scene, settings, new ModelFrameOptions(), progress, token, fit));
        if (anim is null) return;
        var doc = SpriteProject.FromFrames(anim.Images, anim.DurationsMs, name);
        OpenInNewTab(new OpenDocument(doc, null));
        doc.IsDirty = true;
        ShowWorkspace(Workspace.Draw);
        ShowMessage(UiStrings.FormatPixelModel_Opened(frames: anim.FrameCount, width: anim.Width, height: anim.Height));
    }

    private void InsertModelLayer(SpriteProject p, ModelLayerBuild built, System.Drawing.Size size, int slot)
    {
        Layer? added = null;
        try
        {
            _ctx.Structural(() => added = p.AddModelLayer(built.Model, size, built.Images[0], index: slot));
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            Ui.Error(this, ex.Message);
            return;
        }
        if (added is null) return;
        _ctx.SetCurrentLayer(p.IndexOf(added));
        UpdateToolUi();
        ShowMessage(string.Format(System.Globalization.CultureInfo.CurrentCulture, UiStrings.Model3D_Added, added.Name));
    }

    /// <summary>
    /// '3D 모델 다시 열기…': 3D 오브젝트 레이어의 모델을 고친다. 3D 모델 파일이면 3D 모델 창(그리기 설정·크기, 다른 모델 파일로 바꾸기),
    /// 픽셀로 3D 만들기 모델이면 그 창(칠하기·모양·보는 모습)을 열고, 반영하면 모든 프레임을 그 프레임의 변형대로 다시 그린다(실행 취소 한 단계).
    /// </summary>
    private void ReopenModelLayer(Layer layer)
    {
        if (_ctx.Project is not { } p || layer.Model is not { } model || p.IndexOf(layer) < 0) return;
        if (p.IsLayerLocked(layer))
        {
            ShowMessage(UiStrings.Model3D_Locked);
            return;
        }
        _ctx.CommitFloating();
        if (model.Source.Kind == ModelSourceKind.PixelModel) ReopenPixelModelLayer(p, layer, model);
        else ReopenFileModelLayer(p, layer, model);
    }

    private void ReopenFileModelLayer(SpriteProject p, Layer layer, ModelObject model)
    {
        ModelScene? scene;
        try
        {
            scene = ProgressDialog<ModelScene>.Run(this, UiStrings.Model_LoadingTitle, UiStrings.FormatModel_Loading(name: model.Source.Name), 0, (_, _) => model.Source.Scene);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException)
        {
            Ui.Error(this, ex.Message);
            return;
        }
        if (scene is null) return;
        var dlg = new ModelImportDialog(null, scene, _browser.CurrentFolder ?? _settings.LastFolder);
        dlg.ForLayer(UiStrings.Model3D_ApplyButton);
        dlg.ApplyLook(model.SettingsFor(layer.PartSize), model.Fit);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        var (settings, fit, path) = (dlg.RenderSettings, dlg.FitOverride, dlg.ModelPath);
        var size = new System.Drawing.Size(settings.Width, settings.Height);
        var transforms = p.GetModelTransforms(layer);
        // 다른 모델 파일을 열었으면 그 파일을 새로 담는다(맞춤 범위 = 새 모델 범위), 아니면 같은 원본에 새 설정
        var built = BuildModelLayer(path is null ? model.Source.Name : Path.GetFileName(path), (_, ct) =>
        {
            var next = path is null ? model with { Render = settings, Fit = fit ?? model.Fit } : ModelObject.Create(ModelSource.FromFile(path), settings, fit) with { Pivot = model.Pivot };
            return new ModelLayerBuild(next, next.RenderFrames(transforms, size, ct));
        });
        if (built is not null) ApplyModelLayer(p, layer, built, size, transforms);
    }

    private void ReopenPixelModelLayer(SpriteProject p, Layer layer, ModelObject model)
    {
        PixelModel pixelModel;
        try
        {
            pixelModel = model.Source.LoadPixelModel();
        }
        catch (InvalidDataException ex)
        {
            Ui.Error(this, ex.Message);
            return;
        }
        var dlg = new PixelModelDialog(pixelModel, _ctx.Primary, _ctx.RecentColors, _colors.Palettes, _colors.PickerMode, ToolKeyText, null, RunCanvasShortcut);
        dlg.ForLayer(UiStrings.Model3D_ApplyButton);
        dlg.LightMode = model.Render.LightMode;
        var unlink = LinkColors(dlg.EditorContext, dlg.ColorPanel);
        DialogResult result;
        try
        {
            result = dlg.ShowDialog(this);
        }
        finally
        {
            unlink();
        }
        if (result != DialogResult.OK) return;
        var look = dlg.Look;
        var size = new System.Drawing.Size(look.Width, look.Height);
        var transforms = p.GetModelTransforms(layer);
        var next = ModelObject.Create(ModelSource.FromPixelModel(dlg.Model, model.Source.Name), look, dlg.Fit) with { Pivot = model.Pivot };
        var built = BuildModelLayer(model.Source.Name, (_, ct) => new ModelLayerBuild(next, next.RenderFrames(transforms, size, ct)));
        if (built is not null) ApplyModelLayer(p, layer, built, size, transforms);
    }

    /// <summary>다시 그린 모델·그림을 레이어에 넣는다(그 사이 레이어·프레임이 바뀌었으면 하지 않음).</summary>
    private void ApplyModelLayer(SpriteProject p, Layer layer, ModelLayerBuild built, System.Drawing.Size size, ModelTransform[] transforms)
    {
        if (_ctx.Project != p || p.IndexOf(layer) < 0 || !layer.IsModel || !p.GetModelTransforms(layer).SequenceEqual(transforms)) return;
        try
        {
            _ctx.Structural(() => p.SetModelObject(layer, built.Model, size, built.Images));
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            Ui.Error(this, ex.Message);
            return;
        }
        UpdateToolUi();
    }

    /// <summary>모델 담기·그리기(진행 창 — 취소하면 null, 읽지 못하면 알리고 null).</summary>
    private ModelLayerBuild? BuildModelLayer(string name, Func<IProgress<int>, CancellationToken, ModelLayerBuild> work)
    {
        try
        {
            return ProgressDialog<ModelLayerBuild>.Run(this, UiStrings.Model_RenderingTitle, UiStrings.FormatModel_Rendering(name: name), 0, work);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            Ui.Error(this, ex.Message);
            return null;
        }
    }

    /// <summary>담은 모델과 프레임마다 그린 그림(프레임 차례).</summary>
    private sealed record ModelLayerBuild(ModelObject Model, PixelImage[] Images);
}
