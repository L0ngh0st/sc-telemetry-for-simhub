"""check_words.py - compares the languages (lang/*.json, lang/tutorial/*.json for the tutorial, lang/bridge/*.json for the
bridge window) with the English texts in the code and in docs/TUTORIAL.md.

Fails on a real mistake: a file that cannot be read, a text given twice, a translation that loses a {0},
a number, a link or a property name, or a tutorial that names a button of the bridge window in other words than the window.
Only tells: texts still in English, and translations whose English sentence is gone from the code.
Neither stops a release or a contribution: the page shows English for what is missing.

Run:  python tools/check_words.py          one line per language
      python tools/check_words.py fr       also lists what is missing or out of date in French
"""
import ast
import json
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
LITERAL = r'"(?:[^"\\\n]|\\.)*"'
RUN = LITERAL + r"(?:\s*\+\s*" + LITERAL + ")*"
# Values of a property that are plain words.
NAMES = set("front back left right seated foot eva origin rsi aegis anvil drake crusader misc default listening".split())
# Texts the code builds from data: yes or no is written in it, the state of the quantum drive comes from the game.
FROM_DATA = ("off", "idle", "aligning", "traveling", "cooldown")


def text_of(run):
    return "".join(json.loads(part.replace("\\'", "'")) for part in re.findall(LITERAL, run))


def english():
    """Every text the page can show, in the order of the code."""
    texts = {}
    for path in sorted((ROOT / "plugin").glob("*.cs")):
        code = path.read_text(encoding="utf-8")
        # T("...") and the receiver's Report("..."); a choice gives two: T(a ? "..." : "...").
        for call in re.finditer(r"\b(?:T|Report)\((" + RUN + ")", code):
            texts[text_of(call[1])] = None
        if path.name == "Demo.cs":
            # The stage cards are records: the page translates their fields.
            for field in re.finditer(r"\b(?:Name|Hud|Lights|Strip|Matrix|ShakerNote|Expected) = (" + RUN + ")", code):
                texts[text_of(field[1])] = None
            for phases in re.finditer(r"f\.Phase = ([^;]+);", code):
                for run in re.finditer(RUN, phases[1]):
                    texts[text_of(run[0])] = None
    texts.update(dict.fromkeys(FROM_DATA))
    texts.pop("", None)
    return list(texts)


def bridge_window():
    """Every text given to T() in bridge/*.py. Anything but a whole sentence there cannot be looked up: that is a mistake."""
    texts = {}
    for path in sorted((ROOT / "bridge").glob("bridge_*.py")):
        for node in ast.walk(ast.parse(path.read_text(encoding="utf-8"))):
            if isinstance(node, ast.Call) and isinstance(node.func, ast.Name) and node.func.id == "T":
                texts[ast.literal_eval(node.args[0])] = None
    return list(texts)


def tutorial():
    """The texts of docs/TUTORIAL.md, cut the way plugin/TutorialPage.cs cuts them."""
    item, picture = re.compile(r"^(\s*)(\d+\.|-) (.*)$"), re.compile(r"^!\[(.*)\]\((.*)\)$")
    lines = (ROOT / "docs" / "TUTORIAL.md").read_text(encoding="utf-8").split("\n")
    lines = [line if item.match(line) else line.strip() for line in lines]
    texts, i, group = {}, 0, None
    while i < len(lines):
        line = lines[i]
        i += 1
        if line.startswith("## "):
            # A group for GitHub only says so on its first line.
            hidden = next(text for text in lines[i:] if text) == "<!-- Not shown in SimHub -->"
            group = None if hidden else line[3:]
            if group:
                texts[group] = None
        elif group is None or not line or line == "</details>" or line.startswith("<a id"):
            continue
        elif line.startswith("### "):
            texts[line[4:]] = None
        elif line.startswith("<details><summary>"):
            texts[line[len("<details><summary>"):-len("</summary>")]] = None
        elif picture.match(line):
            texts[picture.match(line)[1]] = None
        elif line.startswith("|"):
            cells = [cell.strip() for cell in line.strip("| ").split("|")]
            if any(cell.strip("-") for cell in cells):
                texts.update(dict.fromkeys(cells))
        else:
            text = item.match(line)[3] if item.match(line) else line
            while i < len(lines) and lines[i] and lines[i][0] != "|" and not item.match(lines[i]) and not picture.match(lines[i]):
                text += " " + lines[i].strip()
                i += 1
            texts[text] = None
    # A cell with only a number, a code or a link to a name is the same in every language.
    return [text for text in texts if re.search(r"[A-Za-z]", re.sub(r"`[^`]*`", "", text))]


