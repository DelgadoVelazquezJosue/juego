using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Sets the look of the valley (decision P51): one in the Viaje scene, the active scene, with the only sun.
/// Apply(state, seconds) blends the sun (rotation, color, intensity), the trilight ambient, the fog and the
/// sky (WarriorWoke/Cielo: tint, exposure, cloud cover) to the state linearly in scaled time (a pause holds the blend), or at once with 0 seconds. The
/// StateGroups the state shows appear when the blend starts; the ones it hides go when it ends. The sky material
/// is a copy made on waking, so the asset is never changed.
/// </summary>
public class EnvironmentDirector : MonoBehaviour
{
    private static readonly int SkyTintId = Shader.PropertyToID("_SkyTint");
    private static readonly int ExposureId = Shader.PropertyToID("_Exposure");
    private static readonly int CloudCoverId = Shader.PropertyToID("_CloudCover");

    public static EnvironmentDirector Instance { get; private set; }

    [Tooltip("The scene's directional light; RenderSettings.sun if empty.")]
    public Light Sun;

    private Material _sky;
    private Coroutine _blend;

    /// <summary>The state applied or being blended to.</summary>
    public EnvironmentState Current { get; private set; }

    public bool Blending => _blend != null;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        if (Sun == null) Sun = RenderSettings.sun;
        if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty(SkyTintId))
        {
            _sky = new Material(RenderSettings.skybox) { name = RenderSettings.skybox.name + " (viaje)" };
            RenderSettings.skybox = _sky;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (_sky != null) Destroy(_sky);
    }

    public void Apply(EnvironmentState state, float blendSeconds)
    {
        if (state == null) return;
        if (_blend != null) StopCoroutine(_blend);
        _blend = null;
        Current = state;
        if (Sun == null) Sun = RenderSettings.sun;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;

        if (blendSeconds <= 0f || !isActiveAndEnabled)
        {
            Set(Snapshot(), state, 1f);
            ShowGroups(state, true);
            ShowGroups(state, false);
            return;
        }
        ShowGroups(state, true);
        _blend = StartCoroutine(Blend(Snapshot(), state, blendSeconds));
    }

    private IEnumerator Blend(Look from, EnvironmentState to, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            Set(from, to, t / seconds);
            yield return null;
        }
        Set(from, to, 1f);
        ShowGroups(to, false);
        _blend = null;
    }

    /// <summary>With <paramref name="showing"/>, shows the groups the state names; without it, hides the rest.</summary>
    private static void ShowGroups(EnvironmentState state, bool showing)
    {
        foreach (StateGroup g in StateGroup.All)
        {
            bool shown = state.Shows(g.Key);
            if (shown == showing && g.Shown != shown) g.SetShown(shown);
        }
    }

    /// <summary>The lighting as it is now (where a blend starts).</summary>
    private struct Look
    {
        public Quaternion SunRotation;
        public Color SunColor, AmbientSky, AmbientEquator, AmbientGround, FogColor, SkyTint;
        public float SunIntensity, FogDensity, SkyExposure, CloudCover;
    }

    private Look Snapshot()
    {
        var look = new Look
        {
            AmbientSky = RenderSettings.ambientSkyColor,
            AmbientEquator = RenderSettings.ambientEquatorColor,
            AmbientGround = RenderSettings.ambientGroundColor,
            FogColor = RenderSettings.fogColor,
            FogDensity = RenderSettings.fogDensity,
        };
        if (Sun != null)
        {
            look.SunRotation = Sun.transform.rotation;
            look.SunColor = Sun.color;
            look.SunIntensity = Sun.intensity;
        }
        if (_sky != null)
        {
            look.SkyTint = _sky.GetColor(SkyTintId);
            look.SkyExposure = _sky.GetFloat(ExposureId);
            if (_sky.HasProperty(CloudCoverId)) look.CloudCover = _sky.GetFloat(CloudCoverId);
        }
        return look;
    }

    private void Set(Look from, EnvironmentState to, float k)
    {
        k = Mathf.Clamp01(k);
        if (Sun != null)
        {
            Sun.transform.rotation = Quaternion.Slerp(from.SunRotation, Quaternion.Euler(to.SunEuler), k);
            Sun.color = Color.Lerp(from.SunColor, to.SunColor, k);
            Sun.intensity = Mathf.Lerp(from.SunIntensity, to.SunIntensity, k);
        }
        RenderSettings.ambientSkyColor = Color.Lerp(from.AmbientSky, to.AmbientSky, k);
        RenderSettings.ambientEquatorColor = Color.Lerp(from.AmbientEquator, to.AmbientEquator, k);
        RenderSettings.ambientGroundColor = Color.Lerp(from.AmbientGround, to.AmbientGround, k);
        RenderSettings.fogColor = Color.Lerp(from.FogColor, to.FogColor, k);
        RenderSettings.fogDensity = Mathf.Lerp(from.FogDensity, to.FogDensity, k);
        if (_sky != null)
        {
            _sky.SetColor(SkyTintId, Color.Lerp(from.SkyTint, to.SkyTint, k));
            _sky.SetFloat(ExposureId, Mathf.Lerp(from.SkyExposure, to.SkyExposure, k));
            if (_sky.HasProperty(CloudCoverId)) _sky.SetFloat(CloudCoverId, Mathf.Lerp(from.CloudCover, to.CloudCover, k));
        }
    }
}
