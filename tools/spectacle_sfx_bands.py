#!/usr/bin/env python3
"""The energy shares of a gun clip by band, and its levels, over the first 0.35 s (T64, item 2.1).

Bands: under 120 Hz, 120-500, 500-2k, 2k-8k, over 8k. Prints one tab line per file:
file  peak_dBFS  rms_dBFS  share<120  120-500  0.5-2k  2-8k  >8k  (shares in %)
Run: python3 -I tools/spectacle_sfx_bands.py a.wav b.wav ...
"""
import sys
import wave

import numpy as np

BANDS = [(0, 120), (120, 500), (500, 2000), (2000, 8000), (8000, 30000)]


def read(path, seconds=0.35):
    with wave.open(path, "rb") as w:
        rate, width, chans = w.getframerate(), w.getsampwidth(), w.getnchannels()
        frames = w.readframes(int(rate * seconds))
    dtype = {1: np.int8, 2: np.int16, 4: np.int32}[width]
    x = np.frombuffer(frames, dtype=dtype).astype(np.float64) / float(np.iinfo(dtype).max)
    if chans > 1:
        x = x.reshape(-1, chans).mean(axis=1)
    return x, rate


def measure(path):
    x, rate = read(path)
    peak = 20 * np.log10(max(1e-9, np.max(np.abs(x))))
    rms = 20 * np.log10(max(1e-9, np.sqrt(np.mean(x * x))))
    # A flat window with a 5 ms taper at the end only: a Hann window hides the attack at the start of the clip.
    win = np.ones(len(x))
    taper = int(rate * 0.005)
    win[-taper:] = np.hanning(2 * taper)[taper:]
    spec = np.abs(np.fft.rfft(x * win)) ** 2
    freqs = np.fft.rfftfreq(len(x), 1.0 / rate)
    total = spec.sum() or 1.0
    shares = [100.0 * spec[(freqs >= lo) & (freqs < hi)].sum() / total for lo, hi in BANDS]
    return peak, rms, shares


if __name__ == "__main__":
    for p in sys.argv[1:]:
        peak, rms, s = measure(p)
        print("\t".join([p.rsplit("/", 1)[-1], f"{peak:.1f}", f"{rms:.1f}"] + [f"{v:.0f}" for v in s]))
