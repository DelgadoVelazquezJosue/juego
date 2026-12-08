# Blender (5.x) batch: ACCAD Open Motion Project BVH (actor Male2) -> FBX for Unity.
# blender -b --factory-startup -P bvh2fbx.py -- <bvh> <out_dir> <name> [<skeleton name>]
# - cm -> m (global_scale 0.01), Y up / -Z forward as the BVH, 30 fps as captured (like the CMU, Kinematica and
#   100STYLE takes), the whole take (the cuts are sub-clips in Unity)
# - the BVH rest pose (its offsets) is not a T-pose (the upper spine, the neck and the shoulders point sideways):
#   Unity's Humanoid takes the rest pose as the T-pose, and the retarget onto Ch45 came out twisted. So the take's
#   pose is recorded in armature space, the rest becomes a clean T-pose (spine up, arms out, legs down, feet
#   forward, facing -Y; see step 2 for the bones' twist) and every frame is keyed again on it: the motion is the
#   same, only the rest changes
# - the take starts with one frame in that T-pose (its frame 0; the motion starts at frame 1)
# - with <skeleton name>, also the skeleton alone in its rest pose (Character/<skeleton name>_Skeleton.fbx) for
#   the Unity Avatar of every take of that actor
# - the Male2 skeleton has Mixamo-like names (Hips, ToSpine, Spine, Spine1, LeftUpLeg...)
import bpy, json, os, sys
from mathutils import Matrix, Quaternion, Vector

argv = sys.argv[sys.argv.index("--") + 1:]
src, out, name = argv[0], argv[1], argv[2]
skeleton = argv[3] if len(argv) > 3 else None

UP, LEFT, FORWARD = Vector((0, 0, 1)), Vector((1, 0, 0)), Vector((0, -1, 0))
ANKLE_HEIGHT = 0.08  # m: the ankle joint of Male2 standing (D1, first frame)
# Bone -> (child whose joint it points at, direction in the T-pose)
AIM = {
    "ToSpine": ("Spine", UP), "Spine": ("Spine1", UP), "Spine1": ("Neck", UP), "Neck": ("Head", UP),
    "LeftArm": ("LeftForeArm", LEFT), "LeftForeArm": ("LeftHand", LEFT),
    "RightArm": ("RightForeArm", -LEFT), "RightForeArm": ("RightHand", -LEFT),
    "LeftUpLeg": ("LeftLeg", -UP), "LeftLeg": ("LeftFoot", -UP), "LeftFoot": ("LeftToeBase", (FORWARD - UP * 0.5).normalized()),
    "RightUpLeg": ("RightLeg", -UP), "RightLeg": ("RightFoot", -UP), "RightFoot": ("RightToeBase", (FORWARD - UP * 0.5).normalized()),
}

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.fps = 30
scene.render.fps_base = 1.0
bpy.ops.import_anim.bvh(filepath=src, global_scale=0.01, frame_start=0, use_fps_scale=True,
                        update_scene_fps=False, update_scene_duration=True,
                        rotate_mode='NATIVE', axis_forward='-Z', axis_up='Y')
arm = bpy.context.selected_objects[0]
arm.name = arm.data.name = name
# The factory scene ends at 250: end at the take's last frame
r = arm.animation_data.action.frame_range
scene.frame_start, scene.frame_end = int(r[0]), int(r[1])
view = bpy.context.view_layer
view.objects.active = arm

# Parents before children
bones = sorted(arm.pose.bones, key=lambda b: len(b.parent_recursive))


def update():
    view.update()


# 1. The take, in armature space
recorded = {}
for frame in range(scene.frame_start, scene.frame_end + 1):
    scene.frame_set(frame)
    recorded[frame] = {b.name: b.matrix.copy() for b in bones}

# 2. A clean T-pose as the rest. The bones' twist must be the actor's own (aiming each bone from the BVH rest by
#    the shortest arc left the hips 90° and the spine 170° away from the standing frames, which Humanoid read as
#    hips and spine bent double): the T-pose is built once from a standing frame of the actor (the first frame of
#    D1 "stand to ready"), each bone aimed from there, and kept in Male2_TPose.json (armature-space rotations) so
#    every take gets the same rest. The collarbones keep the actor's own droop (level, Humanoid read the ~40° droop
#    of every frame as shoulders pulled down past their range, and the arms hung), and each arm is twisted so its
#    elbow bends forward, as Humanoid's T-pose has it (else a bent elbow read as a straight arm)
TPOSE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "Male2_TPose.json")
pb = arm.pose.bones


def rotate_about(bone, rotation, pivot):
    m = Matrix.Translation(pivot) @ rotation.to_matrix().to_4x4() @ Matrix.Translation(-pivot)
    bone.matrix = m @ bone.matrix
    update()


