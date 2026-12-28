using Chickxel.App.Localization;
using Chickxel.Core.Animation;

namespace Chickxel.App;

// 타임라인 맨 위 이벤트 줄: 고른 애니메이션의 이벤트·소리 마커(AnimAction.Events)를 프레임 칸에 아이콘으로 보인다(깃발 = 이벤트, 스피커 = 소리, 옆에 이름).
// 마커 누르기 = 고르기(Ctrl(⌘)·Shift = 더하기·빼기), 끌기 = 고른 마커와 키를 함께 옮기기, 빈 곳 두 번 누르기 = 그 프레임에 이벤트, 빈 곳 끌기 = 네모로 고르기(키와 함께),
// 우클릭 = 더하기·복사·붙여넣기·지우기, 이름 칸 누르기 = 마커 모두 고르기. 재생 머리가 지나간 마커는 잠깐 밝게 보인다. 그래프 보기에서는 눈금 줄의 작은 표시만.
internal sealed partial class AnimationTimeline
{
    /// <summary>이벤트 줄 자리표(오브젝트가 아님 — 늘 맨 위 줄).</summary>
    private static readonly AnimObject EventRow = new() { Name = "" };
    private static readonly IBrush EventBrush = new SolidColorBrush(Color.FromRgb(96, 200, 140));
    private static readonly IBrush SoundBrush = new SolidColorBrush(Color.FromRgb(196, 150, 245));
    /// <summary>재생 머리가 막 지나간 마커의 칸 바탕.</summary>
    private static readonly IBrush EventFlashFill = new SolidColorBrush(Color.FromArgb(120, 255, 255, 255));
    /// <summary>같은 프레임에 겹친 마커를 옆으로 조금씩 비켜 그리는 폭.</summary>
    private const double EventStackStep = 5;

    /// <summary>끄는 마커들의 처음 프레임(키와 함께 옮김 — <see cref="AnimationEditor.PlaceKeysAndEvents"/>)과 네모로 고르기 전에 골라 둔 마커.</summary>
    private List<(string Id, int Frame)> _dragEvents = [];
    private HashSet<string> _boxEventBase = [];

    private static IBrush MarkerBrush(AnimEvent e) => !e.Exported ? AppTheme.DimTextBrush : e.Kind == AnimEventKind.Sound ? SoundBrush : EventBrush;

    /// <summary>마커 옆에 보일 글(이름 — 이름 없는 소리 마커는 소리 파일 이름).</summary>
    private static string MarkerLabel(AnimEvent e)
        => e.Name.Trim() is { Length: > 0 } name ? name : e.Kind == AnimEventKind.Sound ? Path.GetFileName(e.Sound) : "";

    /// <summary>이벤트 줄: 마커 아이콘과 이름(다음 마커 앞까지), 고른 마커는 노랑으로 크게, 막 지나간 마커는 흰색으로.</summary>
    private void DrawEventRow(DrawingContext g, double y, double w)
    {
        var scene = _ed.Scene;
        var events = scene.Action.Events;
        if (!GraphMode)
        {
            g.FillRectangle(RowBrush, new Rect(0, y, w, RowHeight));
            double end = FrameX(scene.Length);
            if (end < w) g.FillRectangle(PastEnd, new Rect(Math.Max(NameWidth, end), y, w - Math.Max(NameWidth, end), RowHeight));
            using (g.PushClip(new Rect(NameWidth, y, Math.Max(0, w - NameWidth), RowHeight)))
            {
                for (int i = 0; i < events.Count; i++)
                {
                    var e = events[i];
                    int stack = 0;
                    while (i - stack - 1 >= 0 && events[i - stack - 1].Frame == e.Frame) stack++;
                    bool last = i + 1 >= events.Count || events[i + 1].Frame != e.Frame;
                    double cx = KeyX(e.Frame) + stack * EventStackStep;
                    double next = last && i + 1 < events.Count ? KeyX(events[i + 1].Frame) - 9 : w;
                    if (next < NameWidth || cx - 10 > w) continue;
                    bool selected = _ed.SelectedEvents.Contains(e.Id), flash = _ed.EventFlashing(e.Id);
                    if (flash) g.FillRectangle(EventFlashFill, new Rect(FrameX(e.Frame) + 1, y + 1, Math.Max(1, _frameWidth - 2), RowHeight - 2), 3);
                    double size = selected || flash ? 16 : 13;
                    var area = new Rect(cx - size / 2, y + (RowHeight - size) / 2, size, size);
                    VectorIcons.Draw(g, e.Kind == AnimEventKind.Sound ? VectorIcon.Volume2 : VectorIcon.Flag, area, size,
                        flash ? Brushes.White : selected ? SelectedKeyBrush : MarkerBrush(e), selected || flash ? 2.6 : 2.2);
                    // 이름은 그 프레임의 마지막 마커 뒤에 한 번(겹친 마커 이름은 쉼표로 이음)
                    if (!last) continue;
                    var label = string.Join(", ", events.Skip(i - stack).Take(stack + 1).Select(MarkerLabel).Where(s => s.Length > 0));
                    double x0 = cx + 10;
                    if (label.Length > 0 && next - x0 > 12)
                        AppTheme.DrawTextIn(g, label, new Rect(x0, y, next - x0, RowHeight), AppTheme.DimTextBrush, 10);
                }
            }
        }
        g.FillRectangle(AppTheme.PanelBrush, new Rect(0, y, NameWidth, RowHeight));
        VectorIcons.Draw(g, VectorIcon.Flag, new Rect(5, y + 4, 12, 12), 12, AppTheme.DimTextBrush, 2);
        AppTheme.DrawTextIn(g, UiStrings.AnimEvent_Row, new Rect(22, y, NameWidth - 26, RowHeight), AppTheme.TextBrush, 12, bold: true);
    }

