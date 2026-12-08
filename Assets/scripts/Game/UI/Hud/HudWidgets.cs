using UnityEngine;
using UnityEngine.UI;

/// <summary>Small factory for the HUD's uGUI pieces (no layout logic, no game state).</summary>
internal static class HudWidgets
{
    public static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var r = (RectTransform)go.transform;
        r.anchorMin = r.anchorMax = anchor;
        r.pivot = pivot;
        r.anchoredPosition = position;
        r.sizeDelta = size;
        return r;
    }

    /// <summary>A child that fills its parent, inset by <paramref name="inset"/> pixels on every side.</summary>
    public static RectTransform Fill(string name, Transform parent, float inset = 0f)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var r = (RectTransform)go.transform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(inset, inset);
        r.offsetMax = new Vector2(-inset, -inset);
        return r;
    }

    public static Image Panel(RectTransform rect, Color color)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    /// <summary>A horizontal bar filled from the left (fillAmount 0–1), drawn with Unity's white sprite.</summary>
    public static Image Bar(RectTransform rect, Color color)
    {
        Image image = Panel(rect, color);
        image.sprite = WhiteSprite;
        image.type = Image.Type.Filled;
        image.fillMethod = Image.FillMethod.Horizontal;
        image.fillOrigin = (int)Image.OriginHorizontal.Left;
        image.fillAmount = 1f;
        return image;
    }

    public static Text Label(RectTransform rect, Font font, int size, TextAnchor anchor, Color color)
    {
        var text = rect.gameObject.AddComponent<Text>();
        text.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = size;
        text.alignment = anchor;
        text.color = color;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        var shadow = rect.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
        shadow.effectDistance = new Vector2(2f, -2f);
        return text;
    }

    private static Sprite _white;

    /// <summary>A 1×1 white sprite (a filled Image needs a sprite to clip).</summary>
    private static Sprite WhiteSprite
    {
        get
        {
            if (_white == null)
                _white = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
            return _white;
        }
    }
}
