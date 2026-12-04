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

    /// <summary>예시 문서를 열고 애니메이션 탭을 연 뒤 그 문서를 레이어 그대로 넣고 키를 둔다. 고른 오브젝트 = <paramref name="select"/>, 프레임 = <paramref name="frame"/>.</summary>
    private static (MainForm Main, Window Ed, AnimScene Scene) Open(ShotKit k, string? select = "Weapon", int frame = 10, Action? settings = null, int height = 900)
    {
        var path = PartsSample.Build(k);
        App.Settings.FilesVisible = true;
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
        k.Settle(400);
        return (main, ed, scene);
    }

    private static AnimObject Obj(AnimScene scene, string name) => scene.Objects.First(o => o.Name == name);

    /// <summary>키: Character가 오른쪽으로 깡충(X 천천히 시작·멈춤, Y 위로 갔다 내려옴), Head 까딱, Weapon 휘두르기(지나쳤다 돌아옴).</summary>
    private static void Keys(AnimScene scene)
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
        Key("Character", AnimProperty.PositionX, AnimEase.EaseInOut, (0, -24), (24, 24));
        Key("Character", AnimProperty.PositionY, AnimEase.EaseOut, (0, 0), (12, -10), (24, 0));
        Obj(scene, "Character").Tracks[AnimProperty.PositionY].Set(new AnimKey(12, Obj(scene, "Character").Tracks[AnimProperty.PositionY].At(12)!.Value.Value, AnimEase.EaseIn));
        Key("Head", AnimProperty.RotationZ, AnimEase.EaseInOut, (0, 0), (12, -8), (24, 0));
        Key("Weapon", AnimProperty.RotationZ, AnimEase.BackOut, (0, 0), (8, 40), (16, -50), (24, 0));
    }

    private static Control Stage(Window ed) => ShotKit.Get<Control>(ed, "_stage");
    private static Control Timeline(Window ed) => ShotKit.Get<Control>(ed, "_timeline");
    private static Control Hierarchy(Window ed) => ShotKit.Get<Control>(ed, "_hierarchy");

    /// <summary>창 좌표 사각형 여럿을 모두 담는 사각형.</summary>
    private static Rect Union(Visual top, params Control[] controls)
        => controls.Select(c => ShotKit.Bounds(c, top)).Aggregate((a, b) => a.Union(b));

    /// <summary><paramref name="root"/> 안에서 글자가 <paramref name="text"/>인 단추(보이는 것).</summary>
    private static Control ButtonWithText(Visual root, string text)
        => ShotKit.All<TextBlock>(root).First(t => t.Text == text && t.IsEffectivelyVisible)
            .GetVisualAncestors().OfType<Button>().First();

    /// <summary>애니메이션 화면 전체의 뿌리(단추 줄까지 — 본 창 탭 안에 넣은 내용).</summary>
    private static Control Root(Window ed) => (Control)ShotKit.Get<Control>(ed, "_shell").Parent!;

    /// <summary>계층 목록 <paramref name="o"/> 줄의 창 좌표(줄 차례 = 장면 나무 차례 — 모두 펼친 상태).</summary>
    private static Rect HierarchyRow(Window ed, MainForm main, AnimScene scene, AnimObject o)
    {
        int row = scene.Tree().FindIndex(t => t.Object == o);
        var b = ShotKit.Bounds(Hierarchy(ed), main);
        return new Rect(b.X, b.Y + row * 22, b.Width, 22);
    }

    private static int Depth(AnimScene scene, AnimObject o) => scene.Tree().First(t => t.Object == o).Depth;

    // ───────────── 화면 구성 ─────────────

    /// <summary>애니메이션 탭 전체: ① 탭 ② 가져오기 칸 ③ 오브젝트 계층 ④ 무대 도구 막대 ⑤ 옵션 막대 ⑥ 장면 ⑦ 재생 줄 ⑧ 타임라인 ⑨ 인스펙터 ⑩ 파일 단추.</summary>
    [Shot("animation-screen")]
    public static void Screen(ShotKit k)
    {
        var (main, ed, _) = Open(k);
        var stage = Stage(ed);
        var stageHost = (DockPanel)stage.Parent!;
        var bottom = ShotKit.Get<DockPanel>(ed, "_bottom");
        var browser = ShotKit.Get<Control>(ed, "_browser");
        var importPane = browser.GetVisualAncestors().OfType<DockPanel>().First(d => d.Children.OfType<StackPanel>().Any());
        var hierarchyPane = Hierarchy(ed).GetVisualAncestors().OfType<DockPanel>().First();
        var inspector = ShotKit.Get<Control>(ed, "_objectPanel").GetVisualAncestors().OfType<ScrollViewer>().First();
        var newButton = ButtonWithText(Root(ed), UiStrings.Anim_New);
        var saveAs = ButtonWithText(Root(ed), UiStrings.Anim_SaveAs);
        k.Save(main, "animation-screen", marks:
        [
            (Control)ShotKit.Call(main, "WorkspaceTabOf", Workspace)!,
            ShotKit.Bounds(importPane, main).Deflate(2),
            ShotKit.Bounds(hierarchyPane, main).Deflate(2),
            stageHost.Children[0],
            stageHost.Children[1],
            ShotKit.Bounds(stage, main).Deflate(4),
            bottom.Children[0],
            Timeline(ed),
            ShotKit.Bounds(inspector, main).Deflate(2),
            Union(main, newButton, saveAs).Inflate(3),
        ]);
    }

    // ───────────── 그림 넣기 ─────────────

    /// <summary>가져오기 칸(열린 문서)과 계층 위 '그림 넣기' 메뉴: ① 파일 ② 열린 문서 ③ 넣기 ④ 새로 고침 ⑤ 그림 넣기.</summary>
    [Shot("animation-add")]
    public static void Add(ShotKit k)
    {
        var (main, ed, _) = Open(k, height: 600);
        var browser = ShotKit.Get<Control>(ed, "_browser");
        var importPane = browser.GetVisualAncestors().OfType<DockPanel>().First(d => d.Children.OfType<StackPanel>().Any());
        var head = importPane.Children.OfType<StackPanel>().First();
        var toggles = head.Children.OfType<ToggleButton>().ToList();
        k.Click(toggles[1]);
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
            toggles[0], toggles[1], addDoc, refresh, add,
        ]);
    }

    // ───────────── 오브젝트 계층 ─────────────

    /// <summary>계층 목록과 줄 우클릭 메뉴: ① 줄 단추 ② 같은 파일 색 띠 ③ 그림 없는 오브젝트 ④ 펼침 화살표 ⑤ 숨긴 오브젝트의 눈 ⑥ 고른 줄.</summary>
    [Shot("animation-hierarchy")]
    public static void HierarchyShot(ShotKit k)
    {
        var (main, ed, scene) = Open(k);
        var weapon = Obj(scene, "Weapon");
        var character = Obj(scene, "Character");
        var head = Obj(scene, "Head");
        var legs = Obj(scene, "Legs");
        var gear = Obj(scene, "Gear");
        var hierarchy = Hierarchy(ed);
        var pane = hierarchy.GetVisualAncestors().OfType<DockPanel>().First();
        var duplicate = pane.GetVisualDescendants().OfType<Button>().First(b => ToolTip.GetTip(b) as string == UiStrings.Anim_Duplicate);
        var remove = pane.GetVisualDescendants().OfType<Button>().First(b => ToolTip.GetTip(b) as string == UiStrings.Anim_Remove);
        // 숨긴 오브젝트는 눈(꺼짐)이 늘 보인다
        head.Visible = false;
        ShotKit.Call(ed, "RefreshAll");
        var weaponRow = HierarchyRow(ed, main, scene, weapon);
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
        var b = ShotKit.Bounds(pane, main);
        var crop = new Rect(b.X, b.Y, b.Width, weaponRow.Bottom + 40 - b.Y);
        if (menu is not null) crop = crop.Union(ShotKit.Bounds(menu, main).Inflate(6));
        k.Save(main, "animation-hierarchy", crop: crop, marks:
        [
            Union(main, duplicate, remove).Inflate(2),
            new Rect(legsRow.X - 1, legsRow.Y, 6, weaponRow.Bottom - legsRow.Y),
            new Rect(characterRow.X + ContentX(character) + 12, characterRow.Y + 1, 20, 20),
            new Rect(gearRow.X + ContentX(gear) - 3, gearRow.Y + 2, 18, 18),
            new Rect(headRow.X + 1, headRow.Y + 1, 20, 20),
            new Rect(weaponRow.X + ContentX(weapon) + 12, weaponRow.Y + 1, 90, 20),
        ]);
    }

    // ───────────── 키와 인스펙터 ─────────────

    /// <summary>인스펙터(Weapon, 8프레임): ① 키 마름모 ② 위치 묶음의 로컬·글로벌 단추 ③ 부모 ④ 피벗 단추.</summary>
    [Shot("animation-keys")]
    public static void KeysShot(ShotKit k)
    {
        // 인스펙터가 길어 피벗 단추까지 보이게 창을 높인다
        var (main, ed, _) = Open(k, frame: 8, height: 1120);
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
        var (main, ed, scene) = Open(k, select: "Head", frame: 9);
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
        var stageHost = (DockPanel)stage.Parent!;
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
        var stageHost = (DockPanel)stage.Parent!;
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

    /// <summary>옵션 막대와 이동 스냅 간격 팝업: ① 스냅 단추 ② 간격 화살표 ③ 간격 팝업.</summary>
    [Shot("animation-snap")]
    public static void Snap(ShotKit k)
    {
        var (main, ed, _) = Open(k, settings: () =>
        {
            App.Settings.AnimSnapMove = true;
            App.Settings.AnimSnapRotate = true;
        });
        var stageHost = (DockPanel)Stage(ed).Parent!;
        var bar = stageHost.Children[1];
        var row = (StackPanel)((Border)bar).Child!;
        var groups = row.Children.OfType<StackPanel>().ToList();
        // groups[0] = 배경 그림, 1~3 = 이동·회전·크기 스냅
        var toggles = groups.Skip(1).Select(g => g.Children.OfType<ToggleButton>().First()).ToList();
        var arrow = groups[3].Children.OfType<Button>().First(b => b is not ToggleButton);
        k.Click(toggles[0], MouseButton.Right);
        k.Settle(300);
        var popup = ShotKit.OpenPopups.LastOrDefault()?.Child as Control;
        var b = ShotKit.Bounds(bar, main);
        var marks = new List<Mark> { Union(main, toggles.ToArray()).Inflate(2), arrow };
        if (popup is not null) marks.Add(ShotKit.Bounds(popup, main));
        k.Save(main, "animation-snap", crop: new Rect(b.X, b.Y - 4, b.Width, 150), marks: marks);
    }

    /// <summary>배경 그림을 깐 장면과 배경 그림 팝업: ① 배경 그림 단추 ② 팝업.</summary>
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
        var stageHost = (DockPanel)Stage(ed).Parent!;
        var row = (StackPanel)((Border)stageHost.Children[1]).Child!;
        var toggle = row.Children.OfType<StackPanel>().First().Children.OfType<ToggleButton>().First();
        k.Click(toggle, MouseButton.Right);
        k.Settle(300);
        var popup = ShotKit.OpenPopups.LastOrDefault()?.Child as Control;
        var marks = new List<Mark> { toggle };
        if (popup is not null) marks.Add(ShotKit.Bounds(popup, main));
        k.Save(main, "animation-backdrop", crop: ShotKit.Bounds(stageHost, main), marks: marks);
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
        var (main, ed, scene) = Open(k);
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
        // 키 우클릭 메뉴는 마우스 자리에 뜬다
        k.Hover(main, new Point(KeyX(8), keysRect.Center.Y));
        ShotKit.Call(timeline, "ShowKeyMenu");
        k.Settle(300);
        var menu = ShotKit.OpenPopups.LastOrDefault()?.Child as Control;
        var crop = bottom;
        var marks = new List<Mark>();
        if (menu is not null)
        {
            crop = crop.Union(ShotKit.Bounds(menu, main).Inflate(6));
            marks.Add(ShotKit.Bounds(menu, main));
        }
        k.Save(main, "animation-timeline-2", crop: crop, marks: marks, firstNumber: 5);
    }

    /// <summary>그래프 보기: Character 위치 X·Y와 Weapon 회전 Z 곡선. ① 그래프 단추 ② 값 이름(색 막대) ③ 곡선.</summary>
    [Shot("animation-graph")]
    public static void Graph(ShotKit k)
    {
        var (main, ed, scene) = Open(k, select: "Character");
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
    }

    // ───────────── 재생 줄 ─────────────

    /// <summary>재생 줄과 시계 풍선: ① 처음·앞 키·재생·다음 키·끝 ② 반복 ③ 부드럽게 ④ 프레임 ⑤ 시계 ⑥ 그래프 ⑦ 넓히기 ⑧ 풍선.</summary>
    [Shot("animation-playback")]
    public static void Playback(ShotKit k)
    {
        var (main, ed, _) = Open(k);
        var bottom = ShotKit.Get<DockPanel>(ed, "_bottom");
        var transport = (WrapPanel)bottom.Children[0];
        var c = transport.Children.Cast<Control>().ToList();
        var timing = ShotKit.Get<Control>(ed, "_timing");
        k.Click(timing);
        k.Settle(300);
        var popup = ShotKit.OpenPopups.LastOrDefault()?.Child as Control;
        var marks = new List<Mark>
        {
            Union(main, c[0], c[4]).Inflate(2),
            c[5], c[6],
            Union(main, c[8], c[9]).Inflate(2),
            timing,
            ShotKit.Get<Control>(ed, "_graph"),
            ShotKit.Get<Control>(ed, "_wide"),
        };
        if (popup is not null) marks.Add(ShotKit.Bounds(popup, main));
        var b = ShotKit.Bounds(transport, main);
        var top = popup is not null ? Math.Min(b.Y, ShotKit.Bounds(popup, main).Y) - 6 : b.Y;
        k.Save(main, "animation-playback", crop: new Rect(b.X, top, b.Width, b.Bottom - top + 4), marks: marks);
    }

    // ───────────── 내보내기 ─────────────

    /// <summary>오브젝트를 고르지 않은 인스펙터와 단추 줄 오른쪽: ① 장면 ② 게임 엔진으로 내보내기 단추(단추 줄) ③ 그림으로 만들기.</summary>
    [Shot("animation-export")]
    public static void Export(ShotKit k)
    {
        // 창을 낮춰 인스펙터 아래 빈 곳을 줄인다(인스펙터와 단추 줄을 한 장에 담음)
        var (main, ed, _) = Open(k, select: null, height: 560);
        var panel = (StackPanel)ShotKit.Get<Control>(ed, "_objectPanel").Parent!;
        var boxes = panel.Children.Where(c => c.IsVisible).ToList();
        var engine = (Control)ButtonWithText(Root(ed), UiStrings.Anim_ExportUnity).Parent!;
        var u = Union(main, [.. boxes, engine]);
        var b = new Rect(u.X - 4, u.Y - 14, u.Width + 8, u.Height + 18);
        k.Save(main, "animation-export", crop: b, marks: [boxes[0], engine, boxes[1]]);
    }
}
