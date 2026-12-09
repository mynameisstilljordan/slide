"""Synthesises the game's sound effects into Assets/Resources/Sfx (16-bit mono WAV, 44.1 kHz).

All sounds are generated here from sine waves and filtered noise, so they're original and free to
redistribute. Run from the repo root:  python Tools/make_sfx.py   (needs numpy)
"""
import os
import wave

import numpy as np

SR = 44100
OUT = os.path.join("Assets", "Resources", "Sfx")
rng = np.random.default_rng(7)


def t(dur):
    return np.arange(int(SR * dur)) / SR


def env(n, attack=0.002, decay=0.1):
    x = np.arange(n) / SR
    a = np.clip(x / attack, 0, 1)
    return a * np.exp(-x / decay)


def sweep(f0, f1, dur, curve=3.0):
    """Sine whose frequency glides exponentially from f0 to f1."""
    x = t(dur)
    k = 1 - np.exp(-curve * x / dur)
    k /= k[-1] if k[-1] else 1
    f = f0 + (f1 - f0) * k
    return np.sin(2 * np.pi * np.cumsum(f) / SR)


def lowpass(x, cutoff):
    a = np.exp(-2 * np.pi * cutoff / SR)
    y = np.zeros_like(x)
    acc = 0.0
    for i, v in enumerate(x):
        acc = (1 - a) * v + a * acc
        y[i] = acc
    return y


def marimba(freq, dur=0.7, decay=0.22, bright=0.35):
    """Bar-percussion tone: partials at 1, 3.93 and 9.2 x, upper ones dying fast."""
    x = t(dur)
    s = np.sin(2 * np.pi * freq * x) * np.exp(-x / decay)
    s += bright * np.sin(2 * np.pi * freq * 3.93 * x) * np.exp(-x / (decay * 0.25))
    s += bright * 0.4 * np.sin(2 * np.pi * freq * 9.2 * x) * np.exp(-x / (decay * 0.08))
    return s * np.clip(x / 0.0015, 0, 1)


def room(x, delay=0.045, fb=0.28, mix=0.22):
    """A touch of space: a few soft feedback echoes."""
    d = int(SR * delay)
    y = np.concatenate([x, np.zeros(d * 6)])
    wet = np.zeros_like(y)
    for k in range(1, 6):
        wet[d * k:] += y[: len(y) - d * k] * (fb ** k)
    return y + mix * lowpass(wet, 3500)


def save(name, x, peak=0.7):
    x = x / (np.max(np.abs(x)) + 1e-9) * peak
    fade = int(SR * 0.004)
    x[-fade:] *= np.linspace(1, 0, fade)
    data = (x * 32767).astype("<i2")
    os.makedirs(OUT, exist_ok=True)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())


def main():
    # tap: a block meets a wall. Very soft, rounded thunk: low pitched body, no click, all highs filtered off.
    n = int(SR * 0.14)
    body = sweep(330, 165, 0.14, 5) * env(n, 0.004, 0.032)
    body += 0.25 * sweep(660, 330, 0.14, 5) * env(n, 0.004, 0.014)
    felt = lowpass(rng.standard_normal(n), 420) * env(n, 0.003, 0.018)
    save("tap", lowpass(lowpass(body + 0.8 * felt, 1100), 1100), 0.55)

    # lock: a block reaches its outline. Soft airy pulse: a gently swelling sine with a breath of
    # band-limited noise riding the same envelope (pitched up per filled target in game).
    dur = 0.7
    x = t(dur)
    swell = (1 - np.exp(-x / 0.035)) * np.exp(-x / 0.17)
    tone = np.sin(2 * np.pi * 523.25 * x) + 0.18 * np.sin(2 * np.pi * 1046.5 * x) + 0.08 * np.sin(2 * np.pi * 784 * x)
    noise = rng.standard_normal(len(x))
    air = lowpass(noise, 4200) - lowpass(noise, 1300)
    pulse = (0.8 * tone + 0.45 * air) * swell
    save("lock", room(lowpass(pulse, 5000), 0.07, 0.25, 0.25), 0.55)

    # pop: celebration bubbles, one per block.
    n = int(SR * 0.16)
    save("pop", room(sweep(380, 980, 0.16, 5) * env(n, 0.002, 0.045), mix=0.15), 0.65)

    # bump: tilt that moves nothing. Soft low thud.
    n = int(SR * 0.14)
    thud = sweep(150, 70, 0.14, 4) * env(n, 0.002, 0.04)
    thud += 0.5 * lowpass(rng.standard_normal(n), 500) * env(n, 0.001, 0.02)
    save("bump", thud, 0.6)

    # undo: a quick downward swoosh.
    n = int(SR * 0.13)
    air = lowpass(rng.standard_normal(n), 1800) * np.sin(np.linspace(0, np.pi, n)) ** 2
    save("undo", 0.6 * sweep(760, 330, 0.13, 2) * env(n, 0.01, 0.06) + 0.35 * air, 0.5)

    # button: UI click, soft and short.
    n = int(SR * 0.06)
    save("button", sweep(1500, 900, 0.06, 8) * env(n, 0.0008, 0.012) + 0.3 * lowpass(rng.standard_normal(n), 4000) * env(n, 0.0003, 0.003), 0.5)

    # win: rising arpeggio C E G C with a held chord underneath.
    notes = [523.25, 659.25, 783.99, 1046.5]
    total = np.zeros(int(SR * 1.6))
    for i, f in enumerate(notes):
        start = int(SR * 0.085 * i)
        m = marimba(f, 1.2, 0.3 if i < 3 else 0.5, 0.35)
        total[start:start + len(m)] += m * (0.8 if i < 3 else 1.0)
    pad = sum(np.sin(2 * np.pi * f * t(1.6)) for f in (523.25, 659.25, 783.99)) * env(int(SR * 1.6), 0.25, 0.5) * 0.12
    save("win", room(total + pad, 0.06, 0.3, 0.3), 0.75)
    print("done")


if __name__ == "__main__":
    main()
