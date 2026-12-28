using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

/// <summary>저장한 적 없는 문서의 복구 저장 보관소: 갑자기 꺼진 실행의 사본만 가져오고, 저장하지 않고 닫은 사본은 보관 기간 동안 둔다.</summary>
public class RecoveryStoreTests
{
    private static readonly DateTime Now = new(2026, 12, 27, 5, 0, 0, DateTimeKind.Utc);

    private static RecoveryInfo Info(string title, string? original = null)
        => new(title, null, original, Now, 8, 6, 2, 1);

    private static string WriteBytes(RecoveryStore store, string title, params byte[] bytes)
    {
        var id = RecoveryStore.NewId();
        Assert.True(store.Write(id, Info(title), s => s.Write(bytes)));
        return id;
    }

    [Fact]
    public void Copy_of_a_crashed_run_is_claimed_and_opens_with_the_same_pixels()
    {
        using var dir = new TempDir();
        var project = new SpriteProject(8, 6);
        project.SetCel(0, 0, TestUtil.RandomImage(8, 6, seed: 3));
        project.AddFrame();
        project.SetCel(0, 1, TestUtil.RandomImage(8, 6, seed: 4));
        var crashed = new RecoveryStore(dir.Path);
        var copy = ProjectIO.SnapshotForRecovery(project, null);
        Assert.True(crashed.Write(RecoveryStore.NewId(), Info("hero", @"C:\art\hero.png"), s => ProjectIO.Save(copy, s, null)));
        crashed.Dispose(); // 잠금만 놓임 = 갑자기 꺼짐

        using var next = new RecoveryStore(dir.Path);
        var claimed = Assert.Single(next.ClaimCrashed(Now));
        Assert.True(claimed.Info.Crashed);
        Assert.Equal("hero", claimed.Info.Title);
        Assert.Equal(@"C:\art\hero.png", claimed.Info.OriginalPath);
        Assert.Equal(Now, claimed.Info.KeptUtc);
        Assert.Equal(claimed.Id, Assert.Single(next.Kept()).Id);
        Assert.NotNull(RecoveryStore.ReadThumbnail(claimed.FilePath));

        var adopted = next.Adopt(claimed);
        Assert.NotNull(adopted);
        Assert.Empty(next.Kept());
        SpriteProject restored;
        using (var file = File.OpenRead(adopted.FilePath)) restored = ProjectIO.Load(file, null);
        Assert.Null(restored.Path);
        Assert.Equal(2, restored.Frames.Count);
        Assert.Equal(project.GetCel(0, 0)!.Pixels, restored.GetCel(0, 0)!.Pixels);
        Assert.Equal(project.GetCel(0, 1)!.Pixels, restored.GetCel(0, 1)!.Pixels);
    }

    [Fact]
    public void Snapshot_is_independent_and_leaves_the_document_untouched()
    {
        var project = new SpriteProject(4, 4);
        var before = TestUtil.RandomImage(4, 4, seed: 5);
        project.SetCel(0, 0, before.Clone());
        project.ExportedFiles = ["a.png"];
        project.IsDirty = true;
        long stamp = project.ChangeStamp;

        var copy = ProjectIO.SnapshotForRecovery(project, null);
        Assert.Null(project.Path);
        Assert.True(project.IsDirty);
        Assert.Equal(["a.png"], project.ExportedFiles);
        Assert.Equal(stamp, project.ChangeStamp);

        // 사본을 쓰는 동안 원래 문서를 고쳐도 사본은 그대로다
        project.GetCel(0, 0)!.Clear(new Color32(1, 2, 3, 255));
        Assert.Equal(before.Pixels, copy.GetCel(0, 0)!.Pixels);
    }

    [Fact]
    public void Running_app_keeps_its_copies_from_other_runs()
    {
        using var dir = new TempDir();
        using var running = new RecoveryStore(dir.Path);
        WriteBytes(running, "open", 1, 2, 3);

        using var other = new RecoveryStore(dir.Path);
        Assert.Empty(other.ClaimCrashed(Now));
        Assert.Empty(other.Kept());

        // 그 실행이 꺼지면 그때 가져온다
        running.Dispose();
        Assert.Equal("open", Assert.Single(other.ClaimCrashed(Now)).Info.Title);
    }

