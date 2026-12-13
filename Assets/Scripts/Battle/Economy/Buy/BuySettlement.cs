using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

/// <summary>購入の支払いとカード移動（BuyFeature から分離）。</summary>
public static class BuySettlement
{
    public static void ApplyPayment(int cost, PlayerStatus buyer, PlayerStatus seller)
    {
        if (buyer == null || seller == null) return;

        int remainingCost = cost;

        if (remainingCost > 0 && buyer.currentGP > 0)
        {
            int gpPayment = Mathf.Min(remainingCost, buyer.currentGP);
            buyer.currentGP -= gpPayment;
            remainingCost -= gpPayment;
        }

        if (remainingCost > 0 && buyer.currentMP > 0)
        {
            int mpPayment = Mathf.Min(remainingCost, buyer.currentMP);
            buyer.currentMP -= mpPayment;
            remainingCost -= mpPayment;
        }

        if (remainingCost > 0 && buyer.currentHP > 0)
        {
            int hpPayment = Mathf.Min(remainingCost, buyer.currentHP);
            buyer.currentHP -= hpPayment;
            remainingCost -= hpPayment;
        }

        seller.currentGP += cost;
    }

    public static void TransferPurchasedCard(
        CardData sourceCard,
        CardDealer cardDealer,
        List<CardData> buyerHand,
        List<CardData> sellerHand,
        bool buyerIsPlayer,
        BattleManager battleManager,
        List<CardData> playerHandForUi)
    {
        if (sourceCard == null) return;

        var released = sourceCard;
        bool sellerWasPlayer = !buyerIsPlayer;
        bool removedFromSellerHand = false;

        if (sellerHand != null && sellerHand.Contains(released))
        {
            DestroyCardUiIfAny(released);
            sellerHand.Remove(released);
            removedFromSellerHand = true;
            CardSelectionManager.I?.CancelCardSelection(released);
        }

        if (cardDealer == null)
        {
            Debug.LogError("[BuySettlement] CardDealer is null; cannot complete purchase.");
            return;
        }

        var acquired = cardDealer.InstantiateCardFromTemplate(released);
        if (acquired == null)
        {
            Debug.LogError("[BuySettlement] Failed to clone purchased card.");
            return;
        }

        buyerHand?.Add(acquired);

        if (released is ScriptableObject soReleased)
            Object.Destroy(soReleased);

        var ui = cardDealer.CreateCardUIForHand(acquired);
        if (ui != null)
            _ = HandRevealPresentation.RevealCardAsync(acquired, ui, new HandRevealBatchContext(), CancellationToken.None);

        if (removedFromSellerHand && sellerWasPlayer)
        {
            CleanupPlayerHandPanelOrphans(battleManager, playerHandForUi);
            RefreshPlayerHandUiAfterAcquisition(battleManager, playerHandForUi);
        }
    }

    private static void DestroyCardUiIfAny(CardData card)
    {
        if (card?.cardUI == null) return;
        var cardUIObject = card.cardUI.gameObject;
        card.cardUI = null;
        if (cardUIObject.transform.parent != null)
            cardUIObject.transform.SetParent(null);
        Object.Destroy(cardUIObject);
    }

    private static void CleanupPlayerHandPanelOrphans(BattleManager battleManager, List<CardData> playerHand)
    {
        if (battleManager?.handPanel == null || playerHand == null) return;

        var handPanelSet = new HashSet<CardData>(playerHand);
        var toDestroy = new List<GameObject>();

        for (int i = battleManager.handPanel.childCount - 1; i >= 0; i--)
        {
            var child = battleManager.handPanel.GetChild(i);
            var childCardUI = child.GetComponent<CardUI>();
            if (childCardUI == null) continue;

            var childCardData = childCardUI.GetCardData();
            if (childCardData == null || !handPanelSet.Contains(childCardData))
                toDestroy.Add(child.gameObject);
        }

        foreach (var obj in toDestroy)
        {
            if (obj != null)
                Object.Destroy(obj);
        }

        if (battleManager.handPanel is RectTransform rectTransform)
            LayoutRebuilder.ForceRebuildLayoutImmediate(rectTransform);
    }

    private static void RefreshPlayerHandUiAfterAcquisition(BattleManager battleManager, List<CardData> playerHand)
    {
        if (BattleUIManager.I == null || battleManager == null || playerHand == null) return;

        bool isPlayerAttacker = battleManager.CurrentTurnOwner == PlayerType.Player;

        if (battleManager.CurrentState == GameState.AttackPhase && isPlayerAttacker)
            BattleUIManager.I.RefreshAttackInteractivity(playerHand, CardRules.GetAttackChoices(playerHand));
        else if (battleManager.CurrentState == GameState.DefensePhase && !isPlayerAttacker)
            battleManager.RefreshPlayerDefensePhaseInteractivity();
        else
            BattleUIManager.I.SetIntroModeUI(playerHand);
    }
}