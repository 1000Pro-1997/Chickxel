using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using Chickxel.App;
using Chickxel.App.Localization;
using Chickxel.Core.Animation;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace GuideShots;

/// <summary>
/// 애니메이션 장(animation*): 본 창의 '애니메이션' 작업 화면 탭. 예시는 부위·스킨 장의 늑대귀 모험가 문서(Character > Legs·Body·Head, Gear > Weapon)를
/// 레이어 그대로 넣고, Character가 옆으로 깡충 옮겨 가고 Head가 까딱이고 Weapon이 휘두르는 키를 둔 장면.
/// </summary>
internal static class AnimationShots
{
    private static readonly System.Reflection.Assembly AppAssembly = typeof(MainForm).Assembly;

    private static object EnumValue(string type, string name) => Enum.Parse(AppAssembly.GetType(type, throwOnError: true)!, name);

    private static object Workspace => EnumValue("Chickxel.App.MainForm+Workspace", "Animation");

    /// <summary>
    /// 예시 문서를 열고 애니메이션 탭을 연 뒤 그 문서를 레이어 그대로 넣고 키를 둔다. 고른 오브젝트 = <paramref name="select"/>, 프레임 = <paramref name="frame"/>.
    /// <paramref name="files"/> = 왼쪽 가져오기 칸을 펼칠지(끄면 가운데 칸이 넓어져 재생 줄이 한 줄에 들어감).
    /// <paramref name="preview"/> = 인스펙터 위 미리보기 칸을 펼칠지(끄면 제목 줄만 남아 인스펙터가 길어짐).
    /// </summary>
    internal static (MainForm Main, Window Ed, AnimScene Scene) Open(ShotKit k, string? select = "Weapon", int frame = 10, Action? settings = null, int height = 900, bool files = true, int timeline = 0, bool preview = true)
    {
        var path = PartsSample.Build(k);
        App.Settings.FilesVisible = true;
        App.Settings.AnimFilesVisible = files;
        App.Settings.AnimEffectsVisible = false;
        App.Settings.AnimPreviewInStage = false;
        App.Settings.AnimPreviewFolded = !preview;
        settings?.Invoke();
        var main = k.Main(path, k.WorkDir, 1600, height);
        ShotKit.Call(main, "OpenWorkspace", Workspace);
        k.Settle(500);
        var ed = (Window)ShotKit.Call(main, "WorkspaceTool", Workspace)!;
        ShotKit.Call(ed, "AddFiles", (IReadOnlyList<string>)new List<string> { path }, null);
        k.Settle(300);
        var scene = ShotKit.Get<AnimScene>(ed, "Scene");
        Keys(scene);
        ShotKit.Call(ed, "RefreshAll");
        ShotKit.Call(ed, "Select", select is null ? null : Obj(scene, select));
        ShotKit.Call(ed, "SetFrame", frame);
        ShotKit.Call(Stage(ed), "Fit");
        // 재생 줄·타임라인 높이(타임라인 그림에서 줄이 다 보이게)
        if (timeline > 0) ShotKit.Get<RowDefinition>(ed, "_centerRow").Height = new GridLength(timeline);
        k.Settle(400);
        return (main, ed, scene);
    }

    internal static AnimObject Obj(AnimScene scene, string name) => scene.Objects.First(o => o.Name == name);

    /// <summary>
    /// 키: Character가 오른쪽으로 깡충(X 천천히 시작·멈춤, Y 위로 갔다 내려옴), Head 까딱, Weapon 휘두르기(지나쳤다 돌아옴).
    /// 이 키는 'attack' 애니메이션이고, 키 없는 'walk' 애니메이션이 하나 더 있다(파일 하나에 애니메이션 여럿).
    /// </summary>
    internal static void Keys(AnimScene scene)
    {
        void Key(string name, AnimProperty p, AnimEase ease, params (int Frame, float Delta)[] keys)
        {
            var o = Obj(scene, name);
            float baseValue = o.BaseValue(p);
            foreach (var (f, d) in keys) o.Set(p, baseValue + d, f);
            var track = o.Tracks[p];
            foreach (var key in track.Keys.ToList()) track.Set(key with { Ease = ease });
        }
        scene.Fps = 12;
        // 파일 하나에 애니메이션 여럿: 이 키는 'attack', 키 없는 'walk'가 하나 더
        scene.Action.Name = "attack";
        scene.AddAction("walk");
        Key("Character", AnimProperty.PositionX, AnimEase.EaseInOut, (0, -24), (24, 24));
        Key("Character", AnimProperty.PositionY, AnimEase.EaseOut, (0, 0), (12, -10), (24, 0));
        Obj(scene, "Character").Tracks[AnimProperty.PositionY].Set(new AnimKey(12, Obj(scene, "Character").Tracks[AnimProperty.PositionY].At(12)!.Value.Value, AnimEase.EaseIn));
        Key("Head", AnimProperty.RotationZ, AnimEase.EaseInOut, (0, 0), (12, -8), (24, 0));
        Key("Weapon", AnimProperty.RotationZ, AnimEase.BackOut, (0, 0), (8, 40), (16, -50), (24, 0));
    }

    internal static Control Stage(Window ed) => ShotKit.Get<Control>(ed, "_stage");
    internal static Control Timeline(Window ed) => ShotKit.Get<Control>(ed, "_timeline");
    internal static Control Hierarchy(Window ed) => ShotKit.Get<Control>(ed, "_hierarchy");

    /// <summary>창 좌표 사각형 여럿을 모두 담는 사각형.</summary>
    internal static Rect Union(Visual top, params Control[] controls)
        => controls.Select(c => ShotKit.Bounds(c, top)).Aggregate((a, b) => a.Union(b));

    /// <summary><paramref name="root"/> 안에서 글자가 <paramref name="text"/>인 단추(보이는 것).</summary>
    internal static Control ButtonWithText(Visual root, string text)
        => ShotKit.All<TextBlock>(root).First(t => t.Text == text && t.IsEffectivelyVisible)
            .GetVisualAncestors().OfType<Button>().First();

    /// <summary>애니메이션 화면 전체의 뿌리(단추 줄까지 — 본 창 탭 안에 넣은 내용).</summary>
    internal static Control Root(Window ed) => (Control)ShotKit.Get<Control>(ed, "_shell").Parent!;

    /// <summary>계층 목록 <paramref name="o"/> 줄의 창 좌표(줄 차례 = 장면 나무 차례 — 모두 펼친 상태).</summary>
    private static Rect HierarchyRow(Window ed, MainForm main, AnimScene scene, AnimObject o)
    {
        int row = scene.Tree().FindIndex(t => t.Object == o);
        var b = ShotKit.Bounds(Hierarchy(ed), main);
        return new Rect(b.X, b.Y + row * 22, b.Width, 22);
    }

    private static int Depth(AnimScene scene, AnimObject o) => scene.Tree().First(t => t.Object == o).Depth;

    // ───────────── 화면 구성 ─────────────

