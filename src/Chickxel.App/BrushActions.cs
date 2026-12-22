using Chickxel.App.Localization;
using Chickxel.Core.Assets;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;

namespace Chickxel.App;

/// <summary>
/// 내 브러시 모음을 고치는 동작(도구 설정의 브러시 줄과 에셋 관리자의 브러시 거르기가 같이 씀): 새로·복제·이름 바꾸기·지우기·기본 브러시 되돌리기·
/// 받은 브러시를 내 브러시로 복사·브러시 파일 가져오기·내보내기, 홈페이지에 올리기(내 에셋으로 떠 둔 사본). 고치면 <see cref="EditorContext.NotifyBrushesEdited"/>로 알려
/// 메인 창이 저장하고 도구 설정과 에셋 관리자가 목록을 다시 그린다. 묻는 창·오류 상자는 <c>owner</c> 위에 뜬다.
/// </summary>
internal static class BrushActions
{
    public static FileFilter FileFilter => new(UiStrings.Brush_FileType, "*" + BrushLibrary.FileExtension);

    /// <summary>파일이 브러시 파일인지.</summary>
    public static bool IsBrushFile(string path) => path.EndsWith(BrushLibrary.FileExtension, StringComparison.OrdinalIgnoreCase);

    /// <summary>값을 새 이름표의 내 브러시로 끝에 더하고(이름이 겹치면 " (2)" …) 고른다.</summary>
    public static BrushPreset Add(EditorContext ctx, BrushPreset preset)
    {
        var library = ctx.Brushes;
        var added = preset.Normalized() with { Id = Guid.NewGuid().ToString("N"), Name = library.UniqueName(preset.Name) };
        library.Presets.Add(added);
        ctx.BrushPresetId = added.Id;
        ctx.NotifyBrushesEdited();
        return added;
    }

    /// <summary>이름을 물어(처음 값 "브러시 n") 기본 둥근 브러시 값으로 새 브러시를 더한다. 취소하면 null.</summary>
    public static BrushPreset? New(Visual owner, EditorContext ctx)
    {
        var names = ctx.Brushes.Presets.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        int n = 1;
        while (names.Contains(UiStrings.FormatBrush_NewName(number: n))) n++;
        if (InputDialog.Ask(owner, UiStrings.Brush_NewTip, UiStrings.Brush_NamePrompt, UiStrings.FormatBrush_NewName(number: n)) is not { } name) return null;
        return Add(ctx, EditorContext.DefaultBrushes()[0] with { Name = name });
    }

    /// <summary>이름을 묻고 바꾼다(받은 브러시는 바꾸지 않음). 바꿨으면 true.</summary>
    public static bool Rename(Visual owner, EditorContext ctx, BrushPreset preset)
    {
        if (ctx.Brushes.Find(preset.Id) is null) return false;
        if (InputDialog.Ask(owner, UiStrings.Brush_RenameTip, UiStrings.Brush_NamePrompt, preset.Name) is not { } name || name == preset.Name) return false;
        ctx.Brushes.Replace(preset with { Name = ctx.Brushes.UniqueName(name, preset.Id) });
        ctx.NotifyBrushesEdited();
        return true;
    }

    /// <summary>묻고 내 브러시를 지운다. 고른 브러시였으면 그 자리의 브러시를 고른다. 지웠으면 true.</summary>
    public static bool Delete(Visual owner, EditorContext ctx, BrushPreset preset)
    {
        var library = ctx.Brushes;
        int at = library.Presets.FindIndex(b => b.Id == preset.Id);
        if (at < 0) return false;
        if (Ui.Ask(owner, UiStrings.FormatBrush_DeleteConfirm(name: preset.Name), UiStrings.Brush_DeleteTip, MessageButtons.OKCancel, MessageIcon.Warning,
                okText: UiStrings.Brush_Delete) != DialogResult.OK) return false;
        bool selected = ctx.BrushPresetId == preset.Id;
        library.Presets.RemoveAt(at);
        if (selected) ctx.BrushPresetId = library.Presets.Count > 0 ? library.Presets[Math.Min(at, library.Presets.Count - 1)].Id : null;
        ctx.NotifyBrushesEdited();
        return true;
    }

    /// <summary>기본 브러시 중 같은 이름이 없는 것을 끝에 다시 더한다(고친 브러시는 그대로). 상태 줄 글을 돌려준다.</summary>
    public static string RestoreDefaults(EditorContext ctx)
    {
        var library = ctx.Brushes;
        var names = library.Presets.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = EditorContext.DefaultBrushes().Where(p => !names.Contains(p.Name)).ToList();
        if (missing.Count == 0) return UiStrings.Brush_RestoreNothing;
        library.Presets.AddRange(missing);
        ctx.NotifyBrushesEdited();
        return UiStrings.FormatBrush_Restored(count: missing.Count);
    }

