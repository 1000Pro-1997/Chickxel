using System.Diagnostics;
using System.Runtime.InteropServices;
using Chickxel.App.Localization;
using Chickxel.Core.Community;

namespace Chickxel.App;

/// <summary>
/// 익명 사용 통계(환경 설정 <see cref="AppSettings.UsageStats"/>, 처음엔 켜짐): <see cref="UsageClock.Interval"/>(1분)마다 앱을 쓰고 있었는지 재고
/// (<c>active</c> — 앱 창이 앞에 있고 최근에 입력이 있음), 켜자마자 한 번과 그 뒤 몇 분마다 무작위 설치 ID(<see cref="AppSettings.UsageInstallId"/>,
/// 처음 보낼 때 만듦)·앱 버전·OS·화면 언어·쓴 분을 <see cref="CommunityClient.ReportUsageAsync"/>로 보낸다(로그인했으면 그 계정과 이어짐).
/// 연결 문제면 그 분을 남겨 다음에 다시, 예전 서버(404)면 이번 실행 동안 멈춘다. 개발 빌드는 보내지 않는다.
/// </summary>
internal sealed class UsageStats
{
    private readonly DispatcherTimer _timer = new() { Interval = UsageClock.Interval };
    private readonly UsageClock _clock = new();
    private readonly Stopwatch _running = Stopwatch.StartNew();
    private readonly AppSettings _settings;
    private readonly Func<bool> _active;
    private bool _sending, _firstSent;

    public UsageStats(AppSettings settings, Func<bool> active)
    {
        _settings = settings;
        _active = active;
        if (AppInfo.IsDevBuild) return;
        _clock.Tick(_running.Elapsed, active: false);
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
        // 켜자마자 한 번(설치·버전 알림) — 창이 뜬 뒤에
        Dispatcher.UIThread.Post(Tick, DispatcherPriority.Background);
    }

    public void Stop() => _timer.Stop();

    private static string Os()
    {
        string os = OperatingSystem.IsWindows() ? "windows" : OperatingSystem.IsMacOS() ? "macos" : OperatingSystem.IsAndroid() ? "android" : OperatingSystem.IsLinux() ? "linux" : "other";
        return os + "-" + RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant();
    }

    private async void Tick()
    {
        var now = _running.Elapsed;
        _clock.Tick(now, _active());
        if (!_settings.UsageStats || _sending || !_clock.Due(now)) return;
        if (_settings.UsageInstallId is not { Length: 32 } id || !id.All(Uri.IsHexDigit))
            _settings.UsageInstallId = id = Guid.NewGuid().ToString("N");
        bool first = !_firstSent;
        int minutes = _clock.Take(now);
        _sending = true;
        try
        {
            await AppCommunity.Client.ReportUsageAsync(id, AppInfo.VersionText, Os(), UiLanguage.Current, minutes);
            _firstSent = true;
        }
        catch (CommunityException ex) when (ex.Code == CommunityErrorCode.NotFound)
        {
            Stop();
        }
        catch (Exception ex) when (ex is CommunityException or OperationCanceledException)
        {
            _clock.Return(minutes, first);
        }
        finally
        {
            _sending = false;
        }
    }
}
