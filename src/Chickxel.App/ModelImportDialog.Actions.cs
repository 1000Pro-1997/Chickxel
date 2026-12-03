using Chickxel.App.Localization;
using Chickxel.Core.Scene3D;

namespace Chickxel.App;

// '3D 모델' 작업 화면 탭의 아래 단추: 3D 파일로 저장… · 3D 레이어로 넣기 · 픽셀로 넣기, 가져오기 단추는 '2D 픽셀로 변환(베타)' — 픽셀로 3D 만들기와 같은 단추 차례.
public sealed partial class ModelImportDialog
{
    /// <summary>작업 화면 탭으로 쓸 때 더한 단추(모델이 있을 때만 켬 — <see cref="ShowModelState"/>).</summary>
    private Button[] _workspaceButtons = [];

    /// <summary>
    /// 픽셀로 3D 만들기에서 넘어온 모델의 사본(3D 레이어로 넣으면 이 모델로 — 다시 열면 그 창에서 칠하고 고침). 모델 파일을 열면 null.
    /// </summary>
    public PixelModel? PixelSource { get; set; }

    /// <summary>
    /// 작업 화면 '3D 모델' 탭으로 쓴다: 아래에 '3D 파일로 저장…'(이 창에서 바로) · '3D 레이어로 넣기'(<paramref name="addLayer"/>) ·
    /// '픽셀로 넣기'(<paramref name="addPixels"/>)를 더하고, 가져오기 단추 글을 '2D 픽셀로 변환(베타)'로 바꾼다.
    /// </summary>
    public void ShowWorkspaceActions(Action<ModelImportDialog> addLayer, Action<ModelImportDialog> addPixels)
    {
        OkButton.Content = string.Format(System.Globalization.CultureInfo.CurrentCulture, UiStrings.BetaName, UiStrings.Model_ConvertPixels);
        OkButton.Width = double.NaN;
        OkButton.MinWidth = 90;
        OkButton.Tip(UiStrings.Model_ConvertPixelsTip);
        Button Action(VectorIcon? icon, string text, string tip, Action run)
        {
            var b = icon is { } i ? Ui.Button(i, text, (_, _) => Dispatcher.UIThread.Post(Run)) : Ui.Button(text, (_, _) => Dispatcher.UIThread.Post(Run));
            return b.Tip(tip);

            void Run()
            {
                if (_scene is null) Ui.Info(this, UiStrings.Model_NoModel);
                else run();
            }
        }
        _workspaceButtons =
        [
            Action(null, UiStrings.PixelModel_ExportGlb, UiStrings.Model_SaveGlbTip, SaveGlb),
            Action(VectorIcon.Cube, UiStrings.Model3D_AddLayerButton, UiStrings.Model_AddLayerTip, () => addLayer(this)),
            Action(VectorIcon.ImageDown, UiStrings.PixelModel_ExportPixels, UiStrings.Model_AddPixelsTip, () => addPixels(this)),
        ];
        foreach (var b in _workspaceButtons) AddFooter(b, OkButton);
        ShowModelState();
    }

    /// <summary>
    /// '3D 파일로 저장…': 지금 모델을 GLB로. 연 파일이 GLB면 그 파일을 그대로 복사하고(애니메이션까지), 다른 형식이나 앱에서 만든 장면은 메시·재질·텍스처를
    /// GLB로 바꿔 쓴다(뼈대·애니메이션은 빠짐).
    /// </summary>
    private void SaveGlb()
    {
        var scene = Scene;
        string name = ModelPath is { } file ? Path.GetFileNameWithoutExtension(file) : string.IsNullOrWhiteSpace(scene.Name) ? "model" : scene.Name;
        if (Ui.SaveFile(this, UiStrings.PixelModel_ExportGlb, _folder, name + GltfWriter.Extension, GltfWriter.Extension,
                new FileFilter(UiStrings.PixelModel_GlbFilter, "*" + GltfWriter.Extension)) is not { } path) return;
        var source = ModelPath;
        try
        {
            WorkOverlay.Run(this, UiStrings.Busy_Exporting, _ =>
            {
                if (source is not null && string.Equals(Path.GetExtension(source), GltfWriter.Extension, StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.Equals(Path.GetFullPath(source), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase)) File.Copy(source, path, overwrite: true);
                }
                else GltfWriter.Write(scene, path);
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Ui.Error(this, UiStrings.FormatPixelModel_SaveFailed(message: ex.Message));
        }
    }
}
