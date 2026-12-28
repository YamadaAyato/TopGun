using UnityEngine;

/// <summary>
///     プレイヤーのカウンターホーミング弾クラス
/// </summary>
public class PlayerCounterBullet : HomingBulletBase
{
    [Header("翼下発射")]
    [SerializeField, Min(0f), Tooltip("機体付近で弾が広がり始めるまでの前進距離")]
    private float _launchClearance = 6f;
    [SerializeField, Min(0.01f), Tooltip("弾がリング状に広がりきるまでの前進距離")]
    private float _launchSpreadDistance = 38f;

    private Vector3 _launchSpreadOffset;
    private float _launchSpreadProgress;
    private BulletCameraController _impactCamera;
    private int _volley;

    /// <summary>
    ///     発射位置からリング上の飛行位置まで広げる移動量を設定する
    /// </summary>
    internal void SetLaunchSpread(Vector3 offset)
    {
        _launchSpreadOffset = offset;
    }

    /// <summary>
    ///     命中を通知する右下カメラと一斉発射番号を設定する
    /// </summary>
    internal void SetImpactCamera(BulletCameraController camera, int volley)
    {
        _impactCamera = camera;
        _volley = volley;
    }

    protected override void OnSpawned()
    {
        base.OnSpawned();
        _launchSpreadOffset = Vector3.zero;
        _launchSpreadProgress = 0f;
        _impactCamera = null;
        _volley = 0;
    }

    /// <summary>
    ///     機体を離れてからなめらかに開き、前回との差分だけを前進へ加える
    /// </summary>
    protected override Vector3 GetForwardLaunchStep(float elapsed)
    {
        float distance = elapsed * _bulletSpeed;
        float spread = Mathf.SmoothStep(0f, 1f, (distance - _launchClearance) / _launchSpreadDistance);
        Vector3 step = _launchSpreadOffset * (spread - _launchSpreadProgress);
        _launchSpreadProgress = spread;
        return step;
    }

    protected override bool IsDamageTarget(Collider other)
    {
        return other.transform != Shooter && other.TryGetComponent<EnemyBase>(out _);
    }

    protected override void HandleHit(Collider other, Vector3? contactPoint)
    {
        if (other.TryGetComponent<EnemyBase>(out EnemyBase hit))
        {
            Vector3 direction = transform.forward;
            Vector3 impactPoint = contactPoint ?? GetImpactPoint(other, direction);
            Vector3 enemyCenter = hit.transform.position;
            bool wasAlive = hit.CurrentHealth > 0;

            ProjectileService.Instance.SpawnExplosion(ExplosionType.Small, impactPoint, transform.rotation);
            hit.TakeDamage(_damage);

            if (wasAlive && _damage > 0 && _impactCamera != null)
            {
                bool destroyed = hit.CurrentHealth <= 0;
                Vector3 explosionCenter = destroyed ? enemyCenter : impactPoint;
                _impactCamera.ShowImpact(_volley, impactPoint, explosionCenter, direction, destroyed);
            }

            Release();
        }
    }

    /// <summary>
    ///     弾の進路を手前からたどり、敵の当たり判定の表面を着弾位置に使う
    /// </summary>
    private Vector3 GetImpactPoint(Collider target, Vector3 direction)
    {
        float backstep = Mathf.Max(1f, _bulletSpeed * Time.fixedDeltaTime + 1f);
        Vector3 origin = transform.position - direction * backstep;
        var path = new Ray(origin, direction);
        return target.Raycast(path, out RaycastHit contact, backstep + 1f)
            ? contact.point
            : target.ClosestPoint(origin);
    }
}
