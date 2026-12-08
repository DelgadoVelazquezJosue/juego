using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Visual and measured review of the combat clips on Ch45 (P37): for each clip of CombatTimings,
    /// a contact sheet (Logs/CombatClips/&lt;clip&gt;.png, seen from the side and from the front-left) and a
    /// timeline of the striking limbs in the frame of the clip's root: how far each hand and foot reaches
    /// forward from the hips and how high, the head's height and the hips' travel. The impact of a strike
    /// is where its limb reaches farthest forward; CombatTimings keeps those measured moments.
    /// Menu: Tools → Warrior Woke → Revisar Clips de Combate. Batch: CombatClipReview.RunBatch.
    /// </summary>
    internal static class CombatClipReview
    {
        private const string PrefabPath = "Assets/Prefabs/Player.prefab";
        private const string OutFolder  = "Logs/CombatClips";
        private const int Samples = 40, SheetColumns = 8;

        private static readonly (string File, string Clip)[] Clips =
        {
            ("Assets/ThirdParty/Quaternius/Animations/UAL1_Standard.fbx", CombatTimings.JabClip),
            ("Assets/ThirdParty/Quaternius/Animations/UAL1_Standard.fbx", CombatTimings.CrossClip),
            ("Assets/ThirdParty/CMU/Animations/CMU_135_04_FrontKick.fbx", CombatTimings.KickClip),
            ("Assets/ThirdParty/CMU/Animations/CMU_135_09_Oizuki.fbx", CombatTimings.OiZukiRClip),
            ("Assets/ThirdParty/CMU/Animations/CMU_135_09_Oizuki.fbx", CombatTimings.OiZukiLClip),
            ("Assets/ThirdParty/CMU/Animations/CMU_135_07_Mawashigeri.fbx", CombatTimings.MawashiClip),
            ("Assets/ThirdParty/CMU/Animations/CMU_135_11_Yokogeri.fbx", CombatTimings.YokoClip),
            ("Assets/ThirdParty/ACCAD/Animations/ACCAD_E6_HookRight.fbx", CombatTimings.HookClip),
            ("Assets/ThirdParty/ACCAD/Animations/ACCAD_G20_ReverseSpinCrescentRight.fbx", CombatTimings.SpinKickClip),
        };

        [MenuItem("Tools/Warrior Woke/Revisar Clips de Combate")]
        private static void RunMenu() => Run();

        public static void RunBatch()
        {
            bool ok = false;
            try { ok = Run(); }
            catch (System.Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        private static bool Run()
        {
            Directory.CreateDirectory(OutFolder);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var sheets = new PoseSheetRenderer(220, 300, 1.25f);
            var ci = CultureInfo.InvariantCulture;
            var csv = new StringBuilder("clip,length,n,handLFwd,handLY,handRFwd,handRY,footLFwd,footLY,footRFwd,footRY,headY,hipsFwd,hipsSide,handLSide,handRSide,rootFwd,rootSide,footLSide,footRSide\n");
            bool ok = true;
            try
            {
                foreach ((string file, string name) in Clips)
                {
                    AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(file).OfType<AnimationClip>().FirstOrDefault(c => c.name == name);
                    if (clip == null) { Debug.LogError($"[CombatClips] Falta el clip {name} en {file}."); ok = false; continue; }
                    // A fresh model per clip: after sampling a clip, the renders of the next one showed
                    // the previous clip's pose
                    GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    AnimationMode.StartAnimationMode();
                    try
                    {
                        GameObject model = instance.transform.Find("Model").gameObject;
                        Review(instance.transform, model, model.GetComponent<Animator>(), clip, sheets, csv, ci);
                    }
                    finally
                    {
                        AnimationMode.StopAnimationMode();
                        Object.DestroyImmediate(instance);
                    }
                }
            }
            finally
            {
                sheets.Dispose();
            }
            File.WriteAllText(Path.Combine(OutFolder, "timeline.csv"), csv.ToString());
            Debug.Log($"[CombatClips] Hojas y línea de tiempo en {OutFolder}");
            return ok;
        }

        private static void Review(Transform player, GameObject model, Animator animator, AnimationClip clip, PoseSheetRenderer sheets, StringBuilder csv, CultureInfo ci)
        {
            Transform root = model.transform;
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips), head = animator.GetBoneTransform(HumanBodyBones.Head);
            Transform handL = animator.GetBoneTransform(HumanBodyBones.LeftHand), handR = animator.GetBoneTransform(HumanBodyBones.RightHand);
            Transform footL = animator.GetBoneTransform(HumanBodyBones.LeftFoot), footR = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            float floor = player.position.y; // the soles rest at the player's floor (sampling moves the model's root)

            // The root's frame at the start: where the clip faces (its root orientation is baked). The
            // root's own travel (root motion: the step the clip takes) is measured in that frame too
            Sample(model, clip, 0f);
            Vector3 hips0 = root.InverseTransformPoint(hips.position);
            Vector3 root0 = root.position, forward0 = root.forward, right0 = root.right;

            float best = float.MinValue; string bestLimb = ""; float bestN = 0f;
            float minHead = float.MaxValue, maxHead = float.MinValue;
            for (int i = 0; i <= Samples; i++)
            {
                float n = i / (float)Samples;
                Sample(model, clip, clip.length * n);
                Vector3 h = root.InverseTransformPoint(hips.position);
                float Fwd(Transform t) => root.InverseTransformPoint(t.position).z - h.z;
                float Y(Transform t) => t.position.y - floor;
                float[] fwd = { Fwd(handL), Fwd(handR), Fwd(footL), Fwd(footR) };
                string[] names = { "mano izq", "mano der", "pie izq", "pie der" };
                for (int k = 0; k < 4; k++)
                    if (fwd[k] > best) { best = fwd[k]; bestLimb = names[k]; bestN = n; }
                minHead = Mathf.Min(minHead, Y(head));
                maxHead = Mathf.Max(maxHead, Y(head));
                csv.Append(clip.name).Append(',').Append(clip.length.ToString("F3", ci)).Append(',').Append(n.ToString("F3", ci));
                float Side(Transform t) => root.InverseTransformPoint(t.position).x - h.x;
                foreach (float v in new[] { Fwd(handL), Y(handL), Fwd(handR), Y(handR), Fwd(footL), Y(footL), Fwd(footR), Y(footR), Y(head), h.z - hips0.z, h.x - hips0.x,
                                            Side(handL), Side(handR), Vector3.Dot(root.position - root0, forward0), Vector3.Dot(root.position - root0, right0),
                                            Side(footL), Side(footR) })
                    csv.Append(',').Append(v.ToString("F3", ci));
                csv.Append('\n');
            }
            Sample(model, clip, clip.length);
            Vector3 travel = root.InverseTransformPoint(hips.position) - hips0;
            Debug.Log(string.Format(ci, "[CombatClips] {0}: {1:F2} s, alcance máximo {2:F2} m ({3}) en n = {4:F2} ({5:F2} s), cabeza {6:F2}–{7:F2} m, cadera recorre ({8:F2}, {9:F2}) m",
                clip.name, clip.length, best, bestLimb, bestN, bestN * clip.length, minHead, maxHead, travel.x, travel.z));

            sheets.Begin(SheetColumns, 2);
            for (int c = 0; c < SheetColumns; c++)
            {
                Sample(model, clip, clip.length * c / (SheetColumns - 1));
                Vector3 focus = new Vector3(hips.position.x, floor + 0.95f, hips.position.z);
                sheets.Capture(0, c, focus, root.right, floor);
                sheets.Capture(1, c, focus, (root.right - root.forward).normalized, floor);
            }
            sheets.Save(Path.Combine(OutFolder, clip.name + ".png"));
        }

        private static void Sample(GameObject model, AnimationClip clip, float time)
        {
            AnimationMode.BeginSampling();
            AnimationMode.SampleAnimationClip(model, clip, time);
            AnimationMode.EndSampling();
        }

        // ─── P44: the candidates of the weapons' moves, the slide, the reactions ──────────────────────

        private const string Ual1 = "Assets/ThirdParty/Quaternius/Animations/UAL1_Standard.fbx";
        private const string Ual2 = "Assets/ThirdParty/Quaternius/Animations/UAL2_Standard.fbx";
        private const string Cmu = "Assets/ThirdParty/CMU/Animations/";
        private const string LowPolyCombat = "Assets/LowPoly/Animations/Combat/";
        private const string CandidatesFolder = "Logs/CombatClips/Candidatos";

        /// <summary>
        /// The clips P44 chose from, with the weapon they would be held with (null: none): the CMU cuts and
        /// blows of each weapon, its guard, the slide's poses, the guards, reactions and deaths at hand.
        /// </summary>
        private static readonly (string File, string Clip, string Weapon)[] Candidates =
        {
            (Cmu + "CMU_135_09_Oizuki.fbx", CombatTimings.OiZukiRClip, null),
            (Cmu + "CMU_135_09_Oizuki.fbx", CombatTimings.OiZukiLClip, null),
            (Cmu + "CMU_135_07_Mawashigeri.fbx", CombatTimings.MawashiClip, null),
            (Cmu + "CMU_135_11_Yokogeri.fbx", CombatTimings.YokoClip, null),
            (Cmu + "CMU_02_07_Swordplay.fbx", CombatTimings.KatanaKesaClip, CharacterModelSetup.KatanaPrefab),
            (Cmu + "CMU_02_07_Swordplay.fbx", CombatTimings.KatanaGyakuClip, CharacterModelSetup.KatanaPrefab),
            (Cmu + "CMU_02_07_Swordplay.fbx", CombatTimings.KatanaYokoClip, CharacterModelSetup.KatanaPrefab),
            (Cmu + "CMU_02_07_Swordplay.fbx", CombatTimings.KatanaMenClip, CharacterModelSetup.KatanaPrefab),
            (Cmu + "CMU_02_07_Swordplay.fbx", CombatTimings.KatanaGuardClip, CharacterModelSetup.KatanaPrefab),
            (Cmu + "CMU_79_01_ChopWood.fbx", CombatTimings.KanaboChopClip, CharacterModelSetup.KanaboPrefab),
            (Cmu + "CMU_124_07_BaseballSwing.fbx", CombatTimings.KanaboSwingClip, CharacterModelSetup.KanaboPrefab),
            (Cmu + "CMU_124_07_BaseballSwing.fbx", CombatTimings.KanaboGuardClip, CharacterModelSetup.KanaboPrefab),
            (Cmu + "CMU_83_01_Sidestep.fbx", CombatTimings.SlideSideInClip, null),
            (Cmu + "CMU_83_01_Sidestep.fbx", CombatTimings.SlideSideOutClip, null),
            (Cmu + "CMU_144_17_Lunge.fbx", CombatTimings.SlideLungeInClip, null),
            (Cmu + "CMU_144_17_Lunge.fbx", CombatTimings.SlideLungeOutClip, null),
            (LowPolyCombat + "MeleeAttack_TwoHanded.fbx", "MeleeAttack_TwoHanded", CharacterModelSetup.KanaboPrefab),
            (LowPolyCombat + "MeleeAttack_OneHanded.fbx", "MeleeAttack_OneHanded", CharacterModelSetup.TantoPrefab),
            (Ual1, CombatTimings.JabClip, CharacterModelSetup.TantoPrefab),
            (Ual1, "Sword_Idle", CharacterModelSetup.KatanaPrefab),
            // 2026-11-03, weapon redesign: Quaternius's hand-keyed sword series (a 3-hit chain with separate
            // recoveries, the full combo, a dash and the single attack), never seen with the katana
            (Ual2, "Sword_Regular_A", CharacterModelSetup.KatanaPrefab),
            (Ual2, "Sword_Regular_A_Rec", CharacterModelSetup.KatanaPrefab),
            (Ual2, "Sword_Regular_B", CharacterModelSetup.KatanaPrefab),
            (Ual2, "Sword_Regular_B_Rec", CharacterModelSetup.KatanaPrefab),
            (Ual2, "Sword_Regular_C", CharacterModelSetup.KatanaPrefab),
            (Ual2, "Sword_Regular_Combo", CharacterModelSetup.KatanaPrefab),
            (Ual2, "Sword_Dash_RM", CharacterModelSetup.KatanaPrefab),
            (Ual1, "Sword_Attack", CharacterModelSetup.KatanaPrefab),
            (Ual2, "Sword_Block", CharacterModelSetup.KatanaPrefab),
            (Ual2, "Idle_Shield_Break", null),
            (LowPolyCombat + "BlockingLoop.fbx", "BlockingLoop", null),
            (LowPolyCombat + "IdleCombat.fbx", "IdleCombat", null),
            (LowPolyCombat + "StunnedLoop.fbx", "StunnedLoop", null),
            (LowPolyCombat + "GetHit.fbx", "GetHit", null),
            (Ual2, "Hit_Knockback", null),
            (Ual2, "LayToIdle", null),
            (Ual1, PlayerAnimatorIds.DeathClip, null),
            (LowPolyCombat + "Death.fbx", "Death", null),
        };

        [MenuItem("Tools/Warrior Woke/Revisar Clips Candidatos del Combate")]
        private static void CandidatesMenu() => ReviewCandidates();

        /// <summary>Batch: -executeMethod WarriorWoke.EditorTools.CombatClipReview.RunCandidatesBatch.</summary>
        public static void RunCandidatesBatch()
        {
            bool ok = false;
            try { ok = ReviewCandidates(); }
            catch (System.Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>
        /// Imports the candidates (Quaternius takes and CMU sub-clips) and, for each one on Ch45 with its weapon
        /// in the right hand, draws a contact sheet (side and three-quarter views) and logs: where the hands go
        /// at their fastest (the strike's direction from the clip's forward, ° to the right: the turn that
        /// would point it forward), the hips' lowest height and when, and the root's travel in the clip.
        /// </summary>
        private static bool ReviewCandidates()
        {
            PlayerAnimationSetup.ConfigureQuaternius();
            bool ok = PlayerAnimationSetup.ConfigureCmuTakes();
            Directory.CreateDirectory(CandidatesFolder);
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Player/character.fbx");
            var ci = CultureInfo.InvariantCulture;
            var report = new StringBuilder("clip,weapon,length,strike_n,strike_yaw,strike_height,strike_reach,hips_min,hips_min_n,root_fwd,root_side\n");
            var sheets = new PoseSheetRenderer(200, 280, 1.3f);
            try
            {
                foreach ((string file, string name, string weaponPath) in Candidates)
                {
                    AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(file).OfType<AnimationClip>().FirstOrDefault(c => c.name == name);
                    if (clip == null) { Debug.LogError($"[CombatClips] Falta el clip candidato {name} en {file}."); ok = false; continue; }
                    GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
                    model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    Animator animator = model.GetComponent<Animator>();
                    GameObject weapon = null;
                    if (weaponPath != null)
                    {
                        weapon = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(weaponPath));
                        HandGrip.Hold(weapon.transform, animator, true);
                    }
                    AnimationMode.StartAnimationMode();
                    var baked = new EnemySetup.BakedBody(model);
                    // The CMU cuts and blows are two-handed: the weapon follows both hands, as in play (P44)
                    bool twoHanded = file.StartsWith(Cmu) && weapon != null;
                    var hands = new WeaponSetup.TwoHands(animator, weapon != null ? weapon.transform.Find("Base") : null, twoHanded,
                                                         twoHanded ? (WeaponSetup.ChooseLead(model, animator, clip, weapon.transform.Find("Base")) < 0f ? -1f : 1f) : 0f);
                    try
                    {
                        Measure(model, animator, clip, weapon, report, ci, hands);
                        sheets.Begin(SheetColumns, 2);
                        Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                        for (int c = 0; c < SheetColumns; c++)
                        {
                            Sample(model, clip, clip.length * c / (SheetColumns - 1));
                            hands.Aim();
                            baked.Bake();
                            Vector3 focus = new Vector3(hips.position.x, 0.95f, hips.position.z);
                            sheets.Capture(0, c, focus, model.transform.right, 0f);
                            sheets.Capture(1, c, focus, (model.transform.right - model.transform.forward).normalized, 0f);
                        }
                        sheets.Save(Path.Combine(CandidatesFolder, clip.name + ".png"));
                    }
                    finally
                    {
                        baked.Dispose();
                        AnimationMode.StopAnimationMode();
                        if (weapon != null) Object.DestroyImmediate(weapon);
                        Object.DestroyImmediate(model);
                    }
                }
            }
            finally
            {
                sheets.Dispose();
            }
            File.WriteAllText(Path.Combine(CandidatesFolder, "candidatos.csv"), report.ToString());
            Debug.Log($"[CombatClips] Candidatos revisados en {CandidatesFolder}");
            return ok;
        }

        /// <summary>The strike's direction and height, the hips' lowest point and the root's travel of a candidate.</summary>
        private static void Measure(GameObject model, Animator animator, AnimationClip clip, GameObject weapon, StringBuilder report, CultureInfo ci,
                                    WeaponSetup.TwoHands hands)
        {
            Transform root = model.transform;
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Transform handL = animator.GetBoneTransform(HumanBodyBones.LeftHand), handR = animator.GetBoneTransform(HumanBodyBones.RightHand);
            Transform tip = weapon != null ? weapon.transform.Find("Punta") : null;
            Sample(model, clip, 0f);
            Vector3 root0 = root.position, forward0 = root.forward, right0 = root.right;
            Vector3 Local(Vector3 p) => new Vector3(Vector3.Dot(p - hips.position, right0), p.y, Vector3.Dot(p - hips.position, forward0));
            Vector3 last = Vector3.zero;
            float fastest = -1f, strikeN = 0f, hipsMin = float.MaxValue, hipsMinN = 0f;
            Vector3 strike = Vector3.zero;
            Transform bladeBase = weapon != null ? weapon.transform.Find("Base") : null;
            var blade = new Vector3[Samples + 1];
            var speeds = new float[Samples + 1];
            for (int i = 0; i <= Samples; i++)
            {
                float n = i / (float)Samples;
                Sample(model, clip, clip.length * n);
                hands.Aim();
                // A weapon: three quarters of its blade; otherwise the hands' midpoint (relative to the hips)
                Vector3 point = Local(tip != null && bladeBase != null ? Vector3.Lerp(bladeBase.position, tip.position, 0.75f)
                                                                      : (handL.position + handR.position) * 0.5f);
                blade[i] = point;
                if (i > 0)
                {
                    speeds[i] = (point - last).magnitude;
                    if (speeds[i] > fastest) { fastest = speeds[i]; strikeN = n; strike = point; }
                }
                last = point;
                if (hips.position.y < hipsMin) { hipsMin = hips.position.y; hipsMinN = n; }
            }
            if (tip != null && fastest > 0f)
            {
                // Where the blow goes: the blade's direction during its fast part (the contiguous run of samples
                // at a third of its peak speed or more around the peak), weighted by speed, at a body's height
                int peak = Mathf.RoundToInt(strikeN * Samples), a = peak, b = peak;
                while (a > 1 && speeds[a - 1] >= fastest * 0.35f) a--;
                while (b < Samples && speeds[b + 1] >= fastest * 0.35f) b++;
                Vector3 sum = Vector3.zero;
                for (int i = a; i <= b; i++)
                    if (blade[i].y >= 0.4f && blade[i].y <= 1.9f)
                        sum += new Vector3(blade[i].x, 0f, blade[i].z).normalized * speeds[i];
                if (sum.sqrMagnitude > 0.0001f) strike = new Vector3(sum.x, strike.y, sum.z).normalized * new Vector2(strike.x, strike.z).magnitude;
            }
            // Where the hips face at the clip's start and end, relative to its forward: a turn baked in the pose shows
            // as a swivel when the next clip (or the locomotion) starts square
            float HipsYaw(float n)
            {
                Sample(model, clip, clip.length * n);
                Vector3 across = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg).position - animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg).position;
                Vector3 facing = Vector3.Cross(Vector3.ProjectOnPlane(across, Vector3.up), Vector3.up);
                return Vector3.SignedAngle(forward0, facing, Vector3.up);
            }
            float hipsStart = HipsYaw(0f), hipsEnd = HipsYaw(1f);
            Debug.Log(string.Format(ci, "[CombatClips] Candidato {0}: la cadera mira {1:F0}° al empezar y {2:F0}° al terminar (a la derecha del frente)", clip.name, hipsStart, hipsEnd));
            Sample(model, clip, clip.length);
            hands.Aim();
            float yaw = Mathf.Atan2(strike.x, strike.z) * Mathf.Rad2Deg;
            float travelFwd = Vector3.Dot(root.position - root0, forward0), travelSide = Vector3.Dot(root.position - root0, right0);
            report.Append(clip.name).Append(',').Append(weapon != null ? weapon.name : "-").Append(',')
                  .Append(clip.length.ToString("F3", ci)).Append(',').Append(strikeN.ToString("F3", ci)).Append(',')
                  .Append(yaw.ToString("F1", ci)).Append(',').Append(strike.y.ToString("F2", ci)).Append(',')
                  .Append(new Vector2(strike.x, strike.z).magnitude.ToString("F2", ci)).Append(',')
                  .Append(hipsMin.ToString("F2", ci)).Append(',').Append(hipsMinN.ToString("F2", ci)).Append(',')
                  .Append(travelFwd.ToString("F2", ci)).Append(',').Append(travelSide.ToString("F2", ci)).Append('\n');
            Debug.Log(string.Format(ci, "[CombatClips] Candidato {0}: {1:F2} s; lo más rápido en n = {2:F2}, {3:F1}° a la derecha del frente, a {4:F2} m de alto y {5:F2} m de la cadera; cadera más baja {6:F2} m en n = {7:F2}; la raíz avanza {8:F2} m y {9:F2} m a la derecha",
                clip.name, clip.length, strikeN, yaw, strike.y, new Vector2(strike.x, strike.z).magnitude, hipsMin, hipsMinN, travelFwd, travelSide));
        }
    }
}
