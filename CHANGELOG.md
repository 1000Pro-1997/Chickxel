# Changes

When releasing a new version, add a `## vX.Y.Z (date)` section at the top. This English file is the original; write the same section in Korean in `CHANGELOG.ko.md` with the same heading (`## vX.Y.Z (date)`). Optional `CHANGELOG.<language>.md` files use the same headings. Inside a section, give each change a one-line summary subheading (`### Subheading`) followed directly by two to five short bullet points (`- Sentence`). The release notes and the app's update window read these version sections, preferring the selected UI language and falling back to English.

## v1.14.182 (2027-01-02)

### Canvas size and transform shortcuts shown on the canvas
- While you change the canvas size or transform, hints show at the bottom left of the canvas: dragging a handle stretches the art too, and right-dragging changes only the size.
- With pixels selected, the resize and rotate shortcuts show in the same spot: Ctrl+T for the selection and Alt+Shift+C for the selection in all frames. Shortcuts you changed are shown as you set them.

### More ways to open Canvas size
- **Canvas size** and **Transform whole layer** buttons are now at the bottom of the left toolbar. They show only when the window is tall enough to leave room.
- You can also choose **Canvas size…** from the right-click menu of the preview image and of document tabs.

### The Region tool is now called Hitbox
- The tool, window and menus are all named **Hitbox** or **Hitboxes**. How it works, your shortcuts and saved files stay the same.
- The user guide uses the new name too, with a new picture of an attack frame.

## v1.14.181 (2027-01-02)

### Rig and animate by asking the AI
- Ask in the AI chat, for example "Put bones in this character and make walk and run animations", and the AI puts bones into one side-view picture and makes idle, walk and run animations as a new document. The original picture stays as it is.
- Before making the animation, the AI can look at the bones and frames as pictures and fix wrongly split parts and misplaced joints.
- Rigging is still being refined, so its name now carries a beta label: **Edit > Rig and Animate (beta)…**

## v1.14.180 (2027-01-02)

### Rig and animate a single side-view drawing
- **Edit > Rig and Animate…** finds the body, tail, arms, legs and bones in one side-view drawing and makes the motion you pick (Idle, Walk or Run) as a new document. With **Make all three** on, it makes all three in one document with `idle`, `walk` and `run` tags, ready to try in the Movement test.
- It tells four legs from two and which way the character faces by itself, and copies the near leg, darkened, when the far leg isn't drawn. Drag joints or paint parts to fix the result.
- It moves the original pixels without making new colors, and planted feet don't slide. The check results show sliding, floating and breaks, and how fast to move the character in a game (px per second).

![Walk and run made from a side-view chick](https://1000pro-1997.github.io/Chickxel/assets/changelog/sprite-rig.gif)

### Built-in motions and per-direction sheets in 3D model import
- The **Motions** button of the import window attaches built-in motions such as walking, running and attacks to a model with a humanoid skeleton, even when its bone names differ. Without a model it starts with the mannequin.
- **Directions** (1–16) renders the same motion from several directions with a tag per direction (`walk_down`, `walk_left` …), and the sheet exports one row per direction. New preset **8-direction walk sheet, 64 px**.
- **In place** keeps motions that move forward on the spot, and **Fixed frame count** splits one cycle evenly into that many frames, without repeating the first frame at the end.

![An 8-direction walk of the mannequin](https://1000pro-1997.github.io/Chickxel/assets/changelog/model-directions.gif)

### Guide: new features and the store's official effects and brushes
- The guide (website and F1) now covers Rig and Animate and the built-in 3D motions and per-direction sheets, and lists the official effects and brushes in the store, with new pictures and clips.
- Guide text shows the same icons as the app's buttons, in the same colors, so icon-only buttons are easy to find.

### Other fixes and improvements
- Button and menu names were polished in many languages.
- The AI panel header in Maker, 3D model and VFX now has two rows, so the title no longer overlaps the AI and model pickers.
- The comments in a new script's starter source are now in the UI language.
- The AI status window no longer pushes its bottom rows out of view with four CLI cards; only the card list scrolls.
- The Antigravity install prompt no longer says "your your Google account" (and the same doubled word in other languages).

## v1.14.179 (2027-01-02)

### Google Antigravity in the AI list (beta)
- Pick **Antigravity (beta)** in the AI list to draw and edit with your Google account (free, or a plan such as Google AI Pro or Ultra). No API key is needed.
- It uses the Antigravity CLI (`agy`) installed on your computer. If it isn't there yet, the chat window helps you install it and sign in.
- Choose the model (Gemini, Claude and others your account offers) and the effort. The ring at the top shows how much of your plan's limit you have used.
- It can use only Chickxel's tools and, when you ask, web search. It can't touch your files or run commands, and your own Antigravity settings and history stay separate.

### 20 new official effects in the store
- The online store has 20 new official script effects: Dizzy stars, Sleepy Zzz, Emote pop, Heal aura, Hit spark, Cartoon poof, Landing dust, Speed lines, Shield bubble, Magic circle, Soul rise, Neon sign, Pixel sort, Motion blur, Retro palette, Day-night cycle, Marching ants, Cooldown clock, Vine growth and Wading in water.
- Each comes with its own settings (placement, size, speed, and colors you can turn into gradients) and with its name, description and setting names in every app language.
- They also install and work in the previous version.

![Chicks with official store effects](https://1000pro-1997.github.io/Chickxel/assets/changelog/store-effects.gif)

### Script effects with number tables run faster
- Script effects that keep numbers in array literals, such as a color table at the top (`const PALETTE = [0x1d2b53, …]`) or `[x, y, -1]` inside `render`, now run on the fast path instead of the slower interpreter, with the same result.
- Effects such as Retro palette, Emote pop and Dizzy stars draw 30 to 300 times faster.

## v1.14.178 (2027-01-01)

### Drag nested layers out of their group
- Dragging a layer down past the end of its group, or up above it, now moves it out of the group; dragging further moves it out more levels.
- Dragging left still moves it out one level, and now keeps going while the pointer is outside each parent's block.

![Dragging a layer out of its group](https://1000pro-1997.github.io/Chickxel/assets/changelog/layer-drag-out.gif)

### **Edit image** button under AI chat snapshots
- Canvas snapshots and finished pictures in the AI chat now have an **Edit image** button beside Insert image.
- It opens the picture for markup: draw on it or add comments, then ask the AI to change those parts (the same as clicking the picture).

![Editing a finished picture in the AI chat](https://1000pro-1997.github.io/Chickxel/assets/changelog/chat-edit-image.gif)

### F1 guide in Indonesian, Vietnamese and Thai, and updated guide
- The F1 guide and the website guide are now in Indonesian, Vietnamese and Thai too.
- New and updated pages: a VFX chapter, regions, blend modes and clipping, recovery, Aseprite and PSD files, timelapse, indexed color, batch export, the terminal and the CLI, and the brush and shape pen sets.
- F1 on the region tool and the Asset Manager opens the right page.

### Received brushes show up in the brush list
- Brushes received from the store no longer leave the brush list empty when they finish loading after the panel opens.

## v1.14.177 (2026-12-30)

### Use Chickxel from the terminal with the `chickxel` command
- After you start Chickxel once, the `chickxel` command works in new terminals (PowerShell, cmd, macOS and Linux terminals), including for apps downloaded as a ZIP.
- Typing just `chickxel` opens the terminal screen: the chick and logo, getting-started commands, links to the website, Discord, GitHub and the asset store, and an input box at the bottom.
- `/export` and `/pixelate` ask for the file and format step by step. `/help` shows every command in groups, and `/help call` shows the full usage of one command.
- The text follows the language chosen in Chickxel.

![The Chickxel start screen in a terminal](https://1000pro-1997.github.io/Chickxel/assets/changelog/terminal-home.png)

### View and edit projects and VFX without the window
- `chickxel call <file> <tool>` runs any of the 87 editing tools of the AI chat and MCP without the window: drawing and fills, layers and frames, effects, tilemaps, VFX presets and emitters. Changes are saved.
- `chickxel batch` runs several tools in order and saves once; if one fails, nothing is saved. `chickxel view` draws a picture, frames or a VFX preview in the terminal with blocks.
- AI agents such as Claude Code or Codex can look at the current state and edit it without opening Chickxel. `chickxel tools` lists the tools and their arguments, and `--json` gives results as JSON.
- Targets are .chickxel projects, images such as PNG (saved beside them as .chickxel), VFX JSON files and your VFX (`vfx:<name>`, listed by `chickxel vfx-list`). `chickxel new` creates an empty project.

## v1.14.176 (2026-12-28)

### VFX: make particle effects for game engines
- The new **VFX** page of the Maker tab (right after Effects) makes game effects (explosions, hits, slashes, fire, heals, auras, weather …) from emitters, like the particle systems in Unity and Godot, and plays them live while you change values.
- Each emitter has emission (rate, bursts, delay), lifetime, spawn shape, direction and speed, gravity and other forces, drag, noise, rotation, size and color over lifetime, a particle picture (built-in shapes, the current layer, the document's frames or a PNG, with frame animation), additive glow, trails and sub-emitters.
- **Export** writes native engine assets: a Unity prefab with a Particle System per emitter, a Godot 4 scene with GPUParticles2D nodes, or a baked sprite sheet. Re-exporting keeps the files' references.
- 30 default effects (explosion, hit sparks, fire, heal, rain, snow …) come built in as received VFX in the VFX list, the Animation tab's VFX pane and the Asset Manager. Editing one saves your own copy; **Restore default VFX** in the Asset Manager brings back deleted ones. There is also an AI panel that builds and adjusts effects while looking at the preview.
- VFX are assets: they appear in the Asset Manager and can be shared as files or published to the online store.
- Opening a VFX from the Asset Manager or the Animation tab takes you to that page. Popping the Maker tab out into its own window takes the VFX page along, with its own AI button.

![The VFX page of the Maker tab](https://1000pro-1997.github.io/Chickxel/assets/changelog/vfx-page.png)

### Trails, movement effects and afterimages
- New **Ribbon** emitters draw the path the effect travels (sword swings, dash streaks); **Rate over distance** emits as the effect moves (running dust, footstep sparks); the **Actor (afterimage)** texture makes afterimages of the object the effect is attached to.
- The VFX preview can move the effect along a swing, dash, circle or walk path to show these effects without dragging; the default VFX Sword Trail, Dash Afterimage, Run Dust, Magic Trail and Footstep Sparks open with their path.
- The preview character is now the default chick from Chickxel Village: it walks with its legs moving and faces the way it travels, and in a swing it holds a weapon at the hand (short sword, long sword, katana, axe, spear or magic staff) with the trail on the blade tip. Afterimages copy the chick. A speed control (0.25–3×) makes the walk, swing, dash and circle slower or faster; both are saved with the effect.

### Animation tab: add VFX to objects
- The Animation tab's effects pane lists your VFX: drop one on an object to add it as an effect that follows the object (with an attach point, frame range and front/behind), or hold Alt or drop on a hierarchy row to add a child VFX object with its own keys.
- The pane lists only VFX now; the Slash trail effect is gone. Use the Sword Trail VFX instead (it attaches to the weapon tip by default). Slash trails in existing animation files are dropped when you open them.
- VFX in an animation are exported with it: drawn into GIF, APNG, frame PNGs and MP4, and sent to Unity and Godot as the next two sections describe.

![An attack animation with VFX playing in the Animation tab](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-vfx.gif)

### Unity: VFX run in the game exactly like in Chickxel
- Export animation to Unity has a new default VFX mode, Chickxel runtime: Chickxel's own particle simulation runs inside Unity and draws the VFX from the object's real movement, so a VFX looks the same moving in Unity as it does moving in Chickxel. Trail and ribbon VFX stay trails, with the same pixels.
- Chickxel puts the runtime (ChickxelVfxRuntime.dll and the ChickxelVfx script) into the Unity project once, under Assets/Chickxel/VfxRuntime, and writes one effect file (.bytes) per VFX. In the prefab each VFX is a ChickxelVfx node under its object; the animation clips start it and turn emission on and off.
- Because it follows the actual movement, a VFX also reacts when your game moves, turns or scales the object, not only during the exported clip.
- Afterimage emitters work too; they read the owner's sprite, so Chickxel turns on Read/Write for the atlas it writes.
- Pixel frames and Engine particles are still available in the VFX list of the export row. Godot has no runtime yet and gets pixel frames.

![The same animation running in Unity with the Chickxel runtime](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-vfx-unity.gif)

![The same animation in Unity while game code moves the character](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-vfx-unity-move.gif)

### Godot and Unity: VFX as pixel frames, and exports closer to the Animation tab
- VFX can go to Unity and Godot as pixel frames: every VFX is baked exactly as the Animation tab draws it, one sprite per scene frame, so pixel trails stay pixelated and effects such as ice spikes also show when you scrub the Unity Animation window or the Godot editor. Godot gets this by default; in Unity, pick "Pixel frames" in the export window's VFX box instead of the default Chickxel runtime. "Engine particles" keeps the previous particle-system export (editable in the engine, but it looks different).
- Objects pushed toward the camera (Position Z) are drawn in front in Unity and Godot too, like in the Animation tab, so a sword and its trail no longer hide behind the body. In Godot the order also follows Z when it changes during an animation.
- A picture tag, position or other value that stays the same through one animation but differs elsewhere is now kept in that animation, so the engine no longer shows the first animation's sword frame or a value left over from the previous animation.
- Ribbon trails no longer leave a round dot at the tip when the weapon slows down. In Godot they also thin and fade by age like in Chickxel and no longer lag one frame behind.
- Unity clip key times are written exactly, so scrubbing the Animation window to a frame shows that frame's sprite instead of sometimes the previous one.

![The same animation running in Godot 4 with pixel-frame VFX](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-vfx-godot.gif)

### See VFX the way Unity or Godot shows them
- A new Chickxel / Unity / Godot switch at the top of the VFX preview and the Animation tab shows effects the way the exported effect looks in that engine. Both tabs share the setting; exports and sprite sheets are not affected.
- Unity look: ribbon trails thin out along their length instead of by age, blending is done in linear color like a URP project (translucent parts look lighter), wide shapes aimed one way spread like the exported particle system, and the Animation tab keeps the first frame's drawing order.
- Godot look: distance emission is gone in VFX exports (or turned into a steady rate in animation exports), particle trails replace the particle picture, and drag and outward speed act like the exported scene.
- Both engine looks hide afterimage emitters (engines have no such feature) and show a burst on the frame it is due, including time 0. Particles still use different random numbers in each engine, so only the style, timing and shapes match.

### Smooth engine preview in Export animation
- For Unity and Godot exports, the preview in the Export animation window now plays the way the engine does: sprites move, turn and scale between pixel cells at 50 frames per second instead of jumping a whole pixel at a time.
- GIF, PNG and sprite sheet exports still preview exactly the frames written to the file.

### VFX export also writes the pixel version and works right away
- Exporting a VFX to Unity or Godot now also writes the **pixel version** by default: the effect baked into pixel frames like the preview, as a sliced sprite sheet with an animation and a ready-to-place object (a Unity prefab with SpriteRenderer and Animator, or a Godot AnimatedSprite2D scene). Its files end in `_pixelart`.
- Turn it off with **Also export the pixel version** in the export window, where you also set its frame rate. The particle files are written as before.
- On first use the export folder is filled in: Assets/VFX of your most recent Unity project, the vfx folder of your most recent Godot project, or Documents/Chickxel/VFX. A missing folder is now shown as a warning.
- Switching the export target no longer sometimes keeps the previous target's file list.

### Event and sound markers in the Animation tab
- The timeline has an event row at the top. Double-click an empty spot, use the right-click menu or the flag button in the playback bar to add a marker; drag markers like keys, and select several to copy, paste or delete them (undoable).
- The Inspector sets a selected marker's name, value (text, integer or decimal), kind (event or sound) and sound file (WAV, OGG or MP3).
- During playback, markers light up as the playhead passes them and sound markers play their sound. The speaker button in the playback bar turns the sound off (formats you can hear: WAV on Windows, WAV and MP3 on macOS, WAV and OGG on Linux).
- Exporting to Unity writes the clip's Animation Events and a receiver script `{name}Events.cs` on the prefab (it reports each name and value through EventFired and onEvent, and plays sound markers through an AudioSource). Sound files are copied into the export folder.
- Exporting to Godot makes the scene's root node emit the `anim_event(event_name, value)` signal, and sound markers play through an AudioStreamPlayer audio track. GIF, APNG, PNG and MP4 exports contain neither markers nor sound.

![Event and sound markers on the Animation tab timeline](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-events.png)

### Animation: reopen Unity and Godot animations
- **Open engine file** in the Animation tab opens the animation of a Unity prefab, clip or controller, or a Godot 4 scene (.tscn), as a new animation. Double-clicking the file in the file browser or dropping it works too.
- Brings in the object tree, position, rotation, scale, active and opacity keys, sprite swaps and multiple animations. The shape between keys becomes the matching easing, or a hand-tuned curve when there is none.
- Animation Events in clips and Godot method and audio tracks come in as event and sound markers. Files exported from Chickxel get their marker names, values and sound files back; events made in the engine bring their function name and one argument.
- Works for files exported from Chickxel and for 2D prefabs and scenes made in the engine. The original files are not changed; saving makes a Chickxel animation file.
- Things that cannot be carried over, such as particles, bone skinning, sprite tint and script values, are skipped and listed once. VFX exported as pixel frames come back as a plain object that swaps pictures.

### Animation: record button
- The playback bar has a red **Record** button, on when the tab opens. While it is on, moving, rotating or scaling an object on the stage or in the inspector keys the current frame, as before.
- Turn it off to set up the starting pose without making keys: values without keys change their starting value, and values that already have keys move their whole animation by the same amount.

### Animation tab import pane: Recent tab and icon tabs
- The buttons above the import pane are now icon-only tabs: Files, Animations, Open documents and the new Recent. Hover a tab to see its name and what it does.
- Recent lists the pictures and documents you added in the Animation tab and the animation files you opened or saved there, followed by files recently opened in the Draw screen.
- In Recent, double-click a file to open it, or drag it onto the stage or press Add to add it as an object.

![The Recent tab of the Animation tab's import pane](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-import-recent.png)

### Gallery uploads from the Animation tab: smooth GIF and the animation file
- Uploading to the gallery from the Animation tab now starts with a GIF of all frames, drawn smoothly between keys at up to 50 frames per second. Long animations use fewer frames per second so every frame fits the gallery's frame limit.
- **Also share the editable animation file (.chickxel-anim)** uploads the animation file, with all its animations, instead of a drawing file. Folder paths on this computer are removed.
- The picture's page on chickxel.com offers the picture (PNG/GIF) and the animation file as separate downloads. The animation file has its own icon and a note that it opens in Chickxel's Animation tab.

### VFX in the store: animated previews, publish with the store button
- Publishing a VFX now makes an animated preview: the effect plays once (or one loop), with the preview chick when the effect has a preview motion or an afterimage (as on the VFX page), framed so the whole effect fits. The built-in VFX are updated to version 1.0.3 with these previews.
- In the Maker tab (including its VFX page), the store button next to your account publishes what you are working on (the VFX, effect, brush tip or brush), like that screen's own publish button. Its tooltip says what it will upload.
- In tool tabs with nothing to publish (Pixel to 3D, 3D model, Pixelate), and when the current item can't be published, the button is turned off.

### Open Aseprite files (.aseprite, .ase)
- Aseprite import (.aseprite, .ase): opening an Aseprite document from Open, drag and drop or the file browser creates a new document that keeps layers and groups, frame durations, linked cels, tags (name, range, direction, color), visibility, locks, opacity and cels that extend past the canvas. The original file is left untouched; saving writes a new .chickxel file.
- All 19 layer blend modes are kept, along with the blend mode and opacity of groups.
- Indexed documents open as indexed documents, with the document palette matching the file's palette slot for slot. The palette of an RGBA document becomes the document palette (a color list). Grayscale documents are converted to RGBA, and tilemap layers are flattened to pixels.
- Slices become regions (hitboxes): name, color, per-frame position and size, 9-slice center, pivot and user data. Exporting Aseprite-format JSON writes the same slices as the original. Layer and tag user data is kept too.
- Anything that could not be imported as it is (cel z-index, reference layers, semi-transparent pixels in indexed documents, user data attached to the document or to cels and so on) is listed once right after opening.
- Aseprite files appear in the file browser with a thumbnail of the first frame (blend modes included), and File info shows their size and frame count. Dropping one onto the canvas adds the flattened image as a layer.

![An Aseprite file opened with its layers and tags](https://1000pro-1997.github.io/Chickxel/assets/changelog/aseprite-open.png)

### Open Photoshop documents (PSD)
- File > Open, dropping onto the window and the file browser now open .psd and .psb files as a new document that keeps the layers. Groups become layers with children, and layer names, visibility, opacity and artwork outside the canvas come over as they are.
- Blend modes (18 of them, such as Multiply, Screen and Overlay) become layer blend modes, clipping masks become "Clip to Layer Below", and layer masks become mask layers right above the layer they hide (group masks, mask density and disabled masks included). Blend modes Chickxel doesn't have are replaced with the closest one, and the affected layers are listed.
- Text, smart object and fill layers are imported as the pixels stored in the file, and adjustment layers are skipped. Anything that can't be carried over as is, such as layer styles and mask feathering, is listed once after opening.
- RGB, grayscale, indexed and bitmap documents are read as they are, 16- and 32-bit channels are reduced to 8 bits, and CMYK and Lab are converted to similar colors without a color profile.
- Large documents show progress while opening and can be cancelled. A canvas side can be up to 16384 pixels.
- The original PSD is never changed. Saving asks where to put the .chickxel file.
- The file browser shows PSD thumbnails, and dropping a PSD on the canvas adds the flattened picture as a layer.

![A Photoshop document opened with its layers](https://1000pro-1997.github.io/Chickxel/assets/changelog/psd-open.png)

### Layer blend modes, clipping and mask layers
- Layer blend modes: Multiply, Screen, Overlay, Darken, Lighten, Color Dodge, Color Burn, Hard Light, Soft Light, Difference, Exclusion, Addition, Subtract, Divide, Hue, Saturation, Color and Luminosity. Pick one in the "Blending and Opacity…" window (right-click a layer name in the timeline) and the canvas updates as you choose. A layer with children blends its whole subtree at once.
- Clip to Layer Below: shows a layer only where the layer right below it is drawn (right-click a layer name, or Frame·Layer > Blending, Clipping, Mask). Consecutive clipped layers share the same base.
- Mask layers: "Add Mask" creates a mask layer above the selected layer; erase to hide, draw to reveal. Any layer can also be turned into a mask with "Use as Mask Layer", and the mask's opacity is its strength.
- Layer rows show blend, clipping and mask marks and the blend mode name.
- AI tools can read and change a layer's blend mode, clipping and mask role (`get_document`, `set_layer`).
- The layer "Opacity…" window is now "Blending and Opacity…" and previews changes on the canvas while you adjust (Cancel reverts).
- Documents that use blend modes, clipping or masks are saved with a newer file version and do not open in earlier versions of Chickxel (documents that don't use them are unaffected).

![The Blending and Opacity window with the blend mode list](https://1000pro-1997.github.io/Chickxel/assets/changelog/blend-modes.png)

### Indexed color mode: edit a palette color and the artwork follows
- Edit > Color mode can switch a document to indexed color. The artwork is stored only in the document palette (up to 256 colors), and drawing with any other color snaps to the nearest palette color.
- Double-click a slot in the document palette at the top of the color panel to change its color; everything drawn with it changes across all layers and frames in one undo step. Drag slots to reorder.
- When converting, pick the palette from the artwork's own colors, a reduced color count, or one of your app palettes, with optional dithering.
- The document palette is saved in the file and can be copied to and from app palettes.

![The document palette of an indexed color document](https://1000pro-1997.github.io/Chickxel/assets/changelog/indexed-color.png)

### Palette cleanup
- See how many pixels use each color, then remove unused colors, merge similar colors or sort by hue (Edit > Color mode > Clean up palette…).

### Indexed PNG export and palette PNG import
- Indexed documents export sheets and frame PNGs as indexed (palette) PNG at 1, 2, 4 or 8 bits, with slot numbers matching the document palette. You can turn this off in the export window.
- GIF export uses the document palette as the global palette.
- Opening a palette PNG creates an indexed document with that palette.

### Hitboxes and action points (regions)
- Drawing documents can now hold named regions: boxes to use as hitboxes, and points to use as action points such as a muzzle or a hand position. With the new Region tool, drag empty canvas to make one, drag it to move it, and drag a corner to resize it (snaps to pixels; regions can sit outside the canvas).
- A region's shape is set per frame with keys. A key holds from its frame until the next key, and "None from this frame" lets a hitbox exist on the attack frames only. Regions follow along when you add, move or duplicate frames, and when you resize, flip or rotate the canvas.
- Frame·Layer > Regions (hitboxes, action points)… opens a window to edit the name, kind, color, user data and coordinates, plus an optional 9-slice center and pivot. The timeline marks the frames that hold a key for the selected region. View > Show regions turns the overlay on and off.
- Regions, tags and layers can carry user data (free text for your game code to read).
- Export: `meta.slices` and tag/layer `data` in Aseprite-format JSON, trigger BoxCollider2D objects (moved and switched on and off per frame by the clips) and point objects in Unity prefabs, and Area2D, CollisionShape2D and Marker2D nodes that follow the shown frame in Godot scenes.

![A hitbox and an action point on the canvas with the Regions window](https://1000pro-1997.github.io/Chickxel/assets/changelog/regions.png)

### Export tilemaps to Tiled, Unity and Godot
- File > Export has a new engine choice, Tiled. Tilemap layers are written as a Tiled JSON map (.tmj) with tilesets (.tsj + tile sheet PNG).
- With Unity or Godot selected you can turn on "Also export tilemaps". Unity gets tile sheet sprites, tile assets and a prefab with a Grid and Tilemaps; Godot (4.3 or later) gets a TileSet resource and a scene with TileMapLayer nodes.
- Flips and rotation, large tiles, animated tiles, free floors, multiple tilesets, and hidden or translucent floors carry over, so the map looks the same in the engine as in Chickxel.
- Tile padding and edge extrusion for the tile sheet keep seams from showing between tiles in the engine.
- "Export tileset…" in the tileset manager exports just a tileset without a map.
- Exporting again keeps Unity guids and references.
- Auto tile rules and collision shapes are not exported (the map contains the resulting tiles).

![Tilemap export options in the Export window](https://1000pro-1997.github.io/Chickxel/assets/changelog/tilemap-export.png)

### Command-line export and conversion
- Export without opening a window, from a terminal, batch file or CI: `Chickxel export <file|folder>…`. Without a format it makes the export list saved in each project (the same result as exporting in the app, including Tiled, Unity and Godot tilemap files for rows that have tilemap export turned on); with `--format` (sheet, png, jpg, tga, bmp, atlas, frames, gif, apng, json, unity, godot, godot-scene, mp4) it writes that one format into the `--out` folder. `--scale`, `--tag`, `--frames`, `--recursive`, `--on-save`, `--dry-run`, `--quiet`, `--json` and `--log` are available, and animation documents (.chickxel-anim) are accepted too.
- `Chickxel pixelate <image|folder>… --preset <name|file>` converts a folder of images with one Pixelate preset (PNG or .chickxel). `--list-presets` shows the names and `--export-preset` writes a preset to a file for use on another computer. Auto-optimizing presets with a time limit can give slightly different results from run to run (`--list-presets` marks them); set `"Seconds"` to 0 in the preset file when you need the same result every time.
- Exit codes are 0 (success), 1 (something failed or was skipped) and 2 (wrong usage). Rows whose saved export location points outside the project's folder are written only with `--allow-outside`. `Chickxel --help` explains how to run it from each shell.

### Batch export folder
- File > Batch export folder…: finds the projects in a folder (optionally its subfolders) and makes their saved export lists in one go. Each file shows how many export rows it has; pick the ones you want and run, with a progress bar, cancel, a result summary and a list of failures.

![The Batch export folder window](https://1000pro-1997.github.io/Chickxel/assets/changelog/batch-export.png)

### Drawing timelapse
- Record your drawing process and export it as GIF, APNG or MP4 (**File > Export Timelapse…**). While recording is on, one shot of the frame being edited is kept each time the document changes, and undone actions are left out of the video.
- In the export window, set the total length (seconds) or a time per frame (ms), the scale, how long to hold the last frame and the background (transparent or a color), and check the result in the preview. MP4 needs ffmpeg.
- The recording is saved inside the project file (.chickxel) — up to 4,000 shots and 16 MB; beyond that it is thinned evenly. It is not included in the editable file uploaded to the gallery.
- Recording is off by default because it makes project files larger. Turn it on for a document in the export window (where you can also clear its recording), or for all new documents in **Preferences > General > Timelapse**.

![The Export Timelapse window](https://1000pro-1997.github.io/Chickxel/assets/changelog/timelapse.png)

### Never-saved documents are kept as recovery copies
- New documents you haven't saved yet, and imported images not yet saved as .chickxel, are now saved separately to the app settings folder whenever editing pauses. If the app closes unexpectedly (a crash, a forced quit, a power cut), the next start offers to restore the documents that were open.
- Documents you close without saving are kept as well, for 7 days by default. Restore or delete them in File > View recovery copies….
- Restored documents open as new, never-saved documents, so no file is overwritten until you choose where to save.
- Turn it off or change the retention period in Preferences > General > Recovery (on by default).
- When an error forces the app to quit, the modified documents it saves at that moment now show up in the same window on the next start.

![The recovery copies window](https://1000pro-1997.github.io/Chickxel/assets/changelog/recovery.png)

### Shape pen: pick several shapes, then random or in order
- The shape tiles start with a shuffle tile for all shapes, selected by default. Click a shape to use only that one, or Ctrl+click (⌘ on Mac) to pick several, even ones that are not next to each other.
- **Order** (Random or In order) now only decides how the next stamp is chosen among the picked shapes. It is one setting for the shape pen and works with received sets too; the old "Selected" order is gone.

### AI chat: one conversation across all AIs, new model picker
- The AI and model are now chosen in one picker: search all models, pick an AI on the left and its model on the right, and set the reasoning **Effort** (Claude and Codex) with the slider at the bottom.
- The picker button shows the AI, model and effort (e.g. "Claude Opus 4.8 Medium"), and a ring next to it fills with how much of the conversation's context is used. Hover it for the token count and your 5-hour and weekly usage limits (Claude and Codex).
- Switching the AI mid-chat keeps the same conversation. The new AI receives a recap of what it hasn't seen yet, and switching back resumes that AI's own session.
- AIs you haven't signed in to show a **Sign in** (or Install / Connect) button in the picker instead of models.
- Past chats from all AIs are in one list that shows which AI and model answered last. Existing chats are merged automatically.
- The AI panels in the tool tabs (feature maker, 3D model, VFX …) use the same picker.
- Those AI panels now start open. If you close one, it stays closed the next time you open that tool until you open it again.

![The AI and model picker in the AI chat](https://1000pro-1997.github.io/Chickxel/assets/changelog/ai-model-picker.png)

### AI puts same-kind variants in skins
- When the AI makes a set of things of one kind that share the same frames, such as five crops with four growth stages each, it draws the stages once as frames and puts each variant in its own skin, so the timeline no longer grows with every variant.
- New example request in the AI chat help: growth sprites for five crops, with stages as frames and one skin per crop.

### Asset Manager is one screen, updates are checked once a day
- The Installed, Store and Updates tabs of the Asset Manager are merged into one screen. Browse the store on the website with Browse store in the toolbar; Open in Chickxel on the website opens a window with just that package, where you see its preview and details and install it. After installing, the asset is selected in the Asset Manager.
- Assets with a newer version show it in their row and get an update button in the details. The bar above the list installs them all at once with Update all (with progress and cancel) and skips assets you changed after getting them.
- Turn on Auto-update (off by default) to install new versions of assets you haven't changed after the daily check; you are told what was updated.
- Updates are checked by themselves at most once a day (on start, when opening the Asset Manager, and in the Maker tab and the Effect Maker). Press Check for updates to check right away. With nothing new, a check takes a single request.
- Installed assets that are on the online store (received, built in, or published by you) have an **Open on Website** button that opens their page on chickxel.com.

### Adding an effect to some frames only recomputes those frames
- Adding, changing or removing an effect that covers only some frames now recomputes just the frames whose result changes, on the canvas, timeline thumbnails and in the effect window preview. Other frames keep their finished pictures.
- Effects that draw other frames, such as Afterimage, still recompute every frame when an effect they see changes. Changing only the afterimage itself recomputes just its frames.

### Pixelate: the Clean up button stops a running cleanup
- While a cleanup or optimizing runs, the green Clean up button next to the preset list turns into a red Stop button; click it to stop the run, including the remaining presets.

### Other fixes and improvements
- AI chat: opening the chat no longer leaves "Checking…" in the header and the "New chat" button disabled after the sign-in check has finished. The header shows the signed-in account, and "New chat" opens the list of past chats.
- Opening a picture whose Unity .meta file has an unmatched bracket no longer hangs while memory keeps growing.
- A GIF that declares an impossible frame size is now reported as a damaged file instead of raising an unexpected error.

## v1.14.175 (2026-12-26)

### VFX (Beta)
- Create particle effects in Maker and preview them live.
- Use VFX in animations and export them to Unity or Godot as pixel frames or engine particles.

### Known bugs
- An error can occur when exporting VFX.

## v1.14.174 (2026-12-24)

### Heavy effects no longer freeze the app
- Adding a slow effect (such as a script effect) or changing its values no longer makes the app stop responding; the file list thumbnail of an unsaved document is now made on a worker thread.
- While a frame is being computed, that frame's part of the effect bar in the timeline is dark and fills up from the left as it progresses.
- The saving and exporting overlay has a **Cancel** button (or Esc). A cancelled save leaves the previous file as it was and keeps the document marked as modified.
- Saving reuses the first frame the editor has already computed as the file thumbnail, so heavy effects are not computed a second time while saving.
- A script effect that is heavy but finishes (such as Swirl Lines on a large, fully filled canvas) is no longer stopped halfway for running too many statements: canvas, save and export computations, which show progress and can be cancelled, allow 10 times as many statements.

### Performance settings: memory, parallel rendering and disk cache
- Preferences has a new **Performance** tab. Every option leaves the resulting images exactly the same.
- **Reuse large arrays and give back unused memory**: script effects reuse their large number arrays instead of allocating new ones every frame, and once rendering has been idle for 2 seconds the app gives unused memory back to the system.
- **Parallel rendering** sets how many frames and thumbnails are computed at once. Automatic now also looks at memory (one job per 2 GB), so computers with little memory compute fewer frames at a time instead of running out.
- **Disk cache** keeps frames that no longer fit in the memory budget in the temporary folder and reads them back instead of recomputing them. It has a size limit and a button to clear it, and is deleted when the app closes.

### Other fixes and improvements
- On Windows installs from the old Gpixel days, the browser asked to open "Gpixel" for Chickxel links; it now says Chickxel.

## v1.14.173 (2026-12-24)

### Brush engines, build-up, blend modes and input curves
- Brushes have an **Engine**: Stamp, Bristle (hairs that run dry), Ribbon (one continuous flat nib), Sketch (extra lines to nearby points) and Particle (sparks that fly and fall).
- **Build-up** makes overlaps darker with a flow amount, and **Airbrush** keeps spraying while you hold still. Each brush can use a blend mode (Multiply, Screen, Overlay, Add, Darken, Lighten, Behind, Color) and **Paint mixing** drags the color underneath along.
- Patterns can be scaled, rotated and inverted (rotated lines make hatching) or come from a picture. A brush can stamp several shapes in order or at random, and a **Dual brush** paints only where a second stamp overlaps, or cuts it out.
- **Input links** tie pressure, speed, distance, fade, stroke direction, random, pen tilt or pen twist to size, opacity, flow, angle, roundness, scatter, hue, saturation, brightness or secondary color through a curve. Click the small curve to edit it large.
- Brush packages that use these settings need app 1.14.173 or later.

### Brush AI and default brushes from the website
- Maker › **Brushes** has an **AI** panel: describe a brush and the AI sets its values and refines them while looking at sample strokes.
- The seven default brushes are now official received brushes (globe icon) like the ones from the website, so they can be updated. Unchanged default brushes from earlier versions are replaced by them; **Restore default brushes** in the Asset Manager puts deleted ones back.
- 21 new official brushes on the website use the new engines: dry bristle, ink ribbon, sketchy pencil, sparks, watercolor wash, falling leaves, meadow, hatching, comic tone and more.

### Right-click menus in Maker lists
- The brush, brush shape, shape pen set and gradient lists in the Maker, and the set list beside the canvas while editing a shape pen set, have right-click menus.
- Use it in the tool, rename, duplicate, export, publish, copy to your assets, **Update to the latest version** for website assets, show in the Asset Manager and delete.
- Switching gradients, brush shapes or sets in the Maker no longer asks to save changes you didn't make.

## v1.14.172 (2026-12-22)

### Maker: brushes, shape pen sets and gradients
- The **AI Maker** workspace tab is now **Maker**, with **Effects**, **Brush shapes**, **Brushes**, **Shape pen** and **Gradients** pages.
- **Brushes**: pick, edit and try a brush on a test pad (pen pressure and speed count), rename, export and publish it. Changes save as you go.
- **Shape pen**: make a set from the canvas, a selection, a cel or PNG files, reorder and delete shapes, preview a stroke, use it in the tool and publish it.
- **Gradients**: edit color and opacity stops, interpolation, color space and dithering with a strip and pixel samples, then save, use it in the Gradient tool or publish it.
- Newly made assets: after the first save, the page's publish button glows once to suggest publishing. The Brush tool has a **Make brush…** button and the custom shape row a **Make brush shape…** button that open the Maker.

### Other fixes and improvements
- When the system can't open a file dialog, an error now explains why (on Linux, with a hint about the desktop portal) instead of nothing happening.

## v1.14.171 (2026-12-22)

### Taper start and end can be turned off
- The Brush tool's Dynamics box has a **Taper start and end** check box. Turn it off and stroke width follows only pen pressure and speed, so lifting while pressing hard keeps the end thick.
- Turning it back on restores the last taper lengths.

### Received assets can't be exported unchanged
- Effects, gradients, shape sets and brushes you got from the website or a package file can no longer be exported as they are, and neither can copies you only renamed. Once you change one, you can export it as yours.
- Exporting several assets leaves the unchanged received ones out and says how many.

### The AI chat can find effects and brushes on the website
- With **Find assets on the website** on (the AI drawing settings' tool list, on by default), the AI looks for a website effect or brush that fits what you asked for and shows a card above the chat input: a preview, why it fits, **Download** / **No thanks** and **View on the website**.
- If you download it, the AI draws with it (adding the effect, or painting strokes with the brush). Downloads made this way count toward the asset's downloads and views.
- When the AI is done, a card asks **Did you like the asset?** with **Like** and **Close**; Like likes it on the website (sign-in needed).
- The AI can now paint with your brushes too (the same engine as the Brush tool).

### Gradient tool shapes, bands, blocks and dirty gradients
- The Gradient tool has new boxes: **Shape** (linear, reflected, radial, diamond, square, angle; repeat, mirror repeat, reverse colors), **Bands and blocks** (cut into hard color steps; one color per square block), **Dirty** (strength, speck size, grain / cloud / scratch style, seed with a new-pattern button) and **Where to paint**.
- **Where to paint** can limit the fill to the rectangle you drag, keep transparent areas (paint only over existing art and keep its opacity) and blend over the art instead of replacing it.
- **Turn all effects off** goes back to a plain linear gradient.

### Custom brush shapes
- The Pencil's Brush box (also used by Gradient Pencil, Dodge/Burn, Dither, Replace Color brush and shape outlines; not the Eraser) and the Brush tool's Tip box have a fourth shape, **Custom**: pick a picture shape below it, and the brush stamps that shape at the brush size. **Use transparency** decides whether semi-transparent parts paint lighter or fully.
- **Make a shape** turns the selection, the current cel or a PNG file into your own shape (up to 64 px a side); publish it from **Manage shapes…** (Asset Manager › Brushes) like other assets.
- The website has a new Brush tips tab with 12 official shapes (star, heart, leaf, grass, splatter, cloud, sparkle, bristles, chalk, ring, raindrop, snowflake). A brush that uses a custom shape carries the shape with it when shared.
- Twelve default shapes come built in: star, heart, leaf, grass tuft, splatter, cloud puff, sparkle, bristles, chalk grain, ring, raindrop and snowflake. Shape previews (website and Asset Manager) show the shape itself next to continuous horizontal, wavy and vertical strokes drawn with it.

### AI Maker: brush shapes
- The **Effect Maker** workspace tab is now **AI Maker**, with **Effects** and **Brush shapes** pages.
- On **Brush shapes**, draw a custom brush shape pixel by pixel (left button paints, right button erases, Opacity for semi-transparent pixels, up to 64 px per side). Start from the open drawing's cel or pick a received or saved shape to edit.
- Ask the AI panel for something like "a small maple leaf" and the AI draws the shape and refines it while looking at a sample stroke. Undo brings back the previous shape.
- **Save** adds it to the Pencil's and Brush's custom shape list; **Use on Pencil** applies it right away and **Publish…** uploads it to the website.

## v1.14.170 (2026-12-22)

### Brush tool with custom brushes
- A new **Brush** tool (in the Pencil slot) paints with brushes you set up: tip shape, size, spacing and texture (random spray dots or a fixed Bayer pattern), opacity and soft edge.
- Brushes can taper at the start and end of a stroke, change size and opacity with pen pressure and size with speed, and jitter position, size, hue, saturation and brightness. Color can be the primary, the secondary, a random pick of the two, or change along the stroke.
- Six starter brushes are included. **Manage brushes…** opens the Asset Manager's new Brushes filter, where you make, duplicate, rename, import and export brushes (`.chickxel-brush`) and share them with **Publish Online**.
- The website's asset store has a Brushes tab with 26 official brushes (the six starters plus ink liner, marker, chalk, charcoal, airbrush, dithers, scatter brushes and more), each with a stroke preview and a short description.

![Painting strokes with the six starter brushes](https://1000pro-1997.github.io/Chickxel/assets/changelog/brushes.gif)

### Stabilizer, Lasso Fill and Smudge
- **Stabilizer** (0–10) smooths strokes for the Pencil, Brush, Eraser and other drag tools; the line catches up when you stop and ends where you let go.
- **Lasso Fill** (in the Fill slot) fills the inside of a shape you drag.
- **Smudge** (in the Dodge/Burn slot) works like Photoshop's: it picks up color and drags it along, farther with higher strength and bigger sizes, and pen pressure lowers the strength. **Push pixels** moves pixels without making new colors, like liquify.

![Smudging across four color stripes](https://1000pro-1997.github.io/Chickxel/assets/changelog/smudge.gif)

![Lasso Fill with the left and right mouse buttons](https://1000pro-1997.github.io/Chickxel/assets/changelog/lasso-fill.gif)

## v1.14.169 (2026-12-19)

### Shape points and handles in the animation graph
- In the graph view, small hollow circles (shape points) sit on the curve between keys. Drag one to reshape that span directly; hold Shift to move it one way only.
- Click a key or shape point to show its handles, and drag a handle end to change slope and length, as in Unity's curve editor or Blender. Shift keeps the length, Alt moves only that side.
- Handles can be free, aligned, mirrored or (for shape points) auto. The key menu's **Handles** submenu also smooths, flattens or straightens them.
- Right-click the curve for **Add shape point here**; right-click a shape point to remove it or reset the shaped span. Unity export keeps the shape, and Godot export bakes it into a key per frame.

### More curve shapes and timeline scrolling
- The key menu's shapes moved into a **Curve** submenu, with six new ones: cubic ease in, out and in-out, overshoot both ways, elastic start and bouncing start.
- The mouse wheel over the keys now scrolls sideways; Shift+wheel scrolls up and down, Ctrl (Cmd)+wheel zooms the frames and Alt+wheel zooms the graph's values.
- Dragging with the middle button pans the timeline.

### Empty pictures are not uploaded
- **Upload to Gallery** stops with a message when a picture is empty (every pixel transparent or one color, in every frame for a GIF), so an untouched new canvas isn't posted by mistake.
- **Publish Online** shows an error when the list preview is empty. An animated preview passes when any frame shows something.

### Indonesian, Vietnamese and Thai text
- The Indonesian, Vietnamese and Thai screens show their translations; before, they fell back to English.

## v1.14.168 (2026-12-07)

### Unity export reuses what the source files already export
- An animation exported to Unity no longer packs a second copy of pictures the source .chickxel files already export: a plain PNG layer atlas is used too (switched to Unity in place, keeping the guid Unity gave it), and so is the plain PNG of a document with one layer and one skin.
- Moving a pivot in the animation no longer makes a copy: the object keeps the source sprite and its SpriteRenderer sits on a Sprite child shifted by the difference.
- When something is missing, a window shows what will happen to each source file (export again, switch to Unity, add layers and skins, or create only when there is nothing to use) and which objects would go into the animation's own atlas, with Export to sources highlighted.

### Korean file names on macOS
- Files Chickxel saves and exports on macOS now use composed Korean names, so Unity and other tools no longer show the letters split apart.
- Saving an older file again also fixes its name and its .meta.

### Animation names and export rows
- A new animation is named after the source document it was made from instead of "Layer 1", for both the save window and export names; export rows that kept the default name follow the file name when you save.
- New rows in the Draw and Animation export lists start with "also make it when saving" turned on.

## v1.14.167 (2026-12-07)

### Unity export uses the source files' sprites
- Exporting an animation to Unity no longer packs its own copy of the pictures: the prefab and clips point at the layer sprites the source .chickxel files export. If those are missing or out of date, it asks whether to add a Unity export to the source files (all skins included, with Sprite Libraries when there are skins) and saves it there. Pictures that are not found still go into the animation's own atlas.

### Smooth animation exports
- GIF, APNG, PNG, MP4 and new-tab exports draw between keys like Smooth playback on the stage (about 50 frames per second). Turn off Draw between keys to get one picture per scene frame. The export window now has the picture settings (scale, smooth edges, draw between keys), and its preview plays the same way.

### Zoom and pan in the previews
- Scroll over the Draw preview or the Animation preview to zoom around the mouse, and drag with any mouse button to pan. The zoom button then shows Manual; choosing Fit or a multiple re-centers. A click without dragging still opens the large window (left) or the menu (right).

### Animation preview that always plays
- A Preview pane above the inspector in the Animation tab always plays, separately from the playback bar: it draws like the stage (same pixels, effects and Smooth setting) and has the same buttons as Draw's preview: play/pause with loop settings, FPS, zoom and background. Pick which animation it shows; scroll over it to zoom and drag to pan (the zoom button then shows Manual, and choosing Fit or a multiple re-centers). With Backdrop on, the preview shows the backdrop picture in the same place as on the stage, with the chosen background color around it. Fold it, or show it beside the stage with the split button at the right end of the file tab bar (or in its title bar), splitting the stage in half.

## v1.14.166 (2026-12-06)

### File list thumbnails follow edits right away
- The file list shows the open document's current picture shortly after each edit, including edits the AI makes through MCP, not only after switching tabs.
- A file changed on disk no longer keeps its old thumbnail until the app is restarted.

### More 3D shapes: prisms, n-sided pyramids, Platonic solids, capsules, pipes and rounding
- 3D shapes in Pixel to 3D add Prism, Platonic solid, Capsule and Pipe. Prisms and pyramids take a number of sides from 3 to 12 (triangular, pentagonal, hexagonal and so on).
- Platonic solid makes a tetrahedron, octahedron, dodecahedron or icosahedron that fills the shape box.
- Rounding rounds every edge of a box or the side edges of a prism; a 4-sided prism facing front becomes a rounded rectangle.
- Pipe is a hollow cylinder whose wall thickness is set with Tube.

### AI chat with API keys, Ollama, OpenRouter, Grok and DeepSeek (beta)
- Claude, Codex and Gemini can also run on an API key instead of a sign-in: paste the key on the sign-in screen; it is stored only on this computer and passed to the CLI.
- New AIs in the chat list talk to their APIs directly without a CLI: OpenRouter, Grok (xAI) and DeepSeek with an API key, and Ollama with models running on this computer.
- They use the same editor tools as the other AIs; models that handle tools poorly may not get far. DeepSeek can't see images.
- Saved keys can be removed in AI Status and Settings.
- When asked to create or organize files, the AI (chat and external connections) now aims for one tidy Chickxel project: sequences as tagged frames, same-size variants (tiles, weapons, monsters) as skins of one layer.

### AI can animate: 3D object layers and the Animation tab
- The AI (chat and External AI Connection) can turn, move and scale 3D object layers per frame, fill in smooth turns between two keys, move their pivot, and add 3D model files as new 3D layers.
- The AI can work in the Animation tab: add pictures, open documents (3D layers become 3D objects) or empty group objects, change them, set and delete many keyframes at once with easing, change scene settings, look at rendered frames and make the result into a new tab.
- The AI can gather separate picture files into one document as skins of one layer (one skin per file): single pictures become one frame, sprite sheets are cut into frames (grid found automatically, or a given cell size or count), animated files keep their frames. The canvas grows and frames are added as needed.
- Two new tool groups in the AI tool settings, 3D object layers and Animation tab, can be turned off like the others. Each AI change in the Animation tab is one undo step there.

### Indonesian, Vietnamese and Thai
- The app can now be shown in Indonesian, Vietnamese and Thai, so it has the same 14 languages as the website. Pick one in Preferences > General > Language.
- AI-made effects are translated into these languages too, and the effect language list shows Portuguese as `pt-BR`, the code the app uses, so a Portuguese translation is marked as done.

### Pick, drag and delete several animation objects
- In the Objects list, Ctrl+click adds or removes one object and Shift+click selects a range; drag or delete them together.
- Deleting a parent now deletes its children too instead of moving them up a level.
- Pressing a row again right after selecting it starts a drag instead of renaming; double-click and release to rename.

### Several animations such as walk and attack in one animation file
- Pick and add animations at the start of the Animation tab's playback bar, like Unity animation clips. Objects and the hierarchy are shared; only the keys differ per animation.
- Its menu duplicates, renames, reorders and deletes animations and sets whether each loops in game engines. Everything is saved in one `.chickxel-anim` file.
- Unity export writes one clip per animation as states of the Animator Controller; Godot export puts each into the AnimationPlayer. The first one in the list plays by default.
- Dragging an open document onto the stage now puts its center under the mouse, the same as dragging a file.

### Turn animation objects on and off with a check box, keyed per frame
- Every row in the Objects list now starts with a check box, like turning a GameObject on or off in Unity. Unchecking hides the object and its children.
- Changing the check box sets a key on the current frame, so objects can appear and disappear during an animation. The timeline shows it as a Visible row that switches exactly at its keys.
- Unity export writes it as a GameObject active (m_IsActive) curve; Godot export as a visible track.

### Animation export (GIF, APNG, PNG, MP4), grouped in the file list, and gallery upload
- Export… at the bottom of the Animation tab writes each animation as GIF, APNG, PNG per frame or MP4 (needs ffmpeg). Files are named `{file name}@{animation}` and go next to the animation file by default.
- `.chickxel-anim` files now show in the file list with a first-frame thumbnail, with the exported files grouped under them. Clicking one opens it in the Animation tab (File > Open works too).
- Upload to Gallery while the Animation tab is showing renders the selected animation and uploads it as a GIF or PNG.

### Pick skins for animation objects
- Layers with skins now show the current skin name at the right of their row in the Objects list; click it to switch to another skin.
- All skins come in with the same size and pivot, so switching keeps the object in place, and they are saved in the animation file.

### Double-click in the Animation tab's file list opens the file in Draw
- Double-clicking a picture in the Animation tab's file list now switches to the Draw screen and opens it. To add it as an object, drag it onto the stage or use Add image.
- Animation files (.chickxel-anim) still open in the Animation tab on double-click.

### Fold the Animation tab's file pane
- The folder button at the top of the Animation tab's tool bar folds and unfolds the Files and Open documents pane on the left, like the Draw screen's file pane. It stays folded next time.

### Copy, cut and paste animation objects
- In the Objects list, Ctrl+C, Ctrl+X and Ctrl+V copy and paste the selected objects together with their children (also in the right-click menu). They can be pasted into another animation file too.
- Duplicate (Ctrl+D) now copies children too and works on several selected objects at once.
- Selected keyframes can be copied (Ctrl+C), cut (Ctrl+X) and pasted (Ctrl+V) at the current frame, keeping their spacing, values and easing; keys of one object paste onto the selected object. Also in the key right-click menu.

### Edit in Draw for animation objects
- Right-click an object and choose Edit in Draw to switch to the Draw screen, open the file or open document it came from, and select the layer with the same name.
- If its source can't be found, its picture opens as a new document tab.

### Animation picture playback starts on the first tag and stays after deleting keys
- A tagged document added to the Animation tab now plays only its first tag at first. Without tags it plays all frames as before.
- Deleting all playback keys in the inspector's Animation group now keeps what was playing (tag, frame, range, loop and speed), the same way deleting position keys keeps the position.

### One export window for animations (Ctrl+E)
- In the Animation tab, Ctrl+E or Export… at the bottom picks GIF, APNG, PNG per frame, MP4, Unity or Godot in one window. The separate Unity and Godot buttons moved into it.

### Animations button in the Animation import pane
- The import pane on the left of the Animation tab has a new Animations button that shows only animation files (.chickxel-anim). Double-click one to open it.

### Parent effects look the same in Animation as in Draw
- An effect on a parent layer set to Combined with children (an outline around a character, for example) is split among the parts when brought into Animation, as if each part had been drawn with it: a pixel the effect changed goes to the part drawn there, and a new pixel around the picture (outline, shadow) goes to the nearest part. The character looks the same as in Draw, and turning one part takes its own share of the outline with it.
- Apply permanently now works for effects Combined with children too. The changed pixels are split among the child layers the same way (parts grow to fit).
- Layer opacity comes in as the object's opacity instead of being baked into the picture, so a parent fades its children too.

### Animation effects: slash trail
- A new effects button under the files button in the Animation tool bar opens the Animation effects list in the left column, like Draw's effect list: alone it fills the column, together with the files they split it top and bottom. Each effect shows a moving preview, and there is a search box. Drag an effect onto an object row in the timeline (it starts at that frame) or onto an object on the stage; double-click adds it to the selected object.
- Slash trail draws a crescent where a weapon swept. By default it is drawn smoothly at screen resolution: a bright outer rim and a see-through inside that fade out. With Paint in picture pixels the same look is turned into pixel art on the picture-pixel grid: how bright each pixel looks becomes one of three tones (edge, light, band color) and the see-through inside keeps three opacity steps (35, 65, 100%), with stray single pixels removed. The band color can be a solid color or a gradient, like Draw's effect colors: a gradient runs from the head of the trail to the tail, or, as one color that changes over time, changes while the effect plays: the newest edge is bright, older parts thin out, dither and fade a few frames after the effect ends. It takes the pixel farthest from the object's pivot as the tip, so put the pivot at the handle.
- The AI can manage the Animation tab's animations (new, select, rename, loop, delete) and puts a different motion into its own named animation instead of appending keys after the current one.
- AI chat window: when the window is narrow, the Image, Attach canvas, Sketch pad and Current file only buttons shrink (icons stay, names are cut short; hover shows the full name and description), and Send always stays fully visible.
- The Animation tab is no longer marked beta; Animation effects are marked beta instead.
- Effects show as bars in the timeline: drag to move, drag the ends to lengthen, right-click or Delete to remove. The effect's settings (frames, colors, trail length, band start, dither, in front) appear at the top of the inspector. Each animation keeps its own effects, and they are drawn into GIF, video and picture exports.

### Animation timeline: All row and key marks
- The top row of the timeline, All, gathers every object's keys per frame. Click a key there to select (and drag) every key at that frame, or click the name to select all keys.
- Frames that have any key get a small mark under the frame numbers.

### Animation reopens where you left off
- Animation files open in tabs above the stage, like documents in Draw. New and Open add a tab, and each tab keeps its own undo, selection and frame.
- The animation files that were open in the Animation tab open again the next time you start Chickxel, with the same tab chosen.
- Backdrop and the snap buttons moved to the top bar, next to the AI button (they stay above the stage when Animation is in its own window).
- Opening an animation file brings in changes from its linked documents (new effects and so on) right away, instead of only after visiting Draw.

### Effects added to a layer with children cover the children too
- An effect added to a layer that has children (a character, for example) now applies to the picture combined with its children from the start, so an outline on the parent goes around the whole character.
- The effect settings in Tool settings now have Apply to (This layer only · Combined with children), so you can switch it without opening the Effects window.

### Settings of the effect picked in the timeline appear above the tool settings
- Picking an effect in the timeline now shows its settings at the top of the Tool settings panel, so you don't have to scroll down to find them.

### Animation objects stay linked to the document they came from
- Changing a layer's picture or pivot in Draw now shows up right away on the animation objects taken from that document (no need to drag it in again). A moved pivot keeps the picture where it is.
- Changing a pivot in Animation changes that layer's pivot too (a document that isn't open is opened in a Draw tab; you save it yourself).

### Animation export uses an export list, like Draw
- The animation Export window (Ctrl+E) now looks like Draw's: the export list on the left, format, name, location and animations in the middle, and a playing preview on the right.
- The list is saved in the animation file, and rows with their box ticked are rebuilt every time you save (Ctrl+S).

### Pop the animation timeline out into its own window
- The Pop out button at the right end of the Animation playback bar moves the playback bar and timeline into their own window so you can make them big (the stage takes the whole center panel). Close the window to put them back.

### Skin previews in the Animation tab too
- An animation object's skin chip now opens the same menu as the timeline's skin chip. With Show as previews on, each skin is a picture card to pick from (both share the setting).

### Buttons respond to the first click while a drop-down list is open
- With a drop-down list or a name suggestion list open, clicking another button closed the list but did nothing else, so it took a second click. The click now closes the list and presses the button.
- The same fix applies to the Animation tab's timing balloon, the AI chat image balloon and the tile and auto-tile menus in the tileset panel.

### Adding a picture from AI chat or Pixelate switches to the Draw tab
- Add as new layer in AI chat and Apply in Pixelate now switch to the Draw tab when another tab is showing, so the transform mode for the added picture is on screen right away.
- When nothing is open, the picture opens as a new document in the Draw tab the same way.

### Full tag names on hover in the timeline
- When a tag name doesn't fit in its box on the timeline's tag strip, hovering the tag shows the whole name in a tooltip.
- Names that fit show no tooltip, and pressing the tag hides it until the mouse moves again.

### Playback loops the selected frames
- With two or more frame headers selected in the timeline (drag, Shift+click or Ctrl+click), playback loops only those frames; frames that aren't next to each other play in order.
- A selected tag still comes first, with its direction and play-once setting. Selecting cels or layers, or a single frame, plays every frame again.
- Changing the selection while playing updates the loop right away.

### Preview playback settings: play once, a set count, pause at the end
- The arrow next to the preview's play button opens playback settings. The default is still to loop forever.
- Play once plays one pass from the first frame on each press and stops; Fixed count plays that many passes.
- Pause (ms) under After the last frame shows the last frame that much longer before going back to the start. The settings are saved with the app.

## v1.14.165 (2026-12-05)

### Script effects can turn and scale 3D object layers
- A script effect can declare `transform(t, ctx, s)` to change the rotation, scale and position of a 3D object layer for each frame; the model is redrawn with that pose before the other effects, so a turning or pulsing 3D object needs no keys.
- On other layers the same effect treats the picture as a flat card: scale X/Y and rotation are applied around the pivot (turning around Y squeezes and mirrors it), and position and scale Z are ignored.
- An effect with `transform` doesn't need `render`, and it always gets the `3d` tag when published. The AI effect guide and code completion know the new function.
- Previews of an effect with `transform` (effect editor, effect box, packages) turn a 3D chick: the preview chick without its brown outline, made round and as deep as it is wide, so you see its sides when it turns.

### Scale handles in transform mode
- Cell transform and Transform whole layer now show the same handles as the scale tool on the animation stage instead of the rotation-center marker: squares at the ends of the red X bar and green Y bar, and a white square in the middle.
- Drag the X or Y square to scale only that axis (hold Shift to scale both), or drag the middle square to scale evenly.
- Move the rotation center by Alt-dragging the middle square; double-click the middle square to reset it.

### Resizing a 3D layer's canvas keeps the object's size
- With a 3D object layer selected, changing its box with Canvas size (Ctrl+Alt+C) now works like on other layers.
- Growing or shrinking only the margin keeps the object's pixel size and position; stretching or shrinking the picture too makes the object bigger or smaller by the same amount.
- Before, enlarging the box made the model grow with it.

### AI effects always come translated into every app language
- When the AI writes or edits an effect, it now always adds the name, description and setting labels in every app language, not only English.
- The built-in effects, shape pen sets and gradients, and the official packages in the online asset store, now show their names, descriptions and setting names in every app language.
- When the AI writes or checks an effect, it is told which languages are still missing, and the check fails until every app language is filled in.

### Follow-path effects work on 3D and part layers
- On a part or 3D object layer, an effect that reads another layer (such as Follow Path) now sees and draws on the whole canvas like on a plain layer, instead of only the layer's own box plus its margin.

### Animation inspector shows local or global values
- The Position, Rotation and Scale/Opacity groups in the Animation inspector each have a Local/Global button at the top. Global shows and edits values in scene space, including the parent's position, rotation, scale and opacity; Local shows the values relative to the parent as before.
- Keys still store values relative to the parent. With a rotated parent, editing one global axis can change the other local axes too.
- The add-amount box and add button next to each position and rotation value are removed.

### New animations start without perspective
- A new animation scene starts with the camera's Perspective turned off, so Z only sets the drawing order. Turn it on in the Scene group.
- Saved animations keep the setting they were saved with.

### Game engine export buttons in the bottom bar
- Unity… and Godot… now sit at the right end of the Animation bottom bar instead of in their own inspector group.
- Hover over either button for what the export includes.

### Render to image keeps pixels 1:1
- New animations render at scale 1, so a picture at scale 1 comes out at its original pixel size. Scale 4 was the old default.
- Pictures that are not rotated land on whole pixels when rendered, so a picture placed between pixels no longer blurs or grows the image by a pixel.
- 'Smooth edges' is now off for new animations, so rendered pictures keep crisp pixels without semi-transparent edges.

## v1.14.164 (2026-12-04)

### macOS file windows follow the app language
- Open and save windows on macOS (buttons, sidebar) now appear in the language chosen in Settings instead of always in Korean.
- Changing the language in Settings changes these windows too after the app restarts. Dates and numbers inside them still follow the system region.

### 3D layers turn in 3D in Animation
- In Animation, an object brought in from a 3D layer turns its model when you rotate it on X, Y or Z, instead of tilting a flat picture. At zero rotation it shows the picture from the document as before.
- Saved animations keep the model, and Unity and Godot exports bake the turning model into one picture per frame.
- 3D layer rows are tinted purple in the timeline and the Animation hierarchy, and the cube icon is purple.
- Rotation Y spins the model in place around the world's up axis, so a model seen from above turns like a turntable instead of tilting. X turns around the screen's horizontal axis and Z within the screen.

### 3D tutorials match the current screens
- The "Turn 3D into pixel art" and "Make 3D from pixels" tutorials name the convert button exactly as shown on screen (such as "Convert to 2D pixels (beta)").
- In "Make 3D from pixels", the "Detailed 3D settings…" step now explains that it sends the model to the 3D model tab to pick the angle, light and frames, and a new step shows "3D original" and the light mode.
- The 3D model look step also introduces the light mode, dither, hue shift and light convex edges.

### 3D text fixes
- The "Detailed 3D settings…" button in Make 3D from pixels is no longer cut off in translations.
- The hue shift tip now says shadows move toward purple, as they actually do.
- Dither, Steady, Hue shift, Light convex edges, Drop one-frame lines and the revert-built-in-effect question are translated into every language.

### 3D layer and animation 3D fixes
- In Animation, a turned 3D object keeps its layer's effects for that frame. Before, turning it dropped the effects.
- In Unity and Godot exports, children of a turning 3D object turn with it in the engine too.
- Copying whole frames where a 3D cel was erased and pasting them keeps the object hidden there, and brings that frame's position, rotation and scale along.
- Merging documents makes "Shared document light" 3D layers share one light.
- "No light" no longer adds sky reflection to glossy translucent materials.

### 3D object handles like the 3D preview and the animation stage
- 3D Rotate uses the same handles as the 3D model preview: the X and Y rings turn with the model, drag the Y ring sideways, the X ring up or down, the outer Z ring around, or outside the rings to rotate freely. Click an axis end at the bottom left to view from that side, and drag the sun or the Front–Back bar to move the layer's light.
- 3D Move shows axis arrows like the animation stage: drag the X (red), Y (green) or Z (blue) arrow to move along that axis only, or the center square to move in the screen plane.
- Holding Shift while dragging the center square of 3D Move, 3D Pivot or the canvas Move tool keeps the move on the axis closest to the drag.
- Handles turn yellow under the pointer and keep the same size at any zoom.

### Outside-canvas pixels look the same for every layer
- With a part or 3D layer selected, the parts of every visible layer (children included) that hang outside the canvas now show with the outside-canvas view setting, the same as when a normal layer or group is selected. Before, other layers were cut off at the canvas edge.
- The selected part's own pixels outside the canvas follow the same setting instead of showing at full strength.

### Copying and clearing 3D layer frames
- Copying a 3D layer's frame and pasting it into another frame copies its position, rotation and scale instead of showing an error. Pasting into a different 3D layer redraws it with that layer's model.
- Deleting a 3D layer's cel hides the object in that frame only. Turning the object in that frame, or pasting a 3D cel there, shows it again; changing the model or other frames keeps it hidden.

### 3D layers stay 3D after auto-save
- Auto-save no longer drops 3D layers' models. Before, reopening an auto-saved file showed 3D layers as plain pixel layers and lost each frame's position, rotation and scale.

### Palette open in Pixel to 3D
- Pixel to 3D always opens with the palette column shown, even if it was folded last time. The left column still remembers being folded.

### Tools switch right away when a 3D layer becomes a pixel layer
- Converting a 3D layer to a pixel layer (or undoing it) now switches the toolbar and tool options to that layer's tools at once, instead of keeping the 3D tool options until you pick another layer.

### Shared light and no-light mode for 3D layers
- Light mode (This layer's light, Shared document light, or No light (original colors)) is in the 3D object tool options, in the Lighting group of 3D Model, and in Pixel to 3D. The mode you pick there goes into the layer when you add or apply it.
- Layers on the shared light use one light direction and brightness; changing it on one layer redraws them all in one undo step.
- No light draws the original material and texture colors without shading, and the sun handles of 3D Rotate are hidden.

### Choose which frames a 3D edit changes
- The 3D object tool options start with Apply to: This frame only, All frames, This frame to the end, or Start to this frame.
- Typing a position, rotation or scale number puts just that value into those frames; Reset and From previous frame also apply to them.
- Dragging with the 3D Move, Rotate and Scale tools adds the same amount to each of those frames, so the motion between frames is kept.

### Shape preview for Pixel-to-3D shapes
- Next to Direction in the 3D shape settings, a small picture shows the chosen shape at an angle with a yellow arrow for its direction (dashed when it points away). It follows the shape, direction, top size and tube thickness.

### 3D object scale per axis and a movable pivot
- 3D Scale has X, Y and Z handles that stretch along the model's own axes; the center square still scales evenly. Tool options show Scale X, Y and Z.
- New 3D Pivot tool and Pivot X, Y, Z numbers move the point the object turns and scales around; the object stays where it is.
- The Position, Rotation, Scale and Pivot rows now fit the tool options panel.

### One set of transform handles everywhere
- The Move tool on the canvas shows the same X and Y arrows and center square as 3D Move and the animation stage; drag an arrow to move along that axis only, or hold Shift to keep to the axis you moved most.
- The animation stage uses the same handles too, and its Pivot tool now has axis arrows.
- 3D rotation works the same in the 3D preview (Import 3D model, Pixel to 3D) and on 3D layers: same colored X, Y, Z rings, dragging outside the rings turns like a turntable, and Shift turns in 15° steps.
- Moving a 3D object (orthographic view) now shifts it by whole pixels, so its pixel shape stays the same wherever you place it instead of changing with fractional positions.
- A 3D object moved past its layer is no longer cut off: the layer grows to fit, and the part outside the canvas shows like other layers' pictures outside the canvas.

### Turkish UI language and guide
- Turkish now ships with the app. Pick Türkçe in Preferences > General > Display language and restart; a computer set to Turkish starts in Turkish.
- The in-app guide (F1) and the website (home, download and guide pages) are in Turkish too.

### Pixel to 3D fix
- Pixel to 3D models have crisp square edges and corners, also with straight lines: only real slopes and round shapes are angled or smooth, and flat faces are no longer beveled at their edges.
- Pixel to 3D models use far fewer vertices: flat areas of one color become one large face (also in saved 3D files).
- A shallow straight line along the edge of a filled shape no longer leaves small holes in the face next to the slope.
- The face list shows the six main faces (Front, Back, Left, Right, Top, Bottom) first; hidden layers and inner faces follow below.
- Layers copied in the timeline and pasted into another document now become new layers there (children, settings and 3D objects included) instead of drawing over the current layer, also when pasting with the canvas focused.
- Split into frames by grid shows a preview: the cells it will cut are drawn on the picture with their frame numbers, and only the settings of the chosen way (cell size, cell count or auto) are shown.
- The split window guesses the cell size from the picture when it opens, and Auto detect fills it in again. It looks for a grid first: cell count when that splits the sheet cleanly, otherwise the same cells with just enough margin and spacing so no sprite is cut; only sheets with no grid get Auto (per blob). Check the preview, adjust, then split.
- Add as 3D layer (Pixel to 3D and the 3D model tab) opens the model in a new document tab with just that 3D layer and switches to it.
- Copy images only (Ctrl+Shift+C) on layers pastes one plain canvas-size layer per copied layer, showing it as it looks (3D objects and parts become ordinary pixels without their own layer box).
- Settings in the 3D model tab can be undone and redone (Ctrl+Z, Ctrl+Shift+Z or Ctrl+Y, and Edit > Undo while the tab is shown).
- Edit > Undo and Redo only act on the tab you are looking at: in Pixel to 3D, 3D model and Animation they undo that tab, and never the hidden drawing.
- The 3D model tab has the same buttons as Pixel to 3D: Save as 3D file…, Add as 3D layer and Add as pixels. Import is now Convert to 2D pixels (beta).
- The Effect Maker AI now translates an effect's name, description and setting names into every app language when it can.
- Buttons renamed: Export as pixels is now Add as pixels, Add as layer is now Add as 3D layer (also in the 3D model window), and Render in 3D is now Detailed 3D settings.
- Color only has an arrow with Also paint: This face only, Adjacent faces too (paint wraps around edges), Opposite face too, or Every face through here.
- New 3D original toggle next to Show face: the 3D preview shows the smooth 3D shape before it is turned into pixels.

## v1.14.163 (2026-12-04)

### More ways to tidy 3D to pixels
- Import 3D model has new options, all off by default: Dither and Steady next to Shading steps, Hue shift, Light convex edges, and Drop one-frame lines.
- Dither mixes neighboring shade bands in a 4×4 checker; Hue shift turns shadows toward purple and lit areas toward yellow, like pixel-art color ramps.
- Light convex edges brightens outward edges such as box corners.
- For animations, Steady keeps shade borders from flickering between frames and Drop one-frame lines removes inner line pixels that appear in a single frame only.

### Animation keys for images with their own frames
- An image with several frames gets an Animation group in the inspector: choose what plays from the current frame (All frames, a tag from the Chickxel document, One frame, or a Range), what happens at the end (Loop, Once, Ping-pong) and the speed.
- Changing it adds an orange animation key at the current frame. The animation restarts at that key and lasts until the next one.
- Expanding an object in the timeline shows an Animation row with orange bars naming what plays; frames with an animation key get an orange cell on the object row, so they stay visible next to other keys.
- Engine export and image export follow these keys.

### 3D object layers
- New 3D object layer (Frame/Layer menu or the timeline's New menu): pick a 3D model file in the 3D model window, or press Add as layer in Pixel to 3D. The model and its side files are stored inside the project.
- Selecting the layer switches the toolbar to 3D Move, 3D Rotate and 3D Scale. Drag anywhere on the canvas to change only the current frame; the tool settings show its position, rotation and scale as numbers.
- Each frame keeps its own transform with nothing filled in between, and the result is composited and exported as plain 2D pixels in layer order.
- Right-click the layer to Reopen 3D model (change the look, size or the model itself, which redraws every frame) or Convert to pixel layer to paint on it.

### Pixel to 3D: opposite faces keep their own share
- When both opposite faces are drawn and their shares split the block (half and half by default), editing one face no longer changes the other, so a hole dug from the top stays when you paint the bottom.
- The share window stays open while you change the number, has a close button, and closes when you click the same tag again.
- While it is open, the 3D preview labels each side with its name and cell count.

### Effects window: preview while dragging, Shift-drag to clip
- While you drag an effect row, or a box from the effect or preset tabs, into the list, the canvas, the before/after preview and the frame strip already show the result. Esc or dropping outside the list cancels.
- Hold Shift while dragging to drop the effect as a child of the row under the pointer: it lands right after that effect with Clip to effect above turned on.

### Other fixes and improvements
- The Animation tab is marked (beta) while it is still being tested.

## v1.14.162 (2026-12-03)

### Eight more UI languages
- Simplified Chinese, Traditional Chinese, Japanese, Spanish, Brazilian Portuguese, German, French and Russian now ship with the app. Pick one in Preferences > General > Display language and restart.
- On first launch Chickxel picks the language that matches your computer, including another region of the same language (for example Portuguese from Portugal opens in Brazilian Portuguese).
- These languages can still be edited cell by cell with a translation CSV, and a cell whose English text changes in an update shows English until it is translated again.

### The guide in the same eight languages
- The website guide and the in-app guide (F1) are translated into the same eight languages. The app opens the guide in your UI language, or the English guide when there is none.
- Menu and button names in the guide match the app's labels in that language.

### Pixel to 3D: fold side panels, canvas box in its own window
- Two buttons at the top of the Pixel to 3D toolbar collapse or expand the left panel and the palette panel, like the Files button on the Draw screen. The app remembers which ones you folded.
- The button at the right of the Canvas box title opens that box in its own small window. It always stays above the main window, hides while you look at another tab, and closing it puts the box back.

## v1.14.161 (2026-12-03)

### Big tools open as workspace tabs
- Workspace tabs (Draw, Pixel to 3D, 3D model, Pixelate, Effect maker) now sit at the left of the bar under the menu, and big tools open inside the main window instead of separate windows.
- Tools keep running while you look at another tab.
- Right-click an open tool's tab for Pop out (or Dock in main window when it is in its own window) and Reset tool; the close and pop-out buttons inside the tools are gone.
- A tool used in its own window shows a window icon on its tab, and clicking the tab brings that window to the front.
- The tool name and usage hint moved to the status bar at the bottom.

### Pixel to 3D uses the drawing screen layout
- Pixel to 3D now uses the same panel layout and toolbar as the drawing screen, and remembers panel sizes you drag.
- Canvas shortcuts match the drawing screen, including keys you changed.
- Primary and secondary colors, recent colors and palettes are shared live with the drawing screen.

### Render in 3D goes to the 3D model tab and matches the preview
- Render in 3D now switches to the 3D model tab instead of opening a separate window, and Pixel to 3D stays open in its tab.
- The 3D model screen starts with the preview's size, angle, light, brightness, outline and camera framing, so the result matches the Pixel to 3D preview exactly.

### Pixel to 3D starts blank; pick a Draw tab picture from previews
- Pixel to 3D no longer takes the current document's picture when it first opens; it starts with a blank canvas.
- The Import picture from the Draw tab button shows preview cards of the open pictures and replaces the front with the one you pick.

### Tutorials start from the workspace tabs
- Big-tool tutorials have you click that tool's tab in the top bar instead of the menu, and canvas tutorials first have you click the Draw tab.

### Export as pixels in Pixel to 3D
- Opens a single picture of exactly what the 3D preview shows in a new document tab, without going through the 3D model screen.
- Use Render in 3D for other angles or turntable frames.

### Effect lists open right away, even with many effects
- The effects dialog and effect list panel no longer draw every preview before opening; tiles show first and only visible tiles are drawn in the background.
- Tiles show a spinning loading icon while drawing, and drawn previews are kept on disk so they are not redrawn after restarting.

### Loading indicator for Open in Chickxel
- When you open an asset from the website, the store detail pane shows a loading icon and message while the list downloads.
- Another asset is no longer selected for a moment before the download finishes.

### Mark up chat image attachments
- Attachment previews in the chat input and sent messages offer Edit image to draw lines and add numbered comments.

### English for untranslated names, region number and date fixes
- In UI languages added by CSV, effect and asset names without a translation show in English instead of Korean.
- Number boxes accept '.' as the decimal point in regions that use ',' (Russian, French...), and month and weekday names follow the UI language.
- Translation CSVs remember the English source of each cell, so cells whose English text changed show English and are marked to translate on export.

## v1.14.160 (2026-12-02)

### Gemini (beta) in AI chat
- The Claude/Codex switch in the chat header is now a list: Claude, Codex and Gemini (beta).
- Gemini talks through the Gemini CLI on this computer and needs a paid Gemini API key, Vertex AI or Gemini Code Assist sign-in (personal Google accounts are blocked by the Gemini CLI).
- With a Gemini API key, the Gemini tab can also generate images (beta); without one it draws pixel by pixel.
- Gemini (beta) is also offered in the effect maker and Pixelate AI choices; the effect maker AI panel now picks the AI from a list.

### Sketch pad in AI chat
- A new Sketch pad button next to Attach canvas opens a blank white picture to draw on and comment, then sends it to the AI.
- Pick the aspect ratio (1:1 to 16:9, long side 1024 px); lines and comments stretch to fit when you change it.
- The Draw button in the sketch pad and image markup window has a color circle for the line color.

### Save Pixel to 3D models as 3D files
- A new Save as 3D file… button saves the model as a GLB (glTF 2.0) file you can open in Blender, Unity or Godot.
- One cell is one unit, cell colors become vertex colors, and painted 3D shapes get a PNG texture.

### 3D shape type as icon buttons
- In Pixel to 3D, the 3D shape type is picked with icon buttons (box, sphere, hemisphere, cylinder, cone, pyramid, torus) instead of a dropdown.

### Export for tinting per skin
- Layer atlases now bring the brightest spot of each layer and skin to white, so a bright skin no longer turns the other skins grey.
- The info box for this option shows an example: original colors, the exported white shading, and red and blue tints.

### Tool flyout shortcuts
- Shortcuts in the grouped tool list show as green key chips, like in tooltips.

### Erasing a 3D shape leaves no curved slivers
- In Pixel to 3D, erasing part of a round 3D shape (a cylinder seen along its axis, a sphere, and so on) now also removes the thin curved pieces along the edge of the erased area.
- These edge cells could not be erased because their centers lie just outside the shape.

## v1.14.159 (2026-12-01)

### Learn to make 3D from pixels
- A new featured tutorial shows how to give a pixel circle depth and move, paint, or erase a separate sphere from different sides.
- Practice without changing your current drawing, then render the result as pixel art in a new tab.
- The shape editing step includes a short animation showing which pencil to click and how to drag the sphere.
- A separate step highlights the Position and size controls when explaining the X, Y, and Z coordinates.
- The drawing step explains how to turn an outer edge into a smooth slope with pencil Shift-click or the line shape, with a short animation of the Shift-click.

### 3D shapes in Pixel to 3D (beta)
- The cube button at the bottom of the toolbar draws a sphere, box, hemisphere, cylinder, cone, pyramid or torus that fits the dragged box on the front canvas. Shift draws a square, right-click cancels.
- After one shape the tool switches back to Pencil; press the cube button again for more.
- The pencil next to Delete in the shape list edits a shape: set its center X, Y, Z and size, click a canvas cell to move the center there, or drag to move it.
- Shapes show in all six views and the unfolded net, even without a front drawing. With a shape picked, painting and erasing only touch that shape; Edit drawing changes only the canvas drawing.
- Pencil and fill paint the surface seen from the current side, and erasing cuts a hole along that axis that painting from either end fills again. Painted colors and holes are saved in the file.

### Pixel to 3D faces, net and opposite sides
- Exposed edge cells at different heights get their own colored group, and the picked face is outlined in the 3D preview.
- The Net toggle next to the canvas list unfolds the front, sides, top, bottom and back around each other.
- Erasing or filling a cell on one of two opposite drawn faces changes the matching cell on the other side too, and the share window outlines where the two sides split.
- Pixel tidy and outline moved under Omitted faces, and the front width × height has a lock-ratio chain.

## v1.14.158 (2026-12-01)

### Skin menu can show the skins as pictures
- The skin chip menu on the timeline has a new Show as previews check item above Skin settings. When it is on, the skins appear as picture cards (six per row, the current one outlined in blue) and a click applies one.
- The choice is remembered for next time.

### Skin settings cards wrap and fold
- In Skin settings, a layer's skin cards wrap onto new rows instead of scrolling sideways, and drag-to-reorder works across rows.
- Click a layer's name row to fold or unfold its cards; folded layers stay folded while the window refreshes.

### Skin cards show just what is drawn
- Skin cards in Skin settings and Choose skins are cropped to what the layer's skins actually draw, so small parts such as eyes or a shirt fill the card instead of sitting tiny on the whole canvas.

### Name boxes confirm with Enter
- In every window that asks for a name (skins, presets, palettes, folders and more), Enter in the text box confirms and the OK button is blue. With the suggestion list open, Enter only picks from the list.

### Other fixes and improvements
- Korean input in name boxes works from the first key: switching between Korean and English with the Han/Eng key no longer fails until you paste something.

## v1.14.157 (2026-11-30)

### Paint on an empty parent layer
- An empty parent layer (such as one that used to be a group) now takes paint tools: the pencil, eraser, fill, shapes and the rest draw on the parent itself instead of only arranging its children. Other tools still drag the children around until the parent has its own drawing.

### Pixel to 3D shows which cells are the same surface
- When one canvas mixes surfaces at different heights (the bottom of a hammer's head and the bottom of its handle), each surface gets its own colored outline on the canvas.
- Where on the front marks the matching edge cells in the same colors; stepped round outlines stay one surface.
- The front and back canvases outline cells of different thickness too, such as cells painted only on the back that stop short of the front.

### Straight slopes from lines in Pixel to 3D
- Painting with the line shape, or a Shift+click straight line with the pencil, keeps the line, shown as a thin line on the canvas and listed under the canvas (other shapes and the curve pen stay plain pixels). Click a row to reopen its two ends with curve pen handles: confirming erases the old cells and repaints the straight line in the same color. The trash button removes only the line.
- In 3D the line's cell staircase becomes the hexagon joining its two end cells, so a slanted line is a straight slope, and a line along a block's edge turns that edge into a slope. Erasing cells cuts the line there for good. Canvases without lines stay blocky.
- Omitted faces now default to Straight, and the canvas notes moved into an info badge next to the canvas name.

### Inner front and back faces in Pixel to 3D
- When the side, top or bottom canvases carve out the middle of the depth, the hidden faces that look forward or back get their own canvases (Front · inner 1, Back · inner 1, …) for color only. Unpainted cells keep the front color, and painted colors stay put when the carved shape changes.

## v1.14.156 (2026-11-29)

### Export for tinting
- A new export option turns frame sheets and layer atlases into white shading with the brightest spot made white, so picking a color in Unity's SpriteRenderer or Godot's Modulate paints the sprite in that color.
- Brightness follows how the eye sees it, frames share one brightness scale, and each atlas layer is scaled on its own. Transparency and the project's own pictures are unchanged.

### Pixel to 3D
- 3D > Pixel to 3D… turns a drawn front into a 3D block model: every face exposed to the left, right and top gets its own canvas, so an n-shaped arch gets two left and two right side canvases (outer and inner legs).
- Drawing a side or top canvas carves the depth and colors that face; empty canvases or rows follow another face drawn on the same row, so drawing one outer side is enough.
- Back and bottom canvases join the left, right and top ones; the back can also add blocks behind places the front leaves empty. When two opposite faces are both drawn (front and back, left and right, top and bottom), each shapes half of the space between them by default. A tag in the canvas list shows how many cells each covers, faces that split with each other share a tag color, and clicking a tag changes the count (for example 1 cell on the left and the rest from the right).
- Where nothing is drawn, round fronts become balls and other shapes are pushed straight back (or choose Straight or Round).
- You draw with the same canvas and color panel as the main editor, and the preview has the 3D model import window's rings, axis tips and sun handle for turning the model and moving the light.
- Render in 3D hands the model to the 3D model import window for angles, light, outlines and turntable frames in a new tab. Work can be saved as a `.chickxel-3d` file.

### A shorter, easier-to-search F1 guide
- Every page now starts with what the feature is for and when to use it, and the text is about a third shorter (Korean and English).
- Long pages are split (182 → 226 pages), and the big Screen layout chapter is now separate Timeline, Layer effects, Making script effects, Asset manager and Export and sharing chapters.
- Choosing help with F1 still opens the matching spot on the split pages. 28 outdated screenshots and the tool clips were retaken.

### Chicks walk smoothly in the village
- Village chicks move smoothly between world pixels and use four-direction walking sprites, with idle blinks when they stop.
- With reduced motion enabled, chicks stay still while you pan, zoom or select a resident.

### The village house has a working door
- Chicks pause to open the wooden door before entering or leaving, then close it after crossing the threshold.
- The door stays open when another chick is still passing through.

### Continuous river and lake banks in the village
- Shoreline tiles round inside and outside corners while keeping the existing river and lake layout.
- Where a river or lake bank ends beside open water, the dirt bank now curves inward toward its bottom instead of ending in a square block, in the built-in top-down village tileset too.
- Moving ripples stay on the water and fade as they flow into the lake.

### Edit village objects in Chickxel
- The village's props and animated sprites are available as a layered Chickxel project. Saving the project exports the PNG used by the website.
- Side-walking chicks use their original side profiles again.

### Free floors in a unified village tilemap
- Mark individual floors free to place and drag trees or furniture at pixel coordinates alongside 16px connected terrain; free-floor names appear in bold teal instead of a suffix.
- A separate local village draft combines terrain and objects in one editable tilemap, adds connected plot and fence brushes, and excludes the old painted shadow layer. The website remains unchanged.
- Auto tile brushes on free floors place independent representative tiles; dragging spaces them by the tile width without recomputing neighboring tiles.
- Floors containing auto tiles can now switch to free placement: existing shapes become fixed independent tiles at their equivalent pixel positions. Undo restores the connected auto tiles.
- Switching a populated free floor back to the grid snaps each object to its nearest cell; overlapping tile footprints keep the closest object, and tiles from that floor's auto tile sets connect to their neighbors again. Undo restores every original placement.
- Files with free floors are saved in a new format version, so older Chickxel versions refuse them instead of misplacing every object. Tilesets that store a per-floor draw order do the same.
- Auto tile sets can draw on a corner grid: each picture sits between cells and is chosen from the four cells around that corner, so terrain edges stay straight while corners round off smoothly. Higher-ranked terrain covers lower terrain, and a target group such as water gets its own banks and foam. Tilesets that use corner sets are saved in a new format version.
- A corner grid set can hold several pictures for the same corner shape; each corner position picks one with a fixed hash (the same every time it is drawn), so wide grass or water no longer repeats the same picture every 16 pixels.
- A corner grid set can name a peer group (stone path's peer is the dirt path): where the two meet they join straight at the cell edge with no border or rounded corner between them, so the two paths read as one road.
- Movement test draws and collides with objects on free floors at their real positions, and Delete clears free-floor objects inside a cell selection.

### The AI can read and edit tilemaps
- Both the in-app AI chat and the external AI connection get a new Tilemaps tool group: read a tilemap layer (floors, auto tile sets, placed cells), place or erase tiles, paint terrain with auto tiles, and clear areas.
- The AI can also switch floors between free and grid placement, hide or lock them, add tilemap layers and delete layers.
- It can cut a canvas region into a new tileset tile, change a tile's name, floor, draw group, picture or picture offset, and delete tiles along with their placed copies. The AI is told that tile pictures are never clipped to cells, and a replaced picture keeps the old one's center and bottom line.
- It can open a registered tile's picture (image or pixel text) and edit it in place, in coordinates where (0,0) is the anchor cell's top-left; drawing outside the picture grows it, so the part of a tree above its cell can be edited too.
- Every change is one undo step, locked layers and floors are never changed, and the group can be turned off in the AI tool settings.

### Smaller changes
- Picking a tile or an autotile set (also with the eyedropper) no longer changes the tool: the eraser, eyedropper, selection, rectangle and fill stay (the eraser then erases on the picked tile's floor). Only a brush switches between the tile brush and the autotile brush to match what you picked.
- The tile eraser now removes the tile highlighted under the pointer; clicking corner-grid terrain (drawn half a cell off) or a tall picture used to erase a different cell or nothing.
- The tile eraser and right-click with the tile or autotile brush only erase on the floor of the tile (or autotile set) you picked, so erasing with ground picked leaves trees and objects alone. Right-clicking with the eraser erases the top tile under the pointer on any floor, and "Erase on all floors" in the tool options always does. Drag-erasing that starts on a free-floor object keeps erasing past the first one.
- F2 in the file browser renames the selected file again instead of starting a layer rename, with only the name before the extension selected.
- On a tilemap, holding Alt switches to the eyedropper cursor right away without moving the mouse, and releasing Alt after an Alt+click pick no longer opens the menu bar.
- The tile image tab's canvas is now the tile image itself, with the canvas pivot starting at the image center. Saving places the tile so the pivot sits on the cell center (for big tiles, the center of the whole footprint), so saving as is centers the image on the cell; move the pivot to choose another point. Half pixels (odd sizes) snap right and down. A blue outline on the canvas shows the cell the tile covers on the map and follows the pivot while you drag it. Saving after moving the pivot also moves the tab's picture by the same amount, puts its pivot back in the center and reports the distance (one undo step).
- The coffee support buttons in the About window and the Help window are now a yellow "Visit Chickxel Village" button; supporting now happens in Chickxel Village on the website. The separate village button at the bottom of the About window merged into it.
- The timeline's thumbnail toggle is now a Picture | Dots switch.
- The AI now numbers frames from 1 like the timeline when it talks about them.

## v1.14.155 (2026-11-27)

### Game engine projects and favorites on the start screen
- The project table now gathers recent projects from Unity Hub, the Godot project manager, the Unreal editor and Aseprite, favorites first.
- Double-clicking opens the folder where art usually goes (Unity Assets, Unreal Content, a Sprites/Art folder inside when there is one).
- Click the star next to a recent folder or file to pin it to a new Favorites list at the top left; paths that no longer exist are dropped with a notice.

### Script effects just run
- The script trust prompt and every "allow to run" step are gone; script effects always run in the same sandbox (no files, network or .NET, time and memory limits per call).
- Projects remember which store package each downloaded script effect came from, so someone who opens the file without it gets "Get from store" on the timeline effect row.

### Supporters and the chick village
- About Chickxel has a Support group: thanks, the coffee button, the names of people who bought a coffee (refreshed at most every 30 minutes) and a button to the chick supporters village on the website.
- After a while of use, saving once asks whether you would like to star Chickxel on GitHub (it uses the GitHub CLI when signed in).

### Outside-canvas view for every layer
- Outside: Opaque / Translucent now shows what lies outside the canvas on every visible layer (normal and tilemap), whichever layer or tool is selected.
- Layer and group opacity apply, and translucency is applied once to the combined picture.

### Smaller changes
- Picking a tile, an autotile set or a tile with the eyedropper keeps your last painting tool (brush, rectangle or fill) instead of switching to the brush.
- Pixelate: try and second limits of 0 show as ∞, and the built-in presets' first time limit is now unlimited.

## v1.14.154 (2026-11-26)

### Tutorials you can follow on screen
- A Chickxel Tutorials window opens at start: four main cards (image to pixel art, 3D to pixel art, effects, AI drawing with MCP) and seven smaller ones (Effect Maker, working the canvas, layers and frames, layer groups and skins, tilemaps, export, levels).
- Following a tutorial dims everything except the spot to use, with a bubble that explains it, shows short clips and has Back / Next. Steps you must do move on by themselves as soon as you do them.
- Reopen it any time from Help > Tutorials… or the graduation-cap button in the menu bar; finished tutorials show Done, and "Don't show again" stops the start-up window.
- Finishing the level tutorial gives the Sprout Pixeler title and the Sprout frame.

### Layers nest inside layers
- Groups and parts are gone: any layer can be a child of another, many levels deep. Shift-drop a layer name onto another row to nest it, drag left to take it out.
- Children draw above their parent; hiding, locking, opacity and moving the parent apply to its children.
- Effects can target "this layer only" or "with its children". Old files open with groups turned into empty parent layers; files saved now (format 7) need this version.

### Skins on every layer, skin presets
- Any layer can have skins (empty, copy of the current art, or including its children). With two or more, a skin chip on the name row switches them.
- Skin presets save a combination of skins across layers and switch it from the box above the preview; presets only touch their own layers, so they can be stacked.
- Export writes a layer atlas, one Sprite Library per preset plus a default one, and Unity prefabs that keep the layer tree.

### Frame duration window
- Set frame length by ms, FPS, seconds, game frames at 60 fps, speed factor or total length; speed and total length keep the differences between frames.
- A Result box shows each frame's length, fps and 60 fps frame count, and the total length before and after.

### AI image generation hands you the original
- Generated images are no longer converted automatically: the chat shows the original with a Convert button that opens the pixelate window with it (animations split into frames).
- The conversion options (result size, background removal, auto-optimize, insert target) left the drawing settings; you pick them in the pixelate window.
- Click an image in the chat (or Edit image under a result) to draw on it or pin numbered comments, then send it back with your request.

### AI notifications inside Chickxel
- When the AI finishes or asks something, a Chickxel notification appears at the bottom right for six seconds with a sound; clicking it brings the AI chat forward.
- Preferences > AI status has a Notifications group: on/off, the sound (with preview), and whether to notify while you are looking at the chat.
- Queued messages can be reordered by dragging, edited, deleted, or sent right away.

### Smaller changes
- Dragging an effect from the effect list over timeline cells previews it on the canvas and preview before you drop it.
- Pixelate: the preset row is down to list, save, preset settings and run; rename, copy and delete moved into the optimize settings window.
- While you drag a layer with Ctrl or the Move tool, the pivot follows along in real time (right-drag still leaves it in place).
- You can select and copy text in the user guide window; its support button became Send a coffee; the account window's profile card is centered.

## v1.14.153 (2026-11-25)

### Effect Maker saves automatically
- Every edit is saved on its own a moment after you stop typing; while the source has errors it waits until they are fixed, so the last working version stays saved.
- Switching to another effect or closing the window saves first, and only asks when the source can't be saved because of errors.
- The Save button is now a red Undo button that steps back through source edits (the same history as Ctrl+Z, up to 300 steps). Ctrl+S still saves right away.
- Opening the Effect Maker from the AI menu now starts on a new script, ready to write.

### Update effects from the effects window
- The bottom of the Effects tab has the same Get more and Effect Maker buttons as the effect list panel, in place of Open Store.
- Check all effects for updates downloads the online list (with a progress bar and cancel), counts new versions of effects and effect presets you got from the Store, and Update all installs them one by one.
- When the selected script effect in the list comes from a Store effect that has a newer version, an Update button appears next to Delete; it switches the effect to the new version and keeps the setting values the new version still has, plus the range, easing and repeat.

### Publish window edits your language's name
- When your app language differs from the package's base language, the Name and Short description fields edit the translation for your language; empty fields show the base text dimmed.
- The base-language name and description move to the top of the Languages window, and the other-languages line lists the base language first, like "한국어 (base)".

### AI writes effects for the fast path
- The effect-writing rules now explain how the fast path works (variables hold only numbers and booleans) and which patterns to use, such as typed arrays instead of array literals and choice settings compared with strings directly.
- The Effect Maker AI keeps rewriting until the effect runs on the fast path, and stays on the slower interpreter only when the effect truly needs it.

## v1.14.152 (2026-11-24)

### Pixel-art level badge
- The `Lv N` badge next to account names is now drawn as pixel art, with a pixel font and a pixel frame.
- Without a badge reward it shows your level tier's colors and stays still: gray, bronze, silver, gold, teal–violet at 30 and a rainbow band at 50.
- Moving effects (shine, sparkles, flowing colors, glow, embers) come with badge rewards.

### Level rewards: one reward every level from 2 to 100
- Each level from 2 to 100 unlocks one reward: a title, a level badge skin, a pixel frame around your profile picture, an effect around it, a profile card, or a nickname effect (colors plus wave, glitch, teleport, hallucination, fire and more).
- Frames come as sets: one frame has a small look for small pictures and a matching large look for your profile header.
- Every slot is on Auto by default and wears the best reward you have unlocked; you can pick another one or none on chickxel.com.
- When you level up, the level badge on the account button sparkles and Manage account shows how many rewards are new; the account window shows your profile card, what you just unlocked and the next reward, and Change opens the rewards page.
- Leveling up is faster: each level needs 1 more XP than the last (10, 11, 12 …) instead of 2 more, and gallery art and asset packages no longer have a daily XP limit (liking others still counts up to 3 a day).

### Faster startup
- The window appears sooner: installed assets are read in the background while the window is being built, instead of before it.
- The last session's tabs, the file browser folder and the Unity Hub list now load right after the first frame, so many open tabs no longer delay the window.
- Release builds are precompiled (ReadyToRun), which cuts about a third of a second from startup.

## v1.14.151 (2026-11-23)

### 3D model colors can be made see-through
- When you change a model color and pick a color with transparency (alpha), that part is drawn translucent like glass and what is behind it shows through.
- Parts you recolor without transparency stay opaque.

## v1.14.150 (2026-11-23)

### 3D model colors are replaced, not tinted
- Changing a model color in the Import 3D model window now replaces it with exactly the color you pick; before, the new color was mixed into the material color, so yellow changed to blue stayed yellowish.
- Colors brighter than the original material and hues the material has none of now work too.

## v1.14.149 (2026-11-23)

### 3D import: see and change the model's colors
- Under the original pane, **Model colors** lists the material colors the model uses (without light and shade, most used first).
- Click a swatch to show only where that color is used: everything else dims and the spot gets a blue outline; click again to turn it off.
- Right-click a swatch to change that color (live while you pick), put it back, or reset all colors; changed colors are used for the preview and the import, and the model file stays the same.

### 3D light: move the sun anywhere inside the yellow circle
- The sun handle is no longer stuck on the yellow circle: drag it anywhere inside, and the light shines from the model's center toward that point.
- The center points the light straight from the front (or straight from behind on the back half); the Front/Back slider still sets the circle.

## v1.14.148 (2026-11-23)

### 3D outline: color changes and object edges
- **Color changes** draws a line where neighboring pixels have different material colors (ignoring light and shade), on the darker side; the threshold runs from 1 to 100.
- **Object edges** draws a line where different objects overlap or touch, on the object behind: either each object (node) in the model file or each connected piece of geometry.

### Settings grouped into boxes
- The Import 3D model window groups its settings into boxes: Output under the preview, and Camera, Lighting, Pixel cleanup and Outline on the right; click a box title to fold it.
- Preferences groups each tab into boxes, the General tab in two columns, and the Shortcuts tab lists one box per command category.

### About window
- The Buy the developer a coffee button now stands out in coffee yellow.

## v1.14.147 (2026-11-23)

### 3D: glass and see-through materials
- Glass materials (glTF `KHR_materials_transmission` with `KHR_materials_ior`) now render like in 3D programs: light passing through is tinted by the base color, glancing angles reflect more of the sky, and smooth glass gets a highlight toward the light.
- Semi-transparent materials (glTF `BLEND`, OBJ and FBX opacity below 1) now let what is behind them show through instead of being cut at 50 % alpha.
- Overlapping glass and liquid inside glass blend in the correct order for every pixel, up to 16 layers, so tanks, bottles and windows show no streaks.
- Over a transparent background, glass gives partly transparent pixels; Remove semi-transparency still makes them fully opaque or fully clear.

## v1.14.146 (2026-11-23)

### 3D light: the sun moves on the yellow circle
- The Front/Back slider sets how far forward or back the light sits on the sphere; the sun then moves only around the yellow circle, the slice of the sphere parallel to the screen at that depth.
- Moving the slider grows or shrinks the yellow circle as the light goes front or back (solid in front, dashed behind).

## v1.14.145 (2026-11-23)

### 3D preview: light on a sphere around the model
- The sun handle now sits on a large light circle around the model (half of the sphere the light moves on) instead of a small circle in the corner; drag it to set where the light comes from on screen.
- A vertical **Front/Back** slider on the left of the original pane moves the light from the front (top) to straight behind (bottom) on that sphere, keeping its screen direction, so together they reach every direction.

## v1.14.144 (2026-11-23)

### 3D preview: wheel zooms the view, free rotation
- The mouse wheel in the Import 3D model preview now zooms the view around the cursor like the canvas (both panes together, up to 16×) instead of changing the output zoom; right- or middle-drag moves the view while zoomed.
- **Free rotation** next to the turntable frame count turns the preview slider into a 0–359° rotation in 1° steps, with the angle shown beside it; the imported frames stay the same.

### Size chain on by default
- The ratio chain of every size input starts turned on.
- Pixelate still follows its saved setting.

## v1.14.143 (2026-11-23)

### 3D import shows the colors used
- Under the pixel result in the Import 3D model window you now see how many colors the current frame uses and a swatch for each, most used first.
- Point at a swatch to see its hex code.

## v1.14.142 (2026-11-23)

### One size input everywhere, with a ratio chain
- Every width × height input (new project and first part, new part, resize, split into frames, grid, merge, group layout area, tileset cell and footprint, transform box, canvas size, Pixelate output size, 3D model size) now looks the same: width × height, unit, and a chain button.
- Turn on the chain to lock the ratio: changing one side changes the other in proportion.
- In canvas size mode the image size chain replaces the Keep image ratio checkbox and still keeps the original image ratio; in Pixelate the chain keeps the result's ratio in both size rows.

### 3D preview rotates in real time
- Dragging the model in the Import 3D model window now redraws continuously instead of waiting until you stop moving.
- While you drag, the smooth original is drawn lighter and is redrawn at full quality when you let go.

### New default 3D preset
- **8-direction turntable 64 px (default)** is added at the end of the built-in presets: 64 px orthographic, 30° from above, no edge smoothing, 12 colors, outer and overlap outlines, 8 turntable frames.
- The Import 3D model window now starts with these settings.

## v1.14.141 (2026-11-23)

### 3D menu
- A new **3D** menu next to AI gathers 3D features; 3D effects will be added there.
- **Open 3D model…** moved there from the File menu.

### Help
- The app help describes the new **Light front/back** slider in the Import 3D model window.
- The shortcut list shows Open 3D model under 3D.

## v1.14.140 (2026-11-23)

### Effect list in the tool bar: drag effects onto timeline cels
- The new **Effects** button under the file browser button in the tool bar opens a list of every effect and preset (the same ones as the effects dialog) in the left column where the file browser sits. With the file browser also open, the column splits into files on top and effects below, and opening or closing either one slides the split smoothly; press the button again to close it.
- Drag an effect onto a timeline cel to add it to that layer for that frame with default settings, without opening the effects dialog (inside a selected block of cels it takes that frame range). Double-click adds it to the current cel.
- Drag the right edge of an effect box in the effect row past the last frame to add that many frames linked to the last frame and stretch the effect over them, in one undo step.
- At the bottom of the list, **Get more** (blue) opens the website store in your browser and **Effect Maker** (green) next to it opens the Effect Maker.

### Effect list: search and favorites
- A search box at the top of the list filters effects and presets as you type, by name, description or author.
- Right-click an effect or preset and choose **Add to favorites** to pin it under **Favorites** at the top of its tab, marked with a star; favorites are remembered across restarts.

### Effect previews use the chick
- Effect thumbnails in the effects dialog and the effect list now show the effect on its preview chick (the same chick as the store preview) instead of the current drawing.
- Rendered thumbnails are reused while the app is open, so reopening the effects dialog or changing the drawing no longer re-renders them and stutters less.

### Open a 3D model from its own menu item, by drag and drop
- **File > Open 3D model…** opens the Import 3D model window without a model. Drop a glTF, GLB, OBJ or FBX file onto the window or press **Open model…** to load it; **Import** turns on once a model is loaded.
- While the window is open, dropping or picking another model swaps it and keeps the current settings.

### 3D preview: rings turn with the model, drag follows the mouse, light front/back slider
- The X and Y rotation rings in the Import 3D model preview are drawn as circles around the model, so they turn with it (the near half bright, the far half faint).
- Dragging the model sideways now turns it the way the mouse moves (it used to turn the opposite way).
- The new **Light front/back** slider moves the light from the front (0°) through the side (90°) to straight behind (180°), keeping the sun handle's direction; it replaces the Light behind checkbox and double-clicking the sun.

### Setting boxes with the title on the border
- Every titled settings box (tool settings, effect settings and script setting groups, Effect Maker, export windows) now draws its title on the top border line, which breaks around the title, info box, fold arrow and header buttons.
- Folding works as before.

### Shared highlight sparkle
- The glow and twinkling stars of the gallery button after a manual save are now one shared highlight that other buttons can reuse.
- The gallery button looks and behaves the same as before.

### Script effects: font and position settings, setting groups
- New setting type `font`: the effects window shows the same font list as the Text effect, with Add Font, Open Font Folder and the missing-font warning.
- New setting type `position`: an anchor list (custom, canvas center, pivot, image center) plus an X/Y point for custom; `ctx.position(key)` gives image coordinates.
- Consecutive settings with the same group title are framed in one titled box; group titles can be translated.
- Recipes and the Effect Maker AI now accept text settings (they were always rejected before).

### Tool bar tips
- The Move tooltip says it works like Ctrl+drag in another tool.
- The Dodge/burn tooltip says left-click lightens and right-click darkens.

### User guide
- New screenshots for the curve pen, eraser target layers, line cleanup, the edit menu, preview collapse, Effect Maker revert and past chats, and pixelate row fit.
- The script guide and Effect Maker AI now say to draw outside the source only with declared padding.

## v1.14.139 (2026-11-22)

### Pick effect colors by gradient position (ctx.gradientAt)
- Script effects gain `ctx.gradientAt("slot", t, x, y)`, which picks a gradient's color by a value t (0-1) such as a particle's age, heat or progress instead of a pixel position.
- It ignores the gradient's shape and angle and follows only its stops, interpolation, color space and reverse; without a gradient it is the solid color. It runs on the fast path.

### Gradient defaults (declared gradients)
- Declaring `gradients: { key: { stops: [...], ... } }` makes a color setting start as a gradient when the effect is added (also color list items `"key[0]"` and color pair sides `"key[0].to"`).
- The Effect Maker's **Set as default** also writes the gradients chosen in the preview into the source, and **Reset** goes back to the declared gradients.

### AI can edit gradients
- The Effect Maker AI can change the preview setting values and gradients (color and opacity stops, interpolation, shape and more) with a new tool.
- The AI is told the full gradient format of layer effects, so it can also change them with `set_effect`; a color slot a script effect doesn't declare is reported as an error.

### Effect Maker: revert to original, pulsing Save
- The My effects list's right-click menu gains **Revert to original**. It shows only for effects received from or published to the store that differ from the store's latest version, and overwrites the effect with that latest source.
- The Save button always has the normal button color and slowly pulses while there are unsaved changes.

### Effect Maker AI conversations are saved
- The Effect Maker AI panel saves its conversations like the AI chat (kept separately from the AI chat) and continues the last one when reopened.
- The **New chat** screen lists past conversations to reopen, star or delete.

### App trash from the File menu
- File > **Show app trash…** opens the same trash window as the file browser.

### User guide
- The user guide and F1 help now cover recent features such as the curve pen and line cleanup window, eraser target layers, collapsing the preview panel and pixelate's per-row cell fitting.

## v1.14.138 (2026-11-22)

### Curve pen pixel perfect toggle
- Curve pen options gain **Pixel perfect** (on by default). Turning it off paints every pixel the path passes through instead of removing L-shaped doubled pixels.
- The choice is remembered across restarts.

### Tool descriptions in tool group lists
- Hovering a tool in an expanded tool group on the toolbar shows a tooltip explaining how to use it.

## v1.14.137 (2026-11-22)

### Pixelate: the Clean up button glows when edits are waiting
- After you change values on the left without running Clean up or optimizing, the green Clean up button slowly brightens and dims until you do.
- It stops when a run starts or when a candidate or preset is loaded again.
- The experimental source-outline brush (brush, size and reset under the source) is hidden.
- Fixed CI failing because the homepage's style.css cache value differed between Windows and CI (line endings are normalized before hashing).

## v1.14.136 (2026-11-22)

### Apply eraser strokes to layers
- Eraser options now include an Apply to layers range: current layer by default, above/below by count, up to either end, all layers, or layers selected in the timeline.
- The eraser stroke also affects matching cels in the selected frame range; locked layers, groups and tilemaps are skipped, and one undo reverts the whole stroke.

### Collapse the preview pane
- A button in the preview header collapses the image and playback controls, giving their space to Tool options.
- Expanding restores the previous height; the collapsed state and expanded height persist across restarts without stopping playback.

### Pixelate: fit cells by row within 30%
- Fit cells by row in Quick settings starts with a uniform grid and follows source color edges separately for each row and column, with cell size and boundary shifts limited to 30% of the base cell.
- With this on, optimization keeps the grid while trying colors, cleanup, and other steps; presets save the choice. Turning it off removes per-row correction.
- The Remove background button under the source is gone; turn background removal on or off with **Remove background** in Quick settings or in 1. Background.

### Clean straight lines and curves for vector-redrawn outlines
- Pixelate's Cleanup adds Clean lines and curves (on by default) and Corner angle (40° by default) for Redraw as vector.
- Vector-redrawn outlines split at corners and fit straight segments or circular arcs for even pixel steps; a Line cleanness score lets auto optimize prefer tidy results.
- Fit outline to 1 px fills a second dark outline layer with the neighboring inner color rather than alternating between one and two pixels wide.

### Pixelate: outline found on the source and editable with a brush
- The outline is found once on the background-removed source: only dark bands about as thick as the source outline count, so wide black areas (clothes, hair) touching a transparent gap are not outline. The darkness threshold is measured from the source's outer edge.
- With Source outline (Cleanup, on by default), Fit outline to 1 px peels only cells that are outline on the source. Black shorts next to the gap between the legs no longer turn skin-colored. The 1-px outline score uses the same rule.
- The brush button under the source shows the source outline as a pink overlay: left-drag adds, right-drag removes, Shift+drag returns to automatic. A brush size field and a reset button sit beside it; edits apply when you run Clean up.

### Import 3D model: original view, rotation rings, light handle and roll
- The import preview shows the smooth Original alongside the Pixel result, sharing camera and lighting; dragging either view rotates and the wheel zooms.
- An X/Y/Z axis gizmo shows orientation and offers axis views, with X/Y/Z rotation rings around the model while rotating.
- Drag the outer ring to roll (also a Roll setting), and drag the sun handle to adjust light direction; double-click to flip front and back.

### Line cleanup window and curve pen
- The new **Line cleanup…** window finds the current layer's outlines and inner lines (light-colored lines such as ribbons, collars and folds too, picked with an eyedropper), redraws them as clean 1-px straight lines and arcs, and fills the old line pixels with the colors beside them.
- Found lines are overlaid as vector paths; click one to leave it out. The current and cleaned images are shown side by side.
- With line color set to **Darken inner color**, each line takes a darker shade of the area it borders (selective outlining) for a high-quality pixel-art look.
- The new **Curve pen** tool (Shift+L) draws Bézier paths like Photoshop's pen: click for a corner point, drag for a smooth point with handles (or use **Freehand** to fit a rough stroke), and moving a point moves only it and its handles. Enter paints the path as a clean 1-px line. Line cleanup is in the Edit menu.
- Fixed the Shape tool's bendable curve painting nothing on a cel that had never been drawn on.

### Export window error from the folder path
- Fixed the export window's folder field throwing "length must be greater than zero" at some widths when shortening a path that mixes Korean and Latin letters (such as `Desktop\#GPT#DOT#열로`).
- The folder field now draws the path itself, cutting the start with an ellipsis so the end stays visible.

### Text boxes for effects: text settings and ctx.text
- Script effects can declare a text setting (`type: "text"`, `default`, optional `max` of 1–1000 characters), shown as a multiline field and read from `s.key`.
- `ctx.text(text, { font, size, color, bold, italic, smooth, align, letterSpacing, lineSpacing, width })` draws text into an image that scripts can place with `img.blendOver`.
- Effect recipes can expose the Text effect's text and script text settings as editable text parameters, but not font names or layer pickers.

### Upload multiple PNGs and GIFs in one gallery post
- Add up to 10 pictures to an ordered upload list, choose each PNG frame or GIF range, reorder rows, and preview them in sequence.
- Identical PNG frames or GIF frame sequences are warned about and uploaded only once; the first remaining picture is the cover.
- Gallery cards advance after two seconds for a PNG or one playthrough for a GIF; the lightbox offers thumbnails, navigation, and per-picture downloads when allowed.

### Remove exported pictures from the export list
- The red trash button removes an export setting and asks whether to delete its already-created output files.
- Confirming moves those files to the app trash; cancelling the deletion keeps them, including when a later project save cleans up obsolete outputs.

## v1.14.135 (2026-11-21)

### Open 3D models as pixel art
- File > Open, dropping on the window, the file browser and the Pixelate source now accept 3D models: glTF 2.0 (.glb, .gltf) and Wavefront OBJ (.obj with .mtl and textures).
- The new Import 3D model window shows a live preview at the output size (drag to rotate, wheel to zoom) and sets the size, view angle, orthographic or perspective view, light direction and strength, shading steps for cel-style banding, edge smoothing and textures.
- Frames: a single image, a full turntable split into any number of directions (8 for an 8-direction sprite), or one of the model's animations (skeletal and node animation) at a chosen frame rate; every frame shares one framing so nothing jitters.
- The result opens as a new document or goes straight into Pixelate. The file browser draws model thumbnails and File details lists triangle, material and animation counts.
- Draco or meshopt compressed glTF files are not supported and say so; morph targets are drawn in their base shape.

### 3D import outlines, pixel cleanup and presets
- Outlines in the Import 3D model window: outer silhouette only (on the empty pixels outside or on the model's edge pixels), overlap lines where a nearer part meets what is behind it, and crease lines where the surface bends more than a chosen angle.
- Line width 1 to 3 px, in a single color or darkened from the model color underneath (sel-out).
- Pixel cleanup: remove semi-transparent edge pixels, and reduce to a color count with one palette shared by every frame.
- Presets: seven built-in setups (top-down 8 directions, straight overhead 8 directions, 2:1 isometric 4 directions, side view, item icon 32 px, character animation 64 px, large and smooth for Pixelate), and your own saved presets.

### FBX models and Mixamo animations
- FBX files (binary 7.x, the format Mixamo downloads) open as 3D models with their textures, skeleton, skinning and animation.
- Import… next to Animation attaches the animations of other FBX or glTF files to the model's bones by name, several files at once; Mixamo prefixes such as "mixamorig:" are ignored.
- Rotations are copied as they are, and hip movement is scaled to the character's height, so animations downloaded for another Mixamo character fit too.
- ASCII FBX and FBX 6 or older are not supported and say so.

### Optimize long animations from a few sampled frames
- New "Frames to sample" in Quick settings and 0. Optimize criteria (saved with presets, default 5; 0 = all frames as before).
- With a count set, sources with more frames than that are optimized on that many frames picked evenly, first and last included, and the best settings are then applied once to every frame.
- The result line shows how many frames were searched and the score with all frames; cancelling still applies the best so far to every frame.
- The frames that will be sampled get a yellow border in the source view instead of the usual blue.
- While you watch a running tile, the large preview applies each new best to every frame, so it always shows the whole animation.

### Guide updated
- New chapter on importing 3D models: opening, the import window, view and light, pixel cleanup and outlines, frames, and attaching Mixamo animations.
- Pixelate pages describe Frames to sample and the yellow sampled-frame borders, and their screenshots were retaken.

## v1.14.134 (2026-11-20)

### Pixelate results keep only the set padding
- The result canvas is never larger than the sprite plus its padding, so a result has at most the Padding (px) value of empty space around it (1 px by default).
- A fixed size is now an upper limit: when the source is too small to fill it (cells cannot be smaller than 1 source pixel) or Keep aspect leaves one side short, the canvas shrinks instead of filling with empty space.
- Keep original positions keeps how frames are placed relative to each other, but no longer keeps the empty space around each cell.

### Runs with edited values add numbered tiles
- Clean up with unsaved edits now adds a new tile at the front every time, named "Name_1", "Name_2" and so on, instead of replacing one "Name (modified)" tile.
- The same goes for an unsaved new preset and for Current settings; running a saved preset unchanged still replaces its own tile.
- A new Reset presets button at the bottom of the window resets the candidate row to how it was when the window opened. The source image stays, while candidate tiles, optimize history, removed colors and pinned colors are cleared.

### Cancelling optimization stops quickly
- Cancelling auto-optimize on many-frame sources (such as a 120-frame animation) now stops within about a second instead of waiting 6 to 12 seconds for the running trials to finish.
- Each cleanup step (grid fitting, palette, cleanup, scoring) now checks for cancel after every frame.

### Pixelate settings hide what the chosen mode does not use
- Boxes that do not apply to the mode picked in a drop-down are now hidden, with their label and row, instead of shown greyed out.
- Sub-options switched by a checkbox (Auto next to Colors, the boxes under Keep distinct hues, the value next to One outline color) stay visible and are only disabled.
- Options disabled by a setting in another step (cell-size source when Outline fit shrinks) and the Quick settings boxes are still disabled, not hidden.

## v1.14.133 (2026-11-18)

### Tooltips appear next to their control
- Tooltips now attach to the edge of the control they describe instead of following the mouse, so the same control always shows its tooltip in the same place.
- Controls stacked in a column (the tool bar, settings rows) show tooltips beside them; controls in a row (button bars) show them below or above, so moving along the row or column does not hide the next item.
- The side is chosen toward the middle of the window: controls in the right half open to the left, controls in the lower half open upward.
- Grids where each cell has its own tooltip (swatches, tiles, the timeline, the script editor) and very large areas still show tooltips at the mouse.

## v1.14.132 (2026-11-16)

### Water and lava slopes in the sandbox tileset
- Water or lava that rises one cell at a time now forms one straight 45° slope instead of steps with a vertical wall on each step.
- A single cell sticking up comes to a pointed peak, and valleys between slopes meet cleanly; jumps of two or more cells keep a vertical edge.
- The light band under the surface now continues across cell corners at the foot of a slope instead of thinning to a 1-pixel line.
- An open surface next to water sitting under a block rises to meet the bottom of the block instead of leaving a step.
- Add the built-in Sandbox tileset again to get the new tiles; tilesets already in a project keep the old ones.

## v1.14.131 (2026-11-16)

### Export list
- The export window (Ctrl+E) has an **Export list** on the far left. The same format can appear in several rows with different names or folders (for example two PNG sheets at different zoom in different folders).
- **Add** copies the selected row under a different name; change its format in the Format box as before. **Name** and **Folder** under the Format box set the files the row makes.
- Check the box at the start of a row to make it again every time you save. Each row's settings and target are saved with the project, so it exports the same way next time.
- The blue **Export** writes only the selected row. GIF, animated PNG and PNG per frame go straight to the row's folder without a save dialog.
- **Details…** on a project in the file list shows each row with its on-save checkbox, output files (size, show in folder, trash) and **Settings…**. For a closed project, changing a checkbox saves that file right away.

### Export for other game engines
- The "Export for Unity (.meta)" checkbox in the export window's Format box is now a **Game engine** choice: None (default, images only), Unity, Godot 4 or JSON. The chosen engine's options appear right below it.
- **Godot 4** writes a SpriteFrames resource (.tres) from the frame sheet. Each tag becomes an animation with the same frame durations and looping, and trimmed cells keep their original size. Inside a Godot project it uses res:// paths, and it can also write an AnimatedSprite2D scene (.tscn).
- **JSON** writes an Aseprite-format .json (cell positions, frame durations, tags) for each frame sheet file, ready for Phaser, PixiJS and others.
- Existing projects export as before. Projects with .meta turned on, inside a Unity project, with existing .meta files, or using Sprite Library, prefabs or animations open with Unity selected.

### Export window touches
- **List presets** above the export list save the whole list under a name and load it in other projects. The project-name part of file names becomes the name of the project you load it into.
- A note under the list says saving exports the checked rows automatically, and the long note above the preview is gone.
- Clicking any info box (i) shows its explanation right away instead of waiting for the hover, and clicking again closes it. The info icons in the AI chat drawing settings now use the same info box.

### Background removal in Pixelate
- **Quick settings** in **Pixelate AI image** has a **Remove background** checkbox, the same setting as the remove-background button under the source.
- The automatic background color groups similar border colors and picks the largest group, so a noisy background is still one color.
- Dots left just outside the outline by video or GIF compression, slightly off the background color, are removed too.

### Movement test on tilemaps with terrain
- The **Map** picker in the Movement test (F5) now works in both Top-down and Platformer and lists the tilemap layers of every open tab. Under it, check the **Terrain floors** (several allowed, hidden floors too) whose tiles become solid walls and ground. They start picked by floor name (top-down: Walls, Objects, Water; platformer: Ground, in Korean or English names) and each mode remembers its own choice.
- The character stays the tab that was open when you pressed F5, even when you switch to the map tab. Pick another open tab under **Character**.
- **Show colliders** (with an info box) draws the character collider and, with a map, the terrain and ladder cells.
- Top-down collides with a box around the feet and slides along walls. Platformer stands on the terrain and starts on the ground nearest the map center.

### Movement test: ladders and wall climbing
- In Platformer, **Ladder floors** turn their tiles into ladders: W/↑ grabs and climbs, S/↓ climbs down, letting go hangs still, and you can stand on top and climb back down. The practice room without a map has a ladder too.
- **Allow wall climbing** lets you cling to walls by pushing toward them, climb and hang, drop by pushing away, kick off with Space, and pull up over the top. **Climb speed** sets the speed on ladders and walls, and climb/hang/wall_climb/wall_hang animations are picked when they exist.

### Videos and animations in Pixelate
- **Pixelate AI image** no longer shrinks some frames of a GIF or other animation and leaves extra margins, which happened because the cell size was estimated separately for each frame. Source frames are now split exactly as they are, and every frame uses the same cell size.
- **Pixelate AI image** also accepts videos such as MP4 (Browse, drag and drop, or right-click in the file list). As with opening, you choose the range and frame rate, then each frame is split out (needs ffmpeg).

### Fixes
- Korean (and other IME) input works again in windows that focus a text field as they open, such as the small name prompts (Duplicate part skin and so on). The input method is reattached to the window's text field when the window becomes active.
- In the Movement test, sprites flipped to face the other way no longer vanish when the pivot is far from the drawing. The character now flips in place and the pivot mark moves instead.
- Adding a tileset to a tilemap layer (for example the top-down village on a sandbox layer) no longer squeezes its floors into the first tileset's floors, which made a flower erase the grass under it and mixed up walls, objects and decorations. Terrain (water, sand, dirt, grass, paving) goes into the first tileset's **Ground** floor while keeping its own drawing order, floors with the same name such as Decor are shared, and only the other floors (walls, objects, overhead) are added. Added floors stay out of the floor list while empty. Maps saved before are moved to the right floors when opened (cells already overwritten cannot be restored).
- Copying the last frame with the copy icon at the end of the timeline no longer extends a tag that ends at the last frame. The new frame goes outside the tag, the same as adding an empty frame.

## v1.14.130 (2026-11-15)

### Unity prefab and animation export
- With **Export for Unity (.meta)** on, the export window shows **Prefab (parts placed)** and **Animation (clips and Animator)** below it. They are written on save.
- Prefab (`sheet.prefab`): with parts, each group is an empty object with a SpriteRenderer per part, placed and ordered like the canvas, so dropping it into a scene places everything at once. The top object sits at the canvas pivot. Without parts it is one frame sheet sprite.
- Animation: a clip per tag (`sheet_tag.anim`) and an Animator Controller (`sheet.controller`) with those clips as states. Sprites and moved part positions change per frame, and frame durations, direction and looping follow the tags. The prefab gets this Animator.
- Group effects (an outline around all parts and so on) and normal layers are not included. Re-exporting rewrites the prefab, so put your own changes in a Prefab Variant in Unity.

### Fade other layers (Focus)
- The **Focus** button next to **Onion** above the canvas (View > Fade other layers, toggled with `` ` ``) keeps only the current layer clear and fades the others; with a group selected its parts stay clear too.
- Right-click or use the arrow to set the fade (5-90%, default 30%). Only the view changes.
- Selecting a part no longer fades the rest of the frame: like a normal layer, the other layers show as they are in layer order (layers above the part draw over it). Turn on **Focus** to fade them.

### Working with parts and groups
- In the group view, clicking an already selected part again without dragging selects the overlapping part below it. A double-click opens the part you first clicked.
- With a group selected, parts that stick out of the canvas follow the **Outside: Opaque/Translucent** view, as for a layer.
- New parts start at the canvas size (New part window and the part fields of New project, which follow the canvas size until you edit them).
- Opening canvas size (Ctrl+Alt+C) with a part selected resizes that part (**Part size**). The size and the artwork's position and size apply to every frame and skin, the artwork stays in place on the frame, and the other layers stay visible.

### Timeline layers
- The layer right-click menu shows the same items in the same order for every layer kind and only adds kind-specific ones. New layer, group, tilemap layer and part are gathered under **New**; New part appears only with a group or part selected (it goes into that group).
- The layer opacity window now has a slider and a number field, in percent (0-100%) or 0-255 (plus 100/75/50/25% buttons).
- Alt-clicking an eye or lock (hide or lock all but that layer) now also selects that layer.

### Canvas size: fit all artwork
- **Fit all artwork** in canvas size mode sets the smallest canvas that holds the artwork of every layer and frame (including artwork outside the canvas, part areas and hidden layers). The artwork is moved, not stretched; press OK to apply.
- In part size mode it fits that part's artwork in every frame.

### Shortcuts in tooltips
- Tooltips show the shortcut of that button or setting at the top in a green code box instead of in parentheses in the text.

### Fixes
- The Codex CLI status line is back in the AI chat drawing settings panel (missing since v1.14.105).
- Parts of a group with effects (outline and so on) no longer show the group effect on that part alone when selected; the canvas shows the effect on all parts together, like the preview.
- The round-leaf trees in the built-in tilesets (sandbox ground and caves, village) no longer have a black outline where the roots meet the ground. This applies to tilesets added from now on.

### AI: the palette stays hidden unless palette colors only is on
- With **Use palette colors only** off, `get_document` no longer gives the AI the palette and the "prefer document palette colors" rule is gone, so it picks colors that suit the drawing. With it on, the AI uses only palette colors as before.

### AI: pixel text format and drawing-tip defaults
- We gave the same images to Claude Code and Codex in several text formats and compared reading and editing accuracy. Color arrays (JSON) were the least accurate and a character grid with rulers the most, so the pixel text of `get_pixels`, `get_reference` and `get_folder_image` now has x ruler lines and a `y|` prefix on every row. `draw_pixels` accepts rows that keep the `y|` prefix.
- Scoring drawings made under each setup showed the still-image tips (drawing process, characters, objects, backgrounds) didn't improve results, so they now start off; the motion tips, which improved animations, and in-betweening, cleanup and folder matching stay on. Existing settings are moved once and every tip can be turned back on.
- Details are in `측정/2026-11-14-AI-픽셀-표현.md` in the repository.

## v1.14.129 (2026-11-14)
### AI: drawing tips and tool switches
- The AI chat's drawing settings panel and the **AI > External AI Connection** window have **AI drawing tips**: drawing process, characters and people, objects and items, backgrounds and tiles, drawing motions, in-betweening, cleaning up the current image as pixel art, and matching drawings in the open folder. Turn each on or off; short requests come out with sensible sizes, proportions and shading order.
- The pencil button beside a tip edits its text or resets it with **Reset to default**. Edited text is shared by the chat and the external connection and applies from the next message.
- The generation option **Automatic prompt** is now **Refine the generation request**. When it is off for Codex image generation, your message goes to generation as written, so the AI drawing tips section is dimmed with a note explaining why.
- **Tools the AI can use** turns tool groups on or off separately (layer effects, script effects, reference library, skins, opening files and more). Turned-off tools are removed from the AI's tool list and refused if called. The external connection's open-file and image-generation permissions moved into this list and start off.
- New tools `list_folder_images` and `get_folder_image` let the AI browse drawings in the folder open in the file browser (including subfolders) without opening them, to match their style. Nothing outside that folder is read.

### AI: model list and CLI update notice
- The model list shows exactly what Claude Code and Codex keep, without the "recommended" mark or the hints after names (smartest and so on). New settings use the Codex default model.
- When the chat opens and a newer CLI version exists, a notice above the input shows the installed and latest versions with an **Update** button that runs the official install command in a terminal without logging in again; the next message uses the new version.
- On Windows, the install/update terminal no longer inherits PowerShell 7's module path from a Chickxel started from pwsh, which made the Claude Code installer fail with `Get-FileHash` not found. It also prints a start message so the window isn't blank while downloading.

### Fixes
- A new group's first skin is named in the UI language (**Default** in English, **기본** in Korean) instead of always Korean. Names already saved in projects stay as they are.
- Selecting a tilemap layer no longer leaves pivot marks and their labels on the canvas, since the pivot toggle and pivot tool are hidden in tilemap mode.
- The timeline's selected-frame range uses the same range separator as its menu items in each language.

## v1.14.128 (2026-11-14)
### Tilemap editing
- Tilemap rows in the timeline show a small grass-block vector icon immediately before the layer name, including in compact view; inline renaming starts after the icon.
- The tilemap floor view above the canvas (**All floors / Focus floor / Floor only**) is now one split selector: click it to cycle, or use the arrow or right-click to pick from a list.
- The tileset chooser now marks an open tileset beside its name in the list without dimming the whole row; same-named project copies show whether another layer uses them, while the built-in still says it creates a new copy.
- When canvas resize begins on a tilemap layer, the tile cell grid appears temporarily. Ordinary handle drags snap the moved edge to tile boundaries and extend or crop the canvas without stretching tiles or pixel layers; centered/proportional drags and numeric fields retain pixel precision.
- Right-click a tile in an auto-tile rule (or click it when no palette tile is selected) and choose **Set weight…** to enter its exact weight; the existing increase/decrease commands remain available.

### Artwork outside the canvas
- The canvas toolbar has a split selector for **Opaque / Translucent / Hidden** artwork outside the canvas: click the current label to cycle, or the arrow or right-click to open a radio list with the current choice marked. It also covers tilemaps, floating selections and resize/transform previews; translucent is 40% opacity.
- This display preference persists across restarts and never changes stored pixels or exported images.

### Top-down tilemaps: draw order by position
- Set **Draw order** to **By position (top-down)** in the tileset settings and tiles are drawn by their **draw group** (ground, standing, overhead) and **base line**. The ground group comes first, standing tiles follow by base line regardless of floor, and the overhead group comes last, so a chest behind a wall is hidden and a chest in front covers the wall.
- The base line is set apart from the image, so images hanging down (north wall fronts, shore cliffs) are not covered by the ground or water in the cell below. Type it in the settings window or snap it to **Footprint bottom** or **Bottom of image's cell**. Existing tilesets keep drawing by floor, and a layer with several tilesets draws by position if any of them does (adding a top-down tileset to the default sandbox layer no longer draws ground over walls).
- Auto tile rules have a new neighbor condition, **named group there** (blue circle). Each rule names a group, so a cell can pick a shore cliff when water is below and a lava edge when lava is below. A set's **Clears floors** erases tiles on other floors in the painted cells, so painting water over grass replaces it even when each ground type has its own floor.
- The picker and the cell info choose the tile by the image under the pointer, and in position-sorted tilesets the eraser removes a standing or overhead tile when you click the part of its image that rises or hangs outside its cell. Converting to layers splits ground, standing and overhead parts so the order is kept.
- The movement test (top-down) can lay down a tilemap layer from an open document. The character is drawn among the standing tiles with its feet (pivot) as the base line (no collision).

### Built-in tileset: Top-down village & water
- **Top-down village & water**, a 16px position-sorted top-down tileset, can be picked from the built-in tilesets in the tileset chooser. Its floors are water, sand, dirt, grass, paving, decoration, walls, objects and top, and higher ground covers lower ground.
- Ground (sand, dirt, grass, stone path, wood floor) spills a wavy edge a little into neighboring cells of other ground so terrains blend. When water is in the cell below, the ground hangs a bank of its own material into the top of the water cell (dirt under grass, sand, stone blocks, or a pier on posts under wood), so the water sits lower than the land.
- Water is animated: waves drift, a foam line bobs under the banks, and the water near the shore is lighter.
- Wood and stone walls fit their cap and front inside the painted cell and join each other. A wood door placed in a wall line keeps the walls on both sides joined across it. Objects such as chests, barrels, lamp posts, trees and an awning (overhead) and decorations such as flowers, shells and lily pads are included.

## v1.14.127 (2026-11-13)
### Tilemap layers
- New layer kind **Tilemap**: place tiles from a tileset on a grid to build maps (**Frame·Layer > New tilemap layer**, Alt+Shift+N). The layer is made right away with the current tileset (or a copy of the built-in one) and becomes the selected row in the timeline (a layer selection left on another row is cleared, also when adding normal layers); change or edit the tileset from the Tileset panel. All frames share the map, and compositing and export work like a normal layer.
- Selecting a tilemap layer swaps the toolbar to tile tools (brush, auto tile brush, eraser, rectangle, fill, picker, cell select), the color panel to the Tileset panel, the tool settings to tile settings with the floor list, and the view buttons above the canvas to tilemap ones: **All floors / Focus floor / Floor only** (canvas only — the floor you are placing on stays clear and the others turn translucent or hide), **Cell grid** and **Tile motion** (pause animated tiles). Shortcuts use the same letters as the pixel tools; X/Y/Z flip and rotate the brush.
- Floors: placing on the same floor overwrites, on another floor stacks. With **Auto** each tile goes to its default floor (auto tiles to their set's floor); click a floor in the tool settings to place only on it, auto tiles included. Floors can be hidden or locked, and locked floors show in yellow.
- Big tiles (2×1, 2×2 …) replace whatever their footprint covers, and images taller than the footprint rise above it. Tiles can also go outside the canvas.
- The Tileset panel is for picking what to paint and works like the palette list: each tileset open on the layer gets a section with a header (collapse arrow, name, tile count and a menu with Settings, Replace with another tileset, Rename and Close on this layer; double-click to rename), its auto tile sets as cells and its tile list split by floor (tiles used by auto tile sets hidden). The settings window covers every tile (name, footprint, image offset, default floor for several tiles at once, animation), floors, auto tile sets and their groups, the tileset (file save and reload, importing from a PNG or the current frame) and view options, including the cell size.
- **Add tileset** at the bottom of the panel opens more tilesets on one tilemap layer: tiles and auto tiles from all of them go on the same layer. It shows one list of the project's tilesets and the built-in ones, with those already open marked **Open**; only tilesets with the same cell size can be added, and floors come from the first tileset, matched by name. A closed tileset stays in the project, and **Manage tilesets…** creates empty tilesets, imports tileset files, renames, saves to files and deletes tilesets nothing uses.
- Tile lists shrink their cells to fit the width instead of scrolling sideways. While resizing or moving the canvas, tiles placed outside it show live in the area that will come in.
- **Edit image…** opens a tile's image in a new tab: the canvas is the tile's footprint (the anchor) and anything drawn outside it, up or to the sides, becomes part of the image, like a torch's glow. **Save to tile** (Ctrl+S) writes it back as one undo step (one frame per image of an animated tile).
- Fill stops at walls on other visible floors and treats a whole auto tile area as one region.

### Built-in tileset: Sandbox surface & caves
- A new tilemap layer in a project without a tileset starts from a copy of **Sandbox surface & caves**, a 16px side-view tileset with 532 tiles, drawn in a clean style like Fantasy Tile Engine: black outlines and round stones. Other tilesets can be picked with **Replace with another tileset…** in the tileset's menu in the Tileset panel.
- Layers: background wall, ground, cover, decoration and front. Ground (dirt, mud, stone, stone with ore, sand, stone brick, wood planks) and background walls are 47-rule auto tiles; dirt and mud, and stone and stone with ore, are in the same group and join where they touch.
- Covers (grass, snow, autumn leaves) painted on top of the ground drip down over it. Water and lava are animated and flow; water next to a taller column rises in a slanted surface.
- Decorations: trees, bushes, grass, flowers, mushrooms, rocks, cactus, stalactites, crystals, torches (animated, their glow reaches into the cell above), coins (animated), gems, keys, chests, crates, barrels, pots, signs, a door and a workbench, plus wood platform, ladder, vine and fence auto tiles.

### Auto tile rules and join groups
- Auto tile sets are now a list of **rules**, like Unity's Rule Tile. Each rule sets a condition for each of the 8 neighbors (any, must be there, must not be there, **something there** — an orange triangle) by clicking a 3×3 grid, and has its own tiles and its own flip and rotation permissions.
- "Something there" counts the same group or any tile on the floors the set chooses, so built-in water under or beside a stone block fills without a surface or edge, while background walls and decorations still count as open. Placing or erasing tiles by hand re-picks those sets nearby.
- The first matching rule wins; if none matches, the closest rule is used. Templates (row, column, 4-way, 3×3, 8-way 47) make a full rule list at once.
- Give sets the same **group** name and they join each other even on different layers (for example dirt and mud).
- A large test board in the editor lets you paint and see the result, with gray "something there" cells (Shift+left button or the **Something** button) to try that condition; the starting board already shows holes, thin lines, single cells and blocks touching the set. Hovering a cell highlights the rule it used, and the editor's columns move below each other instead of scrolling sideways on narrow screens.

### Animated tiles
- Right-click a tile in the tile list and choose **Animated tile…** to set several images and the time per image.
- The canvas, preview and tile list keep them moving even in a one-frame project; exports use a fixed image based on each frame's start time.

### See what is selected
- The tool settings show a **Painting now** card (picture, name — for auto tile sets with the rule count — and target floor), warning in orange when that floor is locked or hidden. While an auto tile set is in use, its parts are listed below the card; click one to place that shape by hand.
- The tile list selection border is bolder, tiles used by the chosen auto tile set are tinted, and each auto tile set cell shows a representative tile and a group color strip.
- The canvas shows a translucent preview of what will be placed (for auto tiles, including neighbors that will change) and the cell, layer and tile name.

### Tileset files and auto tiles
- Tilesets (cell size, floors, tiles, auto tile sets) live in their own `.chickxel-tileset` file. Projects keep a copy, and saving the project also writes a changed tileset back to its file.
- Import tiles by cutting a PNG or the current frame into cells (skipping empty and duplicate cells), and merge several cells into one big tile.
- Painting with an auto tile set looks at the neighboring cells and picks the matching tile (see "Auto tile rules and join groups" above).
- **Convert tilemap to layers** turns a tilemap layer into a group with one part per floor. Animated tiles keep moving: each frame gets the image of its time, and a one-frame document first gets enough frames for every animated tile to loop, even when their cycles differ.

### External AI connection has its own window
- **AI > External AI Connection…** opens a small window with the external AI switch, the open-files and image-generation permissions and the connection settings: the JSON to paste is shown in a read-only box with a copy button on its right. They are no longer in Preferences > AI Status.
- Clicking OK applies the change right away and saves it; the status bar tooltip points to the new menu item.
- **How to connect** below the connection settings unfolds a guide to how the connection works (the `Chickxel --mcp` stdio bridge to the editor's local server), the command with this computer's path, where to register it in Claude Desktop, Claude Code, Cursor, Codex CLI and the ChatGPT desktop app (JSON and TOML ready to paste) and what the tools do. **Copy guide** copies it all, so you can paste it into an AI app and let it set things up.

### One export window
- Ctrl+E (File > Export…) opens a single export window laid out like the old GIF window. Pick the format from a dropdown at the top left: GIF animation, animated PNG (APNG), PNG, JPG, TGA, BMP or one PNG per frame into a folder. The separate "Export as animated GIF…" command is gone, and the preview's Save as GIF opens this window with GIF picked.
- For image formats, a **Unity export (.meta)** checkbox sits under the dropdown and the sheet settings are always shown below it, with the result files on the right; Unity Import Settings appear as one more foldable group while the checkbox is on. **Export** writes the project's linked export as before, and **Save as…** writes the same sheet images to a file you choose as independent images: no .meta, not recorded in the project.
- GIF, APNG and one PNG per frame share range, zoom and background with a playing preview; GIF and APNG also have speed and loop. APNG keeps semi-transparent pixels with no color limit. The window stays open after exporting and remembers the last format, its size and position.

## v1.14.126 (2026-11-12)
### Add to, subtract from and intersect the selection
- Hold a key as you press with a selection tool to combine with the current selection: Shift adds, Alt subtracts, Shift+Alt keeps only the overlap. Works for rectangle, ellipse, lasso and magic wand.
- With Shift or Alt held, dragging inside the selection starts a new area instead of moving the selection.
- Rectangle and ellipse select still lock to a square or circle with Shift pressed while dragging; if Shift chose Add, release it once and press it again.
- The selection tools have their own crosshair: gray normally, the whole cross yellow for add, only the horizontal bar for subtract, and a small yellow cross in the middle for intersect.

### Magic wand: select mode and hover preview
- New **Select** setting for the magic wand: Within tolerance (default), Plus 1-pixel border (adds the border around the area) or Plus touching colors (adds every other-colored area touching it, transparent excluded).
- Clicking an already selected pixel measures from there again; Shift+click adds that result, so a growing mode can reach past the current selection.
- **Preview** (on by default) tints what a click under the mouse would change: new pixels blue, pixels leaving the selection red, following Shift and Alt.
- The preview stops at a pixel limit (default 300, editable) so large areas don't slow the mouse down; clicking still selects them in full.

### Random Chickxel shape pen set
- New built-in shape pen set **Random Chickxel**: the twenty Chickxel chick characters (the original chick, painter, wizard, knight, pirate, astronaut and more), one picked at random on each stamp.
- Like the other built-in sets it is an official store asset installed on first start (and on the first start after this update); **Restore built-in sets** brings it back.

### Redrawn store shape pen sets
- Gold Coin Stacks and Coin Sacks are redrawn with coins seen slightly from above, bulging tied sacks and spilling coins.
- Tombstones are flat front views without a thickness face and hold only gravestones; Crystals are faceted crystal clusters growing from rock.

## v1.14.125 (2026-11-12)
### Asset Manager: one list, shape thumbnails
- The Installed tab no longer splits My assets and Received assets. Your assets come first, then received ones, in one list; defaults installed with the app are simply received assets.
- Shape pen set rows show the first shape and the number of shapes for every set, received ones included, instead of a kind icon.
- The asset details no longer have their own Export button; **Export…** in the toolbar packs the assets shown in the list (search to narrow it to one).

### More official shape pen sets, one kind each
- Store sets were split so random stamping keeps to one kind: Fish and Fish Schools (one direction), Book Stacks, Standing Books, Open Books, Papers & Letters, Scrolls and Quill Pens, Mystery Boxes (question blocks), Mystery Gifts and Treasure Chests, and side-view and 45-degree cardboard boxes and wooden crates.
- New sets: Gold Coin Stacks and Coin Sacks. Fish adds more species.

## v1.14.124 (2026-11-12)
### Shape pen sets keep similar things together
- The Flowers set mixed three different flowers. It is now **Flowers 1** (flowers on a stem), and **Flowers 2** (round flowers seen from above) and **Flowers 3** (tiny four-petal blossoms) are new built-in sets, so random stamping keeps to one kind. Unedited installs of the old set update by themselves.
- In the store, **Butterflies** now holds only the big open-wing butterflies; the small butterflies, folded-wing butterflies, bees and ladybugs moved to a new **Insects** set.

## v1.14.123 (2026-11-11)
### Built-in shape pen sets and default gradients are store assets
- The shape pen's five built-in sets are now Flowers, Sparkles, Bubbles, Autumn Leaves and Leaves. They are official store assets (author Chickxel, with a version) that the app installs on first start, like the default effects.
- The eight default gradients (Rainbow, Sunset, Fire and so on) are installed the same way from their official store packages. Unedited copies an older version put among your gradients are replaced (favorites carry over); edited ones stay yours.
- Deleted defaults are not installed again. **Restore default effects**, the new **Restore default gradients** (Asset Manager and Preferences) and **Restore built-in sets** bring that kind back and update older versions; edited ones are kept.
- Sets saved by an older version: unedited copies of today's built-in sets are dropped (the installed ones replace them); edited ones and Grass, Stars and the other former built-in sets stay as your own sets. A former built-in set picked in Tool options now picks the matching official set.

### See where each asset came from
- Asset Manager rows show the version and where the asset came from: From store, Default (store) or From file. The details say "Downloaded from the store" or "Store asset installed with the app".
- In the shape pen set list, store and default sets have a globe icon and sets from package files a box icon, with the source in the tooltip. Default and store sets show their name in the app language.

### Authors edit their own received sets in place
- A received shape pen set whose author is your account (official sets for the Chickxel account) now counts as your asset in the Asset Manager.
- **Edit on canvas** changes that asset itself, and **Rename…** and **Publish new version…** work as for your own assets.

### More official shape pen sets in the store
- 40 new themed sets that look natural scattered or lined up: Christmas Presents, Christmas Cookies & Candy, Snowmen, Holly & Wreaths, Stockings & Santa Hats, Mystery Boxes, Cardboard Boxes & Crates, Litter & Trash, Traffic Cones & Barriers, Barrels & Sacks, Gray Brick Wall, Red Brick Fence, Picket Fence, Hedge, Bunting Flags, Mushrooms, Forest Floor, Lily Pads, Seashells & Starfish, Footprints & Tracks, Puddles, Butterflies, Flying Birds, Fish, Coral & Seaweed, Cacti & Desert Plants, Pine Trees, Round Trees & Bushes, Bones & Skulls, Potions & Bottles, Crystals, Tombstones, Pumpkins, Books & Papers, Fruit, Candies & Sweets, Balloons, Confetti & Streamers, Paint Splatters, Logs & Stumps.
- Brick walls, fences, hedges and bunting are drawn by dragging sideways: every piece has the same height and they join seamlessly with Optimized spacing.
- The former built-in sets (Grass, Stars, Pine needles, Petals, Dots, Clouds, Pebbles, Bricks, Raindrops, Snowflakes, Hearts, Smoke puffs, Wood grain, Cracks, Coins & gems) and the three Christmas tree sets are in the store too.

## v1.14.122 (2026-11-11)
### Shape pen sets in the Asset Manager
- **Manage sets…** in the shape pen set row now opens Asset Manager › Installed › Shape pen with the selected set; the separate Manage sets window is gone.
- The Shape pen list shows all your sets under My assets (sets you made and former built-in sets; the five built-in sets stay in the set picker) and store or package sets under Received assets. Changes show up in Tool options right away.
- Your sets have a shape grid preview and **Edit on canvas**, **Rename…**, **Export** (set file or asset package), **Publish Online…** and **Delete**. Received sets add **Copy to my sets** and **Edit on canvas**, which edits a copy.
- On the Shape pen filter the toolbar shows **New set from canvas…** and **Restore built-in sets** instead of Restore default effects, and **Import from File…** also takes .chickxel-shapes and PNG files.
- Former built-in sets kept from an older sets file no longer get a "(2)" after their English name (for example "Flowers (2)").

### Shape pen: new set from canvas
- **New set from canvas…** turns the current document into a new shape pen set, one shape per frame: each frame's merged visible layers, with transparent edges trimmed.
- Empty frames are skipped. Up to 64 shapes and 256 px per side; if a frame is too big or there are too many, it says which and creates nothing.

### Shape pen: edit a set on the canvas
- **Edit on canvas** opens a shape pen set as a temporary document tab: one frame per shape, centered on a canvas as big as the largest shape.
- **Save to set** on the bar under the tabs (or the Save shortcut) writes the frames back to the set and keeps its name and order; undo works as usual.
- Closing with unsaved edits asks whether to save them to the set, not whether to save a project file.

## v1.14.121 (2026-11-11)
### Shape pen: five built-in sets
- The shape pen now comes with five built-in sets: Leaves, Autumn leaves, Grass, Stars and Bubbles. **Restore built-in sets** restores only these five.
- The other fifteen sets (Pine needles, Flowers, Petals, Sparkles, Dots, Clouds, Pebbles, Bricks, Raindrops, Snowflakes, Hearts, Smoke puffs, Wood grain, Cracks, Coins & gems) are no longer built in.
- If your sets file still has any of them, they stay as your own sets with their old name, and you can edit, rename, export or delete them like any set you made.
- The Christmas sets announced in v1.14.120 are not in the store.

### Shape pen: one Manage sets button
- The shape pen set row keeps only the editing buttons (new, rename, delete, restore) plus a single **Manage sets…** button.
- It opens a small window with the selected set and its actions: browse the store, installed sets, publish to the store, export to a file, import set files and, for received sets, copy to my sets.

## v1.14.120 (2026-11-11)
### Shape pen sets in the store
- Shape pen sets are a new store asset kind. The Asset Manager and the Assets page on chickxel.com have a **Shape pen** tab.
- Publish one of your own sets with the new publish button in the shape pen set row (sign-in required; 1–64 shapes, up to 256 px per side).
- Installed sets appear in the shape pen set picker after your own sets, marked with a package icon. They are read-only; **Copy to my sets** makes an editable copy. Updates replace them and deleting the asset removes them.
- Older app versions show shape pen packages as needing a newer app.

### Three official Christmas tree sets
- **Christmas Lights**: bulbs in five colors, glowing bulbs and short light strings.
- **Christmas Bells & Bows**: gold and silver bells, double bells with a bow, red and gold bows.
- **Christmas Ornaments**: baubles, a tree-top star, a candy cane, gift boxes, a pine cone and a snowflake. Install them from the store's Shape pen tab.

## v1.14.119 (2026-11-11)
### Effects dialog: the canvas no longer grows by itself, new Expand canvas button
- OK and Apply permanently no longer expand the canvas; effect results outside the canvas are cut off (the before/after preview dims the parts that will be cut for every effect).
- The common settings row **Expand canvas [mode]** and the per-effect **On OK: Expand canvas** checkbox are gone. An **Expand canvas…** button at the top of the common settings opens the same small window as the dock's button.
- After you click **Expand**, the button shows `On OK: W×H → W'×H'` with an X to cancel; the canvas grows on OK or Apply permanently, in the same undo step as the effects. Cancelling the dialog changes nothing.
- The Effect Maker's **On OK [Expand canvas]** preview row is gone and the declaration `expandCanvas` is ignored.

### Tool settings: Apply to frames
- Drawing tools (pencil, gradient pencil, shape pen, eraser, fill, gradient, shape, lighten/darken, dithering, color replace brush) have an **Apply to frames** group: current frame only, N frames before or after, both, up to the first or last frame, or all frames.
- A stroke on the current frame is repeated at the same spot on the same layer of every frame in the range, all in one undo step; the status bar shows how many frames changed.
- Linked cels change once, outside-canvas art is included, and the range resets to the current frame only each time the app starts.

### Arrow keys ←→ go to the previous and next frame
- ←→ without modifiers now move between frames wherever the focus is (except text fields and canvas text input), wrapping at the ends like `,` and `.`.
- A selection no longer moves with ←→; use Ctrl+Shift+←→ for 1 px or Shift+←→ for 8 px. ↑↓ still move it by 1 px.
- In move modes on the canvas (move tool, transform, canvas size, part layout) and in the timeline grid, ←→ work as before.

### Paste lands where you copied
- Pasting art copied or cut in the app with no selection puts it at the same frame position it was copied from, instead of the top left of the visible area.
- With a selection it still goes to the selection's top left; images from other apps still go to the top left of the visible area.
- Copying art on the canvas clears cels, frames or effects copied earlier from the timeline, so paste after clicking a timeline frame pastes that art.

### Delete after clicking the timeline clears only the canvas selection
- With a selection on the canvas, Delete clears the selection's contents even after you click a timeline frame or cel.
- Without a selection it still deletes what is selected in the timeline.

### Effect Maker: web search on request, orange names for effects that differ online
- The Effect Maker's AI pane searches and reads the web when you explicitly ask (Claude: web search and fetch; Codex: web search) and writes the effect with the app's API from what it read.
- In the My effects list, effects whose local version differs from the online list have an orange name; hover to see why (newer version online, local version not yet listed, or edited after download or upload).

## v1.14.118 (2026-11-11)
### AI chat: web search when you ask
- When you explicitly ask in AI chat, for example "look it up on the web and draw it", the AI searches the web and uses what it reads (Claude: web search and web fetch; Codex: web search).
- It never searches unprompted, even when the references have nothing; it suggests attaching an image or asking for a web search instead. Searches appear as tool lines.
- Web results are text, so the AI can't see pictures on the pages. The Effect Maker's AI pane still doesn't use web search.

## v1.14.117 (2026-11-11)
### External AI connection: other AI apps use Chickxel's tools
- Preferences > AI Status has **Allow external AI apps** (off by default). When on, other AI apps such as Claude Desktop, Cursor and Claude Code use the drawing, layer and effect tools of the running Chickxel.
- Paste the JSON from **Copy connection settings** into that app's MCP settings; it then starts `Chickxel --mcp` to connect. The connection is open only on this computer and ends as soon as you turn it off.
- The tool that asks you questions isn't offered, and opening files and image generation (your Codex quota) each need their own checkbox. Each change is one undo step.
- While it is on, "External AI" shows at the right end of the status bar, and the name of a tool briefly lights up when an external AI calls it.
- The guide's AI chapter has a new **Using other AI apps** page (turning it on, where to register it in each app, how it works, differences from AI chat, safety, and what to do if it doesn't connect).

### Shape pen: stamp your own shapes
- A third tool in the pencil group: clicking stamps the next shape of the chosen set with its own colors and transparency, and dragging keeps stamping along the way.
- 20 built-in sets (leaves, grass, flowers, stars, bricks, raindrops, snowflakes and more) with 6 to 10 shapes each. Add shapes from a selection, the current cel or PNG files, and create, rename, delete, export and import sets.
- Each set picks shapes at random, in order, or always the selected one. Spacing 1 leaves a continuous trail; Optimized spacing (on by default) places shapes touching without overlapping.
- Tint with current color keeps the shading and transparency but uses your color.

### Effects: "Clip to effect above" now draws as if only that effect existed
- A clipped effect gets only the pixels the effect above drew, and its result is laid over the picture and may spread beyond them (flames clipped to rain rise from the raindrops).
- Chained clipped effects continue from the previous result, clipped effects count for padding and canvas expansion, and an outline's hidden original stays hidden.
- Shadows and afterimages clipped to an outline now sit over the picture instead of behind it. The script declarations `clipsBySource` and `erasesSource` are no longer needed and are ignored.

### Effect Maker: in the AI menu, AI panel open, preview chick "None", expand canvas
- Effect Maker moved to the end of the AI menu and opens with the AI panel already open, sized to fit the screen.
- The preview chick can be "None" (an empty canvas, for effects like rain or snow).
- Preview settings have "On OK [Expand canvas]"; Set as defaults writes `expandCanvas: false`, so newly added effects start with it off.
- The Save button is enabled only when there are unsaved changes, and turns red then.

### Timeline: copy with links, images-only copy, Ctrl+drag copy
- Ctrl+C/V on cels keeps their link groups: in the same row they join the original group, in other rows or documents they form new groups.
- New **Edit > Copy images only** (Ctrl+Shift+C) pastes unlinked copies.
- Ctrl+drag copies the selected cels (even one) with their links. The horizontal scrollbar now sits above the grid.

### Drawing: paint outside the canvas, fill compare modes
- Paint tools and the eyedropper work on a normal layer's pixels outside the canvas; each stroke is one undo step.
- Fill and Magic wand have **Compare by**: channel max (default, as before), RGB distance, OKLab, CIEDE2000 or hue only.

### Color popup: pick from the image or the screen
- **Pick from image** opens the frame enlarged in its own window (wheel to zoom, drag to pan, click to pick).
- **Pick from screen** picks any color on the screen, other apps included (macOS needs screen recording permission; Linux needs X11).

### Menu arrows on view and preview buttons
- The grid, tile grid, tile mode and onion skin buttons, the gradient bar and the preview's scale and background buttons have small arrows that open their menus (right-click works too).
- The preview background is a button that cycles backgrounds, with the list on its arrow. Pixelate's quick settings got the Strict check for target colors.

### Pixelate: pinned colors no longer repaint cleaned-up outline pixels
- With a pinned color, pixels changed by cleanup (such as Thin outline to 1px) were switched back to whichever pinned color was closer to their dark source cell, leaving stray dots such as purple next to the outline.
- Pinned colors and excluded colors now compare those pixels with their cleaned-up color, so they no longer undo cleanup.

## v1.14.116 (2026-11-10)
### Pixelate AI image: F1 help for every setting and option, with comparison pictures
- With F1, each label and its value now highlight together as one setting; pointing at a dropdown opens the explanation of the option currently selected, and pointing at its label explains the setting.
- The guide explains every dropdown option (cell color, palette method, dithering, color distance OKLab / CIEDE2000 / OKLCh hue-weighted, cell reference, outline and more), with when to use each.
- New comparison pictures made with the app's own code show cell color methods, palette methods, color distances, dithering, outline options and cell reference side by side.

### Pixelate AI image: target colors in Quick settings, selectable not-run tiles
- Quick settings has a Target colors row (number and Auto), the same setting as in 0. Optimize criteria.
- Clicking a "Not run yet" tile loads that preset into the settings on the left and marks the tile as selected; the preview stays as it is.

### Effects dialog: question mark on effect tiles
- Tiles of effects with a description have a question mark at the top right; click it for a small window with the effect's name and description.
- The code mark of non-official script effects moved to the left of the question mark.

### File browser: Details window
- **Details…** at the bottom of the right-click menu shows the name, location, kind, size, created and modified dates of one item.
- Pictures add pixel size and frames, `.chickxel` files canvas size, frames and layers, videos length and frame rate (with ffmpeg), and folders their item count and total size.

### Account level: app time counted every 10 minutes
- Signed-in app time for the hourly +1 XP is now counted every 10 minutes instead of every minute (the first 10 minutes after starting are counted too).
- If reporting fails, the app tries again at the next check, 10 minutes later.

## v1.14.115 (2026-11-09)
### Transform: right-drag rotates around the box center
- In Ctrl+T and Transform whole layer (Alt+Shift+C), right-dragging just outside the box (where it rotates) turns it around the middle of the box (the selected drawing) instead of the rotation center.
- A distorted box turns around the middle of its four corners, and the rotation center turns with the drawing. Shift snaps to 15° as with a left drag.

## v1.14.114 (2026-11-09)
### Transform: Ctrl+handle distorts freely, like Photoshop
- Ctrl (⌘) + a corner handle moves just that corner; Ctrl + a side handle moves that whole side, so the box can become any convex quadrilateral (perspective). With Alt the opposite corner or side moves the other way.
- Moving, sizing and rotating keep the distorted shape. Handles keep Shift = keep proportions and Alt = from center.
- Works in Ctrl+T, Layer size and after dropping an image. Rotating or distorting a part removes its 9-slice border.

### Transform: right-click menu and right-drag
- Right-click inside the box opens a menu: Rotate 180°, Rotate 90° clockwise, Rotate 90° counterclockwise, Flip horizontal, Flip vertical.
- Right-drag inside the box moves only the drawing; the rotation center and the pivot stay where they are, also after applying.
- Right-drag a handle sets the margin (this used to be Ctrl+handle). Shift keeps the ratio, Alt works from the center, and Ctrl moves the box corners freely; whatever falls outside that shape is cropped.

### Ctrl+T changes only the current cel; Layer size moves to Alt+Shift+C
- Ctrl+T no longer includes the cels picked in the timeline (the Move tool still moves them together).
- Layer size (transform the whole layer) is now Alt+Shift+C instead of Ctrl+Shift+C.

### Canvas size (Ctrl+Alt+C) works like transform
- Dragging a handle now stretches the image with the canvas (this used to be Ctrl+drag); right-drag a handle to move only the canvas edge (margin).
- In both, Shift keeps the ratio (a side handle grows the other side too, from its center) and Alt resizes from the center.
- Ctrl moves the canvas corners freely and the new canvas is the rectangle enclosing that shape. When stretching (left drag), the image is skewed in perspective to fit that shape and the leftover space becomes margin; with the margin (right drag), everything outside that shape is cropped.

### Modifier keys during a drag; Alt no longer opens the menu
- Pressing or releasing Ctrl, Alt or Shift while dragging a transform or canvas-size handle takes effect right away, as if it had been held from the start.
- Releasing Alt after using it for a drag or the temporary eyedropper no longer leaves the File menu open, so the next Enter applies instead of opening the menu.
- Right-drag with the Move tool (or with Ctrl held in other tools) shifts the cel without moving the layer pivot; left drag still moves the pivot with the drawing.

## v1.14.113 (2026-11-09)
### Gradient bar: the band is split in half for adding stops
- Clicking the upper half of the band (or the row above it) adds an opacity stop; the lower half (or the row below it) adds a color stop.
- Clicking on the band right over an existing stop selects it instead of adding a new one, so you can drag it from there.

### Layer size (Ctrl+Shift+C) no longer jumps the view
- Entering the mode keeps the canvas zoom and position instead of zooming to the box, so only the edited layer moves on screen.
- The preview panel keeps showing the whole frame instead of zooming to the box.

## v1.14.112 (2026-11-08)
### Transform (Ctrl+T) is a blue box that changes only the current cel
- With a selection only those pixels change and pivots stay. Without one the whole drawing of the current cel (and the cels picked with it in the timeline) changes, and that frame's pivot follows it.
- When a part's drawing goes past its area the part area grows (other frames stay in place). Moving a part without a selection moves that frame's part position.
- Tool options gained box width/height (margin) and flip buttons.

### Layer size (Ctrl+Shift+C) is an orange box that changes the whole layer
- Moves, resizes and rotates every frame of the current layer (every skin for a part) with the same handles; each frame turns around its own pivot.
- With a selection only that spot changes in every frame; without one the drawing and the pivots follow together.
- A part's area follows the box (rotating makes it as big as needed) and resizing without rotating uses 9-slice; rotating removes the 9-slice border.
- Clicking another frame of the same layer keeps it going and shows that frame; picking another layer cancels it.
- The handles changed: plain drag = size, Ctrl+drag = margin (the reverse of before).

### Both transforms: Ctrl+handle = margin
- Grows or shrinks only the box and leaves the drawing in place. Shrinking crops what falls outside (shown dimmed); growing a selection repeats its edge pixels.
- While Ctrl is held the box keeps its color and only the handles turn into outward arrows.

### "Recent" in a number field's right-click list is the previous value
- "Recent: …" shows the value before your last change instead of the current one. Picking it toggles between the two, and it is hidden when it equals the current value.
- The previous value is shared by fields of the same kind and is remembered from dragging, the spin buttons, typing and picking from the list.

## v1.14.111 (2026-11-08)
### Pixelate: a yellow line circles the running tile
- Instead of a blinking yellow border, a short yellow line with a fading tail now circles clockwise around the running candidate tile.
- The border keeps its color (blue on the selected tile, grey otherwise), so a selected tile that is running shows both the blue border and the yellow line.
- Clicking a running tile turns its border blue with the yellow line still circling on top.

### Pixelate: rerunning the selected tile shows progress
- Rerunning the selected candidate tile (Clean up, rerun or Continue optimizing) now shows the best result so far in the large preview, the enlarged view and the source's cell boundaries from the start, without a click.
- Before, the tile stayed selected but the large preview kept showing the old result until the run finished.

### Document tabs: close several tabs from one spot
- When you close a tab with its X (or a middle click), the next tab's X lands in the same spot while the mouse stays on the tab strip; closing the last tab brings the previous tab's X there.
- Meanwhile that tab keeps a fixed width, so its title may be shortened or leave empty space; it returns to its normal width when the mouse leaves the strip.
- On a strip with overflowing tabs, the scroll position doesn't jump.

### Help updates
- The guide covers the new running-tile display and its pictures, closing tabs from one spot, and gallery image downloads sending visitors who aren't signed in to sign in first.
- The in-app F1 guide has the same changes.

## v1.14.110 (2026-11-08)
### Enter no longer confirms or uploads in dialogs
- In Upload to Gallery and every other dialog, pressing Enter no longer confirms, uploads, applies, exports or closes. Click the button instead; Esc still cancels.
- Yes/No questions and the save-on-quit prompt don't answer on Enter either. Only notices with a single OK button close with Enter or Esc.
- Enter inside fields (confirming numbers or names, searching, sending a chat message) works as before.

### chickxel.com gallery: bigger thumbnails, image download after sign-in
- Art cards in the gallery list and on user pages now scale each picture until one side reaches the card edge, so small art no longer sits at its original size in the middle.
- On an art page, the PNG/GIF download button sends visitors who aren't signed in to the sign-in page instead of downloading; after signing in they return to the same art page.
- These are website changes; the app doesn't need to change.

## v1.14.109 (2026-11-08)
### GIF export and Upload to Gallery: choose the playback speed
- Both windows have a new **Speed** setting: **Original speed** (each frame's own duration), **Speed multiplier** (0.1 to 10×) or **Fixed FPS** (1 to 50, the same duration for every frame).
- The preview and the result's length follow the chosen speed; the project's frame durations don't change.
- Both windows remember the last speed you picked. GIF delays are in 1/100 s, so a frame never gets shorter than 0.02 s (50 fps).
- The guide's Export as animated GIF and Upload to gallery pages describe the setting.

### Upload to Gallery: sharing the editable file no longer fails
- With **Also share the editable .chickxel file** on, the server rejected the upload because it didn't know `thumbnail.png` (the first-frame preview for Windows Explorer); this is fixed on chickxel.com.
- No app change is needed; earlier versions upload fine now too.

## v1.14.108 (2026-11-08)
### "Playing Chickxel" on Discord
- While the Discord app is running on this computer, your profile shows "Playing Chickxel" with the chick picture and how long you've been at it. Nothing about your work, such as document names, is shown.
- The app only tells the Discord app on this computer and sends nothing over the internet itself. Without Discord it does nothing, and it connects on its own when Discord starts later.
- Turn it off under Edit > Preferences > General > **Discord**.
- The guide's Preferences and privacy pages describe the option.

## v1.14.107 (2026-11-08)
### Upload to Gallery: choose whether others can download the picture
- A new **Allow image download (PNG/GIF)** box in Upload to Gallery, on by default, decides whether the picture's page shows its PNG/GIF download button to visitors.
- When it is off, only you and admins see the button; the picture itself stays public, and the editable `.chickxel` download is not affected.
- You can change it later with Edit on the picture's page on chickxel.com.

### New XP rules and a daily check-in
- Starting the app now does a daily check-in for +10 XP (once per server UTC day). The status bar shows "Daily check-in +10 XP", and your first visit to chickxel.com that day counts as the same check-in.
- A newly published asset package now gives +10 (one a day) and a new version +1 (once a day). Liking someone else's art or assets gives you +1 (3 a day).
- XP already earned from packages is recalculated under the new rules, so some levels may go down. The how-to-earn info box in the account window follows the new rules.

### Deleted uploads on chickxel.com can be restored by admins
- Deleting a gallery picture or an asset package (by you, an admin or a report) now removes it from the site, the catalog and your profile, but the server keeps it so an admin can restore it.
- A deleted upload gives its space back to your storage limit right away and stops counting toward your XP; if an admin restores it, both come back.
- The id of a deleted asset package stays taken: publishing under it again is refused until an admin restores the package or deletes it permanently.
- Admins get a **Deleted** tab next to the report queue with **Restore** and **Delete permanently** buttons.

### Effect Maker: separate place for the end chick and preview pivots
- The crosshair button next to Preview motion (**Preview position and pivot**) puts the end chick somewhere else and moves each frame's pivot (`ctx.pivot`) from the chick's center, so morph and rotation effects that matter when the two images sit in different places or have different centers show in the preview.
- The chick pivot applies to every frame but the end chick's, the end chick pivot to the last frame, and the end values only when an end chick is chosen.
- They are saved in the source's declaration as `previewEndOffset`, `previewPivot` and `previewEndPivot` (`[x, y]`, -64 to 64 px each), so Check, the AI preview, the upload preview and preview scenes draw the same. Documents are not affected.

## v1.14.106 (2026-11-08)
### Gallery button that sparkles after you save
- A store-shaped **Gallery** button now sits just left of the account button at the right end of the menu bar. Clicking it does the same as File > Upload to Gallery.
- When you save a document with a drawing in it yourself (not autosave), the button sparkles for about 6 seconds to invite you to show it off. Clicking stops it, and each document sparkles once per run (again after you upload it and save).

### Upload to Gallery: only some frames, and View Gallery
- When uploading an animation (GIF) you can pick all frames, one tag (in its playback direction), a frame range, or the frames selected in the timeline. The frame count and preview update right away.
- **View Gallery** at the bottom left opens the chickxel.com gallery.
- After uploading, the done message shows the XP and level you got (for example "+10 XP · Lv 3" or "Level up!").

### Account levels and XP
- Sharing earns XP and raises your level: a gallery post +10 (+5 with the editable `.chickxel`, up to 3 posts a day), a new asset package +30 and each new version +5, a like from someone else +2, and +1 for every hour the app is open while you're signed in.
- Each level needs 2 XP more than the one before, starting at 10, and there is no top level. Deleting what you shared, or a like being taken back, removes that XP.
- An `Lv N` chip that gets fancier at higher levels appears on the account button, in the account window, next to asset authors and next to every name on chickxel.com; the account window also has an XP bar. Leveling up shows a status bar message.

### Picture previews for .chickxel files in Windows Explorer
- In Windows Explorer's medium and large icon views, `.chickxel` files now show their first frame instead of the app icon, with a small chick-with-palette badge in the bottom-right corner so they stand apart from PNGs and GIFs.
- Saving puts the first-frame composite (at most 256 px on the long side) into the `.chickxel` as `thumbnail.png`, and Explorer reads only that. Older versions still open these files as before.
- The preview handler ships inside the exe and is registered for your user account when the app starts (no administrator rights). Files saved before this version show their picture after you save them once more.

### Skin manager: undo shortcuts and "Add as part-only"
- Ctrl+Z and Ctrl+Y (or your rebound undo/redo keys) now work while the skin manager is focused, undoing skin deletes, duplicates, renames and reordering without going back to the main window.
- The "Demote to … only" item on a group skin card in a part row is now **Add as "part" only**. It copies that skin's drawing of the part into a new part-only skin with the same name (" 2" added if taken) and puts it on; the group skin and the other parts stay as they are.

### Pivot view shows every pivot
- With **Pivot** on in the top bar, the canvas now shows this frame's pivot of every visible layer (normal, group and part) and of the canvas, each as a small mark with the layer name, not just the current layer's.
- Parts are blue and everything else orange; the current layer's pivot is still the large mark. Pivots at the same spot share one label ("+N more" past three), and the canvas pivot's representative layer gets "(Canvas)" after its name.
- With the pivot view off, the Pivot tool (K) shows only the pivot it edits (plus part pivots in the group view), as before.

### Saved account checked at startup
- If you're signed in, the app now checks the last-used account once in the background at startup, so the account button's picture and level and the gallery upload window's account field show verified info from the start.
- If the check finishes after the gallery upload window opens, its account field updates right away. Offline, the saved info stays as it was.

## v1.14.105 (2026-11-08)
### F1 target help in every window
- F1 (Help > Select target) now works in every separate window too: the Pixelate window, Effects window, AI chat, Effect Maker, Export, Skin manager, Preferences, Asset manager and the smaller dialogs.
- While picking, a yellow box marks the part under the pointer and a small banner at the top of the window says what to do. Clicking opens the guide page for that part; right-click, Esc or F1 again cancels.
- Message and confirm boxes without a page of their own open the page of the window they came from. The guide window stays usable and in front even when a modal dialog is open.
- A rebound "Select target" shortcut applies in every window.

### Files: exports fold under their project
- Images, GIFs and saved preview frames named after a project (`sprite_3.gif`, `sprite_3_01.png`), and its registered exports, no longer get their own tiles; they are bundled under the `.chickxel` tile.
- A small arrow on the right of the project tile shows or hides them (Ctrl+→ / Ctrl+←). They appear right after the project inside a black outline that joins the project and all its files, and the open state is kept until you quit. The outline stays visible when you hover over or select a file.
- Bundled files open, select, drag, rename and delete like any other file. A name search that matches one shows its project unfolded.
- A file that fits several project names goes to the longest one (`sprite_3.gif` belongs to `sprite_3`, not `sprite`). Deleting or renaming a project still takes only its default exports along.

### Project files no longer reveal your folders
- The export folder, sheet name and parts atlas name stored in a `.chickxel` are now encrypted (AES-GCM) with a random key made for this installation, so a project you hand to someone doesn't show your user name or folder layout.
- The key is kept in the settings folder (`local-path-key.bin`), protected for your Windows user (DPAPI) or readable only by you on macOS and Linux.
- On the same installation everything works as before. Opened on another computer or by another user, those settings fall back to the defaults (next to the project, named after it).
- Older files with plain paths still open as they are and are encrypted the next time they're saved. Saving the same settings again leaves the file unchanged.

### Guide updates
- The guide covers F1 target help in every window, project bundles in the file browser and the encrypted export paths.
- The number field, pivot, palette conversion, pencil and eraser animations were recorded again with the current interface.

## v1.14.104 (2026-11-08)
### AI drawing: images converted at full size
- Generated frames are no longer halved to 640 px before conversion, and there is no size cap on frames or sprite sheets; the image is converted at the size the generator returned.
- Converting the same image yourself with the main preset in the Pixelate window now starts from the same source, so cell sizes and the outline match.
- Frames are shrunk only when the joined strip would pass the 16384 px image limit (all frames by the same whole factor).
- Conversion and auto optimization of multi-frame animations take longer.

### AI drawing: converted with the main preset by default
- Generated images are converted with the Pixelate window's main preset as saved (background, palette, output size and alignment); only the frame split follows the generated frames (one image is not split, several use automatic split with the expected frame count, falling back to the sheet layout grid).
- Result-size correction and Remove background stay as drawing settings that override the preset only when turned on. Both are now off by default; the old Remove background value is not carried over.
- Auto-optimize the conversion stays: on optimizes within the main preset's budget, off converts once.

### Inserting images keeps off-canvas pixels
- Dropping an image on the canvas and applying from the Pixelate window no longer cut the parts outside the canvas; they stay as off-canvas pixels and show when you enlarge the canvas.
- After applying from the transform mode that follows an insert, parts outside the canvas are kept too; Esc keeps the image as inserted.
- The Pixelate window has **Grow to image size** next to Add to new tab: when on, applying first grows the canvas from the center to the result size (same undo step).

### Pixelate: frames keep only what is inside the frame box
- Frame results and the same-frame source preview no longer pick up specks from outside the blue frame box (for example white fragments at the lower left); only pixels inside the box are used.
- A hand or foot crossing the box edge is cut at the box; drag the box larger to keep it.

### Canvas and layer size modes: flip buttons
- Tool settings in Canvas size mode (Ctrl+Alt+C) and Layer size mode (Ctrl+Shift+C) have a **Flip** row with horizontal and vertical flip buttons.
- In Canvas size mode they flip the whole canvas (all layers and frames); in Layer size mode they flip that layer in place across all frames, including off-canvas pixels (part pivots and 9-slice borders follow).
- Each flip applies at once as its own undo step, and the mode stays open.

### Canvas size mode: aspect ratio
- Tool settings in Canvas size mode (Ctrl+Alt+C) have an **Aspect ratio** button next to Keep image ratio. Its small window picks a ratio (1:1, 4:3, 3:4, 3:2, 2:3, 16:9, 9:16 or your own W:H), keep width or keep height, and Canvas only or Stretch image, with a live preview and the new size.
- Canvas only keeps the image and adds empty space or crops on the changed side at the chosen anchor (center when no anchor is set; cropped pixels stay as off-canvas pixels). Stretch image fills the new canvas and turns off Keep image ratio when the ratio differs.
- OK only sets the mode's values; Apply (Enter) changes the canvas and Cancel (Esc) reverts. The choices are remembered until you quit.
- When the image and canvas share a size, the anchor buttons now keep the anchor you picked (Center at first) instead of jumping to the top left.

### Pixelate: the window keeps its last state
- Closing the Pixelate AI image window (Apply, Cancel, the close button or Esc) now only hides it; until you quit the app, opening it again from the AI menu brings back the same source, candidates, selection and any optimization still running.
- Opening it with a new source (file browser, current layer, View conversion settings) replaces the previous window as before.

### Pencil and eraser: Pixel perfect takes priority over pixel steps
- Pixel perfect can always be turned on now; when it is on, Pixel steps is dimmed and strokes are joined diagonally with the L-shaped corners removed.
- With Pixel perfect off, Pixel steps (Orthogonal by default or Diagonal) applies as before.

### Timeline: Alt+click the eye or lock to solo a layer
- Alt+click a layer's eye to hide every other layer; Alt+click its lock to lock every other layer. A group keeps its parts, and a part keeps its group.
- Alt+click again while it is the only one shown (or unlocked) to show (or unlock) all layers. Each is one undo step.

### Pivots per layer
- Every layer (normal, group and part) now has its own pivot, also per frame ("from this frame on"). Layer effects such as rotation, moving the pivot and script `ctx.pivot` use that layer's pivot, so layers no longer share one pivot.
- The canvas pivot used by sheet and Unity exports is separate. Click the "Canvas W×H" text in the timeline chip to edit it (the icon still opens Canvas size mode), and optionally pick a **representative layer** whose pivot becomes the canvas pivot; it is marked with a small crown.
- Moving, resizing or flipping a layer's pixels moves its pivot along; canvas resize, flip and rotate map every layer's pivot.
- The project file format is now version 5. Older files open converted automatically (each layer gets the old canvas pivot, so nothing looks different) with a notice in the status bar; saved files can't be opened by older versions.
- AI tools: `get_document` reports layer and canvas pivots, `set_layer` sets a layer's pivot, and the new `set_canvas_pivot` sets the canvas pivot and representative layer.

### Effects: expand the canvas for one effect
- The effect right-click menu in the timeline and the effect panel in tool settings have **Expand canvas…**: a small window shows how the canvas would grow to fit that effect's result (all frames, including the effects before it) in the chosen mode, and Expand applies it as one undo step.
- The expand mode is shared with the Effects window's common setting.

### AI chat: Markdown tables, rules and strikethrough
- GitHub-style tables in AI replies now show as a grid: bold header row, thin lines between cells, left/center/right column alignment from the `:---:` row, and formatting such as `code`, bold and links inside cells. Wide tables scroll sideways.
- `---`, `***` and `___` on their own line draw a thin horizontal line, `~~text~~` is struck through, and `####` to `######` headings show like `###`.
- While a reply streams in, a table stays plain text until its `|---|` row arrives.

## v1.14.103 (2026-11-07)
### Pencil and eraser: pixel steps
- Tool settings for the pencil, gradient pencil and eraser have **Pixel steps**: Orthogonal (default) or Diagonal.
- Orthogonal joins every stroke and Shift+click line sideways or up/down only, so each pixel touches the next by an edge (an L-shaped corner at each step). Pixel perfect is not used then.
- Diagonal draws the thinnest line, as before, and works with Pixel perfect. The choice is remembered separately from the Shape tool's pixel steps.

### Number fields: up/down buttons
- Every number field has small up/down buttons at its right end: click to step by one (Ctrl steps by 10), or drag up and down on them to change the value (Shift is 10× slower).
- Clicking the number itself starts typing with the value selected, as before; dragging the number no longer changes it.
- While typing, the mouse wheel changes the value one step at a time. The right-click value list is unchanged.

### Pixelate: quick settings and no run on load
- A new **Quick settings** section right after 0. Optimize criteria holds the output size (Auto, width × height, keep aspect) and **One palette for all frames**; both are the same settings as steps 4 and 6. The output size controls moved there from the bar under the source.
- With **Auto optimize on load** off (the default), loading a source no longer runs anything: the checked presets wait as 'Not run' tiles until you press Clean up, Auto optimize or a tile's 'Run this preset only'.
- A tile you rerun with Clean up counts as picked right away, as if you had clicked it.

### AI chat: automatic prompt switch
- Drawing settings have **Automatic prompt** (on by default). Turn it off to send your chat message to Codex image generation exactly as written, with attached images in order.
- With it off, the size check, style reference and animation planning are skipped and the single generated image is converted to pixel art as is.
- A new AI tool `edit_skin` renames, reorders, deletes or converts existing skins (part-only ↔ group skin) in one undo step.

### Smaller window and panel fixes
- The effects window keeps the same height when you add or pick effects: common and effect settings scroll inside one fixed area, which shrinks on short screens so OK and Cancel stay visible.
- Dialogs no longer open taller than the screen's work area; longer content scrolls and the buttons stay visible.
- In the color panel, **Color** and **Recent colors** can each be folded from their headers, like Layer colors.
- Right-clicking the preview's zoom button (Fit/1×/2×/4×) opens a zoom list instead of stepping back.

## v1.14.102 (2026-11-07)
### Linux version
- Chickxel now ships for Linux as `Chickxel-linux-x64.zip` and `Chickxel-linux-arm64.zip`: unzip and run `Chickxel`, no warning on first launch.
- The terminal installer (`curl … install.sh | sh`) now also works on Linux: it installs to `~/.local/share/Chickxel` without sudo and adds Chickxel to the applications menu.
- Linux installs update themselves like Windows and macOS: the app downloads and verifies the new version, replaces the executable and restarts.
- The website picks the Linux file for your CPU on its download button and shows Linux steps on the download page.

## v1.14.101 (2026-11-07)
### Convert to palette colors: color matching rules
- A new Color matching group offers Nearest color (with RGB, OKLab or CIEDE2000 distance), Brightness order, Palette order, Hue first and Lightness only.
- Brightness order and Palette order rank the picture's colors by lightness and spread them over the palette sorted by lightness or in its listed order, so light and dark areas keep their structure.
- Every rule works with ordered dithering, the preview updates live, and the last rule is remembered.

### F1 help: hover box and finer targets
- In F1 help mode a yellow box shows which control a click will open.
- Tool settings options (such as Pixel perfect), the color panel, the palette panel, the preview, the timeline and the status bar now open the matching heading, table row or list item and briefly outline it.

### Account name and picture as one unit
- The profile picture and name now appear together wherever an account or author is shown: account button and menu, account window, asset manager and store, Effect Maker, gallery upload, asset publishing and import prompts.
- The website uses the same combined picture and name in gallery and asset cards, post pages, profiles, the account menu and admin reports.

### Preferences: reset settings and mouse buttons 4/5
- General has a Reset settings button that restores default settings and shortcuts after confirmation. Recent files, window layout, palettes, Pixelate presets, script trust and accounts are kept.
- Shortcuts can be bound to mouse buttons 4 and 5 (back/forward), with modifier keys if needed. Left, right and middle buttons and the wheel cannot be bound.

### Palette panel scroll bar no longer covers buttons
- When the palette list scrolls, room is kept for the scroll bar so the palette menu buttons and the last swatches stay visible.

## v1.14.100 (2026-11-07)
### Target help (F1) points at the exact section
- In target help, clicking a control now opens its guide page scrolled to the matching heading, table row or list item, briefly outlined in yellow (for example Pixel perfect in Tool settings opens the Pencil page at Pixel perfect).
- Tool settings, the color picker (mode tabs, picker area, alpha bar, input fields, HEX, recent colors, layer colors), the palette panel (primary/secondary, palette header, menu button, swatches, New palette), the preview, the timeline areas and the status bar cells each open their own section.
- While choosing, a yellow box outlines the control that a click would open help for.

### Gallery: share the editable project file
- File > Upload to Gallery can now attach the editable `.chickxel` project alongside the PNG or GIF image. The option is off by default.
- The shared copy leaves out local folder paths such as the export folder; script effect source code is included, and people who open the project are asked before scripts run.
- Gallery posts offer separate download buttons for the image and, when attached, the `.chickxel` file (up to 8 MiB).

### Autosave defaults to off
- New settings start with autosave disabled; save manually or enable it under Preferences.
- Existing settings that explicitly enabled autosave remain enabled.

### AI animations and live conversion preview
- In Auto mode, Codex draws animation frames for an animated GIF; Chickxel assembles the GIF, reads its frames, and converts them together with one pixel grid and palette. The Generate mode still offers sprite-sheet and per-frame methods.
- While AI image-to-pixel optimization runs, chat shows a small live preview of the current best converted frame; the preview disappears when the result is inserted, cancelled, or fails.

### Pivot and part position from the current frame on
- The pivot tool's "Current frame only" check is now "From current frame on": turning it on keeps the pivot (and a part's position) apart from this frame to the last frame, and changing the pivot then moves this frame and every later frame by the same amount while earlier frames stay put. Turning it off clears it from this frame to the end.
- Moving a part in Layer size mode (Ctrl+Shift+C) without resizing it now moves it from the current frame to the end only; its pivot follows the part, and the check turns on by itself. Resizing still applies to every frame, and moving pixels with Ctrl-drag does not change the position or pivot.
- Permanently applying an effect that moves the drawing with "Move pivot along" on (Shake, Bob, script effects reporting `ctx.movePivot`) to a part now moves the part's position frame by frame instead of baking the movement into its pixels, so the pivot follows and the part does not have to grow.
- Frame-by-frame part positions are saved in the project, kept through undo history, duplicating frames and layers, merging, and canvas resize, flip and rotate.
- Canvas size (Ctrl+Alt+C) and Layer size (Ctrl+Shift+C) modes now show the pivot where it will land, moving it with the image as you drag. Applying Layer size to a normal layer now moves the frame pivots (default and per-frame) along with the moved or scaled image.

### Layer colors in the color panel
- Below Recent colors, a new "Layer colors" list shows every color used in the selected layer across all frames, most used first (a group shows its parts, a part its shown skin; transparent pixels are skipped).
- Click a swatch for the primary color, right-click for the secondary. Click the header to collapse or expand it; the state is remembered.
- Long lists scroll within five rows, and at most 1024 colors are shown with the total count next to the title.

### Developer profiles in installed assets and effects
- Installed assets and the Effect Maker info header show the published author's name and profile image; unpublished local assets keep the default person icon.
- Effect selection tiles show the published author's image and shorten names that do not fit with an ellipsis. Bundled Chickxel effects use the site's Chickxel image.

### Dodge/burn color modes
- The Dodge/burn tool settings have a new Mode list: Hue shift, Lightness only, HSV value, Mix white/black and Saturation.
- Hue shift is the new default: it changes perceived lightness while turning the hue a little toward yellow when lightening and toward blue/purple when darkening, the usual pixel-art shading. Grays stay neutral.
- Lightness only keeps the hue, HSV value is the previous behavior, Mix white/black blends each channel toward white or black, and Saturation makes colors more vivid (left button) or duller (right button) while keeping lightness and hue.

## v1.14.99 (2026-11-06)
### Pixelate: animated GIFs split into frames
- Dropping, browsing, pasting a file path, or right-clicking a GIF (also animated PNG/WebP) in Pixelate AI image now decodes every frame the same way as dropping it on the canvas, including the prompt for more than 300 frames.
- The frames are tiled one per cell into a near-square grid and Frames switches to that grid, so each source frame becomes one result frame. Replacing it with a single image restores the remembered frame split.
- Pixelate current layer uses the same grid instead of one long row, so layers with more than 64 frames or very wide strips no longer split wrongly or fail.

## v1.14.98 (2026-11-06)
### Effects: predictable ownership and remote updates
- Received effects are read-only in Effect Maker until copied to My Assets; own published effects retain their account-linked package ID.
- Downloading a higher store version replaces even unpublished local changes in the linked effect, keeps its local ID and favorite, and removes duplicate linked entries. Equal or older versions do not roll it back.
- Effect lists show the author's name and a small locally cached profile image when the catalog provides a same-site avatar URL; otherwise they use a vector user icon. Effects already embedded in projects remain unchanged.

## v1.14.97 (2026-11-06)
### Localized update notes
- The in-app update dialog now uses a `CHANGELOG.<language>.md` release asset when one exists for the selected UI language, falling back to English for missing versions.
- Releases upload available language-specific changelog files alongside English and Korean; old releases without English sections retain their Korean fallback.

### AI MCP connection diagnostics
- When Claude cannot list Chickxel tools, the status window and chat now show the recent MCP HTTP request methods, protocol steps, response codes, and server exception types without exposing request bodies or tokens.
- The guidance distinguishes requests that never reached Chickxel (where proxy, loopback, VPN, or security software may intervene) from rejected authorization and initialization responses; it no longer assumes an outdated CLI.

### AI chat: center the window on open
- AI Status and Settings now offers Open in center next to Don't show again; it is enabled by default and remembers the choice.
- Opening AI chat centers it on the editor, including when an existing chat window is brought forward. Turn it off to keep the last window position.

## v1.14.96 (2026-11-06)

### Number fields: pointer shows whether dragging or typing
- Hovering over a number field shows the horizontal drag cursor even directly over the digits, not only its border.
- Clicking without dragging enters text editing and switches to the text cursor; leaving the field restores the drag cursor.
- The numeric field's right-click preset list uses the ordinary arrow cursor when hovering over and choosing entries.

## v1.14.95 (2026-11-05)
### Pixelate: unlimited optimization budgets
- Set the trial count or time limit to 0 to remove that limit; both fields now accept 0 and offer it as a preset.
- An unlimited trial count also works when optimizing the grid first. Progress shows "unlimited" instead of a zero trial budget.

## v1.14.94 (2026-11-05)
### Pixelate: longer built-in preset time budget
- Built-in presets now start with a 300-second optimization limit instead of 120 seconds; Quick Check keeps its 30-second limit.
- Saved built-in presets still at the former 120-second default are updated once. Other saved limits and custom presets remain unchanged.

### Image previews: finer zoom and an exact-fit button
- The enlarged Pixelate comparison and the editor's enlarged preview now zoom in smaller steps: 1×, 1.25×, 1.5×, 1.75×, then 2×. Dragging and wheel zoom keep the image point under the pointer.
- Next to Grid in the Pixelate enlarged view, Fit image scales both panes equally to fill the available width or height without stretching; double-click still restores the initial integer fit.

### Number fields: enter arithmetic
- Integer and decimal fields accept addition, subtraction, multiplication and division expressions such as `256*2`, then display the computed value.
- Integer results truncate fractional remainders toward zero. Invalid expressions, overflow and division by zero leave the preceding value unchanged.

### Pixelate: continue from a budget-stopped result
- A yellow icon next to the outer optimization graph appears for the selected candidate when it stops at the time or trial limit. Click it to start a fresh budget from that candidate's best settings.
- Only that candidate is replaced; other candidates stay. Past trials are not cached across runs, and the new graph and result describe the new run.

## v1.14.93 (2026-11-05)
### Projects: open saved files by double-clicking
- Windows registers `.chickxel` with the portable executable when it starts; the macOS app bundle declares the project document type.
- Double-clicking a project opens it in the running editor when possible, or starts Chickxel and opens it in a document tab.
### Help: choose a screen area with F1
- F1 changes the pointer to help mode; clicking a toolbar control or editor area opens the matching guide page without activating that control. Esc, F1 and right-click cancel the mode.
- The guide scrolls to the chosen tool's row or view control's illustration. The Help menu still opens the full searchable user guide.

## v1.14.92 (2026-11-04)
### Effects: later effects' pivot follows the move
- Each effect has a new Move pivot along check in its Later effects row (on by default, in the Effects window and the Tool settings effect section). When an effect moves the image this frame, effects after it in the list, such as Rotate or Squash, turn around the moved pivot.
- The row only shows for effects that report their movement: the official Shake and Bob (1.0.2) and script effects that call the new `ctx.movePivot(dx, dy)`.
- Effects whose code calls `ctx.movePivot` get the `pivot-move` tag automatically when published. The AI tools add_effect and set_effect take move_pivot.
### Effects: images moved far are no longer cut off
- When an effect reports its movement, that frame is drawn in an area widened by the distance, so a ball following a long path stays whole, and baking grows the part to fit.
- Effect Maker's Check suggests reporting the move when the result moved but the code has no `ctx.movePivot`.
- In the part view with Effects on, the part is shown as it appears in the frame (part and group effects, at the moved spot), and the pivot mark sits where the effect moved it, the center later effects really turn around.
### Effects: Keep the end look also covers unlinked cels after the range
- Keep the end look now applies to every cel after the range, and its row is renamed Cels after the range.
- Cels linked to the range's last cel still match it pixel for pixel. Cels that aren't linked (a different drawing) are placed where the effect moved the image at the end of the range, and later effects' pivot follows (effects that report their movement only).
- Effects that move along another layer, such as a path layer, measure that move in the same area as the range's last frame, so even a small part stays where the range ended.
- The timeline tail continues over unlinked cels, fainter. Unlinking bakes the held look into cels that showed it, except for move-only held ends, which keep the plain drawing so it isn't moved twice.
### Effects: Expand canvas per effect
- The single Expand canvas check in the Effects window's common settings is replaced by an Apply: expand canvas check on each effect (on by default; effects in older files read as on).
- Check and Bake measure only the effects with it on; the others are cut at the canvas, and the part that would be cut is faded in the preview.
- The AI tools add_effect and set_effect take expand_canvas.
### Script effects: settings shown only when they apply, new declaration keys
- A setting with `when: { facing: "rotate" }` shows only while an earlier choice or bool setting has that value. Hidden values are kept and still readable as `s.key`.
- New declaration keys `repeat`, `repeatCount` and `movePivot` set the repeat and Move pivot along of newly added effects.
- Effect Maker's preview settings show the same rows in the same order as the Tool settings dock, and Set as default also writes easing, repeat and Move pivot along into the declaration.
### Pivot: per-frame part pivots
- With a part selected, the Pivot tool shows Current frame only. Turn it on to give that part a different pivot on the current frame only.
- The timeline cell gets an orange diamond in its top-left corner. The pivot is used by effects and by the part atlas export, and follows saving, undo, frame duplication, part resizing and merging.
### Linked cels: based on the clicked cel, also on group rows
- Link cels now takes the drawing of the cel you clicked (dark blue border). The other selected cels have a light blue fill and a border around each block.
- Linking cels on a group row links the same frames in each of its parts, and the group row shows the chain and bar too.
- A new skin starts with the links of the skin it came from.
### Skins: an empty cel stays empty instead of borrowing the first skin
- A cel left empty on a skin other than the first now shows nothing. It no longer borrows the first skin's drawing, on the canvas, preview, timeline, skin cards or in exports.
- Drawing on such a cel starts from a blank cel. Part-only skins follow the same rule.
- The export option that baked borrowed cels under the skin's name is gone, since there are no borrowed cels left. Existing files open as they are, so skins that relied on borrowing show those cels empty.
### Timeline: thumbnails, cell size, adding several frames at once
- Cell thumbnails show the editable drawing without effects, zoomed to the area the layer paints (part areas for group rows, the part size for parts). Skin manager, skin picker and merge thumbnails look the same.
- The button at the right end of the title bar turns frame thumbnails off, making cells narrow and short so many more fit (cells with a drawing show a dot).
- Drag the border between the name column and the frames to resize the name column (double-click restores it). Both are remembered.
- Hold the add button in the next-frame cell and drag right to add as many frames as the cells you cover (Esc cancels, one undo step).
### View: canvas effects toggle, Space to play, preview tab
- The Effects button on the top bar (View menu, Ctrl+Shift+E) turns effects off on the canvas so it shows the editable drawing. Preview, timeline and export are unchanged.
- A short tap on Space plays or pauses the preview. Holding Space and dragging still pans.
- The button at the end of the preview title opens the preview as a tab on the side you aren't editing, with wheel zoom and drag to pan.
- In split view the last tab of a side can also move to the other side, which merges the view back into one. Drag the bar between the preview and Tool settings to share the height.
### Layer and canvas size modes, skins for normal layers
- Layer size mode (Ctrl+Shift+C) zooms to the layer's area, and its handles work like canvas size mode: a plain drag changes only the layer area, Ctrl(⌘)+drag resizes the drawing too.
- In both modes, holding Ctrl turns the border and handles yellow to show that the drawing will be resized.
- Right-click a normal layer, Add skin (turn into group) puts the layer into a new group as a part and adds a new skin (empty or a copy of the drawing).
### Tool settings and publishing
- Click the Tool settings title to fold the whole section; the selected effect's settings have their own Effect title and fold separately.
- The gradient editor fits narrow docks.
- The publish button shows the upload progress and then Checking on the server…, and can't be pressed again meanwhile.

## v1.14.91 (2026-11-03)
### Timeline: copy cels as an image, exactly as shown
- The cel right-click menu has 'Copy cels (as image with effects)' and 'Copy frame N as shown'. Both put a canvas-sized PNG on the system clipboard, ready to paste into other apps or onto the canvas.
- Copy cels with effects takes only the selected cels of the clicked frame (group rows mean their parts), with layer and group effects and opacity applied.
- Copy frame as shown is the whole frame with every visible layer in the current outfit, the same as the preview's 'Copy image'.
### Preview: click for a large preview window
- Click the preview picture at the top right to open it in a separate window. Resize the window and the picture scales with it in whole-number steps.
- Playback, background and outfit follow the preview. In the window, Space plays or pauses, Esc closes it, and the right-click menu (copy, save, GIF) works the same.
- In the window, the mouse wheel zooms around the pointer (1–64×), dragging moves the picture, and a double-click or 0 fits it to the window again.
- Fixed: with a large preview zoom the picture spilled over the play, zoom and background buttons below it and blocked their clicks; it now stays inside its area.
### Timeline: hold Shift while dragging to move layers into or out of groups
- Press Shift while dragging a layer name to move it into or out of a group instead of reordering. A blue line marks the drop spot, the target group's name cell is highlighted, and releasing Shift goes back to reordering.
- Drop on another group's row or one of its part rows to make the layer a part of that group; drop a part on a row outside its group (or the upper half of its own group's row) to turn it back into a normal layer.
- Drawings stay at the same spot on the canvas. A normal layer becomes a part sized to wrap its drawings in every frame (including off-canvas pixels), keeping links and effects.
- Moving a part out of its group or into another group keeps only the skin shown now, so Chickxel asks first if other skins have drawings. It is one undo step.
### Tool settings: edit the selected effect right below the tool settings
- Click one effect row in the timeline (for example Outline) and its settings appear at the bottom of the Tool settings dock: the same color, number, slider and choice fields as in the Effects window, plus speed and repeat for animated effects.
- Changes go into the document at once and show on the canvas. Changes made in quick succession (dragging a slider or a color) are one undo step.
- Frame range, clipping, script editing and baking stay in the Effects window; the Open in Effects… button opens it with that effect selected.
- The section hides when you select something else in the timeline or select several effects. If a script effect can't run, the reason is shown above its settings.
### Tool settings: every section folds
- Each section in Tool settings (Brush, Options, Symmetry drawing, the effect section and the rest) has an arrow at the right of its title. Click the title to fold the section and click again to unfold it.
- Folding and unfolding slide smoothly, and the arrow turns with the section.
### Linked cels: several frames share one drawing
- Select cels across frames in the timeline (drag, or Ctrl/⌘+click to add cels that aren't next to each other) and right-click Link cels: in each layer the selected cels share one drawing. If one of them is already linked, the others join that link; otherwise they take the drawing of the first cel that has pixels (empty cels too). Edit any of them and every linked cel changes.
- Frames added by Extend frames in the Effects window are now linked to the frame they came from, so you fix the character once even when effects start on different frames. Duplicate frame (including copying the last frame) also puts linked cels into their link and copies only cels that aren't linked.
- Linked cels show a chain icon, and a bar under the cels joins neighbours in the same link. Each new link gets the next color not yet used in that row, in the order you link them (blue, orange, green, pink…), and keeps it when saved. Unlink cels gives each selected cel its own copy; Delete on a linked cel clears the drawing but keeps the link, while pasting or copying the previous frame into a cel takes only that cel out of the link.
- The AI can link and unlink cels and recolor links (link_cels, unlink_cels, set_link_color), and get_document lists each layer's links.
- Links survive undo, moving cels in the same row, canvas and layer resizes, and saving. Linked cels are still written as separate images, so older versions open them as ordinary cels.
### Effects: linked cels after the range can keep the effect's end look
- Animated effects have a new Keep the end look check (Effects window and the Tool settings effect section). When it is on, a cel after the effect's range that is linked to the range's last cel looks exactly like that last frame, for example the ball of a throw stays where it landed.
- It reuses everything the last frame saw (progress, pivot, other frames, other layers such as a collision layer, tag), so the result matches the last frame pixel for pixel. Turn the effect off or unlink the cel to see the plain drawing.
- The effect row in the timeline shows a faint tail over those cels. The setting is saved with the effect, and the AI can set it with set_effect (hold_end).

## v1.14.90 (2026-11-03)
### Layer size mode (Ctrl+Shift+C): resize one layer without touching the canvas
- Select a layer and press Ctrl+Shift+C (or Edit > Layer size…) to stretch, shrink or move just that layer. The canvas and the other layers stay as they are.
- It works like canvas size mode: drag a handle to resize (corner + Shift keeps the ratio, Alt keeps the center), drag inside or use the arrow keys to move, or type the width, height and position in Tool settings.
- A normal layer starts at the box around its drawing in every frame; a part starts at its part area. Enter applies to every frame of the layer in one undo step, Esc cancels.
- Pixels pushed off the canvas are kept, like with the Move tool. Parts get the new position and size for every skin, with the 9-slice border scaled to match.

## v1.14.89 (2026-11-03)
### Pixelate: optimization info sits next to the score graph in the enlarged view
- In the enlarged view's top bar, the optimization text (runs, score, tries, time) now starts right after the score graph instead of floating in the middle of the bar.
- Long text still ends with an ellipsis and shows in full in a tooltip.
### Pixelate: background removal is off by default
- The settings you start from and every built-in preset now keep the background (Background: Keep). Turn removal on with the eraser button under the source or in 1. Background.
- Existing presets that used Auto (the old default) switch to Keep once. Presets set to Pick color stay as they are.

## v1.14.88 (2026-11-03)
### Effects window: long setting names no longer push the settings off the panel
- A script effect with a long setting name (for example "End image (frame in the range, 0 = last)") widened the name column of every row, so sliders, number fields, the frame range and the clip checkbox were cut off on the right.
- Setting names now wrap onto more lines past a fixed width, and script sliders are a little shorter, so every control fits in the panel.
### Guide: brought up to date
- The website guide and the F1 help now cover the Effect Maker (new page), the Chickxel account and gallery upload, the new project dialog, the text and move tools, preview motion, multi-frame effects and the current asset manager and publishing flow.
- Every guide screenshot was retaken from the current app.

## v1.14.87 (2026-11-03)
### Effect Maker: set how the preview chick moves, frame by frame
- A settings button next to Frames opens Preview motion. Pick None, Right, Left, Up or Down (1 px per frame), or Custom to type an X/Y offset for every preview frame. It is saved in the source as `previewMotion`.
- The preview, Check, the AI preview and the upload preview all place the chick at those offsets, and `ctx.frameSource` returns the moved frames, so afterimages and trails can be seen.
- The hidden rule that moved the chick 1 px right for every effect reading other frames is gone. Previews only move when `previewMotion` says so.
- The official Afterimage effect (1.0.2) declares `previewMotion: "right"`, so its preview looks the same. Installed copies update automatically.

## v1.14.86 (2026-11-03)
### Effect Maker: the list no longer locks up with uploaded effects that aren't on this computer
- When you were signed in and had uploaded effects not installed on this computer (the gray rows with a download button), the Effect Maker could show an "InvalidCastException: Specified cast is not valid" error. After that, clicking another effect in the list didn't open it.
- This was a bug in the app's list, not in your effect's code. The list now skips those rows when it looks for an effect, so opening, saving and switching effects work again.
### Effect Maker: shrinks to a small preview while you edit the scene in the main editor
- "Edit in main editor" in the preview scene now turns the Effect Maker into a small preview window in the top-right corner of the main editor, so it no longer covers the canvas. The main editor gets the focus.
- The small preview updates as you edit the scene. Click it (or its expand button) to bring the Effect Maker back to its old size and place; closing the scene tab does the same.
### Publish Online: the package page opens only when you ask
- After an upload, the browser no longer opens the package page by itself. The "Uploaded" message now has an Open website button next to OK; click it if you want to see the page.
- OK (and Enter or Esc) just closes the message.
### Script effects: morphs and other effects that use several frames
- New `ctx.rangeStart` and `ctx.rangeEnd` give the first and last frame numbers of the effect's range. `ctx.frameTag` gives the name of the frame tag the current frame is in ("" if none).
- New `ctx.matchPixels(a, b)` pairs the opaque pixels of two images (`{ count, data }`, `[ax, ay, bx, by]` per pair; pass `"color"` to pair by brightness). It runs on the fast path, and `ctx.frameSource` does too now.
- Effects that read other frames with `ctx.frameSource` now also draw on frames without a cel. Put images on only the first and last frames, apply a morph over the range, and the frames in between fill in.
- The Effect Maker has an End chick picker (declaration `previewEndChick`). The preview, Check and the upload preview then show that chick on the last frame, so morphs can be seen and checked before saving.
- Effects that read other frames always carry the `frame-reference` catalog tag when published, like `layer-reference` for effects that read other layers. The effect rules and the Effect Maker AI explain how to write a morph.

## v1.14.85 (2026-11-03)
### Pixelate: a fixed output size splits the source into that many cells
- With the output size fixed (for example 64×64), the source is now divided into that many cells. With the default 1 px margin, the long side becomes 62 cells. Before, it kept the detected pixel size and only added margin, so a 1024 px illustration detected at 118 px became a tiny sprite in an empty 64×64 canvas.
- If the detected pixel size is within 2% of the needed one, its boundaries are kept. Cells are never smaller than one source pixel.

## v1.14.84 (2026-11-03)
### Pixelate: the large preview's source matches the selected result
- The Source pane next to the result (and in the enlarged view) now shows the source prepared with the selected result's own background settings. Before, while a preset was optimizing and you watched its running tile, it could show the background removed even though that run kept the background.
- When a result uses background settings no other candidate used yet, the Source pane stays empty for a moment while that source is prepared, instead of showing a different one.

### Pixelate enlarged view: help in an info box, optimization info and score graph in the top bar
- The long help line at the top of the enlarged view no longer gets cut off. It now sits behind an info box (the small "i" button); hover it to read the help, one item per line.
- When you watch a preset that is still optimizing, the middle of the top bar shows its progress (pass, trials, best score), how long it has been running, and the same score graph as next to the Auto optimize button. The graph updates as the run goes on.
- For a finished optimized result, the bar shows its result line (passes, start → best score, trials, seconds, why it stopped) and the score graph of that run.

## v1.14.83 (2026-11-02)
### Canvas size mode shows the whole image and scales it evenly
- In canvas size mode, every part of the image that ends up outside the new canvas is shown faded around it. This includes pixels that were already outside the canvas because the image is bigger than the canvas.
- Changing the image size (Ctrl+drag, or the image width and height boxes) scales the part inside the canvas and the part outside it together, with one ratio based on the canvas. There are no more seams or doubled pixel rows where the two parts meet.
- The preview and the applied result now match. With 9-slice on, the part outside the canvas keeps its pixel size, like the borders.

### Add images from the AI chat as a new layer
- Images in the AI chat (the picture after each answer, generated-art result cards, and images in past chats you reopen) have an **Add as new layer** button.
- It adds the image as a new layer on the current frame, centered on the canvas, and enters transform mode so you can place it and press Enter. With no document open, it opens as a new document in a new tab.
- A short note above the button and the status bar tell you what happened. It doesn't add anything while the AI is working.

## v1.14.82 (2026-11-02)
### Pixelate: background removal on/off in the bar under the source
- "Show background removed" is replaced by a **Remove background** toggle (eraser icon). Off converts without removing the background (the same as Keep background in 1. Background); on uses the last removal method (Auto at first).
- While it's on, the source view shows the image with the background removed, and copying or saving the source from its right-click menu uses that image. Press Clean up to apply the change.
- Replace source and Show grid are now icon buttons too; hover any of them for the name and a short explanation.
- The bar is narrower, so the status text at its end is cut less often, and hovering it shows the whole text.

## v1.14.81 (2026-11-02)
### "Same hue family" comes right after Default in Pixelate
- In the Pixelate window, the built-in preset "Same hue family" now sits right after "Default" in the preset list, so its candidate shows second in the candidate row.
- Existing preset lists are reordered once; your own presets and the other presets keep their places. Restoring default presets uses the same order.

## v1.14.80 (2026-11-02)
### Downloaded script effects run right away
- Script effects installed from the Asset Manager (store downloads and `.chickxel-asset` files) now draw immediately; you no longer have to allow each one in the effects window. Installing is the permission.
- Script effects you installed earlier but never allowed are allowed the next time the app starts. Scripts you chose not to run when opening a project stay blocked until you allow them or install the package again.
- Opening a project that contains scripts you've never seen still asks first.
- Scripts run in an isolated engine with no file, network or .NET access and per-frame time, statement and memory limits.

### Tighter memory limit for script effects
- The memory a script effect may allocate per frame now grows by 6 KB per pixel instead of 16 KB (512×512: 1.75 GB instead of 4.25 GB), so a bad script can grab much less memory on big canvases.
- All built-in effects stay well inside the new limit, even at their maximum settings.

## v1.14.79 (2026-11-02)
### Pixels moved off the canvas are kept
- Normal layers no longer lose pixels that go outside the canvas: moving the layer with the Move tool, dropping a selection past the edge, or pasting an image bigger than the canvas keeps the outside part, and moving it back brings it back.
- With the Move tool, the current layer's outside pixels show faded around the canvas; while dragging, the whole moved image shows, and a floating selection's outside part is faded too.
- Shrinking the canvas keeps the cut-off part, so enlarging it again restores it. The canvas size preview shows outside pixels that will come in.
- The Move tool's Wrap option is now off by default (existing settings are switched off once); turn it on for the old wrap-around behavior.
- Outside pixels are kept up to 4096 px beyond the canvas, are saved in the project and undo history, and follow duplicate, merge down, flip, rotate and resize. Parts still clip to their own box.

### Canvas size in the timeline
- The top-left corner of the timeline now shows the canvas size (for example "Canvas 64×48"). Click it to open canvas size mode, the same as Ctrl+Alt+C.
- The old "Layer \ Frame" label is gone; the size updates as soon as the canvas changes.

## v1.14.78 (2026-11-02)
### Export scale
- The sheet settings in the export window (below Power of two) have a new **Scale** (1–16×). It enlarges the frame sheet and part atlas images by a whole number with nearest neighbor, so pixels stay sharp.
- Pixels Per Unit and 9-slice borders in the Unity `.meta` are multiplied too, so sprites keep their size in Unity (PPU 16 at 3× becomes 48).
- Spacing between cells is in pixels of the scaled result: spacing 1 stays 1 px.
- Single-mode frame sheets are scaled too. The scale is saved in the project and in export presets; the movement test still shows the original size.

## v1.14.77 (2026-11-02)
### Text size really changes, and dragging sets it
- Pixel fonts now draw at any size: a line becomes exactly as tall as the Size value (Galmuri 11 at 8 px is half size). Before, sizes were rounded to whole multiples, so most values looked the same.
- Dragging a new text box picks the size that fits one line into the box height, and the Size box follows.
- Dragging the top or bottom handle resizes the text so all of it fits the new height; the side handles only change the width.
- Text saved in v1.14.76 with a pixel-font size that isn't a whole multiple now draws at that size.

### More built-in fonts
- Added Galmuri 11 Condensed, Galmuri Mono 7/9/11, NeoDunggeunmo, NeoDunggeunmo Code, NeoDunggeunmo Pro, Unifont, Cozette and Spleen 5×8/6×12/8×16.
- NeoDunggeunmo fonts are pixel-shaped TTFs; at size 0 they draw at 16 px, where the dots line up with the pixel grid.
- Korean in fonts without Hangul (Cozette, Spleen) is filled in with Galmuri 11.
- All fonts are free (SIL OFL 1.1, MIT or BSD); text you draw with them needs no credit. Their license texts ship in the app's `Licenses` folder.

### Shorter Tools menu
- The four selection tools are in a Select submenu, which is checked while a selection tool is active.
- Filled shapes, contiguous fill, pixel perfect, the mirror options, right button erases, move wrap, brush size and swap colors are in a Drawing options submenu. Their shortcuts are unchanged.

## v1.14.76 (2026-11-02)
### Type text right on the canvas
- The Text tool works like Aseprite: drag to make a text box (words wrap inside it) or click for one-line text, then type directly on the canvas; the letters appear as real pixels while you type.
- Korean IME composition shows at the caret, and the caret, selection, arrow/Home/End keys, copy/cut/paste, double-click word selection and mouse selection all work on the canvas.
- Eight handles on the dashed frame resize the box (the text rewraps), and dragging the frame moves the text. Esc, Ctrl/Cmd+Enter or clicking outside finishes; one editing session is one undo step.

### Real typography settings
- Tool options now have size, bold, italic, alignment, letter spacing, line spacing, width and height scale, and Smooth (antialiased edges for vector fonts). Changes apply live to the text being edited; the text effect window has the same settings plus the box size.
- Pixel fonts scale by whole steps; vector fonts are drawn crisp by default.

### Add your own fonts
- Add Font… takes .ttf, .otf, .ttc and .bdf files: the font is checked and copied to the app's Fonts folder, and Open Font Folder shows it.
- Projects store only the font name; if a font is missing on another computer the text is drawn in Galmuri11 and the font list shows it as missing. Characters a font doesn't have are filled from Galmuri11.

### Assets are single items, not packages
- Every effect, gradient and effect preset now stands on its own with its author, license and store version; packages are only the file format for moving assets. Importing or downloading a file adds the assets inside one by one.
- The Asset Manager lists My assets and Received assets. Yours (made here, or published under your account, also when signed out) are edited in place; editing a received asset makes your own copy.
- Updates compare each asset with the online store; if you edited your own published asset, you're asked before it is replaced. When an imported asset already exists you choose Replace, Keep both or Skip, optionally for the rest of the file.
- Export… bundles the assets shown in the list with each one's author and store info. Package on/off, roll back to the previous version and the 30-day deleted list are gone; existing installs move to the new layout automatically.

### One-asset packages take one row
- In the Asset Manager's Installed tab, a package with a single asset is now one row: the asset's kind icon and name, with the package version, author and state underneath. Packages with several assets still list their assets below the package row.
- Selecting that row shows the asset preview and description together with the package details, and the package buttons plus Copy to personal assets.

## v1.14.75 (2026-11-02)
### Effects that read another layer run fast
- Script effects using `ctx.layer` or `ctx.layerWithEffects` (collisions, landing on terrain) no longer drop to the slow Jint interpreter: the fast path now reads the chosen layer and handles the usual null checks (`if (!g)`, `g ? g.data : null`, `g === null`).
- The result is the same as before, only faster; the Effect Maker's status no longer warns "running on Jint" for these effects. `ctx.layerEffects` still runs on Jint.

## v1.14.74 (2026-11-02)
### Send messages while the AI is working
- In the AI chat and the Effect Maker AI, Enter and Send now work during a turn: the message waits in a Queued row above the input box and goes out as soon as the current turn ends (also when you stop it).
- Each queued row shows the first line and the image count; its remove button puts the message back into an empty input box. New chat clears the queue.
- A message sent while another AI tab is working is also queued instead of refused.

### The Effect Maker AI uses seeded randomness
- For explosions, debris, particles, sparks, glitches and other random looks, the AI now uses randomness freely and adds a Seed setting: each seed gives a different pattern and the same seed always looks the same.
- Random values come from the seeded `ctx.hash`/`ctx.random`, keyed by stable things like the particle index, so pieces keep their path from frame to frame. The effect-writing guide has the same rule.
- A script setting named `seed` (whole number) now has a dice button beside its number box in the effects window and the Effect Maker: each click picks another seed for a different random look. Official effects with a seed (Explode, Appear, Hologram, Melt, Shake) get it too.

## v1.14.73 (2026-11-02)
### Your published effects follow you to any computer
- The Effect Maker's My effects list now includes installed script effects you published with the current account, marked Published (the package's author ID is your handle).
- Effects you published that aren't on this computer show as gray rows with a download button: it downloads the package from the online list (size and SHA-256 checked), installs it and opens it. Saving and uploading continues the same package as a new version.
- When signed in, the Effect Maker fetches the online list once on open (and when the account changes) to find them.

### The handle field shows when it can't change
- After you publish an asset package the server keeps your handle fixed; the account window now shows the handle field turned off with the reason, and the website's profile page does the same.

## v1.14.72 (2026-11-02)
### The Asset Manager opens on Effects
- The kind filter is now Effects | Gradients (no "All"), and the Asset Manager opens on Effects unless it was opened for gradients. The Store tab uses the same two kinds.
- Opening a package from the website, installing a package file or "Show installed" switches to that package's kind so it is always visible. Packages that can't be read and recently deleted packages show under both kinds.

## v1.14.71 (2026-11-02)
### Open packages from the website straight into Chickxel
- Package pages on chickxel.com now lead with **Open in Chickxel**: Chickxel comes to the front (or starts), opens the Asset Manager's Browse tab with a fresh online list and selects that package, ready for Install. If the Asset Manager is already open, it shows the package there.
- The link carries only the package ID; the package itself always comes from the online list with its size and SHA-256 checked, and nothing installs until you click Install. A package that isn't in the list is reported in the status line.
- Double-clicking a downloaded `.chickxel-asset` file installs it in the Asset Manager, like Import.
- macOS registers the link and file type through the app bundle. On Windows, Chickxel registers the current `Chickxel.exe` for your user each time it starts (no admin rights; moving the exe is picked up on the next start), and a second launch hands the link to the running Chickxel and exits.

## v1.14.70 (2026-11-02)
### Account button in the menu bar, with several accounts to switch between
- The right end of the menu bar has an account button: your account's name (and its profile picture once checked), or "Sign In". It opens the account window, or the account menu once you have signed in.
- You can stay signed in to several accounts. Pick one in the account menu to switch to it (gallery and asset uploads go to that account), or use **Add Another Account…** to sign in to another one while keeping the current one.
- Signing out removes only that account and never switches to another one by itself. The account window also lists the other accounts on this computer, each with Switch and sign-out buttons.
- An account whose session has ended is dropped from the list with a prompt to sign in again. The account you signed in with in earlier versions carries over.

## v1.14.69 (2026-11-01)
### Script effects pick the layer they read from a dropdown
- New script setting type `layer`: the effects window shows a dropdown of the document's layers (top to bottom, as in the timeline), and the Effect Maker lists the preview scene's layers. A saved name that isn't in the document stays in the list marked missing.
- Scripts read the chosen layer with `ctx.layer("key")`, `ctx.layerWithEffects("key")` and `ctx.layerEffects("key")`, using the key of the `layer` setting; they return null (or an empty list) when nothing is chosen or the layer is missing.
- `ctx.layerBelow`, `ctx.layerAbove`, `ctx.layerByName`, their `WithEffects` versions, `ctx.layerEffectsByName` and `ctx.layerEffectsAt` are removed. Scripts that still call them stop with a "not a function" error until they are rewritten with a `layer` setting.
- The chosen layer's name is saved with the effect, so it survives saving, presets, copying effects and inserting from the Effect Maker.

### The Effect Maker AI adds useful settings on its own
- Before writing an effect, the AI decides which settings make it useful and adds them without being asked: the anchor (pivot, center or the source's bounds), direction, speed and easing, looping, range, offsets, colors and size, and a `layer` setting for effects that read another layer.
- It keeps them to a handful with defaults that look good on the preview chick, and names the settings it added in its reply. The effect-writing guide has the same rule.

### Uploaded previews can hide the preview scene's layers
- Effects with a preview scene now also upload the preview with the scene's layers hidden, with and without the effect, at the same size as the normal preview. The effect still reacts to the hidden layers; the website uses them for its "hide helper layers" toggle.
- Exported and published packages carry them as `previews/<name>.solo.png` and `previews/<name>.solo.original.png`. A custom preview image gets none, like the before-effect image.

## v1.14.68 (2026-11-01)
### Start a new project from the clipboard image
- When the clipboard holds an image, the New project window shows it with **Paste the clipboard image (W×H)**. Turning it on sets the canvas to the image size and puts the image on the first layer.
- You can still change the size (the image stays at the top left); starting with parts is off while pasting.

## v1.14.67 (2026-11-01)
### No red error line when Claude misnames a tool
- When Claude calls a Chickxel tool without its MCP prefix, Claude Code rejects it ("No such tool available") and Claude calls it again correctly. The AI chat and the Effect Maker AI no longer show that rejected call as a red error line; real tool errors still show.

### Saving over a file another program has open
- Saves that replace an existing file (Save frame as PNG and the other right-click saves, project save, exports) failed with "Access to the path is denied" when another program kept the file open, for example a sync app, Explorer's preview, an image viewer or a game engine. Chickxel now retries briefly and then writes into the existing file.
- If the file is read-only, or the other program doesn't allow changes at all, the message now says so instead of "Access to the path is denied"; the old file is left as it was.

### Temporary titles and free save names for new projects
- Right-click the tab of a never-saved new project and choose **Temporary title…** to name it. The tab and window title show it instead of "New project"; leave it empty to clear it.
- The first time you save a new project, the Save dialog suggests the temporary title as the file name (characters files can't use are removed), or `sprite` without one. If that name already exists in the folder the dialog opens in, it suggests `sprite_1.chickxel`, `sprite_2.chickxel`, and so on.
- When the AI chat draws into a new unsaved project without a temporary title, it gives it a short title in your language (`title` on `new_project`, new tool `set_document_title`).

### Effect Maker preview scene for effects that read other layers
- When a script reads other layers, the Effect Maker shows **Preview scene**: **Edit in main editor** opens the scene (layers around the preview chick, a `ground` layer to start) as a tab in the main editor, where you can draw with every tool; the Effect Maker preview follows your edits.
- The scene is saved with the effect and goes into exported and uploaded packages; Check, the Effect Maker AI and the uploaded preview image all render the effect in the scene.
- New script functions `ctx.layerByName(name)` and `ctx.layerByNameWithEffects(name)` read the nearest layer with that name (e.g. `"ground"`), aligned like `ctx.layerBelow()`.
- Effects that read other layers always carry the `layer-reference` tag; the Publish window keeps it and counts it toward the 8 tags.

### Effect Maker status button and compact preview controls
- The status box is now a button next to **Insert into layer**: green when everything is fine, yellow with warnings only, red with errors. Click it for the details; clicking an error line still jumps to the code.
- Play/pause and "show without effect" are icon buttons on one row with the frame count.

## v1.14.66 (2026-11-01)
### Preview plays the clicked tag, otherwise all frames
- Playing the preview loops only the tag you clicked in the timeline; with no tag selected it plays all frames, even when the current frame is inside a tag.
- Clicking the frame area outside a tag (frame header, cels, effect rows, empty tag row) clears the tag selection. Only the selected tag has a white outline.

### AI picks are remembered; model picker in the Effect Maker AI
- The AI chat and the Effect Maker AI save the AI you pick (Claude or Codex) and its model right away, so the next time either opens it starts with your last choice.
- The Effect Maker AI has a model list next to **Send**. Changing it applies from the next message and keeps the conversation; the AI chat and the Effect Maker AI share the same saved model per AI.

## v1.14.65 (2026-11-01)
### Effects follow gradients on color settings
- The Effect Maker rules (Rules window and AI guide) now recommend picking color settings per pixel with `ctx.color("key", x, y)` (lists: `ctx.colorAt`, `ctx.pairColor`), with a short example, so a color switched to a gradient varies across pixels. The AI does this by default and keeps a flat color only when an effect really needs one solid color.
- The Effect Maker check renders each color setting with a sample gradient (red to green to blue) and lists color settings that still draw one flat color when a gradient is chosen. These are recommendations: they don't change the check result or block upload, and the AI tools `check_effect_maker`, `write_script_effect` and `set_effect_maker_source` report them too.

### Package IDs are set automatically
- Publish Online no longer has a Package ID field. The ID is the package's own ID when the asset comes from a package you uploaded (installed, or a copy of one), otherwise "your-handle.package-name"; the same name updates the same package, and someone else's package uploaded by you becomes your own separate package.
- The top of the Package group says "Uploading as a new package" or "Update <name>: 1.0.0 → 1.0.1", checked online (it says so when it can't connect), and tells you when a package of yours with the same name is being updated. The suggested next version raises the patch number (1.0.0 → 1.0.1).
- The Asset Manager has a **Publish New Version…** button for single-asset packages you uploaded.

### Effect Maker languages for older scripts
- Scripts without `language` now show and edit the UI-language translation in Title and Description when one exists. The labels always show which language you are editing (or "Base (language not set)").
- The Languages window has a **Base language** picker at the top for the language of the title and description written in the source; it is guessed from the text when `language` is missing and written into the source when you click OK.

## v1.14.64 (2026-11-01)
### Publish one asset with languages, tags and a fixed license
- The Publish Online window uploads one asset as its own package; the included-assets checklist is gone. The suggested package ID is "handle.asset-name" (a short hash when the name has no English letters).
- Author ID and display name come from your signed-in Chickxel account and can't be edited. The website field was removed.
- Published packages use a fixed license: CC0 1.0 (anyone may copy, change and use without conditions), with the CC0 legal code as LICENSE.txt.
- **Languages…** sets the package name and short description per language; the Store, the Asset Manager and chickxel.com show them in the viewer's language (script effects are prefilled from their declaration translations). In the language windows, languages that already have text show in green with a check mark.
- Tags are entered as `#neon` chips: Space, Enter or comma adds a tag, X removes it, Backspace in the empty box removes the last one. The Effect Maker's Info group has the same chips, written to the declaration's `tags`.

### Effect Maker follows the UI language
- Title and Description show and edit the UI language: when it differs from the declaration's `language`, they edit that translation (empty if there is none), with the language shown next to the labels.
- Script declarations accept `tags` (up to 8 lowercase English tags) and `language` (the language of the name and description). New scripts start in the UI language and declare it. The Effect Maker AI and the rules guide always set `language`, `description` and 3-6 English tags.
- Official effect packages are now 1.0.1 (their declarations include `language: "ko"`).

## v1.14.63 (2026-11-01)
### Text effect and Text tool
- New **Text** layer effect draws text in one color with a bundled pixel font (Galmuri 7, 9, 11, 11 Bold, 14; SIL OFL 1.1). Settings: multi-line text, font, color (gradients work), position, letter and line spacing, alignment and **Typewriter** (letters appear one by one over the effect range).
- On an empty layer the effect works as a text layer: **Merge Down** or **Bake** turns it into pixels.
- New **Text** tool (T): click the canvas, type, and press Enter (Shift+Enter = new line, Esc = cancel) to add a text layer above the current layer in the primary color and the font chosen in tool settings. Click on existing text to edit it.
- The **Move** tool drags text layers (empty cel with a Text effect) by moving the text itself; the arrow keys nudge it. Each move is one undo step.
- The Dithering tool no longer has a default shortcut (T now selects the Text tool); you can still assign one in Preferences.

### Effects and presets, Store
- The effect type panel in the effects window now has **Effects** and **Presets** tabs. The Effects tab shows every single effect in one grid: the app's effects, followed by script effects you made and effects from installed packages. An **Open Store** button at the bottom opens the Asset Manager's Store filtered to effects. The New script / Open JS file group is gone; make effects in Tools > Effect Maker.
- Saved combinations of effects and values (custom effects/recipes) are now called **presets**. The Presets tab shows only presets and saves new ones with **Save Current Effects as Preset**.
- The Asset Manager's Browse tab is now **Store**, with an **Open on Website** button that opens the chickxel.com assets page (on the tab for the selected kind).
- Script effect color settings can be gradients like the built-in effects (`ctx.color` samples per pixel with the same math; custom bounds supported). New setting types `colorList` and `colorPairs` (add, remove and reorder items, each with its own gradient), `widget: "angle"` / `"point"` and `alpha: false`. Script API additions: a salt argument for `ctx.hash`, `ctx.bayer2`/`ctx.bayer4`, `ctx.hasGradient`, deferred effects (`deferred: true` draws after the other effects, like Afterimage) with `ctx.renderedFrameSource`, and a declared `easing` default. Preset parameters and the AI effect-settings tools work with script effect settings.
- The built-in effects are now official script effects: Outline, Shadow and the other 21 effects come as official packages (`chickxel.effects.<id>`) that the app installs by default and updates when it ships a newer version. They look exactly like before (pixel-identical JavaScript ports) and appear first in the Effects tab, with the common script settings panel. Disabled official effects stay disabled and deleted ones are not reinstalled; **Asset Manager > Restore default effects** brings them back.
- Projects, presets and packages with the old built-in effects open as the matching official script effects with identical pixels and are saved as script effects (older app versions open them as script effects too).
- AI tools list and add the installed script effects by id (for example `outline`); the old built-in type ids still work.
- Script effects can use `Float64Array`/`Int32Array`/`Uint8Array`, `ctx.phase`, `rgbToOklab`/`oklabToRgb`, `motion: false`, `clipsBySource`/`erasesSource`, and their limits (statements, time, memory) now grow with the image size, so effects finish on large canvases; the fast path has no image size cap.
- Projects, presets and packages that carry an earlier version of an official effect script keep running without asking after the official script changes (the app remembers every official script hash it has shipped). On first run the default effect packages install in the background, so the window does not freeze; they appear in the Effects tab when the install finishes, and Restore default effects no longer blocks the window either.
- On/off script settings show their name as the checkbox text, so long names no longer cut off the color and gradient rows. Official effect tiles no longer show the script marker, and packages with only official scripts no longer show the 'allow scripts' note. Package check: a script used by a rejected effect is no longer also reported as an unused script.

### Gradient Pencil and symmetry around the pivot
- Gradient Pencil tool: long-press the Pencil button or press Shift+B. Draws like the pencil (brush, pixel perfect, symmetry, selection, locked layers, right button = eraser), but each painted pixel's color comes from a gradient. In tool settings > Gradient, choose Whole stroke (on release the gradient spans the stroke from start to end by drawn length, with a live preview while drawing) or Repeat (restarts every N px). Pick a gradient preset with the Presets button, reset to black-to-white with Default, or edit the stops inline. Settings are remembered.
- Symmetry drawing has **Around pivot**: mirrors around lines through the pivot (the selected part's pivot, otherwise the current frame's) instead of the canvas center, for every tool that mirrors. The guide lines move with it; also in the Tools menu.
- While symmetry drawing is on, a grey ghost brush cursor shows at each mirrored position so you can see where the mirrored stroke will land.
- The eraser remembers its own brush shape and size, separate from the pencil (the other brush tools keep sharing the pencil's). Both are saved for the next start.
- The eraser has **Strength** (1-100%) and **Channels** (R, G, B) in tool settings. Below 100% each stroke makes pixels more transparent by that much (a pixel is reduced once per stroke; rub again to reduce what is left). With only some channels on, opacity stays and only those color channels are reduced (R alone removes red). The pencil's right-button eraser uses the same settings.

### Effect Maker window (script effects)
- **Tools > Effect Maker…** makes and edits script effects (JavaScript). On the left is the list of effects you made (**Show all** adds copies from packages and the script effects of installed packages) with the title and description fields below, in the middle the code, and on the right the same chick preview that is made when you publish (pick the chick by its picture, play, show without effect) and the status.
- **New script** starts from a short skeleton (one setting and a loop over the pixels). The title, description and preview chick fields write `name`, `description` and `previewChick` into the source's declaration, so one source file stays one effect in any app.
- **Check** runs the install-time source check and then the effect on every sample chick over the preview steps with the default settings, and lists run errors (click to jump to the line) and the slowest step. **Upload…** saves, runs the check and only then opens the publish window with just this effect selected (the preview is made automatically).
- The Preview setting values header has **Reset** (back to the source defaults) and **Set as default** (writes the current values as each setting's default in the source, one undo step).
- The preview can use 2-20 steps (**Frames** next to the play button, `previewFrames` in the declaration); the preview, the check and the uploaded preview use that count. An uploaded preview that would exceed the preview size limit merges pairs of frames (same loop length). A frame strip under the preview shows every step with its number; click one to pause on it.
- Script effects can have their title, description and setting labels in several languages (`translations` in the declaration, **Languages** in the Effect Maker). The effects window, the layer effect list, the Asset Manager and the Effect Maker show the names for the app's UI language. The AI always adds English translations when it writes names in another language.
- **Save** keeps it as a personal script effect (Ctrl+S) and **Insert into layer** adds it with the preview setting values to the end of the main window's current layer (one undo step). An effect opened from an installed package becomes a personal copy when you save it.
- The right-click menu of script tiles in the effects window's Effects tab and the details of personal script effects in the asset manager have **Edit in Effect Maker**.
- A **Rules** button next to "Info" shows the rules for writing an effect and the script API; **Copy** puts the guide (and the current source) on the clipboard to paste into another AI such as ChatGPT on the web.
- An **AI** button next to "Preview" opens an AI panel on the right of the window: describe the effect and the AI (Claude Code or Codex, same login as the AI chat) writes source that follows the rules into the editor and checks it with the preview and Check. Undo in the editor reverts its changes.
- The AI panel can look at the open drawing, its layers, effects and references but can't change them: the in-app MCP server gives the panel its own access key and blocks everything except read tools and editing the Effect Maker source. It can read the source of your other script effects (personal and from installed packages) as a reference ("like my X effect but ..."), and you can attach images as in the AI chat: image files, paste, drag and drop, the current canvas and the current preview frame.

### Script code editor: syntax colors, autocomplete, error underlines
- The Effect Maker and the script editor of the effects window share one code editor: JavaScript syntax colors, line numbers, wavy underlines at errors and description tooltips over names.
- Suggestions appear after `img.`, `ctx.`, `ctx.source.` and `Math.`, after `s.` (the declared setting keys), at key positions of the declaration and setting items, and inside `type: "`, `area: "`, `previewChick: "` and `ctx.color("` (also with Ctrl+Space). While you type a call, a parameter hint shows with the current argument in bold.

### AI makes and saves effects
- AI chat writes script effects for looks the built-in effects can't make (`write_script_effect` - with errors nothing changes and the line and column come back so it can fix them). It reads the API with `get_script_api` first.
- `preview_effects` shows frames of effects on the chick or the layer's own image, and `save_script_effect` saves a layer's script effect as a personal script effect and opens it in the Effect Maker. Publishing online is left to you.
- New AI tools `get_effect_maker_source`, `set_effect_maker_source` and `check_effect_maker` read, replace and check the Effect Maker's source while the window is open. `get_script_api` now returns the rules together with the API.
- New read-only AI tools `list_script_effects` and `get_script_effect_source` list your script effects and return one's source, settings and execution path.

### Script effects read other layers, center and 9-slice
- `ctx.layerBelow()`/`ctx.layerAbove()` (without effects) and `ctx.layerBelowWithEffects()`/`ctx.layerAboveWithEffects()` (with that frame's effects) return the layer directly below/above in the same group and level, aligned to `img` (same size and position), or null. Hidden layers are included. Layers that read each other with effects render deterministically without loops (inside that render, effects that read other layers with effects are skipped one level).
- `ctx.layerEffectsByName(name)` and `ctx.layerEffectsAt(offset)` return the names of the effects enabled on this frame on another layer, so a script can change its look depending on other layers.
- `ctx.center` (center of the effect source) and `ctx.slice` (9-slice border of the canvas or part, or null). `ctx.center` also runs on the fast path.
- Effects that read other layers re-render on the canvas, timeline, effects-window preview and export when a neighbor's pixels, effects, name, order or the border change.

### Effect recipes are not published
- Effects are published as script effects only. The publish window no longer lists effect recipes (combinations of built-in effects) and refuses them, and chickxel.com rejects packages that contain them. Saving recipes with the effects window's save-all-effects for use on your own computer works as before.
- Script declarations can have a short `description` (up to 200 characters); it fills the short description in the publish window.
- **Tools > Presets…** is gone; gradient presets are in the **Asset Manager** (the gradient editor's manage button still opens the presets window).

### Preview chicks and animated previews
- The save custom effect window lets you pick one of 20 preview chicks; script effects name one in the declaration, like `previewChick: "knight"`.
- Previews made for Publish Online and package export are animated PNGs of the effect over 10 steps on that chick (still effects stay one image), with the effect-free original included so chickxel.com can compare before and after.
- The official effect packages (Shiny Pickup, Outlined Drop Shadow, Hit Reaction) are now 1.0.1 with the new previews.

### Re-uploaded versions must be higher
- The publish window won't upload a version that is the same as or lower than the highest version already published (online list and this computer's records), and says why: published versions can't change.

## v1.14.62 (2026-11-01)
### Chickxel account, gallery uploads and asset publishing on chickxel.com
- **Help > Chickxel Account…** signs in with Google, GitHub or Discord in your browser and returns to Chickxel. The window shows your picture, name and handle, lets you change the name and handle, opens your gallery page and signs out. The session is kept in the settings folder (encrypted for your Windows user on Windows).
- **File > Upload to Gallery…** uploads the current frame as PNG or the whole animation as GIF (scale, title, description, tags) to the chickxel.com gallery, with progress and cancel, and opens the picture's page when done.
- **Publish Online…** in the asset manager now uploads the package with your account instead of saving a submission zip for a GitHub form. Your handle is the author ID and the first part of the package ID; problems the server finds are listed under the checks, and the package page opens after uploading. The chosen list preview becomes the first asset's preview.
- The website and the online asset list moved to https://chickxel.com (the list is read from `/api/catalog/index.json`). Packages uploaded by users show "Community" as their review status.
- Each account can store up to 50 MB on chickxel.com; uploads past that, or while the site storage is full, are refused with a message saying so.

### Website: gallery in the menu
- The website menu has **Gallery** (https://chickxel.com/gallery) instead of Key features. Signed-in visitors can upload pixel art there, browse effect and gradient packages under Assets, and like or dislike them.
- The headline now reads "A pixel art editor built for games."

## v1.14.61 (2026-11-01)
### Chickxel moves from MIT to a source-available license
- Chickxel is now under its own source-available license (`LICENSE`). Official releases stay free for anyone, including commercial work, and what you make with Chickxel is yours.
- The source stays public: you can read it, build it and change it for your own use, but you can't redistribute or sell the original or a modified version without permission.
- Contributions can be used and relicensed by the copyright holder. Everything published under MIT (releases up to v1.14.60) stays MIT.
- The About window, the website and `THIRD-PARTY-NOTICES.md` show the new license.

### Checked presets always have a place in the candidate row
- Every preset checked in the auto-optimize settings now shows a tile in the candidate row even before it has run (preset name, "Not run yet"), including before a source image is added. Checking or unchecking a preset adds or removes its tile right away.
- Right-click such a tile and choose **Run only this preset** to optimize just that one; the tile blinks while it runs and becomes its result.

### Preset bar: copy button and clearer colors
- A **Copy** button next to Delete saves the current values as "name copy 1" right after the open preset (then copy 2, 3…; copying a copy counts up from the original name).
- **Save** is now disabled when nothing changed, instead of turning green. **Delete** is red, and **Clean up** is a green icon-only button with its name in the tooltip.

### Gpixel is now Chickxel
- The app, its website and its GitHub repository are renamed to Chickxel: https://1000pro-1997.github.io/Chickxel/ and https://github.com/1000Pro-1997/Chickxel (old github.com links redirect).
- New projects are saved as `.chickxel` and asset packages as `.chickxel-asset`. `.gpixel` projects and `.gpixel-asset` packages still open, import and save as before; **Save As** suggests the `.chickxel` name. Effects saved with `gpixel.effect.` type IDs read as before.
- On first start the `Gpixel` settings folder (settings, installed assets, undo history, trash, chats, logs, and on Windows the Node.js added by the AI installer) moves to `Chickxel`. If an older version is still running, it is copied and the old folder stays.
- Downloads are now `Chickxel-windows-x64.zip` (`Chickxel.exe`) and `Chickxel-macos-*.zip` (`Chickxel.app`). Versions up to 1.14.60 can't find these in their update check, and their online asset list stops loading, so download this version manually once.
- Official catalog assets now have `chickxel.` IDs; ones already installed with `gpixel.` IDs keep working.

### Optimize the pixel grid first, and preview the cell split
- **3. Pixel grid** has a new **Optimize grid fit first** checkbox. When on, Clean up and Auto optimize first try only the grid values (pixel size, size jitter, pixel size source, local correction; offset X·Y for a manual grid) and keep the cell split with the best cell split score, then optimize the other steps on that grid with the normal score. The grid stage uses up to half of the trial and time budget when other steps are optimized too. The checkbox is saved with the preset.
- The cell split score looks only at the source and the cell boundaries, not at the palette or cleanup result. **Cell edge fit** is high when cell boundaries sit on the source's clear color edges and miss none (beyond what random placement would hit), and **Cell color purity** is high when each cell holds only similar colors.
- Next to it, **Preview cells** adds a "Preview cells" candidate, selects it and shows its cell split over the source (grid view on). With the checkbox on it runs only the grid stage; with it off it cleans up once with the values shown.
- Optimizing the grid now also tries **Allowed size jitter** and **Pixel size from**, which used to stay as set.
- While a tile is being optimized, clicking it shows the best result so far in the large preview, source grid and zoom view, and follows it as the best changes. Removing or pinning colors waits until it finishes; when it finishes, its result tile is selected.

### Color decision in the enlarged view
- Left-clicking a result pixel or a source cell in the enlarged view shows a **Color decision** row above the color swatches: how that pixel's color was chosen, step by step, with a swatch and HEX for each — the cell color (by the cell color method) → the palette → any later cleanup step that changed it (remove orphan pixels, fill 1px holes, thin outline, vector redraw and so on), pinned colors and excluded colors.
- Below it are the three palette colors closest to the cell color with their palette color distance and their lightness, chroma and hue difference from the cell color (OKLCh), the chosen one in bold — so you can read, for example, why a light gray cell came out closer to peach than to white (same lightness, only chroma added). When Prefer shade family or dithering picked a color other than the closest, the palette step's name says so.
- Hover a step's name to see the rule it uses; for example, removing orphan pixels takes the most common neighbor color without looking at the source cell color.

### Palette method "Distance grouping"
- **6. Palette** has a new method, **Distance grouping**: colors whose difference, measured with the **Color distance** below (the same distance cells use to pick a palette color), is within the **Group radius** (default 0.04) become one color, and the radius decides the color count.
- With CIEDE2000 as the color distance, colors that look alike are grouped. OKLCH grouping measures lightness, chroma and hue separately and ignores hue for grays, so a light gray could join a peach group of the same lightness and be painted peach. On the sample image, light neutral cells painted with a chromatic color went from 35 of 1845 to none.
- Optimizing the Palette step also tries this method and its radius.

### Auto drawing mode: generate first unless "Current file only"
- In Codex's Auto drawing mode, turning on **Current file only** in the chat draws directly on the current picture; otherwise image generation → pixelate is tried first. Request wording such as exact sizes or "change the hat color" no longer switches the mode.
- If generation fails (no Codex, generation error and so on), the AI draws the same request with pixel tools instead and then reviews the whole picture like a direct-drawing turn. Stopping the generation yourself does not trigger this.

### Keep the palette method while optimizing
- A **Don't optimize** checkbox next to the Palette step's method keeps the method as set when that step is optimized; its other values, such as the OKLCH grouping range, are still tried. The checkbox is saved with the preset.
- OKLCH1000 is no longer a built-in preset. If your list has it, it stays as one of your own presets with its saved values (so **Reset** removes it).
- Dithering has its own **Don't optimize** checkbox, on by default, so optimizing the Palette step no longer switches dithering on: a dither pattern scored well because its average color is close to the source, but zoomed in it showed checkerboards or stray colored dots. Built-in presets now start with no dithering, and existing built-in presets are switched to no dithering once on update.
- **Fidelity** in the score now compares cell by cell by default: each result pixel is compared only with its own source cell's color (the average of the cell's largest group of similar colors, center weighted) using the scoring color distance, so a stray colored dot or a dither pattern costs points in every cell instead of being blended away with its neighbors. **0. Optimize criteria** has the choice (**Cell by cell** / **Blended with neighbors**), the cell color (**Dominant group** / **Cell average**), the group range and **Center weighted**; they are saved with the preset. Scores are stricter than before.

### Pixelate candidate row shows presets, not ranks
- Loading a source now runs each checked preset once with its settings as they are and shows one tile per preset, marked "As set". The ranked 1st/2nd/3rd candidates and the **Candidates** settings (count and what to vary) are gone.
- **Clean up** with values you changed adds the new tile at the front of the row; rerunning an existing preset updates its tile in place.
- The tile that is running gets a slowly blinking yellow border. A new run's tile appears right away and blinks until its result fills it, showing the best result found so far as it improves (refreshed at most five times a second).
- While running, the **Cancel** button is red and stops only the preset that is running; its best result so far stays in its tile and the next preset starts. Right-click it and choose **Cancel all** to stop the remaining presets too.
- Right-clicking a frame in the source view offers **Copy frame N** and **Save frame N as PNG…** (the frame as shown, with the background removed if that view is on), above the whole-image copy and save. The source view's right-click menu did not open before; it does now.
- Hovering a candidate tile now shows its full name, how it ended and its score (for example "Optimized (72.4)"), colors and size, and the pixel size above the score breakdown.

### Pixelate candidates drive the settings panel
- Clicking a candidate tile loads its settings on the left, including its preset, Optimize checkboxes, optimize criteria and whether the output size is automatic. If you have edits that have not been run yet, you are asked whether to save them first.
- **Clean up** now reruns only the selected preset's tile and keeps the other candidates instead of replacing the row with ranked results. An unchanged saved preset behaves like **Rerun only this preset**.
- Running unsaved edits adds a separate "Name (modified)" tile and leaves the saved preset unchanged. A preset with no Optimize checkboxes runs once as set and is marked "As set".

### Native-resolution pixel art and image-specific grid values
- Pixel art saved at its own resolution (one dot = one pixel) or at 2×, with noise or JPEG artifacts pushing it past 256 colors, now gets 1 px or 2 px cells. Before, auto detection only tried 3 px and up and blurred such art into blocks several times too large.
- Presets no longer save **Add to auto pixel size** or the manual grid's start X/Y, which only fit the image they were measured on. Values written there by earlier optimizations (up to +45 px) are removed once on update, and reopening the window no longer carries them over to a new image.
- Pixel art with cells of about 3 px is no longer squashed into blocks (for example about 85×195 instead of 11×20). The color-edge estimate now counts the smallest 3 px candidate, and when choosing between estimates a value is only taken as a multiple of another up to 4×, not 10×.

### Auto Optimize Settings Main button and Reset, resizable color swatches
- The AI conversion preset is now chosen with a rounded **Main** button on each row; the chosen one is green.
- A red **Reset** button next to **Close settings** asks for confirmation, then restores the preset list, checkboxes, main preset, preset values (including values written by optimization) and **Auto optimize on load** to their first-install state. Presets you created are deleted.
- The color swatches in the preview and the enlarged view start at no more than half the panel height; drag the short grip above them up or down to resize (remembered separately for each view), or double-click it to restore half.

### AI pixel size and reference conversion
- When the user does not specify a pixel size, Codex chooses a logical square sprite size in English before generation, from the attached reference or the subject description. An explicitly requested size or enabled fixed-result setting takes precedence.
- The generation prompt starts with the selected size and repeats it in the style, composition and pixel-grid rules; sprite sheets apply that size per frame.
- Codex Auto also converts attached-image requests with an explicit size; the prompt preserves the reference subject and pose.

### Representative preset for AI conversion
- Select one representative preset in Auto Optimize Settings; Same hue family (OKLCH 20) is the initial choice, independent of the presets checked for batch optimization. If OKLCH1000 was your representative because it was the old default, it moves to Same hue family (OKLCH 20).
- AI-generated images use that preset's saved conversion settings, optimization sections, budget and scoring criteria; an explicit output-size target still takes precedence.

### AI chat prompts, choices, and notifications
- Image generation adds a collapsed card showing the request; expand it to inspect the exact prompt sent to Codex, including after reopening a chat.
- When the AI needs a decision, choose one of its options, type another answer, or cancel directly above the chat input. Cancelling never silently selects an option.
- If generated art is larger than the open canvas, choose to expand the canvas or position a crop in a preview before insertion. Cancelling leaves the document unchanged.
- AI questions and finished turns send system notifications on Windows and macOS when notifications are available.

## v1.14.60 (2026-10-30)
### Edit and apply sprite-sheet frames
- The source preview shows numbered frame boundaries. Drag a frame to move it or an edge or corner to resize it; the edited regions feed into the next pixel cleanup and can be saved in presets.
- A source image is split once when loaded or replaced. Changing the split mode or grid dimensions leaves the current frames in place until **Apply frame split** is clicked; dragging a frame boundary applies it immediately.

### Pixel grids and target-color scoring
- Pixel grids are now fitted independently for every frame, including fixed output sizes and scale factors. The separate per-frame detection checkbox is gone.
- Setting a target color count penalizes results with more colors than the target by how far they go over it. Next to the target, a new **Strict** checkbox (off by default) also penalizes results with fewer colors than the target; with it off, fewer colors are not penalized. An exact match has no color-count penalty; Auto still ignores color count in scoring.

### Auto optimization on source load
- Auto optimization after loading, pasting, dropping or replacing a source image is off by default, including when upgrading existing settings.
- Turn **Auto optimize on load** on to run it after the first candidates finish for future source images; the choice is remembered.

## v1.14.59 (2026-10-29)
### Chat images and message copying
- Click an image chip in a chat message to enlarge it and use the visible **Copy image** or **Save image** buttons; right-clicking the chip also offers those actions. Older conversations retain only their saved preview size.
- Sent image chips now prioritize image actions over the text-selection menu on right-click. **Copy image** in generated-image and chip menus now copies even when no status callback is installed, before the image view can be replaced.
- Every sent message now has a copy-text button below its bubble, including older messages. It copies the words without image-chip tokens; edit and delete remain available only on the latest message.

### One preset list for Clean Up as Pixels and Auto optimize
- Clean Up as Pixels presets and Auto optimize presets are now one list, pinned at the top of the settings with Save, Rename, Delete and a new Clean up button. Your old presets move to the end of the list.
- Each step (Background, Pixel grid, Cell color, Palette, Cleanup) has an Optimize checkbox, and the new "0. Optimize criteria" section holds the budget and scoring; both are saved with the preset.
- Choosing a preset or changing a value no longer re-runs the cleanup; only Clean up does. The Save button turns red when there are unsaved changes and green when everything is saved, and switching away from unsaved changes asks whether to save.
- The Auto optimize settings window now only picks which presets run, plus the history. The Auto optimize tab in Tools > Presets is gone.
- Optimizing writes the best values found into the preset that was optimized (Clean up: the chosen preset; Auto optimize: each checked preset), so you can turn Optimize off and fine-tune from there. If that preset is open, the settings on the left follow the best result live. Revert restores the presets as well.
- Clean up with Optimize on shows the run's trials as ranked candidates (#1 is the optimized result) instead of a single preset tile.
- Optimizing a step now tries everything in it: the Palette step switches freely between k-means, median cut, OKLCH grouping and keep original colors (and the existing palette you started from), and tunes OKLCH grouping's L, C and H ranges; the Cleanup step also tries the outline-fit modes. Settings that belong to one palette method change only in trials that use it.
- "0. Optimize criteria" has a Target colors setting: results with more colors than the target have their whole score multiplied by (1 − Color count weight × extra colors ÷ target), so with the default weight 0.5 and a target of 16, 32 colors lose half the score and 48 or more score 0; fewer colors are not penalized, and Auto (the default) leaves the color count out of the score.
- Keep original colors no longer fails on large sprite sheets (it counted colors through a one-row image wider than the 16384-pixel limit).
- The built-in presets on a fresh install (and after Restore defaults) are now the tuned set: each preset's step settings, per-step optimize, budget, scoring and target colors come from one data file shipped with the app.

### Fixed colors no longer rebuild the palette
- Adding a fixed color in Clean Up as Pixels now keeps the current result and only adds that color: pixels whose source color is closer to it than to their current color switch to it, and every other color stays exactly as it was.
- Candidate rankings, scores and optimized preset tiles stay in place; unpinning a color restores the previous pixels.

### OKLCH grouping palette method, now the default
- Clean Up as Pixels has a new palette method, OKLCH grouping: colors whose lightness, chroma and hue differences are all within adjustable limits (default L 0.1, C 0.1, H 20°) become one color. It is now the default palette method; "Fewer colors (16)" still uses k-means.
- Group centers are chosen greedily by how many pixels they cover; colors in reach of several centers join the nearest, and hue is ignored for near-gray colors. The limits decide the color count.

### Separate L, C and H weights for the scoring color distance
- With OKLCh hue-weighted as the "Major color shift" distance in "0. Optimize criteria", lightness, chroma and hue differences each have their own weight (default 1 · 1 · 2), saved with the preset.

### Clean Up as Pixels layout fixes
- Choosing a preset right after the update no longer shows it as unsaved: settings saved with a palette that the chosen method doesn't use now count as the same.
- "4. Output size" has an Auto checkbox linked to the Auto checkbox in the output size bar under the source.
- A long color swatch list scrolls once it would take more than half of the preview panel, and the swatch for a hovered color scrolls into view.
- "Keep distinct hues" puts Min area on its own line so it is no longer cut off.

## v1.14.58 (2026-10-28)
### AI status window stays dismissed after updates
- "Don't show again" in the AI status window now survives Gpixel updates and AI CLI self-updates; it reappears only when an AI CLI location or custom path changes.
- The "Confirm and open AI" button is sized to its label instead of being cut off.

### Auto-optimize shows preset results instead of rankings
- Starting auto-optimize in Clean Up as Pixels replaces the ranked candidates with one tile per optimization preset, marked Waiting or Optimizing with the best score so far, and fills each tile as its preset finishes.
- Adding or removing fixed colors while preset results are shown keeps the preset tiles: each result keeps its optimized settings and only the fixed colors change.
- Cancelling before any preset finishes brings the ranked candidates back.

## v1.14.57 (2026-10-28)
### Simpler homepage navigation
- Removed the GitHub link from the homepage header; the footer still links to the repository.
- The Korean header now labels the download link "다운로드" to match the main download button.

### Homepage feature descriptions updated
- The homepage now describes script effects, the asset manager and adjustable effect recipes, along with responsive rendering of heavy effects.
- The download section and ZIP links use consistent "다운로드" labels in Korean.

### AI tool calls show elapsed time
- Completed tool calls in the AI chat show their own duration at the end of the line, such as `get_image (1m 20s)`.
- Failed tool calls keep their error message and also show the duration; both are saved in the conversation history.

### Automatic AI drawing mode
- Automatic is now the default: new artwork without an exact size uses image generation and pixel conversion; exact pixel sizes and edits to the open artwork use direct pixel drawing.
- The two manual modes remain available. Previously saved "Generate" settings switch to Automatic once because old settings did not distinguish a default from a manual choice; a saved "Direct" mode is retained.

### Direct drawing reviews the complete picture
- For direct pixel drawing, the assistant plans against the user's written requirements and any attached images, including proportions and part placement, before drawing. Image generation is unchanged.
- After a successful drawing edit, the app starts one additional review pass with the full composited canvas attached. The assistant scores visual fidelity against the original requirements, corrects visible defects and reports remaining issues; the score is its visual judgment, not an objective similarity measurement.

## v1.14.56 (2026-10-28)
### App icon is now the plain chick
- The app, window, Dock and taskbar icon shows the default pixel chick without the palette or background, scaled on a consistent 16×16 pixel grid.
- The website's logo and favicon use the same picture.

## v1.14.55 (2026-10-28)
### Heavy effects no longer freeze the editor
- Layer effects on large images or many frames are computed on background threads, so the canvas, timeline, preview and effects window keep responding while you drag effect settings, draw or play.
- When a frame takes longer than 150 ms, it is covered with a translucent gray layer that shows the intermediate result as it is computed, with a spinning progress badge; the cover lifts once the whole frame is done. Light work still updates instantly without a cover.
- Each effect now splits its rows across CPU cores (about 3 to 5 times faster on 1024×1024 and larger images), afterimage ghosts are reused between neighbouring frames, and changing one effect value recomputes from that effect onward.
- Changing a layer's effects or visibility only recomputes results that include that layer; timeline thumbnails are kept at thumbnail size and cached results stay within a memory budget.
- The effects window draws every frame once in the background and shares it between the frame strip, the before/after preview and the canvas-expansion size, instead of redrawing all frames on every change.
- Pressing OK or Apply permanently in the effects window no longer freezes the window while it measures how far the effects reach or bakes them (1920×1080 with explode and 30 more frames: about 2 to 3 seconds). It now waits for the frames already being drawn in the background and shows the progress cover meanwhile.
- In the effects window, dragging a number box or the frame strip on a heavy image (all frames take over 50 ms to draw) no longer redraws every frame at each step: the previews keep the last result under the gray cover and everything is drawn once when you release. Dragging an effect bar's range in the timeline likewise only moves the bar and applies the new range on release. Confirming an effect or releasing a drag no longer redraws frames whose effects did not actually change.
- The effects window prepares the before/after pictures of every frame once after drawing, so playback only swaps pictures instead of cropping and converting the full image each frame.

### Delete frames from the effects window's frame strip
- The frame strip in the effects window ends with a dashed trash cell. Drag it left and the frames from there to the last one turn red; release to mark them for deletion (the first frame always stays). The marked frames are removed from the project when you press OK or Apply permanently, in the same undo step as the effects; effect ranges and tags shrink the same way as deleting frames in the timeline. Click the trash cell to bring back the frames you deleted last (one step). Extending frames after deleting (dragging a range past the last frame or raising the frame count) discards the deleted frames and adds new frames after the remaining ones.

### Long saves, exports and opens show a progress cover
- Saving with Ctrl+S, exporting, opening a project and creating a GIF run on a background thread. If one takes longer than 150 ms, the window is covered with a dark translucent layer that shows what is happening, a spinning icon and a percentage.
- Autosave no longer interrupts editing: it copies the document and writes the copy in the background, so you can keep drawing or dragging while it saves. Only very large documents (over about 768 MB of pixels) still show the cover during autosave.
- While the cover is up, editing, shortcuts, file drops and AI tool calls wait until the work finishes; closing the window closes it right after.
- Saving and exporting are much faster: cel and sheet images are compressed on several CPU cores, and export reuses afterimage ghosts between frames (1024×1024, 60 frames, heavy effects: save with export 7.1 s to 1.5 s, open 0.4 s to 0.07 s).
- Large exported PNGs (about 1450×1450 and up) have the same pixels but may differ by about 0.1% in file size, because they are compressed in pieces.

### Effects are saved with stable type IDs, and unknown effects are kept
- Layer effects are now saved with permanent type IDs (such as `gpixel.effect.outline`) and a settings object. The project format is now version 4, so earlier Gpixel versions cannot open projects saved by this version.
- Projects and custom effect presets saved by earlier versions open with the same effects and the same pixels; their old effect names are converted when read.
- An effect this version does not know (for example one added by a newer Gpixel) is no longer dropped when opening a project: the effects window lists it as an unknown effect that is not drawn and cannot be edited, and saving keeps it unchanged.
- AI tools list effect types with the same IDs, and every effect setting has an explicit default and range.

### Asset manager and local asset packages
- A new **Asset Manager** (Tools menu, and buttons in the effects window's Custom tab and the gradient preset window) lists personal assets and installed packages with previews, author, version, required app version and source.
- Effect recipes and gradients can be exported to and imported from `.gpixel-asset` package files. Packages are checked before anything is written (paths, sizes, file list and SHA-256, every effect against its settings schema, preview images) and installed atomically, so an interrupted install leaves the previous state intact.
- Turning a package off hides its recipes and gradients from the effects window, gradient menus and AI tools without removing its files; deleting moves it to a 30-day restorable archive, and installing a newer version keeps the previous one for rollback. Effects and gradients already inserted into projects never change.
- On first start, custom effects (`effect-presets.json`) and gradient presets (`gradient-presets.json`) move into personal assets once; the old files are kept as dated backups and are no longer read or written.

### Script effects: write your own effects in JavaScript
- The effects window has **New script** (starts from a light sweep example) and **Open JS file…** below the built-in effect types. A script declares `effect({ name, settings, render(img, ctx, s) })`; its settings panel (sliders, checkboxes, colors, choices) is built from the declaration, and the canvas, timeline, preview and export draw it exactly like built-in effects.
- The script editor shows syntax and declaration errors with line and column, runtime errors with their line, and the time per frame in the current preview. Applying an edited source switches the effect to the new source.
- The source is stored once in the project by its hash, and sources no longer used are dropped on save. Opening a project with scripts you have not seen asks whether to run each one (name, author, hash) and remembers the choice; scripts you write or import on this computer run without asking.
- Scripts run in an isolated engine with no file, network or .NET access. If a frame goes over the limits (2 seconds, 50 million statements, 256 MB), only that effect is skipped on that frame and marked in the effects list and timeline; after 3 failures in a row it stops until you turn it on again or press **Run again**.

### Browse, install and update assets from the online catalog
- The asset manager's **Browse** tab reads the online asset list from the Gpixel website over HTTPS, with search, effect/gradient and tag filters, and a detail view with preview, author, license, contents, required app version, size, dates and review status.
- **Install** and **Update to (version)** download with an inline progress bar and **Cancel**, retry brief connection failures, and install only when the file's SHA-256 matches the list; a package this version can't use shows the exact reason and can't be installed.
- The **Updates** tab lists installed packages that have a newer version and updates each one only when you click. Without a connection, the last downloaded list stays visible with a notice and installed assets keep working.
- The first official packages hold one asset each, so every gradient and effect shows up, is searched, previewed, installed and removed on its own in the asset manager: eight gradients (Rainbow, Repeating Rainbow, Sunset, Ocean, Transparent Fade, Fire, Forest, Grayscale) and three effect recipes made from built-in effects (Outlined Drop Shadow, Hit Reaction, Shiny Pickup). Catalog packages live in `catalog/`, and `tools/CatalogBuilder` checks them and builds the website's `docs/catalog/` (CI fails when it is out of date).

### Effect recipes can expose a few adjustable values
- Right-click a personal recipe in the effects window's Custom tab (or select it in the Asset Manager) and choose **Edit parameters** to pick which effect settings users can adjust: a color, a whole number, an on/off switch or a choice. One parameter can drive several settings of the same kind, and its range and choices stay within what every linked setting allows.
- A recipe with parameters is inserted as one item in the effect list that shows only its parameters; changing a value updates every linked effect setting at once, and the effects window is still a single undo step. Expand the item to edit the effects inside, or ungroup it into ordinary effects.
- The inserted effects keep their parameter definitions in the project file (an optional field of project format 4), so the project still edits and renders after the recipe or its package is deleted.
- Package checks reject parameters that point to a missing effect or unknown setting, use a different value kind, link the same setting twice, or allow values outside the effect's settings schema. Recipes with parameters are written as recipe format 2; recipes without them stay format 1.

### Publish your own assets to the online catalog
- **Publish Online…** in the asset manager (toolbar, and on a personal asset's details) bundles personal effect recipes and gradients into a public package: author ID, display name and website (remembered), package ID, version (the next version is suggested from your last one), name, short description, tags, license (CC0, CC BY, CC BY-SA, CC BY-NC, MIT, Apache 2.0 or your own `LicenseRef-` with its text), list preview and included assets.
- A pre-submission check runs as you type and lists errors (which block saving) and warnings, using exactly the rules the catalog CI applies: no package without a public author or license, author ID as the first part of the package ID, a list preview, and no changed or lowered published version.
- **Save and Open Submission Page…** saves the `.gpixel-asset` and a submission zip, then opens the new GitHub asset submission form prefilled with the package details. Gpixel uploads nothing; maintainers unpack the zip into `catalog/` and run `tools/CatalogBuilder`.
- Plain personal export still works as before; it now uses your remembered display name instead of the computer's user name.

### Script effects travel with recipes and packages
- Asset packages can hold script effects (`assets/scripts/*.js`). They appear as tiles in the effects window's Custom tab and in the asset manager; every script is checked before install (size, syntax and declaration, run inside the sandbox with tight limits).
- Effect recipes that contain script effects now carry the script sources, so a recipe saved as a personal asset, exported, published or installed on another computer draws the same once inserted; inserting copies the source into the project. Recipes without scripts are still written in the old format.
- Scripts that come from a package (file or online) never run until you click **Allow to run**; the tile and the asset manager say when a package contains scripts. **Save as asset** in a script effect's settings keeps an allowed script as a personal asset.
- The saved undo history now keeps the sources of older script versions, so undoing to an earlier script after reopening still draws it. Script effects this version cannot read keep their source and recipe group when saved.
- A script whose `padding` fails now counts as a failed run (shown in the effect list and suspended after repeated failures) instead of silently clipping, and a frame where a script failed is no longer cached as if it had succeeded.

### Pixelate current layer moved to the AI menu
- **Pixelate current layer…** moved from the Edit menu to the AI menu, right below **Pixelate AI image…**, which opens the same window. A shortcut you had assigned to it needs to be set again.

## v1.14.54 (2026-10-28)
### Automatically found AI CLI paths no longer require PATH setup
- Gpixel uses the full path of a discovered Claude Code or Codex executable and adds its folder to the child process PATH, so AI Status no longer warns when the executable is absent from Gpixel's own PATH.
- AI Status now starts Claude Code without sending a message or model request, supplies the same strict temporary MCP configuration as chat and waits for the Gpixel server to receive `tools/list`; success is shown as a verified live CLI connection.
- If a saved executable path exists but cannot run or complete the MCP handshake, Gpixel tries the remaining known locations, selects the first fully working CLI and clears or replaces the stale path automatically.

## v1.14.53 (2026-10-28)
### New key feature video: comparing cell by cell in the enlarged view
- The website's key features, the guide's Quick tasks > Pixelate and the in-app guide (F1) open with a new video showing the cell grid on the source and the enlarged view comparing result and source cell by cell.
- The README lists the same video among the key features.

### Effects window: four effect types per row, full scrolling and playback in the enlarged preview
- The effect type list shows four types per row, and scrolling now reaches the last row (the bottom tiles used to be cut off).
- The enlarged before/after preview (click the preview) has Play, previous/next frame buttons and the current frame, plus **Selected effect range only** and **Loop end to start**, which stay in sync with the effects window.
- In the enlarged preview, Space plays or pauses and ←/→ step frames.

## v1.14.52 (2026-10-27)
### New app icon: a chick holding a paint palette
- The app, window, Dock and taskbar icon is now a pixel chick holding a paint palette on a purple background, drawn at 32×32.
- The website's logo and favicon use the same picture.

### Website and coffee buttons in About Gpixel
- **Help > About Gpixel…** has two new buttons below the links: **Website** opens the site in your UI language, and **Buy the developer a coffee** opens the support page.
- Hovering either button shows the address it opens.

## v1.14.51 (2026-10-27)
### Support Gpixel development from the website and in-app guide
- The website download section now links to the Gpixel Buy Me a Coffee page.
- The in-app guide (F1) has a support button beside Open on website, with Korean and English labels.
- The guide's feedback section explains both ways to reach the support page.

## v1.14.50 (2026-10-27)
### Remember the AI Status dismissal when closing the window
- The "Don't show again" choice now saves when AI Status is closed with the window close button or Cancel, not only with Continue or Close.
- A new Gpixel version or a changed CLI file or path still shows AI Status again, as indicated below the checkbox.

## v1.14.49 (2026-10-27)
### Clearer AI CLI and MCP connection status
- AI Status distinguishes the executable Gpixel can run from the CLI found on Gpixel's current PATH; it warns when they are missing or different.
- MCP configuration is labeled as unverified until a chat message tests the live connection. If that connection fails, chat shows the exact CLI path it used.
- After opening the install/update terminal, keep AI Status open: it detects a new or updated CLI, switches from an unchanged manual override to automatic discovery, and checks sign-in again. Chat also refreshes its session when the selected path changes.

### Save and copy images from AI chat
- Right-click generated images, conversation snapshots, and attachments to save them as PNG or copy them. Click an image once to open its larger preview, which also offers the image menu.
- Image saving and system clipboard copying share the same actions used by the main window.

## v1.14.48 (2026-10-27)
### Clear starting paths and scannable long explanations in the guide
- The guide home now links directly to a first-time path and to image conversion, AI drawing, animation, skins, and export tasks.
- The table of contents separates **Quick tasks** from **Feature reference**, and long Pixelate settings, optimization, and preview explanations are split under topic headings.
- The development guide now defines consistent rules for headings, procedures, UI terms, figures, translation, and reviewing the rendered result.
- Preview figures now run from ① through ⑥, and control and context-menu descriptions use tables. The documentation check also rejects out-of-order first appearances of figure numbers.
- Videos and animations without numbered callouts now appear directly below their page heading.

## v1.14.47 (2026-10-27)
### Guide (F1): figures first, explanations below
- Every page now shows the screenshot first with the explanation of its numbers (①…) right below it. Pages with several screenshots put each one's explanation under it.
- Lists that start with figure numbers no longer show a second number such as "1. ②"; the figure number is the bullet.

## v1.14.46 (2026-10-27)
### Shape tool: line, curve, rectangle, ellipse, triangles, polygons, stars, spiral, cylinder, cube
- The toolbar's line group slot is now a single **Shape** (R) slot, and you pick the shape with the **Shape** buttons in Tool options. The old Line, Rectangle and Ellipse tools are now shapes of this tool; L picks the Shape tool's line (Shift snaps to 15° steps) and the Ellipse (O) shortcut is gone.
- **Equilateral triangle** uses the dragged line as one side; **Isosceles triangle**, **Regular polygon** (3–32 corners) and **Star** (3–32 points) fit the dragged box. Shift keeps the proportions undistorted.
- **Curve**: drag to set both ends, then move the mouse to bend it and click to confirm (Shift makes a circular arc, Esc cancels). **Spiral** (1–10 turns), **Cylinder** and **Cube** (2:1 isometric) are also available.
- Lines and curves let you choose **Pixel steps**: **Diagonal** (thinnest line) or **Orthogonal** (every pixel touches the next by an edge).
- Fill (U), line width, symmetry and right button = eraser work as they did for rectangles and ellipses, and the shape and counts are remembered.

### Shortcuts in the guide (F1) follow your settings and OS
- Command shortcuts in the guide show the keys you set in **Preferences > Shortcuts** ("no shortcut" if you removed them).
- On macOS, Ctrl, Alt and Shift in the guide appear as ⌘, ⌥ and ⇧, matching the menus.

### Shift line preview for brush tools
- After drawing with the pencil, eraser or another brush tool, holding Shift previews the straight line a click would draw from the last point (with brush size and symmetry).

## v1.14.45 (2026-10-27)
### Guide: saving and copying in the Pixelate window
- The homepage and in-app (F1) guide now explain right-clicking the source image and candidate tiles in the Pixelate window to copy (1× or ×4) or save as PNG, and where **Rerun only this preset** appears.

## v1.14.44 (2026-10-27)
### Save or copy images from the Pixelate window
- Right-click the source image on the left to **Copy image** or **Save as PNG…**. With **Show background removed** on, the background-removed source is used.
- Right-click any candidate tile to copy its result (1× or enlarged ×4) or save it as PNG; optimized candidates also keep **Rerun only this preset** in the same menu.
- Copies go to both Gpixel's clipboard and the system clipboard, so you can paste into the canvas or other apps. Multi-frame results use their first frame.

## v1.14.43 (2026-10-27)
### Ctrl does the same thing in canvas size mode with or without 9-slice
- A plain handle drag now always moves only the canvas edge (adds margin or crops), and Ctrl+drag always resizes the image too, whether or not **Stretch with 9-slice** is on. The checkbox only decides how the image is resized: with 9-slice (corners and edges kept) or nearest-neighbor.
- The canvas width/height numbers no longer resize the image when 9-slice is on; use Ctrl+drag or the image width/height fields.

### User guide brought up to date
- The homepage and in-app (F1) guide now cover recent changes: the six cell color modes, the new fidelity score, local grid correction and dither behavior, the 0–1000 OKLCh hue weight, the separate Auto Optimize Settings window with optimizer presets, stop-reason markers and **Rerun only this preset**, gradient color spaces and presets, the Presets window and the Presets tab in Preferences, and the "i" info icons in Tool settings.
- The affected screenshots (auto optimize, gradient, tool settings and tool pages) were retaken.

## v1.14.42 (2026-10-27)
### Guide: stretching with 9-slice in canvas size mode
- The Canvas size mode page of the homepage and in-app (F1) guide now explains **Stretch with 9-slice** and the Stretch / Tile middle fill, with a looping recording of stretching, shrinking and tiling a 9-slice sprite.
- The page's screenshot was retaken with the new checkbox marked, and the 9-slice page links to it.

### Terminating Gpixel on macOS and Linux closes it like the window
- A SIGTERM (for example `kill`, or the new `gpixel stop` / `restart` developer command) no longer ends Gpixel immediately: it closes the main window as if you clicked close, so unsaved documents are asked about and settings are saved. Cancelling keeps Gpixel running.
- Developers on macOS and Linux get `./dev.sh start | restart | stop | status` and `tools/install-dev-command.sh`, which installs a `gpixel` command for them (Windows already had `dev.bat`; `close` now works as an alias for `stop` on both).

## v1.14.41 (2026-10-27)
### Canvas size mode stretches with 9-slice
- Canvas size mode (Ctrl+Alt+C) has a new **Stretch with 9-slice** option, on by default. When the frame or a part has 9-slice borders, the handles and canvas size numbers resize the image too: corners stay as they are, edges stretch in one direction only, and only the middle grows, like a Unity UI image with Image Type = Sliced.
- Choose **Stretch** (nearest neighbor, Unity Sliced) or **Tile** (repeat the original middle pattern, Unity Tiled). The borders are shown as green dotted lines while dragging, and the image can't get smaller than both borders plus one pixel.
- After applying, the 9-slice borders keep the same pixel counts from the image edges (plus any margin), so the Unity Sprite Border still matches. Parts with their own borders are stretched with those, and pivots follow the same mapping.
- With 9-slice on, Ctrl+drag moves only the canvas edge (the old default); without borders, the mode works as before.

### Long explanations in tool settings moved behind an info icon
- The long help texts in Tool settings (canvas size, transform, gradient, 9-slice, eyedropper) and the usage hints for selection, move and gradient tools now appear when you hover the small "i" icon next to the title instead of taking up space under the controls.

## v1.14.40 (2026-10-27)
### Screenshots in the user guide
- The homepage guide and the in-app guide (F1) now show screenshots of the real app on nearly every page, including right-click menus, dropdowns and settings popups.
- What each page explains is marked on the image with a red box and a red number, and the text and the list under each image refer to the same numbers (①②…).
- One set of English screenshots is used for both the Korean and English guides. Click an image on the homepage to open it at full size.
- Eight pages also show a looping recording of the action (number fields, document tabs, selecting and editing in the timeline, tags, layer effects, transform mode and canvas size mode).

### Optimized candidates show why they stopped, and can be rerun alone
- The blue line under each optimized candidate in Pixelate now shows why that preset stopped, with its score: "Optimized (87.6)" when it stopped improving, "Time limit (60.4)" or "Trial limit (…)" when the budget ran out, and "Cancelled (…)".
- Right-click an optimized candidate and choose **Rerun only this preset** to run that preset again from the same starting settings. Only that tile is replaced in place; the other candidates stay.

## v1.14.39 (2026-10-27)
### Guide screenshots
- Prepared screenshots of the real app for nearly every page of the user guide: 148 images each in Korean and English, using the wolf-ear adventurer as the example art. They will be placed into the homepage and in-app (F1) guide next.
- The images are produced by a script that runs the actual UI without a screen, so they can be refreshed whenever the UI changes. Pages that need motion are listed as recording requests.

## v1.14.38 (2026-10-27)
### Wider hue-weight search for Pixelate
- OKLCh hue weight now accepts 0–1000 in Pixelate settings; the default remains 2. Very large values make same-hue palette colors win almost regardless of lightness or chroma.
- Auto Optimize's Color Distance option tests both endpoints and common low and high values such as 1, 2, 5, 20, and 100 when using OKLCh.

### Enter no longer applies Pixelate
- Pressing Enter in the Pixelate dialog does not apply the selected result; use Apply or Add to New Tab explicitly.
- Closing the enlarged preview does not restore Enter as an Apply shortcut.

### Fixed scoring in a separate optimizer window
- The slider button opens a separate Auto Optimize Settings window for search parameters, budget, trial history, and score weights.
- Choose a persistent scoring color distance independently of the palette conversion distance. Every candidate uses that same scoring distance for major color shift, even while optimization changes conversion settings.

### Pixel sizes in Pixelate preview headers
- The source view, result preview, and enlarged preview headers now show image sizes in pixels, such as "Result 1/1 · 49×98px" and "Source · 389×771px".
- The source side of each preview shows the size of that frame's area in the original image.

### Gradient color-space selection
- Tool and effect gradients now offer RGB, HSL, OKLab, and OKLCH interpolation; new gradients default to OKLCH.
- Existing settings and projects without a saved color space keep their RGB appearance. Steps and Bayer dithering still use the original stop colors.

### Reusable gradient presets
- Right-click the gradient bar in tool or effect settings to save or apply a preset. Starter gradients include Rainbow, Repeating Rainbow, Sunset, Ocean, and Transparent Fade.
- Tools > Presets… opens a tabbed Presets window where you can preview, edit, rename, favorite, or delete gradient presets; each preset shows its gradient under its name there and in the right-click menu. Favorites appear first; the catalog persists separately from projects.

### Auto Optimize presets
- Save several named Auto Optimize presets, each with its own search items, budget, and fixed scoring criteria. Check the ones to run, favorite, duplicate, rename, or delete them from the optimizer settings window or the Optimizer tab of Tools > Presets….
- Auto Optimize runs every checked preset in turn and shows one result per preset, titled with the preset name, so you can pick the one you like. Ordinary candidates are scored with the first checked preset; older settings migrate into one Default preset.
- Built-in presets: OKLCH1000, OKLab, Quick check, Faithful to source, Clean pixels, and Same hue family (OKLCH 20). Existing preset lists gain the missing ones once. Built-in preset names follow the UI language (English when there is no translation).
- Gradient presets add Fire, Forest, and Grayscale. Preferences > Presets restores deleted or edited built-in presets for auto optimize and gradients, keeping presets you made; the built-in defaults live in the app, so deleting presets never loses them.

### Save or copy Pixelate and AI chat images
- Right-click the source image or a candidate tile in Pixelate to save it as PNG or copy it to the clipboard.
- The source saves as currently shown (with or without the background removed); a candidate saves its first frame.
- Images in the AI chat (drawn results, canvas snapshots, attached images) offer the same menu, and a single click opens a larger view.

## v1.14.37 (2026-10-26)
### Pixelate added to key features
- The guide's Key features now include a Pixelate chapter with two pages: turning AI-generated art or any image into pixel art, and removing or adding colors in the result.
- The homepage, the in-app guide (F1) and the README show both pages with new demo videos.

## v1.14.36 (2026-10-26)
### AI preflight status and account controls
- Opening AI first checks the Gpixel MCP server directly with `initialize` and `tools/list`, plus Claude Code and Codex CLI paths, versions and sign-in states, without sending a model request.
- The CLI MCP row reports what a usage-free check can prove: Claude's chat MCP settings are created, and Codex reads the Gpixel MCP entry. The live CLI connection is still verified on the first message; real CLI failures show the exit code and error output.
- The status window can install or update a CLI, sign in or out, select an executable, and recheck everything. AI > Open AI Status and Preferences > AI Status open it directly.
- "Don't show again" hides the preflight only until the app version, detected CLI file, or custom CLI path changes.

## v1.14.35 (2026-10-26)
### Local cell boundaries on small sprites
- Local correction now adjusts cell boundaries at 4–5 px, which previously fell below its 5 px cutoff; the source overlay shows the resulting per-band bends.
- The minimum average cell size is adjustable from 1 to 16 source pixels (default 4); lower settings may fit blurred-edge noise. The selected result shows whether correction was applied, skipped, unchanged or off.
- The optimizer's “Try local correction” checkbox now searches this threshold along with on/off, shift and band width; it is distinct from the actual Pixel grid setting.

### Wider correction search and matched source-cell mark
- Local boundary shift now reaches 99% of a cell, band width reaches 32 cells, and the optimizer tries these limits alongside the 1–16 px minimum cell size.
- Clicking a source cell in the enlarged view outlines that exact cell in blue as well as the matching result pixel; the source is not recolored.

### Dither chosen by how colors blend to the eye
- Bayer dithering mixes the two palette colors in linear light, as neighboring pixels blend on screen, and judges the blended color in OKLab; a half-and-half black and white pattern now stands for the gray it actually looks like.
- A pattern is used only when the blend looks closer to the source than the nearest single color by more than the pattern's visibility (lightness differences count more than hue differences); colors within a just-noticeable difference of a palette color are not dithered.
- Distant colors are no longer scattered into nearly identical skin colors.

### Better cell-color search and sharp-boundary scoring
- Cell sampling adds center-weighted mean and dominant-color weighted mean; the latter averages within one similar-color group instead of blending skin and dark clothing.
- Candidate generation and auto optimization can compare both modes alongside the four existing modes, without changing saved mode numbers.
- Fidelity now adds the structure lost inside each cell (how much its source pixels spread) to the color difference seen after blurring source and result the way the eye does (S-CIELAB style), so averaging across a sharp boundary is penalized while a dither that blends into the source color counts as a match.
- The optimizer skips color-snap-step trials for methods that do not use that setting, reserving its trial budget for relevant combinations.

### Local grid follows stronger continuous color boundaries
- Within each stripe, local correction weighs sharp OKLab edges and continuous runs more than faint parallel texture or isolated short noise, without changing global scale detection.
- Cell boundaries still obey maximum shift and 70–130% cell width; two sharp boundaries inside one cell cannot both be represented.

## v1.14.34 (2026-10-26)
### Movement test moved into View
- The F5 movement test remains available for testing top-down movement and platformer jumps with the current animation.
- Its single-command Test menu is removed; open it from View instead.

### Transform and move several cels at once
- With several cels selected in the timeline (a cel range, frame headers = those frames on the current layer, layer names = all frames of those layers), Ctrl+T now transforms all of them with the same rotation, scale and move. The handle box surrounds the drawings of every selected cel, the current cel moves on the canvas, and the others change when you apply.
- Applying is one undo step for all cels and Esc cancels them all. Empty cels are skipped, cels on locked layers are skipped with a note in the status bar, part cels are transformed in their own space around the same canvas point, and pixels moved outside the canvas are cut on apply.
- Dragging with the Move tool (without a selection) or nudging with the arrow keys moves all selected cels by the same amount in one undo step.

### Reflection can face left and right (walls)
- The Reflection layer effect's **Direction** now offers **Left (wall)** and **Right (wall)** next to Down (floor/water) and Up (ceiling): the visible image is flipped horizontally and placed beside its left or right edge, offset by the gap.
- All settings work sideways: the length setting is renamed **Width** (a % of the image width), the opacity fades from the column nearest the image to the far column, and **Ripple** shifts each column vertically instead of each row horizontally. Dither fade and tint work as before.
- Canvas expansion, part atlas sprite size and clipping account for side reflections, the effect list shows "Reflection · Left · …", and presets and the AI tools use the direction names Down, Up, Left and Right.
- Older files and presets open unchanged: their up/down reflections keep their direction.

### Document tabs and split view
- Every open document now has a tab above the canvas (file name, red dot for unsaved changes, full path on hover). Clicking a file in the file browser opens it in a new tab; a document that's already open (even in the other pane) isn't opened twice — its tab is selected and focused. Open, recent files, New project and AI tools open new tabs too.
- Switching tabs keeps each tab's zoom, position, frame, layer and selection; the timeline, preview, panels, undo history, title and status bar follow. Close with X, middle click or Ctrl+W (unsaved documents ask Save / Don't save / Cancel), **+** creates a new project, drag tabs to reorder, Ctrl+Tab / Ctrl+Shift+Tab cycle.
- **Move to the other pane** (tab right-click, the button at the right end of the strip, View menu, or dragging a tab to the right edge of the canvas) moves the tab into a second pane with its own tab strip; a pane's only tab isn't moved. The focused pane drives the timeline and panels, and closing a pane's last tab removes the split.
- Open tabs, the split and the active tabs are restored on the next start (missing files and never-saved documents are skipped).
- Closing the final tab shows the start screen below the tab strip; the **+** button stays visible for creating a new project.

### Inserted images start in transform mode
- Applying the Pixelate window as a new layer now enters transform mode right away, holding the whole uncropped result: move or resize it and press Enter (parts outside the canvas are cut only then), or Esc to keep it as inserted. Multi-frame results are inserted as before.
- The Pixelate window has a new **Add to new tab** button before **Apply** that creates a document exactly the size of the selected result in a new tab; "new document" outputs (including the AI chat's) open in new tabs.

### Built-in example sprites turned off for now
- The built-in example sprites in AI references are hidden by default and are no longer used as search results or as style references for image generation, because their quality is low.
- Turn them back on with **Show built-in examples** in **Edit > Preferences… > AI references**. Your own references are unaffected.

### AI chat can generate an image and pixelate it
- A new **Drawing settings** button (sliders icon) next to the **?** help button opens a side panel like the help panel. **Drawing mode** offers **Generate image → pixelate** (default) and **Draw pixels directly** (the previous behavior), and the panel shows the Codex CLI status. Only the selected mode's options appear; hover an option or its info icon for the longer explanation.
- In generate mode the AI calls the new `generate_pixel_art` tool: Gpixel runs your own Codex CLI (`codex exec`, Codex image generation, your ChatGPT login, no API key) to make a high-quality image, then converts it with the AI image pixelator (background removal, auto-optimize with the Pixelate window's items and budget — by default everything except the outline-fit mode, 2000 trials / 120 s, shown as "Optimizing conversion… pass p · trial n/N · best x" — shared palette, 1-px outline) and inserts the top result into a new layer (one undo step with the AI's turn) or a new document; a failed (empty) top result is not inserted and the AI gets an error. Each image takes about 30–90 seconds, and unless you mention a background it's drawn on a plain transparent one.
- Options are saved: result-size correction (off by default; when off the image is converted at the pixel grid found in it, like the Pixelate window's Auto result size, and a size you mention in the chat is only a rough scale hint for the generation; when on the result is fitted to the result size — 32, 48, 64, Custom — or the size given in the chat), remove background, auto-optimize, insert as layer or document, style reference (Auto picks a pixel-art example from your AI references) and default frame counts per action (idle 4, walk 6, run 6, attack 6, jump 6, hurt 3, death 5).
- Animations such as "make a walking animation" are generated in one go as a single sprite sheet: one image draws every frame of the same character side by side (a 2-row grid from 7 frames) at the same scale and baseline ("Generating sprite sheet (4 frames, Codex)…"). The sheet is split by empty columns and rows, parting sprites that touch or overlap at their thinnest column until the frame count matches (or as a grid if that still gives the wrong count — hands and feet crossing a cell line stay with their own sprite instead of leaving fragments in the next frame), and the frames are bottom-aligned on one canvas and palette. **Generation** under **Animation** switches to **One image per frame** (the previous behavior, with a red warning that the look and size often change between frames). A result card shows the frames and a **View conversion settings** button that reopens the **Pixelate AI image** window with the sheet and split settings used.
- Generated sprite sheets are converted at their original size (up to 4096 px on the long side) instead of being halved above 1600 px: halving a 2172 px sheet also halved its pixel blocks (7 → 3.5 px), which turned off local cell correction and coarsened the outline measurement, so the cell lines in the source view missed the blocks (default conversion score 57.4 → 66.5 on a 6-frame chibi mage sheet; one conversion takes about 1.6× as long).
- Claude can't create images, so the Claude tab always draws pixels directly (a red alert icon explains this); ask it to "let Codex do it" to generate that drawing with Codex. The chat help has a new **Generate image → pixelate** tool group.

### AI chat can draw with palette colors only
- A new **Use palette colors only** checkbox under **Draw pixels directly** in the chat's **Drawing settings** (off by default, saved) makes every color the AI paints with the pixel tools snap to the nearest color of the active palette, using the same color distance as the Pixelate tool.
- Fully transparent erasing still works; semi-transparent colors become the nearest opaque palette color. The tool result tells the AI which colors were changed, and each message lists the palette colors (up to 64) so the AI uses them from the start.
- It works in both the Claude and Codex tabs and doesn't affect generated images or layer effects.

### Images in the AI chat input become inline chips
- Pasting an image (Ctrl/Cmd+V — a copied picture or a copied image file), dropping image files on the input, **Image…** and **Attach canvas** now insert an image chip at the cursor instead of a row of images above the input, like Claude Code's input. A chip is a small square thumbnail on a checkerboard (pixel art scaled pixel-exact) and an accent-colored "#N" in a rounded accent border, sized to the text line. Text can go before and after chips.
- A chip acts as one unit: Backspace right after it or Delete right before it removes it and its attachment, arrow keys skip over it, and the remaining chips are renumbered. Hover a chip for a thumbnail preview; click it to view it large with a **Remove attachment** button.
- Sent messages show chips with the same look in the same places (hover to preview, click to view large). The CLI gets the images in chip order and the text says `[Image #1]`, `[Image #2]`… where the chips were, so the AI knows which image you mean.
- Reopened saved chats show the chips from the saved 64 px thumbnails (older chats keep their thumbnails above the text), and editing the last message puts its chips and images back in the input.

### Long Codex messages no longer fail on Windows
- With Codex CLI installed through npm, Gpixel started it through the `codex.cmd` shim, which runs through cmd.exe and its 8191-character command-line limit. Longer prompts with a resume id, model and attached images ended with "Codex process exited (code 1)" and garbled text.
- Gpixel now starts the native `codex.exe` from the npm package directly (or `node codex.js` when there is no native binary), which allows about 32,000 characters and passes arguments unchanged. This covers the Codex chat, image generation and login/feature checks.
- If a command line is still over the limit, the CLI isn't started and a clear "command line is too long (N characters, limit M)" error is shown.
- CLI error output that isn't valid UTF-8 is read in the Windows console code page, so cmd and Windows messages are no longer garbled (Claude chat errors too).

### Turn AI-made pixel-look images into clean pixel art
- New **AI > Pixelate AI image…**, **Edit > Pixelate current layer…** and file browser right-click **Pixelate AI image…** clean up AI images with uneven pixel sizes, blurred edges, JPEG noise and too many colors, including sprite sheets with several frames. From the AI menu the window opens empty: drop an image on it, paste one with Ctrl+V (an image or a copied image file), or **Browse…** (starting in the file browser's folder); **Replace source** or another drop/paste swaps the image and starts over. **Output size** in the bar under the source fits the result to the width × height you enter once **Auto** is off (Auto, the default, shows the selected result's size in grey), with a link button to keep the aspect; it's the same setting as step 4, Output size.
- Step-by-step settings (in a left column that starts collapsed to a thin bar so the preview and candidates get the room, and slides open with one click) cover background removal, frame splitting, the pixel grid (even when pixels vary 7–9 px, and for blocks enlarged up to 256 px; pixel size from outline thickness, color edges or **Block edges** — strong color edges with paper-grain texture ignored, whose cell lines follow those edges — and **Auto** picks whichever lines up best with the source's strong edges beyond chance, preferring a 2× or 3× value that fits about as well, showing all three values and why; clean pixel art keeps its exact integer scale, and 1-px art stays 1×), output size, cell color, palette (OKLab k-means, existing palettes, Auto color count, dither; **Original colors** by default take each palette color from the most-used actual cell color instead of the group average, so blurred edges don't turn a white robe grey, with an **Edge cell weight** for edge and blended cells), cleanup and frame consistency. **Local cell correction** (on by default) re-fits the cell boundaries band by band to the block edges found there, for images drawn half a cell off in places; the source view draws the bent boundaries as they are. The palette's **Color distance** (**OKLCh hue-weighted** by default, CIEDE2000 or OKLab) decides which palette color each cell, pinned color and excluded-color replacement takes, and **Keep distinct hues** (on by default) adds or swaps in a small but clearly different hue — such as apricot ear shading that used to turn gold with 12 colors; **Prefer shade family** (on by default) maps a cell to the nearest-lightness shade of a palette color with a similar hue and chroma and keeps dithering from mixing in another hue, so deep apricot hand shading no longer turns gold or gets gold dots; all three are optimizer items, can be turned off, and earlier saved settings load with the new defaults.
- **Fit outline to 1 px** (cleanup) makes outlines drawn several pixels thick 1 px: **By shrinking** (default) sets the pixel size to the outer outline thickness and scales the sprite down, **Thin outline only** keeps the grid's pixel size and peels dark layers doubled inward without breaking the line or touching the eyes, and **Redraw as vector** traces the center line of the source outline and redraws it as a 1-px pixel-perfect line (adjustable simplify tolerance; small inner shapes such as eyes stay). Candidates try the modes side by side. By shrinking keeps the cell at the measured outline thickness so the outline band is exactly one cell (a larger value may win only when it clearly fits the edges better), and the 1-px outline score is measured on the final pixels with black outlines counted even when the outline darkness is lowered.
- Several candidates are built in the background and scored 0–100 (fidelity measured inside cells, 1-px outline, orphan pixels, outline gaps, colors, frame consistency, grid fit, major color shift, **Block repetition** — high when the pixel size is a fraction of the real pixel so the result is still an enlarged image); the best one is preselected and the score weights can be changed, and a warning appears when the result's long side exceeds 256 px. **Auto optimize** starts with one click, and with **Auto optimize on load** (on by default, in its settings) once by itself after the first candidates of a newly loaded source (the button becomes **Cancel** while it runs) and shows only a live best-score graph with the final score, a one-line summary and a small **Revert**; the settings button next to it holds the checked items (by default everything that applies except the outline fit mode, so your chosen mode keeps its 1-px outline; **Select all / Clear all** and **Defaults** leave the outline fit mode as you chose it; with By shrinking the pixel size stays within ±15% of the outline thickness, measured at the default outline darkness so restarting from an optimized result with a brighter outline darkness doesn't shift the range; the pixel size tries all three estimates and their 2×, 3×, ½ and ⅓, never going below 0.75× of the starting size and estimate without evidence, and never moving off an exact multiple of clean art), the budget (2000 trials / 120 s by default) and the trial history. It shows the top 10 as candidates and loads the best into the settings. When a search pass ends with no further improvement, it starts another pass from the best result (also starting from the most different top result not yet used as a start and a small fixed nudge of the best, never re-running a setting); a pass that gains less than 0.1 points doesn't end the search right away — up to three more passes start from other top results and wider nudges, so optimizing an already optimized result no longer stops after its first pass — all within the one budget; the graph marks each new pass with a faint vertical line and the summary reads "3 passes · a → b · n trials · t s · reason". The same image and settings always give the same result when the trial budget, not the time limit, ends the run. The large preview shows the chosen candidate next to the source with the cell boundaries actually used, frame controls and a frame strip; left-click the result or the source for an enlarged view (both panes zoom and pan together, grid toggle, color swatches and frame strip, play or step frames, Esc or click outside to close), where left-clicking a result pixel highlights its color swatch, the pixel and its same-color regions (HEX and coordinates in the status line) and left-clicking a source cell does the same for the result color that cell became ("Source cell #… → result #…"). Color swatches and result pixels share one rule — Left-click: show where used · Right-click: exclude/restore: right-clicking a swatch, or a pixel in the large preview's result or the enlarged result pane (the color shown there), excludes the color from the current result only, without rebuilding (only its pixels change, to the remaining color nearest their source cell, so the count drops by exactly one; right-click again to restore, **Restore all**), and left-clicking a swatch highlights where it's used (for an excluded swatch, where it used to be). The **+** at the end of the swatches picks a source cell's color as a **pinned color** (eyedropper on the source views, whose borders pulse in the accent color while picking; Shift+click keeps picking, Esc or right-click stops) that every palette keeps — it counts toward the color count, is never excluded, and cells nearer to it than to other colors take it (right-click a pinned swatch to unpin, **Clear all**). White sticker borders (**Remove sticker border**, also an optimizer item) and blended background fringes are removed automatically, and **Keep background (one color)** keeps a solid background flattened.
- Apply as a new layer (one undo step) or a new document, optionally saving the colors as a palette; presets and the last settings are remembered. Experimentally, the AI chat can open afterwards with the original attached and a touch-up prompt filled in, or rank the top candidates (nothing is sent automatically).
- A result that is empty, nearly empty, single-colored or under 8×8 in every frame (a wrongly detected pixel size) is marked failed: it scores 0, sorts last, is never preselected or picked by auto optimize, and the window says why. With the auto grid it is redone with the next-best estimate, and the auto pixel size is capped at 1/5 of a frame's shorter side, so frame spacing in a sprite sheet is no longer taken for a pixel (a 6-frame walk sheet used to give an empty 3×3 result).

### Discord button on the website's front page
- The website's front page now has a **Discord** button next to **Download** and **Guide** (Korean and English pages).

### Right-click menu on the preview
- Right-click the image in the **Preview** panel to **Copy image** (the frame you see, with transparency, without the preview background) or **Copy enlarged (×4)** with sharp pixels for pasting into chats such as Discord.
- **Save frame…** saves the shown frame as a PNG (named `<document>_<frame number>.png`), and **Save as GIF…** opens the **Export as animated GIF** window.
- While playing, the frame shown when you right-click is used, so you don't need to pause. The items are disabled when no document is open.

### Website item and Discord logo in the Help menu
- New **Help > Website** item (globe icon, right below **Guide…**) opens the Gpixel website in your browser — the Korean page for the Korean UI, the English page (`…/GPixel/en/`) otherwise.
- **Help > Report a bug or idea (Discord)…** now shows the Discord logo, and its icon and label use Discord's blurple color.
- The Discord buttons in **About Gpixel**, the error window and the AI chat help also show the blurple Discord logo instead of the speech-bubble icon.

### Outline effect can shade from neighboring pixels
- The **Outline** effect has a new **Color mode**: **Fixed color** (as before) or **Shade from neighbors**.
- In shade mode each line pixel takes the color of the sprite pixel it touches and makes it darker or lighter by **Shade** −100 to +100% (default −40%), so the line next to blue is dark blue and next to grey is dark grey instead of one black line. Hue is kept; only lightness changes.
- Outside lines use the touching pixel (straight neighbors first, then the most common color); inside lines shade the edge pixel itself. Thicker lines carry the same color outward, and direction, inside/outside, thickness, hide original and clipping keep working.
- The effect list shows it as, for example, "shade −40%". Older files and effect presets open with a fixed color; AI effect tools get the new `mode` and `amount` settings.

### Open images, animations and videos
- **File > Open (.gpixel · image · GIF · video)…** (Ctrl+O, several files at once, each in its own tab) now also opens JPG, BMP, GIF, WebP, ICO, WBMP and animated PNG as a new document: canvas = image size, one layer named after the file, one frame per image frame with the file's durations (0–10 ms become 100 ms like browsers), transparency kept. GIF disposal and APNG dispose/blend are composited correctly, photos follow their EXIF rotation, and over 300 frames asks Open all / First 300 / Cancel.
- Videos (MP4, WebM, MOV, MKV, AVI, …) and AVIF/HEIC images are decoded with **ffmpeg** (not bundled, never downloaded). An **Import video** window sets the range, frames per second (default: the video's, at most 12), max frames (default 120) and size (original, or fit the long side — smooth or nearest), with an estimate of frames, size and memory; a progress window can cancel. If ffmpeg isn't found, a message links to ffmpeg.org; set its location in the new **Edit > Preferences… > Video (ffmpeg)** tab.
- Dropping files anywhere on the window outside the canvas (file list, start screen, tab strip, panels) opens each in a new tab. On the canvas, images still become new layers, and animated images and videos (after the import window) fill frames on one layer.
- The file browser lists these images and videos too (first-frame thumbnails; videos get a film badge and an ffmpeg thumbnail when available) and opens them the same way.

## v1.14.33 (2026-10-24)
### Selected frames outlined as a whole column
- Clicking a frame header now draws a blue outline around the whole column, from the header down to the last layer row, like the green outline during playback.
- Adjacent selected frames share one outline.

### AI chat help opens in a side panel
- The question mark button next to **New chat** now widens the chat window smoothly to the right and shows the help in a panel beside the chat, so the conversation stays visible and usable.
- The button stays pressed while the panel is open; press it again or the **X** on the panel to close it, and the window returns to its original width.
- If the wider window would go past the right edge of the screen, it moves left and moves back when you close the panel. A maximized window keeps its size and the chat area gets narrower instead.
- Clicking an example request fills the message box and keeps the panel open. The remembered window size excludes the panel, and the panel starts closed next time.

### Select and copy text in your own messages
- You can drag to select text in your own message bubbles and copy it with Ctrl/⌘+C, like AI replies.
- Dragging can start anywhere inside the bubble, including its padding, and it works in reopened past chats too.

## v1.14.32 (2026-10-24)
### Discord link is now a public invite
- The Discord link for bug reports and ideas is now a public invite anyone can join (<https://discord.gg/Avw7aUVxqr>).
- The app's **Help > Report a bug or idea (Discord)…** menu and the Discord buttons in the error window and AI chat help open this link.
- The links on the website, in the guide and in the README changed too.

### Changes and release notes also in Korean and English
- Changes are written in both English (`CHANGELOG.md`) and Korean (`CHANGELOG.ko.md`).
- Release notes show English first, then Korean.
- The update window shows the changes in Korean for the Korean UI and in English for every other UI language (English and languages added from CSV).
- Only older versions without an English section (v1.14.22 and earlier) appear in Korean.

### English is now the main changelog
- `CHANGELOG.md` is now the English changelog, and the Korean one moved to `CHANGELOG.ko.md`.

### Cleaner changes in the update window
- Each version's changes appear as bold item titles with indented bullet lists.
- Bold, code and links are formatted too, and clicking a link opens the browser.

### Drop images onto the canvas to add them as new layers
- Drag PNG, JPG, BMP, GIF or WebP files from Explorer/Finder or the file browser onto the canvas and each file becomes a new layer (named after the file) above the current layer. With a part or group selected, it goes above that group, like Add layer.
- The image is placed with the pixel you dropped on at its center, in the current frame, with its colors unchanged. An image larger than the canvas is centered on the canvas and you're told it was cut.
- An animated GIF goes into one layer starting at the current frame, and missing frames are added at the end with the GIF's frame durations. The whole drop is a single undo step.
- While dragging, the canvas edge lights up and a dashed outline shows where the image will go. You can also drag a file out of the file browser list and drop it on the canvas.
- Dropping a `.gpixel` opens it, and with no document open a `.gpixel` or PNG opens like File > Open.

## v1.14.31 (2026-10-24)
### AI chat replies rendered as Markdown
- `**bold**`, `*italic*`, `` `code` ``, headings (`#` to `###`), bulleted and numbered lists (nested by indentation) and `>` quotes are formatted, and the markup characters are hidden.
- Code blocks appear in a monospace box and copy as is. Links (`[text](url)` and bare URLs, http and https only) open in the browser when clicked.
- Bold works even when Korean text follows right after it (as in `**'숲의 모험가'**는`), while text such as `snake_case` or `2*3*4` and unpaired markers stay as plain text.
- Replies are formatted while they stream in (an unclosed `**` stays as is until it closes), and the same applies when you reopen a saved chat.
- You can still select and copy text as before (without markup), and your own messages are shown as typed.

### References the AI looks up before drawing
- In the **AI references** window (menu **AI > References…**), add images (`.png`, animated `.gif`, `.gpixel`) and notes (`.md`, `.txt`) with **Add files…** (drag and drop also works) or **Add current canvas**, and give them a title, description, tags and kind. Filter by search or kind, and view the preview (animations play) and palette.
- Write your own style rules (`rules.md`) with **Edit rules**. The built-in **Gpixel default rules**, which can't be deleted, and default examples (slime, sword, character, slime bounce, grass tile) are included.
- In every chat the AI reads the rules, looks up references before drawing something new to follow their proportions and palette, and checks the result against the rules when done. Ask things like "draw a 32px bat like the slime in my references". The chat help has a new **References** group with example requests.
- Saying "add this to my references" makes the AI add the current canvas. **Caption with AI** only puts a request to describe references without a description into the input box; nothing is sent until you press send.
- References live in `<settings folder>/Gpixel/References` (change the folder or hide the default examples in **Edit > Preferences… > AI references**). Files you put in the folder outside the app are picked up too, and nothing is uploaded anywhere.

### Guide chapters no longer have a cover page
- The **Guide** (website and F1 window) no longer has a cover page for each chapter (the "In this chapter" list).
- Clicking a chapter name in the contents expands it and opens its first page directly. The chapter's introduction appears at the top of that first page.
- The previous and next buttons move between pages, and old chapter addresses (`guide.html#chapter`) open the chapter's first page.

### Shorter README
- The repository README is trimmed down to the website link, feature GIFs and downloads.
- Detailed feature descriptions moved to `FEATURES.md`, and development notes such as building, releasing and translating moved to `DEVELOPMENT.md`.

### Discord for bug reports and ideas
- There is now a **Discord** for bug reports, annoyances and ideas. GitHub Issues are still welcome.
- Open it from the app's **Help > Report a bug or idea (Discord)…**, the Discord button in **About Gpixel**, or the button at the bottom of the AI chat help.
- **Report on Discord** in the error window opens it too (please attach the log file).
- The website's top and bottom menus, the guide's **Getting started > Feedback** and the README link to it as well.

## v1.14.30 (2026-10-24)
### OK button in Palette web (Lospec)
- The **Palette web (Lospec)** window has an **OK** button next to **Close** at the bottom.
- It applies the selected palette like **Use as palette** and closes the window.
- If you cancel the confirmation to overwrite the current palette, the window stays open.

### Hide original option for the Outline effect
- The **Outline** effect has a new **Hide original (outline only)** setting. When on, the image the outline traces is erased to transparent, leaving only the line (the outer ring for outside outlines, the edge ring for inside outlines).
- Outside the effect's frame range the image stays as is.
- Effects clipped to this outline (such as a gradient color overlay) apply only to the line, and other effects below apply to the result with the original erased.
- Older files and effect presets open with it off.

### Favorites in Palette web (Lospec)
- The **Palette web (Lospec)** window has **Favorites**. Add and remove them with the star on list rows and next to the selected palette's name.
- Favorite palettes, including their details and example images, are kept on this computer (`<settings folder>/Gpixel/Lospec`), so you can view them, use them as a palette, add them, save them as .hex and press OK **offline**.
- Choosing **Favorites** in the sort box shows only favorites, most recently added first, filtered by color count and tag or name.
- If Lospec can't be reached, the **View favorites** button next to the error takes you straight there. The last sort you chose is kept the next time you open the window.

### Layer effects through AI chat
- AI chat can add **layer effects** and change or remove their settings, frame ranges, on/off state, order and clipping (image pixels stay untouched). Ask things like "give the character a black outline", "white hit flash on frames 3-4" or "make it enter with an appear effect".
- Saved **custom effects** can be added by name too.
- On request it bakes effects in or expands the canvas to fit effects that go beyond it.
- Each change is one undo step (grouped per reply), and effects on locked layers are left alone. The chat help (question mark button) has a new **Layer effects** group with example requests.

### Delete or edit the last AI chat message
- Clicking the pencil (edit) or trash (delete) icon under the last message removes it and the replies, tool lines and result images after it from the chat.
- Edit puts the removed text (and the images attached that time, if still there) back into the input box so you can fix and resend it. Clicking repeatedly steps back one turn at a time to the beginning, and it works in reopened saved chats too.
- If that turn changed the drawing and it can still be undone, it asks **Also undo the drawing changes made in this exchange?** (Undo / Keep drawing / Cancel).
- After deleting, the next message goes to a new AI session along with a summary of the remaining chat, so the AI doesn't remember what was deleted.
- It's unavailable while a reply is coming in; stopped turns can be deleted.

### Top buttons no longer cut off in a narrow chat window
- Fixed the **New chat** and **question mark** buttons at the top being cut off when the chat window is narrow.
- The model box shrinks instead (long names are shortened) so the buttons are always visible, and the window can't get narrower than that.

## v1.14.29 (2026-10-24)
### Wider next layer row buttons
- In the timeline's **next layer row**, the plus button covers the whole layer name cell and the copy button covers the whole frame area (first to last frame).
- You can click anywhere on the strip, and the copy icon repeats every 10 frames.

## v1.14.28 (2026-10-24)
### Next layer row in the timeline
- The timeline has a **next layer row** below the last layer row (like the next frame cell).
- The plus icon in the name cell adds an empty layer at the bottom, and the copy icon in the first frame cell adds a copy of the bottom layer (including parts, for groups) at the bottom (one undo step; the new layer is selected).
- The copy icon in the next frame cell now works only on layer rows, and clicking the empty area below the last row no longer adds a frame.

### Saved AI chats and past chats list
- AI chats are now **saved** (separately for Claude and Codex, after each reply).
- Pressing **New chat** shows the **past chats list**. Click a chat to show it again, and sending continues that chat. Typing in the input box and sending from the list starts a new chat.
- Use the star icon to favorite a chat (pinned to the top, never deleted automatically) and the trash icon to delete it.
- Up to 20 chats are kept per AI; beyond that, the oldest non-favorite chats are deleted first.
- When you reopen the chat window or restart the app, each tab opens the chat (or list) you last viewed.

### AI chat help (question mark button)
- The **question mark button** next to **New chat** shows what the AI can do (by tool group).
- It also has example requests that go into the input box when clicked, and tips.

### Current layer only is now Current file only
- **Current layer only** in chat is now **Current file only**.
- When on, the AI edits only the currently open image (it doesn't open or create other files).
- Within it, the AI can create new layers, frames, groups, parts and skins and organize layers.

### AI leaves locked layers alone
- The AI now always leaves **locked layers** alone (including parts of locked groups).
- Besides pixels, it refuses with a reason to change their name, visibility, opacity, part position and size, switch skins or outfits, delete frames that have drawing on that layer, or resize the canvas.

### GPT-6-Astra as the default Codex model
- In the Codex model list, **GPT-6-Astra** is marked **(recommended)** and is the default model on first use.
- Settings that never picked a model also switch to GPT-6-Astra once. If you then choose "Default (Codex settings)", it stays that way.

## v1.14.27 (2026-10-24)
### Feature GIFs play in the Guide window
- Feature GIFs play right away in the **Guide** window (offline).
- To see them larger, click **Watch larger on the website** below.
- When the search term appears in a GIF's description, the GIF gets a yellow border and is scrolled into view.

## v1.14.26 (2026-10-24)
### In-app Guide window (F1)
- **F1** (**Help > Guide…**) opens the same **Guide** as the website inside the app.
- Pick chapters and pages in the contents on the left.
- Typing in the search box at the top finds results instantly offline, with a result list and matches highlighted in yellow in the text (move between results with Up/Down and open with Enter).
- Videos link to the website.

### Shortcut list moved to the Help menu
- The **Shortcut list** now opens from the **Help** menu (no default shortcut).
- Any key you assigned to the shortcut list in the Shortcuts tab of Preferences still works.

## v1.14.25 (2026-10-24)
### Gradient change merged into Color overlay
- Removed the **Gradient change** effect and moved its features into the gradient of **Color overlay**.
- The new gradient mode **Whole sprite, one color (over time)** changes the whole image through the stop colors over the effect range.
- Moving gradients can set **Speed** and **Ping-pong**.
- Gradient change in older projects and effect presets becomes Color overlay when loaded. Color shifts look the same; radial rotation becomes a circular (dynamic) gradient that keeps the rotation direction but turns only once over the effect range (angles other than 360° and repeat counts are approximated).

### Undo for palette changes
- Palette changes (adding, deleting, sorting and loading colors, renaming and reordering, adding and deleting palettes, and so on) can now be **undone and redone**.
- They share one history with drawing edits, so Ctrl+Z undoes whatever you did last.
- They are kept only while the app is open (collapsing and expanding are not recorded).

## v1.14.24 (2026-10-24)
### Restart right after changing the language
- Changing the display language, or importing a CSV for the current language and confirming Preferences, now also shows a **Restart now** button.
- It closes the app as usual (asking about unsaved documents; canceling leaves everything open) and starts it again in the new language.

## v1.14.23 (2026-10-24)
### Random variation and fly distance for Explode
- The Explode effect's **Scatter** setting is now **Random variation**.
- **Fly distance** can be set separately for X and Y from 0 to 128px.
- A single distance from older projects applies to both axes, and gravity still applies even when the Y distance is 0.

### English UI
- Added an **English** UI.
- On first launch the app picks the language that matches your computer, or starts in English if none matches.
- **Language** is now at the top of **Edit > Preferences…**. A newly chosen display language applies after restarting.

### Make your own language with CSV
- You can make your own language with **Export translation CSV…** and **Add language from CSV…**.
- Add a language code column (for example `ja`) and the language name in the `#name` row to the exported CSV, translate it and import it, and it appears in the list; importing the same language code overwrites it. Empty cells show in English.
- Editing and importing the `ko` or `en` columns overrides the built-in text.
- Deleting the CSV from the folder opened by **Open language folder** restores the original text.

## v1.14.22 (2026-10-24)
- Enter no longer confirms the layer effects window. Confirming a number or color entry does not close the window; press the OK button to apply.
- New layer effect **Fade in/out**: raises or lowers the opacity of the whole drawing over the effect range.
- The **Scatter** of the Burst effect can be set separately horizontally (X) and vertically (Y). The single value of older projects is used for both.
- The effects window groups **Extend frames** and **Expand canvas to fit effects** in one **Common settings** area and shows the effect and range that Extend frames is based on.

## v1.14.21 (2026-10-24)
- Canvas size mode adds **Anchor at canvas center**: changing the size with the numbers or handles keeps the center and moves both edges together.
- The **Radial rotation** of Gradient change adds an overall rotation angle. Negative angles turn the other way, and older projects keep their one-turn default.
- Gradients in effect colors add static and moving **Linear, Radial, Square and Circular** styles. You can set the direction, count and angle and make them move over the frames of the effect range.

## v1.14.20 (2026-10-23)
- The before/after previews in the effects window are shown at the canvas size that applies after OK, with the same zoom and position for every frame. The default auto-expand style is **Expand around center**.
- Gradient change gets the existing **Color shift** and a new **Radial rotation** style. The radial style turns the colors around the center of the drawing once over the effect range.

## v1.14.19 (2026-10-23)
- The effect type tabs become a single row of **Basic / Custom**, and **Save all effects** saves the current effect list and its clipping in one go.
- Clipped reflections and afterimages of an outline also use only the outline pixels instead of the original. Auto-expanding the canvas is on by default, and **Expand around center** is added.
- The before/after previews fit the actual drawing and open in a large window when clicked. Rotation takes negative angles for the other direction, and the default anchor is the pivot.

## v1.14.18 (2026-10-23)
- New **Clip to effect above**: applies an effect only to the pixels changed by the non-clipped effect before it. Clipping a Color overlay under an Outline, for example, makes a gradient outline without touching the original.
- Effect types get **Basic effects / Custom** tabs. Save a base effect together with the clipped effects that follow it under a name, add it again from its preview card, and rename or delete it.

## v1.14.17 (2026-10-23)
- Text shown to users in the app and core moved into Korean resource files. Translations can later be added as `.resx` files per language; text without a translation is shown in Korean.
- Shortcut command IDs, saved names and built-in preset identifiers stay the same for compatibility with existing files and settings; only the display names were separated.

## v1.14.16 (2026-10-22)
- When the AI cannot find Gpixel's internal MCP tools, the chat shows a connection diagnosis. It tells apart requests that never reached the server, a wrong auth token and a connection dropped before the tool list arrived, and also shows the connection status reported by Claude Code.

## v1.14.15 (2026-10-22)
- If the Claude Code or Codex CLI is missing, AI chat can install it and sign in in a visible terminal after you confirm the install command. If npm for Codex is missing, Node.js is installed with winget or a SHA-256-verified official Node.js LTS download on Windows, and with Homebrew or nvm on macOS. The chat opens once installing and signing in are done.

## v1.14.14 (2026-10-22)
- Spatial gradients are now handled by `Color overlay`, and the old `Gradient overlay` becomes **Gradient change**. With shared color and opacity stops, the color of the whole drawing changes over time from the first to the last frame of the effect range. It supports interpolation, dithering, speed, repeat and ping-pong, and old spatial gradients are converted automatically to a `Color overlay` that looks the same.

## v1.14.13 (2026-10-22)
- The popup of effect color fields uses **exactly the same square, honeycomb, color wheel and sliders** as the main color editor. Choosing `Gradient` opens the shared gradient editor right inside the effect settings, without a separate popup or an `Edit stops` button.

## v1.14.12 (2026-10-22)
- Clicking an effect color field opens a popup with the color editor next to the main palette, recent colors and the eyedropper instead of a separate dialog. Choosing `Gradient` opens the shared gradient editor at once without going through an `Edit stops` button.

## v1.14.11 (2026-10-22)
- Afterimages follow the past frames of other effects such as Shake, Bob and Rotate. The paint range of Edge light/shade can be set from 1 to 16 px, and the horizontal and vertical strength of Squash and stretch can be set separately.
- The effect color window shows the main palette on the right and previews the canvas while you pick. Effect colors can be a solid color or a gradient and share the main gradient stop editor. The color alpha of Color overlay and Gradient overlay also counts toward strength.

## v1.14.10 (2026-10-21)
- Fixed setting Inner glow to `1~10` first and then dragging another effect past the old end, like `1~15` or `2~14`, cancelling the change. The shared timeline now grows to 15 or 14 frames, and Inner glow `1~10` and the new effect range stay independent.

## v1.14.9 (2026-10-21)
- Fixed the whole animation shrinking to 2 frames when one effect was dragged to `1~10` to add frames and another effect was then dragged over copy cells `1~2`. The earlier `1~10` and its added frames stay, and only the later effect is saved with the range `1~2`.

## v1.14.8 (2026-10-21)
- Fixed frames added by one effect disappearing when the **range number fields** of another effect were changed. Late settings events that arrive while switching effects are also ignored, so the frames added first and the effect that owns them stay as they were.

## v1.14.7 (2026-10-21)
- The effects window adds **Expand canvas to fit effects**. It enlarges the canvas **as little as needed** or while **keeping the original ratio**, so the enabled effects of the current layer are not cut off in any frame they apply to.
- Expanding keeps the drawing size and moves all layers, parts, skins and pivots together, and it undoes in one step with the effects and extended frames. If the effects already fit in the canvas, it does not expand again.

## v1.14.6 (2026-10-21)
- Fixed frames added by one effect disappearing when another effect using the same range picked a range outside the added part.

## v1.14.5 (2026-10-21)
- Playback in the effects window adds **Selected effect range only** (on by default). Turn it off to play all frames, including the copies that Extend frames will make.
- Selecting another effect in the list plays it right away from the start of its range, even while stopped. Static effects also play, so you can check their frame range.

## v1.14.4 (2026-10-21)
- Restored separate frame ranges per effect and the **Frame count / Extend** settings of each effect. The shared range of `v1.14.3` was reverted.
- The before/after previews of the effects window and the frame pictures below still work the fixed way: an effect shows only when the selected frame is inside that effect's range.

## v1.14.3 (2026-10-21)
- Effects added together in the effects window used one shared frame range; `v1.14.4` went back to a range per effect.
- Fixed the before/after previews of the effects window and the frame pictures below still showing effects outside their range.

## v1.14.2 (2026-10-21)
- Effects window frame strip: cells wrap to the next row when the row is full (instead of scrolling sideways; scrolls vertically past 3 rows). Range marks, dragging and extending past the last cell follow the rows.

## v1.14.1 (2026-10-21)
- Fixed the app suddenly closing when releasing a range drag in the effects window frame strip (for example after extending past the last cell and dragging back): on release it redrew with the cell count from the drag and read a frame that did not exist. Also fixed clicking a cell that disappeared just before redrawing, and the frame strip keeping the extended cells after removing the extension with "Original frames".
- **Error log**: an unexpected error no longer closes the app; it shows a notice ("Open log folder", "OK") and writes the details to `<settings folder>/Gpixel/Logs/crash-*.log` (latest 20). Help > **Open error log folder**. When an error forces the app to close, edited documents are saved for recovery in `Gpixel/Recovery/`.

## v1.14.0 (2026-10-21)
- Effects window **Extend frames**: makes the effect range longer (Original frames / Same ratio / First frame / Last frame / Repeat), and OK adds the frames to the animation (one undo step). The preview and frame strip show the result, and dragging the range end past the last cell of the frame strip also extends it.
- All symbol-character and emoji icons on buttons, menus, lists and the timeline (play/stop, dice, external link, arrows, star, heart and so on) became line (vector) icons; they no longer turn into color emoji with some fonts and follow the disabled and hover colors.

## v1.13.0 (2026-10-21)
- New effect **Hologram**: tint, scan lines (flowing), bright band, flicker, glitch and edge glow.
- The update window shows what changed (read from this file). If it cannot be read, it links to the release page of each version.
- The right-click list of number boxes has values suited to each field (angles 0, 15, 30, 45, 90°…, strength %, px, ms, FPS and so on), shows the unit and puts recent values at the top.
- Effect setting names and fields line up in one row.
- Clicking outside a text field ends the entry in every window (including dialogs such as the effects window).

## v1.12.0 (2026-10-21)
- **Undo history survives** closing and reopening a file (saved in the app data folder; history of deleted, moved or externally changed files and old history is cleaned up automatically). Turn it on and set the retention period and maximum size in Preferences.
- **Right-click on a number box = list of example values** (all number boxes). Zoom is also a number box (click = type a value, right-click = fit to screen and zoom list).
- Right-click a file > **Select image folder**: finds the folder holding the file in the tree and flashes it.

## v1.11.0 (2026-10-21)
- Canvas size mode (Ctrl+Alt+C): resize with the canvas handles, Ctrl+drag to zoom the drawing, drag inside to move it.

## v1.10.x (2026-10-20)
- Save and revert buttons on the toolbar, auto save after a short pause (time setting), revert to the saved file.
- AI chat: separate Claude/Codex tabs (keep running in the background), fix "current layer only".
- Effects window: effect palette with live thumbnails (double-click or drag in), frame strip under the preview to set the range.
- New file and new folder buttons at the top of the file browser, right-click popup on the tile grid.

## v1.9.x (2026-10-20 ~ 21)
- 15 new effects: hit flash, blink, shake, bob, appear/disappear, melt, rotate, afterimage, color cycle, shockwave ring, gradient overlay, inner glow, color replace, hue adjust, reflection (+ dithered shadow).
- Right-click the grid, tile mode and onion buttons = settings popup (onion frames before/after, strength and so on).
- Clicking outside a number or text field ends the entry.

## v1.8.0 (2026-10-20)
- Moving effects (burst, light sweep, squash and stretch), applying effects permanently.

## v1.7.0 (2026-10-20)
- Unsaved files stay in memory with a red dot on the file icon, and quitting asks once whether to save them all.
- Merging keeps the groups, skins and layers of a .gpixel file.

## v1.6.x (2026-10-20)
- Timeline selection (frames, layers, cells, effects), drag-rectangle selection, moving the selection with the arrow keys, copy and paste into a new layer.
- Temporary move tool while holding Ctrl (⌘), drawing on hidden layers, dragging skin cards to reorder.

## v1.0.0 ~ v1.5.x (2026-10-20)
- First release: auto update, GIF export, layer effects, multiple palettes, automatic group layout, shared tabs, menus and drag-to-reorder.
