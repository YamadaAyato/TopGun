using System.Collections;

using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
///     死亡した機体を短い白黒の墜落カットで追う。
/// </summary>
public class AircraftCrashSequence : MonoBehaviour
{
    [Header("参照")]
    [SerializeField] private Camera _camera;
    [SerializeField] private Canvas _flightHud;
    [SerializeField] private BulletCameraController _bulletCamera;
    [SerializeField] private AudioClip _crashSound;
    [SerializeField, Tooltip("墜落時に止める左右の噴射炎と陽炎。")]
    private Transform[] _engineEffects = System.Array.Empty<Transform>();
    [SerializeField, Tooltip("墜落時に差し替える通常の機体モデル")]
    private Transform _aircraftVisual;
    [SerializeField, Tooltip("墜落ごとに選ぶ破損した胴体と破片のプレハブ")]
    private GameObject[] _breakupPrefabs = System.Array.Empty<GameObject>();

    [Header("演出設定")]
    [SerializeField, Min(0.2f), Tooltip("余韻を加える前の墜落カットの実時間（秒）")]
    private float _duration = 1.5f;
    [SerializeField, Min(0f), Tooltip("墜落を見送る時間と結果表示までの間に追加する実時間（秒）")]
    private float _resultLingerDuration = 0.8f;
    [SerializeField, Range(-8f, 0f), Tooltip("墜落カット終了後の背景に適用する露出")]
    private float _resultExposure = -1.4f;
    [SerializeField, Min(0.01f), Tooltip("通常視点から墜落カットへ移る時間（秒）。")]
    private float _cameraBlendDuration = 0.26f;
    [SerializeField, Tooltip("墜落カメラの横・上・後方の距離。")]
    private Vector3 _cameraOffset = new Vector3(9f, 6f, -15f);
    [SerializeField, Min(1f), Tooltip("空中で死亡した機体が引き継ぐ最大速度。")]
    private float _speedLimit = 42f;
    [SerializeField, Min(0f), Tooltip("空中で姿勢を崩した瞬間に加える降下速度。")]
    private float _initialDropSpeed = 10f;
    [SerializeField, Range(0f, 1f), Tooltip("墜落音の音量。")]
    private float _crashVolume = 0.35f;
    [SerializeField, Tooltip("自機のルートを基準とした胴体内の爆発位置")]
    private Vector3 _explosionCenter;
    [SerializeField, Min(0f), Tooltip("破片が爆発の中心から離れる速度")]
    private float _fragmentSpeed = 9.5f;
    [SerializeField, Min(0f), Tooltip("分離時に破片へ追加する角速度")]
    private float _fragmentSpin = 5f;

    private static GameObject _lastBreakupPrefab;
    private Transform _aircraft;
    private Rigidbody _body;
    private Vector3 _initialCameraOffset;
    private Quaternion _initialCameraRotation;
    private Vector3 _crashCameraOffset;
    private Volume _volume;
    private VolumeProfile _profile;
    private ColorAdjustments _colorAdjustments;
    private readonly RaycastHit[] _cameraHits = new RaycastHit[16];

    private const float MONOCHROME_FADE = 0.16f;
    private const float RESULT_FADE_DURATION = 0.4f;
    private const float MAX_RESULT_HOLD_DURATION = 0.2f;

