using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Chickxel.App.Localization;
using Chickxel.Core.Model;

namespace Chickxel.App;

// 타임라인의 레이어 블렌드 모드·클리핑·마스크: 블렌드·불투명도 창(고르는 동안 캔버스에 바로 보임), 레이어 메뉴 항목, 레이어 줄 이름 앞 표시.
public sealed partial class TimelinePanel
{
    /// <summary>지금 레이어의 블렌드·불투명도 창을 연다.</summary>
    public void EditLayerBlending() => EditLayerBlending(_ctx.CurrentLayer);

    /// <summary>
    /// 레이어 블렌드·불투명도 창(고르는 동안 캔버스에 바로 보이고, 확인 = 실행취소 한 단계, 취소 = 되돌림).
    /// </summary>
    private void EditLayerBlending(int index)
    {
        if (P is not { } p || index < 0 || index >= p.Layers.Count) return;
        _ctx.Structural(() =>
        {
            var layer = p.Layers[index];
            var original = LayerBlending.Of(layer);
            var dialog = new LayerBlendDialog(original, shown =>
            {
                if (p.IndexOf(layer) is >= 0 and var at) p.PreviewLayerBlending(at, shown);
            });
            bool ok = dialog.ShowDialog(this) == DialogResult.OK;
            if (p.IndexOf(layer) is >= 0 and var now) p.EndLayerBlendingPreview(now, original, ok);
        });
    }

    /// <summary>지금 레이어의 "아래 레이어에 클리핑"을 켜고 끈다(실행취소 한 단계).</summary>
    public void ToggleClipToBelow() => ToggleClipToBelow(_ctx.CurrentLayer);

    private void ToggleClipToBelow(int index)
    {
        if (P is not { } p || index < 0 || index >= p.Layers.Count) return;
        var layer = p.Layers[index];
        _ctx.Structural(() => p.SetLayerBlending(index, clip: !layer.ClipToBelow));
        if (layer.ClipToBelow && p.ClipBaseOf(layer) is null) Say(UiStrings.Blend_ClipNoBase);
    }

    /// <summary>지금 레이어를 마스크 레이어로 쓰거나 보통 레이어로 되돌린다(실행취소 한 단계).</summary>
    public void ToggleMaskLayer() => ToggleMaskLayer(_ctx.CurrentLayer);

    private void ToggleMaskLayer(int index)
    {
        if (P is not { } p || index < 0 || index >= p.Layers.Count) return;
        var layer = p.Layers[index];
        _ctx.Structural(() => p.SetLayerBlending(index, mask: !layer.IsMask));
    }

    /// <summary>지금 레이어 위에 다 불투명한 마스크 레이어를 더하고 그 레이어를 고른다(실행취소 한 단계 — 지우개로 지운 자리가 가려짐).</summary>
    public void AddMaskLayer() => AddMaskLayer(_ctx.CurrentLayer);

    private void AddMaskLayer(int index)
    {
        if (P is not { } p || index < 0 || index >= p.Layers.Count) return;
        var target = p.Layers[index];
        Layer? added = null;
        try
        {
            _ctx.Structural(() => added = p.AddMaskLayer(index));
        }
        catch (InvalidOperationException ex)
        {
            Ui.Info(this, ex.Message);
            return;
        }
        if (added is null) return;
        _ctx.SetCurrentLayer(p.IndexOf(added));
        Say(string.Format(System.Globalization.CultureInfo.CurrentCulture, UiStrings.Blend_MaskAdded, target.Name));
    }

    /// <summary>레이어 메뉴의 클리핑·마스크 항목: 아래 레이어에 클리핑(체크) · 마스크 레이어로(체크) · 마스크 더하기. 마스크 레이어에서는 클리핑·마스크 더하기를 끈다.</summary>
    private IEnumerable<Control> BlendMenuItems(SpriteProject p, int index)
    {
        var layer = p.Layers[index];
        var clip = Item(UiStrings.Blend_MenuClip, () => ToggleClipToBelow(index), !layer.IsMask);
        clip.ToggleType = MenuItemToggleType.CheckBox;
        clip.IsChecked = layer.ClipToBelow;
        var mask = Item(UiStrings.Blend_MenuMask, () => ToggleMaskLayer(index));
        mask.ToggleType = MenuItemToggleType.CheckBox;
        mask.IsChecked = layer.IsMask;
        return [clip, mask, Item(UiStrings.Blend_MenuAddMask, () => AddMaskLayer(index), !layer.IsMask)];
    }

    private sealed partial class TimelineGrid
    {
        /// <summary>이름 앞 블렌드·클리핑·마스크 표시 하나의 자리 폭.</summary>
        private const int BlendMarkW = 14;

        /// <summary>
        /// 레이어 이름 앞 표시를 그리고 쓴 폭을 돌려준다: 마스크 레이어면 마스크 표시 하나, 아니면 아래 레이어에 클리핑(바탕이 없어 걸리지 않으면 흐리게)과
        /// 블렌드 모드(보통이 아닐 때) 표시. 표시가 없으면 0.
        /// </summary>
        private int DrawBlendMarks(DrawingContext g, SpriteProject p, Layer layer, int x, int y, bool shown)
        {
            var brush = shown ? AppTheme.AccentBrush : AppTheme.DimTextBrush;
            if (layer.IsMask)
            {
                VectorIcons.Draw(g, VectorIcon.Mask, new Rect(x, y, BlendMarkW - 2, CellH), 12, brush, strokeWidth: 2);
                return BlendMarkW;
            }
            int w = 0;
            if (layer.ClipToBelow)
            {
                VectorIcons.Draw(g, VectorIcon.CornerLeftDown, new Rect(x, y, BlendMarkW - 2, CellH), 12,
                    p.ClipBaseOf(layer) is null ? AppTheme.DimTextBrush : brush, strokeWidth: 2.4);
                w += BlendMarkW;
            }
            if (layer.BlendMode != LayerBlendMode.Normal)
            {
                VectorIcons.Draw(g, VectorIcon.Blend, new Rect(x + w, y, BlendMarkW - 2, CellH), 12, brush, strokeWidth: 2);
                w += BlendMarkW;
            }
            return w;
        }
    }
}
