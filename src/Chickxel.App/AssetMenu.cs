using Chickxel.App.Localization;
using Avalonia.VisualTree;
using Chickxel.Core.Assets;

namespace Chickxel.App;

/// <summary>
/// 기능 제작·옆 칸의 에셋 목록(브러시·모양 펜 세트·브러시 모양·그라데이션)이 같이 쓰는 오른쪽 버튼 메뉴 조각:
/// 메뉴 줄, 상점에서 온 에셋의 "최신 버전으로 업데이트"(또는 최신 표시 — <see cref="AppAssets.Latest"/>), 에셋 지우기(묻고, 공식 기본 에셋이면 되돌리기 안내).
/// 목록마다의 동작(이름 바꾸기·복제·내보내기 등)은 그 목록이 더한다.
/// </summary>
internal static class AssetMenu
{
    /// <summary>업데이트를 내려받는 중(그동안 메뉴의 업데이트를 끔).</summary>
    private static bool s_updating;

    /// <summary>메뉴 줄 하나(아이콘 + 글자).</summary>
    public static MenuItem Item(VectorIcon icon, string header, Action click, bool enabled = true)
    {
        var item = new MenuItem { Header = header, Icon = Ui.Icon(icon, 14), IsEnabled = enabled };
        item.Click += (_, _) => click();
        return item;
    }

    /// <summary>
    /// 상점에서 온 에셋(<paramref name="entry"/>에 상점 연결이 있고 온라인 목록에 있을 때)의 업데이트 줄: 더 새 버전이 있으면 "최신 버전(x)으로 업데이트",
    /// 아니면 꺼진 "최신 버전입니다(x)". 그 밖이면 null. 업데이트 결과는 <paramref name="status"/>로 알린다(없으면 알리지 않음).
    /// </summary>
    public static MenuItem? Update(Func<Window> owner, AssetEntry entry, Action<string>? status = null)
    {
        if (entry.Store is not { } store || AppAssets.Latest(store.PackageId) is not { } latest) return null;
        return latest.SemanticVersion.CompareTo(store.SemanticVersion) > 0
            ? Item(VectorIcon.Download, UiStrings.FormatAssetMenu_UpdateTo(version: latest.Version), () => UpdateAsync(owner(), latest, status), enabled: !s_updating)
            : Item(VectorIcon.Check, UiStrings.FormatAssetMenu_UpToDate(version: store.Version), () => { }, enabled: false);
    }

    /// <summary>온라인 목록의 최신 버전 <paramref name="latest"/>를 내려받아 설치한다(이 앱 버전에서 쓸 수 없으면 까닭을 알림). 목록은 저장소가 바뀌면 다시 그려진다.</summary>
    private static async void UpdateAsync(Window owner, RemoteCatalogEntry latest, Action<string>? status)
    {
        if (s_updating) return;
        if (latest.IncompatibleReason(AppAssets.Options.AppVersion) is { } reason)
        {
            Ui.Warn(owner, reason, UiStrings.AssetMenu_UpdateTitle);
            return;
        }
        s_updating = true;
        status?.Invoke(UiStrings.FormatAssetMenu_Updating(name: latest.Name));
        try
        {
            bool done = await AppAssets.InstallRemoteAsync(owner, latest, null, CancellationToken.None) is not null;
            status?.Invoke(done ? UiStrings.FormatAssetMenu_Updated(name: latest.Name, version: latest.Version) : "");
        }
        finally
        {
            s_updating = false;
        }
    }

    /// <summary>
    /// 에셋을 묻고 지운다(받은 것·내 것 모두 — 에셋 관리자의 삭제와 같음). 앱이 기본으로 넣은 공식 에셋이면 되돌리기로 다시 넣을 수 있다는 안내를 붙인다
    /// (<paramref name="officialNote"/> — 없으면 공통 안내). 지웠으면 true.
    /// </summary>
    public static bool Delete(Visual owner, AssetEntry entry, string? officialNote = null)
    {
        string question = string.Format(System.Globalization.CultureInfo.CurrentCulture, UiStrings.Assets_DeleteAssetQuestion, entry.DisplayName);
        if (BundledPackages.IsBundled(entry)) question += "\n\n" + (officialNote ?? UiStrings.Assets_DeleteOfficialNote);
        if (Ui.Ask(owner, question, UiStrings.Assets_Delete, MessageButtons.YesNo, MessageIcon.Question) != DialogResult.Yes) return false;
        return AppAssets.Try(owner, () => AppAssets.Store.Remove(entry.Id), UiStrings.Assets_ActionError);
    }

    /// <summary>즐겨찾기 넣기·빼기 줄.</summary>
    public static MenuItem Favorite(Visual owner, AssetEntry entry)
        => Item(VectorIcon.Star, entry.Favorite ? UiStrings.GradientPreset_RemoveFavorite : UiStrings.GradientPreset_AddFavorite,
            () => AppAssets.Try(owner, () => AppAssets.Store.SetFavorite(entry.Id, !entry.Favorite), UiStrings.Assets_ActionError));

    /// <summary>목록(<paramref name="list"/>)에서 오른쪽 버튼을 누른 줄의 항목(<typeparamref name="T"/>)으로 메뉴를 띄운다(<paramref name="build"/> — 빈 목록이면 띄우지 않음).</summary>
    public static void Attach<T>(ListBox list, Func<T, IReadOnlyList<object>> build) where T : class
    {
        list.ContextRequested += (_, e) =>
        {
            if ((e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext is not T item) return;
            var items = build(item);
            if (items.Count == 0) return;
            PopupMenus.Show(list, items, e);
            e.Handled = true;
        };
    }
}
