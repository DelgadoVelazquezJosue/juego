"""
Procedural music and ambience of Awakened Warrior (decision P52, GDD "música y ambiente", task 10): three loops of
music (exploration, combat, a boss) and three loops of ambience (wind for the fields, fire for the village, a distant
battle for the capital). Synthesized from sines, plucked strings (Karplus-Strong), a breathy flute, noise and drum hits,
so they carry no third-party license (CC0, the project's own).

    python synth_music.py <output folder>

Writes 16-bit mono WAV at 22.05 kHz, each a seamless loop (its end crossfades into its start):
Exploracion.wav, Combate.wav, Jefe.wav, Viento.wav, Fuego.wav, Batalla.wav, and since P53 Madera.wav (the creaking
wood of the settlement's ruins, with its own random generator: the other files come out the same as before) and since
2026-11-17 Lluvia.wav (rain on the capital's roofs at night, GDD §22, also with its own generator). Since 2026-12-02
Huida.wav (the suspense of level 2's escape) and Horagai.wav (the war horn, a one-shot and not a loop), each with its
own generator.
A second argument names the only file to write (python synth_music.py <folder> Lluvia.wav).
Loudness: each file is scaled to an RMS of about -18 dBFS (roughly -16 LUFS for this material; not measured with a meter).
Needs numpy and scipy.
"""
import os
import sys
import wave

import numpy as np
from scipy.signal import butter, sosfilt

RATE = 22050
rng = np.random.default_rng(52)


def lowpass(x, hi, order=2):
    sos = butter(order, hi / (RATE / 2), btype="low", output="sos")
    return sosfilt(sos, x)


def band(x, lo, hi, order=2):
    sos = butter(order, [lo / (RATE / 2), hi / (RATE / 2)], btype="band", output="sos")
    return sosfilt(sos, x)


def hz(midi):
    return 440.0 * 2.0 ** ((midi - 69) / 12.0)


def pluck(freq, seconds, damping=0.995, brightness=0.5):
    """Karplus-Strong string: noise circling a delay line that loses its highs (a koto or shamisen-like plucked tone)."""
    n = int(seconds * RATE)
    period = max(2, int(RATE / freq))
    buf = lowpass(rng.uniform(-1, 1, period), 1500 + 5000 * brightness, 2)
    out = np.zeros(n)
    for i in range(n):
        out[i] = buf[i % period]
        buf[i % period] = damping * 0.5 * (buf[i % period] + buf[(i + 1) % period])
    return out


def env(n, attack, decay):
    t = np.arange(n) / RATE
    return np.minimum(t / max(attack, 1e-4), 1.0) * np.exp(-t / max(decay, 1e-4))


def flute(freq, seconds):
    """A breathy flute: a sine with a slow vibrato, a soft second harmonic and band-passed breath noise, slow attack."""
    n = int(seconds * RATE)
    t = np.arange(n) / RATE
    vibrato = 1.0 + 0.006 * np.sin(2 * np.pi * 5.0 * t) * np.minimum(t / 0.6, 1.0)
    phase = 2 * np.pi * np.cumsum(freq * vibrato) / RATE
    tone = np.sin(phase) + 0.18 * np.sin(2 * phase)
    breath = band(rng.uniform(-1, 1, n), freq * 0.8, min(freq * 3.0, RATE / 2 - 100), 2)
    shape = np.minimum(t / 0.18, 1.0) * np.minimum((seconds - t) / 0.25, 1.0)
    return (tone + 0.35 * breath) * np.clip(shape, 0.0, 1.0)


def kick(seconds=0.25):
    """A low drum: a sine that falls from 110 Hz to 40 Hz with a fast decay."""
    n = int(seconds * RATE)
    t = np.arange(n) / RATE
    f = 40 + 70 * np.exp(-t * 28)
    return np.sin(2 * np.pi * np.cumsum(f) / RATE) * np.exp(-t * 11)


