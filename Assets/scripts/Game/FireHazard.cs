using UnityEngine;

/// <summary>
/// A fire burns whoever walks into it (2026-11-20, Axel: "cuando te acerques al fuego te haga daño"): while the
/// player's body (its CharacterController's bounds) overlaps the box of the flames, it takes <see cref="damage"/>
/// every <see cref="interval"/> seconds, with the usual hit reaction and i-frames. Enemies are not burnt. The box is
/// in world space, set by FireEffects when it builds the fire (the flames' lower part and the height they lick up to).
/// No physics: a bounds test per frame, without allocations.
/// </summary>
public class FireHazard : MonoBehaviour
{
    [Tooltip("World-space centre of the burning box.")]
    [SerializeField] private Vector3 center;
    [Tooltip("World-space size of the burning box.")]
    [SerializeField] private Vector3 size = Vector3.one;
    [Tooltip("Damage of each burn.")]
    [SerializeField] private int damage = 6;
    [Tooltip("Seconds between burns while inside.")]
    [SerializeField] private float interval = 0.5f;

    private static HealthSystem _player;
    private static CharacterController _body;
    private static float _nextSearch;
    private float _nextBurn;

    /// <summary>The burning box (world space), set by the level builders.</summary>
    public void Configure(Vector3 worldCenter, Vector3 worldSize)
    {
        center = worldCenter;
        size = worldSize;
    }

    public Bounds Area => new Bounds(center, size);

    /// <summary>Damage of each burn (a fire the route must not be walked into burns harder).</summary>
    public int Damage
    {
        get => damage;
        set => damage = Mathf.Max(0, value);
    }

    private void Update()
    {
        if (_player == null || _body == null)
        {
            if (Time.time < _nextSearch) return;
            _nextSearch = Time.time + 1f;
            PlayerMovement movement = FindAnyObjectByType<PlayerMovement>();
            if (movement == null) return;
            _player = movement.GetComponent<HealthSystem>();
            _body = movement.GetComponent<CharacterController>();
            if (_player == null || _body == null) return;
        }
        if (_player.IsDead || Time.time < _nextBurn || !_body.enabled) return;
        if (!new Bounds(center, size).Intersects(_body.bounds)) return;
        _nextBurn = Time.time + interval;
        _player.TakeDamage(damage, center);
        ThrowBack();
    }

    /// <summary>
    /// The burn throws the player back out of the flames (2026-11-28, Axel: "cuando reciba daño de fuego se haga para
    /// atrás"): across the box's nearest side, far enough for the body to clear it, so the burns do not chain.
    /// </summary>
    private void ThrowBack()
    {
        var movement = _body.GetComponent<PlayerMovement>();
        if (movement == null || _player.IsDead) return;
        Bounds box = new Bounds(center, size);
        Vector3 p = _body.bounds.center;
        float r = _body.radius;
        // The way out with the least to cover: west, east, south or north
        float west = p.x - box.min.x, east = box.max.x - p.x, south = p.z - box.min.z, north = box.max.z - p.z;
        float least = Mathf.Min(Mathf.Min(west, east), Mathf.Min(south, north));
        Vector3 dir = least == west ? Vector3.left : least == east ? Vector3.right : least == south ? Vector3.back : Vector3.forward;
        movement.Recoil(dir, Mathf.Clamp(Mathf.Max(0f, least) + r + 0.5f, 1f, 3f));
    }
}
