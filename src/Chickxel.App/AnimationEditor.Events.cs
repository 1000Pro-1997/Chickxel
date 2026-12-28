using System.Globalization;
using Chickxel.App.Localization;
using Chickxel.Core.Animation;

namespace Chickxel.App;

// 이벤트·소리 마커(AnimAction.Events — 애니메이션마다 따로): 타임라인 맨 위 이벤트 줄에서 넣고 고르고 끌어 옮기며(AnimationTimeline.Events),
// 고른 마커는 인스펙터 맨 위 '이벤트 마커' 묶음에서 프레임·종류·이름·값·소리 파일을 고친다. 재생하면 재생 머리가 지나간 마커가 타임라인에서 잠깐 밝아지고
// 소리 마커의 소리를 들려준다(재생 줄의 스피커 단추로 끔 — 알림 소리와 같은 수단이라 형식이 제한됨: NotificationSounds.CanPlayFile).
// 그림(GIF·영상)에는 들어가지 않고 Unity·Godot 내보내기에만 들어간다(AnimEngineExport.Events).
internal sealed partial class AnimationEditor
{
    /// <summary>새 이벤트 마커의 이름(게임 엔진이 부르는 함수 이름이라 화면 언어와 상관없이 영문).</summary>
    private const string NewEventName = "Event";

    /// <summary>타임라인에서 고른 마커(id). 다른 애니메이션을 고르거나 마커가 없어지면 비워진다(<see cref="RefreshEventInspector"/>).</summary>
    internal HashSet<string> SelectedEvents { get; } = new();

    /// <summary>고른 마커들(프레임 차례).</summary>
    internal List<AnimEvent> SelectedEventList() => [.. _scene.Action.Events.Where(e => SelectedEvents.Contains(e.Id))];

    /// <summary>인스펙터가 보이는 마커 id(여럿 골랐으면 그 가운데 하나 — 고르기 상자로 바꿈).</summary>
    private string? _shownEventId;

    private AnimEvent? ShownEvent
    {
        get
        {
            var chosen = SelectedEventList();
            return chosen.Find(e => e.Id == _shownEventId) ?? chosen.FirstOrDefault();
        }
    }

    // ───────────── 고르기·더하기·지우기 ─────────────

    /// <summary>마커들을 고른다(<paramref name="add"/>면 고른 것에 더함, 아니면 이것만 — 고른 키는 놓음).</summary>
    internal void SelectEvents(IEnumerable<AnimEvent> events, bool add)
    {
        if (!add) SelectedKeys.Clear();
        SelectEvents(add ? SelectedEvents.Concat(events.Select(e => e.Id)).ToList() : events.Select(e => e.Id).ToList());
    }

    /// <summary>고른 마커를 <paramref name="ids"/>로 바꾼다(고른 키는 그대로 — 네모로 함께 고를 때).</summary>
    internal void SelectEvents(IEnumerable<string> ids)
    {
        var next = ids.ToHashSet();
        if (next.SetEquals(SelectedEvents)) return;
        SelectedEvents.Clear();
        SelectedEvents.UnionWith(next);
        RefreshInspector();
        _timeline.InvalidateVisual();
    }

    /// <summary>마커들이 모두 골라져 있으면 빼고, 아니면 더한다(Ctrl(⌘)·Shift+누르기).</summary>
    internal void ToggleEvents(IReadOnlyCollection<AnimEvent> events)
    {
        var ids = events.Select(e => e.Id).ToList();
        SelectEvents(ids.All(SelectedEvents.Contains) ? SelectedEvents.Except(ids).ToList() : SelectedEvents.Concat(ids).ToList());
    }

    /// <summary>고른 마커 가운데 <paramref name="e"/>를 인스펙터에 보인다.</summary>
    internal void ShowEvent(AnimEvent e)
    {
        if (_shownEventId == e.Id) return;
        _shownEventId = e.Id;
        RefreshInspector();
    }

    /// <summary>
    /// 프레임 <paramref name="frame"/>에 마커를 더해 고른다(실행 취소 한 단계). 이벤트는 기본 이름으로 넣고 이름 칸으로 가고, 소리는 먼저 소리 파일을 고른다(취소하면 넣지 않음).
    /// </summary>
    internal void AddEventAt(int frame, AnimEventKind kind)
    {
        var e = new AnimEvent { Frame = Math.Clamp(frame, 0, MaxFrame), Kind = kind, Name = kind == AnimEventKind.Event ? NewEventName : "" };
        if (kind == AnimEventKind.Sound)
        {
            if (AskSoundFile(null) is not { } sound) return;
            e.Sound = sound;
        }
        SelectedKeys.Clear();
        SelectedEvents.Clear();
        SelectedEvents.Add(e.Id);
        _shownEventId = e.Id;
        Change(null, () => _scene.Action.AddEvent(e));
        if (kind != AnimEventKind.Event) return;
        _eventName.Focus();
        _eventName.SelectAll();
    }

