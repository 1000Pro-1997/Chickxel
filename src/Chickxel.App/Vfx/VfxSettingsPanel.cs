using Chickxel.App.Localization;
using Chickxel.Core.Model;
using Chickxel.Core.Vfx;

namespace Chickxel.App;

/// <summary>
/// VFX 작업 화면 오른쪽 칸: 효과 설정(이름·길이·반복·픽셀/유닛)과 고른 방출기의 설정 묶음 상자
/// (방출 · 수명과 공간 · 모양 · 속도 · 힘 · 회전과 크기 · 색 · 그림 · 꼬리 · 하위 방출 — 리본 방출기는 리본 · 색만). 칸은 방출기를 고르거나 실행 취소할 때 새로 만들고,
/// 고칠 때마다 <see cref="VfxWorkspace.Edit"/>로 모델을 바로 고친다(칸 이름표 = 실행 취소 합치기 열쇠).
/// </summary>
internal sealed class VfxSettingsPanel : StackPanel
{
    private const string LabelGroup = "vfxLabel";
    /// <summary>이름 칸 글의 최대 폭(넘으면 줄 바꿈).</summary>
    private const double LabelMaxWidth = 150;
    /// <summary>1px당 방출 수 칸의 최댓값(<see cref="VfxJson"/>이 맞추는 범위와 같게).</summary>
    private const double VfxRateOverDistanceMax = 10;
    private readonly VfxWorkspace _w;
    private TextBox? _name;
    private bool _showingName;
    /// <summary>접은 묶음 상자 제목(방출기를 바꿔도 접힘을 지킴).</summary>
    private static readonly HashSet<string> Folded = [];

    public VfxSettingsPanel(VfxWorkspace workspace)
    {
        _w = workspace;
        Spacing = 2;
        Margin = new Thickness(6, 4, 8, 8);
        Grid.SetIsSharedSizeScope(this, true);
    }

    private VfxEffect Fx => _w.Current;

    /// <summary>이름 칸에 이름을 넣는다(고침으로 보지 않음 — 받은 VFX의 사본 이름 등).</summary>
    public void ShowName(string name)
    {
        if (_name is null || _name.Text == name) return;
        _showingName = true;
        _name.Text = name;
        _showingName = false;
    }

    /// <summary>칸을 지금 효과·고른 방출기로 새로 만든다.</summary>
    public void Rebuild()
    {
        Children.Clear();
        Children.Add(EffectGroup());
        if (_w.SelectedEmitter is not { } e)
        {
            Children.Add(new TextBlock { Text = UiStrings.Vfx_NoEmitter, Foreground = AppTheme.DimTextBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(6) });
            return;
        }
        string id = "e" + Fx.Emitters.IndexOf(e) + ".";
        Children.Add(Fold(UiStrings.Vfx_GroupEmitter, EmitterGroup(e, id)));
        if (e.Kind == VfxEmitterKind.Ribbon)
        {
            // 리본은 효과 자리가 지나온 길만 그린다 — 파티클 설정(방출·속도·힘·그림·하위 방출)은 쓰지 않음
            Children.Add(Fold(UiStrings.Vfx_GroupRibbon, RibbonGroup(e, id)));
            Children.Add(Fold(UiStrings.Vfx_GroupColor, ColorGroup(e, id)));
            return;
        }
        Children.Add(Fold(UiStrings.Vfx_GroupEmission, EmissionGroup(e, id)));
        Children.Add(Fold(UiStrings.Vfx_GroupLifetime, LifetimeGroup(e, id)));
        Children.Add(Fold(UiStrings.Vfx_GroupShape, ShapeGroup(e, id)));
        Children.Add(Fold(UiStrings.Vfx_GroupVelocity, VelocityGroup(e, id)));
        Children.Add(Fold(UiStrings.Vfx_GroupForces, ForcesGroup(e, id)));
        Children.Add(Fold(UiStrings.Vfx_GroupRotationSize, RotationSizeGroup(e, id)));
        Children.Add(Fold(UiStrings.Vfx_GroupColor, ColorGroup(e, id)));
        Children.Add(Fold(UiStrings.Vfx_GroupTexture, TextureGroup(e, id)));
        Children.Add(Fold(UiStrings.Vfx_GroupTrail, TrailGroup(e, id)));
        Children.Add(Fold(UiStrings.Vfx_GroupSub, SubGroup(e, id)));
    }

    // ───────────── 도우미 ─────────────

    /// <summary>접을 수 있는 묶음 상자(접힘은 제목으로 기억).</summary>
    private static GroupBox Fold(string title, Control content)
    {
        var group = Ui.Foldable(Ui.Group(title, content));
        if (((StackPanel)group.Child!).Children[1] is FoldBody body)
        {
            if (Folded.Contains(title)) body.SetOpen(false, animate: false);
            body.OpennessChanged += () =>
            {
                if (body.IsOpen) Folded.Remove(title);
                else Folded.Add(title);
            };
        }
        return group;
    }

