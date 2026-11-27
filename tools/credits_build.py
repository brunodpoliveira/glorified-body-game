"""The credits pages of the game (Bruno, 2026-11-17: the models and their artists on one page, Lusso's references on
another, the AI tools and the other tools for the Steam AI disclosure).

Writes Assets/_Game/Resources/Credits/<n>_<page>.txt, one text file a page, read by CreditsUI. The markup, one item a
line: "# TITLE" a section heading, "## title" a small heading, "* name" a name (the names font), "- line" a list line
(the label font), an empty line a gap, any other line prose (the body font).

  tools/credits/staff.txt, references.txt, ai.txt, tools.txt   the pages written by hand
  Assets/_Game/Art/Shared/Props/CREDITS.md, Art/Shared/Weapons/CREDITS.md, Characters/CREDITS.md   the models page, from their tables

Usage: python3 -I tools/credits_build.py
"""
import os
import re

TOP = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(TOP, "tools", "credits")
OUT = os.path.join(TOP, "Assets", "_Game", "Resources", "Credits")
SOURCES = os.path.expanduser("~/MEGA/glorified/reference/sources.txt")


def link_text(cell):
    m = re.match(r"\[([^\]]+)\]\(([^)]+)\)", cell.strip())
    return (m.group(1), m.group(2)) if m else (cell.strip(), "")


def models():
    rows = []
    for kind, path in (("PROPS", "Art/Shared/Props/CREDITS.md"), ("WEAPONS", "Art/Shared/Weapons/CREDITS.md"),
                       ("CHARACTER PARTS", "Characters/CREDITS.md")):
        full = os.path.join(TOP, "Assets", "_Game", path)
        if not os.path.isfile(full):
            continue
        for line in open(full, encoding="utf-8"):
            cells = [c.strip() for c in line.strip().strip("|").split("|")]
            if len(cells) < 5 or cells[0] in ("Files", "---") or set(cells[0]) <= set("-"):
                continue
            title = cells[1].strip('"').strip("“”")
            author, _ = link_text(cells[2])
            _, src = link_text(cells[3])
            licence, _ = link_text(cells[4])
            site = "Sketchfab" if "sketchfab" in src else "Poly Haven" if "polyhaven" in src else src.split("/")[2] if "//" in src else ""
            rows.append((kind, author, title, site, licence))
    lines = ["# MODELS AND ARTISTS",
             "These models are free to share under their licences. We changed their size, pivot and textures for the game.", ""]
    for kind in ("PROPS", "WEAPONS", "CHARACTER PARTS"):
        part = sorted({r for r in rows if r[0] == kind}, key=lambda r: (r[1].lower(), r[2].lower()))
        if not part:
            continue
        lines.append("## " + kind)
        for _, author, title, site, licence in part:
            lines.append(f"- “{title}” by {author}, {site}, {licence}")
        lines.append("")
    return lines


def page(name, version):
    text = open(os.path.join(SRC, name), encoding="utf-8").read()
    posts = 0
    if os.path.isfile(SOURCES):
        posts = len({l.split("/photo/")[0] for l in open(SOURCES) if "x.com/luusssso/status/" in l})
    return text.replace("{lusso_posts}", str(posts)).replace("{version}", version).rstrip("\n").split("\n")


def main():
    version = "0.1"
    ps = os.path.join(TOP, "ProjectSettings", "ProjectSettings.asset")
    if os.path.isfile(ps):
        m = re.search(r"bundleVersion: (\S+)", open(ps).read())
        if m:
            version = m.group(1)
    os.makedirs(OUT, exist_ok=True)
    pages = [("1_staff", page("staff.txt", version)), ("2_models", models()),
             ("3_references", page("references.txt", version)), ("4_ai", page("ai.txt", version)),
             ("5_tools", page("tools.txt", version))]
    for name, lines in pages:
        with open(os.path.join(OUT, name + ".txt"), "w", encoding="utf-8") as f:
            f.write("\n".join(lines) + "\n")
        print(f"[credits] {name}: {len(lines)} lines")


main()
