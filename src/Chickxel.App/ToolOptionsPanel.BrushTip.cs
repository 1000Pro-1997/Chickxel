using Chickxel.Core.Edit;

namespace Chickxel.App;

/// <summary>
/// 커스텀 브러시 모양 줄 두 곳(<see cref="BrushTipPicker"/>): 연필 쪽 브러시 묶음(연필·그라데이션 연필·밝게/어둡게·디더링·색 바꾸기 브러시·도형 외곽 —
/// <see cref="EditorContext.PencilTip"/>)과 브러시 도구 도장 묶음(고른 브러시에 그림째 들어감). 모양 칸의 넷째 = 커스텀.
/// </summary>
public sealed partial class ToolOptionsPanel
{
    private BrushTipPicker _brushTipRow = null!, _pencilTipRow = null!;
    /// <summary>커스텀 칸을 눌렀지만 고를 모양이 없어 아직 모양이 없는 동안(줄을 보이고 만들기를 권함) — 브러시 도구·연필 쪽.</summary>
    private bool _customTipPending, _pencilTipPending;

    private void BuildBrushTipRow()
    {
        _brushTipRow = new BrushTipPicker(_ctx, () => Owner, (l, c) => FormRow(l, c), tip =>
        {
            _customTipPending = false;
            EditBrush(p => p with { Tip = tip });
        }, v => EditBrush(p => p with { TipAlpha = v }), ShowStatus);
        AppAssets.Changed += () => Dispatcher.UIThread.Post(() =>
        {
            if (_brushTipRow.IsVisible || _pencilTipRow.IsVisible || _brushTextureImageRow.IsVisible) Refresh();
        });
    }

    /// <summary>연필 쪽 브러시 묶음의 모양 줄(생성자에서 브러시 묶음을 만들 때 한 번).</summary>
    private BrushTipPicker BuildPencilTipRow() => new(_ctx, () => Owner, (l, c) => Ui.Row(Ui.Label(l), c), tip =>
    {
        _pencilTipPending = false;
        _ctx.PencilTip = tip;
    }, v => _ctx.PencilTipAlpha = v, ShowStatus);

    /// <summary>브러시 도구 커스텀 칸: 브러시에 모양이 없으면 첫 모양을 쓰고, 고를 모양이 없으면 줄만 보이고 만들기를 권한다.</summary>
    private void ChooseCustomTip()
    {
        if (_ctx.BrushPreset.Tip is not null) return;
        if (BrushTipPicker.First is { } first) EditBrush(p => p with { Tip = first });
        else
        {
            _customTipPending = true;
            RefreshBrush();
        }
    }

    /// <summary>연필 쪽 커스텀 칸: 모양이 없으면 첫 모양을 쓰고, 없으면 줄만 보인다.</summary>
    private void ChoosePencilTip()
    {
        if (_ctx.PencilTip is not null) return;
        if (BrushTipPicker.First is { } first) _ctx.PencilTip = first;
        else
        {
            _pencilTipPending = true;
            Refresh();
        }
    }

    /// <summary>브러시 도구 모양 줄을 지금 브러시에 맞춘다(<see cref="RefreshBrush"/>의 갱신 중에 부름).</summary>
    private void RefreshBrushTipRow(BrushPreset p)
    {
        if (p.Tip is not null) _customTipPending = false;
        _brushTipRow.IsVisible = p.Tip is not null || _customTipPending;
        if (_brushTipRow.IsVisible) _brushTipRow.Show(p.Tip, p.TipAlpha);
    }

    /// <summary>연필 쪽 모양 줄(<see cref="Refresh"/>의 갱신 중에 부름).</summary>
    private void RefreshPencilTipRow()
    {
        var tip = _ctx.UsesPencilTip ? _ctx.PencilTip : null;
        if (tip is not null) _pencilTipPending = false;
        _pencilTipRow.IsVisible = _ctx.UsesPencilTip && (tip is not null || _pencilTipPending);
        if (_pencilTipRow.IsVisible) _pencilTipRow.Show(tip, _ctx.PencilTipAlpha);
    }
}
