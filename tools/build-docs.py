#!/usr/bin/env python3
"""Build the website pages (and then the in-app guide) from one template per page.

Sources (docs/i18n/):
  <page>.html  structure shared by every language. Placeholders:
                 {{key}}               a row of <page>.csv in the page's language
                 {{root}}              path to the site root ("" for Korean, "../" for docs/<lang>/)
                 {{lang}}              the page's language code (ko, en, ...)
                 {{key:<command id>}}  the app command's default shortcut as <kbd>s (docs/i18n/shortcuts.json, written by
                                       `dotnet run --project tools/GuideShots -- --shortcuts docs/i18n/shortcuts.json`);
                                       the website shows ⌘⌥⇧ on macOS and the app's F1 guide shows the user's own keys
                 {{selected:<lang>}}   " selected" on the page of that language (language picker)
                 {{canonical}}         this page's address in this language (https://chickxel.com/<lang>/<page>)
                 {{alternates}}        <link rel="alternate" hreflang> for every language of this page + x-default (English)
                 {{langscript}}        script that sends a first visit to the browser's language (or the remembered
                                       chickxel-lang choice) among this page's languages, English otherwise
                 {{langmenu}}          account-menu language row ("Language" in English on every page, so anyone can
                                       find it, + current language) and the
                                       folded two-column list of this page's languages (names in LANGUAGE_NAMES)
                 {{MainStrings.Name}}  an app string (src/Chickxel.App/Localization or
                 {{UiStrings.Name}}    src/Chickxel.Core/Localization <Table>.resx / <Table>.<lang>.resx),
                                       so tool and menu names match the app
                 {{icon:<VectorIcon>}} that app icon inline at text size (<svg> from the path data in
                                       src/Chickxel.App/VectorIcons.cs, class tone-<tone> from Ui.ToneOf in Ui.cs:
                                       Trash red, Globe/ExternalLink teal, Star yellow, Plus/FilePlus green); the app's
                                       F1 guide draws the same icon (build-help.py carries it as an icon run)
                 {{toc:<section id>}}  <ol> of links to every <h3 id> in that <section class="doc"> (sidebar contents)
                 {{glossary}}          table of every glossary term (term.* rows) with its link and definition
               A line that is only {{include:<path>}} is replaced by docs/i18n/<path> (the guide keeps one file per
               chapter in docs/i18n/guide/).
  <page>.csv   strings in the app's translation CSV format: first row `key,ko,en,...`,
               second row `#name,한국어,English,...`. Values may use {{root}} and app strings too.
               An empty cell falls back to English, then Korean. docs/i18n/<page>/*.csv rows are merged in
               (a key may appear only once across all of them).
  Glossary rows (any of those CSVs): term.<id> = aliases separated by "|" (the first is the shown name),
               term.<id>.to = target anchor (no "#"; the Korean cell is used for every language),
               term.<id>.def = one-sentence definition. On every guide page (h3) the first plain-text mention of a
               term in a paragraph, list item or table cell links to its target, unless the target is on that page.
               Text inside an element with class="nolink" (e.g. <span class="nolink">연필</span> for an icon name)
               is never linked.

Output: docs/<page>.html for Korean and docs/<lang>/<page>.html for every other column, docs/sitemap.xml for every
page and language, then `tools/build-help.py` regenerates src/Chickxel.App/Assets/Help/help.<lang>.json.
Pages of a language that has no guide link to the English guide. App strings of a language the app lacks are English.

    python tools/build-docs.py           # write pages + in-app guide
    python tools/build-docs.py --check   # exit 1 if a page is out of date, a key is unknown/unused,
                                         # or a guide page breaks the writing rules (AGENTS.md: figures first,
                                         # ①… defined in the caption, no 1. ② double numbering)

Python 3 standard library only.
"""

from __future__ import annotations

import csv
import html
import json
import re
import runpy
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "docs" / "i18n"
DOCS = ROOT / "docs"
RESX_DIRS = [ROOT / "src" / "Chickxel.App" / "Localization", ROOT / "src" / "Chickxel.Core" / "Localization"]
BASE_LANG = "ko"
PLACEHOLDER = re.compile(r"\{\{(key:[^{}]+|[\w.:\-]+)\}\}")
INCLUDE = re.compile(r"^\{\{include:([\w./\-]+)\}\}[ \t]*\r?$", re.M)
SHORTCUTS = SRC / "shortcuts.json"
MODIFIERS = ("Ctrl", "Control", "Meta", "Alt", "Shift")
SITE = "https://chickxel.com/"
# 언어 메뉴에 보일 이름(그 언어 자신의 표기) — 앱의 LanguagePicker.CommonLanguages와 같은 차례.
LANGUAGE_NAMES = {
    "ko": "한국어", "en": "English", "ja": "日本語", "zh-Hans": "简体中文", "zh-Hant": "繁體中文", "es": "Español",
    "fr": "Français", "de": "Deutsch", "pt": "Português", "ru": "Русский", "tr": "Türkçe", "id": "Bahasa Indonesia", "vi": "Tiếng Việt", "th": "ไทย",
}
GLOBE = ('<svg class="icon" viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="10"/>'
         '<path d="M12 2a14.5 14.5 0 0 0 0 20 14.5 14.5 0 0 0 0-20"/><path d="M2 12h20"/></svg>')
