using UnityEngine;

/// <summary>
///     ジャスト回避が成功したときだけ、自機カメラの周辺ぼかしを再生する
/// </summary>
public sealed class JustEvadeBlurController : MonoBehaviour
{
    [Header("参照")]
    [SerializeField, Tooltip("省略した場合は MainCamera タグのカメラを使用する")]
    private Camera _camera;

    [Header("演出設定")]
    [SerializeField, Min(0f), Tooltip("ぼかしが強くなるまでの実時間（秒）")]
    private float _boostTime = 0.05f;
    [SerializeField, Min(0f), Tooltip("回避動作とスロー演出が両方終わってからぼかしが消えるまでの実時間（秒）")]
    private float _returnTime = 0.20f;
    [SerializeField, Range(0f, 1f), Tooltip("周辺ぼかしの最大強度")]
    private float _blurStrength = 1f;

    private static JustEvadeBlurController _activeController;
    private Camera _activeCamera;
    private PlayerEvadeController _evadeController;
    private float _startedAt;
    private float _returnStartedAt;

    /// <summary>
    ///     成功した回避の進行に合わせて周辺ぼかしを再生する
    /// </summary>
    public void Play(PlayerEvadeController evadeController)
    {
        if (!isActiveAndEnabled) return;

        _activeCamera = _camera != null ? _camera : Camera.main;
        if (_activeCamera == null) return;

        _evadeController = evadeController;
        _startedAt = Time.unscaledTime;
        _returnStartedAt = float.PositiveInfinity;
        _activeController = this;
    }

    /// <summary>
    ///     指定したカメラのぼかしを終了する
    /// </summary>
    internal static void Stop(Camera camera)
    {
        if (_activeController != null && _activeController._activeCamera == camera)
            _activeController = null;
    }

    /// <summary>
    ///     描画対象のカメラで、現在の演出強度を取得する
    /// </summary>
    internal static bool TryGetStrength(Camera camera, out float strength)
    {
        strength = 0f;
        JustEvadeBlurController controller = _activeController;
        if (controller == null || controller._activeCamera != camera) return false;

        float now = Time.unscaledTime;
        float elapsed = now - controller._startedAt;
        if (elapsed < controller._boostTime)
        {
            strength = Mathf.SmoothStep(0f, controller._blurStrength, elapsed / controller._boostTime);
            return strength > 0f;
        }

        // 回避動作とスローが終わった最初のフレームから減衰を始める
        if (float.IsPositiveInfinity(controller._returnStartedAt))
        {
            if (controller._evadeController != null && controller._evadeController.IsEvadePresentationPlaying)
            {
                strength = controller._blurStrength;
                return strength > 0f;
            }

            controller._returnStartedAt = now;
        }

        float returnElapsed = now - controller._returnStartedAt;
        if (returnElapsed >= controller._returnTime)
        {
            _activeController = null;
            return false;
        }

        strength = Mathf.SmoothStep(controller._blurStrength, 0f, returnElapsed / controller._returnTime);
        return strength > 0f;
    }

    private void OnEnable()
    {
        GameEvents.OnJustEvade += Play;
    }

    private void OnDisable()
    {
        GameEvents.OnJustEvade -= Play;
        if (_activeController == this) _activeController = null;
    }
}
