"""
Rigs a static Sketchfab model to Ch45's skeleton (decision P43, 2026-10-13), so it animates exactly like the player:
same bones (mixamorig1:*, fingers included), same rest pose (T-pose) and same proportions.

    blender -b --factory-startup -P rig_to_ch45.py -- view <rig_specs.json> <model> <out_prefix>
    blender -b --factory-startup -P rig_to_ch45.py -- rig  <rig_specs.json> <model> <out_prefix>
    blender -b --factory-startup -P rig_to_ch45.py -- weights <rig_specs.json> <model> <out_prefix>

Environment: WW_SOURCES = folder with the extracted Sketchfab downloads (one folder per ZIP, as named in the specs),
WW_PROJECT = the Unity project (for Ch45 and the outputs). Blender 4.2+ (FBX import needs the full install).

`view` renders the normalized model with the joints of the spec over it (front, side and top, X-ray), to place them.
`weights` renders it in its source pose coloured by the bone that moves each vertex most (steps 1 to 3 below).
`rig` does the rest, per model:
  1. imports the source, removes the props that are not the body (the spec's "exclude"), joins the pieces (welding a
     scan's duplicated seam vertices with "weld"), scales it to the spec's height with the feet on z = 0, centred,
     facing -Y, and decimates it to "faces" if it has more;
  2. copies Ch45's armature and moves its joints onto the spec's joints (the spine, the clavicles and the fingers are
     derived: the fingers follow the hand's frame, scaled to the hand's length);
  3. weights: a closed shell around the whole body (every surface thickened, then voxel-remeshed, so open cloth and
     separate pieces are one watertight surface) takes bone-heat weights, which are copied to the real mesh by nearest
     surface; the spec's "pieces" keep a piece on its bones, the fingers' weights go to the hand (rigid hands: the model
     keeps its own fingers), the spec's "limbs" redo by distance the arms the source pose folds or fuses to the body
     (and, with "cut", separate them from it); then smoothed, at most 4 bones per vertex;
  4. poses that armature onto Ch45's rest: each bone turns (and stretches along itself) to Ch45's bone; the hips, the
     chest and the head also turn to Ch45's facing, so a model posed sideways ends up facing forward;
  5. applies that pose to the mesh (with "tear", removing the faces it stretched more than that many times; the holes
     the cuts and the tear open are capped), binds it to Ch45's own armature and exports <out>.fbx (armature + mesh,
     materials by name; Unity builds them from the processed textures);
  6. renders the rigged model in its rest pose (also coloured by bone) and in a test pose (arms, elbows, knees, hips,
     spine) to review the deformation (<out>_rest_*.png, <out>_rest_weights_*.png, <out>_test_*.png).
"""
import json
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Quaternion, Vector

P = "mixamorig1:"
CH45 = "Assets/Characters/Player/character.fbx"
SIDES = (("Left", 1.0), ("Right", -1.0))
FINGERS = ("Thumb", "Index", "Middle", "Ring", "Pinky")


def argv():
    a = sys.argv[sys.argv.index("--") + 1:]
    return a[0], a[1], a[2], a[3]


def project(path):
    return os.path.join(os.environ.get("WW_PROJECT", "."), path)


def source(path):
    """A download from WW_SOURCES, or a file of the project (Logs/..., Assets/...)."""
    if path.startswith(("Logs/", "Assets/")):
        return project(path)
    return os.path.join(os.environ.get("WW_SOURCES", "."), path)


# ─── Scene ──────────────────────────────────────────────────────────────────────

def select_only(objs, active=None):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = active or (objs[0] if objs else None)


def delete(objs):
    for o in list(objs):
        bpy.data.objects.remove(o, do_unlink=True)


def import_file(path):
    before = set(bpy.data.objects)
    ext = path.lower().rsplit(".", 1)[-1]
    if ext == "fbx":
        bpy.ops.import_scene.fbx(filepath=path)
    elif ext in ("glb", "gltf"):
        bpy.ops.import_scene.gltf(filepath=path)
    elif ext == "obj":
        bpy.ops.wm.obj_import(filepath=path)
    else:
        raise ValueError(f"formato no soportado: {path}")
    return [o for o in bpy.data.objects if o not in before]


def under(o, names):
    while o is not None:
        if o.name.split(".")[0] in names:
            return True
        o = o.parent
    return False


