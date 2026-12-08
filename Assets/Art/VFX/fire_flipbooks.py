"""Generates the fire's flipbooks (2026-11-20): Fuego_Flipbook.png (8x8 frames of a flame's life: born compact and
white-hot at its root, it licks up, thins and breaks into wisps), Humo_Flipbook.png (8x8 frames of a puff that billows,
spreads and thins) and Brasa.png (an ember's hot dot). Usage: python fire_flipbooks.py <output folder>"""
import sys
import numpy as np
from PIL import Image

rng = np.random.default_rng(1120)
N = 8            # frames per side
CELL = 128       # pixels per frame


def lattice(shape):
    return rng.random(shape).astype(np.float32)


class Noise3:
    """Smooth value noise in 3D (x, y, time), on a periodic lattice."""

    def __init__(self, size=64):
        self.size = size
        self.g = lattice((size, size, size))

    def __call__(self, x, y, t):
        s = self.size
        xi, yi, ti = np.floor(x).astype(int), np.floor(y).astype(int), np.floor(t).astype(int)
        xf, yf, tf = x - xi, y - yi, t - ti
        fx, fy, ft = (f * f * (3 - 2 * f) for f in (xf, yf, tf))
        out = 0
        for dx in (0, 1):
            wx = fx if dx else 1 - fx
            for dy in (0, 1):
                wy = fy if dy else 1 - fy
                for dt in (0, 1):
                    wt = ft if dt else 1 - ft
                    out = out + wx * wy * wt * self.g[(xi + dx) % s, (yi + dy) % s, (ti + dt) % s]
        return out

    def fbm(self, x, y, t, octaves=5):
        total, amp, freq, norm = 0, 0.5, 1.0, 0
        for o in range(octaves):
            total = total + amp * self(x * freq + o * 13.1, y * freq + o * 7.7, t * freq * 0.7 + o * 3.3)
            norm += amp
            amp *= 0.5
            freq *= 2.03
        return total / norm


noise = Noise3()


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


def ramp(heat):
    """Black-body-ish colors for heat 0..1: dark red, orange, yellow, white."""
    keys = np.array([0.0, 0.25, 0.5, 0.75, 1.0])
    cols = np.array([[0.35, 0.03, 0.0], [0.85, 0.18, 0.02], [1.0, 0.48, 0.08], [1.0, 0.78, 0.32], [1.0, 0.96, 0.82]])
    out = np.zeros(heat.shape + (3,), np.float32)
    for c in range(3):
        out[..., c] = np.interp(heat, keys, cols[:, c])
    return out


