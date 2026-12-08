using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A checkpoint (GDD §5.13 and §6, decision P52): a trigger that, the first time the living player walks in during a
/// game, becomes the respawn point and keeps the weapon he holds then; after a death (or Reiniciar desde checkpoint)
/// he reappears there with full health and that weapon. In the journey the StoryDirector records it (and the save
/// writes it); without a director it only moves the respawn point. Each one activates once per game: the reached ids
/// are forgotten when a level begins (StoryDirector.BeginChapter calls ResetReached). The level builders place them.
/// </summary>
[RequireComponent(typeof(Collider))]
public class Checkpoint : MonoBehaviour
{
    private static readonly List<Checkpoint> Placed = new List<Checkpoint>();
    private static readonly HashSet<string> Reached = new HashSet<string>();

    public string Id = "";

    /// <summary>Fires when a checkpoint activates.</summary>
    public static event System.Action<Checkpoint> Activated;

    /// <summary>The checkpoint with this id among the loaded scenes, or null.</summary>
    public static Checkpoint Find(string id)
    {
        foreach (Checkpoint c in Placed)
            if (c.Id == id) return c;
        return null;
    }

    /// <summary>Forgets which checkpoints were reached (a new level).</summary>
    public static void ResetReached() => Reached.Clear();

    /// <summary>Marks a checkpoint as reached without walking in (a saved game resumed there).</summary>
    public static void MarkReached(string id)
    {
        if (!string.IsNullOrEmpty(id)) Reached.Add(id);
    }

    private void Reset() => GetComponent<Collider>().isTrigger = true;

    private void OnEnable()
    {
        if (!Placed.Contains(this)) Placed.Add(this);
    }

    private void OnDisable() => Placed.Remove(this);

    private void OnTriggerEnter(Collider other)
    {
        Player player = other.GetComponentInParent<Player>();
        if (player == null || Reached.Contains(Id)) return;
        var health = player.GetComponent<HealthSystem>();
        if (health != null && health.IsDead) return;
        Reached.Add(Id);
        if (StoryDirector.Instance != null) StoryDirector.Instance.ReachCheckpoint(this);
        else player.GetComponent<PlayerMovement>()?.SetRespawnPoint(transform.position + Vector3.up * 1.2f, transform.rotation);
        Activated?.Invoke(this);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.3f, 0.8f, 0.4f);
        Gizmos.DrawWireCube(transform.position + Vector3.up, new Vector3(2f, 2f, 0.2f));
    }
}
