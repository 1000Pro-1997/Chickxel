using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Chickxel.App;
using Chickxel.App.Localization;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using static GuideShots.PartsSample;

namespace GuideShots;

/// <summary>레이어 나무 · 스킨 장(parts-*) 그림. 번호는 쪽(h3)마다 이어진다 — 가이드 글의 ①②…와 같은 순서.</summary>
internal static class PartsShots
{
    // ───────────── 레이어 나무 · 만들기 · 타임라인 ─────────────

    [Shot("parts-concept")]
    public static void Concept(ShotKit k)
    {
        var main = Open(k);
        int g = Index(main, GroupName), head = Index(main, "Head"), legs = Index(main, "Legs");
        // ① 부모 레이어 행 ② 자식 레이어 행 ③ 레이어 크기 ④ 프레임마다 그림 ⑤ 프레임 안 위치(캔버스의 Head 테두리)
        k.SaveArea([Canvas(main), Timeline(main)], pad: 2, marks:
        [
            RowRect(main, g), ChildRows(main, head, legs), SizeRect(main, head).Inflate(4),
            CellsRect(main, head, 0, 3), PartOnCanvas(main, Layer(main, "Head")),
        ]);
    }

    [Shot("parts-create")]
    public static void Create(ShotKit k)
    {
        var main = Open(k);
        // ① 새 빈 레이어 ② 새 자식 레이어… (프레임·레이어 메뉴)
        var newEmpty = OpenCommandMenu(k, main, "새 빈 레이어");
        var newChild = CommandItem(main, "새 자식 레이어…");
        SaveTopMenu(k, main, "parts-create", [newEmpty, newChild], 1);
        CloseMenus(k, main);
        // ③ 새 빈 레이어 ④ 새 자식 레이어… (레이어 우클릭 > 새로 만들기)
        int g = Index(main, GroupName);
        RightClickRow(k, main, g);
        MenuItemByText(UiStrings.Timeline_NewMenu).IsSubMenuOpen = true;
        k.Settle(300);
        SaveMenu(k, main, "parts-create-2", g,
            [MenuItemByText(UiStrings.S_TimelinePanel_ShowLayerMenu_13B10F0946), MenuItemByText(UiStrings.S_TimelinePanel_ShowLayerMenu_804EB6B1D9)], 3);
        CloseMenus(k, main);
        // ⑤ 이름 ⑥ 크기 (새 자식 레이어 창 — 앱의 F1 도움말이 parts-create-3의 ⑤⑥을 가리킨다)
        k.Dialog(() => k.Command("프레임·레이어/새 자식 레이어…"), w =>
        {
            var name = ShotKit.All<TextBox>(w).First();
            name.Text = "Arm";
            name.SelectionStart = name.SelectionEnd = name.CaretIndex = 3;
            ShotKit.Pump(200);
            var size = AfterLabel(w, (Panel)ShotKit.Get<Control>(w, "_size").Parent!);
            k.Save(w, "parts-create-3", marks: [name, size], firstNumber: 5);
        });
    }

    [Shot("parts-timeline")]
    public static void TimelineView(ShotKit k)
    {
        var main = Open(k);
        // 장비는 접어 둔다(접힌 부모 칸 = 자식까지 합친 썸네일).
        ShotKit.Call(Timeline(main), "ToggleCollapsed", Index(main, GearName));
        // 접는 애니메이션 끝까지(헤드리스에서는 타임라인 애니메이션 틱을 직접 돌림)
        for (int i = 0; i < 30; i++)
        {
            ShotKit.Call(Grid(main), "OnAnimTick", null, EventArgs.Empty);
            k.Settle(16);
        }
        k.Settle(300);
        int g = Index(main, GroupName), gear = Index(main, GearName), head = Index(main, "Head"), legs = Index(main, "Legs");
        var tl = Timeline(main);
        var b = ShotKit.Bounds(tl, main);
        var crop = new Rect(b.X, b.Y, Math.Min(b.Width, 520), b.Height);
        var row = RowRect(main, g);
        var children = ChildRows(main, head, legs);
        // ① 접기 삼각형 ② 접힌 부모의 합친 썸네일 ③ 자식 행(안내선·들여쓰기·크기) ④ 스킨 칩 ⑤ 보이기·잠금
        k.Save(main, crop: crop, marks:
        [
            ToggleRect(main, g).Inflate(6), CellsRect(main, gear, 0, 3), children, ChipRect(main, g),
            new Rect(row.X + 4, row.Y + 3, 44, 30),
        ]);
    }

    // ───────────── 배치(빈 레이어 선택) · 그리기(자기 크기가 있는 레이어 선택) ─────────────

    [Shot("parts-arrange")]
    public static void Arrange(ShotKit k)
    {
        var main = Open(k, height: 1300);
        var head = Layer(main, "Head");
        var body = Layer(main, "Body");
        var legs = Layer(main, "Legs");
        // 칠하는 도구(기본 연필)는 부모에 그리므로 부위를 고르는 선택 도구로. Head 클릭 = 고른 부위(파란 실선), Legs 위에 마우스 = 점선 + 이름
        k.Command("도구/사각 선택");
        k.Settle(250);
        k.Click(main, CanvasPoint(main, head.PartRect.X + head.PartRect.Width / 2.0, head.PartRect.Y + 8));
        k.Hover(main, CanvasPoint(main, legs.PartRect.X + legs.PartRect.Width / 2.0, legs.PartRect.Bottom - 4), 400);
        var tl = CanvasPoint(main, 0, 0);
        var br = CanvasPoint(main, CanvasW, CanvasH);
        // 이름표(테두리 위)까지 담고 번호가 이름표를 가리지 않게 넉넉히
        var hover = PartOnCanvas(main, legs);
        hover = hover.Union(new Rect(hover.X, hover.Y - 22, 90, 22)).Inflate(10);
        var (bx, by) = body.Pivot.ToLocalPixel(body.PartSize.Width, body.PartSize.Height);
        var pivot = Ctx(main).Pivot.ToLocalPixel(CanvasW, CanvasH);
        // ① 마우스 올린 부위 ② 고른 부위 ③ 부위 피벗(파랑) ④ 그룹 피벗(주황 — 피벗 도구 대상 = 지금 레이어인 그룹)
        k.Save(main, crop: new Rect(tl, br).Inflate(new Thickness(160, 30)), marks:
        [
            hover, PartOnCanvas(main, head), Around(CanvasPoint(main, body.PartOffset.X + bx, body.PartOffset.Y + by), 10),
            Around(CanvasPoint(main, pivot.X, pivot.Y), 12),
        ]);
    }

