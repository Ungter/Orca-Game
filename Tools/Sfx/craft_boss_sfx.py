#!/usr/bin/env python3
"""Hand-crafted sound effects for the final boss fight (LighthouseMouseTrap).

Every sound is synthesised from scratch (oscillators, noise, filters and a small reverb, no
recordings) and seeded, so a run writes the same files again. They go into Assets/Resources/Sfx as
mono 24-bit 48 kHz WAVs like the game's other sound effects, and GameSfx plays them:

  MouseTrapLightningCharge   an electric whine rising over the spirits' charge (ChargeTime), crackling
                             faster and brighter, gone the moment the bolt lands
  MouseTrapLightningStrike   the crack, the bolt flickering, a boom and the thunder rolling away
  MouseTrapRockCrumble1-3    rock cracking, grinding and crumbling: the panther's sinking hex on the
                             island and the reef rising out of the sea and the fog
  MouseTrapPotionThrow       the bottle tumbling through the air for its flight (StrikeDelay)
  MouseTrapPotionBreak       the bottle smashing, shards tinkling, the goo splatting and bubbling
  MouseTrapOrcaWind1-2       a gust of wind whooshing past: the orca's patrol and her breach

  python Tools/Sfx/craft_boss_sfx.py               write the clips
  python Tools/Sfx/craft_boss_sfx.py --plot DIR    and draw each one's waveform and spectrogram
"""
import argparse
import os
import wave

import numpy as np
from scipy import signal

SR = 48000
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Resources", "Sfx")
# LighthouseMouseTrap.ChargeTime: the spirits charge this long before the bolt lands.
CHARGE_TIME = 0.9
# LighthouseMouseTrap.StrikeDelay: the potion is in the air this long before it breaks.
STRIKE_DELAY = 0.8


# ---- Building blocks ---------------------------------------------------------------------------

def secs(duration):
    return np.arange(int(round(duration * SR))) / SR


def noise(rng, n):
    return rng.standard_normal(n)


def butter(x, kind, freq, order=2):
    return signal.sosfilt(signal.butter(order, freq, btype=kind, fs=SR, output="sos"), x)


def lp(x, freq, order=2):
    return butter(x, "lowpass", freq, order)


def hp(x, freq, order=2):
    return butter(x, "highpass", freq, order)


def bp(x, lo, hi, order=2):
    return butter(x, "bandpass", [lo, min(hi, SR * 0.45)], order)


def brown(rng, n):
    return hp(signal.lfilter([1.0], [1.0, -0.997], rng.standard_normal(n)), 20)


def pink(rng, n):
    # Paul Kellet's economy filter: -3 dB an octave, near enough.
    b = [0.049922035, -0.095993537, 0.050612699, -0.004408786]
    a = [1.0, -2.494956002, 2.017265875, -0.522189400]
    return signal.lfilter(b, a, rng.standard_normal(n))


def sweep(x, freq, q, mode="band"):
    """A state-variable filter (trapezoidal, so it stays stable while it moves) whose cutoff and
    resonance follow freq and q sample by sample. The band output peaks at unity."""
    n = len(x)
    freq = np.clip(np.broadcast_to(np.asarray(freq, float), (n,)), 10.0, SR * 0.45)
    k = 1.0 / np.broadcast_to(np.asarray(q, float), (n,))
    g = np.tan(np.pi * freq / SR)
    a1 = 1.0 / (1.0 + g * (g + k))
    a2 = g * a1
    a3 = g * a2
    low = np.empty(n)
    band = np.empty(n)
    s1 = s2 = 0.0
    for i, (v0, b1, b2, b3) in enumerate(zip(x.tolist(), a1.tolist(), a2.tolist(), a3.tolist())):
        v3 = v0 - s2
        v1 = b1 * s1 + b2 * v3
        v2 = s2 + b2 * s1 + b3 * v3
        s1 = 2.0 * v1 - s1
        s2 = 2.0 * v2 - s2
        band[i] = v1
        low[i] = v2
    if mode == "low":
        return low
    if mode == "band":
        return band * k
    return x - k * band - low


def norm(x, peak=1.0):
    m = np.max(np.abs(x))
    return x * (peak / m) if m > 0 else x


def place(buf, at, x, gain=1.0):
    i = int(round(at * SR))
    if i < 0 or i >= len(buf):
        return
    seg = x[: len(buf) - i]
    buf[i: i + len(seg)] += gain * seg


def attack(t, seconds):
    return np.minimum(1.0, t / seconds)


def tone(freq):
    """A sine following a moving pitch (one value a sample)."""
    return np.sin(2 * np.pi * np.cumsum(freq) / SR)


