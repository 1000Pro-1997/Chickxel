using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using Chickxel.App;
using Chickxel.App.Localization;
using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;

namespace GuideShots;

/// <summary>
/// 튜토리얼(앱의 TutorialSpotlight · MainForm.Tutorial.cs): 예시 파일 만들기와 점검. 단계 목록·대상은 저장소 루트 <c>튜토리얼.md</c>.
/// </summary>
internal static class TutorialShots
{
    /// <summary>
    /// '그림을 픽셀 아트로'의 예시 그림을 다시 만든다: 가이드 예시 늑대(49×98)를 AI가 만든 듯 흐리게 키운 JPG(<see cref="PixelateKit.MakeAiImage(ShotKit)"/>)를
    /// 앱 내장 자원 <c>src/Chickxel.App/Assets/Tutorial/pixelate-example.jpg</c>로 복사. '효과 쓰기' 예시(effect-example.png)는 늑대 PNG 그대로,
    /// '3D를 픽셀 아트로' 예시(model-example.glb)는 가이드 3D 장의 상자 병아리 모델(<see cref="ModelSample.Chick"/>).
    /// </summary>
    [Shot("tutorial-assets")]
    public static void Assets(ShotKit k)
    {
        var jpg = PixelateKit.MakeAiImage(k);
        var dir = Path.Combine(ShotKit.Root, "src", "Chickxel.App", "Assets", "Tutorial");
        Directory.CreateDirectory(dir);
        File.Copy(jpg, Path.Combine(dir, MainForm.TutorialPixelateExample), overwrite: true);
        File.Copy(ShotKit.SamplePng, Path.Combine(dir, "effect-example.png"), overwrite: true);
        File.Copy(ModelSample.Chick(k.WorkDir), Path.Combine(dir, MainForm.TutorialModelExample), overwrite: true);
        Console.WriteLine("tutorial assets -> " + dir);
    }

