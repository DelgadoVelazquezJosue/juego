using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Makes a full-screen RawImage cover its box whatever the screen's shape (decision P48): instead of resizing the
/// rect (an AspectRatioFitter rewrites it in the Editor and leaves overrides on the scenes' prefab instances), it
/// crops the picture through uvRect, centred, when the box is wider or narrower than the picture. Runs only in play.
/// </summary>
[RequireComponent(typeof(RawImage))]
public class CoverImage : MonoBehaviour
{
    private RawImage _image;

    private void OnEnable() => Fit();

    private void OnRectTransformDimensionsChange()
    {
        if (isActiveAndEnabled) Fit();
    }

    private void Fit()
    {
        if (_image == null) _image = GetComponent<RawImage>();
        Texture tex = _image.texture;
        Rect box = ((RectTransform)transform).rect;
        if (tex == null || box.width <= 0f || box.height <= 0f) return;
        float picture = (float)tex.width / tex.height, shape = box.width / box.height;
        _image.uvRect = shape >= picture
            ? new Rect(0f, (1f - picture / shape) * 0.5f, 1f, picture / shape)
            : new Rect((1f - shape / picture) * 0.5f, 0f, shape / picture, 1f);
    }
}
