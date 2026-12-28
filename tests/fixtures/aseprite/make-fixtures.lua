-- Aseprite 가져오기 시험 파일을 만든다(Aseprite 1.3.x). 그림은 모두 이 스크립트가 식으로 그린 것이다.
--   Aseprite.exe -b --script-param out=<이 폴더> --script make-fixtures.lua
-- 그다음 파일마다 Aseprite가 프레임을 합친 기대 그림을 뽑는다(보이는 레이어만):
--   Aseprite.exe -b <이름>.aseprite --save-as <이름>_{frame}.png
-- 슬라이스 왕복의 기대값(Aseprite가 내보낸 JSON의 meta.slices):
--   Aseprite.exe -b layers.aseprite --list-slices --list-tags --list-layers --format json-array --data layers.json
local out = app.params["out"]
local pc = app.pixelColor

local function rgba(r, g, b, a) return pc.rgba(r, g, b, a or 255) end

-- 좌표로 정해지는 무늬(레이어마다 seed를 달리 준다)
local function pattern(w, h, seed, alpha)
  local img = Image(w, h, ColorMode.RGB)
  for y = 0, h - 1 do
    for x = 0, w - 1 do
      local r = (x * 37 + y * 11 + seed * 53) % 256
      local g = (x * 7 + y * 43 + seed * 29) % 256
      local b = (x * 19 + y * 23 + seed * 71) % 256
      local a = 255
      if alpha then a = alpha(x, y) end
      img:drawPixel(x, y, rgba(r, g, b, a))
    end
  end
  return img
end

local function save(sprite, name)
  sprite:saveAs(out .. "/" .. name .. ".aseprite")
  sprite:close()
end

local function link(sprite, layer, frames)
  app.activeSprite = sprite
  app.activeLayer = layer
  app.range.layers = { layer }
  app.range.frames = frames
  app.command.LinkCels()
end

