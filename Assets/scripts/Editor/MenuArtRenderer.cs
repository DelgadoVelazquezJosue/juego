using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Renders the menus' pictures from the forest level itself (decision P45), with its light, fog and grade (since P51
    /// the Bosque_Atardecer state's and the LevelPost volume, put in for the shot):
    /// Assets/Art/UI/TitlePortrait.png (P46; the main menu's background since P49): the protagonist sitting on a rock
    /// on the west shore, in the right third, a dark figure against a warm low sun with a golden rim; the upper half is
    /// sky for the logo. The scene is opened, arranged for the shot and closed without saving. The pause's dojo (P48) is
    /// not in the forest: PauseDojoRenderer builds and renders it, and Render calls it too. Then MenuSetup puts the
    /// pictures in the menus. (Until P49 it also rendered MenuBackground.png, the lake seen from the north-east shore,
    /// for a second menu screen.) Menu: Tools → Warrior Woke → Renderizar Arte de Menús. Batch: -executeMethod
    /// WarriorWoke.EditorTools.MenuArtRenderer.RenderBatch (the portrait and the dojo) or RenderPortraitBatch (only the
    /// portrait); both exit by themselves.
    /// </summary>
    internal static class MenuArtRenderer
    {
        private const string Tag = "[MenuArt]";
        private const int Width = 2560, Height = 1440;

        [MenuItem("Tools/Warrior Woke/Renderizar Arte de Menús")]
        private static void RenderMenu() => Render();

        public static void RenderBatch()
        {
            bool ok = false;
            try { ok = Render(); }
            catch (System.Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>Batch: only the main menu's portrait (the pause's dojo stays as it is). It exits by itself.</summary>
        public static void RenderPortraitBatch()
        {
            bool ok = false;
            try
            {
                OpenForest();
                ok = Portrait();
                Debug.Log($"{Tag} Retrato del menú principal renderizado: {MenuSetup.TitlePortraitPath}.");
            }
            catch (System.Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static bool Render()
        {
            if (!File.Exists(ForestLevelBuilder.ScenePath)) { Debug.LogError($"{Tag} Falta {ForestLevelBuilder.ScenePath}: construye el bosque."); return false; }
            string previous = SceneManager.GetActiveScene().path;
            OpenForest();
            bool portrait = Portrait();
            bool dojo = PauseDojoRenderer.Render();

            if (!string.IsNullOrEmpty(previous) && File.Exists(previous)) EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Debug.Log($"{Tag} Arte de menús renderizado: {MenuSetup.TitlePortraitPath}{(portrait ? "" : " (sin el retrato)")} " +
                      $"y {MenuSetup.PauseArtPath}{(dojo ? "" : " (sin el dojo)")}.");
            return dojo && portrait;
        }

        /// <summary>
        /// Opens the forest level unchanged (the shots never save it). Since P51 the forest brings no sun nor
        /// post-processing (the journey's Viaje has them): the shot gets its own, as the game shows the forest, from
        /// the Bosque_Atardecer state and the LevelPost volume.
        /// </summary>
        private static void OpenForest()
        {
            Scene scene = EditorSceneManager.OpenScene(ForestLevelBuilder.ScenePath, OpenSceneMode.Single);
            if (RenderSettings.sun == null)
            {
                var look = AssetDatabase.LoadAssetAtPath<EnvironmentState>(StorySetup.ForestEveningPath);
                var sun = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Directional Light.prefab"), scene);
                if (look != null) StorySetup.ApplyState(look, sun.GetComponent<Light>());
                else Debug.LogError($"{Tag} Falta {StorySetup.ForestEveningPath}: construye el viaje (StorySetup).");
                var post = new GameObject(FeedbackSetup.PostObjectName).AddComponent<UnityEngine.Rendering.Volume>();
                post.isGlobal = true;
                post.sharedProfile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(FeedbackSetup.LevelPostPath);
            }
            Physics.SyncTransforms();
            // As in the game, where the level has no baked reflection: no sky mirrored on the lacquer and the stone
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = null;
        }

        /// <summary>A point of the lake's shore line at <paramref name="degrees"/> (0 = east, 90 = north), <paramref name="k"/> times the radius out.</summary>
        private static Vector3 ShorePoint(float degrees, float k)
        {
            float a = degrees * Mathf.Deg2Rad;
            Vector3 c = ForestLevelBuilder.LakeCenter;
            return new Vector3(c.x + Mathf.Cos(a) * ForestLevelBuilder.LakeRadiusX * k, 0f, c.z + Mathf.Sin(a) * ForestLevelBuilder.LakeRadiusZ * k);
        }

        private static Vector3 Ground(Vector3 p)
        {
            int mask = LayerMask.GetMask("Ground");
            foreach (RaycastHit hit in Physics.RaycastAll(new Vector3(p.x, 50f, p.z), Vector3.down, 100f, mask, QueryTriggerInteraction.Ignore))
                if (hit.collider.name == ForestLevelBuilder.GroundName) return hit.point;
            return new Vector3(p.x, 0f, p.z);
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>
        /// The lake's reflection as the game shows it: outside Play Mode its realtime probe (OnAwake) is never
        /// captured and the water reads as a dull field, so the forest and the sky are rendered into a cubemap from
        /// the probe and given to it as a custom texture (the scene is not saved).
        /// </summary>
        private static Cubemap CaptureLakeReflection()
        {
            Transform t = GameObject.Find(ForestLevelBuilder.RootName)?.transform.Find(ForestLevelBuilder.LakeName + "/Reflejo");
            var probe = t != null ? t.GetComponent<ReflectionProbe>() : null;
            if (probe == null) { Debug.LogError($"{Tag} Falta la sonda de reflejo del lago."); return null; }
            var go = new GameObject("CamaraDeReflejo");
            var cam = go.AddComponent<Camera>();
            go.transform.position = probe.transform.position;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 600f;
            go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
            var cube = new Cubemap(256, TextureFormat.RGBAHalf, true);
            bool ok = cam.RenderToCubemap(cube);
            Object.DestroyImmediate(go);
            if (!ok) { Debug.LogError($"{Tag} No se pudo capturar el reflejo del lago."); Object.DestroyImmediate(cube); return null; }
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Custom;
            probe.customBakedTexture = cube;
            return cube;
        }

        /// <summary>Puts the sun ahead of the view: <paramref name="yaw"/>° from <paramref name="forward"/>, <paramref name="height"/>° high.</summary>
        private static void Backlight(Light sun, Vector3 forward, float yaw, float height)
        {
            if (sun == null) return;
            Vector3 toSun = Quaternion.AngleAxis(yaw, Vector3.up) * forward;
            toSun = Quaternion.AngleAxis(-height, Vector3.Cross(Vector3.up, toSun)) * toSun;
            sun.transform.rotation = Quaternion.LookRotation(-toSun);
        }

        /// <summary>Hides the trees, rocks and bushes around a point of the shot (the scene is not saved).</summary>
        private static void ClearAround(Vector3 at, float radius)
        {
            Transform vegetation = GameObject.Find(ForestLevelBuilder.RootName)?.transform.Find("Vegetacion");
            if (vegetation == null) return;
            foreach (Transform t in vegetation)
                if (Flat(t.position - at).magnitude < radius) t.gameObject.SetActive(false);
        }

        private const string PlayerPrefab = "Assets/Prefabs/Player.prefab";
        // P49: sitting on a rock of the shore, looking at the lake (Quaternius UAL1, imported by PlayerAnimationSetup)
        private const string SitClips = "Assets/ThirdParty/Quaternius/Animations/UAL1_Standard.fbx";
        private const string SitClip = "Sitting_Idle";
        private const string SeatPrefab = "Assets/Prefabs/Forest/Roca_0.prefab";

        /// <summary>
        /// The main menu's portrait (P46, redone 2026-11-03; sitting since P49): the protagonist sitting on a rock on the
        /// lake's west shore, whole, in the right third, in profile looking at the lake on the left. The sun sits
        /// low ahead of the camera, a little left of him and behind the far trees, so he is a dark figure against the
        /// sky and the bright water, with a golden rim on the kasa and the shoulders; WarmGrade turns the picture golden.
        /// The upper half stays sky for the logo; the entries go over the water on the lower left. The fog, the ambient
        /// and the light are only changed for the shot and put back afterwards.
        /// </summary>
        private static bool Portrait()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
            var seatPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SeatPrefab);
            AnimationClip sit = SittingClip();
            if (sit == null)
            {
                // The take is declared in PlayerAnimationSetup but the FBX was imported before it: import it now
                PlayerAnimationSetup.ConfigureQuaternius();
                sit = SittingClip();
            }
            if (prefab == null || seatPrefab == null || sit == null) { Debug.LogError($"{Tag} Falta {PlayerPrefab}, {SeatPrefab} o el clip {SitClip}."); return false; }

            // The view: from the west shore across the lake, a little left of its centre
            Vector3 spot = Ground(ShorePoint(PortraitShoreAngle, 1.06f));
            Vector3 toLake = Flat(ForestLevelBuilder.LakeCenter - spot).normalized;
            Vector3 view = Quaternion.AngleAxis(PortraitViewYaw, Vector3.up) * toLake;
            Vector3 right = Vector3.Cross(Vector3.up, view);
            // He looks toward the lake and the sun, in profile to the camera's left (sitting, his legs show that way). The
            // sitting take faces the other way from the root (imported with rotationOffset 180): the root turns +85°
            Quaternion facing = Quaternion.LookRotation(Quaternion.AngleAxis(85f, Vector3.up) * view);

            var hero = (GameObject)Object.Instantiate(prefab, spot, facing);
            var animator = hero.GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman) { Object.DestroyImmediate(hero); Debug.LogError($"{Tag} El jugador no tiene Animator Humanoid."); return false; }
            AnimationMode.StartAnimationMode();
            AnimationMode.BeginSampling();
            AnimationMode.SampleAnimationClip(animator.gameObject, sit, sit.length * 0.3f);
            AnimationMode.EndSampling();
            hero.transform.SetPositionAndRotation(spot, facing);

            // The seat: a rock of the forest right under the hips, its top just below them
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Vector3 under = new Vector3(hips.position.x, spot.y, hips.position.z);
            // (the hips joint sits well above the seat; the lump's top is uneven, so it stays under it by a margin; a
            // little behind him and thin toward the camera, so it does not cover his lap)
            float seatTop = Mathf.Max(0.2f, hips.position.y - spot.y - 0.28f);
            Vector3 back = facing * Vector3.back;
            var seat = (GameObject)Object.Instantiate(seatPrefab, under + back * 0.12f, facing);
            seat.transform.localScale = new Vector3(0.4f, seatTop / RockTop, 0.45f);

            Bounds body = new Bounds(spot + Vector3.up, Vector3.zero);
            foreach (SkinnedMeshRenderer r in hero.GetComponentsInChildren<SkinnedMeshRenderer>()) body.Encapsulate(r.bounds);
            float top = body.max.y - spot.y; // the kasa's tip over the ground

            // The ground a little under the bottom edge, the kasa's tip just under the middle: the frame spans top / 0.5
            const float distance = 4.6f, camHeight = 0.9f, heroX = 0.44f; // heroX: his place right of centre (-1..1)
            float span = (top + 0.15f) / 0.5f;
            float fov = 2f * Mathf.Atan(span * 0.5f / distance) * Mathf.Rad2Deg;
            float halfWidth = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * Width / Height;
            Vector3 cam = spot - view * distance - right * (heroX * halfWidth * distance) + Vector3.up * camHeight;
            Vector3 aim = Flat(cam) + view * distance + Vector3.up * (spot.y - 0.15f + span * 0.5f);
            ClearAround(spot, 5f);
            ClearAround(cam, 4f);

            // The light and the air of the shot (put back afterwards)
            Light sun = RenderSettings.sun;
            Quaternion sunRotation = sun.transform.rotation;
            float sunIntensity = sun.intensity;
            Color sunColor = sun.color;
            Color fogColor = RenderSettings.fogColor;
            Color ambientSky = RenderSettings.ambientSkyColor, ambientEquator = RenderSettings.ambientEquatorColor, ambientGround = RenderSettings.ambientGroundColor;

            Backlight(sun, view, PortraitSunYaw, PortraitSunHeight);
            sun.color = new Color(1f, 0.72f, 0.42f);
            sun.intensity = 2.2f;
            RenderSettings.fogColor = new Color(0.55f, 0.42f, 0.24f);
            // A dim, warm ambient: the side turned to the camera stays dark but keeps its shapes
            RenderSettings.ambientSkyColor = ambientSky * 0.35f;
            RenderSettings.ambientEquatorColor = ambientEquator * 0.35f;
            RenderSettings.ambientGroundColor = ambientGround * 0.35f;

            // The golden rim: a spot between him and the sun, low and behind, on the kasa and the shoulders
            Vector3 head = spot + Vector3.up * (top - 0.25f);
            var rimGo = new GameObject("LuzDeContorno");
            var rim = rimGo.AddComponent<Light>();
            rim.type = LightType.Spot;
            rim.color = MenuPalette.Gold;
            rim.intensity = 28f;
            rim.range = 6f;
            rim.spotAngle = 45f;
            rimGo.transform.position = head + view * 1.3f - right * 1.2f + Vector3.up * 0.6f;
            rimGo.transform.rotation = Quaternion.LookRotation(head - rimGo.transform.position);

            Cubemap reflection = CaptureLakeReflection();
            Shoot(cam, aim, fov, MenuSetup.TitlePortraitPath, grade: WarmGrade);
            if (reflection != null) Object.DestroyImmediate(reflection);

            Object.DestroyImmediate(rimGo);
            RenderSettings.fogColor = fogColor;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEquator;
            RenderSettings.ambientGroundColor = ambientGround;
            sun.color = sunColor;
            sun.intensity = sunIntensity;
            sun.transform.rotation = sunRotation;
            AnimationMode.StopAnimationMode();
            Object.DestroyImmediate(seat);
            Object.DestroyImmediate(hero);
            return true;
        }

        /// <summary>The top of the forest's Roca_0 at scale 1 (ForestMeshes.Rock: a lump 0.75 high centred 0.25 up).</summary>
        private const float RockTop = 0.62f;

        private static AnimationClip SittingClip()
        {
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(SitClips))
                if (o is AnimationClip c && c.name == SitClip) return c;
            return null;
        }

        // Where the portrait is taken: the shore angle (0 = east, 90 = north), the view's turn from the lake's centre
        // and the sun ahead of the view (yaw and height in degrees)
        private const float PortraitShoreAngle = 200f, PortraitViewYaw = -15f, PortraitSunYaw = -16f, PortraitSunHeight = 4f;

        /// <summary>
        /// The portrait's warm grade: the forest's grey-olive sky turns golden at the horizon and a darker amber at the
        /// top, under the logo (the procedural sky itself goes teal when its atmosphere is thickened for a sunset).
        /// </summary>
        private static void WarmGrade(Texture2D tex)
        {
            var golden = new Vector3(1.22f, 0.98f, 0.62f);
            var amber = new Vector3(0.92f, 0.66f, 0.40f);
            Color32[] px = tex.GetPixels32();
            for (int y = 0; y < Height; y++)
            {
                Vector3 m = Vector3.Lerp(golden, amber, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1f, (float)y / Height)));
                for (int x = 0, i = y * Width; x < Width; x++, i++)
                {
                    Color32 c = px[i];
                    px[i] = new Color32((byte)Mathf.Min(255f, c.r * m.x), (byte)Mathf.Min(255f, c.g * m.y), (byte)Mathf.Min(255f, c.b * m.z), 255);
                }
            }
            tex.SetPixels32(px);
        }

        /// <summary>
        /// Renders from <paramref name="from"/> toward <paramref name="to"/> with the post-processing, saved as a PNG for
        /// the UI. <paramref name="warmUp"/> renders once before the shot: in a scene built in the same call the volume
        /// stack is only up to date after a first render.
        /// </summary>
        internal static void Shoot(Vector3 from, Vector3 to, float fov, string path, Color? sky = null, System.Action<Texture2D> grade = null, bool warmUp = false)
        {
            var go = new GameObject("CamaraDeArte");
            var cam = go.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 600f;
            if (sky.HasValue)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = sky.Value;
            }
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.targetTexture = rt;
            if (warmUp) cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            RenderTexture.active = null;
            cam.targetTexture = null;
            grade?.Invoke(tex);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(go);

            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None; // keeps the 16:9 shape (to nearest made it 2048×1024)
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }
    }
}
