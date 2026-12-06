using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Chickxel.App.Localization;
using Chickxel.Core.Animation;

namespace Chickxel.App;

// 애니메이션 고르기(유니티 애니메이션 클립처럼): 파일 하나에 걷기·공격 같은 애니메이션 여럿 — 오브젝트는 함께 쓰고 키만 애니메이션마다(AnimScene.Actions).
internal sealed partial class AnimationEditor
{
    private ComboBox? _actionBox;
    private string _actionSignature = "";

    /// <summary>재생 줄 맨 앞: 애니메이션 고르기 | 새 애니메이션 | 애니메이션 메뉴(이름 바꾸기·복제·되풀이·차례·지우기).</summary>
    private Control BuildActionBar()
    {
        _actionBox = new ComboBox { Width = 140, Focusable = false, VerticalAlignment = VerticalAlignment.Center }.Tip(UiStrings.Anim_ActionsTip);
        _actionBox.SelectionChanged += (_, _) =>
        {
            if (_syncing || _actionBox.SelectedIndex < 0 || _actionBox.SelectedIndex == _scene.ActiveAction) return;
            SelectAction(_actionBox.SelectedIndex);
        };
        var add = Ui.IconButton(VectorIcon.Plus, UiStrings.Anim_ActionNewTip, (_, _) => AddAction(false));
        var menu = Ui.IconButton(VectorIcon.Menu, UiStrings.Anim_ActionMenuTip, null);
        menu.Click += (_, _) => PopupMenus.Show(menu, ActionMenu(), PlacementMode.BottomEdgeAlignedLeft);
        var row = Ui.Row(_actionBox, add, menu);
        row.VerticalAlignment = VerticalAlignment.Center;
        return row;
    }

    /// <summary>화면에 보일 애니메이션 이름(이름 없는 것 — 예전 파일 — 은 기본 이름).</summary>
    internal static string ActionName(AnimAction action) => string.IsNullOrWhiteSpace(action.Name) ? UiStrings.Anim_ActionDefault : action.Name;

    /// <summary>고르기 상자를 장면에 맞춘다(이름·차례·고른 것이 바뀌었을 때만 목록을 다시 만듦).</summary>
    private void RefreshActions()
    {
        if (_actionBox is null) return;
        var names = _scene.Actions.Select(ActionName).ToList();
        var signature = string.Join("\n", names);
        bool was = _syncing;
        _syncing = true;
        try
        {
            if (signature != _actionSignature)
            {
                _actionSignature = signature;
                _actionBox.ItemsSource = names;
            }
            _actionBox.SelectedIndex = _scene.ActiveAction;
        }
        finally
        {
            _syncing = was;
        }
    }

    private List<object> ActionMenu()
    {
        int index = _scene.ActiveAction;
        var loop = new MenuItem { Header = UiStrings.Anim_ActionLoop, ToggleType = MenuItemToggleType.CheckBox, IsChecked = _scene.Action.Loop };
        loop.Click += (_, _) => Change(null, () => _scene.Action.Loop = !_scene.Action.Loop);
        MenuItem Item(string header, VectorIcon? icon, bool enabled, Action click)
        {
            var item = new MenuItem { Header = header, IsEnabled = enabled };
            if (icon is { } i) item.Icon = Ui.Icon(i, 14);
            item.Click += (_, _) => click();
            return item;
        }
        return
        [
                Item(UiStrings.Anim_ActionNew, VectorIcon.Plus, true, () => AddAction(false)),
                Item(UiStrings.Anim_ActionDuplicate, VectorIcon.Copy, true, () => AddAction(true)),
                Item(UiStrings.Anim_Rename, VectorIcon.Pencil, true, RenameAction),
                new Separator(),
                loop,
                new Separator(),
                Item(UiStrings.Anim_ActionMoveUp, VectorIcon.ChevronUp, index > 0, () => Change(null, () => _scene.MoveAction(index, index - 1))),
                Item(UiStrings.Anim_ActionMoveDown, VectorIcon.ChevronDown, index < _scene.Actions.Count - 1, () => Change(null, () => _scene.MoveAction(index, index + 1))),
                new Separator(),
                Item(UiStrings.Anim_ActionDelete, VectorIcon.Trash, _scene.Actions.Count > 1, DeleteAction),
        ];
    }

    /// <summary>다른 애니메이션을 고른다(실행 취소 기록 없음 — 고친 것도 아님). 처음 프레임부터 보인다.</summary>
    internal void SelectAction(int index)
    {
        _scene.SelectAction(index);
        SelectedKeys.Clear();
        SetFrame(0);
        RefreshAll();
    }

    /// <summary>새 애니메이션(이름을 묻고 — 기본은 겹치지 않는 이름): 빈 것 또는 지금 것의 키를 복사한 것. 만든 것을 고른다.</summary>
    private void AddAction(bool copy)
    {
        var used = _scene.Actions.Select(ActionName).ToHashSet(StringComparer.Ordinal);
        var baseName = copy ? ActionName(_scene.Action) : UiStrings.Anim_ActionNew;
        var suggestion = baseName;
        for (int n = 2; used.Contains(suggestion); n++) suggestion = baseName + " " + n;
        if (InputDialog.Ask(this, UiStrings.Anim_ActionNew, UiStrings.Anim_ActionNamePrompt, suggestion)?.Trim() is not { Length: > 0 } name) return;
        NewAction(name, copy);
    }

    /// <summary>새 애니메이션 <paramref name="name"/>을 더해 고른다(실행 취소 한 단계, 처음 프레임부터).</summary>
    internal void NewAction(string name, bool copy)
    {
        Change(null, () => _scene.SelectAction(_scene.AddAction(name, copy)));
        SelectedKeys.Clear();
        SetFrame(0);
    }

    /// <summary>고른 애니메이션 이름을 바꾼다(실행 취소 한 단계 — 내보내기 목록에서 고른 이름도).</summary>
    internal void SetActionName(string name)
    {
        var action = _scene.Action;
        if (name == action.Name) return;
        Change(null, () =>
        {
            // 내보내기 목록에서 이 애니메이션을 고른 줄도 새 이름으로
            foreach (var e in _scene.Exports)
                if (e.Actions?.IndexOf(action.Name) is >= 0 and var i) e.Actions[i] = name;
            action.Name = name;
        });
    }

    /// <summary>애니메이션 <paramref name="index"/>를 지운다(하나뿐이면 지우지 않음, 실행 취소 한 단계).</summary>
    internal void RemoveActionAt(int index)
    {
        if (_scene.Actions.Count <= 1) return;
        Change(null, () => _scene.RemoveAction(index));
        SelectedKeys.Clear();
        SetFrame(0);
    }

    private void RenameAction()
    {
        if (InputDialog.Ask(this, UiStrings.Anim_Rename, UiStrings.Anim_ActionNamePrompt, ActionName(_scene.Action))?.Trim() is { Length: > 0 } name) SetActionName(name);
    }

    private void DeleteAction()
    {
        if (_scene.Actions.Count <= 1) return;
        if (Ui.Ask(this, string.Format(System.Globalization.CultureInfo.CurrentCulture, UiStrings.Anim_ActionDeleteAsk, ActionName(_scene.Action)),
                UiStrings.Anim_ActionDelete, MessageButtons.OKCancel, MessageIcon.Warning) != DialogResult.OK)
            return;
        RemoveActionAt(_scene.ActiveAction);
    }
}
