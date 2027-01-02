# GuideShots — 사용 가이드 스크린샷

실제 Chickxel 화면을 화면 없이(Avalonia Headless + Skia) 띄워 사용 가이드(홈페이지·F1)용 PNG를 찍습니다. 샷마다 임시 설정 폴더(`CHICKXEL_DATA_DIR`)를 새로 만들어 사용자 설정과 실행 중인 앱을 건드리지 않습니다.

## 실행

```
dotnet run --project tools/GuideShots -- [쪽 id 앞부분 …]
dotnet run --project tools/GuideShots -- --list
```

- 인수가 없으면 모든 샷을 찍습니다. `screen-`처럼 앞부분만 주면 그 샷들만 찍습니다. 샷은 하나씩 따로 된 프로세스(`--only <id>`)에서 찍어 앞 샷이 남긴 창·타이머·폴더 감시가 다음 샷에 끼어들지 않습니다(4분이 넘으면 멈춘 것으로 보고 실패 처리).
- macOS에서 돌려도 Windows 모습(단축키 `Ctrl`)으로 찍습니다. 가이드 글이 `Ctrl` 기준이기 때문입니다.
- 그림에 보이는 예시 파일 폴더는 Windows `C:\ChickxelGuide\MyGame`, 그 밖에는 `/tmp/ChickxelGuide/MyGame`입니다. 샷마다 지우고 다시 만들므로 여러 프로세스를 같이 돌릴 때는 `GUIDESHOTS_ROOT`로 프로세스마다 다른 폴더를 주고, 빌드도 `dotnet build tools/GuideShots --artifacts-path <폴더>`로 나눕니다(저장소 루트에서 실행).
- `GUIDESHOTS_ROOT`는 샷마다 **폴더 전체를 삭제**하므로 저장소나 그 상위·하위 폴더를 지정할 수 없습니다. 다른 작업의 파일이 없는 전용 임시 폴더만 지정하세요.
- UI를 바꾼 뒤 다시 돌리면 같은 상태로 다시 찍힙니다. 그다음 `python tools/build-docs.py`로 홈페이지 HTML과 F1 가이드(WebP 포함)를 갱신합니다.

## 표시 규칙

- 글이 설명하는 곳은 `marks`로 **빨간 테두리 + 빨간 동그라미 번호**를 붙입니다. 번호는 `marks`에 적은 순서이고, 한 쪽(h3)의 그림이 여러 장이면 `firstNumber`로 이어서 붙입니다(쪽 안에서 번호가 겹치지 않게).
- 가이드 HTML에서는 `<figure class="shot">` 안의 `<figcaption>`에 ①②… 설명을 적고, 본문에서도 그 항목 앞에 같은 번호를 붙입니다.
- 우클릭 메뉴·펼친 목록·설정 팝업은 열린 채로 찍습니다(팝업은 창 그림에 합쳐짐).

## 구조

- `Kit/ShotKit.cs`: 메인 창 띄우기(`Main`), 창·대화상자 찍기(`Save`, `Dialog`), 영역 자르기(`SaveControl`, `SaveArea`), 빨간 번호 테두리(`marks` — 컨트롤이나 창 좌표 사각형, `Mark`), 키·마우스 입력, 메뉴 명령 실행(`Command`), 비공개 멤버 접근(`Get`/`Set`/`Call`). 열린 메뉴·우클릭 메뉴는 그림에 합쳐지고, 창에는 제목 줄을 그려 넣습니다.
- `Shots/<장>*.cs`: `[Shot("<쪽 id>")]` 메서드 하나가 그림 한 장 이상을 찍습니다. 여러 장이면 `<쪽 id>-2`처럼 이름을 붙입니다.
- `Kit/ClipRecorder.cs`: 움짤·기능 영상 녹화. 샷 안에서 실제 앱에 마우스·키 입력을 보내며(포인터 이동·누르기·끌기·글자 입력) 그때마다 메인 창(그 위에 뜬 대화상자·팝업 포함)의 한 영역을 프레임으로 찍고, 벡터로 그린 커서(화살표·손·I자·위아래 화살표·십자)와 누르는 동안의 빨간 고리를 얹습니다. 같은 그림이 이어지면 한 프레임으로 합칩니다. 저장은 애니메이션 WebP(Pillow — `python`과 Pillow 필요), GIF(ffmpeg palettegen/paletteuse), MP4 H.264(ffmpeg, yuv420p, faststart) + JPG 포스터입니다.
- `Shots/ClipShots.cs`: `clip-<파일 이름>` 샷이 움짤·영상 하나를 다시 녹화합니다(`clip-tools-pencil` → `docs/assets/guide/tools-pencil.webp`, `clip-feature-pivot` → `docs/assets/feature-pivot.mp4`·`.jpg` 등). 모두 다시 찍으려면 `-- clip-`. 가이드 움짤의 도구 장 캔버스는 12배, 홈페이지 기능 영상은 1280×656 창 + 제목 줄(1280×688)입니다. 앱 도움말의 숫자 칸 움짤(`screen-common-controls.webp`)만 한국어 화면(`ShotKit.UseLanguage`)이고 나머지는 영어 화면입니다.
- `Shots/ChangelogClips.cs`: 업데이트 내역에만 쓰는 움짤. `clip-changelog-<파일 이름>` 샷이 `docs/assets/changelog/<파일 이름>.gif`를 다시 녹화합니다(`clip-changelog-anim-vfx` → `anim-vfx.gif` — 애니메이션 탭 무대에서 기사 병아리가 검을 휘두르는 공격 애니메이션과 그 VFX). 기사 병아리 장면은 마스코트 그림(`docs/assets/mascot/`의 기본 병아리와 기사 병아리 투구)과 코드로 그린 검으로 만듭니다.
- `Sample/wolf.png`: 예시 그림(늑대귀 모험가). 열면 49×98 픽셀 그림으로 가져와집니다.
- `Sample/chick-side.png`: 뼈 심어 움직이기 샷(`Shots/SpriteRigShots.cs` — 창·비교 그림, 움짤 `clip-tools-sprite-rig`, 업데이트 내역 움짤 `clip-changelog-sprite-rig`)의 예시 그림(오른쪽을 보는 옆모습 병아리 15×21). 두 발로 읽히게 폭보다 키가 크고, 먼 다리는 가까운 다리보다 어둡게 칠했습니다.
- 그림 목록과 움짤 요청은 저장소 루트의 `가이드-이미지.md`에 있습니다.