    /// <summary>마커를 지운다(실행 취소 한 단계).</summary>
    internal void DeleteEvents(IReadOnlyCollection<string> ids)
    {
        if (ids.Count == 0) return;
        SelectedEvents.ExceptWith(ids);
        Change(null, () => _scene.Action.Events.RemoveAll(e => ids.Contains(e.Id)));
    }

    /// <summary>고른 키와 마커를 함께 지운다(Delete — 실행 취소 한 단계).</summary>
    internal void DeleteSelectedKeysAndEvents()
    {
        var keys = SelectedKeys.ToList();
        var ids = SelectedEvents.ToHashSet();
        if (keys.Count == 0 && ids.Count == 0) return;
        SelectedKeys.Clear();
        SelectedEvents.Clear();
        Change(null, () =>
        {
            DeleteKeys(keys);
            _scene.Action.Events.RemoveAll(e => ids.Contains(e.Id));
        });
    }

    /// <summary>
    /// 끄는 키와 마커(<paramref name="events"/> — 처음 프레임)를 함께 옮긴다(<see cref="PlaceKeys"/>와 같은 약속: 지금은 처음 자리에서 <paramref name="currentDelta"/>프레임
    /// 옮긴 자리, <paramref name="frameDelta"/>만큼 옮긴 자리에 둠). 키가 막히거나 마커가 0 프레임 앞으로 나가면 아무것도 옮기지 않고 false. 마커끼리는 같은 프레임에 겹쳐도 된다.
    /// </summary>
    internal bool PlaceKeysAndEvents(IReadOnlyList<(KeyRef Ref, AnimKey Key)> keys, IReadOnlyList<(string Id, int Frame)> events,
        int currentDelta, int frameDelta, float valueDelta, bool pushUndo)
    {
        if (events.Count == 0) return PlaceKeys(keys, currentDelta, frameDelta, valueDelta, pushUndo);
        if (events.Any(e => e.Frame + frameDelta < 0 || e.Frame + frameDelta > MaxFrame)) return false;
        if (keys.Count > 0)
        {
            if (!PlaceKeys(keys, currentDelta, frameDelta, valueDelta, pushUndo)) return false;
        }
        else
        {
            if (frameDelta == currentDelta) return false;
            if (pushUndo) PushUndo();
        }
        return frameDelta == currentDelta || _scene.Action.MoveEvents([.. events.Select(e => e.Id)], frameDelta - currentDelta);
    }

    // ───────────── 복사·붙여넣기(키와 함께 — AnimationEditor.Clipboard) ─────────────

    /// <summary>복사한 마커(프레임은 복사한 키·마커 중 가장 앞에서 센 거리).</summary>
    private static List<AnimEvent>? _copiedEvents;

    // ───────────── 재생 줄 ─────────────

    private readonly ToggleButton _eventSounds = new() { Padding = new Thickness(5, 4), Focusable = false };

    /// <summary>재생 줄: 지금 프레임에 이벤트 마커 더하기 | 재생할 때 소리 마커 들려주기.</summary>
    private Control BuildEventBar()
    {
        var add = Ui.IconButton(VectorIcon.Flag, UiStrings.AnimEvent_AddTip, (_, _) => AddEventAt(Frame, AnimEventKind.Event));
        _eventSounds.Content = new IconView(VectorIcon.Volume2) { Width = 14, Height = 14 };
        _eventSounds.IsChecked = App.Settings.AnimEventSounds;
        _eventSounds.Tip(UiStrings.AnimEvent_SoundPreviewTip);
        _eventSounds.Click += (_, _) =>
        {
            App.Settings.AnimEventSounds = _eventSounds.On();
            App.Settings.Save();
            if (!_eventSounds.On()) NotificationSounds.StopFiles();
        };
        var row = Ui.Row(add, _eventSounds);
        row.VerticalAlignment = VerticalAlignment.Center;
        return row;
    }

    // ───────────── 재생 미리보기 ─────────────

    /// <summary>재생 머리가 마지막으로 있던 시점(프레임, 소수).</summary>
    private double _eventCursor;
    /// <summary>막 지나간 마커(id → 밝게 보일 끝 시각, <see cref="Environment.TickCount64"/>).</summary>
    private readonly Dictionary<string, long> _eventFlash = new();
    private const int EventFlashMs = 350;

