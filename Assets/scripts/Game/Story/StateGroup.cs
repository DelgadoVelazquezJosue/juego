using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Objects of a scenery that exist only in some states (decision P51): its children are shown when the
/// EnvironmentState names its Key and hidden otherwise. The group itself stays active, so it is always in All even
/// with its children hidden. Scenery builders put flames, ashes or autumn leaves under one.
/// </summary>
public class StateGroup : MonoBehaviour
{
    private static readonly List<StateGroup> Groups = new List<StateGroup>();

    [Tooltip("The name EnvironmentState.ActiveGroups uses (Primavera, Otono, Fuego, Cenizas...).")]
    public string Key = "";

    /// <summary>Every group of the loaded scenes.</summary>
    public static IReadOnlyList<StateGroup> All => Groups;

    /// <summary>Its children are shown.</summary>
    public bool Shown { get; private set; } = true;

    public void SetShown(bool shown)
    {
        Shown = shown;
        foreach (Transform child in transform)
            child.gameObject.SetActive(shown);
    }

    private void OnEnable()
    {
        if (!Groups.Contains(this)) Groups.Add(this);
        // A scenery loaded after the state was set takes it on arrival
        EnvironmentState current = EnvironmentDirector.Instance != null ? EnvironmentDirector.Instance.Current : null;
        if (current != null) SetShown(current.Shows(Key));
    }

    private void OnDisable() => Groups.Remove(this);
}
