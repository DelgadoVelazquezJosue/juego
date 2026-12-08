using UnityEngine;

/// <summary>
/// Applies an AgeProfile to the player (decision P51): a tint on every renderer through a MaterialPropertyBlock (the
/// materials stay shared and untouched). Apply(null) is the adult: the property blocks are cleared. The
/// StoryDirector calls it at the start of each chapter.
/// </summary>
public class PlayerAge : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private MaterialPropertyBlock _block;

    /// <summary>The profile in use; null is the adult.</summary>
    public AgeProfile Current { get; private set; }

    public void Apply(AgeProfile profile)
    {
        Current = profile;
        _block ??= new MaterialPropertyBlock();
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = r.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (profile == null || materials[i] == null || !materials[i].HasProperty(BaseColorId))
                {
                    r.SetPropertyBlock(null, i);
                    continue;
                }
                // Base color of each material times the tint
                _block.Clear();
                _block.SetColor(BaseColorId, materials[i].GetColor(BaseColorId) * profile.Tint);
                r.SetPropertyBlock(_block, i);
            }
        }
    }
}
