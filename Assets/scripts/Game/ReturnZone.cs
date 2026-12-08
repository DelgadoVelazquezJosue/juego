using UnityEngine;

/// <summary>
/// (2026-12-01, Josue: "esos cubos están fuera de los muros; que sean invisibles y que te manden al último checkpoint")
/// level 2 only: an invisible trigger volume outside the village's walls; the player who enters it goes back, unhurt, to
/// its last checkpoint (through the scene's <see cref="VillageBounds"/>, which falls back to the level's start).
/// </summary>
[RequireComponent(typeof(Collider))]
public class ReturnZone : MonoBehaviour
{
    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other) => SendBack(other);

    private void OnTriggerStay(Collider other) => SendBack(other);

    private static void SendBack(Collider other)
    {
        PlayerMovement movement = other.GetComponentInParent<PlayerMovement>();
        if (movement == null) return;
        VillageBounds bounds = FindFirstObjectByType<VillageBounds>();
        if (bounds != null) bounds.SendBack(movement);
        else VillageBounds.SendBack(movement, movement.RespawnPoint, movement.RespawnRotation);
    }
}
