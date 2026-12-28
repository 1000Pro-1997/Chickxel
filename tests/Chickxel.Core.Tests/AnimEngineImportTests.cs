using System.Numerics;
using Chickxel.Core.Animation;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

/// <summary>두 장면이 프레임마다 같은 화면을 내는지 견준다(키 개수·모양은 달라도 됨 — 값만).</summary>
internal static class AnimSceneCompare
{
    /// <summary>오브젝트가 그 프레임에 보이는 그림의 불투명한 부분(피벗 기준 왼쪽 위 자리와 그 픽셀들). 그림이 없거나 빈 그림이면 null.</summary>
    public static (double X, double Y, PixelImage Image)? Content(AnimObject o, double frame, int fps)
    {
        if (o.Frames.Count == 0) return null;
        var image = o.FrameAt(frame, fps);
        var bounds = image.GetOpaqueBounds();
        if (bounds.Width <= 0 || bounds.Height <= 0) return null;
        return (bounds.X - o.PivotX, bounds.Y - o.PivotY, image.Crop(bounds));
    }

    /// <summary>피벗에서 (dx, dy) 그림 픽셀 떨어진 점의 장면 자리.</summary>
    public static Vector3 Point(AnimScene scene, AnimObject o, double frame, float dx, float dy)
        => Vector3.Transform(new Vector3(o.PivotX + dx, o.PivotY + dy, 0), scene.WorldMatrix(o, frame));

    /// <summary>그 프레임에 그리는 차례(뒤 → 앞)의 오브젝트들(효과·VFX는 빼고).</summary>
    public static List<AnimObject> DrawOrder(AnimScene scene, double frame)
        => [.. AnimRenderer.Layout(scene, frame, new AnimView(1, 0, 0)).Where(q => !q.IsEffect && !q.Object.IsVfx && q.Image.GetOpaqueBounds().Width > 0).Select(q => q.Object)];

    /// <summary>
    /// <paramref name="expected"/>의 오브젝트(계층 차례)와 <paramref name="actual"/>의 오브젝트(계층 차례 — <paramref name="skip"/>이 고른 것은 빼고)를 짝지어,
    /// 애니메이션마다 프레임마다 화면 자리(피벗과 피벗에서 가로·세로로 8픽셀 떨어진 점 — 위치·회전·크기)·켜짐·불투명도·보이는 그림을 견준다.
    /// <paramref name="order"/>: 그리는 차례도 견줄 프레임(null = 모든 프레임, 빈 목록 = 견주지 않음).
    /// </summary>
    public static void AssertSameMotion(AnimScene expected, AnimScene actual, Func<AnimObject, bool>? skip = null, double pixels = 0.02, double alpha = 0.004,
        Func<int, int, bool>? order = null, bool flatten3D = false)
    {
        var a = expected.Tree().Select(t => t.Object).ToList();
        var b = actual.Tree().Select(t => t.Object).Where(o => skip?.Invoke(o) != true).ToList();
        Assert.Equal(a.Select(o => o.Name).ToList(), b.Select(o => TrimUnique(o.Name, a)).ToList());
        var pair = a.Zip(b).ToDictionary(p => p.Second, p => p.First);
        for (int i = 0; i < a.Count; i++)
            Assert.Equal(a[i].ParentId is null ? -1 : a.FindIndex(o => o.Id == a[i].ParentId), b[i].ParentId is null ? -1 : b.FindIndex(o => o.Id == b[i].ParentId));
        Assert.Equal(expected.Fps, actual.Fps);
        Assert.Equal(expected.Actions.Count, actual.Actions.Count);
        int kept0 = expected.ActiveAction, kept1 = actual.ActiveAction;
        for (int action = 0; action < expected.Actions.Count; action++)
        {
            expected.SelectAction(action);
            actual.SelectAction(action);
            // 이름 없는 애니메이션은 내보낼 때 파일 이름이 붙음
            if (expected.Action.Name.Length > 0) Assert.Equal(expected.Action.Name, actual.Action.Name);
            Assert.Equal(expected.Action.Loop, actual.Action.Loop);
            Assert.Equal(expected.Length, actual.Length);
            for (int f = 0; f < expected.Length; f++)
            {
                string at = $"action {action} frame {f}";
                for (int i = 0; i < a.Count; i++)
                {
                    var (x, y) = (a[i], b[i]);
                    string who = $"{at} object {x.Name}";
                    bool shown = expected.IsShown(x, f);
                    Assert.True(shown == actual.IsShown(y, f), who + " shown");
                    foreach (var (dx, dy) in new[] { (0f, 0f), (8f, 0f), (0f, 8f) })
                    {
                        Vector3 p = Point(expected, x, f, dx, dy), q = Point(actual, y, f, dx, dy);
                        Assert.True(Math.Abs(p.X - q.X) <= pixels && Math.Abs(p.Y - q.Y) <= pixels, $"{who} point ({dx},{dy}): {p} vs {q}");
                    }
                    var (c, d) = (Content(x, f, expected.Fps), Content(y, f, actual.Fps));
                    Assert.True(c is null == d is null, who + " picture");
                    if (c is not { } want || d is not { } got) continue;
                    Assert.True(Math.Abs(want.X - got.X) <= 1e-3 && Math.Abs(want.Y - got.Y) <= 1e-3, $"{who} picture place ({want.X},{want.Y}) vs ({got.X},{got.Y})");
                    Assert.True(want.Image.ContentEquals(got.Image), who + " picture pixels");
                    if (shown) Assert.True(Math.Abs(expected.OpacityOf(x, f) - actual.OpacityOf(y, f)) <= alpha, $"{who} opacity {expected.OpacityOf(x, f)} vs {actual.OpacityOf(y, f)}");
                }
                if (order?.Invoke(action, f) ?? true)
                    Assert.True(DrawOrder(expected, f).Select(o => o.Id).SequenceEqual(DrawOrder(actual, f).Where(pair.ContainsKey).Select(o => pair[o].Id)), at + " draw order");
            }
        }
        expected.SelectAction(kept0);
        actual.SelectAction(kept1);
    }