    /// <summary>
    /// 애니메이션 탭 전체: ① 탭 ② 가져오기 칸 ③ 오브젝트 계층 ④ 무대 도구 막대 ⑤ 옵션 막대(본 창 위 막대) ⑥ 장면 ⑦ 재생 줄 ⑧ 타임라인 ⑨ 인스펙터
    /// ⑩ 파일 단추 ⑪ 파일·효과 칸 단추 ⑫ 애니메이션 파일 탭 ⑬ 미리보기 칸 ⑭ 탭 줄 나눔 단추.
    /// </summary>
    [Shot("animation-screen")]
    public static void Screen(ShotKit k)
    {
        var (main, ed, _) = Open(k);
        var stage = Stage(ed);
        var stageHost = stage.GetVisualAncestors().OfType<DockPanel>().First();
        var bottom = ShotKit.Get<DockPanel>(ed, "_bottom");
        var importPane = ShotKit.Get<Control>(ed, "_importPane");
        var hierarchyPane = Hierarchy(ed).GetVisualAncestors().OfType<DockPanel>().First();
        var inspector = ShotKit.Get<Control>(ed, "_objectPanel").GetVisualAncestors().OfType<ScrollViewer>().First();
        var newButton = ButtonWithText(Root(ed), UiStrings.Anim_New);
        var saveAs = ButtonWithText(Root(ed), UiStrings.Anim_SaveAs);
        k.Save(main, "animation-screen", marks:
        [
            (Control)ShotKit.Call(main, "WorkspaceTabOf", Workspace)!,
            ShotKit.Bounds(importPane, main).Deflate(2),
            ShotKit.Bounds(hierarchyPane, main).Deflate(2),
            ShotKit.Bounds(stageHost.Children[0], main).Deflate(1),
            ShotKit.Get<Control>(ed, "_snapRow"),
            ShotKit.Bounds(stage, main).Deflate(4),
            bottom.Children[0],
            Timeline(ed),
            ShotKit.Bounds(inspector, main).Deflate(2),
            Union(main, newButton, saveAs).Inflate(3),
            Union(main, ShotKit.Get<Control>(ed, "_filesButton"), ShotKit.Get<Control>(ed, "_effectsButton")).Inflate(1),
            ShotKit.Get<Control>(ed, "_tabStrip"),
            ShotKit.Bounds(ShotKit.Get<Control>(ed, "_preview"), main).Deflate(2),
            ShotKit.Get<Control>(ShotKit.Get<Control>(ed, "_tabStrip"), "_splitButton"),
        ]);
    }

    // ───────────── 그림 넣기 ─────────────

    /// <summary>
    /// 가져오기 칸(열린 문서 탭)과 계층 위 '그림 넣기' 메뉴: ① 머리 탭 넷(파일 · 애니메이션 · 열린 문서 · 최근 사용 — 탭이 작아 한 번호로 묶고 글은 표로) ② 넣기 ③ 새로 고침 ④ 그림 넣기.
    /// </summary>
    [Shot("animation-add")]
    public static void Add(ShotKit k)
    {
        var (main, ed, _) = Open(k, height: 600);
        var importPane = (DockPanel)ShotKit.Get<Control>(ed, "_importPane");
        // 머리 탭(그림만): 파일 · 애니메이션 · 열린 문서 · 최근 사용
        var kinds = ShotKit.All<Chickxel.App.TabStrip>(importPane).First();
        kinds.SelectedIndex = 2;
        var docList = ShotKit.Get<ListBox>(ed, "_docList");
        docList.SelectedIndex = 0;
        k.Settle(200);
        var addDoc = ButtonWithText(importPane, UiStrings.Anim_AddSelected);
        var refresh = addDoc.Parent is DockPanel tools ? tools.Children.OfType<Button>().First(b => b != addDoc) : addDoc;
        var add = ButtonWithText(Root(ed), UiStrings.Anim_Add);
        k.Click(add);
        k.Settle(300);
        var hierarchyPane = Hierarchy(ed).GetVisualAncestors().OfType<DockPanel>().First();
        var area = Union(main, importPane, hierarchyPane);
        k.Save(main, "animation-add", crop: area, marks:
        [
            ShotKit.Bounds(kinds, main).Inflate(1), addDoc, refresh, add,
        ]);
    }

    // ───────────── 오브젝트 계층 ─────────────