    /// <summary>
    /// 그룹 화면 + 이동 도구: 부위 하나가 아니라 그룹 전체를 옮긴다. ⑤ 그룹 영역(파란 실선 + 이름·크기·위치) ⑥ 그룹 피벗 자리의 이동 손잡이.
    /// </summary>
    [Shot("parts-arrange-move")]
    public static void ArrangeMove(ShotKit k)
    {
        var main = Open(k, height: 1300);
        k.Command("도구/이동");
        k.Settle(250);
        k.Hover(main, new Point(5, 600), 300);
        var group = Layer(main, GroupName);
        var canvas = Canvas(main);
        var c = canvas.TranslatePoint((Point?)ShotKit.Call(canvas, "MoveGizmoCenter") ?? throw new InvalidOperationException("no move gizmo"), main)!.Value;
        var tl = CanvasPoint(main, 0, 0);
        var br = CanvasPoint(main, CanvasW, CanvasH);
        var area = PartOnCanvas(main, group);
        area = area.Union(new Rect(area.X, area.Y - 22, 200, 22));
        k.Save(main, crop: new Rect(tl, br).Inflate(new Thickness(160, 40)), marks:
        [
            area.Inflate(6), new Rect(c.X - 14, c.Y - 96, 104, 110),
        ], firstNumber: 5);
    }

    [Shot("parts-draw")]
    public static void Draw(ShotKit k)
    {
        var main = Open(k);
        int head = Index(main, "Head");
        var part = Layer(main, "Head");
        Select(k, main, "Head");
        ShotKit.Call(Canvas(main), "FitToWindow");
        k.Command("보기/축소");
        k.Command("보기/축소");
        k.Settle(300);
        var canvas = ShotKit.Bounds(Canvas(main), main);
        var tl = ShotKit.Bounds(Timeline(main), main);
        var crop = new Rect(canvas.X, canvas.Y, canvas.Width, tl.Bottom - canvas.Y);
        // ① 고른 부위 행 ② 자기 크기로 보이는 부위(부위 모드라 캔버스 좌표 = 부위 안 좌표)
        var own = new Rect(CanvasPoint(main, 0, 0), CanvasPoint(main, part.PartSize.Width, part.PartSize.Height));
        k.Save(main, crop: crop, marks: [RowRect(main, head), own]);
        // ③ 프레임·레이어 > 부위 크기…
        var resize = OpenCommandMenu(k, main, "부위 크기");
        SaveTopMenu(k, main, "parts-draw-2", [resize], 3);
        CloseMenus(k, main);
        // ④ 크기… ⑤ 위치… (부위 우클릭)
        RightClickRow(k, main, head);
        var size = MenuItemStarting(UiStrings.S_TimelinePanel_ShowLayerMenu_66BE4C8AA7);
        var pos = MenuItemStarting(UiStrings.S_TimelinePanel_ShowLayerMenu_73BDC86998);
        SaveMenu(k, main, "parts-draw-3", head, [size, pos], 4);
        CloseMenus(k, main);
        // ⑥ 기준점 9방향 (부위 크기 창)
        k.Dialog(() => ShotKit.Call(Timeline(main), "ResizePartAt", head), w =>
        {
            ShotKit.Pump(200);
            k.Save(w, "parts-draw-4", marks: [ShotKit.Get<Control>(w, "_anchor")], firstNumber: 6);
        });
        // ⑦ 피벗 도구·9-slice 도구 (도구 막대 아래쪽)
        var slots = ShotKit.Get<List<ToolSlotButton>>(main, "_toolSlots");
        var pivotSlot = slots.First(s => s.Contains(ToolKind.Pivot));
        var sliceSlot = slots.First(s => s.Contains(ToolKind.Slice));
        var p0 = ShotKit.Bounds(pivotSlot, main);
        var s0 = ShotKit.Bounds(sliceSlot, main);
        var area = new Rect(0, p0.Y - 120, p0.Right + 10, s0.Bottom + 12 - (p0.Y - 120));
        // 번호가 피벗 도구 아이콘을 가리지 않게 테두리를 위로 늘린다.
        var tools = p0.Union(s0);
        k.Save(main, "parts-draw-5", crop: area, marks: [new Rect(tools.X, tools.Y - 16, tools.Width, tools.Height + 16)], firstNumber: 7);
    }

    // ───────────── 레이어 효과의 적용 대상 ─────────────

    [Shot("parts-effects")]
    public static void EffectScope(ShotKit k)
    {
        // 자식이 있는 Character에 "자식까지 합친 그림" 외곽선
        var main = Open(k, p => p.SetLayerEffects(p.IndexOf(p.Layers.First(l => l.Name == GroupName)),
            [new OutlineEffect { Color = new Color32(255, 214, 90), IncludeChildren = true }]));
        int g = Index(main, GroupName);
        k.Dialog(() => ShotKit.Call(Timeline(main), "EditLayerEffects", g, 0, null, null), w =>
        {
            ShotKit.Pump(600);
            var scope = ShotKit.All<Chickxel.App.TabStrip>(w).First(t => ShotKit.All<TextBlock>(t).Any(x => x.Text == UiStrings.LayerEffects_ScopeOwn));
            // ① 적용 대상(이 레이어만 | 자식까지 합친 그림)
            k.Save(w, marks: [ShotKit.Bounds(scope, w).Inflate(5)]);
        }, settleMs: 700);
    }

    // ───────────── 자동 배치 ─────────────

