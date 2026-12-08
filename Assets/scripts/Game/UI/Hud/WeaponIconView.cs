using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The weapon in the player's hands, under the health dragon (2026-11-30, Axel: "elimina la sección de todas las armas y
/// solo deja el icono en blanco de la arma que tienes"): its white icon alone (HudArt, or the WeaponData's own Icon), the
/// fist when he fights bare-handed. It only draws: <see cref="PlayerHud"/> binds it to a WeaponHolder.
/// </summary>
public sealed class WeaponIconView
{
    // (2026-12-01) lying flat: as wide as the icon's drawing (256 x 80)
    private static readonly Vector2 Size = new Vector2(200f, 80f); // the painted katana is 2:1, the drawn icons 3.2:1

    private readonly Image _icon;
    private WeaponHolder _holder;

    public WeaponIconView(Transform parent, Vector2 position)
    {
        RectTransform rect = HudWidgets.Rect("Arma", parent, new Vector2(0f, 1f), new Vector2(0f, 1f), position, Size);
        _icon = HudWidgets.Panel(rect, Color.white);
        _icon.preserveAspect = true;
        var shadow = rect.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.7f);
        shadow.effectDistance = new Vector2(2f, -2f);
        Show(null);
    }

    /// <summary>The weapon whose icon is shown (tests): null bare hands.</summary>
    public WeaponData Current { get; private set; }

    /// <summary>The sprite on screen (tests).</summary>
    public Sprite Shown => _icon.sprite;

    public void Bind(WeaponHolder holder)
    {
        if (_holder != null) _holder.OnWeaponChanged -= Show;
        _holder = holder;
        if (_holder != null) _holder.OnWeaponChanged += Show;
        Show(_holder != null ? _holder.CurrentWeapon : null);
    }

    private void Show(WeaponData weapon)
    {
        Current = weapon;
        _icon.sprite = HudArt.IconFor(weapon);
    }
}
