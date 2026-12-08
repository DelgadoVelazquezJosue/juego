using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// What the player can pick up now (GDD §5.10, §14; decision P42): every frame it looks for the nearest
/// WeaponPickup within <see cref="Range"/> of the body, at most <see cref="MaxRise"/> above or below the
/// feet and in sight (nothing on the Ground or Obstacle layers between the chest and the weapon: never
/// through a wall), while the body stands or moves on the ground. That one is <see cref="Focus"/>; the
/// prompt "E — Recoger arma" with its name shows on screen while there is one, and E starts
/// PlayerPickUpState toward it. The prompt is a Screen Space Overlay canvas built at runtime.
/// </summary>
[RequireComponent(typeof(PlayerMovement))]
public class PlayerInteraction : MonoBehaviour
{
    /// <summary>Horizontal distance (m) from the body's axis to a weapon it can pick up.</summary>
    public const float Range = 1.8f;

    /// <summary>Highest rise or drop (m) between the feet and a weapon it can pick up.</summary>
    public const float MaxRise = 0.9f;

    /// <summary>Height (m above the feet) the line of sight starts from.</summary>
    private const float ChestHeight = 1.2f;

    /// <summary>The prompt's text (GDD §14: E interacts).</summary>
    public const string PromptText = "E — Recoger arma";

    private PlayerMovement _movement;
    private GameObject _prompt;
    private Text _promptLabel;
    private WeaponData _promptWeapon; // the weapon the label names (rebuilt only when it changes: no allocations)
    private PlayerDevice _promptDevice; // the device whose button the label names (gamepad B 2026-11-19, touch TOMAR 2026-12-01)
    private int _blockingMask;

    /// <summary>The weapon E would pick up now, or null.</summary>
    public WeaponPickup Focus { get; private set; }

    /// <summary>The prompt is on screen (tests).</summary>
    public bool PromptVisible => _prompt != null && _prompt.activeSelf;

    /// <summary>What the prompt says (tests).</summary>
    public string PromptLabel => _promptLabel != null ? _promptLabel.text : string.Empty;

    private void Awake()
    {
        _movement = GetComponent<PlayerMovement>();
        _blockingMask = LayerMask.GetMask("Ground", "Obstacle");
    }

    private void OnDisable()
    {
        // The prompt is a root canvas: it would stay on screen while the player is inactive
        Focus = null;
        if (_prompt != null) _prompt.SetActive(false);
    }

    private void OnDestroy()
    {
        if (_prompt != null) Destroy(_prompt);
    }

    private void Update()
    {
        Focus = CanInteract() ? FindNearest() : null;
        ShowPrompt(Focus);
    }

    /// <summary>Picking up is possible standing or moving on the ground (not attacking, airborne or in parkour).</summary>
    private bool CanInteract()
    {
        PlayerState s = _movement.StateMachine?.CurrentState;
        return (s == _movement.IdleState || s == _movement.RunState) && _movement.IsGrounded;
    }

    /// <summary>The feet on the floor (the body's transform is its centre, ~1 m higher).</summary>
    private Vector3 Feet
    {
        get
        {
            Vector3 p = transform.position;
            p.y = _movement.FeetY;
            return p;
        }
    }

    private WeaponPickup FindNearest()
    {
        Vector3 feet = Feet;
        WeaponPickup best = null;
        float bestDistance = float.MaxValue;
        var all = WeaponPickup.All;
        for (int i = 0; i < all.Count; i++)
        {
            WeaponPickup p = all[i];
            if (p == null || !p.Available) continue;
            Vector3 c = p.Center;
            if (Mathf.Abs(c.y - feet.y) > MaxRise) continue;
            float distance = new Vector2(c.x - feet.x, c.z - feet.z).magnitude;
            if (distance > Range || distance >= bestDistance || !InSight(c)) continue;
            best = p;
            bestDistance = distance;
        }
        return best;
    }

    /// <summary>Nothing solid between the chest and <paramref name="point"/>.</summary>
    public bool InSight(Vector3 point)
    {
        Vector3 chest = Feet + Vector3.up * ChestHeight;
        Vector3 d = point - chest;
        float length = d.magnitude;
        return length < 0.05f || !Physics.Raycast(chest, d / length, length - 0.05f, _blockingMask, QueryTriggerInteraction.Ignore);
    }

    // ─── Prompt ──────────────────────────────────────────────────────────────────

    private void ShowPrompt(WeaponPickup pickup)
    {
        if (pickup == null)
        {
            if (_prompt != null && _prompt.activeSelf) _prompt.SetActive(false);
            return;
        }
        if (_prompt == null) BuildPrompt();
        if (_promptWeapon != pickup.Weapon || _promptDevice != InputDevices.Current)
        {
            _promptWeapon = pickup.Weapon;
            _promptDevice = InputDevices.Current;
            _promptLabel.text = $"{InputDevices.ForDevice(PromptText)}\n<size=22>{_promptWeapon.WeaponName}</size>";
        }
        if (!_prompt.activeSelf) _prompt.SetActive(true);
    }

    private void BuildPrompt()
    {
        _prompt = new GameObject("Aviso_Recoger");
        var canvas = _prompt.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var scaler = _prompt.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var panel = new GameObject("Fondo", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(_prompt.transform, false);
        var rect = (RectTransform)panel.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.22f);
        rect.sizeDelta = new Vector2(420f, 96f);
        panel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);

        var text = new GameObject("Texto", typeof(RectTransform), typeof(Text));
        text.transform.SetParent(panel.transform, false);
        var textRect = (RectTransform)text.transform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = textRect.offsetMax = Vector2.zero;
        _promptLabel = text.GetComponent<Text>();
        _promptLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _promptLabel.fontSize = 30;
        _promptLabel.alignment = TextAnchor.MiddleCenter;
        _promptLabel.color = new Color(0.96f, 0.93f, 0.85f);
        _promptLabel.supportRichText = true;
        _promptLabel.raycastTarget = false;
        panel.GetComponent<Image>().raycastTarget = false;
        _prompt.SetActive(false);
    }
}
