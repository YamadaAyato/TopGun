using System.Collections;

using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
///     ステージの結果を確定し、演出の終了後に同じシーンで結果を表示する
/// </summary>
public class StageResultController : MonoBehaviour
{
    [Header("参照")]
    [SerializeField] private PlayerHealth _playerHealth;
    [SerializeField] private StageCountDownTimer _timer;
    [SerializeField] private StageGoal _goal;
    [SerializeField] private AirDefenseZone _airDefenseZone;
    [SerializeField] private TimeDilationController _timeDilation;
    [SerializeField, Tooltip("プレイヤー死亡時に結果表示の前に再生する墜落演出")]
    private AircraftCrashSequence _crashSequence;

    [SerializeField, Min(0f), Tooltip("ゴールを通過してから結果を表示するまでの時間（秒）")]
    private float _goalCoastDuration = 0.6f;

    private GameRunOutcome _pendingOutcome;
    private bool _resultStarted;
    private GameObject _resultOverlayPrefab;

    private const string RESULT_OVERLAY_RESOURCE = "MissionResultOverlay";

    private void OnEnable()
    {
        _playerHealth.OnDied += HandleDeath;
        _timer.OnTimeUp += HandleTimeUp;
        if (_airDefenseZone != null) _airDefenseZone.OnTimeExceeded += HandleAirDefenseFailure;
        if (_goal != null) _goal.OnReached += HandleGoalReached;
    }

    private void Start()
    {
        GameRunResult.Clear();
        _resultOverlayPrefab = Resources.Load<GameObject>(RESULT_OVERLAY_RESOURCE);

        // 常駐するScoreManagerも、次のプレイでは0点から始める。
        if (ScoreManager.Instance != null)
            ScoreManager.Instance.ResetScore();
    }

    private void OnDisable()
    {
        if (_playerHealth != null) _playerHealth.OnDied -= HandleDeath;
        if (_timer != null) _timer.OnTimeUp -= HandleTimeUp;
        if (_airDefenseZone != null) _airDefenseZone.OnTimeExceeded -= HandleAirDefenseFailure;
        if (_goal != null) _goal.OnReached -= HandleGoalReached;
    }

    private void LateUpdate()
    {
        if (_resultStarted || _pendingOutcome == GameRunOutcome.None) return;
        _resultStarted = true;

        // ゴールと死亡・時間切れが重なった場合は、失敗を優先する。
        GameRunOutcome outcome = _playerHealth.IsDead ? GameRunOutcome.Failure : _pendingOutcome;
        _timer.StopCountDown();
        if (_timeDilation != null) _timeDilation.Stop();
        StartCoroutine(ShowResult(outcome));
    }

    /// <summary>
    ///     死亡通知を受け、失敗の結果を保持する
    /// </summary>
    private void HandleDeath()
    {
        _pendingOutcome = GameRunOutcome.Failure;
    }

    /// <summary>
    ///     時間切れ通知を受け、失敗の結果を保持する
    /// </summary>
    private void HandleTimeUp()
    {
        _pendingOutcome = GameRunOutcome.Failure;
    }

    /// <summary>
    ///     防空圏の滞在時間超過を受け、失敗の結果を保持する
    /// </summary>
    private void HandleAirDefenseFailure()
    {
        _pendingOutcome = GameRunOutcome.Failure;
    }

    /// <summary>
    ///     対象プレイヤーのゴール通知を受け、未確定の場合に成功の結果を保持する
    /// </summary>
    /// <param name="player"> ゴールを通過したプレイヤー </param>
    private void HandleGoalReached(PlayerHealth player)
    {
        if (player != _playerHealth || player.IsDead || _resultStarted) return;

        if (_pendingOutcome == GameRunOutcome.None)
            _pendingOutcome = GameRunOutcome.Success;
    }

    /// <summary>
    ///     ゴール通過または墜落を見届けてから、飛行シーンに結果を重ねる
    /// </summary>
    private IEnumerator ShowResult(GameRunOutcome outcome)
    {
        if (outcome == GameRunOutcome.Success)
        {
            float displayTime = Time.unscaledTime + _goalCoastDuration;
            while (!_playerHealth.IsDead && Time.unscaledTime < displayTime)
            {
                yield return null;
            }
        }

        if (_playerHealth.IsDead)
        {
            outcome = GameRunOutcome.Failure;
            if (_crashSequence != null) yield return _crashSequence.Play(_playerHealth);
        }

        GameRunResult.Set(outcome, gameObject.scene.buildIndex);
        if (_resultOverlayPrefab == null)
        {
            Debug.LogError($"[{nameof(StageResultController)}] 結果表示のプレハブが見つかりません。", this);
            yield break;
        }

        // Screen Space Overlay の Canvas はシーンのルートに配置する
        GameObject overlay = Instantiate(_resultOverlayPrefab);
        SceneManager.MoveGameObjectToScene(overlay, gameObject.scene);
    }
}
