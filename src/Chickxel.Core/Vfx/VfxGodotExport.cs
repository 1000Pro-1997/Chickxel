using System.Globalization;
using System.Text;
using Chickxel.Core.Animation;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Vfx;

// Godot 4.3+ 씬(.tscn): 맨 위 Node2D {효과 이름} 아래 방출기마다 GPUParticles2D(ParticleProcessMaterial 내장), 그림 PNG는 씬 옆.
// Godot 2D는 y 아래·화면 시계 방향이라 y와 각도를 뒤집는다(우리 y 위·반시계 +).
// Godot 노드에는 시작 지연·순간 방출 목록이 없어 AnimationPlayer 메서드 트랙으로 때를 맞춘다:
//  - 초당 방출 노드: Delay + 1/Rate(우리 첫 파티클 때)에 set_emitting(true), 한 번 효과면 Delay + Duration에 set_emitting(false).
//    (되풀이 효과에서 켜는 때가 "loop" 안에 들어가면 바퀴마다 다시 켜지만 이미 켜져 있어 아무 일도 없음)
//  - 순간 방출: 하나마다 one_shot·explosiveness 1 노드를 따로 두고 Delay + Time(+ 바퀴 × Duration)에 restart().
//    restart()는 살아 있는 파티클을 지우므로, 되풀이 효과에서 수명이 Duration보다 길면 노드를 여러 벌 두고 바퀴마다 돌려 쓴다.
//  - 되풀이 효과에 Delay가 있으면 애니메이션 "start"(가장 긴 Delay까지, 한 번)가 끝나고 "loop"(Duration × 벌 수, 되풀이)로 넘어간다
//    (Unity처럼 Delay는 처음 한 번만 — 방출기마다 바퀴의 시작이 Delay만큼 어긋난 채 되풀이).
//  - 한 번 효과는 애니메이션 "play" 하나(다시 틀면 처음부터 같게 재생).
// 하위 방출: Death = 부모 노드마다 대상 노드 한 벌(sub_emitter, At End, 대상은 emitting = false — Godot 대상은 부모 하나만 받을 수 있음).
//  Birth = Godot 4.3에 "태어날 때" 모드가 없어 대상이 부모의 방출(모양·때·수 × SubCount)을 그대로 따라 하는 노드로 낸다
//  (같은 자리 분포·같은 때, 다만 부모 파티클과 한 자리에 모이지 않고 모양 안 따로따로).
public static partial class VfxGodotExport
{
    public const string SceneExtension = ".tscn";
    private const string PngExtension = ".png";
    private const string PlayerName = "AnimationPlayer";
    /// <summary>파티클 처리 고정 프레임(우리 시뮬레이션의 작은 걸음 ≤ 1/60초와 같게).</summary>
    private const int FixedFps = 60;
    /// <summary>되풀이 효과에서 순간 방출 노드를 돌려 쓰는 최대 벌 수.</summary>
    private const int MaxBurstCopies = 8;

    /// <summary>쓸 파일: <c>{base}.tscn</c> + 그림 PNG(방출기가 쓰는 그림마다, 꼬리 띠 그림).</summary>
    public static IReadOnlyList<string> OutputPaths(VfxEffect fx, string folder, string baseName)
    {
        var plan = Build(fx, folder, baseName);
        return [plan.ScenePath, .. plan.Textures.Select(t => t.Path)];
    }

    /// <summary>씬과 그림을 쓴다(내용이 같으면 다시 쓰지 않음 — Godot가 다시 가져오지 않게). 쓴 파일 경로들.</summary>
    public static IReadOnlyList<string> Write(VfxEffect fx, string folder, string baseName)
    {
        var plan = Build(fx, folder, baseName);
        Directory.CreateDirectory(folder);
        foreach (var t in plan.Textures) WritePngIfChanged(t.Make(), t.Path);
        UnityAssetWriter.WriteIfChanged(plan.ScenePath, Scene(fx, plan));
        return [plan.ScenePath, .. plan.Textures.Select(t => t.Path)];
    }

    // ───────────── 계획 ─────────────

