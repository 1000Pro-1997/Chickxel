using Avalonia.Threading;
using Chickxel.Core.Model;
using Chickxel.App.Localization;
using Chickxel.Core.Scripting;

namespace Chickxel.App;

public sealed partial class ToolOptionsPanel
{
    /// <summary>
    /// 타임라인에서 고른 효과(하나만 골랐을 때): 도구 설정 아래 "효과" 제목 줄(접고 폄)과 그 효과 이름의 묶음 상자.
    /// 효과 창과 같은 효과 고유 설정 + 나머지 설정은 효과 창에서. 바꾼 값은 바로 문서에 들어가고, 잠깐 사이에 이어 바꾼 값은 실행취소 한 단계로 묶는다.
    /// </summary>
    private sealed class EffectEditOptions
    {
        /// <summary>독에서 효과 값을 이 시간 안에 이어 바꾸면 실행취소 한 단계로 묶는다(슬라이더·색 고르기 끌기 등).</summary>
        private static readonly TimeSpan EffectEditPause = TimeSpan.FromMilliseconds(700);

        private readonly EditorContext _ctx;
        private readonly StackPanel _effectSection;
        private readonly GroupBox _effectBox;
        private readonly TextBlock _effectTitle;
        private readonly Control _effectInfo;
        /// <summary>스크립트 효과를 그리지 못할 때의 까닭(그 밖엔 비어 있음).</summary>
        private readonly StackPanel _effectStatus = new() { Spacing = 2 };
        private readonly StackPanel _effectSettings = new() { Spacing = 2 };
        private readonly EffectForm _effectForm;
        private Layer? _fxLayer;
        private int _fxIndex = -1;
        /// <summary>설정 칸을 만든(또는 독이 마지막으로 넣은) 효과 값 — 다른 곳(실행취소·효과 창·타임라인)에서 바뀌었는지 볼 때.</summary>
        private LayerEffect? _fxShown;
        /// <summary>독에서 이어 바꾼 값을 실행취소 한 단계로 묶는 중인 문서(<see cref="EffectEditPause"/> 동안 손대지 않거나 패널을 벗어나면 닫음).</summary>
        private SpriteProject? _fxGroup;
        private readonly UiDebouncer _fxGroupTimer;
        /// <summary>보이고 있는 상태 글(같으면 다시 만들지 않음).</summary>
        private string? _fxStatusText;

        /// <summary>"효과" 제목 줄 + 묶음 상자(고른 효과가 있고 변형·캔버스 크기 모드가 아닐 때만 보임).</summary>
        public Control Section => _effectSection;

        /// <param name="owner">글꼴 더하기·캔버스 늘리기 등 창의 주인.</param>
        /// <param name="status">상태 표시줄에 보일 글(캔버스 늘리기 결과).</param>
        /// <param name="openDialog">"효과 창에서 열기": 그 레이어의 효과 창을 그 효과(번호)를 고른 채 열어 달라는 요청.</param>
        public EffectEditOptions(EditorContext ctx, Visual owner, Action<string> status, Action<Layer, int> openDialog)
        {
            _ctx = ctx;
            _fxGroupTimer = new UiDebouncer(EffectEditPause, EndEdit);
            _effectForm = new EffectForm(_effectSettings, owner, stacked: true);
            var openEffect = Ui.Button(VectorIcon.SlidersHorizontal, UiStrings.EffectDock_Open, (_, _) =>
            {
                if (_fxLayer is not { } layer) return;
                EndEdit();
                openDialog(layer, _fxIndex);
            }).Tip(UiStrings.EffectDock_OpenTip);
            openEffect.Focusable = false;
            // 이 효과 결과에 맞춰 캔버스 늘리기(방식을 고르는 작은 창 — 확인하면 바로 늘림)
            var growCanvas = Ui.Button(VectorIcon.Maximize2, UiStrings.EffectCanvas_Menu, (_, _) =>
            {
                if (_fxLayer is not { } layer || _ctx.Project is not { } p) return;
                EndEdit();
                if (EffectCanvasDialog.Run(owner, _ctx, p.IndexOf(layer), _fxIndex) is { } message) status(message);
            }).Tip(UiStrings.EffectCanvas_MenuTip);
            growCanvas.Focusable = false;
            _effectBox = InfoGroup("", "", Ui.Stack(_effectStatus, _effectSettings, Ui.Row(openEffect, growCanvas)));
            var effectHead = (StackPanel)((StackPanel)_effectBox.Child!).Children[0];
            _effectTitle = (TextBlock)effectHead.Children[0];
            _effectInfo = effectHead.Children[1];
            _effectSection = new StackPanel { IsVisible = false, Margin = new Thickness(0, 0, 0, 6) };
            Ui.Foldable(_effectBox);
            var effectHeader = Ui.Header(UiStrings.EffectDock_Header);
            _effectSection.Children.Add(effectHeader);
            _effectSection.Children.Add(Ui.FoldableHeader(effectHeader, _effectBox));
        }

        /// <summary>
        /// 타임라인에서 고른 효과 하나(<paramref name="layer"/>의 <paramref name="index"/>번째)의 설정을 묶음에 보인다. <paramref name="layer"/>가 null이면 묶음을 숨긴다.
        /// </summary>
        public void Show(Layer? layer, int index)
        {
            EndEdit();
            _fxLayer = layer;
            _fxIndex = layer is null ? -1 : index;
            Build();
            // 맨 위에 있으니 도구 설정을 내려 보던 중이어도 바로 보이게 굴린다
            if (_effectSection.IsVisible) Dispatcher.UIThread.Post(() => _effectSection.BringIntoView());
        }

