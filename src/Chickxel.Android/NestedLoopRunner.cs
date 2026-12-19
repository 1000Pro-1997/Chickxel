using Android.Runtime;

namespace Chickxel.Android;

/// <summary>앱의 모달 대기(<c>Ui.Wait</c>)를 Java 쪽 중첩 고리(<c>com.chickxel.editor.NestedLoop</c>)로 돌린다.</summary>
internal static class NestedLoopRunner
{
    private static readonly IntPtr Class = JNIEnv.NewGlobalRef(JNIEnv.FindClass("com/chickxel/editor/NestedLoop"));
    private static readonly IntPtr NextLevel = JNIEnv.GetStaticMethodID(Class, "nextLevel", "()I");
    private static readonly IntPtr RunLoop = JNIEnv.GetStaticMethodID(Class, "run", "(I)V");
    private static readonly IntPtr ExitLoop = JNIEnv.GetStaticMethodID(Class, "exit", "(I)V");

    /// <summary>작업이 끝날 때까지 메인 Looper를 중첩해 돌린다(UI 스레드에서).</summary>
    public static void Run(Task task)
    {
        if (task.IsCompleted) return;
        int level = JNIEnv.CallStaticIntMethod(Class, NextLevel);
        task.ContinueWith(_ => JNIEnv.CallStaticVoidMethod(Class, ExitLoop, [new JValue(level)]), TaskScheduler.Default);
        JNIEnv.CallStaticVoidMethod(Class, RunLoop, [new JValue(level)]);
    }
}
