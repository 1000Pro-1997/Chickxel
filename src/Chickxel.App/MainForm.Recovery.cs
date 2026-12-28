using System.Diagnostics;
using Chickxel.App.Localization;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.App;

// 복구 저장: 디스크에 프로젝트 파일이 없는(자동 저장이 맡지 않는) 문서 — 저장한 적 없는 새 문서, 아직 .chickxel이 없는 가져온 그림 — 의 사본을
// 편집이 멈출 때마다 앱 설정 폴더에 쓰고(RecoveryKeeper), 저장·닫기에 맞춰 정리하고, 갑자기 꺼진 뒤 다시 켜면 되살릴지 묻는다(RecoveryDialog).
public sealed partial class MainForm
{
    private readonly RecoveryKeeper _recovery = new(CrashGuard.RecoveryDirectory);

    /// <summary>
    /// 복구 사본을 쓸 때를 재는 타이머: 쓸 것이 생겼을 때만 돌고(<see cref="KickRecovery"/>), 기본 우선순위(Background)라 입력·입력기 연결을 밀어내지 않는다.
    /// </summary>
    private readonly DispatcherTimer _recoveryTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    /// <summary>마지막으로 문서가 바뀐 때, 타이머를 켠 때(아직 쓰지 않은 첫 변경), 마지막으로 사본 쓰기를 줄에 세운 때(<see cref="Stopwatch.GetTimestamp"/>).</summary>
    private long _recoveryEditedAt, _recoveryPendingSince, _recoveryWroteAt;

    /// <summary>복구 저장 실패는 실행마다 한 번만 알린다(디스크가 꽉 찼을 때 쓸 때마다 알리지 않게).</summary>
    private bool _recoveryFailureShown;

    /// <summary>
    /// 비상 저장을 했다(앱이 끝나는 중): 그 뒤로는 사본을 맞추지 않는다 — 끝나기까지 몇 초 더 도는 동안 타이머가 저장한 파일의 비상 사본
    /// (평소에는 복구 저장하지 않는 문서라 <see cref="SyncRecovery"/>가 지움)을 지우지 않게.
    /// </summary>
    private bool _recoveryFrozen;

    /// <summary>편집이 이만큼 멈추면 사본을 쓴다.</summary>
    private static readonly TimeSpan RecoveryIdle = TimeSpan.FromSeconds(2);
    /// <summary>쉬지 않고 고치는 중이어도 이만큼마다 쓴다.</summary>
    private static readonly TimeSpan RecoveryMaxWait = TimeSpan.FromSeconds(10);
    /// <summary>큰 문서는 사본 하나를 만들고 쓰는 데 걸린 시간의 이 배수만큼 띄엄띄엄 쓴다(<see cref="RecoveryMaxGap"/>까지).</summary>
    private const int RecoveryCostFactor = 10;
    private static readonly TimeSpan RecoveryMaxGap = TimeSpan.FromMinutes(2);

    /// <summary>복구 저장을 편집·끝내기·비상 저장에 잇는다(<see cref="WireEvents"/>에서 한 번).</summary>
    private void InitRecovery()
    {
        _ctx.UndoChanged += (_, _) => KickRecovery();
        _ctx.ProjectChanged += (_, _) => KickRecovery();
        _recoveryTimer.Tick += (_, _) => RecoveryTick();
        _recovery.Failed += ex => Dispatcher.UIThread.Post(() => RecoveryFailed(ex));
        // 앱이 끝날 수밖에 없는 오류에서는 수정된 문서를 복구 저장에 바로 쓴다(다음에 켤 때 되살릴지 묻게).
        Func<SpriteProject, bool> emergency = p =>
        {
            _recoveryFrozen = true;
            _recoveryTimer.Stop();
            return OpenDocs.Find(d => ReferenceEquals(d.Project, p)) is { IsDetached: false } doc && _recovery.SaveNow(doc);
        };
        CrashGuard.RecoverySave = emergency;
        Closed += (_, _) =>
        {
            if (CrashGuard.RecoverySave == emergency) CrashGuard.RecoverySave = null;
            EndRecovery();
        };
#if MOBILE
        // 모바일 OS는 배경으로 간 앱을 묻지 않고 끌 수 있다: 배경으로 갈 때 바로 쓰고 잠깐 기다린다.
        if (Application.Current?.TryGetFeature(typeof(Avalonia.Controls.ApplicationLifetimes.IActivatableLifetime))
            is Avalonia.Controls.ApplicationLifetimes.IActivatableLifetime lifetime)
            lifetime.Deactivated += (_, _) =>
            {
                if (!_settings.RecoverySave || WorkOverlay.IsActive) return;
                SyncRecovery();
                _recovery.Flush(TimeSpan.FromSeconds(3));
            };
#endif
    }

    /// <summary>문서가 바뀌었다(편집·실행취소·문서 바꿈): 사본을 쓸 때를 재기 시작한다. 획 중에도 불리므로 시각만 적는다.</summary>
    private void KickRecovery()
    {
        if (!_settings.RecoverySave || _recoveryFrozen) return;
        _recoveryEditedAt = Stopwatch.GetTimestamp();
        if (_recoveryTimer.IsEnabled) return;
        _recoveryPendingSince = _recoveryEditedAt;
        _recoveryTimer.Start();
    }

