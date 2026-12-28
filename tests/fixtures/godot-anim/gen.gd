extends SceneTree

# Chickxel 엔진 가져오기 fixture: 씬(노드·AtlasTexture·AnimationPlayer)을 저장하고 애니메이션마다 프레임마다 Godot가 낸 값을 expected.json으로 떨군다.

const FPS := 12.0

func _atlas(tex: Texture2D, x: int, y: int, w: int, h: int) -> AtlasTexture:
	var a := AtlasTexture.new()
	a.atlas = tex
	a.region = Rect2(x, y, w, h)
	return a

func _add(parent: Node, node: Node, name: String, top: Node) -> Node:
	node.name = name
	parent.add_child(node)
	node.owner = top
	return node

func _value(anim: Animation, path: String, times: Array, values: Array, transitions: Array = [], interp: int = Animation.INTERPOLATION_LINEAR, discrete: bool = false) -> int:
	var t := anim.add_track(Animation.TYPE_VALUE)
	anim.track_set_path(t, NodePath(path))
	anim.track_set_interpolation_type(t, interp)
	anim.track_set_interpolation_loop_wrap(t, false)
	if discrete:
		anim.value_track_set_update_mode(t, Animation.UPDATE_DISCRETE)
	for i in times.size():
		anim.track_insert_key(t, times[i], values[i], transitions[i] if i < transitions.size() else 1.0)
	return t