    /// <summary>엔진 파일에서 겹치는 이름에 붙은 번호(<c>Body_1</c>)를 뗀 이름 — 원본에 그 이름이 있으면 그대로.</summary>
    private static string TrimUnique(string name, List<AnimObject> originals)
    {
        if (originals.Any(o => o.Name == name)) return name;
        int cut = name.LastIndexOf('_');
        return cut > 0 && int.TryParse(name[(cut + 1)..], out _) ? name[..cut] : name;
    }
}

/// <summary>
/// 엔진 애니메이션 다시 열기(<see cref="AnimEngineImport"/>) — 왕복: 견본 장면을 Unity·Godot으로 내보낸 뒤 다시 열어 프레임마다 화면이 같은지,
/// VFX(픽셀 프레임·엔진 파티클)가 붙은 장면, 남이 준 파일의 한도·경로 지키기.
/// </summary>
public class AnimEngineImportTests
{
    private static readonly Color32 Red = new(255, 0, 0), Blue = new(0, 0, 255), Green = new(0, 255, 0);

    private static PixelImage Block(int w, int h, Color32 color, int mark = 0)
    {
        var image = new PixelImage(w, h);
        image.Clear(color);
        // 방향·프레임을 가릴 표시 점(왼쪽 위에서 mark만큼 오른쪽)
        image.Set(Math.Min(mark, w - 1), 0, new Color32(255, 255, 255));
        return image;
    }

    private static AnimEngineImportResult RoundTrip(AnimScene scene, AnimEngine engine, TempDir dir, string name = "hero", AnimVfxMode vfx = AnimVfxMode.Pixels)
    {
        AnimEngineExport.Export(scene, dir.Path, name, engine, vfx: vfx);
        return AnimEngineImport.Import(dir.File(name + (engine == AnimEngine.Unity ? ".prefab" : ".tscn")));
    }

    /// <summary>Unity는 정렬 순서를 첫 애니메이션 0프레임의 깊이로 고정해 내보내므로 그리는 차례는 그 프레임만 견준다.</summary>
    private static Func<int, int, bool> OrderFrames(AnimEngine engine) => engine == AnimEngine.Unity ? (a, f) => a == 0 && f == 0 : (_, _) => true;

    public static TheoryData<AnimEngine> Engines => new() { AnimEngine.Unity, AnimEngine.Godot };

    // ───────────── 견본 장면 ─────────────

    /// <summary>내보내기 테스트의 견본(계층·불투명도·그림 재생·꺼진 오브젝트·겹치는 이름)에 애니메이션 둘(되풀이 Walk, 한 번 Attack).</summary>
    private static AnimScene TwoActions()
    {
        var scene = AnimEngineExportTests.Scene();
        scene.Action.Name = "Walk";
        scene.SelectAction(scene.AddAction("Attack"));
        scene.Action.Loop = false;
        scene.Objects[0].Set(AnimProperty.PositionX, 0, 0);
        scene.Objects[0].Set(AnimProperty.PositionX, 9, 4);
        scene.Objects[1].Set(AnimProperty.RotationZ, -30, 0);
        scene.Objects[1].Set(AnimProperty.RotationZ, 45, 9);
        scene.SelectAction(0);
        return scene;
    }

