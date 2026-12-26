using Chickxel.App.Localization;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Vfx;

namespace Chickxel.App;

/// <summary>VFX 그림 한 장의 견본 칸: 체커 위에 첫 프레임을 가장 가까운 픽셀로 맞춰 그린다(프레임이 여럿이면 오른쪽 아래에 수).</summary>
internal sealed class VfxTextureTile : Control
{
    /// <summary>그림 → 첫 프레임 비트맵(그림 객체는 넣은 뒤 고치지 않아 객체로 묶음).</summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<VfxTexture, WriteableBitmap> Bitmaps = new();
    private readonly VfxTexture _texture;

    public VfxTextureTile(VfxTexture texture)
    {
        _texture = texture;
        ToolTip.SetTip(this, texture.Name.Length > 0 ? texture.Name : texture.Id);
    }

    public bool Selected { get; init; }

    private static WriteableBitmap BitmapOf(VfxTexture t)
    {
        if (!Bitmaps.TryGetValue(t, out var bmp))
        {
            bmp = ImageUtil.ToBitmap(t.Frame(0));
            Bitmaps.AddOrUpdate(t, bmp);
        }
        return bmp;
    }

    public override void Render(DrawingContext g)
    {
        var r = new Rect(Bounds.Size);
        AppTheme.DrawChecker(g, r, 4);
        var bmp = BitmapOf(_texture);
        double scale = Math.Min(r.Width / _texture.FrameWidth, r.Height / _texture.FrameHeight);
        if (scale >= 1) scale = Math.Floor(scale);
        double w = _texture.FrameWidth * scale, h = _texture.FrameHeight * scale;
        using (ImageUtil.Pixelated(g))
            g.DrawImage(bmp, new Rect(0, 0, _texture.FrameWidth, _texture.FrameHeight), new Rect((r.Width - w) / 2, (r.Height - h) / 2, w, h));
        if (_texture.FrameCount > 1 && r.Width >= 30)
            AppTheme.DrawText(g, _texture.FrameCount.ToString(System.Globalization.CultureInfo.InvariantCulture), new Avalonia.Point(r.Width - 12, r.Height - 14), AppTheme.TextBrush, AppTheme.SmallFontSize);
        g.DrawRectangle(null, Selected ? AppTheme.Pen(AppTheme.AccentColor, 2) : AppTheme.Pen(AppTheme.BorderColor), r.Deflate(Selected ? 1 : 0.5));
    }
}

/// <summary>대상 그림(잔상 — <see cref="VfxBuiltinTextures.Actor"/>) 견본 칸: 사람 아이콘.</summary>
internal static class VfxActorTile
{
    public static Control Create(double size, bool selected = false)
    {
        var icon = Ui.Icon(VectorIcon.CircleUser, Math.Round(size * 0.6));
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        icon.VerticalAlignment = VerticalAlignment.Center;
        return new Border
        {
            Width = size, Height = size, Background = AppTheme.BackBrush, Child = icon,
            BorderBrush = selected ? AppTheme.AccentBrush : AppTheme.BorderBrush, BorderThickness = new Thickness(selected ? 2 : 1),
        };
    }
}

/// <summary>
/// 방출기 그림 고르기: 지금 그림 견본 단추(누르면 기본 그림·대상 그림(잔상)·이 VFX에 넣은 그림 격자 — 누르면 고름, 넣은 그림 오른쪽 버튼 = 빼기)와
/// 그림 넣기 단추들(그리기 문서의 지금 레이어 / 문서의 모든 프레임을 애니메이션 프레임으로 / PNG 파일). 넣은 그림은 이 방출기에 바로 쓴다.
/// </summary>
internal sealed class VfxTexturePicker : StackPanel
{
    private readonly VfxWorkspace _w;
    private readonly VfxEmitter _e;
    private readonly Button _current;
    private readonly TextBlock _name = new() { Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 150 };

    public VfxTexturePicker(VfxWorkspace workspace, VfxEmitter emitter)
    {
        _w = workspace;
        _e = emitter;
        Spacing = 2;
        _current = new Button { Padding = new Thickness(2), Width = 44, Height = 44, Margin = new Thickness(3) }.Tip(UiStrings.Vfx_TexturePickTip);
        _current.Click += (_, _) => ShowGrid();
        var fromLayer = Ui.Button(VectorIcon.Layers, UiStrings.Vfx_TextureFromLayer, (_, _) => Dispatcher.UIThread.Post(FromLayer)).Tip(UiStrings.Vfx_TextureFromLayerTip);
        var fromFrames = Ui.Button(VectorIcon.Film, UiStrings.Vfx_TextureFromFrames, (_, _) => Dispatcher.UIThread.Post(FromFrames)).Tip(UiStrings.Vfx_TextureFromFramesTip);
        var fromFile = Ui.ActionButton(VectorIcon.Download, UiStrings.Vfx_TextureFromFile, (_, _) => Dispatcher.UIThread.Post(FromFile)).Tip(UiStrings.Vfx_TextureFromFileTip);
        Children.Add(Ui.Row(_current, _name));
        Children.Add(new WrapPanel { Orientation = Orientation.Horizontal, Children = { fromLayer, fromFrames, fromFile }, MaxWidth = 260 });
        Show();
    }

