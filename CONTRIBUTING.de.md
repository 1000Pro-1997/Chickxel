# Zu Chickxel beitragen

[English](CONTRIBUTING.md) · [한국어](CONTRIBUTING.ko.md) · [日本語](CONTRIBUTING.ja.md) · [简体中文](CONTRIBUTING.zh-Hans.md) · [繁體中文](CONTRIBUTING.zh-Hant.md) · [Español](CONTRIBUTING.es.md) · [Português (Brasil)](CONTRIBUTING.pt-BR.md) · [Deutsch](CONTRIBUTING.de.md) · [Français](CONTRIBUTING.fr.md) · [Русский](CONTRIBUTING.ru.md) · [Türkçe](CONTRIBUTING.tr.md) · [Bahasa Indonesia](CONTRIBUTING.id.md) · [Tiếng Việt](CONTRIBUTING.vi.md) · [ไทย](CONTRIBUTING.th.md)

Dieses Dokument ist eine Übersetzung von CONTRIBUTING.md (englisches Original).

Fehlerbehebungen, Übersetzungen, Korrekturen an der Dokumentation und neue Funktionen sind als Pull Requests willkommen.

## Bevor du anfängst

| Was du hast | Wohin damit |
|---|---|
| Einen Fehler, ein Ärgernis oder eine Idee | [Discord](https://discord.gg/Avw7aUVxqr) oder [Issues](https://github.com/1000Pro-1997/Chickxel/issues) (mit der Version aus **Hilfe > Über Chickxel…** und deinem Betriebssystem) |
| Eine kleine Änderung: Tippfehler, Übersetzung, eindeutige Fehlerbehebung | Direkt ein Pull Request |
| Eine neue Funktion oder eine Änderung an der Oberfläche | Zuerst ein Issue oder eine Discord-Nachricht, damit wir den Ansatz abstimmen, bevor du Zeit investierst |
| Ein Asset (Effekt, Palette, Pinsel usw.) | Kein Pull Request: in der App mit **Online veröffentlichen** hochladen |

## Wie ein Pull Request bearbeitet wird

1. Forke das Repository, erstelle einen Branch und öffne einen Pull Request gegen `main`.
2. Die CI baut die App und führt die Tests unter Windows, macOS und Linux aus. Bei Erstbeitragenden startet die CI, nachdem der Maintainer den Lauf freigegeben hat.
3. Der Maintainer prüft jede Änderung. Nur der Maintainer kann mergen und bittet eventuell vorher um Änderungen.
4. Pull Requests werden per Squash-Merge zu einem Commit zusammengefasst.
5. Der Maintainer schreibt das Änderungsprotokoll und die Versionshinweise. Bearbeite die Dateien `CHANGELOG*.md` nicht.

## Bauen und testen

- Du brauchst das .NET 10 SDK.
- Vor dem Absenden müssen beide Befehle erfolgreich sein:

  ```
  dotnet build Chickxel.sln
  dotnet test Chickxel.sln
  ```

- Die Website wird aus `docs/i18n/` erzeugt. Wenn du dort eine Datei änderst, führe `python tools/build-docs.py` aus und committe die erzeugten Dateien mit. Bearbeite das erzeugte HTML in `docs/` nicht von Hand; die CI schlägt fehl, wenn es von der Quelle abweicht.
- Mehr zum Projektaufbau: [DEVELOPMENT.md](DEVELOPMENT.md) (auf Koreanisch).

## Regeln für Änderungen

- **Keine Emojis oder Symbolzeichen als Icons.** Schaltflächen, Menüs, Tabs und Listen verwenden Vektor-Icons. Füge ein 24×24-Linien-Icon (im Lucide-Stil) zu `src/Chickxel.App/VectorIcons.cs` hinzu und zeige es mit `Ui.Icon`, `Ui.IconButton` oder `MenuItem.Icon` an. Ein neues Lucide-Icon gehört außerdem in `THIRD-PARTY-NOTICES.md`.
- **Auch keine Emojis in Dokumenten oder Commit-Nachrichten.**
- **Einstellungen in Gruppenrahmen bündeln.** Zeigt ein Fenster oder Bereich mehrere Einstellungen, kommen zusammengehörige in `Ui.Group(Titel, Inhalt)` statt in eine lange Spalte.
- **Breite × Höhe wird mit `SizeField`** (`src/Chickxel.App/SizeField.cs`) eingegeben, nicht mit zwei getrennten Zahlenfeldern.
- **Enter bestätigt kein neues Fenster.** In Dialogen und Einstellungsfenstern passiert eine Aktion nur per Klick auf eine Schaltfläche, Esc bricht ab.
- **Kein fest eingebauter Oberflächentext.** Neue Texte kommen in `src/Chickxel.App/Localization/UiStrings.resx` (Koreanisch) und `UiStrings.en.resx` (Englisch). Weitere Sprachen sind optional; eine leere Übersetzung wird auf Englisch angezeigt.
- **Plattformübergreifende Pfade.** Baue Pfade mit `Path.Combine` und lege keine Dateinamen an, die sich nur in der Groß-/Kleinschreibung unterscheiden.
- **Zeilenenden nicht von Hand ändern**; das erledigt `.gitattributes`.
- **Inhalt der Benutzeranleitung** (`docs/i18n/guide*`, `src/Chickxel.App/Assets/Help/`): nicht im Pull Request umschreiben. Beschreibe im Pull Request, was in der Anleitung stehen sollte; der Maintainer aktualisiert sie. Übersetzungskorrekturen sind in Ordnung.

Das vollständige Regelwerk für Menschen und KI-Agenten steht in [AGENTS.md](AGENTS.md) (auf Koreanisch).

## Übersetzungen

- App-Texte für andere Sprachen als Koreanisch und Englisch liegen in `src/Chickxel.App/Localization/Languages/<Code>.csv`. Jede Zeile ist `Schlüssel, Übersetzung, englisches Original`. Ändere nur die Übersetzungsspalte.
- Behalte Platzhalter wie `{0}` und `{name}` bei; `{0}` und `{1}` darfst du an die Wortstellung anpassen. Die Tests prüfen, dass jede Übersetzung dieselben Platzhalter hat.
- Texte der Website und der Anleitung liegen in `docs/i18n/**/*.csv`, eine Spalte pro Sprache. Führe danach `python tools/build-docs.py` aus.
- Du möchtest eine neue Sprache hinzufügen? Frag zuerst in einem Issue oder auf Discord.

## Lizenz

Chickxel ist quelloffen einsehbar (source-available), aber nicht Open Source. Siehe [LICENSE](LICENSE).

Mit dem Einreichen eines Pull Requests, Patches oder einer Übersetzung stimmst du Abschnitt 5 der Lizenz zu: Du bestätigst, dass du das Recht hast, den Beitrag einzureichen, und räumst dem Urheberrechtsinhaber eine unbefristete, weltweite, nicht ausschließliche, gebührenfreie, unwiderrufliche Lizenz ein, ihn als Teil von Chickxel oder anderweitig zu nutzen, zu ändern, zu verbreiten, unterzulizenzieren und neu zu lizenzieren. Mit **Online veröffentlichen** hochgeladene Assets fallen nicht darunter; jedes Asset-Paket behält seine eigene Lizenz.

Weicht diese Übersetzung vom englischen Original ab, gilt das englische Original.