def prepare_body(spec):
    """The model as one mesh: props removed, transforms applied, normalized (height, feet on 0, centred, facing -Y)."""
    objs = import_file(source(spec["source"]))
    exclude = set(spec.get("exclude", []))
    delete([o for o in objs if under(o, exclude)])
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    for o in meshes:
        mw = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = mw
    delete([o for o in bpy.context.scene.objects if o.type != "MESH"])
    # Each piece keeps its name in a vertex group, for the spec's "pieces" (which bones may move it)
    for o in meshes:
        g = o.vertex_groups.new(name="piece:" + o.name.split(".")[0])
        g.add(list(range(len(o.data.vertices))), 1.0, "REPLACE")
    select_only(meshes)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if len(meshes) > 1:
        bpy.ops.object.join()
    body = bpy.context.view_layer.objects.active
    body.name = spec["name"]
    if spec.get("rotate_z"):
        body.rotation_euler = (0, 0, math.radians(spec["rotate_z"]))
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
    lo, hi = bounds(body)
    s = spec.get("height", 1.85) / (hi.z - lo.z)
    body.scale = (s, s, s)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    lo, hi = bounds(body)
    body.location = (-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z)
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)
    if spec.get("weld"):
        weld(body)
    faces = spec.get("faces")
    if faces and len(body.data.polygons) > faces:
        m = body.modifiers.new("decimate", "DECIMATE")
        m.ratio = faces / len(body.data.polygons)
        m.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=m.name)
    print(f"BODY {body.name}: {len(body.data.vertices)} v, {len(body.data.polygons)} f, materials {[m.name for m in body.data.materials if m]}")
    return body


def bounds(o):
    pts = [o.matrix_world @ v.co for v in o.data.vertices]
    return Vector(map(min, *pts)), Vector(map(max, *pts))


def import_ch45():
    """Ch45's armature alone, its transforms applied (bones in metres, Z up, facing -Y)."""
    objs = import_file(project(CH45))
    arm = next(o for o in objs if o.type == "ARMATURE")
    delete([o for o in objs if o is not arm])
    select_only([arm])
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    arm.name = "Ch45"
    return arm


def rest(arm):
    return {b.name: (b.head_local.copy(), b.tail_local.copy(), b.matrix_local.to_3x3().copy()) for b in arm.data.bones}


# ─── Joints ─────────────────────────────────────────────────────────────────────

def spec_joints(spec):
    j = {k: Vector(v) for k, v in spec["joints"].items()}
    if spec.get("mirror", True):
        for k, v in list(j.items()):
            if k.startswith("Left") and "Right" + k[4:] not in j:
                j["Right" + k[4:]] = Vector((-v.x, v.y, v.z))
    return j


def frame(y, side):
    """Orthonormal frame (columns X, Y, Z) with Y along y and X toward side."""
    y = y.normalized()
    x = (side - y * side.dot(y)).normalized()
    z = x.cross(y)
    return Matrix((x, y, z)).transposed()


def targets(spec, ref):
    """Target head and tail of every Ch45 bone on the model."""
    j = spec_joints(spec)
    H = {}
    hip, neck = j["Hips"], j["Neck"]
    rh = lambda n: ref[P + n][0]
    span = (rh("Neck") - rh("Hips")).length
    for n in ("Spine", "Spine1", "Spine2"):
        f = (rh(n) - rh("Hips")).length / span
        H[n] = hip.lerp(neck, f)
    H["Hips"], H["Neck"], H["Head"], H["HeadTop_End"] = hip, neck, j["Head"], j["HeadTop"]
    for side, _ in SIDES:
        H[side + "Shoulder"] = neck.lerp(j[side + "Arm"], 0.33)
        for n in ("Arm", "ForeArm", "Hand", "UpLeg", "Leg", "Foot", "ToeBase"):
            H[side + n] = j[side + n]
        toe = j.get(side + "Toe_End")
        if toe is None:
            d = (j[side + "ToeBase"] - j[side + "Foot"]).normalized()
            toe = j[side + "ToeBase"] + d * (rh(side + "Toe_End") - rh(side + "ToeBase")).length
        H[side + "Toe_End"] = toe
        # Fingers: Ch45's hand frame (wrist to middle fingertip, thumb side) mapped onto the model's, scaled
        tipA = ref[P + side + "HandMiddle4"][1]
        thumbA = ref[P + side + "HandThumb4"][1]
        wA = rh(side + "Hand")
        wT, tipT = j[side + "Hand"], j[side + "HandTip"]
        # Without the thumb's tip on the spec, the thumb points forward (-Y), as in an A or T pose
        thumbT = j.get(side + "Thumb", wT + Vector((0, -0.05, 0)))
        FA, FT = frame(tipA - wA, thumbA - wA), frame(tipT - wT, thumbT - wT)
        R = FT @ FA.transposed()
        s = (tipT - wT).length / (tipA - wA).length
        for f in FINGERS:
            for i in range(1, 5):
                n = f"{side}Hand{f}{i}"
                H[n] = wT + R @ (rh(n) - wA) * s
                if i == 4:
                    H[n + "_tail"] = wT + R @ (ref[P + n][1] - wA) * s
    return H


