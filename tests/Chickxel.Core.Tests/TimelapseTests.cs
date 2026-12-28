using System.IO.Compression;
using System.Text;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

/// <summary>
/// 그리는 과정 기록(타임랩스): 기록기(같은 장 건너뛰기·실행취소 연동·솎기·큰 캔버스 간격), 프로젝트 파일 왕복(공유 저장에서 빠짐·예전 파일·틀린 자료),
/// 내보내기(장면 고르기·크기 맞춤·GIF/APNG를 다시 읽어 확인).
/// </summary>
public class TimelapseTests : IDisposable
{
    private static readonly Color32 Red = new(255, 0, 0), Green = new(0, 255, 0), Blue = new(0, 0, 255);
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "chickxel-timelapse-" + Guid.NewGuid().ToString("N"));

    public TimelapseTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static SpriteProject Recording(int w = 8, int h = 8)
    {
        var p = new SpriteProject(w, h);
        p.Timelapse.Enabled = true;
        return p;
    }

    /// <summary>획 하나(점 하나)를 확정하고 기록이 끝나길 기다린다.</summary>
    private static void Dot(SpriteProject p, int x, int y, Color32 color, int layer = 0, int frame = 0)
    {
        var cel = p.BeginCelStroke(layer, frame);
        cel[x, y] = color;
        p.CommitCelStroke("dot");
        p.Timelapse.WaitIdle();
    }

    private static PixelImage Last(SpriteProject p) => p.Timelapse.Snapshot()[^1].Decode();

    private static MemoryStream Saved(SpriteProject p)
    {
        var ms = new MemoryStream();
        ProjectIO.Save(p, ms, null);
        ms.Position = 0;
        return ms;
    }

    private static List<string> EntryNames(Stream zipStream)
    {
        zipStream.Position = 0;
        using var zip = new ZipArchive(zipStream, ZipArchiveMode.Read, leaveOpen: true);
        return [.. zip.Entries.Select(e => e.FullName)];
    }

    /// <summary>ZIP 항목(이름, 내용)을 든 차례대로.</summary>
    private static List<(string Name, string Bytes)> Entries(Stream zipStream)
    {
        zipStream.Position = 0;
        using var zip = new ZipArchive(zipStream, ZipArchiveMode.Read, leaveOpen: true);
        var list = new List<(string, string)>();
        foreach (var e in zip.Entries)
        {
            using var s = e.Open();
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            list.Add((e.FullName, Convert.ToHexString(ms.ToArray())));
        }
        return list;
    }

    // ───────────── 기록기 ─────────────

    [Fact]
    public void Records_OneShotPerVisibleChange_AndSkipsUnchangedPicture()
    {
        var p = Recording();
        Assert.Equal(0, p.Timelapse.ShotCount); // 빈 새 문서는 켜도 빈 장을 남기지 않는다

        Dot(p, 1, 1, Red);
        Assert.Equal(1, p.Timelapse.ShotCount);
        Assert.True(Last(p).ContentEquals(p.Flatten(0)));

        // 그림이 그대로인 변경(이름 바꾸기)은 실행취소 단계는 되지만 장은 늘지 않는다
        p.SetLayerProperties(0, name: "renamed");
        p.Timelapse.WaitIdle();
        Assert.Equal(1, p.Timelapse.ShotCount);

        // 구조 변경(레이어 숨기기)도 보이는 결과가 바뀌면 한 장
        p.SetLayerProperties(0, visible: false);
        p.Timelapse.WaitIdle();
        Assert.Equal(2, p.Timelapse.ShotCount);
        Assert.True(Last(p).IsBlank());

        Dot(p, 2, 2, Green); // 숨긴 레이어에 그림 — 보이는 결과는 그대로
        Assert.Equal(2, p.Timelapse.ShotCount);
    }

    [Fact]
    public void Enabling_CapturesExistingPictureAsFirstShot_AndDisablingStopsRecording()
    {
        var art = TestUtil.RandomImage(6, 5, seed: 3);
        var p = SpriteProject.FromImage(art);
        Assert.False(p.Timelapse.Initialized);
        p.Timelapse.Enabled = true;
        p.Timelapse.WaitIdle();
        Assert.True(p.Timelapse.Initialized);
        Assert.Equal(1, p.Timelapse.ShotCount);
        Assert.True(Last(p).ContentEquals(art));

        p.Timelapse.Enabled = false;
        Dot(p, 0, 0, Red);
        Assert.Equal(1, p.Timelapse.ShotCount);

        // 다시 켜면 그 사이 바뀐 지금 그림부터 이어진다
        p.Timelapse.Enabled = true;
        p.Timelapse.WaitIdle();
        Assert.Equal(2, p.Timelapse.ShotCount);
        Assert.True(Last(p).ContentEquals(p.Flatten(0)));
    }

    [Fact]
    public void Records_TheFrameBeingEdited_WithEffectsOfVisibleLayers()
    {
        var p = Recording();
        p.AddFrame();
        p.Timelapse.WaitIdle();
        p.Timelapse.Frame = 1;
        Dot(p, 3, 3, Blue, frame: 1);
        Assert.True(Last(p).ContentEquals(p.Flatten(1)));
        Assert.Equal(Blue, Last(p)[3, 3]);

        // 프레임이 지워져 번호가 범위를 벗어나도 남은 프레임을 찍는다
        p.DeleteFrame(1);
        p.Timelapse.WaitIdle();
        Assert.True(Last(p).ContentEquals(p.Flatten(0)));
    }

    [Fact]
    public void Undo_RemovesShotsOfThatStep_RedoRestores_NewEditDiscards()
    {
        var p = Recording();
        Dot(p, 0, 0, Red);
        Dot(p, 1, 0, Green);
        var both = p.Timelapse.Snapshot();
        Assert.Equal(2, both.Length);

        Assert.True(p.Undo());
        Assert.Same(both[0], Assert.Single(p.Timelapse.Snapshot()));
        Assert.True(p.Redo());
        Assert.Equal(both, p.Timelapse.Snapshot());

        // 되돌린 뒤 새로 그리면 되돌린 획의 장은 영영 버려진다
        p.Undo();
        Dot(p, 2, 0, Blue);
        var shots = p.Timelapse.Snapshot();
        Assert.Equal(2, shots.Length);
        Assert.Same(both[0], shots[0]);
        Assert.Equal(default, shots[1].Decode()[1, 0]);
        Assert.Equal(Blue, shots[1].Decode()[2, 0]);
        Assert.False(p.Redo());

        // 끝까지 되돌리면 빈 기록
        p.Undo();
        p.Undo();
        Assert.Equal(0, p.Timelapse.ShotCount);
    }

    [Fact]
    public void Undo_OfGroupedSteps_RemovesEveryShotInTheGroup()
    {
        var p = Recording();
        Dot(p, 0, 0, Red);
        p.History.BeginGroup("ai");
        Dot(p, 1, 0, Green);
        Dot(p, 2, 0, Blue);
        p.History.EndGroup();
        p.Timelapse.WaitIdle();
        Assert.Equal(3, p.Timelapse.ShotCount);

        p.Undo();
        Assert.Equal(1, p.Timelapse.ShotCount);
        p.Redo();
        Assert.Equal(3, p.Timelapse.ShotCount);
        Assert.True(Last(p).ContentEquals(p.Flatten(0)));

        // 묶음을 닫지 않고 되돌려도(되돌리기가 먼저 닫음) 같다
        p.History.BeginGroup(null);
        Dot(p, 3, 0, Red);
        p.Undo();
        Assert.Equal(3, p.Timelapse.ShotCount);
    }

    [Fact]
    public void OverLimit_ThinsEveryOtherShot_AndThenRecordsEveryOtherChange()
    {
        var p = Recording(16, 16);
        p.Timelapse.ShotLimit = 8;
        for (int i = 0; i < 9; i++) Dot(p, i, 0, Red);
        // 9장 → 0·2·4·6·8번(처음과 마지막은 남음)
        var shots = p.Timelapse.Snapshot();
        Assert.Equal(5, shots.Length);
        Assert.Equal(2, p.Timelapse.Stride);
        Assert.Equal([1, 3, 5, 7, 9], shots.Select(s => s.Decode().Pixels.Count(c => c == Red)));

        // 그 뒤로는 변경 두 번마다 한 장 — 전체 구간이 같은 간격으로 남는다
        for (int i = 9; i < 13; i++) Dot(p, i, 0, Red);
        Assert.Equal([1, 3, 5, 7, 9, 11, 13], p.Timelapse.Snapshot().Select(s => s.Decode().Pixels.Count(c => c == Red)));
    }

    [Fact]
    public void OverByteLimit_Thins_AndNeverExceedsTheLimit()
    {
        var p = Recording(16, 16);
        Dot(p, 0, 0, Red);
        long one = p.Timelapse.ByteCount;
        p.Timelapse.ByteLimit = one * 4;
        for (int i = 1; i < 12; i++)
        {
            Dot(p, i, i, Red);
            Assert.InRange(p.Timelapse.ByteCount, 1, p.Timelapse.ByteLimit);
        }
        Assert.True(p.Timelapse.Stride > 1);
        Assert.InRange(p.Timelapse.ShotCount, 2, 4);
        Assert.Equal(p.Timelapse.Snapshot().Sum(s => (long)s.Png.Length), p.Timelapse.ByteCount);
    }

    [Fact]
    public void LargeCanvas_RendersOffThread_AndKeepsAMinimumInterval()
    {
        // 1백만 픽셀을 넘는 캔버스: 합성을 작업 스레드에서 하고, 찍는 사이에 최소 간격을 둔다
        var p = new SpriteProject(1100, 1000);
        long now = 0;
        p.Timelapse.Clock = () => now;
        p.Timelapse.Enabled = true;
        Dot(p, 5, 5, Red);
        Assert.Equal(1, p.Timelapse.ShotCount);
        Assert.Equal(Red, Last(p)[5, 5]);

        now += 10; // 간격 안의 변경은 건너뛴다
        Dot(p, 6, 5, Green);
        Assert.Equal(1, p.Timelapse.ShotCount);

        now += 1100L * 1000 * TimelapseRecorder.ThrottleMsPerMegapixel / (1 << 20) + 1;
        Dot(p, 7, 5, Blue);
        Assert.Equal(2, p.Timelapse.ShotCount);
        Assert.True(Last(p).ContentEquals(p.Flatten(0)));
    }

    [Fact]
    public void Clear_RemovesShots_AndCopyFromSharesThem()
    {
        var p = Recording();
        Dot(p, 0, 0, Red);
        Dot(p, 1, 1, Red);
        var copy = new SpriteProject(8, 8);
        copy.Timelapse.CopyFrom(p.Timelapse);
        Assert.True(copy.Timelapse.Enabled);
        Assert.Equal(p.Timelapse.Snapshot(), copy.Timelapse.Snapshot());

        p.Timelapse.Clear();
        Assert.Equal(0, p.Timelapse.ShotCount);
        Assert.Equal(0, p.Timelapse.ByteCount);
        Assert.True(p.Timelapse.Enabled);
        Assert.Equal(2, copy.Timelapse.ShotCount);
        p.Undo(); // 지운 뒤의 실행취소가 지운 장을 되살리지 않는다
        p.Redo();
        Assert.Equal(0, p.Timelapse.ShotCount);
    }

    // ───────────── 프로젝트 파일 ─────────────

    [Fact]
    public void ProjectFile_RoundTripsShots_WithoutReencodingOrDuplicating()
    {
        var p = Recording();
        Dot(p, 0, 0, Red);
        Dot(p, 1, 1, Green);
        p.Timelapse.ShotLimit = 2; // 간격(stride)도 저장되는지 보려고 한 번 솎는다
        Dot(p, 2, 2, Blue);
        var shots = p.Timelapse.Snapshot();
        Assert.Equal(2, p.Timelapse.Stride);

        var path = Path.Combine(_dir, "a.chickxel");
        ProjectIO.Save(p, path, null);
        using (var zip = ZipFile.OpenRead(path))
        {
            // 장은 ZIP 끝에, 찍을 때 압축한 바이트 그대로(ZIP 압축 없음)
            Assert.Equal([ProjectIO.TimelapseIndexEntryName, "timelapse/000000.png", "timelapse/000001.png"], zip.Entries.Select(e => e.FullName).TakeLast(3));
            var entry = zip.GetEntry("timelapse/000001.png")!;
            Assert.Equal(entry.Length, entry.CompressedLength);
            using var ms = new MemoryStream();
            using (var s = entry.Open()) s.CopyTo(ms);
            Assert.Equal(shots[1].Png, ms.ToArray());
        }

        var loaded = ProjectIO.Load(path, null);
        Assert.True(loaded.Timelapse.Initialized);
        Assert.True(loaded.Timelapse.Enabled);
        Assert.Equal(2, loaded.Timelapse.Stride);
        var read = loaded.Timelapse.Snapshot();
        Assert.Equal(shots.Select(s => (s.Width, s.Height, s.Hash)), read.Select(s => (s.Width, s.Height, s.Hash)));
        Assert.All(shots.Zip(read), pair => Assert.Equal(pair.First.Png, pair.Second.Png));
        Assert.False(loaded.IsDirty);

        // 다시 저장해도(다른 이름으로 저장 포함) 그대로이고, 연 뒤의 변경은 이어서 쌓인다
        var again = Path.Combine(_dir, "b.chickxel");
        ProjectIO.Save(loaded, again, null);
        Assert.Equal(2, ProjectIO.Load(again, null).Timelapse.ShotCount);
        Dot(loaded, 3, 3, Red);
        Dot(loaded, 4, 4, Red);
        ProjectIO.Save(loaded, again, null);
        var reopened = ProjectIO.Load(again, null);
        Assert.Equal(3, reopened.Timelapse.ShotCount);
        Assert.True(reopened.Timelapse.Snapshot()[^1].Decode().ContentEquals(reopened.Flatten(0)));
    }

    [Fact]
    public void SnapshotSave_ForAutoSave_WritesTheSameRecording()
    {
        var p = Recording();
        Dot(p, 0, 0, Red);
        Dot(p, 1, 1, Green);
        var path = Path.Combine(_dir, "auto.chickxel");
        var job = ProjectIO.BeginSave(p, null, path, snapshot: true);
        Dot(p, 2, 2, Blue); // 사본을 쓰는 동안의 편집은 이번 파일에 들어가지 않는다
        job.Run();
        job.Finish();
        Assert.Equal(2, ProjectIO.Load(path, null).Timelapse.ShotCount);
        Assert.Equal(3, p.Timelapse.ShotCount);
    }

    [Fact]
    public void SaveForSharing_LeavesTheRecordingOut()
    {
        var p = Recording();
        Dot(p, 0, 0, Red);
        using var shared = new MemoryStream();
        ProjectIO.SaveForSharing(p, shared);
        shared.Position = 0;
        Assert.DoesNotContain(EntryNames(shared), n => n.StartsWith("timelapse/", StringComparison.Ordinal));
        shared.Position = 0;
        var loaded = ProjectIO.Load(shared, null);
        Assert.False(loaded.Timelapse.Enabled);
        Assert.Equal(0, loaded.Timelapse.ShotCount);
        Assert.True(loaded.Flatten(0).ContentEquals(p.Flatten(0)));
        Assert.Equal(1, p.Timelapse.ShotCount); // 원래 문서의 기록은 그대로
    }

    [Fact]
    public void FilesWithoutRecording_StayAsBefore_AndOpenWithRecordingOff()
    {
        // 기록기를 쓰지 않은 문서·꺼 둔 문서: 타임랩스 항목이 없다(예전과 같은 파일)
        var plain = new SpriteProject(8, 8);
        Dot(plain, 1, 1, Red);
        var off = new SpriteProject(8, 8);
        off.Timelapse.Enabled = false;
        Dot(off, 1, 1, Red);
        using var a = Saved(plain);
        using var b = Saved(off);
        Assert.Equal(Entries(a), Entries(b));
        Assert.DoesNotContain(EntryNames(a), n => n.StartsWith("timelapse/", StringComparison.Ordinal));

        a.Position = 0;
        var loaded = ProjectIO.Load(a, null);
        Assert.True(loaded.Timelapse.Initialized); // 파일이 정했다 — 앱이 새 문서 기본값으로 켜지 않는다
        Assert.False(loaded.Timelapse.Enabled);
        Dot(loaded, 2, 2, Green);
        Assert.Equal(0, loaded.Timelapse.ShotCount);

        // 예전 판 파일(버전 6)
        var old = ProjectIO.Load(TestUtil.Fixture(Path.Combine("tree", "group-skins-v6.chickxel")), null);
        Assert.False(old.Timelapse.Enabled);
        Assert.Equal(0, old.Timelapse.ShotCount);
    }

    [Fact]
    public void RecordingIsInvisibleToReadersThatDoNotKnowIt()
    {
        // 타임랩스를 모르는 판은 project.json과 셀만 읽는다: 그 항목들이 기록이 없는 파일과 바이트까지 같으면 그림도 같다
        var with = Recording();
        var without = new SpriteProject(8, 8);
        foreach (var p in new[] { with, without })
        {
            Dot(p, 1, 1, Red);
            p.AddLayer();
            Dot(p, 2, 2, Green, layer: 1);
        }
        using var a = Saved(with);
        using var b = Saved(without);
        var known = Entries(b);
        var all = Entries(a);
        Assert.Equal(known, all.Where(e => !e.Name.StartsWith("timelapse/", StringComparison.Ordinal)));
        Assert.Equal(3, all.Count - known.Count); // 색인 + 장 2개
    }

    /// <summary>저장한 파일의 타임랩스 항목을 <paramref name="edit"/>로 바꾼 ZIP.</summary>
    private static MemoryStream Tampered(SpriteProject p, Action<ZipArchive> edit)
    {
        var ms = new MemoryStream();
        using (var saved = Saved(p)) saved.CopyTo(ms);
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Update, leaveOpen: true)) edit(zip);
        ms.Position = 0;
        return ms;
    }

    private static void Replace(ZipArchive zip, string name, byte[] bytes)
    {
        zip.GetEntry(name)?.Delete();
        using var s = zip.CreateEntry(name).Open();
        s.Write(bytes);
    }

    [Fact]
    public void BrokenRecording_IsSkippedWithWarnings_AndThePictureStillOpens()
    {
        var p = Recording();
        Dot(p, 0, 0, Red);
        Dot(p, 1, 1, Green);
        Dot(p, 2, 2, Blue);
        var picture = p.Flatten(0);

        // 색인이 깨짐 → 기록 없이, 꺼진 채로
        var warnings = new List<string>();
        using (var broken = Tampered(p, zip => Replace(zip, ProjectIO.TimelapseIndexEntryName, "{ not json"u8.ToArray())))
        {
            var loaded = ProjectIO.Load(broken, null, warnings);
            Assert.True(loaded.Flatten(0).ContentEquals(picture));
            Assert.False(loaded.Timelapse.Enabled);
            Assert.Equal(0, loaded.Timelapse.ShotCount);
            Assert.Single(warnings);
        }

        // 장 하나가 PNG가 아니고, 하나는 없고, 색인에 적힌 크기가 틀린 장이 하나
        warnings.Clear();
        using (var partial = Tampered(p, zip =>
               {
                   Replace(zip, "timelapse/000000.png", [1, 2, 3]);
                   zip.GetEntry("timelapse/000001.png")!.Delete();
               }))
        {
            var loaded = ProjectIO.Load(partial, null, warnings);
            Assert.True(loaded.Flatten(0).ContentEquals(picture));
            Assert.True(loaded.Timelapse.Enabled);
            Assert.True(Assert.Single(loaded.Timelapse.Snapshot()).Decode().ContentEquals(picture));
            Assert.Single(warnings);
        }

        // 색인이 같은 장을 한도보다 많이 가리켜도 한도까지만 읽는다(적힌 수·크기를 믿지 않음)
        warnings.Clear();
        var json = new StringBuilder("{\"version\":1,\"enabled\":true,\"stride\":1,\"shots\":[");
        var shot = p.Timelapse.Snapshot()[0];
        string one = $"{{\"file\":\"timelapse/000000.png\",\"w\":{shot.Width},\"h\":{shot.Height},\"hash\":\"{shot.Hash:x16}\"}}";
        json.AppendJoin(',', Enumerable.Repeat(one, TimelapseRecorder.MaxShots + 50)).Append("]}");
        using (var many = Tampered(p, zip => Replace(zip, ProjectIO.TimelapseIndexEntryName, Encoding.UTF8.GetBytes(json.ToString()))))
        {
            var loaded = ProjectIO.Load(many, null, warnings);
            Assert.Equal(TimelapseRecorder.MaxShots, loaded.Timelapse.ShotCount);
            Assert.InRange(loaded.Timelapse.ByteCount, 1, TimelapseRecorder.MaxBytes);
            Assert.Single(warnings);
        }

        // 다른 곳을 가리키는 이름·더 새 색인 판은 읽지 않는다
        warnings.Clear();
        using (var odd = Tampered(p, zip => Replace(zip, ProjectIO.TimelapseIndexEntryName,
                   Encoding.UTF8.GetBytes("{\"version\":1,\"enabled\":true,\"shots\":[{\"file\":\"cels/L0_F0.png\",\"w\":8,\"h\":8,\"hash\":\"0\"}]}"))))
            Assert.Equal(0, ProjectIO.Load(odd, null, warnings).Timelapse.ShotCount);
        using (var newer = Tampered(p, zip => Replace(zip, ProjectIO.TimelapseIndexEntryName, "{\"version\":99,\"enabled\":true,\"shots\":[]}"u8.ToArray())))
            Assert.False(ProjectIO.Load(newer, null, warnings).Timelapse.Enabled);
        Assert.Equal(2, warnings.Count);
    }

    // ───────────── 내보내기 ─────────────

    private static TimelapseShot Solid(int w, int h, Color32 color)
    {
        var image = new PixelImage(w, h);
        image.Clear(color);
        return TimelapseShot.Of(image);
    }

    [Fact]
    public void Film_PicksFramesEvenly_ToFitTheDuration()
    {
        var shots = Enumerable.Range(0, 1000).Select(i => Solid(1, 1, new Color32((uint)(0xFF000000 | i)))).ToList();

        // 2초에 1000장: 20ms보다 짧아질 수 없으므로 100장을 처음·끝 포함해 고르게
        var film = TimelapseFilm.Plan(shots, new TimelapseOptions { Seconds = 2, HoldSeconds = 1.5 });
        Assert.Equal((100, 20, 1500, 3500), (film.FrameCount, film.FrameMs, film.HoldMs, film.TotalMs));
        Assert.Equal(shots[0].Decode()[0, 0], film.Frame(0)[0, 0]);
        Assert.Equal(shots[999].Decode()[0, 0], film.Frame(99)[0, 0]);
        Assert.Equal(shots[(int)Math.Round(50 * 999 / 99.0)].Decode()[0, 0], film.Frame(50)[0, 0]);
        Assert.Equal(20 + 1500, film.DurationMs(99));

        // 장이 적으면 모두 쓰고 장마다 길게
        var slow = TimelapseFilm.Plan(shots.Take(4).ToList(), new TimelapseOptions { Seconds = 10, HoldSeconds = 0 });
        Assert.Equal((4, 2500, 10000), (slow.FrameCount, slow.FrameMs, slow.TotalMs));

        // 장마다 시간: 모든 장을 그 시간씩(하한 20ms)
        var each = TimelapseFilm.Plan(shots, new TimelapseOptions { FitDuration = false, FrameMs = 5, HoldSeconds = 0 });
        Assert.Equal((1000, 20, 20000), (each.FrameCount, each.FrameMs, each.TotalMs));
    }

    [Fact]
    public void Film_CentersSmallerShots_OnTheLargestCanvas_AndLimitsScale()
    {
        // 캔버스를 4×4 → 8×6으로 키운 기록
        var film = TimelapseFilm.Plan([Solid(4, 4, Red), Solid(8, 6, Blue)], new TimelapseOptions { FitDuration = false, Scale = 3 });
        Assert.Equal((8, 6, 24, 18), (film.Width, film.Height, film.OutputWidth, film.OutputHeight));
        var first = film.Frame(0);
        Assert.Equal((8, 6), (first.Width, first.Height));
        Assert.Equal(new System.Drawing.Rectangle(2, 1, 4, 4), first.GetOpaqueBounds());
        Assert.Equal(Red, first[2, 1]);
        Assert.True(film.Frame(1).Pixels.All(c => c == Blue));

        Assert.Equal(64, TimelapseFilm.MaxScale(16, 16));
        Assert.Equal(2, TimelapseFilm.MaxScale(2048, 1024));
        Assert.Equal(1, TimelapseFilm.MaxScale(8192, 100));
        Assert.Equal(2, TimelapseFilm.Plan([Solid(2048, 8, Red)], new TimelapseOptions { Scale = 16 }).Scale);
    }

    [Fact]
    public void Film_ReplacesUnreadableShot_WithThePreviousFrame()
    {
        var good = Solid(4, 4, Red);
        var bad = new TimelapseShot(4, 4, 1, [1, 2, 3, 4]);
        var film = TimelapseFilm.Plan([good, bad, Solid(4, 4, Blue)], new TimelapseOptions { FitDuration = false });
        Assert.Equal(Red, film.Frame(1)[0, 0]);
        Assert.Equal(Blue, film.Frame(2)[0, 0]);
        Assert.Equal(1, film.UnreadableShots);
    }

    /// <summary>그리는 과정을 흉내 낸 기록: 점을 하나씩 찍고 중간에 캔버스를 키운다.</summary>
    private static (SpriteProject Project, TimelapseShot[] Shots) Drawing()
    {
        var p = Recording(12, 10);
        for (int i = 0; i < 6; i++) Dot(p, 1 + i, 2 + i, i % 2 == 0 ? Red : Green);
        p.ResizeCanvas(16, 12, Anchor.Center);
        p.Timelapse.WaitIdle();
        for (int i = 0; i < 5; i++) Dot(p, 2 + 2 * i, 10, Blue);
        return (p, p.Timelapse.Snapshot());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Gif_ReadsBackWithTheSameFramesSizeAndTiming(bool transparent)
    {
        var (_, shots) = Drawing();
        Assert.Equal(12, shots.Length);
        var options = new TimelapseOptions
        {
            Format = TimelapseFormat.Gif, FitDuration = false, FrameMs = 40, Scale = 3, HoldSeconds = 1,
            Background = transparent ? null : new Color32(255, 255, 255),
        };
        var film = TimelapseFilm.Plan(shots, options);
        var path = Path.Combine(_dir, "t.gif");
        int steps = 0;
        var info = film.WriteGif(path, () => steps++);
        Assert.Equal(film.WriteSteps, steps);
        Assert.Equal((48, 36, 12, 12 * 40 + 1000, transparent), (info.Width, info.Height, info.FrameCount, info.TotalMs, info.Transparent));
        Assert.True(info.ExactPalette);

        var read = GifReader.Load(path);
        Assert.Equal((48, 36, 12), (read.Width, read.Height, read.FrameCount));
        Assert.Equal([.. Enumerable.Repeat(40, 11), 1040], read.DurationsMs);
        for (int i = 0; i < film.FrameCount; i++)
        {
            var expected = Chickxel.Core.Edit.ImageTransform.ScaleNearest(GifWriter.Prepare(film.Frame(i), options.Background), 48, 36);
            Assert.True(read.Images[i].ContentEquals(expected), $"frame {i}");
        }
    }

    [Fact]
    public void Gif_WritesOnlyTheChangedBox_WhenOpaque()
    {
        // 한 점씩 바뀌는 큰 그림: 불투명하면 달라진 네모만 써서 통째로 쓰는 것보다 훨씬 작다(풀면 같은 그림)
        var frames = new List<PixelImage>();
        var canvas = TestUtil.RandomImage(64, 64, seed: 5, opaque: true);
        for (int i = 0; i < canvas.Pixels.Length; i++) canvas.Pixels[i] = new Color32((uint)(0xFF000000 | (canvas.Pixels[i].Argb & 0x030303)));
        for (int i = 0; i < 20; i++)
        {
            canvas[3 * i, 2 * i] = Red;
            frames.Add(canvas.Clone());
        }
        var options = new GifOptions();
        using var whole = new MemoryStream();
        GifWriter.Write([.. frames.Select(f => new GifFrame(f, 50))], whole, options);
        using var boxes = new MemoryStream();
        var info = GifWriter.WriteSequence(frames.Count, i => frames[i], _ => 50, boxes, options);
        Assert.False(info.Transparent);
        Assert.True(boxes.Length * 5 < whole.Length, $"{boxes.Length} vs {whole.Length}");
        boxes.Position = 0;
        var read = GifReader.Read(boxes);
        Assert.Equal(20, read.FrameCount);
        Assert.All(read.Images.Zip(frames), pair => Assert.True(pair.First.ContentEquals(pair.Second)));

        // 색이 256개를 넘으면 장마다 팔레트를 줄인다(크기·장 수·시간은 그대로)
        var rich = Enumerable.Range(0, 3).Select(i => TestUtil.RandomImage(40, 40, seed: 10 + i, opaque: true)).ToList();
        using var lossy = new MemoryStream();
        var lossyInfo = GifWriter.WriteSequence(3, i => rich[i], _ => 30, lossy, new GifOptions { Scale = 2 });
        Assert.False(lossyInfo.ExactPalette);
        lossy.Position = 0;
        var lossyRead = GifReader.Read(lossy);
        Assert.Equal((80, 80, 3), (lossyRead.Width, lossyRead.Height, lossyRead.FrameCount));
        Assert.Equal([30, 30, 30], lossyRead.DurationsMs);
        Assert.Throws<ArgumentException>(() => GifWriter.WriteSequence(2, i => i == 0 ? rich[0] : frames[0], _ => 30, new MemoryStream(), options));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Apng_ReadsBackWithTheSameFramesSizeAndTiming(bool transparent)
    {
        var (project, shots) = Drawing();
        var options = new TimelapseOptions
        {
            Format = TimelapseFormat.Apng, Seconds = 1.2, Scale = 2, HoldSeconds = 0.5,
            Background = transparent ? null : new Color32(20, 30, 40),
        };
        var film = TimelapseFilm.Plan(shots, options);
        Assert.Equal((12, 100), (film.FrameCount, film.FrameMs));
        var path = Path.Combine(_dir, "t.png");
        int steps = 0;
        film.WriteApng(path, () => steps++);
        Assert.Equal(film.WriteSteps, steps);

        var read = ApngReader.Load(path)!;
        Assert.Equal((32, 24, 12), (read.Width, read.Height, read.FrameCount));
        Assert.Equal([.. Enumerable.Repeat(100, 11), 600], read.DurationsMs);
        // 마지막 장면 = 지금 그림(배경 위에, 2배)
        var final = project.Flatten(0);
        var expected = Chickxel.Core.Edit.ImageTransform.ScaleNearest(transparent ? final : GifWriter.Prepare(final, options.Background), 32, 24);
        Assert.True(read.Images[^1].ContentEquals(expected));
        // 캔버스를 키우기 전 장면은 가운데에(12×10 → 16×12: 2, 1만큼 안쪽)
        Assert.Equal(Red, read.Images[0][(1 + 2) * 2, (2 + 1) * 2]);
    }

    [Fact]
    public void VideoFrames_RepeatTheLastFrame_ForTheHold()
    {
        var film = TimelapseFilm.Plan([Solid(2, 2, Red), Solid(2, 2, Green), Solid(2, 2, Blue)],
            new TimelapseOptions { Format = TimelapseFormat.Mp4, FitDuration = false, FrameMs = 100, HoldSeconds = 0.3 });
        var frames = film.VideoFrames();
        Assert.Equal(3 + 3, frames.Count); // 300ms ÷ 100ms → 3장
        Assert.Equal([Red, Green, Blue, Blue, Blue, Blue], frames.Select(f => f[0, 0]));
    }
}
