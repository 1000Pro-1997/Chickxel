using Chickxel.Core.IO;
using System.Text;

namespace Chickxel.Core.Vfx;

// 리본 → Line2D + 씬 안에 든 짧은 GDScript(모든 리본이 한 스크립트를 함께 씀): 부모(효과 맨 위)의 자리 + 앞 자리(모양 옮김)를 프레임마다 0번 점으로 넣고
// lifetime초보다 오래된 점을 끝에서 지운다. 굵기·색은 우리처럼 점의 나이로: Line2D는 width_curve·gradient를 길이 비율로 펴므로, 나이 곡선(씬에 쓴 width_curve·gradient)을
// 처음에 읽어 두고 프레임마다 점마다(길이 비율 자리에) 그 점 나이의 굵기·색을 키로 다시 깐다. 앞이 멈추면 앞 점도 나이를 먹어 가늘어지며 사라진다.
// 월드 공간: 점을 월드 좌표로 적고 Line2D 변환을 늘 단위로 둔다(global_transform = IDENTITY). top_level은 Godot가 맨 위에 그려 버려 쓰지 않는다
// (씬 안 그리는 차례 = Order 그대로). 로컬: 점을 부모 좌표로 적어 효과와 함께 움직이고 돈다.
// 때: 스크립트가 delay·duration·loop로 직접 켜고 끈다(AnimationPlayer와 같은 순간에 시작 — 씬이 들어올 때).
// 바깥(애니메이션 내보내기의 AnimationPlayer)은 emitting = false로 앞을 멈추고 restart()로 처음부터 다시 그릴 수 있다.
public static partial class VfxGodotExport
{
    private const string RibbonScriptSource = """
        extends Line2D
        ## Chickxel VFX ribbon: draws the path of the parent node (the effect) over the last `lifetime` seconds.
        ## Point 0 is the head (now), the last point is the oldest. Width and colour follow each point's age like Chickxel:
        ## width_curve (1 = new -> 0 = `lifetime` old) and gradient (colour by age) are read once and re-laid along the line every frame.

        @export var lifetime := 0.15 ## seconds of path to keep
        @export var delay := 0.0 ## seconds before the ribbon starts (once)
        @export var duration := 1.0 ## seconds the head keeps drawing (unless loop)
        @export var loop := true ## draw forever after the delay
        @export var world := true ## true: the path stays in the world; false: it moves with the effect
        @export var head := Vector2.ZERO ## head position relative to the parent
        @export var emitting := true ## false: the head stops drawing, the path ages out (set by an outer AnimationPlayer)

        var _t := 0.0
        var _ages := PackedFloat32Array() # time each point was added
        var _by_age: Gradient # colour by age (0 = new, 1 = lifetime old)
        var _width_by_age: Curve # width by age

        func _ready() -> void:
        	_by_age = gradient
        	_width_by_age = width_curve
        	gradient = Gradient.new()
        	width_curve = Curve.new()
        	clear_points()
        	if world:
        		global_transform = Transform2D.IDENTITY

        ## start over from time 0 (clears the path, emitting again)
        func restart() -> void:
        	_t = 0.0
        	emitting = true
        	clear_points()
        	_ages.clear()

        func _process(delta: float) -> void:
        	_t += delta
        	var p := head
        	if world:
        		global_transform = Transform2D.IDENTITY # points are world positions
        		p = (get_parent() as Node2D).global_transform * head
        	if emitting and _t >= delay and (loop or _t < delay + duration):
        		if get_point_count() > 0 and get_point_position(0).distance_to(p) < 0.5:
        			set_point_position(0, p) # barely moved: slide the head instead of stacking points
        			_ages[0] = _t
        		else:
        			add_point(p, 0)
        			_ages.insert(0, _t)
        	while _ages.size() > 0 and _t - _ages[_ages.size() - 1] > lifetime:
        		remove_point(_ages.size() - 1)
        		_ages.remove_at(_ages.size() - 1)
        	_restyle()

        ## Line2D spreads width_curve and gradient over the line's length: put a key at each point's length fraction with that point's age
        func _restyle() -> void:
        	var n := get_point_count()
        	if n < 2:
        		return
        	var along := PackedFloat32Array()
        	along.resize(n)
        	for i in range(1, n):
        		along[i] = along[i - 1] + get_point_position(i).distance_to(get_point_position(i - 1))
        	var total := along[n - 1]
        	if total <= 0.0:
        		return
        	width_curve.clear_points()
        	var offsets := PackedFloat32Array()
        	var colors := PackedColorArray()
        	var last := -1.0
        	for i in n:
        		var x := along[i] / total
        		if i > 0 and x - last < 0.001:
        			continue
        		last = x
        		var age := clampf((_t - _ages[i]) / lifetime, 0.0, 1.0)
        		width_curve.add_point(Vector2(x, _width_by_age.sample(age)), 0, 0, Curve.TANGENT_LINEAR, Curve.TANGENT_LINEAR)
        		offsets.append(x)
        		colors.append(_by_age.sample(age))
        	gradient.offsets = offsets
        	gradient.colors = colors
        """;

