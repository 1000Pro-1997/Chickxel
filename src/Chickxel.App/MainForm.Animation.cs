using Chickxel.Core.Model;

namespace Chickxel.App;

// 애니메이션 작업 화면(AnimationEditor): 그림 파일·열린 문서를 오브젝트로 넣어 키프레임으로 움직이고, 다 만들면 새 문서 탭으로 연다.
public sealed partial class MainForm
{
    /// <summary>
    /// '애니메이션' 탭: 작업 화면 탭(또는 따로 뜬 창)에 연다. 이미 열려 있으면 그것을 앞으로. 닫기는 저장하지 않은 것이 있으면 묻는다.
    /// <paramref name="docked"/>: <see cref="DialogBase.Host"/>.
    /// </summary>
    private void ShowAnimation(bool? docked = null)
    {
        if (WorkspaceTool(Workspace.Animation) is DialogBase open)
        {
            if (docked == true) open.DockIn();
            else open.BringToFront();
            return;
        }
        var editor = new AnimationEditor(LoadAnimationFile, AnimationSources, OpenAnimationAsDocument, () => _browser.CurrentFolder ?? _settings.LastFolder,
            AnimationBrowser(), EditFromAnimation, AnimationSourceProject);
        // 그리기에서 문서를 고치면 그 문서에서 넣은 오브젝트도(애니메이션 탭이 보일 때 — 아니면 탭으로 돌아올 때 가져옴, 획 중에는 미룸)
        EventHandler<ProjectChangedEventArgs> sourceChanged = (_, _) =>
        {
            if (_ctx.Project is { IsStrokeActive: false }) editor.SourceChanged();
        };
        _ctx.ProjectChanged += sourceChanged;
        editor.Closed += (_, _) => _ctx.ProjectChanged -= sourceChanged;
        editor.Host(this, Workspace.Animation, _ => true, docked);
    }

    /// <summary>
    /// 애니메이션 가져오기 칸의 파일 브라우저: 메인 파일 브라우저와 같은 폴더·설정으로 열고, 두 번 누른 파일만 연다(<see cref="FileBrowserPanel.ActivateOnDoubleClick"/> — 그림은 그리기 화면에서, 애니메이션 파일은 애니메이션 탭에서).
    /// 이름 바꾸기·지우기·새 그림·픽셀로 정리·내보내기 설정은 메인 파일 브라우저와 같이 처리한다(파일 바뀜 감시는 메인 브라우저가 이미 함).
    /// </summary>
    private FileBrowserPanel AnimationBrowser()
    {
        var browser = new FileBrowserPanel { ActivateOnDoubleClick = true };
        browser.SpriteDefaults = _browser.SpriteDefaults;
        browser.FindOpenDocument = _browser.FindOpenDocument;
        browser.TrashPolicy = _browser.TrashPolicy;
        browser.TrashPolicyChanged += policy => _settings.TrashPolicy = policy;
        browser.Message += (_, m) => ShowMessage(m);
        browser.NewImageRequested += (_, folder) =>
        {
            ShowWorkspace(Workspace.Draw);
            NewProject(folder);
        };
        browser.PixelateRequested += (_, path) => PixelateFile(path);
        browser.ExportSettingsRequested += (_, r) =>
        {
            ShowWorkspace(Workspace.Draw);
            if (OpenFile(r.Path)) OpenExportDialog(r.Entry < 0 ? ExportFormat.Image : ExportFormat.Gif, r.Entry);
        };
        browser.FileRenamed += (_, r) => OnFileRenamed(r.OldPath, r.NewPath);
        browser.FileDeleted += (_, path) => OnFileDeleted(path);
        browser.IncludeSubfolders = _browser.IncludeSubfolders;
        browser.TreeHeight = _browser.TreeHeight;
        if (_browser.RootFolder is { } root) browser.SetRoot(root);
        return browser;
    }