CHEVRON = '<svg class="icon chev" viewBox="0 0 24 24" aria-hidden="true"><path d="m6 9 6 6 6-6"/></svg>'

_resx_cache: dict[tuple[str, str], dict[str, str]] = {}
_shortcuts: dict[str, list[str]] | None = None
_icons: dict[str, tuple[list[str], bool]] | None = None
_tones: dict[str, str] | None = None
VECTOR_ICONS = ROOT / "src" / "Chickxel.App" / "VectorIcons.cs"
UI_CS = ROOT / "src" / "Chickxel.App" / "Ui.cs"


def _switch_arms(source: str, head: str, path: Path) -> list[tuple[list[str], str]]:
    """C# `<head> => icon switch { VectorIcon.A or VectorIcon.B => <값>, ... }`의 갈래들 → ([이름...], 값 글자)."""
    m = re.search(re.escape(head) + r"\s*=>\s*icon switch\s*\{(.*?)\n\s*\};", source, re.S)
    if m is None:
        raise SystemExit(f"{path.relative_to(ROOT)}: `{head}` switch not found")
    arms = []
    for arm in re.finditer(r"((?:VectorIcon\.\w+\s*(?:or\s+)?)+)=>\s*(\[.*?\]|[\w.]+)\s*,", m.group(1), re.S):
        arms.append((re.findall(r"VectorIcon\.(\w+)", arm.group(1)), arm.group(2)))
    return arms


def vector_icons() -> dict[str, tuple[list[str], bool]]:
    """앱 아이콘(VectorIcons.Paths): 이름 → (SVG 경로들, 채우기만 하는 로고인지 — VectorIcons.Solid)."""
    global _icons
    if _icons is None:
        source = VECTOR_ICONS.read_text(encoding="utf-8")

        def num(x: float) -> str:
            return f"{x:g}"

        def circle(args: str) -> str:
            cx, cy, r = (float(a) for a in args.split(","))
            # VectorIcons.Circle과 같은 모양(반원 두 개)
            return f"M{num(cx - r)} {num(cy)}a{num(r)} {num(r)} 0 1 0 {num(2 * r)} 0a{num(r)} {num(r)} 0 1 0 {num(-2 * r)} 0z"

        solid_m = re.search(r"bool Solid\(VectorIcon icon\)\s*=>\s*icon is ([^;]+);", source)
        solid = set(re.findall(r"VectorIcon\.(\w+)", solid_m.group(1))) if solid_m else set()
        _icons = {}
        for names, body in _switch_arms(source, "private static string[] Paths(VectorIcon icon)", VECTOR_ICONS):
            items = re.findall(r'"([^"]*)"|Circle\(([^)]*)\)', body)
            leftover = re.sub(r'"[^"]*"|Circle\([^)]*\)|[\s,\[\]]', "", body)
            if leftover:
                raise SystemExit(f"{VECTOR_ICONS.relative_to(ROOT)}: can't read the paths of {', '.join(names)}: {leftover[:40]}")
            paths = [p if p else circle(c) for p, c in items]
            for name in names:
                _icons[name] = (paths, name in solid)
    return _icons


def icon_tones() -> dict[str, str]:
    """Ui.ToneOf: 아이콘 이름 → 단추 색 뜻(danger·online·favorite·create). 없는 아이콘은 글자색."""
    global _tones
    if _tones is None:
        source = UI_CS.read_text(encoding="utf-8")
        _tones = {}
        for names, tone in _switch_arms(source, "public static ButtonTone ToneOf(VectorIcon icon)", UI_CS):
            for name in names:
                _tones[name] = tone.removeprefix("ButtonTone.").lower()
    return _tones


def icon_html(name: str, where: str) -> str:
    """{{icon:<VectorIcon>}}: 앱 아이콘을 글자 크기 <svg>로(색은 앱 단추 색 뜻대로, 둘레 글이 이름을 말하므로 화면 읽기에서는 숨김)."""
    icons = vector_icons()
    if name not in icons or not icons[name][0]:
        raise SystemExit(f"{where}: unknown icon {{{{icon:{name}}}}} (not a VectorIcon with paths in "
                         f"{VECTOR_ICONS.relative_to(ROOT)})")
    paths, solid = icons[name]
    classes = "icon inline-icon" + (" solid" if solid else "")
    if (tone := icon_tones().get(name)) and tone != "none":
        classes += f" tone-{tone}"
    body = "".join(f'<path d="{html.escape(d)}"/>' for d in paths)
    return f'<svg class="{classes}" viewBox="0 0 24 24" aria-hidden="true" data-icon="{name}">{body}</svg>'