    /// <summary>
    /// 엔진으로 옮기며 달라지는 것: 대상 그림 방출기 빠짐, 거리 방출 없음, 리본은 스크립트, 태어날 때 하위 방출 근사, 꼬리는 Forward+·Mobile만,
    /// 방출은 AnimationPlayer가 켬(효과 전체 — 방출기 이름 빈칸, 맨 끝).
    /// </summary>
    public static IReadOnlyList<VfxExportNote> Notes(VfxEffect fx)
    {
        var notes = new List<VfxExportNote>();
        foreach (var e in fx.Emitters)
        {
            if (!e.Enabled) continue;
            if (VfxExportShared.IsActor(e))
            {
                notes.Add(new(VfxExportNoteKind.ActorSkipped, e.Name));
                continue;
            }
            if (e.Kind == VfxEmitterKind.Ribbon)
            {
                notes.Add(new(VfxExportNoteKind.RibbonScript, e.Name));
                continue;
            }
            bool source = !fx.IsSubEmitterTarget(e);
            if (source && e.RateOverDistance > 0) notes.Add(new(VfxExportNoteKind.DistanceIgnored, e.Name));
            if (e.Trail) notes.Add(new(VfxExportNoteKind.TrailNeedsForward, e.Name));
            if (source && e.SubTrigger == VfxSubTrigger.Birth && e.SubEmitter.Length > 0 && fx.FindEmitter(e.SubEmitter) is { Kind: VfxEmitterKind.Particles } t
                && t != e && VfxExportShared.Exported(t))
                notes.Add(new(VfxExportNoteKind.BirthSubEmitterApprox, e.Name));
        }
        if (Build(fx, "", "fx").Events.Count > 0) notes.Add(new(VfxExportNoteKind.AnimationPlayerStarts, ""));
        return notes;
    }

    /// <summary>리본 노드(Line2D): 굵기 TrailWidth px × 곡선(앞 1 → 끝 0), 색 = 처음 색 × 수명에 따른 색, 둥근 이음·막지 않은 끝(우리 리본처럼), 더하기면 blend_mode add.</summary>
    private static void RibbonNode(StringBuilder nodes, Resources res, VfxEffect fx, Node n)
    {
        var e = n.Look;
        nodes.Append("[node name=").Append(ProjectExport.GodotString(n.Name)).Append(" type=\"Line2D\" parent=\".\"]\n");
        if (e.Blend == VfxBlend.Additive) nodes.Append("material = SubResource(\"").Append(res.Add("CanvasItemMaterial", "blend_mode = 1\n")).Append("\")\n");
        nodes.Append("width = ").Append(Num(Math.Max(0, e.TrailWidth))).Append('\n');
        nodes.Append("width_curve = SubResource(\"").Append(Curve(res, [(0, 1), (1, 0)])).Append("\")\n");
        nodes.Append("gradient = SubResource(\"").Append(Gradient(res, VfxExportShared.RibbonColors(e))).Append("\")\n");
        nodes.Append("joint_mode = 2\n");
        // 가늘어지는 끝을 부드럽게(맨 위의 Nearest를 물려받지 않음)
        nodes.Append("texture_filter = 2\n");
        // 부모를 옮기는 것(AnimationPlayer·게임 스크립트, 우선순위 0)보다 나중에 돌아 그 프레임의 자리를 잇는다(먼저 돌면 한 프레임 늦은 자리)
        nodes.Append("process_priority = 100\n");
        nodes.Append("script = SubResource(\"").Append(res.Add("GDScript", "script/source = " + ProjectExport.GodotString(RibbonScriptSource) + "\n")).Append("\")\n");
        nodes.Append("lifetime = ").Append(Num(Math.Max(0.01, e.TrailLifetime))).Append('\n');
        nodes.Append("delay = ").Append(Num(Math.Max(0, e.Delay))).Append('\n');
        nodes.Append("duration = ").Append(Num(Math.Max(0, fx.Duration))).Append('\n');
        nodes.Append("loop = ").Append(Bool(fx.Loop)).Append('\n');
        nodes.Append("world = ").Append(Bool(!n.Local)).Append('\n');
        nodes.Append("head = ").Append(V2(n.X, n.Y)).Append("\n\n");
    }
}
