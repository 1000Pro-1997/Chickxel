namespace Chickxel.App;

/// <summary>
/// 이름 붙인 프리셋 목록을 다루는 같은 흐름(픽셀로 정리·3D 모델 가져오기): 목록 읽기(못 읽으면 창이 뜬 뒤 알림), 이름 묻기(쓸 수 없는 이름이면 알리고 다시 묻기),
/// 지울지 묻기, 디스크에 쓰기(못 쓰면 알림). 목록 모양·저장 형식과 목록 칸은 창마다 다르다.
/// </summary>
internal static class PresetWorkflow
{
    /// <summary>목록을 읽는다. 못 읽으면(깨진 파일·디스크 오류) 빈 목록을 돌려주고 <paramref name="owner"/>가 뜬 뒤 알린다.</summary>
    public static List<T> Load<T>(Window owner, Func<List<T>> load)
    {
        try
        {
            return load();
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            owner.Opened += (_, _) => Ui.Warn(owner, ex.Message);
            return [];
        }
    }

    /// <summary>
    /// 이름을 묻는다(빈 이름·취소 = null). <paramref name="reject"/>가 알림 글을 돌려주는 이름이면 알리고 그 이름을 채운 채 다시 묻는다.
    /// <paramref name="suggestions"/>: 입력 칸의 제안 목록(같은 이름을 고르면 덮어쓰는 목록). 묻는 창은 <paramref name="owner"/> 위에.
    /// </summary>
    public static string? AskName(Window owner, string title, string prompt, string initial, Func<string, string?> reject, IEnumerable<string>? suggestions = null)
    {
        while (true)
        {
            if (InputDialog.Ask(owner, title, prompt, initial, suggestions) is not { } name) return null;
            if (reject(name) is not { } problem) return name;
            Ui.Warn(owner, problem, title);
            initial = name;
        }
    }

    /// <summary>지울지 묻는다(예 = true).</summary>
    public static bool ConfirmDelete(Window owner, string question, string title)
        => Ui.Ask(owner, question, title, MessageButtons.YesNo, MessageIcon.Question) == DialogResult.Yes;

    /// <summary>목록을 디스크에 쓴다. 못 쓰면 알리고 false(부른 쪽은 목록을 바꾸지 않음).</summary>
    public static bool TrySave(Window owner, Action save)
    {
        try
        {
            save();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Ui.Error(owner, ex.Message);
            return false;
        }
    }
}
