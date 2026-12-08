using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The way out of a mandatory encounter (decision P54). Its barriers stand while any of its enemies lives, so the
/// player cannot run or jump past the fight; when the last one falls they go for good, with the notice in front of
/// them. Unlike BossArena nothing closes behind the player, no enemy is engaged and the music does not change.
/// </summary>
public class EncounterGate : MonoBehaviour
{
    [SerializeField] private Enemy[] enemies = new Enemy[0];
    [SerializeField] private GameObject[] barriers = new GameObject[0];
    [SerializeField] private TutorialZone notice;

    /// <summary>Every enemy fell: the way is open for good.</summary>
    public bool Cleared { get; private set; }

    public IReadOnlyList<Enemy> Enemies => enemies;

    /// <summary>What blocks the way out while the fight lasts (never on the Obstacle layer: parkour must not climb it).</summary>
    public IReadOnlyList<GameObject> Barriers => barriers;

    /// <summary>Wires the gate (the level builder).</summary>
    public void Configure(Enemy[] guards, GameObject[] blocking, TutorialZone message = null)
    {
        enemies = guards ?? new Enemy[0];
        barriers = blocking ?? new GameObject[0];
        notice = message;
        Cleared = false;
        Refresh();
    }

    private void Awake() => Refresh();

    // Polled, not on HealthSystem.OnDeath: a guard destroyed or killed before this woke still counts as fallen
    private void Update()
    {
        if (!Cleared) Refresh();
    }

    private void Refresh()
    {
        if (!Cleared && AllFallen()) Cleared = true;
        foreach (GameObject barrier in barriers)
            if (barrier != null && barrier.activeSelf == Cleared) barrier.SetActive(!Cleared);
        if (Cleared && notice != null && notice.gameObject.activeSelf) notice.gameObject.SetActive(false);
    }

    private bool AllFallen()
    {
        foreach (Enemy enemy in enemies)
            if (enemy != null && !enemy.IsDead) return false;
        return true;
    }
}