-- ───────── layers: 그룹 중첩·숨김·잠금·링크·캔버스 밖 셀·프레임 길이·태그·슬라이스·사용자 데이터 ─────────
do
  local s = Sprite(24, 16, ColorMode.RGB)
  for _ = 2, 4 do s:newEmptyFrame() end
  local durations = { 0.08, 0.12, 0.25, 0.06 }
  for i, d in ipairs(durations) do s.frames[i].duration = d end
  s.data = "sprite note"
  s.color = Color{ r = 10, g = 20, b = 30, a = 255 }

  local bg = s.layers[1]
  bg.name = "bg"
  s:newCel(bg, 1, pattern(24, 16, 1), Point(0, 0))
  for f = 2, 4 do s:newCel(bg, f, pattern(24, 16, 1), Point(0, 0)) end
  link(s, bg, { 1, 2, 3, 4 })
  bg.data = "background layer"
  bg.color = Color{ r = 200, g = 100, b = 50, a = 255 }
  bg.properties.speed = 3

  local body = s:newGroup()
  body.name = "body"
  local torso = s:newLayer()
  torso.name = "torso"
  torso.parent = body
  s:newCel(torso, 1, pattern(8, 6, 2), Point(-3, 2))      -- 왼쪽으로 나감
  s:newCel(torso, 2, pattern(8, 6, 3), Point(4, 5))
  s:newCel(torso, 3, pattern(8, 6, 3), Point(4, 5))
  link(s, torso, { 2, 3 })
  s:newCel(torso, 4, pattern(8, 6, 4), Point(20, 12))     -- 오른쪽 아래로 나감
  local head = s:newGroup()
  head.name = "head"
  head.parent = body
  head.isCollapsed = true
  local face = s:newLayer()
  face.name = "face"
  face.parent = head
  for f = 1, 4 do s:newCel(face, f, pattern(5, 5, 4 + f), Point(8 + f, 1)) end
  local hat = s:newLayer()
  hat.name = "hat"
  hat.parent = head
  hat.isVisible = false
  for f = 1, 4 do s:newCel(hat, f, pattern(7, 3, 9), Point(7 + f, 0)) end

  local fx = s:newGroup()
  fx.name = "fx"
  fx.isVisible = false
  local spark = s:newLayer()
  spark.name = "spark"
  spark.parent = fx
  s:newCel(spark, 1, pattern(24, 16, 12), Point(0, 0))

  local front = s:newLayer()
  front.name = "front"
  -- 캔버스보다 큰 셀: 가운데만 불투명
  local big = pattern(30, 20, 13, function(x, y) if x >= 12 and x < 18 and y >= 8 and y < 13 then return 255 end if x < 2 or y < 2 then return 255 end return 0 end)
  s:newCel(front, 1, big, Point(-3, -2))
  s:newCel(front, 2, pattern(4, 4, 14), Point(18, 10))
  s:newCel(front, 3, Image(3, 3, ColorMode.RGB), Point(1, 1)) -- 빈 그림
  s:newCel(front, 4, pattern(4, 4, 15), Point(-10, -10))      -- 완전히 캔버스 밖
  front.cels[1].data = "big cel"
  front.cels[1].color = Color{ r = 1, g = 2, b = 3, a = 4 }

  local locked = s:newLayer()
  locked.name = "locked"
  locked.isEditable = false
  s:newCel(locked, 2, pattern(2, 2, 16), Point(0, 14))

  local t = s:newTag(1, 2)
  t.name = "idle"
  t.color = Color{ r = 255, g = 0, b = 0, a = 255 }
  t.data = "tag note"
  t = s:newTag(2, 4)
  t.name = "walk"
  t.aniDir = AniDir.REVERSE
  t.repeats = 3
  t = s:newTag(1, 4)
  t.name = "pp"
  t.aniDir = AniDir.PING_PONG
  t.repeats = 1
  t = s:newTag(3, 4)
  t.name = "ppr"
  t.aniDir = AniDir.PING_PONG_REVERSE
  t.color = Color{ r = 0, g = 0, b = 255, a = 255 }

  local hit = s:newSlice(Rectangle(2, 3, 10, 8))
  hit.name = "hit"
  hit.center = Rectangle(1, 2, 6, 4)
  hit.pivot = Point(5, 7)
  hit.color = Color{ r = 0, g = 255, b = 0, a = 255 }
  hit.data = "slice note"
  local plain = s:newSlice(Rectangle(-2, 0, 4, 4))
  plain.name = "plain"
  save(s, "layers")
end

-- ───────── opacity: 레이어·셀 불투명도, 반투명 픽셀 겹침 ─────────
do
  local s = Sprite(16, 16, ColorMode.RGB)
  s:newEmptyFrame()
  local base = s.layers[1]
  base.name = "base"
  for f = 1, 2 do s:newCel(base, f, pattern(16, 16, 20 + f), Point(0, 0)) end
  local half = s:newLayer()
  half.name = "half"
  half.opacity = 128
  for f = 1, 2 do s:newCel(half, f, pattern(10, 10, 23), Point(1, 1)) end
  local soft = s:newLayer()
  soft.name = "soft"
  for f = 1, 2 do
    local cel = s:newCel(soft, f, pattern(10, 10, 24, function(x, y) return (x * 25 + y * 3) % 256 end), Point(5, 5))
    cel.opacity = 60 + f * 70
  end
  local both = s:newLayer()
  both.name = "both"
  both.opacity = 200
  local cel = s:newCel(both, 1, pattern(6, 6, 25, function(x, y) return 40 + x * 30 end), Point(9, 0))
  cel.opacity = 77
  save(s, "opacity")
end

-- ───────── opaque: 불투명도가 있어도 겹치는 곳이 없어(투명 위에만 그려져) 정확히 맞아야 하는 경우 ─────────
do
  local s = Sprite(16, 8, ColorMode.RGB)
  local a = s.layers[1]
  a.name = "a"
  a.opacity = 128
  local cel = s:newCel(a, 1, pattern(6, 6, 30, function(x, y) return 20 + x * 40 end), Point(1, 1))
  cel.opacity = 99
  local b = s:newLayer()
  b.name = "b"
  cel = s:newCel(b, 1, pattern(6, 6, 31, function(x, y) return 255 - y * 40 end), Point(9, 1))
  cel.opacity = 200
  save(s, "opaque")
