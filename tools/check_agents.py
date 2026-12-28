"""check_agents.py - checks the Project Key (AGENTS.md): it leads to every page of agents/, and each link finds its page and title.
Also that agents/status.md and the page in SimHub (plugin/Tested.cs) say the same about what is tested.

Run:  python tools/check_agents.py
"""
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent


def anchors(page):
    """The titles of a page, as GitHub writes them in a link."""
    titles = re.findall(r"(?m)^#+ (.+)$", page.read_text(encoding="utf-8"))
    return {re.sub(r"[^\w\- ]", "", title.strip().lower()).replace(" ", "-") for title in titles}


pages = {path.name: anchors(path) for path in (ROOT / "agents").glob("*.md")}
links = re.findall(r"\]\(agents/([^)#]+)(?:#([^)]+))?\)", (ROOT / "AGENTS.md").read_text(encoding="utf-8"))
wrong = [f"AGENTS.md has no link to agents/{page}" for page in sorted(set(pages) - {name for name, _ in links})]
for name, title in links:
    if name not in pages:
        wrong.append(f"AGENTS.md links to agents/{name}, which does not exist")
    elif title and title not in pages[name]:
        wrong.append(f"AGENTS.md links to a title that agents/{name} does not have: {title}")

# The table of the page, in English, against the one of status.md.
code = (ROOT / "plugin" / "Tested.cs").read_text(encoding="utf-8")
says = dict(re.findall(r'static Cell (\w+)\(\) \{ return new Cell\(Proof\.\w+, T\("([^"]+)"\)\)', code))
rows = [(name, *(says[cell] for cell in cells)) for name, *cells in
        re.findall(r'new Row\(T\("([^"]+)"\), (\w+)\(\), (\w+)\(\), (\w+)\(\)\)', code)]
status = (ROOT / "agents" / "status.md").read_text(encoding="utf-8")
table = [tuple(cell.strip() for cell in line.strip("| ").split("|"))
         for line in status.partition("## Tested features")[2].partition("\n## ")[0].splitlines() if line.startswith("|")][2:]
if not rows or rows != table:
    wrong.append(f"plugin/Tested.cs and the Tested features of agents/status.md differ: {sorted(set(rows) ^ set(table)) or 'their order'}")
print("\n".join(wrong) or f"agents: the Project Key leads to all {len(pages)} pages, and status.md agrees with the page on {len(rows)} features")
sys.exit(1 if wrong else 0)
