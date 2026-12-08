using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The lower part of the player's cape (2026-11-29, Axel: "los pies siguen atravesando la capa cuando corres"). The
/// Samurai Character's cape was skinned below the waist almost only to the hips (the thighs weighed 0.001): a sheet
/// fixed to the pelvis, and the heels, kicked up behind in the run, went through it. On Awake the cape's vertices
/// below the waist (its own material, Capa_mat) are re-skinned to 12 bones of its own, children of the hips: three
/// columns (left, middle, right) of four segments from the waist to the ankles, blended across columns and along
/// them. Each frame, after the animation and every bone correction (LateUpdate, order 200), the joints of those
/// columns hang as a light cloth: verlet points pulled toward where the cape hangs from the hips (stiffer near the
/// waist), with gravity, air drag (the cape trails behind a run), fixed segment lengths, the columns kept together,
/// and pushed out of capsules round the thighs, the shins and the feet and behind the hips: the legs move the cape
/// instead of passing through it. A teleport (checkpoint) puts it back at rest. Needs the mesh readable (Read/Write
/// on SamuraiCharacter.fbx). No allocations after Awake.
/// </summary>
[DefaultExecutionOrder(200)] // after the animation, the IK, the rig, the hurt reactions and the foot corrections
public class CapeCloth : MonoBehaviour
{
    /// <summary>The cape's material (its vertices are the submesh that uses it).</summary>
    public const string CapeMaterial = "Capa_mat";
    /// <summary>Columns across the cape and segments down it.</summary>
    public const int Columns = 3, Segments = 4;
    /// <summary>Height (m, from the hips, in their frame) of the top joint and length of each segment.</summary>
    public const float TopY = 0f, SegmentLength = 0.2f;

    [Tooltip("Pull (1/s) toward where the cape hangs from the hips: at the waist and at the hem.")]
    public float StiffnessTop = 22f, StiffnessHem = 5f;
    [Tooltip("Air drag (1/s): how fast the cape loses its own speed.")]
    public float Drag = 3f;
    [Tooltip("Room (m) kept between the cape and a leg's surface.")]
    public float Clearance = 0.035f;
    [Tooltip("Radius (m) of the thigh, the shin and the foot.")]
    public float ThighRadius = 0.11f, ShinRadius = 0.09f, FootRadius = 0.065f;
    [Tooltip("Closest (m, in the hips' frame, along their forward axis) the cape may come to the front of the body.")]
    public float BehindHips = -0.1f;

    /// <summary>The cape was found and re-skinned.</summary>
    public bool Ready { get; private set; }

    /// <summary>Deepest a cape point went into a leg's capsule this frame before being pushed out (m, tests).</summary>
    public float LastPenetration { get; private set; }

    private Transform _hips;
    private Transform[] _bones;              // [column * Segments + segment], at joint segment of its column
    private Vector3[] _rest;                 // joints in the hips' frame: [column * (Segments + 1) + joint]
    private Vector3[] _point, _previous;     // simulated joints in the world (joint 0 follows the hips)
    private Transform[] _capStart, _capEnd;
    private float[] _capRadius;
    private Vector3 _lastHips;
    private bool _started;

