using System;
using UnityEngine;

/// <summary>
/// Keeps the orbit camera under low ceilings (roofs, eaves, beams, doorways) without a jump (2026-11-29).
/// Upward sphere probes along the boom's horizontal path (from the pivot back to the camera's farthest reach) measure
/// the free height over each point, and the orbit's pitch is capped so the boom stays under every ceiling it passes
/// below. Ceilings that end before the camera (an eave with the camera outside) only cap pitches whose boom still runs
/// under them, so the view is not flattened for nothing (2026-11-30). The cap is smoothed, fast going down (it must get
/// under the ceiling before the camera clips) and slow coming back (a row of beams does not pump the camera). Only the
/// pitch used to place the camera changes: the player's own pitch is kept and returns once the ceiling is gone. Yaw is
/// never touched, so the movement axes read from the camera stay the same.
/// Zero GC allocations per call.
/// </summary>
[Serializable]
public sealed class CameraCeilingClearance
{
    /// <summary>Cap meaning "no ceiling": above any reachable pitch.</summary>
    private const float NoCap = 90f;

    [Tooltip("Lower the camera under ceilings.")]
    [SerializeField] private bool enabled = true;

    [Tooltip("How far below the pivot (m) each upward probe starts, so a pivot already touching a low beam still finds it.")]
    [SerializeField] private float probeStartBelow = 0.4f;

    [Tooltip("Upward probes along the boom's horizontal path, the pivot included (2 or more).")]
    [SerializeField, Min(2)] private int probeCount = 5;

    [Tooltip("Lowest pitch (degrees) a ceiling can flatten the orbit to: 0 keeps the camera level with the shoulder.")]
    [SerializeField] private float minPitch = 0f;

    [Tooltip("Seconds to settle when a ceiling lowers the camera.")]
    [SerializeField] private float lowerSmoothTime = 0.15f;

    [Tooltip("Seconds to settle when the ceiling ends and the camera rises again.")]
    [SerializeField] private float raiseSmoothTime = 0.6f;

    private float _cap = NoCap;
    private float _capVelocity;

    /// <summary>A ceiling currently lowers the orbit.</summary>
    public bool Lowering { get; private set; }

    /// <summary>Forgets the smoothing: no ceiling until the next probe.</summary>
    public void Reset()
    {
        _cap = NoCap;
        _capVelocity = 0f;
        Lowering = false;
    }

    /// <summary>Like <see cref="Apply"/>, but the cap takes the ceiling's value at once (snap behind the player, end of a story shot).</summary>
    public float Settle(float requestedPitch, Vector3 pivot, float yaw, float reach, in CameraProbe probe)
    {
        Reset();
        if (!enabled || reach <= 0.01f) return requestedPitch;
        _cap = CapFromClearance(pivot, yaw, reach, probe);
        return Capped(requestedPitch);
    }

    /// <summary>
    /// The pitch to place the camera with: <paramref name="requestedPitch"/> (the player's) capped by the ceilings over
    /// the boom's path, for a camera <paramref name="reach"/> metres behind <paramref name="pivot"/> at <paramref name="yaw"/>.
    /// </summary>
    public float Apply(float requestedPitch, Vector3 pivot, float yaw, float reach, in CameraProbe probe, float deltaTime)
    {
        if (!enabled || reach <= 0.01f)
        {
            Reset();
            return requestedPitch;
        }

        float target = CapFromClearance(pivot, yaw, reach, probe);
        // A cap above the requested pitch does nothing; keeping it there would delay the drop when a ceiling appears
        _cap = Mathf.Min(_cap, Mathf.Max(requestedPitch, target));
        float smoothTime = target < _cap ? lowerSmoothTime : raiseSmoothTime;
        _cap = Mathf.SmoothDamp(_cap, target, ref _capVelocity, smoothTime, Mathf.Infinity, deltaTime);

        return Capped(requestedPitch);
    }

    private float Capped(float requestedPitch)
    {
        float pitch = Mathf.Min(requestedPitch, _cap);
        Lowering = pitch < requestedPitch - 0.1f;
        return pitch;
    }

    /// <summary>The highest pitch whose boom stays under every ceiling along its path (NoCap when nothing is there).</summary>
    private float CapFromClearance(Vector3 pivot, float yaw, float reach, in CameraProbe probe)
    {
        Vector3 backFlat = Quaternion.Euler(0f, yaw, 0f) * Vector3.back;
        float range = probeStartBelow + reach + probe.Buffer;
        float cap = NoCap;

        for (int i = 0; i < probeCount; i++)
        {
            float along = reach * i / (probeCount - 1);
            Vector3 origin = pivot + backFlat * along + Vector3.down * probeStartBelow;
            if (!Physics.SphereCast(origin, probe.Radius, Vector3.up, out RaycastHit hit, range, probe.Mask, QueryTriggerInteraction.Ignore))
                continue;

            float clearance = hit.distance - probeStartBelow - probe.Buffer;
            cap = Mathf.Min(cap, CapForCeilingPoint(along, clearance, reach));
        }

        return cap >= NoCap ? NoCap : Mathf.Max(cap, minPitch);
    }

    /// <summary>
    /// The cap one ceiling point sets: <paramref name="clearance"/> metres free over a point <paramref name="along"/>
    /// metres behind the pivot. The boom passes over the point only while reach·cos(pitch) ≥ along, and there it is
    /// along·tan(pitch) high, so pitches between atan(clearance / along) and acos(along / reach) hit the ceiling. The cap
    /// is the bottom of that range, or NoCap when the range is empty (the camera always stops short of the point or
    /// stays under it).
    /// </summary>
    private static float CapForCeilingPoint(float along, float clearance, float reach)
    {
        if (clearance <= 0f) return 0f;
        if (along <= 0.001f) return NoCap;

        float underCeiling = Mathf.Atan2(clearance, along) * Mathf.Rad2Deg;
        float passesOver = Mathf.Acos(Mathf.Clamp01(along / reach)) * Mathf.Rad2Deg;
        return underCeiling < passesOver ? underCeiling : NoCap;
    }
}

/// <summary>The sphere and layers the camera uses to keep out of geometry.</summary>
public readonly struct CameraProbe
{
    public readonly float Radius;
    public readonly float Buffer;
    public readonly LayerMask Mask;

    public CameraProbe(float radius, float buffer, LayerMask mask)
    {
        Radius = radius;
        Buffer = buffer;
        Mask = mask;
    }
}
