# Änderungen

Dies ist eine Übersetzung von CHANGELOG.md (englisches Original) mit denselben Versionsüberschriften.

## v1.14.182 (2027-01-02)

### Hinweise zu Leinwandgröße und Transformieren direkt auf der Leinwand
- Beim Ändern der Leinwandgröße und beim Transformieren stehen unten links auf der Leinwand Hinweise: Einen Griff zu ziehen streckt das Bild mit, mit der rechten Taste ändert sich nur die Größe.
- Sind Pixel ausgewählt, stehen dort die Tastenkürzel zum Skalieren und Drehen: Strg+T für die Auswahl und Alt+Umschalt+C für die Auswahl in allen Frames. Geänderte Tastenkürzel werden so angezeigt, wie du sie eingestellt hast.

### Mehr Wege zur Leinwandgröße
- Unten in der linken Werkzeugleiste gibt es jetzt die Schaltflächen **Leinwandgröße** und **Ganze Ebene transformieren**. Sie erscheinen nur, wenn das Fenster hoch genug ist.
- Auch im Rechtsklickmenü der Vorschau und der Dokument-Tabs kannst du **Leinwandgröße…** wählen.

### Das Werkzeug „Region“ heißt jetzt „Hitbox“
- Werkzeug, Fenster und Menüs heißen jetzt **Hitbox** oder **Hitboxen**. Bedienung, deine Tastenkürzel und gespeicherte Dateien bleiben gleich.
- Auch das Handbuch verwendet den neuen Namen und zeigt ein neues Bild eines Angriffs-Frames.

## v1.14.181 (2027-01-02)

### Knochen setzen und animieren per KI-Chat
- Schreib im KI-Chat zum Beispiel „Setz dieser Figur Knochen ein und mach eine Geh- und eine Laufanimation“, und die KI setzt Knochen in ein Bild in Seitenansicht und erstellt Steh-, Geh- und Laufanimationen als neues Dokument. Das Originalbild bleibt unverändert.
- Vor dem Erstellen kann die KI Knochen und Frames als Bilder prüfen und falsch aufgeteilte Teile und verschobene Gelenke korrigieren.
- Die Funktion wird noch verfeinert, deshalb trägt ihr Name jetzt den Zusatz Beta: **Bearbeiten > Knochen setzen und animieren (Beta)…**

## v1.14.180 (2027-01-02)

### Eine einzelne Seitenansicht mit Knochen versehen und gehen und laufen lassen
- **Bearbeiten > Knochen setzen und animieren…** findet Körper, Schwanz, Arme, Beine und Knochen in einer einzigen Seitenansicht und erstellt die gewählte Bewegung (Stehen, Gehen oder Laufen) als neues Dokument. Mit **Alle drei erstellen** entstehen alle drei in einem Dokument mit den Tags `idle`, `walk` und `run`, bereit für den Bewegungstest.
- Es erkennt selbst, ob die Figur vier oder zwei Beine hat und wohin sie schaut, und kopiert das nahe Bein abgedunkelt, wenn das ferne Bein nicht gezeichnet ist. Gelenke ziehen oder Teile bemalen korrigiert das Ergebnis.
- Es bewegt die Originalpixel, ohne neue Farben zu erzeugen, und aufgesetzte Füße rutschen nicht. Die Prüfergebnisse zeigen Rutschen, Schweben und Brüche und wie schnell die Figur im Spiel laufen soll (px pro Sekunde).