def saw(phase, freq, ceiling=11000.0):
    """A band-limited sawtooth on a moving phase, harmonics tapering out under the ceiling."""
    out = np.zeros(len(phase))
    for k in range(1, 400):
        weight = np.clip((ceiling - k * freq) / (0.2 * ceiling), 0.0, 1.0)
        if not weight.any():
            break
        out += weight * np.sin(k * phase) / k
    return out


def ring(rng, duration, freqs, taus, amps):
    """Struck modes: decaying sines (a stone's knock, a glass shard's ping)."""
    t = secs(duration)
    out = np.zeros(len(t))
    for f, tau, a in zip(freqs, taus, amps):
        if f < SR * 0.45:
            out += a * np.sin(2 * np.pi * f * t + rng.uniform(0, 2 * np.pi)) * np.exp(-t / tau)
    return out * attack(t, 0.0003)


def burst(rng, duration, tau):
    t = secs(duration)
    return rng.standard_normal(len(t)) * np.exp(-t / tau)


def bubble(f0, tau, rise):
    """A bubble popping: a sine gliding up as it dies away."""
    t = secs(tau * 6)
    return tone(f0 * (1 + rise * t / t[-1])) * np.exp(-t / tau) * attack(t, 0.002)


def scatter(rng, rate, duration, step=0.001):
    """Random moments, rate(times) of them a second."""
    times = np.arange(0, duration, step)
    hits = rng.random(len(times)) < rate(times) * step
    return times[hits] + rng.random(int(hits.sum())) * step


def reverb(rng, x, length, decay, tone_hz, wet, predelay=0.01):
    t = secs(length)
    ir = lp(rng.standard_normal(len(t)) * np.exp(-t / decay), tone_hz)
    ir = np.concatenate([np.zeros(int(predelay * SR)), ir])
    ir /= np.sqrt(np.sum(ir ** 2))
    return x + wet * signal.fftconvolve(x, ir)[: len(x)]


def finish(x, drive=1.0, fade_out=0.01):
    """Saturates a touch (denser, louder under the music), fades the ends, peaks at -1 dBFS."""
    x = norm(x)
    if drive > 0:
        x = np.tanh(drive * x) / np.tanh(drive)
    a, b = max(1, int(0.0005 * SR)), max(1, int(fade_out * SR))
    x[:a] *= np.linspace(0, 1, a)
    x[-b:] *= np.linspace(1, 0, b)
    return norm(x, 0.89)


# ---- The lightning -----------------------------------------------------------------------------

def lightning_charge(rng):
    """A rising electric whine over the charge, crackling faster and brighter, peaking as the bolt
    lands at CHARGE_TIME and gone a moment later (the strike takes over)."""
    T = CHARGE_TIME
    t = secs(T + 0.035)
    n = len(t)
    p = np.clip(t / T, 0, 1)
    pitch = 65 * 15 ** (p ** 1.6)
    phase = 2 * np.pi * np.cumsum(pitch) / SR
    buzz = saw(phase, pitch) + 0.7 * saw(phase * 1.006 + 1.3, pitch * 1.006)
    # The current's flutter, quickening with the charge.
    flutter = 0.6 + 0.4 * np.tanh(4 * np.sin(2 * np.pi * np.cumsum(28 + 90 * p) / SR))
    buzz = sweep(buzz * flutter, 300 * 25 ** p, 2.4, "low")
    sub = np.sin(phase * 0.5) * (1 - 0.6 * p)
    hiss = sweep(noise(rng, n), 1500 + 3 * pitch, 1.5) * p ** 2
    sparks = np.zeros(n)
    for at in scatter(rng, lambda x: 14 + 320 * np.clip(x / T, 0, 1) ** 2.4, T - 0.01):
        d = rng.uniform(0.0008, 0.003)
        place(sparks, at, burst(rng, d * 4, d / 2), rng.uniform(0.3, 1) * (0.3 + 0.7 * at / T))
    sparks = hp(sparks, 2400)
    env = (0.1 + 0.9 * p ** 1.8) * attack(t, 0.03) * np.interp(t, [0, T - 0.015, T + 0.03], [1, 1, 0])
    mix = 0.5 * norm(buzz) + 0.18 * norm(sub) + 0.3 * norm(hiss) + 0.5 * norm(sparks)
    return finish(mix * env, drive=1.2, fade_out=0.005)


