using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>「買う」セッションの開始・防御後決済・キャンセル・完全反射の引き継ぎ。</summary>
public class BuyFeature
{
    private BattleManager battleManager;
    private PlayerStatus playerStatus;
    private PlayerStatus enemyStatus;
    private List<CardData> playerHand;
    private List<CardData> cpuHand;
    private CardDealer cardDealer;

    private CardData targetBuyCard;
    private bool isBuyModeActive;
    private bool isProcessingBuy;
    private GameObject buyerPopup;

    public void Initialize(
        BattleManager battleManager,
        PlayerStatus playerStatus,
        PlayerStatus enemyStatus,
        List<CardData> playerHand,
        List<CardData> cpuHand,
        CardDealer cardDealer)
    {
        this.battleManager = battleManager;
        this.playerStatus = playerStatus;
        this.enemyStatus = enemyStatus;
        this.playerHand = playerHand;
        this.cpuHand = cpuHand;
        this.cardDealer = cardDealer;
    }

    public async Task<bool> ExecuteBuyActionAsync()
    {
        if (battleManager == null)
            return false;

        if (battleManager.CurrentState != GameState.AttackPhase
            || !battleManager.PlayerCanUseEconomicActions())
            return false;

        if (EconomicAction.I == null || !EconomicAction.I.CanBuy())
            return false;

        if (!TryPickTargetFromCpuHand(out targetBuyCard))
            return false;

        await StartBuySessionAsync(
            targetBuyCard,
            buyerIsPlayer: true,
            applyPlayerBuyCooldown: true,
            applyCpuBuyCooldown: false);

        if (battleManager.IsOnlineMatch)
            NetworkBattleBridge.SendEconomicBuy(targetBuyCard.cardName);

        battleManager.SetGameState(GameState.DefensePhase);
        return true;
    }

    public async Task<CardData> TryStartCpuBuyAsync()
    {
        if (battleManager == null || battleManager.IsOnlineMatch)
            return null;

        bool debugForceBuy = false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        debugForceBuy = EnemyCpuAttackPlanner.DebugForceNextCpuBuy;
#endif

        var economy = battleManager.EnemyCpuEconomy;
        if (economy == null || (!debugForceBuy && !economy.CanBuy))
            return null;

        if (enemyStatus == null || (!debugForceBuy && enemyStatus.currentGP < 10))
            return null;

        if (!TryPickTargetFromPlayerHand(out targetBuyCard))
            return null;

        await StartBuySessionAsync(
            targetBuyCard,
            buyerIsPlayer: false,
            applyPlayerBuyCooldown: false,
            applyCpuBuyCooldown: true);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (debugForceBuy)
            EnemyCpuAttackPlanner.ClearDebugForceNextCpuBuy();
#endif

        return EconomicActionNames.CreateBuyDummy();
    }

    public bool SetupMirroredBuy(CardData targetInDefenderHand)
    {
        if (targetInDefenderHand == null || battleManager == null)
            return false;

        targetBuyCard = targetInDefenderHand;
        isBuyModeActive = true;
        _ = ShowBuyerPopupAsync(buyerIsPlayer: false);
        battleManager.SetCurrentAttackCard(EconomicActionNames.CreateBuyDummy());
        return true;
    }

    public async Task ProcessEconomicActionAsync()
    {
        if (targetBuyCard == null)
        {
            ResetBuyProcessState();
            return;
        }

        isProcessingBuy = true;
        BattleManager.I?.UpdateTotalATKDEFDisplay();

        try
        {
            bool buyerIsPlayer = battleManager.AttackerPublic == PlayerType.Player;
            var buyer = buyerIsPlayer ? playerStatus : enemyStatus;
            var seller = buyerIsPlayer ? enemyStatus : playerStatus;
            var buyerHand = buyerIsPlayer ? playerHand : cpuHand;
            var sellerHand = buyerIsPlayer ? cpuHand : playerHand;
            int cost = targetBuyCard.cardValue;

            await BuyPurchasePresentation.PlayAfterDefenseAsync(
                buyerPopup,
                buyerIsPlayer,
                sellerHand,
                targetBuyCard,
                buyer.currentGP);

            BuySettlement.ApplyPayment(cost, buyer, seller);
            BuySettlement.TransferPurchasedCard(
                targetBuyCard,
                cardDealer,
                buyerHand,
                sellerHand,
                buyerIsPlayer,
                battleManager,
                playerHand);

            BattleUIManager.I?.UpdateStatus(playerStatus, enemyStatus);
        }
        finally
        {
            DestroyBuyerPopup();
            targetBuyCard = null;
            ResetBuyProcessState();
        }
    }

    public bool IsBuyProcessActive() => isBuyModeActive || isProcessingBuy;

