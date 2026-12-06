# 为 Chickxel 做贡献

[English](CONTRIBUTING.md) · [한국어](CONTRIBUTING.ko.md) · [日本語](CONTRIBUTING.ja.md) · [简体中文](CONTRIBUTING.zh-Hans.md) · [繁體中文](CONTRIBUTING.zh-Hant.md) · [Español](CONTRIBUTING.es.md) · [Português (Brasil)](CONTRIBUTING.pt-BR.md) · [Deutsch](CONTRIBUTING.de.md) · [Français](CONTRIBUTING.fr.md) · [Русский](CONTRIBUTING.ru.md) · [Türkçe](CONTRIBUTING.tr.md) · [Bahasa Indonesia](CONTRIBUTING.id.md) · [Tiếng Việt](CONTRIBUTING.vi.md) · [ไทย](CONTRIBUTING.th.md)

本文是 CONTRIBUTING.md（英文原文）的翻译。

欢迎通过拉取请求提交错误修复、翻译、文档修正和新功能。

## 开始之前

| 你有的内容 | 发送到 |
|---|---|
| 错误、不便之处或想法 | [Discord](https://discord.gg/Avw7aUVxqr) 或 [Issues](https://github.com/1000Pro-1997/Chickxel/issues)（请写上 **帮助 > 关于 Chickxel…** 中的版本和操作系统） |
| 小改动：错别字、翻译、明确的错误修复 | 直接提交拉取请求 |
| 新功能或界面改动 | 先在 Issue 或 Discord 中商定做法，再开始动手 |
| 资源（效果、调色板、画笔等） | 不通过拉取请求，请在应用中用 **在线发布** 上传 |

## 拉取请求的处理方式

1. Fork 仓库，创建分支，然后向 `main` 发起拉取请求。
2. CI 会在 Windows、macOS 和 Linux 上构建应用并运行测试。首次贡献者的 CI 需要维护者批准后才会运行。
3. 维护者会审查每一处改动。只有维护者可以合并，可能会先请你修改。
4. 拉取请求以 squash merge 方式合并为一个提交。
5. 更新日志和发布说明由维护者撰写。请不要修改 `CHANGELOG*.md` 文件。

## 构建与测试

- 需要 .NET 10 SDK。
- 提交前以下两项都必须通过：

  ```
  dotnet build Chickxel.sln
  dotnet test Chickxel.sln
  ```

- 网站由 `docs/i18n/` 生成。如果修改了其中的文件，请运行 `python tools/build-docs.py`，并把生成的文件一起提交。不要手动编辑 `docs/` 中生成的 HTML（与源文件不一致时 CI 会失败）。
- 项目结构见 [DEVELOPMENT.md](DEVELOPMENT.md)（韩语）。

## 修改规则

- **不要把表情符号或符号字符当作图标。** 按钮、菜单、标签页和列表使用矢量图标。在 `src/Chickxel.App/VectorIcons.cs` 中添加 24×24 线条图标（Lucide 风格），并用 `Ui.Icon`、`Ui.IconButton` 或 `MenuItem.Icon` 显示。新的 Lucide 图标也要写入 `THIRD-PARTY-NOTICES.md`。
- **文档和提交信息中也不要使用表情符号。**
- **用分组框归类设置。** 窗口或面板中有多个设置时，不要只排成一长列，而是把相关的放进 `Ui.Group(标题, 内容)`。
- **宽 × 高输入使用 `SizeField`**（`src/Chickxel.App/SizeField.cs`），不要放两个单独的数字框。
- **新窗口中 Enter 不用于确认。** 对话框和设置窗口中的操作只在点击按钮时执行，Esc 为取消。
- **不要在代码中写死界面文字。** 新文字放入 `src/Chickxel.App/Localization/UiStrings.resx`（韩语）和 `UiStrings.en.resx`（英语）。其他语言可选，留空的翻译会显示英文。
- **跨平台路径。** 用 `Path.Combine` 拼接路径，不要添加仅大小写不同的文件名。
- **不要手动更改换行符**，由 `.gitattributes` 统一处理。
- **使用指南内容**（`docs/i18n/guide*`、`src/Chickxel.App/Assets/Help/`）请不要在拉取请求中改写。请在拉取请求说明中写出指南应写的内容，由维护者更新。翻译修正可以直接提交。

供人和 AI 代理共同遵守的完整规则见 [AGENTS.md](AGENTS.md)（韩语）。

## 翻译

- 韩语和英语以外的应用文字在 `src/Chickxel.App/Localization/Languages/<代码>.csv` 中。每行为 `键, 译文, 英文原文`，只修改译文列。
- 保留 `{0}`、`{name}` 等占位符；`{0}`、`{1}` 可以按语序调整位置。测试会检查每个翻译的占位符是否一致。
- 网站和指南文字在 `docs/i18n/**/*.csv` 中，每种语言一列。修改后请运行 `python tools/build-docs.py`。
- 想添加新语言？请先在 Issue 或 Discord 中询问。

## 许可证

Chickxel 公开源代码，但不是开源软件。请参阅 [LICENSE](LICENSE)。

提交拉取请求、补丁或翻译即表示你同意许可证第 5 条：你确认有权提交该贡献，并授予版权所有者永久、全球、非独占、免版税、不可撤销的许可，可将其作为 Chickxel 的一部分或以其他方式使用、修改、分发、再许可和重新授权。通过 **在线发布** 上传的资源不在此列，每个资源包遵循其自身的许可证。

本译文与英文原文不一致时，以英文原文为准。
