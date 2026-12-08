using UnityEngine;

/// <summary>
/// (2026-11-28, Axel: "que cuando todo haya acabado comiencen a caer piedras donde tengamos que correr para escapar") once
/// the level 2 leader falls the mountain over the village gives way: rocks come down out of the sky around the player
/// while it runs for the exit, ahead of it and to its sides (a shadow on the ground warns first); each lands in dust
/// with a thud and stays a moment. Inside <see cref="Area"/> only (the village, the escape). Pooled: no allocations once running.
/// (2026-12-02, Axel: "que comiencen a caer las piedras con fuego"; "que la trompeta indique que comienzan las catapultas")
/// they are the catapults' burning stones: they start once the dojo falls (DojoCollapse, after the war horn), come in
/// on a high arc out of the south (<see cref="Slant"/>), burn as they fly (the templates carry their fire, smoke and light)
/// and go on burning a while where they land.
/// (2026-12-02, Axel: "las piedras no deben caer ni obstaculizar el camino, deben quedar como decoración a los lados";
/// "que tiemble la pantalla cuando caiga una") they land only beside the way, at least <see cref="SideMin"/> to either
/// side of the player's line, never hurt, and every landing shakes the view, harder the closer it is. ("que cuando entres
/// en la cueva deje de caer meteoritos") none falls once the player is in the cave (<see cref="Covered"/>) or past it.
/// </summary>
public class FallingRocks : MonoBehaviour
{
    public BossArena Arena;
    [Tooltip("Where rocks may land (world XZ: min x, min z, size x, size z).")]
    public Rect Area = new Rect(-22f, 140f, 44f, 46f);
    [Tooltip("The rocks (hidden templates, cloned into the pool).")]
    public GameObject[] Templates = new GameObject[0];
    public ParticleSystem Dust;
    public AudioClip[] Thuds = new AudioClip[0];
    [Tooltip("Seconds between rocks.")]
    public Vector2 Interval = new Vector2(0.45f, 1.1f);
    [Tooltip("Metres to the side of the player's line a stone lands, at least and at most.")]
    public float SideMin = 4f, SideMax = 9f;
    public float StartDelay = 4f;
    [Tooltip("Metres south of its landing a stone starts its fall from (the catapults' arc); 0 straight down.")]
    public float Slant = 14f;
    [Tooltip("The cave (world XZ: min x, min z, size x, size z): from its entrance on no stone falls.")]
    public Rect Covered;

    private const int PoolSize = 14;
    private const float DropHeight = 28f, Gravity = 22f, Linger = 5f;
    private GameObject[] _rocks;
    private GameObject[] _shadows;
    private Vector3[] _target, _from;
    private float[] _spawnedAt, _landedAt;
    private float _next = -1f, _clearedAt = -1f;
    private int _cursor;
    private AudioSource _audio;
    private Material _shadowMat;

    private void Start()
    {
        if (Templates.Length == 0) { enabled = false; return; }
        _rocks = new GameObject[PoolSize];
        _shadows = new GameObject[PoolSize];
        _target = new Vector3[PoolSize];
        _from = new Vector3[PoolSize];
        _spawnedAt = new float[PoolSize];
        _landedAt = new float[PoolSize];
        _shadowMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        _shadowMat.SetColor("_BaseColor", new Color(0f, 0f, 0f, 0.45f));
        _shadowMat.SetFloat("_Surface", 1f);   // transparent
        _shadowMat.SetFloat("_Blend", 0f);
        _shadowMat.SetOverrideTag("RenderType", "Transparent");
        _shadowMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        _shadowMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        _shadowMat.SetInt("_ZWrite", 0);
        _shadowMat.renderQueue = 3000;
        _shadowMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        for (int i = 0; i < PoolSize; i++)
        {
            _rocks[i] = Instantiate(Templates[i % Templates.Length], transform);
            _rocks[i].SetActive(false);
            foreach (Collider c in _rocks[i].GetComponentsInChildren<Collider>()) Destroy(c);
            _shadows[i] = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(_shadows[i].GetComponent<Collider>());
            _shadows[i].transform.SetParent(transform, false);
            _shadows[i].GetComponent<MeshRenderer>().sharedMaterial = _shadowMat;
            _shadows[i].GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _shadows[i].SetActive(false);
            _landedAt[i] = -1f;
        }
        _audio = gameObject.AddComponent<AudioSource>();
        _audio.spatialBlend = 0f;
        _audio.playOnAwake = false;
    }

    private void OnDestroy()
    {
        if (_shadowMat != null) Destroy(_shadowMat);
    }

    private void Update()
    {
        // (2026-12-02) with the dojo's fall (the catapults' first stone); without a dojo, once the arena is cleared
        DojoCollapse dojo = DojoCollapse.Instance;
        if (dojo != null ? !dojo.Collapsed : Arena == null || !Arena.Cleared) return;
        if (_clearedAt < 0f) { _clearedAt = Time.time; _next = Time.time + StartDelay; }
        Player player = Player.Instance;
        if (player != null && Time.time >= _next)
        {
            _next = Time.time + Random.Range(Interval.x, Interval.y);
            Spawn(player.transform);
        }
        for (int i = 0; i < PoolSize; i++) Tick(i, player);
    }

