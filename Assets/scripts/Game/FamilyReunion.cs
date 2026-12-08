using UnityEngine;

/// <summary>
/// (2026-11-29, Axel: "al fin podamos encontrar a nuestra familia según el GDD, para descansar en paz"; 2026-12-02: "en una
/// casa al fondo del campo con la puerta abierta, pero que no se vea lo que hay adentro") the end of the game in the field
/// of white flowers: the family's house stands at its far end, its door open on the dark. Once the Commander is dead (his
/// BossArena cleared) and his line has been said, the last exit at its doorway opens: walking up to it ends the game
/// (LevelExit, its farewell line, the credits). Shut until then.
/// </summary>
public class FamilyReunion : MonoBehaviour
{
    public BossArena Arena;
    [Tooltip("The last exit, at the house's doorway (shut until the Commander is dead).")]
    public LevelExit Exit;
    [Tooltip("Seconds after the Commander's death (his line first).")]
    public float Delay = 5f;

    /// <summary>The way to the family is open.</summary>
    public bool Shown { get; private set; }

    private float _clearedAt = -1f;

    private void Start()
    {
        if (Exit != null) Exit.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (Arena == null || !Arena.Cleared) return;
        if (_clearedAt < 0f) _clearedAt = Time.time;
        if (Time.time - _clearedAt < Delay) return;
        Shown = true;
        if (Exit != null) Exit.gameObject.SetActive(true);
        enabled = false;
    }
}
