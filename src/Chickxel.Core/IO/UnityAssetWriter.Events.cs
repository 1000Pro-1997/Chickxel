using System.Globalization;

namespace Chickxel.Core.IO;

// 애니메이션 이벤트: 클립의 m_Events, 그 이벤트를 받는 스크립트(MonoBehaviour) 컴포넌트, 스크립트·소리 파일의 .meta.
public static partial class UnityAssetWriter
{
    /// <summary>
    /// 클립 이벤트 하나(Unity AnimationEvent): 시각(초), 부를 함수 이름, 글·실수·정수 인자, 오브젝트 인자(<paramref name="ObjectGuid"/>가 있으면 그 에셋의
    /// <paramref name="ObjectFileId"/> — 소리 파일의 AudioClip은 8300000), 받는 쪽이 없을 때(0 = 오류를 알림, 1 = 넘어감).
    /// </summary>
    public sealed record ClipEvent(float Time, string Function, string Data = "", float Float = 0, int Int = 0,
        string? ObjectGuid = null, long ObjectFileId = AudioClipFileId, int MessageOptions = 0);

    /// <summary>가져온 소리 파일의 AudioClip fileID.</summary>
    public const long AudioClipFileId = 8300000;

    /// <summary>스크립트 에셋(MonoScript)의 fileID.</summary>
    internal const long MonoScriptFileId = 11500000;

    /// <summary>클립의 <c>m_Events</c>(시각 차례 — Unity가 그 차례로 부름). 없으면 빈 배열.</summary>
    private static void WriteEvents(Action<string> L, IReadOnlyList<ClipEvent>? events)
    {
        if (events is not { Count: > 0 })
        {
            L("  m_Events: []");
            return;
        }
        L("  m_Events:");
        foreach (var e in events.OrderBy(e => e.Time))
        {
            L($"  - time: {T(e.Time)}");
            L($"    functionName: {MiniYaml.QuoteIfNeeded(e.Function)}");
            L($"    data: {(e.Data.Length == 0 ? "" : MiniYaml.QuoteIfNeeded(e.Data))}");
            L($"    objectReferenceParameter: {(e.ObjectGuid is { Length: > 0 } guid ? $"{{fileID: {N(e.ObjectFileId)}, guid: {guid}, type: 3}}" : "{fileID: 0}")}");
            L($"    floatParameter: {e.Float.ToString("R", CultureInfo.InvariantCulture)}");
            L($"    intParameter: {N(e.Int)}");
            L($"    messageOptions: {N(e.MessageOptions)}");
        }
    }

    /// <summary>스크립트 컴포넌트(MonoBehaviour): 직렬화 필드는 적지 않는다(Unity가 스크립트의 기본값으로 채움).</summary>
    private static void WriteScript(Action<string> L, long id, long gameObject, string scriptGuid)
    {
        L($"--- !u!114 &{N(id)}");
        L("MonoBehaviour:");
        Header(L);
        L($"  m_GameObject: {{fileID: {N(gameObject)}}}");
        L("  m_Enabled: 1");
        L("  m_EditorHideFlags: 0");
        L($"  m_Script: {{fileID: {N(MonoScriptFileId)}, guid: {scriptGuid}, type: 3}}");
        L("  m_Name: ");
        L("  m_EditorClassIdentifier: ");
    }

    /// <summary>C# 스크립트 메타.</summary>
    public static string ScriptMeta(string guid) =>
        "fileFormatVersion: 2\n" +
        $"guid: {guid}\n" +
        "MonoImporter:\n" +
        "  externalObjects: {}\n" +
        "  serializedVersion: 2\n" +
        "  defaultReferences: []\n" +
        "  executionOrder: 0\n" +
        "  icon: {instanceID: 0}\n" +
        "  userData: \n" +
        "  assetBundleName: \n" +
        "  assetBundleVariant: \n";

    /// <summary>소리 파일 메타(Unity 기본 가져오기 설정).</summary>
    public static string AudioMeta(string guid) =>
        "fileFormatVersion: 2\n" +
        $"guid: {guid}\n" +
        "AudioImporter:\n" +
        "  externalObjects: {}\n" +
        "  serializedVersion: 8\n" +
        "  defaultSettings:\n" +
        "    serializedVersion: 2\n" +
        "    loadType: 0\n" +
        "    sampleRateSetting: 0\n" +
        "    sampleRateOverride: 44100\n" +
        "    compressionFormat: 1\n" +
        "    quality: 1\n" +
        "    conversionMode: 0\n" +
        "    preloadAudioData: 0\n" +
        "  platformSettingOverrides: {}\n" +
        "  forceToMono: 0\n" +
        "  normalize: 1\n" +
        "  loadInBackground: 0\n" +
        "  ambisonic: 0\n" +
        "  3D: 1\n" +
        "  userData: \n" +
        "  assetBundleName: \n" +
        "  assetBundleVariant: \n";
}
