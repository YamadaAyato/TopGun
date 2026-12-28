using UnityEngine;

/// <summary>
///     反撃用のガンナーを管理するクラス
/// </summary>
public class PlayerCounterGunner : MonoBehaviour
{
    [Header("参照")]
    [SerializeField] private TimeDilationController _timeDlicon;
    [SerializeField] private CounterTargetMemory _targetMemory;
    [SerializeField] private PlayerCounterBullet _counterBulletPrefab;
    [SerializeField] private BulletCameraController _bulletCameraController;
    [SerializeField] private Transform _muzzle;
    [Header("反撃設定")]
    [SerializeField, Tooltip("反撃に使うコスト")] private int _counterCost;
    [SerializeField, Tooltip("反撃のクールダウン(連続攻撃防止)")] private float _counterColdown;
    [SerializeField, Tooltip("何発撃つか")] private int _burstCount;
    [SerializeField, Tooltip("リング状にずらす半径")] private float _ringRadius;
    [SerializeField, Tooltip("弾のPoolカウント")] private int _poolInitCount;

    [Header("翼下発射")]
    [SerializeField, Tooltip("回避中の姿勢に合わせて発射位置を決める機体モデル")]
    private Transform _wingLaunchFrame;
    [SerializeField, Tooltip("機体モデル基準の右側発射位置。左側はXを反転する")]
    private Vector3 _wingLaunchOffset = new Vector3(3.8f, 0.35f, -1.6f);
    [SerializeField, Min(0f), Tooltip("片翼に並ぶ発射位置の間隔")]
    private float _wingLaunchSpacing = 1f;
    [SerializeField, Tooltip("左右の翼下で一度だけ光る発射エフェクト")]
    private ParticleSystem _launchFlash;

    private CounterToken _counterToken;
    private PlayerInputHandler _inputHandler;
    private float _counterCooldownTimer;
    private ObjectPool<PlayerCounterBullet> _bulletPool;

    private void Awake()
    {
        _inputHandler = GetComponent<PlayerInputHandler>();
        _counterToken = GetComponent<CounterToken>();

        _bulletPool = new ObjectPool<PlayerCounterBullet>(_counterBulletPrefab, _muzzle, _poolInitCount);
    }

    private void Update()
    {
        if (_counterCooldownTimer > 0f)
        {
            _counterCooldownTimer -= Time.unscaledDeltaTime;
        }
    }

    private void OnEnable()
    {
        _inputHandler.FirePerformed += OnFirePerformed;
    }

    private void OnDisable()
    {
        _inputHandler.FirePerformed -= OnFirePerformed;
    }

    /// <summary>
    ///     反撃入力があったときの処理をする
    /// </summary>
    private void OnFirePerformed()
    {
        if (_timeDlicon == null) return;
        if (!_timeDlicon.IsPlaying) return;
        if (_counterCooldownTimer > 0f) return;

        TryCounterAttack();
    }

    /// <summary>
    ///     反撃攻撃を試みる
    /// </summary>
    private void TryCounterAttack()
    {
        if (_burstCount <= 0 || _counterToken.CurrentToken < _counterCost) return;

        // ターゲットを取得
        Transform target = _targetMemory.CurrentTarget;

        if (target == null) return;
        Debug.Log("カウンター攻撃発動!");

        _counterToken.UseToken(_counterCost);

        int volley = _bulletCameraController != null ? _bulletCameraController.BeginVolley() : 0;
        PlayerCounterBullet firstBullet = SpawnVolley(target, volley);
        PlayLaunchEffects(firstBullet);

        _counterCooldownTimer = _counterColdown;
        _targetMemory.Clear();
    }

    /// <summary>
    ///     同じフレームに左右の翼下から発射し、前進後にリング状へ広げる
    /// </summary>
    private PlayerCounterBullet SpawnVolley(Transform target, int volley)
    {
        PlayerCounterBullet firstBullet = null;
        int rightCount = (_burstCount + 1) / 2;
        float angleStep = 2f * Mathf.PI / _burstCount;
        Vector3 launchForward = _muzzle.forward;
        Quaternion launchRotation = Quaternion.LookRotation(launchForward, Vector3.up);
        Vector3 spreadRight = _wingLaunchFrame != null
            ? Vector3.ProjectOnPlane(_wingLaunchFrame.right, launchForward).normalized
            : _muzzle.right;
        if (spreadRight == Vector3.zero) spreadRight = _muzzle.right;
        Vector3 spreadUp = Vector3.Cross(launchForward, spreadRight);

        for (int i = 0; i < _burstCount; i++)
        {
            // 右側の発射弾をリングの右半分、左側を左半分に広げる
            float angle = (i - (rightCount - 1) * 0.5f) * angleStep;
            Vector3 ringPosition = _muzzle.position +
                spreadRight * (Mathf.Cos(angle) * _ringRadius) +
                spreadUp * (Mathf.Sin(angle) * _ringRadius);
            bool right = i < rightCount;
            int wingIndex = right ? i : i - rightCount;
            int wingCount = right ? rightCount : _burstCount - rightCount;
            float wingOffset = (wingIndex - (wingCount - 1) * 0.5f) * _wingLaunchSpacing;
            Vector3 launchPosition = _wingLaunchFrame != null ? GetWingLaunchPosition(right, wingOffset) : ringPosition;

            PlayerCounterBullet bullet = _bulletPool.Get();
            bullet.transform.SetPositionAndRotation(launchPosition, launchRotation);
            bullet.Spawn(ReturnToPool, transform);
            bullet.SetTarget(target, launchForward);
            bullet.SetLaunchSpread(ringPosition - launchPosition);
            bullet.SetImpactCamera(_bulletCameraController, volley);
            if (i == 0) firstBullet = bullet;
        }

        return firstBullet;
    }

    /// <summary>
    ///     翼下の発射位置を回避中の機体姿勢に合わせて求める
    /// </summary>
    private Vector3 GetWingLaunchPosition(bool right, float wingOffset)
    {
        Vector3 localPosition = _wingLaunchOffset;
        localPosition.x = (_wingLaunchOffset.x + wingOffset) * (right ? 1f : -1f);
        return _wingLaunchFrame.TransformPoint(localPosition);
    }

    /// <summary>
    ///     一斉発射に合わせて翼下の光、発射音、先頭弾のカメラを再生する
    /// </summary>
    private void PlayLaunchEffects(PlayerCounterBullet firstBullet)
    {
        if (_launchFlash != null && _wingLaunchFrame != null)
        {
            _launchFlash.Play(false);
            var flash = new ParticleSystem.EmitParams { position = GetWingLaunchPosition(true, 0f) };
            _launchFlash.Emit(flash, 1);
            if (_burstCount > 1)
            {
                flash.position = GetWingLaunchPosition(false, 0f);
                _launchFlash.Emit(flash, 1);
            }
        }

        if (_bulletCameraController != null) _bulletCameraController.FollowMissile(firstBullet.transform);

        AudioManager audioManager = AudioManager.Instance;
        if (audioManager != null) audioManager.PlaySE3D("PlayerMissile", transform);
    }

    /// <summary>
    ///     プールに銃弾を返す
    /// </summary>
    /// <param name="bullet"></param>
    private void ReturnToPool(BulletBase bullet)
    {
        _bulletPool.Release((PlayerCounterBullet)bullet);
    }
}
