#!/usr/bin/env python3
"""GitHub 릴리스 설명을 만든다(릴리스 워크플로가 돌림).

CHANGELOG.md(영어)의 그 버전 절, 이어서 언어마다 구분선과 `## <언어 이름>` 아래 CHANGELOG.<코드>.md의 같은 절을 붙인다
(그 절이 있는 언어만, 영어 절이 없으면 첫 언어 절은 머리 없이). discord-release.yml이 이 머리로 언어를 나눠 소제목과 움짤을 읽는다.

GitHub 릴리스 설명은 125000자까지다. 다 넣어서 넘치면 앞 언어부터 들어가는 만큼만 절을 통째로 싣고, 나머지 언어는 소제목(`### `)만 싣는다
(디스코드 공지는 소제목만 쓰고 움짤은 영어 절의 것을 쓰며, 앱 업데이트 창은 릴리스 자산의 CHANGELOG.<코드>.md를 읽으므로 그대로다).
소제목만으로도 넘치면 뒤 언어부터 뺀다. 줄인 언어는 맨 끝에 한 줄로 알린다.

    python tools/release-notes.py v1.2.3 [dist/RELEASE_NOTES.md]

절이 하나도 없으면 빈 파일을 쓴다(워크플로가 GitHub 자동 노트로 돌아감).
"""

from __future__ import annotations

import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
# GitHub 한도(125000자)보다 조금 작게.
LIMIT = 120000
# 영어 뒤에 붙는 차례와 머리 이름(discord-release.yml의 SECTION_LANGS와 같은 이름).
LANGS = [("ko", "한국어"), ("zh-Hans", "简体中文"), ("zh-Hant", "繁體中文"), ("ja", "日本語"), ("es", "Español"),
         ("pt-BR", "Português (Brasil)"), ("de", "Deutsch"), ("fr", "Français"), ("ru", "Русский"), ("tr", "Türkçe"),
         ("id", "Bahasa Indonesia"), ("vi", "Tiếng Việt"), ("th", "ไทย")]
FULL, HEADINGS, NONE = "full", "headings", "none"


def section(path: Path, tag: str) -> str:
    """그 버전 절의 본문(`## <tag>` 머리 다음부터 다음 `## `·`# ` 머리 앞까지). 없으면 빈 글."""
    if not path.is_file():
        return ""
    inside = False
    lines = []
    for line in path.read_text(encoding="utf-8").splitlines():
        if line.startswith("## "):
            inside = line == "## " + tag or line.startswith("## " + tag + " ")
            continue
        if line.startswith("# "):
            inside = False
        if inside:
            lines.append(line)
    return "\n".join(lines).strip("\n")


def headings(text: str) -> str:
    """절의 소제목 줄만."""
    return "\n".join(line for line in text.splitlines() if line.startswith("### "))


def render(entries: list[tuple[str, str]], modes: list[str]) -> str:
    """entries = (언어 이름, 절 본문). modes에 따라 통째로·소제목만·빼고 이어 붙인다."""
    out = ""
    short = []
    for (name, text), mode in zip(entries, modes):
        body = text if mode == FULL else headings(text) if mode == HEADINGS else ""
        if mode != FULL:
            short.append(name)
        if not body:
            continue
        if out:
            out += "\n---\n\n## " + name + "\n\n"
        out += body + "\n"
    if out and short:
        out += "\n---\n\nThe full notes in " + ", ".join(short) + " are in the attached CHANGELOG files.\n"
    return out


def build(tag: str, root: Path = ROOT, limit: int = LIMIT) -> str:
    entries = [("English", section(root / "CHANGELOG.md", tag))]
    entries += [(name, section(root / f"CHANGELOG.{code}.md", tag)) for code, name in LANGS]
    entries = [entry for entry in entries if entry[1]]
    modes = [FULL] * len(entries)
    if len(render(entries, modes)) <= limit:
        return render(entries, modes)
    # 넘침: 모두 소제목만으로 두고, 앞 언어부터 통째로 넣어도 들어가는 것만 되돌린다.
    modes = [HEADINGS] * len(entries)
    for i in range(len(entries) - 1, -1, -1):
        if len(render(entries, modes)) <= limit:
            break
        modes[i] = NONE
    for i in range(len(entries)):
        previous = modes[i]
        modes[i] = FULL
        if len(render(entries, modes)) > limit:
            modes[i] = previous
    return render(entries, modes)


def main() -> int:
    if len(sys.argv) not in (2, 3):
        print("usage: release-notes.py <tag> [output file]", file=sys.stderr)
        return 2
    notes = build(sys.argv[1])
    if len(sys.argv) == 3:
        out = Path(sys.argv[2])
        out.parent.mkdir(parents=True, exist_ok=True)
        out.write_bytes(notes.encode("utf-8"))
        print(f"{out}: {len(notes)} characters")
    else:
        sys.stdout.buffer.write(notes.encode("utf-8"))
    return 0


if __name__ == "__main__":
    sys.exit(main())
