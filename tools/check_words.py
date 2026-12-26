"""check_words.py - compares the page's languages (lang/*.json) with the English texts in the code.

Fails on a real mistake: a file that cannot be read, a text given twice, or a translation that loses a {0},
a number or a property name.
Only tells: texts still in English, and translations whose English sentence is gone from the code.
Neither stops a release or a contribution: the page shows English for what is missing.

Run:  python tools/check_words.py          one line per language
      python tools/check_words.py fr       also lists what is missing or out of date in French
"""
import json
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
LITERAL = r'"(?:[^"\\\n]|\\.)*"'
RUN = LITERAL + r"(?:\s*\+\s*" + LITERAL + ")*"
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
            for field in re.finditer(r"\b(?:Name|Hud|Lights|ShakerNote|Expected) = (" + RUN + ")", code):
                texts[text_of(field[1])] = None
            for phases in re.finditer(r"f\.Phase = ([^;]+);", code):
                for run in re.finditer(RUN, phases[1]):
                    texts[text_of(run[0])] = None
    texts.update(dict.fromkeys(FROM_DATA))
    texts.pop("", None)
    return list(texts)


def must_stay(text):
    """What a translation has to keep: placeholders, numbers and property names."""
    kept = re.findall(r"\{\d[^}]*\}", text) + re.findall(r"SCTelemetry[\w.<>*]*\w", text)
    kept += re.findall(r"\d+", re.sub(r"\{\d[^}]*\}", "", text))
    return sorted(kept)


def pairs_once(pairs):
    seen = {}
    for key, value in pairs:
        if key in seen:
            raise ValueError("given twice: " + key[:60])
        seen[key] = value
    return seen


def main():
    texts, wrong = english(), 0
    wanted = sys.argv[1] if len(sys.argv) > 1 else None
    print(f"English: {len(texts)} texts")
    for path in sorted((ROOT / "lang").glob("*.json")):
        code = path.stem
        try:
            words = json.loads(path.read_text(encoding="utf-8"), object_pairs_hook=pairs_once)
        except ValueError as problem:
            print(f"{code}: cannot be read, {problem}")
            wrong += 1
            continue
        for source, translated in words.items():
            if not translated.strip() or must_stay(source) != must_stay(translated):
                print(f"{code}: a placeholder, a number or a property name differs in: {source[:70]}")
                wrong += 1
        missing = [t for t in texts if t not in words]
        old = [t for t in words if t not in texts]
        print(f"{code}: {len(texts) - len(missing)} translated, {len(missing)} still in English, {len(old)} out of date")
        if code == wanted:
            for t in missing:
                print("  to translate:", t)
            for t in old:
                print("  out of date: ", t)
    return 1 if wrong else 0


if __name__ == "__main__":
    sys.exit(main())