def lightning_strike(rng):
    """The crack (a shock wave and a tearing crackle, the bolt flickering twice more), a falling
    boom, and the thunder rolling away with its echoes off the hills."""
    t = secs(2.8)
    n = len(t)
    out = np.zeros(n)
    shock = secs(0.0035)
    place(out, 0, 1 - 2 * shock / shock[-1], 0.8)
    for at, gain, tau in [(0, 1, 0.007), (0.06, 0.5, 0.005), (0.14, 0.38, 0.004), (0.21, 0.22, 0.004)]:
        place(out, at, norm(hp(burst(rng, 0.06, tau), 700)), gain)
    tt = secs(0.55)
    rate = 2600 * np.exp(-tt / 0.07) + 120
    hits = (rng.random(len(tt)) < rate / SR) * rng.uniform(0.2, 1, len(tt)) * rng.choice([-1, 1], len(tt))
    tear = bp(signal.lfilter([1], [1, -0.5], hits) + 0.25 * noise(rng, len(tt)), 900, 9000) * np.exp(-tt / 0.12)
    place(out, 0.002, norm(tear), 0.7)
    tt = secs(1.4)
    boom = tone(34 + 85 * np.exp(-tt / 0.09)) * np.exp(-tt / 0.33) * attack(tt, 0.004)
    thud = lp(noise(rng, len(tt)), 240) * np.exp(-tt / 0.18)
    place(out, 0.003, norm(boom), 0.9)
    place(out, 0.003, norm(thud), 0.55)
    roll = np.abs(lp(noise(rng, n), 3.5))
    roll = 0.3 + 0.7 * roll / roll.max()
    swell = np.clip((t - 0.04) / 0.25, 0, 1) * np.exp(-np.maximum(0, t - 0.3) / 0.7)
    out += 0.7 * norm(lp(brown(rng, n), 170, 4) * roll * swell)
    for at, gain in [(0.45, 0.32), (0.85, 0.24), (1.3, 0.16)]:
        tt = secs(0.7)
        echo = lp(noise(rng, len(tt)), 400) * attack(tt, 0.03) * np.exp(-tt / 0.16)
        place(out, at + rng.uniform(-0.05, 0.05), norm(echo), gain)
    out = reverb(rng, out, 1.8, 0.45, 3000, 0.3)
    return finish(out, drive=1.5, fade_out=0.3)


# ---- The panther's rocks -----------------------------------------------------------------------

def rock_crumble(rng):
    """Rock cracking, then grinding and crumbling apart: a low rumble that shakes, a rough scrape,
    and a shower of stones (a few heavy chunks, many pebbles) thinning to a trickle, with a wash of
    the sea they fall into or rise out of. Its shape follows a sinking hex (MouseTrapIsland: it
    shakes 0.4 s, then falls) and fits the reef rising (MouseTrapMarks.ReefRiseTime) as well."""
    t = secs(1.8)
    n = len(t)
    out = np.zeros(n)
    snap = hp(burst(rng, 0.12, 0.004), 1500)
    knock = ring(rng, 0.12, rng.uniform(300, 900) * np.array([1, 1.53, 2.31]), [0.03, 0.022, 0.015], [1, 0.6, 0.4])
    place(out, 0, norm(snap), 0.55)
    place(out, 0, norm(knock), 0.6)
    shake = np.abs(lp(noise(rng, n), 14))
    shake = 0.45 + 0.55 * shake / shake.max()
    held = attack(t, 0.08) * np.where(t < 0.9, 1, np.exp(-(t - 0.9) / 0.3))
    out += 0.6 * norm(lp(brown(rng, n), 120, 4) * shake * held)
    rough = np.abs(lp(noise(rng, n), 35))
    rough = (rough / rough.max()) ** 1.5
    scrape = attack(t, 0.15) * np.where(t < 0.7, 1, np.exp(-(t - 0.7) / 0.25))
    out += 0.3 * norm(bp(noise(rng, n), 180, 750) * rough * scrape)
    debris = np.zeros(n)
    rate = lambda x: np.interp(x, [0, 0.3, 0.85, 1.2, 1.7], [40, 190, 170, 40, 8])
    for at in scatter(rng, rate, 1.55):
        # Heavy chunks early on; by the end only pebbles trickle down.
        size = rng.random() ** (2.2 + 4 * max(0.0, at - 0.8))
        fc = np.exp(np.log(2800) + (np.log(170) - np.log(2800)) * size) * rng.uniform(0.8, 1.25)
        tau = 0.005 + 0.06 * size
        length = min(tau * 6, 0.4)
        tt = secs(length)
        stone = ring(rng, length, fc * np.array([1, rng.uniform(1.4, 1.7), rng.uniform(2.2, 2.8)]),
                     [tau, tau * 0.7, tau * 0.5], [1, 0.5, 0.3])
        grit = bp(rng.standard_normal(len(tt)) * np.exp(-tt / (tau * 0.4)), fc * 0.6, fc * 1.8)
        gain = (0.1 + 0.9 * size) * rng.uniform(0.6, 1)
        place(debris, at, 0.6 * norm(stone) + 0.4 * norm(grit), gain)
        if size > 0.7:
            place(debris, at, np.sin(2 * np.pi * rng.uniform(65, 120) * tt) * np.exp(-tt / 0.07), gain * 0.8)
    out += 0.75 * norm(debris)
    out += 0.12 * norm(bp(noise(rng, n), 300, 1600) * np.exp(-((t - 0.85) / 0.35) ** 2))
    out = reverb(rng, out, 0.7, 0.18, 4000, 0.18)
    return finish(out, drive=1.4, fade_out=0.12)


