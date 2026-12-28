using Unity.Cinemachine;
using UnityEngine;

/// <summary>
///     右下カメラで反撃弾を追い、命中後は着弾地点を映す
/// </summary>
public class BulletCameraController : MonoBehaviour
{
    [Header("参照")]
    [SerializeField] private Camera _bulletCamera;
    [SerializeField] private CinemachineCamera _cinemachineCamera;
    [SerializeField] private GameObject _root;

    [Header("着弾演出")]
    [SerializeField, Min(0f), Tooltip("追跡中の弾が命中せず消えたときに表示を残す実時間（秒）")]
    private float _holdSeconds;
    [SerializeField, Min(0f), Tooltip("着弾地点を表示する実時間の下限（秒）")]
    private float _impactHoldSeconds = 0.9f;
    [SerializeField, Min(0f), Tooltip("スロー中でも爆発を見せるために確保するゲーム時間（秒）")]
    private float _impactExplosionSeconds = 0.55f;
    [SerializeField, Min(1f), Tooltip("着弾地点を映すカメラの基本距離")]
    private float _impactDistance = 14f;

    private ViewState _viewState;
    private ImpactKind _shownImpact;
    private Transform _currentTarget;
    private int _volleySequence;
    private int _activeVolley;
    private float _closeAfterUnscaledTime;
    private float _closeAfterGameTime;

    /// <summary>
    ///     カメラを閉じ、現在の一斉発射の命中通知を無効にする
    /// </summary>
    public void Hide()
    {
        _activeVolley = 0;
        _shownImpact = ImpactKind.None;
        CloseWindow();
    }

    /// <summary>
    ///     直前の追跡を切り上げて、新しい一斉発射の命中を受け付ける
    /// </summary>
    internal int BeginVolley()
    {
        Hide();
        _activeVolley = ++_volleySequence;
        return _activeVolley;
    }

    /// <summary>
    ///     一斉発射の最初の弾を右下カメラで追う
    /// </summary>
    internal void FollowMissile(Transform missile)
    {
        _currentTarget = missile;
        _cinemachineCamera.Follow = missile;
        _cinemachineCamera.LookAt = missile;
        _cinemachineCamera.PreviousStateIsValid = false;

        _viewState = ViewState.Tracking;
        SetWindowVisible(true);
    }

    /// <summary>
    ///     表示対象の一斉発射が命中したら、弾の代わりに着弾点と爆発を映す
    /// </summary>
    /// <param name="volley"> 命中した弾が属する一斉発射の番号 </param>
    /// <param name="impactPoint"> 弾が敵に触れた位置 </param>
    /// <param name="explosionCenter"> 撃墜爆発の中心。通常命中なら着弾点 </param>
    /// <param name="flightDirection"> 着弾直前に弾が進んでいた向き </param>
    /// <param name="destroyed"> 撃墜が成立したか </param>
    internal void ShowImpact(int volley, Vector3 impactPoint, Vector3 explosionCenter, Vector3 flightDirection, bool destroyed)
    {
        if (!isActiveAndEnabled || volley == 0 || volley != _activeVolley) return;

        ImpactKind impact = destroyed ? ImpactKind.Kill : ImpactKind.Hit;
        if (_shownImpact >= impact) return;

        // 最初の命中で切り替え、後続弾が撃墜したときだけ大きな爆発へ構図を更新する
        _shownImpact = impact;
        _viewState = ViewState.Impact;
        _currentTarget = null;
        _cinemachineCamera.Follow = null;
        _cinemachineCamera.LookAt = null;

        Vector3 focus = Vector3.Lerp(impactPoint, explosionCenter, 0.45f);
        Vector3 cameraPosition = GetImpactCameraPosition(impactPoint, focus, flightDirection);
        _cinemachineCamera.ForceCameraPosition(cameraPosition, Quaternion.LookRotation(focus - cameraPosition, Vector3.up));
        SetWindowVisible(true);

        _closeAfterUnscaledTime = Time.unscaledTime + _impactHoldSeconds;
        _closeAfterGameTime = Time.time + _impactExplosionSeconds;
    }

    private void Awake()
    {
        Hide();
    }

    private void OnDisable()
    {
        Hide();
    }

    private void LateUpdate()
    {
        switch (_viewState)
        {
            case ViewState.Tracking when _currentTarget == null || !_currentTarget.gameObject.activeInHierarchy:
                _viewState = ViewState.MissHold;
                _closeAfterUnscaledTime = Time.unscaledTime + _holdSeconds;
                break;
            case ViewState.MissHold when Time.unscaledTime >= _closeAfterUnscaledTime:
            case ViewState.Impact when Time.unscaledTime >= _closeAfterUnscaledTime && Time.time >= _closeAfterGameTime:
                CloseWindow();
                break;
        }
    }

    /// <summary>
    ///     弾が来た側から高めに構え、地形に遮られたら見通せる位置へ寄せる
    /// </summary>
    private Vector3 GetImpactCameraPosition(Vector3 impactPoint, Vector3 focus, Vector3 flightDirection)
    {
        Vector3 back = Vector3.ProjectOnPlane(-flightDirection, Vector3.up).normalized;
        if (back == Vector3.zero) back = Vector3.back;

        float distance = _impactDistance + Vector3.Distance(impactPoint, focus);
        Vector3 side = Vector3.Cross(Vector3.up, back);
        Vector3 desired = focus + (back + side * 0.3f + Vector3.up * 0.7f).normalized * distance;

        // 着弾面から弾が来た側に少し離れて、カメラまでの視界を確認する
        Vector3 rayOrigin = impactPoint - flightDirection * 0.25f;
        Vector3 ray = desired - rayOrigin;
        if (Physics.Raycast(rayOrigin, ray.normalized, out RaycastHit obstacle, ray.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            desired = focus + (back * 0.45f + Vector3.up).normalized * distance;
            ray = desired - rayOrigin;
            if (Physics.Raycast(rayOrigin, ray.normalized, out obstacle, ray.magnitude,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                desired = rayOrigin + ray.normalized * Mathf.Max(0.05f, obstacle.distance - 0.25f);
            }
        }

        return desired;
    }

    /// <summary>
    ///     弾の追跡を終了して右下カメラを閉じる
    /// </summary>
    private void CloseWindow()
    {
        _viewState = ViewState.Hidden;
        _currentTarget = null;
        if (_cinemachineCamera != null)
        {
            _cinemachineCamera.Follow = null;
            _cinemachineCamera.LookAt = null;
        }

        SetWindowVisible(false);
    }

    /// <summary>
    ///     右下の表示枠と出力カメラを切り替える
    /// </summary>
    private void SetWindowVisible(bool visible)
    {
        if (_root != null) _root.SetActive(visible);
        if (_bulletCamera != null) _bulletCamera.enabled = visible;
    }

    private enum ViewState
    {
        Hidden,
        Tracking,
        MissHold,
        Impact
    }

    private enum ImpactKind
    {
        None,
        Hit,
        Kill
    }
}