def fit_armature(src, spec, ref):
    """A copy of Ch45's armature with its joints on the model; the end bones do not deform (as in Ch45)."""
    select_only([src])
    bpy.ops.object.duplicate()
    fit = bpy.context.view_layer.objects.active
    fit.name = "Fit"
    H = targets(spec, ref)
    bpy.ops.object.mode_set(mode="EDIT")
    eb = fit.data.edit_bones
    for b in eb:
        b.use_connect = False
    for b in eb:
        n = b.name[len(P):]
        hA, tA, _ = ref[b.name]
        head = H.get(n, None)
        if head is None:
            continue
        # The tail: on the child whose head Ch45's tail touches, or Ch45's tail turned and scaled with the bone
        child = next((c for c in b.children if (ref[c.name][0] - tA).length < 0.002 and c.name[len(P):] in H), None)
        if n + "_tail" in H:
            tail = H[n + "_tail"]
        elif child is not None:
            tail = H[child.name[len(P):]]
        else:
            refc = next((c for c in b.children if c.name[len(P):] in H), None)
            if refc is not None:
                dA, dT = ref[refc.name][0] - hA, H[refc.name[len(P):]] - head
            elif b.parent is not None and b.parent.name[len(P):] in H:
                dA, dT = hA - ref[b.parent.name][0], head - H[b.parent.name[len(P):]]
            else:
                dA, dT = tA - hA, tA - hA
            q = dA.rotation_difference(dT) if dA.length > 1e-6 and dT.length > 1e-6 else Quaternion()
            s = dT.length / dA.length if dA.length > 1e-6 else 1.0
            tail = head + q @ (tA - hA) * s
        b.head, b.tail = head, tail
    bpy.ops.object.mode_set(mode="OBJECT")
    for b in fit.data.bones:
        b.use_deform = not (b.name.endswith("_End") or b.name.endswith("4"))
        b.inherit_scale = "NONE"
    return fit


# ─── Weights ────────────────────────────────────────────────────────────────────

def weight(body, fit, spec):
    """Bone-heat weights on a closed shell around the body, copied to the body by nearest surface. Returns the
    vertices on the rims that the limbs' cuts opened."""
    proxy = bpy.data.objects.new("Proxy", body.data.copy())
    bpy.context.scene.collection.objects.link(proxy)
    sol = proxy.modifiers.new("solidify", "SOLIDIFY")
    voxel = spec.get("voxel", 0.01)
    sol.thickness = voxel * 1.5
    sol.offset = 0.0
    rem = proxy.modifiers.new("remesh", "REMESH")
    rem.mode = "VOXEL"
    rem.voxel_size = voxel
    dg = bpy.context.evaluated_depsgraph_get()
    mesh = bpy.data.meshes.new_from_object(proxy.evaluated_get(dg))
    proxy.modifiers.clear()
    proxy.data = mesh
    # The remeshed shell has no per-piece data: its piece groups would overwrite the body's in the transfer
    proxy.vertex_groups.clear()
    if len(proxy.data.polygons) > 120000:
        select_only([proxy])
        d = proxy.modifiers.new("dec", "DECIMATE")
        d.ratio = 120000 / len(proxy.data.polygons)
        bpy.ops.object.modifier_apply(modifier=d.name)
    print(f"PROXY {len(proxy.data.vertices)} v, {len(proxy.data.polygons)} f")
    select_only([proxy, fit], fit)
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    used = {x.group for vtx in proxy.data.vertices for x in vtx.groups if x.weight > 0.01}
    empty = [g.name[len(P):] for g in proxy.vertex_groups if g.index not in used and fit.data.bones[g.name].use_deform]
    print(f"WEIGHTS proxy groups {len(proxy.vertex_groups)}, huesos sin peso: {empty}")
    dt = body.modifiers.new("dt", "DATA_TRANSFER")
    dt.object = proxy
    dt.use_vert_data = True
    dt.data_types_verts = {"VGROUP_WEIGHTS"}
    dt.vert_mapping = "POLYINTERP_NEAREST"
    dt.layers_vgroup_select_src = "ALL"
    dt.layers_vgroup_select_dst = "NAME"
    select_only([body])
    bpy.ops.object.datalayout_transfer(modifier=dt.name)
    bpy.ops.object.modifier_apply(modifier=dt.name)
    locked = restrict(body, spec)
    # Before the limbs: a finger's weight on what the hand touched (a cheek) must go when the arm's weights are redone
    rigid_hands(body)
    rim = limbs(body, fit, spec, locked)
    drop_pieces(body)
    bpy.ops.object.mode_set(mode="WEIGHT_PAINT")
    bpy.ops.object.vertex_group_smooth(group_select_mode="ALL", factor=0.5, repeat=2)
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.vertex_group_clean(group_select_mode="ALL", limit=0.01)
    bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
    unweighted = [vtx for vtx in body.data.vertices if not any(x.weight > 0 for x in vtx.groups)]
    # Cleaning drops the weights below 1 %: a vertex left without any goes whole to its nearest bone
    deform = [b for b in fit.data.bones if b.use_deform and b.name in body.vertex_groups]
    for vtx in unweighted:
        b = min(deform, key=lambda b: segment_distance(vtx.co, b.head_local, b.tail_local))
        body.vertex_groups[b.name].add([vtx.index], 1.0, "REPLACE")
    print(f"WEIGHTS body groups {len(body.vertex_groups)}, vértices sin peso {len(unweighted)} (al hueso más cercano)")
    delete([proxy])
    return rim