    [Shot("parts-auto-layout")]
    public static void AutoLayout(ShotKit k)
    {
        // 가로로 늘어놓을 자리가 있도록 캔버스를 넓히고, 장비 그룹은 숨긴다.
        var main = Open(k, p =>
        {
            p.ResizeCanvas(136, CanvasH, Anchor.MiddleLeft);
            p.SetLayerProperties(p.IndexOf(p.Layers.First(l => l.Name == GearName)), visible: false);
        });
        int g = Index(main, GroupName);
        var group = Layer(main, GroupName);
        // ① 그룹 우클릭 > 자동 배치…
        RightClickRow(k, main, g);
        SaveMenu(k, main, "parts-auto-layout", g, [MenuItemByText(UiStrings.S_TimelinePanel_ShowLayerMenu_E476AEFAC3)], 1);
        CloseMenus(k, main);
        // ② 미리 보기 ③ 적용, ④~⑩ 설정 표의 줄 순서
        GroupLayout? layout = null;
        k.Dialog(() => ShotKit.Call(Timeline(main), "EditChildLayout", g), w =>
        {
            ShotKit.Pump(300);
            layout = ((GroupLayoutDialog)w).Layout;
            var rows = ShotKit.Get<Panel>(w, "Body").Children;
            var preview = (Control)ShotKit.Get<Control>(w, "_preview").GetVisualParent()!;
            var apply = ShotKit.FindText(w, "Apply", ancestorControl: true);
            Rect Field(int i) => AfterLabel(w, (Panel)rows[i]);
            k.Save(w, "parts-auto-layout-2", marks:
            [
                preview, apply, Field(1), Field(2), Field(3), Field(4), Field(5), Field(6), ShotKit.Get<Control>(w, "_includeHidden"),
            ], firstNumber: 2);
        });
        Ctx(main).SetChildLayout(group, layout);
        k.Settle(300);
        ShotKit.Call(Canvas(main), "FitToWindow");
        k.Settle(300);
        var canvas = ShotKit.Bounds(Canvas(main), main);
        var tl = ShotKit.Bounds(Timeline(main), main);
        var crop = new Rect(canvas.X, canvas.Y, canvas.Width, tl.Bottom - canvas.Y);
        // ⑪ 마름모 표시
        k.Save(main, "parts-auto-layout-3", crop: crop, marks: [BadgeRect(main, g).Inflate(new Thickness(6, 4))], firstNumber: 11);
    }

    // ───────────── 내보내기 ─────────────

    [Shot("parts-export")]
    public static void Export(ShotKit k)
    {
        var main = Open(k);
        OpenSheetSettings(k, w =>
        {
            // 왼쪽 설정이 한눈에 다 보이게 창을 키운다.
            w.Height = 1520;
            ShotKit.Pump(800);
            ScrubPaths(k, w);
            // 형식 묶음(게임 엔진 등)이 길어 아래 묶음이 창 밖으로 밀리므로, 파일 묶음을 접고 공통 묶음이 칸 맨 위에 오게 스크롤한다.
            SectionStarting(w, "Files").IsExpanded = false;
            ShotKit.Pump(400);
            var commonBox = SectionStarting(w, "Common");
            var sv = commonBox.GetVisualAncestors().OfType<ScrollViewer>().First();
            if (commonBox.TranslatePoint(default, sv) is { } at) sv.Offset = new Vector(sv.Offset.X, Math.Max(0, sv.Offset.Y + at.Y - 4));
            ShotKit.Pump(500);
            var frames = SectionStarting(w, "Frame sheet");
            var parts = Section(w, UiStrings.S_UnityExportDialog_UnityExportDialog_B18F4A0368);
            var output = (Control)ShotKit.All<TextBlock>(w).First(t => t.Text == UiStrings.S_UnityExportDialog_BuildCommonBlock_FE8EEAD4AB && t.IsEffectivelyVisible).GetVisualParent()!;
            var name = ShotKit.All<TextBox>(parts).First();
            var common = (Control)SectionStarting(w, "Common").Header!;
            // ① 프레임 시트 ② 부위 아틀라스 ③ 내보낼 결과 ④ 부위 아틀라스 이름 ⑤ 공통 설정
            var pad = new Thickness(10, 3);
            k.Save(w, marks: [frames, parts, ShotKit.Bounds(output, w).Inflate(pad), ShotKit.Bounds(name, w).Inflate(6), ShotKit.Bounds(common, w).Inflate(pad)]);
        });
    }

    // ───────────── 스킨 ─────────────

    [Shot("parts-skins")]
    public static void Skins(ShotKit k)
    {
        var main = Open(k);
        int body = Index(main, "Body");
        int gear = Index(main, GearName), weapon = Index(main, "Weapon");
        var area = ShotKit.Bounds(Canvas(main), main).Union(ShotKit.Bounds(Timeline(main), main)).Inflate(2);
        // ① Body의 지금 스킨 ② 위에 겹치는 다른 레이어(Gear·Weapon). 비어 있는 스킨 칸은 첫 스킨에서 빌려오지 않는다.
        k.Save(main, crop: area, marks: [ChipRect(main, body), RowRect(main, gear).Union(RowRect(main, weapon))]);

        // ③ Character 행 ④ 스킨 추가 하위 메뉴(빈 스킨… · 지금 그림 복제… · 자식까지…) (Character 우클릭)
        int g = Index(main, GroupName);
        RightClickRow(k, main, g);
        MenuItemByText(UiStrings.Timeline_AddSkinToLayer).IsSubMenuOpen = true;
        k.Settle(400);
        var sub = new[] { UiStrings.S_TimelinePanel_SkinMenuItems_B0E982373D, UiStrings.Timeline_AddSkinToLayer_Copy, UiStrings.Timeline_AddSkinToSubtree }
            .Select(t => InTop(main, MenuItemByText(t))).Aggregate((a, b) => a.Union(b));
        var rowRect = RowRect(main, g);
        var menuArea = rowRect.Union(OpenPopupsRect(main) ?? sub);
        k.Save(main, "parts-skins-2", crop: menuArea.Inflate(12), marks: [rowRect, sub.Inflate(4)], firstNumber: 3);
        CloseMenus(k, main);
    }

