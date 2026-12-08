"""
The logo of Awakened Warrior (decision P46; since P49 in Yuji Mai, OFL, the menus' brush lettering, earlier
Shippori Mincho Bold): the game's name drawn as a heavy carved title — a deep extrusion and a cast shadow give it volume, the face
runs from light to deep Golden Glow (#ECD444, the palette's emphasis color, varied only in luminosity), a lit top
edge bevels it, the face is worn (patches and scratches where the gold is gone and the dark metal shows) and the
whole is tilted back in perspective. No third-party image is used.

    python make_title_logo.py <font.ttf> <output.png>

Needs Pillow and numpy. Writes a 2400×760 RGBA PNG with a transparent background.
"""
import sys

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

W, H = 2400, 760
GOLD = np.array([0xEC, 0xD4, 0x44], dtype=float)
INK = (0x00, 0x08, 0x0F)
rng = np.random.default_rng(46)


def text_mask(font_path):
    """The two lines, AWAKENED over a larger WARRIOR, letter-spaced and centred, as a white-on-black mask."""
    mask = Image.new("L", (W, H), 0)
    draw = ImageDraw.Draw(mask)
    lines = [("AWAKENED", 165, 70, 215), ("WARRIOR", 330, 60, 585)]  # word, size, tracking, baseline
    for word, size, tracking, baseline in lines:
        font = ImageFont.truetype(font_path, size)
        widths = [draw.textlength(c, font=font) for c in word]
        total = sum(widths) + tracking * (len(word) - 1)
        x = (W - total) / 2
        for c, w in zip(word, widths):
            draw.text((x, baseline), c, font=font, fill=255, anchor="ls")
            x += w + tracking
    return mask


def shifted(mask, dx, dy):
    return ImageChops.offset(mask, int(round(dx)), int(round(dy)))


def gold(k):
    """Golden Glow at luminosity k (1 = the palette's own)."""
    return tuple(int(v) for v in np.clip(GOLD * k, 0, 255))


def vertical_gradient(top_k, bottom_k):
    t = np.linspace(0, 1, H)[:, None, None]
    rgb = GOLD * (top_k + (bottom_k - top_k) * t)
    rgb = np.broadcast_to(rgb, (H, W, 3))
    return Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8), "RGB")


def noise(scale):
    """Smooth noise in 0–1 at a given feature size (px)."""
    small = rng.random((max(2, H // scale), max(2, W // scale)))
    img = Image.fromarray((small * 255).astype(np.uint8), "L").resize((W, H), Image.Resampling.BICUBIC)
    return np.asarray(img, dtype=float) / 255


def wear_mask():
    """Where the gold is worn off: patches (multi-scale noise over a threshold) and thin horizontal scratches."""
    n = 0.55 * noise(90) + 0.3 * noise(28) + 0.15 * noise(7)
    worn = (n > 0.70).astype(float)
    scratches = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(scratches)
    for _ in range(140):
        x, y = rng.uniform(0, W), rng.uniform(60, 640)
        length, slope = rng.uniform(20, 120), rng.uniform(-0.25, 0.25)
        d.line([(x, y), (x + length, y + length * slope)], fill=int(rng.uniform(120, 255)), width=int(rng.integers(1, 3)))
    worn = np.maximum(worn, np.asarray(scratches, dtype=float) / 255)
    return Image.fromarray((worn * 255).astype(np.uint8), "L").filter(ImageFilter.GaussianBlur(0.8))


def perspective_coeffs(src, dst):
    """Coefficients for Image.transform(PERSPECTIVE) mapping output points dst to input points src."""
    rows = []
    for (x, y), (u, v) in zip(dst, src):
        rows.append([x, y, 1, 0, 0, 0, -u * x, -u * y])
        rows.append([0, 0, 0, x, y, 1, -v * x, -v * y])
    a = np.array(rows, dtype=float)
    b = np.array(src, dtype=float).reshape(8)
    return np.linalg.solve(a, b).tolist()


def main(font_path, out):
    mask = text_mask(font_path)
    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))

    # The cast shadow: soft, Ink Black, down and to the right
    shadow = shifted(mask, 14, 30).filter(ImageFilter.GaussianBlur(14))
    canvas.paste(Image.new("RGBA", (W, H), INK + (255,)), (0, 0), shadow.point(lambda a: int(a * 0.85)))

    # The extrusion: the letters stacked back in depth, darker the deeper
    depth = 26
    for i in range(depth, 0, -1):
        k = 0.12 + 0.22 * (1 - i / depth)
        canvas.paste(Image.new("RGBA", (W, H), gold(k) + (255,)), (0, 0), shifted(mask, i * 0.35, i))

    # The face: light to deep gold, then the worn patches showing the dark metal under it
    face = vertical_gradient(1.1, 0.6).convert("RGBA")
    worn = wear_mask()
    under = Image.new("RGBA", (W, H), gold(0.28) + (255,))
    face = Image.composite(under, face, ImageChops.multiply(worn, mask))
    canvas.paste(face, (0, 0), mask)

    # The bevel: a lit top edge (the face minus itself moved down 3 px) and a dark lower edge
    top_edge = ImageChops.subtract(mask, shifted(mask, 0, 3))
    canvas.paste(Image.new("RGBA", (W, H), gold(1.35) + (255,)), (0, 0), top_edge.point(lambda a: int(a * 0.9)))
    low_edge = ImageChops.subtract(mask, shifted(mask, 0, -2))
    canvas.paste(Image.new("RGBA", (W, H), gold(0.4) + (255,)), (0, 0), low_edge.point(lambda a: int(a * 0.8)))

    # Tilted back: the top edge narrower than the bottom, as if the title stood on the ground in front of us
    inset = 150
    src = [(0, 0), (W, 0), (W, H), (0, H)]
    dst = [(inset, 60), (W - inset, 60), (W, H), (0, H)]
    tilted = canvas.transform((W, H), Image.Transform.PERSPECTIVE, perspective_coeffs(src, dst), Image.Resampling.BICUBIC)
    tilted.save(out)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
