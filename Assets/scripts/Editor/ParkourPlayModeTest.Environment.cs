using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The scene states (P51): an EnvironmentState sets the sun, the ambient light, the fog and the sky at once or
    /// blends them over some seconds, and switches the StateGroups (objects that exist only in some states). Runs on
    /// any scene: it brings its own director over the scene's sun and puts the lighting back afterwards.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static IEnumerator EnvironmentSection()
        {
            // What the scene had, to put it back
            Light sun = RenderSettings.sun;
            if (sun == null)
                foreach (Light l in Object.FindObjectsByType<Light>())
                    if (l.type == LightType.Directional) { sun = l; break; }
            if (!Check(sun != null, "Escenario: la escena tiene sol")) yield break;
            Quaternion sunRotation = sun.transform.rotation;
            Color sunColor = sun.color, fogColor = RenderSettings.fogColor;
            Color sky = RenderSettings.ambientSkyColor, equator = RenderSettings.ambientEquatorColor, ground = RenderSettings.ambientGroundColor;
            float sunIntensity = sun.intensity, fogDensity = RenderSettings.fogDensity;
            bool fog = RenderSettings.fog;
            AmbientMode ambientMode = RenderSettings.ambientMode;
            Material skybox = RenderSettings.skybox;

            EnvironmentState a = TestState("A", 0.004f, new Color(0.9f, 0.8f, 0.6f), 30f);
            EnvironmentState b = TestState("B", 0.024f, new Color(0.2f, 0.3f, 0.6f), 160f);
            // Each group with its child before it wakes, as a scenery brings them (on Viaje it takes the current state then)
            StateGroup Group(string key, string child)
            {
                var go = new GameObject("Grupo_" + key);
                go.SetActive(false);
                new GameObject(child).transform.SetParent(go.transform);
                var g = go.AddComponent<StateGroup>();
                g.Key = key;
                go.SetActive(true);
                return g;
            }
            StateGroup groupA = Group("A", "Llama"), groupB = Group("B", "Ceniza");

            EnvironmentDirector director = EnvironmentDirector.Instance;
            bool own = director == null;
            if (own) director = new GameObject("Escenario (prueba)").AddComponent<EnvironmentDirector>();
            director.Sun = sun;
            yield return null;

            director.Apply(a, 0f);
            yield return null;
            Check(Mathf.Approximately(RenderSettings.fogDensity, a.FogDensity) && director.Current == a && !director.Blending,
                  $"Escenario: Apply(A, 0) pone la niebla de A al instante ({RenderSettings.fogDensity:F4})");
            Check(groupA.Shown && groupA.transform.GetChild(0).gameObject.activeSelf && !groupB.Shown && !groupB.transform.GetChild(0).gameObject.activeSelf,
                  "Escenario: con A, el grupo A está y el B no");

            director.Apply(b, 1f);
            yield return 0.5f;
            float half = (a.FogDensity + b.FogDensity) * 0.5f;
            Check(director.Blending && Mathf.Abs(RenderSettings.fogDensity - half) <= 0.1f * half,
                  $"Escenario: a mitad de la mezcla la niebla va a medio camino ({RenderSettings.fogDensity:F4}, mitad {half:F4})");
            Check(groupA.Shown && groupB.Shown, "Escenario: durante la mezcla están los dos grupos (B aparece al empezar, A se va al terminar)");
            yield return 0.6f;
            bool exact = Mathf.Abs(RenderSettings.fogDensity - b.FogDensity) <= 0.01f * b.FogDensity &&
                         Vector4.Distance(RenderSettings.fogColor, b.FogColor) < 0.01f &&
                         Vector4.Distance(sun.color, b.SunColor) < 0.01f && Mathf.Abs(sun.intensity - b.SunIntensity) < 0.01f &&
                         Quaternion.Angle(sun.transform.rotation, Quaternion.Euler(b.SunEuler)) < 0.5f &&
                         Vector4.Distance(RenderSettings.ambientSkyColor, b.AmbientSky) < 0.01f;
            Check(exact && !director.Blending && director.Current == b,
                  $"Escenario: a los 1.1 s el sol, el ambiente y la niebla son los de B (niebla {RenderSettings.fogDensity:F4}, sol {sun.intensity:F2})");
            Check(groupB.Shown && !groupA.Shown, "Escenario: al terminar la mezcla queda solo el grupo B");

            // Back to what the scene had
            if (own) Object.Destroy(director.gameObject);
            Object.Destroy(groupA.gameObject);
            Object.Destroy(groupB.gameObject);
            Object.Destroy(a);
            Object.Destroy(b);
            yield return null;
            sun.transform.rotation = sunRotation;
            sun.color = sunColor;
            sun.intensity = sunIntensity;
            RenderSettings.ambientMode = ambientMode;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = equator;
            RenderSettings.ambientGroundColor = ground;
            RenderSettings.fog = fog;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;
            RenderSettings.skybox = skybox;
        }

        private static EnvironmentState TestState(string key, float fogDensity, Color light, float sunYaw)
        {
            var s = ScriptableObject.CreateInstance<EnvironmentState>();
            s.name = key;
            s.SunEuler = new Vector3(35f, sunYaw, 0f);
            s.SunColor = light;
            s.SunIntensity = key == "A" ? 1.2f : 0.3f;
            s.AmbientSky = light * 0.7f;
            s.AmbientEquator = light * 0.4f;
            s.AmbientGround = light * 0.1f;
            s.FogColor = light * 0.6f;
            s.FogDensity = fogDensity;
            s.SkyTint = light;
            s.SkyExposure = key == "A" ? 1.2f : 0.4f;
            s.ActiveGroups = new[] { key };
            return s;
        }
    }
}
