using Avalonia.Controls;
using Avalonia.Threading;
using Chickxel.App.Localization;
using Chickxel.Core.Animation;

namespace Chickxel.App;

// 애니메이션 파일 탭: 무대 위 탭 줄에 열린 장면마다 탭 하나(그리기의 문서 탭처럼). 편집기는 고른 탭의 장면만 들고 있고, 탭을 바꾸면 그 탭의 장면·실행취소·고른 것·프레임을 넣고 꺼낸다.
// 열려 있던 파일들과 고른 파일은 앱 설정에 남겨 다음에 켜면 다시 연다.
internal sealed partial class AnimationEditor
{
    /// <summary>탭 하나의 장면과 편집 상태(고른 탭이 아닐 때만 여기 둠 — 고른 탭은 편집기 필드가 들고 있음).</summary>
    private sealed class SceneTab
    {
        public AnimScene Scene = new();
        public string? Path;
        /// <summary>엔진 파일에서 연 애니메이션의 이름(그 파일 이름 — 저장하기 전의 탭·저장 창 이름).</summary>
        public string? ImportedName;
        public bool Dirty;
        public List<AnimScene> Undo = [], Redo = [];
        public string? SelectedId;
        public HashSet<string> Selection = [];
        public HashSet<KeyRef> Keys = [];
        public HashSet<string> Collapsed = [];
        public int Frame;
    }

    private readonly List<SceneTab> _tabs = [new()];
    private int _activeTab;
    private readonly DocumentTabStrip _tabStrip = new();

    private void InitTabs()
    {
        _tabStrip.TabPressed += SwitchTab;
        _tabStrip.CloseRequested += index => Dispatcher.UIThread.Post(() => CloseTab(index));
        _tabStrip.NewRequested += () => Dispatcher.UIThread.Post(NewScene);
        _tabStrip.Reordered += (from, to) =>
        {
            StoreTab();
            var tab = _tabs[from];
            var active = _tabs[_activeTab];
            _tabs.RemoveAt(from);
            _tabs.Insert(Math.Clamp(to, 0, _tabs.Count), tab);
            _activeTab = _tabs.IndexOf(active);
            RefreshTabs();
        };
    }