    /// <summary>
    /// 계층 목록과 줄 우클릭 메뉴: ① 줄 단추 ② 같은 파일 색 띠 ③ 그림 없는 오브젝트 ④ 펼침 화살표 ⑤ 켜기 체크(꺼진 Head) ⑥ 고른 줄 ⑦ 스킨 칩.
    /// 둘째 그림 = Body 스킨 칩 메뉴를 미리보기 카드로 연 모습(⑧).
    /// </summary>
    [Shot("animation-hierarchy")]
    public static void HierarchyShot(ShotKit k)
    {
        var (main, ed, scene) = Open(k, settings: () => App.Settings.SkinMenuPreview = true);
        var weapon = Obj(scene, "Weapon");
        var character = Obj(scene, "Character");
        var head = Obj(scene, "Head");
        var legs = Obj(scene, "Legs");
        var body = Obj(scene, "Body");
        var gear = Obj(scene, "Gear");
        var hierarchy = Hierarchy(ed);
        var pane = hierarchy.GetVisualAncestors().OfType<DockPanel>().First();
        var duplicate = pane.GetVisualDescendants().OfType<Button>().First(b => ToolTip.GetTip(b) as string == UiStrings.Anim_Duplicate);
        var remove = pane.GetVisualDescendants().OfType<Button>().First(b => ToolTip.GetTip(b) as string == UiStrings.Anim_Remove);
        // 꺼진 오브젝트는 빈 체크, 이름이 흐림
        head.Visible = false;
        ShotKit.Call(ed, "RefreshAll");
        k.Settle(200);
        var weaponRow = HierarchyRow(ed, main, scene, weapon);
        var bodyRow = HierarchyRow(ed, main, scene, body);
        var b = ShotKit.Bounds(pane, main);
        var listCrop = new Rect(b.X, b.Y, b.Width, weaponRow.Bottom + 40 - b.Y);
        Rect Chip(AnimObject o, Rect row)
        {
            var method = typeof(MainForm).Assembly.GetType("Chickxel.App.AnimationHierarchy", throwOnError: true)!
                .GetMethod("SkinChip", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
            var chip = (Rect?)method.Invoke(null, [o, 0.0, row.Width]) ?? default;
            return new Rect(row.X + chip.X, row.Y + chip.Y, chip.Width, chip.Height).Inflate(1);
        }
        var bodyChip = Chip(body, bodyRow);

        // 둘째 그림: Body 스킨 칩 메뉴(미리보기 카드)
        k.Hover(main, bodyChip.Center);
        ShotKit.Call(hierarchy, "ShowSkinMenu", body);
        k.Settle(400);
        var skinMenu = ShotKit.OpenPopups.LastOrDefault();
        if (skinMenu?.Child is Control skinPanel)
        {
            var m = ShotKit.Bounds(skinPanel, main);
            k.Save(main, "animation-hierarchy-2", crop: listCrop.Union(m.Inflate(6)), marks: [m], firstNumber: 8);
            skinMenu.IsOpen = false;
            k.Settle(200);
        }

        // 우클릭 메뉴는 마우스 자리에 뜬다(줄을 가리지 않게 고른 줄 오른쪽 끝에서)
        k.Hover(main, new Point(weaponRow.Right - 8, weaponRow.Bottom - 2));
        ShotKit.Call(hierarchy, "ShowMenu", weapon);
        k.Settle(300);
        var menu = ShotKit.OpenPopups.LastOrDefault()?.Child as Control;
        var headRow = HierarchyRow(ed, main, scene, head);
        var legsRow = HierarchyRow(ed, main, scene, legs);
        var characterRow = HierarchyRow(ed, main, scene, character);
        var gearRow = HierarchyRow(ed, main, scene, gear);
        double ContentX(AnimObject o) => 22 + Depth(scene, o) * 14;
        var crop = listCrop;
        if (menu is not null) crop = crop.Union(ShotKit.Bounds(menu, main).Inflate(6));
        k.Save(main, "animation-hierarchy", crop: crop, marks:
        [
            Union(main, duplicate, remove).Inflate(2),
            new Rect(legsRow.X - 1, legsRow.Y, 6, weaponRow.Bottom - legsRow.Y),
            new Rect(characterRow.X + ContentX(character) + 12, characterRow.Y + 1, 20, 20),
            new Rect(gearRow.X + ContentX(gear) - 3, gearRow.Y + 2, 18, 18),
            new Rect(headRow.X + 2, headRow.Y + 2, 18, 18),
            new Rect(weaponRow.X + ContentX(weapon) + 12, weaponRow.Y + 1, 90, 20),
            bodyChip,
        ]);
    }

    // ───────────── 키와 인스펙터 ─────────────

    /// <summary>인스펙터(Weapon, 8프레임): ① 키 마름모 ② 위치 묶음의 로컬·글로벌 단추 ③ 부모 ④ 피벗 단추.</summary>
    [Shot("animation-keys")]
    public static void KeysShot(ShotKit k)
    {
        // 인스펙터가 길어 피벗 단추까지 보이게 창을 높인다
        var (main, ed, _) = Open(k, frame: 8, height: 1120, preview: false);
        var panel = ShotKit.Get<Control>(ed, "_objectPanel");
        var parent = ShotKit.Get<Control>(ed, "_parent");
        var fields = ShotKit.Get<System.Collections.IDictionary>(ed, "_fields");
        Control Box(AnimProperty p)
        {
            var tuple = fields[p]!;
            return (Control)tuple.GetType().GetField("Item1")!.GetValue(tuple)!;
        }
        var rotZRow = (StackPanel)Box(AnimProperty.RotationZ).Parent!;
        var key = rotZRow.Children[1];
        var posXRow = (StackPanel)Box(AnimProperty.PositionX).Parent!;
        // 위치 묶음 첫 줄(이름 칸 다음) = 로컬·글로벌 단추
        var space = ((Grid)posXRow.Parent!).Children[1];
        var center = ButtonWithText(panel, UiStrings.Anim_PivotCenter);
        var foot = ButtonWithText(panel, UiStrings.Anim_PivotFoot);
        var b = ShotKit.Bounds(panel, main).Inflate(4);
        k.Save(main, "animation-keys", crop: b, marks:
        [
            key,
            space,
            parent,
            Union(main, center, foot).Inflate(2),
        ]);
    }

    // ───────────── 그림 애니메이션 ─────────────

    /// <summary>
    /// Head(프레임 4장, 태그 idle)의 그림 애니메이션 키: 0 = 전체, 4 = 한 프레임(3), 9 = idle · 왕복 · 2×, 19 = 구간 2–4.
    /// 띠마다 이름이 다 보이게 간격을 둔다.
    /// </summary>
    private static void ClipKeys(AnimScene scene)
    {
        var head = Obj(scene, "Head");
        var track = head.Tracks[AnimProperty.Clip] = new AnimTrack();
        track.Set(new AnimKey(0, 0, Clip: AnimClip.Default));
        track.Set(new AnimKey(4, 0, Clip: new AnimClip(AnimClipKind.Frame, From: 2)));
        track.Set(new AnimKey(9, 0, Clip: new AnimClip(AnimClipKind.Tag, Tag: head.Tags[0].Name, Loop: AnimClipLoop.PingPong, Speed: 2)));
        track.Set(new AnimKey(19, 0, Clip: new AnimClip(AnimClipKind.Range, From: 1, To: 3)));
    }

    /// <summary>
    /// 인스펙터의 애니메이션 묶음(Head, 9 프레임 — 태그 idle · 왕복 · 2×): ① 재생 ② 키 단추 ③ 태그 ④ 끝나면 ⑤ 속도.
    /// 둘째 그림 = 타임라인: ⑥ 애니메이션 줄 ⑦ 오브젝트 줄의 주황 칸.
    /// </summary>
    [Shot("animation-clip")]
    public static void ClipShot(ShotKit k)
    {
        var (main, ed, scene) = Open(k, select: "Head", frame: 9, files: false, timeline: 280);
        ClipKeys(scene);
        ShotKit.Call(ed, "RefreshAll");
        ShotKit.Call(ed, "Select", Obj(scene, "Head"));
        ShotKit.Call(ed, "SetFrame", 9);
        k.Settle(300);
        var box = ShotKit.Get<Control>(ed, "_clipBox");
        box.BringIntoView();
        k.Settle(300);
        var kind = ShotKit.Get<Control>(ed, "_clipKind");
        var key = (Control)ShotKit.Get<Control>(ed, "_clipMark").Parent!;
        k.Save(main, "animation-clip", crop: ShotKit.Bounds(box, main).Inflate(4), marks:
        [
            kind, key,
            ShotKit.Get<Control>(ed, "_clipTag"),
            ShotKit.Get<Control>(ed, "_clipLoop"),
            ShotKit.Get<Control>(ed, "_clipSpeed"),
        ]);

        var timeline = Timeline(ed);
        var head = Obj(scene, "Head");
        var t = ShotKit.Bounds(timeline, main);
        double frameWidth = ShotKit.Get<double>(timeline, "_frameWidth");
        double KeyX(int frame) => t.X + 170 + (frame + 0.5) * frameWidth;
        int clipRow = RowOf(timeline, head, AnimProperty.Clip);
        int objectRow = RowOf(timeline, head, null);
        double RowTop(int r) => t.Y + 22 + r * 20;
        k.Save(main, "animation-clip-2", crop: ShotKit.Bounds(ShotKit.Get<Control>(ed, "_bottom"), main), marks:
        [
            new Rect(t.X + 1, RowTop(clipRow), t.Width - 2, 20).Deflate(1),
            new Rect(KeyX(4) - 8, RowTop(objectRow), KeyX(19) - KeyX(4) + 16, 20),
        ], firstNumber: 6);
    }

    /// <summary>타임라인 <paramref name="timeline"/>에서 오브젝트 <paramref name="o"/>의 줄 번호(<paramref name="p"/> = null이면 오브젝트 줄, 없으면 -1).</summary>
    private static int RowOf(Control timeline, AnimObject o, AnimProperty? p)
    {
        var rows = ShotKit.Get<System.Collections.IList>(timeline, "_rows");
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i]!;
            var obj = (AnimObject)r.GetType().GetField("Item1")!.GetValue(r)!;
            var prop = (AnimProperty?)r.GetType().GetField("Item2")!.GetValue(r);
            if (obj == o && prop == p) return i;
        }
        return -1;
    }

    // ───────────── 3D 오브젝트 ─────────────

    /// <summary>
    /// 예시 문서에 상자 병아리 3D 레이어(48×48)를 더해 애니메이션 탭에 넣은 장면: 병아리는 늑대 오른쪽으로 옮기고 회전 Y를 0 → 360°(24 프레임, 고르게) 키로 둔다.
    /// 아무것도 고르지 않은 상태(계층 목록의 3D 줄이 옅은 보라로 보이게).
    /// </summary>
    internal static (MainForm Main, Window Ed, AnimScene Scene, AnimObject Chick) Open3D(ShotKit k, int frame)
    {
        var chickPath = ModelSample.Chick(k.WorkDir);
        var path = PartsSample.Build(k, p =>
            p.AddModelLayer(Chickxel.Core.Scene3D.ModelObject.Create(Chickxel.Core.Scene3D.ModelSource.FromFile(chickPath), new Chickxel.Core.Scene3D.ModelRenderSettings()),
                new System.Drawing.Size(48, 48), name: "Chick"));
        App.Settings.FilesVisible = true;
        var main = k.Main(path, k.WorkDir, 1600, 900);
        ShotKit.Call(main, "OpenWorkspace", Workspace);
        k.Settle(500);
        var ed = (Window)ShotKit.Call(main, "WorkspaceTool", Workspace)!;
        ShotKit.Call(ed, "AddFiles", (IReadOnlyList<string>)new List<string> { path }, null);
        k.Settle(300);
        var scene = ShotKit.Get<AnimScene>(ed, "Scene");
        Keys(scene);
        var chick = scene.Objects.First(o => o.IsModel);
        chick.Values[AnimProperty.PositionX] = chick.BaseValue(AnimProperty.PositionX) + 52;
        chick.Values[AnimProperty.PositionY] = chick.BaseValue(AnimProperty.PositionY) + 22;
        chick.Set(AnimProperty.RotationY, 0, 0);
        chick.Set(AnimProperty.RotationY, 360, 24);
        ShotKit.Call(ed, "RefreshAll");
        ShotKit.Call(ed, "Select", (AnimObject?)null);
        ShotKit.Call(ed, "SetFrame", frame);
        ShotKit.Call(Stage(ed), "Fit");
        k.Settle(600);
        return (main, ed, scene, chick);
    }

    /// <summary>3D 오브젝트: 계층 목록과 무대(병아리 회전 Y 45°) — ① 3D 오브젝트 줄(옅은 보라) ② 모델을 돌려 그린 병아리.</summary>
    [Shot("animation-3d")]
    public static void Model3D(ShotKit k)
    {
        var (main, ed, scene, chick) = Open3D(k, frame: 3);
        var stage = Stage(ed);
        var stageHost = stage.GetVisualAncestors().OfType<DockPanel>().First();
        var hierarchyPane = Hierarchy(ed).GetVisualAncestors().OfType<DockPanel>().First();
        var row = HierarchyRow(ed, main, scene, chick);
        var pivot = (Point)ShotKit.Call(stage, "PivotScreen", chick)!;
        var at = stage.TranslatePoint(pivot, main)!.Value;
        var h = ShotKit.Bounds(hierarchyPane, main);
        var s = ShotKit.Bounds(stageHost, main);
        var crop = new Rect(h.X, s.Y, s.Right - h.X, Math.Max(row.Bottom + 40, s.Bottom) - s.Y);
        k.Save(main, "animation-3d", crop: crop, marks:
        [
            row.Deflate(1),
            new Rect(at.X - 60, at.Y - 60, 120, 120),
        ]);
    }

    // ───────────── 무대 ─────────────

    /// <summary>무대 왼쪽 도구 막대와 옮기기 손잡이(Weapon): ① 옮기기 ② 돌리기 ③ 크기 ④ 피벗 ⑤ 손잡이 좌표계.</summary>
    [Shot("animation-stage")]
    public static void StageShot(ShotKit k)
    {
        var (main, ed, _) = Open(k, select: "Character");
        var stage = Stage(ed);
        var stageHost = stage.GetVisualAncestors().OfType<DockPanel>().First();
        var buttons = ShotKit.Get<System.Collections.IDictionary>(ed, "_toolButtons");
        Control Tool(string name) => (Control)buttons[EnumValue("Chickxel.App.AnimTool", name)]!;
        var space = ShotKit.Get<Control>(ed, "_spaceButton");
        var area = ShotKit.Bounds(stageHost, main);
        k.Save(main, "animation-stage", crop: area, marks:
        [
            Tool("Move"), Tool("Rotate"), Tool("Scale"), Tool("Pivot"), space,
        ]);
        // 돌리기 손잡이(로컬 좌표계): 피벗 둘레 원과 기준선
        ShotKit.Call(ed, "SetTool", EnumValue("Chickxel.App.AnimTool", "Rotate"));
        ShotKit.Call(ed, "Select", Obj(ShotKit.Get<AnimScene>(ed, "Scene"), "Weapon"));
        ShotKit.Call(ed, "ToggleSpace");
        k.Settle(300);
        var s = ShotKit.Bounds(stage, main);
        k.Save(main, "animation-stage-2", crop: new Rect(s.X + s.Width * 0.2, s.Y, s.Width * 0.6, s.Height - 24));
        ShotKit.Call(ed, "ToggleSpace");
    }

    /// <summary>옵션 막대(본 창 위 막대 AI 단추 왼쪽)와 이동 스냅 간격 팝업: ① 스냅 단추 ② 간격 화살표 ③ 간격 팝업.</summary>
    [Shot("animation-snap")]
    public static void Snap(ShotKit k)
    {
        var (main, ed, _) = Open(k, settings: () =>
        {
            App.Settings.AnimSnapMove = true;
            App.Settings.AnimSnapRotate = true;
        });
        var row = ShotKit.Get<StackPanel>(ed, "_snapRow");
        var groups = row.Children.OfType<StackPanel>().ToList();
        // groups[0] = VFX 모습, 1 = 배경 그림, 2~4 = 이동·회전·크기 스냅
        var toggles = groups.Skip(2).Select(g => g.Children.OfType<ToggleButton>().First()).ToList();
        var arrow = groups[4].Children.OfType<Button>().First(b => b is not ToggleButton);
        k.Click(toggles[0], MouseButton.Right);
        k.Settle(300);
        var popup = ShotKit.OpenPopups.LastOrDefault()?.Child as Control;
        var crop = Union(main, [.. groups.Skip(1)]).Inflate(new Thickness(16, 8));
        var marks = new List<Mark> { Union(main, toggles.ToArray()).Inflate(2), arrow };
        if (popup is not null)
        {
            marks.Add(ShotKit.Bounds(popup, main));
            crop = crop.Union(ShotKit.Bounds(popup, main).Inflate(10));
        }
        k.Save(main, "animation-snap", crop: crop, marks: marks);
    }

    /// <summary>배경 그림을 깐 장면과 배경 그림 팝업(본 창 위 막대의 단추에서): ① 배경 그림 단추 ② 팝업.</summary>
    [Shot("animation-backdrop")]
    public static void Backdrop(ShotKit k)
    {
        var (main, ed, _) = Open(k, select: "Character", settings: () =>
        {
            var path = Path.Combine(k.WorkDir, "meadow.png");
            PngIO.Save(Meadow(), path);
            App.Settings.AnimBackdropPath = path;
            App.Settings.AnimBackdropShown = true;
            App.Settings.AnimBackdropOpacity = 60;
            App.Settings.AnimBackdropY = 12;
        });
        var stage = Stage(ed);
        var row = ShotKit.Get<StackPanel>(ed, "_snapRow");
        // 0 = VFX 모습, 1 = 배경 그림
        var toggle = row.Children.OfType<StackPanel>().ElementAt(1).Children.OfType<ToggleButton>().First();
        k.Click(toggle, MouseButton.Right);
        k.Settle(300);
        var popup = ShotKit.OpenPopups.LastOrDefault()?.Child as Control;
        var marks = new List<Mark> { toggle };
        var crop = ShotKit.Bounds(stage, main).Union(ShotKit.Bounds(row, main).Inflate(6));
        if (popup is not null)
        {
            marks.Add(ShotKit.Bounds(popup, main));
            crop = crop.Union(ShotKit.Bounds(popup, main).Inflate(6));
        }
        k.Save(main, "animation-backdrop", crop: crop, marks: marks);
    }

    /// <summary>참고용 배경 그림: 하늘·먼 언덕·풀밭·흙(160×120).</summary>
    private static PixelImage Meadow()
    {
        var img = new PixelImage(160, 120);
        for (int y = 0; y < 120; y++)
            for (int x = 0; x < 160; x++)
            {
                Color32 c;
                double hill = 70 - 10 * Math.Sin(x / 160.0 * Math.PI * 2) - 4 * Math.Sin(x / 23.0);
                if (y >= 88) c = y < 92 ? new Color32(70, 140, 60) : (x + y) % 7 == 0 ? new Color32(120, 84, 52) : new Color32(140, 98, 60);
                else if (y >= hill) c = new Color32(150, 196, 120);
                else c = new Color32((byte)(150 + y / 2), (byte)(196 + y / 4), 238);
                img.Set(x, y, c);
            }
        return img;
    }

    // ───────────── 타임라인 ─────────────

    /// <summary>타임라인(도프 시트): ① 오브젝트 줄 ② 값 줄 ③ 고른 키 ④ 끝 뒤. 둘째 그림 = 키 우클릭 ⑤ 바뀌는 모양 메뉴.</summary>
    [Shot("animation-timeline")]
    public static void TimelineShot(ShotKit k)
    {
        var (main, ed, scene) = Open(k, files: false, timeline: 280);
        var weapon = Obj(scene, "Weapon");
        var character = Obj(scene, "Character");
        var keyRef = AppAssembly.GetType("Chickxel.App.KeyRef", throwOnError: true)!;
        var selected = ShotKit.Get<object>(ed, "SelectedKeys");
        foreach (int f in new[] { 8, 16 })
            selected.GetType().GetMethod("Add")!.Invoke(selected, [Activator.CreateInstance(keyRef, weapon.Id, AnimProperty.RotationZ, f)]);
        var timeline = Timeline(ed);
        timeline.InvalidateVisual();
        k.Settle(200);
        var t = ShotKit.Bounds(timeline, main);
        double frameWidth = ShotKit.Get<double>(timeline, "_frameWidth");
        Rect Row(int r) => new(t.X, t.Y + 22 + r * 20, 170, 20);
        double KeyX(int frame) => t.X + 170 + (frame + 0.5) * frameWidth;
        int rot = RowOf(timeline, weapon, AnimProperty.RotationZ);
        var keysRect = new Rect(KeyX(8) - 8, t.Y + 22 + rot * 20, KeyX(16) - KeyX(8) + 16, 20);
        var endX = t.X + 170 + scene.Length * frameWidth;
        var bottom = ShotKit.Bounds(ShotKit.Get<Control>(ed, "_bottom"), main);
        k.Save(main, "animation-timeline", crop: bottom, marks:
        [
            Row(RowOf(timeline, character, null)).Deflate(1),
            Row(RowOf(timeline, character, AnimProperty.PositionY)).Deflate(1),
            keysRect,
            new Rect(endX + 2, t.Y + 24, Math.Min(90, t.Right - endX - 4), t.Height - 28),
        ]);
        // 키 우클릭 메뉴는 마우스 자리에 뜬다 — 모양 목록은 '곡선' 하위 메뉴(펼쳐 찍음)
        k.Hover(main, new Point(KeyX(8), keysRect.Center.Y));
        ShotKit.Call(timeline, "ShowKeyMenu", (Action?)null);
        k.Settle(300);
        var crop = bottom;
        var marks = new List<Mark>();
        if (ShotKit.OpenPopups.LastOrDefault()?.Child is Control menu)
        {
            var curveItem = ShotKit.All<MenuItem>(menu).First(m => m.Header is string s && s.StartsWith(UiStrings.Anim_EaseMenu, StringComparison.Ordinal));
            curveItem.IsSubMenuOpen = true;
            k.Settle(300);
            var menuRect = ShotKit.Bounds(menu, main);
            crop = crop.Union(menuRect.Inflate(6));
            marks.Add(menuRect);
            if (ShotKit.OpenPopups.LastOrDefault()?.Child is Control sub && sub != menu)
            {
                var subRect = ShotKit.Bounds(sub, main);
                crop = crop.Union(subRect.Inflate(6));
                marks.Add(subRect);
            }
        }
        k.Save(main, "animation-timeline-2", crop: crop, marks: marks, firstNumber: 5);
    }

    /// <summary>
    /// 그래프 보기: Character 위치 X·Y와 Weapon 회전 Z 곡선. ① 그래프 단추 ② 값 이름(색 막대) ③ 곡선.
    /// 둘째 그림 = Weapon 회전 Z만, 다듬기 전 ④ 모양점. 셋째 = 모양점 하나를 끌어 다듬고 고른 뒤 ⑤ 다듬은 구간 ⑥ 핸들. 넷째 = 곡선 우클릭 ⑦ 메뉴.
    /// </summary>
    [Shot("animation-graph")]
    public static void Graph(ShotKit k)
    {
        var (main, ed, scene) = Open(k, select: "Character", files: false, timeline: 280);
        var timeline = Timeline(ed);
        ShotKit.Call(timeline, "ShowGraph", true, Obj(scene, "Character"), null);
        var graphed = ShotKit.Get<HashSet<(string, AnimProperty)>>(timeline, "_graphed");
        graphed.Add((Obj(scene, "Weapon").Id, AnimProperty.RotationZ));
        timeline.InvalidateVisual();
        k.Settle(300);
        var graphButton = ShotKit.Get<Control>(ed, "_graph");
        var t = ShotKit.Bounds(timeline, main);
        var bottom = ShotKit.Bounds(ShotKit.Get<Control>(ed, "_bottom"), main);
        k.Save(main, "animation-graph", crop: bottom, marks:
        [
            graphButton,
            new Rect(t.X + 1, t.Y + 43, 168, t.Height - 44),
            new Rect(t.X + 200, t.Y + 23, t.Width - 201, t.Height - 24),
        ]);

        // Weapon 회전 Z만(모양점은 고른 오브젝트 곡선에만 보임) — 8→16 구간(지나쳤다 돌아옴)의 모양점
        var weapon = Obj(scene, "Weapon");
        ShotKit.Call(ed, "Select", weapon);
        ShotKit.Call(timeline, "ShowGraph", true, weapon, AnimProperty.RotationZ);
        k.Settle(300);
        var track = weapon.Tracks[AnimProperty.RotationZ];
        int s = track.IndexOf(8);
        Point Screen(AnimKey a, AnimKey b, double time, double progress)
        {
            var local = (Point)ShotKit.Call(timeline, "SegmentXY", a, b, time, progress)!;
            return new Point(t.X + local.X, t.Y + local.Y);
        }
        Rect PointsRect()
        {
            var (a, b) = (track.Keys[s], track.Keys[s + 1]);
            var shape = AnimTrack.EditableShape(a, b)!;
            var r = shape.Points.Select(x => Screen(a, b, x.T, x.P)).Select(c => new Rect(c.X - 9, c.Y - 9, 18, 18)).Aggregate((x, y) => x.Union(y));
            return r;
        }
        k.Save(main, "animation-graph-2", crop: bottom, marks: [PointsRect()], firstNumber: 4);

        // 다듬은 뒤: 첫 모양점을 위로 끌어 올리고 골라 핸들을 보임
        {
            var (a, b) = (track.Keys[s], track.Keys[s + 1]);
            var shape = AnimTrack.EditableShape(a, b)!;
            var first = shape.Points[0];
            track.Set(a with { Shape = shape.Move(0, first.T + 0.05, first.P + 0.2) });
            var pointRef = AppAssembly.GetType("Chickxel.App.AnimationTimeline+PointRef", throwOnError: true)!;
            ShotKit.Set(timeline, "_selectedPoint", Activator.CreateInstance(pointRef, weapon.Id, AnimProperty.RotationZ, a.Frame, 0));
            ShotKit.Call(ed, "RefreshAll");
            timeline.InvalidateVisual();
            k.Settle(300);
        }
        var segment = new Rect(t.X + (double)ShotKit.Call(timeline, "KeyX", 8.0)! - 6, t.Y + 23, (double)ShotKit.Call(timeline, "KeyX", 16.0)! - (double)ShotKit.Call(timeline, "KeyX", 8.0)! + 12, t.Height - 24);
        Rect? handles = null;
        foreach (System.Runtime.CompilerServices.ITuple h in (System.Collections.IEnumerable)ShotKit.Call(timeline, "VisibleHandles")!)
        {
            var (knot, end) = ((Point)h[1]!, (Point)h[2]!);
            var r = new Rect(t.X + Math.Min(knot.X, end.X), t.Y + Math.Min(knot.Y, end.Y), Math.Abs(knot.X - end.X), Math.Abs(knot.Y - end.Y)).Inflate(7);
            handles = handles is { } u ? u.Union(r) : r;
        }
        var shapedMarks = new List<Mark> { segment };
        if (handles is { } hr) shapedMarks.Add(hr);
        k.Save(main, "animation-graph-3", crop: bottom, marks: shapedMarks, firstNumber: 5);

        // 곡선 우클릭(다듬은 구간 가운데쯤): 맨 위 '여기에 모양점 넣기' 와 곡선·핸들 하위 메뉴
        ShotKit.Set(timeline, "_selectedPoint", null);
        {
            var (a, b) = (track.Keys[s], track.Keys[s + 1]);
            var shape = AnimTrack.EditableShape(a, b)!;
            double time = 0.2;
            var at = Screen(a, b, time, shape.Evaluate(time));
            k.Click(main, at, MouseButton.Right, settleMs: 400);
        }
        var crop = bottom;
        var menuMarks = new List<Mark>();
        if (ShotKit.OpenPopups.LastOrDefault()?.Child is Control menu)
        {
            var menuRect = ShotKit.Bounds(menu, main);
            crop = crop.Union(menuRect.Inflate(6));
            menuMarks.Add(menuRect);
        }
        k.Save(main, "animation-graph-4", crop: crop, marks: menuMarks, firstNumber: 7);
    }

    // ───────────── 재생 줄 ─────────────

    /// <summary>
    /// 재생 줄과 시계 풍선: ① 애니메이션 고르기 ② 새 애니메이션 ③ 애니메이션 메뉴 ④ 녹화 ⑤ 처음·앞 키·재생·다음 키·끝 ⑥ 반복 ⑦ 부드럽게 ⑧ 프레임 ⑨ 시계
    /// ⑩ 이벤트 마커·소리 ⑪ 그래프 ⑫ 넓히기 ⑬ 창으로 떼기 ⑭ 풍선.
    /// 둘째 그림 = 인스펙터 위 미리보기 칸: ⑮ 볼 애니메이션 ⑯ 재생/멈춤·재생 설정 ⑰ FPS ⑱ 배율 ⑲ 배경 ⑳ 나눔 단추 ㉑ 접기 단추.
    /// </summary>
    [Shot("animation-playback")]
    public static void Playback(ShotKit k)
    {
        var (main, ed, _) = Open(k, files: false);
        var bottom = ShotKit.Get<DockPanel>(ed, "_bottom");
        var transport = (WrapPanel)bottom.Children[0];
        // 0 = 애니메이션 줄(고르기 상자 · 새 애니메이션 · 메뉴), 1 = 나눔, 2 = 녹화, 3~7 = 처음·앞 키·재생·다음 키·끝, 8 반복, 9 부드럽게, 10 나눔, 11·12 프레임, 13 시계,
        // 14 나눔, 15 = 이벤트 마커 더하기·소리 들려주기
        var c = transport.Children.Cast<Control>().ToList();
        var actions = ((Panel)c[0]).Children.Cast<Control>().ToList();
        var timing = ShotKit.Get<Control>(ed, "_timing");
        var preview = ShotKit.Get<Control>(ed, "_preview");
        var fold = ShotKit.Get<Control>(preview, "_foldButton");
        k.Save(main, "animation-playback-2", crop: ShotKit.Bounds(preview, main).Inflate(new Thickness(14, 16, 6, 6)), marks:
        [
            ShotKit.Get<Control>(preview, "_action"),
            (Control)ShotKit.Get<Control>(preview, "_play").Parent!,
            ShotKit.Get<Control>(preview, "_fps"),
            (Control)ShotKit.Get<Control>(preview, "_scaleButton").Parent!,
            (Control)ShotKit.Get<Control>(preview, "_background").Parent!,
            ((Panel)fold.Parent!).Children[1],
            fold,
        ], firstNumber: 15);
        k.Click(timing);
        k.Settle(300);
        var popup = ShotKit.OpenPopups.LastOrDefault()?.Child as Control;
        var marks = new List<Mark>
        {
            actions[0], actions[1], actions[2],
            ShotKit.Get<Control>(ed, "_record"),
            Union(main, c[3], c[7]).Inflate(2),
            c[8], c[9],
            Union(main, c[11], c[12]).Inflate(2),
            timing,
            c[15],
            ShotKit.Get<Control>(ed, "_graph"),
            ShotKit.Get<Control>(ed, "_wide"),
            ShotKit.Get<Control>(ed, "_popOut"),
        };
        if (popup is not null) marks.Add(ShotKit.Bounds(popup, main));
        var b = ShotKit.Bounds(transport, main);
        var top = popup is not null ? Math.Min(b.Y, ShotKit.Bounds(popup, main).Y) - 6 : b.Y;
        k.Save(main, "animation-playback", crop: new Rect(b.X, top, b.Width, b.Bottom - top + 4), marks: marks);
    }

    // ───────────── 애니메이션 효과 ─────────────

    /// <summary>
    /// 애니메이션 효과(베타): Weapon에 칼 궤적 VFX(8~15 프레임)를 넣고 고른 12 프레임 화면. ① 효과 단추 ② 효과 칸 ③ 타임라인 효과 줄 ④ 무대의 궤적 ⑤ 인스펙터 효과 묶음.
    /// 효과 줄이 보이게 Character는 접는다.
    /// </summary>
    [Shot("animation-effects")]
    public static void Effects(ShotKit k)
    {
        var (main, ed, scene) = Open(k, frame: 12, files: false, settings: () => App.Settings.AnimEffectsVisible = true);
        var fx = AddSwordTrail(scene);
        ShotKit.Get<HashSet<string>>(ed, "Collapsed").Add(Obj(scene, "Character").Id);
        ShotKit.Call(ed, "RefreshAll");
        ShotKit.Call(ed, "SelectEffect", fx);
        ShotKit.Call(ed, "SetFrame", 11);
        ShotKit.Call(ed, "SetFrame", 12);
        Stage(ed).InvalidateVisual();
        k.Settle(500);
        var timeline = Timeline(ed);
        var t = ShotKit.Bounds(timeline, main);
        var effectRows = ShotKit.Get<System.Collections.IDictionary>(timeline, "_effectRows");
        int row = effectRows.Keys.Cast<int>().First();
        var stage = Stage(ed);
        // ④ = 무대에 그린 궤적(효과 그림)의 자리
        var fxQuad = ShotKit.Get<System.Collections.IList>(stage, "_quads").Cast<object>()
            .First(q => (bool)q.GetType().GetProperty("IsEffect")!.GetValue(q)!);
        var corners = (System.Numerics.Vector2[])fxQuad.GetType().GetProperty("Corners")!.GetValue(fxQuad)!;
        var a = stage.TranslatePoint(new Point(corners[0].X, corners[0].Y), main)!.Value;
        var z = stage.TranslatePoint(new Point(corners[2].X, corners[2].Y), main)!.Value;
        var trailRect = new Rect(a, z).Inflate(8);
        k.Save(main, "animation-effects", marks:
        [
            ShotKit.Get<Control>(ed, "_effectsButton"),
            ShotKit.Bounds(ShotKit.Get<Control>(ed, "_effectsPane"), main).Deflate(2),
            new Rect(t.X + 1, t.Y + 22 + row * 20, t.Width - 2, 20),
            trailRect,
            ShotKit.Get<Control>(ed, "_vfxEffectPanel"),
        ]);
    }

    /// <summary>Weapon에 기본 칼 궤적 VFX(8~15 프레임, 그림 앞, 칼끝)를 효과로 넣는다.</summary>
    private static AnimEffect AddSwordTrail(AnimScene scene)
    {
        var weapon = Obj(scene, "Weapon");
        // 칼 궤적은 무기 끝(피벗에서 가장 먼 픽셀)에 붙인다: 피벗을 손잡이 끝(그림 오른쪽 아래)으로 옮기고 그림은 제자리에 둔다
        var sword = weapon.Frames[0];
        float dx = sword.Width - 2 - weapon.PivotX, dy = sword.Height - 2 - weapon.PivotY;
        weapon.PivotX += dx;
        weapon.PivotY += dy;
        weapon.Values[AnimProperty.PositionX] = weapon.BaseValue(AnimProperty.PositionX) + dx;
        weapon.Values[AnimProperty.PositionY] = weapon.BaseValue(AnimProperty.PositionY) + dy;
        // 기본 칼 궤적 VFX를 그림 앞에(늑대 옷 위에서도 보이게), 칼끝에
        var tip = AnimWeaponTip.Offset(weapon);
        var fx = new AnimEffect
        {
            Kind = AnimEffectKind.Vfx, ObjectId = weapon.Id, From = 8, To = 15, Front = true, OffsetX = tip.X, OffsetY = tip.Y,
            Vfx = Chickxel.Core.Vfx.VfxPresets.All.First(p => p.Id == "sword-trail").Create(),
        };
        scene.Action.Effects.Add(fx);
        return fx;
    }

    // ───────────── 이벤트·소리 마커 ─────────────

    /// <summary>
    /// 타임라인 맨 위 이벤트 줄: 6 프레임 소리 마커(swing.wav), 12 프레임 이벤트 Hit(정수 10 — 고름), 20 프레임 이름 없는 이벤트(흐림).
    /// ① 이벤트 줄 ② 이벤트 마커 ③ 소리 마커 ④ 내보내지 않는 마커. 둘째 그림 = 인스펙터의 이벤트 마커 묶음 ⑤.
    /// </summary>
    [Shot("animation-markers")]
    public static void Markers(ShotKit k)
    {
        var (main, ed, scene) = Open(k, select: null, files: false, timeline: 280);
        var sound = Path.Combine(k.WorkDir, "swing.wav");
        File.WriteAllBytes(sound, SilentWav());
        var swing = new AnimEvent { Frame = 6, Kind = AnimEventKind.Sound, Sound = sound };
        var hit = new AnimEvent { Frame = 12, Kind = AnimEventKind.Event, Name = "Hit", ValueKind = AnimEventValueKind.Int, Int = 10 };
        var blank = new AnimEvent { Frame = 20, Kind = AnimEventKind.Event };
        foreach (var e in new[] { swing, hit, blank }) scene.Action.AddEvent(e);
        ShotKit.Call(ed, "RefreshAll");
        var select = ed.GetType().GetMethod("SelectEvents", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public,
            [typeof(IEnumerable<string>)])!;
        select.Invoke(ed, [(IEnumerable<string>)new List<string> { hit.Id }]);
        ShotKit.Call(ed, "SetFrame", 12);
        var timeline = Timeline(ed);
        timeline.InvalidateVisual();
        k.Settle(400);
        var t = ShotKit.Bounds(timeline, main);
        double frameWidth = ShotKit.Get<double>(timeline, "_frameWidth");
        double KeyX(int frame) => t.X + 170 + (frame + 0.5) * frameWidth;
        double rowY = t.Y + 22;
        Rect Marker(int frame, double width) => new(KeyX(frame) - 10, rowY + 1, width, 18);
        var bottom = ShotKit.Bounds(ShotKit.Get<Control>(ed, "_bottom"), main);
        k.Save(main, "animation-markers", crop: bottom, marks:
        [
            new Rect(t.X + 1, rowY, t.Width - 2, 20),
            Marker(12, 44),
            Marker(6, 72),
            Marker(20, 20),
        ]);
        var panel = ShotKit.Get<Control>(ed, "_eventPanel");
        k.SaveControl(panel, "animation-markers-2", marks: [panel], firstNumber: 5);
    }

    /// <summary>소리 없는 짧은 WAV(PCM 8 kHz 16비트 모노 0.1초).</summary>
    private static byte[] SilentWav()
    {
        const int rate = 8000, samples = 800;
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write("RIFF"u8.ToArray()); w.Write(36 + samples * 2); w.Write("WAVE"u8.ToArray());
        w.Write("fmt "u8.ToArray()); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8.ToArray()); w.Write(samples * 2); w.Write(new byte[samples * 2]);
        w.Flush();
        return ms.ToArray();
    }

    // ───────────── 엔진 파일 열기 ─────────────

    /// <summary>
    /// 단추 줄의 엔진 파일 열기 메뉴와 파일 칸의 엔진 파일 타일(wolf.prefab · wolf.anim · wolf.tscn): ① 엔진 파일 열기 ② 메뉴 ③ 엔진 파일.
    /// </summary>
    [Shot("animation-engine-import")]
    public static void EngineImport(ShotKit k)
    {
        foreach (var name in new[] { "wolf.prefab", "wolf.anim", "wolf.tscn" })
            File.WriteAllText(Path.Combine(k.WorkDir, name), name.EndsWith(".tscn", StringComparison.Ordinal) ? "[gd_scene format=3]\n" : "%YAML 1.1\n");
        var (main, ed, _) = Open(k, height: 700);
        var importPane = ShotKit.Get<Control>(ed, "_importPane");
        k.Settle(600);
        // 파일 이름 찾기로 엔진 파일 셋만 남긴다(병아리·늑대 문서가 표시 상자 안에 끼지 않게)
        if (ShotKit.All<TextBox>(importPane).FirstOrDefault(t => t.IsEffectivelyVisible && t.Watermark is string w && w == UiStrings.S_FileBrowserPanel_FileBrowserPanel_0918E7E454) is { } search)
        {
            search.Text = "wolf.";
            k.Settle(400);
        }
        var tiles = ShotKit.All<TextBlock>(importPane)
            .Where(t => t.IsEffectivelyVisible && t.Text is "wolf.prefab" or "wolf.anim" or "wolf.tscn")
            .Select(t => t.GetVisualAncestors().OfType<ListBoxItem>().FirstOrDefault() as Control ?? t)
            .Distinct().ToList();
        var button = ButtonWithText(Root(ed), UiStrings.Anim_OpenEngine);
        k.Click(button);
        k.Settle(300);
        var marks = new List<Mark> { button };
        var crop = ShotKit.Bounds(importPane, main).Union(ShotKit.Bounds(button, main).Inflate(8));
        if (ShotKit.OpenPopups.LastOrDefault()?.Child is Control menu)
        {
            var r = ShotKit.Bounds(menu, main);
            marks.Add(r);
            crop = crop.Union(r.Inflate(8));
        }
        if (tiles.Count > 0) marks.Add(Union(main, [.. tiles]).Inflate(2));
        k.Save(main, "animation-engine-import", crop: crop, marks: marks);
    }

    // ───────────── 내보내기 ─────────────

    /// <summary>
    /// 오브젝트를 고르지 않은 인스펙터와 단추 줄 오른쪽: ① 장면 ② 내보내기 단추 ③ 그림으로 만들기.
    /// 둘째 그림 = 내보내기 창(GIF 줄 — attack만, 저장할 때 체크 · Unity 줄): ④ 내보내기 목록 ⑤ 형식 ⑥ 애니메이션 ⑦ 미리보기 ⑧ 내보내기 단추 ⑨ 그림.
    /// </summary>
    [Shot("animation-export")]
    public static void Export(ShotKit k)
    {
        // 창을 낮춰 인스펙터 아래 빈 곳을 줄인다(인스펙터와 단추 줄을 한 장에 담음)
        var (main, ed, scene) = Open(k, select: null, height: 560, preview: false);
        var panel = (StackPanel)ShotKit.Get<Control>(ed, "_objectPanel").Parent!;
        var boxes = panel.Children.Where(c => c.IsVisible).ToList();
        var engine = ButtonWithText(Root(ed), UiStrings.Anim_FileExport);
        var u = Union(main, [.. boxes, engine]);
        var b = new Rect(u.X - 4, u.Y - 14, u.Width + 8, u.Height + 18);
        k.Save(main, "animation-export", crop: b, marks: [boxes[0], engine, boxes[1]]);

        scene.Exports.Add(new AnimExportEntry { Kind = AnimExportKind.Gif, Name = "wolf", OnSave = true, Actions = ["attack"] });
        scene.Exports.Add(new AnimExportEntry { Kind = AnimExportKind.Unity, Name = "wolf" });
        var dialog = (Window)Activator.CreateInstance(AppAssembly.GetType("Chickxel.App.AnimationExportDialog", throwOnError: true)!, ed)!;
        var show = dialog.GetType().GetMethod("ShowDialog", [typeof(Visual)])!;
        k.Dialog(() => show.Invoke(dialog, [main]), d =>
        {
            ShotKit.Pump(1200);
            var preview = ShotKit.Get<Control>(d, "_preview");
            var columns = (Grid)preview.Parent!;
            var actionsGroup = ShotKit.Get<Control>(d, "_actionsGroup");
            var formatGroup = ((Panel)actionsGroup.Parent!).Children[0];
            var ok = ShotKit.All<Button>(d).First(x => x.Content as string == UiStrings.Anim_FileExportOk);
            k.Save(d, "animation-export-2", marks:
            [
                columns.Children[0], formatGroup, actionsGroup, preview, ok, ShotKit.Get<Control>(d, "_lookGroup"),
            ], firstNumber: 4);
        });
    }

    /// <summary>
    /// Unity로 내보낼 때 원본에서 찾지 못한 그림이 있으면 뜨는 창(예시: wolf.chickxel은 엔진 없는 레이어 아틀라스를 Unity로 바꾸고 Weapon 하나는 원본과 달라 애니메이션 쪽으로,
    /// shield.chickxel은 쓸 내보내기가 없어 새로 만들고, hat.chickxel은 이미 Unity로 내보낸 그림을 그대로 씀):
    /// ⑩ 원본에 내보내기를 고르면 ⑪ 여기에 모으기를 고르면 ⑫ 원본 그대로 쓰는 파일 ⑬ 원본에 내보내기 단추.
    /// </summary>
    [Shot("animation-export-unity")]
    public static void ExportUnitySources(ShotKit k)
    {
        var main = k.Main();
        var editor = AppAssembly.GetType("Chickxel.App.AnimationEditor", throwOnError: true)!;
        const System.Reflection.BindingFlags Nested = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        var docType = editor.GetNestedType("SourceDoc", Nested)!;
        var actionType = editor.GetNestedType("SourceAction", Nested)!;
        var stepType = editor.GetNestedType("SourceStep", Nested)!;
        var dir = Path.Combine(k.WorkDir, "Assets");
        object Doc(string name, bool open) => Activator.CreateInstance(docType, Path.Combine(dir, name), new SpriteProject(8, 8), open)!;
        System.Collections.IList List(object doc, string property) => (System.Collections.IList)docType.GetProperty(property)!.GetValue(doc)!;
        object Action(string step, string file)
            => Activator.CreateInstance(actionType, Enum.Parse(stepType, step), -1, null, (IReadOnlyList<string>)[Path.Combine(dir, file)])!;
        var wolf = Doc("wolf.chickxel", open: true);
        List(wolf, "Actions").Add(Action("Convert", "wolf_parts.png"));
        List(wolf, "Changed").Add("Weapon");
        var shield = Doc("shield.chickxel", open: false);
        List(shield, "Actions").Add(Action("Create", "shield_parts.png"));
        var hat = Doc("hat.chickxel", open: false);
        List(hat, "Reused").Add(Path.Combine(dir, "hat_parts.png"));
        var docs = (System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(docType))!;
        foreach (var d in new[] { wolf, shield, hat }) docs.Add(d);
        var dialog = (DialogBase)Activator.CreateInstance(AppAssembly.GetType("Chickxel.App.UnitySourceDialog", throwOnError: true)!,
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance, null,
            [docs, "wolf", (IReadOnlyList<string>)["Weapon"], (IReadOnlyList<string>)["Legs", "Body", "Head", "Weapon", "Shield"]], null)!;
        k.Dialog(() => dialog.ShowDialog(main), d =>
        {
            var groups = ShotKit.All<GroupBox>(d).Where(g => g.IsEffectivelyVisible).ToList();
            var ok = ShotKit.All<Button>(d).First(x => x.Content as string == UiStrings.Anim_UnitySourceExport);
            k.Save(d, "animation-export-3", marks: [groups[0], groups[1], groups[2], ok], firstNumber: 10);
        });
    }

    /// <summary>내보내기 창의 Unity 줄 + 칼 궤적 VFX가 있는 장면: ⑭ VFX 묶음(방식 칸 · 정보박스 · 안내 줄).</summary>
    [Shot("animation-export-vfx")]
    public static void ExportVfx(ShotKit k)
    {
        var (main, ed, scene) = Open(k, frame: 12, files: false);
        AddSwordTrail(scene);
        ShotKit.Call(ed, "RefreshAll");
        scene.Exports.Add(new AnimExportEntry { Kind = AnimExportKind.Unity, Name = "wolf" });
        var dialog = (Window)Activator.CreateInstance(AppAssembly.GetType("Chickxel.App.AnimationExportDialog", throwOnError: true)!, ed)!;
        var show = dialog.GetType().GetMethod("ShowDialog", [typeof(Visual)])!;
        k.Dialog(() => show.Invoke(dialog, [main]), d =>
        {
            ShotKit.Pump(1200);
            k.Save(d, "animation-export-4", marks: [ShotKit.Get<Control>(d, "_vfxGroup")], firstNumber: 14);
        });
    }
}
