using Chickxel.App.Localization;
using Chickxel.Core.Assets;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>
/// 모양 펜 세트 모음을 고치는 동작(도구 설정의 세트 줄과 에셋 관리자의 모양 펜 거르기가 같이 씀): 새 세트·이름 바꾸기·지우기·내 세트로 복사·
/// 세트 파일 내보내기·가져오기, 상점에 올리기(내 에셋으로 떠 둔 사본). 고치면 <see cref="EditorContext.NotifyShapeSetsEdited"/>로 알려 메인 창이 저장하고
/// 도구 설정과 에셋 관리자가 목록을 다시 그린다. 묻는 창·오류 상자는 <c>owner</c> 위에 뜬다.
/// </summary>
internal static class ShapeSetActions
{
    /// <summary>내 세트: 세트 모음의 세트 모두(직접 만든 세트와 예전 기본 세트에서 남은 세트 — 기본 세트는 받은 세트로 설치됨).</summary>
    public static IEnumerable<StampSet> Own(EditorContext ctx) => ctx.ShapeSets.Sets;

    public static FileFilter SetFileFilter => new(UiStrings.ShapePen_SetFileType, "*" + StampLibrary.SetFileExtension);

    /// <summary>이름을 물어(처음 값 "새 세트 n") 빈 세트를 끝에 더하고 고른다. 취소하면 null.</summary>
    public static StampSet? New(Visual owner, EditorContext ctx)
    {
        var names = ctx.ShapeSets.Sets.Select(s => s.DisplayName).ToHashSet();
        int n = 1;
        while (names.Contains(UiStrings.FormatShapePen_NewSetName(number: n))) n++;
        if (InputDialog.Ask(owner, UiStrings.ShapePen_NewSetTip, UiStrings.ShapePen_SetNamePrompt, UiStrings.FormatShapePen_NewSetName(number: n)) is not { } name)
            return null;
        var set = new StampSet { Name = name };
        ctx.ShapeSets.Sets.Add(set);
        ctx.ShapePenSetId = set.Id;
        ctx.NotifyShapeSetsEdited();
        return set;
    }

    /// <summary>세트 이름을 묻고 바꾼다(받은 세트는 바꾸지 않음). 바꿨으면 true.</summary>
    public static bool Rename(Visual owner, EditorContext ctx, StampSet set)
    {
        if (ctx.IsInstalledShapeSet(set)) return false;
        if (InputDialog.Ask(owner, UiStrings.ShapePen_RenameSetTip, UiStrings.ShapePen_SetNamePrompt, set.DisplayName) is not { } name || name == set.DisplayName)
            return false;
        set.Name = name;
        ctx.NotifyShapeSetsEdited();
        return true;
    }

    /// <summary>
    /// 묻고 세트를 세트 모음에서 지운다(받은 세트는 에셋 관리자의 받은 에셋 지우기로). 고른 세트였으면 그 자리의 세트를 고른다. 지웠으면 true.
    /// </summary>
    public static bool Delete(Visual owner, EditorContext ctx, StampSet set)
    {
        int at = ctx.ShapeSets.Sets.IndexOf(set);
        if (at < 0) return false;
        if (Ui.Ask(owner, UiStrings.FormatShapePen_DeleteSetConfirm(name: set.DisplayName, count: set.Shapes.Count), UiStrings.ShapePen_DeleteSetTip,
                MessageButtons.OKCancel, MessageIcon.Warning, okText: UiStrings.ShapePen_DeleteSet) != DialogResult.OK) return false;
        bool selected = ctx.ShapePenSet == set;
        ctx.ShapeSets.Sets.RemoveAt(at);
        var sets = ctx.ShapeSets.Sets;
        if (selected) ctx.ShapePenSetId = sets.Count > 0 ? sets[Math.Min(at, sets.Count - 1)].Id : null;
        ctx.NotifyShapeSetsEdited();
        return true;
    }