def taiko(seconds=0.5):
    """A taiko-like hit: a low body with a short noise attack, filtered."""
    n = int(seconds * RATE)
    t = np.arange(n) / RATE
    body = np.sin(2 * np.pi * 96 * t) * np.exp(-t * 7)
    noise = lowpass(rng.uniform(-1, 1, n), 2500, 2) * np.exp(-t * 60)
    return 0.8 * body + 0.4 * noise


def hat(seconds=0.06):
    n = int(seconds * RATE)
    t = np.arange(n) / RATE
    return band(rng.uniform(-1, 1, n), 6000, 9000, 2) * np.exp(-t * 90)


def place(out, sample, start_s):
    i = int(start_s * RATE)
    if i >= len(out):
        return
    end = min(len(out), i + len(sample))
    out[i:end] += sample[: end - i]


def loop(x, seconds_fade=1.2):
    """Makes x a seamless loop: its last fade-in overlaps its beginning, so the wrap has no seam."""
    f = int(seconds_fade * RATE)
    out = x[:-f].copy()
    ramp = np.linspace(0.0, 1.0, f)
    out[:f] = out[:f] * ramp + x[-f:] * (1 - ramp)
    return out


def normalize(x, rms_db=-18.0):
    rms = np.sqrt(np.mean(x ** 2)) + 1e-9
    x = x * (10 ** (rms_db / 20) / rms)
    peak = np.max(np.abs(x))
    if peak > 0.95:
        x = x * (0.95 / peak)
    return x


# ─── Music ───────────────────────────────────────────────────────────────────────