    /// <summary>재생 머리가 막 지나가 밝게 보일 마커인지.</summary>
    internal bool EventFlashing(string id) => _eventFlash.TryGetValue(id, out var until) && Environment.TickCount64 < until;

    /// <summary>재생을 시작한다: <paramref name="from"/> 프레임의 마커부터 알린다.</summary>
    private void StartEventPreview(double from)
    {
        _eventCursor = from - 0.5;
        _eventFlash.Clear();
    }

    /// <summary>
    /// 재생이 <paramref name="at"/>(프레임, 소수 — 되풀이면 길이로 나눈 나머지)까지 왔다: 그사이 지나간 마커를 밝히고 소리 마커는 소리를 튼다
    /// (처음으로 돌아갔으면 끝까지와 처음부터 지금까지).
    /// </summary>
    private void PreviewEvents(double at)
    {
        long now = Environment.TickCount64;
        bool changed = false;
        foreach (var id in _eventFlash.Where(f => f.Value <= now).Select(f => f.Key).ToList())
            changed |= _eventFlash.Remove(id);
        bool wrapped = at < _eventCursor;
        foreach (var e in _scene.Action.Events)
        {
            if (wrapped ? e.Frame <= _eventCursor && e.Frame > at : e.Frame <= _eventCursor || e.Frame > at) continue;
            _eventFlash[e.Id] = now + EventFlashMs;
            changed = true;
            if (e.Kind == AnimEventKind.Sound && _eventSounds.On()) NotificationSounds.PlayFile(e.Sound);
        }
        _eventCursor = at;
        if (changed) _timeline.InvalidateVisual();
    }

    /// <summary>재생이 멈췄다: 밝힌 마커를 되돌리고, <paramref name="cutSound"/>면(사용자가 멈춤) 틀던 소리도 멈춘다(끝까지 가서 멈췄으면 마지막 소리는 끝까지).</summary>
    private void StopEventPreview(bool cutSound)
    {
        if (cutSound) NotificationSounds.StopFiles();
        if (_eventFlash.Count == 0) return;
        _eventFlash.Clear();
        _timeline.InvalidateVisual();
    }

    // ───────────── 인스펙터 ─────────────

    private readonly StackPanel _eventPanel = new() { Spacing = 2, IsVisible = false };
    private readonly TextBox _eventName = Ui.Text("", 160), _eventText = Ui.Text("", 190);
    private readonly ComboBox _eventPick = new() { Width = 190, Margin = new Thickness(3) };
    private readonly ComboBox _eventKind = Ui.Combo(110, UiStrings.AnimEvent_KindEvent, UiStrings.AnimEvent_KindSound);
    // 값 종류 이름은 언어에 따라 길다("Bilangan bulat" 등) — 종류 상자를 넉넉히 두고 값 칸은 아랫줄에 둔다(인스펙터 기본 폭에 들어가게).
    private readonly ComboBox _eventValueKind = Ui.Combo(140, UiStrings.AnimEvent_ValueNone, UiStrings.AnimEvent_ValueText, UiStrings.AnimEvent_ValueInt, UiStrings.AnimEvent_ValueFloat);
    private readonly NumericUpDown _eventFrame = Ui.Num(0, MaxFrame, 0, 76);
    private readonly NumericUpDown _eventInt = Ui.Num(int.MinValue, int.MaxValue, 0, 110);
    private readonly NumericUpDown _eventFloat = Ui.Num(-1000000, 1000000, 0, 110, decimals: 3, increment: 0.1m);
    private readonly TextBlock _eventSoundName = new() { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 150, Margin = new Thickness(3) };
    private readonly TextBlock _eventNote = new() { Foreground = AppTheme.DimTextBrush, TextWrapping = TextWrapping.Wrap, MaxWidth = 250 };
    private Button? _eventPlay;
    /// <summary>인스펙터 칸을 마지막으로 채운 마커(바뀌면 글 칸이 초점을 갖고 있어도 새 마커 글로 바꿈)와 고르기 상자 목록.</summary>
    private string? _eventFieldsId;
    private string _eventPickKey = "";