    [Shot("parts-per-part")]
    public static void PerPart(ShotKit k)
    {
        // 미리보기 스킨 줄이 두 줄 안에 다 보이게 오른쪽 칸을 넓힌다.
        App.Settings.RightWidth = 760;
        App.Settings.SkinMenuPreview = false;
        var main = Open(k);
        var ctx = Ctx(main);
        var head = Layer(main, "Head");
        int hi = Index(main, "Head"), bi = Index(main, "Body");
        // 몸은 knight 그대로, 머리 레이어만 zombie
        ctx.SetActiveSkin(head, head.Skins.First(s => s.Name == "zombie"));
        k.Settle(300);
        var canvas = ShotKit.Bounds(Canvas(main), main);
        var tl = ShotKit.Bounds(Timeline(main), main);
        var crop = new Rect(canvas.X, canvas.Y, canvas.Width, tl.Bottom - canvas.Y);
        // ① Head의 스킨 ② 캔버스의 Head(초록 얼굴) ③ Body의 스킨(knight 그대로)
        k.Save(main, crop: crop, marks: [ChipRect(main, hi), PartOnCanvas(main, head).Inflate(4), ChipRect(main, bi)]);

        // ④ 스킨 목록 ⑤ 미리보기로 보기 ⑥ 스킨 설정… (Head 스킨 칩을 누른 메뉴)
        k.Click(main, ChipRect(main, hi).Center, settleMs: 450);
        var settings = MenuItemByText(UiStrings.S_TimelinePanel_SkinMenuItems_B61606E9A0);
        var previewToggle = MenuItemByText(UiStrings.Timeline_SkinMenuPreview);
        var choices = OpenMenuItems().Where(m => m.IsVisible && !ReferenceEquals(m, settings) && !ReferenceEquals(m, previewToggle)).Select(m => InTop(main, m)).Aggregate((a, b) => a.Union(b));
        var menu = OpenPopupsRect(main) ?? throw new InvalidOperationException("skin chip menu did not open");
        k.Save(main, "parts-per-part-2", crop: RowRect(main, hi).Union(menu).Inflate(14), marks: [choices, InTop(main, previewToggle), InTop(main, settings)], firstNumber: 4);
        CloseMenus(k, main);

        // ⑦ 스킨 프리셋 상자 ⑧ 레이어마다 스킨 상자(Head) ⑨ 설정… (미리보기 아래 스킨 줄)
        var preview = Preview(main);
        var row = ShotKit.Get<Panel>(preview, "_skins").Children;
        var presetBox = row.OfType<ComboBox>().First();
        var headItem = row.First(c => ShotKit.All<TextBlock>(c).Any(t => t.Text == "Head"));
        var manage = row.OfType<Button>().Last();
        k.SaveControl(preview, "parts-per-part-3", pad: 2, marks: [presetBox, headItem, manage], firstNumber: 7);

        // ⑩ 스킨: zombie 하위 메뉴 (Head 우클릭)
        RightClickRow(k, main, hi);
        var skin = MenuItemStarting(UiStrings.S_TimelinePanel_ShowLayerMenu_07F7E49A77);
        skin.IsSubMenuOpen = true;
        k.Settle(400);
        SaveMenu(k, main, "parts-per-part-4", hi, [skin], 10);
        CloseMenus(k, main);
    }

    [Shot("parts-skin-manager")]
    public static void SkinManager(ShotKit k)
    {
        App.Settings.RightWidth = 760;
        var main = Open(k);
        int g = Index(main, GroupName);
        // ① 스킨 칩(메뉴의 스킨 설정…) ② 프레임·레이어 > 스킨 설정… ③ 미리보기 스킨 줄의 설정…
        var manage = ShotKit.All<Button>(ShotKit.Get<Control>(Preview(main), "_skinsHost")).First(b => b.Content as string == UiStrings.S_PreviewPanel_RebuildOutfit_090268890B);
        var item = OpenCommandMenu(k, main, "스킨 관리");
        k.Save(main, marks: [ChipRect(main, g), InTop(main, item), ShotKit.Bounds(manage, main).Inflate(4)]);
        CloseMenus(k, main);

        var w = OpenSkinManager(k, main, null, height: 1120);
        var presets = ShotKit.Get<Control>(w, "_presetBox");
        var layers = ShotKit.Get<Control>(w, "_layerBox");
        var box = LayerRowBox(w, "Body");
        var cards = new[] { Card(box, t => t.StartsWith(BaseSkin, StringComparison.Ordinal)), Card(box, "knight"), Card(box, "zombie") };
        var cardsRect = cards.Select(c => ShotKit.Bounds(c, w)).Aggregate((a, b) => a.Union(b));
        var newSkin = ShotKit.FindText(box, "New skin", ancestorControl: true);
        var dup = ShotKit.FindText(box, "Duplicate", ancestorControl: true);
        // ④ 스킨 프리셋 묶음 ⑤ 레이어 스킨 묶음 ⑥ Body 줄의 스킨 카드 ⑦ 새 스킨 ⑧ 복제
        // 위아래로 붙은 두 단추의 번호가 겹치지 않게 복제 표시는 왼쪽으로 늘린다.
        var dupRect = ShotKit.Bounds(dup, w);
        k.Save(w, "parts-skin-manager-2", titleBar: true,
            marks: [ShotKit.Bounds(presets, w).Deflate(4), ShotKit.Bounds(layers, w).Deflate(4), cardsRect.Inflate(4), newSkin,
                new Rect(dupRect.X - 30, dupRect.Y, dupRect.Width + 30, dupRect.Height)], firstNumber: 4);
        // ⑨ 스킨 카드 우클릭 메뉴(적용·프리셋에 넣을 스킨으로 고르기·복제·이름 바꾸기…·삭제·앞으로/뒤로)
        k.Click(Card(box, "zombie"), MouseButton.Right, settleMs: 400);
        var cardMenu = (Control)OpenPopups().First(pp => pp.Child is Control { IsVisible: true }).Child!;
        SaveWindowMenu(k, w, "parts-skin-manager-3", box, [cardMenu], 9);
        CloseMenus(k, w);
        w.Close();
    }

