# ImeCheck — 한/영 입력 검사

실제 Chickxel(Release 빌드)을 임시 설정 폴더(`CHICKXEL_DATA_DIR`)로 띄워, 작업 화면 탭마다 보이는 글 입력란(최대 4개)에 포커스를 주고 한/영 키 → `r` `k` → 띄어쓰기를 보내 "가"가 들어가는지 봅니다. 친 글은 지우고 끝나면 앱과 임시 폴더를 지웁니다.

```
dotnet build src/Chickxel.App -c Release
dotnet run --project tools/ImeCheck            # 기본 탭 모두
dotnet run --project tools/ImeCheck -- VFX     # 그 탭만
```

- Windows 전용이고 한국어 입력기(Microsoft 입력기)가 깔려 있어야 합니다.
- 키보드·마우스를 실제로 보내므로 도는 1분쯤 동안 컴퓨터를 만지지 않습니다(사용자가 작업 중이면 먼저 묻고 돌립니다).
- 실패한 칸이 있으면 종료 코드 1. 원인 찾기는 `AGENTS.md`의 "한/영 입력"을 봅니다.
