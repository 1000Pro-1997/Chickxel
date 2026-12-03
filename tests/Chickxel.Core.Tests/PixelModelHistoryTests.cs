using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;
using Xunit;

namespace Chickxel.Core.Tests;

public class PixelModelHistoryTests
{
    /// <summary>정면 너비로 알아보는 빈 모델.</summary>
    private static PixelModel Model(int width) => new(new PixelImage(width, 1), 2);

    [Fact]
    public void Push_keeps_only_the_newest_snapshots_up_to_the_limit()
    {
        var history = new PixelModelHistory(limit: 3);
        for (int w = 1; w <= 5; w++) history.Push(Model(w));
        Assert.Equal(3, history.UndoCount);

        // 가장 오래된 것(1, 2)은 버려지고 5 → 4 → 3 차례로 돌아감
        var current = Model(9);
        foreach (int w in new[] { 5, 4, 3 })
        {
            current = history.Undo(current)!;
            Assert.Equal(w, current.Width);
        }
        Assert.Null(history.Undo(current));
        Assert.Equal(3, history.RedoCount);
    }

    [Fact]
    public void Undo_and_redo_swap_snapshots_and_keep_a_copy_of_the_current_model()
    {
        var history = new PixelModelHistory();
        Assert.Null(history.Redo(Model(1)));
        var before = Model(2);
        history.Push(before);
        var current = Model(4);

        var undone = history.Undo(current)!;
        Assert.Same(before, undone);
        Assert.False(history.CanUndo);
        Assert.True(history.CanRedo);

        // 다시 실행 목록에는 사본이 들어감 — 꺼낸 뒤 그 모델을 고쳐도 다시 실행은 그때 모양
        current.Front.Set(0, 0, new Color32(200, 40, 40));
        var redone = history.Redo(undone)!;
        Assert.NotSame(current, redone);
        Assert.Equal(4, redone.Width);
        Assert.Equal(0, redone.Front.Get(0, 0).A);
        Assert.Equal(2, history.Undo(redone)!.Width);
    }

    [Fact]
    public void A_new_push_clears_redo()
    {
        var history = new PixelModelHistory();
        history.Push(Model(1));
        history.Push(Model(2));
        var current = history.Undo(Model(3))!;
        Assert.True(history.CanRedo);

        history.Push(Model(7));
        Assert.False(history.CanRedo);
        Assert.Null(history.Redo(current));
        Assert.Equal(2, history.UndoCount);
    }
}