def shortcut_html(command: str, page: str) -> str:
    """명령의 기본 단축키(앱 단축키 내보내기 모양 shortcuts.json의 첫 키)를 <kbd>로. 앱 F1은 data-cmd로 사용자가 바꾼 키를 보인다."""
    global _shortcuts
    if _shortcuts is None:
        _shortcuts = json.loads(SHORTCUTS.read_text(encoding="utf-8"))["shortcuts"]
    keys = _shortcuts.get(command)
    if keys is None:
        raise SystemExit(f"{page}: unknown shortcut command {command!r} (docs/i18n/shortcuts.json)")
    if not keys:
        raise SystemExit(f"{page}: command {command!r} has no default shortcut")
    # 키 이름에 '+'가 들어갈 수 있으므로(Num+) 알려진 수정자만 앞에서 떼어 낸다(앱 Shortcuts.Parse와 같음).
    text, parts = keys[0], []
    while (plus := text.find("+")) > 0 and plus < len(text) - 1 and text[:plus] in MODIFIERS:
        parts.append(text[:plus])
        text = text[plus + 1:]
    parts.append(text)
    kbds = "+".join(f"<kbd>{html.escape(k)}</kbd>" for k in parts)
    return f'<span class="key" data-cmd="{html.escape(command)}">{kbds}</span>'


# 앱에 담은 번역 CSV의 언어 코드(홈페이지 언어 폴더 이름과 다른 것만).
APP_LANGUAGE_CODES = {"pt": "pt-BR"}
APP_LANGUAGES = ROOT / "src" / "Chickxel.App" / "Localization" / "Languages"
_app_translation_cache: dict[str, dict[str, tuple[str, str]]] = {}


def app_translations(lang: str) -> dict[str, tuple[str, str]]:
    """앱에 담은 번역 CSV(src/Chickxel.App/Localization/Languages/<코드>.csv): "표.키" → (번역, 번역한 영어 원문). 없으면 빈 것."""
    cached = _app_translation_cache.get(lang)
    if cached is not None:
        return cached
    values: dict[str, tuple[str, str]] = {}
    path = APP_LANGUAGES / f"{APP_LANGUAGE_CODES.get(lang, lang)}.csv"
    if path.exists():
        with open(path, encoding="utf-8-sig", newline="") as f:
            rows = list(csv.reader(f))
        source = rows[0].index("#source") if "#source" in rows[0] else None
        for row in rows[1:]:
            if row and not row[0].startswith("#") and len(row) > 1 and row[1]:
                values[row[0]] = (row[1], row[source] if source is not None and len(row) > source else "")
    _app_translation_cache[lang] = values
    return values


def resx(table: str, lang: str) -> dict[str, str]:
    """앱 문구 표(<table>.resx = 한국어, <table>.en.resx = 영어, 그 밖은 앱에 담은 번역 CSV). 그 언어 값이 없으면 영어(앱 화면과 같음)."""
    cached = _resx_cache.get((table, lang))
    if cached is not None:
        return cached
    base = next((d / f"{table}.resx" for d in RESX_DIRS if (d / f"{table}.resx").exists()), None)
    if base is None:
        raise SystemExit(f"unknown app string table: {table}")

    def load(path: Path) -> dict[str, str]:
        if not path.exists():
            return {}
        return {d.get("name"): d.findtext("value") or "" for d in ET.parse(path).getroot().iter("data")}

    values = load(base)
    if lang != BASE_LANG:
        values = {**values, **load(base.with_name(f"{table}.en.resx"))}
        if lang != "en":
            # 앱처럼 번역한 영어 원문이 지금 영어 문구와 같은 것만(바뀐 문구는 영어로).
            prefix = table + "."
            for key, (text, source) in app_translations(lang).items():
                if key.startswith(prefix) and (name := key[len(prefix):]) in values and (not source or source == values[name]):
                    values[name] = text
    _resx_cache[(table, lang)] = values
    return values


def read_strings(path: Path) -> tuple[list[str], dict[str, dict[str, str]]]:
    """<page>.csv → (언어 목록, key → {언어: 값})."""
    with open(path, encoding="utf-8", newline="") as f:
        rows = list(csv.reader(f))
    header = rows[0]
    if header[0] != "key" or BASE_LANG not in header[1:]:
        raise SystemExit(f"{path}: first row must be key,{BASE_LANG},...")
    langs = header[1:]
    strings: dict[str, dict[str, str]] = {}
    for row in rows[1:]:
        if not row or row[0].startswith("#"):
            continue
        if row[0] in strings:
            raise SystemExit(f"{path}: duplicate key {row[0]}")
        # Windows 체크아웃의 CSV 따옴표 안 줄바꿈도 LF로 맞춰 OS마다 생성 결과가 같게 한다.
        strings[row[0]] = {lang: row[i + 1].replace("\r\n", "\n").replace("\r", "\n") if i + 1 < len(row) else ""
                           for i, lang in enumerate(langs)}
    return langs, strings