def exploration(seconds=32.0):
    """D minor pentatonic, 72 BPM: a soft pad under a plucked melody that answers itself over eight bars."""
    n = int(seconds * RATE)
    out = np.zeros(n)
    beat = 60.0 / 72.0
    scale = [50, 53, 55, 57, 60, 62, 65, 67]  # D F G A C D F G: the minor pentatonic over two octaves (the second pass climbs two steps)
    melody = [(2, 1), (3, 1), (4, 2), (3, 1), (1, 1), (2, 2), (0, 1), (2, 1), (4, 2), (5, 1), (4, 1), (3, 2), (2, 1), (1, 1), (0, 2), (1, 2)]
    t, i = 0.0, 0
    while t < seconds - 2 * beat:
        step, dur = melody[i % len(melody)]
        note = hz(scale[step + (2 if (i // len(melody)) % 2 else 0)])
        place(out, 0.35 * pluck(note, dur * beat * 1.2, 0.996, 0.4), t)
        t += dur * beat
        i += 1
    tt = np.arange(n) / RATE
    pad = sum(np.sin(2 * np.pi * hz(m) * tt + k) for k, m in enumerate([38, 45, 50]))
    out += 0.12 * pad * (0.75 + 0.25 * np.sin(2 * np.pi * tt / 8.0))
    # A breathy flute (shakuhachi-like) answers the strings every other phrase: long notes, high in the scale
    phrase = [(5, 3.0), (4, 1.0), (3, 4.0), (6, 3.0), (5, 1.0), (4, 4.0)]
    t, i = 4 * beat, 0
    while t < seconds - 6 * beat:
        step, dur = phrase[i % len(phrase)]
        place(out, 0.1 * flute(hz(scale[step] + 12), dur * beat), t)
        t += dur * beat
        i += 1
        if i % 3 == 0:
            t += 4 * beat  # a rest between the flute's phrases
    return normalize(loop(out))


def combat(seconds=24.0):
    """A minor, 120 BPM: a taiko and a kick on the beat, a plucked ostinato in eighths and a hat on the offbeats."""
    n = int(seconds * RATE)
    out = np.zeros(n)
    beat = 60.0 / 120.0
    k, tk, h = kick(), taiko(), hat()
    step = 0
    t = 0.0
    while t < seconds - 2 * beat:
        place(out, 0.7 * k, t)
        if step % 2 == 1:
            place(out, 0.35 * tk, t)
        place(out, 0.15 * h, t + beat / 2)
        t += beat
        step += 1
    ostinato = [57, 60, 64, 57, 62, 65, 64, 60]  # A C E A D F E C
    t, i = 0.0, 0
    while t < seconds - 2 * beat:
        place(out, 0.22 * pluck(hz(ostinato[i % len(ostinato)]), 0.35, 0.993, 0.6), t)
        t += beat / 2
        i += 1
    return normalize(loop(out))


def boss(seconds=20.0):
    """D phrygian at 96 BPM: a low drone, heavy drums on every beat and a dissonant brass-like motif rising over them."""
    n = int(seconds * RATE)
    out = np.zeros(n)
    beat = 60.0 / 96.0
    heavy = kick(0.35) * 1.2
    t, step = 0.0, 0
    while t < seconds - 2 * beat:
        place(out, heavy, t)
        if step % 4 == 2:
            place(out, 0.5 * taiko(0.7), t)
        t += beat
        step += 1
    tt = np.arange(n) / RATE
    drone = sum(np.sin(2 * np.pi * hz(m) * tt + k) for k, m in enumerate([26, 33, 38]))
    out += 0.2 * drone
    brass = np.zeros(n)
    motif = [62, 63, 69, 62, 60, 63]  # D Eb A D C Eb
    t, i = 0.0, 0
    while t < seconds - 2 * beat:
        note = hz(motif[i % len(motif)])
        d = 2 * beat
        seg = int(d * RATE)
        ts = np.arange(seg) / RATE
        saw = sum(np.sin(2 * np.pi * note * h * ts) / h for h in range(1, 8))
        seg_env = np.minimum(ts / 0.08, 1.0) * np.exp(-ts / 1.4)
        place(brass, 0.12 * lowpass(saw, 900, 2) * seg_env, t)
        t += d
        i += 1
    out += brass
    return normalize(loop(out))


# ─── Ambience ────────────────────────────────────────────────────────────────────

def wind(n, low, high, gust_seconds):
    base = band(rng.uniform(-1, 1, n), low, high, 2)
    t = np.arange(n) / RATE
    gust = 0.6 + 0.4 * np.sin(2 * np.pi * t / gust_seconds + rng.uniform(0, 6))
    return base * gust


def fields_ambience(seconds=24.0):
    """Wind over the rice and the grass, and birds: short sweeps at random moments."""
    n = int(seconds * RATE)
    out = 0.35 * wind(n, 180, 900, 7.0)
    t = 0.0
    while t < seconds - 1.0:
        for _ in range(int(rng.integers(2, 5))):
            f0 = rng.uniform(2200, 3400)
            d = rng.uniform(0.05, 0.12)
            ts = np.arange(int(d * RATE)) / RATE
            chirp = np.sin(2 * np.pi * (f0 + 900 * ts / d) * ts) * np.exp(-ts * 30)
            place(out, 0.05 * chirp, t + rng.uniform(0, 0.3))
            t += d + rng.uniform(0.08, 0.2)
        t += rng.uniform(1.0, 3.0)
    return normalize(loop(out))


def village_ambience(seconds=24.0):
    """Fire crackling in the ruins and a low wind through the broken roofs."""
    n = int(seconds * RATE)
    out = 0.25 * wind(n, 90, 500, 9.0)
    crackle = np.zeros(n)
    for _ in range(int(seconds * 60)):
        pos = rng.integers(0, n - 200)
        amp = rng.uniform(0.05, 0.25)
        click = rng.uniform(-1, 1, 120) * np.exp(-np.arange(120) / 12.0)
        crackle[pos:pos + 120] += amp * click
    out += lowpass(crackle, 4000, 2)
    return normalize(loop(out))


def capital_ambience(seconds=24.0):
    """A distant battle beyond the walls: cold wind, war drums far away, the clash of steel muffled by the distance and
    the murmur of a crowd of soldiers, all low-passed as if heard from across the city."""
    n = int(seconds * RATE)
    out = 0.3 * wind(n, 60, 380, 11.0)
    # The crowd: low noise that swells and falls
    t_all = np.arange(n) / RATE
    swell = 0.5 + 0.5 * np.sin(2 * np.pi * t_all / 6.0 + 1.3) * np.sin(2 * np.pi * t_all / 13.0)
    out += 0.12 * band(rng.uniform(-1, 1, n), 200, 700, 2) * swell
    # War drums: a slow, uneven beat
    t = 0.4
    while t < seconds - 1.0:
        place(out, 0.35 * taiko(0.6), t)
        t += rng.choice([0.75, 0.75, 1.5])
    # Steel on steel, far away: short metallic rings at random moments
    t = 0.8
    while t < seconds - 1.0:
        f0 = rng.uniform(1800, 2600)
        ts = np.arange(int(0.35 * RATE)) / RATE
        ring = (np.sin(2 * np.pi * f0 * ts) + 0.6 * np.sin(2 * np.pi * f0 * 1.47 * ts)) * np.exp(-ts * 14)
        place(out, 0.05 * ring, t)
        t += rng.uniform(0.3, 1.6)
    return normalize(loop(lowpass(out, 2200, 2)))


def wood_creaks(seconds=20.0):
    """Wood creaking in the ruins (P53): beams under their own weight, slow groans of friction (a buzzing tone that
    bends in pitch) at irregular moments, a few short cracks, and a faint low wind through the broken roofs."""
    r = np.random.default_rng(53)
    n = int(seconds * RATE)
    out = 0.12 * band(r.uniform(-1, 1, n), 70, 400, 2)
    t = 0.5
    while t < seconds - 2.0:
        d = r.uniform(0.4, 1.3)
        m = int(d * RATE)
        ts = np.arange(m) / RATE
        f = r.uniform(70, 160) * (1 + r.uniform(-0.35, 0.35) * ts / d)
        phase = 2 * np.pi * np.cumsum(f) / RATE
        # Stick-slip friction: a sawtooth whose amplitude stutters
        saw = 2 * (phase / (2 * np.pi) % 1.0) - 1
        stutter = 0.5 + 0.5 * np.sign(np.sin(2 * np.pi * r.uniform(9, 22) * ts))
        shape = np.sin(np.pi * ts / d) ** 0.7
        groan = band(saw * stutter * shape, 120, 1600, 2)
        place(out, r.uniform(0.25, 0.5) * groan, t)
        if r.uniform() < 0.3:
            k = int(0.05 * RATE)
            crack = r.uniform(-1, 1, k) * np.exp(-np.arange(k) / (0.008 * RATE))
            place(out, 0.5 * lowpass(crack, 3000, 2), t + d * r.uniform(0.2, 0.9))
        t += d + r.uniform(1.0, 3.5)
    return normalize(loop(out))


def rain(seconds=20.0):
    """Rain at night on tiled roofs and stone (2026-11-17, GDD §22 lists rain in the ambience): a steady hiss of many
    drops (band noise), a softer low wash, thousands of tiny drop ticks and, now and then, a heavier drip from an eave."""
    r = np.random.default_rng(54)
    n = int(seconds * RATE)
    t_all = np.arange(n) / RATE
    swell = 0.85 + 0.15 * np.sin(2 * np.pi * t_all / 9.0 + 0.7)
    out = 0.45 * band(r.uniform(-1, 1, n), 1200, 6500, 2) * swell
    out += 0.25 * band(r.uniform(-1, 1, n), 150, 900, 2)
    ticks = np.zeros(n)
    k = 60
    shape = np.exp(-np.arange(k) / 6.0)
    for _ in range(int(seconds * 400)):
        pos = r.integers(0, n - k)
        ticks[pos:pos + k] += r.uniform(0.03, 0.15) * r.uniform(-1, 1, k) * shape
    out += band(ticks, 2000, 8000, 2)
    t = 0.3
    while t < seconds - 1.0:
        m = int(0.12 * RATE)
        ts = np.arange(m) / RATE
        f0 = r.uniform(700, 1300)
        drip = np.sin(2 * np.pi * f0 * (1 + 2.5 * ts) * ts) * np.exp(-ts * 40)
        place(out, r.uniform(0.08, 0.18) * drip, t)
        t += r.uniform(0.4, 2.2)
    return normalize(loop(out))


# ─── The escape of level 2 (2026-12-02) ──────────────────────────────────────────

def shakuhachi(freq, seconds, r):
    """A shakuhachi-like breath: the flute's tone sliding up a semitone into the note (meri), with more breath."""
    n = int(seconds * RATE)
    t = np.arange(n) / RATE
    bend = 2.0 ** (-(1.0 - np.minimum(t / 0.45, 1.0)) / 12.0)
    vibrato = 1.0 + 0.008 * np.sin(2 * np.pi * 4.6 * t) * np.clip((t - 0.6) / 0.8, 0.0, 1.0)
    phase = 2 * np.pi * np.cumsum(freq * bend * vibrato) / RATE
    tone = np.sin(phase) + 0.22 * np.sin(2 * phase) + 0.06 * np.sin(3 * phase)
    breath = band(r.uniform(-1, 1, n), freq * 0.7, min(freq * 4.0, RATE / 2 - 100), 2)
    shape = np.minimum(t / 0.3, 1.0) * np.minimum((seconds - t) / 0.6, 1.0)
    return (tone + 0.6 * breath) * np.clip(shape, 0.0, 1.0)


def escape(seconds=32.0):
    """The flight from the falling mountain (2026-12-02, Axel: "una música de suspenso de fondo como indicando que tienes
    que escapar, manteniendo el estilo oriental"): E miyako-bushi (E F A B C) at 120 BPM. A low drone that swells, a
    taiko heartbeat (ta-dum) on every beat, the odaiko every two bars, the wooden hyoshigi on the last offbeat, a
    shamisen ostinato grinding on the half step E-F, a koto tremolo rising every four bars and a shakuhachi crying over
    it. Its own random generator, so the other files come out the same."""
    r = np.random.default_rng(57)
    total = seconds + 1.2   # the loop's crossfade eats 1.2 s: the loop lasts exactly 16 bars
    n = int(total * RATE)
    out = np.zeros(n)
    beat = 0.5
    tt = np.arange(n) / RATE
    swell = 0.75 + 0.25 * np.sin(2 * np.pi * tt / (8 * beat * 4))
    out += 0.16 * swell * (np.sin(2 * np.pi * hz(28) * tt) + 0.7 * np.sin(2 * np.pi * hz(35) * tt + 1.3))
    out += 0.05 * lowpass(r.uniform(-1, 1, n), 120, 2)

    def taiko_hit(seconds_long, pitch):
        m = int(seconds_long * RATE)
        ts = np.arange(m) / RATE
        body = np.sin(2 * np.pi * np.cumsum(pitch * (1 + 0.6 * np.exp(-ts * 30))) / RATE) * np.exp(-ts * 6)
        skin = lowpass(r.uniform(-1, 1, m), 1800, 2) * np.exp(-ts * 70)
        return 0.9 * body + 0.35 * skin

    lub, dub, odaiko = taiko_hit(0.5, 82), taiko_hit(0.4, 96), taiko_hit(1.4, 48)
    m = int(0.05 * RATE)
    clack = band(r.uniform(-1, 1, m), 1400, 3200, 2) * np.exp(-np.arange(m) / RATE * 110)
    for b in range(int(seconds / beat)):
        t = b * beat
        place(out, 0.55 * lub, t)
        place(out, 0.35 * dub, t + 0.16)
        if b % 8 == 0:
            place(out, 0.9 * odaiko, t)
        if b % 4 == 3:
            place(out, 0.5 * clack, t + beat * 0.5)

    ostinato = [52, 52, 53, 52, 47, 52, 60, 59]   # E E F E B E C B
    for i in range(int(seconds / (beat / 2))):
        note = ostinato[i % len(ostinato)]
        place(out, 0.16 * pluck(hz(note), 0.4, damping=0.985, brightness=0.75), i * beat / 2)

    for bar in range(0, int(seconds / (4 * beat)), 4):   # every four bars, two bars of tremolo rising in loudness
        start = (bar + 2) * 4 * beat
        note = [71, 72, 71, 76][(bar // 4) % 4]   # B C B E
        k = 0
        while k * 0.0625 < 8 * beat:
            place(out, 0.05 * (0.3 + 0.7 * k * 0.0625 / (8 * beat)) * pluck(hz(note), 0.18, damping=0.98, brightness=0.9), start + k * 0.0625)
            k += 1

    phrases = [(76, 3.0), (77, 2.0), (71, 3.5), (72, 2.5)]   # E F B C, each after a silence
    t = 2 * beat
    for i in range(int(seconds / 8.0)):
        note, d = phrases[i % len(phrases)]
        place(out, 0.11 * shakuhachi(hz(note), d, r), t)
        t += 8.0
    return normalize(loop(out))


def horagai(seconds=7.0):
    """The war horn (2026-12-02, Axel: "que suene como una trompeta de guerra", in the oriental style): a horagai, the
    conch shell blown by the samurai to call to battle. A short call and a long one: a rough reedy tone (many harmonics
    through two formants) that slides up into its pitch and wavers, breath noise, and the mountains' echo. A one-shot,
    not a loop. Its own random generator."""
    r = np.random.default_rng(56)
    n = int(seconds * RATE)
    out = np.zeros(n)
    f0 = hz(55)   # G3
    for start, d, rise in ((0.1, 1.3, 0.94), (1.75, 3.1, 1.0)):
        m = int(d * RATE)
        t = np.arange(m) / RATE
        glide = 0.86 + (rise - 0.86) * (1 - np.exp(-t * 7))
        waver = 1 + 0.006 * np.sin(2 * np.pi * 5.2 * t) + 0.003 * np.sin(2 * np.pi * 1.3 * t + 0.4)
        phase = 2 * np.pi * np.cumsum(f0 * glide * waver) / RATE
        tone = sum(np.sin(h * phase) / h ** 0.85 for h in range(1, 14))
        tone = band(tone, 300, 950, 2) + 0.55 * band(tone, 1050, 1900, 2) + 0.25 * lowpass(tone, 300, 2)
        tone *= 1 + 0.12 * np.sin(2 * np.pi * 27 * t)   # the growl of the lips in the shell
        breath = band(r.uniform(-1, 1, m), 500, 2600, 2)
        shape = np.minimum(t / 0.14, 1.0) * np.minimum((d - t) / 0.4, 1.0) * (0.85 + 0.15 * np.minimum(t / 0.8, 1.0))
        place(out, (tone + 0.12 * breath) * np.clip(shape, 0.0, 1.0), start)
    dry = out.copy()
    for delay, gain in ((0.42, 0.32), (0.86, 0.18), (1.33, 0.09)):
        k = int(delay * RATE)
        out[k:] += gain * lowpass(dry, 1600, 2)[: n - k]
    fade = int(0.8 * RATE)
    out[-fade:] *= np.linspace(1.0, 0.0, fade)
    return normalize(out, -15.0)


# ─── Output ──────────────────────────────────────────────────────────────────────

def write(path, data):
    pcm = (np.clip(data, -1, 1) * 32767).astype("<i2")
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(pcm.tobytes())


def main(out, only=None):
    os.makedirs(out, exist_ok=True)
    tracks = {
        "Exploracion.wav": exploration,
        "Combate.wav": combat,
        "Jefe.wav": boss,
        "Viento.wav": fields_ambience,
        "Fuego.wav": village_ambience,
        "Batalla.wav": capital_ambience,
        "Madera.wav": wood_creaks,
        "Lluvia.wav": rain,
        "Huida.wav": escape,
        "Horagai.wav": horagai,
    }
    for name, make in tracks.items():
        if only and name != only:
            continue
        path = os.path.join(out, name)
        write(path, make())
        print("escrito", path)


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else ".", sys.argv[2] if len(sys.argv) > 2 else None)
