using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Chickxel.Core.AiDraw;
using Chickxel.Core.Model;
using Chickxel.App.Localization;

namespace Chickxel.App.Ai;

/// <summary>
/// AI(Claude·Codex)가 MCP로 부르는 편집 도구 모음. 도구 설명·입력 스키마는 모델이 읽으므로 영어, 결과 요약·오류 문구는 한국어다.
/// <para>
/// <see cref="Call"/>은 UI 스레드에서 불린다(호출자가 넘겨 줌). 대화상자는 절대 띄우지 않는다.
/// 바꾸는 도구는 떠 있는 선택을 먼저 내려놓고, 잠긴 레이어(잠긴 조상 아래 레이어 포함)를 바꾸는 호출은 거부하고
/// (<see cref="Scope"/>와 관계없이 항상), 캔버스 밖은 잘라 내며,
/// 실행취소 기록을 정확히 하나("AI: 도구이름") 남기고, 고친 프레임·레이어를 현재로 만든다. <see cref="Scope"/>가 있으면 그 문서만 고친다.
/// 픽셀은 셀 스트로크로, 구조(프레임·레이어 나무·스킨·태그·캔버스)는 프로젝트 메서드를 바깥 <see cref="SpriteProject.Edit(string, ProjectChange, Action)"/>로 감싸 한 단계로 기록한다.
/// <c>frame</c>은 항상 프레임 번호다. <c>layer</c>가 위치 레이어면 좌표는 레이어 안 좌표(레이어 왼쪽 위 = 0,0)다.
/// </para>
/// <para>
/// 이 파일은 MCP 쪽(실행·범위 검사·결과 JSON)이다. 도구 설명은 PixelTools.Schema, 인자 읽기는 PixelTools.Args,
/// 문서 도구의 실제 편집은 <see cref="AiEditorCommands"/>(검증한 값을 받아 편집기·프로젝트를 고침)가 맡는다.
/// </para>
/// </summary>
public sealed partial class PixelTools
{
    /// <summary>JSON 직렬화 옵션(한글을 \u 이스케이프하지 않음).</summary>
    internal static readonly JsonSerializerOptions JsonOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private const string ColorFormat = "\"#RRGGBB\", \"#RRGGBBAA\" or \"transparent\"";
    /// <summary>get_pixels 영역 한 변 최대.</summary>
    private const int MaxPixelRegion = 128;
    /// <summary>좌표 인자 허용 범위(넘침 방지).</summary>
    private const int CoordLimit = PixelImage.MaxSize * 2;
    private const int MaxDurationMs = 60000;

    private readonly IAiHost _host;
    /// <summary>문서 도구의 편집 명령(검증한 값으로 편집기·프로젝트를 고침).</summary>
    private readonly AiEditorCommands _editor;

    public PixelTools(IAiHost host)
    {
        _host = host;
        _editor = new AiEditorCommands(host);
    }

    /// <summary>
    /// 편집 범위(채팅의 "지금 그림만" — 차례 동안). 있으면 그 문서 안에서만 고치고(레이어·자식 레이어·프레임·스킨·태그 추가도 됨),
    /// 다른 파일을 열거나 새로 만드는 도구(<see cref="FileSwitchTools"/>)는 거부한다. 차례 중에 사용자가 다른 문서로 바꿨으면
    /// 읽기 도구(<see cref="ReadTools"/>) 말고는 모두 거부한다. 잠긴 레이어는 범위와 관계없이 고치지 않는다. null = 제한 없음.
    /// 외부 AI 연결의 호출에는 쓰지 않는다(<see cref="CallScope"/>).
    /// </summary>
    public EditScope? Scope { get; set; }

    /// <summary>그림 생성(<c>generate_pixel_art</c>)에 쓸 AI id: 채팅이 보낼 때 그 탭으로 정한다("gemini"면 Gemini API, 그 밖은 Codex CLI).</summary>
    public string ImageProvider { get; set; } = "codex";

    /// <summary>지금 실행하는 도구가 외부 AI 연결(<see cref="McpScope.External"/>)에서 왔는지(<see cref="Call"/> 동안만).</summary>
    private bool _external;

    /// <summary>이번 호출의 편집 범위: 채팅의 <see cref="Scope"/>는 채팅 차례에만 해당하므로 외부 연결 호출에는 없다.</summary>
    private EditScope? CallScope => _external ? null : Scope;

