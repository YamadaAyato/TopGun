using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
///     リザルトの表示とステージの再挑戦、タイトルへの遷移を管理する。
/// </summary>
public class ResultScreenController : MonoBehaviour
{
    [Header("参照")]
    [SerializeField] private TMP_Text _outcomeText;
    [SerializeField] private UnityEngine.UI.Button _titleButton;
    [SerializeField] private UnityEngine.UI.Button _retryButton;

    [Header("シーン設定")]
    [SerializeField, Tooltip("タイトルへ戻る際のシーン名")] private string _titleSceneName = "Title";

    [Header("表示設定")]
    [SerializeField, Tooltip("成功時に表示する文字")] private string _successText = "ミッション成功";
    [SerializeField, Tooltip("失敗時に表示する文字")] private string _failureText = "ミッション失敗";
    [SerializeField, Tooltip("結果が未設定の場合に表示する文字")] private string _defaultText = "リザルト";
    [SerializeField, Tooltip("成功時の文字色")] private Color _successColor = new Color(0.35f, 0.9f, 0.75f);
    [SerializeField, Tooltip("失敗時の文字色")] private Color _failureColor = new Color(1f, 0.4f, 0.4f);

    private bool _isLeaving;
    private bool _canRetry;

    /// <summary>
    ///     直前に遊んだステージを初期状態から開始する。
    /// </summary>
    public void Retry()
    {
        if (_canRetry && TryBeginLeave())
            SceneLoader.LoadScene(GameRunResult.StageBuildIndex);
    }

    /// <summary>
    ///     ボタンの連打を防止し、タイトルシーンへ遷移する
    /// </summary>
    public void ReturnToTitle()
    {
        if (TryBeginLeave()) SceneLoader.LoadScene(_titleSceneName);
    }

    private void OnEnable()
    {
        _titleButton.onClick.AddListener(ReturnToTitle);
        if (_retryButton != null) _retryButton.onClick.AddListener(Retry);
    }

    private void Start()
    {
        UpdateOutcomeText();

        int stageBuildIndex = GameRunResult.StageBuildIndex;
        _canRetry = _retryButton != null && stageBuildIndex >= 0 &&
            Application.CanStreamedLevelBeLoaded(stageBuildIndex);
        if (_retryButton != null) _retryButton.gameObject.SetActive(_canRetry);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        // 成功後の操縦入力でリトライボタンが押されないよう、失敗時だけフォーカスを移す
        if (GameRunResult.Outcome == GameRunOutcome.Failure && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(_canRetry ? _retryButton.gameObject : _titleButton.gameObject);
    }

    private void OnDisable()
    {
        _titleButton.onClick.RemoveListener(ReturnToTitle);
        if (_retryButton != null) _retryButton.onClick.RemoveListener(Retry);
    }

    /// <summary>
    ///     遷移を一度だけ開始できるようにボタンを無効にする。
    /// </summary>
    private bool TryBeginLeave()
    {
        if (_isLeaving) return false;

        _isLeaving = true;
        _titleButton.interactable = false;
        if (_retryButton != null) _retryButton.interactable = false;
        return true;
    }

    /// <summary>
    ///     ゲームの結果に合わせて表示文字と色を更新する
    /// </summary>
    private void UpdateOutcomeText()
    {
        switch (GameRunResult.Outcome)
        {
            case GameRunOutcome.Success:
                _outcomeText.text = _successText;
                _outcomeText.color = _successColor;
                break;
            case GameRunOutcome.Failure:
                _outcomeText.text = _failureText;
                _outcomeText.color = _failureColor;
                break;
            default:
                _outcomeText.text = _defaultText;
                break;
        }
    }
}
