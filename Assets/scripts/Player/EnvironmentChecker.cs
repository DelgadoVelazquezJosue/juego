using UnityEngine;

/// <summary>
/// Handles environment detection (low obstacles and ledges) using Raycasts.
/// The vault check follows the approach of Dynamic Parkour System's VaultObstacle (MIT, Èric Canela):
/// knee-height ray → obstacle top → landing point behind it — but measures the obstacle's real
/// height and depth with rays instead of relying on its transform scale, and uses layers, not tags.
/// Every result is measured on the geometry (face normal, edge, top surface, free space) so the
/// parkour states can place the body and the IK goals on real contact points.
/// Complies with SRP by isolating collision detection from movement logic.
/// Uses an OverlapSphere pre-filter to skip Raycasts when no geometry is nearby,
/// reducing per-frame physics work in open areas.
/// </summary>
public class EnvironmentChecker : MonoBehaviour
{
    [Header("Layer Masks")]
    [SerializeField] private LayerMask obstacleLayer;

    [Header("Body Points")]
    [SerializeField] private Transform centerPoint;
    [SerializeField] private Transform headPoint;

    [Header("Landing")]
    [Tooltip("Layers that count as ground for the landing point.")]
    [SerializeField] private LayerMask landingLayer;

    // Detection limits come from the Parkour Obstacle Standard (ParkourStandard), not from
    // per-instance fields, so the obstacles, their validation and the detection never disagree.

    // Reusable buffer for OverlapSphere — avoids GC allocations every check
    private readonly Collider[] _proximityBuffer = new Collider[4];

    private void Awake()
    {
        if (landingLayer.value == 0)
            landingLayer = LayerMask.GetMask("Ground", "Obstacle");
    }

    /// <summary>Returns true when at least one obstacle collider sits within the proximity sphere.</summary>
    private bool HasNearbyGeometry(float radius = ParkourStandard.ProximityRadius)
    {
        Vector3 origin = centerPoint != null ? centerPoint.position : transform.position;
        int count = Physics.OverlapSphereNonAlloc(origin, radius, _proximityBuffer, obstacleLayer, QueryTriggerInteraction.Ignore);
        return count > 0;
    }

    /// <summary>True when a standing body fits with its feet at <paramref name="feet"/>.</summary>
    private bool HasStandingRoom(Vector3 feet)
    {
        Vector3 bottom = feet + Vector3.up * (ParkourStandard.StandCheckRadius + 0.08f);
        Vector3 top    = feet + Vector3.up * (ParkourStandard.StandCheckHeight - ParkourStandard.StandCheckRadius);
        return !Physics.CheckCapsule(bottom, top, ParkourStandard.StandCheckRadius, landingLayer, QueryTriggerInteraction.Ignore);
    }

    /// <summary>Measurement tolerance (m) of the obstacle heights against the standard's limits.</summary>
    private const float HeightTolerance = 0.01f;

    /// <summary>
    /// Looks for a vaultable obstacle in <paramref name="direction"/> (GDD §5.4): a front face within
    /// reach at knee height, a top between ParkourStandard.VaultMinHeight and VaultMaxHeight above the
    /// feet and a depth up to VaultMaxDepth. The vault direction is perpendicular to the face (the body
    /// lines up with the obstacle). Which clip crosses it, where the hands go and where the feet land
    /// depend on the clip and are decided by VaultPlanner (with TryFindLanding). Allocation-free.
    /// </summary>

    public bool TryFindVault(Vector3 direction, float feetY, out VaultInfo info) =>
        TryFindVault(direction, feetY, ParkourStandard.VaultReach, out info);

    /// <summary>Same as TryFindVault, looking <paramref name="reach"/> m ahead (a fast run spots the obstacle earlier).</summary>
    public bool TryFindVault(Vector3 direction, float feetY, float reach, out VaultInfo info)
    {
        info = default;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f || !HasNearbyGeometry(Mathf.Max(ParkourStandard.ProximityRadius, reach + 0.3f))) return false;
        direction.Normalize();

        Vector3 feet = new Vector3(transform.position.x, feetY, transform.position.z);

