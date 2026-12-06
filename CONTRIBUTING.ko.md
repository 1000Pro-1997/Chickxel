# Chickxel에 기여하기

[English](CONTRIBUTING.md) · [한국어](CONTRIBUTING.ko.md) · [日本語](CONTRIBUTING.ja.md) · [简体中文](CONTRIBUTING.zh-Hans.md) · [繁體中文](CONTRIBUTING.zh-Hant.md) · [Español](CONTRIBUTING.es.md) · [Português (Brasil)](CONTRIBUTING.pt-BR.md) · [Deutsch](CONTRIBUTING.de.md) · [Français](CONTRIBUTING.fr.md) · [Русский](CONTRIBUTING.ru.md) · [Türkçe](CONTRIBUTING.tr.md) · [Bahasa Indonesia](CONTRIBUTING.id.md) · [Tiếng Việt](CONTRIBUTING.vi.md) · [ไทย](CONTRIBUTING.th.md)

이 문서는 CONTRIBUTING.md(영어 원문)의 번역입니다.

버그 고침·번역·문서 고침·새 기능을 풀 리퀘스트로 받습니다.

## 시작하기 전에

| 가진 것 | 보낼 곳 |
|---|---|
| 버그·불편한 점·아이디어 | [Discord](https://discord.gg/Avw7aUVxqr)나 [Issues](https://github.com/1000Pro-1997/Chickxel/issues)(**도움말 > Chickxel 정보…**의 버전과 OS를 적어 주세요) |
| 작은 변경: 오타·번역·분명한 버그 고침 | 바로 풀 리퀘스트 |
| 새 기능이나 UI 변경 | 먼저 이슈나 Discord에서 방향을 맞춘 뒤 작업 |
| 에셋(효과·팔레트·브러시 등) | 풀 리퀘스트가 아니라 앱의 **온라인에 올리기**로 올리기 |

## 풀 리퀘스트를 처리하는 방식

1. 저장소를 포크하고 브랜치를 만든 뒤 `main`으로 풀 리퀘스트를 엽니다.
2. CI가 Windows·macOS·Linux에서 앱을 빌드하고 테스트를 돌립니다. 처음 기여하는 사람의 CI는 관리자가 실행을 승인한 뒤 시작합니다.
3. 관리자가 모든 변경을 검토합니다. 합칠 수 있는 사람은 관리자뿐이고, 먼저 고쳐 달라고 요청할 수 있습니다.
4. 풀 리퀘스트는 squash merge로 커밋 하나로 합칩니다.
5. 업데이트 내역과 릴리스 노트는 관리자가 씁니다. `CHANGELOG*.md` 파일은 고치지 마세요.

## 빌드와 테스트

- .NET 10 SDK가 필요합니다.
- 보내기 전에 둘 다 통과해야 합니다.

  ```
  dotnet build Chickxel.sln
  dotnet test Chickxel.sln
  ```

- 홈페이지는 `docs/i18n/`에서 만듭니다. 거기 파일을 고쳤다면 `python tools/build-docs.py`를 실행해 만들어진 파일도 함께 커밋합니다. `docs/`의 만들어진 HTML은 손으로 고치지 마세요(원본과 다르면 CI가 실패합니다).
- 프로젝트 구조는 [DEVELOPMENT.md](DEVELOPMENT.md)에 있습니다.

## 변경 규칙

- **이모지·기호 문자를 아이콘으로 쓰지 않습니다.** 단추·메뉴·탭·목록은 벡터 아이콘을 씁니다. `src/Chickxel.App/VectorIcons.cs`에 24×24 선 아이콘(Lucide 모양)을 더하고 `Ui.Icon`·`Ui.IconButton`·`MenuItem.Icon`으로 보여 줍니다. 새 Lucide 아이콘은 `THIRD-PARTY-NOTICES.md`에도 적습니다.
- **문서와 커밋 메시지에도 이모지를 쓰지 않습니다.**
- **설정은 묶음 상자로 묶습니다.** 창이나 패널에 설정이 여러 개면 한 줄로 늘어놓지 말고 비슷한 것끼리 `Ui.Group(제목, 내용)`에 넣습니다.
- **가로 × 세로 입력은 `SizeField`**(`src/Chickxel.App/SizeField.cs`)를 씁니다. 숫자 상자 둘을 따로 놓지 않습니다.
- **새 창에서 Enter로 확인하지 않습니다.** 대화상자·설정 창의 동작은 단추를 눌러야만 일어나고 Esc는 취소입니다.
- **UI 글을 코드에 박지 않습니다.** 새 문구는 `src/Chickxel.App/Localization/UiStrings.resx`(한국어)와 `UiStrings.en.resx`(영어)에 넣습니다. 다른 언어는 선택이고, 빈 번역은 영어로 보입니다.
- **여러 OS에서 맞는 경로.** 경로는 `Path.Combine`으로 만들고, 대소문자만 다른 파일 이름을 만들지 않습니다.
- **줄 끝을 손으로 바꾸지 않습니다.** `.gitattributes`가 맞춥니다.
- **사용 가이드 내용**(`docs/i18n/guide*`, `src/Chickxel.App/Assets/Help/`)은 풀 리퀘스트에서 고쳐 쓰지 마세요. 가이드에 들어갈 내용을 풀 리퀘스트 설명에 적으면 관리자가 반영합니다. 번역 고침은 괜찮습니다.

사람과 AI 에이전트가 함께 지키는 전체 규칙은 [AGENTS.md](AGENTS.md)에 있습니다.

## 번역

- 한국어·영어 밖의 앱 문구는 `src/Chickxel.App/Localization/Languages/<코드>.csv`에 있습니다. 줄마다 `키, 번역, 영어 원문`이고, 번역 칸만 고칩니다.
- `{0}`·`{name}` 같은 자리 표시는 그대로 둡니다. `{0}`·`{1}`은 어순에 맞게 옮겨도 됩니다. 테스트가 번역마다 자리 표시가 같은지 확인합니다.
- 홈페이지·가이드 문구는 `docs/i18n/**/*.csv`에 언어마다 한 칸씩 있습니다. 고친 뒤 `python tools/build-docs.py`를 실행합니다.
- 새 언어를 더하고 싶으면 먼저 이슈나 Discord에서 물어봐 주세요.

## 라이선스

Chickxel은 소스를 공개하지만 오픈 소스는 아닙니다. [LICENSE](LICENSE)를 보세요.

풀 리퀘스트·패치·번역을 보내면 라이선스 5항에 동의하는 것입니다. 기여할 권리가 있음을 확인하고, 저작권자에게 그 기여를 Chickxel의 일부로 또는 다른 방식으로 쓰고·고치고·배포하고·재허락하고·라이선스를 다시 정할 수 있는 영구적이고 전 세계적이며 비독점적이고 무상이며 철회할 수 없는 권리를 줍니다. **온라인에 올리기**로 올린 에셋은 여기에 해당하지 않고, 에셋 패키지마다 자기 라이선스를 따릅니다.

이 번역이 영어 원문과 다르면 영어 원문을 따릅니다.
