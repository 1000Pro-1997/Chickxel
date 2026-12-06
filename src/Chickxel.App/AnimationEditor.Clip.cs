using Chickxel.App.Localization;
using Chickxel.Core.Animation;

namespace Chickxel.App;

// 인스펙터의 '애니메이션' 묶음(프레임 여러 장인 그림만): 지금 프레임부터 틀 것(전체·태그·한 프레임·구간)과 되풀이 방식·빠르기.
// 값을 바꾸면 지금 프레임에 그림 애니메이션 키(AnimProperty.Clip)가 생긴다(값 칸처럼 — 처음 키를 0이 아닌 프레임에 두면 0 프레임에 '전체' 키를 먼저 둠).
internal sealed partial class AnimationEditor
{
    private GroupBox _clipBox = null!;
    private ComboBox _clipKind = null!, _clipTag = null!, _clipLoop = null!;
    private NumericUpDown _clipFrom = null!, _clipTo = null!, _clipSpeed = null!;
    private KeyMark _clipMark = null!;
    private Control _clipFromRow = null!, _clipToRow = null!;
    /// <summary>태그 목록을 마지막으로 채운 상태(오브젝트 id와 태그 이름).</summary>
    private string _clipTagsKey = "";

    private GroupBox BuildClipBox(Func<(string Label, Control Content)[], Grid> rows)
    {
        // 차례 = AnimClipKind, AnimClipLoop 값 차례
        _clipKind = new ComboBox { Width = 120, Margin = new Thickness(3) };
        foreach (var name in new[] { UiStrings.Anim_ClipAll, UiStrings.Anim_ClipTag, UiStrings.Anim_ClipFrame, UiStrings.Anim_ClipRange })
            _clipKind.Items.Add(new ComboBoxItem { Content = name });
        _clipLoop = Ui.Combo(120, UiStrings.Anim_ClipLoopLoop, UiStrings.Anim_ClipLoopOnce, UiStrings.Anim_ClipLoopPingPong);
        _clipTag = new ComboBox { Width = 120, Margin = new Thickness(3) };
        _clipFrom = Ui.Num(1, 9999, 1, 64);
        _clipTo = Ui.Num(1, 9999, 1, 64);
        _clipSpeed = Ui.Num(0.05m, 100, 1, 64, decimals: 2, increment: 0.25m).Presets(0.25m, 0.5m, 1, 1.5m, 2).Unit("×");
        _clipMark = new KeyMark();
        var key = new Button { Content = _clipMark, Padding = new Thickness(3), MinWidth = 0, MinHeight = 0, Background = Brushes.Transparent, Focusable = false }.Tip(UiStrings.Anim_KeyTip);
        key.Click += (_, _) => ToggleClipKey();
        _clipKind.SelectionChanged += (_, _) => ClipKindChanged();
        foreach (var c in new[] { _clipTag, _clipLoop }) c.SelectionChanged += (_, _) => ClipEdited();
        foreach (var n in new[] { _clipFrom, _clipTo, _clipSpeed }) n.ValueChanged += (_, _) => ClipEdited();
        _clipFromRow = Ui.Row(_clipFrom);
        _clipToRow = Ui.Row(_clipTo);
        _clipBox = Ui.Group(UiStrings.Anim_Clip, rows(
        [
            (UiStrings.Anim_ClipPlay, Ui.Row(_clipKind, key, Ui.InfoBadge(UiStrings.Anim_ClipInfo))),
            (UiStrings.Anim_ClipTag, _clipTag),
            (UiStrings.Anim_ClipFromLabel, _clipFromRow),
            (UiStrings.Anim_ClipToLabel, _clipToRow),
            (UiStrings.Anim_ClipLoop, _clipLoop),
            (UiStrings.Anim_ClipSpeed, _clipSpeed),
        ]));
        return _clipBox;
    }

    /// <summary>지금 프레임에서 그 오브젝트가 트는 것(앞의 마지막 키 — 없으면 <see cref="AnimObject.BaseClip"/>)과 지금 프레임에 키가 있는지.</summary>
    private (AnimClip Clip, bool Keyed) ClipAt(AnimObject o)
    {
        AnimKey? active = null;
        if (o.TrackOf(AnimProperty.Clip) is { } track)
            foreach (var k in track.Keys)
            {
                if (k.Frame > Frame) break;
                active = k;
            }
        return (active?.Clip ?? o.BaseClip, active is { } a && a.Frame == Frame);
    }

