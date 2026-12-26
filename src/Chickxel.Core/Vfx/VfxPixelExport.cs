using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Vfx;

/// <summary>
/// VFX의 픽셀 버전(프레임마다 그린 스프라이트): 시트 굽기(<see cref="VfxSheetBake"/>)와 같은 프레임을 스프라이트 프로젝트(<see cref="SpriteProject.FromFrames"/>)로 만들어
/// 그림 탭의 엔진 내보내기(<see cref="ProjectExport"/>)로 쓴다 — Unity = 나눈 스프라이트 시트 PNG(+ <c>.meta</c>) · 클립 · Controller · 프리팹(SpriteRenderer + Animator),
/// Godot = 시트 PNG · SpriteFrames(<c>.tres</c>) · AnimatedSprite2D 씬(<c>.tscn</c>). 파일 이름 앞부분 = <c>{이름}_pixelart</c>(<see cref="BaseName"/>),
/// 피벗 = 효과 원점(<see cref="VfxBakeResult.OriginX"/>·<see cref="VfxBakeResult.OriginY"/>), 애니메이션 하나(<see cref="AnimationName"/> — 되풀이 = 효과의 되풀이),
/// 크기 = 파티클 내보내기와 같음(효과의 <see cref="VfxEffect.PixelsPerUnit"/>).
/// </summary>
public static class VfxPixelExport
{
    public const string Suffix = "_pixelart";

    /// <summary>애니메이션(태그) 이름: Unity 클립 <c>{이름}_pixelart_play</c>·상태 이름, Godot 애니메이션 이름.</summary>
    public const string AnimationName = "play";

    /// <summary>픽셀 버전 파일 이름 앞부분.</summary>
    public static string BaseName(string baseName) => baseName + Suffix;

    /// <summary>쓸 파일 경로(<c>.meta</c> 빼고): 시트 PNG, 그다음 Unity 프리팹·클립·Controller 또는 Godot SpriteFrames·씬.</summary>
    public static IReadOnlyList<string> OutputPaths(VfxEffect fx, ExportEngine engine, string folder, string baseName)
    {
        // 경로는 프레임 그림과 상관없음(태그·이름·엔진만 봄) — 굽지 않고 한 칸짜리로 계획만
        var blank = new VfxBakeResult { Frames = [new PixelImage(1, 1)], FrameWidth = 1, FrameHeight = 1, Fps = 12, Loop = fx.Loop };
        return Paths(Plan(Project(fx, blank, engine, baseName), folder, baseName));
    }

    /// <summary>픽셀 버전 파일(<paramref name="pixel"/>) 중 함께 쓰는 파티클 파일(<paramref name="others"/>)과 이름이 겹치는 것이 있으면 <see cref="InvalidOperationException"/>.</summary>
    public static void ThrowIfClash(IReadOnlyList<string> pixel, IEnumerable<string> others)
    {
        var taken = new HashSet<string>(others, StringComparer.OrdinalIgnoreCase);
        if (pixel.FirstOrDefault(taken.Contains) is { } clash)
            throw new InvalidOperationException(Localization.DomainStrings.FormatExport_DuplicateFile(name: Path.GetFileName(clash)));
    }

    /// <summary><paramref name="options"/>대로 구워 <paramref name="folder"/>에 쓴다. 쓴 경로(<see cref="OutputPaths"/>와 같음).</summary>
    public static IReadOnlyList<string> Write(VfxEffect fx, ExportEngine engine, string folder, string baseName, VfxBakeOptions options)
        => Write(fx, VfxSheetBake.Bake(fx, options), engine, folder, baseName);

    /// <summary>이미 구운 프레임을 <paramref name="folder"/>에 쓴다. 쓴 경로.</summary>
    public static IReadOnlyList<string> Write(VfxEffect fx, VfxBakeResult baked, ExportEngine engine, string folder, string baseName)
    {
        ArgumentNullException.ThrowIfNull(baked);
        var project = Project(fx, baked, engine, baseName);
        var plan = Plan(project, folder, baseName);
        ProjectExport.Write(project, plan);
        return Paths(plan);
    }

    private static ExportPlan Plan(SpriteProject project, string folder, string baseName)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        // 프로젝트 파일은 쓰지 않는다 — 결과 폴더·기록 기준이 될 자리일 뿐
        return ProjectExport.Plan(project, Path.Combine(folder, BaseName(baseName) + SpriteProject.FileExtension));
    }

    private static List<string> Paths(ExportPlan plan) => [.. plan.FramePaths, .. plan.UnityPaths ?? [], .. plan.EnginePaths ?? []];

    private static SpriteProject Project(VfxEffect fx, VfxBakeResult baked, ExportEngine engine, string baseName)
    {
        ArgumentNullException.ThrowIfNull(fx);
        ArgumentException.ThrowIfNullOrEmpty(baseName);
        if (engine is not (ExportEngine.Unity or ExportEngine.Godot)) throw new ArgumentOutOfRangeException(nameof(engine));
        int n = baked.Frames.Count;
        var project = SpriteProject.FromFrames(baked.Frames, Enumerable.Range(0, n).Select(baked.FrameDurationMs).ToList(), fx.Name);
        project.AddTag(AnimationName, 0, n - 1, loop: baked.Loop);
        project.Sprite.Mode = SpriteMode.Multiple;
        project.Sprite.PixelsPerUnit = Math.Max(1, fx.PixelsPerUnit);
        project.Sprite.DefaultPivot = new Pivot((float)baked.OriginX / baked.FrameWidth, 1f - (float)baked.OriginY / baked.FrameHeight);
        var x = project.Export;
        x.FileName = BaseName(baseName);
        x.Engine = engine;
        x.ExportFrames = true;
        x.ExportParts = false;
        x.WritePrefab = x.WriteAnimations = engine == ExportEngine.Unity;
        x.GodotScene = engine == ExportEngine.Godot;
        return project;
    }
}
