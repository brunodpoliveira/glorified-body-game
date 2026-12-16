#!/usr/bin/env python3
"""Devlog assembly: timing.json (from narrate.js) + the visuals -> one MP4, a contact sheet, REVIEW.md.

Each section lasts as long as its narration plus a short pad. Its visuals share that time evenly. A still gets a
slow push-in, a clip is cut (or held on its last frame), a card is drawn here. kind: long = 1920x1080,
short = 1080x1920 with the title on top and the section text as a caption.
Run: python3 -I assemble.py --timing <dir>/timing.json [--renders ~/MEGA/glorified/renders] [--label v1]
Out: <dir>/final.mp4, <dir>/contact_sheet.png, <dir>/REVIEW.md, <dir>/seg/ (the pieces)
"""
import argparse
import json
import os
import re
import shutil
import subprocess
import sys
import textwrap

from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageFont

FPS = 30
PAD_S = 0.6          # silence after each section
CARD_ONLY_S = 3.0    # a section with no narration
MIN_VISUAL_S = 1.5
BG = (12, 12, 14)
FONT_BOLD = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"
FONT_GAME = os.path.join(os.path.dirname(os.path.abspath(__file__)),
                         "../../Assets/_Game/Resources/UI/Fonts/ArchivoNarrow-wght450.ttf")
RED = (200, 32, 38)
STAR = ["SITUATION", "TASK", "ACTION", "RESULT"]


def run(*cmd):
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode != 0:
        sys.stderr.write(" ".join(cmd) + "\n" + r.stderr[-2000:] + "\n")
        raise SystemExit(f"command failed: {cmd[0]}")
    return r.stdout


def probe_seconds(path):
    out = run("ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", path).strip()
    try:
        return float(out)
    except ValueError:
        return 0.0


def seq_input(folder):
    """A frame sequence folder -> (pattern, frames)."""
    files = sorted(f for f in os.listdir(folder) if f.endswith(".png") and os.path.splitext(f)[0].isdigit())
    if not files:
        raise SystemExit(f"no frames in {folder}")
    width = len(os.path.splitext(files[0])[0])
    return os.path.join(folder, f"%0{width}d.png"), len(files)


class Frame:
    def __init__(self, kind):
        self.kind = kind
        self.w, self.h = (1920, 1080) if kind == "long" else (1080, 1920)
        # The picture band for the short: 16:9 inside the tall frame, a little above the centre.
        self.band_w, self.band_h = (self.w, self.h) if kind == "long" else (1080, 608)
        self.band_y = 0 if kind == "long" else 560