    /// <summary>
    /// 애니메이션에 넣을 파일을 읽는다: Chickxel 문서(.chickxel 등)는 문서로(레이어 그대로 넣음 — 열려 있으면 그 탭의 지금 내용), 그림·움직이는 그림은
    /// 프레임으로(캔버스 끌어 놓기와 같은 풀기). 못 읽으면 null. <paramref name="interactive"/>면 묻는 창·알림을 띄우고 열린 문서의 떠 있는 선택을 내려놓는다.
    /// false(끌어 놓기 미리보기)면 묻지 않고 기본 설정으로 읽으며 문서를 바꾸지 않는다.
    /// </summary>
    private AnimationImport? LoadAnimationFile(Visual owner, string path, bool interactive)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        if (SpriteProject.IsProjectFile(path))
        {
            if (TryGetOpenDocument(path, out var open))
            {
                if (interactive && ReferenceEquals(open, _ctx.Project)) _ctx.CommitFloating();
                return new AnimationImport(name, open, [], []);
            }
            return ReadProject(path, interactive, out _) is { } read ? new AnimationImport(name, read.Project, [], []) : null;
        }
        if (DecodeMedia(owner, path, interactive, out var message, out bool cancelled) is not { } anim)
        {
            if (!cancelled && interactive) Ui.Error(owner, message);
            return null;
        }
        return new AnimationImport(name, null, anim.Images, anim.DurationsMs);
    }

    bool Ai.IAiHost.AnimationTabShown => WorkspaceTool(Workspace.Animation) is AnimationEditor { IsOnScreen: true };

    /// <summary>AI 도구가 쓰는 애니메이션 탭: 닫혀 있으면 메인 창 안 탭으로 연다.</summary>
    internal AnimationEditor AnimationForAi()
    {
        if (WorkspaceTool(Workspace.Animation) is not AnimationEditor) ShowAnimation(docked: true);
        return (AnimationEditor)WorkspaceTool(Workspace.Animation)!;
    }

    /// <summary>AI 도구에 알릴 애니메이션에 넣을 수 있는 열린 문서(탭 차례).</summary>
    internal IReadOnlyList<AnimationSource> AnimationDocuments() => AnimationSources();

    /// <summary>애니메이션에 넣을 수 있는 열린 문서 탭들(목록 썸네일 = 첫 프레임, 넣을 때 레이어 그대로).</summary>
    private IReadOnlyList<AnimationSource> AnimationSources()
    {
        _ctx.CommitFloating();
        var list = new List<AnimationSource>();
        foreach (var tab in _tabs.All)
        {
            if (tab.Doc is not { } doc) continue;
            var project = doc.Project;
            list.Add(new AnimationSource(TabInfo(tab).Title, () => project.Flatten(0), () => project, doc.DiskPath));
        }
        return list;
    }

    /// <summary>
    /// 애니메이션 탭에서 그리기로(파일 두 번 누르기·오브젝트 '그리기에서 편집'): 그리기 화면으로 가서 <paramref name="target"/>(파일 경로, 아니면 열린 문서 탭 이름)을 열고,
    /// <paramref name="layer"/>가 있으면 그 이름의 레이어를 고른다.
    /// </summary>
    private void EditFromAnimation(string target, string? layer)
    {
        ShowWorkspace(Workspace.Draw);
        if (File.Exists(target))
        {
            if (!OpenFile(target)) return;
        }
        else if (_tabs.All.FirstOrDefault(t => t.Doc is not null && TabInfo(t).Title == target)?.Doc is { } doc) ShowDocument(doc);
        else return;
        if (layer is not null && _ctx.Project is { } project && project.Layers.FirstOrDefault(l => l.Name == layer) is { } found)
            _ctx.SetCurrentLayer(project.IndexOf(found));
    }

    /// <summary>
    /// 애니메이션 오브젝트를 넣어 온 곳(<paramref name="source"/> — 파일 경로나 저장 안 한 문서 탭 이름)의 열린 문서. 열려 있지 않으면 null,
    /// <paramref name="open"/>이면 문서 파일을 그리기 탭으로 열어서(애니메이션에서 피벗을 바꿔 그 레이어에 넣을 때 — 저장은 사용자가).
    /// </summary>
    private SpriteProject? AnimationSourceProject(string source, bool open)
    {
        foreach (var tab in _tabs.All)
            if (tab.Doc is { } doc && (doc.Matches(source) || TabInfo(tab).Title == source))
                return doc.Project;
        if (!open || !File.Exists(source) || !SpriteProject.IsProjectFile(source) || !OpenFile(source, interactive: false, out _)) return null;
        return FindDoc(source)?.Project;
    }

    /// <summary>애니메이션에서 그린 프레임을 새 문서 탭으로 열고 그리기 화면으로 간다(그 뒤 GIF·스프라이트 시트 내보내기는 여느 문서와 같음).</summary>
    private void OpenAnimationAsDocument(IReadOnlyList<PixelImage> frames, IReadOnlyList<int> durations, string name)
    {
        var doc = SpriteProject.FromFrames(frames, durations, name);
        OpenInNewTab(new OpenDocument(doc, null));
        doc.IsDirty = true;
        ShowWorkspace(Workspace.Draw);
        ShowMessage(string.Format(System.Globalization.CultureInfo.CurrentCulture, Localization.UiStrings.Anim_Exported, frames.Count, frames[0].Width, frames[0].Height));
    }
}
