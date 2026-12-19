#!/usr/bin/env python3
"""The NavMesh plans of the act 1 expansion (round 778), from the proof of Act1Wing.NavProof.

    tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Wing.NavProof
    python3 -I tools/act1_wing_nav_plan.py runs/stills/wing/nav_proof.json <out folder>

One picture for each part of the level: the triangles of the saved NavMesh (green), the room rectangles, the doorways,
the spawn markers, the things that carve a hole, the small movers (no hole), the arrival points of the lifts and the stair.
North is up, x runs to the right. A red cross is a free floor point with no mesh; a magenta cross is a mesh point that no
path from the room's doorway reaches.
"""
import json
import sys
from pathlib import Path

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.collections import PolyCollection
from matplotlib.patches import Rectangle

PANELS = [
    ("nav_wing", "The patient wing and the main entrance (floor 1)", ["P0", "P1", "P2", "P3", "P4", "P5", "W16", "G24", "G13b", "G25"]),
    ("nav_tops", "The tops of the towers", ["E1", "E5", "G12", "E2", "E3", "E4"]),
    ("nav_records", "The records floor (tower 2)", ["T2b"]),
    ("nav_storage", "The storage hall (floor 2)", ["W17"]),
    ("nav_tunnel", "The dust tunnel (floor 1)", ["U0"]),
]


def main():
    data = json.loads(Path(sys.argv[1]).read_text())
    out = Path(sys.argv[2])
    out.mkdir(parents=True, exist_ok=True)
    v = data["vertices"]
    verts = [(v[i], v[i + 1], v[i + 2]) for i in range(0, len(v), 3)]
    t = data["triangles"]
    tris = [(verts[t[i]], verts[t[i + 1]], verts[t[i + 2]]) for i in range(0, len(t), 3)]
    rooms = {r["id"]: r for r in data["rooms"]}
    for stem, title, ids in PANELS:
        here = [rooms[i] for i in ids if i in rooms]
        if not here:
            continue
        y = sum(r["y"] for r in here) / len(here)
        x0, x1 = min(r["x0"] for r in here) - 2, max(r["x1"] for r in here) + 2
        z0, z1 = min(r["z0"] for r in here) - 2, max(r["z1"] for r in here) + 2

        def inside(p, margin=0.0):
            return x0 - margin <= p[0] <= x1 + margin and z0 - margin <= p[2] <= z1 + margin and abs(p[1] - y) < 1.2

        polys = [[(a[0], a[2]), (b[0], b[2]), (c[0], c[2])] for a, b, c in tris
                 if inside(((a[0] + b[0] + c[0]) / 3, (a[1] + b[1] + c[1]) / 3, (a[2] + b[2] + c[2]) / 3))]
        w, h = x1 - x0, z1 - z0
        scale = 16.0 / max(w, h)
        fig, ax = plt.subplots(figsize=(max(9.0, w * scale), max(4.5, h * scale + 0.8)), dpi=110)
        ax.add_collection(PolyCollection(polys, facecolors="#9fd8a4", edgecolors="#4e9a57", linewidths=0.25))
        for r in rooms.values():
            if abs(r["y"] - y) > 1.2 or r["x1"] < x0 or r["x0"] > x1 or r["z1"] < z0 or r["z0"] > z1:
                continue
            mine = r["id"] in ids
            ax.add_patch(Rectangle((r["x0"], r["z0"]), r["x1"] - r["x0"], r["z1"] - r["z0"], fill=False,
                                   edgecolor="black" if mine else "#888888", linewidth=1.4 if mine else 0.7))
            ax.text(r["x0"] + 0.25, r["z1"] - 0.25, r["id"], fontsize=11, weight="bold", va="top",
                    color="black" if mine else "#666666")
        seen = set()

        def label(kind):
            if kind in seen:
                return None
            seen.add(kind)
            return kind

        names = {"spawn": "a spawn marker", "door": "a doorway on the mesh", "door_fault": "a doorway with no way through",
                 "door_shut": "a door shut at the start (its leaf carves)",
                 "ride": "a lift or stair point", "carves": "a breakable prop (a hole until it breaks)",
                 "mover_carves": "a big mover (a hole where it stands)", "mover_small": "a small mover (no hole)",
                 "hole": "free floor with no mesh", "island": "mesh that no path reaches"}
        for m in data["marks"]:
            p = (m["x"], m["y"], m["z"])
            if not inside(p, 0.5) and not (m["kind"] in ("spawn", "ride") and x0 <= p[0] <= x1 and z0 <= p[2] <= z1 and abs(p[1] - y) < 2.0):
                continue
            k = m["kind"]
            if k in ("carves", "mover_carves", "mover_small"):
                colour = {"carves": "#e08a1e", "mover_carves": "#1f5fbf", "mover_small": "#7a7a7a"}[k]
                ax.add_patch(Rectangle((m["x"] - m["sx"] / 2, m["z"] - m["sz"] / 2), m["sx"], m["sz"], fill=(k != "mover_small"),
                                       facecolor=colour, edgecolor=colour, alpha=0.75, linewidth=0.8, label=label(names[k])))
            elif k == "spawn":
                ax.plot(m["x"], m["z"], "o", color="#c0181f", markersize=6, label=label(names[k]))
            elif k == "door":
                ax.plot(m["x"], m["z"], "s", color="#0b7285", markersize=5, label=label(names[k]))
            elif k == "door_shut":
                ax.plot(m["x"], m["z"], "D", color="#e08a1e", markersize=6, label=label(names[k]))
            elif k == "door_fault":
                ax.plot(m["x"], m["z"], "X", color="#c0181f", markersize=10, label=label(names[k]))
            elif k == "ride":
                ax.plot(m["x"], m["z"], "*", color="#7b2cbf", markersize=12, label=label(names[k]))
            elif k == "hole":
                ax.plot(m["x"], m["z"], "x", color="#ff0000", markersize=5, label=label(names[k]))
            elif k == "island":
                ax.plot(m["x"], m["z"], "x", color="#d100d1", markersize=5, label=label(names[k]))
        ax.set_xlim(x0, x1)
        ax.set_ylim(z0, z1)
        ax.set_aspect("equal")
        ax.set_title(f"{title}: the saved NavMesh (green). North is up, 1 m grid.", fontsize=11)
        ax.set_xticks(range(int(x0), int(x1) + 1, 2))
        ax.set_yticks(range(int(z0), int(z1) + 1, 2))
        ax.tick_params(labelsize=7)
        ax.grid(True, linewidth=0.2, color="#bbbbbb")
        ax.legend(loc="upper center", bbox_to_anchor=(0.5, -0.05), ncol=2, fontsize=8, frameon=False)
        fig.tight_layout()
        fig.savefig(out / f"{stem}.png")
        plt.close(fig)
        print(f"{stem}.png: {len(polys)} triangles")


if __name__ == "__main__":
    main()