    /// <summary>모양(이징)마다 오브젝트 하나: 위치·회전·크기·불투명도가 그 모양으로 바뀜(가운데 키를 거쳐 되돌아옴).</summary>
    private static AnimScene Eases()
    {
        var scene = new AnimScene { Fps = 30, PixelsPerUnit = 32 };
        int n = 0;
        foreach (var ease in Enum.GetValues<AnimEase>())
        {
            var o = new AnimObject { Name = "E" + ease, Frames = [Block(4, 3, Red, n % 4)], FrameDurations = [100], PivotX = 2, PivotY = 1 };
            o.Values[AnimProperty.PositionY] = n * 6;
            void Keys(AnimProperty p, float v0, float v1, float v2)
            {
                var t = new AnimTrack();
                t.Set(new AnimKey(2, v0, ease));
                t.Set(new AnimKey(17, v1, ease));
                t.Set(new AnimKey(29, v2));
                o.Tracks[p] = t;
            }
            Keys(AnimProperty.PositionX, 0, 40, -12.5f);
            Keys(AnimProperty.RotationZ, 0, 170, 20);
            Keys(AnimProperty.ScaleX, 1, 2.5f, 0.5f);
            Keys(AnimProperty.Opacity, 1, 0.2f, 0.9f);
            scene.Objects.Add(o);
            n++;
        }
        return scene;
    }

    /// <summary>직접 다듬은 곡선(모양점·핸들 길이·끝 기울기)과 이징에서 만든 모양.</summary>
    private static AnimScene Shapes()
    {
        var scene = new AnimScene { Fps = 24, PixelsPerUnit = 16 };
        var free = new AnimShape(
            [new AnimShapePoint(0.3, 0.8, 0.5, -1, 0.4, 0.25, AnimHandleMode.Free), new AnimShapePoint(0.7, 0.2)],
            start: 0, end: 2.5, startWeight: 0.6, endWeight: 0.15);
        var smooth = new AnimShape([new AnimShapePoint(0.5, 1.2)]);
        var spring = AnimShape.FromEase(AnimEase.ElasticOut) ?? smooth;
        int n = 0;
        foreach (var shape in new[] { free, smooth, spring })
        {
            var o = new AnimObject { Name = "S" + n, Frames = [Block(5, 5, Blue, n)], FrameDurations = [100], PivotX = 2.5f, PivotY = 2.5f };
            var x = new AnimTrack();
            x.Set(new AnimKey(0, -20, Shape: shape));
            x.Set(new AnimKey(20, 30, AnimEase.EaseInOut));
            x.Set(new AnimKey(35, 0));
            o.Tracks[AnimProperty.PositionX] = x;
            var r = new AnimTrack();
            r.Set(new AnimKey(3, 0, Shape: shape));
            r.Set(new AnimKey(30, -200));
            o.Tracks[AnimProperty.RotationZ] = r;
            var a = new AnimTrack();
            a.Set(new AnimKey(0, 0.2f, Shape: smooth));
            a.Set(new AnimKey(35, 0.7f));
            o.Tracks[AnimProperty.Opacity] = a;
            o.Values[AnimProperty.PositionY] = n * 10;
            scene.Objects.Add(o);
            n++;
        }
        return scene;
    }