    private void Awake()
    {
        Animator animator = GetComponent<Animator>();
        if (animator == null || !animator.isHuman) { enabled = false; return; }
        _hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        SkinnedMeshRenderer skin = null;
        int sub = -1;
        foreach (SkinnedMeshRenderer smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Material[] mats = smr.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] != null && mats[i].name.StartsWith(CapeMaterial)) { skin = smr; sub = i; break; }
            if (skin != null) break;
        }
        if (_hips == null || skin == null || skin.sharedMesh == null || !skin.sharedMesh.isReadable)
        {
            if (skin != null && skin.sharedMesh != null && !skin.sharedMesh.isReadable)
                Debug.LogWarning("[Capa] La malla del jugador no es legible (Read/Write): la capa queda fija a la cadera.");
            enabled = false;
            return;
        }
        BuildRest();
        if (!Reskin(skin, sub)) { enabled = false; return; }
        BuildCapsules(animator);
        _point = new Vector3[_rest.Length];
        _previous = new Vector3[_rest.Length];
        Ready = true;
    }

    /// <summary>The joints at rest, in the hips' frame: behind the body, wider and deeper toward the hem.</summary>
    private void BuildRest()
    {
        _rest = new Vector3[Columns * (Segments + 1)];
        for (int c = 0; c < Columns; c++)
            for (int j = 0; j <= Segments; j++)
            {
                float y = TopY - j * SegmentLength;
                float down = Mathf.Clamp01(-y / (Segments * SegmentLength));
                float x = (c - 1) * Spacing(y);
                float z = -0.236f - 0.075f * down;   // the cape's depth behind the hips, measured on the model
                _rest[c * (Segments + 1) + j] = new Vector3(x, y, z);
            }
    }

    /// <summary>Distance (m) between two columns at height <paramref name="y"/> (the cape flares toward the hem).</summary>
    private static float Spacing(float y) => 0.2f + 0.08f * Mathf.Clamp01(-y / (Segments * SegmentLength));

    /// <summary>
    /// A copy of the mesh with the cape below the waist weighted to the new bones (blended in over the top 0.25 m),
    /// at most four influences per vertex, the strongest kept.
    /// </summary>
    private bool Reskin(SkinnedMeshRenderer skin, int sub)
    {
        Mesh source = skin.sharedMesh;
        Transform[] oldBones = skin.bones;
        int hipsIndex = System.Array.IndexOf(oldBones, _hips);
        if (hipsIndex < 0) return false;
        Matrix4x4[] oldBind = source.bindposes;
        Matrix4x4 meshToHips = oldBind[hipsIndex];

        // The bones, children of the hips at their rest joint, turned as the hips
        _bones = new Transform[Columns * Segments];
        var bones = new Transform[oldBones.Length + _bones.Length];
        var bind = new Matrix4x4[oldBind.Length + _bones.Length];
        System.Array.Copy(oldBones, bones, oldBones.Length);
        System.Array.Copy(oldBind, bind, oldBind.Length);
        for (int c = 0; c < Columns; c++)
            for (int s = 0; s < Segments; s++)
            {
                var bone = new GameObject($"Capa_{c}_{s}").transform;
                bone.SetParent(_hips, false);
                Vector3 at = _rest[c * (Segments + 1) + s];
                bone.localPosition = at;
                bone.localRotation = Quaternion.identity;
                bone.localScale = Vector3.one;
                int b = c * Segments + s;
                _bones[b] = bone;
                bones[oldBones.Length + b] = bone;
                bind[oldBind.Length + b] = Matrix4x4.Translate(-at) * meshToHips;
            }

        Mesh mesh = Instantiate(source);
        mesh.name = source.name + "_Capa";
        Vector3[] vertices = mesh.vertices;
        BoneWeight[] weights = mesh.boneWeights;
        var cape = new HashSet<int>(mesh.GetTriangles(sub));
        var pairs = new List<KeyValuePair<int, float>>(12);
        foreach (int v in cape)
        {
            Vector3 q = meshToHips.MultiplyPoint3x4(vertices[v]);
            float t = Mathf.Clamp01((0.05f - q.y) / 0.25f);
            float w = t * t * (3f - 2f * t);
            if (w <= 0f) continue;
            // Along the columns: between the middles of two segments
            float s = (TopY - q.y - SegmentLength * 0.5f) / SegmentLength;
            int k0 = Mathf.Clamp(Mathf.FloorToInt(s), 0, Segments - 1);
            float f = s < 0f ? 0f : Mathf.Clamp01(s - k0);
            int k1 = Mathf.Min(k0 + 1, Segments - 1);
            // Across: between two columns
            float u = Mathf.Clamp(q.x / Spacing(q.y), -1f, 1f) + 1f;
            int c0 = Mathf.Min(Mathf.FloorToInt(u), Columns - 2);
            float g = Mathf.Clamp01(u - c0);
            int c1 = c0 + 1;

            pairs.Clear();
            BoneWeight old = weights[v];
            Add(pairs, old.boneIndex0, old.weight0 * (1f - w));
            Add(pairs, old.boneIndex1, old.weight1 * (1f - w));
            Add(pairs, old.boneIndex2, old.weight2 * (1f - w));
            Add(pairs, old.boneIndex3, old.weight3 * (1f - w));
            int n = oldBones.Length;
            Add(pairs, n + c0 * Segments + k0, w * (1f - g) * (1f - f));
            Add(pairs, n + c1 * Segments + k0, w * g * (1f - f));
            Add(pairs, n + c0 * Segments + k1, w * (1f - g) * f);
            Add(pairs, n + c1 * Segments + k1, w * g * f);
            pairs.Sort((a, b) => b.Value.CompareTo(a.Value));
            float total = 0f;
            for (int i = 0; i < 4 && i < pairs.Count; i++) total += pairs[i].Value;
            if (total <= 0f) continue;
            var bw = new BoneWeight();
            if (pairs.Count > 0) { bw.boneIndex0 = pairs[0].Key; bw.weight0 = pairs[0].Value / total; }
            if (pairs.Count > 1) { bw.boneIndex1 = pairs[1].Key; bw.weight1 = pairs[1].Value / total; }
            if (pairs.Count > 2) { bw.boneIndex2 = pairs[2].Key; bw.weight2 = pairs[2].Value / total; }
            if (pairs.Count > 3) { bw.boneIndex3 = pairs[3].Key; bw.weight3 = pairs[3].Value / total; }
            weights[v] = bw;
        }
        mesh.boneWeights = weights;
        mesh.bindposes = bind;
        skin.bones = bones;
        skin.sharedMesh = mesh;
        return true;
    }

    private static void Add(List<KeyValuePair<int, float>> pairs, int bone, float weight)
    {
        if (weight <= 1e-4f) return;
        for (int i = 0; i < pairs.Count; i++)
            if (pairs[i].Key == bone) { pairs[i] = new KeyValuePair<int, float>(bone, pairs[i].Value + weight); return; }
        pairs.Add(new KeyValuePair<int, float>(bone, weight));
    }

    /// <summary>The legs' capsules: thigh (hip to knee), shin (knee to ankle) and foot (ankle to toes), both sides.</summary>
    private void BuildCapsules(Animator animator)
    {
        HumanBodyBones[] from = { HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot,
                                  HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot };
        HumanBodyBones[] to = { HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes,
                                HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.RightToes };
        float[] radius = { ThighRadius, ShinRadius, FootRadius, ThighRadius, ShinRadius, FootRadius };
        _capStart = new Transform[from.Length];
        _capEnd = new Transform[from.Length];
        _capRadius = new float[from.Length];
        for (int i = 0; i < from.Length; i++)
        {
            _capStart[i] = animator.GetBoneTransform(from[i]);
            _capEnd[i] = animator.GetBoneTransform(to[i]);
            _capRadius[i] = radius[i];
        }
    }

    private void LateUpdate()
    {
        if (!Ready) return;
        float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
        Vector3 hips = _hips.position;
        if (!_started || (hips - _lastHips).sqrMagnitude > 4f) Reset();
        _lastHips = hips;
        LastPenetration = 0f;
        if (dt > 0f) Step(dt);
        Pose();
    }

    /// <summary>Every joint at rest where the hips hang it now, still.</summary>
    private void Reset()
    {
        for (int i = 0; i < _rest.Length; i++)
            _point[i] = _previous[i] = _hips.TransformPoint(_rest[i]);
        _started = true;
    }

    private void Step(float dt)
    {
        float drag = Mathf.Exp(-Drag * dt);
        Vector3 gravity = Physics.gravity * (dt * dt);
        for (int c = 0; c < Columns; c++)
        {
            int top = c * (Segments + 1);
            _point[top] = _previous[top] = _hips.TransformPoint(_rest[top]);
            for (int j = 1; j <= Segments; j++)
            {
                int i = top + j;
                Vector3 p = _point[i];
                Vector3 velocity = (p - _previous[i]) * drag;
                _previous[i] = p;
                p += velocity + gravity;
                float stiffness = Mathf.Lerp(StiffnessTop, StiffnessHem, (j - 1) / (float)(Segments - 1));
                p = Vector3.Lerp(p, _hips.TransformPoint(_rest[i]), 1f - Mathf.Exp(-stiffness * dt));
                _point[i] = p;
            }
        }
        for (int iteration = 0; iteration < 4; iteration++)
        {
            for (int c = 0; c < Columns; c++)
            {
                int top = c * (Segments + 1);
                for (int j = 1; j <= Segments; j++)
                {
                    int i = top + j;
                    // Its segment keeps its length from the joint above (which holds)
                    Vector3 d = _point[i] - _point[i - 1];
                    float length = d.magnitude;
                    if (length > 1e-5f) _point[i] = _point[i - 1] + d * (SegmentLength / length);
                    // The neighbouring column stays close: the sheet does not tear nor bunch up
                    if (c + 1 < Columns)
                    {
                        int k = i + Segments + 1;
                        float rest = Vector3.Distance(_rest[i], _rest[k]);
                        Vector3 across = _point[k] - _point[i];
                        float span = across.magnitude;
                        float clamped = Mathf.Clamp(span, rest * 0.8f, rest * 1.25f);
                        if (span > 1e-5f && !Mathf.Approximately(span, clamped))
                        {
                            Vector3 fix = across * ((span - clamped) / span * 0.5f);
                            _point[i] += fix;
                            _point[k] -= fix;
                        }
                    }
                    _point[i] = Collide(_point[i]);
                }
            }
            // (2026-12-02, Axel: "que los pies no le atraviesen su capa") the joints are 0.2 m apart and the legs slipped
            // between them: every segment down a column and across to the next is kept out of the legs too
            for (int c = 0; c < Columns; c++)
            {
                int top = c * (Segments + 1);
                for (int j = 1; j <= Segments; j++)
                {
                    int i = top + j;
                    CollideSegment(i - 1, i, j == 1);
                    if (c + 1 < Columns) CollideSegment(i, i + Segments + 1, false);
                }
            }
        }
    }

    /// <summary>
    /// The cloth's segment between joints <paramref name="u"/> and <paramref name="v"/> out of every leg capsule: the
    /// push is shared by its two ends by where the leg touches it (all on <paramref name="v"/> when <paramref name="u"/>
    /// hangs from the hips).
    /// </summary>
    private void CollideSegment(int u, int v, bool uFixed)
    {
        for (int k = 0; k < _capStart.Length; k++)
        {
            if (_capStart[k] == null || _capEnd[k] == null) continue;
            Vector3 p = _point[u], q = _point[v];
            ClosestPoints(p, q, _capStart[k].position, _capEnd[k].position, out float s, out Vector3 onCloth, out Vector3 onLeg);
            Vector3 off = onCloth - onLeg;
            float r = _capRadius[k] + Clearance, distance = off.magnitude;
            if (distance >= r) continue;
            LastPenetration = Mathf.Max(LastPenetration, r - distance);
            Vector3 push = (distance > 1e-5f ? off / distance : -_hips.forward) * (r - distance);
            if (uFixed) _point[v] += push / Mathf.Max(s, 0.35f);
            else
            {
                float wu = 1f - s, wv = s, scale = 1f / Mathf.Max(0.5f, wu * wu + wv * wv);
                _point[u] += push * (wu * scale);
                _point[v] += push * (wv * scale);
            }
        }
    }

    /// <summary>The closest points of segments p1–q1 and p2–q2 (s: where on the first, 0 at p1).</summary>
    private static void ClosestPoints(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2, out float s, out Vector3 c1, out Vector3 c2)
    {
        Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
        float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
        float t;
        if (a <= 1e-8f && e <= 1e-8f) { s = t = 0f; }
        else if (a <= 1e-8f) { s = 0f; t = Mathf.Clamp01(f / e); }
        else
        {
            float c = Vector3.Dot(d1, r);
            if (e <= 1e-8f) { t = 0f; s = Mathf.Clamp01(-c / a); }
            else
            {
                float b = Vector3.Dot(d1, d2), denom = a * e - b * b;
                s = denom > 1e-8f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                t = (b * s + f) / e;
                if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); }
            }
        }
        c1 = p1 + d1 * s;
        c2 = p2 + d2 * t;
    }

    /// <summary>Out of the legs' capsules and behind the hips.</summary>
    private Vector3 Collide(Vector3 p)
    {
        for (int k = 0; k < _capStart.Length; k++)
        {
            if (_capStart[k] == null || _capEnd[k] == null) continue;
            Vector3 a = _capStart[k].position, b = _capEnd[k].position;
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            Vector3 closest = a + ab * t;
            Vector3 off = p - closest;
            float r = _capRadius[k] + Clearance;
            float distance = off.magnitude;
            if (distance >= r) continue;
            LastPenetration = Mathf.Max(LastPenetration, r - distance);
            Vector3 dir = distance > 1e-5f ? off / distance : -_hips.forward;
            p = closest + dir * r;
        }
        Vector3 local = _hips.InverseTransformPoint(p);
        if (local.z > BehindHips)
        {
            local.z = BehindHips;
            p = _hips.TransformPoint(local);
        }
        return p;
    }

    /// <summary>Each bone at its joint, pointing down its segment as the cloth hangs.</summary>
    private void Pose()
    {
        Quaternion hipsRotation = _hips.rotation;
        for (int c = 0; c < Columns; c++)
            for (int s = 0; s < Segments; s++)
            {
                int i = c * (Segments + 1) + s;
                Vector3 restDir = hipsRotation * (_rest[i + 1] - _rest[i]);
                Vector3 now = _point[i + 1] - _point[i];
                Transform bone = _bones[c * Segments + s];
                bone.SetPositionAndRotation(_point[i], Quaternion.FromToRotation(restDir, now) * hipsRotation);
            }
    }
}