    /// <summary>"이름 | 내용" 줄들(이름 칸 폭은 모든 상자에 걸쳐 맞춤).</summary>
    private static Grid Rows(params (string Label, Control Content)[] rows)
    {
        var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto) { SharedSizeGroup = LabelGroup }, new ColumnDefinition(GridLength.Star) } };
        foreach (var (label, content) in rows) AddRow(grid, label, content);
        return grid;
    }

    private static void AddRow(Grid grid, string label, Control content)
    {
        int row = grid.RowDefinitions.Count;
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        // 이름 글은 긴 번역이면 줄을 바꿔 이름 칸이 패널을 밀어내지 않게
        var l = Ui.Label(label);
        l.Margin = new Thickness(0, 0, 8, 0);
        l.TextWrapping = TextWrapping.Wrap;
        l.MaxWidth = LabelMaxWidth;
        var cell = VfxFields.WithUnit(content);
        Grid.SetRow(l, row);
        Grid.SetRow(cell, row);
        Grid.SetColumn(cell, 1);
        cell.HorizontalAlignment = HorizontalAlignment.Left;
        grid.Children.Add(l);
        grid.Children.Add(cell);
    }

    /// <summary>한 줄을 보이고 숨긴다(이름 글과 내용 함께 — 내용이 단위 글과 묶였으면 그 묶음의 줄).</summary>
    private static void ShowRow(Grid grid, Control content, bool visible)
    {
        var cell = content;
        while (cell.Parent is Control parent && parent != grid) cell = parent;
        int row = Grid.GetRow(cell);
        foreach (var c in grid.Children)
            if (Grid.GetRow(c) == row) c.IsVisible = visible;
    }

    private NumericUpDown Num(string key, double min, double max, double value, int decimals, decimal increment, Action<double> set, string? unit = null, int width = 64,
        VfxRefresh refresh = VfxRefresh.None)
        => VfxFields.Num(min, max, value, decimals, increment, v => _w.Edit(key, () => set(v), refresh), width, unit);

    private VfxRangeField Range(string key, double min, double max, VfxRange value, int decimals, decimal increment, Action<VfxRange> set, string? unit = null)
    {
        var f = new VfxRangeField(min, max, value, decimals, increment, unit);
        f.Changed += r => _w.Edit(key, () => set(r));
        return f;
    }

    private CheckBox Check(string text, bool value, Action<bool> set, VfxRefresh refresh = VfxRefresh.None)
    {
        var c = Wrap(Ui.Check(text, value));
        c.IsCheckedChanged += (_, _) => _w.Edit(null, () => set(c.IsChecked == true), refresh);
        return c;
    }

    /// <summary>체크 상자 글을 줄 바꿈 글로(패널 폭 안에서 줄을 바꾸고 줄 높이가 늘어남 — 긴 번역이 잘리지 않게).</summary>
    private static CheckBox Wrap(CheckBox c)
    {
        if (c.Content is string text) c.Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
        return c;
    }

    /// <summary>
    /// 한 줄에 둘: <paramref name="grow"/>가 남은 폭을 받아(줄 바꿈 글이 그 안에서 줄을 바꿈) 왼쪽(<paramref name="growFirst"/>) 또는 오른쪽에 놓인다.
    /// 가로 StackPanel(<see cref="Ui.Row"/>)은 폭을 무한으로 재어 글이 줄을 바꾸지 못하고 패널 밖으로 잘린다.
    /// </summary>
    private static Grid Line(Control fixedPart, Control grow, bool growFirst)
    {
        var grid = new Grid { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
        grid.ColumnDefinitions.Add(new ColumnDefinition(growFirst ? GridLength.Star : GridLength.Auto));
        grid.ColumnDefinitions.Add(new ColumnDefinition(growFirst ? GridLength.Auto : GridLength.Star));
        fixedPart.VerticalAlignment = grow.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(fixedPart, growFirst ? 1 : 0);
        Grid.SetColumn(grow, growFirst ? 0 : 1);
        grid.Children.Add(fixedPart);
        grid.Children.Add(grow);
        return grid;
    }

    private ComboBox Combo(int width, int selected, string[] items, Action<int> set, VfxRefresh refresh = VfxRefresh.None)
    {
        var c = VfxFields.Fit(Ui.Combo(width, items));
        c.SelectedIndex = selected;
        c.SelectionChanged += (_, _) =>
        {
            if (c.SelectedIndex >= 0) _w.Edit(null, () => set(c.SelectedIndex), refresh);
        };
        return c;
    }

    /// <summary>내용 오른쪽에 정보 단추(내용이 체크 상자면 그 글이 남은 폭에서 줄을 바꿈).</summary>
    private static Control WithInfo(Control c, string info) => Line(Ui.InfoBadge(info), VfxFields.WithUnit(c), growFirst: true);

    /// <summary>
    /// 한 줄에 늘어놓되 남은 폭에 다 들어가지 않으면 다음 줄로 내린다(긴 번역의 체크 상자가 단어 중간에서 끊기지 않게 — 내려간 줄에서는 패널 폭 안에서 줄을 바꿈).
    /// </summary>
    private static WrapPanel Flow(params Control[] items)
    {
        var panel = new WrapPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var c in items)
        {
            c.VerticalAlignment = VerticalAlignment.Center;
            panel.Children.Add(c);
        }
        return panel;
    }

    /// <summary>줄 안의 이름 글(남은 폭에서 줄 바꿈).</summary>
    private static TextBlock WrapLabel(string text)
    {
        var l = Ui.Label(text);
        l.TextWrapping = TextWrapping.Wrap;
        return l;
    }

    // ───────────── 효과 ─────────────

    private Control EffectGroup()
    {
        _name = new TextBox { Width = 200, Margin = new Thickness(3), Text = Fx.Name, MaxLength = 64 };
        _name.TextChanged += (_, _) =>
        {
            if (_showingName) return;
            string name = _name.Text?.Trim() ?? "";
            if (name.Length == 0 || name == Fx.Name) return;
            _w.Edit("name", () => Fx.Name = name, VfxRefresh.Name);
        };
        var duration = Num("duration", 0.05, 60, Fx.Duration, 2, 0.1m, v => Fx.Duration = v, UiStrings.Vfx_UnitSeconds).Tip(UiStrings.Vfx_DurationTip);
        var loop = Check(UiStrings.Vfx_Loop, Fx.Loop, v => Fx.Loop = v).Tip(UiStrings.Vfx_LoopTip);
        var ppu = Num("ppu", 1, 1024, Fx.PixelsPerUnit, 0, 1, v => Fx.PixelsPerUnit = (int)v).Presets(8, 16, 24, 32, 48, 64, 100, 128).Tip(UiStrings.Vfx_PpuTip);
        return Ui.Group(UiStrings.Vfx_GroupEffect, Rows(
            (UiStrings.Vfx_Name, _name),
            (UiStrings.Vfx_Duration, Flow(VfxFields.WithUnit(duration), loop)),
            (UiStrings.Vfx_Ppu, WithInfo(ppu, UiStrings.Vfx_PpuInfo))));
    }

    // ───────────── 방출기 ─────────────

    private Control EmitterGroup(VfxEmitter e, string id)
    {
        var name = new TextBox { Width = 140, Margin = new Thickness(3), Text = e.Name, MaxLength = 40 };
        void Commit()
        {
            string n = name.Text?.Trim() ?? "";
            if (n.Length > 0 && n != e.Name) _w.SetEmitterName(e, n);
            else name.Text = e.Name;
        }
        name.LostFocus += (_, _) => Commit();
        name.KeyDown += (_, k) =>
        {
            if (k.Key != Key.Enter) return;
            Commit();
            k.Handled = true;
        };
        var enabled = Check(UiStrings.Vfx_Enabled, e.Enabled, v => e.Enabled = v, VfxRefresh.Emitters).Tip(UiStrings.Vfx_EmitterEnabledTip);
        var kind = VfxFields.Fit(Ui.Combo(100, UiStrings.Vfx_KindParticles, UiStrings.Vfx_KindRibbon)).Tip(UiStrings.Vfx_KindTip);
        kind.SelectedIndex = (int)e.Kind;
        kind.SelectionChanged += (_, _) =>
        {
            if (kind.SelectedIndex < 0 || (VfxEmitterKind)kind.SelectedIndex == e.Kind) return;
            _w.Edit(null, () => e.Kind = (VfxEmitterKind)kind.SelectedIndex, VfxRefresh.Emitters);
            // 보일 묶음 상자가 달라짐 — 칸을 다시 만드는 일은 고르기가 끝난 뒤에(한 번만 미룸)
            Dispatcher.UIThread.Post(Rebuild, DispatcherPriority.Background);
        };
        var order = Num(id + "order", -100, 100, e.Order, 0, 1, v => e.Order = (int)v).Tip(UiStrings.Vfx_OrderTip);
        var blend = Combo(110, (int)e.Blend, [UiStrings.Vfx_BlendAlpha, UiStrings.Vfx_BlendAdditive], i => e.Blend = (VfxBlend)i).Tip(UiStrings.Vfx_BlendTip);
        var rows = new List<(string, Control)>
        {
            (UiStrings.Vfx_Name, Flow(name, enabled)),
            (UiStrings.Vfx_Kind, WithInfo(kind, UiStrings.Vfx_KindInfo)),
            (UiStrings.Vfx_Blend, blend),
            (UiStrings.Vfx_Order, order),
        };
        if (Fx.IsSubEmitterTarget(e))
            rows.Add(("", new TextBlock { Text = UiStrings.Vfx_SubTargetNote, TextWrapping = TextWrapping.Wrap, MaxWidth = 280, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize }));
        return Rows([.. rows]);
    }

    /// <summary>리본 방출기: 때(기다림) · 길이 · 굵기 · 자리 옮김 · 월드에 남기.</summary>
    private Control RibbonGroup(VfxEmitter e, string id)
    {
        var delay = Num(id + "delay", 0, 60, e.Delay, 2, 0.1m, v => e.Delay = v, UiStrings.Vfx_UnitSeconds).Tip(UiStrings.Vfx_DelayTip);
        var life = Num(id + "trailLife", 0.01, 5, e.TrailLifetime, 2, 0.05m, v => e.TrailLifetime = v, UiStrings.Vfx_UnitSeconds).Tip(UiStrings.Vfx_RibbonLengthTip);
        var width = Num(id + "trailWidth", 0.5, 256, e.TrailWidth, 1, 0.5m, v => e.TrailWidth = v, "px").Tip(UiStrings.Vfx_RibbonWidthTip);
        var ox = Num(id + "ox", -4096, 4096, e.Shape.OffsetX, 1, 1, v => e.Shape.OffsetX = v, null, 58);
        var oy = Num(id + "oy", -4096, 4096, e.Shape.OffsetY, 1, 1, v => e.Shape.OffsetY = v, null, 58);
        var offset = Ui.Row(Ui.Label("x"), ox, Ui.Label("y"), oy).Tip(UiStrings.Vfx_RibbonOffsetTip);
        var world = Check(UiStrings.Vfx_WorldSpace, e.WorldSpace, v => e.WorldSpace = v);
        var note = new TextBlock { Text = UiStrings.Vfx_RibbonNote, TextWrapping = TextWrapping.Wrap, MaxWidth = 280, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize };
        return Rows(
            (UiStrings.Vfx_Delay, delay),
            (UiStrings.Vfx_RibbonLength, life),
            (UiStrings.Vfx_RibbonWidth, width),
            (UiStrings.Vfx_Offset, offset),
            ("", WithInfo(world, UiStrings.Vfx_RibbonWorldInfo)),
            ("", note));
    }

    private Control EmissionGroup(VfxEmitter e, string id)
    {
        var rate = Num(id + "rate", 0, 1000, e.Rate, 1, 1, v => e.Rate = v, UiStrings.Vfx_UnitPerSecond).Presets(0, 5, 10, 20, 50, 100, 200).Tip(UiStrings.Vfx_RateTip);
        var distance = Num(id + "rateDist", 0, VfxRateOverDistanceMax, e.RateOverDistance, 2, 0.05m, v => e.RateOverDistance = v, UiStrings.Vfx_UnitPerPixel)
            .Presets(0, 0.1m, 0.25m, 0.5m, 1, 2).Tip(UiStrings.Vfx_RateOverDistanceTip);
        var max = Num(id + "max", 1, VfxEmitter.MaxParticlesLimit, e.MaxParticles, 0, 10, v => e.MaxParticles = (int)v).Presets(50, 100, 200, 500, 1000).Tip(UiStrings.Vfx_MaxTip);
        var delay = Num(id + "delay", 0, 60, e.Delay, 2, 0.1m, v => e.Delay = v, UiStrings.Vfx_UnitSeconds).Tip(UiStrings.Vfx_DelayTip);
        return Rows(
            (UiStrings.Vfx_Rate, rate),
            (UiStrings.Vfx_RateOverDistance, WithInfo(distance, UiStrings.Vfx_RateOverDistanceInfo)),
            (UiStrings.Vfx_Bursts, BurstList(e, id)),
            (UiStrings.Vfx_Max, max),
            (UiStrings.Vfx_Delay, delay));
    }

    /// <summary>순간 방출 목록: 줄마다 [시각 s] [개수] 빼기, 아래 더하기(최대 16).</summary>
    private Control BurstList(VfxEmitter e, string id)
    {
        var stack = new StackPanel { Spacing = 0 };
        void Fill()
        {
            stack.Children.Clear();
            for (int i = 0; i < e.Bursts.Count; i++)
            {
                int index = i;
                var b = e.Bursts[i];
                var time = Num(id + "burstT" + i, 0, 60, b.Time, 2, 0.05m, v => e.Bursts[index] = e.Bursts[index] with { Time = v }, UiStrings.Vfx_UnitSeconds, 64).Tip(UiStrings.Vfx_BurstTimeTip);
                var count = Num(id + "burstN" + i, 1, VfxEmitter.MaxParticlesLimit, b.Count, 0, 1, v => e.Bursts[index] = e.Bursts[index] with { Count = (int)v }, null, 60).Tip(UiStrings.Vfx_BurstCountTip);
                var remove = Ui.IconButton(VectorIcon.Trash, UiStrings.Vfx_BurstRemoveTip, (_, _) =>
                {
                    _w.Edit(null, () => e.Bursts.RemoveAt(index));
                    Fill();
                });
                stack.Children.Add(Ui.Row(VfxFields.WithUnit(time), count, remove));
            }
            var add = Ui.ActionButton(VectorIcon.Plus, UiStrings.Vfx_BurstAdd, (_, _) =>
            {
                double t = e.Bursts.Count == 0 ? 0 : Math.Min(60, e.Bursts[^1].Time + 0.25);
                _w.Edit(null, () => e.Bursts.Add(new VfxBurst(t, 10)));
                Fill();
            }).Tip(UiStrings.Vfx_BurstAddTip);
            add.IsEnabled = e.Bursts.Count < 16;
            add.HorizontalAlignment = HorizontalAlignment.Left;
            stack.Children.Add(add);
        }
        Fill();
        return stack;
    }

    private Control LifetimeGroup(VfxEmitter e, string id)
    {
        var life = Range(id + "life", 0.01, 60, e.Lifetime, 2, 0.1m, r => e.Lifetime = r, UiStrings.Vfx_UnitSeconds).Tip(UiStrings.Vfx_LifetimeTip);
        var world = Check(UiStrings.Vfx_WorldSpace, e.WorldSpace, v => e.WorldSpace = v);
        return Rows(
            (UiStrings.Vfx_Lifetime, life),
            ("", WithInfo(world, UiStrings.Vfx_WorldSpaceInfo)));
    }

    private Control ShapeGroup(VfxEmitter e, string id)
    {
        var s = e.Shape;
        var kind = VfxFields.Fit(Ui.Combo(100, UiStrings.Vfx_ShapePoint, UiStrings.Vfx_ShapeCircle, UiStrings.Vfx_ShapeRing, UiStrings.Vfx_ShapeBox, UiStrings.Vfx_ShapeLine));
        kind.SelectedIndex = (int)s.Kind;
        var radius = Num(id + "radius", 0, 4096, s.Radius, 1, 1, v => s.Radius = v, "px");
        var thickness = Num(id + "thick", 0, 100, s.Thickness * 100, 0, 5, v => s.Thickness = v / 100, "%").Tip(UiStrings.Vfx_ThicknessTip);
        var arc = Num(id + "arc", 1, 360, s.Arc, 0, 15, v => s.Arc = v, "°").Presets(45, 90, 180, 270, 360).Tip(UiStrings.Vfx_ArcTip);
        var size = new SizeField(0, 4096, (int)Math.Round(s.Width), (int)Math.Round(s.Height), linked: false);
        bool syncing = false;
        size.Changed += (_, _) =>
        {
            if (syncing) return;
            _w.Edit(id + "size", () =>
            {
                s.Width = size.Size.Width;
                s.Height = size.Size.Height;
            });
        };
        var length = Num(id + "length", 0, 4096, s.Width, 0, 1, v => s.Width = v, "px");
        var angle = Num(id + "angle", -360, 360, s.Angle, 0, 15, v => s.Angle = v, "°").Tip(UiStrings.Vfx_ShapeAngleTip);
        var ox = Num(id + "ox", -4096, 4096, s.OffsetX, 1, 1, v => s.OffsetX = v, null, 58);
        var oy = Num(id + "oy", -4096, 4096, s.OffsetY, 1, 1, v => s.OffsetY = v, null, 58);
        var offset = Ui.Row(Ui.Label("x"), ox, Ui.Label("y"), oy).Tip(UiStrings.Vfx_OffsetTip);
        var grid = Rows(
            (UiStrings.Vfx_ShapeKind, kind),
            (UiStrings.Vfx_Radius, radius),
            (UiStrings.Vfx_Thickness, thickness),
            (UiStrings.Vfx_Arc, arc),
            (UiStrings.Vfx_BoxSize, size),
            (UiStrings.Vfx_LineLength, length),
            (UiStrings.Vfx_ShapeAngle, angle),
            (UiStrings.Vfx_Offset, offset));
        void Show()
        {
            var k = (VfxShapeKind)Math.Max(0, kind.SelectedIndex);
            ShowRow(grid, radius, k is VfxShapeKind.Circle or VfxShapeKind.Ring);
            ShowRow(grid, thickness, k == VfxShapeKind.Ring);
            ShowRow(grid, arc, k is VfxShapeKind.Circle or VfxShapeKind.Ring);
            ShowRow(grid, size, k == VfxShapeKind.Box);
            ShowRow(grid, length, k == VfxShapeKind.Line);
            ShowRow(grid, angle, k != VfxShapeKind.Point);
        }
        kind.SelectionChanged += (_, _) =>
        {
            if (kind.SelectedIndex < 0) return;
            _w.Edit(null, () => s.Kind = (VfxShapeKind)kind.SelectedIndex);
            // 상자·선 칸은 같은 가로 값을 쓴다
            VfxFields.SetQuiet(length, s.Width);
            syncing = true;
            size.Size = new PixelSize((int)Math.Round(s.Width), (int)Math.Round(s.Height));
            syncing = false;
            Show();
        };
        Show();
        return grid;
    }

    private Control VelocityGroup(VfxEmitter e, string id)
    {
        var dial = new VfxDirectionDial { Direction = e.Direction, Spread = e.Spread }.Tip(UiStrings.Vfx_DialTip);
        NumericUpDown direction = null!;
        direction = Num(id + "dir", -360, 360, e.Direction, 0, 15, v =>
        {
            e.Direction = v;
            dial.Direction = v;
        }, "°").Presets(0, 45, 90, 135, 180, 270);
        dial.Changed += v =>
        {
            _w.Edit(id + "dir", () => e.Direction = v);
            VfxFields.SetQuiet(direction, v);
        };
        var spread = Num(id + "spread", 0, 180, e.Spread, 0, 5, v =>
        {
            e.Spread = v;
            dial.Spread = v;
        }, "°").Presets(0, 5, 15, 30, 45, 90, 180).Tip(UiStrings.Vfx_SpreadTip);
        var speed = Range(id + "speed", -10000, 10000, e.Speed, 1, 5, r => e.Speed = r, UiStrings.Vfx_UnitSpeed).Tip(UiStrings.Vfx_SpeedTip);
        var radial = Range(id + "rspeed", -10000, 10000, e.RadialSpeed, 1, 5, r => e.RadialSpeed = r, UiStrings.Vfx_UnitSpeed).Tip(UiStrings.Vfx_RadialSpeedTip);
        return Rows(
            (UiStrings.Vfx_Direction, Ui.Row(dial, VfxFields.WithUnit(direction))),
            (UiStrings.Vfx_Spread, spread),
            (UiStrings.Vfx_Speed, speed),
            (UiStrings.Vfx_RadialSpeed, radial));
    }

    private Control ForcesGroup(VfxEmitter e, string id)
    {
        var gx = Num(id + "gx", -10000, 10000, e.GravityX, 1, 10, v => e.GravityX = v, null, 64);
        var gy = Num(id + "gy", -10000, 10000, e.GravityY, 1, 10, v => e.GravityY = v, null, 64);
        var gravity = Ui.Row(Ui.Label("x"), gx, Ui.Label("y"), gy).Tip(UiStrings.Vfx_GravityTip);
        var radial = Range(id + "racc", -10000, 10000, e.RadialAccel, 1, 10, r => e.RadialAccel = r, UiStrings.Vfx_UnitAccel).Tip(UiStrings.Vfx_RadialAccelTip);
        var tangential = Range(id + "tacc", -10000, 10000, e.TangentialAccel, 1, 10, r => e.TangentialAccel = r, UiStrings.Vfx_UnitAccel).Tip(UiStrings.Vfx_TangentialAccelTip);
        var drag = Num(id + "drag", 0, 50, e.Drag, 2, 0.1m, v => e.Drag = v).Tip(UiStrings.Vfx_DragTip);
        var noise = Num(id + "noise", 0, 2000, e.NoiseStrength, 1, 5, v => e.NoiseStrength = v, UiStrings.Vfx_UnitSpeed).Tip(UiStrings.Vfx_NoiseTip);
        var frequency = Num(id + "noiseF", 0.01, 20, e.NoiseFrequency, 2, 0.1m, v => e.NoiseFrequency = v).Tip(UiStrings.Vfx_NoiseFrequencyTip);
        return Rows(
            (UiStrings.Vfx_Gravity, WithInfo(gravity, UiStrings.Vfx_GravityInfo)),
            (UiStrings.Vfx_RadialAccel, radial),
            (UiStrings.Vfx_TangentialAccel, tangential),
            (UiStrings.Vfx_Drag, drag),
            (UiStrings.Vfx_Noise, Flow(VfxFields.WithUnit(noise), Ui.Row(Ui.Label(UiStrings.Vfx_NoiseFrequency), frequency))));
    }

    private Control RotationSizeGroup(VfxEmitter e, string id)
    {
        var rotation = Range(id + "rot", -360, 360, e.StartRotation, 0, 15, r => e.StartRotation = r, "°");
        var spin = Range(id + "spin", -3600, 3600, e.AngularVelocity, 0, 15, r => e.AngularVelocity = r, UiStrings.Vfx_UnitDegPerSecond).Tip(UiStrings.Vfx_SpinTip);
        var align = Check(UiStrings.Vfx_Align, e.AlignToVelocity, v =>
        {
            e.AlignToVelocity = v;
        }).Tip(UiStrings.Vfx_AlignTip);
        void AlignChanged() => rotation.IsEnabled = spin.IsEnabled = align.IsChecked != true;
        align.IsCheckedChanged += (_, _) => AlignChanged();
        AlignChanged();
        var size = Range(id + "size", 0, 64, e.StartSize, 2, 0.25m, r => e.StartSize = r, "×").Tip(UiStrings.Vfx_StartSizeTip);

        var curve = new VfxCurveEditor { Curve = e.SizeOverLife, Top = VfxCurveEditor.TopFor(e.SizeOverLife), Width = 230 };
        curve.Changed += c => _w.Edit(id + "sizeCurve", () => e.SizeOverLife = c);
        var top = Ui.Combo(64, "1", "2", "4", "8", "16").Tip(UiStrings.Vfx_CurveTopTip);
        top.SelectedIndex = (int)Math.Log2(curve.Top);
        top.SelectionChanged += (_, _) =>
        {
            if (top.SelectedIndex < 0) return;
            double t = Math.Pow(2, top.SelectedIndex);
            if (e.SizeOverLife.Keys.Any(k => k.V > t))
                _w.Edit(null, () => e.SizeOverLife = new VfxCurve { Keys = e.SizeOverLife.Keys.Select(k => k with { V = Math.Min(k.V, t) }).ToList() });
            curve.Top = t;
            curve.Curve = e.SizeOverLife;
        };
        var presets = Ui.Button(VectorIcon.ChevronDown, UiStrings.Vfx_CurvePresets, iconAfter: true).Tip(UiStrings.Vfx_CurvePresetsTip);
        presets.Click += (_, _) =>
        {
            MenuItem Item(string text, VfxCurve c)
            {
                var item = new MenuItem { Header = text };
                item.Click += (_, _) =>
                {
                    _w.Edit(null, () => e.SizeOverLife = c);
                    curve.Top = Math.Max(curve.Top, VfxCurveEditor.TopFor(c));
                    top.SelectedIndex = (int)Math.Log2(curve.Top);
                    curve.Curve = c;
                };
                return item;
            }
            PopupMenus.Show(presets, new object[]
            {
                Item(UiStrings.Vfx_CurveConstant, VfxCurve.Constant(1)),
                Item(UiStrings.Vfx_CurveShrink, VfxCurve.Line(1, 0)),
                Item(UiStrings.Vfx_CurveGrow, VfxCurve.Line(0, 1)),
                Item(UiStrings.Vfx_CurvePop, new VfxCurve { Keys = [new(0, 0), new(0.15, 1.2), new(0.3, 1), new(1, 0)] }),
                Item(UiStrings.Vfx_CurvePulse, new VfxCurve { Keys = [new(0, 0.5), new(0.25, 1), new(0.5, 0.5), new(0.75, 1), new(1, 0.5)] }),
            }, PlacementMode.BottomEdgeAlignedLeft);
        };
        var curveBox = new StackPanel { Spacing = 2, Children = { curve, Line(Ui.Row(top, presets, Ui.InfoBadge(UiStrings.Vfx_CurveInfo)), WrapLabel(UiStrings.Vfx_CurveTop), growFirst: true) } };
        return Rows(
            (UiStrings.Vfx_StartRotation, rotation),
            (UiStrings.Vfx_Spin, spin),
            ("", align),
            (UiStrings.Vfx_StartSize, size),
            (UiStrings.Vfx_SizeOverLife, curveBox));
    }

    private Control ColorGroup(VfxEmitter e, string id)
    {
        var start = new VfxGradientEditor { Gradient = e.StartColor };
        start.Changed += g => _w.Edit(id + "startColor", () => e.StartColor = g);
        var life = new VfxGradientEditor { Gradient = e.ColorOverLife };
        life.Changed += g => _w.Edit(id + "lifeColor", () => e.ColorOverLife = g);
        var startTitle = WithInfo(WrapLabel(UiStrings.Vfx_StartColor), UiStrings.Vfx_StartColorInfo);
        var lifeTitle = WithInfo(WrapLabel(UiStrings.Vfx_ColorOverLife), UiStrings.Vfx_ColorOverLifeInfo);
        return new StackPanel { Spacing = 2, Children = { startTitle, start, lifeTitle, life } };
    }

    private Control TextureGroup(VfxEmitter e, string id)
    {
        var picker = new VfxTexturePicker(_w, e);
        var mode = Combo(150, (int)e.FrameMode, [UiStrings.Vfx_FrameOverLifetime, UiStrings.Vfx_FrameFps, UiStrings.Vfx_FrameRandom], i => e.FrameMode = (VfxFrameMode)i)
            .Tip(UiStrings.Vfx_FrameModeTip);
        var rate = Num(id + "fps", 0.1, 120, e.FrameRate, 1, 1, v => e.FrameRate = v, UiStrings.Vfx_UnitFps).Presets(6, 8, 10, 12, 15, 24, 30);

        // 중심점(넣은 그림만 — 기본 그림은 늘 한가운데): 한가운데 켬 = NaN, 끄면 x·y px(왼쪽 위 원점, 아래로 +)
        bool showing = false;
        var centre = Wrap(Ui.Check(UiStrings.Vfx_PivotCentre, true)).Tip(UiStrings.Vfx_PivotCentreTip);
        var px = VfxFields.Num(0, 4096, 0, 1, 1, v => SetPivot(v, null), 58);
        var py = VfxFields.Num(0, 4096, 0, 1, 1, v => SetPivot(null, v), 58);
        var pivot = Line(Ui.Row(Ui.Label("x"), px, Ui.Label("y"), py), centre, growFirst: true).Tip(UiStrings.Vfx_PivotTip);
        var actorNote = new TextBlock { Text = UiStrings.Vfx_TextureActorNote, TextWrapping = TextWrapping.Wrap, MaxWidth = 280, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize };
        centre.IsCheckedChanged += (_, _) =>
        {
            if (showing || OwnTexture() is not { } t) return;
            bool on = centre.IsChecked == true;
            px.IsEnabled = py.IsEnabled = !on;
            ReplaceTexture(t, on ? double.NaN : t.FrameWidth / 2.0, on ? double.NaN : t.FrameHeight / 2.0);
        };
        var grid = Rows(
            (UiStrings.Vfx_Texture, picker),
            ("", actorNote),
            (UiStrings.Vfx_Pivot, pivot),
            (UiStrings.Vfx_FrameMode, mode),
            (UiStrings.Vfx_FrameRate, rate));

        VfxTexture? OwnTexture() => Fx.Textures.FirstOrDefault(t => t.Id == e.Texture);
        void SetPivot(double? x, double? y)
        {
            if (showing || OwnTexture() is not { } t) return;
            ReplaceTexture(t, x ?? (double.IsNaN(t.PivotX) ? t.FrameWidth / 2.0 : t.PivotX), y ?? (double.IsNaN(t.PivotY) ? t.FrameHeight / 2.0 : t.PivotY));
        }
        void ReplaceTexture(VfxTexture t, double x, double y)
        {
            // 그림 객체는 넣은 뒤 고치지 않는다(실행 취소 스냅숏이 참조로 지님) — 시트는 함께 쓰는 새 객체로 바꿔 끼움
            _w.Edit("pivot:" + t.Id, () =>
            {
                int i = Fx.Textures.FindIndex(o => o.Id == t.Id);
                if (i >= 0) Fx.Textures[i] = WithPivot(Fx.Textures[i], x, y);
            });
        }
        void Show()
        {
            bool actor = e.Texture == VfxBuiltinTextures.Actor;
            bool frames = !actor && Fx.ResolveTexture(e.Texture).FrameCount > 1;
            var own = actor ? null : OwnTexture();
            ShowRow(grid, actorNote, actor);
            ShowRow(grid, pivot, own is not null);
            ShowRow(grid, mode, frames);
            ShowRow(grid, rate, frames && mode.SelectedIndex == (int)VfxFrameMode.Fps);
            if (own is null) return;
            showing = true;
            bool isCentre = double.IsNaN(own.PivotX) || double.IsNaN(own.PivotY);
            centre.IsChecked = isCentre;
            px.IsEnabled = py.IsEnabled = !isCentre;
            px.Maximum = own.FrameWidth;
            py.Maximum = own.FrameHeight;
            VfxFields.SetQuiet(px, isCentre ? own.FrameWidth / 2.0 : own.PivotX);
            VfxFields.SetQuiet(py, isCentre ? own.FrameHeight / 2.0 : own.PivotY);
            showing = false;
        }
        mode.SelectionChanged += (_, _) => Show();
        picker.Picked += Show;
        Show();
        return grid;
    }

    /// <summary>중심점만 다른 그림(시트는 같은 객체 — 그림은 바뀌지 않음).</summary>
    private static VfxTexture WithPivot(VfxTexture t, double x, double y) => new()
    {
        Id = t.Id, Name = t.Name, FrameWidth = t.FrameWidth, FrameHeight = t.FrameHeight, Columns = t.Columns, Rows = t.Rows, FrameCount = t.FrameCount,
        Sheet = t.Sheet, PivotX = x, PivotY = y,
    };

    private Control TrailGroup(VfxEmitter e, string id)
    {
        var on = Check(UiStrings.Vfx_TrailOn, e.Trail, v => e.Trail = v).Tip(UiStrings.Vfx_TrailTip);
        var life = Num(id + "trailLife", 0.01, 5, e.TrailLifetime, 2, 0.05m, v => e.TrailLifetime = v, UiStrings.Vfx_UnitSeconds).Tip(UiStrings.Vfx_TrailLifetimeTip);
        var width = Num(id + "trailWidth", 0.5, 256, e.TrailWidth, 1, 0.5m, v => e.TrailWidth = v, "px").Tip(UiStrings.Vfx_TrailWidthTip);
        void Enable() => life.IsEnabled = width.IsEnabled = on.IsChecked == true;
        on.IsCheckedChanged += (_, _) => Enable();
        Enable();
        return Rows(
            ("", on),
            (UiStrings.Vfx_TrailLifetime, life),
            (UiStrings.Vfx_TrailWidth, width));
    }

    private Control SubGroup(VfxEmitter e, string id)
    {
        // 대상: 자기 말고, 자기 하위 방출이 없는 방출기(한 단계만). 자기를 대상으로 삼는 방출기가 있으면 이 방출기는 하위 방출을 둘 수 없다.
        var targets = Fx.Emitters.Where(o => o != e && o.SubEmitter.Length == 0).Select(o => o.Name).ToList();
        bool isTarget = Fx.Emitters.Any(o => o != e && o.SubEmitter == e.Name);
        var names = new List<string> { UiStrings.Vfx_SubNone };
        names.AddRange(targets);
        var target = VfxFields.Fit(Ui.Combo(140, [.. names]));
        target.SelectedIndex = Math.Max(0, targets.IndexOf(e.SubEmitter) + 1);
        target.IsEnabled = !isTarget && targets.Count > 0;
        var trigger = Combo(120, (int)e.SubTrigger, [UiStrings.Vfx_SubDeath, UiStrings.Vfx_SubBirth], i => e.SubTrigger = (VfxSubTrigger)i);
        var count = Num(id + "subCount", 1, 500, e.SubCount, 0, 1, v => e.SubCount = (int)v);
        void Enable() => trigger.IsEnabled = count.IsEnabled = target.SelectedIndex > 0;
        target.SelectionChanged += (_, _) =>
        {
            if (target.SelectedIndex < 0) return;
            string name = target.SelectedIndex == 0 ? "" : targets[target.SelectedIndex - 1];
            if (name == e.SubEmitter) return;
            // 대상이 바뀌면 방출기 목록의 '하위' 표시와 설정 칸(대상 방출기 안내)이 달라진다 — 칸을 다시 만드는 일은 고르기가 끝난 뒤에
            _w.Edit(null, () => e.SubEmitter = name, VfxRefresh.Emitters);
            Enable();
        };
        Enable();
        var rows = new List<(string, Control)>
        {
            (UiStrings.Vfx_SubTarget, WithInfo(target, UiStrings.Vfx_SubInfo)),
            (UiStrings.Vfx_SubTrigger, trigger),
            (UiStrings.Vfx_SubCount, count),
        };
        if (isTarget)
            rows.Add(("", new TextBlock { Text = UiStrings.Vfx_SubIsTargetNote, TextWrapping = TextWrapping.Wrap, MaxWidth = 280, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize }));
        return Rows([.. rows]);
    }
}