    /// <summary>
    /// 깊은 계층: 그림 없는 묶음(돌고 찌그러짐) → 몸(그림 3프레임, 길이 다름) → 손(그림 재생 키로 한 프레임·범위·왕복·빠르기) → 끝,
    /// 켜짐 키(부모가 꺼지면 자식도), 부모·자식 불투명도, 처음부터 돌아가 있고 크기가 다른 오브젝트, 깊이(z)로 바뀌는 그리는 차례.
    /// </summary>
    private static AnimScene Rig()
    {
        var group = new AnimObject { Name = "Rig" };
        group.Values[AnimProperty.PositionX] = 20;
        group.Values[AnimProperty.PositionY] = -7.5f;
        group.Values[AnimProperty.ScaleX] = 1.5f;
        group.Values[AnimProperty.ScaleY] = 0.75f;
        group.Set(AnimProperty.RotationZ, -15, 0);
        group.Set(AnimProperty.RotationZ, 60, 20);
        group.Set(AnimProperty.Opacity, 1, 0);
        group.Set(AnimProperty.Opacity, 0.5f, 30);

        var body = new AnimObject
        {
            Name = "Body", ParentId = group.Id, Frames = [Block(6, 4, Red, 0), Block(6, 4, Green, 1), Block(4, 6, Blue, 2)], FrameDurations = [100, 50, 200],
            PivotX = 3, PivotY = 2,
        };
        body.Values[AnimProperty.RotationZ] = 30;
        body.Values[AnimProperty.Opacity] = 0.8f;
        body.Set(AnimProperty.PositionX, 0, 0);
        body.Tracks[AnimProperty.PositionX].Set(new AnimKey(0, 0, AnimEase.EaseInOut));
        body.Set(AnimProperty.PositionX, 12, 24);
        body.Set(AnimProperty.Active, 1, 0);
        body.Set(AnimProperty.Active, 0, 28);
        body.Set(AnimProperty.Active, 1, 33);

        var hand = new AnimObject
        {
            Name = "Hand", ParentId = body.Id, Frames = [Block(3, 3, Green, 0), Block(3, 3, Red, 1), Block(3, 3, Blue, 2), Block(2, 2, Red, 1)], FrameDurations = [80, 80, 80, 80],
            PivotX = 1, PivotY = 1, BaseClip = new AnimClip(AnimClipKind.Frame, From: 2),
        };
        hand.Values[AnimProperty.PositionX] = 5;
        hand.Values[AnimProperty.PositionY] = -3;
        hand.Values[AnimProperty.ScaleX] = -1;
        hand.Set(AnimProperty.ScaleY, 1, 0);
        hand.Set(AnimProperty.ScaleY, 2, 10);
        var clip = new AnimTrack();
        clip.Set(new AnimKey(6, 0, Clip: new AnimClip(AnimClipKind.Range, From: 0, To: 2, Loop: AnimClipLoop.PingPong)));
        clip.Set(new AnimKey(20, 0, Clip: new AnimClip(AnimClipKind.All, Loop: AnimClipLoop.Once, Speed: 2)));
        clip.Set(new AnimKey(32, 0, Clip: new AnimClip(AnimClipKind.Frame, From: 1)));
        hand.Tracks[AnimProperty.Clip] = clip;
        hand.Set(AnimProperty.Opacity, 0.25f, 0);
        hand.Set(AnimProperty.Opacity, 1, 15);
        hand.Set(AnimProperty.Active, 1, 0);
        hand.Set(AnimProperty.Active, 0, 12);
        hand.Set(AnimProperty.Active, 1, 14);

        var tip = new AnimObject { Name = "Tip", ParentId = hand.Id, Frames = [Block(2, 2, Blue)], FrameDurations = [100] };
        tip.Values[AnimProperty.PositionX] = 2;
        tip.Set(AnimProperty.RotationZ, 0, 0);
        tip.Set(AnimProperty.RotationZ, 720, 39);

        var front = new AnimObject { Name = "Front", Frames = [Block(8, 8, Green)], FrameDurations = [100], PivotX = 4, PivotY = 4 };
        front.Values[AnimProperty.PositionX] = 22;
        front.Values[AnimProperty.PositionY] = -6;
        front.Values[AnimProperty.PositionZ] = -5;
        var back = new AnimObject { Name = "Back", Frames = [Block(8, 8, Red)], FrameDurations = [100], PivotX = 4, PivotY = 4 };
        back.Values[AnimProperty.PositionX] = 25;
        back.Values[AnimProperty.PositionY] = -4;
        back.Values[AnimProperty.PositionZ] = 3;
        return new AnimScene { Fps = 20, PixelsPerUnit = 8, Objects = [group, body, hand, tip, front, back] };
    }

    public static TheoryData<string, AnimEngine> Samples
    {
        get
        {
            var data = new TheoryData<string, AnimEngine>();
            foreach (var name in new[] { "export-sample", "two-actions", "eases", "shapes", "rig" })
            {
                data.Add(name, AnimEngine.Unity);
                data.Add(name, AnimEngine.Godot);
            }
            return data;
        }
    }

    private static AnimScene Sample(string name) => name switch
    {
        "export-sample" => AnimEngineExportTests.Scene(),
        "two-actions" => TwoActions(),
        "eases" => Eases(),
        "shapes" => Shapes(),
        _ => Rig(),
    };

