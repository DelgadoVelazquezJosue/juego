"""
Prepares the Sketchfab models' textures for URP (decision P42, 2026-10-13): from the downloaded archives
(their `textures/` folders, outside the repo) to the textures the project keeps.

    python process_textures.py <folder with the extracted downloads> <Assets/ThirdParty/Sketchfab> [set ...]

Sets: samurai, weapons, characters (default: all). For every material: the base colour (JPG; PNG with the
alpha of its opacity map when it has one), the normal map (PNG, OpenGL Y+ as Unity reads it), URP's
metallic/smoothness map (PNG: metallic in R, smoothness = 1 − roughness in A) and the emission map if any,
downscaled (the armour 2048, the rest 1024: enemies seen at combat distance). For the samurai, the colour
variants of each clan: the red lacquer's hue is rotated (or darkened to black for the Commander) and the gold
trims, the cloth and the skin stay as they were. The characters (P43) are the four models rigged to Ch45's
skeleton (Rigging/rig_to_ch45.py). Needs Pillow and numpy.
"""
import os
import sys

import numpy as np
from PIL import Image

src, dst = sys.argv[1], sys.argv[2]
sets = sys.argv[3:] or ["samurai", "weapons", "characters"]


def load(path, mode="RGB"):
    return Image.open(path).convert(mode)


def fit(im, size):
    return im if max(im.size) <= size else im.resize((size, size), Image.Resampling.LANCZOS)


def save_base(path, im, size):
    fit(im, size).save(path, quality=90)


def save_normal(path, im, size):
    fit(im, size).save(path, optimize=True)


def save_mask(path, metallic, roughness, size):
    m = fit(metallic.convert("L"), size)
    r = fit(roughness.convert("L"), size)
    # A constant map (64 px) takes the size of the real one
    big = max(m.size, r.size)
    m, r = m.resize(big), r.resize(big)
    smooth = Image.eval(r, lambda v: 255 - v)
    zero = Image.new("L", m.size, 0)
    Image.merge("RGBA", (m, zero, zero, smooth)).save(path, optimize=True)


def constant(value, size=64):
    return Image.new("L", (size, size), value)


# ─── Clan colours: the red lacquer rotated or darkened ──────────────────────────

def recolor(im, hue=None, value=1.0, saturation=1.0):
    """Red pixels (hue within 25° of red, saturated) take <hue> (0–1), scaled saturation and value."""
    hsv = np.asarray(im.convert("HSV")).astype(np.float32)
    h, s, v = hsv[..., 0] / 255.0, hsv[..., 1] / 255.0, hsv[..., 2] / 255.0
    red = ((h < 25 / 360) | (h > 335 / 360)) & (s > 0.28)
    # Soft edge: half-weight just outside the range so the lacquer has no hard outline
    edge = (((h < 32 / 360) | (h > 325 / 360)) & (s > 0.3)) & ~red
    w = red.astype(np.float32) + 0.5 * edge.astype(np.float32)
    nh = h if hue is None else np.where(w > 0, hue, h)
    ns = s * (1 - w) + s * saturation * w
    nv = v * (1 - w) + v * value * w
    out = np.stack([nh * 255, np.clip(ns, 0, 1) * 255, np.clip(nv, 0, 1) * 255], axis=-1).astype(np.uint8)
    return Image.fromarray(out, "HSV").convert("RGB")


CLANS = {
    # The rival clan's leader keeps the original red
    # (The light warrior's indigo and the archer's brown went with P43: they wear their own models)
    "Pesado": dict(hue=95 / 360, value=0.55, saturation=0.55),     # dark olive iron
    "Comandante": dict(hue=None, value=0.28, saturation=0.15),     # black lacquer, gold kept
}


