using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The pause menu (GDD §17, decision P45): Escape opens and closes it over the game (GamePause stops the world);
/// Continuar resumes, Reiniciar nivel reloads the scene (in the journey it reads Reiniciar desde checkpoint, GDD §17,
/// and goes back to the last checkpoint, P52), Opciones opens the shared options (Escape goes back) and Menú principal
/// returns to the main menu (SceneFlow resets the pause first). If something else resumes the game (GamePause.Changed), the menu
/// hides. One per gameplay scene (the PauseMenu prefab, with its EventSystem); MenuSetup places it.
/// </summary>
public class PauseMenu : MonoBehaviour
{
    [SerializeField] private GameObject panel;
    [SerializeField] private Button resume;
    [SerializeField] private Button restart;
    [SerializeField] private Button options;
    [SerializeField] private Button mainMenu;
    [SerializeField] private GameObject entries;
    [SerializeField] private OptionsPanel optionsPanel;

    public bool IsOpen => panel.activeSelf;
    public OptionsPanel Options => optionsPanel;

    private void Awake()
    {
        resume.onClick.AddListener(Resume);
        restart.onClick.AddListener(SceneFlow.RestartLevel);
        options.onClick.AddListener(OpenOptions);
        mainMenu.onClick.AddListener(SceneFlow.ToMainMenu);
        optionsPanel.Closed += CloseOptions;
        panel.SetActive(false);
        optionsPanel.gameObject.SetActive(false);
    }

    private void OnEnable() => GamePause.Changed += OnPauseChanged;
    private void OnDisable() => GamePause.Changed -= OnPauseChanged;

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        Gamepad pad = Gamepad.current;
        // Escape, or the gamepad's Start (GDD §14, 2026-11-19); paused, its B goes back as Escape does
        bool toggle = (kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.startButton.wasPressedThisFrame) ||
                      (pad != null && GamePause.IsPaused && pad.buttonEast.wasPressedThisFrame);
        // In the credits Escape goes to the menu (P52); dead, the death screen is the only way on (P53)
        if (!toggle || EndCredits.Showing || DeathScreen.Blocking) return;
        if (optionsPanel.IsOpen) optionsPanel.Close();
        else if (GamePause.IsPaused) Resume();
        else Open();
    }

    public void Open()
    {
        GamePause.Pause();
        Text label = restart.GetComponentInChildren<Text>(true);
        if (label != null) label.text = StoryDirector.Instance != null ? "Reiniciar desde checkpoint" : "Reiniciar nivel";
        panel.SetActive(true);
        entries.SetActive(true);
        optionsPanel.gameObject.SetActive(false);
        Select(resume);
    }

    public void Resume()
    {
        optionsPanel.gameObject.SetActive(false);
        panel.SetActive(false);
        GamePause.Resume();
    }

    private void OnPauseChanged(bool paused)
    {
        if (!paused && panel.activeSelf) panel.SetActive(false);
    }

    private void OpenOptions()
    {
        entries.SetActive(false);
        optionsPanel.Open();
    }

    private void CloseOptions()
    {
        entries.SetActive(true);
        Select(options);
    }

    private static void Select(Selectable s)
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(s.gameObject);
    }
}