    // ───────────── 왕복 ─────────────

    [Theory]
    [MemberData(nameof(Samples))]
    public void RoundTrip_EveryFrameLooksTheSame(string sample, AnimEngine engine)
    {
        using var dir = new TempDir();
        var scene = Sample(sample);
        var result = RoundTrip(scene, engine, dir);
        Assert.Empty(result.Warnings);
        Assert.Equal(0, result.SkippedEvents);
        Assert.All(result.Scene.Actions, a => Assert.Empty(a.Events));
        // Godot 씬은 픽셀 단위라 유닛당 픽셀이 없음(기본값)
        if (engine == AnimEngine.Unity) Assert.Equal(scene.PixelsPerUnit, result.Scene.PixelsPerUnit);
        Assert.False(result.Scene.Perspective);
        AnimSceneCompare.AssertSameMotion(scene, result.Scene, order: OrderFrames(engine));
        // 다시 연 장면은 저장할 수 있고(.chickxel-anim) 다시 읽어도 같음
        var saved = dir.File("again" + AnimSceneFile.Extension);
        AnimSceneFile.Save(result.Scene, saved);
        AnimSceneCompare.AssertSameMotion(scene, AnimSceneFile.Load(saved), order: OrderFrames(engine));
    }

    [Theory]
    [MemberData(nameof(Engines))]
    public void RoundTrip_KeepsKeysAndNamedShapes_NotOneKeyPerFrame(AnimEngine engine)
    {
        using var dir = new TempDir();
        var scene = Eases();
        var imported = RoundTrip(scene, engine, dir).Scene;
        foreach (var ease in new[] { AnimEase.Linear, AnimEase.EaseIn, AnimEase.EaseOut, AnimEase.Step, AnimEase.CubicIn, AnimEase.CubicOut, AnimEase.BackIn, AnimEase.BackOut })
        {
            var track = imported.Objects.Single(o => o.Name == "E" + ease).TrackOf(AnimProperty.PositionX);
            Assert.NotNull(track);
            // 엔진 클립이 0초에서 시작하느라 생긴 처음 키(값은 첫 키와 같음)는 그대로 둔다
            var keys = track.Keys.Where(k => k.Frame > 0).ToList();
            Assert.Equal([2, 17, 29], keys.Select(k => k.Frame));
            Assert.Equal([ease, ease], keys.Take(2).Select(k => k.Ease));
            Assert.All(keys, k => Assert.Null(k.Shape));
        }
        // Godot: 천천히 시작해 천천히 멈춤은 가장 가까운 transition(−2)으로 나갔다가 같은 모양으로 돌아옴(치킥셀이 내보낸 씬만)
        Assert.Equal(AnimEase.EaseInOut, imported.Objects.Single(o => o.Name == "E" + AnimEase.EaseInOut).TrackOf(AnimProperty.PositionX)!.At(2)!.Value.Ease);
        // 엔진이 따라 할 수 없어 키를 더 넣어 내보낸 모양(탄성·튀기)도 프레임마다 키가 되지 않고 구간 하나의 모양으로 돌아옴
        foreach (var ease in new[] { AnimEase.ElasticOut, AnimEase.BounceOut })
            Assert.Equal([2, 17, 29], imported.Objects.Single(o => o.Name == "E" + ease).TrackOf(AnimProperty.PositionX)!.Keys.Select(k => k.Frame).Where(f => f > 0));
    }

