using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// The post-processing of the Mobile quality level (Android, arquitectura.md §7.8 phase 2): only the vignette and the
/// color grading (tonemapping, color adjustments, white balance, shadows/midtones/highlights) are kept. A global Volume
/// above every other one (priority 1000) turns off the effects that cost extra passes or samples: bloom, chromatic
/// aberration, depth of field, motion blur, film grain, lens distortion, Panini projection and the lens flare. The
/// level profiles stay shared with PC. Nothing is created on the PC quality level.
/// </summary>
public static class MobilePostProcessing
{
    public const string ObjectName = "MobilePostProcessing";
    public const float Priority = 1000f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        if (!MobileQualityLevel.IsActive) return;
        var go = new GameObject(ObjectName);
        Object.DontDestroyOnLoad(go);
        var volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = Priority;
        volume.weight = 1f;
        volume.sharedProfile = CreateProfile();
    }

    private static VolumeProfile CreateProfile()
    {
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.name = ObjectName;
        profile.Add<Bloom>().intensity.Override(0f);
        profile.Add<ChromaticAberration>().intensity.Override(0f);
        profile.Add<DepthOfField>().mode.Override(DepthOfFieldMode.Off);
        profile.Add<MotionBlur>().intensity.Override(0f);
        profile.Add<FilmGrain>().intensity.Override(0f);
        profile.Add<LensDistortion>().intensity.Override(0f);
        profile.Add<PaniniProjection>().distance.Override(0f);
        profile.Add<ScreenSpaceLensFlare>().intensity.Override(0f);
        return profile;
    }
}