    public bool IsPlayerOwnedBuyActive()
        => IsBuyProcessActive() && battleManager != null && battleManager.AttackerPublic == PlayerType.Player;

    public bool IsOpponentBuyActive()
        => IsBuyProcessActive() && battleManager != null && battleManager.AttackerPublic != PlayerType.Player;

    public bool IsLockingBattleUi()
        => battleManager != null && BuyUiLock.IsLockingBattleUi(this, battleManager.CurrentState);

    public GameObject GetActiveBuyerPopup() => buyerPopup;

    public bool HasActiveBuyerPopup() => buyerPopup != null;

    public Task ApplyReflectionFlipAsync(CancellationToken ct = default)
    {
        if (battleManager == null || !isBuyModeActive)
            return Task.CompletedTask;

        PlayerType newBuyer = battleManager.DefenderPublic;
        battleManager.SetCurrentTurnOwner(newBuyer);

        targetBuyCard = newBuyer == PlayerType.Player
            ? BuyTargetPicker.PickRandomFromHand(cpuHand)
            : BuyTargetPicker.PickRandomFromHand(playerHand);

        if (targetBuyCard == null)
        {
            AbortUnresolvedBuyPresentation();
            return Task.CompletedTask;
        }

        battleManager.SetCurrentAttackCard(EconomicActionNames.CreateBuyDummy());

        int buyerGp = newBuyer == PlayerType.Player ? playerStatus.currentGP : enemyStatus.currentGP;
        if (buyerPopup != null)
            BuyPurchasePresentation.RefreshBuyerPopupGp(buyerPopup, buyerGp);

        battleManager.UpdateTotalATKDEFDisplay();
        BattleUIManager.I?.UpdateEconomicActionButtons();
        return Task.CompletedTask;
    }

    public void AbortUnresolvedBuyPresentation()
    {
        if (!isBuyModeActive || isProcessingBuy) return;
        DestroyBuyerPopup();
        targetBuyCard = null;
        ResetBuyProcessState();
    }

    public void CancelBuy()
    {
        if (!IsBuyProcessActive()) return;
        if (IsLockingBattleUi()) return;

        DestroyBuyerPopup();
        ResetBuyProcessState();
        targetBuyCard = null;
        BattleUIManager.I?.HideAllCardDetails();

        if (battleManager != null && battleManager.CurrentState != GameState.AttackPhase)
        {
            battleManager.SetCurrentAttackCard(null);
            battleManager.SetGameState(GameState.AttackPhase);
        }

        BattleUIManager.I?.UpdateEconomicActionButtons();
    }

    public CardData GetTargetBuyCard() => targetBuyCard;

    private async Task StartBuySessionAsync(
        CardData target,
        bool buyerIsPlayer,
        bool applyPlayerBuyCooldown,
        bool applyCpuBuyCooldown)
    {
        isBuyModeActive = true;
        if (buyerIsPlayer)
            battleManager.ClearPlayerSelfAttackTargetMode();
        battleManager.UpdateTotalATKDEFDisplay();

        await ShowBuyerPopupAsync(buyerIsPlayer);
        battleManager.SetCurrentAttackCard(EconomicActionNames.CreateBuyDummy());

        if (applyPlayerBuyCooldown)
            EconomicAction.I?.SetBuyCooldown();
        if (applyCpuBuyCooldown)
            battleManager.EnemyCpuEconomy?.SetBuyCooldown();

        BattleUIManager.I?.UpdateEconomicActionButtons();
    }

    private bool TryPickTargetFromCpuHand(out CardData target)
    {
        target = null;
        if (cpuHand == null || cpuHand.Count == 0)
            return false;
        target = BuyTargetPicker.PickRandomFromHand(cpuHand);
        return target != null;
    }

    private bool TryPickTargetFromPlayerHand(out CardData target)
    {
        target = null;
        if (playerHand == null || playerHand.Count == 0)
            return false;
        target = BuyTargetPicker.PickRandomFromHand(playerHand);
        return target != null;
    }

    private async Task ShowBuyerPopupAsync(bool buyerIsPlayer)
    {
        DestroyBuyerPopup();
        int buyerGp = buyerIsPlayer ? playerStatus.currentGP : enemyStatus.currentGP;
        buyerPopup = await BuyPurchasePresentation.ShowBuyerPopupAsync(buyerIsPlayer, buyerGp);
    }

    private void DestroyBuyerPopup()
    {
        if (buyerPopup == null) return;
        Object.Destroy(buyerPopup);
        buyerPopup = null;
    }

    private void ResetBuyProcessState()
    {
        isProcessingBuy = false;
        isBuyModeActive = false;
        BattleManager.I?.UpdateTotalATKDEFDisplay();
    }
}