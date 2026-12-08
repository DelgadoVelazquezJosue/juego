"""
Procedural sounds of Awakened Warrior that no free library had (decision P41, 2026-10-12):
the yumi's draw and release (2026-11-29), the labored breathing of a badly hurt player and (P46) the slide on dirt and gravel. Synthesized from noise and a
plucked string (Karplus-Strong), so they carry no third-party license (CC0, the project's own).

    python synth_sfx.py <output folder>

Writes 16-bit mono WAV at 44.1 kHz: yumi_release_1..3.wav, yumi_draw_1..3.wav, breath_labored.wav and slide_dirt_1..2.wav (seamless
loops). The repo keeps the OGG versions of the first ones (converted with the same trim and normalization as the
libraries) and the slide's WAV as written (Unity compresses it on import).
Needs numpy and scipy.
"""
import sys
import wave

import numpy as np
from scipy.signal import butter, sosfilt

RATE = 44100
rng = np.random.default_rng(12)


def band(x, lo, hi, order=4):
    sos = butter(order, [lo / (RATE / 2), hi / (RATE / 2)], btype="band", output="sos")
    return sosfilt(sos, x)


def lowpass(x, hi, order=4):
    sos = butter(order, hi / (RATE / 2), btype="low", output="sos")
    return sosfilt(sos, x)


def pluck(freq, seconds, damping=0.996, brightness=0.5):
    """Karplus-Strong string: a burst of noise circulating in a delay line that loses its highs."""
    n = int(seconds * RATE)
    period = int(RATE / freq)
    buf = rng.uniform(-1, 1, period)
    buf = lowpass(buf, 2000 + 6000 * brightness, 2)
    out = np.zeros(n)
    for i in range(n):
        j = i % period
        out[i] = buf[j]
        buf[j] = damping * 0.5 * (buf[j] + buf[(j + 1) % period])
    return out


def env(n, attack, decay):
    t = np.arange(n) / RATE
    a = np.clip(t / max(attack, 1e-4), 0, 1)
    return a * np.exp(-np.maximum(t - attack, 0) / decay)


def highpass(x, lo, order=4):
    sos = butter(order, lo / (RATE / 2), btype="high", output="sos")
    return sosfilt(sos, x)


def yumi_release(freq, seed):
    """
    The release of a Japanese yumi (2026-11-29, replaces bow_release: its low thump of the limbs sounded like a
    shot). In kyudo the string's sound at the release is the tsurune: the string, freed, strikes the top of the
    bamboo bow and rings clear and high, and the bow turns in the hand (yugaeri). Here: the string's clean ring
    (Karplus-Strong, bright and long), a high partial that sings over it, the dry knock of the string on the bamboo
    (a short wooden resonance, no low end), and the feathers of the arrow leaving, soft. Nothing under 180 Hz.
    """
    global rng
    rng = np.random.default_rng(seed)
    seconds = 0.9
    n = int(seconds * RATE)
    t = np.arange(n) / RATE
    string = pluck(freq, seconds, damping=0.9986, brightness=0.8) * env(n, 0.001, 0.28)
    # The ring that names the sound: a high partial with the slight fall in pitch of a string settling
    f2 = freq * 7.1
    sing = np.sin(2 * np.pi * (f2 * t - 0.012 * f2 * 0.15 * (1 - np.exp(-t / 0.15)))) * env(n, 0.002, 0.22)
    # The string striking the bamboo: a dry "tok", a short resonance around 1.1 kHz
    knock = band(rng.standard_normal(n), 850, 1500, 2) * env(n, 0.0004, 0.014)
    tick = band(rng.standard_normal(n), 3000, 9000, 2) * env(n, 0.0002, 0.004)
    # The ya's feathers leaving the bow: a soft, brief breath of air
    feathers = band(rng.standard_normal(n), 700, 2600) * env(n, 0.02, 0.09)
    mix = 0.85 * string + 0.12 * sing + 0.55 * knock + 0.3 * tick + 0.12 * feathers
    mix = highpass(mix, 180)
    fade = np.clip((seconds - t) / 0.08, 0, 1)
    mix *= fade
    return mix / np.max(np.abs(mix)) * 0.9