def flame_frame(k):
    life = k / (N * N - 1)                         # 0 at birth, 1 at death
    ys, xs = np.mgrid[0:CELL, 0:CELL].astype(np.float32)
    u = (xs + 0.5) / CELL * 2 - 1                  # -1..1 across
    v = 1 - (ys + 0.5) / CELL                      # 0 at the bottom, 1 at the top
    t = life * 9.0
    # The flow: noise scrolling up, stronger near the tip, bending the tongue
    flow = noise.fbm(u * 2.6 + 10, v * 3.4 - t * 1.8, t * 0.6, 5) - 0.5
    sway = (noise.fbm(np.full_like(u, 3.0), v * 1.2 - t * 0.5, t * 0.3, 3) - 0.5) * 0.9 * v
    du = u + flow * (0.25 + 0.9 * v) + sway
    # The tongue: a rounded root (a teardrop), tapering to a point that rises as the flame grows and licks
    tip = 0.8 + 0.17 * smooth(0.0, 0.25, life) - 0.12 * smooth(0.65, 1.0, life)
    root_round = np.sqrt(np.clip(v / 0.16, 0, 1))
    licks = 0.55 + 0.9 * noise.fbm(u * 4.0 + 90, v * 2.4 - t * 2.2, t * 0.8, 3)
    width = 0.6 * root_round * np.power(np.clip(1 - v / tip, 0, 1), 0.85) * licks * (1 - 0.3 * smooth(0.55, 1.0, life))
    inside = width - np.abs(du)
    body = smooth(0.0, 0.16, inside)
    # The body breaks into wisps as it dies, and its edges tear more near the tip
    detail = noise.fbm(u * 4.5 + 40, v * 5.5 - t * 2.4, t, 4)
    breakup = smooth(0.22 + 0.5 * life, 0.5 + 0.45 * life, detail + (1 - v) * 0.4)
    shape = body * breakup
    core = smooth(0.0, 0.3, inside / np.maximum(width, 1e-3) * 0.6) * smooth(0.0, 0.18, v) * (1 - smooth(0.12, 0.6, v))   # brightest just above the root
    heat = np.clip(0.18 + 0.5 * shape * (1 - 0.6 * v) + 0.45 * core * shape, 0, 1) * (1.0 - 0.45 * life)
    rgb = ramp(heat)
    alpha = np.clip(shape * 1.3, 0, 1) * smooth(0.0, 0.32, v + (noise.fbm(u * 3.0 + 55, np.full_like(u, 2.0), t * 0.9, 3) - 0.5) * 0.3) * (1 - smooth(0.82, 1.0, life)) * smooth(0.0, 0.04, life)
    return np.dstack([rgb, alpha])


def smoke_frame(k):
    life = k / (N * N - 1)
    ys, xs = np.mgrid[0:CELL, 0:CELL].astype(np.float32)
    u = (xs + 0.5) / CELL * 2 - 1
    v = (ys + 0.5) / CELL * 2 - 1
    t = life * 4.0
    r = np.sqrt(u * u + v * v)
    billow = noise.fbm(u * 2.5 + 70 + t * 0.4, v * 2.5 + 20 - t * 0.6, t * 0.5, 5)
    radius = 0.62 + 0.3 * smooth(0.0, 1.0, life)
    puff = smooth(radius, radius * 0.2, r + (billow - 0.5) * 1.1)
    wisp = noise.fbm(u * 5.0 + 11, v * 5.0 + 5 - t, t * 0.8, 4)
    density = puff * smooth(0.15 + 0.35 * life, 0.7 + 0.15 * life, billow * 0.7 + wisp * 0.5)
    alpha = np.clip(density * 1.1, 0, 1) * (1 - smooth(0.6, 1.0, life)) * smooth(0.0, 0.1, life)
    shade = 0.6 + 0.4 * billow - 0.15 * (v > 0) * v  # lit tops, darker folds and underside
    rgb = np.dstack([shade, shade, shade])
    return np.dstack([rgb, alpha])


def sheet(frame_fn):
    img = np.zeros((N * CELL, N * CELL, 4), np.float32)
    for k in range(N * N):
        row, col = divmod(k, N)
        img[row * CELL:(row + 1) * CELL, col * CELL:(col + 1) * CELL] = frame_fn(k)
    return Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8), "RGBA")


def ember():
    size = 32
    ys, xs = np.mgrid[0:size, 0:size].astype(np.float32)
    r = np.sqrt((xs + 0.5 - size / 2) ** 2 + (ys + 0.5 - size / 2) ** 2) / (size / 2)
    a = np.clip(1 - r, 0, 1) ** 2.2
    core = np.clip(1 - r * 2.5, 0, 1)
    rgb = np.dstack([np.ones_like(a), 0.55 + 0.4 * core, 0.2 + 0.6 * core])
    return Image.fromarray((np.dstack([rgb, a]) * 255).astype(np.uint8), "RGBA")


if __name__ == "__main__":
    out = sys.argv[1]
    sheet(flame_frame).save(f"{out}/Fuego_Flipbook.png")
    sheet(smoke_frame).save(f"{out}/Humo_Flipbook.png")
    ember().save(f"{out}/Brasa.png")
    print("ok")