def page_strings(page: str) -> tuple[list[str], dict[str, dict[str, str]]]:
    """<page>.csv에 docs/i18n/<page>/*.csv(장마다 나눈 문구)를 합친다. 같은 키가 두 번 나오면 실패."""
    langs, strings = read_strings(SRC / f"{page}.csv")
    parts = SRC / page
    for part in sorted(parts.glob("*.csv")) if parts.is_dir() else []:
        part_langs, part_strings = read_strings(part)
        if part_langs != langs:
            raise SystemExit(f"{part.relative_to(ROOT)}: languages {part_langs} differ from {page}.csv {langs}")
        for key in part_strings:
            if key in strings:
                raise SystemExit(f"{part.relative_to(ROOT)}: duplicate key {key}")
        strings.update(part_strings)
    return langs, strings


def load_template(path: Path) -> str:
    """{{include:<경로>}} 줄을 docs/i18n/<경로> 내용으로 바꾼 틀."""
    text = path.read_text(encoding="utf-8")

    def include(m: re.Match) -> str:
        part = SRC / m.group(1)
        if not part.is_file():
            raise SystemExit(f"{path.name}: include not found: {m.group(1)}")
        return part.read_text(encoding="utf-8").rstrip("\r\n")

    return INCLUDE.sub(include, text)


TERM_KEY = re.compile(r"^term\.([\w\-]+)(\.to|\.def)?$")


def glossary_terms(strings: dict[str, dict[str, str]], page: str) -> dict[str, dict[str, dict[str, str]]]:
    """term.<id>(별칭) · term.<id>.to(목표 앵커) · term.<id>.def(뜻) → id → {"names"|"to"|"def": 언어별 값}."""
    terms: dict[str, dict[str, dict[str, str]]] = {}
    for key, cells in strings.items():
        if m := TERM_KEY.match(key):
            terms.setdefault(m.group(1), {})[{None: "names", ".to": "to", ".def": "def"}[m.group(2)]] = cells
    for tid, t in terms.items():
        missing = [part for part in ("names", "to", "def") if part not in t]
        if missing:
            raise SystemExit(f"{page}: glossary term {tid} is missing term.{tid}" + ", ".join(
                "" if p == "names" else f".{p}" for p in missing))
        if t["to"][BASE_LANG].startswith("#"):
            raise SystemExit(f"{page}: term.{tid}.to must be an anchor id without '#'")
    return terms


def cell(cells: dict[str, str], lang: str) -> str:
    return cells.get(lang) or cells.get("en") or cells.get(BASE_LANG, "")


def term_names(t: dict[str, dict[str, str]], lang: str) -> list[str]:
    return [n.strip() for n in cell(t["names"], lang).split("|") if n.strip()]


def page_file(page: str) -> str:
    """그 쪽의 파일 이름(첫 쪽은 폴더 주소 그대로라 빈 값)."""
    return "" if page == "index" else f"{page}.html"


def page_url(page: str, lang: str) -> str:
    """검색 엔진에 알리는 주소(Cloudflare Pages는 .html 없이도 연다)."""
    return SITE + ("" if lang == BASE_LANG else f"{lang}/") + ("" if page == "index" else page)


def lang_script(page: str, lang: str, langs: list[str]) -> str:
    """
    처음 온 사람을 브라우저 언어(navigator.languages 차례)의 쪽으로, 고른 언어(chickxel-lang)가 있으면 그 쪽으로 보낸다.
    그 쪽에 없는 언어면 영어. 중국어는 zh-TW·zh-HK·zh-Hant → 번체, 나머지 zh → 간체, 그 밖은 첫 부분(pt-BR → pt)으로 찾는다.
    """
    root = "" if lang == BASE_LANG else "../"
    return f"""// 처음 온 사람은 브라우저 언어로(이 쪽에 없는 언어면 영어). 고른 언어는 기억한다.
(function () {{
  // 검색 엔진은 넘기지 않는다(로봇은 브라우저 언어가 대개 영어라 다른 언어 쪽이 늘 영어로 넘어가 색인되지 않음 — 언어별 쪽은 hreflang으로 알려 줌)
  if (/bot|crawl|spider|slurp|yeti|daum|mediapartners/i.test(navigator.userAgent || '')) return;
  var langs = {json.dumps(langs)};
  function find(code) {{
    code = String(code || '').toLowerCase();
    var want = /^zh-(tw|hk|mo|hant)/.test(code) ? 'zh-hant' : /^zh/.test(code) ? 'zh-hans' : code.split('-')[0];
    for (var i = 0; i < langs.length; i++) if (langs[i].toLowerCase() === want) return langs[i];
    return null;
  }}
  var saved = null;
  try {{ saved = localStorage.getItem('chickxel-lang'); }} catch (e) {{}}
  var want = saved && langs.indexOf(saved) >= 0 ? saved : null;
  var browser = navigator.languages && navigator.languages.length ? navigator.languages : [navigator.language];
  for (var i = 0; !want && i < browser.length; i++) want = find(browser[i]);
  want = want || 'en';
  if (want !== '{lang}') location.replace('{root}' + (want === '{BASE_LANG}' ? '' : want + '/') + '{page_file(page)}' + location.search + location.hash);
}})();"""