# _init이 아니라 _initialize: 트리가 돌기 시작한 뒤라야 부모가 바뀔 때 자식의 global_transform이 따라 바뀐다
func _initialize() -> void:
	var parts: Texture2D = load("res://art/parts.png")
	var single: Texture2D = load("res://art/single.png")
	var red := _atlas(parts, 0, 0, 8, 8)
	var blue := _atlas(parts, 8, 0, 8, 8)
	var green := _atlas(parts, 0, 8, 8, 8)
	var yellow := _atlas(parts, 8, 8, 8, 8)

	var hero := Node2D.new()
	hero.name = "Hero"
	var body: Sprite2D = _add(hero, Sprite2D.new(), "Body", hero)
	body.texture = red
	body.position = Vector2(8, 4)
	body.offset = Vector2(1, -2)
	var arm: Sprite2D = _add(body, Sprite2D.new(), "Arm", hero)
	arm.texture = parts
	arm.hframes = 2
	arm.vframes = 2
	arm.frame = 1
	arm.centered = false
	arm.position = Vector2(8, -8)
	arm.rotation = 0.5
	var hand: Sprite2D = _add(arm, Sprite2D.new(), "Hand", hero)
	hand.texture = single
	hand.position = Vector2(10, 3)
	hand.scale = Vector2(2, 1)
	hand.modulate = Color(1, 1, 1, 0.5)
	hand.flip_h = true
	var pivot: Node2D = _add(hero, Node2D.new(), "Pivot", hero)
	pivot.position = Vector2(-24, 16)
	pivot.scale = Vector2(1, 1.5)
	pivot.modulate = Color(1, 1, 1, 0.8)
	var shadow: Sprite2D = _add(pivot, Sprite2D.new(), "Shadow", hero)
	shadow.texture = parts
	shadow.region_enabled = true
	shadow.region_rect = Rect2(4, 4, 8, 8)
	shadow.z_index = -1
	var blink: Sprite2D = _add(hero, Sprite2D.new(), "Blink", hero)
	blink.texture = yellow
	blink.position = Vector2(30, 10)
	blink.rotation_degrees = -90
	var slide: Sprite2D = _add(hero, Sprite2D.new(), "Slide", hero)
	slide.texture = green
	slide.position = Vector2(-30, -20)
	var walker: AnimatedSprite2D = _add(hero, AnimatedSprite2D.new(), "Walker", hero)
	var frames := SpriteFrames.new()
	frames.set_animation_speed("default", 6)
	frames.add_frame("default", red)
	frames.add_frame("default", blue)
	frames.add_animation("run")
	frames.set_animation_speed("run", 12)
	frames.set_animation_loop("run", false)
	frames.add_frame("run", green)
	frames.add_frame("run", yellow, 2.0)
	frames.add_frame("run", single)
	walker.sprite_frames = frames
	walker.animation = "run"
	walker.frame = 1
	walker.position = Vector2(40, -20)
	var sparks: GPUParticles2D = _add(hero, GPUParticles2D.new(), "Sparks", hero)
	sparks.position = Vector2(0, 30)

	var player: AnimationPlayer = _add(hero, AnimationPlayer.new(), "AnimationPlayer", hero)
	var lib := AnimationLibrary.new()

	# move: 되풀이, 1초
	var move := Animation.new()
	move.length = 1.0
	move.loop_mode = Animation.LOOP_LINEAR
	move.step = 1.0 / FPS
	# 위치(Vector2): transition 1(고르게) · 2(천천히 시작) · 0.5(천천히 끝) · -2(안-밖)
	_value(move, "Body:position", [0.0, 0.25, 0.5, 0.75, 11.0 / 12], [Vector2(8, 4), Vector2(32, 4), Vector2(16, -12), Vector2(24, 10), Vector2(8, 4)], [1.0, 2.0, 0.5, -2.0, 1.0])
	# 팔 회전: 3차 보간
	_value(move, "Body/Arm:rotation", [0.0, 0.25, 0.5, 11.0 / 12], [0.5, 2.0, -1.0, 0.5], [], Animation.INTERPOLATION_CUBIC)
	# 팔 그림 칸(끊어 바뀜)
	_value(move, "Body/Arm:frame", [0.0, 0.5, 0.75], [1, 3, 0], [], Animation.INTERPOLATION_NEAREST, true)
	# 손 크기 x(성분 트랙), 알파
	_value(move, "Body/Arm/Hand:scale:x", [0.0, 0.5], [2.0, 0.5], [-3.0])
	_value(move, "Body/Arm/Hand:modulate", [0.0, 11.0 / 12], [Color(1, 1, 1, 0.5), Color(1, 1, 1, 1)])
	# 묶음 크기·알파
	_value(move, "Pivot:scale", [0.0, 11.0 / 12], [Vector2(1, 1.5), Vector2(2, 1.5)])
	_value(move, "Pivot:modulate:a", [0.0, 0.5], [0.8, 0.2])
	# 그림자: 깊이(z_index), 깜빡임: 보임
	_value(move, "Pivot/Shadow:z_index", [0.0, 0.5], [-1, 3], [], Animation.INTERPOLATION_NEAREST, true)
	_value(move, "Blink:visible", [0.0, 0.25, 0.5, 0.75], [true, false, true, false], [], Animation.INTERPOLATION_NEAREST, true)
	# 몸 그림 바꾸기(AtlasTexture · 통짜 텍스처), offset
	_value(move, "Body:texture", [0.0, 4.0 / 12, 7.0 / 12, 10.0 / 12], [red, yellow, single, red], [], Animation.INTERPOLATION_NEAREST, true)
	# 베지어 트랙: 미끄럼 위치 x
	var bz := move.add_track(Animation.TYPE_BEZIER)
	move.track_set_path(bz, NodePath("Slide:position:x"))
	move.bezier_track_insert_key(bz, 0.0, -30.0, Vector2(0, 0), Vector2(0.2, 0))
	move.bezier_track_insert_key(bz, 0.5, 10.0, Vector2(-0.1, -20), Vector2(0.1, 20))
	move.bezier_track_insert_key(bz, 11.0 / 12, -30.0, Vector2(-0.3, 0), Vector2(0, 0))
	# 메서드 트랙(이벤트)
	var mt := move.add_track(Animation.TYPE_METHOD)
	move.track_set_path(mt, NodePath("Body"))
	move.track_insert_key(mt, 0.25, {"method": &"step", "args": [3]})
	move.track_insert_key(mt, 7.0 / 12, {"method": &"say", "args": ["hi there", 1.5]})
	# 가져오지 않는 것: skew
	_value(move, "Slide:skew", [0.0, 0.5], [0.0, 0.3])
	lib.add_animation("move", move)

	# spin: 한 번, 0.5초
	var spin := Animation.new()
	spin.length = 0.5
	spin.step = 1.0 / FPS
	_value(spin, "Blink:rotation_degrees", [0.0, 0.5], [-90.0, 270.0], [0.5])
	_value(spin, "Body:position:x", [0.0, 0.5], [8.0, -16.0], [-2.0])
	_value(spin, "Walker:frame", [0.0, 0.25, 5.0 / 12], [0, 2, 1], [], Animation.INTERPOLATION_NEAREST, true)
	_value(spin, "Slide:offset", [0.0, 0.25], [Vector2(0, 0), Vector2(3, -2)], [], Animation.INTERPOLATION_NEAREST, true)
	lib.add_animation("spin", spin)

	player.add_animation_library("", lib)
	player.autoplay = "move"

	var packed := PackedScene.new()
	packed.pack(hero)
	ResourceSaver.save(packed, "res://hero.tscn")

	# ── 기대 값 ──
	root.add_child(hero)
	player.stop()
	var out := {"sprites": [], "clips": []}
	for name in ["move", "spin"]:
		var anim: Animation = lib.get_animation(name)
		var count := int(round(anim.length * FPS))
		var last := count - 1 if anim.loop_mode != Animation.LOOP_NONE else count
		var clip := {"name": name, "fps": FPS, "length": anim.length, "loop": anim.loop_mode != Animation.LOOP_NONE, "frames": []}
		# 다른 애니메이션이 남긴 값을 지우려고 씬을 다시 만든다
		var inst: Node2D = packed.instantiate()
		root.add_child(inst)
		var p: AnimationPlayer = inst.get_node("AnimationPlayer")
		p.stop()
		p.play(name)
		p.pause()
		for f in last + 1:
			p.seek(f / FPS, true)
			var row := []
			_sample(inst, inst, row, 0)
			clip["frames"].append(row)
		out["clips"].append(clip)
		root.remove_child(inst)
		inst.free()
	var file := FileAccess.open("res://expected.json", FileAccess.WRITE)
	file.store_string(JSON.stringify(out, "  "))
	file.close()
	print("CHICKXEL_FIXTURE_DONE")
	quit()

