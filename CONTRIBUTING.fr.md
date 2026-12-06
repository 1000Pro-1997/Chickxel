# Contribuer à Chickxel

[English](CONTRIBUTING.md) · [한국어](CONTRIBUTING.ko.md) · [日本語](CONTRIBUTING.ja.md) · [简体中文](CONTRIBUTING.zh-Hans.md) · [繁體中文](CONTRIBUTING.zh-Hant.md) · [Español](CONTRIBUTING.es.md) · [Português (Brasil)](CONTRIBUTING.pt-BR.md) · [Deutsch](CONTRIBUTING.de.md) · [Français](CONTRIBUTING.fr.md) · [Русский](CONTRIBUTING.ru.md) · [Türkçe](CONTRIBUTING.tr.md) · [Bahasa Indonesia](CONTRIBUTING.id.md) · [Tiếng Việt](CONTRIBUTING.vi.md) · [ไทย](CONTRIBUTING.th.md)

Ce document est une traduction de CONTRIBUTING.md (original en anglais).

Les corrections de bogues, traductions, corrections de documentation et nouvelles fonctionnalités sont les bienvenues sous forme de pull requests.

## Avant de commencer

| Ce que vous avez | Où l’envoyer |
|---|---|
| Un bogue, une gêne ou une idée | [Discord](https://discord.gg/Avw7aUVxqr) ou [Issues](https://github.com/1000Pro-1997/Chickxel/issues) (indiquez la version affichée dans **Aide > À propos de Chickxel…** et votre système) |
| Un petit changement : coquille, traduction, correction de bogue évidente | Directement une pull request |
| Une nouvelle fonctionnalité ou un changement d’interface | D’abord une issue ou un message sur Discord, pour convenir de l’approche avant d’y passer du temps |
| Une ressource (effet, palette, pinceau, etc.) | Pas de pull request : publiez-la depuis l’app avec **Publier en ligne** |

## Traitement d’une pull request

1. Forkez le dépôt, créez une branche et ouvrez une pull request vers `main`.
2. La CI compile l’app et lance les tests sous Windows, macOS et Linux. Pour une première contribution, la CI démarre une fois que le mainteneur a approuvé l’exécution.
3. Le mainteneur relit chaque changement. Seul le mainteneur peut fusionner, et il peut d’abord demander des modifications.
4. Les pull requests sont fusionnées par squash merge en un seul commit.
5. Le mainteneur rédige le journal des modifications et les notes de version. Ne modifiez pas les fichiers `CHANGELOG*.md`.

## Compiler et tester

- Il faut le SDK .NET 10.
- Avant l’envoi, ces deux commandes doivent réussir :

  ```
  dotnet build Chickxel.sln
  dotnet test Chickxel.sln
  ```

- Le site web est généré depuis `docs/i18n/`. Si vous modifiez un fichier à cet endroit, lancez `python tools/build-docs.py` et committez aussi les fichiers générés. Ne modifiez pas à la main le HTML généré dans `docs/` ; la CI échoue s’il diffère de la source.
- Pour en savoir plus sur la structure du projet : [DEVELOPMENT.md](DEVELOPMENT.md) (en coréen).

## Règles pour les modifications

- **Pas d’emoji ni de caractère symbole comme icône.** Boutons, menus, onglets et listes utilisent des icônes vectorielles. Ajoutez une icône au trait de 24×24 (style Lucide) dans `src/Chickxel.App/VectorIcons.cs` et affichez-la avec `Ui.Icon`, `Ui.IconButton` ou `MenuItem.Icon`. Une nouvelle icône Lucide doit aussi figurer dans `THIRD-PARTY-NOTICES.md`.
- **Pas d’emoji non plus dans les documents ni dans les messages de commit.**
- **Regroupez les réglages dans des cadres de groupe.** Quand une fenêtre ou un panneau affiche plusieurs réglages, placez ceux qui vont ensemble dans `Ui.Group(titre, contenu)` plutôt qu’en une longue colonne.
- **La saisie largeur × hauteur utilise `SizeField`** (`src/Chickxel.App/SizeField.cs`), pas deux champs numériques séparés.
- **Entrée ne valide pas une nouvelle fenêtre.** Dans les dialogues et fenêtres de réglages, une action n’a lieu qu’au clic sur un bouton, et Échap annule.
- **Pas de texte d’interface écrit en dur.** Placez les nouveaux textes dans `src/Chickxel.App/Localization/UiStrings.resx` (coréen) et `UiStrings.en.resx` (anglais). Les autres langues sont facultatives ; une traduction vide s’affiche en anglais.
- **Chemins multiplateformes.** Construisez les chemins avec `Path.Combine` et n’ajoutez pas de noms de fichiers qui ne diffèrent que par la casse.
- **Ne changez pas les fins de ligne** à la main ; `.gitattributes` s’en charge.
- **Contenu du guide d’utilisation** (`docs/i18n/guide*`, `src/Chickxel.App/Assets/Help/`) : ne le réécrivez pas dans votre pull request. Décrivez dans la pull request ce que le guide devrait dire, et le mainteneur le mettra à jour. Les corrections de traduction sont acceptées.

L’ensemble des règles, écrit pour les personnes comme pour les agents d’IA, se trouve dans [AGENTS.md](AGENTS.md) (en coréen).

## Traductions

- Les textes de l’app pour les langues autres que le coréen et l’anglais se trouvent dans `src/Chickxel.App/Localization/Languages/<code>.csv`. Chaque ligne est `clé, traduction, original anglais`. Ne modifiez que la colonne de traduction.
- Conservez les espaces réservés comme `{0}` et `{name}` ; vous pouvez déplacer `{0}` et `{1}` selon l’ordre des mots. Les tests vérifient que chaque traduction garde les mêmes espaces réservés.
- Les textes du site et du guide se trouvent dans `docs/i18n/**/*.csv`, une colonne par langue. Lancez `python tools/build-docs.py` après modification.
- Vous voulez ajouter une langue ? Demandez d’abord dans une issue ou sur Discord.

## Licence

Le code de Chickxel est consultable (source-available), mais Chickxel n’est pas open source. Voir [LICENSE](LICENSE).

En envoyant une pull request, un correctif ou une traduction, vous acceptez la section 5 de la licence : vous confirmez avoir le droit de la proposer et accordez au titulaire des droits d’auteur une licence perpétuelle, mondiale, non exclusive, gratuite et irrévocable pour l’utiliser, la modifier, la distribuer, la sous-licencier et la relicencier dans le cadre de Chickxel ou autrement. Les ressources publiées avec **Publier en ligne** ne sont pas concernées ; chaque paquet de ressources conserve sa propre licence.

En cas de divergence entre cette traduction et l’original anglais, l’original anglais prévaut.
