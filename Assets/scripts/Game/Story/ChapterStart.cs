using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Where a chapter begins (decision P51): its position and facing, named by Id (ChapterData.StartPoint). The
/// scenery builders place one per chapter that starts in their scene; the player reappears here after a death.
/// </summary>
public class ChapterStart : MonoBehaviour
{
    private static readonly List<ChapterStart> Starts = new List<ChapterStart>();

    public string Id = "";

    /// <summary>The start with this Id among the loaded scenes, or null.</summary>
    public static ChapterStart Find(string id)
    {
        foreach (ChapterStart s in Starts)
            if (s.Id == id) return s;
        return null;
    }

    private void OnEnable()
    {
        if (!Starts.Contains(this)) Starts.Add(this);
    }

    private void OnDisable() => Starts.Remove(this);

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.9f, 0.7f, 0.2f);
        Gizmos.DrawWireSphere(transform.position, 0.5f);
        Gizmos.DrawLine(transform.position, transform.position + transform.forward * 1.5f);
    }
}