    /// <summary>
    /// 받은 세트(상점·패키지 파일)를 고칠 수 있는 내 세트로 복사해 끝에 더하고 고른다(새 이름표, 이름이 겹치면 " (2)" … — 받은 원본은 그대로).
    /// </summary>
    public static StampSet CopyToMine(EditorContext ctx, StampSet set)
    {
        var copy = ShapeSetAssetFormat.Copy(set, Guid.NewGuid().ToString("N"));
        ctx.ShapeSets.AddImported(copy, set.DisplayName);
        ctx.ShapePenSetId = copy.Id;
        ctx.NotifyShapeSetsEdited();
        return copy;
    }

    /// <summary>내 세트가 받은 세트를 복사만 하고 고치지 않은 것인지(이름 빼고 같음 — 내보낼 수 없음).</summary>
    public static bool IsReceivedCopy(StampSet set)
        => AppAssets.Catalog.IsCopyOfReceived(AssetKinds.ShapeSet, new ShapeSetAsset("", set), AppAssets.MyHandle);

    /// <summary>세트를 세트 파일 하나(<see cref="StampLibrary.SetFileExtension"/>)로 내보낸다(처음 파일 이름 = 보이는 이름). 저장한 경로, 취소·실패면 null(실패는 알림).</summary>
    public static string? ExportFile(Visual owner, StampSet set)
    {
        if (IsReceivedCopy(set))
        {
            Ui.Info(owner, UiStrings.Assets_ExportReceivedAsIs, UiStrings.Assets_ExportTitle);
            return null;
        }
        var suggested = ProjectFileName.BaseNameFor(set.DisplayName) + StampLibrary.SetFileExtension;
        if (Ui.SaveFile(owner, UiStrings.ShapePen_ExportSet, null, suggested, StampLibrary.SetFileExtension, SetFileFilter) is not { } path) return null;
        try
        {
            StampLibrary.SaveSet(set, path);
            return path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Ui.Error(owner, UiStrings.FormatShapePen_ExportFailed(error: ex.Message));
            return null;
        }
    }