    /// <summary>GPUParticles2D 노드 하나.</summary>
    private sealed class Node
    {
        public string Name = "";
        /// <summary>움직임·모양새(그림·색·크기·수명)를 따르는 방출기.</summary>
        public VfxEmitter Look = null!;
        /// <summary>태어나는 자리(Birth 하위 방출이면 부모의 모양).</summary>
        public VfxShape Shape = null!;
        /// <summary>노드 자리(Godot 좌표) — 모양 중심(지름 가속·돌림 가속·바깥 속력의 중심).</summary>
        public double X, Y;
        public bool Local;
        public int Amount = 1;
        public double AmountRatio = 1;
        public bool Burst;
        public Node? Sub;
        public int SubCount;
        /// <summary>Death 하위 방출 대상 한 벌(스스로 방출하지 않음 — 자리는 부모 파티클에서 옴).</summary>
        public bool SubTarget;
        /// <summary>리본: GPUParticles2D 대신 Line2D(+ 지나온 자리를 적는 스크립트).</summary>
        public bool Ribbon;
    }

    private sealed record Event(double Time, Node Node, string Method, string Args);

    private sealed record TextureFile(string Path, int Columns, int Rows, int Frames, Func<PixelImage> Make);

    private sealed class Plan
    {
        public string ScenePath = "";
        public List<TextureFile> Textures = [];
        public Dictionary<string, TextureFile> TextureByKey = [];
        public List<Node> Nodes = [];
        public List<Event> Events = [];
        /// <summary>되풀이 효과: 순간 방출 노드 벌 수(애니메이션 "loop" = Duration × 이 수).</summary>
        public int Copies = 1;
        /// <summary>되풀이 효과: 애니메이션 "start" 길이(가장 긴 Delay, 0이면 없음).</summary>
        public double Start;
    }

