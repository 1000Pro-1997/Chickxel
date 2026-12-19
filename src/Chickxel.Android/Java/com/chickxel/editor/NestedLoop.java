package com.chickxel.editor;

import android.os.Handler;
import android.os.Looper;
import java.util.HashSet;

/**
 * 모달 대화상자를 동기로 기다리는 중첩 메시지 고리. 데스크톱은 Avalonia가 중첩 프레임을 돌리지만 Android 디스패처는 못 해서,
 * 메인 Looper를 중첩해 돌리고 끝낼 때는 그 고리 안에서 예외를 던져 빠져나온다(예외는 Java 안에서만 오가고 C#으로 넘어가지 않음).
 * 고리마다 단계(level)가 있어, 바깥 고리의 끝 신호가 안쪽 고리가 도는 중에 오면 안쪽이 끝난 뒤로 미룬다.
 */
public final class NestedLoop {
    private static final class Exit extends RuntimeException {
        final int level;

        Exit(int level) {
            super(null, null, false, false);
            this.level = level;
        }
    }

    private static final Handler HANDLER = new Handler(Looper.getMainLooper());
    private static final HashSet<Integer> PENDING = new HashSet<>();
    private static int depth;

    private NestedLoop() {
    }

    /** 다음에 돌 고리의 단계(run 전에 받아, 끝낼 때 exit에 넘긴다). 메인 스레드에서. */
    public static int nextLevel() {
        return depth + 1;
    }

    /** exit(level)이 올 때까지 메인 Looper를 돌린다. 메인 스레드에서. */
    public static void run(int level) {
        depth = level;
        try {
            while (true) {
                try {
                    Looper.loop();
                    return;
                } catch (Exit e) {
                    if (e.level == level) return;
                }
            }
        } finally {
            depth = level - 1;
            if (PENDING.remove(depth)) exit(depth);
        }
    }

    /** level 단계 고리를 끝낸다(어느 스레드에서나). 그 고리가 맨 안쪽이 아니면 안쪽 고리가 끝난 뒤에 끝난다. */
    public static void exit(int level) {
        HANDLER.post(() -> {
            if (level == depth) throw new Exit(level);
            if (level < depth) PENDING.add(level);
        });
    }
}