    [Shot("parts-outfits")]
    public static void Outfits(ShotKit k)
    {
        var main = Open(k);
        // ① ② Ctrl/⌘+클릭으로 고른 카드(Head의 Hat · Weapon의 Sword) ③ 프리셋으로 등록… ④ 고른 스킨 수
        var w = OpenSkinManager(k, main, null, height: 1120);
        k.Click(Card(LayerRowBox(w, "Head"), HatSkin), mods: RawInputModifiers.Control, settleMs: 500);
        k.Settle(300);
        k.Click(Card(LayerRowBox(w, "Weapon"), SwordSkin), mods: RawInputModifiers.Control, settleMs: 500);
        k.Settle(400);
        var hat = ShotKit.Bounds(Card(LayerRowBox(w, "Head"), HatSkin), w);
        var sword = ShotKit.Bounds(Card(LayerRowBox(w, "Weapon"), SwordSkin), w);
        var picked = ShotKit.Get<Control>(w, "_pickedText");
        var save = ShotKit.Get<Control>(w, "_savePreset");
        k.Save(w, titleBar: true, marks: [hat.Inflate(4), sword.Inflate(4), InTop(w, save).Inflate(3), InTop(w, picked).Inflate(3)]);
        k.Click(ShotKit.Get<Control>(w, "_clearPicked"), settleMs: 400);
        k.Settle(300);

        // ⑤ 스킨 프리셋 카드 ⑥ 카드 우클릭 메뉴(지금 스킨으로 덮어쓰기·이름 바꾸기…·삭제·순서)
        var outfits = ShotKit.Get<Control>(w, "_presetBox");
        var cards = ShotKit.Bounds(Card(outfits, PresetName), w).Union(ShotKit.Bounds(Card(outfits, "Zombie"), w));
        // 카드 오른쪽 아래에서 우클릭(메뉴가 카드를 덮지 않게)
        var zombie = ShotKit.Bounds(Card(outfits, "Zombie"), w);
        k.Click(w, new Point(zombie.Right - 3, zombie.Bottom - 3), MouseButton.Right, settleMs: 400);
        var menu = OpenPopupsRect(w) ?? throw new InvalidOperationException("preset menu did not open");
        var area = ShotKit.Bounds(outfits, w).Union(menu).Inflate(8);
        // 덮어쓰기·이름 바꾸기·삭제·순서(맨 위 "적용" 다음부터)
        var items = OpenMenuItems().Where(m => m.IsVisible).Skip(1).Select(m => InTop(w, m)).Aggregate((a, b) => a.Union(b));
        k.Save(w, "parts-outfits-2", crop: area, marks: [cards.Inflate(4), items], firstNumber: 5);
        CloseMenus(k, w);
        w.Close();
    }

    [Shot("parts-skin-export")]
    public static void SkinExport(ShotKit k)
    {
        var main = Open(k, p => p.Edit("skins", ProjectChange.Settings, () => p.Export.Common.Skins = SkinSource.Selected));
        OpenSheetSettings(k, w =>
        {
            ShotKit.Pump(600);
            ScrubPaths(k, w);
            // 나눔 단추(TabStrip 칸 = Border) 또는 보통 단추
            Control Btn(string text) => ShotKit.All<TextBlock>(w).First(t => t.Text?.StartsWith(text, StringComparison.Ordinal) == true && t.IsEffectivelyVisible)
                .GetVisualAncestors().OfType<Control>().First(c => c is Button or Border);
            // ① 지금 착장 ② 고른 스킨 ③ 스킨 고르기… ④ 한 이미지 ⑤ 따로 파일
            Rect B(string text) => ShotKit.Bounds(Btn(text), w).Inflate(3);
            k.Save(w, marks: [B(UiStrings.S_UnityExportDialog_SheetRows_1543B3F118), B(UiStrings.S_UnityExportDialog_SheetRows_BB56BA3E03), B("Choose skins"), B("One image"), B("Separate files")]);
        });
        var p = Project(main);
        k.Dialog(() => new SkinPickerWindow(p, p.Export.Common, partsOnly: false, 0).ShowDialog(main), w =>
        {
            foreach (var sv in ShotKit.All<ScrollViewer>(w)) sv.MaxHeight = double.PositiveInfinity;
            w.SizeToContent = SizeToContent.Height;
            ShotKit.Pump(600);
            Rect Heading(string text) => ShotKit.Bounds(ShotKit.All<TextBlock>(w).First(t => t.Text == text), w);
            // 스킨 고르기는 이제 "레이어와 스킨" 한 묶음(레이어 체크 + 그 레이어 스킨 체크) 뒤에 스킨 프리셋 묶음이 온다.
            var skins = Heading(UiStrings.S_SkinPickerWindow_SkinPickerWindow_76ACD5089E);
            var outfits = Heading(UiStrings.S_SkinPickerWindow_SkinPickerWindow_E73FD24EBA);
            double right = w.Bounds.Width - 16;
            double presetBottom = ShotKit.All<CheckBox>(w).Select(c => ShotKit.Bounds(c, w)).Where(r => r.Y > outfits.Y).Select(r => r.Bottom).DefaultIfEmpty(outfits.Bottom + 40).Max();
            // 묶음 테두리를 제목 위 빈틈까지 올려 번호가 제목 글자를 가리지 않게 한다.
            var skinArea = new Rect(skins.X, skins.Y - 14, right - skins.X, outfits.Y - 20 - skins.Y + 14);
            var outfitArea = new Rect(outfits.X, outfits.Y - 14, right - outfits.X, presetBottom + 6 - outfits.Y + 14);
            // ⑥ 레이어와 스킨 ⑦ 스킨 프리셋
            // 도움말 대기: 예전 "스킨"·"합성할 레이어" 두 묶음이 "레이어와 스킨" 하나로 합쳐짐.
            k.Save(w, "parts-skin-export-2", marks: [skinArea, outfitArea], firstNumber: 6);
        });
    }

    [Shot("parts-sprite-library")]
    public static void SpriteLibrary(ShotKit k)
    {
        // Sprite Library 줄은 게임 엔진이 Unity일 때만 보인다.
        var main = Open(k, p => p.Edit("lib", ProjectChange.Settings, () =>
        {
            p.Export.Engine = ExportEngine.Unity;
            p.Export.WriteSpriteLibrary = true;
        }));
        OpenSheetSettings(k, w =>
        {
            ShotKit.Pump(600);
            var parts = Section(w, UiStrings.S_UnityExportDialog_UnityExportDialog_B18F4A0368);
            parts.BringIntoView();
            ShotKit.Pump(400);
            ScrubPaths(k, w);
            var label = ShotKit.All<TextBlock>(parts).First(t => t.Text == "Sprite Library");
            var row = AfterLabel(w, (Panel)label.GetVisualParent()!);
            var result = ShotKit.All<TextBlock>(parts).First(t => t.Text?.StartsWith("→", StringComparison.Ordinal) == true && t.Text.Contains(".spriteLib", StringComparison.Ordinal) && t.IsEffectivelyVisible);
            // ① Sprite Library ② 만들어지는 파일
            k.SaveControl(parts, pad: 6, marks: [row, ShotKit.Bounds(result, w).Inflate(new Thickness(10, 2))]);
        });
    }