    /// <summary>지난번에 열려 있던 애니메이션 파일들을 다시 연다(없거나 못 읽는 것은 빼고, 고른 탭도 그대로).</summary>
    private void RestoreTabs()
    {
        var s = App.Settings;
        string? active = s.AnimLastFile;
        foreach (var path in (s.AnimOpenFiles ?? []).Append(active).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList())
        {
            if (!File.Exists(path)) continue;
            try
            {
                OpenScene(AnimSceneFile.Load(path), path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException or FormatException)
            {
            }
        }
        if (TabOf(active) is { } i) SwitchTab(i);
        SaveOpenTabs();
    }

    /// <summary>고른 탭의 편집 상태를 그 탭에 적어 둔다.</summary>
    private void StoreTab()
    {
        var t = _tabs[_activeTab];
        t.Scene = _scene;
        t.Path = _path;
        t.Dirty = _dirty;
        t.Undo = [.. _undo];
        t.Redo = [.. _redo];
        t.SelectedId = _selectedId;
        t.Selection = [.. _selection];
        t.Keys = [.. SelectedKeys];
        t.Collapsed = [.. Collapsed];
        t.Frame = Frame;
    }

    /// <summary>탭의 상태를 편집기에 넣고 다시 그린다.</summary>
    private void LoadTab(int index, bool fit)
    {
        _activeTab = index;
        var t = _tabs[index];
        _scene = t.Scene;
        _path = t.Path;
        _dirty = t.Dirty;
        _undo.Clear();
        _undo.AddRange(t.Undo);
        _redo.Clear();
        _redo.AddRange(t.Redo);
        _mergeKey = null;
        _selectedId = t.SelectedId;
        _selection.Clear();
        _selection.UnionWith(t.Selection);
        SelectedKeys.Clear();
        SelectedKeys.UnionWith(t.Keys);
        Collapsed.Clear();
        Collapsed.UnionWith(t.Collapsed);
        UpdateTitle();
        SetFrame(t.Frame);
        if (fit) _stage.Fit();
        RefreshAll();
        SaveOpenTabs();
        // 넣어 온 문서가 그사이 바뀌었으면(효과 등) 열자마자 가져온다
        Dispatcher.UIThread.Post(SyncSources);
    }

    private void SwitchTab(int index)
    {
        if (index == _activeTab || (uint)index >= (uint)_tabs.Count) return;
        StoreTab();
        LoadTab(index, fit: false);
    }

    /// <summary>그 파일을 연 탭 번호(없으면 null).</summary>
    private int? TabOf(string? path)
    {
        if (path is null) return null;
        StoreTab();
        int i = _tabs.FindIndex(t => string.Equals(t.Path, path, StringComparison.OrdinalIgnoreCase));
        return i >= 0 ? i : null;
    }

    /// <summary>
    /// 장면을 새 탭으로 연다(같은 파일이 열려 있으면 그 탭으로). 고른 탭이 손대지 않은 빈 새 장면이면 그 자리에 연다.
    /// </summary>
    private void OpenScene(AnimScene scene, string? path)
    {
        if (TabOf(path) is { } open)
        {
            SwitchTab(open);
            return;
        }
        StoreTab();
        var tab = new SceneTab { Scene = scene, Path = path };
        if (_tabs[_activeTab] is { Path: null, Dirty: false } blank && blank.Scene.Objects.Count == 0 && blank.Undo.Count == 0) _tabs[_activeTab] = tab;
        else
        {
            _tabs.Insert(_activeTab + 1, tab);
            _activeTab++;
        }
        LoadTab(_activeTab, fit: true);
    }

    private void CloseTab(int index)
    {
        if ((uint)index >= (uint)_tabs.Count) return;
        SwitchTab(index);
        if (!ConfirmDiscard()) return;
        _tabs.RemoveAt(index);
        if (_tabs.Count == 0) _tabs.Add(new SceneTab());
        LoadTab(Math.Min(index, _tabs.Count - 1), fit: false);
    }

    /// <summary>고친 것이 있는 탭마다 저장할지 묻는다(창·앱을 닫을 때). 모두 계속해도 되면 true.</summary>
    private bool ConfirmDiscardAll()
    {
        if (_confirmedClose) return true;
        StoreTab();
        for (int i = 0; i < _tabs.Count; i++)
        {
            if (!_tabs[i].Dirty || _tabs[i].Scene.Objects.Count == 0) continue;
            SwitchTab(i);
            if (!ConfirmDiscard()) return false;
        }
        return true;
    }

    /// <summary>탭 줄을 지금 탭들에 맞춘다(제목 = 파일 이름, 고친 표시).</summary>
    private void RefreshTabs()
    {
        var infos = new List<DocumentTabInfo>(_tabs.Count);
        for (int i = 0; i < _tabs.Count; i++)
        {
            var (path, dirty) = i == _activeTab ? (_path, _dirty) : (_tabs[i].Path, _tabs[i].Dirty);
            string title = path is null ? _tabs[i].ImportedName ?? UiStrings.Anim_Untitled : Path.GetFileNameWithoutExtension(path);
            infos.Add(new DocumentTabInfo(title, path ?? title, dirty));
        }
        _tabStrip.SetTabs(infos, _activeTab);
    }

    /// <summary>열린 파일들(탭 차례)과 고른 파일을 앱 설정에 적는다(다음에 켜면 다시 엶).</summary>
    private void SaveOpenTabs()
    {
        var paths = new List<string>();
        for (int i = 0; i < _tabs.Count; i++)
            if ((i == _activeTab ? _path : _tabs[i].Path) is { } p) paths.Add(p);
        App.Settings.AnimOpenFiles = paths;
        App.Settings.AnimLastFile = _path;
    }
}