def must_stay(text):
    """What a translation has to keep: placeholders, numbers, links, and code such as file and property names."""
    kept = re.findall(r"\{\d[^}]*\}", text) + re.findall(r"SCTelemetry[\w.<>*]*\w", text)
    kept += re.findall(r"\d+", re.sub(r"\{\d[^}]*\}", "", text))
    # A word or a message quoted from the page is in the page's language, so it may change.
    kept += re.findall(r"\]\(([^)]*)\)", text)
    kept += [code for code in re.findall(r"`([^`]+)`", text) if not re.fullmatch(r"[^\W\d_]+|.* .*", code) or code in NAMES]
    return sorted(kept)


def pairs_once(pairs):
    seen = {}
    for key, value in pairs:
        if key in seen:
            raise ValueError("given twice: " + key[:60])
        seen[key] = value
    return seen


def main():
    texts = page = english()
    wrong = 0
    wanted = sys.argv[1] if len(sys.argv) > 1 else None
    guide = [t for t in tutorial() if t not in texts]
    window = bridge_window()
    print(f"English: {len(texts)} texts on the page, {len(guide)} in the tutorial, {len(window)} in the bridge window")
    version = re.search(r"<Version>(.*?)<", (ROOT / "plugin" / "SCTelemetry.csproj").read_text(encoding="utf-8"))[1]
    major = ".".join(version.split(".")[:2]) + ".0"  # 0.5.1 only fixes: it keeps the news of 0.5.0
    if f'For = "{major}"' not in (ROOT / "plugin" / "News.cs").read_text(encoding="utf-8"):
        print(f"plugin/News.cs is not about version {major}: write what is new in it")
        wrong += 1
    for path in sorted((ROOT / "lang").glob("**/*.json")):
        code = path.stem
        texts = {"tutorial": guide, "bridge": window}.get(path.parent.name, page)
        try:
            words = json.loads(path.read_text(encoding="utf-8"), object_pairs_hook=pairs_once)
        except ValueError as problem:
            print(f"{path.relative_to(ROOT)}: cannot be read, {problem}")
            wrong += 1
            continue
        for source, translated in words.items():
            if not translated.strip() or must_stay(source) != must_stay(translated):
                print(f"{path.relative_to(ROOT)}: a placeholder, a number, a link or a name differs in: {source[:70]}")
                wrong += 1
        if path.parent.name == "tutorial" and (ROOT / "lang" / "bridge" / path.name).exists():
            buttons = json.loads((ROOT / "lang" / "bridge" / path.name).read_text(encoding="utf-8"))
            for source, translated in words.items():
                for name in re.findall(r"\*\*(.+?)\*\*", source):
                    if name in buttons and name not in page and f"**{buttons[name]}**" not in translated:
                        print(f"{path.relative_to(ROOT)}: the bridge window calls {name} \"{buttons[name]}\", not so in: {source[:60]}")
                        wrong += 1
        missing = [t for t in texts if t not in words]
        old = [t for t in words if t not in texts]
        print(f"{path.relative_to(ROOT)}: {len(texts) - len(missing)} translated, {len(missing)} still in English, {len(old)} out of date")
        if code == wanted:
            for t in missing:
                print("  to translate:", t)
            for t in old:
                print("  out of date: ", t)
    return 1 if wrong else 0


if __name__ == "__main__":
    sys.exit(main())
