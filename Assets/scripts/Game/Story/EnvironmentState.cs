using UnityEngine;

/// <summary>
/// One look of the valley (decision P51): the sun, the ambient light (trilight), the fog, the sky and which
/// StateGroups exist (for example Primavera, Otono, Fuego, Cenizas). The EnvironmentDirector of the Viaje scene sets
/// it at once or blends to it, since Unity only uses the RenderSettings of the active scene (Viaje) and the scenery
/// scenes bring no sun of their own.
/// </summary>
[CreateAssetMenu(fileName = "Estado", menuName = "WarriorWoke/Environment State")]
public class EnvironmentState : ScriptableObject
{
    [Header("Sol")]
    public Vector3 SunEuler = new Vector3(38f, 30f, 0f);
    public Color SunColor = new Color(1f, 0.88f, 0.72f);
    public float SunIntensity = 1.1f;

    [Header("Ambiente (trilight)")]
    public Color AmbientSky = new Color(0.66f, 0.61f, 0.42f);
    public Color AmbientEquator = new Color(0.36f, 0.40f, 0.17f);
    public Color AmbientGround = new Color(0.03f, 0.04f, 0.04f);

    [Header("Niebla (exponencial al cuadrado)")]
    public Color FogColor = new Color(0.40f, 0.40f, 0.27f);
    public float FogDensity = 0.012f;

    [Header("Cielo (WarriorWoke/Cielo)")]
    public Color SkyTint = new Color(0.62f, 0.56f, 0.40f);
    public float SkyExposure = 1.1f;

    [Tooltip("How much of the sky the clouds cover (WarriorWoke/Cielo, 2026-11-16): 0 clear, 1 overcast.")]
    [Range(0f, 1f)] public float CloudCover = 0.45f;

    [Tooltip("Keys of the StateGroups shown in this state; every other group is hidden.")]
    public string[] ActiveGroups = new string[0];

    /// <summary>The state shows the group with this key.</summary>
    public bool Shows(string key)
    {
        if (ActiveGroups == null) return false;
        foreach (string k in ActiveGroups)
            if (k == key) return true;
        return false;
    }
}
