# Änderungen

Dies ist eine Übersetzung von CHANGELOG.md (englisches Original) mit denselben Versionsüberschriften.

## v1.14.175-beta.1 (2026-12-26)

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