    /// <summary>애니메이션 묶음을 고른 오브젝트에 맞춘다(<see cref="RefreshInspector"/> 안 — 맞추는 동안은 고침으로 받지 않음).</summary>
    private void RefreshClip(AnimObject o)
    {
        _clipBox.IsVisible = o.Frames.Count > 1;
        if (!_clipBox.IsVisible) return;
        var tagsKey = o.Id + "\n" + string.Join("\n", o.Tags.Select(t => t.Name));
        if (tagsKey != _clipTagsKey)
        {
            _clipTagsKey = tagsKey;
            _clipTag.Items.Clear();
            foreach (var t in o.Tags) _clipTag.Items.Add(new ComboBoxItem { Content = t.Name, Tag = t.Name });
        }
        // 태그가 없는 그림은 '태그'를 고를 수 없음
        ((ComboBoxItem)_clipKind.Items[(int)AnimClipKind.Tag]!).IsEnabled = o.Tags.Count > 0;
        var (clip, keyed) = ClipAt(o);
        _clipKind.SelectedIndex = (int)clip.Kind;
        _clipTag.SelectedItem = _clipTag.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (string?)i.Tag == clip.Tag);
        _clipFrom.Maximum = _clipTo.Maximum = o.Frames.Count;
        _clipFrom.Value = Math.Clamp(clip.From + 1, 1, o.Frames.Count);
        _clipTo.Value = Math.Clamp(clip.To + 1, 1, o.Frames.Count);
        _clipLoop.SelectedIndex = (int)clip.Loop;
        _clipSpeed.Value = (decimal)clip.Speed;
        _clipMark.State = o.TrackOf(AnimProperty.Clip) is null ? KeyMark.None : keyed ? KeyMark.Keyed : KeyMark.Animated;
        ShowClipRows(clip.Kind);
    }

    /// <summary>트는 것에 맞는 칸만: 태그 = 태그 목록, 한 프레임 = 프레임, 구간 = 처음·끝, 되풀이·빠르기는 한 프레임이 아닐 때.</summary>
    private void ShowClipRows(AnimClipKind kind)
    {
        void Show(Control content, bool visible)
        {
            content.IsVisible = visible;
            // 이름 칸(같은 줄)도 함께
            if (content.Parent is Grid grid)
                foreach (var c in grid.Children)
                    if (Grid.GetRow(c) == Grid.GetRow(content)) c.IsVisible = visible;
        }
        Show(_clipTag, kind == AnimClipKind.Tag);
        Show(_clipFromRow, kind is AnimClipKind.Frame or AnimClipKind.Range);
        Show(_clipToRow, kind == AnimClipKind.Range);
        Show(_clipLoop, kind != AnimClipKind.Frame);
        Show(_clipSpeed, kind != AnimClipKind.Frame);
    }

    /// <summary>
    /// 트는 것의 종류를 바꿈: 그 종류의 알맞은 처음 값으로(태그 = 첫 태그, 한 프레임 = 지금 보이는 프레임, 구간 = 처음~끝).
    /// </summary>
    private void ClipKindChanged()
    {
        if (_syncing || Selected is not { Frames.Count: > 1 } o) return;
        var kind = (AnimClipKind)Math.Max(0, _clipKind.SelectedIndex);
        var (old, _) = ClipAt(o);
        if (old.Kind == kind) return;
        var clip = kind switch
        {
            AnimClipKind.Tag when o.Tags.Count > 0 => old with { Kind = kind, Tag = o.Tags[0].Name },
            AnimClipKind.Frame => old with { Kind = kind, From = o.FrameIndex(Frame, _scene.Fps) },
            AnimClipKind.Range => old with { Kind = kind, From = 0, To = o.Frames.Count - 1 },
            AnimClipKind.Tag => old,
            _ => old with { Kind = kind },
        };
        SetClip(o, clip, merge: null);
    }

    private void ClipEdited()
    {
        if (_syncing || Selected is not { Frames.Count: > 1 } o) return;
        var (old, _) = ClipAt(o);
        var clip = old with
        {
            Tag = old.Kind == AnimClipKind.Tag ? (_clipTag.SelectedItem as ComboBoxItem)?.Tag as string ?? old.Tag : old.Tag,
            From = (int)_clipFrom.NumValue() - 1,
            To = (int)_clipTo.NumValue() - 1,
            Loop = (AnimClipLoop)Math.Max(0, _clipLoop.SelectedIndex),
            Speed = (float)_clipSpeed.NumValue(),
        };
        if (clip != old) SetClip(o, clip, merge: "clip" + o.Id);
    }

    /// <summary>지금 프레임에 그림 애니메이션 키를 둔다(그 프레임 키가 있으면 바꿈). 처음 키를 0이 아닌 프레임에 두면 0 프레임에 키 없을 때 트던 것(<see cref="AnimObject.BaseClip"/>) 키를 먼저.</summary>
    private void SetClip(AnimObject o, AnimClip clip, string? merge)
    {
        PushUndo(merge);
        var track = o.Tracks.TryGetValue(AnimProperty.Clip, out var t) ? t : o.Tracks[AnimProperty.Clip] = new AnimTrack();
        if (track.Keys.Count == 0 && Frame != 0) track.Set(new AnimKey(0, 0, Clip: o.BaseClip));
        track.Set(new AnimKey(Frame, 0, Clip: clip));
        Edited();
    }

    /// <summary>애니메이션 묶음의 키 단추: 지금 프레임 키가 있으면 지우고, 없으면 지금 트는 것으로 키를 넣는다.</summary>
    private void ToggleClipKey()
    {
        if (Selected is not { Frames.Count: > 1 } o) return;
        if (o.TrackOf(AnimProperty.Clip)?.At(Frame) is not null)
        {
            DeleteRowKeys(o, AnimProperty.Clip, Frame);
            return;
        }
        SetClip(o, ClipAt(o).Clip, merge: null);
    }
}
