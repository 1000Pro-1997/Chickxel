#if !MOBILE
using Chickxel.App.Localization;
using Chickxel.Core.Assets;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Vfx;

namespace Chickxel.App.Ai;

/// <summary>
/// 창 없이 AI 도구(<see cref="PixelTools"/>)를 돌리는 편집기 자리: 파일에서 읽은 프로젝트 하나(또는 VFX 하나)를 편집 상태에 올려 두고,
/// 창이 하던 일(새 프로젝트·열기·저장·팔레트)은 파일로 한다. 사용자에게 묻는 일은 할 수 없으므로 "답 없음"으로 돌려준다.
/// </summary>
internal sealed class HeadlessAiHost : IAiHost, IVfxHost, IDisposable
{
    private readonly List<Color32> _palette = [];

    public HeadlessAiHost(string folder) => CurrentFolder = folder;

    public EditorContext Context { get; } = new();

    public string? CurrentFolder { get; }
    public string? RootFolder => CurrentFolder;
    public bool AnimationTabShown => false;
    public bool VfxTabShown => Vfx is not null;
    public IVfxTarget? Vfx { get; set; }
    public IReadOnlyList<Color32> Palette => _palette;
    public AppSettings Settings => App.Settings;

    public void SetPalette(IReadOnlyList<Color32> colors)
    {
        _palette.Clear();
        _palette.AddRange(colors);
    }

    /// <summary>프로젝트를 편집 상태에 올린다(현재 프레임·레이어는 맨 앞).</summary>
    public void Load(SpriteProject project) => Context.SetProject(project);

    public bool CreateProject(int width, int height, string? fileName, string? title, Color32? background, out string message)
    {
        if (width < 1 || height < 1 || width > PixelImage.MaxSize || height > PixelImage.MaxSize)
        {
            message = UiStrings.FormatHeadless_BadSize(width: width, height: height, max: PixelImage.MaxSize);
            return false;
        }
        var p = NewProject(width, height, background);
        if (!string.IsNullOrWhiteSpace(fileName))
        {
            var name = Path.GetFileName(fileName.Trim());
            if (!SpriteProject.IsProjectFile(name)) name += SpriteProject.FileExtension;
            var path = Path.Combine(CurrentFolder ?? Environment.CurrentDirectory, name);
            if (File.Exists(path))
            {
                message = UiStrings.FormatHeadless_FileExists(path: path);
                return false;
            }
            p.Path = path;
            p.IsDirty = true;
        }
        else p.TempTitle = title;
        Context.SetProject(p);
        message = UiStrings.FormatHeadless_Created(width: width, height: height);
        return true;
    }

    /// <summary>
    /// 만든 문서를 대상으로 바꾼다: 원본 파일을 덮지 않게 그 옆의 새 이름(<c>이름-rig.chickxel</c>, 있으면 -2, -3…)으로 저장된다.
    /// 앞 호출에서 고치고 저장하지 않은 것이 있으면 잃지 않게 거부한다.
    /// </summary>
    public void OpenDocument(SpriteProject project, string? title)
    {
        if (Context.Project is { IsDirty: true }) throw new ToolError("the source document has unsaved changes from earlier calls; save them in a separate run first.");
        var folder = CurrentFolder ?? Environment.CurrentDirectory;
        var name = Path.GetFileNameWithoutExtension(Context.Project?.Path ?? "animation") + "-rig";
        var path = Path.Combine(folder, name + SpriteProject.FileExtension);
        for (int n = 2; File.Exists(path); n++) path = Path.Combine(folder, $"{name}-{n}{SpriteProject.FileExtension}");
        project.Path = path;
        Context.SetProject(project);
        project.IsDirty = true;
    }

    /// <summary>빈 프로젝트(배경색이 있으면 첫 셀을 그 색으로).</summary>
    public static SpriteProject NewProject(int width, int height, Color32? background)
    {
        var p = new SpriteProject(width, height);
        if (background is { } c)
        {
            var cel = new PixelImage(width, height);
            cel.Clear(c);
            p.SetCel(0, 0, cel);
        }
        p.History.Clear();
        return p;
    }

    public bool SetDocumentTitle(string? title, out string message)
    {
        if (Context.Project is not { } p)
        {
            message = UiStrings.PixelTools_NoProject;
            return false;
        }
        p.TempTitle = title;
        message = title ?? "";
        return true;
    }

    /// <summary>창 없이 돌 때 저장은 명령이 끝날 때 한 번 한다 — 여기서는 저장할 수 있는지만 알린다.</summary>
    public bool SaveProject(out string message)
    {
        message = UiStrings.Headless_SavedAtEnd;
        return Context.Project is not null;
    }

    public bool OpenFile(string path, out string message)
    {
        message = UiStrings.Headless_OneFile;
        return false;
    }

    public Chickxel.Core.References.ReferenceLibrary References => AppReferences.Open(App.Settings);

    public Task<string?> AskUserAsync(string question, IReadOnlyList<string> options, CancellationToken ct) => Task.FromResult<string?>(null);

    public Task<bool?> OfferStoreAssetAsync(StoreAssetOffer offer, CancellationToken ct) => Task.FromResult<bool?>(null);

    public void ShowPixelate(PixelateInput input) => throw new ToolError(UiStrings.Headless_NeedsWindow);

    public string InsertImage(string name, PixelImage image) => throw new ToolError(UiStrings.Headless_NeedsWindow);

    public void Dispose() => Context.Dispose();
}

/// <summary>
/// 창 없이 고치는 VFX: VFX JSON 파일이나 내 VFX 에셋 하나. 미리보기 띠는 기본 크기의 미리보기 병아리를 대상 그림으로 굽는다.
/// </summary>
internal sealed class HeadlessVfx(VfxEffect effect) : IVfxTarget
{
    public VfxEffect Current { get; private set; } = effect;
    public bool IsReceived => false;

    /// <summary>불러온 뒤 바뀌었는지(저장할지).</summary>
    public bool Changed { get; private set; }

    public VfxMotion PreviewMotion
    {
        get => Current.PreviewMotion;
        set => Set(() => Current.PreviewMotion = value, Current.PreviewMotion != value);
    }

    public double PreviewSpeed
    {
        get => Current.PreviewSpeed;
        set
        {
            value = VfxMotionPath.ClampSpeed(value);
            Set(() => Current.PreviewSpeed = value, Current.PreviewSpeed != value);
        }
    }

    public VfxPreviewProp PreviewProp
    {
        get => Current.PreviewProp;
        set => Set(() => Current.PreviewProp = value, Current.PreviewProp != value);
    }

    public void ApplyFromAi(VfxEffect fx)
    {
        var next = fx.Clone();
        VfxJson.Normalize(next, []);
        Current = next;
        Changed = true;
    }

    public VfxBakeOptions StripOptions(VfxMotion motion, double seconds, double fps) => new()
    {
        Seconds = seconds,
        Fps = fps,
        Padding = 2,
        Path = motion,
        Speed = Current.PreviewSpeed,
        Character = true,
        Prop = Current.PreviewProp,
    };

    private void Set(Action apply, bool differs)
    {
        if (!differs) return;
        apply();
        Changed = true;
    }

    /// <summary>새 VFX(VFX 탭의 새로 만들기와 같은 기본 효과).</summary>
    public static VfxEffect NewEffect(string name) => VfxWorkspace.NewEffect(name);
}
#endif