    /// <summary>인스펙터 맨 위 '이벤트 마커' 묶음(마커를 골랐을 때만 보임).</summary>
    private void BuildEventInspector(Func<(string, Control)[], Control> rows)
    {
        _eventPick.SelectionChanged += (_, _) =>
        {
            if (_syncing || _eventPick.SelectedItem is not ComboBoxItem { Tag: string id }) return;
            _shownEventId = id;
            RefreshInspector();
        };
        _eventFrame.ValueChanged += (_, _) => ChangeEvent("eventFrame", e =>
        {
            e.Frame = (int)_eventFrame.NumValue();
            _scene.Action.SortEvents();
        });
        _eventKind.SelectionChanged += (_, _) => ChangeEvent(null, e => e.Kind = _eventKind.SelectedIndex == 1 ? AnimEventKind.Sound : AnimEventKind.Event);
        void CommitName() => ChangeEventText(_eventName, e => e.Name, (e, text) => e.Name = text.Trim());
        void CommitText() => ChangeEventText(_eventText, e => e.Text, (e, text) => e.Text = text);
        CommitOnLeave(_eventName, CommitName);
        CommitOnLeave(_eventText, CommitText);
        _eventValueKind.SelectionChanged += (_, _) => ChangeEvent(null, e => e.ValueKind = (AnimEventValueKind)Math.Clamp(_eventValueKind.SelectedIndex, 0, 3));
        _eventInt.ValueChanged += (_, _) => ChangeEvent("eventInt", e => e.Int = (int)_eventInt.NumValue());
        _eventFloat.ValueChanged += (_, _) => ChangeEvent("eventFloat", e => e.Float = (float)_eventFloat.NumValue());
        var pick = Ui.ActionButton(VectorIcon.FolderOpen, UiStrings.AnimEvent_PickSound, (_, _) => Dispatcher.UIThread.Post(() =>
        {
            if (ShownEvent is { } e && AskSoundFile(e.Sound) is { } sound) Change(null, () => e.Sound = sound);
        })).Tip(UiStrings.AnimEvent_PickSoundTip);
        _eventPlay = Ui.IconButton(VectorIcon.Play, UiStrings.AnimEvent_PlaySound, (_, _) =>
        {
            if (ShownEvent is { } e) NotificationSounds.PlayFile(e.Sound);
        });
        var delete = Ui.ActionButton(VectorIcon.Trash, UiStrings.AnimEvent_Delete, (_, _) => DeleteEvents([.. SelectedEvents])).Tip(UiStrings.AnimEvent_DeleteTip);
        _eventPanel.Children.Add(Ui.Group(UiStrings.AnimEvent_Group, rows(
        [
            ("", _eventPick),
            (UiStrings.Anim_Frame, _eventFrame),
            (UiStrings.AnimEvent_Kind, _eventKind),
            (UiStrings.Anim_Name, Ui.Row(_eventName, Ui.InfoBadge(UiStrings.AnimEvent_NameInfo))),
            (UiStrings.AnimEvent_Value, _eventValueKind),
            ("", Ui.Row(_eventText, _eventInt, _eventFloat)),
            (UiStrings.AnimEvent_Sound, Ui.Row(_eventSoundName, pick, _eventPlay)),
            ("", _eventNote),
            ("", delete),
        ])));
    }

