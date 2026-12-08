using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The main menu's Capítulos (P58, 2026-11-27), open once the campaign was finished (CampaignProgress): one row per level
/// of the GDD with its title and its state, Completado (it can be replayed from its start) or Bloqueado (not reached:
/// it cannot be chosen), and Volver. Built like the options (MenuSetup), in the same place and style. Choosing a level
/// raises <see cref="Chosen"/> with its index; Volver (or Escape, which the main menu handles) closes it.
/// </summary>
public class ChapterSelectPanel : MonoBehaviour
{
    [SerializeField] private Button[] chapters = new Button[0];
    [SerializeField] private Text[] states = new Text[0];
    [Tooltip("The ChapterData asset name of each row (CampaignProgress names the levels by them).")]
    [SerializeField] private string[] chapterNames = new string[0];
    [SerializeField] private Button back;

    public const string CompletedText = "Completado", LockedText = "Bloqueado";

    public event System.Action<int> Chosen;
    public event System.Action Closed;

    public bool IsOpen => gameObject.activeSelf;
    public Button Back => back;

    private void Awake()
    {
        for (int i = 0; i < chapters.Length; i++)
        {
            int index = i;
            chapters[i].onClick.AddListener(() => Chosen?.Invoke(index));
        }
        back.onClick.AddListener(Close);
    }

    public void Open()
    {
        gameObject.SetActive(true);
        CampaignProgress.Data progress = CampaignProgress.Load();
        Selectable first = null;
        var items = new System.Collections.Generic.List<Selectable>();
        for (int i = 0; i < chapters.Length; i++)
        {
            bool done = i < chapterNames.Length && progress.Completed.Contains(chapterNames[i]);
            chapters[i].interactable = done;
            if (i < states.Length && states[i] != null) states[i].text = done ? CompletedText : LockedText;
            if (done) { items.Add(chapters[i]); if (first == null) first = chapters[i]; }
        }
        items.Add(back);
        // The arrows go through what can be chosen (a locked level is skipped)
        for (int i = 0; i < items.Count; i++)
        {
            Navigation nav = items[i].navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = i > 0 ? items[i - 1] : null;
            nav.selectOnDown = i < items.Count - 1 ? items[i + 1] : null;
            items[i].navigation = nav;
        }
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject((first != null ? first : back).gameObject);
    }

    public void Close()
    {
        if (!IsOpen) return;
        gameObject.SetActive(false);
        Closed?.Invoke();
    }
}