    /// <summary>문서도 편집기 상태도 바꾸지 않는 도구(범위 밖 문서가 열려 있어도 쓸 수 있음). 참고 자료 읽기·효과 만들기 원문 읽기·검증 포함.</summary>
    private static readonly HashSet<string> ReadTools =
    [
        "get_document", "get_image", "get_pixels", "list_skins", "list_skin_presets", "list_effect_types", "get_effects",
        "get_script_api", "preview_effects", "get_effect_maker_source", "check_effect_maker", "list_script_effects", "get_script_effect_source",
        "search_references", "get_reference", "get_style_rules", "get_tilemap", "get_tile_image", "get_tile_pixels", GetModelLayerTool,
        ListBrushesTool, SearchStoreTool, PreviewRigTool,
    ];
    /// <summary>문서 밖(참고 자료 보관소·개인 에셋·효과 만들기 편집기·3D 모델 탭)에만 쓰는 도구(문서를 고치지 않으므로 "지금 그림만"이어도 됨).</summary>
    private static readonly HashSet<string> LibraryTools =
    [
        "add_reference", "set_reference_info", "save_script_effect", "set_effect_maker_source", "set_effect_maker_preview", OfferStoreTool,
        GetModelStateTool, SetModelTool, RenderModelTool, SetModelViewTool, GetTipMakerTool, SetTipMakerTool, GetBrushMakerTool, SetBrushMakerTool,
        // 애니메이션 탭(문서와 따로인 장면 — 새 탭으로 만들기는 빼고)
        GetAnimationTool, AddAnimObjectTool, SetAnimObjectTool, RemoveAnimObjectTool, SetAnimKeysTool, SetAnimSceneTool, SetAnimActionTool, RenderAnimationTool,
        // VFX 탭(효과 파일 — 문서가 아님)
        GetVfxGuideTool, GetVfxTool, SetVfxTool, SetVfxEmitterTool, AddVfxEmitterTool, RemoveVfxEmitterTool, PreviewVfxTool, ListVfxPresetsTool, LoadVfxPresetTool, SetVfxTextureTool,
    ];
    /// <summary>다른 문서를 열거나 만드는 도구(범위가 있으면 거부).</summary>
    private static readonly HashSet<string> FileSwitchTools = ["open_file", "new_project", ExportAnimationTool, RigTool];
    /// <summary>
    /// 효과 만들기 AI 칸(<see cref="McpScope.EffectMaker"/>)이 쓸 수 있는 도구: 읽기 도구(<see cref="ReadTools"/> — 문서·참고 자료를 보기만 함,
    /// 효과 만들기 원문 읽기·검증 포함)와 효과 만들기 편집기 원문·미리보기 설정 값 바꾸기. 문서·파일·팔레트·참고 자료·에셋을 바꾸는 도구는 MCP 서버가 막는다.
    /// </summary>
    public static readonly IReadOnlySet<string> EffectMakerScopeTools = new HashSet<string>([.. ReadTools, "set_effect_maker_source", "set_effect_maker_preview"], StringComparer.Ordinal);

    private EditorContext Ctx => _host.Context;

    // ───────────── 실행 ─────────────

    /// <summary>
    /// 도구 하나를 실행한다(UI 스레드). 결과는 MCP CallToolResult:
    /// { content:[{type:"text",text} | {type:"image",data,mimeType}], isError }. 예외는 밖으로 내보내지 않는다.
    /// "팔레트 색만 사용"이 켜져 있으면 칠하는 도구의 색을 활성 팔레트 색으로 바꾸고(<see cref="Paint"/>), 바꾼 색을 결과 글에 덧붙인다.
    /// <paramref name="external"/>: 외부 AI 연결에서 온 호출(채팅의 편집 범위를 쓰지 않음).
    /// </summary>
    public JsonObject Call(string name, JsonObject? arguments, bool external = false)
    {
        _paint = _host.Settings.AiDraw.PaletteOnly && new PaletteLock(_host.Palette) is { IsEmpty: false } paletteLock ? paletteLock : null;
        _external = external;
        try
        {
            var result = CallTool(name, arguments);
            if (_paint is { Changes.Count: > 0 } used && result["isError"]?.GetValue<bool>() != true && result["content"] is JsonArray content)
                content.Add(new JsonObject { ["type"] = "text", ["text"] = UiStrings.FormatAiDraw_PaletteSnapped(changes: used.DescribeChanges()) });
            return result;
        }
        finally
        {
            _paint = null;
            _external = false;
        }
    }

    /// <summary>이번 도구 호출의 팔레트 제한(꺼져 있거나 팔레트가 비었으면 null).</summary>
    private PaletteLock? _paint;

    /// <summary>칠할 색: 팔레트 제한이 있으면 가장 가까운 팔레트 색(완전 투명은 그대로), 없으면 그대로.</summary>
    private Color32 Paint(Color32 c) => _paint?.Map(c) ?? c;

