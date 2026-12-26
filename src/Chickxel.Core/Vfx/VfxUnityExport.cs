using System.Text;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Vfx;

/// <summary>
/// VFX → Unity 네이티브 파티클 에셋: 프리팹(맨 위 오브젝트 + 켜진 방출기마다 자식 ParticleSystem, 하위 방출 대상은 부모 시스템의 자식·Sub Emitter,
/// 리본은 자식 TrailRenderer), 그림마다 텍스처 PNG(점 필터·압축 없음), (그림, 섞기)마다 머티리얼, 꼬리·리본 머티리얼. 모두 <c>.meta</c>와 함께 쓰고
/// 이미 있는 <c>.meta</c>의 guid는 그대로 둔다(다시 내보내도 프리팹·머티리얼 참조가 끊기지 않음). 내용이 같으면 파일을 다시 쓰지 않는다.
/// <para>
/// 머티리얼은 내장 RP와 URP 모두에서 그려지는 내장 셰이더(조명 패스 없음 → URP의 SRPDefaultUnlit): 보통은 Sprites/Default, 더하기는 Mobile/Particles/Additive.
/// </para>
/// <para>
/// 효과 회전(<see cref="VfxSimulation.OriginRotation"/>)은 실행 중 값이라 내보낼 것이 없다: 프리팹(맨 위)을 돌리면 자식 모양·처음 속도·리본 자리가 함께 돈다
/// (모양·속도는 오브젝트 기준, 중력은 Force over Lifetime 월드 — 우리와 같음). 대상 그림(잔상) 방출기는 빠진다(<see cref="Notes"/>).
/// </para>
/// </summary>
public static partial class VfxUnityExport
{
    public const string PrefabExtension = ".prefab";

    /// <summary>Unity 내장 셰이더 Sprites/Default(알파 섞기, 정점 색 곱).</summary>
    private const string AlphaShader = "{fileID: 10753, guid: 0000000000000000f000000000000000, type: 0}";

    /// <summary>Unity 내장 셰이더 Mobile/Particles/Additive(SrcAlpha One, 정점 색 곱).</summary>
    private const string AdditiveShader = "{fileID: 10720, guid: 0000000000000000f000000000000000, type: 0}";

    /// <summary>프리팹에 넣을 텍스처 하나: VFX 그림(중심점 맞춰 덧댐), PNG 경로, Unity 시트 칸(가로×세로 = 프레임 수 — 빈 칸 없게 다시 늘어놓음).</summary>
    private sealed record TexOut(VfxTexture Source, string Png, int Columns, int Rows);

    /// <summary>머티리얼 하나: 경로, 그림(null = 꼬리·리본용 흰색), 섞기.</summary>
    private sealed record MatOut(string Path, TexOut? Texture, VfxBlend Blend);

    /// <summary>리본 하나(맨 위의 자식 TrailRenderer): 오브젝트 이름 = 경로.</summary>
    private sealed record RibbonOut(VfxEmitter Emitter, string Name);

    /// <summary>
    /// 프리팹 오브젝트 하나(방출기 하나): 오브젝트 이름·경로(fileID 계산용), 하위 방출 자식(있으면 한 개), 하위 방출 대상이면 부모가 정한 수·때.
    /// 같은 대상을 여러 부모가 가리키면 부모마다 복사본이 생긴다(Unity Sub Emitter는 부모의 자식이어야 함).
    /// </summary>
    private sealed record Node(VfxEmitter Emitter, int Index, string Name, string Path, List<Node> Children, int SubCount, VfxSubTrigger? Trigger)
    {
        public bool IsSub => Trigger is not null;
    }

    private sealed record Plan(string Prefab, string RootName, List<Node> Emitters, List<RibbonOut> Ribbons, string? Clip, List<TexOut> Textures, List<MatOut> Materials,
        Dictionary<VfxTexture, TexOut> TextureOf, Dictionary<(TexOut, VfxBlend), MatOut> MaterialOf, Dictionary<VfxBlend, MatOut> TrailOf);

    /// <summary>쓸 파일 경로(<c>.meta</c> 빼고): 프리팹, 텍스처 PNG, 머티리얼, (리본에 때가 있으면) 리본 애니메이션 클립.</summary>
    public static IReadOnlyList<string> OutputPaths(VfxEffect fx, string folder, string baseName) => Paths(MakePlan(fx, folder, baseName));