def yumi_draw(seconds, seed):
    """
    Drawing a yumi (2026-11-29): the bamboo and its glued strips creaking under the load (stick-slip: grains of
    friction, ever closer together as the draw deepens, each ringing the wood briefly) and the deerskin glove
    (yugake) holding the string, a faint rub. Quiet and dry, a slow swell to full draw.
    """
    global rng
    rng = np.random.default_rng(seed)
    n = int(seconds * RATE)
    t = np.arange(n) / RATE
    grains = np.zeros(n)
    at = 0.04
    while at < seconds - 0.05:
        k = int(at * RATE)
        grains[k] += rng.uniform(0.4, 1.0) * (0.5 + 0.5 * at / seconds)
        rate = 18 + 55 * (at / seconds) ** 1.5
        at += rng.exponential(1 / rate)
    wood = band(grains, 450, 1100, 2) + 0.5 * band(grains, 1700, 2600, 2)
    wood = sosfilt(butter(2, [560 / (RATE / 2), 760 / (RATE / 2)], btype="band", output="sos"), wood) * 3 + wood
    glove = band(rng.standard_normal(n), 1400, 5000) * (0.2 + 0.8 * t / seconds) * 0.05
    swell = np.clip(t / (seconds * 0.6), 0, 1) ** 0.7
    fade = np.clip((seconds - t) / 0.06, 0, 1)
    mix = highpass((wood * 0.9 + glove) * swell * fade, 200)
    return mix / np.max(np.abs(mix)) * 0.8


def breath(seconds_in, seconds_out, pause, seed):
    """One labored breath: a hoarse inhale and a heavier exhale through the mouth (unvoiced)."""
    global rng
    rng = np.random.default_rng(seed)
    parts = []
    n_in = int(seconds_in * RATE)
    noise = rng.standard_normal(n_in)
    inhale = 0.6 * band(noise, 700, 2600) + 0.4 * band(noise, 1600, 3400)
    shape = np.sin(np.linspace(0, np.pi, n_in)) ** 1.6
    parts.append(inhale * shape * 0.55)
    parts.append(np.zeros(int(0.06 * RATE)))
    n_out = int(seconds_out * RATE)
    noise = rng.standard_normal(n_out)
    exhale = 0.7 * band(noise, 400, 1800) + 0.3 * band(noise, 1800, 3000)
    x = np.linspace(0, 1, n_out)
    shape = np.clip(x / 0.12, 0, 1) * np.exp(-x * 2.4) * (1 - x) ** 0.5
    parts.append(exhale * shape)
    parts.append(np.zeros(int(pause * RATE)))
    return np.concatenate(parts)


def dirt_slide(seconds, seed):
    """
    A body sliding on packed dirt and gravel (P46): broad friction noise of the clothes and the body on the ground,
    wavering with its unevenness; small stones ticking and rolling (short bright grains at random); and the
    weight's low rumble. A seamless loop: its last 0.15 s are crossfaded into its start.
    """
    global rng
    rng = np.random.default_rng(seed)
    xf = int(0.15 * RATE)
    n = int(seconds * RATE) + xf
    t = np.arange(n) / RATE
    friction = band(rng.standard_normal(n), 180, 2200)
    wobble = 0.75 + 0.25 * np.sin(2 * np.pi * (1.3 * t + rng.uniform())) * (0.6 + 0.4 * np.sin(2 * np.pi * 0.37 * t))
    friction *= wobble
    grains = np.zeros(n)
    for _ in range(int(seconds * 90)):
        i = int(rng.integers(0, n - 400))
        length = int(rng.integers(60, 300))
        grain = band(rng.standard_normal(length + 64), 1800, 7000, 2)[64:]
        grains[i:i + length] += grain * np.exp(-np.arange(length) / (length / 4)) * rng.uniform(0.2, 1.0)
    rumble = lowpass(rng.standard_normal(n), 140) * 3
    mix = friction + grains * 0.35 + rumble * 0.5
    body = mix[:n - xf].copy()
    fade = np.linspace(0, 1, xf)
    body[:xf] = body[:xf] * fade + mix[n - xf:] * (1 - fade)
    return body / np.max(np.abs(body)) * 0.8


def write(path, data):
    data = np.clip(data, -1, 1)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes((data * 32767).astype(np.int16).tobytes())


def main(out):
    # The yumi (2026-11-29): three releases and three draws, a little different each
    for i, (freq, seed) in enumerate([(262, 1), (277, 2), (247, 3)], 1):
        write(f"{out}/yumi_release_{i}.wav", yumi_release(freq, seed))
    for i, (seconds, seed) in enumerate([(0.9, 31), (1.0, 32), (0.85, 33)], 1):
        write(f"{out}/yumi_draw_{i}.wav", yumi_draw(seconds, seed))
    # Two breaths of a slightly different length make a loop of ~2.3 s that does not sound mechanical
    loop = np.concatenate([breath(0.36, 0.52, 0.22, 7), breath(0.32, 0.58, 0.26, 8)])
    write(f"{out}/breath_labored.wav", loop / np.max(np.abs(loop)) * 0.8)
    # The slide on dirt and gravel (P46): two loops of a different length, so two slides do not sound the same
    write(f"{out}/slide_dirt_1.wav", dirt_slide(1.6, 21))
    write(f"{out}/slide_dirt_2.wav", dirt_slide(1.9, 22))


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else ".")
