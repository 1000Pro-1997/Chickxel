using Avalonia.Controls.Templates;
using Chickxel.App.Localization;
using Chickxel.Core.Assets;
using Chickxel.Core.IO;
using Chickxel.Core.Vfx;

namespace Chickxel.App;

// VFX 작업 화면의 왼쪽 칸: VFX 목록(에셋)과 지금 VFX의 방출기 목록.
internal sealed partial class VfxWorkspace : IWorkspacePublish
{
    /// <summary>VFX 목록 아래 올리기 단추(본 창 탭이면 메뉴 줄 갤러리 단추가 대신 누름 — <see cref="IWorkspacePublish"/>).</summary>
    private Button _publishButton = null!;

    Button? IWorkspacePublish.PublishButton => _publishButton;

    string IWorkspacePublish.PublishTip => UiStrings.Vfx_PublishTip;

    private readonly ListBox _list = new() { MinHeight = 80 };
    private readonly ListBox _emitters = new() { MinHeight = 80 };
    /// <summary>목록을 코드로 채우는 중(고르기 알림을 거름).</summary>
    private bool _listing;
    /// <summary>목록 썸네일(내용 해시 → 그림): 에셋 내용이 같으면 다시 굽지 않는다.</summary>
    private static readonly Dictionary<string, WriteableBitmap> Thumbs = new();
    private Button _emitterDuplicate = null!, _emitterDelete = null!, _emitterUp = null!, _emitterDown = null!, _emitterRename = null!, _emitterAdd = null!;

