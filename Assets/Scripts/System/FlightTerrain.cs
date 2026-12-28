using System;
using UnityEngine;

/// <summary>
///     飛行する機体と弾が、同じ地形コライダーを移動経路で検査する
/// </summary>
internal static class FlightTerrain
{
    private static readonly RaycastHit[] _hits = new RaycastHit[24];
    private static readonly Collider[] _overlaps = new Collider[16];

    /// <summary>
    ///     タグが付いていない地形や岩壁も、飛行を遮る実体として判定する
    /// </summary>
    internal static bool IsTerrain(Collider collider)
    {
        if (collider == null || collider.isTrigger) return false;
        if (collider is TerrainCollider || collider.CompareTag("Obstacle")) return true;

        return collider.attachedRigidbody == null && (collider is MeshCollider || collider.gameObject.isStatic) &&
            collider.GetComponentInParent<EnemyBase>() == null;
    }

    /// <summary>
    ///     発射位置が地形に重なっているか検査する
    /// </summary>
    internal static bool OverlapsTerrain(Vector3 origin, float radius)
    {
        int count = Physics.OverlapSphereNonAlloc(origin, radius, _overlaps,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        Collider[] candidates = count == _overlaps.Length
            ? Physics.OverlapSphere(origin, radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            : _overlaps;
        if (candidates != _overlaps) count = candidates.Length;

        for (int i = 0; i < count; i++)
        {
            if (IsTerrain(candidates[i])) return true;
        }

        return false;
    }

    /// <summary>
    ///     進行経路を球で掃引して最も手前にある地形か命中対象を返す
    /// </summary>
    /// <param name="isTarget"> 地形に加えて命中を認める対象。地形回避のときは省略する </param>
    internal static bool TryCast(Vector3 origin, float radius, Vector3 direction, float distance,
        out RaycastHit nearest, Predicate<Collider> isTarget = null)
    {
        int count = Physics.SphereCastNonAlloc(origin, radius, direction, _hits, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        RaycastHit[] candidates = count == _hits.Length
            ? Physics.SphereCastAll(origin, radius, direction, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            : _hits;
        if (candidates != _hits) count = candidates.Length;

        nearest = default;
        float nearestDistance = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            RaycastHit candidate = candidates[i];
            Collider collider = candidate.collider;
            if (collider == null || candidate.distance > nearestDistance) continue;

            bool terrain = IsTerrain(collider);
            if (terrain || (candidate.distance < nearestDistance && isTarget != null && isTarget(collider)))
            {
                nearest = candidate;
                nearestDistance = candidate.distance;
            }
        }

        return nearest.collider != null;
    }
}