    private static List<string> Paths(Plan plan)
        => [plan.Prefab, .. plan.Textures.Select(t => t.Png), .. plan.Materials.Select(m => m.Path), .. plan.Clip is null ? Array.Empty<string>() : [plan.Clip]];

    /// <summary>
    /// 엔진으로 옮기며 달라지는 것: 대상 그림 방출기 빠짐, 거리 방출 때문에 월드 공간으로 바꿈, 월드 공간을 끈 리본도 월드에 자국(TrailRenderer).
    /// </summary>
    public static IReadOnlyList<VfxExportNote> Notes(VfxEffect fx)
    {
        var notes = new List<VfxExportNote>();
        foreach (var e in fx.Emitters)
        {
            if (!e.Enabled) continue;
            if (VfxExportShared.IsActor(e)) notes.Add(new(VfxExportNoteKind.ActorSkipped, e.Name));
            else if (e.Kind == VfxEmitterKind.Ribbon) { if (!e.WorldSpace) notes.Add(new(VfxExportNoteKind.RibbonWorldOnly, e.Name)); }
            else if (e.RateOverDistance > 0 && !e.WorldSpace && !fx.IsSubEmitterTarget(e)) notes.Add(new(VfxExportNoteKind.DistanceForcesWorld, e.Name));
        }
        return notes;
    }

    /// <summary>
    /// <paramref name="folder"/>(Unity 프로젝트 <c>Assets</c> 안의 폴더)에 <c>{baseName}.prefab</c>과 텍스처·머티리얼(이름 앞부분 = <paramref name="baseName"/>)을 쓴다.
    /// 돌려주는 목록은 <see cref="OutputPaths"/>와 같다.
    /// </summary>
    public static IReadOnlyList<string> Write(VfxEffect fx, string folder, string baseName)
    {
        var plan = MakePlan(fx, folder, baseName);
        Directory.CreateDirectory(folder);

        var texGuid = new Dictionary<TexOut, string>();
        foreach (var t in plan.Textures)
        {
            var sheet = UnitySheet(t);
            var metaPath = UnityMeta.GetMetaPath(t.Png);
            var guid = File.Exists(metaPath) && UnityMeta.TryRead(metaPath)?.Guid is { Length: 32 } g ? g : UnityMeta.NewGuid();
            WritePngIfChanged(sheet, t.Png);
            UnityAssetWriter.WriteIfChanged(metaPath, TextureMeta(guid, sheet.Width, sheet.Height));
            texGuid[t] = guid;
        }

        var matGuid = new Dictionary<MatOut, string>();
        foreach (var m in plan.Materials)
        {
            var guid = UnityAssetWriter.EnsureMeta(m.Path, g => UnityAssetWriter.NativeMeta(g, 2100000));
            UnityAssetWriter.WriteIfChanged(m.Path, MaterialYaml(Path.GetFileNameWithoutExtension(m.Path), m.Blend, m.Texture is null ? null : texGuid[m.Texture]));
            matGuid[m] = guid;
        }

        string? clipGuid = null;
        if (plan.Clip is not null)
        {
            clipGuid = UnityAssetWriter.EnsureMeta(plan.Clip, g => UnityAssetWriter.NativeMeta(g, 7400000));
            UnityAssetWriter.WriteIfChanged(plan.Clip, ClipYaml(fx, Path.GetFileNameWithoutExtension(plan.Clip), plan.Ribbons));
        }

        UnityAssetWriter.EnsureMeta(plan.Prefab, UnityAssetWriter.PrefabMeta);
        UnityAssetWriter.WriteIfChanged(plan.Prefab, PrefabYaml(fx, plan, matGuid, clipGuid));
        return Paths(plan);
    }

    // ───────────── 계획 ─────────────