def card_png(lines, w, h, out):
    """A card at w x h: the first line big, the others small, centred. Fonts scale with the width."""
    img = Image.new("RGB", (w, h), BG)
    dr = ImageDraw.Draw(img)
    # The short's band is 1080 wide on a phone: larger type there.
    big_px, small_px = (w // 26, w // 48) if w >= 1600 else (w // 18, w // 34)
    big = ImageFont.truetype(FONT_BOLD, big_px)
    small = ImageFont.truetype(FONT, small_px)
    wrapped = []
    for i, ln in enumerate(lines):
        width = 32 if i == 0 else 60
        for part in textwrap.wrap(ln, width) or [""]:
            wrapped.append((part, big if i == 0 else small))
    heights = [int((big_px if f is big else small_px) * 1.3) for _, f in wrapped]
    y = (h - sum(heights)) // 2
    for (txt, f), hgt in zip(wrapped, heights):
        x = (w - dr.textlength(txt, font=f)) // 2
        dr.text((x, y), txt, font=f, fill=(240, 240, 236) if f is big else (190, 190, 186))
        y += hgt
    img.save(out)


def star_info(lines, section_name):
    """What a card is in the `cards: star` look: the STAR part, the chapter line, the rule line."""
    m = re.match(r"^(?:(\d+)\. )?(SITUATION|TASK|ACTION|RESULT)$", lines[0])
    chapter = section_name.split(":")[0] if ":" in section_name else ""
    if chapter.upper() in STAR:     # the short names its sections "Action: draw"
        chapter = ""
    if m:
        head = f"{m.group(1)}. {chapter.upper()}" if m.group(1) and chapter else chapter.upper()
        return {"part": STAR.index(m.group(2)), "head": head, "body": lines[1:], "rule": False}
    if re.search(r"(^|: )Result\b", section_name):
        last = lines[-1] if re.match(r"^Rule \d+ of \d+$", lines[-1]) else ""
        return {"part": 3, "head": last.upper(), "body": lines[:-1] if last else lines, "rule": True}
    return {"part": None, "head": "", "body": lines, "rule": False}


def star_card_png(lines, section_name, back, w, h, out):
    """The card look from devlog 11 on (`cards: star` in the front matter): the font of the game over a dark, blurred
    picture of the section, a strip that shows the STAR part, and a red band for the rule of a chapter."""
    tall = w < 1600
    k = w / 1920 * (1.5 if tall else 1.0)     # larger type in the short's band
    img = Image.new("RGB", (w, h), BG)
    if back:
        im = Image.open(back).convert("RGB")
        s = max(w / im.width, h / im.height)
        im = im.resize((int(im.width * s) + 1, int(im.height * s) + 1))
        x, y = (im.width - w) // 2, (im.height - h) // 2
        im = im.crop((x, y, x + w, y + h)).filter(ImageFilter.GaussianBlur(14 * w / 1920))
        img = ImageEnhance.Brightness(im).enhance(0.26)
    dr = ImageDraw.Draw(img)
    info = star_info(lines, section_name)
    left, room = int(w * 0.073), int(w * 0.854)

    def font(px):
        return ImageFont.truetype(FONT_GAME, max(8, int(px * k)))

    def wrap(text, f):
        rows, cur = [], ""
        for word in text.split():
            if cur and dr.textlength(cur + " " + word, font=f) > room:
                rows.append(cur)
                cur = word
            else:
                cur = (cur + " " + word).strip()
        return rows + [cur]

    top = int(h * 0.12)
    if info["part"] is not None:
        f, x = font(40), left
        for i, p in enumerate(STAR):
            on = i == info["part"]
            dr.text((x, top), p, font=f, fill=(255, 255, 255) if on else (130, 130, 128))
            tw = dr.textlength(p, font=f)
            if on:
                dr.rectangle((x, top + 54 * k, x + tw, top + 62 * k), fill=RED)
            x += tw + 70 * k
        top += int(100 * k)

    # The sizes: the main line, then the other lines. They shrink together until the block fits.
    plain = info["part"] is None
    scale = 1.0
    while True:
        rows = [("head", info["head"], font(54 * scale))] if info["head"] else []
        for i, ln in enumerate(info["body"]):
            big = 128 if info["rule"] else (112 if plain and i == 0 else (60 if plain else 88))
            f = font(big * scale)
            if plain and i == 1:
                rows.append(("gap", "", font(20 * scale)))
            rows += [("big" if big > 60 else "small", r, f) for r in wrap(ln, f)]
        heights = [int(f.size * (1.5 if kind == "head" else 1.22)) for kind, _, f in rows]
        block = sum(heights)
        if block <= h * 0.94 - top or scale < 0.3:
            break
        scale *= 0.95
    y = top + (int(h * 0.94) - top - block) // 2 - (int(h * 0.03) if not plain else 0)
    y = max(y, top)
    if info["rule"]:
        pad = int(46 * k)
        dr.rectangle((0, y - pad, w, y + block + pad), fill=RED)
    for (kind, text, f), hgt in zip(rows, heights):
        x = left
        if kind == "head" and not info["rule"]:
            dr.rectangle((left, y + f.size * 0.1, left + 14 * k, y + f.size * 1.1), fill=RED)
            x += int(40 * k)
        fill = (255, 222, 220) if kind == "head" else ((245, 245, 242) if kind == "big" else (205, 205, 200))
        dr.text((x, y), text, font=f, fill=fill)
        y += hgt
    img.save(out)


def back_picture(visuals, k, renders, last, tmp):
    """The picture behind card k: the next still or clip of the section, else the one before, else the last one used."""
    for v in visuals[k:] + visuals[:k][::-1]:
        src = os.path.join(renders, v.get("id", ""))
        if v["kind"] == "still" and os.path.isfile(src):
            return src
        if v["kind"] == "clip" and os.path.isfile(src):
            run("ffmpeg", "-loglevel", "error", "-y", "-ss", f"{v.get('start', 0) + 1:.2f}", "-i", src, "-frames:v", "1", tmp)
            if os.path.isfile(tmp):
                return tmp
    return last


def text_overlay_png(frame, title, caption, out):
    """The short's title (top) and caption (under the band) as one RGBA layer, drawn with PIL."""
    img = Image.new("RGBA", (frame.w, frame.h), (0, 0, 0, 0))
    dr = ImageDraw.Draw(img)
    tf = ImageFont.truetype(FONT_BOLD, 60)
    cf = ImageFont.truetype(FONT_BOLD, 48)
    y = 280
    for ln in textwrap.wrap(title, 24):
        x = (frame.w - dr.textlength(ln, font=tf)) // 2
        dr.text((x, y), ln, font=tf, fill=(255, 255, 255, 255))
        y += 72
    if caption:
        lines = textwrap.wrap(caption, 30)
        line_h = 60
        box_h = line_h * len(lines) + 36
        top = frame.band_y + frame.band_h + 90
        dr.rectangle((70, top, frame.w - 70, top + box_h), fill=(0, 0, 0, 150))
        y = top + 18
        for ln in lines:
            x = (frame.w - dr.textlength(ln, font=cf)) // 2
            dr.text((x, y), ln, font=cf, fill=(255, 255, 255, 255))
            y += line_h
    img.save(out)


def fit_filter(w, h):
    """Scale to fit inside w x h and letterbox on the dark background."""
    return (f"scale={w}:{h}:force_original_aspect_ratio=decrease:flags=lanczos,"
            f"pad={w}:{h}:(ow-iw)/2:(oh-ih)/2:color=0x0c0c0e,setsar=1")


def encode_args(frames):
    return ["-r", str(FPS), "-frames:v", str(frames), "-c:v", "libx264", "-crf", "18", "-preset", "veryfast",
            "-pix_fmt", "yuv420p", "-an"]


def render_visual(v, frames, frame, renders, out, tmp):
    """One visual -> a silent MP4 of exactly `frames` frames at the picture-band size."""
    bw, bh = frame.band_w, frame.band_h
    seconds = frames / FPS
    if v["kind"] == "card":
        png = out + ".card.png"
        if "section" in v:
            star_card_png(v.get("lines") or [""], v["section"], v.get("back"), bw, bh, png)
        else:
            card_png(v.get("lines") or [""], bw, bh, png)
        run("ffmpeg", "-loglevel", "error", "-y", "-loop", "1", "-framerate", str(FPS), "-i", png,
            "-vf", fit_filter(bw, bh), *encode_args(frames), out)
        return
    src = os.path.join(renders, v["id"])
    if not os.path.exists(src):
        # A missing file never stops the night build: a card names it, the review shows it.
        print(f"  MISSING {v['kind']} {v['id']}: a card stands in")
        return render_visual({"kind": "card", "lines": ["MISSING", v["id"]]}, frames, frame, renders, out, tmp)
    if v["kind"] == "still" and v.get("hold"):
        run("ffmpeg", "-loglevel", "error", "-y", "-loop", "1", "-framerate", str(FPS), "-i", src,
            "-vf", fit_filter(bw, bh), *encode_args(frames), out)
        return
    if v["kind"] == "still":
        # Letterbox to the band, then a slow push-in (zoompan makes `frames` frames from one picture).
        zoom = f"zoompan=z='min(1+0.00045*on,1.10)':x='iw/2-(iw/zoom/2)':y='ih/2-(ih/zoom/2)':d={frames}:s={bw}x{bh}:fps={FPS}"
        run("ffmpeg", "-loglevel", "error", "-y", "-i", src,
            "-vf", f"{fit_filter(bw * 2, bh * 2)},{zoom}", *encode_args(frames), out)
        return
    if v["kind"] in ("clip", "seq"):
        if v["kind"] == "seq":
            pattern, n = seq_input(src)
            inp = ["-framerate", str(FPS), "-i", pattern]
            avail = n / FPS
        else:
            avail = probe_seconds(src)
            inp = []
            if "start" in v:
                inp += ["-ss", f"{v['start']:.3f}"]
                avail = max(0.0, avail - v["start"])
            if "end" in v and "start" in v:
                avail = min(avail, v["end"] - v["start"])
                inp += ["-t", f"{avail:.3f}"]
            inp += ["-i", src]
        hold = max(0.0, seconds - avail + 0.1)
        vf = f"fps={FPS},{fit_filter(bw, bh)}"
        if hold > 0.01:
            vf += f",tpad=stop_mode=clone:stop_duration={hold:.3f}"
        run("ffmpeg", "-loglevel", "error", "-y", *inp, "-vf", vf, *encode_args(frames), out)
        return
    raise SystemExit(f"unknown visual {v}")


def caption_chunks(text, frames, limit=62):
    """The narration of a section as short phrases, each with its first and last frame. The time of a phrase follows its
    length, so the captions stay close to the voice. A pause counts as a few letters."""
    phrases = []
    for sentence in re.split(r"(?<=[.?!:])\s+", text.strip()):
        if len(sentence) <= limit:
            parts = [sentence]
        else:
            parts = []
            for clause in re.split(r"(?<=,)\s+", sentence):     # break at a comma before the middle of a clause
                if parts and len(parts[-1]) + 1 + len(clause) <= limit:
                    parts[-1] += " " + clause
                else:
                    n = -(-len(clause) // limit)
                    parts += textwrap.wrap(clause, len(clause) // n + 8) if n > 1 else [clause]
        phrases += parts
    weights = [len(x) + (8 if x[-1:] in ".?!:" else 0) for x in phrases]
    spoken = frames - int(PAD_S * FPS)
    out, at = [], 0.0
    for i, (x, wt) in enumerate(zip(phrases, weights)):
        end = at + spoken * wt / sum(weights)
        out.append((x, int(round(at)), frames if i == len(phrases) - 1 else int(round(end))))
        at = end
    return out


def star_text_png(frame, text, y, px, plate, out):
    """One centred text layer for the tall frame, in the font of the game (`cards: star`)."""
    img = Image.new("RGBA", (frame.w, frame.h), (0, 0, 0, 0))
    dr = ImageDraw.Draw(img)
    f = ImageFont.truetype(FONT_GAME, px)

    def wrap(room):
        rows, cur = [], ""
        for word in text.split():
            if cur and dr.textlength(cur + " " + word, font=f) > room:
                rows.append(cur)
                cur = word
            else:
                cur = (cur + " " + word).strip()
        return rows + [cur]

    # The narrowest width that keeps the number of lines: no line with one lost word.
    room = frame.w * 0.84
    rows = wrap(room)
    while len(rows) > 1 and len(wrap(room - 20)) == len(rows) and room > 300:
        room -= 20
        rows = wrap(room)
    if plate:
        dr.rectangle((frame.w // 2 - 60, y - 34, frame.w // 2 + 60, y - 26), fill=RED)
    for r in rows:
        dr.text(((frame.w - dr.textlength(r, font=f)) // 2, y), r, font=f, fill=(255, 255, 255, 255))
        y += int(px * 1.2)
    img.save(out)


def short_compose_star(band_mp4, start, frames, frame, title, chunks, out, tmp):
    """The short from devlog 11 on: the title above, the band, and one phrase of the narration at a time."""
    head = tmp + ".title.png"
    star_text_png(frame, title, 330, 100, False, head)
    inputs, graph, last = ["-i", band_mp4, "-i", head], [f"[0:v][1:v]overlay=0:{frame.band_y}:shortest=1[b]", "[b][2:v]overlay=0:0[t0]"], "t0"
    live = [(x, a - start, b - start) for x, a, b in chunks if b > start and a < start + frames]
    for i, (x, a, b) in enumerate(live):
        png = f"{tmp}.cap{i}.png"
        star_text_png(frame, x, frame.band_y + frame.band_h + 130, 84, True, png)
        inputs += ["-i", png]
        graph.append(f"[{last}][{i + 3}:v]overlay=0:0:enable='between(n,{max(a, 0)},{b - 1})'[t{i + 1}]")
        last = f"t{i + 1}"
    run("ffmpeg", "-loglevel", "error", "-y",
        "-f", "lavfi", "-i", f"color=c=0x0c0c0e:s={frame.w}x{frame.h}:r={FPS}", *inputs,
        "-filter_complex", ";".join(graph), "-map", f"[{last}]", *encode_args(frames), out)


def short_compose(band_mp4, frames, frame, title, caption, out, tmp):
    """The short: the band over a tall dark frame, the title above, the caption under it (a PIL layer)."""
    layer = tmp + ".text.png"
    text_overlay_png(frame, title, caption, layer)
    run("ffmpeg", "-loglevel", "error", "-y",
        "-f", "lavfi", "-i", f"color=c=0x0c0c0e:s={frame.w}x{frame.h}:r={FPS}",
        "-i", band_mp4, "-i", layer,
        "-filter_complex", f"[0:v][1:v]overlay=0:{frame.band_y}:shortest=1[b];[b][2:v]overlay=0:0",
        *encode_args(frames), out)


def contact_sheet(final, sections, starts, out):
    thumbs = []
    for s, t0 in zip(sections, starts):
        mid = t0 + s["seconds_total"] / 2
        png = out + f".{s['index']:02d}.png"
        run("ffmpeg", "-loglevel", "error", "-y", "-ss", f"{mid:.2f}", "-i", final, "-frames:v", "1",
            "-vf", "scale=480:-2", png)
        thumbs.append((s, png))
    cols = 4
    tw, th = 480, max(Image.open(p).height for _, p in thumbs) if thumbs else 270
    rows = (len(thumbs) + cols - 1) // cols
    sheet = Image.new("RGB", (cols * (tw + 10) + 10, rows * (th + 40) + 10), BG)
    dr = ImageDraw.Draw(sheet)
    font = ImageFont.truetype(FONT, 18)
    for i, (s, p) in enumerate(thumbs):
        x = 10 + (i % cols) * (tw + 10)
        y = 10 + (i // cols) * (th + 40)
        sheet.paste(Image.open(p), (x, y))
        dr.text((x, y + th + 6), f"{s['index']:02d} {s['name'][:40]}  {s['seconds_total']:.1f}s", font=font, fill=(220, 220, 216))
        os.remove(p)
    sheet.save(out)


def mix_music(voice_wav, music, under, out):
    """The music bed under the narration (`music:` in the front matter). The narration is at -16 LUFS. The bed is
    measured, set `under` LU below it, looped to the length, faded at both ends, and ducked more while the voice
    speaks (the same side chain as the tutorials: tutorials/tools/lib/build.py)."""
    r = subprocess.run(["ffmpeg", "-hide_banner", "-nostats", "-i", music, "-af", "ebur128", "-f", "null", "-"],
                       capture_output=True, text=True)
    found = re.findall(r"I:\s+(-?\d+(?:\.\d+)?) LUFS", r.stderr)
    bed_i = float(found[-1]) if found else -23.0
    gain = (-16.0 - under) - bed_i
    t = probe_seconds(voice_wav)
    run("ffmpeg", "-loglevel", "error", "-y", "-i", voice_wav, "-stream_loop", "-1", "-i", music, "-filter_complex",
        f"[1:a]volume={gain:.1f}dB,aformat=channel_layouts=stereo,aresample=48000,atrim=0:{t:.3f},"
        f"afade=t=in:st=0:d=1,afade=t=out:st={max(0, t - 3):.3f}:d=3[bed];"
        "[0:a]asplit=2[v][sc];[bed][sc]sidechaincompress=threshold=0.02:ratio=6:attack=20:release=400[duck];"
        "[v][duck]amix=inputs=2:normalize=0[m]", "-map", "[m]", "-t", f"{t:.3f}", "-ar", "48000", out)
    return bed_i, gain


def review_md(timing, sections, starts, out_dir, label, total):
    meta = timing.get("meta", {})
    lines = [f"# Review: episode {meta.get('episode', '?')}, {meta.get('kind', 'long')}, {label}", "",
             f"Title: {meta.get('title', '')}", f"Voice: {timing.get('voice')}",
             f"Length: {total:.0f} s ({total / 60:.1f} min). Narration tokens this build: {timing.get('tokens', 0)}.", "",
             "1. Watch `final.mp4` full screen. Open `contact_sheet.png` for the one-page view.",
             "2. Write your notes in `NOTES.md`, one line per note, start with the section number.",
             "3. The next night run reads the notes, writes the next script version and renders it.", "",
             "| # | At | Section | s | Visuals | Narration |", "|---|---|---|---|---|---|"]
    for s, t0 in zip(sections, starts):
        vis = "; ".join(v.get("id") or " / ".join(v.get("lines", [])) for v in s["visuals"]) or "(none)"
        lines.append(f"| {s['index']:02d} | {int(t0) // 60}:{int(t0) % 60:02d} | {s['name']} | {s['seconds_total']:.1f} | {vis} | {s['text']} |")
    lines += ["", "## Upload checklist (T13)", "",
              "- Paid promotion: ON. Altered or synthetic content: YES (an AI voice). Audience: not for kids.",
              "- The description starts with the sponsor line and the link. The open card says and shows it.",
              "- Title and thumbnail: calm, no shock words."]
    with open(os.path.join(out_dir, "REVIEW.md"), "w") as f:
        f.write("\n".join(lines) + "\n")
    notes = os.path.join(out_dir, "NOTES.md")
    if not os.path.exists(notes):
        with open(notes, "w") as f:
            f.write("# Bruno's notes\n\nOne line per note. Start with the section number, for example `03: cut the second sentence`.\n\n")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--timing", required=True)
    ap.add_argument("--renders", default=os.path.expanduser("~/MEGA/glorified/renders"))
    ap.add_argument("--label", default="")
    a = ap.parse_args()
    timing = json.load(open(a.timing))
    out_dir = os.path.dirname(os.path.abspath(a.timing))
    frame = Frame(timing.get("meta", {}).get("kind", "long"))
    title = timing.get("meta", {}).get("title", "")
    seg = os.path.join(out_dir, "seg")
    shutil.rmtree(seg, ignore_errors=True)
    os.makedirs(seg)
    sections = timing["sections"]

    star_cards = timing.get("meta", {}).get("cards") == "star"
    back = None
    video_parts, audio_parts, starts = [], [], []
    t = 0.0
    for s in sections:
        visuals = s["visuals"] or [{"kind": "card", "lines": [s["name"]]}]
        total_s = (s["seconds"] + PAD_S) if s["seconds"] > 0 else CARD_ONLY_S
        total_frames = max(int(round(total_s * FPS)), int(MIN_VISUAL_S * FPS) * len(visuals))
        s["seconds_total"] = total_frames / FPS
        starts.append(t)
        t += s["seconds_total"]
        share = [total_frames // len(visuals)] * len(visuals)
        share[-1] += total_frames - sum(share)
        chunks = caption_chunks(s["text"], total_frames) if star_cards and frame.kind == "short" and s["text"] else []
        for k, (v, n) in enumerate(zip(visuals, share)):
            band = os.path.join(seg, f"{s['index']:02d}_{k}.band.mp4")
            if star_cards and v["kind"] == "card":
                back = back_picture(visuals, k, a.renders, back, band + ".back.png")
                v = {**v, "section": s["name"], "back": back}
            render_visual(v, n, frame, a.renders, band, band)
            if frame.kind == "short":
                part = os.path.join(seg, f"{s['index']:02d}_{k}.mp4")
                if star_cards:
                    short_compose_star(band, sum(share[:k]), n, frame, title, chunks, part, band)
                else:
                    short_compose(band, n, frame, title, s["text"], part, band)
            else:
                part = band
            video_parts.append(part)
        # Audio: the narration padded to the section length, or silence.
        apart = os.path.join(seg, f"{s['index']:02d}.wav")
        if s["seconds"] > 0 and os.path.exists(s["file"]):
            run("ffmpeg", "-loglevel", "error", "-y", "-i", s["file"], "-af", f"apad=whole_dur={s['seconds_total']:.3f}",
                "-t", f"{s['seconds_total']:.3f}", "-ar", "48000", "-ac", "2", apart)
        else:
            run("ffmpeg", "-loglevel", "error", "-y", "-f", "lavfi", "-i", "anullsrc=r=48000:cl=stereo",
                "-t", f"{s['seconds_total']:.3f}", apart)
        audio_parts.append(apart)
        print(f"{s['index']:02d} {s['name']}: {s['seconds_total']:.1f} s, {len(visuals)} visual(s)")

    with open(os.path.join(seg, "video.txt"), "w") as f:
        f.writelines(f"file '{p}'\n" for p in video_parts)
    with open(os.path.join(seg, "audio.txt"), "w") as f:
        f.writelines(f"file '{p}'\n" for p in audio_parts)
    video = os.path.join(seg, "video.mp4")
    audio = os.path.join(seg, "narration.wav")
    run("ffmpeg", "-loglevel", "error", "-y", "-f", "concat", "-safe", "0", "-i", os.path.join(seg, "video.txt"), "-c", "copy", video)
    run("ffmpeg", "-loglevel", "error", "-y", "-f", "concat", "-safe", "0", "-i", os.path.join(seg, "audio.txt"),
        "-af", "loudnorm=I=-16:TP=-1.5:LRA=11", "-ar", "48000", audio)
    music = timing.get("meta", {}).get("music")
    if music:
        music_path = music if os.path.isabs(music) else os.path.join(a.renders, music)
        if os.path.exists(music_path):
            under = float(timing["meta"].get("music_under", 15))
            mixed = os.path.join(seg, "mix.wav")
            bed_i, gain = mix_music(audio, music_path, under, mixed)
            audio = mixed
            print(f"MUSIC {music}: {bed_i:.1f} LUFS, gain {gain:+.1f} dB, {under:.0f} LU under the voice")
        else:
            print(f"MISSING music {music}: the video has the narration only")
    final = os.path.join(out_dir, "final.mp4")
    run("ffmpeg", "-loglevel", "error", "-y", "-i", video, "-i", audio, "-map", "0:v", "-map", "1:a",
        "-c:v", "copy", "-c:a", "aac", "-b:a", "192k", "-movflags", "+faststart", "-shortest", final)
    total = probe_seconds(final)
    contact_sheet(final, sections, starts, os.path.join(out_dir, "contact_sheet.png"))
    review_md(timing, sections, starts, out_dir, a.label, total)
    print(f"ASSEMBLED {final} ({total:.1f} s, {frame.w}x{frame.h})")


if __name__ == "__main__":
    main()
