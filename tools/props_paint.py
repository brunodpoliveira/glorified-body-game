"""The paint step of the T51 stock props (Bruno, 2026-11-17: "add the revolver patch to the armored van and paint the
coupe black and add the "HUMAN" license plate to it").

Runs after the Blender step (tools/props_stock_blender.py) and before tools/props_stock_maps.py. It reads the "paint"
rules of tools/props_stock.json and changes <work>/<thing>/maps.json and its pictures:

  {"stem": ..., "base_value": [r, g, b, a]}       the base colour becomes this value (the coupe's body, black).
  {"stem": ..., "plate": "HUMAN", "uv": [u0, v0, u1, v1], "flip_v": true}
      the number-plate atlas: the plate base area (in UV, Blender's v up) gets a plate with these words, and the rest
      of the atlas becomes clear, so the letter and label quads of the model vanish.
  {"stem": ..., "decal": "revolver_patch.png", "height_m": 0.7,
   "places": [{"uv": [u, v], "right": [du, dv], "up": [du, dv]}]}
      the picture (tools/props_paint/<decal>) painted onto the base colour at each place. "right" and "up" are the
      UV steps of one metre to the viewer's right and up on that face (measured in Blender: each van side is a
      mirror in the texture).

  {"stem": ..., "base_value": [r, g, b, a], "alpha_value": 0.3}    a see-through glass (a transparent material).
  {"stem": ..., "recolour": [{"hue": [h0, h1], "sat_min": s, "light_max": l, "to": [r, g, b], "flat": false}, ...]}
      colour groups of the base picture take new colours and keep their shading (the GALLOP pump); "flat": true gives
      one even colour (the white linen of the G18 table, over its checks).
  {"stem": ..., "fill_clear": {"below": 0.5, "color": [r, g, b], "alpha": 0.8}}
      the near-clear areas of the base picture get a colour and an alpha (a glass that is almost invisible).
  {"stem": ..., "unity_shader": "GlorifiedBody/RackLed", "extra": {"_MaskMap": "<path>"}, "keep_uv2": true}
      the Unity material takes this shader and these textures (copied as T_Shared_<stem>_Mask.png); keep_uv2 keeps the
      model's second UV set (no lightmap UV), which the shader reads (the T54 server rack).
  {"stem": ..., "emission_image": "<file in tools/props_paint>"}
      the emission picture becomes this file, any size (round 290: the screens of the control console P108b, a plain
      early-2000s screen in place of the sci-fi one). It can go with base_value in one rule.
  {"stem": ..., "alpha_image": "<path>"}
      a picture the source file does not name becomes the alpha (grey levels) of the material (the Poly Haven fern).
  {"stem": ..., "base_image": "<path>", "maps": {"normal": "<path>", "metallic": "<path>", ...}}
      the base picture becomes this file, a repaint of the source map with the same UV layout (the brand pass of
      round 270: our own brands, or the real brand painted out). A relative path is in tools/props_paint/. If the
      material takes its alpha from the base picture, the alpha follows the new file. "maps" swaps the picture of
      other slots the same way (an embossed logo in the normal map); each slot keeps its channel.

It always starts from the source picture (maps.json keeps it as "source_image"), so a second run gives the same file.
Usage: python3 -I tools/props_paint.py <work>
"""
import json
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont

WORK = sys.argv[1]
TOOLS = os.path.dirname(os.path.abspath(__file__))
FONT = os.path.join(TOOLS, "..", "Assets", "_Game", "Resources", "UI", "Fonts", "RobotoCondensed-wght700.ttf")


def source(folder, slot):
    """The source picture of a slot, as Blender exported it (never a painted copy), or the repaint of a base_image
    rule earlier in the list (its "chain"), so a later rule (a recolour, a fill) paints on top of the repaint."""
    slot.setdefault("source_image", slot["image"])
    return Image.open(os.path.join(folder, slot.get("chain") or slot["source_image"])).convert("RGBA")


