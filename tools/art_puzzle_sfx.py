#!/usr/bin/env python3
"""The sounds of the obligatory art puzzle (RULINGS rounds 586 and 592: the agent makes the missing non-voice sounds).

pa_static    About 2 s of hard static from the PA of the foyer (a wrong order): broadband noise through a PA band, crackle,
             drop-outs, a hard clip. Round 586: "the chime, then about two seconds of hard static from the PA".
warm_tone    A soft warm tone (the right order): a low open chord of soft partials, slow in and out, no beat.
far_clank    The U0 steel door unlocks far off: the heavy door lock (T50 door_lock_heavy) muffled, lower, with a hall tail.
drawer_click The drawer in the base of Modesty: a short slide, then a latch click and a relay tick.

Numbers PROPOSED. Run from the repo root: python3 -I tools/art_puzzle_sfx.py
Writes Assets/_Game/Resources/Audio/Sfx/<event>/<event>_gen_1.ogg (mono, 44.1 kHz, Vorbis q5).
"""
import os
import subprocess
import sys
import tempfile
import wave

import numpy as np

SR = 44100
ROOT = os.path.join("Assets", "_Game", "Resources", "Audio", "Sfx")
rng = np.random.default_rng(586)


def one_pole_lp(x, hz):
    a = np.exp(-2.0 * np.pi * hz / SR)
    y = np.empty_like(x)
    s = 0.0
    for i, v in enumerate(x):
        s = (1 - a) * v + a * s
        y[i] = s
    return y


def band(x, lo, hi):
    return one_pole_lp(x, hi) - one_pole_lp(one_pole_lp(x, hi), lo)


def env(n, attack, release):
    e = np.ones(n)
    a, r = int(attack * SR), int(release * SR)
    if a: e[:a] = np.linspace(0, 1, a) ** 2
    if r: e[-r:] *= np.linspace(1, 0, r) ** 2
    return e


def norm(x, peak=0.9):
    m = np.max(np.abs(x))
    return x * (peak / m) if m > 0 else x


def pa_static():
    n = int(2.15 * SR)
    noise = rng.standard_normal(n)
    body = band(noise, 350.0, 4200.0) * 3.0
    # Crackle: sparse sharp spikes, denser in bursts.
    crackle = np.zeros(n)
    for _ in range(900):
        i = rng.integers(0, n - 40)
        crackle[i:i + 40] += rng.choice([-1, 1]) * rng.uniform(0.4, 1.0) * np.exp(-np.arange(40) / 6.0)
    # Drop-outs and surges every 40 to 160 ms, so it chatters like a failing amp.
    gate = np.ones(n)
    i = 0
    while i < n:
        seg = int(rng.uniform(0.04, 0.16) * SR)
        gate[i:i + seg] = rng.choice([1.0, 1.0, 0.85, 0.25, 1.3])
        i += seg
    gate = one_pole_lp(gate, 90.0)
    x = (body + crackle * 1.4) * gate
    # A mains hum under it, odd harmonics (a buzzing PA, not a pure tone).
    t = np.arange(n) / SR
    hum = sum(np.sign(np.sin(2 * np.pi * 60 * k * t)) / k for k in (1, 3, 5)) * 0.08
    x = x + one_pole_lp(hum, 900.0)
    x = np.tanh(norm(x, 1.0) * 3.2)  # the hard clip of an overdriven horn
    return norm(x * env(n, 0.01, 0.12), 0.95)


def warm_tone():
    n = int(3.4 * SR)
    t = np.arange(n) / SR
    x = np.zeros(n)
    # A low open chord (A2, E3, A3, C#4), each a few soft partials, a slow drift so it breathes.
    for f, g in ((110.0, 1.0), (164.8, 0.7), (220.0, 0.55), (277.2, 0.35)):
        drift = 1 + 0.0015 * np.sin(2 * np.pi * 0.23 * t + f)
        for k, gk in ((1, 1.0), (2, 0.32), (3, 0.12), (4, 0.05)):
            x += g * gk * np.sin(2 * np.pi * f * k * drift * t)
    x = one_pole_lp(x, 1800.0)
    x += one_pole_lp(rng.standard_normal(n), 600.0) * 0.015  # a little air, so it is a room tone and not a test tone
    return norm(x * env(n, 0.9, 1.6), 0.8)


