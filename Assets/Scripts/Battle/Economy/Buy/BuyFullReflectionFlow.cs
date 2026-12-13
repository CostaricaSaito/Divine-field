using System.Threading;
using System.Threading.Tasks;

/// <summary>購入の完全反射（アルティメットミラー等）演出と、反射側への購入セッション引き継ぎ。</summary>
public static class BuyFullReflectionFlow
{
    public const float BuyerPopupSlideSeconds = 0.5f;

    public static Task RunPlayerDefenseReflectAsync(BattleManager bm, CancellationToken ct)
        => bm == null ? Task.CompletedTask : RunReflectCoreAsync(bm, bm.GetPlayerStatus(), ct);

    public static async Task RunEnemyDefenseReflectAsync(BattleManager bm, CancellationToken ct)
    {
        if (bm == null) return;

        var enemyAi = bm.GetEnemyAI();
        if (enemyAi?.LastDefenseSelection != null)
        {
            foreach (var card in enemyAi.LastDefenseSelection)
                CommitEnemyDefenseCardIfNeeded(bm, card);
        }

        await RunReflectCoreAsync(bm, bm.GetEnemyStatus(), ct);
    }

    private static async Task RunReflectCoreAsync(BattleManager bm, PlayerStatus reflectingDefender, CancellationToken ct)
    {
        var buy = bm.BuyFeatureInternal;
        if (buy == null || !buy.IsBuyProcessActive())
            return;

        Side slideTarget = bm.DefenderPublic == PlayerType.Player ? Side.Player : Side.Enemy;

        await PlayReflectPresentationAsync(reflectingDefender, ct);

        var popup = buy.GetActiveBuyerPopup();
        if (popup != null)
        {
            await BuyPurchasePresentation.SlideBuyerPopupToSideAsync(
                popup, slideTarget, BuyerPopupSlideSeconds, ct);
        }

        await buy.ApplyReflectionFlipAsync(ct);
        FinishHandoffToReflectedBuy(bm);
    }

    private static async Task PlayReflectPresentationAsync(PlayerStatus reflectingDefender, CancellationToken ct)
    {
        BattleUIManager.I?.PlayDramaticScreenShake();
        BattleUIManager.I?.PlayFullscreenWhiteFlashMs(50f);
        SoundEffectCatalogSO.Get()?.PlayBuyReflect();

        float fade = 0f;
        if (reflectingDefender != null && BattleUIManager.I != null)
            fade = BattleUIManager.I.ShowStyledMessagePopup(reflectingDefender, MessagePopupKind.BuyReflected);

        if (fade > 0f)
            await MessagePopup.WaitAfterPopupLifetimeAsync(fade, ct);
        else
            await Task.Delay(400, ct);
    }

    private static void CommitEnemyDefenseCardIfNeeded(BattleManager bm, CardData card)
    {
        if (bm == null || card == null || bm.cpuHand == null || !bm.cpuHand.Contains(card))
            return;
        bm.HandRefill?.CommitEnemyHandCardUse(card, bm.cpuHand);
        bm.battleProcessor?.UseCard(card, bm.cpuHand);
    }

    private static void FinishHandoffToReflectedBuy(BattleManager bm)
    {
        BattleUIManager.I?.HideAllCardDetails();
        BattleUIManager.I?.ClearAllSelections();
        bm.ClearIncomingAttackElementOverrides();
        bm.UpdateTotalATKDEFDisplay();
        BattleUIManager.I?.UpdateEconomicActionButtons();
        bm.ReenterDefensePhaseForBuyReflect();
    }
}