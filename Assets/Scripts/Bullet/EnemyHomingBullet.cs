using UnityEngine;

/// <summary>
///     敵のホーミング弾クラス
/// </summary>
public class EnemyHomingBullet : HomingBulletBase
{
    protected override bool IsDamageTarget(Collider other)
    {
        return other.transform != Shooter && other.TryGetComponent<IDamageable>(out _);
    }

    protected override void HandleHit(Collider other, Vector3? contactPoint)
    {
        if (other.TryGetComponent<IDamageable>(out IDamageable hit))
        {
            ProjectileService.Instance.SpawnExplosion(ExplosionType.Small, contactPoint ?? transform.position, transform.rotation);
            hit.TakeDamage(_damage);
            AudioManager.Instance.PlaySE3D("PlayerDamage", this.transform);
            Release();
        }
    }
}