def plate(folder, m, rule):
    base = m["base"]
    im = source(folder, base)
    W, H = im.size
    a = np.array(im)
    a[..., 3] = 0  # the letter and label quads vanish
    u0, v0, u1, v1 = rule["uv"]
    x0, x1 = int(round(u0 * W)), int(round(u1 * W))
    y0, y1 = int(round((1 - v1) * H)), int(round((1 - v0) * H))
    w, h = x1 - x0, y1 - y0
    p = Image.new("RGBA", (w, h), (232, 232, 226, 255))
    d = ImageDraw.Draw(p)
    d.rectangle([2, 2, w - 3, h - 3], outline=(24, 28, 36, 255), width=max(2, h // 28))
    words = rule["plate"]
    size = int(h * 0.78)
    font = ImageFont.truetype(FONT, size)
    while font.getbbox(words)[2] - font.getbbox(words)[0] > w * 0.86 and size > 8:
        size -= 2
        font = ImageFont.truetype(FONT, size)
    bx = font.getbbox(words)
    d.text(((w - (bx[2] - bx[0])) / 2 - bx[0], (h - (bx[3] - bx[1])) / 2 - bx[1]), words, font=font, fill=(24, 28, 36, 255))
    if rule.get("flip_v"):
        p = p.transpose(Image.FLIP_TOP_BOTTOM)
    a[y0:y1, x0:x1] = np.array(p)
    out = f"painted_{m['stem']}.png"
    Image.fromarray(a, "RGBA").save(os.path.join(folder, out))
    base["image"] = out
    alpha = m.get("alpha") or {}
    if alpha.get("image"):
        alpha.setdefault("source_image", alpha["image"])
        alpha["image"] = out


def recolour(folder, m, groups):
    """Repaints colour groups of the base picture and keeps their light and shade: each group picks its pixels by hue
    (degrees, a range that can wrap), saturation and lightness, and maps them to a new colour scaled by each pixel's
    lightness against the group's mean (the red 1950s pump P73a to the GALLOP cream and green of round 212)."""
    import colorsys
    base = m["base"]
    im = source(folder, base)
    a = np.asarray(im).astype(np.float32) / 255.0
    rgb = a[..., :3]
    mx, mn = rgb.max(-1), rgb.min(-1)
    light = (mx + mn) / 2
    sat = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1e-6), 0)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    d = np.maximum(mx - mn, 1e-6)
    hue = np.where(mx == r, (g - b) / d % 6, np.where(mx == g, (b - r) / d + 2, (r - g) / d + 4)) * 60
    taken = np.zeros(light.shape, bool)
    for grp in groups:
        sel = ~taken
        if "hue" in grp:
            h0, h1 = grp["hue"]
            sel &= ((hue >= h0) & (hue <= h1)) if h0 <= h1 else ((hue >= h0) | (hue <= h1))
        sel &= (sat >= grp.get("sat_min", 0)) & (sat <= grp.get("sat_max", 1))
        sel &= (light >= grp.get("light_min", 0)) & (light <= grp.get("light_max", 1))
        if not sel.any():
            continue
        ref = float(light[sel].mean())
        k = np.clip(light / max(ref, 1e-3), 0.25, 1.6)[..., None]
        if grp.get("flat"):  # one even colour: a pattern (the checks of a cloth) must not show through
            k = np.ones_like(k)
        to = np.array(grp["to"][:3], np.float32) / 255.0
        rgb[sel] = np.clip(to * k, 0, 1)[sel]
        taken |= sel
    a[..., :3] = rgb
    out = f"painted_{m['stem']}.png"
    Image.fromarray(np.clip(a * 255 + 0.5, 0, 255).astype(np.uint8), "RGBA").save(os.path.join(folder, out))
    base["image"] = out
    alpha = m.get("alpha") or {}
    if alpha.get("image"):
        alpha.setdefault("source_image", alpha["image"])
        alpha["image"] = out


