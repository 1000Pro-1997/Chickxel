using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Chickxel.App.Localization;
using Chickxel.Core.AiDraw;

namespace Chickxel.App.Ai;

/// <summary>
/// Gemini API의 이미지 생성(Nano Banana, 베타)으로 그림 한 장을 만든다. Gemini CLI에는 이미지 생성 도구가 없어, Gemini CLI 사용자가 이미 둔
/// Gemini API 키(<see cref="GeminiConfig.ApiKey"/> — 환경 변수나 <c>~/.gemini/.env</c>)로 <c>generateContent</c>를 직접 부른다(Chickxel은 키를 따로 받지 않음).
/// 함께 보낼 그림은 지시 뒤에 순서대로 붙인다(프롬프트의 Image 1, 2… 순서). 투명 배경은 지원하지 않아 단색 배경을 청한다.
/// </summary>
public sealed class GeminiImageGenerator(string apiKey) : IAiImageGenerator
{
    /// <summary>그림 모델(Nano Banana 2.1)과 크기 판정에 쓰는 글 모델(가장 새 Flash 별칭).</summary>
    private const string ImageModel = "gemini-nano-banana-2.1", TextModel = "gemini-flash-latest";
    private const string Endpoint = "https://generativelanguage.googleapis.com/v1beta/models/";

    /// <summary>그림 한 장에 기다리는 최대 시간.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(6);
    private static readonly HttpClient Http = new() { Timeout = System.Threading.Timeout.InfiniteTimeSpan };

    public string Name => "Gemini";

    public string Instruction(string prompt, bool transparent, int attachedImages, bool landscape = false)
        => "Generate exactly one image" + (landscape ? " in a wide landscape format" : "")
           + (attachedImages > 0 ? ", using the attached image(s) as described in the prompt" : "")
           + ". Follow the prompt below exactly; do not add text, captions, watermarks or frames."
           + (transparent ? " Put the subject on a plain, flat, single-color background with no shadow, gradient or scenery so the background can be removed." : "")
           + "\n\nPrompt:\n" + prompt;

    public async Task<int> SuggestSizeAsync(string subject, string? image, CancellationToken ct)
    {
        var text = (image is null ? "Given this requested pixel-art subject: " : "Inspect the attached character/item reference image and the requested subject: ") + subject +
                   ". Choose the appropriate square logical pixel-art sprite canvas size in pixels, from 8 to 256. " +
                   "Keep the full subject readable with its important details. " +
                   "Reply with JSON only, exactly {\"size\":128} with your chosen integer replacing 128. No markdown or other words.";
        var body = Body(text, image is null ? [] : [image], new JsonObject { ["responseMimeType"] = "application/json" });
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromMinutes(2));
        JsonObject response;
        try
        {
            response = await PostAsync(TextModel, body, timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new AiDrawException(UiStrings.AiDraw_Error_SizeTimeout);
        }
        var answer = Parts(response).Select(p => AiCli.Str(p["text"])).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t));
        try
        {
            if (JsonNode.Parse(answer ?? "") is JsonObject json && json["size"] is JsonValue value
                && value.TryGetValue<int>(out int size) && size is >= AiDrawSettings.MinSize and <= AiDrawSettings.MaxSize)
                return size;
        }
        catch (JsonException)
        {
            // JSON이 아니면 아래에서 잘못된 판정으로 알린다.
        }
        throw new AiDrawException(UiStrings.FormatAiDraw_Error_SizeSelection(reason: AiCli.Tail(answer ?? BlockReason(response) ?? "-", 300)));
    }

    public async Task GenerateAsync(string instruction, IReadOnlyList<string> images, string outputFile, CancellationToken ct, bool landscape = false)
    {
        var config = new JsonObject
        {
            ["responseModalities"] = new JsonArray("IMAGE"),
            ["imageConfig"] = new JsonObject { ["aspectRatio"] = landscape ? "3:2" : "1:1" },
        };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(Timeout);
        JsonObject response;
        try
        {
            response = await PostAsync(ImageModel, Body(instruction, images, config), timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new AiDrawException(UiStrings.FormatAiDraw_Error_Timeout(minutes: (int)Timeout.TotalMinutes));
        }
        var data = Parts(response).Select(p => AiCli.Str(p["inlineData"]?["data"])).FirstOrDefault(d => !string.IsNullOrEmpty(d));
        if (data is null)
        {
            var said = string.Join(' ', Parts(response).Select(p => AiCli.Str(p["text"])).Where(t => !string.IsNullOrWhiteSpace(t)));
            var reason = said.Length > 0 ? said : BlockReason(response) ?? "-";
            throw new AiDrawException(UiStrings.FormatAiDraw_Error_NoImage(reason: AiCli.Tail(reason.Trim(), 600)));
        }
        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(data);
        }
        catch (FormatException)
        {
            throw new AiDrawException(UiStrings.AiDraw_Error_Read);
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputFile))!);
        await File.WriteAllBytesAsync(outputFile, bytes, ct).ConfigureAwait(false);
    }

    /// <summary>요청 본문: 사용자 차례 하나(지시 글 + 그림들) + 생성 설정.</summary>
    private static JsonObject Body(string text, IReadOnlyList<string> images, JsonObject generationConfig)
    {
        var parts = new JsonArray { new JsonObject { ["text"] = text } };
        foreach (var file in images)
            parts.Add(new JsonObject { ["inlineData"] = new JsonObject { ["mimeType"] = "image/png", ["data"] = Convert.ToBase64String(File.ReadAllBytes(file)) } });
        return new JsonObject
        {
            ["contents"] = new JsonArray { new JsonObject { ["role"] = "user", ["parts"] = parts } },
            ["generationConfig"] = generationConfig,
        };
    }

    /// <summary><c>generateContent</c>를 부른다. 키가 틀렸거나 권한이 없으면 그 안내, 그 밖의 HTTP 오류는 서버가 준 글로 <see cref="AiDrawException"/>.</summary>
    private async Task<JsonObject> PostAsync(string model, JsonObject body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint + model + ":generateContent")
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, new MediaTypeHeaderValue("application/json")),
        };
        request.Headers.Add("x-goog-api-key", apiKey);
        string text;
        HttpStatusCode status;
        try
        {
            using var response = await Http.SendAsync(request, ct).ConfigureAwait(false);
            status = response.StatusCode;
            text = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw new AiDrawException(UiStrings.FormatAiDraw_Error_Start(message: ex.Message));
        }
        JsonObject? json = null;
        try
        {
            json = JsonNode.Parse(text) as JsonObject;
        }
        catch (JsonException)
        {
        }
        if ((int)status is >= 200 and < 300 && json is not null) return json;
        var message = AiCli.Str(json?["error"]?["message"]) ?? AiCli.Tail(text.Trim(), 300);
        if (status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden || GeminiConfig.IsAuthError(message))
            throw new AiDrawException(string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.AiDraw_Error_GeminiAuth, message));
        throw new AiDrawException(UiStrings.FormatAiDraw_Error_NoImage(reason: $"HTTP {(int)status}: {message}"));
    }

    /// <summary>첫 후보의 내용 조각들(없으면 빈 목록).</summary>
    private static IEnumerable<JsonObject> Parts(JsonObject response)
        => (response["candidates"]?[0]?["content"]?["parts"] as JsonArray)?.OfType<JsonObject>() ?? [];

    /// <summary>그림이 오지 않은 까닭(안전 차단 등). 모르면 null.</summary>
    private static string? BlockReason(JsonObject response)
        => AiCli.Str(response["promptFeedback"]?["blockReason"]) ?? AiCli.Str(response["candidates"]?[0]?["finishReason"]);
}