# ---- The iguana's potion -----------------------------------------------------------------------

def potion_throw(rng):
    """A bottle tumbling end over end through the air (a whoosh on every half turn, the neck
    whistling, the potion sloshing inside), drifting down in pitch as it flies off, over the
    potion's flight (STRIKE_DELAY); the break takes over as it lands."""
    L = STRIKE_DELAY
    t = secs(L)
    n = len(t)
    spin = 9.0
    fc = 1500 * (800 / 1500) ** (t / L)
    turn = (0.5 + 0.5 * np.cos(2 * np.pi * spin * t)) ** 2
    whoosh = (0.25 + 0.75 * turn) * sweep(noise(rng, n), fc, 2.5)
    whistle = tone(fc * 1.3) * turn ** 3
    slosh = bp(noise(rng, n), 250, 900) * (0.5 + 0.5 * np.cos(2 * np.pi * spin * t + np.pi)) ** 4
    out = 0.7 * norm(whoosh) + 0.07 * norm(whistle) + 0.2 * norm(slosh)
    for at in (0.1, 0.29, 0.47, 0.62):
        place(out, at + rng.uniform(-0.02, 0.02), bubble(rng.uniform(260, 480), rng.uniform(0.015, 0.03), 0.8), 0.12)
    out *= attack(t, 0.05) * np.interp(t, [0, 0.25, L - 0.06, L], [1, 1, 0.55, 0])
    tt = secs(0.09)
    flick = sweep(noise(rng, len(tt)), 700 * 5 ** (tt / tt[-1]), 3) * np.sin(np.pi * tt / tt[-1]) ** 2
    place(out, 0, norm(flick), 0.45)
    return finish(out, drive=1.0, fade_out=0.03)


def potion_break(rng):
    """The bottle smashing: a thud and a bright crash, shards ringing and tinkling as they scatter
    and bounce, the sticky potion splatting out and bubbling."""
    t = secs(1.4)
    n = len(t)
    out = np.zeros(n)
    tt = secs(0.3)
    place(out, 0, tone(70 + 110 * np.exp(-tt / 0.02)) * np.exp(-tt / 0.05), 0.55)
    place(out, 0, norm(lp(noise(rng, len(tt)), 700) * np.exp(-tt / 0.025)), 0.4)
    tt = secs(0.5)
    crash = hp(noise(rng, len(tt)), 2500) * np.exp(-tt / 0.035) + 0.5 * bp(noise(rng, len(tt)), 4000, 11000) * np.exp(-tt / 0.11)
    place(out, 0.001, norm(crash), 0.8)
    for _ in range(80):
        at = rng.uniform(0, 0.035) if rng.random() < 0.55 else min(0.03 + rng.exponential(0.17), 1.0)
        level = (0.35 + 0.65 * rng.random()) * np.exp(-at / 0.35)
        f0 = np.exp(rng.uniform(np.log(2200), np.log(8000)))
        tau = rng.uniform(0.02, 0.16)
        ratios = np.array([1, rng.uniform(1.55, 1.65), rng.uniform(2.25, 2.45), rng.uniform(3.0, 3.4)])
        shard = ring(rng, min(tau * 5, 0.8), f0 * ratios, tau * 0.85 ** np.arange(4), [1, 0.6, 0.35, 0.2])
        place(out, at, norm(shard), 0.45 * level)
        place(out, at, norm(hp(burst(rng, 0.006, 0.0008), 4000)), 0.15 * level)
    tt = secs(0.6)
    splat = bp(noise(rng, len(tt)), 250, 1800) * attack(tt, 0.003) * np.exp(-tt / 0.08)
    spread = lp(noise(rng, len(tt)), 900) * np.sin(np.pi * np.clip(tt / 0.45, 0, 1)) ** 2
    place(out, 0.003, norm(splat), 0.6)
    place(out, 0.02, norm(spread), 0.2)
    for _ in range(12):
        at = rng.uniform(0.03, 0.7)
        place(out, at, bubble(rng.uniform(300, 1000), rng.uniform(0.012, 0.035), rng.uniform(0.3, 1.0)),
              0.22 * np.exp(-at / 0.5))
    out = reverb(rng, out, 0.8, 0.2, 6000, 0.15)
    return finish(out, drive=1.8, fade_out=0.15)


