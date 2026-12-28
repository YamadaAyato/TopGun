using UnityEngine;

/// <summary>
///     追尾中の飛行体が、地形を避けて進める中継点を選ぶ
/// </summary>
internal sealed class TerrainAvoidance
{
    private Vector3 _waypoint;
    private bool _hasWaypoint;

    private static readonly Vector2[] CANDIDATE_OFFSETS =
    {
        new Vector2(0f, 0.65f), new Vector2(0f, 2.4f),
        new Vector2(-0.65f, 0f), new Vector2(0.65f, 0f),
        new Vector2(-1.6f, 0f), new Vector2(1.6f, 0f),
        new Vector2(-1.3f, 0.85f), new Vector2(1.3f, 0.85f),
        new Vector2(-2.8f, 0.45f), new Vector2(2.8f, 0.45f)
    };

    /// <summary>
    ///     速度と旋回の上限から、直進時に必要な先読み距離を求める
    /// </summary>
    internal static float GetLookAhead(float speed, float turnSpeed, float minimum)
    {
        float turnRadius = speed / (Mathf.Max(turnSpeed, 1f) * Mathf.Deg2Rad);
        return Mathf.Max(minimum, turnRadius * 1.4f);
    }

    /// <summary>
    ///     進行先が塞がっているときは左右と上から回り道を選び、通過後は標的へ戻す
    /// </summary>
    /// <param name="waypoint"> 回避中にいったん向かう位置 </param>
    internal bool TryGetWaypoint(Vector3 origin, Vector3 forward, Vector3 destination, float radius, float lookAhead,
        out Vector3 waypoint)
    {
        waypoint = destination;
        Vector3 toTarget = destination - origin;
        float targetDistance = toTarget.magnitude;
        if (targetDistance <= 0.001f)
        {
            Reset();
            return false;
        }

        Vector3 targetDirection = toTarget / targetDistance;
        float targetCheck = Mathf.Min(targetDistance, lookAhead);
        float forwardCheck = Mathf.Min(targetDistance + radius, lookAhead);
        if (!FlightTerrain.TryCast(origin, radius, targetDirection, targetCheck, out _) &&
            !FlightTerrain.TryCast(origin, radius, forward, forwardCheck, out _))
        {
            Reset();
            return false;
        }

        // いったん選んだ方向は、通れる間は維持して左右への振れを防ぐ
        Vector3 toWaypoint = _waypoint - origin;
        float waypointDistance = toWaypoint.magnitude;
        if (_hasWaypoint && waypointDistance > radius * 2f && Vector3.Dot(toWaypoint, forward) > 0f &&
            !FlightTerrain.TryCast(origin, radius, toWaypoint / waypointDistance, waypointDistance, out _))
        {
            waypoint = _waypoint;
            return true;
        }

        _waypoint = ChooseWaypoint(origin, forward, targetDirection, radius, lookAhead);
        _hasWaypoint = true;
        waypoint = _waypoint;
        return true;
    }

    /// <summary>
    ///     再利用時や追尾終了時に以前の回避先を破棄する
    /// </summary>
    internal void Reset()
    {
        _hasWaypoint = false;
    }

    /// <summary>
    ///     機体の向きから急に反転せず、標的方向へ進みながら距離を確保できる候補を選ぶ
    /// </summary>
    private static Vector3 ChooseWaypoint(Vector3 origin, Vector3 forward, Vector3 targetDirection, float radius, float lookAhead)
    {
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        if (right == Vector3.zero) right = Vector3.right;
        Vector3 up = Vector3.Cross(forward, right).normalized;
        Vector3 bestDirection = up;
        float bestDistance = 0f;
        float bestScore = float.NegativeInfinity;

        foreach (Vector2 offset in CANDIDATE_OFFSETS)
        {
            Vector3 direction = (forward + right * offset.x + up * offset.y).normalized;
            float clearDistance = FlightTerrain.TryCast(origin, radius, direction, lookAhead, out RaycastHit hit)
                ? hit.distance
                : lookAhead;
            float score = 3f * clearDistance / lookAhead + 0.55f * Vector3.Dot(direction, targetDirection) +
                0.15f * Vector3.Dot(direction, forward);
            if (score <= bestScore) continue;

            bestScore = score;
            bestDirection = direction;
            bestDistance = clearDistance;
        }

        float travel = Mathf.Clamp(bestDistance - radius, radius * 2f, lookAhead * 0.7f);
        return origin + bestDirection * travel;
    }
}
