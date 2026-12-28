/// <summary>
///     自機の残りHPから低HP時の画面色を有効にするか判定する
/// </summary>
internal static class LowHealthScreenTint
{
    /// <summary>
    ///     生存している自機のHPが指定した割合以下か判定する
    /// </summary>
    /// <param name="thresholdPercent"> 最大HPを100としたときの発動閾値 </param>
    internal static bool IsActive(float thresholdPercent)
    {
        PlayerLocator locator = PlayerLocator.Instance;
        PlayerHealth playerHealth = locator != null ? locator.PlayerHealth : null;
        if (playerHealth == null || playerHealth.IsDead || playerHealth.CurrentHealth <= 0) return false;

        return playerHealth.CurrentHealth * 100f <= thresholdPercent * playerHealth.MaxHealth;
    }
}
