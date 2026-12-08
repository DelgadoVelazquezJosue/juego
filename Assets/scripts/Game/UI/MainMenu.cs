using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The main menu (GDD §17, decisions P45 and P52), after the splash (SplashScreen): the protagonist sitting on the
/// lake's shore, the logo, and Nueva partida, Continuar, Opciones and Salir. Nueva partida loads the journey in the
/// background (SceneFlow.StartGame) while the screen fades to Ink Black, then lets it in; Continuar does the same with
/// the saved game (on only when there is one, SaveGame); Capítulos (P58, on once the campaign was finished,
/// CampaignProgress) lists the levels and replays a completed one from its start; Opciones opens the shared options and Salir quits. Keyboard (arrows, Enter, Escape to leave the
/// options) and mouse both work, through the scene's EventSystem. MenuSetup builds it.
/// </summary>
public class MainMenu : MonoBehaviour
{
    [SerializeField] private Button start;
    [SerializeField] private Button continueGame;
    [SerializeField] private Button chapters;
    [SerializeField] private Button options;
    [SerializeField] private Button quit;
    [SerializeField] private GameObject entries;
    [SerializeField] private OptionsPanel optionsPanel;
    [SerializeField] private ChapterSelectPanel chapterPanel;
    [SerializeField] private Image fade;
    [Tooltip("Seconds of the fade to Ink Black while the level loads (real time).")]
    [SerializeField] private float fadeTime = 0.35f;

    private bool _leaving;

    /// <summary>Salir was chosen (in the Editor the application does not close).</summary>
    public static event System.Action QuitRequested;

    /// <summary>Nueva partida or Continuar was chosen: the screen is fading out while the level loads.</summary>
    public bool Leaving => _leaving;

    private void Awake()
    {
        start.onClick.AddListener(StartGame);
        continueGame.onClick.AddListener(ContinueGame);
        options.onClick.AddListener(OpenOptions);
        chapters.onClick.AddListener(OpenChapters);
        chapterPanel.Closed += CloseChapters;
        chapterPanel.Chosen += PlayChapter;
        quit.onClick.AddListener(Quit);
        optionsPanel.Closed += CloseOptions;
    }

    private void Start()
    {
        GamePause.ResetForSceneLoad();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        optionsPanel.gameObject.SetActive(false);
        chapterPanel.gameObject.SetActive(false);
        continueGame.interactable = SaveGame.Exists;
        chapters.interactable = CampaignProgress.CampaignDone;
        Chain();
        if (fade != null)
        {
            fade.color = MenuPalette.WithAlpha(MenuPalette.Ink, 0f);
            fade.raycastTarget = false;
        }
        Select(start);
    }

    private void Update()
    {
        if (_leaving) return;
        Keyboard kb = Keyboard.current;
        Gamepad pad = Gamepad.current;
        bool back = (kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame); // B (2026-11-19)
        if (back && optionsPanel.IsOpen) optionsPanel.Close();
        else if (back && chapterPanel.IsOpen) chapterPanel.Close();
        // A click on the picture leaves nothing selected, and Enter would do nothing
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null)
            Select(optionsPanel.IsOpen ? optionsPanel.Volume : chapterPanel.IsOpen ? chapterPanel.Back : (Selectable)start);
    }

    private void StartGame() => Leave(false);

    private void ContinueGame() => Leave(true);

    private void Leave(bool continueSaved)
    {
        if (_leaving) return;
        _leaving = true;
        StartCoroutine(FadeIntoLevel(SceneFlow.StartGame(continueSaved)));
    }

    private void PlayChapter(int chapter)
    {
        if (_leaving) return;
        _leaving = true;
        StartCoroutine(FadeIntoLevel(SceneFlow.StartChapter(chapter)));
    }

    private void OpenChapters()
    {
        entries.SetActive(false);
        chapterPanel.Open();
    }

    private void CloseChapters()
    {
        entries.SetActive(true);
        Select(chapters);
    }

    private IEnumerator FadeIntoLevel(AsyncOperation load)
    {
        if (fade != null) fade.raycastTarget = true; // no more clicks while it fades
        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            if (fade != null) fade.color = MenuPalette.WithAlpha(MenuPalette.Ink, t / fadeTime);
            yield return null;
        }
        if (fade != null) fade.color = MenuPalette.Ink;
        load.allowSceneActivation = true;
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

    private void Quit()
    {
        QuitRequested?.Invoke();
#if UNITY_EDITOR
        Debug.Log("[MainMenu] Salir: en el Editor la aplicación no se cierra.");
#else
        Application.Quit();
#endif
    }

    /// <summary>
    /// The arrows go through the entries that can be chosen: with no saved game, Continuar is skipped, and so is Capítulos
    /// before the campaign was finished (an explicit
    /// navigation would land on it although it is off).
    /// </summary>
    private void Chain()
    {
        var items = new System.Collections.Generic.List<Selectable>();
        foreach (Selectable s in new Selectable[] { start, continueGame, chapters, options, quit })
            if (s != null && s.interactable) items.Add(s);
        for (int i = 0; i < items.Count; i++)
        {
            Navigation nav = items[i].navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = i > 0 ? items[i - 1] : null;
            nav.selectOnDown = i < items.Count - 1 ? items[i + 1] : null;
            items[i].navigation = nav;
        }
    }

    private static void Select(Selectable s)
    {
        if (s != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(s.gameObject);
    }
}