    private static Plan Build(VfxEffect fx, string folder, string baseName)
    {
        var plan = new Plan { ScenePath = Path.Combine(folder, baseName + SceneExtension) };
        var usedNames = new HashSet<string>(StringComparer.Ordinal) { PlayerName };
        var usedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        double d = fx.Duration;
        var order = fx.Emitters.Select((e, i) => (e, i)).Where(t => VfxExportShared.Exported(t.e)).OrderBy(t => t.e.Order).ThenBy(t => t.i).Select(t => t.e).ToList();
        VfxEmitter? Target(VfxEmitter p) => p.SubEmitter.Length > 0 && fx.FindEmitter(p.SubEmitter) is { Kind: VfxEmitterKind.Particles } t && VfxExportShared.Exported(t) && t != p ? t : null;
        List<VfxBurst> Bursts(VfxEmitter e) => e.Bursts.Where(b => b.Time < d && b.Count > 0).ToList();

        // 스스로 방출하는 방출기(하위 방출 대상이 아님)와 Birth 대상(부모의 방출을 따라 함). 리본은 따로(Line2D).
        var sources = order.Where(e => e.Kind == VfxEmitterKind.Particles && !fx.IsSubEmitterTarget(e)).ToList();
        var schedules = new List<(VfxEmitter Source, VfxEmitter Look, int Mult)>();
        foreach (var e in sources) schedules.Add((e, e, 1));
        foreach (var p in sources)
            if (Target(p) is { } t && p.SubTrigger == VfxSubTrigger.Birth) schedules.Add((p, t, p.SubCount));

        if (fx.Loop)
        {
            var withBursts = schedules.Where(s => Bursts(s.Source).Count > 0).ToList();
            plan.Copies = withBursts.Count == 0 ? 1
                : Math.Clamp(withBursts.Max(s => (int)Math.Ceiling(s.Look.Lifetime.Max / d - 1e-9)), 1, MaxBurstCopies);
            plan.Start = schedules.Where(s => SourceRate(s.Source) > 0 || Bursts(s.Source).Count > 0).Select(s => s.Source.Delay).DefaultIfEmpty(0).Max();
        }

        // 방출기마다 노드(모양새를 따르는 방출기 차례 — 그리는 차례)
        var byLook = order.ToDictionary(e => e, _ => new List<Node>());
        string Name(string s) => ProjectExport.Unique(usedNames, AnimEngineExport.GodotName(s));
        foreach (var e in order.Where(e => e.Kind == VfxEmitterKind.Ribbon))
            byLook[e].Add(new Node { Name = Name(e.Name), Look = e, Shape = e.Shape, X = e.Shape.OffsetX, Y = -e.Shape.OffsetY, Local = !e.WorldSpace, Ribbon = true });
        foreach (var (src, look, mult) in schedules)
        {
            var list = byLook[look];
            string stem = look == src ? look.Name : $"{look.Name} ({src.Name})";
            Node Make(string name) => new()
            {
                Name = Name(name), Look = look, Shape = src.Shape, X = src.Shape.OffsetX, Y = -src.Shape.OffsetY, Local = !look.WorldSpace,
            };
            double rate = SourceRate(src) * mult;
            // 우리는 첫 파티클을 1/Rate 뒤에 내고 Godot는 켜자마자 내므로 1/Rate 늦게 켠다(Birth는 부모가 처음 태어날 때)
            double first = src.Delay + 1 / SourceRate(src);
            if (rate > 0 && (fx.Loop || first <= src.Delay + d + 1e-9))
            {
                var n = Make(stem);
                double want = rate * look.Lifetime.Max;
                n.Amount = Math.Clamp((int)Math.Ceiling(want - 1e-9), 1, look.MaxParticles);
                n.AmountRatio = Math.Min(1, want / n.Amount);
                list.Add(n);
                plan.Events.Add(new(first, n, "set_emitting", "true"));
                // 한 번 효과: Duration 끝(그때 나는 것까지 — 반 간격 뒤)에 끔
                if (!fx.Loop) plan.Events.Add(new(src.Delay + d + 0.5 / rate, n, "set_emitting", "false"));
            }
            var bursts = Bursts(src);
            for (int i = 0; i < bursts.Count; i++)
            {
                var b = bursts[i];
                int copies = fx.Loop ? plan.Copies : 1;
                var nodes = new Node[copies];
                for (int c = 0; c < copies; c++)
                {
                    var n = nodes[c] = Make(copies == 1 ? $"{stem} Burst {i + 1}" : $"{stem} Burst {i + 1}-{c + 1}");
                    n.Burst = true;
                    n.Amount = Math.Clamp((int)Math.Min((long)b.Count * mult, int.MaxValue), 1, look.MaxParticles);
                    list.Add(n);
                }
                if (!fx.Loop)
                {
                    plan.Events.Add(new(src.Delay + b.Time, nodes[0], "restart", ""));
                    continue;
                }
                double end = plan.Start + copies * d;
                for (int k = 0; ; k++)
                {
                    double t = src.Delay + b.Time + k * d;
                    if (t >= end - 1e-9) break;
                    plan.Events.Add(new(t, nodes[k % copies], "restart", ""));
                }
            }
        }

        // Death 하위 방출: 부모 노드마다 대상 한 벌(부모와 같은 자리·같은 좌표계 — 하위 파티클 자리가 부모 좌표계로 넘어옴)
        foreach (var p in sources)
        {
            if (Target(p) is not { } t || p.SubTrigger != VfxSubTrigger.Death) continue;
            foreach (var parent in byLook[p].ToList())
            {
                // 필요한 수: 부모가 초당 사라지는 수 × SubCount × 대상 수명(순간 방출이면 부모 수 × SubCount)
                double deaths = parent.Burst ? parent.Amount : parent.Amount * parent.AmountRatio / p.Lifetime.Max * t.Lifetime.Max;
                var sub = new Node
                {
                    Name = Name($"{t.Name} ({parent.Name})"), Look = t, SubTarget = true, Shape = t.Shape, X = parent.X, Y = parent.Y, Local = parent.Local,
                    Amount = Math.Clamp((int)Math.Ceiling(Math.Min(deaths * p.SubCount, int.MaxValue) - 1e-9), Math.Min(p.SubCount, t.MaxParticles), t.MaxParticles),
                };
                parent.Sub = sub;
                parent.SubCount = p.SubCount;
                byLook[t].Add(sub);
            }
        }
        foreach (var e in order) plan.Nodes.AddRange(byLook[e]);

        // 그림
        foreach (var n in plan.Nodes)
        {
            if (n.Ribbon) continue;
            var e = n.Look;
            string key = e.Trail ? "trail\n" + e.Name : (e.AlignToVelocity ? "aligned\n" : "sprite\n") + e.Texture;
            if (plan.TextureByKey.ContainsKey(key)) continue;
            string stem = e.Trail ? $"{e.Name}_trail" : TextureStem(fx, e.Texture) + (e.AlignToVelocity ? "_aligned" : "");
            string file = ProjectExport.Unique(usedFiles, baseName + "_" + ProjectExport.CleanFileName(stem));
            var path = Path.Combine(folder, file + PngExtension);
            plan.TextureByKey[key] = e.Trail ? TrailTexture(path, e) : SpriteTexture(path, VfxExportShared.PivotCentred(fx.ResolveTexture(e.Texture)), e.AlignToVelocity);
            plan.Textures.Add(plan.TextureByKey[key]);
        }
        return plan;
    }

