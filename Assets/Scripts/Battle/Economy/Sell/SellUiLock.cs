/// <summary>売却演出中に経済 UI やキャンセルをブロックする条件。</summary>
public static class SellUiLock
{
    public static bool IsLockingBattleUi(SellFeature sell)
    {
        if (sell == null || !sell.IsCommitted())
            return false;

        // Selection (confirm popup) stays cancellable. Once the sell is committed,
        // the CardDisplay popup and the following defense must not be dismissed.
        return true;
    }
}
