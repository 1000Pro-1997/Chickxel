#!/usr/bin/env python3
"""업데이트 내역이 14개 언어로 다 있는지 본다(CI·릴리스 워크플로가 돌림).

CHANGELOG.md(영어 원본)의 맨 위 절(`## vX.Y.Z (날짜)` 또는 `## 미배포`가 아닌 첫 버전 절)이
CHANGELOG.ko.md와 앱에 담은 12개 언어의 CHANGELOG.<코드>.md에도 같은 머리로 있고, 소제목(`### `) 수가 같아야 한다.

    python tools/check-changelogs.py
"""

from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
# 영어 밖의 업데이트 내역 언어(파일 이름 = 앱 화면 언어 코드, UiLanguage.Bundled).
LANGS = ["ko", "zh-Hans", "zh-Hant", "ja", "es", "pt-BR", "de", "fr", "ru", "tr", "id", "vi", "th"]
VERSION = re.compile(r"^## (v\d+\.\d+\.\d+)\b.*$", re.M)


def section(text: str, version: str) -> str | None:
    """그 버전 절의 본문(다음 `## ` 또는 `# ` 머리까지). 없으면 None."""
    m = re.search(rf"^## {re.escape(version)}\b.*$", text, re.M)
    if m is None:
        return None
    rest = text[m.end():]
    end = re.search(r"^#{1,2} ", rest, re.M)
    return rest[:end.start()] if end else rest


def main() -> int:
    english = (ROOT / "CHANGELOG.md").read_text(encoding="utf-8")
    top = VERSION.search(english)
    if top is None:
        print("CHANGELOG.md: no version section", file=sys.stderr)
        return 1
    version = top.group(1)
    heads = len(re.findall(r"^### ", section(english, version) or "", re.M))
    problems = []
    for lang in LANGS:
        path = ROOT / f"CHANGELOG.{lang}.md"
        if not path.exists():
            problems.append(f"{path.name}: missing")
            continue
        body = section(path.read_text(encoding="utf-8"), version)
        if body is None:
            problems.append(f"{path.name}: no {version} section")
        elif (n := len(re.findall(r"^### ", body, re.M))) != heads:
            problems.append(f"{path.name}: {version} has {n} subheadings, CHANGELOG.md has {heads}")
    if problems:
        print("\n".join(problems) + "\n(write the newest version section in all fourteen languages, see AGENTS.md)", file=sys.stderr)
        return 1
    print(f"{version}: changelog in {len(LANGS) + 1} languages")
    return 0


if __name__ == "__main__":
    sys.exit(main())
