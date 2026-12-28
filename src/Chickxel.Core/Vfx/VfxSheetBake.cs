using System.Text.Json;
using System.Text.Json.Nodes;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Vfx;

/// <summary>스프라이트 시트 굽기 설정.</summary>
public sealed class VfxBakeOptions
{
    /// <summary>초당 프레임(1~60).</summary>
    public double Fps { get; set; } = 12;
    /// <summary>구울 길이(초). 0 = 자동(되풀이는 한 바퀴, 한 번 효과는 끝날 때까지, 10초까지).</summary>
    public double Seconds { get; set; }
    /// <summary>프레임 가장자리 빈칸(px).</summary>
    public int Padding { get; set; } = 2;
    public int Seed { get; set; } = 1;
    /// <summary>굽는 동안 효과를 움직일 길(궤적·이동 먼지·잔상이 보이게). 프레임의 피벗은 길의 기준 자리(0, 0).</summary>
    public VfxMotion Path { get; set; } = VfxMotion.None;
    /// <summary>길의 크기 기준(대상 크기, px — <see cref="VfxMotionPath.At"/>).</summary>
    public double PathSize { get; set; } = VfxMotionPath.DefaultSize;
    /// <summary>길의 빠르기(배 — <see cref="VfxMotionPath.MinSpeed"/>~<see cref="VfxMotionPath.MaxSpeed"/>).</summary>
    public double Speed { get; set; } = 1;
    /// <summary>잔상 방출기가 뜰 고정 대상 그림(참고 그림 등). 있으면 <see cref="Character"/>보다 먼저.</summary>
    public VfxActorFrame? Actor { get; set; }
    /// <summary><see cref="Actor"/>가 없을 때 미리보기 병아리(<see cref="VfxPreviewCharacter"/> — 길대로 걷고, 휘두르기면 <see cref="Prop"/>을 듦)를 대상 그림으로. 둘 다 없으면 잔상 방출기는 비어 있음.</summary>
    public bool Character { get; set; }
    /// <summary>휘두르기 때 병아리가 드는 소품.</summary>
    public VfxPreviewProp Prop { get; set; } = VfxPreviewProps.Default;

    /// <summary>길을 걸을 때 나눈 걸음마다 대상으로 넣을 병아리의 소품(병아리를 쓰지 않으면 null).</summary>
    internal VfxPreviewProp? CharacterProp => Actor is null && Character ? Prop : null;
}

/// <summary>구운 프레임들: 모두 같은 크기, 효과 위치(피벗)는 프레임 왼쪽 위에서 (<see cref="OriginX"/>, <see cref="OriginY"/>) px(y 아래 +).</summary>
public sealed class VfxBakeResult
{
    public List<PixelImage> Frames { get; init; } = [];
    public int FrameWidth { get; init; }
    public int FrameHeight { get; init; }
    public double Fps { get; init; }
    public int OriginX { get; init; }
    public int OriginY { get; init; }
    public bool Loop { get; init; }

    /// <summary>프레임 <paramref name="i"/>의 길이(ms) — 반올림 오차가 쌓이지 않게 나눔.</summary>
    public int FrameDurationMs(int i) => (int)(Math.Round((i + 1) * 1000 / Fps) - Math.Round(i * 1000 / Fps));
}

/// <summary>VFX를 프레임 그림들로 굽고, 시트 PNG + 프레임 JSON으로 내보낸다.</summary>
public static class VfxSheetBake
{
    /// <summary>자동 길이의 상한(초).</summary>
    public const double MaxAutoSeconds = 10;
    /// <summary>직접 정한 길이의 상한(초).</summary>
    public const double MaxSeconds = 60;

    /// <summary>자동 길이: 되풀이는 한 바퀴(Duration), 한 번 효과는 끝날 때까지(10초까지).</summary>
    public static double AutoSeconds(VfxEffect fx)
    {
        ArgumentNullException.ThrowIfNull(fx);
        if (fx.Loop) return Math.Min(Cycle(fx), MaxSeconds);
        var sim = new VfxSimulation(fx);
        while (!sim.Finished && sim.Time < MaxAutoSeconds) sim.Step(VfxSimulation.MaxSubstep);
        return Math.Max(VfxSimulation.MaxSubstep, Math.Min(sim.Time, MaxAutoSeconds));
    }

