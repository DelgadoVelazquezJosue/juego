"""
Tileable textures for the doors and windows of the settlement's houses (2026-11-20, Axel: "que las puertas como
ventanas aparezcan realmente eso y no bloques"). Each covers 1 m x 1 m (the meshes carry UVs in metres):
  Shoji   - paper of a sliding door in a frame of thin wooden bars (squares of ~25 cm), the paper lit warm from inside
  Koshi   - the vertical wooden lattice of a townhouse window or front, dark gaps between the slats
  Itado   - a door of vertical planks with two battens across
Each gets a colour map and an OpenGL normal map from its height. Run: python oriental_panels.py (numpy, Pillow).
"""
import os
import numpy as np
from PIL import Image

N = 512
OUT = os.path.dirname(os.path.abspath(__file__))
rng = np.random.default_rng(20261120)


def noise(scale, octaves=4):
    """Tileable value noise in [0, 1]."""
    acc = np.zeros((N, N))
    amp, total = 1.0, 0.0
    for o in range(octaves):
        cells = int(scale * 2 ** o)
        grid = rng.random((cells, cells))
        x = np.linspace(0, cells, N, endpoint=False)
        i0 = np.floor(x).astype(int)
        f = x - i0
        f = f * f * (3 - 2 * f)
        i1 = (i0 + 1) % cells
        a = grid[np.ix_(i0, i0)] * (1 - f)[None, :] + grid[np.ix_(i0, i1)] * f[None, :]
        b = grid[np.ix_(i1, i0)] * (1 - f)[None, :] + grid[np.ix_(i1, i1)] * f[None, :]
        acc += amp * (a * (1 - f)[:, None] + b * f[:, None])
        total += amp
        amp *= 0.5
    return acc / total


def grain(stretch=40):
    """Wood grain along v (rows): noise stretched along the planks."""
    g = noise(6, 5)
    streak = np.sin((np.arange(N)[None, :] / N) * np.pi * 2 * stretch + g * 9.0)
    return 0.5 + 0.5 * streak


def wood(base, dark):
    g = grain()
    n = noise(10, 3)
    t = (0.65 * g + 0.35 * n)[..., None]
    return np.array(base)[None, None, :] * (1 - t) + np.array(dark)[None, None, :] * t


def bars(period, width, axis):
    """Mask of bars every `period` px, `width` px wide, across `axis` (0: rows, 1: columns)."""
    idx = np.arange(N)
    m = ((idx % period) < width).astype(float)
    return np.broadcast_to(m[:, None] if axis == 0 else m[None, :], (N, N))


def normal_from(height, strength):
    gy, gx = np.gradient(height)
    nx, ny, nz = -gx * strength, gy * strength, np.ones_like(height)
    l = np.sqrt(nx * nx + ny * ny + nz * nz)
    n = np.stack([nx / l, ny / l, nz / l], axis=-1)
    return ((n * 0.5 + 0.5) * 255).astype(np.uint8)


def save(name, color, height, strength):
    Image.fromarray(np.clip(color * 255, 0, 255).astype(np.uint8)).save(os.path.join(OUT, f"{name}_Color.png"))
    Image.fromarray(normal_from(height, strength)).save(os.path.join(OUT, f"{name}_Normal.png"))


# Shoji: frame bars 1.6 cm every 25 cm (rows and columns), paper with fibres, slightly torn and smoked
frame = np.maximum(bars(N // 4, 9, 0), bars(N // 4, 9, 1))
paper = np.array([0.86, 0.80, 0.66])[None, None, :] * (0.88 + 0.12 * noise(24, 3))[..., None]
smoke = noise(3, 3)[..., None]
paper = paper * (1 - 0.35 * np.clip(smoke - 0.45, 0, 1) * 2)
tears = (noise(8, 4) > 0.78).astype(float)[..., None] * (1 - frame[..., None])
paper = paper * (1 - tears) + np.array([0.05, 0.04, 0.035])[None, None, :] * tears   # dark room behind the holes
woodc = wood([0.42, 0.30, 0.20], [0.26, 0.17, 0.11])
shoji = paper * (1 - frame[..., None]) + woodc * frame[..., None]
save("Shoji", shoji, frame * 1.0 - tears[..., 0] * 0.5, 3.0)

# Koshi: vertical slats 2.6 cm every 4.3 cm, a rail every 50 cm, the dark room between them
slats = bars(22, 13, 1)
rails = bars(N // 2, 14, 0)
lattice = np.maximum(slats, rails)
koshi = woodc * lattice[..., None] + np.array([0.03, 0.025, 0.02])[None, None, :] * (1 - lattice[..., None])
save("Koshi", koshi, lattice, 4.0)

# Itado: vertical planks 12.5 cm with dark joints, two battens across (at 15 % and 65 % of the metre)
planks = wood([0.47, 0.35, 0.24], [0.28, 0.19, 0.12]) * (0.85 + 0.15 * noise(4, 2))[..., None]
joints = (np.arange(N) % (N // 8) < 3).astype(float)[None, :].repeat(N, 0)
v = np.arange(N)[:, None].repeat(N, 1)
battens = (((v > 0.12 * N) & (v < 0.20 * N)) | ((v > 0.62 * N) & (v < 0.70 * N))).astype(float)
itado = planks * (1 - 0.7 * joints[..., None])
itado = itado * (1 - battens[..., None]) + wood([0.36, 0.26, 0.17], [0.22, 0.15, 0.10]) * battens[..., None]
save("Itado", itado, battens * 1.0 - joints * 0.6, 3.0)
print("ok")