    /// <summary>글 칸: 초점을 잃거나 Enter를 누르면 적용한다(Enter는 무대로 초점을 돌림 — 이름 칸과 같음).</summary>
    private void CommitOnLeave(TextBox box, Action commit)
    {
        box.LostFocus += (_, _) => commit();
        box.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            commit();
            _stage.Focus();
        };
    }

    private void ChangeEvent(string? merge, Action<AnimEvent> mutate)
    {
        if (_syncing || ShownEvent is not { } e) return;
        Change(merge is null ? null : merge + e.Id, () => mutate(e));
    }

    private void ChangeEventText(TextBox box, Func<AnimEvent, string> get, Action<AnimEvent, string> set)
    {
        // 칸을 채운 마커에만(고른 마커가 바뀌는 도중에 잃은 초점은 앞 마커 것)
        if (_syncing || ShownEvent is not { } e || e.Id != _eventFieldsId) return;
        var text = box.Text ?? "";
        var before = get(e);
        set(e, text);
        var after = get(e);
        set(e, before);
        if (after == before) return;
        Change(null, () => set(e, text));
    }

    /// <summary>인스펙터 줄(이름표 + 내용)을 통째로 보이거나 감춘다(<paramref name="content"/>는 그 줄 안의 컨트롤 — 줄 내용이거나 그 안에 든 것).</summary>
    private static void ShowRow(Control content, bool visible)
    {
        var cell = content;
        while (cell.Parent is Control parent and not Grid) cell = parent;
        if (cell.Parent is not Grid grid)
        {
            content.IsVisible = visible;
            return;
        }
        int row = Grid.GetRow(cell);
        foreach (var child in grid.Children)
            if (Grid.GetRow(child) == row) child.IsVisible = visible;
    }

    private static string EventListName(AnimEvent e)
    {
        var name = e.Name.Trim() is { Length: > 0 } n ? n : e.Kind == AnimEventKind.Sound && e.Sound.Length > 0 ? Path.GetFileName(e.Sound) : UiStrings.AnimEvent_Unnamed;
        return string.Format(CultureInfo.CurrentCulture, "{0} · {1}", e.Frame, name);
    }

    /// <summary>고른 마커를 인스펙터에 맞춘다(<see cref="RefreshInspector"/> 안에서 — 없어진 마커는 고른 것에서 뺌).</summary>
    private void RefreshEventInspector()
    {
        var chosen = SelectedEventList();
        if (chosen.Count != SelectedEvents.Count)
        {
            SelectedEvents.Clear();
            SelectedEvents.UnionWith(chosen.Select(x => x.Id));
        }
        var e = ShownEvent;
        _eventPanel.IsVisible = e is not null;
        if (e is null)
        {
            _eventFieldsId = null;
            return;
        }
        _shownEventId = e.Id;
        // 여럿 골랐을 때만: 어느 마커를 고칠지 고르는 상자
        ShowRow(_eventPick, chosen.Count > 1);
        var pickKey = chosen.Count > 1 ? string.Join("\n", chosen.Select(x => x.Id + ":" + EventListName(x))) : "";
        if (pickKey != _eventPickKey)
        {
            _eventPickKey = pickKey;
            _eventPick.Items.Clear();
            if (chosen.Count > 1)
                foreach (var x in chosen) _eventPick.Items.Add(new ComboBoxItem { Content = EventListName(x), Tag = x.Id });
        }
        if (chosen.Count > 1) _eventPick.SelectedItem = _eventPick.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (string?)i.Tag == e.Id);

        bool other = _eventFieldsId != e.Id;
        _eventFieldsId = e.Id;
        bool sound = e.Kind == AnimEventKind.Sound;
        _eventFrame.Value = e.Frame;
        _eventKind.SelectedIndex = sound ? 1 : 0;
        if (other || !_eventName.IsFocused) _eventName.Text = e.Name;
        ShowRow(_eventValueKind, !sound);
        _eventValueKind.SelectedIndex = (int)e.ValueKind;
        _eventText.IsVisible = e.ValueKind == AnimEventValueKind.Text;
        _eventInt.IsVisible = e.ValueKind == AnimEventValueKind.Int;
        _eventFloat.IsVisible = e.ValueKind == AnimEventValueKind.Float;
        ShowRow(_eventText, !sound && e.ValueKind != AnimEventValueKind.None);
        if (other || !_eventText.IsFocused) _eventText.Text = e.Text;
        _eventInt.Value = e.Int;
        _eventFloat.Value = (decimal)Math.Clamp(Math.Round(e.Float, 3), -1000000, 1000000);
        ShowRow(_eventSoundName, sound);
        bool hasSound = e.Sound.Length > 0, found = hasSound && File.Exists(e.Sound), playable = found && NotificationSounds.CanPlayFile(e.Sound);
        _eventSoundName.Text = hasSound ? Path.GetFileName(e.Sound) : UiStrings.AnimEvent_NoSound;
        ToolTip.SetTip(_eventSoundName, hasSound ? e.Sound : null);
        _eventPlay!.IsEnabled = playable;
        // 내보내지 못하거나 들어 볼 수 없는 까닭
        string note = sound
            ? !hasSound ? UiStrings.AnimEvent_NoSoundNote : !found ? UiStrings.AnimEvent_SoundMissing
                : !AnimEvent.SoundExtensions.Contains(Path.GetExtension(e.Sound), StringComparer.OrdinalIgnoreCase) ? UiStrings.AnimEvent_SoundFormat
                : !playable ? UiStrings.AnimEvent_NoPreview : ""
            : e.Name.Trim().Length == 0 ? UiStrings.AnimEvent_NameMissing : "";
        _eventNote.Text = note;
        ShowRow(_eventNote, note.Length > 0);
    }

    /// <summary>소리 파일을 고른다(wav·ogg·mp3 — 처음 폴더는 지금 파일이 있는 곳, 없으면 애니메이션 파일 폴더).</summary>
    private string? AskSoundFile(string? current)
    {
        var folder = !string.IsNullOrEmpty(current) && Path.GetDirectoryName(current) is { Length: > 0 } dir && Directory.Exists(dir) ? dir
            : _path is not null ? Path.GetDirectoryName(Path.GetFullPath(_path)) : _folder();
        return Ui.OpenFile(this, UiStrings.AnimEvent_PickSound, folder,
            new FileFilter(UiStrings.AnimEvent_Sound, [.. AnimEvent.SoundExtensions.Select(x => "*" + x)]));
    }
}