        /// <summary>고른 효과가 있고 변형·캔버스 크기 모드가 아닐 때만 묶음을 보인다.</summary>
        public void RefreshVisible() => _effectSection.IsVisible = _fxLayer is not null && !_ctx.IsTransforming && !_ctx.IsCanvasResizing;

        /// <summary>문서가 바뀐 뒤: 고른 효과가 없어졌으면 숨기고, 다른 곳(실행취소·효과 창·타임라인 등)에서 값이 바뀌었으면 설정 칸을 다시 만든다.</summary>
        public void Sync()
        {
            if (_fxLayer is not null && !ReferenceEquals(CurrentEffect(), _fxShown)) Build();
        }

        /// <summary>고른 효과의 지금 값(레이어나 효과가 없어졌으면 null).</summary>
        private LayerEffect? CurrentEffect()
            => _fxLayer is { } layer && _ctx.Project is { } p && p.IndexOf(layer) >= 0 && _fxIndex >= 0 && _fxIndex < layer.Effects.Count
                ? layer.Effects[_fxIndex]
                : null;

        /// <summary>고른 효과의 제목·설정 칸·설명(정보박스)·상태를 지금 값으로 다시 만든다. 효과가 없어졌으면 묶음을 숨긴다.</summary>
        private void Build()
        {
            _effectSettings.Children.Clear();
            var effect = CurrentEffect();
            _fxShown = effect;
            if (effect is null || _ctx.Project is not { } p)
            {
                _fxLayer = null;
                _fxIndex = -1;
                _fxStatusText = null;
                _effectStatus.Children.Clear();
                _effectSection.IsVisible = false;
                return;
            }
            _effectTitle.Text = effect.DisplayName;
            LayerEffectsDialog.AddDockSettings(_effectForm, p, _fxLayer!, effect, SetEffect, Build);
            var hints = _effectForm.TakeHints();
            ToolTip.SetTip(_effectInfo, string.Join("\n\n", hints));
            _effectInfo.IsVisible = hints.Count > 0;
            RefreshStatus();
            _effectSection.IsVisible = !_ctx.IsTransforming && !_ctx.IsCanvasResizing;
        }

        /// <summary>
        /// 독에서 고른 효과 값을 바꾼다: 곧바로 문서에 넣고(캔버스에 바로 보임), <see cref="EffectEditPause"/> 안에 이어 바꾼 값은 실행취소 한 단계로 묶는다.
        /// 숫자 상자 끌기처럼 이미 묶음이 열려 있으면 그 묶음에 넣는다.
        /// </summary>
        private void SetEffect(Func<LayerEffect, LayerEffect> change)
        {
            if (CurrentEffect() is not { } old || _ctx.Project is not { } p) return;
            var next = change(old);
            if (next == old) return;
            var layer = _fxLayer!;
            var list = layer.Effects.ToArray();
            list[_fxIndex] = next;
            _fxShown = next;
            if (_fxGroup is null && !p.History.InGroup)
            {
                p.History.BeginGroup(null);
                _fxGroup = p;
            }
            if (_fxGroup is not null) _fxGroupTimer.Restart();
            _ctx.Structural(() => p.SetLayerEffects(p.IndexOf(layer), list));
        }

        /// <summary>독에서 이어 바꾸던 효과 값 묶음을 닫아 실행취소 한 단계로 기록한다(열린 묶음이 없으면 그대로).</summary>
        public void EndEdit()
        {
            _fxGroupTimer.Cancel();
            if (_fxGroup is not { } p) return;
            _fxGroup = null;
            p.History.EndGroup();
        }

        /// <summary>고른 스크립트 효과를 그리지 못하면(원문 없음·허용 안 함·오류·멈춤) 그 까닭을 경고로 보인다. 실행 상태가 바뀔 때마다 부른다.</summary>
        public void RefreshStatus()
        {
            var status = _fxLayer is { } layer && CurrentEffect() is ScriptEffect script ? ScriptEffectRuntime.StatusOf(layer, script) : null;
            string? text = status is { IsProblem: true } ? ScriptStatusText.Of(status) : null;
            if (text == _fxStatusText) return;
            _fxStatusText = text;
            _effectStatus.Children.Clear();
            if (text is null) return;
            var icon = Ui.Icon(VectorIcon.CircleAlert, 13);
            icon.Foreground = AppTheme.WarningBrush;
            icon.VerticalAlignment = VerticalAlignment.Top;
            icon.Margin = new Thickness(3, 2, 4, 0);
            DockPanel.SetDock(icon, Dock.Left);
            var label = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Foreground = AppTheme.WarningBrush };
            _effectStatus.Children.Add(new DockPanel { Children = { icon, label } });
        }

        /// <summary>대상 도움말(F1): 고른 효과 묶음이면 그 가이드 자리, 아니면 null.</summary>
        public HelpTarget? HelpTargetFor(Control c)
        {
            if (ReferenceEquals(c, _effectSection) || ReferenceEquals(c, _effectBox)) return new("screen-tool-settings", Anchor: "Settings of the selected effect");
            return null;
        }
    }
}
