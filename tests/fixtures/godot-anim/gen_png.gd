extends SceneTree

func _init() -> void:
	var colors := [Color8(220, 40, 40), Color8(40, 80, 220), Color8(40, 200, 80), Color8(230, 210, 40)]
	var img := Image.create(16, 16, false, Image.FORMAT_RGBA8)
	for y in 16:
		for x in 16:
			var c: Color = colors[(x / 8) + (y / 8) * 2]
			if x % 8 == 0 and y % 8 == 0:
				c = Color8(255, 255, 255)
			if x % 8 == 7 and y % 8 == 7:
				c = Color(0, 0, 0, 0)
			img.set_pixel(x, y, c)
	img.save_png("res://art/parts.png")
	var one := Image.create(6, 4, false, Image.FORMAT_RGBA8)
	for y in 4:
		for x in 6:
			one.set_pixel(x, y, Color8(255, 255, 255) if x == 0 and y == 0 else Color8(200, 60, 200))
	one.save_png("res://art/single.png")
	quit()