    /// <summary>그림을 바꿈(프레임 칸을 보이고 숨길 때).</summary>
    public event Action? Picked;

    private VfxEffect Fx => _w.Current;

    private void Show()
    {
        if (_e.Texture == VfxBuiltinTextures.Actor)
        {
            _current.Content = VfxActorTile.Create(38);
            _name.Text = UiStrings.Vfx_TextureActor;
            return;
        }
        var t = Fx.ResolveTexture(_e.Texture);
        _current.Content = new VfxTextureTile(t) { Width = 38, Height = 38 };
        _name.Text = (t.Name.Length > 0 ? t.Name : t.Id) + (t.FrameCount > 1 ? " · " + UiStrings.FormatVfx_FrameCount(count: t.FrameCount) : "");
    }

    private void Pick(string id)
    {
        if (id == _e.Texture) return;
        _w.Edit(null, () => _e.Texture = id);
        Show();
        _w.RefreshEmitterRows();
        Picked?.Invoke();
    }

    /// <summary>그림 격자 팝업: 기본 그림 다음에 넣은 그림.</summary>
    private void ShowGrid()
    {
        var panel = new StackPanel { Spacing = 4 };
        Flyout flyout = null!;
        WrapPanel Tiles(IEnumerable<VfxTexture> textures, bool own)
        {
            var wrap = new WrapPanel { Orientation = Orientation.Horizontal, MaxWidth = 8 * 46 };
            foreach (var t in textures)
            {
                var tile = new VfxTextureTile(t) { Width = 40, Height = 40, Margin = new Thickness(3), Selected = t.Id == _e.Texture, Cursor = new Cursor(StandardCursorType.Hand) };
                tile.PointerPressed += (_, e) =>
                {
                    var p = e.GetCurrentPoint(tile).Properties;
                    if (p.IsLeftButtonPressed)
                    {
                        flyout.Hide();
                        Pick(t.Id);
                    }
                    else if (p.IsRightButtonPressed && own)
                    {
                        flyout.Hide();
                        PopupMenus.Show(_current, new object[] { AssetMenu.Item(VectorIcon.Trash, UiStrings.Vfx_TextureRemove, () => Remove(t)) }, PlacementMode.BottomEdgeAlignedLeft);
                    }
                    e.Handled = true;
                };
                wrap.Children.Add(tile);
            }
            return wrap;
        }
        panel.Children.Add(Ui.Label(UiStrings.Vfx_TexturesBuiltin, bold: true));
        panel.Children.Add(Tiles(VfxBuiltinTextures.All, own: false));
        // 대상 그림(잔상): 효과가 붙은 대상의 지금 그림을 파티클이 태어날 때 떠서 씀
        var actor = VfxActorTile.Create(40, _e.Texture == VfxBuiltinTextures.Actor);
        actor.Margin = new Thickness(3);
        actor.Cursor = new Cursor(StandardCursorType.Hand);
        actor.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(actor).Properties.IsLeftButtonPressed) return;
            flyout.Hide();
            Pick(VfxBuiltinTextures.Actor);
            e.Handled = true;
        };
        var actorText = new TextBlock { Text = UiStrings.Vfx_TextureActorTip, TextWrapping = TextWrapping.Wrap, MaxWidth = 290, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize, VerticalAlignment = VerticalAlignment.Center };
        panel.Children.Add(Ui.Label(UiStrings.Vfx_TextureActor, bold: true));
        panel.Children.Add(Ui.Row(actor, actorText));
        panel.Children.Add(Ui.Label(UiStrings.Vfx_TexturesOwn, bold: true));
        if (Fx.Textures.Count > 0) panel.Children.Add(Tiles(Fx.Textures, own: true));
        else panel.Children.Add(new TextBlock { Text = UiStrings.Vfx_TexturesOwnEmpty, Foreground = AppTheme.DimTextBrush, TextWrapping = TextWrapping.Wrap, MaxWidth = 340 });
        flyout = new Flyout { Content = new Border { Padding = new Thickness(6), Child = panel }, Placement = PlacementMode.BottomEdgeAlignedLeft };
        PopupMenus.Show(_current, flyout);
    }

    /// <summary>넣은 그림을 뺀다(그 그림을 쓰던 방출기는 기본 점으로).</summary>
    private void Remove(VfxTexture t)
    {
        _w.Edit(null, () =>
        {
            Fx.Textures.Remove(t);
            foreach (var e in Fx.Emitters)
                if (e.Texture == t.Id) e.Texture = VfxBuiltinTextures.Dot;
        }, VfxRefresh.Emitters);
        Show();
        Picked?.Invoke();
    }

    /// <summary>그림을 이 VFX에 넣고 이 방출기에 쓴다(실행 취소 한 단계). 크기·수 한도를 넘으면 알리고 넣지 않음.</summary>
    private void Add(VfxTexture texture)
    {
        if (texture.Sheet.Width > VfxJson.MaxTextureSize || texture.Sheet.Height > VfxJson.MaxTextureSize)
        {
            Ui.Warn(_w.DialogOwner, UiStrings.FormatVfx_TextureTooBig(max: VfxJson.MaxTextureSize));
            return;
        }
        if (Fx.Textures.Count >= VfxEffect.MaxTextures)
        {
            Ui.Warn(_w.DialogOwner, UiStrings.FormatVfx_TextureTooMany(max: VfxEffect.MaxTextures));
            return;
        }
        _w.Edit(null, () =>
        {
            Fx.Textures.Add(texture);
            _e.Texture = texture.Id;
        }, VfxRefresh.Emitters);
        Show();
        Picked?.Invoke();
    }

    private static string NewId() => "tex-" + Guid.NewGuid().ToString("N")[..10];

    /// <summary>그리기 문서(없으면 알리고 null).</summary>
    private SpriteProject? Document()
    {
        _w.Context.CommitFloating();
        if (_w.Context.Project is { } p) return p;
        Ui.Info(_w.DialogOwner, UiStrings.Vfx_TextureNoDocument, UiStrings.Vfx_GroupTexture);
        return null;
    }

    /// <summary>그리기 문서의 지금 레이어·지금 프레임 그림(그린 부분만 잘라).</summary>
    private void FromLayer()
    {
        if (Document() is not { } project || _w.Context.CurrentLayerObject is not { } layer) return;
        var image = project.FlattenOwn(layer, Math.Clamp(_w.Context.CurrentFrame, 0, project.Frames.Count - 1));
        var bounds = image.GetOpaqueBounds();
        if (bounds.IsEmpty)
        {
            Ui.Info(_w.DialogOwner, UiStrings.Vfx_TextureEmpty, UiStrings.Vfx_GroupTexture);
            return;
        }
        Add(VfxTexture.FromFrames(NewId(), TextureName(layer.Name), [image.Crop(bounds)]));
    }

    /// <summary>그리기 문서의 모든 프레임(보이는 레이어를 합친 것)을 애니메이션 프레임으로 — 모든 프레임에 같은 자리를 잘라 움직임이 흔들리지 않게.</summary>
    private void FromFrames()
    {
        if (Document() is not { } project) return;
        var frames = Enumerable.Range(0, project.Frames.Count).Select(i => project.Flatten(i)).ToList();
        var bounds = Rectangle.Empty;
        foreach (var f in frames)
        {
            var b = f.GetOpaqueBounds();
            if (!b.IsEmpty) bounds = bounds.IsEmpty ? b : Rectangle.Union(bounds, b);
        }
        if (bounds.IsEmpty)
        {
            Ui.Info(_w.DialogOwner, UiStrings.Vfx_TextureEmpty, UiStrings.Vfx_GroupTexture);
            return;
        }
        Add(VfxTexture.FromFrames(NewId(), TextureName(Path.GetFileNameWithoutExtension(project.DisplayName)), frames.Select(f => f.Crop(bounds)).ToList()));
    }

    /// <summary>PNG 파일 한 장.</summary>
    private void FromFile()
    {
        string? path = Ui.OpenFile(_w.DialogOwner, UiStrings.Vfx_TextureFromFile, null, new FileFilter("PNG", "*.png"));
        if (path is null) return;
        PixelImage image;
        try { image = PngIO.Load(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or NotSupportedException)
        {
            Ui.Error(_w.DialogOwner, UiStrings.FormatVfx_TextureLoadError(reason: ex.Message));
            return;
        }
        Add(VfxTexture.FromFrames(NewId(), TextureName(Path.GetFileNameWithoutExtension(path)), [image]));
    }

    private static string TextureName(string name)
    {
        name = name.Trim();
        return name.Length == 0 ? "texture" : name.Length > 40 ? name[..40] : name;
    }
}