    [Shot("parts-import")]
    public static void Import(ShotKit k)
    {
        // 예시 프로젝트의 부위 아틀라스(PNG + .meta, 칸 크기가 서로 다름)를 다른 폴더에 내보내 그 PNG를 연다.
        var outDir = Path.Combine(k.WorkDir, "sheet");
        Directory.CreateDirectory(outDir);
        var src = Build(k, p =>
        {
            for (int f = p.Frames.Count - 1; f > 0; f--) p.DeleteFrame(f);
            p.DeleteLayer(p.IndexOf(p.Layers.First(l => l.Name == GearName)));
            PartsSample.Wear(p, p.Layers.First(l => l.Name == GroupName), BaseSkin);
            p.Edit("export", ProjectChange.Settings, () =>
            {
                p.Export.ExportFrames = false;
                p.Export.ExportParts = true;
                p.Export.Engine = ExportEngine.Unity;
                p.Export.Folder = outDir;
                p.Export.PartsFileName = "wolf_parts";
                p.Export.Common.Naming = SpriteNaming.FrameNumber;
            });
        });
        ProjectIO.SaveWithExport(ProjectIO.Load(src, null), null, src);
        var png = Directory.GetFiles(outDir, "*.png").First();
        App.Settings.BottomHeight = 330;
        App.Settings.FilesVisible = false;
        var main = k.Main(png);
        ShotKit.Call(Canvas(main), "FitToWindow");
        k.Settle(400);
        var canvas = ShotKit.Bounds(Canvas(main), main);
        var tl = ShotKit.Bounds(Timeline(main), main);
        var p = Project(main);
        int g = p.Layers.ToList().FindIndex(l => p.HasChildren(l));
        var children = p.DescendantsOf(p.Layers[g]);
        int first = p.IndexOf(children[0]), last = p.IndexOf(children[^1]);
        // ① 그룹 하나 ② 칸마다 부위
        k.Save(main, crop: new Rect(canvas.X, canvas.Y, canvas.Width, tl.Bottom - canvas.Y),
            marks: [RowRect(main, g), RowRect(main, Math.Min(first, last)).Union(RowRect(main, Math.Max(first, last)))]);
        // ③ 프레임 시트는 꺼진 채(내보낼 결과 = 부위 아틀라스)
        OpenSheetSettings(k, w =>
        {
            ShotKit.Pump(600);
            ScrubPaths(k, w);
            var output = (Control)ShotKit.All<TextBlock>(w).First(t => t.Text == UiStrings.S_UnityExportDialog_BuildCommonBlock_FE8EEAD4AB && t.IsEffectivelyVisible).GetVisualParent()!;
            var common = SectionStarting(w, "Common");
            k.SaveControl(common, "parts-import-2", pad: 4, marks: [output], firstNumber: 3);
        });
    }

    // ───────────── 도우미 ─────────────

    private static Control Canvas(MainForm main) => ShotKit.Get<Control>(main, "_canvas");
    private static Control Timeline(MainForm main) => ShotKit.Get<Control>(main, "_timeline");
    private static Control Preview(MainForm main) => ShotKit.Get<Control>(main, "_preview");
    private static Control Grid(MainForm main) => ShotKit.Get<Control>(Timeline(main), "_grid");

    private const int NameW = 270, CellH = 36, CellW = 42;

    /// <summary>타임라인 이름 칸의 레이어 행(창 좌표).</summary>
    private static Rect RowRect(MainForm main, int layer)
    {
        var grid = Grid(main);
        int y = (int)ShotKit.Call(grid, "LayerY", layer)!;
        var p = grid.TranslatePoint(new Point(0, y), main)!.Value;
        return new Rect(p.X, p.Y, NameW, CellH);
    }

    /// <summary>자식 행들(<paramref name="top"/>~<paramref name="bottom"/>)의 안내선·이름 부분 — 번호가 부모 행의 번호·눈 단추와 겹치지 않게 들여 쓴다.</summary>
    private static Rect ChildRows(MainForm main, int top, int bottom)
    {
        var rows = RowRect(main, top).Union(RowRect(main, bottom));
        return new Rect(rows.X + 70, rows.Y + 4, rows.Width - 70, rows.Height - 4);
    }

    /// <summary>레이어 행의 프레임 칸들(창 좌표).</summary>
    private static Rect CellsRect(MainForm main, int layer, int from, int to)
    {
        var row = RowRect(main, layer);
        return new Rect(row.X + NameW + from * CellW, row.Y, (to - from + 1) * CellW, CellH);
    }

    private static Rect ChipRect(MainForm main, int layer)
    {
        var (x, w) = ((int, int))ShotKit.Call(Grid(main), "SkinChip", Project(main).Layers[layer])!;
        var row = RowRect(main, layer);
        return new Rect(row.X + x, row.Y + 9, w, CellH - 18);
    }

    /// <summary>부위 행의 크기 글자("47×40") — 스킨 칩 바로 왼쪽(타임라인 그리기와 같은 자리).</summary>
    private static Rect SizeRect(MainForm main, int layer)
    {
        var part = Project(main).Layers[layer];
        var (x, _) = ((int, int))ShotKit.Call(Grid(main), "SkinChip", part)!;
        var (_, w) = ((string, int))ShotKit.Call(Grid(main), "PartSizeText", part)!;
        var row = RowRect(main, layer);
        return new Rect(row.X + x - 4 - w, row.Y + 9, w, CellH - 18);
    }

    private static Rect BadgeRect(MainForm main, int layer)
    {
        var (x, w) = ((int, int))ShotKit.Call(Grid(main), "LayoutBadge", Project(main).Layers[layer])!;
        var row = RowRect(main, layer);
        return new Rect(row.X + x, row.Y + 9, w, CellH - 18);
    }