    /// <summary>
    /// 처음부터 <paramref name="seconds"/>초 동안 <paramref name="fps"/>로 돌리며 그려지는 파티클 사각형을 모두 합친 범위(월드 px, 효과 위치 (0,0)).
    /// <paramref name="seconds"/> ≤ 0이면 자동 길이(<see cref="AutoSeconds"/>).
    /// </summary>
    public static VfxBounds MeasureBounds(VfxEffect fx, double fps, double seconds)
    {
        ArgumentNullException.ThrowIfNull(fx);
        fps = double.IsFinite(fps) ? Math.Clamp(fps, 1, 240) : 30;
        if (!(seconds > 0)) seconds = AutoSeconds(fx);
        var sim = new VfxSimulation(fx);
        var b = VfxBounds.Empty;
        int frames = (int)Math.Ceiling(Math.Min(seconds, 600) * fps - 1e-9);
        for (int i = 0; i < frames; i++)
        {
            sim.Step(1 / fps);
            b = b.Union(sim.Bounds());
        }
        return b;
    }

    public static VfxBakeResult Bake(VfxEffect fx, VfxBakeOptions o)
    {
        ArgumentNullException.ThrowIfNull(fx);
        ArgumentNullException.ThrowIfNull(o);
        double fps = double.IsFinite(o.Fps) ? Math.Clamp(o.Fps, 1, 60) : 12;
        int pad = Math.Clamp(o.Padding, 0, 256);
        bool auto = !(o.Seconds > 0);
        double period = VfxMotionPath.Period(o.Path, o.Speed);
        // 길이 있는 되풀이는 길 바퀴 단위(한 바퀴 이상)로 구워 이어 붙여도 길이 끊기지 않게
        double loopSeconds = period > 0 ? Math.Ceiling(Cycle(fx) / period - 1e-9) * period : Cycle(fx);
        double seconds = auto ? (fx.Loop ? Math.Min(loopSeconds, MaxSeconds) : MaxAutoSeconds) : Math.Min(o.Seconds, MaxSeconds);
        int maxFrames = Math.Max(1, (int)Math.Round(seconds * fps));
        double warm = fx.Loop ? Prewarm(fx, period) : 0;

        // 1) 범위와 프레임 수(한 번 효과의 자동 길이는 끝나면 멈춤)
        var sim = Start(fx, o, warm);
        var bounds = VfxBounds.Empty;
        int n = 0;
        for (; n < maxFrames; n++)
        {
            if (!Advance(sim, o, fx.Loop, n, fps, auto)) break;
            bounds = bounds.Union(sim.Bounds());
        }
        n = Math.Max(1, n);

        // 2) 프레임 사각형(정수 px) — 시트가 최대 크기를 넘지 않게 가운데 기준으로 줄임
        int cols = (int)Math.Ceiling(Math.Sqrt(n)), rows = (n + cols - 1) / cols;
        double left, right, bottom, top;
        if (bounds.IsEmpty) (left, right, bottom, top) = (0, 1, 0, 1);
        else (left, right, bottom, top) = (Math.Floor(bounds.MinX), Math.Ceiling(bounds.MaxX), Math.Floor(bounds.MinY), Math.Ceiling(bounds.MaxY));
        left -= pad; bottom -= pad; right += pad; top += pad;
        Fit(ref left, ref right, PixelImage.MaxSize / cols);
        Fit(ref bottom, ref top, PixelImage.MaxSize / rows);
        int w = (int)(right - left), h = (int)(top - bottom);

        // 3) 같은 시드로 다시 돌리며 그림
        sim = Start(fx, o, warm);
        var frames = new List<PixelImage>(n);
        for (int i = 0; i < n; i++)
        {
            Advance(sim, o, fx.Loop, i, fps, auto: false);
            var img = new PixelImage(w, h);
            sim.Render(img, left + w * 0.5, top - h * 0.5, clear: false);
            frames.Add(img);
        }
        return new VfxBakeResult { Frames = frames, FrameWidth = w, FrameHeight = h, Fps = fps, OriginX = (int)-left, OriginY = (int)top, Loop = fx.Loop };
    }

    /// <summary>프레임들을 가로 √n칸 시트로 늘어놓는다.</summary>
    public static (PixelImage Sheet, int Columns, int Rows) Sheet(VfxBakeResult r)
    {
        ArgumentNullException.ThrowIfNull(r);
        int n = Math.Max(1, r.Frames.Count), cols = (int)Math.Ceiling(Math.Sqrt(n)), rows = (n + cols - 1) / cols;
        var sheet = new PixelImage(r.FrameWidth * cols, r.FrameHeight * rows);
        for (int i = 0; i < r.Frames.Count; i++) sheet.Blit(r.Frames[i], i % cols * r.FrameWidth, i / cols * r.FrameHeight);
        return (sheet, cols, rows);
    }