    /// <summary>
    /// 편집이 <see cref="RecoveryIdle"/> 동안 멈췄거나 첫 변경 뒤 <see cref="RecoveryMaxWait"/>가 지났으면 사본을 맞춘다(<see cref="SyncRecovery"/>).
    /// 앞 사본을 쓰는 중이거나, 큰 문서라 얼마 전에 썼으면 기다린다. 다 맞췄으면 다음 변경까지 타이머를 멈춘다.
    /// </summary>
    private void RecoveryTick()
    {
        if (!_settings.RecoverySave)
        {
            _recoveryTimer.Stop();
            return;
        }
        if (Stopwatch.GetElapsedTime(_recoveryEditedAt) < RecoveryIdle && Stopwatch.GetElapsedTime(_recoveryPendingSince) < RecoveryMaxWait) return;
        var gap = _recovery.LastCost * RecoveryCostFactor;
        if (WorkOverlay.IsActive || _recovery.IsWriting || Stopwatch.GetElapsedTime(_recoveryWroteAt) < (gap < RecoveryMaxGap ? gap : RecoveryMaxGap)) return;
        if (SyncRecovery()) _recoveryTimer.Stop();
    }

    /// <summary>
    /// 복구 저장할 문서인지: 디스크에 프로젝트 파일이 없는, 수정된 보통 문서(저장하지 않는 미리보기 장면은 빼고). 아무것도 그리지 않은 빈 새 문서와,
    /// 사본을 만들기에 너무 큰 문서(셀이 <see cref="MaxAutoSaveSnapshotBytes"/>를 넘음)는 뺀다.
    /// </summary>
    private bool RecoveryWanted(OpenDocument doc)
    {
        if (!_settings.RecoverySave || doc.IsDetached || doc.Project is not { IsDirty: true } p || p.Path is { } path && File.Exists(path)) return false;
        long bytes = ProjectIO.CelBytes(p);
        if (bytes > MaxAutoSaveSnapshotBytes) return false;
        return bytes > 0 || p.History.CanUndo || p.History.CanRedo || p.Layers.Any(l => l.Tiles is not null || l.Model is not null);
    }

    /// <summary>
    /// 열린 문서마다 사본을 맞춘다: 복구 저장할 문서는 마지막 사본 뒤로 바뀌었으면 다시 쓰고, 그 밖의 문서(저장함·수정 없음)는 사본을 지운다.
    /// 지금 쓸 수 없는 문서(획·끌기·떠 있는 선택·변형·캔버스 글씨 편집·묶음 기록 — 자동 저장과 같은 조건)는 건너뛰고 false(조금 뒤에 다시) —
    /// 지금 문서가 AI 차례처럼 오래 묶여 있어도 다른 탭의 문서는 그동안 쓴다.
    /// </summary>
    private bool SyncRecovery()
    {
        if (_recoveryFrozen) return true;
        bool settled = true, wrote = false;
        foreach (var doc in OpenDocs)
        {
            if (!RecoveryWanted(doc))
            {
                _recovery.Drop(doc);
                continue;
            }
            var p = doc.Project;
            if (p.IsStrokeActive || p.History.InGroup || ReferenceEquals(p, _ctx.Project) && (_canvas.IsDragging || _canvas.IsEditingText
                    || _ctx.Selection.IsFloating || _ctx.IsTransforming || _ctx.IsCanvasResizing))
            {
                settled = false;
                continue;
            }
            wrote |= _recovery.Save(doc);
        }
        if (wrote) _recoveryWroteAt = Stopwatch.GetTimestamp();
        return settled;
    }

    /// <summary>
    /// 탭을 닫아 문서를 놓았다(<see cref="ForgetDocument"/>, 끝낼 때는 남은 문서 모두): 저장하지 않고 닫았으면 마지막 상태의 사본을 보관함으로 옮기고
    /// (보관 기간 동안 파일 &gt; 복구 저장 문서 보기에서 되살릴 수 있음), 저장했거나 고친 것이 없으면 사본을 지운다.
    /// </summary>
    private void ForgetRecovery(OpenDocument doc) => _recovery.Close(doc, keep: RecoveryWanted(doc));

    /// <summary>
    /// 창이 닫혔다(저장할지는 이미 물었다): 남은 문서의 사본을 정리하고, 쓰기가 끝나면 이 실행의 세션을 지운다.
    /// 비상 저장을 한 뒤면 아무것도 건드리지 않는다(다음에 켤 때 되살릴 사본).
    /// </summary>
    private void EndRecovery()
    {
        _recoveryTimer.Stop();
        if (_recoveryFrozen) return;
        foreach (var doc in OpenDocs) ForgetRecovery(doc);
        _recovery.End(TimeSpan.FromSeconds(10));
    }

