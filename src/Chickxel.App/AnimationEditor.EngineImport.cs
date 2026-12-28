using System.Globalization;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Chickxel.App.Localization;
using Chickxel.Core.Animation;

namespace Chickxel.App;

// 게임 엔진의 애니메이션(Unity 프리팹·클립·Controller, Godot 씬)을 새 애니메이션으로 열기(AnimEngineImport): 단추 줄의 "엔진 파일 열기",
// 파일 목록에서 두 번 누르기, 끌어 놓기, 파일 > 열기. 원본 엔진 파일은 읽기만 하고, 연 것은 저장하지 않은 새 애니메이션(저장하면 .chickxel-anim)이다.
internal sealed partial class AnimationEditor
{
    /// <summary>단추 줄의 "엔진 파일 열기": 누르면 Unity·Godot을 고르는 메뉴가 뜬다.</summary>
    private Button EngineOpenButton()
    {
        var button = Ui.Button(VectorIcon.Download, UiStrings.Anim_OpenEngine).Tip(UiStrings.Anim_OpenEngineTip);
        MenuItem Item(string text, AnimEngine engine)
        {
            var item = new MenuItem { Header = text, Icon = Ui.Icon(VectorIcon.FolderOpen, 14) };
            item.Click += (_, _) => Dispatcher.UIThread.Post(() => OpenEngineFile(engine));
            return item;
        }
        var menu = new ContextMenu { Items = { Item(UiStrings.Anim_OpenUnity, AnimEngine.Unity), Item(UiStrings.Anim_OpenGodot, AnimEngine.Godot) } };
        button.Click += (_, _) => menu.Open(button);
        return button;
    }

    private void OpenEngineFile(AnimEngine engine)
    {
        var (title, name, extensions) = engine == AnimEngine.Unity
            ? (UiStrings.Anim_OpenUnity, UiStrings.Anim_UnityFilter, AnimEngineImport.UnityExtensions)
            : (UiStrings.Anim_OpenGodot, UiStrings.Anim_GodotFilter, AnimEngineImport.GodotExtensions);
        if (Ui.OpenFile(this, title.TrimEnd('…', '.'), _folder(), new FileFilter(name, [.. extensions.Select(e => "*" + e)])) is { } path) OpenEnginePath(path);
    }

    /// <summary>끌어 온 파일 중 엔진 애니메이션 파일.</summary>
    private static List<string> DroppedEngineFiles(Avalonia.Input.DragEventArgs e)
        => e.DataTransfer.TryGetFiles()?.Select(f => f.TryGetLocalPath()).OfType<string>().Where(AnimEngineImport.IsEngineFile).ToList() ?? [];

    /// <summary>
    /// 엔진 파일을 새 애니메이션 탭으로 연다(스프라이트를 찾느라 프로젝트를 훑는 동안 진행 창 — 취소할 수 있음). 옮기지 못한 것은 한 번 알린다. 열었으면 true.
    /// </summary>
    internal bool OpenEnginePath(string path)
    {
        AnimEngineImportResult? result;
        try
        {
            result = ProgressDialog<AnimEngineImportResult>.Run(this, UiStrings.Anim_OpenEngine,
                string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_EngineOpening, Path.GetFileName(path)), 0,
                (progress, token) => AnimEngineImport.Import(path, progress, token),
                count => string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_EngineScanned, count));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Ui.Error(this, string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_OpenFailed, ex.Message));
            return false;
        }
        if (result is null) return false;
        OpenScene(result.Scene, null);
        MarkRecent(path);
        // 엔진 파일 이름이 탭·저장 창의 이름. 아직 어디에도 저장되지 않았으니 고친 것으로 둔다(닫을 때 저장할지 물음)
        _tabs[_activeTab].ImportedName = Chickxel.Core.IO.FileNames.Stem(path);
        _dirty = true;
        UpdateTitle();

        var notes = result.Warnings.ToList();
        // 이벤트·소리는 이벤트 마커로 들어온다 — 마커로 옮기지 못해 건너뛴 것만 알림
        if (result.SkippedEvents > 0) notes.Add(string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_EngineEvents, result.SkippedEvents));
        if (notes.Count > 0)
        {
            const int Shown = 12;
            var lines = notes.Take(Shown).Select(n => "· " + n).Prepend(UiStrings.Anim_EngineNotes);
            if (notes.Count > Shown) lines = lines.Append(string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_EngineNotesMore, notes.Count - Shown));
            Ui.Info(this, string.Join("\n", lines), UiStrings.Anim_OpenEngine);
        }
        return true;
    }
}