end

-- ───────── gray: 회색 모드 ─────────
do
  local s = Sprite(12, 12, ColorMode.GRAY)
  s:newEmptyFrame()
  local l = s.layers[1]
  l.name = "gray"
  for f = 1, 2 do
    local img = Image(12, 12, ColorMode.GRAY)
    for y = 0, 11 do
      for x = 0, 11 do
        local a = 255
        if (x + y + f) % 5 == 0 then a = 0 elseif x > 8 then a = 90 + y * 10 end
        img:drawPixel(x, y, pc.graya((x * 21 + y * 13 + f * 40) % 256, a))
      end
    end
    s:newCel(l, f, img, Point(0, 0))
  end
  local top = s:newLayer()
  top.name = "dots"
  local img = Image(4, 4, ColorMode.GRAY)
  img:clear(pc.graya(255, 255))
  local cel = s:newCel(top, 2, img, Point(-1, 9))
  save(s, "gray")
end

-- ───────── indexed: 인덱스 색(투명 번호 3), 알파 있는 팔레트 색 ─────────
local function indexedSprite(withAlpha)
  local s = Sprite(16, 16, ColorMode.INDEXED)
  local pal = s.palettes[1]
  pal:resize(8)
  local colors = { { 0, 0, 0 }, { 255, 255, 255 }, { 220, 40, 40 }, { 40, 200, 60 }, { 40, 80, 220 }, { 240, 200, 40 }, { 150, 60, 200 }, { 90, 90, 90 } }
  for i, c in ipairs(colors) do pal:setColor(i - 1, Color{ r = c[1], g = c[2], b = c[3], a = 255 }) end
  if withAlpha then pal:setColor(6, Color{ r = 150, g = 60, b = 200, a = 128 }) end
  s.transparentColor = 3
  return s
end

-- skip: 쓰지 않을 팔레트 번호(그 자리는 2번 색)
local function indexedImage(w, h, seed, skip)
  local img = Image(w, h, ColorMode.INDEXED)
  for y = 0, h - 1 do
    for x = 0, w - 1 do
      local i = (x + y * 3 + seed) % 8
      if i == skip then i = 2 end
      img:drawPixel(x, y, i)
    end
  end
  return img
end

do
  local s = indexedSprite(true)
  s:newEmptyFrame()
  local l = s.layers[1]
  l.name = "low"
  for f = 1, 2 do s:newCel(l, f, indexedImage(16, 16, f), Point(0, 0)) end
  local top = s:newLayer()
  top.name = "top"
  -- 인덱스 색에서는 겹친 픽셀이 섞이지 않고 번호째 바뀐다: 알파 있는 색(6번)은 다른 레이어 위에 겹치지 않게 둔다(겹치면 RGBA 합성과 달라짐).
  s:newCel(top, 1, indexedImage(6, 6, 5, 6), Point(-2, 11))
  save(s, "indexed")
end

-- ───────── indexed-bg: 배경 레이어(투명 번호도 색으로 보임), 옛 팔레트 덩어리만 ─────────
do
  local s = indexedSprite(false)
  local l = s.layers[1]
  l.name = "low"
  s:newCel(l, 1, indexedImage(16, 16, 2), Point(0, 0))
  app.activeSprite = s
  app.activeLayer = l
  app.command.BackgroundFromLayer()
  local top = s:newLayer()
  top.name = "top"
  s:newCel(top, 1, indexedImage(8, 5, 1), Point(4, 6))
  save(s, "indexed-bg")
end