def segment_distance(p, a, b):
    ab = b - a
    t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-9)))
    return (a + ab * t - p).length


def restrict(body, spec):
    """The spec's "pieces" ({piece: [bones]}): a separate piece (a hood, a collar) moves only with those bones, so a hand
    that touched it in the source pose does not drag it. Returns the vertices so locked."""
    vg = body.vertex_groups
    index = {g.index: g.name for g in vg}
    locked = set()
    for piece, bones in spec.get("pieces", {}).items():
        pg = vg.get("piece:" + piece)
        allowed = [vg[P + b].index for b in bones if P + b in vg]
        if pg is None or not allowed:
            print(f"RESTRICT sin pieza o huesos: {piece}")
            continue
        n = 0
        for v in body.data.vertices:
            if not any(x.group == pg.index for x in v.groups):
                continue
            n += 1
            locked.add(v.index)
            for x in list(v.groups):
                name = index[x.group]
                if name.startswith(P) and x.group not in allowed:
                    vg[name].remove([v.index])
            if not any(x.group in allowed and x.weight > 0 for x in v.groups):
                vg[index[allowed[0]]].add([v.index], 1.0, "REPLACE")
        print(f"RESTRICT {piece}: {n} vértices solo con {bones}")
    return locked


def drop_pieces(body):
    for g in [g for g in body.vertex_groups if g.name.startswith("piece:")]:
        body.vertex_groups.remove(g)


def bone_segment(b):
    """A bone as a segment; the hand reaches to the fingertips (twice its length)."""
    if b.name.endswith("Hand"):
        return b.head_local, b.head_local + (b.tail_local - b.head_local) * 2.0
    return b.head_local, b.tail_local


class Islands:
    """Union-find over the mesh's vertices."""

    def __init__(self, n):
        self.p = list(range(n))

    def find(self, a):
        while self.p[a] != a:
            self.p[a] = self.p[self.p[a]]
            a = self.p[a]
        return a

    def join(self, a, b):
        self.p[self.find(a)] = self.find(b)