    /// <summary><c>&lt;base&gt;.png</c>(시트)와 <c>&lt;base&gt;.json</c>(프레임 사각형·길이·피벗)을 쓴다. 쓴 경로들.</summary>
    public static IReadOnlyList<string> Export(VfxEffect fx, string folder, string baseName, VfxBakeOptions o)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        ArgumentException.ThrowIfNullOrEmpty(baseName);
        var r = Bake(fx, o);
        var (sheet, cols, rows) = Sheet(r);
        Directory.CreateDirectory(folder);
        string png = Path.Combine(folder, baseName + ".png"), json = Path.Combine(folder, baseName + ".json");
        PngIO.Save(sheet, png);
        var frames = new JsonArray();
        for (int i = 0; i < r.Frames.Count; i++)
            frames.Add(new JsonObject
            {
                ["x"] = i % cols * r.FrameWidth,
                ["y"] = i / cols * r.FrameHeight,
                ["w"] = r.FrameWidth,
                ["h"] = r.FrameHeight,
                ["durationMs"] = r.FrameDurationMs(i),
            });
        var root = new JsonObject
        {
            ["name"] = fx.Name,
            ["image"] = baseName + ".png",
            ["fps"] = r.Fps,
            ["loop"] = r.Loop,
            ["frameWidth"] = r.FrameWidth,
            ["frameHeight"] = r.FrameHeight,
            ["columns"] = cols,
            ["rows"] = rows,
            ["pivot"] = new JsonObject { ["x"] = r.OriginX, ["y"] = r.OriginY },
            ["frames"] = frames,
        };
        File.WriteAllText(json, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        return [png, json];
    }

    private static double Cycle(VfxEffect fx) => double.IsFinite(fx.Duration) ? Math.Max(fx.Duration, 1e-3) : 1;

    /// <summary>
    /// 되풀이 효과를 굽기 전에 미리 돌릴 시간: 늦게 시작하는 방출기와 가장 긴 수명(하위 방출 사슬 포함)이 다 차도록 한 바퀴(길이 있으면 길 바퀴) 단위로.
    /// 그래야 구운 한 바퀴가 이어 붙여도 끊기지 않는다.
    /// </summary>
    private static double Prewarm(VfxEffect fx, double period)
    {
        double delay = 0, life = 0, subLife = 0, trail = 0;
        foreach (var e in fx.Emitters)
        {
            if (!e.Enabled) continue;
            double l = double.IsFinite(e.Lifetime.Max) ? Math.Max(e.Lifetime.Max, e.Lifetime.Min) : 0;
            if (fx.IsSubEmitterTarget(e)) subLife += l;
            else
            {
                delay = Math.Max(delay, double.IsFinite(e.Delay) ? e.Delay : 0);
                life = Math.Max(life, l);
            }
            if (e.Trail || e.Kind == VfxEmitterKind.Ribbon) trail = Math.Max(trail, double.IsFinite(e.TrailLifetime) ? e.TrailLifetime : 0);
        }
        double d = period > 0 ? period : Cycle(fx), need = Math.Min(delay + life + subLife + trail, 60);
        return Math.Ceiling(need / d - 1e-9) * d;
    }

    private static VfxSimulation Start(VfxEffect fx, VfxBakeOptions o, double warm)
    {
        var sim = new VfxSimulation(fx, o.Seed) { Actor = o.Actor ?? (o.CharacterProp is { } prop ? VfxPreviewCharacter.Frame(o.Path, 0, o.Speed, o.PathSize, prop) : null) };
        if (warm > 0) VfxMotionPath.Step(sim, o.Path, o.PathSize, warm, 0, 0, o.Speed, o.CharacterProp);
        return sim;
    }

    /// <summary>
    /// 프레임 <paramref name="i"/>의 시각까지 진행: 되풀이는 미리 돌린 뒤 i/fps(첫 프레임 = 바퀴 시작), 한 번 효과는 (i+1)/fps(첫 프레임부터 터진 모습).
    /// 자동 길이의 한 번 효과가 끝났으면 false.
    /// </summary>
    private static bool Advance(VfxSimulation sim, VfxBakeOptions o, bool loop, int i, double fps, bool auto)
    {
        if (!loop || i > 0) VfxMotionPath.Step(sim, o.Path, o.PathSize, 1 / fps, 0, 0, o.Speed, o.CharacterProp);
        return !(auto && !loop && sim.Finished);
    }

    /// <summary>[lo, hi] 폭이 <paramref name="max"/>를 넘으면 가운데 기준으로 줄인다.</summary>
    private static void Fit(ref double lo, ref double hi, int max)
    {
        max = Math.Max(1, max);
        if (hi - lo <= max) return;
        double c = Math.Floor((lo + hi) * 0.5);
        lo = c - max / 2;
        hi = lo + max;
    }
}
