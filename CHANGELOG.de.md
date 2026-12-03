# Änderungen

Dies ist eine Übersetzung von CHANGELOG.md (englisches Original) mit denselben Versionsüberschriften.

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