    private static Plan MakePlan(VfxEffect fx, string folder, string baseName)
    {
        // 파일 이름(확장자 포함)이 겹치지 않게: 같은 이름의 그림 둘이면 뒤에 _2 ….
        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { baseName + PrefabExtension };
        string Unique(string stem, string ext)
        {
            var s = stem;
            for (int i = 2; !files.Add(s + ext); i++) s = stem + "_" + i;
            return Path.Combine(folder, s + ext);
        }

        var roots = new List<Node>();
        var ribbons = new List<RibbonOut>();
        var rootNames = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < fx.Emitters.Count; i++)
        {
            var e = fx.Emitters[i];
            if (!VfxExportShared.Exported(e)) continue;
            if (e.Kind == VfxEmitterKind.Ribbon)
            {
                ribbons.Add(new RibbonOut(e, UniqueName(rootNames, ObjectName(e.Name, "Ribbon"))));
                continue;
            }
            if (fx.IsSubEmitterTarget(e)) continue;
            var name = UniqueName(rootNames, ObjectName(e.Name, "Emitter"));
            roots.Add(BuildNode(fx, e, i, name, name, 0, null, [e]));
        }

        var textures = new List<TexOut>();
        var texOf = new Dictionary<VfxTexture, TexOut>();
        var materials = new List<MatOut>();
        var matOf = new Dictionary<(TexOut, VfxBlend), MatOut>();
        var trailOf = new Dictionary<VfxBlend, MatOut>();
        void Trail(VfxBlend blend)
        {
            if (trailOf.ContainsKey(blend)) return;
            var m = new MatOut(Unique(baseName + "_trail" + (blend == VfxBlend.Additive ? "_add" : ""), ".mat"), null, blend);
            trailOf[blend] = m;
            materials.Add(m);
        }
        foreach (var n in Flatten(roots))
        {
            var e = n.Emitter;
            var src = fx.ResolveTexture(e.Texture);
            if (!texOf.TryGetValue(src, out var to))
            {
                var tex = VfxExportShared.PivotCentred(src);
                var (cols, rows) = Layout(Math.Max(1, tex.FrameCount));
                to = new TexOut(tex, Unique(baseName + "_" + FileStem(src), ".png"), cols, rows);
                texOf[src] = to;
                textures.Add(to);
            }
            if (!matOf.ContainsKey((to, e.Blend)))
            {
                var texStem = Path.GetFileNameWithoutExtension(to.Png);
                var m = new MatOut(Unique(texStem + (e.Blend == VfxBlend.Additive ? "_add" : ""), ".mat"), to, e.Blend);
                matOf[(to, e.Blend)] = m;
                materials.Add(m);
            }
            if (e.Trail) Trail(e.Blend);
        }
        foreach (var r in ribbons) Trail(r.Emitter.Blend);
        string? clip = ribbons.Any(r => RibbonTimed(fx, r.Emitter)) ? Unique(baseName + "_ribbons", ".anim") : null;
        return new Plan(Path.Combine(folder, baseName + PrefabExtension), ObjectName(fx.Name, baseName), roots, ribbons, clip, textures, materials, texOf, matOf, trailOf);
    }

    private static Node BuildNode(VfxEffect fx, VfxEmitter e, int index, string name, string path, int subCount, VfxSubTrigger? trigger, List<VfxEmitter> chain)
    {
        var node = new Node(e, index, name, path, [], subCount, trigger);
        if (e.SubEmitter.Length > 0 && fx.FindEmitter(e.SubEmitter) is { Kind: VfxEmitterKind.Particles } target && VfxExportShared.Exported(target) && !chain.Contains(target))
        {
            var childName = ObjectName(target.Name, "Sub");
            node.Children.Add(BuildNode(fx, target, fx.Emitters.IndexOf(target), childName, path + "/" + childName,
                Math.Max(1, e.SubCount), e.SubTrigger, [.. chain, target]));
        }
        return node;
    }

    private static IEnumerable<Node> Flatten(IEnumerable<Node> nodes)
    {
        foreach (var n in nodes)
        {
            yield return n;
            foreach (var c in Flatten(n.Children)) yield return c;
        }
    }

    private static string UniqueName(HashSet<string> used, string name)
    {
        var s = name;
        for (int i = 1; !used.Add(s); i++) s = name + "_" + i;
        return s;
    }

    /// <summary>오브젝트 이름: 경로 구분자 '/'는 Unity 경로와 헷갈리지 않게 바꾼다.</summary>
    private static string ObjectName(string name, string fallback)
    {
        var s = name.Replace('/', '_').Trim();
        return s.Length == 0 ? fallback : s;
    }

    /// <summary>그림의 파일 이름 부분: 기본 그림은 <c>builtin:</c> 뒤, 넣은 그림은 이름(없으면 id). 파일 이름에 못 쓰는 글자는 '_'.</summary>
    private static string FileStem(VfxTexture t)
    {
        var s = t.Id.StartsWith(VfxBuiltinTextures.Prefix, StringComparison.Ordinal) ? t.Id[VfxBuiltinTextures.Prefix.Length..] : t.Name.Trim().Length > 0 ? t.Name.Trim() : t.Id;
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(s.Length);
        foreach (var c in s) sb.Append(Array.IndexOf(invalid, c) >= 0 || c == ' ' ? '_' : c);
        return sb.Length == 0 ? "texture" : sb.ToString();
    }

    /// <summary>프레임 <paramref name="n"/>개를 빈 칸 없이 담는 가로×세로(세로 = √n 이하의 가장 큰 약수 — 소수면 한 줄).</summary>
    private static (int Columns, int Rows) Layout(int n)
    {
        int rows = 1;
        for (int r = (int)Math.Sqrt(n); r >= 1; r--)
            if (n % r == 0) { rows = r; break; }
        return (n / rows, rows);
    }

    /// <summary>Unity용 시트: 프레임을 <see cref="TexOut.Columns"/>칸씩 왼쪽 위부터(Unity Texture Sheet Animation의 칸 차례와 같음).</summary>
    private static PixelImage UnitySheet(TexOut t)
    {
        var src = t.Source;
        int w = Math.Max(1, src.FrameWidth), h = Math.Max(1, src.FrameHeight), n = Math.Max(1, src.FrameCount);
        if (t.Columns == src.Columns && t.Rows == src.Rows && src.Sheet.Width == w * t.Columns && src.Sheet.Height == h * t.Rows) return src.Sheet;
        var sheet = new PixelImage(w * t.Columns, h * t.Rows);
        for (int i = 0; i < n; i++)
        {
            var f = src.Frame(i);
            int ox = i % t.Columns * w, oy = i / t.Columns * h;
            for (int y = 0; y < h; y++) Array.Copy(f.Pixels, y * w, sheet.Pixels, (oy + y) * sheet.Width + ox, w);
        }
        return sheet;
    }

    private static void WritePngIfChanged(PixelImage image, string path)
    {
        using var stream = new MemoryStream();
        PngIO.Save(image, stream);
        var bytes = stream.ToArray();
        if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes)) return;
        AtomicFile.Write(path, bytes);
    }

    // ───────────── 텍스처·머티리얼 ─────────────

    /// <summary>파티클 텍스처 메타: Default 종류(스프라이트 아님), 점 필터, 밉맵·압축 없음, 가장자리 Clamp, 알파 = 투명(Unity 6000.3 저장본의 꼴).</summary>
    private static string TextureMeta(string guid, int width, int height)
    {
        int max = UnityMeta.MaxTextureSizeFor(width, height);
        var sb = new StringBuilder(4096);
        void L(string s) => sb.Append(s).Append('\n');
        L("fileFormatVersion: 2");
        L($"guid: {guid}");
        L("TextureImporter:");
        L("  internalIDToNameTable: []");
        L("  externalObjects: {}");
        L("  serializedVersion: 13");
        L("  mipmaps:");
        L("    mipMapMode: 0");
        L("    enableMipMap: 0");
        L("    sRGBTexture: 1");
        L("    linearTexture: 0");
        L("    fadeOut: 0");
        L("    borderMipMap: 0");
        L("    mipMapsPreserveCoverage: 0");
        L("    alphaTestReferenceValue: 0.5");
        L("    mipMapFadeDistanceStart: 1");
        L("    mipMapFadeDistanceEnd: 3");
        L("  bumpmap:");
        L("    convertToNormalMap: 0");
        L("    externalNormalMap: 0");
        L("    heightScale: 0.25");
        L("    normalMapFilter: 0");
        L("    flipGreenChannel: 0");
        L("  isReadable: 0");
        L("  streamingMipmaps: 0");
        L("  streamingMipmapsPriority: 0");
        L("  vTOnly: 0");
        L("  ignoreMipmapLimit: 0");
        L("  grayScaleToAlpha: 0");
        L("  generateCubemap: 6");
        L("  cubemapConvolution: 0");
        L("  seamlessCubemap: 0");
        L("  textureFormat: 1");
        L($"  maxTextureSize: {max}");
        L("  textureSettings:");
        L("    serializedVersion: 2");
        L("    filterMode: 0");
        L("    aniso: 1");
        L("    mipBias: 0");
        L("    wrapU: 1");
        L("    wrapV: 1");
        L("    wrapW: 1");
        L("  nPOTScale: 0");
        L("  lightmap: 0");
        L("  compressionQuality: 50");
        L("  spriteMode: 0");
        L("  spriteExtrude: 1");
        L("  spriteMeshType: 1");
        L("  alignment: 0");
        L("  spritePivot: {x: 0.5, y: 0.5}");
        L("  spritePixelsToUnits: 100");
        L("  spriteBorder: {x: 0, y: 0, z: 0, w: 0}");
        L("  spriteGenerateFallbackPhysicsShape: 1");
        L("  alphaUsage: 1");
        L("  alphaIsTransparency: 1");
        L("  spriteTessellationDetail: -1");
        L("  textureType: 0");
        L("  textureShape: 1");
        L("  singleChannelComponent: 0");
        L("  flipbookRows: 1");
        L("  flipbookColumns: 1");
        L("  maxTextureSizeSet: 0");
        L("  compressionQualitySet: 0");
        L("  textureFormatSet: 0");
        L("  ignorePngGamma: 0");
        L("  applyGammaDecoding: 0");
        L("  swizzle: 50462976");
        L("  cookieLightType: 0");
        L("  platformSettings:");
        foreach (var target in new[] { "DefaultTexturePlatform", "Standalone" })
        {
            bool def = target == "DefaultTexturePlatform";
            L("  - serializedVersion: 4");
            L($"    buildTarget: {target}");
            L($"    maxTextureSize: {max}");
            L("    resizeAlgorithm: 0");
            L("    textureFormat: -1");
            L($"    textureCompression: {(def ? 0 : 1)}");
            L("    compressionQuality: 50");
            L("    crunchedCompression: 0");
            L("    allowsAlphaSplitting: 0");
            L("    overridden: 0");
            L("    ignorePlatformSupport: 0");
            L("    androidETC2FallbackOverride: 0");
            L("    forceMaximumCompressionQuality_BC6H_BC7: 0");
        }
        L("  spriteSheet:");
        L("    serializedVersion: 2");
        L("    sprites: []");
        L("    outline: []");
        L("    customData: ");
        L("    physicsShape: []");
        L("    bones: []");
        L("    spriteID: ");
        L("    internalID: 0");
        L("    vertices: []");
        L("    indices: ");
        L("    edges: []");
        L("    weights: []");
        L("    secondaryTextures: []");
        L("    spriteCustomMetadata:");
        L("      entries: []");
        L("    nameFileIdTable: {}");
        L("  mipmapLimitGroupName: ");
        L("  pSDRemoveMatte: 0");
        L("  userData: ");
        L("  assetBundleName: ");
        L("  assetBundleVariant: ");
        return sb.ToString();
    }

    /// <summary>머티리얼 YAML(Unity 6000.3이 저장한 꼴). <paramref name="textureGuid"/>가 없으면 흰색(꼬리).</summary>
    private static string MaterialYaml(string name, VfxBlend blend, string? textureGuid)
    {
        var sb = new StringBuilder(1024);
        void L(string s) => sb.Append(s).Append('\n');
        string tex = textureGuid is null ? "{fileID: 0}" : $"{{fileID: 2800000, guid: {textureGuid}, type: 3}}";
        bool add = blend == VfxBlend.Additive;
        L("%YAML 1.1");
        L("%TAG !u! tag:unity3d.com,2011:");
        L("--- !u!21 &2100000");
        L("Material:");
        L("  serializedVersion: 8");
        L("  m_ObjectHideFlags: 0");
        L("  m_CorrespondingSourceObject: {fileID: 0}");
        L("  m_PrefabInstance: {fileID: 0}");
        L("  m_PrefabAsset: {fileID: 0}");
        L($"  m_Name: {MiniYaml.QuoteIfNeeded(name)}");
        L($"  m_Shader: {(add ? AdditiveShader : AlphaShader)}");
        L("  m_Parent: {fileID: 0}");
        L("  m_ModifiedSerializedProperties: 0");
        L("  m_ValidKeywords: []");
        L("  m_InvalidKeywords: []");
        L("  m_LightmapFlags: 4");
        L("  m_EnableInstancingVariants: 0");
        L("  m_DoubleSidedGI: 0");
        L("  m_CustomRenderQueue: -1");
        L("  stringTagMap: {}");
        L("  disabledShaderPasses: []");
        L("  m_LockedProperties: ");
        L("  m_SavedProperties:");
        L("    serializedVersion: 3");
        L("    m_TexEnvs:");
        if (!add)
        {
            L("    - _AlphaTex:");
            L("        m_Texture: {fileID: 0}");
            L("        m_Scale: {x: 1, y: 1}");
            L("        m_Offset: {x: 0, y: 0}");
        }
        L("    - _MainTex:");
        L($"        m_Texture: {tex}");
        L("        m_Scale: {x: 1, y: 1}");
        L("        m_Offset: {x: 0, y: 0}");
        L("    m_Ints: []");
        if (add)
        {
            L("    m_Floats: []");
            L("    m_Colors: []");
        }
        else
        {
            L("    m_Floats:");
            L("    - PixelSnap: 0");
            L("    - _EnableExternalAlpha: 0");
            L("    m_Colors:");
            L("    - _Color: {r: 1, g: 1, b: 1, a: 1}");
            L("    - _Flip: {r: 1, g: 1, b: 1, a: 1}");
            L("    - _RendererColor: {r: 1, g: 1, b: 1, a: 1}");
        }
        L("  m_BuildTextureStacks: []");
        L("  m_AllowLocking: 1");
        return sb.ToString();
    }

    // ───────────── 프리팹 ─────────────

    private static string PrefabYaml(VfxEffect fx, Plan plan, Dictionary<MatOut, string> matGuid, string? clipGuid)
    {
        var sb = new StringBuilder(1 << 18);
        sb.Append("%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n");
        var rootComponents = new List<long> { Id("transform", ""), Id("system", ""), Id("renderer", "") };
        if (clipGuid is not null) rootComponents.Add(Id("animation", ""));
        var rootBody = RootSystemYaml(fx, "") + (clipGuid is null ? "" : AnimationYaml("", clipGuid));
        WriteObject(sb, plan.RootName, "", null, [.. plan.Emitters.Select(n => n.Path), .. plan.Ribbons.Select(r => r.Name)], 0, (0, 0), rootComponents, rootBody);
        foreach (var n in plan.Emitters) WriteEmitterObject(sb, fx, plan, matGuid, n, "");
        double u = 1.0 / Math.Max(1, fx.PixelsPerUnit);
        foreach (var r in plan.Ribbons)
        {
            var e = r.Emitter;
            WriteObject(sb, r.Name, r.Name, "", [], 0, (e.Shape.OffsetX * u, e.Shape.OffsetY * u), [Id("transform", r.Name), Id("trail", r.Name)],
                RibbonYaml(fx, r, matGuid[plan.TrailOf[e.Blend]], plan.Clip is not null && RibbonTimed(fx, e)));
        }
        return sb.ToString();
    }

    private static void WriteEmitterObject(StringBuilder sb, VfxEffect fx, Plan plan, Dictionary<MatOut, string> matGuid, Node n, string parentPath)
    {
        var e = n.Emitter;
        var texOut = plan.TextureOf[fx.ResolveTexture(e.Texture)];
        var mat = matGuid[plan.MaterialOf[(texOut, e.Blend)]];
        string? trail = e.Trail ? matGuid[plan.TrailOf[e.Blend]] : null;
        WriteObject(sb, n.Name, n.Path, parentPath, [.. n.Children.Select(c => c.Path)], ChildRotation(e), (0, 0),
            [Id("transform", n.Path), Id("system", n.Path), Id("renderer", n.Path)], EmitterSystemYaml(fx, n, texOut, mat, trail));
        foreach (var c in n.Children) WriteEmitterObject(sb, fx, plan, matGuid, c, n.Path);
    }

    /// <summary>
    /// 오브젝트 하나(GameObject + Transform + <paramref name="components"/>의 나머지 — 그 문서들은 <paramref name="body"/>). <paramref name="rotationZ"/>는 z축 회전(도),
    /// <paramref name="position"/>은 부모 기준 자리(유닛).
    /// </summary>
    private static void WriteObject(StringBuilder sb, string name, string path, string? parentPath, IReadOnlyList<string> childPaths, double rotationZ,
        (double X, double Y) position, IReadOnlyList<long> components, string body)
    {
        void L(string s) => sb.Append(s).Append('\n');
        long go = Id("go", path), tr = Id("transform", path);
        L($"--- !u!1 &{go}");
        L("GameObject:");
        L("  m_ObjectHideFlags: 0");
        L("  m_CorrespondingSourceObject: {fileID: 0}");
        L("  m_PrefabInstance: {fileID: 0}");
        L("  m_PrefabAsset: {fileID: 0}");
        L("  serializedVersion: 6");
        L("  m_Component:");
        foreach (var c in components) L($"  - component: {{fileID: {c}}}");
        L("  m_Layer: 0");
        L($"  m_Name: {MiniYaml.QuoteIfNeeded(name)}");
        L("  m_TagString: Untagged");
        L("  m_Icon: {fileID: 0}");
        L("  m_NavMeshLayer: 0");
        L("  m_StaticEditorFlags: 0");
        L("  m_IsActive: 1");
        L($"--- !u!4 &{tr}");
        L("Transform:");
        L("  m_ObjectHideFlags: 0");
        L("  m_CorrespondingSourceObject: {fileID: 0}");
        L("  m_PrefabInstance: {fileID: 0}");
        L("  m_PrefabAsset: {fileID: 0}");
        L($"  m_GameObject: {{fileID: {go}}}");
        L("  serializedVersion: 2");
        double half = rotationZ * Math.PI / 360;
        L($"  m_LocalRotation: {{x: 0, y: 0, z: {F(Math.Sin(half))}, w: {F(Math.Cos(half))}}}");
        L($"  m_LocalPosition: {V3(position.X, position.Y, 0)}");
        L("  m_LocalScale: {x: 1, y: 1, z: 1}");
        L("  m_ConstrainProportionsScale: 0");
        if (childPaths.Count == 0) L("  m_Children: []");
        else
        {
            L("  m_Children:");
            foreach (var c in childPaths) L($"  - {{fileID: {Id("transform", c)}}}");
        }
        L($"  m_Father: {{fileID: {(parentPath is null ? 0 : Id("transform", parentPath))}}}");
        L($"  m_LocalEulerAnglesHint: {{x: 0, y: 0, z: {F(rotationZ)}}}");
        sb.Append(body);
    }

    /// <summary>오브젝트 fileID: 경로·종류에서 계산(FNV-1a 64비트, 양수) — 다시 내보내도 같아 씬의 프리팹 인스턴스 수정이 유지된다.</summary>
    private static long Id(string kind, string path)
    {
        ulong h = 14695981039346656037UL;
        foreach (var b in Encoding.UTF8.GetBytes("vfx\n" + kind + "\n" + path))
        {
            h ^= b;
            h *= 1099511628211UL;
        }
        return (long)(h & 0x3FFFFFFFFFFFFFFFUL) | 0x1000000000L;
    }

    private static YamlTemplate NewSystem(string path)
    {
        var t = new YamlTemplate(TemplateText.Value);
        t.Replace("$PS$", Id("system", path).ToString(System.Globalization.CultureInfo.InvariantCulture));
        t.Replace("$RENDERER$", Id("renderer", path).ToString(System.Globalization.CultureInfo.InvariantCulture));
        t.Replace("$GO$", Id("go", path).ToString(System.Globalization.CultureInfo.InvariantCulture));
        return t;
    }

    /// <summary>
    /// 맨 위 오브젝트의 ParticleSystem: 방출·모양·렌더러를 끈 빈 시스템(길이·반복만 효과와 같게). 그래서 맨 위에서 Play/Stop/Simulate를 부르면
    /// 자식 방출기 모두가 함께 움직인다(Unity 기본 withChildren).
    /// </summary>
    private static string RootSystemYaml(VfxEffect fx, string path)
    {
        var t = NewSystem(path);
        t.Set("ParticleSystem.lengthInSec", Math.Max(0.05, fx.Duration));
        t.Set("ParticleSystem.looping", fx.Loop);
        t.Set("ParticleSystem.scalingMode", 0);
        t.Set("ParticleSystem.ShapeModule.enabled", false);
        t.Set("ParticleSystem.EmissionModule.enabled", false);
        t.Set("ParticleSystemRenderer.m_Enabled", false);
        return t.ToString();
    }
}