def limbs(body, fit, spec, locked):
    """The spec's "limbs" ([{"bones": [...], "radius": m, "radii": {bone: m}}]): a limb posed against the body or folded on itself (an arm
    behind the back, an elbow bent to draw a bow) takes bad bone-heat weights, because the shell fuses what touches.
    Its weights are redone by distance. Candidates: the vertices whose nearest bone (of all) is one of the limb's,
    within the radius, outside the locked pieces. Of the candidates nearest to each bone of the limb, only the largest
    patch (joined by the mesh's edges) belongs to the limb, plus any loose part that lies wholly within it (a sleeve):
    the skin of a neck the forearm crossed is a candidate of the forearm, but a patch apart from the forearm's own. A
    loose part smaller than 25 cm is never split: it goes whole where the bone nearest its centre goes. A limb's
    vertex is split between its two nearest bones of the limb; every other vertex loses the limb's bones.
    With "cut" (a scan whose arms are fused to the body), the faces between the limb and the rest are removed except
    within "keep" m (default 0.12) of the limb's root joint, before any smoothing: the limb comes away whole and the
    rims are capped after the conform. Returns the rim vertices."""
    vg = body.vertex_groups
    deform = [b for b in fit.data.bones if b.use_deform and b.name in vg]
    segs = {b.name: bone_segment(b) for b in deform}
    verts = body.data.vertices
    edges = [tuple(e.vertices) for e in body.data.edges]
    pieces = Islands(len(verts))
    for a, b in edges:
        pieces.join(a, b)
    piece_size = {}
    for v in verts:
        k = pieces.find(v.index)
        piece_size[k] = piece_size.get(k, 0) + 1
    dist = [{n: segment_distance(v.co, *segs[n]) for n in segs} for v in verts]
    parts = {}
    for v in verts:
        parts.setdefault(pieces.find(v.index), []).append(v.index)
    small = {}
    for k, m in parts.items():
        pts = [verts[i].co for i in m]
        if len(pts) > 1 and max(Vector(map(max, *pts)) - Vector(map(min, *pts))) < 0.25:
            small[k] = m
    cut, rim = set(), set()
    for limb in spec.get("limbs", []):
        chain = [P + n for n in limb["bones"] if P + n in vg]
        r, radii = limb["radius"], limb.get("radii", {})
        cand = set()
        for v in verts:
            d = dist[v.index]
            nearest = min(d, key=d.get)
            if v.index not in locked and nearest in chain and d[nearest] <= radii.get(nearest[len(P):], r):
                cand.add(v.index)
        # Patches of the candidates nearest to the same bone; each bone keeps its largest patch
        bone_of = {i: min(dist[i], key=dist[i].get) for i in cand}
        patches = Islands(len(verts))
        for a, b in edges:
            if a in cand and b in cand and bone_of[a] == bone_of[b]:
                patches.join(a, b)
        members = {}
        for i in cand:
            members.setdefault(patches.find(i), []).append(i)
        largest = {}
        for k, m in members.items():
            n = bone_of[m[0]]
            if n not in largest or len(m) > len(members[largest[n]]):
                largest[n] = k
        owned = set()
        for k in largest.values():
            owned.update(members[k])
        # A loose part that lies wholly within the limb (a sleeve) is the limb's too
        whole = {}
        for i in cand:
            whole[pieces.find(i)] = whole.get(pieces.find(i), 0) + 1
        owned.update(i for i in cand if whole[pieces.find(i)] == piece_size[pieces.find(i)])
        # A small loose part (a hand modelled apart, a bandage) is never split: it goes whole to the limb when the bone
        # nearest its centre is the limb's (the fingertips on the face come with the hand), and whole out otherwise
        for k, m in small.items():
            c = sum((verts[i].co for i in m), Vector()) / len(m)
            d = {n: segment_distance(c, *segs[n]) for n in segs}
            if min(d, key=d.get) in chain and not any(i in locked for i in m):
                owned.update(m)
            else:
                owned.difference_update(m)
        freed = 0
        for v in verts:
            i = v.index
            had = any(vg[x.group].name in chain and x.weight > 0 for x in v.groups)
            if i not in owned and not had:
                continue
            d = dist[i]
            for n in chain:
                vg[n].remove([i])
            if i in owned:
                best = sorted(chain, key=d.get)[:2]
                w = [1.0 / max(d[n], 0.005) ** 6 for n in best]
                for x in list(v.groups):
                    vg[x.group].remove([i])
                for n, wn in zip(best, w):
                    vg[n].add([i], wn / sum(w), "REPLACE")
            else:
                freed += 1
                if not any(x.weight > 0 for x in v.groups):
                    rest = min((n for n in d if n not in chain), key=d.get)
                    vg[rest].add([i], 1.0, "REPLACE")
        print(f"LIMB {limb['bones']}: {len(owned)} de {len(cand)} candidatos del miembro, {freed} liberados")
        if limb.get("cut"):
            root = fit.data.bones[chain[0]].head_local
            keep = limb.get("keep", 0.12)
            for poly in body.data.polygons:
                inside = [i in owned for i in poly.vertices]
                if any(inside) and not all(inside) and (Vector(poly.center) - root).length > keep:
                    cut.add(poly.index)
                    rim.update(poly.vertices)
    if cut:
        bm = bmesh.new()
        bm.from_mesh(body.data)
        bm.faces.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[bm.faces[i] for i in cut], context="FACES_ONLY")
        bm.to_mesh(body.data)
        bm.free()
        print(f"CUT {len(cut)} caras entre los miembros y el cuerpo")
    return rim