    /// <summary>그룹 접기 삼각형 자리(이름 칸 48~64).</summary>
    private static Rect ToggleRect(MainForm main, int layer)
    {
        var row = RowRect(main, layer);
        return new Rect(row.X + 50, row.Y + 9, 10, CellH - 18);
    }

    /// <summary>캔버스의 이미지 좌표 → 창 좌표.</summary>
    private static Point CanvasPoint(MainForm main, double x, double y)
    {
        var canvas = Canvas(main);
        var sp = (Point)ShotKit.Call(canvas, "ImageToScreen", x, y)!;
        return canvas.TranslatePoint(sp, main)!.Value;
    }

    /// <summary>그룹 화면에서 부위가 차지하는 캔버스 영역(창 좌표).</summary>
    private static Rect PartOnCanvas(MainForm main, Layer part)
        => new(CanvasPoint(main, part.PartRect.X, part.PartRect.Y), CanvasPoint(main, part.PartRect.Right, part.PartRect.Bottom));

    private static Rect Around(Point p, double r) => new(p.X - r, p.Y - r, 2 * r, 2 * r);

    private static void RightClickRow(ShotKit k, MainForm main, int layer)
    {
        var row = RowRect(main, layer);
        k.Click(main, new Point(row.X + 120, row.Center.Y), MouseButton.Right, settleMs: 400);
    }

