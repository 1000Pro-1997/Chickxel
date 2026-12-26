using System.Globalization;
using Chickxel.App.Localization;
using Chickxel.Core.Assets;

namespace Chickxel.App;

/// <summary>
/// 상점 패키지 하나를 보이는 창 — 홈페이지 "Chickxel에서 열기"(<c>chickxel://asset/ID</c>, <see cref="Activation.OpenPackage"/>)로 뜬다. 앱 안에서는 상점 목록을
/// 보이지 않으므로(상점은 홈페이지에서 둘러봄 — 에셋 관리자의 상점 둘러보기) 이 창이 상점에서 받는 유일한 자리다.
/// 그 패키지만 서버에 물어(막 올린 패키지도 보이게 — <see cref="RemoteAssetClient.FindPackageAsync"/>, 연결하지 못하면 받아 둔 목록에서) 미리보기·이름·설명·
/// 정보 표(ID·버전·설치한 버전·작성자·라이선스·종류·필요한 앱 버전·크기·올린 날·고친 날·검토·태그)와 설치(새 버전이면 업데이트) 단추, 홈페이지에서 보기를 둔다.
/// 내려받는 동안 진행 막대와 취소 단추를 두고(SHA-256이 맞을 때만 설치), 설치하면 창을 닫고 에셋 관리자에서 들어간 에셋을 고른다
/// (<see cref="AssetManagerWindow.ShowInstalled"/>). 이미 같은 버전을 설치했으면 설치 대신 에셋 관리자에서 보기.
/// 이미 떠 있으면 새 링크는 그 창에서 보인다.
/// </summary>
public sealed class StorePackageWindow : DialogBase
{
    private static StorePackageWindow? s_current;
    private readonly CancellationTokenSource _closing = new();
    private CancellationTokenSource? _download;
    private double _downloadFraction;
    private DownloadProgressRow? _downloadRow;
    /// <summary>보이는(찾는 중인) 패키지 ID와 찾은 줄(못 찾았으면 null).</summary>
    private string _packageId = "";
    private RemoteCatalogEntry? _entry;
    /// <summary>창을 닫은 뒤 에셋 관리자에서 고를 에셋(설치했거나 에셋 관리자에서 보기를 누름 — 없으면 null).</summary>
    private string? _showAssetId;

    /// <summary>패키지 <paramref name="packageId"/>를 보인다(창이 이미 떠 있으면 그 창에서). 설치하고 닫으면 에셋 관리자에서 그 에셋을 고른다.</summary>
    public static void Show(Window owner, string packageId)
    {
        if (s_current is { } open)
        {
            open.Activate();
            open.Load(packageId);
            return;
        }
        var window = new StorePackageWindow(packageId);
        window.ShowDialog(owner);
        if (window._showAssetId is { } assetId) AssetManagerWindow.ShowInstalled(owner, assetId);
    }

    private StorePackageWindow(string packageId) : base(UiStrings.Assets_Title)
    {
        s_current = this;
        CloseOnly();
        Width = 560;
        SizeToContent = SizeToContent.Height;
        Body.Spacing = 6;
        this.HelpAt("screen-asset-manager-store");
        Closed += (_, _) =>
        {
            _closing.Cancel();
            if (s_current == this) s_current = null;
        };
        Load(packageId);
    }

    private static string F(string format, params object?[] args) => string.Format(CultureInfo.CurrentCulture, format, args);

