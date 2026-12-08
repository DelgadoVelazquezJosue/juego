using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A weapon lying on the ground that the player picks up with E (GDD §5.10, decision P42): placed in a level
/// (ParkourTestCircuitBuilder), dropped by an enemy that dies (Enemy) or left by the player when it takes
/// another one (WeaponHolder.Drop). PlayerInteraction finds the nearest one in reach and in sight
/// (<see cref="All"/>); PlayerPickUpState takes it at the moment the hand reaches it. A pickup is taken
/// once: <see cref="Take"/> removes it, so the weapon never exists twice (on the ground and in the hand).
/// </summary>
public class WeaponPickup : MonoBehaviour
{
    [Tooltip("The weapon this pickup gives.")]
    [SerializeField] private WeaponData weapon;

    private static readonly List<WeaponPickup> _all = new List<WeaponPickup>();

    /// <summary>The pickups in the scene (no allocations: PlayerInteraction walks it every frame).</summary>
    public static IReadOnlyList<WeaponPickup> All => _all;

    /// <summary>Layers a pickup rests on.</summary>
    private static int _groundMask = -1;
    private static int GroundMask => _groundMask >= 0 ? _groundMask : (_groundMask = LayerMask.GetMask("Ground", "Obstacle"));

    public WeaponData Weapon => weapon;

    /// <summary>Not taken yet: it can be picked up.</summary>
    public bool Available => !_taken && weapon != null && isActiveAndEnabled;

    /// <summary>The centre of the weapon (bounds of its meshes): what the line of sight checks.</summary>
    public Vector3 Center { get; private set; }

    /// <summary>Where the fist holds the weapon (the weapon model's origin, HandGrip): what the hand reaches.</summary>
    public Vector3 GripPoint => _grip != null ? _grip.position : Center;

    private Transform _grip;

    private bool _taken;

    private void OnEnable()
    {
        _all.Add(this);
        Center = MeasureCenter();
        _grip = FindGrip(transform);
    }

    /// <summary>The weapon model's root: the parent of its "Punta" point (null: the pickup has none).</summary>
    private static Transform FindGrip(Transform t)
    {
        foreach (Transform child in t.GetComponentsInChildren<Transform>(true))
            if (child.name == "Punta") return child.parent;
        return null;
    }

    private void OnDisable() => _all.Remove(this);

    /// <summary>Takes the weapon off the ground (once): returns it, or null if it was already taken.</summary>
    public WeaponData Take()
    {
        if (!Available) return null;
        _taken = true;
        gameObject.SetActive(false);
        Destroy(gameObject);
        return weapon;
    }

    /// <summary>Wires the pickup (the builders and Spawn).</summary>
    public void Configure(WeaponData data) => weapon = data;

    /// <summary>
    /// Leaves <paramref name="data"/> on the ground near <paramref name="position"/>: its pickup prefab (or its held
    /// model) lying flat on the surface below, along <paramref name="rotation"/>'s heading. Returns the pickup.
    /// </summary>
    public static WeaponPickup Spawn(WeaponData data, Vector3 position, Quaternion rotation)
    {
        if (data == null) return null;
        GameObject source = data.PickupPrefab != null ? data.PickupPrefab : data.HeldPrefab;
        GameObject go = source != null ? Instantiate(source) : new GameObject();
        go.name = $"Arma_{data.WeaponName}";
        var pickup = go.GetComponent<WeaponPickup>();
        if (pickup == null) pickup = go.AddComponent<WeaponPickup>();
        pickup.Configure(data);
        // A pickup prefab already lies down; a held model (fist at its origin, blade along +Y) is laid on its side
        Quaternion heading = Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);
        go.transform.rotation = data.PickupPrefab != null ? heading : heading * LyingDown;
        go.transform.position = position;
        Rest(go.transform);
        pickup.Center = pickup.MeasureCenter();
        return pickup;
    }

    /// <summary>A held model's rotation lying down: the blade (+Y) forward, the flat of the blade on the ground.</summary>
    public static readonly Quaternion LyingDown = Quaternion.Euler(0f, 0f, 90f) * Quaternion.Euler(90f, 0f, 0f);

    /// <summary>Moves <paramref name="t"/> down (or up) until its lowest point rests on the surface under it.</summary>
    public static void Rest(Transform t)
    {
        Bounds b = RendererBounds(t);
        if (b.size == Vector3.zero) return;
        // From just above it (not from high up: under a roof the ray would land on the roof)
        Vector3 from = new Vector3(b.center.x, b.center.y + 0.5f, b.center.z);
        if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, 6f, GroundMask, QueryTriggerInteraction.Ignore)) return;
        t.position += Vector3.up * (hit.point.y + 0.01f - b.min.y);
    }

    private Vector3 MeasureCenter()
    {
        Bounds b = RendererBounds(transform);
        return b.size == Vector3.zero ? transform.position : b.center;
    }

    private static Bounds RendererBounds(Transform t)
    {
        var bounds = new Bounds();
        bool any = false;
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
        {
            if (!any) { bounds = r.bounds; any = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return bounds;
    }
}
