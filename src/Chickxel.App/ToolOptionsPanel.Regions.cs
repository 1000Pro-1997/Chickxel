using Chickxel.App.Localization;
using Chickxel.Core.Model;

namespace Chickxel.App;

public sealed partial class ToolOptionsPanel
{
    private RegionOptions _region = null!;

    /// <summary>
    /// 도구 설정 "영역" 묶음(영역 도구): 빈 곳을 끌 때 만들 종류(상자·점), 고른 영역의 이름과 지금 프레임의 모양,
    /// 지금 프레임의 키 넣기·빼기·이 프레임부터 없음, 영역 삭제, 영역 창 열기. 이름·색·사용자 데이터·숫자는 영역 창에서 고친다.
    /// </summary>
    private sealed class RegionOptions
    {
        private readonly EditorContext _ctx;
        private readonly TabStrip _kind;
        private readonly TextBlock _target;
        private readonly Button _addKey, _removeKey, _emptyKey, _delete;
        private bool _updating;

        /// <summary>영역 묶음 상자(영역 도구일 때만 보임).</summary>
        public GroupBox Box { get; }

        public RegionOptions(EditorContext ctx, Visual owner)
        {
            _ctx = ctx;
            _kind = new TabStrip(TabStripKind.Segmented, UiStrings.Region_KindBox, UiStrings.Region_KindPoint) { Focusable = false, IsTabStop = false, Margin = new Thickness(3, 0) };
            _kind.SetTip(0, UiStrings.Region_NewBoxTip).SetTip(1, UiStrings.Region_NewPointTip);
            _kind.SelectionChanged += (_, _) =>
            {
                if (!_updating && _kind.SelectedIndex >= 0) _ctx.NewRegionKind = (RegionKind)_kind.SelectedIndex;
            };
            _target = Dim("");
            _target.TextWrapping = TextWrapping.Wrap;
            _addKey = Ui.Button(VectorIcon.Diamond, UiStrings.Region_AddKey, (_, _) => _ctx.AddRegionKeyHere()).Tip(UiStrings.Region_AddKeyTip);
            _removeKey = Ui.Button(UiStrings.Region_RemoveKey, (_, _) => _ctx.RemoveRegionKeyHere()).Tip(UiStrings.Region_RemoveKeyTip);
            _emptyKey = Ui.Button(UiStrings.Region_EmptyKey, (_, _) => _ctx.AddRegionEmptyKeyHere()).Tip(UiStrings.Region_EmptyKeyTip);
            _delete = Ui.ActionButton(VectorIcon.Trash, UiStrings.Region_Delete, (_, _) => _ctx.RemoveSelectedRegion()).Tip(UiStrings.Region_DeleteTip);
            var list = Ui.Button(VectorIcon.Menu, UiStrings.Region_OpenList, (_, _) => RegionsWindow.Open(_ctx, owner)).Tip(UiStrings.Region_OpenListTip);
            foreach (var b in new[] { _addKey, _removeKey, _emptyKey, _delete, list }) b.Focusable = false;
            Box = InfoGroup(UiStrings.Region_OptionsTitle, UiStrings.Region_OptionsInfo, Ui.Stack(
                Ui.Row(Ui.Label(UiStrings.Region_NewKind), _kind),
                _target,
                _addKey,
                Ui.Row(_removeKey, _emptyKey),
                Ui.Row(list, _delete)));
            Ui.Foldable(Box);
            ctx.RegionSelectionChanged += (_, _) => Refresh();
            ctx.ProjectChanged += (_, _) => Refresh();
            ctx.ProjectReplaced += (_, _) => Refresh();
            ctx.CurrentChanged += (_, _) => Refresh();
            // 캔버스에서 끄는 동안(미리보기 값)에도 좌표 글이 따라가게
            ctx.ViewChanged += (_, _) => Refresh();
        }

        /// <summary>영역 도구일 때만 보인다(변형·캔버스 크기 모드, 타일맵·3D 레이어 화면, 브러시 만들기(<paramref name="hidden"/>)에서는 그쪽 설정만).</summary>
        public void RefreshVisible(bool hidden)
        {
            Box.IsVisible = !hidden && _ctx.Tool == ToolKind.Region && !_ctx.IsTransforming && !_ctx.IsCanvasResizing && !_ctx.IsTilemapSelected && !_ctx.IsModelSelected;
            Refresh();
        }

        private void Refresh()
        {
            if (!Box.IsVisible) return;
            Box.IsEnabled = _ctx.HasProject;
            _updating = true;
            _kind.SelectedIndex = (int)_ctx.NewRegionKind;
            _updating = false;
            var region = _ctx.SelectedRegionObject;
            int frame = _ctx.CurrentFrame;
            _addKey.IsEnabled = region is not null && region.KeyAt(frame) is not { Shape: not null };
            _removeKey.IsEnabled = region is not null && region.HasKey(frame);
            _emptyKey.IsEnabled = region?.ShapeAt(frame) is not null;
            _delete.IsEnabled = region is not null;
            string text;
            if (region is null) text = UiStrings.Region_NoneSelected;
            else
            {
                // 끄는 중이면 미리보기 값
                var shape = _ctx.ShownRegionShape(_ctx.SelectedRegion);
                var shown = shape == region.ShapeAt(frame) ? region : region.WithKey(frame, shape);
                text = region.Name + "\n" + _ctx.RegionStatus(shown);
            }
            if (_target.Text != text) _target.Text = text;
        }
    }
}