    /// <summary>
    /// 브러시 파일들을 새 브러시로 끝에 더하고 마지막 것을 고른다(읽을 수 없는 파일은 모아 오류 상자로 알림). 가져온 브러시들을 돌려준다.
    /// </summary>
    public static List<BrushPreset> Import(Window owner, EditorContext ctx, IReadOnlyList<string> paths)
    {
        var failed = new List<string>();
        var imported = new List<BrushPreset>();
        foreach (var path in paths)
        {
            BrushPreset? preset = null;
            try { preset = BrushFormat.ParseFile(File.ReadAllText(path), Path.GetFileNameWithoutExtension(path)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            if (preset is null) failed.Add(Path.GetFileName(path));
            else imported.Add(Add(ctx, preset));
        }
        if (failed.Count > 0) Ui.Error(owner, UiStrings.FormatBrush_ImportFailed(names: string.Join(", ", failed)));
        return imported;
    }

    /// <summary>브러시를 브러시 파일 하나로 내보낸다(처음 파일 이름 = 브러시 이름). 저장한 경로, 취소·실패면 null(실패는 알림).</summary>
    public static string? Export(Window owner, BrushPreset preset)
    {
        if (IsReceivedCopy(preset))
        {
            Ui.Info(owner, UiStrings.Assets_ExportReceivedAsIs, UiStrings.Assets_ExportTitle);
            return null;
        }
        var suggested = ProjectFileName.BaseNameFor(preset.Name) + BrushLibrary.FileExtension;
        if (Ui.SaveFile(owner, UiStrings.Brush_ExportTip, null, suggested, BrushLibrary.FileExtension, FileFilter) is not { } path) return null;
        try
        {
            AtomicFile.WriteText(path, BrushFormat.SerializeFile(preset));
            return path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Ui.Error(owner, UiStrings.FormatBrush_ExportFailed(error: ex.Message));
            return null;
        }
    }

    /// <summary>내 브러시가 받은 브러시를 복사만 하고 고치지 않은 것인지(이름 빼고 같음 — 내보낼 수 없음).</summary>
    public static bool IsReceivedCopy(BrushPreset preset)
        => AppAssets.Catalog.IsCopyOfReceived(AssetKinds.Brush, BrushAsset.From(preset), AppAssets.MyHandle);

    /// <summary>받은 브러시(상점·패키지 파일)를 고칠 수 있는 내 브러시로 복사해 고른다(받은 원본은 그대로).</summary>
    public static BrushPreset CopyToMine(EditorContext ctx, BrushPreset received) => Add(ctx, received);

    /// <summary>내 브러시를 올리거나 패키지로 내보낼 때 떠 둔 내 에셋(이 컴퓨터에서 만든 <c>brush</c>): 같은 이름(대소문자 무시)의 것. 없으면 null.</summary>
    public static AssetEntry? Snapshot(BrushPreset preset)
    {
        string? handle = AppAssets.MyHandle;
        return AppAssets.Catalog.Brushes.FirstOrDefault(entry => entry.Source == AssetSources.Local && entry.IsOwnedBy(handle)
                                                                 && string.Equals(entry.Name, preset.Name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>브러시가 떠 둔 사본(<paramref name="snapshot"/>)과 달라졌는지(올린 뒤 고침).</summary>
    public static bool ChangedSince(BrushPreset preset, AssetEntry snapshot)
        => snapshot.Brush is not { } stored || stored with { Id = preset.Id } != preset.Normalized();

    /// <summary>브러시의 지금 값을 내 에셋으로 떠 둔다(같은 이름으로 떠 둔 것이 있으면 그 자리 — 상점 연결은 그대로, 같은 값이면 그대로 씀).</summary>
    public static AssetEntry? SaveSnapshot(Window owner, BrushPreset preset)
    {
        var existing = Snapshot(preset);
        AssetEntry? saved = null;
        return AppAssets.Try(owner, () => saved = existing is not null && !ChangedSince(preset, existing) ? existing : AppAssets.Store.SaveBrush(existing?.Id, preset),
            UiStrings.Assets_ActionError) ? saved : null;
    }

    /// <summary>내 브러시를 홈페이지(상점)에 올린다(게시 창, 로그인 필요 — <see cref="SaveSnapshot"/>으로 떠 둔 에셋을 연다).</summary>
    public static async Task PublishAsync(Window owner, EditorContext ctx, BrushPreset preset)
    {
        if (ctx.Brushes.Find(preset.Id) is null) return;
        if (SaveSnapshot(owner, preset) is { } saved) await AssetPublishDialog.RunAsync(owner, saved.Id);
    }
}
