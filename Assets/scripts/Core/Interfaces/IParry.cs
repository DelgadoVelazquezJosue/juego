/// <summary>
/// Optional hook that lets the owner of a HealthSystem deflect a melee blow before it lands (decision P44, the
/// player's parry: the guard raised just before the blow, from the front). HealthSystem looks for it on the same
/// GameObject in Awake and asks only for blows that can be parried (TakeDamage with parryable).
/// </summary>
public interface IParry
{
    /// <summary>True if the blow from <paramref name="source"/> is deflected (it then deals no damage).</summary>
    bool TryParry(UnityEngine.Vector3 source);
}