    /// <summary>파일이 세트 파일·PNG(모양 펜 세트로 가져올 파일)인지.</summary>
    public static bool IsSetFile(string path)
        => path.EndsWith(StampLibrary.SetFileExtension, StringComparison.OrdinalIgnoreCase) || path.EndsWith(".png", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 파일마다 새 세트로 끝에 더하고(덮어쓰지 않음 — 이름이 겹치면 " (2)" …, 이름표는 늘 새것) 마지막 세트를 고른다.
    /// 세트 파일은 그 세트, PNG는 투명한 둘레를 잘라 낸 모양 하나짜리 세트(이름 = 파일 이름). 읽을 수 없는 파일은 모아 오류 상자로 알린다.
    /// 가져온 세트들을 돌려준다.
    /// </summary>
    public static List<StampSet> Import(Visual owner, EditorContext ctx, IReadOnlyList<string> paths)
    {
        var imported = new List<StampSet>();
        var failed = new List<string>();
        foreach (var path in paths)
        {
            if (ReadSetFile(path) is { } set)
            {
                ctx.ShapeSets.AddImported(set, Path.GetFileNameWithoutExtension(path));
                imported.Add(set);
            }
            else failed.Add(Path.GetFileName(path));
        }
        if (imported.Count > 0)
        {
            ctx.ShapePenSetId = imported[^1].Id;
            ctx.NotifyShapeSetsEdited();
        }
        if (failed.Count > 0) Ui.Error(owner, UiStrings.FormatShapePen_ImportFailed(names: string.Join(", ", failed)));
        return imported;
    }

    /// <summary>가져온 세트들의 상태 줄 글("'이름' 세트를 가져왔습니다 (모양 n개)" …).</summary>
    public static string ImportedText(IEnumerable<StampSet> imported)
        => string.Join(" · ", imported.Select(s => UiStrings.FormatShapePen_Imported(name: s.DisplayName, count: s.Shapes.Count)));

    /// <summary>파일 하나를 새 세트로 읽는다(세트 파일, 또는 PNG 한 장 = 모양 하나). 읽을 수 없거나 모양으로 쓸 수 없으면 null.</summary>
    private static StampSet? ReadSetFile(string path)
    {
        try
        {
            if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return StampLibrary.ParseSet(File.ReadAllText(path));
            return StampLibrary.Trim(PngIO.Load(path)) is { } shape && !StampLibrary.TooBig(shape) ? new StampSet { Shapes = { shape } } : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>모양으로 더할 PNG 파일(여러 개)을 골라 읽는다(알파 포함). 읽지 못한 파일은 <paramref name="report"/>로 알린다. 취소하면 빈 목록.</summary>
    public static List<PixelImage?> PickPngs(Visual owner, Action<string> report)
    {
        var images = new List<PixelImage?>();
        foreach (var path in Ui.OpenFiles(owner, UiStrings.ShapePen_PngTitle, null, new FileFilter(UiStrings.ShapePen_PngFilter, "*.png")))
        {
            try { images.Add(PngIO.Load(path)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
            {
                report(UiStrings.FormatShapePen_PngFailed(name: Path.GetFileName(path), error: ex.Message));
            }
        }
        return images;
    }

    /// <summary>
    /// 그림들을 세트에 더할 모양으로 바꾼다(투명한 둘레를 잘라 냄 — 도구 설정과 기능 제작의 "모양 더하기"). 투명뿐이거나 한 변이
    /// <see cref="StampLibrary.MaxShapeSize"/>를 넘으면 건너뛰고 그 까닭을 <paramref name="problem"/>에 적는다(없으면 null).
    /// </summary>
    public static List<PixelImage> ToShapes(IEnumerable<PixelImage?> images, out string? problem)
    {
        var shapes = new List<PixelImage>();
        problem = null;
        foreach (var image in images)
        {
            if (image is null || StampLibrary.Trim(image) is not { } shape) problem = UiStrings.ShapePen_EmptyContent;
            else if (StampLibrary.TooBig(shape))
                problem = UiStrings.FormatShapePen_TooBig(width: shape.Width, height: shape.Height, max: StampLibrary.MaxShapeSize);
            else shapes.Add(shape);
        }
        return shapes;
    }

    /// <summary>
    /// 내 세트를 올리거나 패키지로 내보낼 때 떠 둔 내 에셋(<c>shape-set</c>, 이 컴퓨터에서 만든 것): 같은 이름(대소문자 무시)의 것. 없으면 null.
    /// 그 에셋의 상점 연결이 곧 이 세트를 올린 기록이다.
    /// </summary>
    public static AssetEntry? Snapshot(StampSet set)
    {
        string? handle = AppAssets.MyHandle;
        return AppAssets.Catalog.ShapeSets.FirstOrDefault(entry => entry.Source == AssetSources.Local && entry.IsOwnedBy(handle)
                                                                   && string.Equals(entry.Name, set.DisplayName, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>세트가 떠 둔 사본(<paramref name="snapshot"/>)과 달라졌는지(올린 뒤 고침).</summary>
    public static bool ChangedSince(StampSet set, AssetEntry snapshot)
        => snapshot.ContentHash != AssetContent.Hash(AssetKinds.ShapeSet, ShapeSetAsset.From(set));

    /// <summary>
    /// 세트의 지금 모습을 내 에셋으로 떠 둔다: 같은 이름으로 떠 둔 것(<see cref="Snapshot"/>)이 있으면 그 자리를 바꾸고(상점 연결은 그대로 — 다시 올리면 새 버전),
    /// 같은 내용이면 그대로 쓴다. 모양이 없거나 너무 많으면 알리고 null.
    /// </summary>
    public static AssetEntry? SaveSnapshot(Window owner, StampSet set, string title)
    {
        int max = AssetPackageLimits.Default.MaxShapesPerSet;
        if (set.Shapes.Count == 0 || set.Shapes.Count > max)
        {
            Ui.Info(owner, set.Shapes.Count == 0 ? UiStrings.ShapePen_PublishEmpty : UiStrings.FormatShapePen_PublishTooMany(max: max, count: set.Shapes.Count), title);
            return null;
        }
        var existing = Snapshot(set);
        AssetEntry? saved = null;
        return AppAssets.Try(owner, () => saved = existing is not null && !ChangedSince(set, existing) ? existing : AppAssets.Store.SaveShapeSet(existing?.Id, set),
            UiStrings.Assets_ActionError) ? saved : null;
    }

    /// <summary>내 세트를 상점에 올린다(게시 창, 로그인 필요 — <see cref="SaveSnapshot"/>으로 떠 둔 에셋을 연다). 받은 세트는 에셋 관리자에서 올린다(내 계정이 작성자일 때).</summary>
    public static async Task PublishAsync(Window owner, EditorContext ctx, StampSet set)
    {
        if (ctx.IsInstalledShapeSet(set)) return;
        if (SaveSnapshot(owner, set, UiStrings.Publish_Title) is { } saved) await AssetPublishDialog.RunAsync(owner, saved.Id);
    }

    /// <summary>
    /// 세트 목록 줄의 오른쪽 버튼 메뉴(기능 제작의 모양 펜 쪽과 캔버스 편집 중 옆 칸이 같이 씀): 캔버스에서 편집·도구에서 쓰기,
    /// 내 세트는 이름 바꾸기·복제·내보내기·올리기, 받은 세트는 내 세트로 복사·(상점에서 온 것이면) 최신 버전으로 업데이트, 그리고 에셋 관리자에서 보기·삭제.
    /// </summary>
    /// <param name="editOnCanvas">세트를 캔버스에서 고친다(받은 세트는 내 세트로 복사해서).</param>
    /// <param name="status">상태 글을 보인다(없으면 알리지 않음).</param>
    public static List<object> Menu(Func<Window> owner, EditorContext ctx, StampSet set, Action<StampSet> editOnCanvas, Action<string>? status = null)
    {
        bool received = ctx.IsInstalledShapeSet(set);
        var entry = received ? AppAssets.Catalog.Find(set.Id) : null;
        var items = new List<object>
        {
            AssetMenu.Item(VectorIcon.Image, UiStrings.ShapeMaker_EditOnCanvas, () => editOnCanvas(set)),
            AssetMenu.Item(VectorIcon.MousePointerClick, UiStrings.ShapeMaker_UseInTool, () =>
            {
                ctx.ShapePenSetId = set.Id;
                status?.Invoke(UiStrings.FormatShapeMaker_Used(name: set.DisplayName));
            }),
            new Separator(),
        };
        if (received)
        {
            items.Add(AssetMenu.Item(VectorIcon.Copy, UiStrings.Assets_CopyToMySets, () => CopyToMine(ctx, set)));
            if (entry is not null && AssetMenu.Update(owner, entry, status) is { } update) items.Add(update);
        }
        else
        {
            items.Add(AssetMenu.Item(VectorIcon.Pencil, UiStrings.Assets_Rename, () => Rename(owner(), ctx, set)));
            items.Add(AssetMenu.Item(VectorIcon.Copy, UiStrings.BrushMaker_Duplicate, () => CopyToMine(ctx, set)));
            items.Add(AssetMenu.Item(VectorIcon.Upload, UiStrings.ShapePen_ExportSet, () =>
            {
                if (ExportFile(owner(), set) is { } path) status?.Invoke(UiStrings.FormatBrushMaker_Exported(path: path));
            }));
            items.Add(AssetMenu.Item(VectorIcon.Globe, UiStrings.Assets_Publish, async () => await PublishAsync(owner(), ctx, set)));
        }
        items.Add(new Separator());
        items.Add(AssetMenu.Item(VectorIcon.Package, UiStrings.EffectPreset_ShowInManager, () => AssetManagerWindow.OpenShapeSets(owner(), set.Id)));
        items.Add(AssetMenu.Item(VectorIcon.Trash, UiStrings.Assets_Delete, () =>
        {
            if (!received) Delete(owner(), ctx, set);
            else if (entry is not null) AssetMenu.Delete(owner(), entry);
        }));
        return items;
    }
}
