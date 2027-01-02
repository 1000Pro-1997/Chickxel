using System.Net;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Chickxel.App;
using Chickxel.App.Localization;
using Chickxel.Core.Assets;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace GuideShots;

/// <summary>화면 구성: 에셋 관리자(업데이트 줄·목록·상세, 상점 패키지 창, 온라인에 올리기 창). 온라인 목록은 저장소의 <c>docs/catalog</c>를 가짜 HTTP로 내어 준다.</summary>
internal static class ScreenAssetShots
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    /// <summary>
    /// 요청 주소를 카탈로그 폴더(<c>docs/catalog</c>) 아래 파일로 돌려준다(없으면 404). 목록 쪽에 질의(종류·검색·태그·ID)가 붙으면 서버처럼 거른 쪽을 낸다 —
    /// 상점 패키지 창은 ID로 거른 쪽을 받는다(<see cref="RemoteCatalogQuery"/>).
    /// </summary>
    private sealed class CatalogFiles(string folder, Uri root) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var uri = request.RequestUri!;
            string relative = Uri.UnescapeDataString(root.MakeRelativeUri(new Uri(uri.GetLeftPart(UriPartial.Path))).ToString());
            string path = Path.Combine(folder, relative.Replace('/', Path.DirectorySeparatorChar));
            byte[]? body = uri.Query.Length > 1 ? Filtered(relative, uri.Query) : File.Exists(path) ? File.ReadAllBytes(path) : null;
            var response = body is not null
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) }
                : new HttpResponseMessage(HttpStatusCode.NotFound);
            return Task.FromResult(response);
        }

        /// <summary>질의에 맞는 패키지를 쪽 크기로 나눈 <paramref name="pageName"/> 쪽(없는 쪽이면 null). 종류로 거른 첫 쪽에는 그 종류의 태그를 많이 쓰인 차례로 싣는다.</summary>
        private byte[]? Filtered(string pageName, string query)
        {
            var q = query.TrimStart('?').Split('&').Select(part => part.Split('=', 2)).ToDictionary(pair => pair[0], pair => Uri.UnescapeDataString(pair[1]));
            string[] kinds = q.TryGetValue("kind", out string? kind) ? kind.Split(',') : [];
            string[] ids = q.TryGetValue("ids", out string? idList) ? idList.Split(',') : [];
            q.TryGetValue("q", out string? text);
            q.TryGetValue("tag", out string? tag);
            var all = new List<RemoteCatalogEntry>();
            for (string? name = RemoteCatalogFormat.FirstPageName; name is not null;)
            {
                var read = RemoteCatalogFormat.Read(File.ReadAllBytes(Path.Combine(folder, name)));
                all.AddRange(read.Packages);
                name = read.Next;
            }
            var ofKind = all.Where(e => kinds.Length == 0 || kinds.Any(e.Kinds.ContainsKey)).ToList();
            var found = ofKind.Where(e => (ids.Length == 0 || ids.Contains(e.Id)) && (tag is null || e.Tags.Contains(tag))
                && (text is null || e.Name.Contains(text, StringComparison.OrdinalIgnoreCase) || e.Summary.Contains(text, StringComparison.OrdinalIgnoreCase)
                    || e.Id.Contains(text, StringComparison.OrdinalIgnoreCase))).ToList();
            int size = RemoteCatalogFormat.PageSize;
            int pageCount = Math.Max(1, (found.Count + size - 1) / size);
            int number = Enumerable.Range(1, pageCount).FirstOrDefault(n => RemoteCatalogFormat.PageName(n) == pageName);
            if (number == 0) return null;
            var page = new RemoteCatalogPage(number, pageCount, found.Count, number < pageCount ? RemoteCatalogFormat.PageName(number + 1) + query : null,
                found.Skip((number - 1) * size).Take(size).ToList())
            {
                Tags = number == 1 && kinds.Length > 0 && ids.Length == 0
                    ? ofKind.SelectMany(e => e.Tags).GroupBy(t => t).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key).ToList()
                    : [],
            };
            return System.Text.Encoding.UTF8.GetBytes(RemoteCatalogFormat.Write(page).ToJsonString());
        }
    }

    /// <summary>앱의 온라인 카탈로그 client를 <c>docs/catalog</c>를 읽는 것으로 바꾼다.</summary>
    private static void UseLocalCatalog() => UseCatalog(Path.Combine(ShotKit.Root, "docs", "catalog"));

    /// <summary>앱의 온라인 카탈로그 client를 카탈로그 폴더 <paramref name="folder"/>(index 쪽들과 패키지·미리보기 파일)를 읽는 것으로 바꾼다.</summary>
    internal static void UseCatalog(string folder)
    {
        var root = new Uri("https://catalog.guide.test/catalog/");
        var http = new HttpClient(new CatalogFiles(folder, root));
        var client = new RemoteAssetClient(http, new Uri(root, RemoteCatalogFormat.FirstPageName), AppAssets.Store.CacheDirectory, "GuideShots");
        typeof(AppAssets).GetField("_remote", Any)!.SetValue(null, client);
    }

    /// <summary>개인 에셋 셋(레시피 둘·스크립트 하나)과 설치한 공식 패키지 셋.</summary>
    private static void Seed()
    {
        AppAssets.Store.SaveRecipe(EffectRecipe.Capture("", "Gold outline", [new OutlineEffect { Color = new Color32(255, 230, 120, 255) }]));
        AppAssets.Store.SaveRecipe(EffectRecipe.Capture("", "Hurt", [new HitFlashEffect { Color = new Color32(255, 80, 80, 255) }, new ShakeEffect()]));
        ScreenTimelineShots.InstallCatalogPackage("chickxel.effects.shiny-pickup-1.0.1.chickxel-asset");
        ScreenTimelineShots.InstallCatalogPackage("chickxel.effects.hit-reaction-1.0.1.chickxel-asset");
        ScreenTimelineShots.InstallCatalogPackage("chickxel.gradients.sunset-1.0.2.chickxel-asset");
    }

    private static Rect Union(Window w, params Control[] controls)
        => controls.Select(c => ShotKit.Bounds(c, w)).Aggregate((a, b) => a.Union(b));

    private static Rect PadLeft(Rect r, double dx) => new(r.X - dx, r.Y, r.Width + dx, r.Height);

    /// <summary>
    /// 목록을 맨 위로. 브러시 칸은 맨 위 내 브러시 줄이 다른 줄보다 높아, 새로 고친 뒤 첫 줄이 위로 조금 밀려 이름이 가려진 채 놓인다(스크롤 위치는 0) —
    /// 한 번 내렸다가 올려 줄을 다시 놓는다.
    /// </summary>
    private static void ListToTop(ListBox list)
    {
        var scroll = list.FindDescendantOfType<ScrollViewer>()!;
        scroll.Offset = new Vector(0, 80);
        ShotKit.Pump(200);
        scroll.Offset = default;
        ShotKit.Pump(300);
    }

    /// <summary>
    /// 1 = 에셋 관리자(① 업데이트 줄 ② 거르기·검색 ③ 가져오기·내보내기·올리기·상점 둘러보기 ④ 목록 ⑤ 상세), 2 = 홈페이지 "Chickxel에서 열기"로 뜨는 상점 패키지 창
    /// (⑥ 이름·미리보기·설명 ⑦ 정보 표 ⑧ 설치·홈페이지에서 보기),
    /// 4 = 모양 펜 칸에서 내 세트를 고르고 내보내기 메뉴를 연 모습(⑨ 캔버스에서 새 세트·기본 세트 되돌리기 ⑩ 내 세트 줄 ⑪ 기본 세트 줄 ⑫ 상세 ⑬ 단추 ⑭ 내보내기 메뉴),
    /// 5 = 기본 세트(꽃 1)를 고른 모습(⑮ 상세 ⑯ 단추), 6 = 브러시 칸 내 브러시(⑰ 새 브러시·기본 브러시 되돌리기 ⑱ 내 브러시 줄 ⑲ 상세 ⑳ 단추),
    /// 7 = 브러시 칸 공식 브러시 모양 별(㉑ 상세 ㉒ 단추),
    /// 3 = 온라인에 올리기 창(⑨ 작성자 ⑩ 패키지 ⑪ 라이선스 ⑫ 올릴 에셋 ⑬ 목록 미리보기 ⑭ 올리기 전 검사 — 따로 된 쪽 screen-asset-publish).
    /// </summary>
    [Shot("screen-asset-manager")]
    public static void AssetManager(ShotKit k)
    {
        Seed();
        UseLocalCatalog();
        var main = k.Main();
        k.Settle(300);
        // 모양 펜 칸(그림 4)의 내 세트: 기본 나뭇잎 세트의 모양을 담은 직접 만든 세트
        var shapeCtx = ToolFileHelp.Ctx(main);
        var leaves = shapeCtx.InstalledShapeSets.First(s => s.Id == OfficialShapeSets.Packages.First(p => p.Id == "leaves").AssetId);
        var mySet = new StampSet { Name = "My leaves" };
        mySet.Shapes.AddRange(leaves.Shapes);
        shapeCtx.ShapeSets.Sets.Add(mySet);
        shapeCtx.NotifyShapeSetsEdited();
        k.Settle(200);

        k.Dialog(() => AssetManagerWindow.Open(main), w =>
        {
            // 종류 거르기가 세 칸(효과·그라데이션·모양 펜)이라 도구 막대가 한 줄에 들도록 넓히고, 상세의 단추 줄이 보이게 높인다.
            w.Width = 1120;
            w.Height = 760;
            ShotKit.Pump(500);
            ShotKit.Set(w, "_selectKey", "asset:" + AppAssets.Catalog.FromPackage("chickxel.effects.shiny-pickup")[0].Id);
            ShotKit.Call(w, "Refresh");
            ShotKit.Pump(800);
            var filter = ShotKit.Get<Control>(w, "_filter");
            var search = ShotKit.Get<Control>(w, "_search");
            var toolbar = (Panel)filter.Parent!;
            var buttons = toolbar.Children.Skip(2).Where(c => c.IsVisible).ToArray();
            var list = ShotKit.Get<Control>(w, "_list");
            var detail = (Control)ShotKit.Get<Control>(w, "_detail").Parent!;
            k.Save(w, "screen-asset-manager", marks:
            [
                ShotKit.Get<Control>(w, "_updateBar"),
                PadLeft(Union(w, filter, search), 10),
                Union(w, buttons),
                list,
                detail,
            ]);

            // 4: 모양 펜 칸 — 내 세트를 고르고 내보내기 메뉴를 연다
            // 모양 펜 칸은 도구 막대 단추가 둘 늘어 한 줄에 들도록 더 넓힌다.
            w.Width = 1300;
            ShotKit.Pump(300);
            ShotKit.Get<TabStrip>(w, "_filter").SelectedIndex = 2;
            ShotKit.Pump(400);
            ShotKit.Set(w, "_selectKey", "shape:" + mySet.Id);
            ShotKit.Call(w, "Refresh");
            ShotKit.Pump(800);
            var listBox = ShotKit.Get<ListBox>(w, "_list");
            var listRect = ShotKit.Bounds(listBox, w);
            var rows = listBox.Items.OfType<ListBoxItem>().ToList();
            var builtInRows = rows.Skip(1).Where(r => r.IsEffectivelyVisible && r.Bounds.Height > 0)
                .Select(r => ShotKit.Bounds(r, w)).Aggregate((a, b) => a.Union(b)).Intersect(listRect.Deflate(2));
            var detailPanel = ShotKit.Get<StackPanel>(w, "_detail");
            var actions = (Control)detailPanel.Children[^1];
            var info = Union(w, [.. detailPanel.Children.Take(detailPanel.Children.Count - 1)]);
            var export = ShotKit.FindText(actions, UiStrings.Assets_ExportSetMenu, ancestorControl: true);
            export.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            ShotKit.Pump(600);
            var menu = ToolFileShotsMenus.OpenMenuRect(w) ?? throw new InvalidOperationException("export menu did not open");
            k.Save(w, "screen-asset-manager-4", marks:
            [
                Union(w, ShotKit.Get<Control>(w, "_newSetFromCanvas"), ShotKit.Get<Control>(w, "_restoreSets")),
                PadLeft(ShotKit.Bounds(rows[0], w), 4),
                PadLeft(builtInRows, 4),
                info,
                actions,
                menu,
            ], firstNumber: 9);
            PopupMenus.CloseAll();
            ShotKit.Pump(300);

            // 5: 기본 세트(꽃 1) — 앱이 기본으로 설치한 상점 에셋의 상세와 단추
            ShotKit.Set(w, "_selectKey", "asset:" + OfficialShapeSets.Packages.First(p => p.Id == "flowers").AssetId);
            ShotKit.Call(w, "Refresh");
            ShotKit.Pump(800);
            var receivedActions = (Control)detailPanel.Children[^1];
            k.Save(w, "screen-asset-manager-5", marks:
            [
                Union(w, [.. detailPanel.Children.Take(detailPanel.Children.Count - 1)]),
                receivedActions,
            ], firstNumber: 15);

            // 6: 브러시 칸 — 기본 브러시(내 브러시) 하나를 고른 모습
            ShotKit.Get<TabStrip>(w, "_filter").SelectedIndex = 3;
            ShotKit.Pump(400);
            // 기본 브러시는 이제 공식 패키지로 받은 브러시라 내 브러시 모음이 비어 있다 — 첫 공식 브러시를 내 브러시로 복사해 고른다.
            if (shapeCtx.Brushes.Presets.Count == 0)
                typeof(AssetManagerWindow).Assembly.GetType("Chickxel.App.BrushActions")!.GetMethod("Add", Any)!.Invoke(null, [shapeCtx, OfficialBrushes.Items[0].Brush with { Name = OfficialBrushes.Items[0].Name }]);
            ShotKit.Call(w, "Refresh");
            ShotKit.Pump(300);
            var brush = shapeCtx.Brushes.Presets[0];
            ShotKit.Set(w, "_selectKey", "brush:" + brush.Id);
            ShotKit.Call(w, "Refresh");
            ShotKit.Pump(800);
            ListToTop(listBox);
            var brushRows = listBox.Items.OfType<ListBoxItem>().Where(r => r.Tag is BrushPreset && r.IsEffectivelyVisible && r.Bounds.Height > 0)
                .Select(r => ShotKit.Bounds(r, w)).Aggregate((a, b) => a.Union(b)).Intersect(listRect.Deflate(2));
            var brushActions = (Control)detailPanel.Children[^1];
            k.Save(w, "screen-asset-manager-6", marks:
            [
                Union(w, ShotKit.Get<Control>(w, "_newBrush"), ShotKit.Get<Control>(w, "_restoreBrushes")),
                PadLeft(brushRows, 4),
                Union(w, [.. detailPanel.Children.Take(detailPanel.Children.Count - 1)]),
                brushActions,
            ], firstNumber: 17);

            // 7: 같은 칸의 공식 브러시 모양(별) — 앱이 기본으로 설치한 받은 모양의 상세와 단추
            ShotKit.Set(w, "_selectKey", "asset:" + AppAssets.Catalog.FromPackage(OfficialBrushTips.Prefix + "star")[0].Id);
            ShotKit.Call(w, "Refresh");
            ShotKit.Pump(800);
            ListToTop(listBox);
            k.Save(w, "screen-asset-manager-7", marks:
            [
                Union(w, [.. detailPanel.Children.Take(detailPanel.Children.Count - 1)]),
                (Control)detailPanel.Children[^1],
            ], firstNumber: 21);
        }, settleMs: 700);

        // 2: 홈페이지 "Chickxel에서 열기"로 뜨는 상점 패키지 창 — 설치하지 않은 효과 하나(그 패키지만 가짜 서버에 물음)
        k.Dialog(() => StorePackageWindow.Show(main, "chickxel.effects.outlined-drop-shadow"), w =>
        {
            var body = ShotKit.Get<StackPanel>(w, "Body");
            for (int i = 0; i < 150 && !body.Children.OfType<Grid>().Any(); i++) ShotKit.Pump(100);
            ShotKit.Pump(1200);
            var facts = body.Children.OfType<Grid>().First();
            int at = body.Children.IndexOf(facts);
            k.Save(w, "screen-asset-manager-2", marks:
            [
                Union(w, [.. body.Children.Take(at)]),
                facts,
                body.Children[^1],
            ], firstNumber: 6);
        }, settleMs: 300);

        // 3: 온라인에 올리기 창 — 로그인한 계정(가짜 서버)으로 내 스크립트 효과 하나를 연다
        CommunityShots.UseFakeAccount(signedIn: true);
        var script = AppAssets.Store.SaveScript(PulseScript, null, null);
        k.Dialog(() => _ = AssetPublishDialog.RunAsync(main, script.Id), w =>
        {
            ShotKit.Pump(1200);
            Control Group(string title) => ShotKit.All<GroupBox>(w).Where(b => ShotKit.All<TextBlock>(b).Any(t => t.Text == title))
                .OrderBy(b => b.Bounds.Width * b.Bounds.Height).First();
            var preview = ShotKit.FindText(w, UiStrings.Publish_Preview).FindAncestorOfType<Border>()!;
            k.Save(w, "screen-asset-manager-3", marks:
            [
                Group(UiStrings.Publish_Author),
                Group(UiStrings.Publish_Package),
                Group(UiStrings.Publish_License),
                Group(UiStrings.Publish_Asset),
                preview,
                Group(UiStrings.Publish_Checks),
            ], firstNumber: 9);
        }, settleMs: 900);
    }

    /// <summary>
    /// 상점 공식 브러시(앱에 든 기본 브러시 일곱을 뺀 <c>tools/CatalogBuilder/LocalBrushes.cs</c>의 브러시, 가이드 표 차례)의 견본 획:
    /// 상점 카드 미리보기(<see cref="BrushPreview.Render"/> — 물결 획, 필압·속도가 가운데서 가장 큼)를 2배로 키운 칸 밑에 영어 이름.
    /// </summary>
    [Shot("tools-brush-tool-store")]
    public static void StoreBrushes(ShotKit k)
    {
        var items = ((IEnumerable<OfficialBrushes.Item>)typeof(CatalogBuilder.LocalBrushes).GetProperty("Items", Any)!.GetValue(null)!)
            .Where(i => !OfficialBrushes.Items.Contains(i)).ToList();
        const int Zoom = 2, W = 88, H = 40;
        var grid = new WrapPanel { Width = 5 * (W * Zoom + 20) };
        foreach (var item in items)
        {
            var image = new Image { Source = ImageUtil.ToBitmap(BrushPreview.Render(item.Brush, W, H)), Width = W * Zoom, Height = H * Zoom };
            Avalonia.Media.RenderOptions.SetBitmapInterpolationMode(image, Avalonia.Media.Imaging.BitmapInterpolationMode.None);
            grid.Children.Add(new Border
            {
                Background = AppTheme.InputBrush,
                BorderBrush = AppTheme.BorderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(4, 4, 4, 6),
                Margin = new Thickness(4),
                Child = new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        image,
                        new TextBlock { Text = item.Name, Foreground = AppTheme.TextBrush, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center },
                    },
                },
            });
        }
        var sheet = new Border { Background = AppTheme.PanelBrush, Padding = new Thickness(8), Child = grid };
        k.Dialog(() => new Window { Content = sheet, SizeToContent = SizeToContent.WidthAndHeight, Background = AppTheme.PanelBrush }.Show(), w =>
        {
            ShotKit.Pump(300);
            k.SaveControl(sheet, "tools-brush-tool-store", pad: 0);
        }, settleMs: 300);
    }

    private const string PulseScript = """
        effect({
          name: "Color pulse",
          description: "Pulses the sprite toward a color.",
          language: "en",
          tags: ["color", "flash"],
          animated: true,
          settings: [
            { key: "color", label: "Color", type: "color", default: "#ff6060" },
            { key: "strength", label: "Strength", type: "int", min: 0, max: 100, default: 60 },
          ],
          render(img, ctx, s) {
            const c = ctx.color("color", 0, 0);
            const k = s.strength / 100 * Math.sin(Math.PI * ctx.progress);
            const d = img.data;
            for (let i = 0; i < d.length; i += 4) {
              if (d[i + 3] === 0) continue;
              d[i] += Math.round((c.r - d[i]) * k);
              d[i + 1] += Math.round((c.g - d[i + 1]) * k);
              d[i + 2] += Math.round((c.b - d[i + 2]) * k);
            }
          },
        });
        """;
}