def weld(body):
    """Joins the vertices a scan duplicates along its UV seams (the UVs stay per corner), so the mesh is one surface."""
    bm = bmesh.new()
    bm.from_mesh(body.data)
    n = len(bm.verts)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bm.to_mesh(body.data)
    bm.free()
    print(f"WELD {n - len(body.data.vertices)} vértices duplicados unidos")


def tear(body, before, ratio, cut_rim):
    """Faces the conform stretched more than `ratio` times (skin that joined a limb to the body it touched) are removed,
    and every hole that opens, or that the limbs' cuts opened (`cut_rim`), is closed with a cap that takes the texture
    of its rim."""
    bm = bmesh.new()
    bm.from_mesh(body.data)
    bm.verts.ensure_lookup_table()
    torn, rim = [], {bm.verts[i] for i in cut_rim}
    for f in (bm.faces if ratio else []):
        for e in f.edges:
            l0 = (before[e.verts[0].index] - before[e.verts[1].index]).length
            if (e.verts[0].co - e.verts[1].co).length > max(l0, 0.004) * ratio:
                torn.append(f)
                rim.update(f.verts)
                break
    bmesh.ops.delete(bm, geom=torn, context="FACES_ONLY")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    opened = [e for e in bm.edges if e.is_boundary and e.verts[0] in rim and e.verts[1] in rim]
    caps = bmesh.ops.holes_fill(bm, edges=opened, sides=0)["faces"]
    tris = set(bmesh.ops.triangulate(bm, faces=caps, quad_method="BEAUTY", ngon_method="BEAUTY")["faces"])
    uv = bm.loops.layers.uv.active
    if uv is not None:
        for f in tris:
            for loop in f.loops:
                src = next((l for l in loop.vert.link_loops if l.face not in tris), None)
                if src is not None:
                    loop[uv].uv = src[uv].uv
    bm.to_mesh(body.data)
    bm.free()
    print(f"TEAR {len(torn)} caras estiradas más de x{ratio} quitadas, {len(caps)} huecos cerrados")


def rigid_hands(body):
    """The fingers' weights go to their hand: the model's fingers keep their own relaxed shape (a curled hand on a bone
    that is straight in Ch45's rest would curl twice as much in every animation). The finger bones stay, for the grip."""
    for side, _ in SIDES:
        hand = body.vertex_groups.get(P + side + "Hand") or body.vertex_groups.new(name=P + side + "Hand")
        for g in [g for g in body.vertex_groups if g.name.startswith(P + side + "Hand") and g.name != hand.name]:
            for v in body.data.vertices:
                for x in v.groups:
                    if x.group == g.index and x.weight > 0:
                        hand.add([v.index], x.weight, "ADD")
            body.vertex_groups.remove(g)


# ─── Conform to Ch45 ────────────────────────────────────────────────────────────

FULL_FRAME = {
    # bone: (side reference on the model, side reference on Ch45): the bone also turns about itself to Ch45's facing
    "Hips": ("LeftUpLeg", "RightUpLeg"),
    "Spine2": ("LeftArm", "RightArm"),
}


def conform(body, fit, ch45, spec, ref, rim):
    """Poses `fit` onto Ch45's rest and bakes that pose into the body."""
    j = spec_joints(spec)
    H = targets(spec, ref)
    arm = body.modifiers.new("fit", "ARMATURE")
    arm.object = fit
    select_only([fit])
    bpy.ops.object.mode_set(mode="POSE")
    order = []
    def walk(b):
        order.append(b.name)
        for c in b.children:
            walk(c)
    for b in fit.data.bones:
        if b.parent is None:
            walk(b)
    for name in order:
        pb = fit.pose.bones[name]
        n = name[len(P):]
        hA, tA, _ = ref[name]
        bone = fit.data.bones[name]
        lenF, lenA = bone.length, (tA - hA).length
        if n in FULL_FRAME:
            l, r = FULL_FRAME[n]
            FT = frame(bone.tail_local - bone.head_local, H[l] - H[r])
            FA = frame(tA - hA, ref[P + l][0] - ref[P + r][0])
            rot = FA @ FT.transposed() @ bone.matrix_local.to_3x3()
        elif n == "Head" and "HeadFront" in j:
            FT = frame(bone.tail_local - bone.head_local, j["HeadFront"] - H["Head"])
            FA = frame(tA - hA, Vector((0, -1, 0)))
            rot = FA @ FT.transposed() @ bone.matrix_local.to_3x3()
        else:
            cur = pb.matrix.to_3x3()
            d = cur.col[1].normalized()
            rot = (d.rotation_difference((tA - hA).normalized())).to_matrix() @ cur.normalized()
        s = lenA / lenF if lenF > 1e-6 else 1.0
        pb.matrix = Matrix.Translation(hA) @ rot.normalized().to_4x4() @ Matrix.Diagonal((1.0, s, 1.0, 1.0))
        bpy.context.view_layer.update()
    bpy.ops.object.mode_set(mode="OBJECT")
    select_only([body])
    before = [v.co.copy() for v in body.data.vertices]
    bpy.ops.object.modifier_apply(modifier=arm.name)
    if spec.get("tear") or rim:
        tear(body, before, spec.get("tear"), rim)
    body.parent = ch45
    m = body.modifiers.new("Armature", "ARMATURE")
    m.object = ch45
    delete([fit])


