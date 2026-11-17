#!/usr/bin/env python3
"""T51 stock props: writes Assets/_Game/Art/Shared/Props/CREDITS.md from the SOURCE.txt and LICENSE.txt of each download.

Usage: python3 -I tools/props_stock_credits.py <downloads dir> <props_stock.json> <out CREDITS.md>
One line for each imported model: CC-BY 4.0 (a credit is required) first, then CC0 (no credit required, given as a
courtesy). A pick with "skip" in the list is left out.
"""
import json
import os
import re
import sys

downloads, listing, out = sys.argv[1:4]
props = [p for p in json.load(open(listing))["props"] if not p.get("skip") and not p.get("own")]  # own: our model, no credit
things = {}
for p in props:
    things.setdefault(p["code"], []).append(p["thing"])

cc_by, cc0 = [], []
for code, names in things.items():
    folder = os.path.join(downloads, code)
    src = open(os.path.join(folder, "SOURCE.txt")).read()
    lic = open(os.path.join(folder, "LICENSE.txt")).read()
    model = re.search(r"^Model: (.+)$", src, re.M).group(1).strip()
    url = re.search(r"^URL: (\S+)", src, re.M).group(1).strip()
    files = ", ".join(f"`SM_Shared_{n}`" for n in names)
    if "CC BY 4.0" in lic or "Attribution 4.0" in lic:
        m = re.search(r"^Author: (.+?)(?: (https?://\S+))?$", src, re.M)
        author, page = m.group(1).strip(), (m.group(2) or "").strip()
        who = f"[{author}]({page})" if page else author
        cc_by.append(f"| {files} | \"{model}\" | {who} | [{url}]({url}) | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | scale, pivot, turn, joined meshes, fewer triangles where marked, textures resized and repacked for Unity |")
    elif "CC0" in lic:
        m = re.search(r"^Author\(s\): (.+)$", lic, re.M)
        author = m.group(1).strip() if m else "Poly Haven"
        cc0.append(f"| {files} | \"{model}\" | {author} | [{url}]({url}) | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) |")
    else:
        raise SystemExit(f"{code}: not CC-BY 4.0 or CC0, it cannot go in the public repo")

text = f"""# Credits: the stock props

The models in this folder come from free 3D sites (test T51, 2026-11-17). Each one is CC BY 4.0 or CC0, so it can be in
this public GPL repository. A CC BY 4.0 model needs the credit below in the game and in its credits screen. The changes
to each model are listed. Made by `tools/props_stock.sh` (`tools/props_stock_credits.py`).

Some Sketchfab models carry the NoAI mark: do not put them, or pictures of them, into a dataset or a generative AI tool.

## CC BY 4.0 (credit required)

| Files | Title | Author | Source | Licence | Changes |
|---|---|---|---|---|---|
""" + "\n".join(cc_by) + """

## CC0 (no credit required, given as a courtesy)

| Files | Title | Author | Source | Licence |
|---|---|---|---|---|
""" + "\n".join(cc0) + "\n"
open(out, "w").write(text)
print(f"[props_stock_credits] {out}: {len(cc_by)} CC BY 4.0, {len(cc0)} CC0")
