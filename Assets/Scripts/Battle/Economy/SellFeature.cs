using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>「売る」セッションの開始・防御後決済・キャンセル・完全反射の引き継ぎ。</summary>
public class SellFeature
{
    private BattleManager battleManager;
    private PlayerStatus playerStatus;
    private PlayerStatus enemyStatus;
    private List<CardData> playerHand;
    private List<CardData> cpuHand;
    private CardDealer cardDealer;

    private GameObject sellConfirmPopupPrefab;
    private Canvas popupCanvas;
    private SellConfirmPopup currentPopup;
    private bool isSellModeActive;
    private bool isCommitted;
    private bool isSettling;
    private CardData targetSellCard;
    private GameObject sellerPopup;

    public void Initialize(
        BattleManager battleManager,
        PlayerStatus playerStatus,
        PlayerStatus enemyStatus,
        List<CardData> playerHand,
        List<CardData> cpuHand,
        CardDealer cardDealer,
        GameObject sellConfirmPopupPrefab,
        Canvas popupCanvas,
        CardSellAnimation cardSellAnimation = null,
        HandRefillService handRefillService = null)
    {
        this.battleManager = battleManager;
        this.playerStatus = playerStatus;
        this.enemyStatus = enemyStatus;
        this.playerHand = playerHand;
        this.cpuHand = cpuHand;
        this.cardDealer = cardDealer;
        this.sellConfirmPopupPrefab = sellConfirmPopupPrefab;
        this.popupCanvas = popupCanvas;
    }

    public async Task<bool> ExecuteSellActionAsync()
    {
        if (isCommitted || isSellModeActive)
            return false;

        if (battleManager == null
            || battleManager.CurrentState != GameState.AttackPhase
            || !battleManager.PlayerCanUseEconomicActions())
        {
            return false;
        }

        if (EconomicAction.I == null || !EconomicAction.I.CanSell())
            return false;

        if (playerHand == null || playerHand.Count == 0)
            return false;

        ShowSellConfirmPopup();
        isSellModeActive = true;
        CardSelectionManager.I?.ClearAllSelections();
        BattleManager.I?.UpdateTotalATKDEFDisplay();
        BattleUIManager.I?.SetIntroModeUI(playerHand);

        await Task.CompletedTask;
        return true;
    }

    /// <summary>CPU 売却（Editor / Development のデバッグ固定時のみ）。</summary>
    public async Task<CardData> TryStartCpuSellAsync()
    {
        if (battleManager == null || battleManager.IsOnlineMatch)
            return null;

        bool debugForceSell = false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        debugForceSell = EnemyCpuAttackPlanner.DebugForceNextCpuSell;
#endif
        if (!debugForceSell)
            return null;

        if (isCommitted || isSellModeActive || isSettling)
            return null;

        if (!TryPickSellCardFromCpuHand(out var card))
            return null;

        await StartCommittedSellSessionAsync(
            card,
            sellerIsPlayer: false,
            applyPlayerSellCooldown: false,
            applyCpuSellCooldown: true);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        EnemyCpuAttackPlanner.ClearDebugForceNextCpuSell();
#endif

        return EconomicActionNames.CreateSellDummy();
    }

    public async Task ProcessEconomicActionAsync()
    {
        if (targetSellCard == null)
        {
            ResetSellProcessState();
            return;
        }

        isSettling = true;
        BattleManager.I?.UpdateTotalATKDEFDisplay();

        try
        {
            bool sellerIsPlayer = battleManager.AttackerPublic == PlayerType.Player;
            var seller = sellerIsPlayer ? playerStatus : enemyStatus;
            var buyer = sellerIsPlayer ? enemyStatus : playerStatus;
            var sellerHand = sellerIsPlayer ? playerHand : cpuHand;
            var buyerHand = sellerIsPlayer ? cpuHand : playerHand;

            await SellPresentation.PlayAfterDefenseAsync(
                sellerPopup,
                sellerIsPlayer,
                targetSellCard,
                buyer.currentGP,
                buyer.currentMP,
                buyer.currentHP);

            SellSettlement.ApplyTheft(targetSellCard.cardValue, seller, buyer);
            await ProcessCardTransferAsync(sellerHand, buyerHand);
            UpdateHandUI();
            BattleUIManager.I?.UpdateStatus(playerStatus, enemyStatus);
        }
        finally
        {
            DestroySellerPopup();
            targetSellCard = null;
            ResetSellProcessState();
        }
    }

