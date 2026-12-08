using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Half the particles on the Mobile quality level (Android, arquitectura.md §7.8 phase 5): every looping particle system
/// of a scene (fire, embers, smoke, sparks, rain) emits half as many particles and keeps at most half as many alive when
/// the scene loads. One-shot effects (impacts, falling rocks, the dojo collapse) are not looping and keep their counts.
/// The scenes are not changed: the PC quality level keeps every particle.
/// </summary>
public static class MobileParticleBudget
{
    public const float Scale = 0.5f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (MobileQualityLevel.IsActive) SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (ParticleSystem ps in root.GetComponentsInChildren<ParticleSystem>(true))
                Reduce(ps);
    }

    /// <summary>Halves the emission and the particle cap of a looping system (once per loaded scene).</summary>
    public static void Reduce(ParticleSystem ps)
    {
        var main = ps.main;
        if (!main.loop) return;
        var emission = ps.emission;
        emission.rateOverTimeMultiplier *= Scale;
        emission.rateOverDistanceMultiplier *= Scale;
        main.maxParticles = Mathf.Max(1, Mathf.CeilToInt(main.maxParticles * Scale));
    }
}