# ─── Review renders ─────────────────────────────────────────────────────────────

def setup_render(height=1.95):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "MATERIAL"
    scene.render.resolution_x, scene.render.resolution_y = 700, 900
    if scene.world is None:
        scene.world = bpy.data.worlds.new("w")
    cam = bpy.data.cameras.new("cam")
    cam.type = "ORTHO"
    cam.ortho_scale = height * 1.12
    camo = bpy.data.objects.new("cam", cam)
    scene.collection.objects.link(camo)
    scene.camera = camo
    return camo


VIEWS = {
    "front": ((0, -6, 0.95), (math.radians(90), 0, 0)),
    "side": ((6, 0, 0.95), (math.radians(90), 0, math.radians(90))),
    "back": ((0, 6, 0.95), (math.radians(90), 0, math.radians(180))),
    "top": ((0, 0, 6), (0, 0, 0)),
}


def render(out, views=("front", "side")):
    camo = bpy.context.scene.camera
    for v in views:
        camo.location, camo.rotation_euler = VIEWS[v]
        bpy.context.scene.render.filepath = f"{out}_{v}.png"
        bpy.ops.render.render(write_still=True)


def grid():
    """A 5 cm grid labelled every 10 cm behind the model: the XZ plane (front and back views) and the YZ plane (side)."""
    mat = bpy.data.materials.new("grid")
    mat.diffuse_color = (0.75, 0.75, 0.75, 1)
    label = bpy.data.materials.new("label")
    label.diffuse_color = (1, 0.85, 0.2, 1)

    def line(a, b, w):
        cu = bpy.data.curves.new("l", "CURVE")
        cu.dimensions = "3D"
        cu.bevel_depth = w
        sp = cu.splines.new("POLY")
        sp.points.add(1)
        sp.points[0].co = (*a, 1)
        sp.points[1].co = (*b, 1)
        o = bpy.data.objects.new("l", cu)
        o.data.materials.append(mat)
        bpy.context.scene.collection.objects.link(o)

    def text(s, at, rot):
        cu = bpy.data.curves.new("t", "FONT")
        cu.body = s
        cu.size = 0.035
        o = bpy.data.objects.new("t", cu)
        o.location, o.rotation_euler = at, rot
        o.data.materials.append(label)
        o.show_in_front = True
        bpy.context.scene.collection.objects.link(o)

    front, side = (math.radians(90), 0, 0), (math.radians(90), 0, math.radians(90))
    for i in range(0, 42):
        z = i * 0.05
        w = 0.0018 if i % 2 == 0 else 0.0008
        line((-1.0, 0.7, z), (1.0, 0.7, z), w)
        line((-0.7, -1.0, z), (-0.7, 1.0, z), w)
        if i % 2 == 0:
            text(f"{z:.1f}", (-0.98, 0.69, z + 0.005), front)
            text(f"{z:.1f}", (-0.69, 0.98, z + 0.005), side)
    for i in range(-20, 21):
        x = i * 0.05
        w = 0.0018 if i % 2 == 0 else 0.0008
        line((x, 0.7, 0), (x, 0.7, 2.05), w)
        line((-0.7, x, 0), (-0.7, x, 2.05), w)
        if i % 2 == 0:
            text(f"{x:+.1f}", (x - 0.02, 0.69, -0.04), front)
            text(f"{x:+.1f}", (-0.69, x + 0.02, -0.04), side)