    /// <summary>패키지를 서버에 묻고(찾는 동안 불러오는 중) 보인다. 연결하지 못하면 받아 둔 목록에서 찾고, 그래도 없으면 까닭을 보인다. 그 사이 다른 링크를 열면 그쪽이 이어 간다.</summary>
    private async void Load(string packageId)
    {
        if (_download is not null) return;
        _packageId = packageId;
        _entry = null;
        Title = UiStrings.Assets_Title;
        Body.Children.Clear();
        var busy = BusySpinner.Busy(F(UiStrings.Assets_LinkLoading, packageId));
        busy.Margin = new Thickness(0, 40);
        Body.Children.Add(busy);
        RemoteCatalogEntry? found;
        string? error = null;
        try
        {
            found = await AppAssets.Remote.FindPackageAsync(packageId, _closing.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (RemoteAssetException ex)
        {
            found = StoreUpdates.Find(packageId);
            error = ex.Message;
        }
        if (_closing.IsCancellationRequested || _packageId != packageId) return;
        _entry = found;
        if (found is not null)
        {
            ShowEntry();
            return;
        }
        Body.Children.Clear();
        Body.Children.Add(new TextBlock
        {
            Text = error is null ? F(UiStrings.Assets_LinkNotFound, packageId) : F(UiStrings.EffectUpdates_FetchFailed, error),
            Foreground = AppTheme.WarningBrush, TextWrapping = TextWrapping.Wrap,
        });
        Body.Children.Add(AssetManagerWindow.ActionPanel(WebButton(packageId)));
    }

    /// <summary>찾은 패키지의 상세(에셋 관리자의 상점 상세와 같은 차례)와 동작 단추.</summary>
    private void ShowEntry()
    {
        if (_entry is not { } entry) return;
        Title = entry.DisplayName;
        Body.Children.Clear();
        Body.Children.Add(AssetManagerWindow.TitleText(entry.DisplayName));
        if (entry.Preview is not null) Body.Children.Add(new RemotePreviewView(entry));
        Body.Children.Add(new TextBlock { Text = entry.DisplaySummary, TextWrapping = TextWrapping.Wrap, Foreground = AppTheme.TextBrush });
        var installedEntry = InstalledFrom(entry);
        var installed = installedEntry?.Store;
        Body.Children.Add(AssetManagerWindow.FactsGrid(
            (UiStrings.Assets_Id, entry.Id),
            (UiStrings.Assets_Version, entry.Version),
            (UiStrings.Assets_InstalledColumn, installed?.Version),
            (UiStrings.Assets_Author, IdentityBadge.Author(entry.Author, 16, level: entry.AuthorLevel, rewards: entry.AuthorRewards)),
            (UiStrings.Assets_License, entry.License),
            (IsSingleAsset(entry) ? UiStrings.Assets_Kind : UiStrings.Assets_Contents, KindText(entry)),
            (UiStrings.Assets_MinApp, entry.MinAppVersion),
            (UiStrings.Assets_Size, SizeText(entry.Package.Size)),
            (UiStrings.Assets_Published, entry.Published.ToString("d", CultureInfo.CurrentCulture)),
            (UiStrings.Assets_Updated, entry.Updated.ToString("d", CultureInfo.CurrentCulture)),
            (UiStrings.Assets_Review, entry.Review switch
            {
                RemoteReview.Official => UiStrings.Assets_ReviewOfficial,
                RemoteReview.Community => UiStrings.Assets_ReviewCommunity,
                _ => UiStrings.Assets_ReviewReviewed,
            }),
            (UiStrings.Assets_Tags, string.Join(", ", entry.Tags))));
        string? reason = entry.IncompatibleReason(AppAssets.Options.AppVersion);
        if (reason is not null)
            Body.Children.Add(new TextBlock { Text = F(UiStrings.Assets_Incompatible, reason), Foreground = AppTheme.WarningBrush, TextWrapping = TextWrapping.Wrap });
        else if (installedEntry is { Modified: true } && installed is not null && entry.SemanticVersion > installed.SemanticVersion)
            Body.Children.Add(new TextBlock { Text = UiStrings.Assets_UpdateReplacesChanges, Foreground = AppTheme.WarningBrush, TextWrapping = TextWrapping.Wrap });

        var web = WebButton(entry.Id);
        if (_download is not null)
        {
            _downloadRow = new DownloadProgressRow(_downloadFraction, () => _download?.Cancel());
            Body.Children.Add(_downloadRow);
            Body.Children.Add(AssetManagerWindow.ActionPanel(web));
            return;
        }
        Control main;
        if (installed is null || entry.SemanticVersion > installed.SemanticVersion)
        {
            var install = Ui.Button(VectorIcon.Download, installed is null ? UiStrings.Assets_Install : F(UiStrings.Assets_UpdateTo, entry.Version), (_, _) => Install(entry));
            install.IsEnabled = reason is null;
            main = install;
        }
        else
            main = Ui.Button(VectorIcon.Package, UiStrings.EffectPreset_ShowInManager, (_, _) =>
            {
                _showAssetId = installedEntry!.Id;
                Close();
            });
        Body.Children.Add(AssetManagerWindow.ActionPanel(main, web));
    }

    /// <summary>홈페이지의 그 패키지 쪽을 여는 단추(청록 바깥 링크).</summary>
    private Button WebButton(string packageId)
    {
        var url = AppCommunity.Client.PackagePageUrl(packageId);
        return Ui.ActionButton(VectorIcon.ExternalLink, UiStrings.Assets_OpenWebsite, (_, _) => AppCommunity.Open(this, url)).Tip(url.AbsoluteUri);
    }

    /// <summary>
    /// 패키지를 내려받아(SHA-256 확인) 에셋을 저장소에 넣는다(<see cref="AppAssets.InstallRemoteAsync"/>). 내려받는 동안 진행 막대와 취소 단추를 보이고,
    /// 넣으면 창을 닫는다(닫은 뒤 에셋 관리자에서 처음 들어간 에셋을 고름). 취소·실패면 그대로 둔다.
    /// </summary>
    private async void Install(RemoteCatalogEntry entry)
    {
        if (_download is not null) return;
        if (entry.IncompatibleReason(AppAssets.Options.AppVersion) is { } reason)
        {
            Ui.Warn(this, reason, UiStrings.Assets_Title);
            return;
        }
        var cancel = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token);
        _download = cancel;
        _downloadFraction = 0;
        ShowEntry();
        IReadOnlyList<AssetEntry>? installed;
        try
        {
            installed = await AppAssets.InstallRemoteAsync(this, entry, new Progress<double>(fraction =>
            {
                _downloadFraction = fraction;
                _downloadRow?.Report(fraction);
            }), cancel.Token);
        }
        finally
        {
            _download = null;
            _downloadRow = null;
            cancel.Dispose();
        }
        if (_closing.IsCancellationRequested) return;
        if (installed is [var first, ..])
        {
            _showAssetId = first.Id;
            Close();
            return;
        }
        ShowEntry();
    }

    /// <summary>이 상점 패키지에서 받은(또는 그 ID로 올린) 첫 에셋(없으면 null).</summary>
    private static AssetEntry? InstalledFrom(RemoteCatalogEntry entry) => AppAssets.Catalog.FromPackage(entry.Id).FirstOrDefault();

    /// <summary>상점 항목이 에셋 하나인지(지금 상점은 모두 그렇다 — 여럿이면 종류마다 개수로 보인다).</summary>
    private static bool IsSingleAsset(RemoteCatalogEntry entry) => entry.Kinds.Count == 1 && entry.Kinds.First().Value == 1;

    /// <summary>종류 글: 에셋 하나면 그 종류("스크립트 효과"), 여럿이면 들어 있는 종류만 "효과 레시피 3개, 그라데이션 8개"처럼(앱이 모르는 종류는 kind 값 그대로).</summary>
    private static string KindText(RemoteCatalogEntry entry)
        => IsSingleAsset(entry) ? AssetManagerWindow.KindText(entry.Kinds.First().Key)
            : string.Join(", ", entry.Kinds.OrderBy(pair => AssetManagerWindow.KindOrder(pair.Key))
                .ThenBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => pair.Key switch
                {
                    AssetKinds.EffectRecipe => F(UiStrings.Assets_ContentsRecipes, pair.Value),
                    AssetKinds.Gradient => F(UiStrings.Assets_ContentsGradients, pair.Value),
                    AssetKinds.EffectScript => F(UiStrings.Assets_ContentsScripts, pair.Value),
                    AssetKinds.ShapeSet => F(UiStrings.Assets_ContentsShapeSets, pair.Value),
                    AssetKinds.Brush => F(UiStrings.Assets_ContentsBrushes, pair.Value),
                    AssetKinds.BrushTip => F(UiStrings.Assets_ContentsBrushTips, pair.Value),
                    AssetKinds.Vfx => F(UiStrings.Vfx_AssetsContents, pair.Value),
                    _ => F(UiStrings.Assets_ContentsOther, pair.Key, pair.Value),
                }));

