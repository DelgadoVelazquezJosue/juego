using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The options (decision P45), shared by the main menu and the pause: volume, mouse sensitivity and full screen, read
/// from and written to GameSettings as they change. Each control shows its value beside it (P48): the volume in
/// percent, the sensitivity as a multiplier and full screen as Activada / Desactivada. Open() shows it and selects the
/// first control; "Volver" (or Escape, which the owning menu handles) closes it and raises Closed.
/// </summary>
public class OptionsPanel : MonoBehaviour
{
    [SerializeField] private Slider volume;
    [SerializeField] private Slider sensitivity;
    [SerializeField] private Toggle fullscreen;
    [SerializeField] private Button back;
    [SerializeField] private Text volumeValue;
    [SerializeField] private Text sensitivityValue;
    [SerializeField] private Text fullscreenValue;

    public event System.Action Closed;

    public bool IsOpen => gameObject.activeSelf;
    public Slider Volume => volume;

    private void Awake()
    {
        volume.minValue = 0f;
        volume.maxValue = 1f;
        sensitivity.minValue = GameSettings.MinSensitivity;
        sensitivity.maxValue = GameSettings.MaxSensitivity;
        volume.onValueChanged.AddListener(GameSettings.SetVolume);
        sensitivity.onValueChanged.AddListener(GameSettings.SetMouseSensitivity);
        fullscreen.onValueChanged.AddListener(GameSettings.SetFullscreen);
        volume.onValueChanged.AddListener(_ => ShowValues());
        sensitivity.onValueChanged.AddListener(_ => ShowValues());
        fullscreen.onValueChanged.AddListener(_ => ShowValues());
        back.onClick.AddListener(Close);
    }

    public void Open()
    {
        gameObject.SetActive(true);
        volume.SetValueWithoutNotify(GameSettings.Volume);
        sensitivity.SetValueWithoutNotify(GameSettings.MouseSensitivity);
        fullscreen.SetIsOnWithoutNotify(GameSettings.Fullscreen);
        ShowValues();
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(volume.gameObject);
    }

    private void ShowValues()
    {
        if (volumeValue != null) volumeValue.text = $"{Mathf.RoundToInt(volume.value * 100f)} %";
        if (sensitivityValue != null) sensitivityValue.text = "x" + sensitivity.value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        if (fullscreenValue != null) fullscreenValue.text = fullscreen.isOn ? "Activada" : "Desactivada";
    }

    public void Close()
    {
        if (!IsOpen) return;
        gameObject.SetActive(false);
        Closed?.Invoke();
    }
}
