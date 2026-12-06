# Chickxel への貢献

[English](CONTRIBUTING.md) · [한국어](CONTRIBUTING.ko.md) · [日本語](CONTRIBUTING.ja.md) · [简体中文](CONTRIBUTING.zh-Hans.md) · [繁體中文](CONTRIBUTING.zh-Hant.md) · [Español](CONTRIBUTING.es.md) · [Português (Brasil)](CONTRIBUTING.pt-BR.md) · [Deutsch](CONTRIBUTING.de.md) · [Français](CONTRIBUTING.fr.md) · [Русский](CONTRIBUTING.ru.md) · [Türkçe](CONTRIBUTING.tr.md) · [Bahasa Indonesia](CONTRIBUTING.id.md) · [Tiếng Việt](CONTRIBUTING.vi.md) · [ไทย](CONTRIBUTING.th.md)

本書は CONTRIBUTING.md（英語原文）の翻訳です。

不具合の修正、翻訳、ドキュメントの修正、新機能をプルリクエストで受け付けています。

## 始める前に

| 内容 | 送り先 |
|---|---|
| 不具合・不便な点・アイデア | [Discord](https://discord.gg/Avw7aUVxqr) または [Issues](https://github.com/1000Pro-1997/Chickxel/issues)（**ヘルプ > Chickxel について…** のバージョンと OS を書いてください） |
| 小さな変更：誤字・翻訳・明らかな不具合の修正 | そのままプルリクエスト |
| 新機能や UI の変更 | 作業の前に Issue か Discord で方針を相談 |
| アセット（エフェクト・パレット・ブラシなど） | プルリクエストではなく、アプリの **オンラインで公開** からアップロード |

## プルリクエストの扱い

1. リポジトリをフォークしてブランチを作り、`main` に向けてプルリクエストを開きます。
2. CI が Windows・macOS・Linux でアプリをビルドし、テストを実行します。初めての貢献者の場合、CI はメンテナーが実行を承認してから始まります。
3. すべての変更をメンテナーがレビューします。マージできるのはメンテナーだけで、先に修正をお願いすることがあります。
4. プルリクエストは squash merge で 1 つのコミットにまとめます。
5. 変更履歴とリリースノートはメンテナーが書きます。`CHANGELOG*.md` は編集しないでください。

## ビルドとテスト

- .NET 10 SDK が必要です。
- 送る前に、次の両方が通る必要があります。

  ```
  dotnet build Chickxel.sln
  dotnet test Chickxel.sln
  ```

- Web サイトは `docs/i18n/` から生成します。そこのファイルを変えたら `python tools/build-docs.py` を実行し、生成されたファイルも一緒にコミットしてください。`docs/` の生成済み HTML は手で編集しないでください（原本と違うと CI が失敗します）。
- プロジェクト構成は [DEVELOPMENT.md](DEVELOPMENT.md)（韓国語）にあります。

## 変更のルール

- **絵文字や記号文字をアイコンに使いません。** ボタン・メニュー・タブ・リストはベクターアイコンを使います。`src/Chickxel.App/VectorIcons.cs` に 24×24 の線アイコン（Lucide 風）を追加し、`Ui.Icon`・`Ui.IconButton`・`MenuItem.Icon` で表示します。新しい Lucide アイコンは `THIRD-PARTY-NOTICES.md` にも記載します。
- **ドキュメントやコミットメッセージにも絵文字を使いません。**
- **設定はグループボックスにまとめます。** ウィンドウやパネルに設定が複数あるときは、縦に並べるだけでなく、関連するものを `Ui.Group(タイトル, 内容)` に入れます。
- **幅 × 高さの入力は `SizeField`**（`src/Chickxel.App/SizeField.cs`）を使い、数値ボックスを 2 つ別々に置きません。
- **新しいウィンドウで Enter を確定に使いません。** ダイアログや設定ウィンドウの操作はボタンを押したときだけ行い、Esc はキャンセルです。
- **UI の文字列をコードに直接書きません。** 新しい文字列は `src/Chickxel.App/Localization/UiStrings.resx`（韓国語）と `UiStrings.en.resx`（英語）に追加します。ほかの言語は任意で、空の訳は英語で表示されます。
- **OS をまたぐパス。** パスは `Path.Combine` で組み立て、大文字・小文字だけが違うファイル名を作りません。
- **改行コードを手で変えません。** `.gitattributes` が揃えます。
- **使い方ガイドの内容**（`docs/i18n/guide*`、`src/Chickxel.App/Assets/Help/`）はプルリクエストで書き換えないでください。ガイドに書くべき内容をプルリクエストの説明に書けば、メンテナーが反映します。翻訳の修正は構いません。

人と AI エージェントが共に守るルールの全体は [AGENTS.md](AGENTS.md)（韓国語）にあります。

## 翻訳

- 韓国語・英語以外のアプリの文字列は `src/Chickxel.App/Localization/Languages/<コード>.csv` にあります。各行は `キー, 訳, 英語原文` で、訳の列だけを変更します。
- `{0}` や `{name}` などのプレースホルダーは残してください。`{0}`・`{1}` は語順に合わせて移動して構いません。テストがすべての訳でプレースホルダーが同じか確認します。
- Web サイトとガイドの文字列は `docs/i18n/**/*.csv` に言語ごとの列があります。変更したら `python tools/build-docs.py` を実行します。
- 新しい言語を追加したい場合は、先に Issue か Discord で相談してください。

## ライセンス

Chickxel はソース公開ですが、オープンソースではありません。[LICENSE](LICENSE) を参照してください。

プルリクエスト・パッチ・翻訳を送ると、ライセンス第 5 条に同意したことになります。つまり、貢献する権利があることを確認し、著作権者に対して、その貢献を Chickxel の一部として、またはそれ以外の方法で使用・改変・配布・再許諾・再ライセンスできる、永続的・全世界的・非独占的・無償・取消不能の権利を与えます。**オンラインで公開** でアップロードしたアセットはこれに含まれず、各アセットパッケージは独自のライセンスに従います。

この翻訳が英語原文と異なる場合は、英語原文が優先されます。
