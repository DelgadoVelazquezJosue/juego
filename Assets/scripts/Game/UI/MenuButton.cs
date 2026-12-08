using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// A menu entry's control states (decision P45): the selected one shows its golden mark (the Button's color tint,
/// with no fade, turns its text golden). The pointer over an entry selects it, so pointing and keyboard navigation
/// share one state: there is no separate hover look and no animation.
/// </summary>
public class MenuButton : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler
{
    [SerializeField] private GameObject mark;

    private void OnEnable()
    {
        if (mark != null) mark.SetActive(EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject);
    }

    /// <summary>The golden mark (a button built at runtime, the death screen's REINTENTAR, P53).</summary>
    public void SetMark(GameObject golden) => mark = golden;

    public void OnSelect(BaseEventData eventData) { if (mark != null) mark.SetActive(true); }
    public void OnDeselect(BaseEventData eventData) { if (mark != null) mark.SetActive(false); }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(gameObject);
    }
}