    private Control BuildLeft()
    {
        // ── 위: VFX 목록
        _list.ItemTemplate = new FuncDataTemplate<AssetEntry>((e, _) => e is null ? null : AssetRow(e));
        ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);
        _list.SelectionChanged += (_, _) =>
        {
            if (!_listing && _list.SelectedItem is AssetEntry entry && entry.Id != _shownId)
                Dispatcher.UIThread.Post(() => { if (!_shutDown) OpenEntry(entry); });
        };
        AssetMenu.Attach<AssetEntry>(_list, AssetEntryMenu);
        var newFx = Ui.ActionButton(VectorIcon.Plus, UiStrings.Vfx_New, (_, _) => StartNew(save: true)).Tip(UiStrings.Vfx_NewTip);
        var duplicate = Ui.ActionButton(VectorIcon.Copy, UiStrings.Vfx_Duplicate, (_, _) => Duplicate()).Tip(UiStrings.Vfx_DuplicateTip);
        var rename = Ui.ActionButton(VectorIcon.Pencil, UiStrings.Vfx_Rename, (_, _) => RenameCurrent()).Tip(UiStrings.Vfx_RenameTip);
        var import = Ui.ActionButton(VectorIcon.Download, UiStrings.Vfx_Import, (_, _) => Dispatcher.UIThread.Post(Import)).Tip(UiStrings.Vfx_ImportTip);
        var publish = _publishButton = Ui.ActionButton(VectorIcon.Globe, UiStrings.Vfx_Publish, async (_, _) => await PublishAsync()).Tip(UiStrings.Vfx_PublishTip);
        var delete = Ui.ActionButton(VectorIcon.Trash, UiStrings.Vfx_Delete, (_, _) => DeleteCurrent()).Tip(UiStrings.Vfx_DeleteTip);
        var listButtons = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2), Children = { newFx, duplicate, rename, import, publish, delete } };
        var listTitle = Ui.Row(Ui.Label(UiStrings.Vfx_ListTitle, bold: true), Ui.InfoBadge(UiStrings.Vfx_ListInfo));
        listTitle.Margin = new Thickness(4, 4, 4, 0);
        DockPanel.SetDock(listTitle, Dock.Top);
        DockPanel.SetDock(listButtons, Dock.Bottom);
        DockPanel.SetDock(_status, Dock.Bottom);
        var top = new DockPanel { Children = { listTitle, _status, listButtons, new Border { Margin = new Thickness(2), Child = _list } } };

        // ── 아래: 방출기 목록
        _emitters.ItemTemplate = new FuncDataTemplate<VfxEmitter>((e, _) => e is null ? null : EmitterRow(e));
        ScrollViewer.SetHorizontalScrollBarVisibility(_emitters, ScrollBarVisibility.Disabled);
        _emitters.SelectionChanged += (_, _) =>
        {
            if (_listing || _emitters.SelectedIndex < 0 || _emitters.SelectedIndex == _emitterIndex) return;
            _emitterIndex = _emitters.SelectedIndex;
            UpdateEmitterButtons();
            _panel.Rebuild();
        };
        _emitters.DoubleTapped += (_, _) => RenameEmitter();
        _emitterAdd = Ui.ActionButton(VectorIcon.Plus, UiStrings.Vfx_EmitterAdd, (_, _) => AddEmitter(null)).Tip(UiStrings.Vfx_EmitterAddTip);
        _emitterDuplicate = Ui.ActionButton(VectorIcon.Copy, UiStrings.Vfx_EmitterDuplicate, (_, _) => AddEmitter(SelectedEmitter)).Tip(UiStrings.Vfx_EmitterDuplicateTip);
        _emitterRename = Ui.ActionButton(VectorIcon.Pencil, UiStrings.Vfx_EmitterRename, (_, _) => RenameEmitter()).Tip(UiStrings.Vfx_EmitterRenameTip);
        _emitterUp = Ui.ActionButton(VectorIcon.ChevronUp, UiStrings.Vfx_EmitterUp, (_, _) => MoveEmitter(-1)).Tip(UiStrings.Vfx_EmitterUpTip);
        _emitterDown = Ui.ActionButton(VectorIcon.ChevronDown, UiStrings.Vfx_EmitterDown, (_, _) => MoveEmitter(1)).Tip(UiStrings.Vfx_EmitterDownTip);
        _emitterDelete = Ui.ActionButton(VectorIcon.Trash, UiStrings.Vfx_EmitterDelete, (_, _) => DeleteEmitter()).Tip(UiStrings.Vfx_EmitterDeleteTip);
        var emitterButtons = new WrapPanel
        {
            Orientation = Orientation.Horizontal, Margin = new Thickness(2),
            Children = { _emitterAdd, _emitterDuplicate, _emitterRename, _emitterUp, _emitterDown, _emitterDelete },
        };
        var emitterTitle = Ui.Row(Ui.Label(UiStrings.Vfx_EmittersTitle, bold: true), Ui.InfoBadge(UiStrings.Vfx_EmittersInfo));
        emitterTitle.Margin = new Thickness(4, 4, 4, 0);
        DockPanel.SetDock(emitterTitle, Dock.Top);
        DockPanel.SetDock(emitterButtons, Dock.Bottom);
        var bottom = new DockPanel { Children = { emitterTitle, emitterButtons, new Border { Margin = new Thickness(2), Child = _emitters } } };

        var (split, _, _) = EditorLayout.MakeRowSplit(top, bottom, fixedFirst: false, 300);
        return split;
    }

    // ───────────── VFX 목록 ─────────────

    /// <summary>VFX 에셋(즐겨찾기 → 내 것 → 받은 것, 그 안은 저장소 차례).</summary>
    private static List<AssetEntry> VfxEntries()
        => AppAssets.Catalog.Available(AssetKinds.Vfx).Where(e => EffectOf(e) is not null)
            .OrderBy(e => e.Favorite ? 0 : AppAssets.IsMine(e) ? 1 : 2).ToList();

    private void RefreshList()
    {
        _listing = true;
        try
        {
            var all = VfxEntries();
            _list.ItemsSource = all;
            _list.SelectedItem = _shownId is { } id ? all.FirstOrDefault(e => e.Id == id) : null;
        }
        finally { _listing = false; }
    }

    /// <summary>목록 한 줄: 정지 그림 썸네일 · (즐겨찾기 별) 이름 · 받은 곳(받은 것만) · 방출기 수.</summary>
    private static Control AssetRow(AssetEntry entry)
    {
        var fx = EffectOf(entry)!;
        var thumb = new Image { Width = 32, Height = 32, Source = Thumb(entry, fx), Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center };
        RenderOptions.SetBitmapInterpolationMode(thumb, Avalonia.Media.Imaging.BitmapInterpolationMode.None);
        var name = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        if (entry.Favorite) name.Children.Add(Ui.Icon(VectorIcon.Star, 12, filled: true));
        name.Children.Add(new TextBlock { Text = entry.DisplayName, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        string detail = UiStrings.FormatVfx_EmitterCount(count: fx.Emitters.Count);
        if (!AppAssets.IsMine(entry) && (entry.Store?.DisplayName ?? entry.Author?.Name) is { } from) detail = from + " · " + detail;
        var info = new TextBlock { Text = detail, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize, TextTrimming = TextTrimming.CharacterEllipsis };
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { name, info } };
        var row = new DockPanel { Children = { thumb, text } };
        thumb.Margin = new Thickness(0, 0, 6, 0);
        DockPanel.SetDock(thumb, Dock.Left);
        return row;
    }

    private static WriteableBitmap? Thumb(AssetEntry entry, VfxEffect fx)
    {
        string key = entry.ContentHash;
        if (Thumbs.TryGetValue(key, out var bmp)) return bmp;
        try
        {
            bmp = ImageUtil.ToBitmap(VfxAssetFormat.Still(fx, 256));
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return null;
        }
        Thumbs[key] = bmp;
        return bmp;
    }

    /// <summary>
    /// 목록 줄 오른쪽 버튼 메뉴: 열기·즐겨찾기, 내 것은 이름 바꾸기·복제·올리기, 받은 것은 내 에셋으로 복사·최신 버전으로 업데이트, 에셋 관리자에서 보기·삭제.
    /// </summary>
    private List<object> AssetEntryMenu(AssetEntry entry)
    {
        bool mine = AppAssets.IsMine(entry);
        var items = new List<object>
        {
            AssetMenu.Item(VectorIcon.FolderOpen, UiStrings.Vfx_Open, () => OpenEntry(entry)),
            AssetMenu.Favorite(DialogOwner, entry),
            new Separator(),
        };
        if (mine)
        {
            items.Add(AssetMenu.Item(VectorIcon.Pencil, UiStrings.Assets_Rename, () => RenameEntry(entry)));
            items.Add(AssetMenu.Item(VectorIcon.Copy, UiStrings.Vfx_Duplicate, () =>
            {
                OpenEntry(entry);
                Duplicate();
            }));
            items.Add(AssetMenu.Item(VectorIcon.Globe, UiStrings.Assets_Publish, async () => await AssetPublishDialog.RunAsync(DialogOwner, entry.Id)));
        }
        else
        {
            items.Add(AssetMenu.Item(VectorIcon.Copy, UiStrings.Assets_CopyToPersonal, () =>
            {
                var copy = EffectOf(entry)!.Clone();
                copy.Name = Trim(UiStrings.FormatVfx_CopyName(name: entry.DisplayName));
                AppAssets.Try(DialogOwner, () => AppAssets.Store.SaveVfx(null, copy), UiStrings.Assets_ActionError);
            }));
            if (AssetMenu.Update(() => DialogOwner, entry, ShowStatus) is { } update) items.Add(update);
        }
        items.Add(new Separator());
        items.Add(AssetMenu.Item(VectorIcon.Package, UiStrings.EffectPreset_ShowInManager, () => AssetManagerWindow.Open(DialogOwner, AssetKinds.Vfx, entry.Id)));
        items.Add(AssetMenu.Item(VectorIcon.Trash, UiStrings.Assets_Delete, () => DeleteEntry(entry)));
        return items;
    }

    /// <summary>에셋 ID의 VFX를 연다(에셋 관리자의 'VFX에서 열기'). 없는 ID면 아무것도 하지 않음.</summary>
    internal void OpenAsset(string assetId)
    {
        if (AppAssets.Catalog.Find(assetId) is { } entry && EffectOf(entry) is not null) OpenEntry(entry);
    }

    /// <summary>VFX를 연다: 고치던 것은 먼저 저장하고, 내 것이면 그 자리를 고치고 받은 것이면 처음 고칠 때 내 사본을 만든다. 실행 취소 기록은 비운다.</summary>
    private void OpenEntry(AssetEntry entry)
    {
        if (EffectOf(entry) is not { } fx) return;
        SaveNow(quiet: true);
        _received = !AppAssets.IsMine(entry);
        AssetId = _received ? null : entry.Id;
        _shownId = entry.Id;
        _settings.VfxLastAsset = entry.Id;
        Load(fx.Clone());
        ShowStatus(_received ? UiStrings.Vfx_ReceivedNote : "");
    }

    /// <summary>효과를 화면에 넣는다(새로 열 때 — 미리보기는 처음부터).</summary>
    private void Load(VfxEffect fx)
    {
        Current = fx;
        _dirty = false;
        _undo.Clear();
        _redo.Clear();
        _lastKey = null;
        _emitterIndex = 0;
        _preview.GridStep = fx.PixelsPerUnit;
        _preview.SetEffect(fx, restart: true);
        ShowMotion();
        RefreshList();
        RefreshEmitters();
        _panel.Rebuild();
    }

    /// <summary>새 VFX(<paramref name="save"/>면 바로 내 에셋으로 저장해 목록에 보임).</summary>
    private void StartNew(bool save)
    {
        var mine = VfxEntries().Count(AppAssets.IsMine);
        StartWith(NewEffect(UiStrings.FormatVfx_NewName(number: mine + 1)), save);
    }

    /// <summary>효과 <paramref name="fx"/>를 새 내 VFX로 시작한다(<paramref name="save"/>면 바로 저장해 목록에 보임).</summary>
    private void StartWith(VfxEffect fx, bool save)
    {
        SaveNow(quiet: true);
        _received = false;
        AssetId = null;
        _shownId = null;
        Load(fx);
        ShowStatus("");
        if (!save) return;
        _dirty = true;
        SaveNow(quiet: true);
        RefreshList();
    }

    /// <summary>지금 VFX를 "이름 사본"인 새 내 VFX로 저장하고 그것을 고친다.</summary>
    private void Duplicate()
    {
        SaveNow(quiet: true);
        var copy = Current.Clone();
        copy.Name = Trim(UiStrings.FormatVfx_CopyName(name: Current.Name));
        _received = false;
        AssetId = null;
        _shownId = null;
        Load(copy);
        _dirty = true;
        SaveNow(quiet: true);
        RefreshList();
        ShowStatus(UiStrings.Vfx_Duplicated);
    }

    private void RenameCurrent()
    {
        string? name = InputDialog.Ask(DialogOwner, UiStrings.Vfx_Rename, UiStrings.Assets_NamePrompt, Current.Name)?.Trim();
        if (string.IsNullOrEmpty(name) || name == Current.Name) return;
        Edit(null, () => Current.Name = Trim(name), VfxRefresh.Name);
        _panel.ShowName(Current.Name);
    }

    /// <summary>목록의 내 VFX 이름을 바꾼다(지금 고치는 것이면 그 이름 칸도).</summary>
    private void RenameEntry(AssetEntry entry)
    {
        if (entry.Id == AssetId)
        {
            RenameCurrent();
            return;
        }
        string? name = InputDialog.Ask(DialogOwner, UiStrings.Assets_Rename, UiStrings.Assets_NamePrompt, entry.Name)?.Trim();
        if (string.IsNullOrEmpty(name) || name == entry.Name || EffectOf(entry) is not { } fx) return;
        var copy = fx.Clone();
        copy.Name = Trim(name);
        AppAssets.Try(DialogOwner, () => AppAssets.Store.SaveVfx(entry.Id, copy), UiStrings.Assets_ActionError);
    }

    private void DeleteCurrent()
    {
        if (_shownId is { } id && AppAssets.Catalog.Find(id) is { } entry) DeleteEntry(entry);
        else StartNew(save: false);
    }

    /// <summary>묻고 지운다. 고치던 것이면 다른 VFX(없으면 새 것)로.</summary>
    private void DeleteEntry(AssetEntry entry)
    {
        bool current = entry.Id == AssetId || entry.Id == _shownId;
        if (current) _autosave.Cancel();
        if (!AssetMenu.Delete(DialogOwner, entry)) return;
        if (!current) return;
        _dirty = false;
        AssetId = null;
        _shownId = null;
        if (VfxEntries().FirstOrDefault() is { } next) OpenEntry(next);
        else StartNew(save: false);
    }

    /// <summary>VFX JSON 파일(<c>.json</c>)이나 에셋 패키지(<c>.chickxel-asset</c>)를 가져와 연다.</summary>
    private void Import()
    {
        string? path = Ui.OpenFile(DialogOwner, UiStrings.Vfx_ImportTitle, _settings.LastFolder,
            new FileFilter(UiStrings.Vfx_ImportFilter, "*.json", "*.chickxel-asset"));
        if (path is null) return;
        if (path.EndsWith(".chickxel-asset", StringComparison.OrdinalIgnoreCase))
        {
            var installed = AppAssets.InstallFile(DialogOwner, path);
            if (installed?.FirstOrDefault(e => e.Kind == AssetKinds.Vfx) is { } first) OpenEntry(first);
            else if (installed is not null) Ui.Info(DialogOwner, UiStrings.Vfx_ImportNoVfx, UiStrings.Vfx_ImportTitle);
            return;
        }
        string text;
        try { text = File.ReadAllText(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Ui.Error(DialogOwner, UiStrings.FormatVfx_ImportError(reason: ex.Message));
            return;
        }
        var warnings = new List<string>();
        var fx = VfxJson.Parse(text, warnings);
        if (fx is null)
        {
            Ui.Error(DialogOwner, UiStrings.FormatVfx_ImportError(reason: string.Join("\n", warnings)));
            return;
        }
        VfxJson.Normalize(fx, warnings);
        if (fx.Name == "VFX") fx.Name = Trim(Path.GetFileNameWithoutExtension(path));
        AssetEntry? saved = null;
        if (!AppAssets.Try(DialogOwner, () => saved = AppAssets.Store.SaveVfx(null, fx), UiStrings.Assets_ActionError)) return;
        OpenEntry(saved!);
        if (warnings.Count > 0) ShowStatus(UiStrings.FormatVfx_ImportWarnings(count: warnings.Count) + "\n" + string.Join("\n", warnings.Take(4)));
    }

    /// <summary>올리기: 저장하지 않은 것이 있으면 먼저 저장하고(받은 것은 내 사본으로 — 고치지 않은 받은 것은 올리기 창이 막음) 에셋 올리기 창.</summary>
    private async Task PublishAsync()
    {
        if (AssetId is null && !_received) _dirty = true;
        if (!SaveNow(quiet: true)) return;
        if ((AssetId ?? _shownId) is not { } id) return;
        await AssetPublishDialog.RunAsync(DialogOwner, id);
    }

    // ───────────── 방출기 목록 ─────────────

    private void RefreshEmitters()
    {
        _listing = true;
        try
        {
            _emitters.ItemsSource = null;
            _emitters.ItemsSource = Current.Emitters;
            _emitterIndex = Current.Emitters.Count == 0 ? -1 : Math.Clamp(_emitterIndex, 0, Current.Emitters.Count - 1);
            _emitters.SelectedIndex = _emitterIndex;
        }
        finally { _listing = false; }
        UpdateEmitterButtons();
    }

    private void UpdateEmitterButtons()
    {
        int n = Current.Emitters.Count;
        bool any = _emitterIndex >= 0 && _emitterIndex < n;
        _emitterAdd.IsEnabled = n < VfxEffect.MaxEmitters;
        _emitterDuplicate.IsEnabled = any && n < VfxEffect.MaxEmitters;
        _emitterRename.IsEnabled = _emitterDelete.IsEnabled = any;
        _emitterUp.IsEnabled = any && _emitterIndex > 0;
        _emitterDown.IsEnabled = any && _emitterIndex < n - 1;
    }

    /// <summary>방출기 줄: 켜고 끄기 눈 단추 · 그림 견본(리본 = 곡선, 대상 그림 = 사람 아이콘) · 이름(하위 방출 대상이면 그 표시).</summary>
    private Control EmitterRow(VfxEmitter e)
    {
        var eye = new Button
        {
            Content = Ui.Icon(e.Enabled ? VectorIcon.Eye : VectorIcon.EyeOff, 13), Padding = new Thickness(3), MinWidth = 0, MinHeight = 0,
            Background = Brushes.Transparent, Focusable = false, VerticalAlignment = VerticalAlignment.Center,
        }.Tip(UiStrings.Vfx_EmitterEnabledTip);
        eye.Click += (_, _) =>
        {
            int i = Current.Emitters.IndexOf(e);
            if (i < 0) return;
            Edit(null, () => e.Enabled = !e.Enabled, VfxRefresh.Emitters | VfxRefresh.Panel);
        };
        Control swatch = e.Kind == VfxEmitterKind.Ribbon ? Ui.Icon(VectorIcon.Curve, 18)
            : e.Texture == VfxBuiltinTextures.Actor ? VfxActorTile.Create(20)
            : new VfxTextureTile(Current.ResolveTexture(e.Texture)) { Width = 20, Height = 20 };
        swatch.Margin = new Thickness(2, 0, 6, 0);
        swatch.VerticalAlignment = VerticalAlignment.Center;
        var name = new TextBlock
        {
            Text = e.Name, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = e.Enabled ? AppTheme.TextBrush : AppTheme.DimTextBrush,
        };
        var row = Ui.Row(eye, swatch, name);
        if (Current.IsSubEmitterTarget(e))
            row.Children.Add(new TextBlock { Text = UiStrings.Vfx_SubTargetTag, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) });
        return row;
    }

    /// <summary>방출기를 더한다(<paramref name="source"/>를 주면 그 복제, 아니면 기본 방출기) — 고른 것 바로 뒤에.</summary>
    private void AddEmitter(VfxEmitter? source)
    {
        if (Current.Emitters.Count >= VfxEffect.MaxEmitters) return;
        var e = source?.Clone() ?? new VfxEmitter();
        e.Name = UniqueEmitterName(source?.Name ?? UiStrings.Vfx_EmitterName);
        int at = _emitterIndex < 0 ? Current.Emitters.Count : _emitterIndex + 1;
        Edit(null, () =>
        {
            Current.Emitters.Insert(at, e);
            _emitterIndex = at;
        }, VfxRefresh.Emitters | VfxRefresh.Panel | VfxRefresh.Name);
    }

    private string UniqueEmitterName(string baseName)
    {
        baseName = baseName.Trim();
        if (baseName.Length > 36) baseName = baseName[..36];
        string name = baseName;
        for (int n = 2; Current.FindEmitter(name) is not null; n++) name = $"{baseName} {n}";
        return name;
    }

    private void DeleteEmitter()
    {
        if (SelectedEmitter is not { } e) return;
        Edit(null, () =>
        {
            Current.Emitters.Remove(e);
            foreach (var o in Current.Emitters)
                if (o.SubEmitter == e.Name) o.SubEmitter = "";
            _emitterIndex = Math.Min(_emitterIndex, Current.Emitters.Count - 1);
        }, VfxRefresh.Emitters | VfxRefresh.Panel | VfxRefresh.Name);
    }

    private void MoveEmitter(int delta)
    {
        int to = _emitterIndex + delta;
        if (SelectedEmitter is not { } e || to < 0 || to >= Current.Emitters.Count) return;
        Edit(null, () =>
        {
            Current.Emitters.RemoveAt(_emitterIndex);
            Current.Emitters.Insert(to, e);
            _emitterIndex = to;
        }, VfxRefresh.Emitters);
    }

    /// <summary>고른 방출기 이름을 바꾼다(겹치면 번호 — 그 방출기를 하위 방출로 쓰던 방출기도 따라 바꿈).</summary>
    internal void RenameEmitter()
    {
        if (SelectedEmitter is not { } e) return;
        string? input = InputDialog.Ask(DialogOwner, UiStrings.Vfx_EmitterRename, UiStrings.Assets_NamePrompt, e.Name)?.Trim();
        if (string.IsNullOrEmpty(input) || input == e.Name) return;
        SetEmitterName(e, input);
    }

    /// <summary>방출기 이름을 바꾼다(설정 칸의 이름 칸도 씀).</summary>
    internal void SetEmitterName(VfxEmitter e, string input)
    {
        string old = e.Name;
        e.Name = "";
        string name = UniqueEmitterName(input);
        e.Name = old;
        if (name == old) return;
        Edit(null, () =>
        {
            foreach (var o in Current.Emitters)
                if (o.SubEmitter == old) o.SubEmitter = name;
            e.Name = name;
        }, VfxRefresh.Emitters | VfxRefresh.Panel);
    }

    /// <summary>방출기 목록 줄만 다시 그린다(그림·이름 바뀜 — 고른 것 그대로).</summary>
    internal void RefreshEmitterRows() => RefreshEmitters();
}