def fill_clear(folder, m, f):
    """The near-clear areas of a base picture (alpha under f["below"]) get a colour and an alpha (f["color"],
    f["alpha"]): the bottle glass of P71a, almost invisible in its source, becomes dark green glass."""
    base = m["base"]
    im = source(folder, base)
    a = np.asarray(im).astype(np.float32)
    clear = a[..., 3] < f["below"] * 255
    a[clear, :3] = np.array(f["color"][:3], np.float32) * 255
    a[clear, 3] = f["alpha"] * 255
    out = f"painted_{m['stem']}.png"
    Image.fromarray(np.clip(a + 0.5, 0, 255).astype(np.uint8), "RGBA").save(os.path.join(folder, out))
    base["image"] = out
    alpha = m.get("alpha") or {}
    if alpha.get("image"):
        alpha.setdefault("source_image", alpha["image"])
        alpha["image"] = out


def decal(folder, m, rule):
    base = m["base"]
    im = source(folder, base)
    W, H = im.size
    a = np.asarray(im).astype(np.float32)
    pic = np.asarray(Image.open(os.path.join(TOOLS, "props_paint", rule["decal"])).convert("RGBA")).astype(np.float32)
    ph, pw = pic.shape[:2]
    hm = rule["height_m"]
    wm = hm * pw / ph
    for place in rule["places"]:
        cu, cv = place["uv"]
        R, U = np.array(place["right"]), np.array(place["up"])
        M = np.array([R, U]).T  # metres (right, up) -> UV
        Minv = np.linalg.inv(M)
        corners = [np.array([cu, cv]) + M @ np.array([sx * wm / 2, sy * hm / 2]) for sx in (-1, 1) for sy in (-1, 1)]
        us, vs = [c[0] for c in corners], [c[1] for c in corners]
        x0, x1 = int(np.floor(min(us) * W)), int(np.ceil(max(us) * W))
        y0, y1 = int(np.floor((1 - max(vs)) * H)), int(np.ceil((1 - min(vs)) * H))
        ys, xs = np.mgrid[y0:y1, x0:x1]
        uv = np.stack([(xs + 0.5) / W - cu, 1 - (ys + 0.5) / H - cv], -1)
        rm = uv @ Minv.T  # (right, up) in metres
        px = (rm[..., 0] / wm + 0.5) * pw
        py = (0.5 - rm[..., 1] / hm) * ph
        ok = (px >= 0) & (px < pw - 1) & (py >= 0) & (py < ph - 1)
        sx, sy = np.clip(px.astype(int), 0, pw - 1), np.clip(py.astype(int), 0, ph - 1)
        src = pic[sy, sx]
        k = (src[..., 3:4] / 255.0) * ok[..., None]
        a[y0:y1, x0:x1, :3] = a[y0:y1, x0:x1, :3] * (1 - k) + src[..., :3] * k
    out = f"painted_{m['stem']}.png"
    Image.fromarray(np.clip(a + 0.5, 0, 255).astype(np.uint8), "RGBA").convert("RGB").save(os.path.join(folder, out))
    base["image"] = out


def base_image(folder, m, path):
    """Swaps the base picture of a material for a repainted file of the same size and UV layout."""
    base = m["base"]
    src = os.path.join(TOOLS, "props_paint", os.path.expanduser(path))
    old = source(folder, base)
    new = Image.open(src)
    if new.size != old.size:
        raise SystemExit(f"[props_paint] {src}: {new.size}, the source map is {old.size} (the UV layout must match)")
    out = f"painted_{m['stem']}.png"
    chain = f"chain_{m['stem']}.png"
    new.save(os.path.join(folder, out))
    new.save(os.path.join(folder, chain))
    base["chain"] = chain
    alpha = m.get("alpha") or {}
    if alpha.get("image") and alpha.get("image") in (base["source_image"], base["image"]):
        alpha.setdefault("source_image", alpha["image"])
        alpha["image"] = out
    base["image"] = out


