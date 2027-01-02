# Third-party notices

Chickxel itself is released under the Chickxel Source-Available License (see `LICENSE`). Release builds bundle or use the following third-party components, each under its own license.

| Component | Use | License |
|---|---|---|
| [.NET runtime](https://github.com/dotnet/runtime) | Self-contained runtime in release builds | MIT |
| [Avalonia](https://github.com/AvaloniaUI/Avalonia) (Avalonia, Desktop, Themes.Fluent, Controls.ColorPicker) | Cross-platform UI | MIT |
| [AvaloniaEdit](https://github.com/AvaloniaUI/AvaloniaEdit) | Code editor of the Effect Maker and script editor (syntax colors, completion window) | MIT |
| [SkiaSharp](https://github.com/mono/SkiaSharp) / [HarfBuzzSharp](https://github.com/mono/SkiaSharp) | Rendering and text shaping (via Avalonia) | MIT |
| [Skia](https://skia.org) | 2D graphics library (via SkiaSharp) | BSD-3-Clause |
| [HarfBuzz](https://github.com/harfbuzz/harfbuzz) | Text shaping (via HarfBuzzSharp) | MIT ("Old MIT") |
| [Tmds.DBus.Protocol](https://github.com/tmds/Tmds.DBus), [MicroCom.Runtime](https://github.com/kekekeks/MicroCom) | Avalonia platform dependencies | MIT |
| [Microsoft.Data.Sqlite](https://github.com/dotnet/efcore) | Reading the Unity Hub project list (`hub.db`) | MIT |
| [SQLitePCLRaw](https://github.com/ericsink/SQLitePCL.raw) | SQLite native bindings | Apache-2.0 |
| [SQLite](https://sqlite.org) | Embedded database engine | Public domain |
| [Jint](https://github.com/sebastienros/jint) | Sandboxed JavaScript interpreter for script effects | BSD-2-Clause |
| [Acornima](https://github.com/adams85/acornima) | JavaScript parser (via Jint) | BSD-3-Clause |
| [mingw-w64](https://www.mingw-w64.org) runtime (via [zig](https://ziglang.org) `cc`) | C startup code statically linked into the Windows Explorer thumbnail handler DLL embedded in `Chickxel.exe` | ZPL 2.1 / public domain |
| [Lucide](https://lucide.dev) | Shapes of the line icons redrawn in `VectorIcons.cs` (eye, lock, copy, plus, minus, refresh, layers, file/folder plus, folder open, play, pause, dice, external link, link, arrows, move, chevrons, check, x, circle, square, diamond, triangle, grip, menu, star, heart, download, trash, pencil, save, corner arrows, book image, image, image off, sparkles, globe, coffee, house, grid 3x3, eraser, film, image down, maximize 2, ratio, crown, settings, crosshair, sliders horizontal, undo 2, redo 2, circle alert, columns 2, info, clock, loader circle, package, upload, code, book open, graduation cap, mouse pointer click, log in, log out, circle user, user plus, languages, store, bold, italic, align left, align center, align right, flip horizontal 2, flip vertical 2, pipette, monitor, plug, rotate cw, shuffle, brush, message square, shirt, type, paint bucket, app window, skip back, skip forward, repeat, chart spline, panel left, palette, bot, move, rotate 3d, scale 3d, flame, blend, corner left down, flag, volume 2, footprints, bone) | ISC |
| [Simple Icons](https://simpleicons.org) | Discord, GitHub and Google logo paths ([`discord.svg`](https://github.com/simple-icons/simple-icons/blob/develop/icons/discord.svg), [`github.svg`](https://github.com/simple-icons/simple-icons/blob/develop/icons/github.svg), [`google.svg`](https://github.com/simple-icons/simple-icons/blob/develop/icons/google.svg)) in the app's `VectorIcons.cs` (Help menu, About, crash and AI chat Discord buttons; sign-in buttons of the Chickxel account window) and on the website's Discord buttons (the logos are trademarks of Discord Inc., GitHub Inc. and Google LLC) | CC0 1.0 |
| [Galmuri](https://github.com/quiple/galmuri) 2.40.4 by Lee Minseo | Pixel fonts of the Text layer effect (Galmuri7, Galmuri9, Galmuri11, Galmuri11 Bold, Galmuri11 Condensed, Galmuri14, GalmuriMono7, GalmuriMono9 and GalmuriMono11 BDF files embedded in `Chickxel.Core`; license text in `src/Chickxel.Core/Text/Fonts/Galmuri-LICENSE.txt`, shipped as `Licenses/Galmuri-LICENSE.txt` next to the app) | SIL OFL 1.1 |
| [NeoDunggeunmo](https://github.com/neodgm/neodgm) 1.601 and [NeoDunggeunmo Pro](https://github.com/neodgm/neodgm-pro) 1.020 by Eunbin Jeong | Text layer fonts (unmodified `neodgm.ttf`, `neodgm_code.ttf` and `NeoDunggeunmoPro-Regular.ttf`, gzip-compressed and embedded in `Chickxel.Core`; shipped as `Licenses/NeoDunggeunmo-LICENSE.txt` and `Licenses/NeoDunggeunmoPro-LICENSE.txt`) | SIL OFL 1.1 |
| [GNU Unifont](https://unifoundry.com/unifont/) 18.0.01 by Roman Czyborra, Paul Hardy et al. | Text layer font (unmodified BDF, gzip-compressed and embedded in `Chickxel.Core`; shipped as `Licenses/Unifont-LICENSE.txt`) | SIL OFL 1.1 (dual-licensed with GPL-2.0-or-later + font embedding exception; used under the OFL) |
| [Cozette](https://github.com/the-moonwitch/Cozette) 1.30.0 | Text layer font (unmodified `cozette.bdf`, gzip-compressed and embedded in `Chickxel.Core`; shipped as `Licenses/Cozette-LICENSE.txt`) | MIT |
| [Spleen](https://github.com/fcambus/spleen) 2.2.0 by Frederic Cambus | Text layer fonts (unmodified 5×8, 6×12 and 8×16 BDF files, gzip-compressed and embedded in `Chickxel.Core`; shipped as `Licenses/Spleen-LICENSE.txt`) | BSD-2-Clause |
| [Universal Animation Library](https://quaternius.com/packs/universalanimationlibrary.html) and [Universal Animation Library 2](https://quaternius.com/packs/universalanimationlibrary2.html) (free Standard editions) by Quaternius | Built-in motions and mannequin of the 3D model import (26 clips, resampled and quantized by `tools/build-motion-library.py`, embedded in `Chickxel.Core`) | CC0 1.0 |
| DawnBringer 32 palette by DawnBringer | Default palette colors | Freely shared by the author |

## Online content

- **Lospec palettes** (`팔레트 웹(Lospec)…`): palette lists and example images are fetched at run time from [lospec.com](https://lospec.com/palette-list) only when that window is opened. Palettes and example images belong to their respective authors; nothing from Lospec is bundled with Chickxel.
- **Claude chat**: uses the user's own locally installed [Claude Code](https://docs.anthropic.com/en/docs/claude-code) CLI and its login. Chickxel does not bundle or redistribute Claude Code; usage is subject to Anthropic's terms.

The full license texts of the MIT, BSD-2-Clause, BSD-3-Clause, Apache-2.0 and ISC licensed components are available at the linked project pages. The license texts of all bundled fonts (SIL Open Font License 1.1, MIT, BSD-2-Clause) ship with the app in `Licenses/`.
