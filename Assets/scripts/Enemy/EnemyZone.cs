using UnityEngine;

/// <summary>
/// The area an enemy guards (GDD §5.14: an enemy never leaves its zone). A box (its BoxCollider, a trigger
/// that blocks nothing): the enemy notices the player only inside it. Since P58 (2026-11-27) a fight that began
/// in it may follow the player a leash beyond it (Enemy.LeashMargin) before the enemy gives up, searches and goes
/// back to its post: before, stepping out of the box ended the chase at once and the group could be drawn out
/// and fought one by one. Optional patrol points (child transforms named "Patrulla*") make the guards walk a
/// route; without them they stand at their post and look around.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class EnemyZone : MonoBehaviour
{
    private BoxCollider _box;
    private Transform[] _patrol = new Transform[0];

    /// <summary>The patrol route (may be empty).</summary>
    public Transform[] Patrol => _patrol;

    private void Awake()
    {
        _box = GetComponent<BoxCollider>();
        _box.isTrigger = true;
        int n = 0;
        foreach (Transform child in transform) if (child.name.StartsWith("Patrulla")) n++;
        _patrol = new Transform[n];
        n = 0;
        foreach (Transform child in transform) if (child.name.StartsWith("Patrulla")) _patrol[n++] = child;
    }

    /// <summary>Whether a point (on the floor) is inside the zone, horizontally, grown by <paramref name="margin"/> metres.</summary>
    public bool Contains(Vector3 point, float margin = 0f)
    {
        if (_box == null) _box = GetComponent<BoxCollider>();
        Vector3 local = transform.InverseTransformPoint(point) - _box.center;
        Vector3 half = HalfSize(margin);
        return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.z) <= half.z;
    }

    /// <summary>The closest point of the zone (grown by <paramref name="margin"/> metres) to <paramref name="point"/> (on its floor plane).</summary>
    public Vector3 Clamp(Vector3 point, float margin = 0f)
    {
        if (_box == null) _box = GetComponent<BoxCollider>();
        Vector3 local = transform.InverseTransformPoint(point) - _box.center;
        Vector3 half = HalfSize(margin);
        local.x = Mathf.Clamp(local.x, -half.x + 0.5f, half.x - 0.5f);
        local.z = Mathf.Clamp(local.z, -half.z + 0.5f, half.z - 0.5f);
        Vector3 world = transform.TransformPoint(local + _box.center);
        world.y = point.y;
        return world;
    }

    /// <summary>Half the box in its local axes, grown by <paramref name="margin"/> metres of the world (scale undone).</summary>
    private Vector3 HalfSize(float margin)
    {
        Vector3 half = _box.size * 0.5f;
        if (margin <= 0f) return half;
        Vector3 scale = transform.lossyScale;
        half.x += margin / Mathf.Max(0.001f, Mathf.Abs(scale.x));
        half.z += margin / Mathf.Max(0.001f, Mathf.Abs(scale.z));
        return half;
    }
}
