using UnityEngine;

/// <summary>
///     敵の銃弾処理をするクラス
/// </summary>
public class EnemyStraightBullet : BulletBase
{
    /// <summary>
    ///     方向を設定する
    /// </summary>
    /// <param name="dir"> 方向ベクトル </param>
    public void SetDirection(Vector3 dir)
    {
        Vector3 forward = dir.sqrMagnitude > 0.0001f ? dir.normalized : transform.forward;
        transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
    }

    protected override bool IsDamageTarget(Collider other)
    {
        return other.TryGetComponent<PlayerHealth>(out _);
    }

    protected override void HandleHit(Collider other, Vector3? contactPoint)
    {
        if (other.TryGetComponent<PlayerHealth>(out PlayerHealth hit))
        {
            if (hit.CanBeHit)
            {
                ProjectileService.Instance.SpawnExplosion(ExplosionType.Small, contactPoint ?? transform.position, transform.rotation);
                hit.TakeDamage(_damage);
                AudioManager.Instance.PlaySE3D("PlayerDamage", this.transform);
            }

            Release();
        }
    }
}