def samurai():
    t = os.path.join(src, "samurai", "textures")
    out = os.path.join(dst, "Samurai_Xiaoyuyao", "Textures")
    os.makedirs(out, exist_ok=True)
    # material → (texture prefix, size of the base colour, recoloured per clan)
    mats = {
        "armo": ("armoL_", 2048, True),
        "Protective_L": ("Protective_L_", 2048, True),
        "helmet": ("材质_", 2048, True),
        "mask": ("MASK_", 1024, True),
        "glovesL": ("glovesL_", 1024, True),
        "neiyi": ("neiyi_", 1024, False),
        "head": ("head_", 1024, False),
    }
    for mat, (prefix, size, clan) in mats.items():
        base = load(os.path.join(t, prefix + "_Diffuse.png"))
        save_base(os.path.join(out, f"{mat}_Base.jpg"), base, size)
        save_normal(os.path.join(out, f"{mat}_Normal.png"), load(os.path.join(t, prefix + "_NormalOP.png")), 1024)
        save_mask(os.path.join(out, f"{mat}_MetalSmooth.png"), load(os.path.join(t, prefix + "Metallic.png")),
                  load(os.path.join(t, prefix + "Roughness.png")), 1024)
        if clan:
            for name, args in CLANS.items():
                folder = os.path.join(out, name)
                os.makedirs(folder, exist_ok=True)
                save_base(os.path.join(folder, f"{mat}_Base.jpg"), recolor(fit(base, size), **args), size)


def simple(folder, out_name, files, size=1024):
    """files: material name → (base, normal, metallic, roughness[, opacity[, emission]]) paths relative to <folder>
    (None where the material has no such map); size: a number, or a dict per material."""
    out = os.path.join(dst, out_name, "Textures")
    os.makedirs(out, exist_ok=True)
    for mat, maps in files.items():
        b, n, m, r = maps[:4]
        o = maps[4] if len(maps) > 4 else None
        e = maps[5] if len(maps) > 5 else None
        size_of = size.get(mat, 1024) if isinstance(size, dict) else size
        if o:
            rgb = fit(load(os.path.join(folder, b)), size_of)
            alpha = fit(load(os.path.join(folder, o), "L"), size_of).resize(rgb.size)
            Image.merge("RGBA", (*rgb.split(), alpha)).save(os.path.join(out, f"{mat}_Base.png"), optimize=True)
        else:
            save_base(os.path.join(out, f"{mat}_Base.jpg"), load(os.path.join(folder, b)), size_of)
        if e:
            save_base(os.path.join(out, f"{mat}_Emission.jpg"), load(os.path.join(folder, e)), size_of)
        if n:
            save_normal(os.path.join(out, f"{mat}_Normal.png"), load(os.path.join(folder, n)), size_of)
        metal = load(os.path.join(folder, m)) if m else constant(0)
        rough = load(os.path.join(folder, r)) if r else constant(200)
        save_mask(os.path.join(out, f"{mat}_MetalSmooth.png"), metal, rough, size_of)


def weapons():
    k = os.path.join(src, "kanabo-v1", "source", "rar", "Texture")
    simple(k, "Kanabo", {"Kanabo": ("Kanabo_Low_initialShadingGroup_BaseColor.png", "Kanabo_Low_initialShadingGroup_Normal.png",
                                    "Kanabo_Low_initialShadingGroup_Metallic.png", "Kanabo_Low_initialShadingGroup_Roughness.png")})
    tt = os.path.join(src, "tanto-knife-samurai-game-ready-asset", "source", "m", "model", "textures")
    simple(tt, "Tanto", {"Tanto": ("DefaultMaterial_albedo.jpg", "DefaultMaterial_normal.png",
                                  "DefaultMaterial_metallic.jpg", "DefaultMaterial_roughness.jpg")})
    kt = os.path.join(src, "katana", "textures")
    simple(kt, "Katana", {f"{i:02d}": (f"{i:02d} - Default_albedo.jpeg", f"{i:02d} - Default_normal.jpeg",
                                       f"{i:02d} - Default_metallic.jpeg", f"{i:02d} - Default_roughness.jpeg")
                          for i in (2, 3, 4, 5, 6, 7, 9, 10, 11)}, size=512)
    c = os.path.join(src, "cult-member-enemy-character", "textures")
    simple(c, "CultMember", {
        "Bow": ("Lance_Bow_low_BaseColor.tga.png", "Lance_Bow_low_Normal.tga.png", "Lance_Bow_low_Metallic.tga.png", "Lance_Bow_low_Roughness.tga.png"),
        "Quiver": ("CF_Bow_Quiver_low_BaseColor.tga.png", "CF_Bow_Quiver_low_Normal.tga.png", "CF_Bow_Quiver_low_Metallic.tga.png", "CF_Bow_Quiver_low_Roughness.tga.png"),
    })


