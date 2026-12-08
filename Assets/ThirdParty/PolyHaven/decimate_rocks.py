"""
Blender (5.2, background): reduces one Poly Haven rock scan to the game's two levels of detail.
blender -b --factory-startup --python decimate_rocks.py -- <scan.fbx> <output folder> <asset id>
Writes <id>_LOD0.fbx (~1500 triangles) and <id>_LOD1.fbx (~250), one mesh each with its UVs, centred on the
ground at the origin. RealisticVegetation fits them to the size of the rocks they replace.
"""
import os
import sys

import bpy

TARGETS = {"LOD0": 1500, "LOD1": 250}


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    source, out_dir, asset = args
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=source)
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    rock = bpy.context.view_layer.objects.active
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    # Centre on the ground: bounding box centre in X/Y (Blender's ground plane), bottom at 0
    xs = [v.co.x for v in rock.data.vertices]
    ys = [v.co.y for v in rock.data.vertices]
    zs = [v.co.z for v in rock.data.vertices]
    offset = ((min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, min(zs))
    for v in rock.data.vertices:
        v.co.x -= offset[0]
        v.co.y -= offset[1]
        v.co.z -= offset[2]
    triangles = sum(len(p.vertices) - 2 for p in rock.data.polygons)
    os.makedirs(out_dir, exist_ok=True)
    for name, target in TARGETS.items():
        copy = rock.copy()
        copy.data = rock.data.copy()
        bpy.context.scene.collection.objects.link(copy)
        mod = copy.modifiers.new("Decimate", "DECIMATE")
        mod.ratio = min(1.0, target / max(triangles, 1))
        bpy.ops.object.select_all(action="DESELECT")
        copy.select_set(True)
        bpy.context.view_layer.objects.active = copy
        bpy.ops.object.modifier_apply(modifier=mod.name)
        copy.data.materials.clear()
        path = os.path.join(out_dir, f"{asset}_{name}.fbx")
        bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL",
                                 axis_forward="-Z", axis_up="Y", mesh_smooth_type="OFF", path_mode="STRIP")
        after = sum(len(p.vertices) - 2 for p in copy.data.polygons)
        print(f"{asset} {name}: {triangles} -> {after} triangles")
        bpy.data.objects.remove(copy, do_unlink=True)


main()