    /// <summary>초당 방출(최대 수로 막히면 그만큼 — 살아 있는 수 ≤ MaxParticles). Godot 미리보기(<see cref="VfxLook.Godot"/>)도 같은 값으로 방출한다.</summary>
    internal static double SourceRate(VfxEmitter e) => SourceRate(e, e.Rate);

    /// <summary>초당 <paramref name="rate"/>개를 최대 수로 막은 값.</summary>
    internal static double SourceRate(VfxEmitter e, double rate) => Math.Min(rate, e.MaxParticles / e.Lifetime.Max);

    /// <summary>
    /// Godot에는 움직인 거리로 방출이 없어 애니메이션 내보내기는 붙는 점이 움직인 평균 빠르기(<paramref name="speed"/> px/초)만큼 거리 방출을 초당 방출로 더한다
    /// (거의 서 있으면 그대로). 내보내기와 Godot 미리보기가 같이 쓴다.
    /// </summary>
    internal static double DistanceTimeRate(VfxEmitter e, double speed) => speed > 1e-6 ? e.Rate + e.RateOverDistance * speed : e.Rate;

    /// <summary>Godot radial_velocity로 내는 바깥 속력(늘 바깥으로 밂): 점 모양과 죽을 때 하위 방출 대상은 0(Godot는 중심에서 무작위 방향이라).</summary>
    internal static VfxRange RadialVelocity(VfxEmitter look, VfxShape shape, bool subTarget)
        => subTarget || shape.Kind == VfxShapeKind.Point ? new VfxRange(0) : look.RadialSpeed;

    private static string TextureStem(VfxEffect fx, string id)
    {
        if (id.StartsWith(VfxBuiltinTextures.Prefix, StringComparison.Ordinal) && VfxBuiltinTextures.Get(id) is not null)
            return id[VfxBuiltinTextures.Prefix.Length..];
        if (fx.Textures.FirstOrDefault(t => t.Id == id) is { } tex) return tex.Name.Length > 0 ? tex.Name : tex.Id;
        return VfxBuiltinTextures.Dot[VfxBuiltinTextures.Prefix.Length..];
    }

    private static TextureFile TextureOf(Plan plan, VfxEmitter e)
        => plan.TextureByKey[e.Trail ? "trail\n" + e.Name : (e.AlignToVelocity ? "aligned\n" : "sprite\n") + e.Texture];

    // ───────────── 씬 ─────────────