    private static string SizeText(long bytes)
        => bytes < 1024 ? F(UiStrings.Assets_SizeBytes, bytes) : F(UiStrings.Assets_SizeKilobytes, Math.Ceiling(bytes / 1024.0));
}

/// <summary>내려받는 동안의 줄: 진행 막대 + 퍼센트 + 취소 단추(에셋 관리자 상세의 하나씩 업데이트·상점 패키지 창).</summary>
internal sealed class DownloadProgressRow : StackPanel
{
    private readonly ProgressBar _bar;
    private readonly TextBlock _text;

    public DownloadProgressRow(double fraction, Action cancel)
    {
        _bar = new ProgressBar { Minimum = 0, Maximum = 1, Width = 220, MinWidth = 220, Height = 4, MinHeight = 4, Foreground = AppTheme.AccentBrush };
        _text = new TextBlock { Foreground = AppTheme.TextBrush, VerticalAlignment = VerticalAlignment.Center };
        Orientation = Orientation.Horizontal;
        Spacing = 8;
        Margin = new Thickness(0, 4, 0, 0);
        Children.AddRange([_bar, _text, Ui.Button(VectorIcon.X, UiStrings.Assets_CancelDownload, (_, _) => cancel())]);
        Report(fraction);
    }

    public void Report(double fraction)
    {
        _bar.Value = fraction;
        _text.Text = string.Format(CultureInfo.CurrentCulture, UiStrings.Assets_Downloading, (int)Math.Floor(fraction * 100));
    }
}