def slot_image(folder, m, slot, path):
    """Swaps the picture of another slot (normal, metallic, roughness, occlusion, emission) for a repainted file."""
    v = m[slot]
    v.setdefault("source_image", v["image"])
    src = os.path.join(TOOLS, "props_paint", os.path.expanduser(path))
    old = Image.open(os.path.join(folder, v["source_image"]))
    new = Image.open(src)
    if new.size != old.size:
        raise SystemExit(f"[props_paint] {src}: {new.size}, the source map is {old.size} (the UV layout must match)")
    out = "painted_" + os.path.splitext(os.path.basename(path))[0] + "_" + os.path.basename(os.path.dirname(path)) + ".png"
    new.save(os.path.join(folder, out))
    v["image"] = out


def main():
    with open(os.path.join(TOOLS, "props_stock.json")) as f:
        rules = {p["thing"]: p["paint"] for p in json.load(f)["props"] if p.get("paint")}
    for thing, paint in rules.items():
        folder = os.path.join(WORK, thing)
        path = os.path.join(folder, "maps.json")
        if not os.path.isfile(path):
            print(f"[props_paint] {thing}: no maps.json (run the Blender step first)")
            continue
        with open(path) as f:
            rec = json.load(f)
        expanded = []
        for rule in paint:  # "*": the rule for every material with a base picture
            if rule["stem"] == "*":
                expanded += [dict(rule, stem=x["stem"]) for x in rec["materials"] if (x.get("base") or {}).get("image")]
            else:
                expanded.append(rule)
        for rule in expanded:
            m = next((x for x in rec["materials"] if x["stem"] == rule["stem"]), None)
            if m is None:
                print(f"[props_paint] {thing}: no material {rule['stem']}")
                continue
            if "base_value" in rule:
                m["base"] = {"value": rule["base_value"]}
                if "alpha_value" in rule:  # a see-through glass: the maps step makes it transparent
                    m["alpha"] = {"value": rule["alpha_value"]}
                    m["transmission"] = 0.0
            elif "recolour" in rule:
                recolour(folder, m, rule["recolour"])
            elif "fill_clear" in rule:
                fill_clear(folder, m, rule["fill_clear"])
            elif "unity_shader" in rule:
                m["unity_shader"] = rule["unity_shader"]
                m["extra"] = {k: os.path.expanduser(v) for k, v in rule.get("extra", {}).items()}
                if rule.get("keep_uv2"):
                    rec["keep_uv2"] = True
            elif "plate" in rule:
                plate(folder, m, rule)
            elif "decal" in rule:
                decal(folder, m, rule)
            elif "base_image" in rule:
                base_image(folder, m, rule["base_image"])
                for slot, slot_path in rule.get("maps", {}).items():
                    slot_image(folder, m, slot, slot_path)
            elif "alpha_image" in rule:
                src = os.path.expanduser(rule["alpha_image"])
                out = "painted_alpha_" + os.path.basename(src)
                Image.open(src).convert("L").save(os.path.join(folder, out))
                m["alpha"] = {"image": out, "channel": "Red", "factor": [1.0], "ops": []}
            if "emission_image" in rule:  # round 290: a new screen picture (the emission slot keeps its strength)
                src = os.path.join(TOOLS, "props_paint", rule["emission_image"])
                out = "painted_" + os.path.basename(rule["emission_image"])
                Image.open(src).convert("RGB").save(os.path.join(folder, out))
                e = m.get("emission") or {}
                e.setdefault("source_image", e.get("image"))
                m["emission"] = dict(e, image=out, channel="RGB", factor=[1.0, 1.0, 1.0, 1.0], ops=[])
            b = m.get("base") or {}
            if str(b.get("image", "")).startswith("painted_"):  # the next rule paints on top of this one
                b["chain"] = b["image"]
            print(f"[props_paint] {thing}: {rule['stem']} " + ", ".join(k for k in rule if k != "stem"))
        with open(path, "w") as f:
            json.dump(rec, f, indent=1)


main()