    private static IEnumerable<Popup> OpenPopups()
    {
        var popups = (System.Collections.IEnumerable)typeof(ShotKit).GetField("s_popups", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        return popups.Cast<Popup>().Where(p => p.IsOpen).ToList();
    }

    private static IEnumerable<MenuItem> OpenMenuItems()
    {
        foreach (var p in OpenPopups())
            if (p.Child is Visual v)
                foreach (var m in ShotKit.All<MenuItem>(v).Concat(v is MenuItem mi ? [mi] : []))
                    yield return m;
    }

    /// <summary>열린 팝업(메뉴·하위 메뉴)들을 모두 담는 사각형(<paramref name="top"/> 창 좌표). 열린 것이 없으면 null.</summary>
    private static Rect? OpenPopupsRect(TopLevel top)
    {
        Rect? area = null;
        foreach (var p in OpenPopups())
            if (p.Child is Control c && c.IsVisible)
                area = area is { } a ? a.Union(InTop(top, c)) : InTop(top, c);
        return area;
    }

    private static string HeaderText(MenuItem m) => m.Header switch
    {
        string s => s,
        TextBlock t => t.Text ?? "",
        _ => ShotKit.All<TextBlock>(m).FirstOrDefault()?.Text ?? "",
    };

    private static MenuItem MenuItemByText(string text)
    {
        string plain = text.Replace("_", "");
        return OpenMenuItems().FirstOrDefault(m => HeaderText(m).Replace("_", "") == plain)
               ?? throw new InvalidOperationException($"no menu item '{text}' in [{string.Join(" | ", OpenMenuItems().Select(HeaderText))}]");
    }

    /// <summary>머리글이 형식 문자열 <paramref name="format"/>의 {0} 앞부분으로 시작하는 메뉴 항목.</summary>
    private static MenuItem MenuItemStarting(string format)
    {
        string head = format.Split('{')[0].Replace("_", "");
        return OpenMenuItems().FirstOrDefault(m => HeaderText(m).Replace("_", "").StartsWith(head, StringComparison.Ordinal))
               ?? throw new InvalidOperationException($"no menu item starting '{head}' in [{string.Join(" | ", OpenMenuItems().Select(HeaderText))}]");
    }

    /// <summary>열린 메뉴와 그 레이어 행을 함께 담아 저장한다.</summary>
    private static void SaveMenu(ShotKit k, MainForm main, string name, int layer, IEnumerable<Control> marks, int firstNumber)
    {
        var area = RowRect(main, layer);
        if (OpenPopupsRect(main) is { } menu) area = area.Union(menu);
        var rects = Spread(marks.Select(m => InTop(main, m)));
        foreach (var r in rects) area = area.Union(r.Inflate(16));
        k.Save(main, name, crop: area.Inflate(10), marks: Marks(rects), firstNumber: firstNumber);
    }

    /// <summary>창 <paramref name="w"/>의 열린 우클릭 메뉴와 <paramref name="context"/>를 함께 담아 저장한다.</summary>
    private static void SaveWindowMenu(ShotKit k, Window w, string name, Control context, IEnumerable<Control> marks, int firstNumber)
    {
        var area = ShotKit.Bounds(context, w);
        if (OpenPopupsRect(w) is { } menu) area = area.Union(menu);
        var rects = Spread(marks.Select(m => InTop(w, m)));
        foreach (var r in rects) area = area.Union(r.Inflate(16));
        k.Save(w, name, crop: area.Inflate(8), marks: Marks(rects), firstNumber: firstNumber);
    }

    /// <summary>명령 id 끝이 <paramref name="tail"/>인 메뉴 항목(끝의 "…"는 무시).</summary>
    private static MenuItem CommandItem(MainForm main, string tail)
    {
        static string Plain(string s) => s.TrimEnd('…');
        var entries = ShotKit.Get<System.Collections.IEnumerable>(main, "_commands").Cast<object>().ToList();
        var entry = entries.FirstOrDefault(c => Plain(ShotKit.Get<ShortcutCommand>(c, "Info").Id).EndsWith("/" + Plain(tail), StringComparison.Ordinal))
                    ?? throw new InvalidOperationException($"no command '{tail}' in [{string.Join(" | ", entries.Select(c => ShotKit.Get<ShortcutCommand>(c, "Info").Id))}]");
        return ShotKit.Get<MenuItem?>(entry, "Item") ?? throw new InvalidOperationException("command has no menu item: " + tail);
    }

    /// <summary>명령 <paramref name="tail"/>이 든 위 메뉴를 열고 그 항목을 돌려준다.</summary>
    private static MenuItem OpenCommandMenu(ShotKit k, MainForm main, string tail)
    {
        var item = CommandItem(main, tail);
        var top = item.GetLogicalAncestors().OfType<MenuItem>().Last();
        k.Click(top, settleMs: 500);
        return item;
    }

    /// <summary>창 왼쪽 위부터 열린 위 메뉴까지 잘라 저장한다.</summary>
    private static void SaveTopMenu(ShotKit k, MainForm main, string name, IEnumerable<Control> marks, int firstNumber)
    {
        var menu = OpenPopupsRect(main) ?? new Rect(0, 0, 400, 400);
        var rects = Spread(marks.Select(m => InTop(main, m)));
        k.Save(main, name, crop: new Rect(0, 0, menu.Right + 16, menu.Bottom + 12), marks: Marks(rects), firstNumber: firstNumber);
    }

    private static void CloseMenus(ShotKit k, TopLevel top)
    {
        k.Key(top, Key.Escape);
        PopupMenus.CloseAll();
        foreach (var p in OpenPopups()) p.IsOpen = false;
        k.Settle(250);
    }

    /// <summary>
    /// 번호 동그라미(사각형 왼쪽 위)가 앞의 번호와 겹치면(위아래로 붙은 메뉴 항목 등) 그 사각형을 왼쪽으로 늘려 번호를 비켜 놓는다.
    /// </summary>
    private static List<Rect> Spread(IEnumerable<Rect> rects)
    {
        var placed = new List<Rect>();
        foreach (var r0 in rects)
        {
            var r = r0;
            while (placed.Any(p => Math.Abs(p.X - r.X) < 26 && Math.Abs(p.Y - r.Y) < 26))
                r = new Rect(r.X - 28, r.Y, r.Width + 28, r.Height);
            placed.Add(r);
        }
        return placed;
    }

    /// <summary>설정 줄에서 맨 앞 이름표를 뺀 컨트롤들의 영역(번호가 이름표 글자를 가리지 않게).</summary>
    private static Rect AfterLabel(TopLevel top, Panel row)
        => row.Children.Skip(1).Where(c => c.IsVisible).Select(c => ShotKit.Bounds(c, top)).Aggregate((a, b) => a.Union(b));

    private static List<Mark> Marks(IEnumerable<Rect> rects) => [.. rects.Select(r => (Mark)r)];

    /// <summary>컨트롤의 <paramref name="top"/> 창 좌표 사각형(겹침 팝업은 그 창 안, 따로 뜬 팝업 창은 창 위치 차이만큼 옮김).</summary>
    private static Rect InTop(TopLevel top, Control c)
    {
        if (c.TranslatePoint(new Point(0, 0), top) is { } p) return new Rect(p, c.Bounds.Size);
        var own = TopLevel.GetTopLevel(c)!;
        return ShotKit.Bounds(c, own).Translate(PositionOf(own) - PositionOf(top));
    }

    private static Vector PositionOf(TopLevel top)
    {
        if (top is Window w) return new Vector(w.Position.X, w.Position.Y);
        var impl = top.PlatformImpl;
        if (impl?.GetType().GetProperty("Position", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)?.GetValue(impl) is PixelPoint pp)
            return new Vector(pp.X, pp.Y);
        return default;
    }

    /// <summary>파일 > 내보내기…를 이미지 형식(시트 설정이 보이는 배치)으로 연 뒤 <paramref name="withWindow"/>.</summary>
    private static void OpenSheetSettings(ShotKit k, Action<Window> withWindow)
    {
        k.Dialog(() => k.Command("파일/내보내기"), withWindow);
    }

    /// <summary>내보내기 창 왼쪽 설정 묶음(제목 글자가 정확히 같은 것).</summary>
    private static Expander Section(Window w, string title)
        => ShotKit.All<Expander>(w).First(e => e.Header is TextBlock t && t.Text == title);

    private static Expander SectionStarting(Window w, string title)
        => ShotKit.All<Expander>(w).First(e => e.Header is TextBlock t && t.Text?.StartsWith(title, StringComparison.Ordinal) == true);

    /// <summary>스킨 관리 창에서 이름이 <paramref name="layerName"/>인 레이어 줄.</summary>
    private static Control LayerRowBox(Window w, string layerName)
    {
        var list = ShotKit.Get<StackPanel>(w, "_list");
        return list.Children.First(c => ShotKit.All<TextBlock>(c).Any(t => t.Text == layerName && t.FontWeight == Avalonia.Media.FontWeight.Bold));
    }

    /// <summary>제목이 <paramref name="title"/>인 스킨·착장 카드(<paramref name="nth"/>번째, 화면 순서).</summary>
    private static Control Card(Visual root, string title, int nth = 0) => Card(root, t => t == title, nth);

    private static Control Card(Visual root, Func<string, bool> title, int nth = 0)
        => ShotKit.All<TextBlock>(root).Where(t => t.Text is { } s && title(s)).Select(t => (Control)t.GetVisualParent()!.GetVisualParent()!).ElementAt(nth);

    /// <summary>스킨 관리 창(모달 아님)을 열어 크기를 맞춘 뒤 돌려준다(<paramref name="focus"/> = 강조할 그룹/부위).</summary>
    private static Window OpenSkinManager(ShotKit k, MainForm main, Layer? focus, double width = 1000, double height = 1000)
    {
        SkinManagerWindow.Open(Ctx(main), main, focus);
        k.Settle(300);
        var w = (Window)typeof(SkinManagerWindow).GetField("_instance", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        w.Width = width;
        w.Height = height;
        k.Settle(800);
        return w;
    }

    /// <summary>예시 폴더(임시 폴더 · 사용자 이름이 든 경로)를 보이는 글자에서 보기 좋은 예시 경로로 바꾼다(그림에만, 동작과 무관).</summary>
    private static void ScrubPaths(ShotKit k, Visual root)
    {
        const string Neutral = @"D:\MyGame\Assets\Characters";
        string dir = k.WorkDir.TrimEnd(Path.DirectorySeparatorChar);
        foreach (var t in ShotKit.All<TextBlock>(root))
            if (t.Text is { } s && s.Contains(dir, StringComparison.OrdinalIgnoreCase))
                t.Text = s.Replace(dir, Neutral, StringComparison.OrdinalIgnoreCase);
        foreach (var t in ShotKit.All<TextBox>(root))
            if (t.Text is { } s && s.Contains(dir, StringComparison.OrdinalIgnoreCase))
                t.Text = s.Replace(dir, Neutral, StringComparison.OrdinalIgnoreCase);
        ShotKit.Pump(200);
    }
}