def alternates(page: str, langs: list[str]) -> str:
    lines = [f'<link rel="alternate" hreflang="{l}" href="{page_url(page, l)}">' for l in langs]
    lines.append(f'<link rel="alternate" hreflang="x-default" href="{page_url(page, "en")}">')
    return "\n".join(lines)


def lang_menu(page: str, lang: str, langs: list[str]) -> str:
    """
    계정 메뉴의 언어: 지금 언어를 보이는 한 줄(누르면 펼침) + 두 칸으로 놓은 언어 목록(언어가 많아도 메뉴가 길어지지 않게).
    줄 이름은 어느 쪽에서나 영어 "Language"(읽지 못하는 언어 쪽에 들어와도 찾게).
    """
    root = "" if lang == BASE_LANG else "../"
    items = []
    for l in langs:
        href = root + ("" if l == BASE_LANG else f"{l}/") + (page_file(page) or "index.html")
        name = LANGUAGE_NAMES[l]
        items.append(f'<a class="menu-item" href="{href}" data-lang="{l}" hreflang="{l}" lang="{l}"><span>{name}</span></a>')
    return (f'<button class="menu-item lang-toggle" type="button" aria-expanded="false" aria-controls="lang-list">{GLOBE}'
            f'<span lang="en">Language</span><span class="lang-current" lang="{lang}">{LANGUAGE_NAMES[lang]}</span>{CHEVRON}</button>\n'
            f'<div class="lang-list" id="lang-list" hidden>\n' + "\n".join(items) + "\n</div>")


def render(template: str, strings: dict[str, dict[str, str]], lang: str, page: str, used: set[str], langs: list[str],
           guide_langs: list[str]) -> str:
    root = "" if lang == BASE_LANG else "../"
    keys: list[str] = []  # 지금 펼치는 CSV 키(오류 알림에 씀)

    def value(key: str, depth: int) -> str:
        if key == "root":
            return root
        if key == "lang":
            return lang
        if key == "canonical":
            return page_url(page, lang)
        if key == "alternates":
            return alternates(page, langs)
        if key == "langscript":
            return lang_script(page, lang, langs)
        if key == "langmenu":
            return lang_menu(page, lang, langs)
        if key == "glossary":
            return glossary_table()
        if key.startswith("toc:"):
            return f"<!--toc:{key[len('toc:'):]}-->"
        if key.startswith("key:"):
            return shortcut_html(key[len("key:"):], page)
        if key.startswith("icon:"):
            return icon_html(key[len("icon:"):], f"{page} ({lang}" + (f", key {keys[-1]})" if keys else ", template)"))
        if key.startswith("selected:"):
            return " selected" if key[len("selected:"):] == lang else ""
        table, _, name = key.partition(".")
        if table.endswith("Strings") and name:
            values = resx(table, lang)
            if name not in values:
                raise SystemExit(f"{page}: unknown app string {key}")
            text = values[name]
            if table == "MainStrings" and name.startswith("Menu_"):
                # 메뉴 이름의 접근 키 밑줄(F_rame, 프레임·레이어(_R))은 앱 메뉴처럼 글자만 보인다("__"는 밑줄 한 개).
                text = re.sub(r"_(.)", r"\1", text)
            return html.escape(text)
        if key not in strings:
            raise SystemExit(f"{page}: unknown key {{{{{key}}}}}")
        used.add(key)
        text = cell(strings[key], lang)
        if depth >= 2:
            return text
        keys.append(key)
        try:
            return expand(text, depth + 1)
        finally:
            keys.pop()

    def expand(text: str, depth: int) -> str:
        return PLACEHOLDER.sub(lambda m: value(m.group(1), depth), text)

    def glossary_table() -> str:
        rows = []
        for tid, t in terms.items():
            names = term_names(t, lang)
            if not names:
                raise SystemExit(f"{page}: glossary term {tid} has no name in {lang}")
            rows.append((names[0].casefold(), names, t, tid))
        out = []
        for _, names, t, tid in sorted(rows, key=lambda r: r[0]):
            keys.append(f"term.{tid}.def")
            also = f' <span class="term-aka nolink">({html.escape(", ".join(names[1:]))})</span>' if len(names) > 1 else ""
            out.append(f'<tr><td><a href="#{t["to"][BASE_LANG]}">{html.escape(names[0])}</a>{also}</td>'
                       f'<td>{expand(cell(t["def"], lang), 1)}</td></tr>')
            keys.pop()
        return "\n".join(out)

    terms = glossary_terms(strings, page)
    used.update(k for k in strings if TERM_KEY.match(k))
    text = fill_toc(expand(template, 0), page)
    # 가이드가 없는 언어의 쪽은 가이드 링크를 영어 가이드로.
    if page != "guide" and lang not in guide_langs:
        text = text.replace('href="guide.html', 'href="../en/guide.html')
    return link_terms(text, terms, lang, page) if terms else text


SECTION = re.compile(r'<section class="doc[^"]*" id="([\w\-]+)">(.*?)</section>', re.S)
H3 = re.compile(r'<h3 id="([\w\-]+)"[^>]*>(.*?)</h3>', re.S)
TAGS = re.compile(r"<[^>]+>")