    /// <summary>
    ///     死亡した機体の操縦を終了し、墜落カットを最後まで再生する。
    /// </summary>
    public IEnumerator Play(PlayerHealth player)
    {
        if (_camera == null || player == null || !player.TryGetComponent(out _body)) yield break;

        _aircraft = player.transform;
        JustEvadeBlurController.Stop(_camera);
        if (_flightHud != null) _flightHud.enabled = false;
        if (_bulletCamera != null) _bulletCamera.Hide();
        if (_camera.TryGetComponent(out CinemachineBrain brain)) brain.enabled = false;

        _initialCameraOffset = _camera.transform.position - _aircraft.position;
        _initialCameraRotation = _camera.transform.rotation;
        Vector3 forward = Vector3.ProjectOnPlane(_aircraft.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
        _crashCameraOffset = Quaternion.LookRotation(forward, Vector3.up) * _cameraOffset;

        StartFall(player);
        PlayImpactEffects();
        StartMonochrome();

        float holdDuration = Mathf.Min(_resultLingerDuration, MAX_RESULT_HOLD_DURATION);
        float cutDuration = _duration + _resultLingerDuration - holdDuration;
        float fadeStart = Mathf.Max(0f, cutDuration - RESULT_FADE_DURATION);
        float elapsed = 0f;
        while (elapsed < cutDuration)
        {
            UpdateCamera(elapsed);
            _volume.weight = Mathf.Clamp01(elapsed / MONOCHROME_FADE);
            _colorAdjustments.postExposure.value = Mathf.Lerp(0f, _resultExposure,
                Mathf.InverseLerp(fadeStart, cutDuration, elapsed));
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }

        _volume.weight = 1f;
        _colorAdjustments.postExposure.value = _resultExposure;
        if (holdDuration > 0f)
        {
            yield return new WaitForSecondsRealtime(holdDuration);
        }
    }

    private void OnDestroy()
    {
        if (_volume != null) _volume.enabled = false;
        if (_profile != null) Destroy(_profile);
    }

    /// <summary>
    ///     推力の見た目を消し、死亡地点で既存の爆発と墜落音を再生する。
    /// </summary>
    private void PlayImpactEffects()
    {
        foreach (Transform effect in _engineEffects)
        {
            if (effect != null && effect.IsChildOf(_aircraft)) effect.gameObject.SetActive(false);
        }

        Vector3 explosionPosition = _aircraft.TransformPoint(_explosionCenter);
        ProjectileService projectiles = ProjectileService.Instance;
        if (projectiles != null) projectiles.SpawnExplosion(ExplosionType.Big, explosionPosition, _aircraft.rotation);
        if (_crashSound != null) AudioSource.PlayClipAtPoint(_crashSound, explosionPosition, _crashVolume);

        BreakApart(explosionPosition);
    }

    /// <summary>
    ///     破損モデルへ切り替え、分離した破片に墜落中の速度を引き継がせる
    /// </summary>
    private void BreakApart(Vector3 explosionPosition)
    {
        if (_aircraftVisual == null || _aircraftVisual == _aircraft || !_aircraftVisual.IsChildOf(_aircraft)) return;

        GameObject breakupPrefab = ChooseBreakupPrefab();
        if (breakupPrefab == null) return;

        Collider[] aircraftColliders = _aircraft.GetComponentsInChildren<Collider>();
        GameObject wreck = Instantiate(breakupPrefab, _aircraftVisual.parent, false);
        _lastBreakupPrefab = breakupPrefab;
        wreck.transform.SetLocalPositionAndRotation(_aircraftVisual.localPosition, _aircraftVisual.localRotation);
        wreck.transform.localScale = _aircraftVisual.localScale;
        _aircraftVisual.gameObject.SetActive(false);

        Vector3 inheritedVelocity = _body.linearVelocity;
        foreach (Rigidbody fragment in wreck.GetComponentsInChildren<Rigidbody>())
        {
            Vector3 outward = (fragment.position - explosionPosition).normalized;
            fragment.transform.SetParent(transform, true);
            fragment.isKinematic = false;
            fragment.linearVelocity = inheritedVelocity + outward * _fragmentSpeed;
            fragment.angularVelocity = _body.angularVelocity + Random.onUnitSphere * _fragmentSpin;

            // 分離直後から地形には当たり、元の機体との接触で弾き戻されるのを防ぐ
            if (!fragment.TryGetComponent(out Collider fragmentCollider)) continue;
            foreach (Collider aircraftCollider in aircraftColliders)
            {
                if (aircraftCollider.attachedRigidbody == _body)
                    Physics.IgnoreCollision(fragmentCollider, aircraftCollider);
            }
        }
    }

    /// <summary>
    ///     リトライで同じ破損が続かないよう、前回のプレハブを除いて選ぶ
    /// </summary>
    private GameObject ChooseBreakupPrefab()
    {
        if (_breakupPrefabs.Length == 0) return null;
        if (_breakupPrefabs.Length == 1) return _breakupPrefabs[0];

        int lastIndex = System.Array.IndexOf(_breakupPrefabs, _lastBreakupPrefab);
        if (lastIndex < 0) return _breakupPrefabs[Random.Range(0, _breakupPrefabs.Length)];

        int index = Random.Range(0, _breakupPrefabs.Length - 1);
        if (index >= lastIndex) index++;

        return _breakupPrefabs[index];
    }

    /// <summary>
    ///     通常移動と回避を止め、地形への接触状態に応じて崩れ方を変える。
    /// </summary>
    private void StartFall(PlayerHealth player)
    {
        bool hitTerrain = player.TryGetComponent(out AircraftCollisionGuard guard) && guard.HasCrashed;
        Vector3 velocity = _body.isKinematic ? Vector3.zero : _body.linearVelocity;
        if (player.TryGetComponent(out PlayerFlightController flight))
        {
            if (_body.isKinematic) velocity = _aircraft.forward * flight.CurrentSpeed;
            flight.DisableControl = true;
            flight.enabled = false;
        }

        if (player.TryGetComponent(out PlayerEvadeController evade)) evade.enabled = false;
        if (player.TryGetComponent(out PlayerCounterGunner counter)) counter.enabled = false;
        if (player.TryGetComponent(out PlayerInputHandler input)) input.enabled = false;

        _body.isKinematic = false;
        _body.useGravity = true;
        _body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        _body.linearVelocity = hitTerrain
            ? Vector3.zero
            : Vector3.ClampMagnitude(velocity, _speedLimit) + Vector3.down * _initialDropSpeed;
        Vector3 spin = hitTerrain ? new Vector3(0.45f, 0.18f, -0.7f) : new Vector3(1.2f, 0.25f, -2.3f);
        _body.angularVelocity = _aircraft.TransformDirection(spin);
    }

    /// <summary>
    ///     墜落中のカメラに白黒と画面周辺の暗さを重ねる。
    /// </summary>
    private void StartMonochrome()
    {
        UniversalAdditionalCameraData data = _camera.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        data.volumeLayerMask |= 1 << gameObject.layer;

        var volumeObject = new GameObject("CrashMonochromeVolume");
        volumeObject.layer = gameObject.layer;
        volumeObject.transform.SetParent(transform, false);
        _volume = volumeObject.AddComponent<Volume>();
        _volume.isGlobal = true;
        _volume.priority = 1000f;
        _volume.weight = 0f;

        _profile = ScriptableObject.CreateInstance<VolumeProfile>();
        _colorAdjustments = _profile.Add<ColorAdjustments>();
        _colorAdjustments.saturation.Override(-100f);
        _colorAdjustments.postExposure.Override(0f);
        _profile.Add<Vignette>().intensity.Override(0.34f);
        _volume.sharedProfile = _profile;
    }

    /// <summary>
    ///     機体の回転からカメラを切り離し、地形を避けながら少し引いた横後方から追う。
    /// </summary>
    private void UpdateCamera(float elapsed)
    {
        float blend = Mathf.SmoothStep(0f, 1f, elapsed / _cameraBlendDuration);
        Vector3 target = _aircraft.position;
        Vector3 offset = Vector3.Lerp(_initialCameraOffset, _crashCameraOffset, blend);
        float distance = offset.magnitude;
        if (distance < 0.01f) return;

        Vector3 direction = offset / distance;
        int count = Physics.SphereCastNonAlloc(target, 0.25f, direction, _cameraHits, distance, ~0,
            QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = _cameraHits[i];
            Transform obstacle = hit.collider.transform;
            if (hit.collider.attachedRigidbody == _body || obstacle.IsChildOf(_aircraft) ||
                obstacle.IsChildOf(transform)) continue;

            distance = Mathf.Min(distance, Mathf.Max(0.3f, hit.distance - 0.1f));
        }

        Quaternion look = Quaternion.LookRotation(-direction, Vector3.up);
        _camera.transform.SetPositionAndRotation(target + direction * distance,
            Quaternion.Slerp(_initialCameraRotation, look, blend));
    }
}