    /// <summary>防御確定フローに入れなかった売却など、異常系でフラグだけ残ったときに呼ぶ。</summary>
    public void ForceEndSellProcessingState()
    {
        if (isSettling) return;
        if (!isCommitted && sellerPopup == null) return;
        AbortUnresolvedSellPresentation();
    }

    public bool IsCommitted() => isCommitted;

    public bool IsSellProcessActive() => isSellModeActive || isCommitted;

    public bool IsLockingBattleUi()
        => SellUiLock.IsLockingBattleUi(this);

    public GameObject GetActiveSellerPopup() => sellerPopup;

    public bool HasActiveSellerPopup() => sellerPopup != null;

    /// <summary>オンライン：相手の売却をミラー（攻撃者手札のカードを指定）。</summary>
    public async Task<bool> SetupMirroredSell(CardData soldCardInAttackerHand)
    {
        if (soldCardInAttackerHand == null || battleManager == null)
        {
            Debug.LogWarning("[SellFeature] Mirrored sell card is null");
            return false;
        }

        targetSellCard = soldCardInAttackerHand;
        isCommitted = true;
        isSellModeActive = false;
        BattleUIManager.I?.UpdateEconomicActionButtons();
        HandReloadController.I?.RefreshReloadEntryButton();

        DestroySellerPopup();
        sellerPopup = await SellPresentation.ShowSellerPopupAsync(sellerIsPlayer: false, targetSellCard);
        battleManager.SetCurrentAttackCard(EconomicActionNames.CreateSellDummy());
        BattleUIManager.I?.UpdateEconomicActionButtons();
        return true;
    }

    public bool TryApplyReflectionFlip()
    {
        if (battleManager == null || !isCommitted)
            return false;

        PlayerType newSeller = battleManager.DefenderPublic;
        battleManager.SetCurrentTurnOwner(newSeller);

        targetSellCard = newSeller == PlayerType.Player
            ? BuyTargetPicker.PickRandomFromHand(playerHand)
            : BuyTargetPicker.PickRandomFromHand(cpuHand);

        if (targetSellCard == null)
        {
            AbortUnresolvedSellPresentation();
            return false;
        }

        battleManager.SetCurrentAttackCard(EconomicActionNames.CreateSellDummy());
        if (sellerPopup != null)
            SellPresentation.RefreshSellerPopup(sellerPopup, targetSellCard);

        battleManager.UpdateTotalATKDEFDisplay();
        BattleUIManager.I?.UpdateEconomicActionButtons();
        return true;
    }

    public void AbortUnresolvedSellPresentation()
    {
        if (isSettling) return;
        if (!isCommitted && !isSellModeActive && sellerPopup == null) return;

        DestroySellerPopup();
        ClosePopup();
        targetSellCard = null;
        isSellModeActive = false;
        isCommitted = false;
        BattleManager.I?.UpdateTotalATKDEFDisplay();
        BattleUIManager.I?.UpdateEconomicActionButtons();
        HandReloadController.I?.RefreshReloadEntryButton();
        battleManager?.RefreshSummonSkillButtonInteractables();
    }

    public void OnCardSelected(CardData card)
    {
        if (!isSellModeActive || isCommitted || card == null) return;
        if (playerHand == null || !playerHand.Contains(card)) return;

        targetSellCard = card;
        currentPopup?.SetSelectedCard(card);
        SoundEffectPlayer.I?.Play("Assets/SE/カーソル移動1.mp3");
        BattleManager.I?.UpdateTotalATKDEFDisplay();
    }