def paint_weights(body):
    """Each vertex in the colour of its heaviest bone (the side's arm in red, forearm green, hand blue; the trunk grey,
    the head yellow, the legs purple), to see in the source pose what each bone will move."""
    palette = {"Arm": (0.9, 0.15, 0.1), "ForeArm": (0.1, 0.8, 0.2), "Hand": (0.15, 0.3, 1.0), "Shoulder": (1.0, 0.55, 0.1),
               "Head": (1.0, 0.9, 0.1), "Neck": (0.8, 0.7, 0.3), "UpLeg": (0.6, 0.2, 0.8), "Leg": (0.8, 0.4, 0.9),
               "Foot": (0.4, 0.1, 0.5), "ToeBase": (0.4, 0.1, 0.5)}
    names = {g.index: g.name[len(P):] for g in body.vertex_groups}
    col = body.data.color_attributes.new("dominant", "FLOAT_COLOR", "POINT")
    for v in body.data.vertices:
        top = max(v.groups, key=lambda x: x.weight, default=None)
        n = names.get(top.group, "") if top else ""
        key = n.replace("Left", "").replace("Right", "")
        c = palette.get(key, (0.55, 0.55, 0.55))
        if n.startswith("Right"):
            c = tuple(x * 0.6 for x in c)
        col.data[v.index].color = (*c, 1.0)
    bpy.context.scene.display.shading.color_type = "VERTEX"


def markers(points, color=(1, 0.1, 0.1, 1)):
    mat = bpy.data.materials.new("marker")
    mat.diffuse_color = color
    for name, p in points.items():
        bpy.ops.mesh.primitive_uv_sphere_add(radius=0.012, location=p)
        o = bpy.context.view_layer.objects.active
        o.name = f"j_{name}"
        o.data.materials.append(mat)
        o.show_in_front = True


def test_pose(ch45):
    """Arms down and forward, elbows and knees bent, a step, the spine twisted: where weights would tear."""
    select_only([ch45])
    bpy.ops.object.mode_set(mode="POSE")
    pose = {
        "LeftArm": (0, 0, 70), "RightArm": (0, 0, -30), "RightForeArm": (0, 0, -70),
        "LeftForeArm": (0, -60, 0), "LeftUpLeg": (-50, 0, 0), "LeftLeg": (70, 0, 0),
        "RightUpLeg": (25, 0, 0), "Spine1": (0, 20, 0), "Neck": (0, 25, 0), "LeftHand": (40, 0, 0),
    }
    for n, e in pose.items():
        pb = ch45.pose.bones[P + n]
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = tuple(math.radians(x) for x in e)
    bpy.ops.object.mode_set(mode="OBJECT")


# ─── Main ───────────────────────────────────────────────────────────────────────

def main():
    mode, specs, name, out = argv()
    spec = json.load(open(specs, encoding="utf-8"))[name]
    spec["name"] = name
    bpy.ops.wm.read_factory_settings(use_empty=True)
    body = prepare_body(spec)
    if mode == "view":
        ch45 = import_ch45()
        H = targets(spec, rest(ch45)) if spec.get("joints") else {}
        delete([ch45])
        markers({k: v for k, v in H.items() if not ("Hand" in k and any(f in k for f in FINGERS) and not k.endswith("1"))})
        grid()
        setup_render()
        bpy.context.scene.display.shading.show_xray = True
        bpy.context.scene.display.shading.xray_alpha = 0.55
        render(out, ("front", "side", "back", "top"))
        return
    ch45 = import_ch45()
    ref = rest(ch45)
    fit = fit_armature(ch45, spec, ref)
    rim = weight(body, fit, spec)
    if mode == "weights":
        setup_render()
        paint_weights(body)
        render(out + "_weights", ("front", "side", "back", "top"))
        return
    conform(body, fit, ch45, spec, ref, rim)
    select_only([ch45, body], ch45)
    bpy.ops.export_scene.fbx(filepath=out + ".fbx", use_selection=True, object_types={"ARMATURE", "MESH"},
                             add_leaf_bones=False, bake_anim=False, use_armature_deform_only=False,
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="FACE", path_mode="STRIP", armature_nodetype="NULL")
    print(f"EXPORT {out}.fbx")
    setup_render()
    render(out + "_rest", ("front", "side"))
    paint_weights(body)
    render(out + "_rest_weights", ("front", "top"))
    bpy.context.scene.display.shading.color_type = "MATERIAL"
    test_pose(ch45)
    render(out + "_test", ("front", "side", "back"))


main()
