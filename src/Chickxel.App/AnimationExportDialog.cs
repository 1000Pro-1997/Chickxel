using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Chickxel.App.Localization;
using Chickxel.Core.Animation;

namespace Chickxel.App;

/// <summary>
/// 애니메이션 내보내기 창(Ctrl+E — 그리기의 내보내기 창과 같은 모양): 왼쪽 <b>내보내기 목록</b>(애니메이션 파일에 담김 — 줄마다 [저장할 때] 이름·형식 [빼기], [더하기]),
/// 가운데 고른 줄의 형식(GIF·APNG·프레임마다 PNG·MP4·Unity·Godot)·이름·위치·만들 파일과 내보낼 애니메이션, 오른쪽 재생 미리보기.
/// 파란 [내보내기]는 고른 줄을 바로 쓰고 창은 열어 둔다(왼쪽 아래 결과 줄). 목록을 고치면 편집기의 실행취소 한 단계·고친 표시가 된다.
/// </summary>
internal sealed class AnimationExportDialog : DialogBase
{
    private const int ListWidth = 260;
    private static readonly AnimExportKind[] Kinds = Enum.GetValues<AnimExportKind>();

    private readonly AnimationEditor _editor;
    private readonly StackPanel _list = new() { Spacing = 1 };
    private readonly ComboBox _kind;
    private readonly Control _mp4Info, _engineInfo;
    private readonly TextBox _nameBox = new() { MinWidth = 120 };
    private readonly TextBlock _extLabel = new() { Foreground = AppTheme.DimTextBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0) };
    private readonly LeadingTrimText _folderLabel = new() { Foreground = AppTheme.DimTextBrush, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _files = new() { Foreground = AppTheme.DimTextBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
    private readonly StackPanel _actions = new() { Spacing = 2 };
    private readonly Control _actionsGroup;
    private readonly CheckBox _allActions = Ui.Check(UiStrings.Anim_ExportAllActions, true);
    /// <summary>그림 파일의 모습(장면 설정 — 인스펙터 '그림으로 만들기'와 같은 값): 배율, 가장자리 부드럽게, 키 사이 이어 그리기. 엔진은 숨김.</summary>
    private readonly NumericUpDown _scale = Ui.Num(1, 32, 1, 60).Presets(1, 2, 4, 8, 16).Unit("×").Tip(UiStrings.Anim_ExportScaleTip);
    private readonly CheckBox _smoothEdges = Ui.Check(UiStrings.Anim_ExportSmooth, false).Tip(UiStrings.Anim_ExportSmoothTip);
    private readonly CheckBox _inBetween = Ui.Check(UiStrings.Anim_ExportInBetween, true).Tip(UiStrings.Anim_ExportInBetweenTip);
    private readonly Control _lookGroup;
    /// <summary>엔진 줄의 VFX: 옮기는 방식(치킥셀 런타임·픽셀 프레임·엔진 파티클 — <see cref="AnimVfxMode"/> 차례)과 엔진 파티클로 옮기며 달라지는 점(VFX가 있는 엔진 줄만).</summary>
    private readonly ComboBox _vfxMode = Ui.Combo(0, UiStrings.Anim_VfxModeRuntime, UiStrings.Anim_VfxModePixels, UiStrings.Anim_VfxModeParticles);
    private readonly TextBlock _vfxNotes = new() { Foreground = AppTheme.DimTextBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
    private readonly Control _vfxGroup;
    private readonly TextBlock _result = new() { Foreground = AppTheme.DimTextBrush, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 620 };
    private readonly FramePlayer _preview = new() { MinWidth = 320, MinHeight = 300 };
    private int _selected;
    private bool _syncing;
    private CancellationTokenSource? _render;

    public AnimationExportDialog(AnimationEditor editor)
        : base(UiStrings.Anim_FileExportTitle, UiStrings.Anim_FileExportOk)
    {
        _editor = editor;
        CancelButtonControl.Content = UiStrings.S_Ui_CloseOnly_11312F9A81;
        OkButton.Background = AppTheme.AccentBrush;
        OkButton.Foreground = Brushes.White;
        OkButton.FontWeight = FontWeight.Bold;
        OkButton.HorizontalContentAlignment = HorizontalAlignment.Center;
        CanResize = true;
        SizeToContent = SizeToContent.Manual;
        Width = 1180;
        Height = 640;
        MinWidth = 900;
        MinHeight = 440;
        this.HelpAt("animation");

        // ── 가운데: 형식(콤보 + 이름·위치·만들 파일), 애니메이션 ──
        _kind = Ui.Combo(0, [.. Kinds.Select(KindName)]);
        _kind.Width = double.NaN;
        _kind.HorizontalAlignment = HorizontalAlignment.Stretch;
        _kind.SelectionChanged += (_, _) =>
        {
            if (!_syncing && Entry is { } e && _kind.SelectedIndex >= 0 && Kinds[_kind.SelectedIndex] != e.Kind)
            {
                var kind = Kinds[_kind.SelectedIndex];
                Edit(() => e.Kind = kind);
            }
        };
        _mp4Info = Ui.InfoBadge(UiStrings.Anim_FormatMp4Info);
        _engineInfo = Ui.InfoBadge(UiStrings.Anim_EngineInfo);
        var kindRow = new DockPanel { Children = { Docked(Ui.Row(_mp4Info, _engineInfo), Dock.Right), _kind } };
        _nameBox.LostFocus += (_, _) => CommitName();
        _nameBox.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            CommitName();
            e.Handled = true;
        };
        var change = Ui.Button(UiStrings.ExportList_ChangeTarget, (_, _) => Dispatcher.UIThread.Post(ChooseFolder));
        change.Margin = new Thickness(6, 0, 0, 0);
        var formatGroup = Ui.Group(UiStrings.Anim_FileExportFormat, Ui.Stack(
            kindRow,
            Line(UiStrings.ExportList_Name, _nameBox, _extLabel),
            Line(UiStrings.ExportList_Folder, _folderLabel, change),
            _files));
        _allActions.IsCheckedChanged += (_, _) =>
        {
            if (_syncing || Entry is not { } e) return;
            var scene = _editor.Scene;
            Edit(() => e.Actions = _allActions.On() ? null : [.. scene.Actions.Select(a => a.Name)]);
        };
        _actionsGroup = Ui.Group(UiStrings.Anim_FileExportActions, Ui.Stack(_allActions, _actions));
        _scale.HorizontalAlignment = HorizontalAlignment.Left;
        _scale.ValueChanged += (_, _) => { if (!_syncing) Edit(() => _editor.Scene.ExportScale = (int)_scale.NumValue()); };
        _smoothEdges.IsCheckedChanged += (_, _) => { if (!_syncing) Edit(() => _editor.Scene.ExportSmooth = _smoothEdges.On()); };
        _inBetween.IsCheckedChanged += (_, _) => { if (!_syncing) Edit(() => _editor.Scene.ExportInBetween = _inBetween.On()); };
        _lookGroup = Ui.Group(UiStrings.Anim_FileExportLook, Ui.Stack(Line(UiStrings.Anim_ExportScale, _scale, new Control()), _smoothEdges, _inBetween));
        _vfxMode.Width = double.NaN;
        _vfxMode.HorizontalAlignment = HorizontalAlignment.Stretch;
        _vfxMode.SelectionChanged += (_, _) =>
        {
            if (_syncing || Entry is not { IsEngine: true } e || _vfxMode.SelectedIndex < 0 || (AnimVfxMode)_vfxMode.SelectedIndex == e.VfxMode) return;
            var mode = (AnimVfxMode)_vfxMode.SelectedIndex;
            Edit(() => e.VfxMode = mode);
        };
        _vfxGroup = Ui.Group(UiStrings.AnimFx_Vfx, Ui.Stack(
            new DockPanel { Children = { Docked(Ui.InfoBadge(UiStrings.Anim_VfxModeInfo), Dock.Right), _vfxMode } },
            _vfxNotes));
        var middle = Ui.ScrollHost(Ui.Stack(formatGroup, _actionsGroup, _lookGroup, _vfxGroup));

        // ── 목록 | 가운데 | 나눔줄 | 미리보기 ──
        var columns = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(ListWidth, GridUnitType.Pixel),
                new ColumnDefinition(0.46, GridUnitType.Star) { MinWidth = 340 },
                new ColumnDefinition(6, GridUnitType.Pixel),
                new ColumnDefinition(0.54, GridUnitType.Star) { MinWidth = 260 },
            },
        };
        var splitter = new GridSplitter { ResizeDirection = GridResizeDirection.Columns, Background = AppTheme.BorderBrush, Width = 6, HorizontalAlignment = HorizontalAlignment.Stretch };
        _preview.Margin = new Thickness(10, 4, 0, 2);
        Grid.SetColumn(middle, 1);
        Grid.SetColumn(splitter, 2);
        Grid.SetColumn(_preview, 3);
        columns.Children.AddRange([ListPane(), middle, splitter, _preview]);
        var root = (DockPanel)Content!;
        root.Children.Remove((Control)Body.Parent!);
        root.Children.Add(columns);
        AddFooterLeft(_result);

        // 파란 내보내기: 고른 줄을 바로 쓰고 창은 열어 둔다
        OkButton.Click += (_, _) =>
        {
            DialogResult = DialogResult.None;
            Dispatcher.UIThread.Post(ExportSelected);
        };
        Closed += (_, _) =>
        {
            _render?.Cancel();
            _preview.Stop();
        };

        if (_editor.Scene.Exports.Count == 0) Edit(() => _editor.Scene.Exports.Add(NewEntry(AnimExportKind.Gif, _editor.ExportBaseName())));
        Select(0);
    }

    private List<AnimExportEntry> Entries => _editor.Scene.Exports;

    private AnimExportEntry? Entry => _selected >= 0 && _selected < Entries.Count ? Entries[_selected] : null;

    private static Control Docked(Control c, Dock dock)
    {
        DockPanel.SetDock(c, dock);
        return c;
    }

    private static Grid Line(string label, Control a, Control b)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(0, 4, 0, 0) };
        var l = new TextBlock { Text = label, Foreground = AppTheme.TextBrush, VerticalAlignment = VerticalAlignment.Center, Width = 44 };
        Grid.SetColumn(a, 1);
        Grid.SetColumn(b, 2);
        g.Children.AddRange([l, a, b]);
        return g;
    }

    private static string KindName(AnimExportKind kind) => kind switch
    {
        AnimExportKind.Apng => UiStrings.Anim_FormatApng,
        AnimExportKind.FramePngs => UiStrings.Anim_FormatFrames,
        AnimExportKind.Mp4 => UiStrings.Anim_FormatMp4,
        AnimExportKind.Unity => UiStrings.Anim_FormatUnity,
        AnimExportKind.Godot => UiStrings.Anim_FormatGodot,
        _ => UiStrings.Anim_FormatGif,
    };

    /// <summary>목록을 고친다(편집기의 실행취소 한 단계) — 그 뒤 목록·가운데·미리보기를 다시 맞춘다.</summary>
    private void Edit(Action mutate)
    {
        _editor.Change(null, mutate);
        Select(_selected);
    }

    // ───────────── 내보내기 목록 ─────────────

    /// <summary>왼쪽 칸: 제목 줄(정보박스) + [더하기], 줄들, 아래 저장 안내.</summary>
    private Control ListPane()
    {
        var title = new TextBlock { Text = UiStrings.ExportList_Title, FontWeight = FontWeight.Bold, Foreground = AppTheme.TextBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 0, 0) };
        var add = new Button { Content = Ui.IconLabel(VectorIcon.Plus, UiStrings.ExportList_Add), Padding = new Thickness(8, 1), HorizontalAlignment = HorizontalAlignment.Left }.Tip(UiStrings.ExportList_AddTip);
        add.Click += (_, _) => Dispatcher.UIThread.Post(AddCopy);
        var header = new StackPanel { Spacing = 4, Margin = new Thickness(0, 0, 0, 6), Children = { Ui.Row(title, Ui.InfoBadge(UiStrings.Anim_ExportListInfo)), add } };
        var hint = new TextBlock { Text = UiStrings.ExportList_SaveHint, Foreground = AppTheme.DimTextBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 6, 2, 0) };
        return new Border
        {
            BorderBrush = AppTheme.BorderBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(6, 4, 6, 6),
            Margin = new Thickness(2, 4, 6, 2),
            Child = new DockPanel
            {
                Children =
                {
                    Docked(header, Dock.Top), Docked(hint, Dock.Bottom),
                    new ScrollViewer { Content = _list, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled },
                },
            },
        };
    }

    /// <summary>새 줄(모든 애니메이션, 애니메이션 파일 옆, 저장할 때 같이 만들기 켜짐) — 이름이 목록의 같은 형식 줄과 겹치면 _2, _3 ….</summary>
    private AnimExportEntry NewEntry(AnimExportKind kind, string stem)
    {
        stem = System.Text.RegularExpressions.Regex.Replace(stem, @"_\d+$", "");
        var taken = Entries.Where(e => e.Kind == kind).Select(e => e.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var name = stem;
        for (int n = 2; taken.Contains(name); n++) name = $"{stem}_{n}";
        return new AnimExportEntry { Kind = kind, Name = name, OnSave = true };
    }

    /// <summary>[더하기]: 고른 줄을 복사해 다른 이름으로 목록 끝에 넣고 고른다(없으면 GIF 줄).</summary>
    private void AddCopy()
    {
        CommitName();
        AnimExportEntry entry;
        if (Entry is { } source)
        {
            entry = source.Clone();
            entry.OnSave = true;
            entry.Name = NewEntry(source.Kind, source.Name).Name;
        }
        else entry = NewEntry(AnimExportKind.Gif, _editor.ExportBaseName());
        _selected = Entries.Count;
        Edit(() => Entries.Add(entry));
    }

    private void Select(int index)
    {
        _selected = Math.Clamp(index, Entries.Count == 0 ? -1 : 0, Entries.Count - 1);
        RebuildList();
        ShowEntry();
    }

    private void RebuildList()
    {
        _list.Children.Clear();
        var scene = _editor.Scene;
        for (int i = 0; i < Entries.Count; i++)
        {
            int index = i;
            var e = Entries[i];
            _list.Children.Add(Row(RowLabel(scene, e), e.OnSave, index == _selected,
                v => Edit(() => e.OnSave = v),
                () => Select(index),
                () =>
                {
                    if (index < _selected || index == _selected && index == Entries.Count - 1) _selected--;
                    Edit(() => Entries.RemoveAt(index));
                }));
        }
        if (_list.Children.Count == 0)
            _list.Children.Add(new TextBlock { Text = UiStrings.ExportList_Empty, Foreground = AppTheme.DimTextBrush, TextWrapping = TextWrapping.Wrap });
    }

    /// <summary>줄 이름: "hero.gif — GIF · 2개 애니메이션"(엔진은 "hero — Unity").</summary>
    private static string RowLabel(AnimScene scene, AnimExportEntry e)
    {
        var label = $"{e.Name}{AnimExportEntry.Extension(e.Kind)} — {KindName(e.Kind)}";
        if (!e.IsEngine && scene.Actions.Count > 1)
            label += " · " + (e.Actions is null ? UiStrings.Anim_ExportAllActions : string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_ExportActionCount, e.ActionIndices(scene).Count));
        return label;
    }

    /// <summary>목록 줄 하나: [저장할 때] 이름(누르면 고름) [빼기]. 고른 줄은 배경색(그리기 내보내기 목록과 같은 모양).</summary>
    private static Control Row(string label, bool onSave, bool selected, Action<bool> setOnSave, Action select, Action remove)
    {
        var check = new CheckBox { IsChecked = onSave, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 2, 0) }.Tip(UiStrings.ExportList_OnSaveTip);
        check.IsCheckedChanged += (_, _) => Dispatcher.UIThread.Post(() => setOnSave(check.On()));
        var text = new TextBlock { Text = label, Foreground = AppTheme.TextBrush, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        ToolTip.SetTip(text, label);
        var del = Ui.IconButton(VectorIcon.Trash, UiStrings.ExportList_Remove, (_, _) => Dispatcher.UIThread.Post(remove));
        var row = new Border
        {
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(4, 1),
            Background = selected ? AppTheme.HoverBrush : Brushes.Transparent,
            Cursor = new Cursor(StandardCursorType.Hand),
            Child = new DockPanel { Children = { Docked(check, Dock.Left), Docked(del, Dock.Right), text } },
        };
        row.PointerPressed += (_, _) => Dispatcher.UIThread.Post(select);
        return row;
    }

    // ───────────── 고른 줄 ─────────────

    /// <summary>가운데 칸과 미리보기를 고른 줄에 맞춘다(없으면 비우고 내보내기 단추를 끈다).</summary>
    private void ShowEntry()
    {
        var e = Entry;
        var scene = _editor.Scene;
        _syncing = true;
        _kind.IsEnabled = _nameBox.IsEnabled = e is not null;
        _kind.SelectedIndex = e is null ? -1 : Array.IndexOf(Kinds, e.Kind);
        _mp4Info.IsVisible = e?.Kind == AnimExportKind.Mp4;
        _engineInfo.IsVisible = e?.IsEngine == true;
        if (!_nameBox.IsFocused) _nameBox.Text = e?.Name ?? "";
        _extLabel.Text = e is null ? "" : AnimExportEntry.Extension(e.Kind);
        _folderLabel.Text = e?.ResolveFolder(_editor.ExportDir) ?? "";
        ToolTip.SetTip(_folderLabel, _folderLabel.Text);
        _files.Text = e is null ? "" : string.Join(", ", e.OutputPaths(scene, _editor.ExportDir)
            .Select(p => Path.GetFileName(p) + (e.Kind == AnimExportKind.FramePngs ? "/" : ""))
            .Where(f => !f.EndsWith(".meta", StringComparison.Ordinal)));

        // 애니메이션: 엔진은 늘 모두라 숨김, 하나뿐이면 고를 것이 없음
        _actionsGroup.IsVisible = e is { IsEngine: false } && scene.Actions.Count > 1;
        _lookGroup.IsVisible = e is { IsEngine: false };
        bool vfx = e is { IsEngine: true } && AnimEngineExport.HasVfx(scene);
        _vfxGroup.IsVisible = vfx;
        _vfxMode.SelectedIndex = e is null ? -1 : (int)e.VfxMode;
        var notes = vfx ? VfxNoteLines(scene, e!.Engine, e.VfxMode) : [];
        _vfxNotes.Text = string.Join("\n", notes);
        _vfxNotes.IsVisible = notes.Count > 0;
        _scale.Value = scene.ExportScale;
        _smoothEdges.IsChecked = scene.ExportSmooth;
        _inBetween.IsChecked = scene.ExportInBetween;
        _allActions.IsChecked = e?.Actions is null;
        _actions.Children.Clear();
        if (e is { IsEngine: false })
            foreach (var a in scene.Actions)
            {
                var name = a.Name;
                var check = Ui.Check(string.IsNullOrWhiteSpace(name) ? UiStrings.Anim_ActionDefault : name, e.Actions?.Contains(name) ?? true);
                check.IsEnabled = e.Actions is not null;
                check.Margin = new Thickness(18, 0, 0, 0);
                check.IsCheckedChanged += (_, _) =>
                {
                    if (_syncing || e.Actions is null) return;
                    bool on = check.On();
                    Edit(() =>
                    {
                        e.Actions.Remove(name);
                        if (on) e.Actions.Add(name);
                    });
                };
                _actions.Children.Add(check);
            }
        _syncing = false;
        OkButton.IsEnabled = e is not null && e.Name.Length > 0 && (e.IsEngine || e.ActionIndices(scene).Count > 0);
        RenderPreview();
    }

    /// <summary>VFX 안내 줄(같은 글은 한 번): VFX 내보내기 안내는 VFX 이름을 앞에.</summary>
    private static List<string> VfxNoteLines(AnimScene scene, AnimEngine engine, AnimVfxMode mode)
    {
        var lines = new List<string>();
        foreach (var n in AnimEngineExport.VfxNotes(scene, engine, mode))
        {
            string? text = n.Kind switch
            {
                AnimVfxExportNoteKind.Vfx when n.Vfx is { } v && UiStrings.GetResourceString("Vfx_ExportNote_" + v.Kind) is { } t
                    => n.Name + ": " + t.Replace("{emitter}", v.Emitter, StringComparison.Ordinal),
                AnimVfxExportNoteKind.HiddenWithOwner => UiStrings.FormatAnim_VfxNote_HiddenWithOwner(name: n.Name),
                AnimVfxExportNoteKind.UnityPlayMode => UiStrings.Anim_VfxNote_UnityPlayMode,
                AnimVfxExportNoteKind.UnityRuntime => UiStrings.Anim_VfxNote_UnityRuntime,
                AnimVfxExportNoteKind.ActorReadable => UiStrings.FormatAnim_VfxNote_ActorReadable(name: n.Name, emitter: n.Vfx?.Emitter ?? ""),
                AnimVfxExportNoteKind.GodotNoRuntime => UiStrings.Anim_VfxNote_GodotNoRuntime,
                AnimVfxExportNoteKind.GodotMethodTracks => UiStrings.Anim_VfxNote_GodotMethodTracks,
                AnimVfxExportNoteKind.DistanceAsTime => UiStrings.FormatAnim_VfxNote_DistanceAsTime(name: n.Name, emitter: n.Vfx?.Emitter ?? ""),
                _ => null,
            };
            if (text is not null && !lines.Contains(text)) lines.Add(text);
        }
        return lines;
    }

    /// <summary>이름 칸을 고른 줄에 넣는다(파일 이름에 못 쓰는 글자는 _ — 비우면 그대로).</summary>
    private void CommitName()
    {
        if (Entry is not { } e) return;
        var name = string.Join("_", (_nameBox.Text ?? "").Trim().Split(Path.GetInvalidFileNameChars()));
        if (name.Length > 0 && name != e.Name) Edit(() => e.Name = name);
        else _nameBox.Text = e.Name;
    }

    private void ChooseFolder()
    {
        if (Entry is not { } e) return;
        var dir = _editor.ExportDir;
        if (Ui.PickFolder(this, UiStrings.ExportList_Folder, e.ResolveFolder(dir)) is not { } folder) return;
        var copy = e.Clone();
        copy.SetFolder(folder, dir);
        if (copy.Folder != e.Folder) Edit(() => e.Folder = copy.Folder);
    }

    /// <summary>
    /// 미리보기: 고른 줄이 내보내는 첫 애니메이션(엔진은 지금 애니메이션)을 따로 그려 재생한다(줄이 바뀌면 그리던 것은 그만둠).
    /// 게임 엔진(Unity·Godot)은 그림을 픽셀 칸에 맞추지 않고 움직이므로 엔진에서 돌 모습 그대로 칸 크기 해상도로 반 픽셀 자리까지 부드럽게 그리고
    /// (<see cref="AnimFileExport.RenderPreview"/>), 그림 파일(GIF·PNG 등)은 파일에 들어갈 장 그대로 보인다.
    /// </summary>
    private void RenderPreview()
    {
        _render?.Cancel();
        _preview.Stop();
        if (Entry is not { } e || (e.IsEngine ? _editor.Scene.ActiveAction : e.ActionIndices(_editor.Scene).FirstOrDefault(-1)) is not (>= 0 and var action))
        {
            _preview.SetFrames([], 100);
            return;
        }
        var token = (_render = new CancellationTokenSource()).Token;
        var scene = _editor.Scene.Clone();
        bool engine = e.IsEngine;
        // 화면 픽셀 기준 칸 크기(배율 화면에서도 그림 한 픽셀이 화면 픽셀 정수 개가 되게)
        double dpi = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        var box = _preview.Bounds.Size is { Width: > 0 } size ? size : new Avalonia.Size(_preview.MinWidth, _preview.MinHeight);
        int boxW = (int)(box.Width * dpi), boxH = (int)(box.Height * dpi);
        Task.Run(() => engine ? AnimFileExport.RenderPreview(scene, action, boxW, boxH, PreviewBytes, token) : AnimFileExport.Render(scene, action, null, token), token).ContinueWith(t =>
        {
            if (token.IsCancellationRequested || !t.IsCompletedSuccessfully) return;
            var frames = t.Result;
            Dispatcher.UIThread.Post(() =>
            {
                if (token.IsCancellationRequested) return;
                _preview.SetFrames(frames is null ? [] : [.. frames.Images.Select(ImageUtil.ToBitmap)], frames?.FrameMs ?? 100, engine ? 1 / dpi : null);
            });
        }, TaskScheduler.Default);
    }

    /// <summary>엔진 미리보기의 모든 장 크기 합 한도(넘으면 해상도를 낮춤).</summary>
    private const long PreviewBytes = 160L * 1024 * 1024;

    /// <summary>파란 내보내기: 고른 줄을 쓰고 왼쪽 아래에 결과를 보인다.</summary>
    private void ExportSelected()
    {
        CommitName();
        if (Entry is not { } e) return;
        if (_editor.RunExport([e], this) is not { } done) return;
        var text = string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_ExportResult, string.Join(", ", done.Written.Select(Path.GetFileName)));
        if (done.Skipped.Count > 0) text += " · " + string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_FileExportSkipped, string.Join(", ", done.Skipped));
        _result.Text = text;
        ToolTip.SetTip(_result, text);
    }

    /// <summary>재생 미리보기: 칸에 들어가는 가장 큰 정수 배율(작으면 맞춤)로, 또는 정한 크기(이미 칸 해상도로 그린 그림)로 체커 위에 그린다.</summary>
    private sealed class FramePlayer : Control
    {
        private IReadOnlyList<WriteableBitmap> _frames = [];
        private readonly DispatcherTimer _timer = new();
        private int _index;
        /// <summary>그림 한 픽셀의 화면 크기(DIP, null = 칸에 맞춘 정수 배).</summary>
        private double? _pixelSize;

        public FramePlayer()
        {
            _timer.Tick += (_, _) =>
            {
                if (_frames.Count == 0) return;
                _index = (_index + 1) % _frames.Count;
                InvalidateVisual();
            };
        }

        public void Stop() => _timer.Stop();

        public void SetFrames(IReadOnlyList<WriteableBitmap> frames, int frameMs, double? pixelSize = null)
        {
            foreach (var old in _frames) old.Dispose();
            _frames = frames;
            _pixelSize = pixelSize;
            _index = 0;
            _timer.Stop();
            if (frames.Count > 1)
            {
                _timer.Interval = TimeSpan.FromMilliseconds(Math.Max(20, frameMs));
                _timer.Start();
            }
            InvalidateVisual();
        }

        public override void Render(DrawingContext g)
        {
            var bounds = new Rect(Bounds.Size);
            g.FillRectangle(AppTheme.BackBrush, bounds);
            if (_frames.Count == 0) return;
            var bmp = _frames[_index];
            int w = bmp.PixelSize.Width, h = bmp.PixelSize.Height;
            double s = Math.Floor(Math.Min(bounds.Width / w, bounds.Height / h));
            if (s < 1) s = Math.Min(bounds.Width / w, bounds.Height / h);
            // 이미 칸 해상도로 그린 그림은 그 크기 그대로(칸보다 크면 맞춤)
            if (_pixelSize is { } px) s = Math.Min(px, Math.Min(bounds.Width / w, bounds.Height / h));
            var dest = new Rect(Math.Floor((bounds.Width - w * s) / 2), Math.Floor((bounds.Height - h * s) / 2), w * s, h * s);
            AppTheme.DrawChecker(g, dest, 8);
            using (ImageUtil.Pixelated(g))
                g.DrawImage(bmp, new Rect(0, 0, w, h), dest);
            g.DrawRectangle(null, AppTheme.Pen(AppTheme.BorderColor), dest.Inflate(0.5));
        }
    }
}
