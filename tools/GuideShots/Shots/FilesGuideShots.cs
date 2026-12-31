using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Chickxel.App;
using Chickxel.App.Localization;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace GuideShots;

/// <summary>
/// 파일 장의 복구 저장(files-recovery)·타임랩스(files-timelapse)와 시작하기 장의 GitHub 별 부탁 창(start-feedback-star) 그림.
/// 예시 문서는 마스코트 병아리(<c>docs/assets/mascot/</c>)로 만든다.
/// </summary>
internal static class FilesGuideShots
{
    private static PixelImage Mascot(string name) => PngIO.Load(Path.Combine(ShotKit.Root, "docs", "assets", "mascot", name + ".png"));

    /// <summary>병아리 그림 한 장짜리 문서(캔버스 = 그림 크기).</summary>
    private static SpriteProject ChickProject(string mascot)
    {
        var img = Mascot(mascot);
        var p = new SpriteProject(img.Width, img.Height);
        p.SetCel(0, 0, img);
        return p;
    }

    /// <summary>컨트롤을 감싸는 묶음 상자의 창 좌표 사각형.</summary>
    private static Rect GroupOf(Control c, Visual top) => ShotKit.Bounds(c.FindAncestorOfType<GroupBox>(includeSelf: true)!, top);

    /// <summary>대화상자 전체(그려 넣은 제목 줄 포함)를 왼쪽에 번호 자리를 두고 찍는다(<c>FilesShots.SaveWindow</c>와 같음).</summary>
    private static string SaveWindow(ShotKit k, Window w, string name, IEnumerable<Mark> marks, int firstNumber, double margin = 22)
    {
        var frame = k.Capture(w);
        int bar = ShotKit.TitleHeight;
        var size = new PixelSize(frame.PixelSize.Width + (int)margin, frame.PixelSize.Height + bar);
        using var target = new RenderTargetBitmap(size, new Vector(96, 96));
        using (var ctx = target.CreateDrawingContext())
        {
            using (ctx.PushTransform(Matrix.CreateTranslation(margin, 0)))
                ShotKit.DrawTitleBar(ctx, w.Title ?? "Chickxel", frame.PixelSize.Width);
            ctx.DrawImage(frame, new Rect(margin, bar, frame.PixelSize.Width, frame.PixelSize.Height));
            ShotKit.DrawMarks(ctx, marks.Select(mk => mk.In(w).Translate(new Vector(margin, bar))), firstNumber,
                new Rect(0, 0, size.Width, size.Height));
        }
        return k.Write(target, name);
    }

    // ───────────── 복구 저장 ─────────────

    /// <summary>
    /// 복구 저장 문서 창(파일 &gt; 복구 저장 문서 보기…): ① 갑자기 꺼졌을 때 열려 있던 문서(저장한 적 없는 새 문서 · 가져온 그림) ② 저장하지 않고 닫은 문서
    /// ③ 삭제 ④ 되살리기. 갑자기 꺼진 뒤 켤 때처럼 첫 묶음은 미리 체크된다.
    /// </summary>
    [Shot("files-recovery")]
    public static void Recovery(ShotKit k)
    {
        var m = ToolFileHelp.Open(k, ToolFileHelp.Sample(k));
        ToolFileHelp.HideFiles(k, m);
        var crashed = new HashSet<string>();
        using (var store = new RecoveryStore(CrashGuard.RecoveryDirectory))
        {
            void Add(string mascot, string title, string? original, DateTime saved, bool crash, int frames = 1)
            {
                var p = ChickProject(mascot);
                for (int i = 1; i < frames; i++) p.AddFrame();
                var id = RecoveryStore.NewId();
                var info = new RecoveryInfo(title, null, original, saved.ToUniversalTime(), p.Width, p.Height, p.Frames.Count, p.Layers.Count);
                store.Write(id, info, s => ProjectIO.Save(p, s, null));
                store.Keep(id, saved.ToUniversalTime(), crashed: crash);
                if (crash) crashed.Add(id);
            }
            Add("chick-knight", "knight idle", null, new DateTime(2026, 10, 27, 14, 12, 0, DateTimeKind.Local), crash: true, frames: 4);
            Add("chick-painter", "chick painter.png", Path.Combine(k.WorkDir, "chick painter.png"), new DateTime(2026, 10, 27, 14, 9, 0, DateTimeKind.Local), crash: true);
            Add("chick-wizard", "wizard cast", null, new DateTime(2026, 10, 25, 18, 40, 0, DateTimeKind.Local), crash: false, frames: 6);
        }
        // 날짜는 영어 화면에 맞게 영어(미국) 형식으로
        System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("en-US");
        k.Dialog(() => ShotKit.Call(m, "ShowRecovery", crashed), w =>
        {
            var groups = ShotKit.All<GroupBox>(w).Where(g => g.IsEffectivelyVisible).OrderBy(g => ShotKit.Bounds(g, w).Y).ToList();
            var delete = ShotKit.Get<Control>(w, "_delete");
            var restore = ShotKit.FindText(w, UiStrings.S_TrashDialog_TrashDialog_2C94038691, ancestorControl: true);
            SaveWindow(k, w, "files-recovery", [groups[0], groups[1], delete, restore], 1);
        });
    }

    // ───────────── 타임랩스 ─────────────