def characters():
    """The four models rigged to Ch45 (P43): material names as in their FBX."""
    sc = os.path.join(src, "samurai-character", "textures")
    simple(sc, "SamuraiCharacter", {
        "Capa_mat": ("Capa_mat_BaseColor.tga.png", "Capa_mat_Normal.tga.png", "Capa_mat_Metallic.tga.png", "Capa_mat_Roughness.tga.png"),
        "Masc_mat": ("Masc_mat_BaseColor.tga.png", "Masc_mat_Normal.tga.png", None, "Masc_mat_Roughness.tga.png"),
        "Frasco_Mat1": ("Frasco_Mat1_BaseColor.tga.png", "Frasco_Mat1_Normal.tga.png", "Frasco_Mat1_Metallic.tga.png",
                        "Frasco_Mat1_Roughness.tga.png", "Frasco_Mat1_Opacity.tga.png"),
        "Cuerpo_low_mat": ("Cuerpo_low_mat_BaseColor.tga.png", "Cuerpo_low_mat_Normal.tga.png", None, None),
        "Sombrero_Mat": ("Sombrero_Mat_BaseColor.tga.png", "Sombrero_Mat_Normal.tga.png", None, "Sombrero_Mat_Roughness.tga.png"),
        "Cristalino_Mat": ("Cristalino_Mat_BaseColor.tga.png", None, None, "Cristalino_Mat_Roughness.tga.png", "Cristalino_Mat_Opacity.tga.png"),
        "Ojo_Mat": ("Ojo_Mat_BaseColor.tga.png", None, None, "Ojo_Mat_Roughness.tga.png", None, "Ojo_Mat_Emissive.tga.png"),
        "Parte_Arriba_mat": ("Parte_Arriba_mat_BaseColor.tga.png", "Parte_Arriba_mat_Normal.tga.png", None, "Parte_Arriba_mat_Roughness.tga.png"),
        "Lompa_low_mat": ("Lompa_low_mat_BaseColor.tga.png", "Lompa_low_mat_Normal.tga.png", None, "Lompa_low_mat_Roughness.tga.png"),
        "Medias_mat1": ("Medias_low_Medias_mat_BaseColor.tga.png", None, None, "Medias_low_Medias_mat_Roughness.tga.png"),
        "Zapas_Mat1": ("Medias_low_Zapas_Mat_BaseColor.tga.png", None, None, "Medias_low_Zapas_Mat_Roughness.tga.png"),
    })
    nh = os.path.join(src, "night-hunter-assassin-dark-fantasy", "textures")
    simple(nh, "NightHunter", {"NightHunter": ("Zyklus6_Zeile1_basecolor.jpeg", "Zyklus6_Zeile1_normal.jpeg",
                                               "Zyklus6_Zeile1_metallic.jpeg", "Zyklus6_Zeile1_roughness.jpeg")}, size=2048)
    nj = os.path.join(src, "ninja-raw-scan", "textures")
    simple(nj, "NinjaRawScan", {"Ninja": ("ninja_diffuse.png", "ninja_normal.png", None, None)}, size=2048)
    cm = os.path.join(src, "cult-member-enemy-character", "textures")
    simple(cm, "CultMember", {
        "CM_Base_Body": ("CM_Body_low_BaseColor.tga.png", "CM_Body_low_Normal.tga.png", "CM_Body_low_Metallic.tga.png", "CM_Body_low_Roughness.tga.png"),
        "CM_Base_Mat1": ("CM_1_low_BaseColor.tga.png", "CM_1_low_Normal.tga.png", "CM_1_low_Metallic.tga.png", "CM_1_low_Roughness.tga.png"),
        "CM_Base_Mat2": ("CM_2_low_BaseColor.tga.png", "CM_2_low_Normal.tga.png", "CM_2_low_Metallic.tga.png", "CM_2_low_Roughness.tga.png"),
        "CM_eyes": ("CM_eyes_low_BaseColor.tga.png", None, None, "CM_eyes_low_Roughness.tga.png", "CM_eyes_low_Opacity.tga.png"),
    })


for name in sets:
    {"samurai": samurai, "weapons": weapons, "characters": characters}[name]()
print("done")
