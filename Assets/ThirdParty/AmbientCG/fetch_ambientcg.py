"""
Downloads the ambientCG materials the levels use (the settlement since P53, the rest since 2026-11-19) into this folder, one subfolder per asset with only
the maps the project uses: Color, NormalGL (OpenGL normals, as Unity expects) and AmbientOcclusion when the asset has it,
at 2K JPG (1K until 2026-11-21). ambientCG publishes every asset under CC0 1.0 (https://ambientcg.com/license); the script checks that page
says so before downloading, and writes sizes.json with each material's real size (cm) for the tiling.

    python fetch_ambientcg.py <folder for the zips, outside the project>

Standard library only.
"""
import json
import os
import sys
import urllib.request
import zipfile

ASSETS = ["Ground103", "Ground110", "Planks037A", "Wood035", "RoofingTiles013A", "Plaster007", "Rock030",
          # 2026-11-19: the other levels (WorldMaterials)
          "Bark014", "Grass004", "Ground037", "ThatchedRoof001A",
          # 2026-11-28: the mountain's cliffs (Axel: "mejores texturas para las montañas")
          "Rock028"]
MAPS = ("_Color.jpg", "_NormalGL.jpg", "_AmbientOcclusion.jpg")
API = "https://ambientcg.com/api/v2/full_json?id={}&include=downloadData"
HERE = os.path.dirname(os.path.abspath(__file__))
RES = "2K-JPG"
HEADERS = {"User-Agent": "Mozilla/5.0"}


def get(url):
    return urllib.request.urlopen(urllib.request.Request(url, headers=HEADERS), timeout=120).read()


def main(zips):
    os.makedirs(zips, exist_ok=True)
    license_page = get("https://ambientcg.com/license").decode("utf-8", "replace")
    if "CC0" not in license_page:
        sys.exit("The license page no longer says CC0: stop and check it by hand.")
    sizes = {}
    data = json.loads(get(API.format(",".join(ASSETS))))
    for asset in data["foundAssets"]:
        aid = asset["assetId"]
        sizes[aid] = {"x": asset.get("dimensionX"), "y": asset.get("dimensionY"), "page": asset.get("shortLink")}
        downloads = asset["downloadFolders"]["default"]["downloadFiletypeCategories"]["zip"]["downloads"]
        link = next(d["fullDownloadPath"] for d in downloads if d["attribute"] == RES)
        zip_path = os.path.join(zips, f"{aid}_{RES}.zip")
        if not os.path.exists(zip_path):
            with open(zip_path, "wb") as f:
                f.write(get(link))
        out = os.path.join(HERE, aid)
        os.makedirs(out, exist_ok=True)
        with zipfile.ZipFile(zip_path) as z:
            for name in z.namelist():
                base = os.path.basename(name)
                if any(base.endswith(m) for m in MAPS) and "/" not in name.strip("/"):
                    with z.open(name) as src, open(os.path.join(out, base), "wb") as dst:
                        dst.write(src.read())
        print(aid, sorted(os.listdir(out)))
    with open(os.path.join(HERE, "sizes.json"), "w", encoding="utf-8") as f:
        json.dump(sizes, f, indent=2)


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.expanduser("~"), "ambientcg_zips"))