        // 1. Front face at knee height, roughly facing the player
        Vector3 knee = feet + Vector3.up * ParkourStandard.VaultKneeRay;
        if (!Physics.Raycast(knee, direction, out RaycastHit front, reach, obstacleLayer, QueryTriggerInteraction.Ignore) ||
            !ParkourObstacle.Allows(front.collider, ParkourActions.Vault))
            return false;
        Vector3 faceNormal = new Vector3(front.normal.x, 0f, front.normal.z);
        if (faceNormal.sqrMagnitude < 0.25f || Vector3.Dot(-faceNormal.normalized, direction) < 0.6f) return false;
        Vector3 dir = -faceNormal.normalized; // vault perpendicular to the face

        // 2. Top: cast down just past the front face, from above the highest vaultable height
        Vector3 topOrigin = front.point + dir * 0.05f;
        topOrigin.y = feetY + ParkourStandard.VaultMaxHeight + 0.3f;
        if (!Physics.Raycast(topOrigin, Vector3.down, out RaycastHit top, ParkourStandard.VaultMaxHeight + 0.3f, obstacleLayer, QueryTriggerInteraction.Ignore))
            return false;
        float height = top.point.y - feetY;
        // (with a tolerance: the standard high vault is exactly VaultMaxHeight, and the feet of a
        // CharacterController resting on the ground read a fraction of a millimetre below it)
        if (top.distance < 0.01f || top.normal.y < 0.7f || !ParkourObstacle.Allows(top.collider, ParkourActions.Vault) ||
            height < ParkourStandard.VaultMinHeight - HeightTolerance || height > ParkourStandard.VaultMaxHeight + HeightTolerance) return false;

        // 3. Depth: cast back toward the player from beyond the deepest vaultable obstacle.
        //    If the origin is still inside the obstacle the ray hits nothing → too deep.
        Vector3 backOrigin = front.point + dir * (ParkourStandard.VaultMaxDepth + 0.05f);
        backOrigin.y = top.point.y - 0.1f;
        if (!Physics.Raycast(backOrigin, -dir, out RaycastHit back, ParkourStandard.VaultMaxDepth + 0.05f, obstacleLayer, QueryTriggerInteraction.Ignore))
            return false;