    /// <summary>눈금 줄 맨 위: 마커가 있는 프레임에 작은 색 띠(이벤트 줄이 굴러 올라갔거나 그래프 보기여도 보이게).</summary>
    private void DrawEventTicks(DrawingContext g, int first, int last)
    {
        foreach (var e in _ed.Scene.Action.Events)
            if (e.Frame >= first - 1 && e.Frame <= last)
                g.FillRectangle(_ed.EventFlashing(e.Id) ? Brushes.White : MarkerBrush(e), new Rect(KeyX(e.Frame) - 2, 0, 4, 3));
    }

    /// <summary>점에 있는 마커들(가장 가까운 프레임의 것 모두 — 겹친 마커는 함께 고름). 없으면 빈 목록.</summary>
    private List<AnimEvent> EventsAt(Avalonia.Point p)
    {
        var events = _ed.Scene.Action.Events;
        double reach = Math.Max(Hit, _frameWidth / 2) + 2;
        int? best = null;
        double bestDistance = double.MaxValue;
        foreach (var e in events)
        {
            // 겹쳐 비켜 그린 폭까지 잡힘
            int stacked = events.Count(x => x.Frame == e.Frame);
            double x = KeyX(e.Frame), d = p.X < x ? x - p.X : Math.Max(0, p.X - x - (stacked - 1) * EventStackStep);
            if (d > reach || d >= bestDistance) continue;
            bestDistance = d;
            best = e.Frame;
        }
        return best is { } frame ? [.. events.Where(e => e.Frame == frame)] : [];
    }

    /// <summary>네모 안에 든 마커(도프 시트에서 이벤트 줄이 네모에 걸릴 때).</summary>
    private IEnumerable<string> EventsIn(Rect box)
    {
        int row = _rows.FindIndex(r => r.Object == EventRow);
        if (GraphMode || row < 0) yield break;
        double cy = RulerHeight + row * RowHeight - _scrollY + RowHeight / 2;
        if (cy < box.Top || cy > box.Bottom) yield break;
        foreach (var e in _ed.Scene.Action.Events)
        {
            double cx = KeyX(e.Frame);
            if (cx >= NameWidth && cx >= box.Left && cx <= box.Right) yield return e.Id;
        }
    }

    /// <summary>끄기 시작할 때: 고른 마커의 처음 프레임.</summary>
    private void CaptureDragEvents()
        => _dragEvents = [.. _ed.SelectedEventList().Select(e => (e.Id, e.Frame))];

