# 為 Chickxel 做出貢獻

[English](CONTRIBUTING.md) · [한국어](CONTRIBUTING.ko.md) · [日本語](CONTRIBUTING.ja.md) · [简体中文](CONTRIBUTING.zh-Hans.md) · [繁體中文](CONTRIBUTING.zh-Hant.md) · [Español](CONTRIBUTING.es.md) · [Português (Brasil)](CONTRIBUTING.pt-BR.md) · [Deutsch](CONTRIBUTING.de.md) · [Français](CONTRIBUTING.fr.md) · [Русский](CONTRIBUTING.ru.md) · [Türkçe](CONTRIBUTING.tr.md) · [Bahasa Indonesia](CONTRIBUTING.id.md) · [Tiếng Việt](CONTRIBUTING.vi.md) · [ไทย](CONTRIBUTING.th.md)

本文是 CONTRIBUTING.md（英文原文）的翻譯。

歡迎透過提取要求（pull request）提交錯誤修正、翻譯、文件修正與新功能。

## 開始之前

| 你有的內容 | 送到 |
|---|---|
| 錯誤、不便之處或點子 | [Discord](https://discord.gg/Avw7aUVxqr) 或 [Issues](https://github.com/1000Pro-1997/Chickxel/issues)（請寫上 **說明 > 關於 Chickxel…** 中的版本與作業系統） |
| 小改動：錯字、翻譯、明確的錯誤修正 | 直接送出提取要求 |
| 新功能或介面改動 | 先在 Issue 或 Discord 討論做法，再開始動手 |
| 素材（效果、調色盤、筆刷等） | 不透過提取要求，請在應用程式中用 **線上發佈** 上傳 |

## 提取要求的處理方式

1. Fork 儲存庫、建立分支，然後向 `main` 開啟提取要求。
2. CI 會在 Windows、macOS 與 Linux 上建置應用程式並執行測試。首次貢獻者的 CI 需經維護者核准後才會執行。
3. 維護者會審查每一項改動。只有維護者能合併，也可能先請你修改。
4. 提取要求會以 squash merge 合併為一個提交。
5. 更新紀錄與發行說明由維護者撰寫。請不要修改 `CHANGELOG*.md` 檔案。

## 建置與測試

- 需要 .NET 10 SDK。
- 送出前以下兩項都必須通過：

  ```
  dotnet build Chickxel.sln
  dotnet test Chickxel.sln
  ```

- 網站由 `docs/i18n/` 產生。若修改了其中的檔案，請執行 `python tools/build-docs.py`，並將產生的檔案一併提交。請勿手動編輯 `docs/` 中產生的 HTML（與來源不一致時 CI 會失敗）。
- 專案結構請見 [DEVELOPMENT.md](DEVELOPMENT.md)（韓文）。

## 修改規則

- **不要把表情符號或符號字元當作圖示。** 按鈕、選單、分頁與清單使用向量圖示。在 `src/Chickxel.App/VectorIcons.cs` 新增 24×24 線條圖示（Lucide 風格），並以 `Ui.Icon`、`Ui.IconButton` 或 `MenuItem.Icon` 顯示。新的 Lucide 圖示也要寫入 `THIRD-PARTY-NOTICES.md`。
- **文件與提交訊息中也不要使用表情符號。**
- **以群組方塊歸類設定。** 視窗或面板中有多個設定時，不要只排成一長列，而是把相關的放進 `Ui.Group(標題, 內容)`。
- **寬 × 高輸入使用 `SizeField`**（`src/Chickxel.App/SizeField.cs`），不要放兩個分開的數字方塊。
- **新視窗中 Enter 不用於確認。** 對話方塊與設定視窗的動作只在按下按鈕時執行，Esc 為取消。
- **不要在程式碼中寫死介面文字。** 新文字放入 `src/Chickxel.App/Localization/UiStrings.resx`（韓文）與 `UiStrings.en.resx`（英文）。其他語言可選，空白的翻譯會顯示英文。
- **跨平台路徑。** 以 `Path.Combine` 組合路徑，不要新增僅大小寫不同的檔名。
- **不要手動更改換行字元**，由 `.gitattributes` 統一處理。
- **使用指南內容**（`docs/i18n/guide*`、`src/Chickxel.App/Assets/Help/`）請不要在提取要求中改寫。請在提取要求說明中寫出指南應有的內容，由維護者更新。翻譯修正則沒問題。

供人與 AI 代理共同遵守的完整規則請見 [AGENTS.md](AGENTS.md)（韓文）。

## 翻譯

- 韓文與英文以外的應用程式文字在 `src/Chickxel.App/Localization/Languages/<代碼>.csv`。每行為 `鍵, 譯文, 英文原文`，只修改譯文欄。
- 保留 `{0}`、`{name}` 等預留位置；`{0}`、`{1}` 可依語序調整位置。測試會檢查每個翻譯的預留位置是否一致。
- 網站與指南文字在 `docs/i18n/**/*.csv`，每種語言一欄。修改後請執行 `python tools/build-docs.py`。
- 想新增語言？請先在 Issue 或 Discord 詢問。

## 授權

Chickxel 公開原始碼，但不是開放原始碼軟體。請參閱 [LICENSE](LICENSE)。

送出提取要求、修補或翻譯，即表示你同意授權條款第 5 條：你確認有權提交該貢獻，並授予著作權人永久、全球、非專屬、免權利金、不可撤銷的授權，可將其作為 Chickxel 的一部分或以其他方式使用、修改、散布、再授權與重新授權。透過 **線上發佈** 上傳的素材不在此列，每個素材套件遵循其自身的授權。

本譯文與英文原文不一致時，以英文原文為準。
