using System.Collections;
using System.Linq;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Dorian's ages (P51, spec §8). The child at 0.7 of the adult's size was tried on 2026-11-10 and dropped (the
    /// blows are tuned to the adult's reach in metres and the gaits to his speed): chapter 1 uses the adult model,
    /// and an AgeProfile only tints him (the young Dorian: lighter clothes). Back to the adult (null profile), the
    /// materials are as before.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private static IEnumerator AgeSection()
        {
            var age = _movement.GetComponent<PlayerAge>();
            if (!Check(age != null, "Edad: el jugador tiene PlayerAge")) yield break;
            Renderer[] renderers = _movement.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled).ToArray();
            Debug.Log($"{Tag} INFO  Edad: renderers del jugador: {string.Join(", ", renderers.Select(r => r.name))}");
            Renderer tinted = renderers.FirstOrDefault(r => r.sharedMaterial != null && r.sharedMaterial.HasProperty(BaseColorId));
            if (!Check(tinted != null, $"Edad: el modelo tiene color base ({renderers.Length} renderers)")) yield break;

            var young = ScriptableObject.CreateInstance<AgeProfile>();
            young.DisplayName = "Joven (prueba)";
            young.Tint = new Color(0.5f, 0.5f, 0.5f);
            age.Apply(young);
            yield return null;

            var block = new MaterialPropertyBlock();
            tinted.GetPropertyBlock(block, 0);
            Color expected = tinted.sharedMaterial.GetColor(BaseColorId) * young.Tint;
            Color got = block.GetColor(BaseColorId);
            Check(age.Current == young && Vector4.Distance(got, expected) < 0.01f,
                  $"Edad: el perfil tiñe el color base de '{tinted.name}' ({got} = {expected}) sin cambiar el material");
            Check(Mathf.Abs(_movement.transform.lossyScale.y - 1f) < 0.001f && renderers.All(r => r.enabled),
                  "Edad: el perfil no cambia el tamaño del jugador ni oculta piezas");

            // Back to the adult: no tint
            age.Apply(null);
            yield return null;
            tinted.GetPropertyBlock(block, 0);
            Check(age.Current == null && block.isEmpty, "Edad: sin perfil vuelve al adulto (sin tinte)");
            Object.DestroyImmediate(young);
        }
    }
}
