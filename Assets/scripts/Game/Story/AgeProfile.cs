using UnityEngine;

/// <summary>
/// One age of Dorian (decision P51, spec §8): a tint over the player's model (the young Dorian of chapter 1 wears
/// lighter clothes). The model keeps the adult's size and pieces: the child at 0.7 was dropped on 2026-11-10 (the
/// blows are tuned to the adult's reach and the gaits to his speed), and the model is one mesh with one texture, so
/// the kasa cannot be hidden on its own. The adult has no profile (null): PlayerAge.Apply(null) restores the model
/// as it is in Player.prefab.
/// </summary>
[CreateAssetMenu(fileName = "Edad", menuName = "WarriorWoke/Age Profile")]
public class AgeProfile : ScriptableObject
{
    [Tooltip("Name shown in the editor and the test logs.")]
    public string DisplayName = "Edad";

    [Tooltip("Multiplies every material's base color (white = unchanged).")]
    public Color Tint = Color.white;
}