func _alpha(n: Node) -> float:
	var a := 1.0
	while n is CanvasItem:
		a *= (n as CanvasItem).modulate.a
		n = n.get_parent()
	return a

# 보임: 자기와 조상이 모두 visible(is_visible_in_tree와 같은 규칙 — headless에서는 창이 보이지 않아 그 함수는 늘 false일 수 있음)
func _visible(n: Node) -> bool:
	while n is CanvasItem:
		if not (n as CanvasItem).visible:
			return false
		n = n.get_parent()
	return true

# 씬 기준 변환: 자기와 조상의 transform을 차례로 곱한다(global_transform과 같은 뜻 — 이 스크립트처럼 화면을 그리지 않고 seek만 하면
# 부모만 바뀐 노드의 global_transform이 앞 값으로 남아 있어 직접 곱함)
func _global(n: Node2D) -> Transform2D:
	var t := n.transform
	var p := n.get_parent()
	while p is Node2D:
		t = (p as Node2D).transform * t
		p = p.get_parent()
	return t

func _z(n: Node) -> int:
	var z := 0
	while n is CanvasItem:
		z += (n as CanvasItem).z_index
		if not (n as CanvasItem).z_as_relative:
			break
		n = n.get_parent()
	return z

func _sample(top: Node2D, n: Node, row: Array, z: int) -> void:
	for c in n.get_children():
		if not (c is Node2D):
			continue
		var d: Node2D = c
		var t := _global(d)
		var e := {"name": String(d.name), "visible": _visible(d), "alpha": _alpha(d), "z": _z(d),
			"o": [t.origin.x, t.origin.y], "x": [(t * Vector2(1, 0)).x, (t * Vector2(1, 0)).y], "y": [(t * Vector2(0, 1)).x, (t * Vector2(0, 1)).y]}
		if d is Sprite2D:
			var s: Sprite2D = d
			var tex := s.texture
			var src := Rect2(Vector2.ZERO, tex.get_size())
			var path := tex.resource_path
			if tex is AtlasTexture:
				src = (tex as AtlasTexture).region
				path = (tex as AtlasTexture).atlas.resource_path
			if s.region_enabled:
				src = Rect2(src.position + s.region_rect.position, s.region_rect.size)
			var cell := src.size / Vector2(s.hframes, s.vframes)
			src = Rect2(src.position + Vector2(s.frame_coords) * cell, cell)
			var r := s.get_rect()
			e["file"] = path.get_file()
			e["src"] = [src.position.x, src.position.y, src.size.x, src.size.y]
			e["rect"] = [r.position.x, r.position.y]
			e["flipH"] = s.flip_h
		elif d is AnimatedSprite2D:
			var s2: AnimatedSprite2D = d
			var tex2 := s2.sprite_frames.get_frame_texture(s2.animation, s2.frame)
			var src2 := Rect2(Vector2.ZERO, tex2.get_size())
			var path2 := tex2.resource_path
			if tex2 is AtlasTexture:
				src2 = (tex2 as AtlasTexture).region
				path2 = (tex2 as AtlasTexture).atlas.resource_path
			e["file"] = path2.get_file()
			e["src"] = [src2.position.x, src2.position.y, src2.size.x, src2.size.y]
			e["rect"] = [-src2.size.x / 2 + s2.offset.x, -src2.size.y / 2 + s2.offset.y]
			e["flipH"] = s2.flip_h
		row.append(e)
		_sample(top, d, row, 0)
