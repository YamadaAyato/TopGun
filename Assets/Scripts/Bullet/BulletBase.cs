using System;
using UnityEngine;

/// <summary>
///     銃弾の基底クラス
/// </summary>
public abstract class BulletBase : MonoBehaviour, IKillableBullet
{
    /// <summary> 射手のTransformを取得する </summary>
    public Transform Shooter => _shooter;
    /// <summary> ワールド座標で移動経路を検査するときの半径 </summary>
    protected float SweepRadius { get; private set; }

    [Header("弾設定")]
    [SerializeField] protected int _damage;
    [SerializeField] protected float _bulletSpeed;
    [SerializeField] protected float _lifeTime;
    [SerializeField, Min(0.01f), Tooltip("移動経路を検査するときの弾の半径")]
    private float _sweepRadius = 0.5f;

    protected Transform _shooter;
    protected float _timer;
    private Action<BulletBase> _onRelease;
    private Predicate<Collider> _targetFilter;
    private bool _inFlight;
    private bool _checkSpawnOverlap;

    public void Spawn(Action<BulletBase> onRelease, Transform shooter)
    {
        _onRelease = onRelease;
        _shooter = shooter;
        _timer = 0;
        Vector3 scale = transform.lossyScale;
        SweepRadius = _sweepRadius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y));
        _targetFilter ??= IsDamageTarget;
        _inFlight = true;
        _checkSpawnOverlap = true;
        OnSpawned();
    }

    public void Kill(Vector3 hitPoint)
    {
        Release();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!_inFlight) return;

        if (FlightTerrain.IsTerrain(other)) Release();
        else if (IsDamageTarget(other)) HandleHit(other, null);
    }

    protected virtual void FixedUpdate()
    {
        if (!AdvanceLifetime()) return;

        Vector3 position = transform.position;
        Vector3 step = transform.forward * (_bulletSpeed * Time.fixedDeltaTime);
        if (CanMove(position, step)) transform.position = position + step;
    }

    /// <summary>
    ///     物理更新で寿命を進め、飛行中かどうかを返す
    /// </summary>
    protected bool AdvanceLifetime()
    {
        if (!_inFlight) return false;

        _timer += Time.fixedDeltaTime;
        if (_timer < _lifeTime) return true;

        Release();
        return false;
    }

    /// <summary>
    ///     弾の移動区間で最初に当たる地形か命中対象を処理する
    /// </summary>
    protected bool CanMove(Vector3 position, Vector3 step)
    {
        if (_checkSpawnOverlap)
        {
            _checkSpawnOverlap = false;
            if (FlightTerrain.OverlapsTerrain(position, SweepRadius))
            {
                Release();
                return false;
            }
        }

        float distance = step.magnitude;
        if (distance <= 0f) return true;

        Vector3 direction = step / distance;
        if (!FlightTerrain.TryCast(position, SweepRadius, direction, distance, out RaycastHit hit, _targetFilter))
            return true;

        transform.position = position + direction * hit.distance;
        if (FlightTerrain.IsTerrain(hit.collider)) Release();
        else HandleHit(hit.collider, hit.distance > 0f ? hit.point : null);
        return false;
    }

    /// <summary>
    ///     この弾がダメージを与える対象か判定する
    /// </summary>
    protected abstract bool IsDamageTarget(Collider other);

    /// <summary> 弾が命中対象へ触れたときの処理を行う </summary>
    protected abstract void HandleHit(Collider other, Vector3? contactPoint);

    /// <summary> 各クラスでのスポーン時処理をする </summary>
    protected virtual void OnSpawned() { }

    /// <summary> 銃弾消滅処理 </summary>
    protected void Release()
    {
        if (!_inFlight) return;

        _inFlight = false;
        Action<BulletBase> onRelease = _onRelease;
        _onRelease = null;
        _shooter = null;
        _timer = 0;
        if (onRelease != null) onRelease(this);
        else gameObject.SetActive(false);
    }
}
