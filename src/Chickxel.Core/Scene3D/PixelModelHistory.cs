namespace Chickxel.Core.Scene3D;

/// <summary>
/// 픽셀로 3D 만들기의 실행 취소·다시 실행: 모델 전체 사본을 쌓는다. 새 단계를 넣으면(<see cref="Push"/>) 다시 실행 목록은 비우고,
/// 실행 취소 목록은 <see cref="Limit"/>개까지(넘치면 가장 오래된 것부터 버림).
/// </summary>
public sealed class PixelModelHistory
{
    public const int DefaultLimit = 100;

    private readonly List<PixelModel> _undo = [], _redo = [];

    public PixelModelHistory(int limit = DefaultLimit) => Limit = limit;

    /// <summary>실행 취소 목록에 남기는 단계 수.</summary>
    public int Limit { get; }
    public int UndoCount => _undo.Count;
    public int RedoCount => _redo.Count;
    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    /// <summary>고치기 전 모델을 실행 취소 목록에 넣고 다시 실행 목록을 비운다. <paramref name="before"/>는 그대로 넣으므로 사본을 넘길 것.</summary>
    public void Push(PixelModel before)
    {
        _undo.Add(before);
        if (_undo.Count > Limit) _undo.RemoveAt(0);
        _redo.Clear();
    }

    /// <summary>실행 취소: 지금 모델(<paramref name="current"/>)의 사본을 다시 실행 목록에 넣고 바로 전 모델을 꺼낸다(없으면 null — 아무것도 안 바꿈).</summary>
    public PixelModel? Undo(PixelModel current) => Step(_undo, _redo, current);

    /// <summary>다시 실행: 지금 모델의 사본을 실행 취소 목록에 넣고 다음 모델을 꺼낸다(없으면 null).</summary>
    public PixelModel? Redo(PixelModel current) => Step(_redo, _undo, current);

    private static PixelModel? Step(List<PixelModel> from, List<PixelModel> to, PixelModel current)
    {
        if (from.Count == 0) return null;
        to.Add(current.Clone());
        var model = from[^1];
        from.RemoveAt(from.Count - 1);
        return model;
    }
}