    /// <summary>
    /// 환경 설정을 바꿨다: 끄면 재던 것을 멈추고 열린 문서의 사본을 지우며(보관함의 사본은 그대로 — 보관 기간대로 정리), 켜면 다시 잰다.
    /// 바꾼 보관 기간이 지난 보관함 사본은 바로 지운다.
    /// </summary>
    private void ApplyRecoverySettings()
    {
        if (_settings.RecoverySave) KickRecovery();
        else
        {
            _recoveryTimer.Stop();
            foreach (var doc in OpenDocs) _recovery.Drop(doc);
        }
        _recovery.Store.Purge(_settings.RecoveryKeepDays, DateTime.UtcNow);
    }

    private void RecoveryFailed(Exception ex)
    {
        if (_recoveryFailureShown) return;
        _recoveryFailureShown = true;
        CrashGuard.Log(ex, UiStrings.Recovery_Title);
        ShowMessage(UiStrings.FormatRecovery_WriteFailed(error: ex.Message));
    }

    /// <summary>
    /// 켤 때(<see cref="LoadStartupContent"/>): 보관 기간이 지난 사본을 지우고, 갑자기 꺼진 지난 실행이 남긴 사본이 있으면 되살릴지 묻는다.
    /// 디스크 일은 작업 스레드에서 하고 창은 첫 화면이 뜬 뒤에 띄운다.
    /// </summary>
    private void StartRecovery()
        => _recovery.ClaimCrashedAsync(_settings.RecoveryKeepDays).ContinueWith(task => Dispatcher.UIThread.Post(() =>
        {
            if (task.Exception is { } error)
            {
                CrashGuard.Log(error.GetBaseException(), UiStrings.Recovery_Title);
                return;
            }
            if (task.Result.Count > 0 && IsVisible && !_closeConfirmed) ShowRecovery(task.Result.Select(e => e.Id).ToHashSet());
        }, DispatcherPriority.Background), TaskScheduler.Default);

    /// <summary>
    /// 파일 &gt; 복구 저장 문서 보기…(갑자기 꺼진 뒤 켜면 저절로 — <paramref name="justCrashed"/> = 방금 찾은 사본의 id, 미리 체크됨):
    /// 보관함의 사본을 골라 되살리거나 지운다.
    /// </summary>
    private void ShowRecovery(IReadOnlySet<string>? justCrashed = null)
    {
        int keepDays = _settings.RecoveryKeepDays;
        if (justCrashed is null) _recovery.Store.Purge(keepDays, DateTime.UtcNow);
        var dlg = new RecoveryDialog(_recovery.Store, justCrashed, keepDays);
        if (dlg.ShowDialog(this) == DialogResult.OK) RestoreRecovered(dlg.Checked);
    }

    /// <summary>
    /// 고른 사본을 새 탭으로 되살린다: 저장한 적 없는 수정된 새 문서로 열고(저장할 위치는 저장할 때 묻는다 — 원래 파일을 덮어쓰지 않게),
    /// 원래 이름을 임시 제목으로 붙인다. 사본은 이 실행의 사본으로 옮겨 가므로(<see cref="RecoveryStore.Adopt"/>) 되살린 뒤에도 계속 복구 저장된다.
    /// 읽지 못한 사본은 보관함에 그대로 두고 알린다.
    /// </summary>
    private void RestoreRecovered(IReadOnlyList<RecoveryEntry> entries)
    {
        int restored = 0;
        var errors = new List<string>();
        foreach (var kept in entries)
        {
            var name = RecoveryDialog.TitleOf(kept.Info);
            try
            {
                if (_recovery.Store.Adopt(kept) is not { } adopted)
                {
                    errors.Add(UiStrings.FormatRecovery_Gone(name: name));
                    continue;
                }
                SpriteProject p;
                try
                {
                    p = WorkOverlay.Run(this, UiStrings.Busy_Opening, _ => RecoveryKeeper.Load(adopted));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException
                                               or NotSupportedException or System.Text.Json.JsonException)
                {
                    _recovery.Store.Keep(adopted.Id, kept.Info.KeptUtc ?? DateTime.UtcNow, kept.Info.Crashed);
                    errors.Add(UiStrings.FormatRecovery_RestoreFailed(name: name, error: ex.Message));
                    continue;
                }
                p.TempTitle = kept.Info.TempTitle ?? (kept.Info.OriginalPath is { } original ? Path.GetFileNameWithoutExtension(original) : null);
                // 스크립트 효과는 첫 실행이 느려서 작업 스레드에서 미리 해석한다(파일을 열 때와 같음)
                if (p.ScriptHashes() is { Count: > 0 } scripts) Task.Run(() => Chickxel.Core.Scripting.ScriptLibrary.Prewarm(scripts));
                var doc = new OpenDocument(p, null);
                OpenInNewTab(doc);
                p.IsDirty = true;
                _recovery.Track(doc, adopted);
                restored++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                errors.Add(UiStrings.FormatRecovery_RestoreFailed(name: name, error: ex.Message));
            }
        }
        if (restored > 0)
        {
            ShowWorkspace(Workspace.Draw);
            ShowMessage(UiStrings.FormatRecovery_Restored(count: restored) + UnsavedSuffix);
        }
        if (errors.Count > 0) Ui.Error(this, string.Join("\n", errors));
    }
}