# ---- The orca's wind ---------------------------------------------------------------------------

def orca_wind(rng, peak=0.5, top=1600.0):
    """A gust of wind whooshing past: air through a resonant band that sweeps up to top as it
    swells to its peak and falls away after, an airy shimmer above it and a low rush under it."""
    t = secs(1.5)
    n = len(t)
    x = t / peak
    swell = x ** 2.5 * np.exp(2.5 * (1 - x))
    bell = np.exp(-((t - peak) / 0.33) ** 2)
    fc = 260 * (top / 260) ** bell
    body = sweep(pink(rng, n), fc, 1 + 1.6 * bell)
    air = sweep(noise(rng, n), fc * 2.4, 1.2)
    gusts = lp(noise(rng, n), 6)
    gusts = 1 + 0.3 * gusts / np.max(np.abs(gusts))
    rush = lp(noise(rng, n), 260) * np.exp(-((t - peak * 1.1) / 0.45) ** 2)
    out = (0.8 * norm(body) + 0.25 * norm(air)) * swell * gusts + 0.35 * norm(rush)
    out = reverb(rng, out, 1.0, 0.3, 5000, 0.2)
    return finish(out, drive=1.1, fade_out=0.15)


CLIPS = {
    "MouseTrapLightningCharge": lambda: lightning_charge(np.random.default_rng(101)),
    "MouseTrapLightningStrike": lambda: lightning_strike(np.random.default_rng(202)),
    "MouseTrapRockCrumble1": lambda: rock_crumble(np.random.default_rng(301)),
    "MouseTrapRockCrumble2": lambda: rock_crumble(np.random.default_rng(302)),
    "MouseTrapRockCrumble3": lambda: rock_crumble(np.random.default_rng(303)),
    "MouseTrapPotionThrow": lambda: potion_throw(np.random.default_rng(401)),
    "MouseTrapPotionBreak": lambda: potion_break(np.random.default_rng(402)),
    "MouseTrapOrcaWind1": lambda: orca_wind(np.random.default_rng(501), 0.5, 1600.0),
    "MouseTrapOrcaWind2": lambda: orca_wind(np.random.default_rng(502), 0.42, 1350.0),
}


def write(path, x):
    pcm = np.round(np.clip(x, -1, 1) * 8388607).astype("<i4")
    frames = pcm.view(np.uint8).reshape(-1, 4)[:, :3].tobytes()
    with wave.open(path, "wb") as out:
        out.setnchannels(1)
        out.setsampwidth(3)
        out.setframerate(SR)
        out.writeframes(frames)


def plot(directory, rendered):
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    fig, axes = plt.subplots(len(rendered), 2, figsize=(14, 2.1 * len(rendered)),
                             gridspec_kw={"width_ratios": [1, 1.4]})
    for row, (name, x) in zip(axes, rendered.items()):
        t = np.arange(len(x)) / SR
        row[0].plot(t, x, linewidth=0.4)
        row[0].set_ylim(-1, 1)
        row[0].set_title(name, fontsize=8)
        row[1].specgram(x, NFFT=1024, Fs=SR, noverlap=768, cmap="magma", vmin=-130)
        row[1].set_ylim(0, 12000)
    fig.tight_layout()
    path = os.path.join(directory, "boss_sfx.png")
    fig.savefig(path, dpi=80)
    print("plot", path)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--plot", metavar="DIR", help="also draw the clips into DIR/boss_sfx.png")
    parser.add_argument("--out", default=OUT, help="where the WAVs go (default: Assets/Resources/Sfx)")
    args = parser.parse_args()
    os.makedirs(args.out, exist_ok=True)
    rendered = {}
    for name, make in CLIPS.items():
        x = make()
        rendered[name] = x
        write(os.path.join(args.out, name + ".wav"), x)
        print(f"{name}.wav  {len(x) / SR:.2f} s  rms {20 * np.log10(np.sqrt(np.mean(x ** 2))):.1f} dBFS")
    if args.plot:
        plot(args.plot, rendered)


if __name__ == "__main__":
    main()