    [Fact]
    public void Clean_exit_leaves_nothing_to_recover()
    {
        using var dir = new TempDir();
        var store = new RecoveryStore(dir.Path);
        WriteBytes(store, "discarded", 1);
        store.EndSession();

        using var next = new RecoveryStore(dir.Path);
        Assert.Empty(next.ClaimCrashed(Now));
        Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(dir.Path, "Sessions")));
        // 끝난 뒤 늦게 온 쓰기는 사본을 되살리지 않는다
        Assert.False(store.Write(RecoveryStore.NewId(), Info("late"), s => s.WriteByte(1)));
        Assert.Empty(next.ClaimCrashed(Now));
    }

    [Fact]
    public void Saved_document_copy_is_gone_even_if_the_app_then_crashes()
    {
        using var dir = new TempDir();
        var store = new RecoveryStore(dir.Path);
        var saved = WriteBytes(store, "saved", 1);
        WriteBytes(store, "unsaved", 2);
        store.Remove(saved);
        store.Dispose();

        using var next = new RecoveryStore(dir.Path);
        Assert.Equal("unsaved", Assert.Single(next.ClaimCrashed(Now)).Info.Title);
    }

    [Fact]
    public void Closed_without_saving_is_kept_until_the_keep_days_pass()
    {
        using var dir = new TempDir();
        using var store = new RecoveryStore(dir.Path);
        var id = WriteBytes(store, "sketch", 9, 9);
        Assert.True(store.Keep(id, Now));
        Assert.False(store.Keep(id, Now)); // 이미 옮김

        var kept = Assert.Single(store.Kept());
        Assert.False(kept.Info.Crashed);
        Assert.Equal(Now, kept.Info.KeptUtc);
        Assert.Equal([9, 9], File.ReadAllBytes(kept.FilePath));
        // 닫은 사본은 갑자기 꺼진 것으로 다시 잡히지 않는다
        Assert.Empty(store.ClaimCrashed(Now));

        Assert.Equal(0, store.Purge(7, Now.AddDays(6.9)));
        Assert.Single(store.Kept());
        Assert.Equal(0, store.Purge(0, Now.AddDays(5000))); // 0 = 제한 없음
        Assert.Single(store.Kept());
        Assert.Equal(1, store.Purge(7, Now.AddDays(7)));
        Assert.Empty(store.Kept());
        Assert.False(File.Exists(kept.FilePath));
    }

    [Fact]
    public void Kept_copy_goes_to_only_one_of_two_runs()
    {
        using var dir = new TempDir();
        using var store = new RecoveryStore(dir.Path);
        store.Keep(WriteBytes(store, "sketch", 7), Now);
        var kept = Assert.Single(store.Kept());

        using var first = new RecoveryStore(dir.Path);
        using var second = new RecoveryStore(dir.Path);
        var adopted = first.Adopt(kept);
        Assert.NotNull(adopted);
        Assert.Null(second.Adopt(kept));
        Assert.Equal([7], File.ReadAllBytes(adopted.FilePath));

        // 되살리지 못한 사본은 보관함으로 돌려놓는다(보관 기간·갑자기 꺼짐 표시 그대로)
        Assert.True(first.Keep(adopted.Id, Now.AddDays(-3), crashed: true));
        var back = Assert.Single(second.Kept());
        Assert.True(back.Info.Crashed);
        Assert.Equal(Now.AddDays(-3), back.Info.KeptUtc);
    }

    [Fact]
    public async Task Write_that_started_earlier_does_not_replace_a_newer_copy()
    {
        using var dir = new TempDir();
        var store = new RecoveryStore(dir.Path);
        var id = RecoveryStore.NewId();
        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        // 느린 쓰기(작업 스레드의 사본 쓰기)가 도는 동안 비상 저장이 같은 사본을 새로 쓴다
        var slow = Task.Run(() => store.Write(id, Info("old"), s =>
        {
            started.Set();
            release.Wait();
            s.WriteByte(1);
        }));
        started.Wait();
        Assert.True(store.Write(id, Info("new"), s => s.WriteByte(2)));
        release.Set();
        Assert.False(await slow);
        store.Dispose();

        using var next = new RecoveryStore(dir.Path);
        var claimed = Assert.Single(next.ClaimCrashed(Now));
        Assert.Equal("new", claimed.Info.Title);
        Assert.Equal([2], File.ReadAllBytes(claimed.FilePath));
        Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(dir.Path, "Sessions")));
    }

    [Fact]
    public void Copy_half_moved_when_the_app_died_is_claimed_once_with_its_own_info()
    {
        using var dir = new TempDir();
        var crashed = new RecoveryStore(dir.Path);
        var id = WriteBytes(crashed, "sketch", 3);
        crashed.Dispose();
        // 보관함으로 옮기다 꺼짐: 보관함에는 정보만 먼저 쓰였고 사본은 아직 세션 폴더에 있다
        var kept = Path.Combine(dir.Path, "Kept");
        Directory.CreateDirectory(kept);
        File.WriteAllText(Path.Combine(kept, id + ".json"), "{}");

        using var next = new RecoveryStore(dir.Path);
        Assert.Empty(next.Kept()); // 사본 없는 정보는 항목이 아니다
        var claimed = Assert.Single(next.ClaimCrashed(Now));
        Assert.Equal("sketch", claimed.Info.Title);
        Assert.Equal([3], File.ReadAllBytes(claimed.FilePath));
        Assert.Equal("sketch", Assert.Single(next.Kept()).Info.Title);
    }

    [Fact]
    public void Crash_before_the_info_was_written_still_recovers_the_copy()
    {
        using var dir = new TempDir();
        var session = Path.Combine(dir.Path, "Sessions", "20261227-050000-dead");
        Directory.CreateDirectory(session);
        File.WriteAllBytes(Path.Combine(session, "abc" + SpriteProject.FileExtension), [4, 5]);
        File.WriteAllBytes(Path.Combine(session, "abc.7.tmp"), [0]); // 쓰다 만 임시 파일

        using var store = new RecoveryStore(dir.Path);
        var claimed = Assert.Single(store.ClaimCrashed(Now));
        Assert.Equal("", claimed.Info.Title);
        Assert.True(claimed.Info.Crashed);
        Assert.Equal([4, 5], File.ReadAllBytes(claimed.FilePath));
        Assert.False(Directory.Exists(session));
    }

    [Fact]
    public void Copy_with_broken_info_stays_recoverable_and_lone_pieces_are_swept_after_a_day()
    {
        using var dir = new TempDir();
        using var store = new RecoveryStore(dir.Path);
        store.Keep(WriteBytes(store, "good", 1), Now);
        var kept = Path.Combine(dir.Path, "Kept");
        File.WriteAllText(Path.Combine(kept, "broken.json"), "{ not json");
        var brokenData = Path.Combine(kept, "broken" + SpriteProject.FileExtension);
        File.WriteAllBytes(brokenData, [8]);
        var orphan = Path.Combine(kept, "orphan" + SpriteProject.FileExtension);
        File.WriteAllBytes(orphan, [1]);

        // 정보가 깨져도 사본은 이름 없이 보이고(되살릴 수 있음), 짝 없는 조각은 목록에 없다
        var entries = store.Kept();
        Assert.Equal(["", "good"], entries.Select(e => e.Info.Title).Order());
        Assert.Equal(brokenData, entries.Single(e => e.Info.Title == "").FilePath);

        // 짝 없는 조각은 하루가 지나야 지운다(지금 옮기는 중일 수 있음)
        store.Purge(0, DateTime.UtcNow);
        Assert.True(File.Exists(orphan));
        store.Purge(0, DateTime.UtcNow.AddDays(2));
        Assert.False(File.Exists(orphan));
        Assert.Equal(2, store.Kept().Count);

        // 깨진 정보의 사본도 보관 기간이 지나면 지운다
        store.Purge(7, DateTime.UtcNow.AddDays(8));
        Assert.False(File.Exists(brokenData));
    }
}