    private void Spawn(Transform player)
    {
        // Ahead and to one side of the way it runs, never on it (2026-12-02)
        Vector3 fwd = player.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
        fwd.Normalize();
        Vector3 side = new Vector3(fwd.z, 0f, -fwd.x);
        // in the cave or past it (its outcrop, the exit) none falls
        if (Covered.width > 0f && player.position.z >= Covered.yMin) return;
        float ahead = Random.Range(2f, 12f), sideways = Random.Range(SideMin, SideMax) * (Random.value < 0.5f ? 1f : -1f);
        Vector3 p = Beside(player.position, fwd, side, ahead, sideways);
        if (Off(p, player.position, side) < SideMin - 0.5f) p = Beside(player.position, fwd, side, ahead, -sideways);   // the other side
        if (Off(p, player.position, side) < SideMin - 0.5f) return;   // both sides clamped back onto the way
        if (!Physics.Raycast(new Vector3(p.x, player.position.y + 15f, p.z), Vector3.down, out RaycastHit hit, 40f, ~0, QueryTriggerInteraction.Ignore)) return;
        int i = _cursor;
        _cursor = (_cursor + 1) % PoolSize;
        _target[i] = hit.point;
        _from[i] = new Vector3(0f, 0f, -Slant);
        _spawnedAt[i] = Time.time;
        _landedAt[i] = -1f;
        GameObject rock = _rocks[i];
        rock.transform.SetPositionAndRotation(hit.point + Vector3.up * DropHeight + _from[i], Random.rotation);
        rock.transform.localScale = Vector3.one * Random.Range(0.5f, 0.95f);
        rock.SetActive(true);
        _shadows[i].transform.SetPositionAndRotation(hit.point + Vector3.up * 0.04f, Quaternion.identity);
        _shadows[i].transform.localScale = new Vector3(0.3f, 0.01f, 0.3f);
        _shadows[i].SetActive(true);
    }

    /// <summary>A point <paramref name="ahead"/> of the player and <paramref name="sideways"/> to its side, inside <see cref="Area"/>.</summary>
    private Vector3 Beside(Vector3 player, Vector3 fwd, Vector3 side, float ahead, float sideways)
    {
        Vector3 p = player + fwd * ahead + side * sideways;
        p.x = Mathf.Clamp(p.x, Area.xMin, Area.xMax);
        p.z = Mathf.Clamp(p.z, Area.yMin, Area.yMax);
        return p;
    }

    /// <summary>How far to the side of the player's line <paramref name="p"/> is.</summary>
    private static float Off(Vector3 p, Vector3 player, Vector3 side) => Mathf.Abs(Vector3.Dot(p - player, side));

    private void Tick(int i, Player player)
    {
        GameObject rock = _rocks[i];
        if (!rock.activeSelf) return;
        if (_landedAt[i] >= 0f)
        {
            float since = Time.time - _landedAt[i];
            if (since > Linger) rock.transform.position += Vector3.down * Time.deltaTime * 0.5f;   // it settles out of sight
            if (since > Linger + 3f) rock.SetActive(false);
            return;
        }
        float fallen = 0.5f * Gravity * (Time.time - _spawnedAt[i]) * (Time.time - _spawnedAt[i]);
        float k = Mathf.Clamp01(fallen / DropHeight);
        _shadows[i].transform.localScale = new Vector3(Mathf.Lerp(0.3f, 2.2f, k), 0.01f, Mathf.Lerp(0.3f, 2.2f, k));
        if (fallen < DropHeight)
        {
            rock.transform.position = _target[i] + Vector3.up * (DropHeight - fallen) + _from[i] * (1f - k);
            rock.transform.Rotate(90f * Time.deltaTime, 40f * Time.deltaTime, 0f, Space.Self);
            return;
        }
        // Landed
        rock.transform.position = _target[i] + Vector3.up * 0.2f;
        _landedAt[i] = Time.time;
        _shadows[i].SetActive(false);
        if (Dust != null)
        {
            Dust.transform.position = _target[i];
            Dust.Emit(24);
        }
        float d = player != null ? Vector3.Distance(player.transform.position, _target[i]) : 99f;
        if (Thuds.Length > 0) _audio.PlayOneShot(Thuds[Random.Range(0, Thuds.Length)], Mathf.Clamp01(1.2f - d / 30f));
        // (2026-12-02, Axel: "que tiemble la pantalla cuando caiga una") every landing shakes the view, but not once the
        // player is in the cave ("una vez que entren en la cueva sigue temblando"); no stone hurts
        bool inCave = player != null && Covered.width > 0f && player.transform.position.z >= Covered.yMin;
        Camera cam = Camera.main;
        if (!inCave && cam != null && cam.TryGetComponent(out CameraFollow follow)) follow.AddShake(Mathf.Lerp(0.55f, 0.2f, Mathf.Clamp01(d / 20f)));
    }
}