    [Fact]
    public void Unity_OpensFromTheClipOrTheController_Too()
    {
        using var dir = new TempDir();
        var scene = TwoActions();
        AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Unity);
        // Controller: 프리팹을 찾아 모든 애니메이션
        AnimSceneCompare.AssertSameMotion(scene, AnimEngineImport.Import(dir.File("hero.controller")).Scene, order: OrderFrames(AnimEngine.Unity));
        // 클립 하나: 그 클립을 쓰는 Controller·프리팹을 찾아 연다(모든 애니메이션, 고른 클립이 열려 있음)
        var fromClip = AnimEngineImport.Import(dir.File("hero_Attack.anim")).Scene;
        Assert.Equal("Attack", fromClip.Action.Name);
        fromClip.SelectAction(0);
        AnimSceneCompare.AssertSameMotion(scene, fromClip, order: OrderFrames(AnimEngine.Unity));
    }

    [Fact]
    public void Unity_ClipAlone_BuildsObjectsFromItsPaths()
    {
        using var dir = new TempDir();
        var scene = AnimEngineExportTests.Scene();
        AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Unity);
        File.Delete(dir.File("hero.prefab"));
        File.Delete(dir.File("hero.prefab.meta"));
        File.Delete(dir.File("hero.controller"));
        File.Delete(dir.File("hero.controller.meta"));
        var result = AnimEngineImport.Import(dir.File("hero.anim"));
        Assert.NotEmpty(result.Warnings);
        var imported = result.Scene;
        // 클립이 가리키는 경로대로 오브젝트(Body, Body/Arm, Handle)가 생기고 곡선이 그대로
        var arm = imported.Objects.Single(o => o.Name == "Arm");
        Assert.Equal("Body", imported.Find(arm.ParentId)!.Name);
        Assert.Equal(48, imported.Length);
        var original = scene.Objects[1];
        for (int f = 0; f < 48; f++)
        {
            Assert.Equal(original.Evaluate(AnimProperty.RotationZ, f), arm.Evaluate(AnimProperty.RotationZ, f), 1e-2);
            Assert.Equal(original.Evaluate(AnimProperty.PositionY, f), arm.Evaluate(AnimProperty.PositionY, f), 1e-2);
        }
        Assert.Equal(2, imported.Objects.Single(o => o.Name == "Body" && o.Frames.Count > 1).Frames.Count);
    }

    // ───────────── 이벤트·소리 마커 ─────────────

    /// <summary>마커 하나를 견줄 꼴: 프레임, 종류, 이름, 값(쓰는 종류의 값만), 소리 파일 이름.</summary>
    private static (int Frame, AnimEventKind Kind, string Name, AnimEventValueKind ValueKind, string Value, string Sound) Marker(AnimEvent e) => (e.Frame, e.Kind, e.Name, e.ValueKind,
        e.ValueKind switch
        {
            AnimEventValueKind.Text => e.Text,
            AnimEventValueKind.Int => e.Int.ToString(System.Globalization.CultureInfo.InvariantCulture),
            AnimEventValueKind.Float => e.Float.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
            _ => "",
        }, Path.GetFileName(e.Sound));

    /// <summary>마커를 고루 넣은 장면(내보내기 테스트의 것)에 마지막 키보다 뒤의 마커(길이를 늘림), 따옴표·역슬래시가 든 이름과 글, 음수·끝 값을 더한 것.</summary>
    private static AnimScene Markers(TempDir sounds)
    {
        var scene = AnimEventTests.EventScene(AnimEventTests.Wav(sounds, "step.wav"), AnimEventTests.Wav(sounds, "hit.wav", 3));
        scene.Actions[0].AddEvent(new AnimEvent { Frame = 40, Name = "End \"quote\" \\ 끝", ValueKind = AnimEventValueKind.Text, Text = "a \"b\" \\ c: #d" });
        scene.Actions[1].AddEvent(new AnimEvent { Frame = 14, Name = "class", ValueKind = AnimEventValueKind.Int, Int = int.MinValue });
        scene.Actions[1].AddEvent(new AnimEvent { Frame = 14, Name = "Big", ValueKind = AnimEventValueKind.Float, Float = -1234.5f });
        return scene;
    }

    [Theory]
    [MemberData(nameof(Engines))]
    public void RoundTrip_EventAndSoundMarkers_ComeBackOnTheSameFramesWithNamesValuesAndSounds(AnimEngine engine)
    {
        using var sounds = new TempDir();
        using var dir = new TempDir();
        var scene = Markers(sounds);
        var result = RoundTrip(scene, engine, dir);
        Assert.Empty(result.Warnings);
        Assert.Equal(0, result.SkippedEvents);
        // 마커·소리 때문에 오브젝트가 더 생기지 않고(Godot의 소리 노드), 길이(마지막 키보다 뒤의 마커까지)와 움직임도 그대로
        AnimSceneCompare.AssertSameMotion(scene, result.Scene, order: OrderFrames(engine));
        void Same(AnimScene imported, string soundFolder)
        {
            for (int a = 0; a < scene.Actions.Count; a++)
            {
                // 애니메이션마다 같은 프레임·같은 차례로: 이름(Unity 함수 이름으로 고쳐 나간 "Foot step"·"Update"·"class"도 원래 이름), 값의 종류와 값, 소리 파일
                Assert.Equal(scene.Actions[a].Events.Select(Marker), imported.Actions[a].Events.Select(Marker));
                foreach (var (original, back) in scene.Actions[a].Events.Zip(imported.Actions[a].Events).Where(p => p.First.Kind == AnimEventKind.Sound))
                {
                    // 소리는 내보내기 폴더에 복사된 파일을 가리킴(내용은 원본과 같음)
                    Assert.Equal(Path.Combine(soundFolder, Path.GetFileName(original.Sound)), back.Sound);
                    Assert.Equal(File.ReadAllBytes(original.Sound), File.ReadAllBytes(back.Sound));
                }
            }
        }
        Same(result.Scene, dir.Path);
        // 다시 연 장면을 저장했다 읽어도 마커가 그대로
        var saved = dir.File("again" + AnimSceneFile.Extension);
        AnimSceneFile.Save(result.Scene, saved);
        Same(AnimSceneFile.Load(saved), dir.Path);
    }

    [Fact]
    public void Unity_EventsWithoutTheReceiverScript_KeepTheFunctionNames_AndComeFromTheClipAloneToo()
    {
        using var sounds = new TempDir();
        using var dir = new TempDir();
        var scene = Markers(sounds);
        AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Unity);
        // 클립만 골라도(프리팹을 찾아 엶) 마커가 들어온다
        var fromClip = AnimEngineImport.Import(dir.File("hero_hit.anim")).Scene;
        Assert.Equal(scene.Actions[1].Events.Select(Marker), fromClip.Actions[1].Events.Select(Marker));
        // 받는 스크립트가 없으면 함수 이름(C# 식별자로 고친 이름)이 마커 이름
        File.Delete(dir.File("heroEvents.cs"));
        var names = AnimEngineImport.Import(dir.File("hero.prefab")).Scene.Actions.Select(a => a.Events.Select(e => e.Name).ToList()).ToList();
        Assert.Equal(["Begin", "Footstep", "", "Foot_step", "Update_", "Hit Sound", "End__quote____끝"], names[0]);
        Assert.Equal(["Footstep", "Step", "class_", "Big"], names[1]);
    }

    [Theory]
    [MemberData(nameof(Engines))]
    public void EventsThatCannotBecomeMarkers_AreCountedAsSkipped(AnimEngine engine)
    {
        using var sounds = new TempDir();
        using var dir = new TempDir();
        AnimEngineExport.Export(Markers(sounds), dir.Path, "hero", engine);
        if (engine == AnimEngine.Unity)
        {
            // 함수 이름이 없는 이벤트
            var clip = dir.File("hero_walk.anim");
            var text = File.ReadAllText(clip);
            Assert.Contains("functionName: Begin\n", text);
            File.WriteAllText(clip, text.Replace("functionName: Begin\n", "functionName: \n"));
        }
        else
        {
            // 소리 파일이 아닌 것을 트는 오디오 키(이름 없는 소리 마커였던 것)
            var tscn = dir.File("hero.tscn");
            var text = File.ReadAllText(tscn);
            Assert.Contains("path=\"step.wav\"", text);
            File.WriteAllText(tscn, text.Replace("path=\"step.wav\"", "path=\"step.txt\""));
        }
        var result = AnimEngineImport.Import(dir.File(engine == AnimEngine.Unity ? "hero.prefab" : "hero.tscn"));
        // Godot: step.wav를 쓰던 키는 둘(walk의 이름 없는 소리, hit의 Step — Step은 이름·글 값의 보통 마커로 남음)
        Assert.Equal(engine == AnimEngine.Unity ? 1 : 2, result.SkippedEvents);
        Assert.Equal(6, result.Scene.Actions[0].Events.Count);
        Assert.DoesNotContain(result.Scene.Actions[0].Events, e => e.Name == (engine == AnimEngine.Unity ? "Begin" : "") && e.Frame == (engine == AnimEngine.Unity ? 0 : 12));
    }

    // ───────────── VFX ─────────────

    [Theory]
    [MemberData(nameof(Engines))]
    public void PixelFrameVfx_ComesBackAsAPlainSpriteObjectThatSwapsPictures(AnimEngine engine)
    {
        using var dir = new TempDir();
        var (scene, sword, effect) = AnimVfxExportTests.Scene();
        var boom = scene.Objects[1];
        var result = RoundTrip(scene, engine, dir);
        var imported = result.Scene;
        Assert.Empty(result.Warnings);
        // 칼과 Boom(VFX 오브젝트 — 그림 없는 자리)은 그대로, 구운 VFX는 맨 위 계층의 보통 스프라이트 오브젝트로(VFX로는 돌아오지 않음)
        Assert.All(imported.Objects, o => Assert.False(o.IsVfx));
        Assert.Empty(imported.Action.Effects);
        AnimSceneCompare.AssertSameMotion(StripVfx(scene), imported, skip: o => o.Name.EndsWith("_VFX", StringComparison.Ordinal), order: (_, _) => false);
        var dust = imported.Objects.Single(o => o.Name == "Dust_VFX");
        var boomPixels = imported.Objects.Single(o => o.Name == "Boom_VFX");
        Assert.Null(dust.ParentId);
        Assert.Null(boomPixels.ParentId);
        Assert.True(dust.Frames.Count > 2);

        // 프레임마다: 치킥셀이 그리던 VFX 픽셀과 같은 그림이 같은 자리에 보이고, 그리지 않던 프레임에는 보이지 않음
        int shown = 0;
        for (int f = 0; f < scene.Length; f++)
        {
            foreach (var (o, pixels) in new[] { (dust, AnimRenderer.VfxPixels(scene, f, effect, null)), (boomPixels, AnimRenderer.VfxPixels(scene, f, null, boom)) })
            {
                var content = imported.IsShown(o, f) ? AnimSceneCompare.Content(o, f, imported.Fps) : null;
                if (pixels is not { } px || px.Image.GetOpaqueBounds() is not { Width: > 0 } opaque)
                {
                    Assert.True(content is null, $"frame {f} {o.Name} hidden");
                    continue;
                }
                shown++;
                Assert.True(content is not null, $"frame {f} {o.Name} shown");
                var at = AnimSceneCompare.Point(imported, o, f, (float)content.Value.X, (float)content.Value.Y);
                Assert.Equal(px.X + opaque.X, at.X, 1e-2);
                Assert.Equal(px.Y + opaque.Y, at.Y, 1e-2);
                Assert.True(px.Image.Crop(opaque).ContentEquals(content.Value.Image), $"frame {f} {o.Name} pixels");
            }
            // 그리는 차례: 뒤 효과 · 칼 · Boom 그림
            var order = AnimSceneCompare.DrawOrder(imported, f).Where(o => imported.IsShown(o, f)).Select(o => o.Name).ToList();
            Assert.Equal(order.OrderBy(n => n switch { "Dust_VFX" => 0, "Sword" => 1, _ => 2 }), order);
        }
        Assert.True(shown > 4);
    }

    /// <summary>VFX를 뺀 장면(VFX 오브젝트는 그림 없는 오브젝트로, 효과는 없이).</summary>
    private static AnimScene StripVfx(AnimScene scene)
    {
        var copy = scene.Clone();
        foreach (var o in copy.Objects) o.Vfx = null;
        foreach (var a in copy.Actions) a.Effects.Clear();
        return copy;
    }

    [Theory]
    [MemberData(nameof(Engines))]
    public void EngineParticleVfx_IsSkipped_AndSaidSoInTheWarnings(AnimEngine engine)
    {
        using var dir = new TempDir();
        var (scene, _, _) = AnimVfxExportTests.Scene();
        var result = RoundTrip(scene, engine, dir, vfx: AnimVfxMode.Particles);
        // 넣어 둔 VFX 프리팹/씬(효과 Dust, VFX 오브젝트 Boom 아래의 VFX)마다 건너뛴 사실이 알림에 남음
        string skipped = Chickxel.Core.Localization.CoreStrings.FormatEngineImport_Warning_NestedPrefab(name: "");
        Assert.Equal([skipped + "Dust", skipped + "VFX"], result.Warnings.Where(w => w.StartsWith(skipped, StringComparison.Ordinal)));
        var imported = result.Scene;
        Assert.All(imported.Objects, o => Assert.False(o.IsVfx));
        Assert.Equal(["Sword", "Boom"], imported.Tree().Select(t => t.Object.Name));
        // 칼의 움직임은 그대로. VFX 오브젝트 자리(Boom)는 그림 없는 오브젝트로 남음(켜짐은 엔진 쪽 사정으로 늘려 내보내므로 견주지 않음)
        var sword = imported.Objects.Single(o => o.Name == "Sword");
        for (int f = 0; f < scene.Length; f++) Assert.Equal(scene.Objects[0].Evaluate(AnimProperty.PositionX, f), sword.Evaluate(AnimProperty.PositionX, f), 1e-2);
        Assert.Empty(imported.Objects.Single(o => o.Name == "Boom").Frames);
        Assert.Equal(0, result.SkippedEvents);
        Assert.All(imported.Actions, a => Assert.Empty(a.Events));
    }
}