-- ───────── tilemap: 타일맵 레이어(뒤집기 8가지, 캔버스 밖으로 나간 자리, 정사각형이 아닌 타일) ─────────
do
  local s = Sprite(32, 24, ColorMode.RGB)
  s:newEmptyFrame()
  local base = s.layers[1]
  base.name = "base"
  local dots = Image(32, 24, ColorMode.RGB)
  for y = 0, 23, 4 do for x = 0, 31, 4 do dots:drawPixel(x, y, rgba(60, 60, 60)) end end
  s:newCel(base, 1, dots, Point(0, 0))
  -- 2번 프레임: 타일이 놓이는 자리 아래는 비운다. 위쪽 8줄 — 정사각형이 아닌 타일을 대각선으로 뒤집으면 Aseprite가 타일 밖 자리의 아래 레이어 픽셀까지 지운다.
  -- 가운데 — 반투명 셀이 다른 그림 위에 겹치면 합성 반올림이 Aseprite와 1 다를 수 있다(그 경우는 opacity 파일로 따로 본다).
  local lower = Image(32, 24, ColorMode.RGB)
  for y = 8, 23, 4 do for x = 0, 31, 4 do if x < 8 or x >= 24 then lower:drawPixel(x, y, rgba(60, 60, 60)) end end end
  s:newCel(base, 2, lower, Point(0, 0))

  local function tilemapLayer(name, tw, th, count)
    app.activeSprite = s
    app.command.NewLayer{ tilemap = true, gridBounds = Rectangle(0, 0, tw, th) }
    local layer = app.activeLayer
    layer.name = name
    local ts = layer.tileset
    ts.name = name .. " tiles"
    for i = 1, count do
      local tile = s:newTile(ts)
      -- 뒤집으면 달라 보이는 무늬: 왼쪽 위 모서리에 표시
      local img = pattern(tw, th, 40 + i * 3 + tw)
      img:drawPixel(0, 0, rgba(255, 255, 255))
      img:drawPixel(1, 0, rgba(255, 0, 0))
      img:drawPixel(0, 1, rgba(0, 0, 255))
      if i == 2 then for y = 0, th - 1 do img:drawPixel(tw - 1, y, rgba(0, 0, 0, 0)) end end
      tile.image = img
    end
    return layer
  end

  local X, Y, D = 0x80000000, 0x40000000, 0x20000000
  local square = tilemapLayer("map", 8, 8, 3)
  local m = Image(ImageSpec{ width = 4, height = 3, colorMode = ColorMode.TILEMAP })
  local flags = { 0, X, Y, X | Y, D, D | X, D | Y, D | X | Y }
  for i = 0, 7 do m:drawPixel(i % 4, i // 4, 1 | flags[i + 1]) end
  m:drawPixel(0, 2, 2)
  m:drawPixel(1, 2, 3 | X)
  m:drawPixel(2, 2, 0)
  m:drawPixel(3, 2, 2 | D)
  s:newCel(square, 1, m, Point(-4, 2))
  local m2 = Image(ImageSpec{ width = 2, height = 2, colorMode = ColorMode.TILEMAP })
  m2:drawPixel(0, 0, 3)
  m2:drawPixel(1, 1, 1 | Y)
  local cel = s:newCel(square, 2, m2, Point(8, 8))
  cel.opacity = 180

  local wide = tilemapLayer("wide", 6, 4, 2)
  local w = Image(ImageSpec{ width = 3, height = 2, colorMode = ColorMode.TILEMAP })
  w:drawPixel(0, 0, 1)
  w:drawPixel(1, 0, 1 | D)
  w:drawPixel(2, 0, 2 | X | Y)
  w:drawPixel(0, 1, 2 | D | X)
  w:drawPixel(2, 1, 1 | D | Y)
  s:newCel(wide, 2, w, Point(12, 0))
  save(s, "tilemap")
end

-- ───────── blend: 블렌드 모드마다 레이어 하나 ─────────
local blendModes = { "MULTIPLY", "SCREEN", "OVERLAY", "DARKEN", "LIGHTEN", "COLOR_DODGE", "COLOR_BURN", "HARD_LIGHT", "SOFT_LIGHT", "DIFFERENCE", "EXCLUSION",
  "HSL_HUE", "HSL_SATURATION", "HSL_COLOR", "HSL_LUMINOSITY", "ADDITION", "SUBTRACT", "DIVIDE" }
do
  local s = Sprite(16, 16, ColorMode.RGB)
  local base = s.layers[1]
  base.name = "base"
  s:newCel(base, 1, pattern(16, 16, 60), Point(0, 0))
  for i, name in ipairs(blendModes) do
    local l = s:newLayer()
    l.name = name
    l.blendMode = BlendMode[name]
    local x = ((i - 1) % 6) * 2 + 2
    local y = ((i - 1) // 6) * 4 + 2
    s:newCel(l, 1, pattern(2, 3, 61 + i), Point(x, y))
  end
  save(s, "blend")
end

-- ───────── blend-alpha: 블렌드 모드 × 바탕(불투명·반투명·투명) × 위 그림(불투명·반투명 픽셀, 레이어 불투명도), 그룹 안의 블렌드 모드 ─────────
-- 바탕 base: x 0~7 불투명, x 8~13 반투명(알파 40·80·…·240), x 14~15 투명. 모드 i(1부터)의 레이어는 y = 2(i−1)부터 두 줄을 가로로 다 덮는다
-- (짝수 번째 모드는 레이어 불투명도 160, 위 픽셀은 한 칸 걸러 반투명). 서로 겹치지 않아 모드마다 자기 두 줄만 base와 섞인다.
-- y 36~37: 그룹 g 안의 SCREEN 레이어, y 38~39: 그룹 outer › inner 안의 MULTIPLY 레이어(불투명도 200) — Aseprite 1.3.18은 그룹을 따로 합치지 않는다.
-- RGBA 파일의 팔레트(그림과 무관한 색 목록)도 여기서 본다: 6칸 — 4번은 3번과 같은 색, 5번은 알파 40.
do
  local s = Sprite(16, 40, ColorMode.RGB)
  local pal = Palette(6)
  local colors = { { 0, 0, 0, 255 }, { 255, 255, 255, 255 }, { 200, 60, 60, 255 }, { 60, 160, 220, 255 }, { 60, 160, 220, 255 }, { 10, 20, 30, 40 } }
  for i, c in ipairs(colors) do pal:setColor(i - 1, Color{ r = c[1], g = c[2], b = c[3], a = c[4] }) end
  s:setPalette(pal)
  local base = s.layers[1]
  base.name = "base"
  s:newCel(base, 1, pattern(16, 40, 90, function(x, y) if x < 8 then return 255 elseif x < 14 then return 40 + (x - 8) * 40 end return 0 end), Point(0, 0))
  local function strip(layer, seed, y)
    s:newCel(layer, 1, pattern(16, 2, seed, function(px, py) if (px + py) % 2 == 0 then return 255 end return 60 + ((px * 29 + py * 17) % 180) end), Point(0, y))
  end
  for i, name in ipairs(blendModes) do
    local l = s:newLayer()
    l.name = name
    l.blendMode = BlendMode[name]
    if i % 2 == 0 then l.opacity = 160 end
    strip(l, 91 + i, (i - 1) * 2)
  end
  local g = s:newGroup()
  g.name = "g"
  local screen = s:newLayer()
  screen.name = "g-screen"
  screen.parent = g
  screen.blendMode = BlendMode.SCREEN
  strip(screen, 120, 36)
  local outer = s:newGroup()
  outer.name = "outer"
  local inner = s:newGroup()
  inner.name = "inner"
  inner.parent = outer
  local deep = s:newLayer()
  deep.name = "deep-multiply"
  deep.parent = inner
  deep.blendMode = BlendMode.MULTIPLY
  deep.opacity = 200
  strip(deep, 121, 38)
  save(s, "blend-alpha")
end

-- ───────── zindex: 셀 z-index ─────────
do
  local s = Sprite(8, 8, ColorMode.RGB)
  local a = s.layers[1]
  a.name = "a"
  local cel = s:newCel(a, 1, pattern(6, 6, 80), Point(0, 0))
  cel.zIndex = 2
  local b = s:newLayer()
  b.name = "b"
  s:newCel(b, 1, pattern(6, 6, 81), Point(2, 2))
  save(s, "zindex")
end