    public void CancelSell()
    {
        if (!IsSellProcessActive()) return;
        if (IsLockingBattleUi()) return;

        ClosePopup();
        isSellModeActive = false;
        targetSellCard = null;
        CardSelectionManager.I?.ClearAllSelections();
        if (battleManager != null)
        {
            battleManager.SetCurrentAttackCard(null);
            if (battleManager.CurrentState != GameState.AttackPhase)
                battleManager.SetGameState(GameState.AttackPhase);
        }

        BattleManager.I?.UpdateTotalATKDEFDisplay();

        if (BattleUIManager.I != null && battleManager != null && playerHand != null)
        {
            var attackables = CardRules.GetAttackChoices(playerHand);
            BattleUIManager.I.RefreshAttackInteractivity(playerHand, attackables);
        }

        BattleUIManager.I?.UpdateEconomicActionButtons();
    }

    public CardData GetTargetSellCard() => targetSellCard;

    public bool IsSellModeActive() => isSellModeActive && !isCommitted;

    private async Task CommitSellAsync()
    {
        if (targetSellCard == null || isCommitted || battleManager == null)
            return;

        var card = targetSellCard;
        ClosePopup();
        BattleUIManager.I?.HideAllCardDetails();
        BattleUIManager.I?.ClearAllSelections();
        BattleUIManager.I?.SetHandGrayedOut(playerHand, grayedOut: true);
        BattleUIManager.I?.SetHandClickable(false);

        await StartCommittedSellSessionAsync(
            card,
            sellerIsPlayer: true,
            applyPlayerSellCooldown: true,
            applyCpuSellCooldown: false);

        if (battleManager.IsOnlineMatch)
            NetworkBattleBridge.SendEconomicSell(card.cardName);
    }

    private async Task StartCommittedSellSessionAsync(
        CardData card,
        bool sellerIsPlayer,
        bool applyPlayerSellCooldown,
        bool applyCpuSellCooldown)
    {
        if (card == null || battleManager == null || isCommitted)
            return;

        targetSellCard = card;
        isCommitted = true;
        isSellModeActive = false;

        BattleUIManager.I?.UpdateEconomicActionButtons();
        HandReloadController.I?.RefreshReloadEntryButton();
        battleManager.RefreshSummonSkillButtonInteractables();
        battleManager.UpdateTotalATKDEFDisplay();

        DestroySellerPopup();
        sellerPopup = await SellPresentation.ShowSellerPopupAsync(sellerIsPlayer, card);

        battleManager.SetCurrentAttackCard(EconomicActionNames.CreateSellDummy());

        if (applyPlayerSellCooldown)
            EconomicAction.I?.SetSellCooldown();
        if (applyCpuSellCooldown)
            battleManager.EnemyCpuEconomy?.SetSellCooldown();

        battleManager.SetGameState(GameState.DefensePhase);
    }

    private bool TryPickSellCardFromCpuHand(out CardData card)
    {
        card = null;
        if (cpuHand == null || cpuHand.Count == 0)
            return false;
        card = BuyTargetPicker.PickRandomFromHand(cpuHand);
        return card != null;
    }

    private async Task ProcessCardTransferAsync(List<CardData> sellerHand, List<CardData> buyerHand)
    {
        if (targetSellCard == null) return;

        if (targetSellCard.cardUI != null)
        {
            var cardUIObject = targetSellCard.cardUI.gameObject;
            targetSellCard.cardUI = null;

            if (cardUIObject.transform.parent != null)
                cardUIObject.transform.SetParent(null);
            UnityEngine.Object.Destroy(cardUIObject);
            await Task.Delay(10);
        }

        if (sellerHand != null && sellerHand.Contains(targetSellCard))
            sellerHand.Remove(targetSellCard);

        if (buyerHand != null)
        {
            buyerHand.Add(targetSellCard);
            cardDealer?.CreateCardUIForHand(targetSellCard);
        }

        CleanupHandPanel();
        await Task.CompletedTask;
    }

