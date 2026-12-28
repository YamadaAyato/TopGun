using UnityEngine;

/// <summary>
///     ホーミング弾の基底クラス
/// </summary>
public abstract class HomingBulletBase : BulletBase, IDecoyAttractable
{
    private Transform _currentTarget => _decoyTarget != null ? _decoyTarget : _defaultTarget;

    [Header("ホーミング設定")]
    [SerializeField, Tooltip("追尾旋回速度")] private float _turnSpeed;
    [SerializeField, Tooltip("ホーミングする最大時間")] private float _homingDuration;
    [SerializeField, Tooltip("追尾できる角度制限")] private float _maxSeekAngle;
    [SerializeField, Tooltip("前方へ発射する時間")] private float _initialForwardTime;
    [Header("デコイ吸い込み")]
    [SerializeField, Tooltip("デコイが移動方向もターゲットへ向けるか")]
    private bool _decoySnapMoveToTarget = true;
    [Header("地形回避")]
    [SerializeField, Min(1f), Tooltip("地形を先読みする最低距離")]
    private float _terrainLookAhead = 65f;

    private Transform _defaultTarget;
    private Transform _decoyTarget;
    private float _homingTimer;
    private float _forwardTimer;
    private Rigidbody _rb;
    private Quaternion _launchRotation;
    private Vector3 _launchForward;
    private readonly TerrainAvoidance _terrainAvoidance = new();
    private bool _launchInterrupted;

    /// <summary>
    ///     ターゲットを設定する
    /// </summary>
    /// <param name="target"> 狙う敵 </param>
    /// <param name="shooterForward"> 撃ち手の前方 </param>
    public void SetTarget(Transform target, Vector3 shooterForward)
    {
        _defaultTarget = target;
        _launchForward = shooterForward.sqrMagnitude > 0.0001f ? shooterForward.normalized : transform.forward;
    }

    public void SetDecoyTarget(Transform decoyTransform)
    {
        _decoyTarget = decoyTransform;
    }

    public void ClearDecoyTarget(Transform decoyTransform)
    {
        if (_decoyTarget == decoyTransform)
            _decoyTarget = null;
    }

    protected override void FixedUpdate()
    {
        if (!AdvanceLifetime()) return;

        Transform target = _currentTarget;
        _homingTimer += Time.fixedDeltaTime;
        _forwardTimer += Time.fixedDeltaTime;
        bool canHome = target != null && (_homingDuration <= 0f || _homingTimer <= _homingDuration);
        bool isForwardPhase = !_launchInterrupted && _forwardTimer < _initialForwardTime;

        Vector3 position = _rb.position;
        Quaternion nextRot = _rb.rotation;
        Vector3 forward = nextRot * Vector3.forward;
        Vector3 aim = Vector3.zero;
        bool avoidingTerrain = false;
        if (canHome)
        {
            float lookAhead = TerrainAvoidance.GetLookAhead(_bulletSpeed, _turnSpeed, _terrainLookAhead);
            float targetDistance = Vector3.Distance(position, target.position);
            Vector3 destination = isForwardPhase
                ? position + _launchForward * Mathf.Min(lookAhead, targetDistance)
                : target.position;
            avoidingTerrain = _terrainAvoidance.TryGetWaypoint(position, forward, destination, SweepRadius, lookAhead, out Vector3 waypoint);
            aim = (waypoint - position).normalized;
            if (isForwardPhase && avoidingTerrain)
            {
                // 回避中は元の発射方向やリング展開へ戻さない
                _launchInterrupted = true;
                isForwardPhase = false;
            }
        }
        else _terrainAvoidance.Reset();

        bool snapToDecoy = !isForwardPhase && !avoidingTerrain && _decoyTarget != null && aim != Vector3.zero;
        if (isForwardPhase)
        {
            nextRot = _launchRotation;
        }
        else if (aim != Vector3.zero)
        {
            Quaternion desired = Quaternion.LookRotation(aim, Vector3.up);
            float weight = avoidingTerrain ? 1f : Mathf.Lerp(0.15f, 1f,
                Mathf.InverseLerp(_maxSeekAngle, 0f, Vector3.Angle(forward, aim)));
            nextRot = snapToDecoy ? desired : Quaternion.RotateTowards(nextRot, desired, _turnSpeed * weight * Time.fixedDeltaTime);
        }

        Vector3 moveDir = isForwardPhase ? _launchForward : nextRot * Vector3.forward;
        if (snapToDecoy && _decoySnapMoveToTarget) moveDir = aim;
        Vector3 step = moveDir * _bulletSpeed * Time.fixedDeltaTime;
        if (isForwardPhase)
        {
            Vector3 spreadStep = GetForwardLaunchStep(_forwardTimer);
            if (spreadStep.sqrMagnitude > 0f)
            {
                step += spreadStep;
                nextRot = Quaternion.LookRotation(step, _launchRotation * Vector3.up);
            }
        }

        if (!CanMove(position, step)) return;

        _rb.MoveRotation(nextRot);
        _rb.MovePosition(position + step);
    }

    /// <summary>
    ///     追尾へ移る前の発射区間で、通常の前進に加える移動量を求める
    /// </summary>
    protected virtual Vector3 GetForwardLaunchStep(float elapsed) => Vector3.zero;

    protected override void OnSpawned()
    {
        _homingTimer = 0f;
        _forwardTimer = 0f;
        _launchInterrupted = false;
        _defaultTarget = null;
        _decoyTarget = null;
        _terrainAvoidance.Reset();

        if (_rb == null) _rb = GetComponent<Rigidbody>();
        _rb.isKinematic = true;

        _launchRotation = _rb.rotation;
        _launchForward = transform.forward;
    }
}
