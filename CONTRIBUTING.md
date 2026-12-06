# Contributing to Chickxel

[English](CONTRIBUTING.md) · [한국어](CONTRIBUTING.ko.md) · [日本語](CONTRIBUTING.ja.md) · [简体中文](CONTRIBUTING.zh-Hans.md) · [繁體中文](CONTRIBUTING.zh-Hant.md) · [Español](CONTRIBUTING.es.md) · [Português (Brasil)](CONTRIBUTING.pt-BR.md) · [Deutsch](CONTRIBUTING.de.md) · [Français](CONTRIBUTING.fr.md) · [Русский](CONTRIBUTING.ru.md) · [Türkçe](CONTRIBUTING.tr.md) · [Bahasa Indonesia](CONTRIBUTING.id.md) · [Tiếng Việt](CONTRIBUTING.vi.md) · [ไทย](CONTRIBUTING.th.md)

This English file is the original; the other languages are translations of it.

Bug fixes, translations, documentation fixes and new features are welcome as pull requests.

## Before you start

| What you have | Where to send it |
|---|---|
| A bug, an annoyance or an idea | [Discord](https://discord.gg/Avw7aUVxqr) or [Issues](https://github.com/1000Pro-1997/Chickxel/issues) (include the version from **Help > About Chickxel…** and your OS) |
| A small change: typo, translation, clear bug fix | A pull request, directly |
| A new feature or a UI change | An issue or a Discord message first, so we can agree on the approach before you spend time on it |
| An asset (effect, palette, brush and so on) | Not a pull request: upload it from the app with **Publish Online** |

## How a pull request is handled

1. Fork the repository, make a branch, and open a pull request against `main`.
2. CI builds the app and runs the tests on Windows, macOS and Linux. For a first-time contributor, CI starts after the maintainer approves the run.
3. The maintainer reviews every change. Only the maintainer can merge, and you may be asked for changes first.
4. Pull requests are squash-merged into one commit.
5. The maintainer writes the changelog and release notes. Do not edit the `CHANGELOG*.md` files.

## Building and testing

- You need the .NET 10 SDK.
- Before sending, both of these must pass:

  ```
  dotnet build Chickxel.sln
  dotnet test Chickxel.sln
  ```

- The website is generated from `docs/i18n/`. If you change a file there, run `python tools/build-docs.py` and commit the generated files with it. Do not edit the generated HTML in `docs/` by hand; CI fails when it differs from the source.
- More about the project layout: [DEVELOPMENT.md](DEVELOPMENT.md) (Korean).

## Rules for changes

- **No emoji or symbol characters as icons.** Buttons, menus, tabs and lists use vector icons. Add a 24×24 line icon (Lucide style) to `src/Chickxel.App/VectorIcons.cs` and show it with `Ui.Icon`, `Ui.IconButton` or `MenuItem.Icon`. A new Lucide icon also goes into `THIRD-PARTY-NOTICES.md`.
- **No emoji in documents or commit messages** either.
- **Group settings in group boxes.** When a window or panel shows several settings, put related ones in `Ui.Group(title, content)` instead of one long column.
- **Width × height input uses `SizeField`** (`src/Chickxel.App/SizeField.cs`), not two separate number boxes.
- **Enter does not confirm a new window.** In dialogs and settings windows, actions happen only when a button is clicked, and Esc cancels.
- **No hard-coded UI text.** Put new text in `src/Chickxel.App/Localization/UiStrings.resx` (Korean) and `UiStrings.en.resx` (English). Other languages are optional; an empty translation shows English.
- **Cross-platform paths.** Build paths with `Path.Combine`, and do not add file names that differ only in letter case.
- **Do not change line endings** by hand; `.gitattributes` handles them.
- **User guide content** (`docs/i18n/guide*`, `src/Chickxel.App/Assets/Help/`): do not rewrite it in your pull request. Describe what the guide should say in the pull request, and the maintainer will update it. Translation fixes are fine.

The full rule set, written for both people and AI agents, is in [AGENTS.md](AGENTS.md) (Korean).

## Translations

- App text for languages other than Korean and English is in `src/Chickxel.App/Localization/Languages/<code>.csv`. Each row is `key, translation, English source`. Change only the translation column.
- Keep placeholders such as `{0}` and `{name}`; you may move `{0}` and `{1}` to fit the word order. The tests check that every translation keeps the same placeholders.
- Website and guide text is in `docs/i18n/**/*.csv`, one column per language. Run `python tools/build-docs.py` after changing it.
- Want to add a new language? Ask in an issue or on Discord first.

## License

Chickxel is source-available, not open source. See [LICENSE](LICENSE).

By sending a pull request, patch or translation, you agree to section 5 of the license: you confirm that you have the right to contribute it, and you give the copyright holder a perpetual, worldwide, non-exclusive, royalty-free, irrevocable license to use, modify, distribute, sublicense and relicense it as part of Chickxel or otherwise. Assets uploaded with **Publish Online** are not covered by this; each asset package keeps its own license.

If a translation of this file differs from the English original, the English original applies.
