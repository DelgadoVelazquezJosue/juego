using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Draws a newly loaded level once behind the loading screen (2026-11-29), so it is ready when the screen goes away. The
/// first frame that sees a material compiles its shader variants and sends its meshes and textures to the GPU: without
/// this the first seconds of play stuttered, and in the Editor (asynchronous shader compilation) the whole level showed
/// in the cyan placeholder until its shaders were done. A hidden camera with the main camera's settings renders the level
/// from <c>eye</c> in each of <see cref="Directions"/>, one per frame, at a small size (the variants do not depend on it).
/// In the Editor it then waits until no shader is compiling, at most <see cref="EditorCompileTimeout"/> seconds.
/// </summary>
public static class SceneWarmup
{
    /// <summary>Horizontal directions drawn (yaw steps of 360 / Directions), plus one up and one down.</summary>
    public const int Directions = 4;

    /// <summary>Longest wait (real seconds) for the Editor's shader compiler.</summary>
    public const float EditorCompileTimeout = 30f;

    private const int Width = 512, Height = 288;
    private static readonly float[] ExtraPitches = { -60f, 45f };

    /// <summary>Renders the scene around <paramref name="eye"/>; <paramref name="progress"/> gets 0 to 1 as it goes.</summary>
    public static IEnumerator Run(Vector3 eye, Action<float> progress)
    {
        Camera main = Camera.main;
        if (main == null) yield break;

        var go = new GameObject("Calentamiento") { hideFlags = HideFlags.HideAndDontSave };
        var camera = go.AddComponent<Camera>();
        camera.CopyFrom(main);
        camera.enabled = false;   // drawn only by Render below
        CopyPipelineSettings(main, camera);
        var target = new RenderTexture(Width, Height, 24) { name = "Calentamiento" };
        camera.targetTexture = target;

        try
        {
            int views = Directions + ExtraPitches.Length;
            for (int i = 0; i < views; i++)
            {
                float yaw = main.transform.eulerAngles.y + (i < Directions ? i * 360f / Directions : 0f);
                float pitch = i < Directions ? 5f : ExtraPitches[i - Directions];
                go.transform.SetPositionAndRotation(eye, Quaternion.Euler(pitch, yaw, 0f));
                camera.Render();
                progress?.Invoke((i + 1f) / (views + 1f));
                yield return null;
            }
#if UNITY_EDITOR
            float until = Time.realtimeSinceStartup + EditorCompileTimeout;
            while (UnityEditor.ShaderUtil.anythingCompiling && Time.realtimeSinceStartup < until) yield return null;
#endif
            progress?.Invoke(1f);
        }
        finally
        {
            camera.targetTexture = null;
            target.Release();
            UnityEngine.Object.Destroy(target);
            UnityEngine.Object.Destroy(go);
        }
    }

    /// <summary>The URP settings Camera.CopyFrom leaves out: post-processing, anti-aliasing, shadows and depth.</summary>
    private static void CopyPipelineSettings(Camera from, Camera to)
    {
        if (!from.TryGetComponent(out UniversalAdditionalCameraData source)) return;
        UniversalAdditionalCameraData copy = to.GetUniversalAdditionalCameraData();
        copy.renderPostProcessing = source.renderPostProcessing;
        copy.antialiasing = source.antialiasing;
        copy.renderShadows = source.renderShadows;
        copy.requiresDepthOption = source.requiresDepthOption;
        copy.requiresColorOption = source.requiresColorOption;
    }
}
