using UnityEngine;

/// <summary>
/// (2026-11-28, Axel: "que nos derribe y destruya la casa"; 2026-12-02: "cuando el jefe tenga vida en cero diga el diálogo
/// de cenizas y después se rompa el techo, ya que la trompeta indica que comienzan las catapultas") the level 2 dojo
/// comes down after its leader dies: BossAftermath calls <see cref="Collapse"/> once his line and the war horn have
/// sounded. A catapult's burning stone (<see cref="Projectile"/>) comes down out of the south onto the roof; with its blow
/// the hall gives way: the roof and its beams drop into the hall and are gone in the dust, the ruins (rubble, broken
/// beams) are left along the walls, the floor shakes and the player is thrown to the floor. Once only; it stays fallen.
/// <see cref="CollapseSilently"/> leaves it fallen without any of it (an attempt that starts after the leader's death).
/// </summary>
public class DojoCollapse : MonoBehaviour
{
    [Tooltip("What drops and is gone: the roof, its beams, the shelves on the walls.")]
    public Transform[] Falling = new Transform[0];
    [Tooltip("What is left: hidden until the hall falls.")]
    public GameObject[] Ruins = new GameObject[0];
    public ParticleSystem Dust;
    public AudioSource Crash;
    [Tooltip("The catapult's burning stone (hidden until it flies): it strikes the roof's middle.")]
    public Transform Projectile;
    [Tooltip("Where the stone strikes (world): the roof's ridge over the hall's middle.")]
    public Vector3 Impact;
    [Tooltip("Where the stone comes from, relative to the impact: the catapults are south of the village.")]
    public Vector3 Launch = new Vector3(-12f, 38f, -55f);
    [Tooltip("Seconds the stone flies.")]
    public float FlightSeconds = 1.1f;

    /// <summary>The hall came down (or was left fallen).</summary>
    public bool Collapsed { get; private set; }

    /// <summary>The hall started to come down, its stone in the air.</summary>
    public bool Triggered { get; private set; }

    /// <summary>The level's dojo (one per level), for the rocks of the escape that start with it.</summary>
    public static DojoCollapse Instance { get; private set; }

    private const float FallTime = 0.9f, FallDepth = 3.6f;
    private Vector3[] _from;
    private Quaternion[] _rot0, _tilt;
    private bool _falling, _flying;
    private float _fallStart, _flightStart;

    private void Awake() => Instance = this;

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        foreach (GameObject ruin in Ruins) if (ruin != null) ruin.SetActive(false);
        if (Projectile != null) Projectile.gameObject.SetActive(false);
    }

    /// <summary>The catapult's stone flies to the roof and the hall falls with its blow.</summary>
    public void Collapse()
    {
        if (Triggered) return;
        Triggered = true;
        if (Projectile == null) { Fall(); return; }
        Projectile.position = Impact + Launch;
        Projectile.gameObject.SetActive(true);
        _flightStart = Time.time;
        _flying = true;
    }

    /// <summary>The hall is left fallen at once, without the stone, the dust, the sound or the blow.</summary>
    public void CollapseSilently()
    {
        if (Collapsed) return;
        Triggered = Collapsed = true;
        _flying = _falling = false;
        if (Projectile != null) Projectile.gameObject.SetActive(false);
        foreach (Transform f in Falling) if (f != null) f.gameObject.SetActive(false);
        foreach (GameObject ruin in Ruins) if (ruin != null) ruin.SetActive(true);
    }

    private void Update()
    {
        if (_flying) Fly();
        if (_falling) Drop();
    }

    // A high arc out of the south: the stone drops onto the ridge, spinning
    private void Fly()
    {
        float t = Mathf.Clamp01((Time.time - _flightStart) / Mathf.Max(0.05f, FlightSeconds));
        Vector3 p = Vector3.Lerp(Impact + Launch, Impact, t);
        p.y += Mathf.Sin(t * Mathf.PI) * 6f;
        Projectile.position = p;
        Projectile.Rotate(220f * Time.deltaTime, 90f * Time.deltaTime, 0f, Space.Self);
        if (t < 1f) return;
        _flying = false;
        Fall();
    }

    private void Fall()
    {
        Collapsed = true;
        if (Player.Instance != null && Player.Instance.TryGetComponent(out PlayerMovement movement))
            movement.KnockDown(Impact);
        Camera cam = Camera.main;
        if (cam != null && cam.TryGetComponent(out CameraFollow follow)) follow.AddShake(1f);
        if (Dust != null) Dust.Play(true);
        if (Crash != null) Crash.Play();
        _from = new Vector3[Falling.Length];
        _rot0 = new Quaternion[Falling.Length];
        _tilt = new Quaternion[Falling.Length];
        for (int i = 0; i < Falling.Length; i++)
        {
            if (Falling[i] == null) continue;
            _from[i] = Falling[i].position;
            _rot0[i] = Falling[i].rotation;
            _tilt[i] = Quaternion.Euler(Random.Range(-25f, 25f), Random.Range(-10f, 10f), Random.Range(-25f, 25f));
            foreach (Transform t in Falling[i].GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
        }
        _fallStart = Time.time;
        _falling = true;
    }

    private void Drop()
    {
        float t = Mathf.Clamp01((Time.time - _fallStart) / FallTime);
        for (int i = 0; i < Falling.Length; i++)
        {
            if (Falling[i] == null) continue;
            float k = Mathf.Clamp01(t * (1f + i * 0.08f));   // the pieces give way one after another
            Falling[i].SetPositionAndRotation(_from[i] + Vector3.down * FallDepth * k * k, Quaternion.Slerp(_rot0[i], _tilt[i] * _rot0[i], k));
        }
        // the stone goes down with the roof, into the hall, and burns out in the rubble
        if (Projectile != null) Projectile.position = Impact + Vector3.down * Mathf.Min(FallDepth + 1f, (FallDepth + 1f) * t * t);
        if (t >= 0.55f)
            foreach (GameObject ruin in Ruins) if (ruin != null && !ruin.activeSelf) ruin.SetActive(true);
        if (t < 1f) return;
        _falling = false;
        foreach (Transform f in Falling) if (f != null) f.gameObject.SetActive(false);
    }
}