def fill_toc(text: str, page: str) -> str:
    """<!--toc:<장 id>--> 자리에 그 장(section)의 h3 쪽 링크 목록."""
    chapters = {m.group(1): H3.findall(m.group(2)) for m in SECTION.finditer(text)}

    def toc(m: re.Match) -> str:
        cid = m.group(1)
        if not chapters.get(cid):
            raise SystemExit(f"{page}: {{{{toc:{cid}}}}} — no <section class=\"doc\" id=\"{cid}\"> with <h3 id> pages")
        return "<ol>" + "".join(f'<li><a href="#{pid}">{TAGS.sub("", title).strip()}</a></li>'
                                for pid, title in chapters[cid]) + "</ol>"

    return re.sub(r"<!--toc:([\w\-]+)-->", toc, text)


TOKEN = re.compile(r"<!--.*?-->|<(/?)([a-zA-Z][\w-]*)((?:[^>\"']|\"[^\"]*\"|'[^']*')*)>", re.S)
ID_ATTR = re.compile(r"""\bid=["']([^"']+)["']""")
CLASS_ATTR = re.compile(r"""\bclass=["']([^"']+)["']""")
VOID_TAGS = {"area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "source", "track", "wbr"}
# 이 안의 글은 링크하지 않는다(이미 링크, 코드·키, 제목, 그림 설명, 머리·목차·바닥).
NO_LINK_TAGS = {"a", "code", "kbd", "pre", "h1", "h2", "h3", "h4", "h5", "h6", "figcaption", "script", "style",
                "button", "select", "option", "label", "textarea", "title", "head", "header", "footer", "nav", "aside"}
LINK_IN_TAGS = {"p", "li", "td", "th", "dd"}


def link_terms(text: str, terms: dict[str, dict[str, dict[str, str]]], lang: str, page: str) -> str:
    """쪽(h3)마다 용어가 처음 나오는 평문을 그 용어의 쪽으로 링크한다(그 용어의 목표가 지금 쪽 안이면 두지 않음)."""
    # 앵커 → 그 앵커가 들어 있는 쪽(장 머리말이면 장 id, 아니면 h3 id)
    anchor_page: dict[str, str] = {}
    cur = ""
    for m in TOKEN.finditer(text):
        if not m.group(2) or m.group(1):
            continue
        tag, attrs = m.group(2).lower(), m.group(3)
        if (idm := ID_ATTR.search(attrs)) is None:
            continue
        if tag == "h3" or (tag == "section" and "doc" in (CLASS_ATTR.search(attrs) or ["", ""])[1].split()):
            cur = idm.group(1)
        anchor_page[idm.group(1)] = cur
    alias_to: dict[str, str] = {}
    for tid, t in terms.items():
        target = t["to"][BASE_LANG]
        if anchor_page.get(target) != target:
            raise SystemExit(f"{page}: term.{tid}.to → #{target} must be a guide page (<h3 id>) or chapter "
                             f"(<section id>) — the app's F1 guide can only open those")
        for name in term_names(t, lang):
            for variant in {name, name[:1].upper() + name[1:], name[:1].lower() + name[1:]}:
                if alias_to.setdefault(variant, tid) != tid:
                    raise SystemExit(f"{page}: glossary alias {variant!r} ({lang}) belongs to both "
                                     f"term.{alias_to[variant]} and term.{tid}")
    if not alias_to:
        return text
    # 낱말 경계: 한국어는 한글, 터키어는 터키 글자(ç ğ ı ö ş ü …)도 낱말 글자로 본다 — "katmanı" 안의 "katman"을 잇지 않게.
    # 베트남어는 성조 붙은 라틴 글자(à ạ ơ ư đ …)도 낱말 글자. 타이어는 띄어쓰기가 없어 일본어·중국어처럼 경계를 보지 않는다.
    word = (r"0-9A-Za-z" + ("가-힣" if lang == "ko" else "") + ("ÇçĞğİıÖöŞşÜüÂâÎîÛû" if lang == "tr" else "")
            + ("\u00C0-\u024F\u1E00-\u1EFF" if lang == "vi" else ""))
    alternatives = "|".join(re.escape(a) for a in sorted(alias_to, key=len, reverse=True))
    pattern = re.compile(rf"(?<![{word}])(?:{alternatives})" + ("" if lang == "ko" else rf"(?![{word}])"))

    out: list[str] = []
    stack: list[tuple[str, bool]] = []  # (태그, class="nolink"인지)
    cur, linked = "", set()
    pos = 0

    def link_text(chunk: str) -> str:
        if (not any(t in LINK_IN_TAGS for t, _ in stack)
                or any(t in NO_LINK_TAGS or off for t, off in stack)):
            return chunk

        def wrap(m: re.Match) -> str:
            tid = alias_to[m.group(0)]
            target = terms[tid]["to"][BASE_LANG]
            if tid in linked or anchor_page[target] == cur:
                return m.group(0)
            linked.add(tid)
            return f'<a class="term" href="#{target}">{m.group(0)}</a>'

        return pattern.sub(wrap, chunk)

    for m in TOKEN.finditer(text):
        out.append(link_text(text[pos:m.start()]))
        out.append(m.group(0))
        pos = m.end()
        if not m.group(2):
            continue
        tag = m.group(2).lower()
        if m.group(1):
            if any(t == tag for t, _ in stack):
                while stack and stack.pop()[0] != tag:
                    pass
            continue
        if (idm := ID_ATTR.search(m.group(3))) and (tag == "h3" or tag == "section"):
            if anchor_page.get(idm.group(1)) == idm.group(1):
                cur, linked = idm.group(1), set()
        if tag not in VOID_TAGS and not m.group(3).rstrip().endswith("/"):
            cls = CLASS_ATTR.search(m.group(3))
            stack.append((tag, cls is not None and "nolink" in cls.group(1).split()))
    out.append(link_text(text[pos:]))
    return "".join(out)


CIRCLED = "①②③④⑤⑥⑦⑧⑨⑩⑪⑫⑬⑭⑮⑯⑰⑱⑲⑳㉑㉒㉓㉔㉕㉖㉗㉘㉙㉚"


def lint_guide(html_text: str, page: str) -> list[str]:
    """
    가이드 쓰기 규칙(AGENTS.md "사용 가이드 쓰기")을 지켰는지. 어긴 곳의 설명 목록(없으면 빈 목록).
    쪽(h3) 안에서: 그림 번호(①…)는 첫 등장 기준으로 작은 번호부터 나오고, 그 그림 설명(figcaption)에 있어야 하며 글에서 써야 한다.
    번호를 쓰는 글은 그림 뒤에 온다. 번호로 시작하는 칸이 있는 목록은 <ol>이 아니고, 모든 칸이 번호로 시작하면 <ul class="marks">다.
    """
    bh = runpy.run_path(str(ROOT / "tools" / "build-help.py"), run_name="build_help")
    builder = bh["TreeBuilder"]()
    builder.feed(html_text)
    builder.close()

    def text(n) -> str:
        return n if isinstance(n, str) else "".join(text(c) for c in n.children)

    def nums(s: str) -> list[int]:
        return [CIRCLED.index(c) + 1 for c in s if c in CIRCLED]

    def starts_with_number(n) -> bool:
        return text(n).lstrip()[:1] in CIRCLED and text(n).strip() != ""

    sections = []

    def walk(n):
        if isinstance(n, str):
            return
        if n.tag == "section" and "doc" in n.classes():
            sections.append(n)
            return
        for c in n.children:
            walk(c)

    walk(builder.root)
    problems: list[str] = []
    for sec in sections:
        pages, cur, blocks = [], sec.attrs.get("id", "?"), []
        for c in sec.elements():
            if c.tag == "h3":
                pages.append((cur, blocks))
                cur, blocks = c.attrs.get("id", "?"), []
            elif c.tag != "h2":
                blocks.append(c)
        pages.append((cur, blocks))
        for pid, blocks in pages:
            defined_at: dict[int, int] = {}
            caption_order: list[int] = []
            used: set[int] = set()
            for i, b in enumerate(blocks):
                if b.tag == "figure":
                    cap = b.find(lambda x: x.tag == "figcaption")
                    for k in nums(text(cap) if cap else ""):
                        if k not in defined_at:
                            caption_order.append(k)
                        defined_at.setdefault(k, i)
            for before, after in zip(caption_order, caption_order[1:]):
                if after < before:
                    problems.append(f"{page}#{pid}: 그림 번호가 {CIRCLED[before - 1]} 다음 {CIRCLED[after - 1]} 순서임(작은 번호부터)")
            for i, b in enumerate(blocks):
                if b.tag == "figure":
                    continue
                for k in nums(text(b)):
                    used.add(k)
                    if k in defined_at and defined_at[k] > i:
                        problems.append(f"{page}#{pid}: {CIRCLED[k - 1]}을 쓰는 글이 그 그림보다 앞에 있음(그림을 먼저)")
                for lst in [b] if b.tag in ("ul", "ol") else []:
                    items = list(lst.elements("li"))
                    marked = [starts_with_number(li) for li in items]
                    if lst.tag == "ol" and any(marked):
                        problems.append(f"{page}#{pid}: 번호(①…)로 시작하는 칸이 있는 <ol> — 1. ② 겹 번호(<ul class=\"marks\">로)")
                    elif items and all(marked) and "marks" not in lst.classes():
                        problems.append(f"{page}#{pid}: 모든 칸이 번호로 시작하는 목록은 <ul class=\"marks\">")
            for k in sorted(used - set(defined_at)):
                problems.append(f"{page}#{pid}: 글의 {CIRCLED[k - 1]}이 이 쪽 그림 설명에 없음")
            for k in sorted(set(defined_at) - used):
                problems.append(f"{page}#{pid}: 그림 설명의 {CIRCLED[k - 1]}을 글에서 쓰지 않음")
    return list(dict.fromkeys(problems))


# style.css 주소의 ?v= 값 = 파일 내용 해시: CSS를 고치면 모든 쪽의 주소가 바뀌어 브라우저가 옛 CSS를 캐시에서 쓰지 않는다
# (템플릿에 적힌 값과 상관없이 덮어씀, 템플릿이 아닌 404.html도 같이). 줄 끝은 LF로 맞춰 잰다 — Windows 체크아웃(CRLF)과 CI(LF)가 같은 값을 내게.
STYLE_REF = re.compile(r'(style\.css\?v=)[^"\']*')
VILLAGE_ART_REF = re.compile(r'((assets/village/(?:world\.png|world\.json|tiles\.png|tilemap\.json|objects\.png|scene\.json))\?v=)auto\b')


def style_version() -> str:
    import hashlib
    return hashlib.sha256((DOCS / "style.css").read_bytes().replace(b"\r\n", b"\n")).hexdigest()[:10]


def village_art_version(match: re.Match[str]) -> str:
    import hashlib
    path = DOCS / match[2]
    data = path.read_bytes()
    if path.suffix == ".json":
        data = data.replace(b"\r\n", b"\n")
    return match[1] + hashlib.sha256(data).hexdigest()[:10]


def output_path(page: str, lang: str) -> Path:
    return DOCS / f"{page}.html" if lang == BASE_LANG else DOCS / lang / f"{page}.html"


def main() -> int:
    check = "--check" in sys.argv[1:]
    stale: list[str] = []
    version = style_version()
    guide_langs = page_strings("guide")[0] if (SRC / "guide.csv").exists() else []
    sitemap: list[tuple[str, list[str]]] = []
    for template_path in sorted(SRC.glob("*.html")):
        page = template_path.stem
        langs, strings = page_strings(page)
        unknown = [l for l in langs if l not in LANGUAGE_NAMES]
        if unknown:
            raise SystemExit(f"{page}.csv: add the language name of {', '.join(unknown)} to LANGUAGE_NAMES")
        sitemap.append((page, langs))
        template = load_template(template_path)
        used: set[str] = set()
        for lang in langs:
            text = STYLE_REF.sub(lambda m: m.group(1) + version, render(template, strings, lang, page, used, langs, guide_langs))
            text = VILLAGE_ART_REF.sub(village_art_version, text)
            if lang == BASE_LANG and (problems := lint_guide(text, page)):
                print("\n".join(problems), file=sys.stderr)
                return 1
            out = output_path(page, lang)
            if out.exists() and out.read_text(encoding="utf-8") == text:
                continue
            if check:
                stale.append(str(out.relative_to(ROOT)))
            else:
                out.parent.mkdir(parents=True, exist_ok=True)
                out.write_text(text, encoding="utf-8")
                print(f"wrote {out.relative_to(ROOT)}")
        unused = sorted(set(strings) - used)
        if unused:
            print(f"{page}.csv: unused keys: {', '.join(unused)}", file=sys.stderr)
            return 1
    # sitemap.xml: 모든 쪽·언어(서로의 hreflang 포함)와 서버 쪽(갤러리·에셋).
    entries = []
    for page, langs in sorted(sitemap, key=lambda p: ["index", "guide", "download", "village"].index(p[0])
                              if p[0] in ("index", "guide", "download", "village") else 99):
        links = "".join(f'\n    <xhtml:link rel="alternate" hreflang="{l}" href="{page_url(page, l)}"/>' for l in langs)
        entries += [f"  <url>\n    <loc>{page_url(page, l)}</loc>{links}\n  </url>" for l in langs]
    entries += [f"  <url>\n    <loc>{SITE}{p}</loc>\n  </url>" for p in ("gallery", "packages")]
    sitemap_text = ('<?xml version="1.0" encoding="UTF-8"?>\n'
                    '<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9" xmlns:xhtml="http://www.w3.org/1999/xhtml">\n'
                    + "\n".join(entries) + "\n</urlset>\n")
    sitemap_path = DOCS / "sitemap.xml"
    if not sitemap_path.exists() or sitemap_path.read_text(encoding="utf-8") != sitemap_text:
        if check:
            stale.append(str(sitemap_path.relative_to(ROOT)))
        else:
            sitemap_path.write_text(sitemap_text, encoding="utf-8")
            print(f"wrote {sitemap_path.relative_to(ROOT)}")
    not_found = DOCS / "404.html"
    if not_found.exists():
        text = not_found.read_text(encoding="utf-8")
        fixed = STYLE_REF.sub(lambda m: m.group(1) + version, text)
        if fixed != text:
            if check:
                stale.append(str(not_found.relative_to(ROOT)))
            else:
                not_found.write_text(fixed, encoding="utf-8")
                print(f"wrote {not_found.relative_to(ROOT)}")
    if check:
        if stale:
            print("out of date (run python tools/build-docs.py): " + ", ".join(stale), file=sys.stderr)
            return 1
        return 0
    runpy.run_path(str(ROOT / "tools" / "build-help.py"), run_name="__main__")
    return 0


if __name__ == "__main__":
    sys.exit(main())