    /// <summary>이벤트 줄을 누름.</summary>
    private void EventRowPressed(PointerPressedEventArgs e, Avalonia.Point p, bool left, bool right, bool add)
    {
        var all = _ed.Scene.Action.Events;
        if (p.X < NameWidth)
        {
            if (right) ShowEventRowMenu();
            else if (left) _ed.SelectEvents(all, add);
            return;
        }
        int frame = Math.Max(0, FrameAt(p.X));
        var hit = EventsAt(p);
        if (hit.Count > 0)
        {
            if (right)
            {
                if (!hit.All(x => _ed.SelectedEvents.Contains(x.Id))) _ed.SelectEvents(hit, false);
                ShowMarkerMenu();
                return;
            }
            if (!left) return;
            if (add)
            {
                _ed.ToggleEvents(hit);
                return;
            }
            if (!hit.All(x => _ed.SelectedEvents.Contains(x.Id))) _ed.SelectEvents(hit, false);
            else _ed.ShowEvent(hit[0]);
            _ed.SetFrame(hit[0].Frame);
            BeginKeyDrag(e, Drag.Key, p, hit[0].Frame);
            return;
        }
        if (right)
        {
            ShowEmptyEventMenu(frame);
            return;
        }
        if (!left) return;
        if (e.ClickCount == 2)
        {
            _ed.AddEventAt(frame, AnimEventKind.Event);
            return;
        }
        if (!add)
        {
            _ed.SelectedKeys.Clear();
            _ed.SelectEvents([], false);
        }
        BeginBox(e, p, add);
    }

    private static MenuItem EventMenuItem(string header, VectorIcon? icon, Action action, bool enabled = true)
    {
        var item = new MenuItem { Header = header, IsEnabled = enabled };
        if (icon is { } i) item.Icon = Ui.Icon(i, 14);
        item.Click += (_, _) => action();
        return item;
    }

    /// <summary>마커 우클릭: 복사·붙여넣기·지우기(고른 마커와 키 모두에).</summary>
    private void ShowMarkerMenu() => PopupMenus.Show(this, new object[]
    {
        EventMenuItem(MainStrings.Menu_Edit_Copy_095 + " (Ctrl+C)", VectorIcon.Copy, _ed.CopyKeys),
        EventMenuItem(MainStrings.Menu_Edit_Paste_097 + " (Ctrl+V)", null, _ed.PasteKeys, _ed.CanPasteKeys),
        EventMenuItem(UiStrings.AnimEvent_Delete, VectorIcon.Trash, _ed.DeleteSelectedKeysAndEvents),
    });

    /// <summary>이벤트 줄 빈 곳 우클릭: 그 프레임에 이벤트·소리 마커 더하기, 붙여넣기.</summary>
    private void ShowEmptyEventMenu(int frame) => PopupMenus.Show(this, new object[]
    {
        EventMenuItem(UiStrings.AnimEvent_Add, VectorIcon.Flag, () => _ed.AddEventAt(frame, AnimEventKind.Event)),
        EventMenuItem(UiStrings.AnimEvent_AddSound, VectorIcon.Volume2, () => _ed.AddEventAt(frame, AnimEventKind.Sound)),
        new Separator(),
        EventMenuItem(MainStrings.Menu_Edit_Paste_097 + " (Ctrl+V)", null, () =>
        {
            _ed.SetFrame(frame);
            _ed.PasteKeys();
        }, _ed.CanPasteKeys),
    });

    /// <summary>이벤트 줄 이름 우클릭: 지금 프레임에 더하기, 모두 고르기·지우기.</summary>
    private void ShowEventRowMenu()
    {
        var all = _ed.Scene.Action.Events;
        PopupMenus.Show(this, new object[]
        {
            EventMenuItem(UiStrings.AnimEvent_Add, VectorIcon.Flag, () => _ed.AddEventAt(_ed.Frame, AnimEventKind.Event)),
            EventMenuItem(UiStrings.AnimEvent_AddSound, VectorIcon.Volume2, () => _ed.AddEventAt(_ed.Frame, AnimEventKind.Sound)),
            new Separator(),
            EventMenuItem(UiStrings.AnimEvent_SelectAll, null, () => _ed.SelectEvents(all, false), all.Count > 0),
            EventMenuItem(UiStrings.AnimEvent_DeleteAll, VectorIcon.Trash, () => _ed.DeleteEvents([.. all.Select(x => x.Id)]), all.Count > 0),
        });
    }
}