    private static string Scene(VfxEffect fx, Plan plan)
    {
        var res = new Resources();
        var ext = new StringBuilder();
        var textureIds = new Dictionary<TextureFile, string>();
        for (int i = 0; i < plan.Textures.Count; i++)
        {
            var t = plan.Textures[i];
            string id = (i + 1).ToString(CultureInfo.InvariantCulture) + "_tex";
            textureIds[t] = id;
            ext.Append(CultureInfo.InvariantCulture,
                $"[ext_resource type=\"Texture2D\" path={ProjectExport.GodotString(ProjectExport.GodotPath(plan.ScenePath, t.Path))} id=\"{id}\"]\n");
        }

        var rect = VisibilityRect(fx);
        var nodes = new StringBuilder();
        string root = AnimEngineExport.GodotName(fx.Name);
        nodes.Append(CultureInfo.InvariantCulture, $"[node name={ProjectExport.GodotString(root)} type=\"Node2D\"]\n");
        // 픽셀 그대로(Nearest — 자식이 물려받음)
        nodes.Append("texture_filter = 1\n\n");
        foreach (var n in plan.Nodes)
        {
            var e = n.Look;
            if (n.Ribbon)
            {
                RibbonNode(nodes, res, fx, n);
                continue;
            }
            var tex = TextureOf(plan, e);
            nodes.Append(CultureInfo.InvariantCulture, $"[node name={ProjectExport.GodotString(n.Name)} type=\"GPUParticles2D\" parent=\".\"]\n");
            if (e.Trail) nodes.Append("texture_filter = 2\n"); // 꼬리 띠: 가늘어지는 끝을 부드럽게
            if (CanvasMaterial(res, e, tex) is { } canvas) nodes.Append("material = SubResource(\"").Append(canvas).Append("\")\n");
            if (n.X != 0 || n.Y != 0) nodes.Append("position = ").Append(V2(n.X, n.Y)).Append('\n');
            // 켜는 것은 모두 AnimationPlayer가 함(편집기에서는 AnimationPlayer를 재생해 미리 봄)
            nodes.Append("emitting = false\n");
            nodes.Append(CultureInfo.InvariantCulture, $"amount = {n.Amount}\n");
            if (n.AmountRatio < 1) nodes.Append("amount_ratio = ").Append(Num(n.AmountRatio)).Append('\n');
            if (n.Sub is { } sub) nodes.Append("sub_emitter = NodePath(").Append(ProjectExport.GodotString("../" + sub.Name)).Append(")\n");
            nodes.Append("process_material = SubResource(\"").Append(ProcessMaterial(res, n, tex)).Append("\")\n");
            nodes.Append("texture = ExtResource(\"").Append(textureIds[tex]).Append("\")\n");
            nodes.Append("lifetime = ").Append(Num(e.Lifetime.Max)).Append('\n');
            if (n.Burst)
            {
                nodes.Append("one_shot = true\n");
                nodes.Append("explosiveness = 1.0\n");
            }
            nodes.Append(CultureInfo.InvariantCulture, $"fixed_fps = {FixedFps}\n");
            nodes.Append(CultureInfo.InvariantCulture,
                $"visibility_rect = Rect2({Num(rect.X - n.X)}, {Num(rect.Y - n.Y)}, {Num(rect.W)}, {Num(rect.H)})\n");
            if (n.Local) nodes.Append("local_coords = true\n");
            if (e.Trail)
            {
                nodes.Append("trail_enabled = true\n");
                nodes.Append("trail_lifetime = ").Append(Num(e.TrailLifetime)).Append('\n');
            }
            nodes.Append('\n');
        }

        // 때: AnimationPlayer
        var anims = Animations(fx, plan);
        if (anims.Count > 0)
        {
            var ids = anims.Select(a => (a.Name, Id: res.Add("Animation", a.Body))).ToList();
            var lib = new StringBuilder("_data = {\n")
                .AppendJoin(",\n", ids.Select(a => $"{ProjectExport.GodotString(a.Name)}: SubResource(\"{a.Id}\")"))
                .Append("\n}\n");
            string libId = res.Add("AnimationLibrary", lib.ToString());
            nodes.Append(CultureInfo.InvariantCulture, $"[node name=\"{PlayerName}\" type=\"AnimationPlayer\" parent=\".\"]\n");
            nodes.Append("libraries = {\n\"\": SubResource(\"").Append(libId).Append("\")\n}\n");
            nodes.Append("autoplay = ").Append(ProjectExport.GodotString(anims[0].Name)).Append('\n');
            if (anims.Count > 1) nodes.Append("next/start = &\"loop\"\n");
        }

        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture, $"[gd_scene load_steps={plan.Textures.Count + res.Count + 1} format=3]\n\n");
        if (ext.Length > 0) sb.Append(ext).Append('\n');
        sb.Append(res.Text);
        sb.Append(nodes);
        return sb.ToString();
    }

    /// <summary>애니메이션들(첫 것이 자동 재생): 한 번 효과 "play", 되풀이 "loop"(Delay가 있으면 앞에 "start").</summary>
    private static List<(string Name, string Body)> Animations(VfxEffect fx, Plan plan)
    {
        var list = new List<(string, string)>();
        if (plan.Events.Count == 0) return list;
        if (!fx.Loop)
        {
            double last = plan.Events.Max(e => e.Time);
            list.Add(("play", Animation("play", Math.Max(fx.Duration, last + 0.1), false, plan.Events)));
            return list;
        }
        double loopLength = fx.Duration * plan.Copies;
        var start = plan.Events.Where(e => e.Time < plan.Start - 1e-9).ToList();
        var loop = plan.Events.Where(e => e.Time >= plan.Start - 1e-9).Select(e => e with { Time = Math.Max(0, e.Time - plan.Start) % loopLength }).ToList();
        if (plan.Start > 0) list.Add(("start", Animation("start", plan.Start, false, start)));
        list.Add(("loop", Animation("loop", loopLength, true, loop)));
        return list;
    }

    /// <summary>Animation 리소스 본문: 노드마다 메서드 트랙 하나(set_emitting·restart).</summary>
    private static string Animation(string name, double length, bool loop, List<Event> events)
    {
        var sb = new StringBuilder();
        sb.Append("resource_name = ").Append(ProjectExport.GodotString(name)).Append('\n');
        sb.Append("length = ").Append(Num(length)).Append('\n');
        if (loop) sb.Append("loop_mode = 1\n");
        int track = 0;
        foreach (var group in events.GroupBy(e => e.Node))
        {
            var keys = group.OrderBy(e => e.Time).ToList();
            string T(string field) => $"tracks/{track.ToString(CultureInfo.InvariantCulture)}/{field}";
            sb.Append(T("type")).Append(" = \"method\"\n");
            sb.Append(T("imported")).Append(" = false\n");
            sb.Append(T("enabled")).Append(" = true\n");
            sb.Append(T("path")).Append(" = NodePath(").Append(ProjectExport.GodotString(group.Key.Name)).Append(")\n");
            sb.Append(T("interp")).Append(" = 1\n");
            sb.Append(T("loop_wrap")).Append(" = true\n");
            sb.Append(T("keys")).Append(" = {\n");
            sb.Append("\"times\": PackedFloat32Array(").AppendJoin(", ", keys.Select(k => Num(k.Time))).Append("),\n");
            sb.Append("\"transitions\": PackedFloat32Array(").AppendJoin(", ", keys.Select(_ => "1.0")).Append("),\n");
            sb.Append("\"values\": [").AppendJoin(", ", keys.Select(k => $"{{\n\"args\": [{k.Args}],\n\"method\": &\"{k.Method}\"\n}}")).Append("]\n");
            sb.Append("}\n");
            track++;
        }
        return sb.ToString();
    }

    /// <summary>
    /// 그릴 범위(Godot 좌표, 효과 원점 기준): 우리 시뮬레이션으로 잰 범위 + 여유(무작위가 달라 넘칠 수 있어 25% + 16px).
    /// 화면 밖 판정에만 쓰므로 넉넉하게.
    /// </summary>
    private static (double X, double Y, double W, double H) VisibilityRect(VfxEffect fx)
    {
        double delay = fx.Emitters.Where(e => e.Enabled).Select(e => e.Delay).DefaultIfEmpty(0).Max();
        double life = fx.Emitters.Where(e => e.Enabled).Select(e => e.Lifetime.Max).DefaultIfEmpty(0).Max();
        double seconds = Math.Min(20, delay + fx.Duration * (fx.Loop ? 2 : 1) + life);
        var b = VfxSimulation.MeasureBounds(fx, 30, seconds);
        if (b.IsEmpty) return (-16, -16, 32, 32);
        double padX = b.Width * 0.25 + 16, padY = b.Height * 0.25 + 16;
        return (b.MinX - padX, -b.MaxY - padY, b.Width + padX * 2, b.Height + padY * 2);
    }

    /// <summary>sub_resource 모음: 같은 내용은 한 번만(나중 것이 앞 것을 가리키므로 넣는 차례대로 씀).</summary>
    private sealed class Resources
    {
        private readonly Dictionary<string, string> _ids = new(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _counts = new(StringComparer.Ordinal);
        public readonly StringBuilder Text = new();
        public int Count => _ids.Count;

        public string Add(string type, string body)
        {
            string key = type + "\n" + body;
            if (_ids.TryGetValue(key, out var id)) return id;
            int n = _counts[type] = _counts.GetValueOrDefault(type) + 1;
            id = type + "_" + n.ToString(CultureInfo.InvariantCulture);
            _ids[key] = id;
            Text.Append(CultureInfo.InvariantCulture, $"[sub_resource type=\"{type}\" id=\"{id}\"]\n").Append(body).Append('\n');
            return id;
        }
    }

    // ───────────── 값 ─────────────

    private static string Num(double v) => AnimEngineExport.Num(v);
    private static string Bool(bool v) => v ? "true" : "false";
    private static string V2(double x, double y) => $"Vector2({Num(x)}, {Num(y)})";
    private static string V3(double x, double y, double z) => $"Vector3({Num(x)}, {Num(y)}, {Num(z)})";

    /// <summary>PNG를 내용이 다를 때만 쓴다(Godot가 다시 가져오지 않게).</summary>
    private static void WritePngIfChanged(PixelImage image, string path)
    {
        using var stream = new MemoryStream();
        PngIO.Save(image, stream);
        var bytes = stream.ToArray();
        if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes)) return;
        AtomicFile.Write(path, bytes);
    }
}
