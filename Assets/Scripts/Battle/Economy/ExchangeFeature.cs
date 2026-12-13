using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// 「両替」機能を管理するクラス
///
/// 【役割】
/// - 両替ポップアップの表示・制御
/// - HP を対価として MP/GP を変換する処理
/// - 確定後の演出（ExchangeConfirmPopUP）
/// - クールダウン設定とターン終了への移行
/// </summary>
public class ExchangeFeature : MonoBehaviour
{
    // ===== 参照 =====
    private BattleManager battleManager;
    private PlayerStatus playerStatus;
    private GameObject exchangePopupPrefab;
    private GameObject exchangeConfirmPopupPrefab;
    private Canvas popupCanvas;

    // ===== 状態 =====
    private bool isExchangeProcessActive = false;
    private GameObject currentPopupInstance;
    private ExchangePopupUI currentPopupUI;

    // ===== 初期化 =====

    public void Initialize(
        BattleManager battleManager,
        PlayerStatus playerStatus,
        GameObject exchangePopupPrefab,
        GameObject exchangeConfirmPopupPrefab,
        Canvas popupCanvas)
    {
        this.battleManager = battleManager;
        this.playerStatus = playerStatus;
        this.exchangePopupPrefab = exchangePopupPrefab;
        this.exchangeConfirmPopupPrefab = exchangeConfirmPopupPrefab;
        this.popupCanvas = popupCanvas;
    }

    // ===== メインフロー =====

    public async Task ExecuteExchangeActionAsync()
    {
        if (isExchangeProcessActive)
        {
            CancelIfActive();
            return;
        }

        if (battleManager == null
            || battleManager.CurrentState != GameState.AttackPhase
            || !battleManager.PlayerCanUseEconomicActions())
        {
            Debug.LogWarning("[ExchangeFeature] 両替アクションは AttackSelect 中のみ実行できます");
            return;
        }

        if (EconomicAction.I == null || !EconomicAction.I.CanExchange())
        {
            Debug.LogWarning("[ExchangeFeature] 両替アクションはクールダウン中です");
            return;
        }

        if (exchangePopupPrefab == null)
        {
            Debug.LogError("[ExchangeFeature] exchangePopupPrefab が設定されていません");
            return;
        }

        isExchangeProcessActive = true;
        bool restoreAttackSelectUi = false;
        Debug.Log("[ExchangeFeature] 両替アクション開始");

        try
        {
            currentPopupUI = OpenExchangePopup();
            if (currentPopupUI == null)
            {
                restoreAttackSelectUi = true;
                return;
            }

            LockPlayerOperationsForExchange();

            int beforeHP = playerStatus.currentHP;
            int beforeMP = playerStatus.currentMP;
            int beforeGP = playerStatus.currentGP;

            bool confirmed = await currentPopupUI.WaitForDecisionAsync();

            int afterHP = currentPopupUI.GetResultHP();
            int afterMP = currentPopupUI.GetResultMP();
            int afterGP = currentPopupUI.GetResultGP();

            ClosePopup();
            currentPopupUI = null;
            RefreshLockedPlayerOperations();

            if (!confirmed)
            {
                Debug.Log("[ExchangeFeature] 両替キャンセル");
                SoundEffectPlayer.I?.Play("Assets/SE/キャンセル4.mp3");
                restoreAttackSelectUi = true;
                return;
            }

            // Online: send as soon as confirmed so the peer can start the same presentation.
            if (battleManager.IsOnlineMatch)
                NetworkBattleBridge.SendEconomicExchange(beforeHP, beforeMP, beforeGP, afterHP, afterMP, afterGP);

            if (beforeHP == afterHP && beforeMP == afterMP && beforeGP == afterGP)
            {
                Debug.Log("[ExchangeFeature] 両替：変化なし、ターン終了へ");
                FinishExchangeAction();
                return;
            }

            await ExchangeConfirmPresentation.PlayAsync(
                Side.Player,
                beforeHP, beforeMP, beforeGP,
                afterHP, afterMP, afterGP,
                playerStatus,
                CancellationToken.None);

            Debug.Log($"[ExchangeFeature] 両替確定: HP {beforeHP}→{playerStatus.currentHP}, MP {beforeMP}→{playerStatus.currentMP}, GP {beforeGP}→{playerStatus.currentGP}");

            BattleUIManager.I?.UpdateStatus(playerStatus, BattleManager.I?.GetEnemyStatus());

            if (playerStatus.currentHP <= 0)
            {
                Debug.Log("[ExchangeFeature] 両替により HP が 0 になりました。敗北処理へ");
                if (battleManager != null)
                {
                    bool ended = await battleManager.TryHandleDeathIfAnyAsync();
                    if (ended) return;
                }
                return;
            }

            FinishExchangeAction();
        }
        finally
        {
            isExchangeProcessActive = false;
            if (restoreAttackSelectUi)
                RestoreAttackSelectOperations();
        }
    }

    // ===== ポップアップ制御 =====

    private ExchangePopupUI OpenExchangePopup()
    {
        Transform parent = popupCanvas != null ? popupCanvas.transform : transform;
        currentPopupInstance = Instantiate(exchangePopupPrefab, parent);

        var popupUI = currentPopupInstance.GetComponent<ExchangePopupUI>();
        if (popupUI == null)
        {
            Debug.LogError("[ExchangeFeature] ExchangePopupUI コンポーネントが見つかりません");
            Destroy(currentPopupInstance);
            currentPopupInstance = null;
            return null;
        }

        popupUI.Setup(playerStatus);
        Debug.Log("[ExchangeFeature] 両替ポップアップを表示しました");
        return popupUI;
    }

    private void ClosePopup()
    {
        if (currentPopupInstance != null)
        {
            Destroy(currentPopupInstance);
            currentPopupInstance = null;
        }
    }

    public void CancelIfActive()
    {
        if (!isExchangeProcessActive || currentPopupUI == null) return;
        Debug.Log("[ExchangeFeature] 両替ボタン再押下によりキャンセル");
        currentPopupUI.ForceCancel();
    }

    // ===== 操作ロック =====

    private void LockPlayerOperationsForExchange()
    {
        battleManager?.ClearPlayerSelfAttackTargetMode();
        BattleUIManager.I?.ClearAllSelections();
        BattleUIManager.I?.HideAllCardDetails();
        RefreshLockedPlayerOperations();
    }

    private void RefreshLockedPlayerOperations()
    {
        BattleUIManager.I?.SetHandClickable(false);
        BattleUIManager.I?.RefreshMagicCardInteractivity(battleManager != null ? battleManager.playerHand : null);
        BattleUIManager.I?.RefreshUseButton();
        BattleUIManager.I?.UpdateEconomicActionButtons();
        HandReloadController.I?.RefreshReloadEntryButton();
        battleManager?.RefreshSummonSkillButtonInteractables();
    }

    private void RestoreAttackSelectOperations()
    {
        if (battleManager == null) return;
        BattleUIManager.I?.SetHandClickable(true);
        battleManager.RefreshUIFromHandReloadClose();
    }

    // ===== ターン終了 =====

    private void FinishExchangeAction()
    {
        EconomicAction.I?.SetExchangeCooldown();
        BattleUIManager.I?.UpdateEconomicActionButtons();
        Debug.Log("[ExchangeFeature] 両替完了。ターン終了へ移行します");
        battleManager.SetGameState(GameState.CombatResolvePhase);
    }

    public bool IsExchangeProcessActive() => isExchangeProcessActive;

    public bool IsExchangePopupOpen() => isExchangeProcessActive && currentPopupUI != null;
}
