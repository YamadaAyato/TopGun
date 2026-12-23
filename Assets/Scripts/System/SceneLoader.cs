using UnityEngine.SceneManagement;

/// <summary>
///     SceneLoadをするクラス
/// </summary>
public static class SceneLoader
{
    /// <summary>
    ///     シーンをロードする
    /// </summary>
    /// <param name="sceneName">シーンの名前</param>
    public static void LoadScene(string sceneName)
    {
        SceneManager.LoadScene(sceneName);
    }

    /// <summary>
    ///     ビルド設定の番号からシーンをロードする。
    /// </summary>
    public static void LoadScene(int buildIndex)
    {
        SceneManager.LoadScene(buildIndex);
    }
}