if not os.path.exists(TPOSE):
    # The elbows' hinge, in each upper arm's own frame, from the guard at the end of the take (elbows bent)
    scene.frame_set(scene.frame_end)
    hinge = {}
    for upper, fore, hand in (("LeftArm", "LeftForeArm", "LeftHand"), ("RightArm", "RightForeArm", "RightHand")):
        axis = (pb[fore].head - pb[upper].head).normalized().cross((pb[hand].head - pb[fore].head).normalized())
        hinge[upper] = pb[upper].matrix.to_3x3().inverted() @ axis.normalized()
    scene.frame_set(scene.frame_start)
    hips = pb["Hips"]
    spine_dir = (pb["Neck"].head - hips.head).normalized()
    rotate_about(hips, spine_dir.rotation_difference(UP), hips.head.copy())
    side = pb["LeftUpLeg"].head - pb["RightUpLeg"].head
    side.z = 0.0
    rotate_about(hips, side.normalized().rotation_difference(LEFT), hips.head.copy())
    for b in bones:
        if b.name not in AIM:
            continue
        child, target = AIM[b.name]
        direction = (pb[child].head - b.head).normalized()
        rotate_about(b, direction.rotation_difference(target), b.head.copy())
        if b.name in hinge:
            # Twist the arm about itself so the elbow bends forward in the T-pose (Humanoid's hinge): its axis
            # vertical, down for the left arm (+X bending toward FORWARD) and up for the right one
            want = -UP if b.name.startswith("Left") else UP
            have = b.matrix.to_3x3() @ hinge[b.name]
            have = (have - target * have.dot(target)).normalized()
            angle = have.angle(want)
            if have.cross(want).dot(target) < 0.0:
                angle = -angle
            rotate_about(b, Quaternion(target, angle), b.head.copy())
    with open(TPOSE, "w") as f:
        json.dump({b.name: [list(r) for r in b.matrix.to_3x3()] for b in bones}, f, indent=1)
    print(f"[bvh2fbx] T-pose -> {TPOSE}")
with open(TPOSE) as f:
    tpose = {n: Matrix(r) for n, r in json.load(f).items()}

arm.animation_data.action = None
for b in bones:
    b.rotation_mode = 'QUATERNION'
    b.matrix_basis = Matrix.Identity(4)
update()
for b in bones:
    m = tpose[b.name].to_4x4()
    m.translation = b.head.copy()
    b.matrix = m
    update()

# The rest stands where Unity expects a T-pose: hips over the origin, ankles at the standing actor's ankle height
# (the BVH root offset is the hips at the take's first frame, so it changes from take to take, and with the legs
# straightened the feet ended 1.5 cm under the floor: Ch45 floated ~6 cm over the ground after the retarget)
world = arm.matrix_world
hips = pb["Hips"]
hips_w = world @ hips.head
ankle_w = min((world @ pb["LeftFoot"].head).z, (world @ pb["RightFoot"].head).z)
shift = world.to_3x3().inverted() @ Vector((-hips_w.x, -hips_w.y, ANKLE_HEIGHT - ankle_w))
m = hips.matrix.copy()
m.translation += shift
hips.matrix = m
update()

bpy.ops.object.mode_set(mode='POSE')
bpy.ops.pose.armature_apply(selected=False)
bpy.ops.object.mode_set(mode='OBJECT')

# 3. The take again, on the new rest, after one frame in the T-pose (frame start - 1, like the CMU takes' first
#    frame): the exporter writes the pose of the current frame as the bones' default pose, and Unity's Humanoid
#    import of a take that copies the actor's Avatar needs that default to be the Avatar's T-pose
first = scene.frame_start - 1
for b in bones:
    b.matrix_basis = Matrix.Identity(4)
    b.keyframe_insert("rotation_quaternion", frame=first)
    b.keyframe_insert("location", frame=first)
for frame in range(scene.frame_start, scene.frame_end + 1):
    scene.frame_set(frame)
    for b in bones:
        b.matrix = recorded[frame][b.name]
        update()
        b.keyframe_insert("rotation_quaternion", frame=frame)
        b.keyframe_insert("location", frame=frame)

scene.frame_start = first
scene.frame_set(first)

kw = dict(object_types={'ARMATURE'}, add_leaf_bones=False, apply_unit_scale=True,
          apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', use_armature_deform_only=False)
dst = os.path.join(out, "Animations", f"{name}.fbx")
os.makedirs(os.path.dirname(dst), exist_ok=True)
bpy.ops.export_scene.fbx(filepath=dst, bake_anim=True, bake_anim_use_all_bones=True,
                         bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False,
                         bake_anim_force_startend_keying=True, bake_anim_step=1.0,
                         bake_anim_simplify_factor=0.0, **kw)
print(f"[bvh2fbx] {name}: frames {scene.frame_start}-{scene.frame_end} -> {dst}")
if skeleton:
    skel = os.path.join(out, "Character", f"{skeleton}_Skeleton.fbx")
    os.makedirs(os.path.dirname(skel), exist_ok=True)
    arm.data.pose_position = 'REST'
    arm.animation_data_clear()
    bpy.ops.export_scene.fbx(filepath=skel, bake_anim=False, **kw)
    print(f"[bvh2fbx] skeleton -> {skel}")
