using System.Runtime.CompilerServices;
using Chickxel.App.Localization;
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
    /// 3D > 픽셀로 3D 만들기…: 처음이면 지금 프레임의 보이는 그림(빈 둘레는 잘라 냄)을 정면으로 연다. '3D로 그리기'로 닫으면 3D 모델 가져오기 창으로 넘겨
    /// 그린 프레임을 새 탭으로 열고, 가져오기를 그만두면 다시 만들기 창으로 돌아간다.
    /// </summary>
    private void ShowPixelModel()
    {
        bool practice = TutorialSpotlight.CurrentStepId == TutorialPixelModelOpenStep;
        if (!practice) _ctx.CommitFloating();
        var project = practice ? null : _ctx.Project;
        PixelModel? model = practice ? new PixelModel(new PixelImage(24, 24), 16)
            : project is null ? _loosePixelModel : _pixelModels.TryGetValue(project, out var kept) ? kept : null;
        if (model is null)
        {
            var front = project is null ? null : PixelModelFront().Image;
            front ??= new PixelImage(16, 16);
            model = new PixelModel(front, Math.Clamp(front.Width, 1, PixelModel.MaxSize));
        }
        string name = practice ? UiStrings.Tutorial_ExampleTitle
            : project is null ? "pixel-3d" : Path.GetFileNameWithoutExtension(project.DisplayName) + "-3d";
        while (true)
        {
            var dlg = new PixelModelDialog(model, practice ? new Color32(255, 150, 64, 255) : _ctx.Primary, _ctx.RecentColors, _colors.Palettes, _colors.PickerMode, ToolKeyText,
                project is null ? null : PixelModelFront);
            var result = dlg.ShowDialog(this);
            model = dlg.Model;
            if (!practice)
            {
                // 창에서 고른 색·최근 색·고친 팔레트를 메인 편집기로
                _ctx.Primary = dlg.Primary;
                foreach (var c in dlg.RecentColors.Reverse()) _ctx.PushRecentColor(c);
                if (dlg.PalettesEdited)
                {
                    _colors.SetPalettes(dlg.Palettes);
                    _settings.Palettes = _colors.Palettes.Select(PaletteSetting.From).ToList();
                }
                if (project is null) _loosePixelModel = model;
                else _pixelModels.AddOrUpdate(project, model);
            }
            if (result != DialogResult.OK) return;
            var import = new ModelImportDialog(null, model.Build().Scene(name));
            // 만들기 창에서 돌려 본 각도·빛과 다듬기·외곽선으로 시작
            import.ApplyLook(dlg.Look);
            if (import.ShowDialog(this) != DialogResult.OK)
            {
                if (practice) return;
                continue;
            }
            var anim = RenderModel(this, import);
            if (anim is null) return;
            var doc = SpriteProject.FromFrames(anim.Images, anim.DurationsMs, name);
            OpenInNewTab(new OpenDocument(doc, null));
            doc.IsDirty = true;
            ShowMessage(UiStrings.FormatPixelModel_Opened(frames: anim.FrameCount, width: anim.Width, height: anim.Height));
            return;
        }
    }

    /// <summary>지금 프레임의 보이는 그림에서 빈 둘레를 잘라 낸 것(없거나 너무 크면 null과 알림 글).</summary>
    private (PixelImage? Image, string? Error) PixelModelFront()
    {
        if (_ctx.Project is not { } p) return (null, null);
        var flat = p.Flatten(_ctx.CurrentFrame);
        var bounds = flat.GetOpaqueBounds();
        if (bounds.Width <= 0 || bounds.Height <= 0) return (null, UiStrings.PixelModel_DocumentEmpty);
        if (bounds.Width > PixelModel.MaxSize || bounds.Height > PixelModel.MaxSize)
            return (null, UiStrings.FormatPixelModel_DocumentTooLarge(max: PixelModel.MaxSize, width: bounds.Width, height: bounds.Height));
        return (flat.Crop(bounds), null);
    }
}