    private JsonObject CallTool(string name, JsonObject? arguments)
    {
        try
        {
            var a = arguments;
            if (CallScope is { } scope && !ReadTools.Contains(name) && !LibraryTools.Contains(name))
            {
                if (FileSwitchTools.Contains(name)) throw new ToolError(UiStrings.Ai_Scope_FileOnly);
                if (!ReferenceEquals(Ctx.Project, scope.Project)) throw new ToolError(UiStrings.Ai_Scope_OtherDocument);
            }
            return name switch
            {
                "get_document" => GetDocument(),
                "get_image" => GetImage(a),
                "get_pixels" => GetPixels(a),
                "draw_pixels" => DrawPixels(name, a),
                "set_pixels" => SetPixels(name, a),
                "draw_shape" => DrawShape(name, a),
                BrushStrokeTool => PaintBrushStroke(name, a),
                ListBrushesTool => ListBrushes(),
                "fill" => Fill(name, a),
                "clear" => Clear(name, a),
                "replace_color" => ReplaceColor(name, a),
                "add_frame" => AddFrame(name, a),
                "delete_frame" => DeleteFrame(name, a),
                "set_frame_duration" => SetFrameDuration(name, a),
                "link_cels" => LinkCels(name, a),
                "unlink_cels" => UnlinkCels(name, a),
                "set_link_color" => SetLinkColor(name, a),
                "add_layer" => AddLayer(name, a),
                "set_layer" => SetLayer(name, a),
                "set_current" => SetCurrent(name, a),
                "add_tag" => AddTag(name, a),
                "add_empty_layer" => AddEmptyLayer(name, a),
                "add_part" => AddPart(name, a),
                "set_part" => SetPart(name, a),
                "move_layer" => MoveLayer(name, a),
                "get_tilemap" => GetTilemap(a),
                "set_tiles" => SetTiles(name, a),
                "paint_auto_tile" => PaintAutoTile(name, a),
                "clear_tiles" => ClearTiles(name, a),
                "set_tile_floor" => SetTileFloor(name, a),
                "add_tilemap_layer" => AddTilemapLayer(name, a),
                "delete_layer" => DeleteLayer(name, a),
                "add_tile" => AddTile(name, a),
                "set_tile" => SetTile(name, a),
                "delete_tile" => DeleteTile(name, a),
                "get_tile_image" => GetTileImage(a),
                "get_tile_pixels" => GetTilePixels(a),
                "draw_tile_pixels" => DrawTilePixels(name, a),
                "list_skins" => ListSkins(),
                "list_skin_presets" => ListSkinPresets(),
                "save_skin_preset" => SaveSkinPreset(name, a),
                "apply_skin_preset" => ApplySkinPreset(name, a),
                "add_skin" => AddSkin(name, a),
                "set_skin" => SetSkin(name, a),
                "edit_skin" => EditSkin(name, a),
                "list_effect_types" => ListEffectTypes(),
                "get_effects" => GetEffects(a),
                "add_effect" => AddEffect(name, a),
                "set_effect" => SetEffect(name, a),
                "remove_effect" => RemoveEffect(name, a),
                "apply_effects" => ApplyEffects(name, a),
                "expand_canvas_for_effects" => ExpandCanvasForEffects(name, a),
                "get_script_api" => GetScriptApi(),
                "write_script_effect" => WriteScriptEffect(name, a),
                "preview_effects" => PreviewEffects(a),
                "save_script_effect" => SaveScriptEffect(a),
                "get_effect_maker_source" => GetEffectMakerSource(),
                "set_effect_maker_source" => SetEffectMakerSource(a),
                "set_effect_maker_preview" => SetEffectMakerPreview(a),
                "list_script_effects" => ListScriptEffects(),
                "get_script_effect_source" => GetScriptEffectSource(a),
                GetModelStateTool => GetModelMakerState(),
                GetTipMakerTool => GetTipMaker(),
                SetTipMakerTool => SetTipMaker(a),
                GetBrushMakerTool => GetBrushMaker(),
                SetBrushMakerTool => SetBrushMaker(a),
                GetVfxGuideTool => GetVfxGuide(),
                GetVfxTool => GetVfx(),
                SetVfxTool => SetVfx(a),
                SetVfxEmitterTool => SetVfxEmitter(a),
                AddVfxEmitterTool => AddVfxEmitter(a),
                RemoveVfxEmitterTool => RemoveVfxEmitter(a),
                PreviewVfxTool => PreviewVfx(a),
                ListVfxPresetsTool => ListVfxPresets(),
                LoadVfxPresetTool => LoadVfxPreset(a),
                SetVfxTextureTool => SetVfxTexture(a),
                SetModelTool => SetModelMakerModel(a),
                SetModelViewTool => SetModelMakerView(a),
                ImportSkinTool => ImportImageAsSkin(name, a),
                GetModelLayerTool => GetModelLayer(a),
                SetModelTransformTool => SetModelTransform(name, a),
                SetModelPivotTool => SetModelPivot(name, a),
                AddModelLayerTool => AddModelLayer(name, a),
                GetAnimationTool => GetAnimation(),
                AddAnimObjectTool => AddAnimationObject(a),
                SetAnimObjectTool => SetAnimationObject(a),
                RemoveAnimObjectTool => RemoveAnimationObject(a),
                SetAnimKeysTool => SetAnimationKeys(a),
                SetAnimSceneTool => SetAnimationScene(a),
                SetAnimActionTool => SetAnimationAction(a),
                RenderAnimationTool => RenderAnimation(a),
                ExportAnimationTool => ExportAnimation(),
                "resize_canvas" => ResizeCanvas(name, a),
                "set_canvas_pivot" => SetCanvasPivot(name, a),
                "set_palette" => SetPalette(name, a),
                "set_colors" => SetColors(name, a),
                "new_project" => NewProject(name, a),
                "set_document_title" => SetDocumentTitle(name, a),
                "save_project" => SaveProject(name),
                "open_file" => OpenFile(name, a),
                "search_references" => SearchReferences(a),
                "get_reference" => GetReference(a),
                "get_style_rules" => GetStyleRules(),
                "add_reference" => AddReference(a),
                "set_reference_info" => SetReferenceInfo(a),
                _ => TextResult(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_Call_A9A0750467,name), isError: true),
            };
        }
        catch (ToolError e)
        {
            return TextResult($"{name}: {e.Message}", isError: true);
        }
        catch (Exception e)
        {
            return TextResult(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_Call_B686C7AE84,name,CleanMessage(e)), isError: true);
        }
    }

    /// <summary>ArgumentException의 " (Parameter 'x')" 꼬리를 뗀 메시지.</summary>
    private static string CleanMessage(Exception e)
    {
        var message = e.Message;
        if (e is ArgumentException)
        {
            int i = message.LastIndexOf(" (Parameter '", StringComparison.Ordinal);
            if (i > 0) message = message[..i];
        }
        return message;
    }

    // ───────────── 결과 ─────────────

    private static JsonObject TextResult(string text, bool isError = false) => new()
    {
        ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = text }),
        ["isError"] = isError,
    };

    private static JsonObject ImageResult(string base64Png, string text) => new()
    {
        ["content"] = new JsonArray(
            new JsonObject { ["type"] = "image", ["data"] = base64Png, ["mimeType"] = "image/png" },
            new JsonObject { ["type"] = "text", ["text"] = text }),
        ["isError"] = false,
    };

    /// <summary>픽셀 도구 결과 글: 바뀐 픽셀 수와 셀.</summary>
    private static JsonObject Done(string tool, int changed, CelTarget t, string extra = "")
        => TextResult(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_Done_F6B2C3D9C5,tool,changed,t.Frame,t.Layer,(t.Project.Layers[t.Layer].IsPart ? UiStrings.S_PixelTools_Done_73DD65CE69 : ""),extra));

    /// <summary>그림을 보기 좋게 키운 PNG(base64)와 배율 글("×8" / "1/2 축소") — <see cref="AiPixelView.Enlarge"/>.</summary>
    private static (string Base64, string Zoom) Enlarge(PixelImage src, int? requested)
    {
        var (png, scale, step) = AiPixelView.Enlarge(src, requested);
        var zoom = step > 1 ? string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_GetImage_DA57EB7572,step) : $"×{scale}";
        return (png, zoom);
    }

    /// <summary>영역의 픽셀을 draw_pixels 모양 글로(<see cref="AiPixelView.Rows"/>). 색이 너무 많으면 도구 오류.</summary>
    private static string PixelRows(PixelImage src, Rectangle r, Point origin)
        => AiPixelView.Rows(src, r, origin)
           ?? throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_GetPixels_22896ED9D5,AiPixelView.LegendCodes.Length));

    private static string KindName(LayerKind kind) => kind switch
    {
        LayerKind.Part => "part",
        LayerKind.Tilemap => "tilemap",
        _ => "normal",
    };

    private static string DirectionName(TagDirection d) => d switch
    {
        TagDirection.Reverse => "reverse",
        TagDirection.PingPong => "pingpong",
        _ => "forward",
    };
}

/// <summary>AI 편집 범위(채팅의 "지금 그림만"): 이 문서만 고칠 수 있다. 잠긴 레이어는 범위와 관계없이 고치지 않는다.</summary>
public sealed record EditScope(SpriteProject Project);
