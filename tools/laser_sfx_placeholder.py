"""PLACEHOLDER sounds of the laser stream (2026-11-26, LaserStream and LaserDeflect): three loops, made with numpy.

  laser_stream:  the stream at the gun, a low electric drone with a fast flutter and a hiss
  laser_burn:    the end of the stream on a surface, a sizzle with crackles
  laser_deflect: the dome of force, a bright chord that beats, with a shimmer

Each loop is 2.0 s, mono, 44.1 kHz, 16 bit, and its ends cross-fade so it loops with no click. They replace nothing: the real
sounds come later (Bruno, round 2026-10-31: replace the temp audio). Run from the repo root:
  python3 -I tools/laser_sfx_placeholder.py
All three are the T71 sounds now (Bruno's picks: v1b for laser_stream with laser_start, burn_a for laser_burn and burn_loop,
deflect_b for laser_deflect). This script writes none of them; it stays for the record.
"""
import pathlib
import wave

import numpy as np

RATE = 44100
SECONDS = 2.0
OUT = pathlib.Path("Assets/_Game/Resources/Audio/Sfx")
rng = np.random.default_rng(446)


def t_axis(seconds=SECONDS):
    return np.arange(int(RATE * seconds)) / RATE


def lowpass(x, cutoff):
    a = np.exp(-2.0 * np.pi * cutoff / RATE)
    y = np.empty_like(x)
    acc = 0.0
    for i, v in enumerate(x):
        acc = (1 - a) * v + a * acc
        y[i] = acc
    return y


def highpass(x, cutoff):
    return x - lowpass(x, cutoff)


def loop(x, fade=0.12):
    """Cross-fades the tail into the head, so the clip loops."""
    n = int(RATE * fade)
    head, tail = x[:n].copy(), x[-n:].copy()
    k = np.linspace(0.0, 1.0, n)
    x = x[:-n].copy()
    x[:n] = tail * (1 - k) + head * k
    return x


def norm(x, peak):
    return x / max(1e-9, np.max(np.abs(x))) * peak


def save(key, x):
    folder = OUT / key
    folder.mkdir(parents=True, exist_ok=True)
    path = folder / f"{key}_placeholder_1.wav"
    data = (np.clip(x, -1, 1) * 32767).astype(np.int16)
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(data.tobytes())
    print(path, f"{len(data) / RATE:.2f} s")


def stream():
    t = t_axis(SECONDS + 0.12)
    f0 = 92.0
    saw = sum(np.sin(2 * np.pi * f0 * k * t) / k for k in range(1, 14))
    flutter = 1 + 0.35 * np.sin(2 * np.pi * 31 * t)
    hiss = highpass(rng.standard_normal(len(t)), 2500) * 0.25
    whine = np.sin(2 * np.pi * 1840 * t + 0.4 * np.sin(2 * np.pi * 5 * t)) * 0.12
    x = lowpass(saw * flutter, 1800) + hiss + whine
    return norm(loop(x), 0.7)


def burn():
    t = t_axis(SECONDS + 0.12)
    noise = highpass(rng.standard_normal(len(t)), 1800)
    swell = 0.6 + 0.4 * lowpass(np.abs(rng.standard_normal(len(t))), 6)
    x = noise * swell * 0.5
    for _ in range(70):  # the crackles
        at = rng.integers(0, len(t) - 400)
        n = rng.integers(60, 300)
        x[at:at + n] += rng.standard_normal(n) * np.exp(-np.arange(n) / (n / 4)) * rng.uniform(0.6, 1.6)
    return norm(loop(x), 0.65)


def deflect():
    t = t_axis(SECONDS + 0.12)
    chord = sum(np.sin(2 * np.pi * f * t) * a for f, a in ((330.0, 1.0), (331.5, 0.8), (495.0, 0.6), (661.0, 0.35), (990.0, 0.2)))
    shimmer = highpass(rng.standard_normal(len(t)), 5000) * (0.5 + 0.5 * np.sin(2 * np.pi * 7 * t)) * 0.18
    rumble = lowpass(rng.standard_normal(len(t)), 120) * 2.0
    x = chord * (0.8 + 0.2 * np.sin(2 * np.pi * 3 * t)) + shimmer + rumble
    return norm(loop(x), 0.6)


if __name__ == "__main__":
    # laser_stream: the T71 sound (laser_stream_t71_v1b.wav) replaced the placeholder; stream() stays for the record.
    # laser_burn and laser_deflect: the T71 sounds (burn_a, deflect_b) replaced the placeholders.
    raise SystemExit("the laser sounds are the T71 picks now: nothing to write")