    private void CleanupHandPanel()
    {
        if (battleManager?.handPanel == null || playerHand == null) return;

        var handPanelSet = new HashSet<CardData>(playerHand);
        var toDestroy = new List<GameObject>();

        for (int i = battleManager.handPanel.childCount - 1; i >= 0; i--)
        {
            var child = battleManager.handPanel.GetChild(i);
            var childCardUI = child.GetComponent<CardUI>();
            if (childCardUI != null)
            {
                var childCardData = childCardUI.GetCardData();
                if (childCardData == null || !handPanelSet.Contains(childCardData))
                    toDestroy.Add(child.gameObject);
            }
        }

        foreach (var obj in toDestroy)
        {
            if (obj != null) UnityEngine.Object.Destroy(obj);
        }

        if (battleManager.handPanel is RectTransform rectTransform)
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(rectTransform);
    }

    private void UpdateHandUI()
    {
        if (BattleUIManager.I == null || battleManager == null) return;

        var currentTurnOwner = battleManager.CurrentTurnOwner;
        var isPlayerAttacker = currentTurnOwner == PlayerType.Player;
        var isPlayerDefender = currentTurnOwner != PlayerType.Player;

        if (battleManager.CurrentState == GameState.AttackPhase && isPlayerAttacker)
        {
            BattleUIManager.I.RefreshAttackInteractivity(playerHand, CardRules.GetAttackChoices(playerHand));
        }
        else if (battleManager.CurrentState == GameState.DefensePhase && isPlayerDefender)
        {
            battleManager.RefreshPlayerDefensePhaseInteractivity();
        }
        else
        {
            BattleUIManager.I.SetIntroModeUI(playerHand);
        }
    }

    private void ShowSellConfirmPopup()
    {
        if (sellConfirmPopupPrefab == null || popupCanvas == null)
        {
            Debug.LogError("[SellFeature] Sell confirm popup prefab or canvas is null");
            return;
        }

        battleManager?.ClearPlayerSelfAttackTargetMode();

        if (currentPopup != null)
        {
            UnityEngine.Object.Destroy(currentPopup.gameObject);
            currentPopup = null;
        }

        var popupObj = UnityEngine.Object.Instantiate(sellConfirmPopupPrefab, popupCanvas.transform);
        currentPopup = popupObj.GetComponent<SellConfirmPopup>();

        if (currentPopup == null)
        {
            Debug.LogError("[SellFeature] SellConfirmPopup component is missing");
            UnityEngine.Object.Destroy(popupObj);
            return;
        }

        popupObj.SetActive(true);
        var popupRect = popupObj.GetComponent<RectTransform>();
        if (popupRect != null)
            popupRect.localScale = Vector3.one;

        currentPopup.Setup(OnConfirmSell, OnCancelSell);
    }

    private async void OnConfirmSell()
    {
        try
        {
            await CommitSellAsync();
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            if (!isSettling)
                AbortUnresolvedSellPresentation();
        }
    }

    private void OnCancelSell()
    {
        if (isCommitted) return;
        CancelSell();
    }

    private void ClosePopup()
    {
        if (currentPopup == null) return;
        var popup = currentPopup;
        currentPopup = null;
        UnityEngine.Object.Destroy(popup.gameObject);
    }

    private void DestroySellerPopup()
    {
        if (sellerPopup == null) return;
        UnityEngine.Object.Destroy(sellerPopup);
        sellerPopup = null;
    }

    private void ResetSellProcessState()
    {
        isSettling = false;
        isCommitted = false;
        isSellModeActive = false;
        BattleManager.I?.UpdateTotalATKDEFDisplay();
        BattleUIManager.I?.UpdateEconomicActionButtons();
        HandReloadController.I?.RefreshReloadEntryButton();
        battleManager?.RefreshSummonSkillButtonInteractables();
    }
}