    /// <summary>
    /// 파일 &gt; 타임랩스 내보내기… 창: 빈 캔버스에 연필로 병아리를 한 줄씩 그린 기록(장마다 한 획). ① 기록 ② 형식 ③ 속도 ④ 그림(배율·마지막 장면 멈춤)
    /// ⑤ 배경 ⑥ 미리보기와 요약 줄 ⑦ 내보내기.
    /// </summary>
    [Shot("files-timelapse")]
    public static void Timelapse(ShotKit k)
    {
        var chick = Mascot("chick-original");
        int w = chick.Width + 2, h = chick.Height + 2;
        var blank = new SpriteProject(w, h);
        var path = Path.Combine(k.WorkDir, "chick drawing" + SpriteProject.FileExtension);
        ProjectIO.Save(blank, path, null);
        var m = ToolFileHelp.Open(k, path);
        ToolFileHelp.HideFiles(k, m);
        var ctx = ToolFileHelp.Ctx(m);
        ctx.Project!.Timelapse.Enabled = true;
        ToolFileHelp.Tool(k, "연필");
        // 줄마다 같은 색이 이어지는 구간을 한 획으로 긋는다(바깥 테두리부터 보이게 위에서 아래로).
        for (int y = 0; y < chick.Height; y++)
        {
            int x = 0;
            while (x < chick.Width)
            {
                var c = chick.Pixels[y * chick.Width + x];
                if (c.A == 0)
                {
                    x++;
                    continue;
                }
                int end = x;
                while (end + 1 < chick.Width && chick.Pixels[y * chick.Width + end + 1] == c) end++;
                ctx.Primary = c;
                k.Drag(m, ToolFileHelp.At(m, x + 1.5, y + 1.5), ToolFileHelp.At(m, end + 1.5, y + 1.5), steps: Math.Max(2, end - x + 1));
                x = end + 1;
            }
        }
        k.Settle(300);
        ctx.Project!.Timelapse.WaitIdle();
        k.Dialog(() => k.Command("파일/타임랩스 내보내기…"), d =>
        {
            ShotKit.Pump(800);
            // 미리보기는 실제 시간으로 재생된다: 재생을 멈추고 병아리가 3/4쯤 그려진 장면(그리는 중인 모습)을 직접 보인다.
            var player = ShotKit.Get<Control>(d, "_preview");
            ShotKit.Get<Avalonia.Threading.DispatcherTimer>(player, "_timer").Stop();
            ShotKit.Pump(300);
            var film = ShotKit.Get<TimelapseFilm>(player, "_film");
            ShotKit.Set(player, "_bitmap", ImageUtil.ToBitmap(film.Frame(film.FrameCount * 3 / 4)));
            player.InvalidateVisual();
            ShotKit.Pump(300);
            var record = ShotKit.Get<Control>(d, "_record");
            var format = ShotKit.Get<Control>(d, "_format");
            var fit = ShotKit.Get<Control>(d, "_fit");
            var scale = ShotKit.Get<Control>(d, "_scale");
            var transparent = ShotKit.Get<Control>(d, "_bgTransparent");
            var preview = ShotKit.Bounds(ShotKit.Get<Control>(d, "_preview"), d).Union(ShotKit.Bounds(ShotKit.Get<Control>(d, "_summary"), d));
            var export = ShotKit.FindText(d, UiStrings.Anim_FileExportOk, ancestorControl: true);
            SaveWindow(k, d, "files-timelapse",
                [GroupOf(record, d), GroupOf(format, d), GroupOf(fit, d), GroupOf(scale, d), GroupOf(transparent, d), preview, export], 1);
        }, settleMs: 1200);
    }

    // ───────────── GitHub 별 부탁 창 ─────────────

    /// <summary>
    /// GitHub 별 부탁 창에서 GitHub CLI 없이 단추를 누른 뒤 펼쳐지는 GitHub에서 직접 별 주기 묶음: ⑧ 저장소 페이지 그림·단계 ⑨ 바로가기 단추.
    /// 시작하기 장 제보·아이디어 쪽의 앞 그림(①~⑦)에 이어 번호를 붙인다.
    /// </summary>
    [Shot("start-feedback-star")]
    public static void StarGuide(ShotKit k)
    {
        var m = ToolFileHelp.Open(k, ToolFileHelp.Sample(k));
        k.Dialog(() => StarPromptDialog.Ask(m), w =>
        {
            var guide = ShotKit.Get<GroupBox>(w, "_guide");
            var note = ShotKit.Get<TextBlock>(w, "_note");
            note.Text = UiStrings.StarPrompt_OpenedPage;
            note.IsVisible = true;
            guide.IsVisible = true;
            ShotKit.Pump(600);
            // ⑧ 저장소 페이지 그림과 단계 글 ⑨ 바로가기 단추(제목 옆 GitHub CLI 정보박스는 번호 없이 — 번호가 제목 글자를 가림).
            var links = ShotKit.All<WrapPanel>(guide).First();
            var rows = ((Panel)links.GetVisualParent()!).Children;
            int at = rows.IndexOf(links);
            var steps = ShotKit.Bounds(rows[0], w).Union(ShotKit.Bounds(rows[at - 1], w));
            SaveWindow(k, w, "start-feedback-3", [steps.Inflate(new Thickness(4, 2)), links], 8);
        });
    }
}
