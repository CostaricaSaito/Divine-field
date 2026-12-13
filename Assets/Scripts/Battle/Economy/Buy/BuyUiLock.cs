/// <summary>購入フロー中に経済 UI やキャンセルをブロックする条件。</summary>
public static class BuyUiLock
{
    public static bool IsLockingBattleUi(BuyFeature buy, GameState currentState)
    {
        if (buy == null || !buy.IsBuyProcessActive())
            return false;

        if (buy.IsOpponentBuyActive())
            return true;

        if (!buy.IsPlayerOwnedBuyActive() || !buy.HasActiveBuyerPopup())
            return false;

        return currentState == GameState.DefensePhase
            || currentState == GameState.DefenseConfirmPhase;
    }
}