using UnityEngine;

/// <summary>
/// The settlement's water wheel turning with the current (2026-11-20, Axel: a water mechanism beside the bridge's beam).
/// It spins its transform about its local z (the axle, across the river) at a steady speed; the river runs east, so its
/// lower paddles go downstream. Scenery: no physics. AsentamientoLevelBuilder adds it.
/// </summary>
public class WaterWheel : MonoBehaviour
{
    [Tooltip("Turning speed (degrees per second).")]
    [SerializeField] private float degreesPerSecond = -22f;

    private void Update()
    {
        transform.Rotate(0f, 0f, degreesPerSecond * Time.deltaTime, Space.Self);
    }
}
