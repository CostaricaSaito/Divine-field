/// <summary>手札抽選・演出用のカードレア度。</summary>
public enum CardRarity
{
    Common = 0,
    Uncommon = 1,
    Rare = 2,
    SuperRare = 3,
    UltraRare = 4,
}

public static class CardRarityExtensions
{
    /// <summary>裏面虹・レアSE 等、従来 isRare 相当の演出対象か。</summary>
    public static bool HasPremiumHandPresentation(this CardData card) =>
        card != null && card.rarity >= CardRarity.SuperRare;

    /// <summary>
    /// 手札裏面の虹枠を付けるか。
    /// 通常ドローは劣勢時 SR+ を伏せる。一括差し替え（現実改変・リロード等）は <paramref name="showWhenDisadvantaged"/> で虹を出す。
    /// </summary>
    public static bool ShouldShowPremiumHandBackRainbow(
        CardData card,
        PlayerType drawerSide = PlayerType.Player,
        bool showWhenDisadvantaged = false)
    {
        if (card == null || !card.HasPremiumHandPresentation()) return false;
        if (showWhenDisadvantaged) return true;
        if (drawerSide == PlayerType.Player && BattleManager.I != null
            && DisadvantageRules.IsDisadvantaged(BattleManager.I.GetPlayerStatus()))
            return false;
        return true;
    }
}