![Gehen und Laufen aus einem Küken in Seitenansicht](https://1000pro-1997.github.io/Chickxel/assets/changelog/sprite-rig.gif)

### Eingebaute Bewegungen und Sheets je Richtung beim 3D-Modell-Import
- Die Schaltfläche **Bewegungen** im Importfenster hängt eingebaute Bewegungen wie Gehen, Laufen und Angriffe an ein Modell mit menschenähnlichem Skelett, auch wenn die Knochen anders heißen. Ohne Modell beginnt es mit der Gliederpuppe.
- **Richtungen** (1–16) rendert dieselbe Bewegung aus mehreren Richtungen mit einem Tag je Richtung (`walk_down`, `walk_left` …), und das Sheet wird mit einer Zeile je Richtung exportiert. Neue Vorgabe **Geh-Sheet in 8 Richtungen, 64 px**.
- **Auf der Stelle** hält vorwärts laufende Bewegungen am Platz, und **Feste Frame-Anzahl** teilt einen Zyklus gleichmäßig in so viele Frames, ohne den ersten am Ende zu wiederholen.

![Gehen der Gliederpuppe in 8 Richtungen](https://1000pro-1997.github.io/Chickxel/assets/changelog/model-directions.gif)

### Die Anleitung erklärt die Neuerungen und listet die offiziellen Effekte und Pinsel im Store
- Die Anleitung (Website und F1) erklärt jetzt Knochen setzen und animieren, die eingebauten 3D-Bewegungen und die Sheets je Richtung und listet die offiziellen Effekte und Pinsel im Store, mit neuen Bildern und Clips.
- Im Anleitungstext erscheinen dieselben Symbole wie auf den Schaltflächen der App in denselben Farben, sodass man Schaltflächen ohne Beschriftung leicht findet.

### Weitere Korrekturen und Verbesserungen
- Schaltflächen- und Menünamen wurden in vielen Sprachen überarbeitet.
- Die Kopfzeile des KI-Bereichs in Werkstatt, 3D-Modell und VFX hat jetzt zwei Zeilen, sodass der Titel die KI- und Modellauswahl nicht mehr überdeckt.
- Die Kommentare im Startcode eines neuen Skripts erscheinen jetzt in der Sprache der Oberfläche.
- Das KI-Statusfenster schiebt bei vier CLI-Karten seine unteren Zeilen nicht mehr aus dem Blick; nur die Kartenliste scrollt.
- Der Installationshinweis für Antigravity wiederholt das Possessivpronomen vor dem Konto nicht mehr („dein dein Google-Konto“ und Ähnliches in anderen Sprachen).

## v1.14.179 (2027-01-02)

### Google Antigravity in der KI-Liste (Beta)
- Wähle **Antigravity (Beta)** in der KI-Liste, um mit deinem Google-Konto (kostenlos oder mit einem Tarif wie Google AI Pro oder Ultra) zu zeichnen und zu bearbeiten. Ein API-Schlüssel ist nicht nötig.
- Verwendet wird die auf deinem Computer installierte Antigravity CLI (`agy`). Falls sie noch fehlt, hilft dir das Chatfenster bei Installation und Anmeldung.
- Wähle das Modell (Gemini, Claude und weitere, die dein Konto anbietet) und den Aufwand. Der Ring oben zeigt, wie viel vom Limit deines Tarifs verbraucht ist.
- Nutzbar sind nur die Werkzeuge von Chickxel und, wenn du darum bittest, die Websuche. Deine Dateien bleiben unberührt, Befehle werden nicht ausgeführt, und deine eigenen Antigravity-Einstellungen und dein Verlauf bleiben getrennt.

### 20 neue offizielle Effekte im Store
- Der Online-Store hat 20 neue offizielle Skript-Effekte: Schwindelsterne, Schlafende Zzz, Emote-Pop, Heilaura, Trefferfunke, Cartoon-Puff, Landestaub, Speedlines, Schildblase, Magischer Kreis, Seele entweicht, Neonschild, Pixel-Sortierung, Bewegungsunschärfe, Retro-Palette, Tag-Nacht-Zyklus, Laufende Ameisen, Abklingzeit-Uhr, Rankenwuchs und Im Wasser stehen.
- Jeder hat eigene Einstellungen (Position, Größe, Tempo und Farben, die du in Verläufe umwandeln kannst) sowie Name, Beschreibung und Einstellungsnamen in jeder App-Sprache.
- Sie lassen sich auch in der vorigen Version installieren und nutzen.

![Küken mit offiziellen Store-Effekten](https://1000pro-1997.github.io/Chickxel/assets/changelog/store-effects.gif)

### Skript-Effekte mit Zahlentabellen laufen schneller
- Skript-Effekte, die Zahlen in Array-Literalen halten, etwa eine Farbtabelle oben (`const PALETTE = [0x1d2b53, …]`) oder `[x, y, -1]` in `render`, laufen jetzt auf dem schnellen Pfad statt im langsameren Interpreter, mit demselben Ergebnis.
- Effekte wie Retro-Palette, Emote-Pop und Schwindelsterne zeichnen 30- bis 300-mal schneller.

## v1.14.178 (2027-01-01)

### Verschachtelte Ebenen aus ihrer Gruppe ziehen
- Zieht man eine Ebene unter das Ende ihrer Gruppe oder darüber, wird sie aus der Gruppe genommen; weiteres Ziehen holt sie weitere Stufen heraus.
- Ziehen nach links holt sie weiterhin eine Stufe heraus und macht jetzt weiter, solange der Zeiger außerhalb des Blocks des jeweiligen Elternteils ist.

![Eine Ebene aus ihrer Gruppe ziehen](https://1000pro-1997.github.io/Chickxel/assets/changelog/layer-drag-out.gif)

### Schaltfläche **Bild bearbeiten** unter Schnappschüssen im KI-Chat
- Leinwand-Schnappschüsse und fertige Bilder im KI-Chat haben jetzt neben Bild einfügen eine Schaltfläche **Bild bearbeiten**.
- Sie öffnet das Bild zum Markieren: darauf zeichnen oder Kommentare hinzufügen und die KI bitten, diese Stellen zu ändern (wie ein Klick auf das Bild).

![Ein fertiges Bild im KI-Chat bearbeiten](https://1000pro-1997.github.io/Chickxel/assets/changelog/chat-edit-image.gif)

### F1-Anleitung auf Indonesisch, Vietnamesisch und Thai, und aktualisierte Anleitung
- Die F1-Anleitung und die Anleitung auf der Website gibt es jetzt auch auf Indonesisch, Vietnamesisch und Thai.
- Neue und aktualisierte Seiten: ein VFX-Kapitel, Regionen, Mischmodi und Schnittmasken, Wiederherstellung, Aseprite- und PSD-Dateien, Zeitraffer, indizierte Farben, Stapelexport, das Terminal und die CLI sowie die Pinsel- und Formstift-Sets.
- F1 im Regionswerkzeug und im Asset-Manager öffnet die passende Seite.

### Erhaltene Pinsel erscheinen in der Pinselliste
- Aus dem Store erhaltene Pinsel lassen die Pinselliste nicht mehr leer, wenn sie erst nach dem Öffnen des Bedienfelds fertig geladen sind.

## v1.14.177 (2026-12-30)

### Chickxel im Terminal mit dem Befehl `chickxel`
- Nachdem du Chickxel einmal gestartet hast, funktioniert der Befehl `chickxel` in neuen Terminals (PowerShell, cmd, Terminals unter macOS und Linux), auch bei der als ZIP geladenen App.
- Nur `chickxel` öffnet den Terminal-Bildschirm: Küken und Logo, Befehle für den Einstieg, Links zu Website, Discord, GitHub und Asset-Shop sowie ein Eingabefeld unten.
- `/export` und `/pixelate` fragen Datei und Format Schritt für Schritt ab. `/help` zeigt alle Befehle in Gruppen, `/help call` die vollständige Verwendung eines Befehls.
- Die Texte folgen der in Chickxel gewählten Sprache.

![Der Startbildschirm von Chickxel in einem Terminal](https://1000pro-1997.github.io/Chickxel/assets/changelog/terminal-home.png)

### Projekte und VFX ohne Fenster ansehen und bearbeiten
- `chickxel call <Datei> <Werkzeug>` führt jedes der 87 Bearbeitungswerkzeuge von KI-Chat und MCP ohne Fenster aus: Zeichnen und Füllen, Ebenen und Frames, Effekte, Tilemaps, VFX-Vorlagen und Emitter. Änderungen werden gespeichert.
- `chickxel batch` führt mehrere Werkzeuge nacheinander aus und speichert einmal; schlägt eines fehl, wird nichts gespeichert. `chickxel view` zeichnet ein Bild, die Frames oder eine VFX-Vorschau mit Blöcken ins Terminal.
- KI-Agenten wie Claude Code oder Codex sehen den aktuellen Stand und bearbeiten ihn, ohne Chickxel zu öffnen. `chickxel tools` listet die Werkzeuge und ihre Argumente, `--json` liefert Ergebnisse als JSON.
- Ziele sind .chickxel-Projekte, Bilder wie PNG (daneben als .chickxel gespeichert), VFX-JSON-Dateien und deine VFX (`vfx:<Name>`, aufgelistet mit `chickxel vfx-list`). `chickxel new` erstellt ein leeres Projekt.

## v1.14.176 (2026-12-28)

### VFX: Partikeleffekte für Game-Engines erstellen
- Die neue Seite **VFX** im Werkstatt-Tab (direkt nach Effekte) baut Spieleffekte (Explosionen, Treffer, Hiebe, Feuer, Heilung, Auren, Wetter …) aus Emittern auf, wie die Partikelsysteme in Unity und Godot, und spielt sie live ab, während du Werte änderst.
- Jeder Emitter hat Emission (Rate, Bursts, Verzögerung), Lebensdauer, Spawn-Form, Richtung und Tempo, Schwerkraft und weitere Kräfte, Luftwiderstand, Rauschen, Drehung, Größe und Farbe über die Lebensdauer, ein Partikelbild (eingebaute Formen, die aktuelle Ebene, die Frames des Dokuments oder ein PNG, mit Frame-Animation), additives Leuchten, Spuren und Sub-Emitter.
- **Exportieren** schreibt native Engine-Assets: ein Unity-Prefab mit einem Particle System pro Emitter, eine Godot-4-Szene mit GPUParticles2D-Nodes oder ein gebackenes Sprite-Sheet. Erneutes Exportieren erhält die Referenzen der Dateien.
- 30 Standardeffekte (Explosion, Trefferfunken, Feuer, Heilung, Regen, Schnee …) sind als erhaltene VFX in der VFX-Liste, im VFX-Bereich des Animation-Tabs und im Asset-Manager enthalten. Bearbeitest du einen, wird deine eigene Kopie gespeichert; **Standard-VFX wiederherstellen** im Asset-Manager holt gelöschte zurück. Außerdem gibt es ein KI-Feld, das Effekte mit Blick auf die Vorschau erstellt und anpasst.
- VFX sind Assets: Sie erscheinen im Asset-Manager und lassen sich als Datei weitergeben oder im Online-Store veröffentlichen.
- Öffnest du ein VFX aus dem Asset-Manager oder dem Animation-Tab, landest du auf dieser Seite. Wird der Werkstatt-Tab in ein eigenes Fenster abgedockt, kommt die VFX-Seite mit, samt eigener KI-Schaltfläche.

![Die VFX-Seite des Werkstatt-Tabs](https://1000pro-1997.github.io/Chickxel/assets/changelog/vfx-page.png)

### Spuren, Bewegungseffekte und Nachbilder
- Neue Emitter vom Typ **Band** zeichnen den Weg, den der Effekt zurücklegt (Schwerthiebe, Sprintstreifen); **Rate pro Strecke** emittiert, während sich der Effekt bewegt (Staub beim Rennen, Schrittfunken); die Textur **Akteur (Nachbild)** erzeugt Nachbilder des Objekts, an dem der Effekt hängt.
- Die VFX-Vorschau kann den Effekt entlang eines Hieb-, Sprint-, Kreis- oder Gehpfads bewegen, sodass diese Effekte ohne Ziehen sichtbar werden; die Standard-VFX Sword Trail, Dash Afterimage, Run Dust, Magic Trail und Footstep Sparks öffnen sich mit ihrem Pfad.
- Die Vorschaufigur ist jetzt das Standardküken aus Chickxel Village: Es geht mit bewegten Beinen und schaut in Laufrichtung, und beim Hieb hält es eine Waffe in der Hand (Kurzschwert, Langschwert, Katana, Axt, Speer oder Zauberstab), mit der Spur an der Klingenspitze. Nachbilder kopieren das Küken. Ein Temporegler (0,25–3×) macht Gehen, Hieb, Sprint und Kreis langsamer oder schneller; beides wird mit dem Effekt gespeichert.

### Animation-Tab: VFX an Objekte hängen
- Der Effektbereich des Animation-Tabs listet deine VFX auf: Ziehe eines auf ein Objekt, um es als Effekt hinzuzufügen, der dem Objekt folgt (mit Befestigungspunkt, Frame-Bereich und davor/dahinter), oder halte Alt gedrückt bzw. ziehe es auf eine Hierarchiezeile, um ein untergeordnetes VFX-Objekt mit eigenen Keys anzulegen.
- Der Bereich listet jetzt nur noch VFX; der Effekt Hiebspur entfällt. Nimm stattdessen das VFX Sword Trail (es hängt standardmäßig an der Waffenspitze). Hiebspuren in vorhandenen Animationsdateien werden beim Öffnen entfernt.
- VFX in einer Animation werden mit ihr exportiert: in GIF, APNG, Frame-PNGs und MP4 eingezeichnet und an Unity und Godot so übergeben, wie die nächsten beiden Abschnitte beschreiben.

![Eine Angriffsanimation mit VFX bei der Wiedergabe im Animation-Tab](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-vfx.gif)

### Unity: VFX laufen im Spiel genau wie in Chickxel
- „Animation exportieren“ nach Unity hat einen neuen Standard-VFX-Modus, Chickxel-Runtime: Chickxels eigene Partikelsimulation läuft in Unity und zeichnet das VFX aus der echten Bewegung des Objekts, sodass ein VFX in Unity bewegt genauso aussieht wie in Chickxel. Spur- und Band-VFX bleiben Spuren, mit denselben Pixeln.
- Chickxel legt die Runtime (ChickxelVfxRuntime.dll und das Skript ChickxelVfx) einmalig im Unity-Projekt unter Assets/Chickxel/VfxRuntime ab und schreibt pro VFX eine Effektdatei (.bytes). Im Prefab ist jedes VFX ein ChickxelVfx-Node unter seinem Objekt; die Animationsclips starten es und schalten die Emission ein und aus.
- Weil es der tatsächlichen Bewegung folgt, reagiert ein VFX auch, wenn dein Spiel das Objekt bewegt, dreht oder skaliert, nicht nur während des exportierten Clips.
- Nachbild-Emitter funktionieren ebenfalls; sie lesen das Sprite des Besitzers, daher schaltet Chickxel Read/Write für den geschriebenen Atlas ein.
- Pixel-Frames und Engine-Partikel stehen weiterhin in der VFX-Liste der Exportzeile zur Wahl. Godot hat noch keine Runtime und bekommt Pixel-Frames.

![Dieselbe Animation in Unity mit der Chickxel-Runtime](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-vfx-unity.gif)

![Dieselbe Animation in Unity, während Spielcode die Figur bewegt](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-vfx-unity-move.gif)

### Godot und Unity: VFX als Pixel-Frames und Exporte näher am Animation-Tab
- VFX können als Pixel-Frames an Unity und Godot gehen: Jedes VFX wird genau so gebacken, wie der Animation-Tab es zeichnet, ein Sprite pro Szenen-Frame. So bleiben Pixelspuren pixelig, und Effekte wie Eisstacheln sind auch beim Scrubben im Animation-Fenster von Unity oder im Godot-Editor zu sehen. Godot bekommt das standardmäßig; in Unity wählst du im VFX-Feld des Exportfensters „Pixel-Frames“ statt der standardmäßigen Chickxel-Runtime. „Engine-Partikel“ behält den bisherigen Partikelsystem-Export (in der Engine bearbeitbar, sieht aber anders aus).
- Objekte, die zur Kamera hin verschoben sind (Position Z), werden auch in Unity und Godot vorn gezeichnet, wie im Animation-Tab, sodass ein Schwert und seine Spur nicht mehr hinter dem Körper verschwinden. In Godot folgt die Reihenfolge Z auch dann, wenn es sich während einer Animation ändert.
- Ein Bild-Tag, eine Position oder ein anderer Wert, der in einer Animation gleich bleibt, sich aber anderswo unterscheidet, wird jetzt in dieser Animation festgehalten. Die Engine zeigt also nicht mehr den Schwert-Frame der ersten Animation oder einen Wert, der von der vorherigen Animation übrig ist.
- Bandspuren hinterlassen an der Spitze keinen runden Punkt mehr, wenn die Waffe langsamer wird. In Godot werden sie außerdem wie in Chickxel mit dem Alter dünner und blasser und hängen nicht mehr einen Frame hinterher.
- Die Key-Zeiten von Unity-Clips werden exakt geschrieben, sodass beim Scrubben im Animation-Fenster auf einen Frame das Sprite dieses Frames erscheint und nicht manchmal das vorherige.

![Dieselbe Animation in Godot 4 mit VFX als Pixel-Frames](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-vfx-godot.gif)

### VFX so sehen, wie Unity oder Godot sie zeigen
- Ein neuer Umschalter Chickxel / Unity / Godot oben in der VFX-Vorschau und im Animation-Tab zeigt Effekte so, wie der exportierte Effekt in dieser Engine aussieht. Beide Tabs teilen sich die Einstellung; Exporte und Sprite-Sheets sind nicht betroffen.
- Unity-Look: Bandspuren werden entlang ihrer Länge dünner statt mit dem Alter, gemischt wird in linearer Farbe wie in einem URP-Projekt (durchscheinende Teile wirken heller), breite, in eine Richtung zielende Formen streuen wie das exportierte Partikelsystem, und der Animation-Tab behält die Zeichenreihenfolge des ersten Frames.
- Godot-Look: Die Emission pro Strecke entfällt in VFX-Exporten (oder wird in Animationsexporten zu einer gleichmäßigen Rate), Partikelspuren ersetzen das Partikelbild, und Luftwiderstand und Tempo nach außen verhalten sich wie in der exportierten Szene.
- Beide Engine-Looks blenden Nachbild-Emitter aus (Engines haben so etwas nicht) und zeigen einen Burst in dem Frame, in dem er fällig ist, auch bei Zeit 0. Partikel nutzen in jeder Engine weiterhin andere Zufallszahlen, daher stimmen nur Stil, Timing und Formen überein.

### Flüssige Engine-Vorschau in „Animation exportieren“
- Bei Unity- und Godot-Exporten spielt die Vorschau im Fenster „Animation exportieren“ jetzt so ab wie die Engine: Sprites bewegen, drehen und skalieren sich zwischen Pixelzellen mit 50 Frames pro Sekunde, statt jeweils um ein ganzes Pixel zu springen.
- Bei GIF-, PNG- und Sprite-Sheet-Exporten zeigt die Vorschau weiterhin genau die Frames, die in die Datei geschrieben werden.

### Der VFX-Export schreibt auch die Pixel-Version und funktioniert sofort
- Beim Export eines VFX nach Unity oder Godot wird jetzt standardmäßig auch die **Pixel-Version** geschrieben: der Effekt, wie in der Vorschau in Pixel-Frames gebacken, als zerlegtes Sprite-Sheet mit einer Animation und einem fertig platzierbaren Objekt (ein Unity-Prefab mit SpriteRenderer und Animator oder eine Godot-Szene mit AnimatedSprite2D). Ihre Dateien enden auf `_pixelart`.
- Schalte sie mit **Auch die Pixel-Version exportieren** im Exportfenster aus; dort stellst du auch ihre Bildrate ein. Die Partikeldateien werden wie bisher geschrieben.
- Bei der ersten Verwendung ist der Exportordner vorausgefüllt: Assets/VFX deines zuletzt verwendeten Unity-Projekts, der Ordner vfx deines zuletzt verwendeten Godot-Projekts oder Documents/Chickxel/VFX. Ein fehlender Ordner wird jetzt als Warnung angezeigt.
- Beim Wechsel des Exportziels bleibt nicht mehr manchmal die Dateiliste des vorherigen Ziels stehen.

### Ereignis- und Tonmarker im Animation-Tab
- Die Timeline hat oben eine Ereigniszeile. Doppelklicke auf eine leere Stelle, nutze das Rechtsklickmenü oder die Flaggen-Schaltfläche in der Wiedergabeleiste, um einen Marker hinzuzufügen; Marker lassen sich wie Keys ziehen, und mehrere ausgewählte lassen sich kopieren, einfügen oder löschen (rückgängig machbar).
- Im Inspektor legst du für einen ausgewählten Marker Name, Wert (Text, Ganzzahl oder Dezimalzahl), Art (Ereignis oder Ton) und Tondatei (WAV, OGG oder MP3) fest.
- Bei der Wiedergabe leuchten Marker auf, wenn der Abspielkopf sie passiert, und Tonmarker spielen ihren Ton ab. Die Lautsprecher-Schaltfläche in der Wiedergabeleiste schaltet den Ton aus (hörbare Formate: WAV unter Windows, WAV und MP3 unter macOS, WAV und OGG unter Linux).
- Der Export nach Unity schreibt die Animation Events des Clips und ein Empfängerskript `{name}Events.cs` am Prefab (es meldet jeden Namen und Wert über EventFired und onEvent und spielt Tonmarker über eine AudioSource ab). Tondateien werden in den Exportordner kopiert.
- Beim Export nach Godot sendet der Root-Node der Szene das Signal `anim_event(event_name, value)`, und Tonmarker werden über eine Audiospur mit AudioStreamPlayer abgespielt. Exporte als GIF, APNG, PNG und MP4 enthalten weder Marker noch Ton.

![Ereignis- und Tonmarker in der Timeline des Animation-Tabs](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-events.png)

### Animation: Unity- und Godot-Animationen wieder öffnen
- **Engine-Datei öffnen** im Animation-Tab öffnet die Animation eines Unity-Prefabs, -Clips oder -Controllers oder einer Godot-4-Szene (.tscn) als neue Animation. Ein Doppelklick auf die Datei im Dateibrowser oder Ablegen funktioniert ebenfalls.
- Übernommen werden der Objektbaum, Keys für Position, Drehung, Skalierung, Aktiv und Deckkraft, Sprite-Wechsel und mehrere Animationen. Der Verlauf zwischen Keys wird zum passenden Easing oder, wenn es keines gibt, zu einer von Hand angepassten Kurve.
- Animation Events in Clips sowie Methoden- und Audiospuren aus Godot kommen als Ereignis- und Tonmarker herein. Aus Chickxel exportierte Dateien erhalten ihre Markernamen, Werte und Tondateien zurück; in der Engine angelegte Events bringen ihren Funktionsnamen und ein Argument mit.
- Das funktioniert für aus Chickxel exportierte Dateien und für in der Engine erstellte 2D-Prefabs und -Szenen. Die Originaldateien werden nicht verändert; beim Speichern entsteht eine Chickxel-Animationsdatei.
- Was sich nicht übernehmen lässt, etwa Partikel, Bone-Skinning, Sprite-Tönung und Skriptwerte, wird übersprungen und einmal aufgelistet. Als Pixel-Frames exportierte VFX kommen als einfaches Objekt zurück, das Bilder wechselt.

### Animation: Aufnahme-Schaltfläche
- Die Wiedergabeleiste hat eine rote Schaltfläche **Aufnahme**, die beim Öffnen des Tabs eingeschaltet ist. Solange sie an ist, setzt das Verschieben, Drehen oder Skalieren eines Objekts auf der Bühne oder im Inspektor wie bisher einen Key im aktuellen Frame.
- Schalte sie aus, um die Ausgangspose einzurichten, ohne Keys zu erzeugen: Werte ohne Keys ändern ihren Ausgangswert, und Werte, die schon Keys haben, verschieben ihre ganze Animation um denselben Betrag.

### Importbereich des Animation-Tabs: Tab „Zuletzt verwendet“ und Symbol-Tabs
- Die Schaltflächen über dem Importbereich sind jetzt reine Symbol-Tabs: Dateien, Animationen, Offene Dokumente und das neue Zuletzt verwendet. Fahre mit der Maus über einen Tab, um seinen Namen und seine Funktion zu sehen.
- Zuletzt verwendet listet die Bilder und Dokumente, die du im Animation-Tab hinzugefügt hast, und die Animationsdateien, die du dort geöffnet oder gespeichert hast, gefolgt von den zuletzt im Zeichnen-Bildschirm geöffneten Dateien.
- In Zuletzt verwendet öffnest du eine Datei per Doppelklick; ziehe sie auf die Bühne oder drücke Hinzufügen, um sie als Objekt hinzuzufügen.

![Der Tab „Zuletzt verwendet“ im Importbereich des Animation-Tabs](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-import-recent.png)

### Galerie-Uploads aus dem Animation-Tab: flüssiges GIF und die Animationsdatei
- Ein Upload in die Galerie aus dem Animation-Tab beginnt jetzt mit einem GIF aller Frames, zwischen den Keys flüssig gezeichnet mit bis zu 50 Frames pro Sekunde. Lange Animationen nutzen weniger Frames pro Sekunde, damit alle Frames in das Frame-Limit der Galerie passen.
- **Auch bearbeitbare Animationsdatei (.chickxel-anim) teilen** lädt statt einer Zeichnungsdatei die Animationsdatei mit all ihren Animationen hoch. Ordnerpfade dieses Computers werden entfernt.
- Die Seite des Bildes auf chickxel.com bietet das Bild (PNG/GIF) und die Animationsdatei als getrennte Downloads an. Die Animationsdatei hat ein eigenes Symbol und den Hinweis, dass sie sich im Animation-Tab von Chickxel öffnen lässt.

### VFX im Store: animierte Vorschauen, Veröffentlichen mit der Store-Schaltfläche
- Beim Veröffentlichen eines VFX entsteht jetzt eine animierte Vorschau: Der Effekt läuft einmal (oder eine Schleife) ab, mit dem Vorschauküken, wenn der Effekt eine Vorschau-Bewegung oder ein Nachbild hat (wie auf der VFX-Seite), und so eingepasst, dass der ganze Effekt zu sehen ist. Die eingebauten VFX wurden mit diesen Vorschauen auf Version 1.0.3 aktualisiert.
- Im Werkstatt-Tab (auch auf seiner VFX-Seite) veröffentlicht die Store-Schaltfläche neben deinem Konto das, woran du gerade arbeitest (das VFX, den Effekt, die Pinselform oder den Pinsel), wie die Veröffentlichen-Schaltfläche der jeweiligen Seite. Ihr Tooltip sagt, was hochgeladen wird.
- In Werkzeug-Tabs, in denen es nichts zu veröffentlichen gibt (Pixel zu 3D, 3D-Modell, Pixelieren), und wenn sich das aktuelle Element nicht veröffentlichen lässt, ist die Schaltfläche deaktiviert.

### Aseprite-Dateien öffnen (.aseprite, .ase)
- Aseprite-Import (.aseprite, .ase): Wird ein Aseprite-Dokument über Öffnen, per Drag & Drop oder im Dateibrowser geöffnet, entsteht ein neues Dokument, das Ebenen und Gruppen, Frame-Dauern, verknüpfte Cels, Tags (Name, Bereich, Richtung, Farbe), Sichtbarkeit, Sperren, Deckkraft und über die Leinwand hinausragende Cels behält. Die Originaldatei bleibt unangetastet; beim Speichern wird eine neue .chickxel-Datei geschrieben.
- Alle 19 Ebenen-Mischmodi bleiben erhalten, ebenso Mischmodus und Deckkraft von Gruppen.
- Indizierte Dokumente werden als indizierte Dokumente geöffnet; die Dokumentpalette entspricht Slot für Slot der Palette der Datei. Die Palette eines RGBA-Dokuments wird zur Dokumentpalette (einer Farbliste). Graustufen-Dokumente werden in RGBA umgewandelt, und Tilemap-Ebenen werden zu Pixeln reduziert.
- Slices werden zu Regionen (Hitboxen): Name, Farbe, Position und Größe pro Frame, 9-Slice-Mitte, Pivot und Benutzerdaten. Der Export von JSON im Aseprite-Format schreibt dieselben Slices wie das Original. Benutzerdaten von Ebenen und Tags bleiben ebenfalls erhalten.
- Alles, was sich nicht unverändert importieren ließ (Z-Index von Cels, Referenzebenen, halbtransparente Pixel in indizierten Dokumenten, Benutzerdaten am Dokument oder an Cels und so weiter), wird direkt nach dem Öffnen einmal aufgelistet.
- Aseprite-Dateien erscheinen im Dateibrowser mit einem Vorschaubild des ersten Frames (einschließlich Mischmodi), und die Dateiinfo zeigt ihre Größe und Frame-Anzahl. Wird eine auf die Leinwand gezogen, kommt das zusammengeführte Bild als Ebene hinzu.

![Eine Aseprite-Datei, mit Ebenen und Tags geöffnet](https://1000pro-1997.github.io/Chickxel/assets/changelog/aseprite-open.png)

### Photoshop-Dokumente öffnen (PSD)
- Datei › Öffnen, das Ablegen auf dem Fenster und der Dateibrowser öffnen jetzt .psd- und .psb-Dateien als neues Dokument, das die Ebenen behält. Gruppen werden zu Ebenen mit Kindern, und Ebenennamen, Sichtbarkeit, Deckkraft und Inhalte außerhalb der Leinwand werden unverändert übernommen.
- Mischmodi (18 Stück, etwa Multiplizieren, Negativ multiplizieren und Ineinanderkopieren) werden zu Ebenen-Mischmodi, Schnittmasken zu „Auf Ebene darunter beschneiden“ und Ebenenmasken zu Maskenebenen direkt über der Ebene, die sie verdecken (einschließlich Gruppenmasken, Maskendichte und deaktivierter Masken). Mischmodi, die Chickxel nicht hat, werden durch den ähnlichsten ersetzt, und die betroffenen Ebenen werden aufgelistet.
- Text-, Smartobjekt- und Füllebenen werden als die in der Datei gespeicherten Pixel importiert, Einstellungsebenen werden übersprungen. Was sich nicht unverändert übernehmen lässt, etwa Ebenenstile und weiche Maskenkanten, wird nach dem Öffnen einmal aufgelistet.
- RGB-, Graustufen-, indizierte und Bitmap-Dokumente werden unverändert gelesen, Kanäle mit 16 und 32 Bit werden auf 8 Bit reduziert, und CMYK und Lab werden ohne Farbprofil in ähnliche Farben umgewandelt.
- Große Dokumente zeigen beim Öffnen den Fortschritt und lassen sich abbrechen. Eine Leinwandseite kann bis zu 16384 Pixel lang sein.
- Die Original-PSD wird nie verändert. Beim Speichern wird gefragt, wohin die .chickxel-Datei soll.
- Der Dateibrowser zeigt PSD-Vorschaubilder, und wird eine PSD auf die Leinwand gezogen, kommt das zusammengeführte Bild als Ebene hinzu.

![Ein Photoshop-Dokument, mit seinen Ebenen geöffnet](https://1000pro-1997.github.io/Chickxel/assets/changelog/psd-open.png)

### Ebenen-Mischmodi, Schnittmasken und Maskenebenen
- Ebenen-Mischmodi: Multiplizieren, Negativ multiplizieren, Ineinanderkopieren, Abdunkeln, Aufhellen, Farbig abwedeln, Farbig nachbelichten, Hartes Licht, Weiches Licht, Differenz, Ausschluss, Addition, Subtrahieren, Dividieren, Farbton, Sättigung, Farbe und Luminanz. Wähle einen im Fenster „Mischen und Deckkraft…“ (Rechtsklick auf einen Ebenennamen in der Timeline), und die Leinwand aktualisiert sich schon bei der Auswahl. Eine Ebene mit Kindern mischt ihren ganzen Teilbaum auf einmal.
- Auf Ebene darunter beschneiden: zeigt eine Ebene nur dort, wo die Ebene direkt darunter gezeichnet ist (Rechtsklick auf einen Ebenennamen oder Frame·Ebene › Mischen, Schnittmaske, Maske). Aufeinanderfolgende beschnittene Ebenen teilen sich dieselbe Basis.
- Maskenebenen: „Maske hinzufügen“ legt eine Maskenebene über der ausgewählten Ebene an; Radieren verbirgt, Zeichnen zeigt. Mit „Als Maskenebene verwenden“ lässt sich auch jede Ebene in eine Maske verwandeln, und die Deckkraft der Maske ist ihre Stärke.
- Ebenenzeilen zeigen Markierungen für Mischen, Schnittmaske und Maske sowie den Namen des Mischmodus.
- KI-Werkzeuge können Mischmodus, Schnittmaske und Maskenrolle einer Ebene lesen und ändern (`get_document`, `set_layer`).
- Das Ebenenfenster „Deckkraft…“ heißt jetzt „Mischen und Deckkraft…“ und zeigt Änderungen schon beim Einstellen auf der Leinwand (Abbrechen macht sie rückgängig).
- Dokumente, die Mischmodi, Schnittmasken oder Masken verwenden, werden mit einer neueren Dateiversion gespeichert und lassen sich in früheren Chickxel-Versionen nicht öffnen (Dokumente ohne diese Funktionen sind nicht betroffen).

![Das Fenster „Mischen und Deckkraft“ mit der Liste der Mischmodi](https://1000pro-1997.github.io/Chickxel/assets/changelog/blend-modes.png)

### Indizierter Farbmodus: Palettenfarbe ändern, und das Bild folgt
- Bearbeiten › Farbmodus kann ein Dokument auf indizierte Farbe umstellen. Das Bild wird nur mit der Dokumentpalette gespeichert (bis zu 256 Farben), und beim Zeichnen mit einer anderen Farbe rastet sie auf die nächstgelegene Palettenfarbe ein.
- Doppelklicke auf einen Slot der Dokumentpalette oben im Farbbereich, um seine Farbe zu ändern; alles damit Gezeichnete ändert sich auf allen Ebenen und in allen Frames in einem einzigen Rückgängig-Schritt. Ziehe Slots, um sie umzusortieren.
- Beim Umwandeln wählst du die Palette aus den eigenen Farben des Bildes, einer reduzierten Farbanzahl oder einer deiner App-Paletten, wahlweise mit Dithering.
- Die Dokumentpalette wird in der Datei gespeichert und lässt sich in App-Paletten und aus ihnen kopieren.

![Die Dokumentpalette eines Dokuments mit indizierter Farbe](https://1000pro-1997.github.io/Chickxel/assets/changelog/indexed-color.png)

### Palette bereinigen
- Sieh nach, wie viele Pixel jede Farbe verwenden, und entferne dann unbenutzte Farben, führe ähnliche Farben zusammen oder sortiere nach Farbton (Bearbeiten › Farbmodus › Palette bereinigen…).

### Export als indiziertes PNG und Import von Paletten-PNGs
- Indizierte Dokumente exportieren Sheets und Frame-PNGs als indiziertes PNG (mit Palette) mit 1, 2, 4 oder 8 Bit, wobei die Slotnummern der Dokumentpalette entsprechen. Das lässt sich im Exportfenster ausschalten.
- Der GIF-Export nutzt die Dokumentpalette als globale Palette.
- Beim Öffnen eines Paletten-PNGs entsteht ein indiziertes Dokument mit dieser Palette.

### Hitboxen und Aktionspunkte (Regionen)
- Zeichendokumente können jetzt benannte Regionen enthalten: Rechtecke als Hitboxen und Punkte als Aktionspunkte, etwa eine Mündung oder eine Handposition. Mit dem neuen Werkzeug Region ziehst du auf leerer Leinwand eine auf, verschiebst sie durch Ziehen und änderst ihre Größe an einer Ecke (rastet auf Pixel ein; Regionen dürfen außerhalb der Leinwand liegen).
- Die Form einer Region wird pro Frame mit Keys festgelegt. Ein Key gilt von seinem Frame bis zum nächsten Key, und mit „Ab diesem Frame keine“ existiert eine Hitbox nur in den Angriffs-Frames. Regionen wandern mit, wenn du Frames hinzufügst, verschiebst oder duplizierst und wenn du die Leinwand skalierst, spiegelst oder drehst.
- Frame·Ebene › Regionen (Hitboxen, Aktionspunkte)… öffnet ein Fenster zum Bearbeiten von Name, Art, Farbe, Benutzerdaten und Koordinaten sowie einer optionalen 9-Slice-Mitte und eines Pivots. Die Timeline markiert die Frames, die für die ausgewählte Region einen Key enthalten. Ansicht › Regionen anzeigen blendet die Überlagerung ein und aus.
- Regionen, Tags und Ebenen können Benutzerdaten tragen (freier Text, den dein Spielcode lesen kann).
- Export: `meta.slices` und `data` von Tags/Ebenen in JSON im Aseprite-Format, Trigger-Objekte mit BoxCollider2D (von den Clips pro Frame verschoben und ein- und ausgeschaltet) und Punktobjekte in Unity-Prefabs sowie Area2D-, CollisionShape2D- und Marker2D-Nodes, die dem angezeigten Frame folgen, in Godot-Szenen.

![Eine Hitbox und ein Aktionspunkt auf der Leinwand mit dem Fenster Regionen](https://1000pro-1997.github.io/Chickxel/assets/changelog/regions.png)

### Tilemaps nach Tiled, Unity und Godot exportieren
- Datei › Exportieren hat eine neue Engine-Auswahl, Tiled. Tilemap-Ebenen werden als Tiled-JSON-Karte (.tmj) mit Tilesets (.tsj + Tile-Sheet-PNG) geschrieben.
- Ist Unity oder Godot gewählt, kannst du „Auch Tilemaps exportieren“ einschalten. Unity bekommt Tile-Sheet-Sprites, Tile-Assets und ein Prefab mit Grid und Tilemaps; Godot (4.3 oder neuer) bekommt eine TileSet-Ressource und eine Szene mit TileMapLayer-Nodes.
- Spiegelungen und Drehung, große Tiles, animierte Tiles, freie Etagen, mehrere Tilesets sowie ausgeblendete oder durchscheinende Etagen werden übernommen, sodass die Karte in der Engine genauso aussieht wie in Chickxel.
- Kachel-Innenabstand und erweiterte Ränder im Tile-Sheet verhindern, dass in der Engine Nähte zwischen den Tiles sichtbar werden.
- „Tileset exportieren…“ in der Tileset-Verwaltung exportiert nur ein Tileset ohne Karte.
- Erneutes Exportieren erhält die GUIDs und Referenzen von Unity.
- Auto-Tile-Regeln und Kollisionsformen werden nicht exportiert (die Karte enthält die resultierenden Tiles).

![Optionen für den Tilemap-Export im Exportfenster](https://1000pro-1997.github.io/Chickxel/assets/changelog/tilemap-export.png)

### Export und Konvertierung über die Kommandozeile
- Exportieren, ohne ein Fenster zu öffnen, aus einem Terminal, einer Batchdatei oder der CI: `Chickxel export <file|folder>…`. Ohne Format wird die in jedem Projekt gespeicherte Exportliste erstellt (dasselbe Ergebnis wie beim Export in der App, einschließlich Tilemap-Dateien für Tiled, Unity und Godot bei Zeilen mit eingeschaltetem Tilemap-Export); mit `--format` (sheet, png, jpg, tga, bmp, atlas, frames, gif, apng, json, unity, godot, godot-scene, mp4) wird dieses eine Format in den Ordner `--out` geschrieben. `--scale`, `--tag`, `--frames`, `--recursive`, `--on-save`, `--dry-run`, `--quiet`, `--json` und `--log` stehen zur Verfügung, und auch Animationsdokumente (.chickxel-anim) werden akzeptiert.
- `Chickxel pixelate <image|folder>… --preset <name|file>` konvertiert einen Ordner voller Bilder mit einem Pixelieren-Preset (PNG oder .chickxel). `--list-presets` zeigt die Namen, und `--export-preset` schreibt ein Preset in eine Datei, um es auf einem anderen Computer zu verwenden. Automatisch optimierende Presets mit Zeitlimit können von Lauf zu Lauf leicht unterschiedliche Ergebnisse liefern (`--list-presets` kennzeichnet sie); setze `"Seconds"` in der Preset-Datei auf 0, wenn du jedes Mal dasselbe Ergebnis brauchst.
- Die Exit-Codes sind 0 (Erfolg), 1 (etwas ist fehlgeschlagen oder wurde übersprungen) und 2 (falsche Verwendung). Zeilen, deren gespeicherter Exportort außerhalb des Projektordners liegt, werden nur mit `--allow-outside` geschrieben. `Chickxel --help` erklärt den Aufruf aus jeder Shell.

### Ordner stapelweise exportieren
- Datei › Ordner stapelweise exportieren…: findet die Projekte in einem Ordner (wahlweise auch in den Unterordnern) und erstellt ihre gespeicherten Exportlisten in einem Durchgang. Jede Datei zeigt, wie viele Exportzeilen sie hat; wähle die gewünschten aus und starte, mit Fortschrittsbalken, Abbrechen, Ergebnisübersicht und einer Liste der Fehlschläge.

![Das Fenster „Ordner stapelweise exportieren“](https://1000pro-1997.github.io/Chickxel/assets/changelog/batch-export.png)

### Zeitraffer des Zeichnens
- Zeichne deinen Zeichenvorgang auf und exportiere ihn als GIF, APNG oder MP4 (**Datei › Zeitraffer exportieren…**). Solange die Aufzeichnung läuft, wird bei jeder Änderung am Dokument ein Einzelbild des bearbeiteten Frames festgehalten, und rückgängig gemachte Aktionen kommen im Video nicht vor.
- Im Exportfenster legst du die Gesamtlänge (Sekunden) oder eine Zeit pro Frame (ms), die Skalierung, die Haltedauer des letzten Frames und den Hintergrund (transparent oder eine Farbe) fest und prüfst das Ergebnis in der Vorschau. MP4 braucht ffmpeg.
- Die Aufzeichnung wird in der Projektdatei (.chickxel) gespeichert, mit bis zu 4.000 Einzelbildern und 16 MB; darüber hinaus wird sie gleichmäßig ausgedünnt. In der bearbeitbaren Datei, die in die Galerie hochgeladen wird, ist sie nicht enthalten.
- Die Aufzeichnung ist standardmäßig aus, weil sie Projektdateien größer macht. Schalte sie für ein Dokument im Exportfenster ein (dort kannst du seine Aufzeichnung auch leeren) oder für alle neuen Dokumente unter **Einstellungen › Allgemein › Zeitraffer**.

![Das Fenster „Zeitraffer exportieren“](https://1000pro-1997.github.io/Chickxel/assets/changelog/timelapse.png)

### Nie gespeicherte Dokumente bleiben als Wiederherstellungskopien erhalten
- Neue Dokumente, die du noch nicht gespeichert hast, und importierte Bilder, die noch nicht als .chickxel gespeichert sind, werden jetzt bei jeder Bearbeitungspause separat im Einstellungsordner der App gesichert. Wird die App unerwartet beendet (Absturz, erzwungenes Beenden, Stromausfall), bietet der nächste Start an, die geöffneten Dokumente wiederherzustellen.
- Auch Dokumente, die du ohne Speichern schließt, werden aufbewahrt, standardmäßig 7 Tage. Stelle sie unter Datei › Wiederherstellungskopien anzeigen… wieder her oder lösche sie.
- Wiederhergestellte Dokumente öffnen sich als neue, nie gespeicherte Dokumente; es wird also keine Datei überschrieben, bis du einen Speicherort wählst.
- Unter Einstellungen › Allgemein › Wiederherstellung schaltest du die Funktion aus oder änderst die Aufbewahrungsdauer (standardmäßig an).
- Wenn ein Fehler die App zum Beenden zwingt, erscheinen die geänderten Dokumente, die sie in diesem Moment sichert, beim nächsten Start jetzt im selben Fenster.

![Das Fenster der Wiederherstellungskopien](https://1000pro-1997.github.io/Chickxel/assets/changelog/recovery.png)

### Formstift: mehrere Formen wählen, dann zufällig oder der Reihe nach
- Die Formkacheln beginnen mit einer Misch-Kachel für alle Formen, die standardmäßig ausgewählt ist. Klicke auf eine Form, um nur diese zu verwenden, oder wähle mit Strg+Klick (⌘ auf dem Mac) mehrere aus, auch nicht benachbarte.
- **Reihenfolge** (Zufällig oder Der Reihe nach) bestimmt jetzt nur noch, wie der nächste Stempel unter den gewählten Formen ausgesucht wird. Es ist eine einzige Einstellung für den Formstift und gilt auch für erhaltene Sets; die alte Reihenfolge „Gewählte“ entfällt.

### KI-Chat: eine Unterhaltung über alle KIs hinweg, neue Modellauswahl
- KI und Modell werden jetzt in einer gemeinsamen Auswahl gewählt: Durchsuche alle Modelle, wähle links eine KI und rechts ihr Modell, und stelle mit dem Regler unten den **Aufwand** fürs Nachdenken ein (Claude und Codex).
- Die Auswahl-Schaltfläche zeigt KI, Modell und Aufwand (z. B. „Claude Opus 4.8 Mittel“), und ein Ring daneben füllt sich je nachdem, wie viel vom Kontext der Unterhaltung genutzt ist. Fahre mit der Maus darüber, um die Token-Anzahl und deine 5-Stunden- und Wochenlimits zu sehen (Claude und Codex).
- Ein Wechsel der KI mitten im Chat behält dieselbe Unterhaltung bei. Die neue KI erhält eine Zusammenfassung dessen, was sie noch nicht gesehen hat, und beim Zurückwechseln wird die eigene Sitzung der früheren KI fortgesetzt.
- KIs, bei denen du nicht angemeldet bist, zeigen in der Auswahl statt Modellen eine Schaltfläche **Anmelden** (oder Installieren / Verbinden).
- Frühere Chats aller KIs stehen in einer gemeinsamen Liste, die zeigt, welche KI und welches Modell zuletzt geantwortet hat. Vorhandene Chats werden automatisch zusammengeführt.
- Die KI-Felder in den Werkzeug-Tabs (Werkstatt, 3D-Modell, VFX …) nutzen dieselbe Auswahl.
- Diese KI-Felder sind jetzt anfangs geöffnet. Schließt du eines, bleibt es beim nächsten Öffnen des Werkzeugs geschlossen, bis du es wieder öffnest.

![Die KI- und Modellauswahl im KI-Chat](https://1000pro-1997.github.io/Chickxel/assets/changelog/ai-model-picker.png)

### Die KI legt gleichartige Varianten in Skins ab
- Erstellt die KI eine Reihe gleichartiger Dinge mit denselben Frames, etwa fünf Nutzpflanzen mit je vier Wachstumsstufen, zeichnet sie die Stufen einmal als Frames und legt jede Variante in einer eigenen Skin ab, sodass die Timeline nicht mehr mit jeder Variante wächst.
- Neue Beispielanfrage in der Hilfe des KI-Chats: Wachstums-Sprites für fünf Nutzpflanzen, mit Stufen als Frames und einer Skin pro Pflanze.

### Der Asset-Manager ist ein einziger Bildschirm, Updates werden einmal täglich geprüft
- Die Tabs Installiert, Store und Updates des Asset-Managers sind zu einem Bildschirm zusammengelegt. Den Store durchstöberst du auf der Website mit Store durchsuchen in der Symbolleiste; „In Chickxel öffnen“ auf der Website öffnet ein Fenster nur mit diesem Paket, in dem du Vorschau und Details siehst und es installierst. Nach der Installation ist das Asset im Asset-Manager ausgewählt.
- Assets mit einer neueren Version zeigen sie in ihrer Zeile und haben in den Details eine Schaltfläche zum Aktualisieren. Die Leiste über der Liste installiert mit Alle aktualisieren alle auf einmal (mit Fortschritt und Abbrechen) und überspringt Assets, die du nach dem Erhalt geändert hast.
- Schalte Automatisch aktualisieren ein (standardmäßig aus), um nach der täglichen Prüfung neue Versionen von Assets zu installieren, die du nicht geändert hast; du erfährst, was aktualisiert wurde.
- Nach Updates wird von selbst höchstens einmal am Tag gesucht (beim Start, beim Öffnen des Asset-Managers sowie im Werkstatt-Tab und im Effect Maker). Mit Nach Updates suchen prüfst du sofort. Gibt es nichts Neues, braucht eine Prüfung nur eine einzige Anfrage.
- Installierte Assets, die im Online-Store stehen (erhalten, eingebaut oder von dir veröffentlicht), haben eine Schaltfläche **Auf Website öffnen**, die ihre Seite auf chickxel.com öffnet.

### Ein Effekt auf nur einigen Frames berechnet nur diese Frames neu
- Wird ein Effekt, der nur einige Frames abdeckt, hinzugefügt, geändert oder entfernt, werden jetzt nur die Frames neu berechnet, deren Ergebnis sich ändert: auf der Leinwand, in den Vorschaubildern der Timeline und in der Vorschau des Effektfensters. Die übrigen Frames behalten ihre fertigen Bilder.
- Effekte, die andere Frames zeichnen, etwa Nachbild, berechnen weiterhin jeden Frame neu, wenn sich ein Effekt ändert, den sie sehen. Wird nur das Nachbild selbst geändert, werden nur seine Frames neu berechnet.

### Pixelieren: Die Schaltfläche Bereinigen stoppt eine laufende Bereinigung
- Während eine Bereinigung oder Optimierung läuft, wird die grüne Schaltfläche Bereinigen neben der Preset-Liste zu einer roten Schaltfläche Stoppen; ein Klick darauf stoppt den Lauf, auch für die restlichen Presets.

### Weitere Korrekturen und Verbesserungen
- KI-Chat: Beim Öffnen des Chats bleibt nicht mehr „Wird geprüft…“ in der Kopfzeile stehen und die Schaltfläche „Neuer Chat“ deaktiviert, nachdem die Anmeldeprüfung abgeschlossen ist. Die Kopfzeile zeigt das angemeldete Konto, und „Neuer Chat“ öffnet die Liste früherer Chats.
- Das Öffnen eines Bildes, dessen Unity-.meta-Datei eine Klammer ohne Gegenstück enthält, hängt nicht mehr, während der Speicherverbrauch immer weiter wächst.
- Ein GIF, das eine unmögliche Frame-Größe angibt, wird jetzt als beschädigte Datei gemeldet, statt einen unerwarteten Fehler auszulösen.

## v1.14.175 (2026-12-26)

### VFX (Beta)
- Erstelle Partikeleffekte in der Werkstatt und sieh sie in der Live-Vorschau.
- Füge VFX zu Animationen hinzu und exportiere sie als Pixelframes oder Engine-Partikel nach Unity oder Godot.

### Bekannte Fehler
- Beim Exportieren von VFX kann ein Fehler auftreten.

## v1.14.174 (2026-12-24)

### Aufwendige Effekte frieren die App nicht mehr ein
- Einen langsamen Effekt (etwa einen Skripteffekt) hinzuzufügen oder seine Werte zu ändern, lässt die App nicht mehr hängen; das Vorschaubild eines ungespeicherten Dokuments in der Dateiliste wird in einem Arbeitsthread erstellt.
- Während ein Bild berechnet wird, ist sein Abschnitt in der Effektleiste der Zeitleiste dunkel und füllt sich mit dem Fortschritt von links.
- Die Anzeige beim Speichern und Exportieren hat eine Schaltfläche **Abbrechen** (oder Esc). Ein abgebrochenes Speichern lässt die vorherige Datei unverändert, und das Dokument bleibt als geändert markiert.
- Beim Speichern wird das erste Bild, das der Editor schon berechnet hat, als Vorschaubild verwendet, damit aufwendige Effekte nicht ein zweites Mal berechnet werden.
- Ein aufwendiger, aber endender Skripteffekt (etwa Wirbellinien auf einer großen, gefüllten Leinwand) wird nicht mehr wegen zu vieler ausgeführter Anweisungen mittendrin gestoppt: Berechnungen für Leinwand, Speichern und Export, die Fortschritt zeigen und abgebrochen werden können, erlauben 10-mal so viele Anweisungen.

### Leistungseinstellungen: Speicher, parallele Berechnung und Festplatten-Cache
- Die Einstellungen haben einen neuen Tab **Leistung**. Keine Option verändert die erzeugten Bilder.
- **Große Arrays wiederverwenden und ungenutzten Speicher freigeben**: Skripteffekte verwenden ihre großen Zahlen-Arrays wieder, statt für jedes Bild neue anzulegen, und nach 2 Sekunden ohne Berechnung gibt die App ungenutzten Speicher an das System zurück.
- **Parallele Berechnung** legt fest, wie viele Bilder und Vorschaubilder gleichzeitig berechnet werden. Automatisch berücksichtigt jetzt auch den Speicher (ein Auftrag pro 2 GB), sodass Computer mit wenig Speicher weniger gleichzeitig berechnen, statt dass der Speicher ausgeht.
- Der **Festplatten-Cache** legt Bilder, die nicht mehr ins Speicherbudget passen, im temporären Ordner ab und liest sie zurück, statt sie neu zu berechnen. Er hat eine Größenbegrenzung und eine Schaltfläche zum Leeren und wird beim Schließen der App gelöscht.

### Weitere Korrekturen und Verbesserungen
- Bei Windows-Installationen aus der Gpixel-Zeit fragte der Browser bei Chickxel-Links, ob „Gpixel“ geöffnet werden soll; jetzt steht dort Chickxel.

## v1.14.173 (2026-12-24)

### Pinsel-Engines, Aufbau, Mischmodi und Eingabekurven
- Pinsel haben eine **Engine**: Stempel, Borsten (Haare, die austrocknen), Band (eine durchgehende flache Feder), Skizze (zusätzliche Linien zu nahen Punkten) und Partikel (Funken, die fliegen und fallen).
- **Aufbau** dunkelt Überlappungen mit einer Flussmenge ab, und **Airbrush** sprüht weiter, während du stillhältst. Jeder Pinsel kann einen Mischmodus nutzen (Multiplizieren, Negativ multiplizieren, Ineinanderkopieren, Addieren, Abdunkeln, Aufhellen, Dahinter, Farbe), und **Farbe mischen** zieht die Farbe darunter mit.
- Muster lassen sich skalieren, drehen und umkehren (gedrehte Linien ergeben Schraffur) oder aus einem Bild nehmen. Ein Pinsel kann mehrere Formen der Reihe nach oder zufällig stempeln, und der **Doppelpinsel** malt nur, wo ein zweiter Stempel überlappt, oder spart diese Stellen aus.
- **Eingabe-Verknüpfungen** verbinden Druck, Tempo, Strecke, Ausblenden, Strichrichtung, Zufall, Stiftneigung oder Stiftdrehung über eine Kurve mit Größe, Deckkraft, Fluss, Winkel, Rundheit, Streuung, Farbton, Sättigung, Helligkeit oder Zweitfarbe. Klicke auf die kleine Kurve, um sie groß zu bearbeiten.
- Pinselpakete mit diesen Einstellungen brauchen die App ab 1.14.173.

### Pinsel-KI und Standardpinsel wie von der Website
- Werkstatt › **Pinsel** hat ein **KI**-Feld: Beschreibe einen Pinsel, und die KI setzt seine Werte und verfeinert sie anhand von Probestrichen.
- Die sieben Standardpinsel sind jetzt offizielle empfangene Pinsel (Globus-Symbol) wie die von der Website und lassen sich aktualisieren. Unveränderte Standardpinsel aus früheren Versionen werden durch sie ersetzt; **Standardpinsel wiederherstellen** in der Asset-Verwaltung holt gelöschte zurück.
- 21 neue offizielle Pinsel auf der Website nutzen die neuen Engines: trockene Borsten, Tintenband, Skizzenstift, Funken, Aquarell, fallende Blätter, Wiese, Schraffur, Comic-Raster und mehr.

### Rechtsklickmenüs in den Werkstatt-Listen
- Die Listen für Pinsel, Pinselformen, Formstift-Sets und Verläufe in der Werkstatt sowie die Set-Liste neben der Leinwand beim Bearbeiten eines Sets haben ein Rechtsklickmenü.
- Im Werkzeug verwenden, umbenennen, duplizieren, exportieren, veröffentlichen, in eigene Assets kopieren, **Auf die neueste Version aktualisieren** für Website-Assets, in der Asset-Verwaltung zeigen und löschen.
- Beim Wechseln von Verläufen, Pinselformen oder Sets in der Werkstatt fragt die App nicht mehr nach dem Speichern von Änderungen, die du nicht gemacht hast.

## v1.14.172 (2026-12-22)

### Werkstatt: Pinsel, Formstift-Sets und Verläufe
- Der Tab **KI-Werkstatt** heißt jetzt **Werkstatt**, mit den Seiten **Effekte**, **Pinselformen**, **Pinsel**, **Formstift** und **Verläufe**.
- **Pinsel**: Pinsel auswählen, bearbeiten und auf einer Testfläche ausprobieren (Druck und Tempo zählen). Umbenennen, Exportieren und Veröffentlichen geht auch hier; Änderungen werden sofort gespeichert.
- **Formstift**: Sets aus der Leinwand, einer Auswahl, einer Zelle oder PNGs erstellen, Formen umsortieren oder löschen, Strichvorschau ansehen und im Werkzeug verwenden oder veröffentlichen.
- **Verläufe**: Farb- und Deckkraftpunkte, Interpolation, Farbraum und Dithering mit Streifen und Pixelproben bearbeiten, dann speichern, im Verlaufswerkzeug verwenden oder veröffentlichen.
- Beim ersten Speichern von etwas Neuem leuchtet der Veröffentlichen-Knopf der Seite einmal auf. Das Pinsel-Werkzeug hat **Pinsel erstellen…** und die Zeile für eigene Formen **Pinselform erstellen…**, die die Werkstatt öffnen.

### Weitere Korrekturen und Verbesserungen
- Wenn das System den Dateidialog nicht öffnen kann, wird jetzt der Grund angezeigt, statt dass nichts passiert (unter Linux mit einem Hinweis zum Desktop-Portal).

## v1.14.171 (2026-12-22)

### Anfang und Ende verjüngen lässt sich ausschalten
- Die Gruppe Dynamik des Pinsel-Werkzeugs hat das Kästchen **Anfang und Ende verjüngen**. Ausgeschaltet folgt die Strichbreite nur Druck und Tempo, sodass das Ende dick bleibt, wenn du mit starkem Druck absetzt.
- Wieder eingeschaltet kommen die letzten Verjüngungslängen zurück.

### Erhaltene Assets lassen sich nicht unverändert exportieren
- Effekte, Verläufe, Stempelstift-Sets und Pinsel von der Website oder aus einer Paketdatei lassen sich unverändert nicht mehr exportieren, auch nicht nur umbenannte Kopien. Sobald du eines änderst, kannst du es als deines exportieren.
- Beim Export mehrerer Assets bleiben die unveränderten erhaltenen weg, und es wird angezeigt, wie viele.

### Der KI-Chat findet und nutzt Effekte und Pinsel der Website
- Mit **Assets auf der Website suchen** (verfügbare Werkzeuge in den KI-Zeicheneinstellungen, standardmäßig an) sucht die KI einen passenden Effekt oder Pinsel auf der Website und zeigt über dem Eingabefeld eine Karte: Vorschau, warum er passt, **Herunterladen** / **Nein danke** und **Auf der Website ansehen**.
- Nach dem Herunterladen zeichnet die KI damit (fügt den Effekt hinzu oder malt Striche mit dem Pinsel). Solche Downloads zählen zu den Downloads und Aufrufen des Assets.
- Am Ende fragt eine Karte **Hat Ihnen das Asset gefallen?**; **Gefällt mir** vergibt ein Like auf der Website (Anmeldung nötig).
- Die KI kann jetzt auch mit deinen Pinseln malen (dieselbe Engine wie das Pinsel-Werkzeug).

### Verlaufswerkzeug mit Formen, Bändern, Blöcken und schmutzigen Verläufen
- Das Verlaufswerkzeug hat neue Gruppen: **Form** (linear, gespiegelt, radial, Raute, Quadrat, Winkel; wiederholen, gespiegelt wiederholen, Farben umkehren), **Bänder und Blöcke** (harte Farbstufen; eine Farbe pro quadratischem Block), **Schmutz** (Stärke, Fleckgröße, Stil Körnung/Wolke/Kratzer, Seed mit Knopf für neues Muster) und **Wo malen**.
- **Wo malen** beschränkt die Füllung auf das gezogene Rechteck, lässt transparente Bereiche frei (nur über vorhandene Pixel malen, Deckkraft behalten) und mischt über das Bild statt es zu ersetzen.
- **Alle Effekte aus** kehrt zu einem einfachen linearen Verlauf zurück.

### Eigene Pinselformen
- Die Pinsel-Gruppe des Stifts (auch für Verlaufsstift, Abwedeln/Nachbelichten, Dithern, Farbe-ersetzen-Pinsel und Formumrisse; nicht für den Radierer) und die Gruppe Spitze des Pinsel-Werkzeugs haben eine vierte Form, **Eigene**: Wähle darunter eine Bildform, und der Pinsel stempelt diese Form in Pinselgröße. **Transparenz nutzen** bestimmt, ob halbtransparente Teile heller oder voll malen.
- **Form erstellen** macht aus der Auswahl, der aktuellen Zelle oder einer PNG-Datei deine eigene Form (bis 64 px pro Seite); veröffentliche sie unter **Formen verwalten…** (Asset-Manager › Pinsel) wie andere Assets.
- Die Website hat einen neuen Tab für Pinselformen mit 12 offiziellen Formen. Ein Pinsel mit eigener Form nimmt die Form beim Teilen mit.
- 12 Standardformen sind dabei: Stern, Herz, Blatt, Grasbüschel, Spritzer, Wolkenbausch, Funkeln, Borsten, Kreidekörnung, Ring, Regentropfen und Schneeflocke. Die Vorschau zeigt die Form neben durchgehenden waagerechten, welligen und senkrechten Strichen damit.

### KI-Werkstatt: Pinselformen
- Der Tab **Effect Maker** heißt jetzt **KI-Werkstatt**, mit den Seiten **Effekte** und **Pinselformen**.
- Unter **Pinselformen** zeichnest du eine eigene Form Pixel für Pixel (linke Taste malt, rechte radiert, Deckkraft für halbtransparente Pixel, bis 64 px pro Seite). Beginne mit der Zelle des offenen Bildes oder wähle eine erhaltene oder gespeicherte Form zum Bearbeiten.
- Bitte das KI-Feld um etwas wie „ein kleines Ahornblatt“, und die KI zeichnet die Form und verfeinert sie anhand eines Probestrichs. Rückgängig holt die vorige Form zurück.
- **Speichern** fügt sie der Liste eigener Formen von Stift und Pinsel hinzu; **Für Stift verwenden** setzt sie sofort ein, **Veröffentlichen…** lädt sie auf die Website.

## v1.14.170 (2026-12-22)

### Pinsel-Werkzeug mit eigenen Pinseln
- Das neue Werkzeug **Pinsel** (im Stift-Platz) malt mit selbst eingerichteten Pinseln: Spitzenform, Größe, Abstand und Textur (zufällige Sprühpunkte oder ein festes Bayer-Muster), Deckkraft und weicher Rand.
- Pinsel können am Anfang und Ende eines Strichs spitz zulaufen, Größe und Deckkraft mit dem Stiftdruck und die Größe mit der Geschwindigkeit ändern sowie Position, Größe, Farbton, Sättigung und Helligkeit streuen. Die Farbe kann Primär-, Sekundär-, zufällig eine der beiden oder entlang des Strichs wechselnd sein.
- Sechs Startpinsel sind dabei. **Pinsel verwalten…** öffnet den neuen Filter Pinsel im Asset-Manager; dort erstellen, duplizieren, umbenennen, importieren und exportieren Sie Pinsel (`.chickxel-brush`) und teilen sie mit **Online veröffentlichen**.
- Der Asset-Store der Website hat einen Pinsel-Tab mit 26 offiziellen Pinseln (die sechs Startpinsel plus Fineliner, Marker, Kreide, Kohle, Airbrush, Dithering, Streupinsel und mehr), jeweils mit Strichvorschau und kurzer Beschreibung.

![Striche mit den sechs Startpinseln](https://1000pro-1997.github.io/Chickxel/assets/changelog/brushes.gif)

### Stabilisierung, Lasso-Füllung und Wischfinger
- **Stabilisierung** (0–10) glättet die Striche von Stift, Pinsel, Radierer und anderen Ziehwerkzeugen; die Linie holt auf, wenn Sie anhalten, und endet dort, wo Sie loslassen.
- **Lasso-Füllung** (im Füllen-Platz) füllt das Innere einer gezogenen Form.
- **Wischfinger** (im Platz Abwedeln/Nachbelichten) arbeitet wie in Photoshop: Er nimmt Farbe auf und zieht sie mit, weiter bei mehr Stärke und Größe; der Stiftdruck senkt die Stärke. **Pixel schieben** verschiebt Pixel ohne neue Farben, wie Verflüssigen.

![Wischen über vier Farbstreifen](https://1000pro-1997.github.io/Chickxel/assets/changelog/smudge.gif)

![Lasso-Füllung mit linker und rechter Maustaste](https://1000pro-1997.github.io/Chickxel/assets/changelog/lasso-fill.gif)

## v1.14.169 (2026-12-19)

### Formpunkte und Anfasser im Animationsgraphen
- In der Graphansicht liegen zwischen den Keys kleine hohle Kreise (Formpunkte) auf der Kurve. Zieh einen, um diesen Abschnitt direkt zu formen; mit Shift bewegt er sich nur in eine Richtung.
- Klick auf einen Key oder Formpunkt zeigt seine Anfasser; zieh ein Ende, um Steigung und Länge zu ändern, wie im Kurveneditor von Unity oder in Blender. Shift behält die Länge, Alt bewegt nur diese Seite.
- Anfasser können frei, ausgerichtet, gespiegelt oder (bei Formpunkten) automatisch sein. Das Untermenü **Anfasser** des Keys glättet, ebnet oder begradigt sie auch.
- Rechtsklick auf die Kurve für **Formpunkt hier hinzufügen**, Rechtsklick auf einen Formpunkt zum Entfernen oder Zurücksetzen des Abschnitts. Der Unity-Export behält die Form, der Godot-Export setzt einen Key pro Frame.

### Mehr Kurvenformen und Scrollen in der Zeitleiste
- Die Formen im Key-Menü liegen jetzt im Untermenü **Kurve**, mit sechs neuen: kubisches Ein-, Aus- und Ein-/Ausblenden, Zurückziehen und Überschwingen, elastischer Start und hüpfender Start.
- Das Mausrad über den Keys scrollt jetzt seitwärts; Shift+Rad scrollt auf und ab, Strg (Cmd)+Rad zoomt die Frames und Alt+Rad die Werte des Graphen.
- Ziehen mit der mittleren Taste verschiebt die Zeitleiste.

### Leere Bilder werden nicht hochgeladen
- **In Galerie hochladen** bricht mit einem Hinweis ab, wenn ein Bild leer ist (alle Pixel transparent oder einfarbig, bei einem GIF in allen Frames), damit keine unberührte neue Leinwand aus Versehen gepostet wird.
- **Online veröffentlichen** zeigt einen Fehler, wenn die Listenvorschau leer ist. Eine animierte Vorschau gilt, sobald ein Frame etwas zeigt.

### Indonesische, vietnamesische und thailändische Texte
- Die Oberfläche auf Indonesisch, Vietnamesisch und Thailändisch zeigt ihre Übersetzungen; vorher erschien sie auf Englisch.

## v1.14.168 (2026-12-07)

### Unity-Export nutzt, was die Quelldateien schon exportieren
- Beim Export einer Animation nach Unity wird keine zweite Kopie von Bildern mehr gepackt, die die .chickxel-Quelldateien schon exportieren: Auch ein einfacher PNG-Ebenen-Atlas wird genutzt (an Ort und Stelle auf Unity umgestellt, die von Unity vergebene guid bleibt), ebenso das einfache PNG eines Dokuments mit einer Ebene und einem Skin.
- Ein in der Animation verschobener Pivot erzeugt keine Kopie mehr: Das Objekt behält das Quell-Sprite, und sein SpriteRenderer sitzt auf einem Sprite-Kindobjekt, um den Unterschied verschoben.
- Fehlt etwas, zeigt ein Fenster, was mit jeder Quelldatei geschieht (erneut exportieren, auf Unity umstellen, Ebenen und Skins ergänzen oder nur dann neu erstellen, wenn nichts nutzbar ist) und welche Objekte in den eigenen Atlas der Animation kämen; In Quellen exportieren ist hervorgehoben.

### Koreanische Dateinamen unter macOS
- Dateien, die Chickxel unter macOS speichert und exportiert, haben jetzt zusammengesetzte koreanische Namen, sodass Unity und andere Werkzeuge die Buchstaben nicht mehr zerlegt anzeigen.
- Erneutes Speichern einer älteren Datei korrigiert auch ihren Namen und ihre .meta.

### Animationsnamen und Exportzeilen
- Eine neue Animation heißt wie das Quelldokument statt „Ebene 1“, im Speicherfenster wie bei den Exportnamen; Exportzeilen mit dem Standardnamen folgen beim Speichern dem Dateinamen.
- Neue Zeilen in den Exportlisten von Zeichnen und Animation beginnen mit aktiviertem „auch beim Speichern erstellen“.

## v1.14.167 (2026-12-07)

### Unity-Export nutzt die Sprites der Quelldateien
- Beim Export einer Animation nach Unity wird keine eigene Kopie der Bilder mehr gepackt: Prefab und Clips verweisen auf die Ebenen-Sprites, die die .chickxel-Quelldateien exportieren. Fehlen diese oder sind sie veraltet, fragt die App, ob den Quelldateien ein Unity-Export hinzugefügt werden soll (alle Skins enthalten, mit Sprite Libraries, wenn es Skins gibt), und speichert ihn dort. Nicht gefundene Bilder kommen weiterhin in den eigenen Atlas der Animation.

### Flüssige Animationsexporte
- GIF-, APNG-, PNG-, MP4- und Neuer-Tab-Exporte zeichnen zwischen Keys wie die flüssige Wiedergabe (Flüssig) auf der Bühne (etwa 50 Bilder pro Sekunde). Schalte Zwischen Keys zeichnen aus, um ein Bild pro Szenen-Frame zu erhalten. Das Exportfenster hat jetzt die Bildeinstellungen (Skalierung, glatte Kanten, zwischen Keys zeichnen), und seine Vorschau spielt genauso ab.

### Zoomen und Verschieben in den Vorschauen
- Scrolle über der Zeichen- oder Animationsvorschau, um um die Maus herum zu zoomen, und ziehe mit einer beliebigen Maustaste, um zu verschieben. Die Zoom-Schaltfläche zeigt dann Manuell; Einpassen oder ein Vielfaches zentriert wieder. Ein Klick ohne Ziehen öffnet weiterhin das große Fenster (links) oder das Menü (rechts).

### Animationsvorschau, die immer abspielt
- Ein Vorschau-Bereich über dem Inspektor im Animations-Tab spielt immer ab, unabhängig von der Wiedergabeleiste: Er zeichnet wie die Bühne (gleiche Pixel, Effekte und Flüssig-Einstellung) und hat dieselben Schaltflächen wie die Zeichenvorschau: Wiedergabe/Pause mit Schleifeneinstellungen, FPS, Zoom und Hintergrund. Wähle, welche Animation er zeigt; scrolle darüber zum Zoomen und ziehe zum Verschieben (die Zoom-Schaltfläche zeigt dann Manuell, und Einpassen oder ein Vielfaches zentriert wieder). Mit eingeschaltetem Hintergrundbild zeigt die Vorschau dieses an derselben Stelle wie auf der Bühne, umgeben von der gewählten Hintergrundfarbe. Klappe ihn ein oder zeige ihn mit der Teilen-Schaltfläche am rechten Ende der Datei-Tableiste (oder in seiner Titelleiste) neben der Bühne an, wodurch die Bühne halbiert wird.

## v1.14.166 (2026-12-06)

### Miniaturen in der Dateiliste folgen Bearbeitungen sofort
- Die Dateiliste zeigt das aktuelle Bild des geöffneten Dokuments kurz nach jeder Bearbeitung, auch bei Bearbeitungen der KI über MCP, nicht erst nach einem Tabwechsel.
- Eine auf der Festplatte geänderte Datei behält ihre alte Miniatur nicht mehr bis zum Neustart der App.

### Mehr 3D-Formen: Prismen, n-seitige Pyramiden, platonische Körper, Kapseln, Rohre und Rundung
- Die 3D-Formen in Pixel zu 3D bekommen Prisma, Platonischer Körper, Kapsel und Rohr. Prismen und Pyramiden haben 3 bis 12 Seiten (dreieckig, fünfeckig, sechseckig usw.).
- Platonischer Körper erzeugt einen Tetraeder, Oktaeder, Dodekaeder oder Ikosaeder, der die Formbox ausfüllt.
- Rundung rundet alle Kanten einer Box oder die Seitenkanten eines Prismas ab; ein vierseitiges Prisma, das nach vorne zeigt, wird zum abgerundeten Rechteck.
- Rohr ist ein hohler Zylinder, dessen Wandstärke mit Rohr eingestellt wird.

### KI-Chat mit API-Schlüsseln, Ollama, OpenRouter, Grok und DeepSeek (Beta)
- Claude, Codex und Gemini können statt mit einer Anmeldung auch mit einem API-Schlüssel laufen: Den Schlüssel im Anmeldebildschirm einfügen; er wird nur auf diesem Computer gespeichert und an die CLI übergeben.
- Neue KIs in der Chatliste sprechen ohne CLI direkt mit ihren APIs: OpenRouter, Grok (xAI) und DeepSeek mit einem API-Schlüssel und Ollama mit Modellen, die auf diesem Computer laufen.
- Sie nutzen dieselben Editor-Werkzeuge wie die anderen KIs; Modelle, die schlecht mit Werkzeugen umgehen, kommen eventuell nicht weit. DeepSeek kann keine Bilder sehen.
- Gespeicherte Schlüssel lassen sich im KI-Status und in den Einstellungen entfernen.
- Wenn sie Dateien erstellen oder ordnen soll, zielt die KI (Chat und externe Verbindungen) jetzt auf ein einziges aufgeräumtes Chickxel-Projekt: Abfolgen als getaggte Frames, gleich große Varianten (Tiles, Waffen, Monster) als Skins einer Ebene.

### Die KI kann animieren: 3D-Objektebenen und der Animation-Tab
- Die KI (Chat und Externe KI-Verbindung) kann 3D-Objektebenen pro Frame drehen, verschieben und skalieren, weiche Drehungen zwischen zwei Keys auffüllen, ihren Pivot verschieben und 3D-Modelldateien als neue 3D-Ebenen hinzufügen.
- Die KI kann im Animation-Tab arbeiten: Bilder hinzufügen, Dokumente öffnen (3D-Ebenen werden zu 3D-Objekten) oder leere Gruppenobjekte anlegen, sie ändern, viele Keys auf einmal mit Easing setzen und löschen, Szeneneinstellungen ändern, gerenderte Frames ansehen und das Ergebnis zu einem neuen Tab machen.
- Die KI kann einzelne Bilddateien als Skins einer Ebene in einem Dokument sammeln (eine Skin pro Datei): Einzelbilder werden zu einem Frame, Spritesheets werden in Frames zerlegt (Raster automatisch erkannt oder vorgegebene Zellgröße bzw. -anzahl), animierte Dateien behalten ihre Frames. Der Canvas wächst und Frames werden nach Bedarf hinzugefügt.
- Zwei neue Werkzeuggruppen in den KI-Werkzeugeinstellungen, 3D-Objektebenen und Animation-Tab, lassen sich wie die anderen abschalten. Jede KI-Änderung im Animation-Tab ist dort ein Rückgängig-Schritt.

### Indonesisch, Vietnamesisch und Thai
- Die App kann jetzt auf Indonesisch, Vietnamesisch und Thai angezeigt werden und hat damit dieselben 14 Sprachen wie die Website. Wählen Sie eine unter Einstellungen > Allgemein > Sprache.
- KI-Effekte werden ebenfalls in diese Sprachen übersetzt, und die Sprachliste des Effekts zeigt Portugiesisch als `pt-BR`, den Code, den die App verwendet, sodass eine portugiesische Übersetzung als erledigt markiert wird.

### Mehrere Animationsobjekte auswählen, ziehen und löschen
- In der Liste Objekte fügt Strg+Klick ein Objekt hinzu oder entfernt es, Umschalt+Klick wählt einen Bereich aus; ziehen oder löschen Sie sie gemeinsam.
- Das Löschen eines Elternobjekts löscht jetzt auch seine Kinder, statt sie eine Ebene nach oben zu verschieben.
- Erneutes Drücken auf eine gerade ausgewählte Zeile startet ein Ziehen statt einer Umbenennung; zum Umbenennen doppelklicken und loslassen.

### Mehrere Animationen wie Gehen und Angreifen in einer Animationsdatei
- Animationen am Anfang der Wiedergabeleiste des Animation-Tabs auswählen und hinzufügen, wie Animationsclips in Unity. Objekte und Hierarchie werden geteilt; nur die Keys unterscheiden sich pro Animation.
- Ihr Menü dupliziert, benennt um, ordnet um und löscht Animationen und legt fest, ob jede in Spiel-Engines in Schleife läuft. Alles wird in einer `.chickxel-anim`-Datei gespeichert.
- Der Unity-Export schreibt einen Clip pro Animation als Zustände des Animator Controllers; der Godot-Export legt jede in den AnimationPlayer. Die erste in der Liste wird standardmäßig abgespielt.
- Ein geöffnetes Dokument auf die Bühne zu ziehen setzt seine Mitte jetzt unter die Maus, genau wie beim Ziehen einer Datei.

### Animationsobjekte per Kontrollkästchen ein- und ausschalten, mit Keys pro Frame
- Jede Zeile der Liste Objekte beginnt jetzt mit einem Kontrollkästchen, wie das Ein- und Ausschalten eines GameObjects in Unity. Abwählen blendet das Objekt und seine Kinder aus.
- Das Ändern des Kontrollkästchens setzt einen Key auf dem aktuellen Frame, sodass Objekte während einer Animation erscheinen und verschwinden können. Die Timeline zeigt das als Zeile Sichtbar, die genau an ihren Keys umschaltet.
- Der Unity-Export schreibt es als Kurve für GameObject aktiv (m_IsActive), der Godot-Export als visible-Spur.

### Animationsexport (GIF, APNG, PNG, MP4), gruppiert in der Dateiliste, und Galerie-Upload
- Exportieren… unten im Animation-Tab schreibt jede Animation als GIF, APNG, PNG pro Frame oder MP4 (benötigt ffmpeg). Die Dateien heißen `{Dateiname}@{Animation}` und landen standardmäßig neben der Animationsdatei.
- `.chickxel-anim`-Dateien erscheinen jetzt in der Dateiliste mit einer Miniatur des ersten Frames, die exportierten Dateien darunter gruppiert. Ein Klick öffnet sie im Animation-Tab (Datei > Öffnen geht auch).
- In Galerie hochladen bei angezeigtem Animation-Tab rendert die ausgewählte Animation und lädt sie als GIF oder PNG hoch.

### Skins für Animationsobjekte auswählen
- Ebenen mit Skins zeigen jetzt den Namen der aktuellen Skin rechts in ihrer Zeile der Liste Objekte; ein Klick darauf wechselt zu einer anderen Skin.
- Alle Skins kommen mit derselben Größe und demselben Pivot, sodass das Objekt beim Wechseln an seinem Platz bleibt, und sie werden in der Animationsdatei gespeichert.

### Doppelklick in der Dateiliste des Animation-Tabs öffnet die Datei in Zeichnen
- Ein Doppelklick auf ein Bild in der Dateiliste des Animation-Tabs wechselt jetzt zum Zeichnen-Bildschirm und öffnet es. Um es als Objekt hinzuzufügen, ziehen Sie es auf die Bühne oder verwenden Bild hinzufügen.
- Animationsdateien (.chickxel-anim) öffnen sich per Doppelklick weiterhin im Animation-Tab.

### Dateibereich des Animation-Tabs einklappen
- Die Ordner-Schaltfläche oben in der Werkzeugleiste des Animation-Tabs klappt den Bereich Dateien und Offene Dokumente links ein und aus, wie den Dateibereich des Zeichnen-Bildschirms. Beim nächsten Mal bleibt er eingeklappt.

### Animationsobjekte kopieren, ausschneiden und einfügen
- In der Liste Objekte kopieren und fügen Strg+C, Strg+X und Strg+V die ausgewählten Objekte samt ihren Kindern ein (auch im Rechtsklickmenü). Sie lassen sich auch in eine andere Animationsdatei einfügen.
- Duplizieren (Strg+D) kopiert jetzt auch die Kinder und funktioniert mit mehreren ausgewählten Objekten auf einmal.
- Ausgewählte Keyframes lassen sich kopieren (Strg+C), ausschneiden (Strg+X) und am aktuellen Frame einfügen (Strg+V), mit gleichen Abständen, Werten und Verläufen; Keys eines Objekts werden auf das ausgewählte Objekt eingefügt. Auch im Rechtsklickmenü der Keys.

### Im Zeichnen bearbeiten für Animationsobjekte
- Rechtsklicken Sie auf ein Objekt und wählen Sie Im Zeichnen bearbeiten, um zum Zeichnen-Bildschirm zu wechseln, die Datei oder das geöffnete Dokument zu öffnen, aus dem es stammt, und die gleichnamige Ebene auszuwählen.
- Wird die Quelle nicht gefunden, öffnet sich sein Bild als neuer Dokument-Tab.

### Bildwiedergabe in der Animation beginnt beim ersten Tag und bleibt nach dem Löschen von Keys erhalten
- Ein getaggtes Dokument, das dem Animation-Tab hinzugefügt wird, spielt zunächst nur sein erstes Tag. Ohne Tags spielt es wie bisher alle Frames.
- Das Löschen aller Wiedergabe-Keys in der Gruppe Animation des Inspektors behält jetzt bei, was gerade lief (Tag, Frame, Bereich, Schleife und Geschwindigkeit), so wie das Löschen von Positions-Keys die Position behält.

### Ein Exportfenster für Animationen (Strg+E)
- Im Animation-Tab wählen Strg+E oder Exportieren… unten GIF, APNG, PNG pro Frame, MP4, Unity oder Godot in einem Fenster. Die separaten Unity- und Godot-Schaltflächen sind dorthin umgezogen.

### Schaltfläche Animationen im Importbereich der Animation
- Der Importbereich links im Animation-Tab hat eine neue Schaltfläche Animationen, die nur Animationsdateien (.chickxel-anim) anzeigt. Doppelklicken Sie auf eine, um sie zu öffnen.

### Effekte des Elternobjekts sehen in Animation genauso aus wie in Zeichnen
- Ein Effekt auf einer Elternebene mit Mit untergeordneten kombiniert (etwa ein Umriss um eine Figur) wird beim Übernehmen in Animation auf die Teile aufgeteilt, als wäre jedes Teil damit gezeichnet worden: Ein Pixel, den der Effekt verändert hat, geht an das dort gezeichnete Teil, und ein neuer Pixel um das Bild herum (Umriss, Schatten) geht an das nächstgelegene Teil. Die Figur sieht aus wie in Zeichnen, und das Drehen eines Teils nimmt seinen eigenen Anteil am Umriss mit.
- Dauerhaft anwenden funktioniert jetzt auch für Effekte mit Mit untergeordneten kombiniert. Die veränderten Pixel werden auf dieselbe Weise auf die Kindebenen aufgeteilt (Teile wachsen bei Bedarf).
- Die Ebenendeckkraft kommt als Deckkraft des Objekts an, statt ins Bild eingebacken zu werden, sodass ein Elternobjekt auch seine Kinder ausblendet.

### Animationseffekte: Hiebspur
- Eine neue Effekt-Schaltfläche unter der Datei-Schaltfläche in der Werkzeugleiste der Animation öffnet die Liste Animationseffekte in der linken Spalte, wie die Effektliste in Zeichnen: allein füllt sie die Spalte, zusammen mit den Dateien teilen sie sie oben und unten. Jeder Effekt zeigt eine bewegte Vorschau, und es gibt ein Suchfeld. Ziehen Sie einen Effekt auf die Zeile eines Objekts in der Timeline (er beginnt an diesem Frame) oder auf ein Objekt auf der Bühne; ein Doppelklick fügt ihn dem ausgewählten Objekt hinzu.
- Hiebspur zeichnet eine Sichel dort, wo eine Waffe entlanggeschwungen ist. Standardmäßig wird sie weich in Bildschirmauflösung gezeichnet: ein heller Außenrand und ein durchscheinendes Inneres, die ausblenden. Mit In Bildpixeln malen wird derselbe Look zu Pixel-Art auf dem Bildpixel-Raster: Die Helligkeit jedes Pixels wird zu einem von drei Tönen (Rand, Licht, Bandfarbe), und das durchscheinende Innere behält drei Deckkraftstufen (35, 65, 100 %), einzelne verirrte Pixel werden entfernt. Die Bandfarbe kann eine Volltonfarbe oder ein Verlauf sein, wie die Effektfarben in Zeichnen: Ein Verlauf läuft vom Kopf der Spur zum Schwanz oder ändert sich als zeitabhängige Farbe, während der Effekt läuft: Die neueste Kante ist hell, ältere Teile werden dünner, gedithert und blenden einige Frames nach dem Ende des Effekts aus. Als Spitze gilt der Pixel, der am weitesten vom Pivot des Objekts entfernt ist, setzen Sie den Pivot also an den Griff.
- Die KI kann die Animationen des Animation-Tabs verwalten (neu, auswählen, umbenennen, Schleife, löschen) und legt eine andere Bewegung in eine eigene benannte Animation, statt Keys hinter der aktuellen anzuhängen.
- KI-Chatfenster: Ist das Fenster schmal, schrumpfen die Schaltflächen Bild, Canvas anhängen, Skizzenblock und Nur aktuelle Datei (die Symbole bleiben, die Namen werden gekürzt; beim Überfahren erscheinen voller Name und Beschreibung), und Senden bleibt immer vollständig sichtbar.
- Der Animation-Tab ist nicht mehr als Beta markiert; stattdessen sind die Animationseffekte als Beta markiert.
- Effekte erscheinen als Balken in der Timeline: ziehen zum Verschieben, die Enden ziehen zum Verlängern, Rechtsklick oder Entf zum Entfernen. Die Effekteinstellungen (Frames, Farben, Spurlänge, Bandbeginn, Dithering, davor) erscheinen oben im Inspektor. Jede Animation behält ihre eigenen Effekte, und sie werden in GIF-, Video- und Bildexporte gezeichnet.

### Animations-Timeline: Zeile Alle und Key-Markierungen
- Die oberste Zeile der Timeline, Alle, sammelt die Keys aller Objekte pro Frame. Klicken Sie dort auf einen Key, um alle Keys dieses Frames auszuwählen (und zu ziehen), oder auf den Namen, um alle Keys auszuwählen.
- Frames mit mindestens einem Key bekommen eine kleine Markierung unter den Framenummern.

### Animation öffnet sich dort wieder, wo Sie aufgehört haben
- Animationsdateien öffnen sich in Tabs über der Bühne, wie Dokumente in Zeichnen. Neu und Öffnen fügen einen Tab hinzu, und jeder Tab behält sein eigenes Rückgängig, seine Auswahl und seinen Frame.
- Die Animationsdateien, die im Animation-Tab geöffnet waren, öffnen sich beim nächsten Start von Chickxel wieder, mit demselben ausgewählten Tab.
- Hintergrundbild und die Einrast-Schaltflächen sind in die obere Leiste neben die KI-Schaltfläche gewandert (sie bleiben über der Bühne, wenn Animation in einem eigenen Fenster ist).
- Das Öffnen einer Animationsdatei übernimmt Änderungen aus ihren verknüpften Dokumenten (neue Effekte usw.) sofort, statt erst nach einem Besuch in Zeichnen.

### Effekte auf einer Ebene mit Kindern decken auch die Kinder ab
- Ein Effekt, der einer Ebene mit Kindern (etwa einer Figur) hinzugefügt wird, wirkt jetzt von Anfang an auf das mit den Kindern kombinierte Bild, sodass ein Umriss am Elternobjekt die ganze Figur umschließt.
- Die Effekteinstellungen in den Werkzeugeinstellungen haben jetzt Anwenden auf (Nur diese Ebene · Mit untergeordneten kombiniert), sodass Sie es umschalten können, ohne das Effekte-Fenster zu öffnen.

### Einstellungen des in der Timeline gewählten Effekts erscheinen über den Werkzeugeinstellungen
- Wird ein Effekt in der Timeline gewählt, erscheinen seine Einstellungen jetzt oben im Bereich Werkzeugeinstellungen, sodass Sie nicht nach unten scrollen müssen, um sie zu finden.

### Animationsobjekte bleiben mit ihrem Quelldokument verknüpft
- Änderungen am Bild oder Pivot einer Ebene in Zeichnen erscheinen jetzt sofort an den Animationsobjekten aus diesem Dokument (kein erneutes Hineinziehen nötig). Ein verschobener Pivot lässt das Bild, wo es ist.
- Das Ändern eines Pivots in Animation ändert auch den Pivot dieser Ebene (ein nicht geöffnetes Dokument wird in einem Zeichnen-Tab geöffnet; speichern müssen Sie es selbst).

### Der Animationsexport nutzt eine Exportliste wie Zeichnen
- Das Exportfenster der Animation (Strg+E) sieht jetzt aus wie das von Zeichnen: die Exportliste links, Format, Name, Speicherort und Animationen in der Mitte und eine laufende Vorschau rechts.
- Die Liste wird in der Animationsdatei gespeichert, und Zeilen mit angehaktem Kästchen werden bei jedem Speichern (Strg+S) neu erzeugt.

### Die Animations-Timeline in ein eigenes Fenster abdocken
- Die Schaltfläche Abdocken am rechten Ende der Wiedergabeleiste der Animation verschiebt Wiedergabeleiste und Timeline in ein eigenes Fenster, damit Sie sie groß machen können (die Bühne nimmt den ganzen mittleren Bereich ein). Schließen Sie das Fenster, um sie zurückzuholen.

### Skin-Vorschauen auch im Animation-Tab
- Der Skin-Chip eines Animationsobjekts öffnet jetzt dasselbe Menü wie der Skin-Chip der Timeline. Mit Als Vorschau anzeigen ist jede Skin eine Bildkarte zum Auswählen (beide teilen die Einstellung).

### Schaltflächen reagieren auf den ersten Klick, während eine Dropdown-Liste offen ist
- War eine Dropdown-Liste oder eine Namensvorschlagsliste offen, schloss ein Klick auf eine andere Schaltfläche nur die Liste und tat sonst nichts, sodass ein zweiter Klick nötig war. Der Klick schließt jetzt die Liste und drückt die Schaltfläche.
- Dieselbe Korrektur gilt für die Timing-Sprechblase des Animation-Tabs, die Bild-Sprechblase des KI-Chats und die Tile- und Auto-Tile-Menüs im Tileset-Bereich.

### Ein Bild aus dem KI-Chat oder Pixelieren hinzuzufügen wechselt zum Zeichnen-Tab
- Als neue Ebene einfügen im KI-Chat und Anwenden in Pixelieren wechseln jetzt zum Zeichnen-Tab, wenn ein anderer Tab angezeigt wird, sodass der Transformationsmodus für das hinzugefügte Bild sofort auf dem Bildschirm ist.
- Ist nichts geöffnet, öffnet sich das Bild auf dieselbe Weise als neues Dokument im Zeichnen-Tab.

### Vollständige Tag-Namen beim Überfahren in der Timeline
- Passt ein Tag-Name nicht in sein Feld auf dem Tag-Streifen der Timeline, zeigt das Überfahren des Tags den ganzen Namen in einem Tooltip.
- Namen, die passen, zeigen keinen Tooltip, und ein Druck auf das Tag blendet ihn aus, bis sich die Maus wieder bewegt.

### Die Wiedergabe wiederholt die ausgewählten Frames
- Sind in der Timeline zwei oder mehr Frame-Köpfe ausgewählt (Ziehen, Umschalt+Klick oder Strg+Klick), wiederholt die Wiedergabe nur diese Frames; nicht benachbarte Frames werden der Reihe nach abgespielt.
- Ein ausgewähltes Tag hat weiterhin Vorrang, mit seiner Richtung und seiner Einstellung für einmaliges Abspielen. Das Auswählen von Cels oder Ebenen oder eines einzelnen Frames spielt wieder alle Frames.
- Eine Änderung der Auswahl während der Wiedergabe aktualisiert die Schleife sofort.

### Wiedergabeeinstellungen der Vorschau: einmal abspielen, feste Anzahl, Pause am Ende
- Der Pfeil neben der Wiedergabe-Schaltfläche der Vorschau öffnet die Wiedergabeeinstellungen. Standard ist weiterhin endlose Wiederholung.
- Einmal abspielen spielt bei jedem Drücken einen Durchlauf ab dem ersten Frame und stoppt; Feste Anzahl spielt so viele Durchläufe.
- Pause (ms) unter Nach dem letzten Frame zeigt den letzten Frame so viel länger, bevor es zum Anfang zurückgeht. Die Einstellungen werden mit der App gespeichert.

## v1.14.165 (2026-12-05)

### Skripteffekte können 3D-Objektebenen drehen und skalieren
- Ein Skripteffekt kann `transform(t, ctx, s)` deklarieren, um Rotation, Skalierung und Position einer 3D-Objektebene für jedes Frame zu ändern; das Modell wird vor den anderen Effekten in dieser Pose neu gezeichnet, sodass ein sich drehendes oder pulsierendes 3D-Objekt keine Keys braucht.
- Auf anderen Ebenen behandelt derselbe Effekt das Bild als flache Karte: Skalierung X/Y und Rotation werden um den Pivot angewendet (Drehen um Y staucht und spiegelt es), Position und Skalierung Z werden ignoriert.
- Ein Effekt mit `transform` braucht kein `render` und bekommt beim Veröffentlichen immer das Tag `3d`. Die KI-Effektanleitung und die Codevervollständigung kennen die neue Funktion.
- Vorschauen eines Effekts mit `transform` (Effect Maker, Effektbox, Pakete) drehen ein 3D-Küken: das Vorschauküken ohne braunen Umriss, abgerundet und so tief wie breit, sodass beim Drehen seine Seiten zu sehen sind.

### Skalierungsgriffe im Transformationsmodus
- Zellentransformation und Ganze Ebene transformieren zeigen statt der Markierung für den Drehpunkt jetzt dieselben Griffe wie das Skalierwerkzeug der Animationsbühne: Quadrate an den Enden des roten X- und des grünen Y-Balkens und ein weißes Quadrat in der Mitte.
- Ziehe am X- oder Y-Quadrat, um nur diese Achse zu skalieren (mit Umschalt beide), oder am mittleren Quadrat, um gleichmäßig zu skalieren.
- Den Drehpunkt verschiebst du mit Alt und Ziehen am mittleren Quadrat; ein Doppelklick auf das mittlere Quadrat setzt ihn zurück.

### Canvas-Größe einer 3D-Ebene ändern behält die Objektgröße
- Ist eine 3D-Objektebene ausgewählt, verhält sich das Ändern ihres Bereichs mit Canvas-Größe (Strg+Alt+C) jetzt wie bei anderen Ebenen.
- Wird nur der Rand vergrößert oder verkleinert, bleiben Pixelgröße und Position des Objekts gleich; wird das Bild mitgestreckt oder -gestaucht, wird das Objekt entsprechend größer oder kleiner.
- Früher wuchs das Modell mit, wenn der Bereich vergrößert wurde.

### KI-Effekte kommen immer in allen App-Sprachen
- Wenn die KI einen Effekt schreibt oder bearbeitet, fügt sie Name, Beschreibung und Einstellungsnamen jetzt immer in allen App-Sprachen hinzu, nicht nur auf Englisch.
- Die eingebauten Effekte, Formstift-Sets und Verläufe sowie die offiziellen Pakete im Online-Store zeigen ihre Namen, Beschreibungen und Einstellungsnamen jetzt in allen App-Sprachen.
- Wenn die KI einen Effekt schreibt oder prüft, erfährt sie, welche Sprachen noch fehlen, und die Prüfung schlägt fehl, bis alle App-Sprachen ausgefüllt sind.

### Pfad-folgen-Effekte funktionieren auf 3D- und Teilebenen
- Auf einer Teil- oder 3D-Objektebene sieht und zeichnet ein Effekt, der eine andere Ebene liest (etwa einem Pfad folgen), jetzt wie auf einer normalen Ebene die ganze Leinwand statt nur den Bereich der Ebene samt Rand.

### Animations-Inspektor zeigt lokale oder globale Werte
- Die Gruppen Position, Rotation sowie Skalierung und Deckkraft im Animations-Inspektor haben oben je eine Schaltfläche Lokal/Global. Global zeigt und bearbeitet Werte im Szenenraum, einschließlich Position, Rotation, Skalierung und Deckkraft des Elternteils; Lokal zeigt wie bisher die Werte relativ zum Elternteil.
- Keys speichern weiterhin Werte relativ zum Elternteil. Bei einem gedrehten Elternteil kann das Ändern einer globalen Achse auch die anderen lokalen Achsen ändern.
- Das Feld für den Additionsbetrag und die Plus-Schaltfläche neben jedem Positions- und Rotationswert wurden entfernt.

### Neue Animationen starten ohne Perspektive
- Eine neue Animationsszene startet mit ausgeschalteter Perspektive der Kamera, sodass Z nur die Zeichenreihenfolge bestimmt. In der Gruppe Szene lässt sie sich einschalten.
- Gespeicherte Animationen behalten die Einstellung, mit der sie gespeichert wurden.

### Export-Schaltflächen für Unity und Godot in der unteren Leiste
- Nach Unity… und Nach Godot… sitzen jetzt am rechten Ende der unteren Animationsleiste statt in einer eigenen Inspektor-Gruppe.
- Fahre mit der Maus über eine der Schaltflächen, um zu sehen, was der Export enthält.

### Als Bild rendern behält die Pixel 1:1
- Neue Animationen rendern mit Skalierung 1, sodass ein Bild mit Skalierung 1 in seiner ursprünglichen Pixelgröße herauskommt. Skalierung 4 war der alte Standard.
- Nicht gedrehte Bilder landen beim Rendern auf ganzen Pixeln, sodass ein zwischen Pixeln platziertes Bild nicht mehr verschwimmt und das Ergebnis nicht mehr um ein Pixel größer wird.
- Kanten glätten ist bei neuen Animationen jetzt aus, sodass gerenderte Bilder scharfe Pixel ohne halbtransparente Ränder behalten.

## v1.14.164 (2026-12-04)

### Dateifenster unter macOS folgen der App-Sprache
- Öffnen- und Speichern-Fenster unter macOS (Schaltflächen, Seitenleiste) erscheinen jetzt in der in den Einstellungen gewählten Sprache statt immer auf Koreanisch.
- Ändert man die Sprache in den Einstellungen, ändern sich nach einem Neustart der App auch diese Fenster. Datums- und Zahlenformate darin folgen weiterhin der Systemregion.

### 3D-Ebenen drehen sich in Animation in 3D
- In Animation dreht ein aus einer 3D-Ebene übernommenes Objekt sein Modell, wenn du es um X, Y oder Z drehst, statt ein flaches Bild zu kippen. Bei Drehung null zeigt es wie bisher das Bild aus dem Dokument.
- Gespeicherte Animationen behalten das Modell, und Unity- und Godot-Exporte backen das sich drehende Modell in ein Bild pro Frame.
- Zeilen von 3D-Ebenen sind in der Zeitleiste und in der Hierarchie von Animation violett getönt, und das Würfelsymbol ist violett.
- Drehung Y dreht das Modell an Ort und Stelle um die Hochachse der Welt, sodass sich ein von oben gesehenes Modell wie auf einem Drehteller dreht statt zu kippen. X dreht um die waagrechte Bildschirmachse und Z in der Bildschirmebene.

### 3D-Tutorials passen zu den aktuellen Bildschirmen
- Die Tutorials „3D in Pixel-Art umwandeln“ und „3D aus Pixeln erstellen“ nennen die Umwandeln-Schaltfläche genau wie auf dem Bildschirm (etwa „In 2D-Pixel umwandeln (Beta)“).
- In „3D aus Pixeln erstellen“ erklärt der Schritt „Detaillierte 3D-Einstellungen…“ jetzt, dass er das Modell an den Tab 3D-Modell schickt, um Winkel, Licht und Frames zu wählen, und ein neuer Schritt zeigt „3D-Original“ und den Lichtmodus.
- Der Schritt zum Aussehen des 3D-Modells stellt auch Lichtmodus, Dither, Farbtonversatz und Konvexe Kanten aufhellen vor.

### Korrekturen an 3D-Texten
- Die Schaltfläche „Detaillierte 3D-Einstellungen…“ in 3D aus Pixeln erstellen wird in Übersetzungen nicht mehr abgeschnitten.
- Der Tipp zu Farbtonversatz sagt jetzt, dass Schatten Richtung Violett wandern, wie sie es tatsächlich tun.
- Dither, Stabil, Farbtonversatz, Konvexe Kanten aufhellen, Einzelframe-Linien entfernen und die Frage zum Zurücksetzen eines eingebauten Effekts sind in alle Sprachen übersetzt.

### Korrekturen an 3D-Ebenen und 3D in Animation
- In Animation behält ein gedrehtes 3D-Objekt die Effekte seiner Ebene für diesen Frame. Bisher gingen die Effekte beim Drehen verloren.
- In Unity- und Godot-Exporten drehen sich Kinder eines sich drehenden 3D-Objekts auch in der Engine mit.
- Kopiert man ganze Frames, in denen eine 3D-Cel gelöscht war, und fügt sie ein, bleibt das Objekt dort ausgeblendet, und Position, Drehung und Größe dieses Frames werden mitgenommen.
- Beim Zusammenführen von Dokumenten teilen sich 3D-Ebenen mit „Gemeinsames Dokumentlicht“ ein Licht.
- „Kein Licht“ fügt glänzenden durchscheinenden Materialien keine Himmelsspiegelung mehr hinzu.

### 3D-Objektgriffe wie in der 3D-Vorschau und auf der Animationsbühne
- 3D-Drehen nutzt dieselben Griffe wie die 3D-Modellvorschau: Die X- und Y-Ringe drehen sich mit dem Modell; ziehe den Y-Ring seitlich, den X-Ring nach oben oder unten, den äußeren Z-Ring im Kreis oder außerhalb der Ringe, um frei zu drehen. Klicke unten links auf ein Achsenende, um von dieser Seite zu sehen, und ziehe die Sonne oder den Vorn–Hinten-Balken, um das Licht der Ebene zu bewegen.
- 3D-Verschieben zeigt Achsenpfeile wie die Animationsbühne: Ziehe den X- (rot), Y- (grün) oder Z-Pfeil (blau), um nur entlang dieser Achse zu verschieben, oder das mittlere Quadrat, um in der Bildschirmebene zu verschieben.
- Hältst du beim Ziehen des mittleren Quadrats von 3D-Verschieben, 3D-Drehpunkt oder dem Werkzeug Verschieben auf der Leinwand die Umschalttaste, bleibt die Bewegung auf der Achse, die der Ziehrichtung am nächsten liegt.
- Griffe werden unter dem Zeiger gelb und behalten bei jedem Zoom dieselbe Größe.

### Pixel außerhalb der Leinwand sehen für jede Ebene gleich aus
- Ist ein Teil oder eine 3D-Ebene ausgewählt, werden die über die Leinwand hinausragenden Teile aller sichtbaren Ebenen (auch Kinder) jetzt mit der Ansichtseinstellung „Grafik außerhalb der Leinwand“ gezeigt, genau wie bei Auswahl einer normalen Ebene oder Gruppe. Bisher wurden andere Ebenen am Leinwandrand abgeschnitten.
- Die eigenen Pixel des ausgewählten Teils außerhalb der Leinwand folgen derselben Einstellung, statt in voller Stärke angezeigt zu werden.

### Frames von 3D-Ebenen kopieren und leeren
- Kopiert man den Frame einer 3D-Ebene und fügt ihn in einen anderen Frame ein, werden Position, Drehung und Größe übernommen, statt einen Fehler anzuzeigen. Beim Einfügen in eine andere 3D-Ebene wird sie mit dem Modell dieser Ebene neu gezeichnet.
- Das Löschen der Cel einer 3D-Ebene blendet das Objekt nur in diesem Frame aus. Dreht man das Objekt in diesem Frame oder fügt dort eine 3D-Cel ein, erscheint es wieder; Änderungen am Modell oder an anderen Frames lassen es ausgeblendet.

### 3D-Ebenen bleiben nach dem automatischen Speichern 3D
- Automatisches Speichern verliert die Modelle von 3D-Ebenen nicht mehr. Bisher zeigte eine wieder geöffnete automatisch gespeicherte Datei 3D-Ebenen als einfache Pixelebenen, und Position, Drehung und Größe jedes Frames gingen verloren.

### Palette in Pixel zu 3D geöffnet
- Pixel zu 3D öffnet sich immer mit sichtbarer Palettenspalte, auch wenn sie zuletzt eingeklappt war. Die linke Spalte merkt sich weiterhin, ob sie eingeklappt ist.

### Werkzeuge wechseln sofort, wenn eine 3D-Ebene zur Pixelebene wird
- Das Umwandeln einer 3D-Ebene in eine Pixelebene (oder das Rückgängigmachen) schaltet Werkzeugleiste und Werkzeugeinstellungen jetzt sofort auf die Werkzeuge dieser Ebene um, statt die 3D-Werkzeugeinstellungen zu behalten, bis du eine andere Ebene wählst.

### Gemeinsames Licht und Modus ohne Licht für 3D-Ebenen
- Der Lichtmodus (Licht dieser Ebene, Gemeinsames Dokumentlicht oder Kein Licht (Originalfarben)) befindet sich in den Werkzeugeinstellungen des 3D-Objekts, in der Gruppe Beleuchtung von 3D-Modell und in Pixel zu 3D. Der dort gewählte Modus wird beim Hinzufügen oder Anwenden in die Ebene übernommen.
- Ebenen mit dem gemeinsamen Licht nutzen eine Lichtrichtung und Helligkeit; eine Änderung an einer Ebene zeichnet alle in einem Rückgängig-Schritt neu.
- Kein Licht zeichnet die ursprünglichen Material- und Texturfarben ohne Schattierung, und die Sonnengriffe von 3D-Drehen werden ausgeblendet.

### Wählen, welche Frames eine 3D-Bearbeitung ändert
- Die Werkzeugeinstellungen des 3D-Objekts beginnen mit Anwenden auf: Nur dieser Frame, Alle Frames, Dieser Frame bis Ende oder Anfang bis dieser Frame.
- Das Eintippen einer Zahl für Position, Drehung oder Größe setzt nur diesen Wert in diese Frames; Zurücksetzen und Vom vorigen Frame gelten ebenfalls für sie.
- Ziehen mit 3D-Verschieben, 3D-Drehen und 3D-Skalieren addiert zu jedem dieser Frames denselben Betrag, sodass die Bewegung zwischen den Frames erhalten bleibt.

### Formvorschau für Pixel-zu-3D-Formen
- Neben Richtung in den 3D-Formeinstellungen zeigt ein kleines Bild die gewählte Form schräg mit einem gelben Pfeil für ihre Richtung (gestrichelt, wenn er nach hinten zeigt). Es folgt Form, Richtung, Größe oben und Röhrendicke.

### 3D-Objektgröße pro Achse und verschiebbarer Drehpunkt
- 3D-Skalieren hat X-, Y- und Z-Griffe, die entlang der eigenen Achsen des Modells strecken; das mittlere Quadrat skaliert weiterhin gleichmäßig. Die Werkzeugeinstellungen zeigen Größe X, Y und Z.
- Das neue Werkzeug 3D-Drehpunkt und die Zahlen Drehpunkt X, Y, Z verschieben den Punkt, um den sich das Objekt dreht und skaliert; das Objekt bleibt, wo es ist.
- Die Zeilen Position, Drehung, Größe und Drehpunkt passen jetzt in den Bereich der Werkzeugeinstellungen.

### Ein einheitlicher Satz Transformationsgriffe überall
- Das Werkzeug Verschieben zeigt auf der Leinwand dieselben X- und Y-Pfeile und dasselbe mittlere Quadrat wie 3D-Verschieben und die Animationsbühne; ziehe einen Pfeil, um nur entlang dieser Achse zu verschieben, oder halte die Umschalttaste, um auf der Achse zu bleiben, entlang der du am meisten bewegt hast.
- Die Animationsbühne nutzt ebenfalls dieselben Griffe, und ihr Werkzeug Pivot hat jetzt Achsenpfeile.
- 3D-Drehung funktioniert in der 3D-Vorschau (3D-Modell importieren, Pixel zu 3D) und auf 3D-Ebenen gleich: gleich gefärbte X-, Y-, Z-Ringe, Ziehen außerhalb der Ringe dreht wie ein Drehteller, und die Umschalttaste dreht in 15°-Schritten.
- Das Verschieben eines 3D-Objekts (orthografische Ansicht) versetzt es jetzt um ganze Pixel, sodass seine Pixelform überall gleich bleibt, statt sich mit Bruchteilpositionen zu ändern.
- Ein über seine Ebene hinaus verschobenes 3D-Objekt wird nicht mehr abgeschnitten: Die Ebene wächst mit, und der Teil außerhalb der Leinwand wird wie die Bilder anderer Ebenen außerhalb der Leinwand angezeigt.

### Türkische Benutzeroberfläche und Anleitung
- Türkisch wird jetzt mit der App ausgeliefert. Wähle Türkçe unter Einstellungen > Allgemein > Anzeigesprache und starte neu; ein auf Türkisch eingestellter Computer startet auf Türkisch.
- Die Anleitung in der App (F1) und die Website (Start-, Download- und Anleitungsseiten) gibt es auch auf Türkisch.

### Korrekturen an Pixel zu 3D
- Pixel-zu-3D-Modelle haben scharfe, rechtwinklige Kanten und Ecken, auch bei geraden Linien: Nur echte Schrägen und runde Formen sind abgeschrägt oder glatt, und flache Flächen werden an ihren Kanten nicht mehr abgefast.
- Pixel-zu-3D-Modelle nutzen weit weniger Eckpunkte: Flache Bereiche einer Farbe werden zu einer großen Fläche (auch in gespeicherten 3D-Dateien).
- Eine flache gerade Linie am Rand einer gefüllten Form hinterlässt keine kleinen Löcher mehr in der Fläche neben der Schräge.
- Die Flächenliste zeigt zuerst die sechs Hauptflächen (Vorderseite, Hinten, Links, Rechts, Oben, Unten); ausgeblendete Ebenen und innere Flächen folgen darunter.
- Einstellungen im Tab 3D-Modell lassen sich rückgängig machen und wiederholen (Strg+Z, Strg+Umschalt+Z oder Strg+Y sowie Bearbeiten > Rückgängig, solange der Tab angezeigt wird).
- Bearbeiten > Rückgängig und Wiederholen wirken nur auf den Tab, den du gerade ansiehst: In Pixel zu 3D, 3D-Modell und Animation machen sie in diesem Tab rückgängig, nie in der verborgenen Zeichnung.
- Der Tab 3D-Modell hat dieselben Schaltflächen wie Pixel zu 3D: Als 3D-Datei speichern…, Als 3D-Ebene hinzufügen und Als Pixel hinzufügen. Importieren heißt jetzt In 2D-Pixel umwandeln (Beta).
- Die Effect-Maker-KI übersetzt Name, Beschreibung und Einstellungsnamen eines Effekts jetzt nach Möglichkeit in alle App-Sprachen.
- Umbenannte Schaltflächen: Als Pixel exportieren heißt jetzt Als Pixel hinzufügen, Als Ebene hinzufügen heißt jetzt Als 3D-Ebene hinzufügen (auch im Fenster 3D-Modell), und In 3D rendern heißt jetzt Detaillierte 3D-Einstellungen.
- Nur Farbe hat einen Pfeil mit Auch malen: Nur diese Fläche, Angrenzende Flächen auch (Farbe läuft um Kanten herum), Gegenüberliegende Fläche auch oder Alle Flächen durch diese Stelle.
- Neuer Schalter 3D-Original neben Fläche zeigen: Die 3D-Vorschau zeigt die glatte 3D-Form, bevor sie in Pixel umgewandelt wird.

## v1.14.163 (2026-12-04)

### Mehr Möglichkeiten, 3D zu Pixeln aufzuräumen
- 3D-Modell importieren hat neue Optionen, anfangs alle aus: „Dither“ und „Steady“ neben Schattierungsstufen, „Hue shift“, „Light convex edges“ und „Drop one-frame lines“.
- Dither mischt benachbarte Schattierungsstufen im 4×4-Schachbrett; Hue shift dreht Schatten Richtung Violett und beleuchtete Stellen Richtung Gelb, wie Farbrampen in Pixel-Art.
- Light convex edges hellt nach außen geknickte Kanten wie Kistenecken auf.
- Bei Animationen verhindert Steady, dass Schattengrenzen zwischen Frames flackern, und Drop one-frame lines entfernt innere Linien, die nur in einem Frame auftauchen.

### Animationsschlüssel für Bilder mit eigenen Frames
- Ein Bild mit mehreren Frames bekommt im Inspektor eine Gruppe Animation: Wähle, was ab dem aktuellen Frame läuft (alle, ein Tag aus dem Chickxel-Dokument, ein Frame oder ein Bereich), was am Ende passiert (Schleife, einmal, Ping-Pong) und die Geschwindigkeit.
- Eine Änderung setzt im aktuellen Frame einen orangen Animationsschlüssel; die Animation beginnt dort neu und läuft bis zum nächsten.
- Klappt man ein Objekt in der Zeitleiste auf, zeigt die Zeile Animation orange Balken mit dem Abgespielten; Zellen mit Animationsschlüssel sind in der Objektzeile orange.
- Spiele-Engine-Export und Bildexport folgen diesen Schlüsseln.

### 3D-Objektebenen
- Neue 3D-Objektebene (Menü Frame/Ebene oder Neu in der Zeitleiste): Wähle im 3D-Modell-Fenster eine 3D-Modelldatei oder drücke in Pixel zu 3D „Als Ebene hinzufügen“. Modell und Begleitdateien werden im Projekt gespeichert.
- Mit der Ebene ausgewählt wechselt die Werkzeugleiste zu 3D-Verschieben, 3D-Drehen und 3D-Skalieren. Ziehen irgendwo auf der Leinwand ändert nur den aktuellen Frame; die Werkzeugeinstellungen zeigen Position, Drehung und Größe als Zahlen.
- Jeder Frame hat seine eigene Transformation ohne Zwischenwerte, und das Ergebnis wird als 2D-Pixel in Ebenenreihenfolge zusammengesetzt und exportiert.
- Rechtsklick auf die Ebene: „3D-Modell erneut öffnen…“ (Aussehen, Größe oder Modell ändern zeichnet alle Frames neu) oder „In Pixelebene umwandeln“, um darauf zu malen.

### Pixel zu 3D: Gegenüberliegende Seiten behalten ihren Anteil
- Sind beide gegenüberliegenden Seiten gezeichnet und teilen ihre Anteile den Block lückenlos (standardmäßig halb und halb), ändert das Bearbeiten einer Seite die andere nicht mehr – ein von oben gegrabenes Loch bleibt, wenn man die Unterseite bemalt.
- Das Anteilsfenster bleibt beim Ändern der Zahl offen, hat eine Schließen-Schaltfläche und schließt bei erneutem Klick auf dasselbe Schild.
- Solange es offen ist, beschriftet die 3D-Vorschau beide Seiten mit Namen und Zellenzahl.

### Effektfenster: Vorschau beim Ziehen, mit Umschalt beschneiden
- Während du eine Effektzeile oder ein Kästchen aus den Effekt- oder Voreinstellungs-Tabs in die Liste ziehst, zeigen Leinwand, Vorher/Nachher-Vorschau und Frameleiste schon das Ergebnis. Esc oder Loslassen außerhalb der Liste bricht ab.
- Mit gedrückter Umschalttaste wird der Effekt als Kind der Zeile unter dem Zeiger abgelegt: direkt dahinter mit eingeschaltetem „Auf Effekt darüber beschneiden“.

### Weitere Korrekturen und Verbesserungen
- Der Animation-Tab trägt (Beta), solange er noch getestet wird.

## v1.14.162 (2026-12-03)

### Acht weitere Sprachen für die Benutzeroberfläche
- Vereinfachtes Chinesisch, traditionelles Chinesisch, Japanisch, Spanisch, brasilianisches Portugiesisch, Deutsch, Französisch und Russisch werden jetzt mit der App ausgeliefert. Wählen Sie eine davon unter Einstellungen > Allgemein > Anzeigesprache aus und starten Sie die App neu.
- Beim ersten Start wählt Chickxel die Sprache, die zu Ihrem Computer passt. Das gilt auch für andere regionale Varianten derselben Sprache (zum Beispiel wird bei Portugiesisch aus Portugal das brasilianische Portugiesisch verwendet).
- Diese Sprachen lassen sich weiterhin Zelle für Zelle über eine Übersetzungs-CSV bearbeiten. Wenn sich der englische Text einer Zelle durch ein Update ändert, wird diese Zelle auf Englisch angezeigt, bis sie erneut übersetzt wurde.

### Die Anleitung in denselben acht Sprachen
- Die Anleitung auf der Website und die Anleitung in der App (F1) sind in dieselben acht Sprachen übersetzt. Die App öffnet die Anleitung in der Sprache Ihrer Benutzeroberfläche. Gibt es sie in dieser Sprache nicht, wird die englische Anleitung geöffnet.
- Die Namen von Menüs und Schaltflächen in der Anleitung stimmen mit den Bezeichnungen der App in der jeweiligen Sprache überein.

### Pixel zu 3D: Seitenleisten einklappen, Canvas-Bereich in eigenem Fenster
- Zwei Schaltflächen oben in der Werkzeugleiste von Pixel zu 3D klappen die linke Leiste und die Palettenleiste ein oder aus, wie die Schaltfläche Dateien in der Ansicht Zeichnen. Die App merkt sich, welche du eingeklappt hast.
- Die Schaltfläche rechts neben dem Titel des Bereichs Canvas öffnet diesen Bereich in einem eigenen kleinen Fenster. Es bleibt immer über dem Hauptfenster, wird ausgeblendet, während du einen anderen Tab ansiehst, und beim Schließen kehrt der Bereich an seinen Platz zurück.