def read_ogg(path):
    with tempfile.TemporaryDirectory() as d:
        wav = os.path.join(d, "in.wav")
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", path, "-ac", "1", "-ar", str(SR), wav], check=True)
        with wave.open(wav) as w:
            return np.frombuffer(w.readframes(w.getnframes()), dtype=np.int16).astype(np.float64) / 32768.0


def far_clank():
    src = read_ogg(os.path.join(ROOT, "door_lock_heavy", "door_lock_heavy_rfab_1.ogg"))
    # Down 4 semitones (slower, heavier), muffled by walls, then a long hall tail of decaying echoes.
    idx = np.arange(0, len(src) - 1, 2 ** (-4 / 12))
    low = np.interp(idx, np.arange(len(src)), src)
    low = one_pole_lp(one_pole_lp(low, 700.0), 900.0)
    n = len(low) + int(2.2 * SR)
    x = np.zeros(n)
    x[:len(low)] += low
    for k, (delay, gain) in enumerate(((0.09, 0.5), (0.17, 0.38), (0.29, 0.3), (0.43, 0.22), (0.62, 0.15), (0.86, 0.1), (1.15, 0.07))):
        d = int(delay * SR)
        x[d:d + len(low)] += one_pole_lp(low, 600.0 - k * 60) * gain
    return norm(x * env(n, 0.005, 0.8), 0.85)


def drawer_click():
    n = int(0.9 * SR)
    x = np.zeros(n)
    # The slide: 0.45 s of soft rolling friction, a little louder as it runs.
    s = int(0.45 * SR)
    roll = band(rng.standard_normal(s), 180.0, 2600.0) * np.linspace(0.3, 0.8, s) * env(s, 0.03, 0.05)
    roll *= 1 + 0.3 * np.sin(2 * np.pi * 38 * np.arange(s) / SR)  # the ball bearings
    x[int(0.02 * SR):int(0.02 * SR) + s] += roll * 0.5
    # The latch at the end of the travel: a bright transient and a short metal ring.
    def click(at, bright, ring_hz, gain):
        i = int(at * SR)
        m = int(0.12 * SR)
        tt = np.arange(m) / SR
        c = rng.standard_normal(m) * np.exp(-tt * 900) * bright
        c += np.sin(2 * np.pi * ring_hz * tt) * np.exp(-tt * 60) * 0.35 + np.sin(2 * np.pi * ring_hz * 2.7 * tt) * np.exp(-tt * 90) * 0.2
        x[i:i + m] += c * gain
    click(0.48, 1.0, 1850.0, 1.0)
    click(0.62, 0.6, 2600.0, 0.35)  # the relay of the green lamp
    return norm(x * env(n, 0.0, 0.2), 0.9)


def write(event, x):
    folder = os.path.join(ROOT, event)
    os.makedirs(folder, exist_ok=True)
    out = os.path.join(folder, event + "_gen_1.ogg")
    pcm = (np.clip(x, -1, 1) * 32767).astype(np.int16)
    with tempfile.TemporaryDirectory() as d:
        wav = os.path.join(d, "out.wav")
        with wave.open(wav, "wb") as w:
            w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(pcm.tobytes())
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", wav, "-c:a", "libvorbis", "-q:a", "5", out], check=True)
    rms = float(np.sqrt(np.mean(x ** 2)))
    print(f"{out}: {len(x) / SR:.2f} s, peak {np.max(np.abs(x)):.2f}, rms/peak {rms / max(1e-9, np.max(np.abs(x))):.3f}")


if __name__ == "__main__":
    if not os.path.isdir(ROOT):
        sys.exit("run from the repo root")
    write("pa_static", pa_static())
    write("warm_tone", warm_tone())
    write("far_clank", far_clank())
    write("drawer_click", drawer_click())
