"""
Downloads the Poly Haven assets the levels' vegetation and rocks use (decision P57, 2026-11-19) into this folder.
Poly Haven publishes every asset under CC0 (https://polyhaven.com/license); the script checks that page says so first.

- Foliage cards: the fir twigs of fir_tree_01 (the cedars) and the leaves of jacaranda_tree (maples and bushes),
  1K JPG colour, alpha and OpenGL normal. RealisticVegetation joins colour and alpha into one RGBA texture.
- Rocks: rock_07, rock_09, boulder_01 and stone_01, 1K JPG colour, OpenGL normal and ambient occlusion, and their
  meshes reduced by Blender (decimate_rocks.py) to two levels of detail: <id>_LOD0.fbx (~1500 triangles) and
  <id>_LOD1.fbx (~250). The original scans (25k to 120k triangles) stay outside the project.

Usage: python fetch_polyhaven.py <work folder outside the project> [path to blender.exe]
"""
import json
import os
import subprocess
import sys
import urllib.request

FOLIAGE = {"fir_tree_01": ("twig_diff", "twig_alpha", "twig_nor_gl"),
           "jacaranda_tree": ("leaves_diff", "leaves_alpha", "leaves_nor_gl")}
ROCKS = ["rock_07", "rock_09", "boulder_01", "stone_01"]
ROCK_MAPS = ("Diffuse", "nor_gl", "AO")
API = "https://api.polyhaven.com/files/{}"
HERE = os.path.dirname(os.path.abspath(__file__))
BLENDER = r"C:\Program Files\Blender Foundation\Blender 5.2\blender.exe"
UA = {"User-Agent": "Mozilla/5.0 (asset fetch script)"}


def get(url):
    with urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=120) as r:
        return r.read()


def save(url, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as f:
        f.write(get(url))
    print("  ", os.path.relpath(path, HERE))


def main():
    work = sys.argv[1]
    blender = sys.argv[2] if len(sys.argv) > 2 else BLENDER
    if b"CC0" not in get("https://polyhaven.com/license"):
        sys.exit("The Poly Haven license page no longer says CC0: stop and review it.")
    for asset, maps in FOLIAGE.items():
        files = json.loads(get(API.format(asset)))
        for m in maps:
            url = files[m]["1k"]["jpg"]["url"]
            save(url, os.path.join(HERE, asset, os.path.basename(url)))
    for asset in ROCKS:
        files = json.loads(get(API.format(asset)))
        for m in ROCK_MAPS:
            url = files[m]["1k"]["jpg"]["url"]
            save(url, os.path.join(HERE, asset, os.path.basename(url)))
        fbx = files["fbx"]["1k"]["fbx"]["url"]
        source = os.path.join(work, asset, os.path.basename(fbx))
        save(fbx, source)
        subprocess.run([blender, "-b", "--factory-startup", "--python", os.path.join(HERE, "decimate_rocks.py"), "--",
                        source, os.path.join(HERE, asset), asset], check=True)


if __name__ == "__main__":
    main()
