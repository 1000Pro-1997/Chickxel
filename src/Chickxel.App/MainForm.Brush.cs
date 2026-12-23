using Chickxel.App.Localization;
using Chickxel.Core.Assets;
using Chickxel.Core.IO;

namespace Chickxel.App;

// 브러시 도구의 내 브러시 모음은 설정(settings.json)과 따로 앱 설정 폴더의 Brushes/brushes.json 한 파일에 둔다: 패널을 만들기 전에 읽고, 고칠 때마다 바로 저장.
// 홈페이지(상점)·패키지 파일에서 받은 브러시와 앱이 기본으로 넣은 공식 기본 브러시(에셋 저장소의 brush 에셋)는 그 파일에 넣지 않고 저장소가 바뀔 때마다 받은 브러시 목록(읽기 전용)으로 넣는다.
public sealed partial class MainForm
{
    /// <summary>내 브러시 모음 파일(<see cref="Platform.AppFolder"/>/Brushes/<see cref="BrushLibrary.FileName"/>).</summary>
    private static string BrushesPath => Path.Combine(Platform.AppFolder, "Brushes", BrushLibrary.FileName);

    /// <summary>
    /// 모음을 읽어 넣고(없으면 빈 모음 — 기본 브러시는 공식 패키지로 받은 브러시에 들어옴, <see cref="OfficialBrushes"/>), 고치면 저장하게 한다(생성자에서 패널보다 먼저 한 번).
    /// 받은 브러시는 에셋 저장소를 연 뒤에 넣는다.
    /// </summary>
    private void LoadBrushes()
    {
        _ctx.Brushes = BrushLibrary.Load(BrushesPath, []);
        _ctx.BrushesChanged += (_, _) => SaveBrushes();
        Dispatcher.UIThread.Post(() =>
        {
            LoadInstalledBrushes();
            AppAssets.Changed += () => Dispatcher.UIThread.Post(LoadInstalledBrushes);
        }, DispatcherPriority.Background);
    }

    /// <summary>
    /// 받은 브러시 목록: 상점·패키지 파일·앱의 공식 패키지에서 온 <c>brush</c> 에셋(이름표 = 에셋 ID, 이름 = 화면 언어의 이름 — 공식 기본 브러시가 먼저, 그 차례대로).
    /// 이 컴퓨터에서 올리려고 떠 둔 것은 넣지 않는다. 넣은 뒤 예전 기본 브러시 사본을 치운다(<see cref="ReplaceOldDefaultBrushes"/>).
    /// </summary>
    private void LoadInstalledBrushes()
    {
        var rank = OfficialBrushes.Items.Select((item, i) => (Id: OfficialBrushes.PackageId(item), Rank: i)).ToDictionary(x => x.Id, x => x.Rank, StringComparer.Ordinal);
        var entries = AppAssets.Catalog.Brushes.Where(entry => entry.Source != AssetSources.Local && entry.Brush is not null)
            .OrderBy(entry => entry.Store is { } store && rank.TryGetValue(store.PackageId, out int at) ? at : int.MaxValue)
            .ToList();
        _ctx.InstalledBrushes = entries.Select(entry => entry.Brush! with { Id = entry.Id, Name = entry.DisplayName }).ToList();
        ReplaceOldDefaultBrushes(entries);
    }

    /// <summary>
    /// 예전 앱이 내 브러시 모음에 넣어 둔 기본 브러시 중 고치지 않은 것(값·이름 그대로 — <see cref="OfficialBrushes.MatchesDefault"/>)을, 같은 공식 기본 브러시가 받은 브러시로 들어와 있으면 모음에서 뺀다.
    /// 그 브러시를 고르고 있었으면 받은 기본 브러시를 고른다.
    /// </summary>
    private void ReplaceOldDefaultBrushes(IReadOnlyList<AssetEntry> installed)
    {
        var names = EditorContext.DefaultBrushes();
        var library = _ctx.Brushes;
        string? selected = _ctx.BrushPresetId, select = null;
        bool changed = false;
        for (int i = 0; i < OfficialBrushes.Items.Count && i < names.Count; i++)
        {
            var item = OfficialBrushes.Items[i];
            string packageId = OfficialBrushes.PackageId(item);
            if (installed.FirstOrDefault(entry => entry.Store?.PackageId == packageId) is not { } official) continue;
            foreach (var old in library.Presets.Where(p => OfficialBrushes.MatchesDefault(p, item, names[i].Name)).ToList())
            {
                library.Presets.Remove(old);
                if (old.Id == selected) select = official.Id;
                changed = true;
            }
        }
        if (!changed) return;
        if (select is not null) _ctx.BrushPresetId = select;
        _ctx.NotifyBrushesEdited();
    }

    private void SaveBrushes()
    {
        try { _ctx.Brushes.Save(BrushesPath); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowMessage(UiStrings.FormatBrush_SaveFailed(error: ex.Message));
        }
    }
}