        info.Direction  = dir;
        info.TopY       = top.point.y;
        info.FrontPoint = new Vector3(front.point.x, top.point.y, front.point.z);
        info.Depth      = Vector3.Dot(back.point - front.point, dir);
        info.Front      = front.collider;
        info.Top        = top.collider;
        return true;
    }

    /// <summary>Lowest landing (m below the take-off feet) a vault accepts: a deeper drop is a fall, not a vault.</summary>
    public const float VaultMaxLandingDrop = 0.6f;

    /// <summary>
    /// The ground where a vault's feet would land around <paramref name="point"/> (horizontal), behind an
    /// obstacle whose top is at <paramref name="topY"/>: free ground (not on top of something tall), flat
    /// enough, no deeper than VaultMaxLandingDrop below nor higher than a step above the take-off feet,
    /// and with room for a standing body. Allocation-free.
    /// </summary>
    public bool TryFindLanding(Vector3 point, float topY, float feetY, out Vector3 ground)
    {
        ground = default;
        Vector3 origin = new Vector3(point.x, topY + 0.5f, point.z);
        if (!Physics.Raycast(origin, Vector3.down, out RaycastHit land, topY - feetY + VaultMaxLandingDrop + 0.6f, landingLayer, QueryTriggerInteraction.Ignore))
            return false;
        if (land.point.y > topY - 0.2f || land.normal.y < 0.7f) return false;
        if (land.point.y < feetY - VaultMaxLandingDrop || land.point.y > feetY + ParkourStandard.StepMaxHeight) return false;
        if (!HasStandingRoom(land.point)) return false;
        ground = land.point;
        return true;
    }

    /// <summary>
    /// Looks for a grabbable ledge in <paramref name="direction"/>: a wall face roughly facing the
    /// player, a flat top surface between <paramref name="minRise"/> and <paramref name="maxRise"/>
    /// above the feet and room to stand on top (so the climb can finish). The edge is measured on the
    /// face plane at the top's height, so the hands can be placed exactly on it.
    /// </summary>
    public bool TryFindLedge(Vector3 direction, float feetY, float minRise, float maxRise, bool fromGround, out LedgeInfo ledge)
    {
        float reach = fromGround ? ParkourStandard.LedgeReachGround : ParkourStandard.LedgeReachAir;
        return TryFindTop(direction, feetY, ParkourStandard.LedgeChestRay, ParkourStandard.LedgeHeadRay, reach,
                          minRise, maxRise, ParkourStandard.LedgeStandInset, ParkourActions.LedgeGrab, out ledge);
    }

    /// <summary>
    /// Looks for a block to climb onto with a mantle (P28): a face within reach at knee/waist height,
    /// a flat top 0.8–1.5 m above the feet and room to stand where the mantle ends (~1 m past the edge).
    /// </summary>
    public bool TryFindMantle(Vector3 direction, float feetY, float reach, out LedgeInfo top)
    {
        return TryFindTop(direction, feetY, ParkourStandard.MantleLowRay, ParkourStandard.MantleHighRay, reach,
                          ParkourStandard.MantleMinRise, ParkourStandard.MantleMaxRise, ParkourStandard.MantleStandInset, ParkourActions.Mantle, out top);
    }

    /// <summary>
    /// Looks for an edge to lower onto and hang from (P28): standing on a top, walking toward its edge
    /// in <paramref name="direction"/>, the ground ends within reach, below it the drop is at least
    /// ParkourStandard.DropMinHeight, the block has a face to brace the feet on, and a hanging body
    /// fits in front of it. The edge is measured like a ledge (the hands go on it), with the normal
    /// pointing away from the block.
    /// </summary>
    public bool TryFindDrop(Vector3 direction, float feetY, out LedgeInfo ledge)
    {
        ledge = default;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return false;
        direction.Normalize();
        Vector3 basePos = new Vector3(transform.position.x, feetY, transform.position.z);

        // 1. Where the ground ends ahead (within reach)
        float d = 0.2f;
        for (; d <= ParkourStandard.DropReach; d += 0.1f)
        {
            Vector3 probe = basePos + direction * d + Vector3.up * 0.3f;
            if (!Physics.Raycast(probe, Vector3.down, ParkourStandard.DropMinHeight + 0.3f, landingLayer, QueryTriggerInteraction.Ignore))
                break;
        }
        if (d > ParkourStandard.DropReach) return false;

        // 2. The block's face below the edge, seen from the open side
        Vector3 faceProbe = basePos + direction * (d + 0.4f) + Vector3.down * 0.15f;
        if (!Physics.Raycast(faceProbe, -direction, out RaycastHit face, 0.8f, obstacleLayer, QueryTriggerInteraction.Ignore) ||
            !ParkourObstacle.Allows(face.collider, ParkourActions.LedgeDrop))
            return false;
        Vector3 normal = new Vector3(face.normal.x, 0f, face.normal.z);
        if (normal.sqrMagnitude < 0.25f || Vector3.Dot(normal.normalized, direction) < 0.5f) return false;
        normal.Normalize();

        // 3. Room for the hanging body in front of the face
        Vector3 edge = new Vector3(face.point.x, feetY, face.point.z);
        Vector3 hangTop = edge + normal * (StandCheckRadiusHang + 0.05f) + Vector3.down * 0.4f;
        Vector3 hangBottom = hangTop + Vector3.down * 1.4f;
        if (Physics.CheckCapsule(hangBottom, hangTop, StandCheckRadiusHang, landingLayer, QueryTriggerInteraction.Ignore)) return false;

        ledge.Edge       = edge;
        ledge.Normal     = normal;
        ledge.TopY       = feetY;
        ledge.StandPoint = edge - normal * ParkourStandard.LedgeStandInset;
        ledge.Face       = face.collider;
        ledge.Top        = face.collider;
        return true;
    }

    /// <summary>Radius of the hanging body checked in front of a face (m).</summary>
    private const float StandCheckRadiusHang = 0.25f;

    /// <summary>Largest change of height (m) of the edge a shimmy follows (P47): a step up or down stops it.</summary>
    private const float ShimmyMaxRise = 0.10f;

    /// <summary>Largest turn (°) of the wall a shimmy follows (P47): a corner stops it.</summary>
    private const float ShimmyMaxTurn = 20f;

    private readonly Collider[] _shimmyBuffer = new Collider[16];
    private CharacterController _body;

    /// <summary>
    /// Looks for the edge to keep hanging from while moving along it (decision P47, the shimmy of the Dynamic
    /// Parkour System's ClimbController): the grab is measured again beside the leading hand,
    /// <paramref name="step"/> past it toward <paramref name="side"/> (+1 right, −1 left along
    /// <see cref="LedgeInfo.Tangent"/>). It fails where the edge ends, rises or drops more than ShimmyMaxRise,
    /// turns more than ShimmyMaxTurn, does not allow a grab, leaves no room to stand on top or where something
    /// other than the ledge stands in the way of the hanging body. Allocation-free.
    /// </summary>
    public bool TryFindLedgeAlong(in LedgeInfo current, float side, float step, out LedgeInfo next)
    {
        next = current;
        side = Mathf.Sign(side);
        Vector3 t = current.Tangent;
        Vector3 ahead = current.EdgeAt(transform.position) + t * (side * (ParkourTimings.HandLateral + PlayerContactIK.GripEndMargin + step));

        // The face below the edge, from the open side
        Vector3 faceProbe = ahead + current.Normal * 0.6f + Vector3.down * 0.1f;
        if (!Physics.Raycast(faceProbe, -current.Normal, out RaycastHit face, 1.0f, obstacleLayer, QueryTriggerInteraction.Ignore) ||
            !ParkourObstacle.Allows(face.collider, ParkourActions.LedgeGrab))
            return false;
        Vector3 normal = new Vector3(face.normal.x, 0f, face.normal.z);
        if (normal.sqrMagnitude < 0.25f) return false;
        normal.Normalize();
        if (Vector3.Angle(normal, current.Normal) > ShimmyMaxTurn) return false;

        // The top just inside the face, at about the same height
        Vector3 topProbe = face.point - normal * 0.1f;
        topProbe.y = current.TopY + 0.3f;
        if (!Physics.Raycast(topProbe, Vector3.down, out RaycastHit top, 0.3f + ShimmyMaxRise + 0.1f, obstacleLayer, QueryTriggerInteraction.Ignore) ||
            top.normal.y < 0.7f || Mathf.Abs(top.point.y - current.TopY) > ShimmyMaxRise ||
            !ParkourObstacle.Allows(top.collider, ParkourActions.LedgeGrab))
            return false;

        // Room to stand where a climb from here would end
        Vector3 edge = new Vector3(face.point.x, top.point.y, face.point.z);
        Vector3 stand = edge - normal * ParkourStandard.LedgeStandInset;
        if (!Physics.Raycast(stand + Vector3.up * 0.3f, Vector3.down, out RaycastHit standTop, 0.5f, obstacleLayer, QueryTriggerInteraction.Ignore))
            return false;
        stand.y = standTop.point.y;
        if (!HasStandingRoom(stand)) return false;

        // Nothing but the ledge itself where the hanging body is going
        if (_body == null) _body = GetComponent<CharacterController>();
        if (_body != null)
        {
            Vector3 center = transform.TransformPoint(_body.center) + t * (side * step);
            float radius = Mathf.Max(0.05f, _body.radius - 0.02f);
            float half = Mathf.Max(0f, _body.height * 0.5f - _body.radius);
            int count = Physics.OverlapCapsuleNonAlloc(center + Vector3.up * half, center - Vector3.up * half, radius,
                                                      _shimmyBuffer, landingLayer, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!SameObstacle(_shimmyBuffer[i], current.Face) && !SameObstacle(_shimmyBuffer[i], face.collider))
                    return false;
        }

        next.Edge       = edge;
        next.Normal     = normal;
        next.TopY       = top.point.y;
        next.StandPoint = stand;
        next.Face       = face.collider;
        next.Top        = top.collider;
        return true;
    }

    /// <summary>True if <paramref name="part"/> is <paramref name="other"/> or another collider of its standard obstacle.</summary>
    private static bool SameObstacle(Collider part, Collider other)
    {
        if (part == other) return true;
        if (part == null || other == null) return false;
        ParkourObstacle a = part.GetComponentInParent<ParkourObstacle>();
        return a != null && a == other.GetComponentInParent<ParkourObstacle>();
    }

    /// <summary>
    /// Shared measurement of a top to reach: the face (two horizontal rays, the lower first), its
    /// normal, a flat top within the rise range, the exact edge on the face plane and room to stand
    /// at <paramref name="standInset"/> past the edge. Allocation-free.
    /// </summary>
    private bool TryFindTop(Vector3 direction, float feetY, float lowRay, float highRay, float reach,
                            float minRise, float maxRise, float standInset, ParkourActions action, out LedgeInfo ledge)
    {
        ledge = default;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f || !HasNearbyGeometry(Mathf.Max(ParkourStandard.ProximityRadius, reach + 0.3f))) return false;
        direction.Normalize();

        Vector3 basePos = new Vector3(transform.position.x, feetY, transform.position.z);

        // 1. Face: the lower ray first, the higher one for faces that start above it
        RaycastHit face;
        if (!Physics.Raycast(basePos + Vector3.up * lowRay, direction, out face, reach, obstacleLayer, QueryTriggerInteraction.Ignore) &&
            !Physics.Raycast(basePos + Vector3.up * highRay, direction, out face, reach, obstacleLayer, QueryTriggerInteraction.Ignore))
            return false;
        Vector3 normal = new Vector3(face.normal.x, 0f, face.normal.z);
        if (normal.sqrMagnitude < 0.25f) return false;
        normal.Normalize();
        if (Vector3.Dot(-normal, direction) < 0.5f) return false;

        // 2. Top surface just inside the face
        Vector3 topOrigin = face.point - normal * 0.1f;
        topOrigin.y = feetY + maxRise + 0.3f;
        if (!Physics.Raycast(topOrigin, Vector3.down, out RaycastHit top, maxRise - minRise + 0.6f, obstacleLayer, QueryTriggerInteraction.Ignore))
            return false;
        float rise = top.point.y - feetY;
        if (top.distance < 0.01f || top.normal.y < 0.7f || rise < minRise - HeightTolerance || rise > maxRise + HeightTolerance ||
            !ParkourObstacle.Allows(top.collider, action)) return false;

        // 3. The face right below the edge (exact plane where the hands go)
        Vector3 edgeProbe = new Vector3(face.point.x, top.point.y - 0.1f, face.point.z) + normal * 0.6f;
        if (!Physics.Raycast(edgeProbe, -normal, out RaycastHit edgeFace, 1.0f, obstacleLayer, QueryTriggerInteraction.Ignore) ||
            !ParkourObstacle.Allows(edgeFace.collider, action))
            return false;
        Vector3 edge = new Vector3(edgeFace.point.x, top.point.y, edgeFace.point.z);

        // 4. A grab needs the edge under both hands (P39): an edge narrower than the grips is not forced
        //    with IK, it is not a ledge
        if (action == ParkourActions.LedgeGrab && !EdgeUnderBothHands(edge, normal, top.point.y, action)) return false;

        // 5. Room to stand on top where the action ends
        Vector3 stand = edge - normal * standInset;
        if (!Physics.Raycast(stand + Vector3.up * 0.3f, Vector3.down, out RaycastHit standTop, 0.5f, obstacleLayer, QueryTriggerInteraction.Ignore))
            return false;
        stand.y = standTop.point.y;
        if (!HasStandingRoom(stand)) return false;

        ledge.Edge       = edge;
        ledge.Normal     = normal;
        ledge.TopY       = top.point.y;
        ledge.StandPoint = stand;
        ledge.Face       = edgeFace.collider;
        ledge.Top        = top.collider;
        return true;
    }

    /// <summary>
    /// True if the top continues at both hands' places along the edge (HandLateral to each side of the
    /// body's line), at the same height, and allows <paramref name="action"/>.
    /// </summary>
    private bool EdgeUnderBothHands(Vector3 edge, Vector3 normal, float topY, ParkourActions action)
    {
        Vector3 tangent = Vector3.Cross(Vector3.up, -normal).normalized;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 probe = edge + tangent * (side * (ParkourTimings.HandLateral + PlayerContactIK.GripEndMargin)) - normal * 0.1f;
            probe.y = topY + 0.3f;
            if (!Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 0.4f, obstacleLayer, QueryTriggerInteraction.Ignore) ||
                Mathf.Abs(hit.point.y - topY) > 0.05f || !ParkourObstacle.Allows(hit.collider, action))
                return false;
        }
        return true;
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 origin = centerPoint != null ? centerPoint.position : transform.position;
        Gizmos.color = Color.blue;
        Gizmos.DrawLine(origin, origin + transform.forward * ParkourStandard.LedgeReachGround);
        Gizmos.color = new Color(0f, 0.5f, 1f, 0.15f);
        Gizmos.DrawWireSphere(origin, ParkourStandard.ProximityRadius);
        if (headPoint != null)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(headPoint.position, headPoint.position + transform.forward * ParkourStandard.LedgeReachAir);
        }
    }
}
