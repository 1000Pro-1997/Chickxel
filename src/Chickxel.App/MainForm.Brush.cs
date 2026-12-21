using Chickxel.App.Localization;
using Chickxel.Core.Assets;
using Chickxel.Core.IO;

namespace Chickxel.App;

// 브러시 도구의 내 브러시 모음은 설정(settings.json)과 따로 앱 설정 폴더의 Brushes/brushes.json 한 파일에 둔다: 패널을 만들기 전에 읽고, 고칠 때마다 바로 저장.
// 홈페이지(상점)·패키지 파일에서 받은 브러시(에셋 저장소의 brush 에셋)는 그 파일에 넣지 않고 저장소가 바뀔 때마다 받은 브러시 목록(읽기 전용)으로 넣는다.
public sealed partial class MainForm
{
    /// <summary>내 브러시 모음 파일(<see cref="Platform.AppFolder"/>/Brushes/<see cref="BrushLibrary.FileName"/>).</summary>
    private static string BrushesPath => Path.Combine(Platform.AppFolder, "Brushes", BrushLibrary.FileName);

    /// <summary>모음을 읽어 넣고(없으면 기본 브러시), 고치면 저장하게 한다(생성자에서 패널보다 먼저 한 번). 받은 브러시는 에셋 저장소를 연 뒤에 넣는다.</summary>
    private void LoadBrushes()
    {
        _ctx.Brushes = BrushLibrary.Load(BrushesPath, EditorContext.DefaultBrushes());
        _ctx.BrushesChanged += (_, _) => SaveBrushes();
        Dispatcher.UIThread.Post(() =>
        {
            LoadInstalledBrushes();
            AppAssets.Changed += () => Dispatcher.UIThread.Post(LoadInstalledBrushes);
        }, DispatcherPriority.Background);
    }

    /// <summary>받은 브러시 목록: 상점·패키지 파일에서 온 <c>brush</c> 에셋(이름표 = 에셋 ID, 이름 = 화면 언어의 이름). 이 컴퓨터에서 올리려고 떠 둔 것은 넣지 않는다.</summary>
    private void LoadInstalledBrushes()
        => _ctx.InstalledBrushes = AppAssets.Catalog.Brushes
            .Where(entry => entry.Source != AssetSources.Local && entry.Brush is not null)
            .Select(entry => entry.Brush! with { Id = entry.Id, Name = entry.DisplayName })
            .ToList();

    private void SaveBrushes()
    {
        try { _ctx.Brushes.Save(BrushesPath); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowMessage(UiStrings.FormatBrush_SaveFailed(error: ex.Message));
        }
    }
}