    /// <summary>
    /// 튜토리얼 점검: 튜토리얼 창과 세 튜토리얼을 실제로 돌리며 단계마다 (1) 기대한 단계 id에 왔는지, (2) 비출 대상이 보이는지 확인하고
    /// 그 창 그림(덮개·말풍선 포함)을 작업 폴더의 <c>tutorial-check/</c>에 저장한 뒤 (3) 사용자가 할 일을 대신 해서 다음 단계로 넘어가는지 본다.
    /// 어긋나면 그 단계 id와 함께 실패한다. 그림 폴더 경로는 끝에 찍는다.
    /// </summary>
    [Shot("tutorial-check")]
    public static void Check(ShotKit k)
    {
        var outDir = Path.Combine(Path.GetDirectoryName(k.WorkDir)!, "tutorial-check");
        Directory.CreateDirectory(outDir);
        // 픽셀로 정리: 불러오면 자동 최적화 끔, 프리셋마다 짧은 예산(점검이 오래 걸리지 않게).
        foreach (var p in PixelateKit.Options().OptimizePresets)
        {
            p.Trials = 20;
            p.Seconds = 2;
        }
        App.Settings.ShowTutorialOnStart = true;
        var m = ScreenDemo.Open(k, width: 1400, height: 860);
        ScreenDemo.Build(k, m, group: false);

        // 튜토리얼 창: 켤 때 뜨는 것과 같은 창(아직 아무것도 마치지 않아 '효과 만들기'는 잠김).
        TutorialWindow.Open(m, App.Settings);
        k.Settle(800);
        var welcome = TutorialWindow.Current ?? throw new InvalidOperationException("tutorial window did not open");
        Snap(k, welcome, outDir, "window");
        welcome.Close();
        k.Settle(200);
        // 선행 튜토리얼을 마치지 않았으면 시작하지 않고 튜토리얼 창(잠긴 카드)을 띄운다.
        Start(k, m, TutorialKind.EffectMaker);
        if (TutorialSpotlight.IsRunning || TutorialWindow.Current is null) throw new InvalidOperationException("locked tutorial started");
        TutorialWindow.Current.Close();
        k.Settle(200);

        // ── 레이어와 프레임 ──
        Start(k, m, TutorialKind.LayersFrames);
        DrawTab(k, m, outDir);
        Control Timeline() => ShotKit.Get<Control>(m, "_timeline");
        Expect(k, m, outDir, "layers.intro", () => ClickBubble(k, m, UiStrings.Tutorial_Next));
        Expect(k, m, outDir, "layers.add", () => ShotKit.Call(Timeline(), "AddLayer"), auto: true);
        object Session() => typeof(TutorialSpotlight).GetField("_session", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        // 프레임 + 단계: 말풍선이 + 를 오른쪽으로 끄는 길(칸 다섯 개)을 가리지 않는지.
        Expect(k, m, outDir, "frames.add", () =>
        {
            var bubble = ShotKit.Get<Border>(Session(), "_bubble");
            var bubbleRect = new Rect(Canvas.GetLeft(bubble), Canvas.GetTop(bubble), bubble.Bounds.Width, bubble.Bounds.Height);
            var (owner, area) = ((Control, Rect))ShotKit.Call(Timeline(), "TutorialAddFrameDrag")!;
            var drag = new Rect(owner.TranslatePoint(area.Position, m)!.Value, area.Size);
            Console.WriteLine($"  drag path={drag} bubble={bubbleRect}");
            if (bubbleRect.Intersects(drag)) throw new InvalidOperationException("frames.add: bubble covers the drag-to-add path");
            ShotKit.Call(Timeline(), "AppendFrames", false, 1, 0);
        }, auto: true);
        // 프레임 번호 우클릭 메뉴가 열리면 '삭제'에 노란 테두리.
        Expect(k, m, outDir, "frames.delete", () =>
        {
            ShotKit.Call(Timeline(), "ShowFrameMenu", ScreenDemo.Project(m).Frames.Count - 1);
            k.Settle(300);
            TutorialSpotlight.Tick();
            var item = ShotKit.Get<MenuItem?>(Session(), "_menuItem") ?? throw new InvalidOperationException("frames.delete: Delete not highlighted in the frame menu");
            Console.WriteLine($"  highlighted: {item.Header}");
            k.Click(item);
        }, auto: true);
        // 셀 메뉴의 '셀 링크'가 빛나고, 누르면 '다음' 없이 바로 넘어간다.
        Expect(k, m, outDir, "frames.link", () =>
        {
            ShotKit.Call(ShotKit.Get<Control>(Timeline(), "_grid"), "SelectRect", 0, 0, null, 1);
            ShotKit.Call(Timeline(), "ShowCelMenu", 1, 0);
            k.Settle(300);
            TutorialSpotlight.Tick();
            var item = ShotKit.Get<MenuItem?>(Session(), "_menuItem") ?? throw new InvalidOperationException("frames.link: Link cels not highlighted in the cel menu");
            if ((item.Header as string ?? (item.Header as TextBlock)?.Text) != UiStrings.Timeline_LinkCels) throw new InvalidOperationException("frames.link: wrong item highlighted: " + item.Header);
            k.Click(item);
            WaitFor(k, () => TutorialSpotlight.CurrentStepId == "frames.linked", 5000, "frames.link auto-advance after Link cels");
        });
        Expect(k, m, outDir, "frames.linked", () => ClickBubble(k, m, UiStrings.Tutorial_Finish));
        Ended(k, "layers");

        // ── 레이어 묶기와 스킨: 자식 레이어 창(모달)은 기본 이름 그대로 확인 ──
        Start(k, m, TutorialKind.Skins);
        DrawTab(k, m, outDir);
        Expect(k, m, outDir, "skins.child", () =>
            k.Dialog(() => ShotKit.Call(Timeline(), "AddChildLayer"), w => k.Click(ShotKit.Get<Control>(w, "OkButton"))), auto: true);
        Expect(k, m, outDir, "skins.tree", () => ClickBubble(k, m, UiStrings.Tutorial_Next));
        // 스킨 추가·바꾸기는 우클릭 메뉴·이름 창 대신 프로젝트 API로(같은 결과).
        var wolfLayer = ScreenDemo.Project(m).Layers.First(l => l.Parent is null);
        Expect(k, m, outDir, "skins.add", () => ScreenDemo.Project(m).AddSkin(wolfLayer, "B", wolfLayer.ActiveSkin), auto: true);
        Expect(k, m, outDir, "skins.switch", () => ScreenDemo.Project(m).SetActiveSkin(wolfLayer, wolfLayer.Skins[0]), auto: true);
        Expect(k, m, outDir, "skins.stack", () => ClickBubble(k, m, UiStrings.Tutorial_Finish));
        Ended(k, "skins");

        // ── 캔버스 다루기 ──
        Start(k, m, TutorialKind.Canvas);
        DrawTab(k, m, outDir);
        Expect(k, m, outDir, "canvas.view", () => ClickBubble(k, m, UiStrings.Tutorial_Next));
        Expect(k, m, outDir, "canvas.ctrl", () => ClickBubble(k, m, UiStrings.Tutorial_Next));
        Expect(k, m, outDir, "canvas.resize", () => k.Command("편집/캔버스 크기…"), auto: true);
        Expect(k, m, outDir, "canvas.resize.edit", () => ShotKit.Call(ScreenDemo.Ctx(m), "CancelCanvasResize"), auto: true);
        Expect(k, m, outDir, "canvas.layer", () => k.Command("편집/레이어 크기…"), auto: true);
        // 마지막 단계: 적용(Enter와 같음)하면 마친다.
        Expect(k, m, outDir, "canvas.layer.edit", () => ScreenDemo.Ctx(m).CommitFloating());
        Ended(k, "canvas");
        if (!App.Settings.TutorialsDone.Contains(nameof(TutorialKind.Canvas))) throw new InvalidOperationException("canvas: applying on the last step did not finish");

        // ── 타일맵 ──
        Start(k, m, TutorialKind.Tilemap);
        DrawTab(k, m, outDir);
        // 타임라인 레이어 이름 우클릭 → 새로 만들기(빛남) → 펼치면 새 타일맵 레이어(빛남), 만들면 바로 다음.
        Expect(k, m, outDir, "tile.create", () =>
        {
            var timeline = ShotKit.Get<Control>(m, "_timeline");
            var session = typeof(TutorialSpotlight).GetField("_session", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
            ShotKit.Call(timeline, "ShowLayerMenu", ScreenDemo.Ctx(m).CurrentLayer);
            k.Settle(300);
            TutorialSpotlight.Tick();
            var newMenu = ShotKit.Get<MenuItem?>(timeline, "_tutorialNewMenu") ?? throw new InvalidOperationException("tile.create: layer menu not built");
            if (!ReferenceEquals(ShotKit.Get<object?>(session, "_menuItem"), newMenu)) throw new InvalidOperationException("tile.create: New not highlighted in the open layer menu");
            newMenu.IsSubMenuOpen = true;
            k.Settle(400);
            TutorialSpotlight.Tick();
            var item = ShotKit.Get<MenuItem?>(timeline, "_tutorialTilemapItem")!;
            if (!item.IsEffectivelyVisible) throw new InvalidOperationException("tile.create: New tilemap layer item not shown");
            if (!ReferenceEquals(ShotKit.Get<object?>(session, "_menuItem"), item)) throw new InvalidOperationException("tile.create: New tilemap layer not highlighted in the submenu");
            k.Click(item);
        });
        Expect(k, m, outDir, "tile.tileset", () =>
        {
            // 타일을 고를 때까지 '다음'이 없고, 고르면 저절로 넘어간다.
            if (NextShown(m)) throw new InvalidOperationException("tile.tileset: Next shown before picking a tile");
            // 첫 타일셋 묶음의 첫 자동 타일 칸을 누른다.
            var section = ShotKit.Get<System.Collections.IList>(ShotKit.Get<Control>(m, "_tilesetPanel"), "_sections").Cast<Control>().First();
            var auto = ShotKit.Get<Control>(section, "_autoView");
            double slot = ShotKit.Get<double>(auto, "SlotSize");
            k.Click(m, auto.TranslatePoint(new Point(slot / 2, slot / 2), m)!.Value);
        });
        Expect(k, m, outDir, "tile.tools", () => ClickBubble(k, m, UiStrings.Tutorial_Next));
        Expect(k, m, outDir, "tile.paint", () =>
        {
            var canvas = ShotKit.Get<Control>(m, "_canvas");
            var sp = (Point)ShotKit.Call(canvas, "ImageToScreen", 40.0, 40.0)!;
            k.Click(m, canvas.TranslatePoint(sp, m)!.Value);
        });
        Expect(k, m, outDir, "tile.cells", () => ClickBubble(k, m, UiStrings.Tutorial_Finish));
        Ended(k, "tilemap");

        // ── 내보내기: 내보내기 창은 모달이라 그 안에서 나머지 단계를 본다 ──
        Start(k, m, TutorialKind.Export);
        DrawTab(k, m, outDir);
        Expect(k, m, outDir, "export.open", () => k.Dialog(() => ShotKit.Call(m, "OpenExportDialog"), w =>
        {
            Expect(k, m, outDir, "export.list", () => ClickBubble(k, w, UiStrings.Tutorial_Next));
            Expect(k, m, outDir, "export.add", () => k.Click(ShotKit.Get<Control>(w, "_addButton")));
            Expect(k, m, outDir, "export.format", () => ShotKit.Get<ComboBox>(w, "_formatCombo").SelectedIndex = 0);
            Expect(k, m, outDir, "export.onsave", () => ClickBubble(k, w, UiStrings.Tutorial_Next));
            // 마지막 단계에서 창을 닫으면 마친 것으로 친다.
            Expect(k, m, outDir, "export.run", w.Close);
        }, keepOpen: true));
        Ended(k, "export");
        if (!App.Settings.TutorialsDone.Contains(nameof(TutorialKind.Export))) throw new InvalidOperationException("export: closing on the last step did not finish");

        // ── 레벨(로그인한 가짜 계정) ──
        CommunityShots.UseFakeAccount(signedIn: true);
        Start(k, m, TutorialKind.Level);
        Expect(k, m, outDir, "level.badge", () => ClickBubble(k, m, UiStrings.Tutorial_Next));
        Expect(k, m, outDir, "level.upload", () => ClickBubble(k, m, UiStrings.Tutorial_Next));
        // 계정 관리(계정 창은 모달이라 그 안에서 마지막 단계를 봄). '변경하기…'는 브라우저를 열어서 누를 때 하는 일(새싹 보상 받기)만 부른다.
        int claims = CommunityShots.TutorialClaims;
        Expect(k, m, outDir, "level.rewards", () => k.Dialog(() => AccountDialog.Show(m), w =>
        {
            Expect(k, m, outDir, "level.change", () =>
            {
                var before = typeof(AccountDialog).Assembly.GetType("Chickxel.App.RewardViews")!.GetProperty("BeforeChange", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
                _ = ((Func<Task>)before.GetValue(null)!)();
            });
            w.Close();
        }, keepOpen: true));
        Ended(k, "level");
        if (CommunityShots.TutorialClaims != claims + 1) throw new InvalidOperationException("level: pressing Change did not claim the tutorial rewards");
        if (!App.Settings.TutorialsDone.Contains(nameof(TutorialKind.Level))) throw new InvalidOperationException("level: pressing Change on the last step did not finish");

        // ── 효과 쓰기: 효과 목록을 열어 둔 채 시작하면 닫혀야 한다 ──
        if (!ShotKit.Get<bool>(m, "_effectListShown")) k.Click(ShotKit.Get<Control>(m, "_tbEffects"));
        k.Settle(300);
        Start(k, m, TutorialKind.Effects);
        DrawTab(k, m, outDir);
        // 3~5프레임 칸 끌어 고르기(타임라인 셀 묶음) → 효과 단추로 목록 열기.
        Expect(k, m, outDir, "effects.select", () =>
        {
            if (ShotKit.Get<bool>(m, "_effectListShown")) throw new InvalidOperationException("effects.select: effect list still open at start");
            ShotKit.Call(ShotKit.Get<Control>(ShotKit.Get<Control>(m, "_timeline"), "_grid"), "SelectRect", 0, 2, null, 4);
        });
        Expect(k, m, outDir, "effects.open", () =>
        {
            // 어두운 곳은 막혀 있다(누르면 아래 컨트롤이 아니라 덮개 판이 받음).
            foreach (var p in new[] { new Avalonia.Point(600, 300), new Avalonia.Point(30, 30) })
                if (m.GetVisualAt(p)?.GetType().Name != "Shade") throw new InvalidOperationException($"effects.open: {p} not blocked");
            k.Click(ShotKit.Get<Control>(m, "_tbEffects"));
        });
        Expect(k, m, outDir, "effects.add", () =>
        {
            // 상자를 고른 칸(3~5프레임 가운데)으로 끌어 놓는다 — 두 번 누르기는 찍는 동안 두 번째 누르기가 늦어져 가끔 한 번 누르기로 잡힌다.
            var tile = (Control)ShotKit.Call(m, "TutorialOutlineTile")!;
            var grid = ShotKit.Get<Control>(Timeline(), "_grid");
            var cel = (Rect)ShotKit.Call(grid, "CelRect", 0, 3)!;
            k.Drag(m, ShotKit.Bounds(tile, m).Center, grid.TranslatePoint(cel.Center, m)!.Value);
        });
        // 고른 프레임에만 들어갔는지.
        var added = ScreenDemo.Project(m).Layers[0].Effects[^1];
        if (added.Frames is not { From: 2, To: 4 }) throw new InvalidOperationException("effect not limited to frames 3-5: " + added.Frames);
        Expect(k, m, outDir, "effects.adjust", () =>
        {
            var section = ShotKit.Get<Control>(ShotKit.Get<Control>(m, "_toolOptions"), "EffectSection");
            var num = ShotKit.All<NumericUpDown>(section).First(n => n.IsEffectivelyVisible);
            num.Value = num.Value + 1 <= num.Maximum ? num.Value + 1 : num.Value - 1;
        });
        // 이전 단추: 지난 단계로 돌아가도 저절로 넘어가지 않고, 다음으로 다시 온다.
        Expect(k, m, outDir, "effects.timeline", () => ClickBubble(k, m, UiStrings.Tutorial_Prev));
        Expect(k, m, outDir, "effects.adjust", () => ClickBubble(k, m, UiStrings.Tutorial_Next), snap: false);
        Expect(k, m, outDir, "effects.timeline", () => ClickBubble(k, m, UiStrings.Tutorial_Next), snap: false);
        // 마지막: 추가 다운로드(상점) 단추 — 누르면 브라우저가 열리므로 점검은 끝내기로.
        Expect(k, m, outDir, "effects.store", () => ClickBubble(k, m, UiStrings.Tutorial_Finish));
        Ended(k, "effects");

        // ── 3D를 픽셀 아트로: 3D 모델 창은 모달이라 그 안에서 나머지 단계를 본다 ──
        Start(k, m, TutorialKind.Model);
        Expect(k, m, outDir, "model.open", () => k.Dialog(() => k.Command("3D/3D 모델 열기…"), w =>
        {
            Expect(k, m, outDir, "model.load", () => ClickBubble(k, w, UiStrings.Tutorial_Next));
            Expect(k, m, outDir, "model.rotate", () =>
            {
                if (NextShown(w)) throw new InvalidOperationException("model.rotate: Next shown on a required step");
                var yaw = ShotKit.Get<NumericUpDown>(w, "_yaw");
                yaw.Value = yaw.Value + 30 <= yaw.Maximum ? yaw.Value + 30 : yaw.Value - 30;
            });
            // 원본 색 바꾸기: 해 보면 저절로 넘어간다(색 고르기 창 대신 바꾸기 함수로 — 같은 결과).
            Expect(k, m, outDir, "model.colors", () =>
            {
                var first = ShotKit.Get<System.Collections.IList>(w, "_sourceColors")[0]!;
                ShotKit.Call(w, "SetSourceColor", first, (Chickxel.Core.Model.Color32?)new Chickxel.Core.Model.Color32(80, 160, 255, 255));
            });
            Expect(k, m, outDir, "model.output", () => ShotKit.Set(ShotKit.Get<object>(w, "_size"), "Size", new PixelSize(96, 96)));
            Expect(k, m, outDir, "model.look", () => ClickBubble(k, w, UiStrings.Tutorial_Next));
            // 가져오기를 누르면 창이 닫히고(그린 프레임이 새 탭으로 열림) 마지막 단계(캔버스)로.
            Expect(k, m, outDir, "model.import", () => k.Click(ShotKit.Get<Control>(w, "OkButton")));
        }, keepOpen: true, settleMs: 1200));
        Expect(k, m, outDir, "model.done", () => ClickBubble(k, m, UiStrings.Tutorial_Finish));
        Ended(k, "model");
        if (!App.Settings.TutorialsDone.Contains(nameof(TutorialKind.Model))) throw new InvalidOperationException("model: finishing on the canvas did not count as done");

        // ── 그림을 픽셀 아트로 ──
        Start(k, m, TutorialKind.Pixelate);
        PixelateDialog Dialog() => k.Windows.OfType<PixelateDialog>().LastOrDefault() ?? throw new InvalidOperationException("pixelate dialog not open");
        bool Running() => ShotKit.Get<bool>(Dialog(), "TutorialRunning");
        // 창은 사용자가 메뉴(AI > AI 그림 픽셀로 정리…)로 연다: 메뉴를 열면 그 항목이 빛나고 같은 메뉴의 다른 항목은 막히는지 본 뒤, 그 메뉴 명령으로.
        // 창은 사용자가 위 막대의 '픽셀로 정리' 탭으로 연다(대상이 그 탭인지는 Expect가 비춘 칸으로 봄) — 점검은 같은 일을 하는 메뉴 명령으로.
        Expect(k, m, outDir, "pixelate.open", () => k.Command("AI/AI 그림 픽셀로 정리…"));
        Expect(k, m, outDir, "pixelate.source", () => ClickBubble(k, Dialog(), UiStrings.Tutorial_Next));
        // 첫 준비를 기다린 뒤 프리셋 하나를 돌리면(실제로는 '같은 색상 계열' 칸 우클릭 → '이 프리셋만 돌리기') 저절로 취소 단계로, 취소하면 저절로 다음으로.
        // 점검 예산이 짧아(2초) 다 돌아 버리기 전에 같은 흐름 안에서 취소한다.
        Expect(k, m, outDir, "pixelate.rerun", () =>
        {
            if (NextShown(Dialog())) throw new InvalidOperationException("pixelate.rerun: Next shown on a required step");
            WaitFor(k, () => ShotKit.Get<bool>(Dialog(), "TutorialReady"), 120000, "pixelate first preparation");
            var found = ShotKit.Call(Dialog(), "TutorialIdleTile", "shade") ?? throw new InvalidOperationException("no idle preset tile");
            Console.WriteLine($"  rerun tile: {found.GetType().GetField("Item2")!.GetValue(found)}");
            ShotKit.Call(Dialog(), "RunCurrent");
            WaitFor(k, () => TutorialSpotlight.CurrentStepId == "pixelate.cancel", 5000, "pixelate.cancel after starting a run");
            Console.WriteLine("  -> pixelate.cancel");
            Snap(k, Dialog(), outDir, "pixelate.cancel");
            if (Running()) ShotKit.Call(Dialog(), "OnOptimizeClicked");
            WaitFor(k, () => TutorialSpotlight.CurrentStepId == "pixelate.preset", 30000, "pixelate.preset after cancelling");
        }, waitMs: 60000);
        // 설정 칸을 펴고 프리셋 목록을 열어 '기본'을 고르면(목록이 닫히면) 저절로 다음으로 — 목록을 열기 전에는 '다음'이 없다.
        Expect(k, m, outDir, "pixelate.preset", () =>
        {
            if (NextShown(Dialog())) throw new InvalidOperationException("pixelate.preset: Next shown on a required step");
            ShotKit.Call(Dialog(), "SetSettingsExpanded", true, false);
            k.Settle(300);
            var name = ShotKit.Get<string?>(Dialog(), "TutorialDefaultPresetName") ?? throw new InvalidOperationException("no default preset");
            var box = ShotKit.Get<ComboBox>(Dialog(), "_preset");
            box.IsDropDownOpen = true;
            k.Settle(400);
            TutorialSpotlight.Tick();
            box.SelectedIndex = box.Items.IndexOf(name);
            box.IsDropDownOpen = false;
        });
        // 결과 크기 '자동'을 끄고 가로 값을 바꾼다(실제로는 가로 칸 우클릭 목록): 64가 아닌 값(48)에서는 넘어가지 않고 64에서만 넘어가는지.
        Expect(k, m, outDir, "pixelate.quick", () =>
        {
            if (NextShown(Dialog())) throw new InvalidOperationException("pixelate.quick: Next shown on a required step");
            ShotKit.Get<CheckBox>(Dialog(), "_quickAuto").IsChecked = false;
            var width = ShotKit.Get<NumericUpDown>(ShotKit.Get<object>(Dialog(), "_quickSize"), "WidthBox");
            width.Value = 48;
            k.Settle(300);
            TutorialSpotlight.Tick();
            if (TutorialSpotlight.CurrentStepId != "pixelate.quick") throw new InvalidOperationException("pixelate.quick: moved on with a width other than 64");
            width.Value = 64;
        });
        // 재생(정리하기): 끝나야 넘어간다.
        Expect(k, m, outDir, "pixelate.run", () => ShotKit.Call(Dialog(), "RunCurrent"), waitMs: 60000);
        // 결과가 들어간 후보 칸을 한 번 누른다(실제 누르기 — 칸의 누르기 처리가 고른 횟수를 셈).
        Expect(k, m, outDir, "pixelate.pick", () =>
        {
            if (NextShown(Dialog())) throw new InvalidOperationException("pixelate.pick: Next shown on a required step");
            // 재생을 누르면 바로 이 단계로 오므로 정리가 끝나기를 먼저 기다린다.
            WaitFor(k, () => !Running(), 60000, "pixelate.pick: cleanup finishing");
            k.Settle(300);
            var found = ShotKit.Get<object?>(Dialog(), "TutorialSelectedTile") ?? throw new InvalidOperationException("pixelate.pick: no selected candidate tile");
            var tile = (Control)found.GetType().GetField("Item1")!.GetValue(found)!;
            Console.WriteLine($"  pick tile: {found.GetType().GetField("Item2")!.GetValue(found)}");
            k.Click(tile);
        });
        Expect(k, m, outDir, "pixelate.zoom", () => ShotKit.Call(Dialog(), "OpenZoom"));
        // '다음'이 있는지 → 색 빼기(실제로는 색 칸 우클릭) → 글이 '이제 더해 보세요'로 → + 칸을 누르면(스포이드) 원본 그림을 비추고 말풍선이 숨는지,
        // 스포이드를 끄면 다시 보이는지 본 뒤 원본 칸을 누른 것처럼 고정 색을 더한다 → 둘 다 해도 머무는지 보고 '다음'.
        Expect(k, m, outDir, "pixelate.colors", () =>
        {
            var session = typeof(TutorialSpotlight).GetField("_session", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
            var bubble = ShotKit.Get<Border>(session, "_bubble");
            bool Says(string text) => ShotKit.All<TextBlock>(OverlayLayer.GetOverlayLayer(Dialog())!).Any(t => t.Tag as string == text);
            if (!NextShown(Dialog())) throw new InvalidOperationException("pixelate.colors: no Next button (the step should be skippable)");
            var result = ShotKit.Get<object>(ShotKit.Get<object>(Dialog(), "_selected"), "Result");
            var palette = ShotKit.Get<IReadOnlyList<Chickxel.Core.Model.Color32>>(result, "Palette");
            ShotKit.Call(Dialog(), "ToggleColor", palette[^1]);
            WaitFor(k, () => Says(UiStrings.Tutorial_Px_ColorsPin), 3000, "pixelate.colors: 'now add a color' after excluding");
            if (TutorialSpotlight.CurrentStepId != "pixelate.colors") throw new InvalidOperationException("pixelate.colors: moved on after only excluding");
            var before = HoleOf(Dialog());
            ShotKit.Call(Dialog(), "SetPicking", true);
            WaitFor(k, () => HoleOf(Dialog()) != before, 3000, "pixelate.colors: source spotlighted while picking");
            k.Settle(300);
            if (bubble.IsVisible) throw new InvalidOperationException("pixelate.colors: bubble still covers the source while picking");
            Console.WriteLine($"  picking: hole={HoleOf(Dialog())}, bubble hidden");
            Snap(k, Dialog(), outDir, "pixelate.colors-source");
            ShotKit.Call(Dialog(), "SetPicking", false);
            WaitFor(k, () => bubble.IsVisible, 3000, "pixelate.colors: bubble back after picking");
            ShotKit.Set(Dialog(), "_pinned", new[] { "#FF0000" });
            ShotKit.Call(Dialog(), "ApplyPaletteEdits");
            // 둘 다 해도 저절로 넘어가지 않고(마음껏 해 보게) '다음'으로만.
            WaitFor(k, () => Says(UiStrings.Tutorial_Px_ColorsBoth), 3000, "pixelate.colors: 'tried both' text");
            if (TutorialSpotlight.CurrentStepId != "pixelate.colors") throw new InvalidOperationException("pixelate.colors: moved on by itself");
            k.Settle(400);
            ClickBubble(k, Dialog(), UiStrings.Tutorial_Next);
        });
        // 적용 단추를 눌러(실제 누르기) 결과가 캔버스에 들어가고 창이 닫히면 마지막 단계(캔버스)로 — '다음'으로는 넘어가지 않는다.
        Expect(k, m, outDir, "pixelate.apply", () =>
        {
            if (ShotKit.Get<bool>(Dialog(), "TutorialZoomOpen")) throw new InvalidOperationException("pixelate.apply: zoom still covers the dialog");
            if (NextShown(Dialog())) throw new InvalidOperationException("pixelate.apply: Next shown on a required step");
            k.Click(ShotKit.Get<Control>(Dialog(), "OkButton"));
        });
        Expect(k, m, outDir, "pixelate.done", () => ClickBubble(k, m, UiStrings.Tutorial_Finish));
        Ended(k, "pixelate");
        if (!App.Settings.TutorialsDone.Contains(nameof(TutorialKind.Pixelate))) throw new InvalidOperationException("pixelate: finishing on the canvas did not count as done");
        k.Windows.OfType<PixelateDialog>().LastOrDefault()?.Close();
        k.Settle(300);
        // 두 번째 실행: 메뉴로 다시 연(닫으면 숨기만 하는) 픽셀로 정리 창에 예시 그림이 들어가고 차례대로 가며,
        // 도중에 창을 닫으면 튜토리얼이 끝나고 튜토리얼 창이 다시 뜨는지.
        Start(k, m, TutorialKind.Pixelate);
        Expect(k, m, outDir, "pixelate.open", () => k.Command("AI/AI 그림 픽셀로 정리…"), snap: false);
        Expect(k, m, outDir, "pixelate.source", () => ClickBubble(k, Dialog(), UiStrings.Tutorial_Next), snap: false);
        Expect(k, m, outDir, "pixelate.rerun", () => Dialog().Close(), snap: false);
        WaitFor(k, () => !TutorialSpotlight.IsRunning && TutorialWindow.Current is not null, 5000, "tutorial window after closing the pixelate window");
        Ended(k, "pixelate (closed)");
        k.Settle(300);

        // ── AI로 그리기: 로그인은 이 컴퓨터 상태에 달려 대상이 뜨는지만 보고 건너뛰기로 끝낸다 ──
        // 첫 사용 상태 점검 창(모달)을 이미 본 것으로 해 채팅 창이 바로 뜨게.
        var probe = typeof(MainForm).Assembly.GetType("Chickxel.App.Ai.AiStatusProbe")!;
        App.Settings.AiStatusDismissedFingerprint = (string)probe.GetMethod("Fingerprint", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.Invoke(null, [App.Settings])!;
        Start(k, m, TutorialKind.Ai);
        DrawTab(k, m, outDir);
        Expect(k, m, outDir, "ai.open", () => k.Click(ShotKit.Get<Control>(m, "_tbChat")));
        var chat = WaitFor(k, () => k.Windows.OfType<Chickxel.App.Ai.ChatWindow>().FirstOrDefault(), 10000, "AI chat window")!;
        // 이 컴퓨터에 이미 로그인돼 있으면 로그인 단계는 연결을 확인하는 대로 저절로 넘어간다 — 그 확인을 잠깐 기다린 뒤에도 남아 있을 때만 '다음'.
        for (int i = 0; i < 20 && TutorialSpotlight.CurrentStepId == "ai.login"; i++)
        {
            TutorialSpotlight.Tick();
            k.Settle(100);
        }
        if (TutorialSpotlight.CurrentStepId == "ai.login")
            Expect(k, m, outDir, "ai.login", () => ClickBubble(k, chat, UiStrings.Tutorial_Next));
        Expect(k, m, outDir, "ai.settings", () => ClickBubble(k, chat, UiStrings.Tutorial_Next));
        Expect(k, m, outDir, "ai.input", () => ClickBubble(k, chat, UiStrings.Tutorial_Next));
        // 레이어 잠금(메인 창 타임라인의 자물쇠): 채팅 창이 가리지 않게 이 단계 동안 숨고, 다음 단계에서 다시 뜬다.
        Expect(k, m, outDir, "ai.lock", () =>
        {
            if (chat.IsVisible) throw new InvalidOperationException("ai.lock: chat window still covers the timeline");
            ClickBubble(k, m, UiStrings.Tutorial_Next);
        });
        Expect(k, m, outDir, "ai.external", () =>
        {
            if (!chat.IsVisible) throw new InvalidOperationException("ai.external: chat window not shown again");
            ClickBubble(k, m, UiStrings.Tutorial_Finish);
        });
        Ended(k, "ai");
        chat.Close();
        k.Settle(300);

        // ── 효과 만들기: AI로 그리기 · 효과 쓰기를 마쳐 열렸다 ──
        Start(k, m, TutorialKind.EffectMaker);
        // 효과 목록의 단추는 앱 MainWindow로 열어(점검 앱에는 없음) 메뉴와 같은 길로 연다.
        Expect(k, m, outDir, "maker.open", () => EffectMakerWindow.Open(m, ScreenDemo.Ctx(m), docked: false));
        Window Maker() => k.Windows.First(w => w.GetType().Name == "EffectMakerWindow");
        Expect(k, m, outDir, "maker.ai", () => ClickBubble(k, Maker(), UiStrings.Tutorial_Next), waitMs: 20000);
        Expect(k, m, outDir, "maker.code", () => ClickBubble(k, Maker(), UiStrings.Tutorial_Next));
        Expect(k, m, outDir, "maker.preview", () => ClickBubble(k, Maker(), UiStrings.Tutorial_Next));
        Expect(k, m, outDir, "maker.use", () => ClickBubble(k, Maker(), UiStrings.Tutorial_Finish));
        Ended(k, "maker");
        Maker().Close();
        // 마친 튜토리얼은 카드에 "완료"(끝까지 마치면 튜토리얼 창이 다시 뜸).
        var after = WaitFor(k, () => TutorialWindow.Current, 5000, "tutorial window after finishing")!;
        k.Settle(600);
        Snap(k, after, outDir, "window-done");
        Console.WriteLine("done: " + string.Join(", ", App.Settings.TutorialsDone));
        after.Close();
        Console.WriteLine("tutorial check pictures -> " + outDir);
    }

    [Shot("tutorial-check-pixelmodel")]
    public static void CheckPixelModel(ShotKit k)
    {
        ShotKit.UseLanguage(UiLanguage.Korean);
        var outDir = Path.Combine(Path.GetDirectoryName(k.WorkDir)!, "tutorial-check-pixelmodel");
        Directory.CreateDirectory(outDir);
        var m = ScreenDemo.Open(k, width: 1600, height: 900);
        ScreenDemo.Build(k, m, group: false);
        var original = ScreenDemo.Project(m);
        var originalDrawing = original.Flatten(0);
        TutorialWindow.Open(m, App.Settings);
        k.Settle(500);
        var welcome = TutorialWindow.Current!;
        var card = ShotKit.All<Border>(welcome).Single(b => b.Tag is TutorialKind.PixelModel);
        if (!ShotKit.All<AnimatedImage>(card).Any(a => a.IsEffectivelyVisible && a.Bounds.Width > 0))
            throw new InvalidOperationException("pixelmodel: featured card animation missing");
        Snap(k, welcome, outDir, "window");
        k.Click(ShotKit.All<Button>(card).Single());

        const string menu = "3D/픽셀로 3D 만들기…";
        Exception? importError = null;
        Expect(k, m, outDir, "pixelmodel.open", () => k.Dialog(() => k.Command(menu), w =>
        {
            var dlg = (PixelModelDialog)w;
            Point At(int x, int y) => PixelModelShots.Cells(w, x, y, 1, 1).Center;
            var shapes = ShotKit.Get<ListBox>(w, "_shapeFootList");
            var views = ShotKit.Get<ListBox>(w, "_list");
            PixelModelPrimitive? cut = null;
            Expect(k, m, outDir, "pixelmodel.circle", () =>
            {
                if (NextShown(w) || dlg.Model.Front.GetOpaqueBounds().Width != 0)
                    throw new InvalidOperationException("pixelmodel.circle: existing drawing or ungated step");
                k.Drag(w, At(3, 4), At(11, 12), mods: RawInputModifiers.Shift);
            }, auto: true);
            Expect(k, m, outDir, "pixelmodel.depth", () =>
            {
                var depth = ShotKit.Get<NumericUpDown>(w, "_depth");
                depth.Value = 12;
            });
            Expect(k, m, outDir, "pixelmodel.sphere", () =>
            {
                k.Click(ShotKit.Get<ToggleButton>(w, "_shapeTool"));
                k.Drag(w, At(14, 10), At(21, 17), mods: RawInputModifiers.Shift);
                if (dlg.Model.Primitives.Single().Kind != PixelModelPrimitiveKind.Sphere ||
                    !ShotKit.All<ToolSlotButton>(w).Any(b => b.Current == ToolKind.Pencil && b.IsChecked == true))
                    throw new InvalidOperationException("pixelmodel.sphere: expected a sphere and pencil tool");
            }, auto: true);
            Expect(k, m, outDir, "pixelmodel.move", () =>
            {
                var overlay = OverlayLayer.GetOverlayLayer(w)!;
                if (!ShotKit.All<AnimatedImage>(overlay).Any(a => a.IsEffectivelyVisible && a.Bounds.Width > 0))
                    throw new InvalidOperationException("pixelmodel.move: tutorial animation not shown");
                var row = (ListBoxItem)shapes.Items[1]!;
                k.Click(ShotKit.All<ToggleButton>(row).Single());
                TutorialSpotlight.Tick();
                Snap(k, w, outDir, "pixelmodel.moving");
                k.Drag(w, At(18, 14), At(18, 17));
            });
            Expect(k, m, outDir, "pixelmodel.position", () =>
            {
                var panel = ShotKit.Bounds(ShotKit.Get<Control>(w, "_shapePlace"), w);
                var centerX = ShotKit.Get<NumericUpDown>(w, "_shapeX");
                if (HoleOf(w) is not { } hole || !hole.Contains(ShotKit.Center(centerX, w))
                    || Math.Abs(hole.Center.X - panel.Center.X) > 1 || Math.Abs(hole.Center.Y - panel.Center.Y) > 1)
                    throw new InvalidOperationException($"pixelmodel.position: position and size panel is not highlighted (hole {HoleOf(w)}, panel {panel})");
                var xBefore = dlg.Model.Primitives.Single().X;
                k.Click(ShotKit.All<TextBox>(centerX).Single());
                k.Key(w, Key.Up);
                if (dlg.Model.Primitives.Single().X != xBefore + 1)
                    throw new InvalidOperationException("pixelmodel.position: changing center X did not move the sphere");
            });
            Expect(k, m, outDir, "pixelmodel.face", () =>
            {
                int right = dlg.Model.Faces.ToList().FindIndex(f => f.Side == PixelModelSide.Right && f.Layer == 0) + 1;
                if (right == 0) throw new InvalidOperationException("pixelmodel.face: right view unavailable");
                k.Click((ListBoxItem)views.Items[right]!);
                k.Click(ShotKit.All<ToolSlotButton>(w).Single(b => b.Current == ToolKind.Eraser));
                var sphere = dlg.Model.Primitives.Single();
                k.Click(w, At(sphere.Z + sphere.Thickness / 2, sphere.Y + sphere.Height / 2));
                cut = dlg.Model.Primitives.Single();
                if (cut.HorizontalHoles is null) throw new InvalidOperationException("pixelmodel.face: side erasure did not cut the sphere");
            });
            Expect(k, m, outDir, "pixelmodel.drawing", () =>
            {
                k.Click((ListBoxItem)shapes.Items[0]!);
                k.Click((ListBoxItem)views.Items[0]!);
                k.Click(w, At(2, 15));
                k.Click(w, At(6, 12), mods: RawInputModifiers.Shift);
                if (dlg.Model.FrontGuides.Count != 1)
                    throw new InvalidOperationException("pixelmodel.drawing: pencil Shift-click did not create a straight line");

                k.Click(ShotKit.All<ToolSlotButton>(w).Single(b => b.Current == ToolKind.Shape));
                var line = ShotKit.All<Button>(ShotKit.Get<Control>(w, "_toolOptions"))
                    .Single(b => b.IsEffectivelyVisible && ToolTip.GetTip(b) as string == UiStrings.Shape_Line);
                k.Click(line);
                k.Drag(w, At(9, 12), At(13, 15));
                if (dlg.Model.FrontGuides.Count != 2)
                    throw new InvalidOperationException("pixelmodel.drawing: the line tool did not create a straight line");
                if (dlg.Model.Primitives.Single() != cut)
                    throw new InvalidOperationException("pixelmodel.drawing: regular drawing modified the sphere");
            });
            Expect(k, m, outDir, "pixelmodel.look", () =>
            {
                var smooth = ShotKit.Get<ToggleButton>(w, "_smoothView");
                if (HoleOf(w) is not { } hole || !hole.Contains(ShotKit.Center(smooth, w)))
                    throw new InvalidOperationException($"pixelmodel.look: 3D original toggle is not highlighted (hole {HoleOf(w)})");
                k.Click(smooth);
                if (smooth.IsChecked != true) throw new InvalidOperationException("pixelmodel.look: 3D original did not turn on");
                k.Click(smooth);
            });
            if (TutorialSpotlight.CurrentStepId != "pixelmodel.render") throw new InvalidOperationException("pixelmodel.render: step not reached");
            Snap(k, w, outDir, "pixelmodel.render");
            // 누른 뒤 명령이 가져오기 창을 연다 — 뜰 때까지 기다린다(컴퓨터가 바쁘면 누르기 전에 타이머가 먼저 돈다, 10초 넘으면 실패).
            var waited = System.Diagnostics.Stopwatch.StartNew();
            void Import()
            {
                var import = k.Windows.OfType<ModelImportDialog>().SingleOrDefault(w => w.IsVisible);
                if (import is null && waited.Elapsed < TimeSpan.FromSeconds(10))
                {
                    ShotKit.Later(100, Import);
                    return;
                }
                try
                {
                    if (import is null) throw new InvalidOperationException("pixelmodel.import: import dialog missing");
                    Expect(k, m, outDir, "pixelmodel.import", () => k.Click(ShotKit.Get<Control>(import, "OkButton"), settleMs: 0), auto: true);
                }
                catch (Exception e)
                {
                    importError = e;
                    if (import is { IsVisible: true }) import.Close();
                }
            }
            ShotKit.Later(150, Import);
            k.Click(ShotKit.Get<Control>(w, "OkButton"), settleMs: 0);
        }), auto: true);
        if (importError is not null) throw new InvalidOperationException("pixelmodel: failed to import", importError);
        Expect(k, m, outDir, "pixelmodel.done", () =>
        {
            var output = ScreenDemo.Project(m);
            if (ReferenceEquals(output, original) || output.Flatten(0).GetOpaqueBounds().Width == 0 || !original.Flatten(0).ContentEquals(originalDrawing))
                throw new InvalidOperationException("pixelmodel.done: missing output or original drawing changed");
        });
        Ended(k, "pixelmodel");
        if (!App.Settings.TutorialsDone.Contains(nameof(TutorialKind.PixelModel)))
            throw new InvalidOperationException("pixelmodel: missing completion mark");
        Console.WriteLine("pixelmodel tutorial pictures -> " + outDir);
    }

    /// <summary>그리기 화면 튜토리얼의 첫 단계: 위 막대의 '그리기' 탭을 누르면 저절로 다음으로.</summary>
    private static void DrawTab(ShotKit k, MainForm m, string outDir)
    {
        var ws = typeof(MainForm).GetNestedType("Workspace", System.Reflection.BindingFlags.NonPublic)!;
        var tab = (Control)ShotKit.Call(m, "WorkspaceTabOf", Enum.Parse(ws, "Draw"))!;
        Expect(k, m, outDir, "workspace.draw", () => k.Click(tab), auto: true);
    }

    private static void Start(ShotKit k, MainForm m, TutorialKind kind)
    {
        ShotKit.Call(m, "StartTutorial", kind);
        k.Settle(500);
    }

    /// <summary>
    /// 단계 <paramref name="id"/>에 왔는지 확인하고(대상이 보일 때까지 기다림), 그 창 그림을 저장한 뒤(<paramref name="snap"/>) <paramref name="act"/>로 할 일을 하고,
    /// 다른 단계로 가거나 끝날 때까지 기다린다. 해 본 뒤 '다음'이 켜지는 단계(저절로 넘어가지 않음)는 켜지면 '다음'(마지막이면 '끝내기')을 누른다.
    /// </summary>
    /// <param name="auto">저절로 넘어가는 단계(<c>AutoAdvance</c>): act 뒤 '다음'을 누르지 않고 넘어가기만 기다린다(안 넘어가면 실패).</param>
    private static void Expect(ShotKit k, MainForm m, string outDir, string id, Action act, int waitMs = 15000, bool snap = true, bool auto = false)
    {
        WaitFor(k, () => TutorialSpotlight.CurrentStepId == id, 20000, $"step {id} (now {TutorialSpotlight.CurrentStepId ?? "ended"})");
        // 대상(덮개가 붙은 창)이 뜰 때까지: 덮개가 메인 창이 아닌 창에 붙거나, 메인 창에서 뚫린 칸이 생기면.
        var top = WaitFor(k, () => OverlayHost(k), 20000, $"overlay for {id}")!;
        k.Settle(300);
        var hole = HoleOf(top);
        Console.WriteLine($"{id}: {top.GetType().Name} hole={hole?.ToString() ?? "none"}");
        if (hole is null) throw new InvalidOperationException($"step {id}: target not visible");
        // 말풍선이 다른 창에 있으면 메인 창은 통째로 어둡게 덮여 있다.
        if (!ReferenceEquals(top, m) && !Dimmed(m)) throw new InvalidOperationException($"step {id}: main window not dimmed");
        if (snap) Snap(k, top, outDir, id);
        act();
        if (auto)
        {
            WaitFor(k, () => TutorialSpotlight.CurrentStepId != id, waitMs, $"auto-advancing from {id}");
            return;
        }
        // act가 '다음'을 이미 눌렀으면 넘어가기를 먼저 마치게(두 번 누르지 않게) 잠깐 기다린다.
        k.Settle(300);
        WaitFor(k, () => TutorialSpotlight.CurrentStepId != id || BubbleHost(k) is { } host && NextShown(host), waitMs, $"leaving {id} (or Next turning on)");
        // 말풍선이 막 옮겨 가는 중(대상 칸 크기가 바뀐 직후 등)이면 누른 자리가 빗나갈 수 있어 몇 번 다시 누른다.
        for (int attempt = 0; attempt < 4 && TutorialSpotlight.CurrentStepId == id && BubbleHost(k) is { } at; attempt++)
        {
            k.Settle(300);
            var layer = OverlayLayer.GetOverlayLayer(at)!;
            var button = ShotKit.All<Button>(layer).FirstOrDefault(b => b.IsEffectivelyVisible && b.IsEnabled && b.Content as string is { } t && (t == UiStrings.Tutorial_Next || t == UiStrings.Tutorial_Finish));
            if (button is null) break;
            k.Click(button);
            k.Settle(300);
        }
        WaitFor(k, () => TutorialSpotlight.CurrentStepId != id, waitMs, $"leaving {id}");
    }

    /// <summary>말풍선이 있는 창(덮개 층에 '다음'·'끝내기' 단추가 있는 창), 없으면 null.</summary>
    private static TopLevel? BubbleHost(ShotKit k)
        => k.Windows.FirstOrDefault(w => OverlayLayer.GetOverlayLayer(w) is { } layer
            && ShotKit.All<Button>(layer).Any(b => b.IsEffectivelyVisible && b.Content as string is { } t && (t == UiStrings.Tutorial_Next || t == UiStrings.Tutorial_Finish)));

    /// <summary>창이 통째로 어둡게 덮였는지(뚫린 칸 없는 덮개 판).</summary>
    private static bool Dimmed(TopLevel top)
        => OverlayLayer.GetOverlayLayer(top) is { } layer && layer.GetVisualDescendants().Any(v => v.GetType().Name == "Shade"
            && v.GetType().GetField("_dim", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(v) is true);

    /// <summary>튜토리얼이 끝났는지 확인하고, 끝까지 마쳐 다시 뜬 튜토리얼 창은 닫는다(다음 튜토리얼 그림을 가리지 않게).</summary>
    private static void Ended(ShotKit k, string name)
    {
        WaitFor(k, () => !TutorialSpotlight.IsRunning, 5000, $"{name} tutorial end");
        k.Settle(300);
        if (name != "maker") TutorialWindow.Current?.Close();
    }

    private static T? WaitFor<T>(ShotKit k, Func<T?> probe, int timeoutMs, string what)
    {
        var until = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (true)
        {
            TutorialSpotlight.Tick();
            var v = probe();
            if (v is bool b ? b : v is not null) return v;
            if (DateTime.UtcNow > until) throw new InvalidOperationException("timed out waiting for " + what);
            k.Settle(100);
        }
    }

    private static bool WaitFor(ShotKit k, Func<bool> probe, int timeoutMs, string what) => WaitFor<bool>(k, probe, timeoutMs, what);

    /// <summary>덮개가 붙은 창(없으면 null).</summary>
    private static TopLevel? OverlayHost(ShotKit k)
    {
        foreach (var w in k.Windows)
            if (OverlayLayer.GetOverlayLayer(w) is { } layer && layer.Children.Count > 0 && HoleOf(w) is not null) return w;
        return null;
    }

    /// <summary>창 덮개 판의 뚫린 칸(덮개 좌표), 없으면 null.</summary>
    private static Rect? HoleOf(TopLevel top)
    {
        if (OverlayLayer.GetOverlayLayer(top) is not { } layer) return null;
        foreach (var shade in layer.GetVisualDescendants().Where(v => v.GetType().Name == "Shade"))
            if (shade.GetType().GetField("_hole", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(shade) is Rect r) return r;
        return null;
    }

    /// <summary>말풍선의 '다음' 단추가 보이는지.</summary>
    private static bool NextShown(TopLevel top)
        => OverlayLayer.GetOverlayLayer(top) is { } layer && ShotKit.All<Button>(layer).Any(b => b.IsEffectivelyVisible && b.IsEnabled
            && b.Content as string is { } t && (t == UiStrings.Tutorial_Next || t == UiStrings.Tutorial_Finish));

    /// <summary>말풍선의 글자가 <paramref name="text"/>인 단추를 누른다.</summary>
    private static void ClickBubble(ShotKit k, TopLevel top, string text)
    {
        var layer = OverlayLayer.GetOverlayLayer(top) ?? throw new InvalidOperationException("no overlay");
        var button = ShotKit.All<Button>(layer).First(b => b.IsEffectivelyVisible && b.Content as string == text);
        k.Click(button);
    }

    private static void Snap(ShotKit k, TopLevel top, string outDir, string name)
    {
        using var image = k.Capture(top);
        image.Save(Path.Combine(outDir, name + ".png"));
    }
}
