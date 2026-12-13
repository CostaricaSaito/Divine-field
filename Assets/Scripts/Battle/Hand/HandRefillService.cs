using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

// 裏向きの「使用済み」カードをTurnEndで新カードに置き換えまで一括管理
public partial class HandRefillService : MonoBehaviour
{
    [Header("依存関係（必須）")]
    [SerializeField] private Transform handPanel;
    [SerializeField] private GameObject cardUIPrefab;
    [SerializeField] private Sprite cardBackSprite;
    [SerializeField] private CardDealer cardDealer;

    // 裏向きスロット（プレイヤーのUI表示用）
    private struct BackSlot { public int index; public CardUI ui; public CardData usedCard; }
    private readonly List<BackSlot> _playerBackSlotsThisTurn = new();

    // 敵：使用直後に差し替えたがターンエンド表向け待ち相当のインスタンス ID
    private readonly HashSet<int> _enemyPendingRevealInstanceIds = new();

    // 敵の使用済みカードを記録（二重記録防止・旧参照向け）
    private readonly List<CardData> _enemyUsedCardsThisTurn = new();

    /// <summary>同一ターン内に NPC が既に使用した手札か（cardUI が無い敵手札向け）。</summary>
    public bool IsEnemyCardUsedThisTurn(CardData card)
    {
        if (card == null) return false;
        int id = card.GetInstanceID();
        if (_enemyPendingRevealInstanceIds.Contains(id))
            return true;
        for (int i = 0; i < _enemyUsedCardsThisTurn.Count; i++)
        {
            var c = _enemyUsedCardsThisTurn[i];
            if (c != null && c.GetInstanceID() == id)
                return true;
        }
        return false;
    }

    /// <summary>同一ターン内にプレイヤーが既に使用した手札か（裏向きスロット記録）。</summary>
    public bool IsPlayerCardUsedThisTurn(CardData card)
    {
        if (card == null) return false;
        int id = card.GetInstanceID();
        for (int i = 0; i < _playerBackSlotsThisTurn.Count; i++)
        {
            var used = _playerBackSlotsThisTurn[i].usedCard;
            if (used != null && used.GetInstanceID() == id)
                return true;
        }

        return IsPlayerSlotIndexPendingReveal(FindPlayerHandIndex(card));
    }

    /// <summary>ターンエンド表向け待ちのプレイヤー手札スロット（UI インデックス）。</summary>
    public bool IsPlayerSlotIndexPendingReveal(int handIndex)
    {
        if (handIndex < 0) return false;
        for (int i = 0; i < _playerBackSlotsThisTurn.Count; i++)
        {
            if (_playerBackSlotsThisTurn[i].index == handIndex)
                return true;
        }

        return false;
    }

    private int FindPlayerHandIndex(CardData card)
    {
        if (card == null || BattleManager.I?.playerHand == null) return -1;
        var hand = BattleManager.I.playerHand;
        for (int i = 0; i < hand.Count; i++)
        {
            if (hand[i] == card) return i;
        }

        return -1;
    }

    // ---- 設定（インスペクターから、または手動） ----
    public void Initialize(Transform handPanel, GameObject cardUIPrefab, Sprite back, CardDealer dealer)
    {
        this.handPanel = handPanel;
        this.cardUIPrefab = cardUIPrefab;
        this.cardBackSprite = back;
        this.cardDealer = dealer;
    }

    private void Awake()
    {
        if (cardDealer == null) Debug.LogError("[HandRefillService] cardDealer is null");
        // 初期化チェックはこのまま
    }

    /// <summary>
    /// プレイヤー手札使用の単一入口：裏向き化と同時に次カードへ差し替え（表向けはターンエンド）。
    /// </summary>
    public void CommitPlayerHandCardUse(CardData usedCard, List<CardData> playerHand)
    {
        if (usedCard == null || playerHand == null) return;

        int siblingIndex = usedCard.cardUI != null
            ? usedCard.cardUI.transform.GetSiblingIndex()
            : playerHand.IndexOf(usedCard);
        if (siblingIndex < 0)
        {
            Debug.LogWarning($"[HandRefillService] CommitPlayerHandCardUse: slot not found ({usedCard.cardName})");
            return;
        }

        CommitPlayerHandCardUseAtSlot(siblingIndex, usedCard, playerHand);
    }

    /// <summary>レガシー互換。<see cref="CommitPlayerHandCardUse"/> を推奨。</summary>
    public void RecordPlayerUseSlot(int siblingIndex)
    {
        if (siblingIndex < 0 || handPanel == null) return;
        var existingUI = handPanel.GetChild(siblingIndex)?.GetComponent<CardUI>();
        var usedCard = existingUI?.GetCardData();
        var hand = BattleManager.I?.playerHand;
        if (usedCard != null && hand != null)
            CommitPlayerHandCardUseAtSlot(siblingIndex, usedCard, hand);
    }

    private void CommitPlayerHandCardUseAtSlot(int siblingIndex, CardData usedCard, List<CardData> playerHand)
    {
        if (usedCard == null || playerHand == null) return;

        for (int i = 0; i < _playerBackSlotsThisTurn.Count; i++)
        {
            if (_playerBackSlotsThisTurn[i].index == siblingIndex)
            {
                Debug.LogWarning($"[HandRefillService] CommitPlayerHandCardUse: slot {siblingIndex} already committed");
                return;
            }
        }

        CardUI existingUI = usedCard.cardUI;
        if (existingUI == null && handPanel != null && siblingIndex < handPanel.childCount)
            existingUI = handPanel.GetChild(siblingIndex)?.GetComponent<CardUI>();

        if (existingUI == null)
        {
            Debug.LogWarning($"[HandRefillService] CommitPlayerHandCardUse: UI missing (slot {siblingIndex})");
            return;
        }

        if (!TryReplacePlayerHandSlotImmediate(siblingIndex, usedCard, existingUI, playerHand, out var newCard))
            return;

        _playerBackSlotsThisTurn.Add(new BackSlot
        {
            index = siblingIndex,
            ui = existingUI,
            usedCard = usedCard,
        });

        if (!HandSortCoordinator.IsBatchSuppressActive)
            HandSortCoordinator.I?.ScheduleSortAfterFaceDownUse();
    }

    /// <summary>敵手札使用：データ差し替えを使用確定時に行う（UI なし）。</summary>
    public void CommitEnemyHandCardUse(CardData usedCard, List<CardData> enemyHand)
    {
        if (usedCard == null || enemyHand == null) return;

        int id = usedCard.GetInstanceID();
        for (int i = 0; i < _enemyUsedCardsThisTurn.Count; i++)
        {
            var c = _enemyUsedCardsThisTurn[i];
            if (c != null && c.GetInstanceID() == id)
                return;
        }

        int index = enemyHand.IndexOf(usedCard);
        if (index < 0)
        {
            Debug.LogWarning($"[HandRefillService] CommitEnemyHandCardUse: card not in hand ({usedCard.cardName})");
            return;
        }

        var newCard = DrawRandomCard(PlayerType.Enemy);
        if (newCard == null)
        {
            Debug.LogWarning($"[HandRefillService] CommitEnemyHandCardUse: draw failed ({usedCard.cardName})");
            return;
        }

        enemyHand[index] = newCard;
        _enemyUsedCardsThisTurn.Add(usedCard);
        _enemyPendingRevealInstanceIds.Add(newCard.GetInstanceID());
        Debug.Log($"[HandRefillService] 敵手札使用+即補充: {usedCard.cardName} → {newCard.cardName} (index={index})");
    }

    /// <summary>レガシー互換。<see cref="CommitEnemyHandCardUse"/> を推奨。</summary>
    public void RecordEnemyUse(CardData usedCard)
    {
        var hand = BattleManager.I?.cpuHand;
        if (hand != null)
            CommitEnemyHandCardUse(usedCard, hand);
    }

    /// <summary>
    /// TurnEnd 介入で手札から破棄する前に呼ぶ。補充待ちリストと手札を同期し、通常の Refill と同様に置換する。
    /// （介入で先に Remove すると IndexOf 失敗・UI 不整合になる）
    /// </summary>
    public async Task FinalizeInterventionDiscardedCardAsync(
        CardData source,
        PlayerType interventionOwner,
        List<CardData> playerHand,
        List<CardData> enemyHand,
        CancellationToken ct)
    {
        if (source == null) return;

        if (interventionOwner == PlayerType.Player)
        {
            if (playerHand == null || !playerHand.Contains(source)) return;

            for (int i = 0; i < _playerBackSlotsThisTurn.Count; i++)
            {
                var slot = _playerBackSlotsThisTurn[i];
                bool slotMatchesSource = slot.usedCard != null
                                         && slot.usedCard.GetInstanceID() == source.GetInstanceID();
                bool handMatchesSource = slot.index >= 0
                                         && slot.index < playerHand.Count
                                         && playerHand[slot.index] == source;
                if (!slotMatchesSource && !handMatchesSource)
                    continue;

                await InterventionReplacePendingBackSlotAsync(slot, source, playerHand, ct);
                _playerBackSlotsThisTurn.RemoveAt(i);
                return;
            }

            int idx = playerHand.IndexOf(source);
            if (idx >= 0)
                await InterventionReplaceFaceUpPlayerSlotAsync(idx, source, playerHand, ct);

            if (playerHand.Contains(source))
                playerHand.Remove(source);
            DestroyCardDataInstance(source);
        }
        else
        {
            if (enemyHand == null || !enemyHand.Contains(source)) return;

            int sourceId = source.GetInstanceID();
            _enemyUsedCardsThisTurn.RemoveAll(c => c != null && c.GetInstanceID() == sourceId);
            _enemyPendingRevealInstanceIds.Remove(sourceId);

            int idx = enemyHand.IndexOf(source);
            if (idx >= 0)
            {
                var newCard = DrawRandomCard(PlayerType.Enemy);
                if (newCard != null)
                {
                    enemyHand[idx] = newCard;
                    _enemyPendingRevealInstanceIds.Add(newCard.GetInstanceID());
                    Debug.Log($"[HandRefillService] 介入: 敵手札置換 {source.cardName} → {newCard.cardName} (index={idx})");
                }
                else
                    Debug.LogWarning($"[HandRefillService] 介入: 敵のドロー失敗 ({source.cardName})");

                await Task.Delay(50, ct);
            }

            if (enemyHand.Contains(source))
                enemyHand.Remove(source);
            DestroyCardDataInstance(source);
        }
    }

    private static void DestroyCardDataInstance(CardData card)
    {
        if (card == null) return;
        UnityEngine.Object.Destroy(card);
    }

    /// <summary>介入で RecordPlayerUseSlot されていない表向きカードを、TurnEnd 補充と同様に置き換え。</summary>
    private async Task InterventionReplaceFaceUpPlayerSlotAsync(
        int handIndex,
        CardData source,
        List<CardData> playerHand,
        CancellationToken ct)
    {
        CardUI ui = source?.cardUI;
        if (ui == null && handPanel != null && handIndex >= 0 && handIndex < handPanel.childCount)
            ui = handPanel.GetChild(handIndex)?.GetComponent<CardUI>();

        var newCard = DrawRandomCard(PlayerType.Player);
        if (newCard == null)
        {
            Debug.LogWarning($"[HandRefillService] 介入: プレイヤー表向きカードの置換に失敗 ({source?.cardName})");
            return;
        }

        playerHand[handIndex] = newCard;
        newCard.cardUI = ui;
        if (ui != null)
        {
            ui.Setup(newCard, cardBackSprite, playerHandRareBackPresentation: true);
            if (ui.GetCardData() != newCard)
                ui.Setup(newCard, cardBackSprite, playerHandRareBackPresentation: true);
            if (ui.button != null)
                ui.button.interactable = false;

            var batch = new HandRevealBatchContext();
            await HandRevealPresentation.RevealCardAsync(newCard, ui, batch, ct);
        }
    }

    private bool TryReplacePlayerHandSlotImmediate(
        int handIndex,
        CardData usedCard,
        CardUI ui,
        List<CardData> playerHand,
        out CardData newCard)
    {
        newCard = null;
        if (ui == null || playerHand == null || usedCard == null) return false;

        newCard = DrawRandomCard(PlayerType.Player);
        if (newCard == null)
        {
            Debug.LogWarning("[HandRefillService] 即補充: カードの取得に失敗しました");
            ui.gameObject.SetActive(false);
            return false;
        }

        int index = handIndex;
        if (index < 0 || index >= playerHand.Count || playerHand[index] != usedCard)
        {
            index = playerHand.IndexOf(usedCard);
            if (index < 0)
            {
                Debug.LogError($"[HandRefillService] 即補充: 使用カードが手札にありません ({usedCard.cardName})");
                return false;
            }
        }

        playerHand[index] = newCard;
        newCard.cardUI = ui;
        ui.Setup(newCard, cardBackSprite, playerHandRareBackPresentation: true);
        if (ui.GetCardData() != newCard)
            ui.Setup(newCard, cardBackSprite, playerHandRareBackPresentation: true);
        if (ui.button != null)
            ui.button.interactable = false;

        Debug.Log(
            $"[HandRefillService] 手札使用+即補充: {usedCard.cardName} → {newCard.cardName} (index={index})");
        return true;
    }

    private async Task InterventionReplacePendingBackSlotAsync(
        BackSlot slot,
        CardData source,
        List<CardData> playerHand,
        CancellationToken ct)
    {
        if (slot.ui == null || playerHand == null || source == null) return;

        int index = slot.index;
        if (index < 0 || index >= playerHand.Count || playerHand[index] != source)
            index = playerHand.IndexOf(source);

        if (index >= 0 && playerHand[index] == source)
            playerHand.RemoveAt(index);

        DestroyCardDataInstance(source);
        if (slot.usedCard != null && slot.usedCard != source)
            DestroyCardDataInstance(slot.usedCard);

        var newCard = DrawRandomCard(PlayerType.Player);
        if (newCard == null)
        {
            Debug.LogWarning("[HandRefillService] 介入: 裏向きスロットの置換ドロー失敗");
            slot.ui.gameObject.SetActive(false);
            return;
        }

        if (index >= 0 && index <= playerHand.Count)
            playerHand.Insert(index, newCard);
        else
            playerHand.Add(newCard);

        newCard.cardUI = slot.ui;
        slot.ui.Setup(newCard, cardBackSprite, playerHandRareBackPresentation: true);
        if (slot.ui.button != null)
            slot.ui.button.interactable = false;

        var batch = new HandRevealBatchContext();
        await HandRevealPresentation.RevealCardAsync(newCard, slot.ui, batch, ct);
    }

    private async Task ReplacePlayerBackSlotAsync(
        BackSlot slot,
        List<CardData> playerHand,
        CancellationToken ct,
        bool revealImmediately = false)
    {
        if (ct.IsCancellationRequested) return;
        if (slot.ui == null) return;

        CardData existing = null;
        if (slot.index >= 0 && slot.index < playerHand.Count)
            existing = playerHand[slot.index];

        if (existing != null && slot.ui.GetCardData() == existing)
        {
            if (revealImmediately)
            {
                var batch = new HandRevealBatchContext();
                await HandRevealPresentation.RevealCardAsync(existing, slot.ui, batch, ct);
            }

            return;
        }

        var usedForIndex = slot.usedCard ?? existing;
        if (!TryReplacePlayerHandSlotImmediate(slot.index, usedForIndex, slot.ui, playerHand, out var newCard))
            return;

        if (revealImmediately)
        {
            var batch = new HandRevealBatchContext();
            await HandRevealPresentation.RevealCardAsync(newCard, slot.ui, batch, ct);
        }
    }

    // TurnEnd：使用時に差し替え済み。プレイヤーは表向け待ちスロットをクリアするのみ。
    public async Task RefillAtTurnEndAsync(List<CardData> playerHand, List<CardData> enemyHand, CancellationToken ct)
    {
        if (ct.IsCancellationRequested) return;

        _playerBackSlotsThisTurn.Clear();
        _enemyUsedCardsThisTurn.Clear();
        _enemyPendingRevealInstanceIds.Clear();

        await Task.CompletedTask;
    }

    // CardDealer からカードを1枚取得（オンライン同期のためどちらの手札向けかを指定）
    private CardData DrawRandomCard(PlayerType forSide = PlayerType.Player)
    {
        return (cardDealer != null) ? cardDealer.DrawRandomCard(forSide) : null;
    }

    /// <summary>
    /// Add one card to a hand using that side's draw stream. No player-hand UI
    /// (opponent mirror / data-only).
    /// </summary>
    public CardData DrawCardDataOnly(List<CardData> hand, PlayerType forSide)
    {
        if (hand == null || cardDealer == null)
        {
            Debug.LogWarning("[HandRefillService] DrawCardDataOnly: hand or dealer is null");
            return null;
        }

        var newCard = DrawRandomCard(forSide);
        if (newCard == null)
        {
            Debug.LogWarning("[HandRefillService] DrawCardDataOnly: draw failed");
            return null;
        }

        hand.Add(newCard);
        SealedExoDionHandTracker.RegisterAddedToHand(newCard, cardDealer);
        return newCard;
    }

    /// <summary>
    /// カードを1枚ドローして手札に追加（裏面のまま）。ドローした CardData を返す。
    /// </summary>
    /// <param name="trailingDelayMs">配布後の待機（ms）。0 で即時。</param>
    /// <param name="playSoundOnDraw">true のとき配布時に <see cref="CardDealAudio"/> を鳴らす（戦闘後に表向けする用途は false 推奨）</param>
    public async Task<CardData> DrawCardAsync(List<CardData> hand, int trailingDelayMs = 200, bool playSoundOnDraw = true)
    {
        if (hand == null || cardDealer == null)
        {
            Debug.LogWarning("[HandRefillService] DrawCardAsync: パラメータがnullです");
            return null;
        }

        var newCard = DrawRandomCard();
        if (newCard == null)
        {
            Debug.LogWarning("[HandRefillService] DrawCardAsync: カードの取得に失敗しました");
            return null;
        }

        hand.Add(newCard);
        SealedExoDionHandTracker.RegisterAddedToHand(newCard, cardDealer);
        Debug.Log($"[HandRefillService] カードドロー: {newCard.cardName}");

        var ui = cardDealer.CreateCardUIForHand(newCard);
        if (ui != null)
        {
            Debug.Log($"[HandRefillService] カードUI生成完了: {newCard.cardName}");
        }

        if (playSoundOnDraw)
            CardDealAudio.Play(newCard, true);

        if (trailingDelayMs > 0)
            await Task.Delay(trailingDelayMs);

        return newCard;
    }

    /// <summary>
    /// Sealed EXO-DION moved to magic panel at EndPhase: restore hand size (+1). New EXO-DION registers for another move in the same EndPhase.
    /// </summary>
    public async Task DrawOneAfterSealedExoDionPanelMoveAsync(
        List<CardData> playerHand,
        List<CardData> enemyHand,
        PlayerType owner,
        CancellationToken ct = default)
    {
        if (owner == PlayerType.Player)
        {
            if (playerHand == null) return;
            var drawn = await DrawCardAsync(playerHand, trailingDelayMs: 200, playSoundOnDraw: true);
            if (drawn != null)
                await RevealDrawnCardAfterCombatAsync(drawn, ct);
            BattleUIManager.I?.RefreshMagicCardInteractivity(playerHand);
            BattleUIManager.I?.SetIntroModeUI(playerHand);
            return;
        }

        if (enemyHand == null) return;
        DrawCardDataOnly(enemyHand, PlayerType.Enemy);
        if (!ct.IsCancellationRequested)
            await Task.Delay(50, ct);
    }

    /// <summary>
    /// MagicPanel ボーナスドロー等：ダメージ処理後に表向け（TurnEnd の Refill と同じ間隔・SE）
    /// </summary>
    public async Task RevealDrawnCardAfterCombatAsync(CardData card, CancellationToken ct = default)
    {
        if (card?.cardUI == null) return;

        var batch = new HandRevealBatchContext();
        await HandRevealPresentation.RevealCardAsync(card, card.cardUI, batch, ct);

        if (!HandSortCoordinator.IsBatchSuppressActive)
            await BattleUIManager.I?.SortPlayerHandAfterRevealAsync(waitForAnimation: false, ct);
    }

    /// <summary>手札リロード：DamagePopup 寿命後の追加インターバル（ms）。</summary>
    public const int HandReloadAfterPopupWaitMs = 500;

    public struct HandReloadSlotWork
    {
        public int HandIndex;
        public CardData NewCard;
        public CardUI Ui;
    }

    /// <summary>
    /// リロード対象の手札を <see cref="DrawRandomCard"/> ルールで置換し、すべて裏向きにする。
    /// 戻りの順序は手札インデックス昇順（左→右）。
    /// </summary>
    public IReadOnlyList<HandReloadSlotWork> BeginHandReloadReplaceAllFaceDown(
        IReadOnlyList<CardData> oldCards,
        List<CardData> playerHand,
        PlayerType drawForSide = PlayerType.Player,
        bool massSwapPremiumBackPreview = false)
    {
        var result = new List<HandReloadSlotWork>();
        if (oldCards == null || playerHand == null) return result;

        var seenIndex = new HashSet<int>();
        foreach (var old in oldCards)
        {
            if (old == null) continue;
            int idx = playerHand.IndexOf(old);
            if (idx < 0 || !seenIndex.Add(idx)) continue;
            var ui = old.cardUI;

            var newC = DrawRandomCard(drawForSide);
            if (newC == null)
            {
                Debug.LogWarning("[HandRefillService] リロード: 新カードの抽選失敗");
                continue;
            }

            playerHand[idx] = newC;
            newC.cardUI = ui;
            DestroyCardDataInstance(old);

            if (ui != null)
            {
                ui.Setup(
                    newC,
                    cardBackSprite,
                    playerHandRareBackPresentation: true,
                    premiumHandBackRainbowEvenWhenDisadvantaged: massSwapPremiumBackPreview);
                if (ui.button != null) ui.button.interactable = false;
            }

            result.Add(new HandReloadSlotWork { HandIndex = idx, NewCard = newC, Ui = ui });
        }

        result.Sort((a, b) => a.HandIndex.CompareTo(b.HandIndex));
        return result;
    }

    /// <summary>
    /// Enemy hand mulligan: replace selected cards with new random draws (no UI).
    /// </summary>
    public void ReplaceEnemyHandCardsForMulligan(IReadOnlyList<CardData> oldCards, List<CardData> enemyHand)
    {
        if (oldCards == null || enemyHand == null) return;

        var seenIndex = new HashSet<int>();
        foreach (var old in oldCards)
        {
            if (old == null) continue;
            int idx = enemyHand.IndexOf(old);
            if (idx < 0 || !seenIndex.Add(idx)) continue;

            var newC = DrawRandomCard(PlayerType.Enemy);
            if (newC == null)
            {
                Debug.LogWarning("[HandRefillService] Ultimate mulligan: enemy draw failed");
                continue;
            }

            enemyHand[idx] = newC;
            DestroyCardDataInstance(old);
        }
    }

    /// <summary>リロード：左から順に <see cref="ReplacePlayerBackSlotAsync"/> と同様の間隔で表向け。</summary>
    public async Task RevealHandReloadSlotsSequentially(
        IReadOnlyList<HandReloadSlotWork> work,
        CancellationToken ct = default)
    {
        if (work == null) return;

        var batch = new HandRevealBatchContext();
        for (int i = 0; i < work.Count; i++)
        {
            if (ct.IsCancellationRequested) return;
            var w = work[i];
            if (w.Ui == null || w.NewCard == null) continue;
            await HandRevealPresentation.RevealCardAsync(w.NewCard, w.Ui, batch, ct);
        }
    }

    /// <summary>現実改変：全手札を裏向きにしたあと SuperRare+ で差し替え、開幕同様に一斉表向け。</summary>
    public async Task RunRealityBendingAsync(
        List<CardData> playerHand,
        List<CardData> enemyHand,
        CancellationToken ct = default)
    {
        if (playerHand == null || enemyHand == null || cardDealer == null) return;

        var sortSuppress = HandSortCoordinator.PushBatchSuppress();
        try
        {
            await RunRealityBendingCoreAsync(playerHand, enemyHand, ct);
        }
        finally
        {
            sortSuppress.Dispose();
        }

        await BattleUIManager.I?.SortPlayerHandAfterRevealAsync(waitForAnimation: false, ct);
    }

    private async Task RunRealityBendingCoreAsync(
        List<CardData> playerHand,
        List<CardData> enemyHand,
        CancellationToken ct)
    {
        _playerBackSlotsThisTurn.Clear();
        _enemyUsedCardsThisTurn.Clear();
        _enemyPendingRevealInstanceIds.Clear();

        BattleUIManager.I?.SetHandClickable(false);

        const int dealIntervalMs = 150;
        const int revealPauseMs = 500;

        for (int i = 0; i < playerHand.Count; i++)
        {
            if (ct.IsCancellationRequested) return;
            var card = playerHand[i];
            var ui = card?.cardUI;
            if (ui == null && handPanel != null && i < handPanel.childCount)
                ui = handPanel.GetChild(i)?.GetComponent<CardUI>();
            if (ui != null && !ui.IsFaceDown())
            {
                ui.HideToBack();
                await Task.Delay(dealIntervalMs, ct);
            }
        }

        var revealUIs = new List<CardUI>();
        int handCount = playerHand.Count;
        for (int i = 0; i < handCount; i++)
        {
            if (ct.IsCancellationRequested) return;

            var oldPlayer = playerHand[i];
            CardUI ui = oldPlayer?.cardUI;
            if (ui == null && handPanel != null && i < handPanel.childCount)
                ui = handPanel.GetChild(i)?.GetComponent<CardUI>();

            var newPlayer = cardDealer.DrawSuperRarePlusRandomCard(PlayerType.Player);
            if (newPlayer != null)
            {
                playerHand[i] = newPlayer;
                newPlayer.cardUI = ui;
                if (oldPlayer != null) DestroyCardDataInstance(oldPlayer);

                if (ui != null)
                {
                    ui.Setup(
                        newPlayer,
                        cardBackSprite,
                        playerHandRareBackPresentation: true,
                        premiumHandBackRainbowEvenWhenDisadvantaged: true);
                    if (ui.button != null) ui.button.interactable = false;
                    revealUIs.Add(ui);
                    CardDealAudio.Play(newPlayer, true);
                    await Task.Delay(dealIntervalMs, ct);
                }
            }

            if (i < enemyHand.Count)
            {
                var oldEnemy = enemyHand[i];
                if (oldEnemy == null) continue;
                var newEnemy = cardDealer.DrawSuperRarePlusRandomCard(PlayerType.Enemy);
                if (newEnemy == null) continue;
                enemyHand[i] = newEnemy;
                DestroyCardDataInstance(oldEnemy);
            }
        }

        for (int i = handCount; i < enemyHand.Count; i++)
        {
            var oldEnemy = enemyHand[i];
            if (oldEnemy == null) continue;
            var newEnemy = cardDealer.DrawSuperRarePlusRandomCard(PlayerType.Enemy);
            if (newEnemy == null) continue;
            enemyHand[i] = newEnemy;
            DestroyCardDataInstance(oldEnemy);
        }

        await Task.Delay(revealPauseMs, ct);
        if (ct.IsCancellationRequested) return;

        var revealBatch = new HandRevealBatchContext();
        for (int i = 0; i < revealUIs.Count; i++)
        {
            if (ct.IsCancellationRequested) return;
            var ui = revealUIs[i];
            if (ui == null) continue;
            await HandRevealPresentation.RevealCardAsync(ui.GetCardData(), ui, revealBatch, ct);
        }
        SoundEffectPlayer.I?.Play("Assets/SE/バトル開始.mp3");

        BattleUIManager.I?.SetHandClickable(true);
        BattleUIManager.I?.RefreshMagicCardInteractivity(playerHand);
        BattleManager.I?.UpdateTotalATKDEFDisplay();
    }

    /// <summary>
    /// 原初の混沌：表向きドロー → 一斉裏向き＆UI破棄 → 36枚再配分・一斉生成 → 0.05秒間隔で表向け。
    /// </summary>
    public async Task RunChaosAttractorAsync(
        List<CardData> playerHand,
        List<CardData> enemyHand,
        CancellationToken ct = default)
    {
        if (playerHand == null || enemyHand == null || cardDealer == null)
            return;

        var sortSuppress = HandSortCoordinator.PushBatchSuppress();
        try
        {
            await RunChaosAttractorCoreAsync(playerHand, enemyHand, ct);
        }
        finally
        {
            sortSuppress.Dispose();
        }

        await BattleUIManager.I?.SortPlayerHandAfterRevealAsync(waitForAnimation: false, ct);
    }

    private async Task RunChaosAttractorCoreAsync(
        List<CardData> playerHand,
        List<CardData> enemyHand,
        CancellationToken ct)
    {
        _playerBackSlotsThisTurn.Clear();
        _enemyUsedCardsThisTurn.Clear();
        _enemyPendingRevealInstanceIds.Clear();

        BattleUIManager.I?.SetHandClickable(false);

        const int maxHand = BattleManager.MaxHandCards;
        const int dealIntervalMs = 150;
        const int revealIntervalMs = 50;

        // ② 最大枚数まで表向きで1枚ずつ追加
        while (playerHand.Count < maxHand || enemyHand.Count < maxHand)
        {
            if (ct.IsCancellationRequested) return;

            if (playerHand.Count < maxHand && enemyHand.Count < maxHand)
            {
                if (!await DrawChaosAttractorPlayerCardFaceUpAsync(playerHand, ct))
                    break;
                await Task.Delay(dealIntervalMs, ct);
                if (ct.IsCancellationRequested) return;

                if (!DrawChaosAttractorEnemyCard(enemyHand))
                    break;
                RefreshChaosAttractorHandStatus();
                await Task.Delay(dealIntervalMs, ct);
            }
            else if (playerHand.Count < maxHand)
            {
                if (!await DrawChaosAttractorPlayerCardFaceUpAsync(playerHand, ct))
                    break;
                await Task.Delay(dealIntervalMs, ct);
            }
            else
            {
                if (!DrawChaosAttractorEnemyCard(enemyHand))
                    break;
                RefreshChaosAttractorHandStatus();
                await Task.Delay(dealIntervalMs, ct);
            }
        }

        // ③ プレイヤー手札を一斉に裏向き → 手札UIを破棄
        for (int i = 0; i < playerHand.Count; i++)
        {
            var card = playerHand[i];
            var ui = card?.cardUI;
            if (ui == null && handPanel != null && i < handPanel.childCount)
                ui = handPanel.GetChild(i)?.GetComponent<CardUI>();

            if (ui != null && !ui.IsFaceDown())
                ui.HideToBack();
        }

        DestroyChaosAttractorPlayerHandUIs(playerHand);
        if (ct.IsCancellationRequested) return;

        // ④ 36枚プールをシャッフルして双方に18枚ずつ再配分し、裏向きUIを一斉生成
        var pool = new List<CardData>(playerHand.Count + enemyHand.Count);
        for (int i = 0; i < playerHand.Count; i++)
        {
            var card = playerHand[i];
            if (card != null) pool.Add(card);
        }

        for (int i = 0; i < enemyHand.Count; i++)
        {
            var card = enemyHand[i];
            if (card != null) pool.Add(card);
        }

        if (pool.Count < maxHand * 2)
        {
            Debug.LogWarning(
                $"[HandRefillService] ChaosAttractor: expected {maxHand * 2} cards, got {pool.Count}");
        }

        ShuffleDeterministic(pool);

        playerHand.Clear();
        enemyHand.Clear();
        for (int i = 0; i < maxHand && i < pool.Count; i++)
            playerHand.Add(pool[i]);
        for (int i = maxHand; i < pool.Count && i < maxHand * 2; i++)
            enemyHand.Add(pool[i]);
        for (int i = maxHand * 2; i < pool.Count; i++)
            DestroyCardDataInstance(pool[i]);

        var revealUIs = new List<CardUI>();
        for (int i = 0; i < playerHand.Count; i++)
        {
            var card = playerHand[i];
            if (card == null) continue;

            var ui = cardDealer.CreateCardUIForHand(card);
            if (ui == null) continue;

            if (ui.button != null) ui.button.interactable = false;
            revealUIs.Add(ui);
        }

        RefreshChaosAttractorHandStatus();

        await Task.Delay(1000, ct);
        if (ct.IsCancellationRequested) return;

        // ⑤ 0.05秒間隔で1枚ずつ表向け
        var revealBatch = new HandRevealBatchContext();
        for (int i = 0; i < revealUIs.Count; i++)
        {
            if (ct.IsCancellationRequested) return;

            var ui = revealUIs[i];
            if (ui == null) continue;

            await HandRevealPresentation.RevealCardAsync(ui.GetCardData(), ui, revealBatch, ct);

            if (i < revealUIs.Count - 1)
                await Task.Delay(revealIntervalMs, ct);
        }

        // ⑥ 演出終了
        BattleUIManager.I?.SetHandClickable(true);
        BattleUIManager.I?.RefreshMagicCardInteractivity(playerHand);
        BattleManager.I?.UpdateTotalATKDEFDisplay();
    }

    private async Task<bool> DrawChaosAttractorPlayerCardFaceUpAsync(List<CardData> playerHand, CancellationToken ct)
    {
        var newCard = DrawRandomCard(PlayerType.Player);
        if (newCard == null)
        {
            Debug.LogWarning("[HandRefillService] ChaosAttractor: player draw failed");
            return false;
        }

        playerHand.Add(newCard);
        var ui = cardDealer.CreateCardUIForHand(newCard);
        CardDealAudio.Play(newCard, true);
        ui?.Reveal();
        RefreshChaosAttractorHandStatus();
        await Task.Yield();
        return true;
    }

    private bool DrawChaosAttractorEnemyCard(List<CardData> enemyHand)
    {
        var newCard = DrawRandomCard(PlayerType.Enemy);
        if (newCard == null)
        {
            Debug.LogWarning("[HandRefillService] ChaosAttractor: enemy draw failed");
            return false;
        }

        enemyHand.Add(newCard);
        return true;
    }

    private void RefreshChaosAttractorHandStatus()
    {
        BattleUIManager.I?.UpdateStatus(
            BattleManager.I?.GetPlayerStatus(),
            BattleManager.I?.GetEnemyStatus());
    }

    private void DestroyChaosAttractorPlayerHandUIs(List<CardData> playerHand)
    {
        if (playerHand != null)
        {
            for (int i = 0; i < playerHand.Count; i++)
            {
                if (playerHand[i] != null)
                    playerHand[i].cardUI = null;
            }
        }

        if (handPanel == null) return;
        for (int i = handPanel.childCount - 1; i >= 0; i--)
            Destroy(handPanel.GetChild(i).gameObject);
    }

    private static void ShuffleDeterministic(List<CardData> list)
    {
        if (list == null || list.Count <= 1) return;

        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = BattleRandom.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    /// <summary>
    /// DiscardRestart: all hand slots except <paramref name="excludeCard"/> (already face-down used slot).
    /// </summary>
    public static List<CardData> CollectHandDiscardRestartTargets(List<CardData> hand, CardData excludeCard)
    {
        var targets = new List<CardData>();
        if (hand == null) return targets;

        int excludeId = excludeCard != null ? excludeCard.GetInstanceID() : 0;
        for (int i = 0; i < hand.Count; i++)
        {
            var c = hand[i];
            if (c == null) continue;
            if (excludeCard != null && (c == excludeCard || c.GetInstanceID() == excludeId)) continue;
            if (c.cardUI == null) continue;
            targets.Add(c);
        }

        return targets;
    }

    private void RemovePlayerBackSlotsAtHandIndices(IReadOnlyList<HandReloadSlotWork> work)
    {
        if (work == null || work.Count == 0) return;
        for (int w = 0; w < work.Count; w++)
        {
            int handIdx = work[w].HandIndex;
            for (int i = _playerBackSlotsThisTurn.Count - 1; i >= 0; i--)
            {
                if (_playerBackSlotsThisTurn[i].index == handIdx)
                    _playerBackSlotsThisTurn.RemoveAt(i);
            }
        }
    }

    /// <summary>
    /// Player hand discard-restart: face-down replace then reveal left-to-right (HandReload-style).
    /// </summary>
    public async Task RunPlayerHandDiscardRestartAsync(
        List<CardData> playerHand,
        PlayerStatus popupTarget,
        CardData excludeCard,
        CancellationToken ct)
    {
        var targets = CollectHandDiscardRestartTargets(playerHand, excludeCard);
        if (targets.Count == 0) return;

        var sortSuppress = HandSortCoordinator.PushBatchSuppress();
        try
        {
            var work = BeginHandReloadReplaceAllFaceDown(
                targets, playerHand, PlayerType.Player, massSwapPremiumBackPreview: true);
            if (work == null || work.Count == 0) return;

            RemovePlayerBackSlotsAtHandIndices(work);

            BattleUIManager.I?.SetHandClickable(false);

            float fade = BattleUIManager.I != null
                ? BattleUIManager.I.ShowHandDiscardRestartPopup(popupTarget)
                : 0f;
            await DamagePopup.WaitAfterPopupLifetimeAsync(fade, ct);
            await Task.Delay(HandReloadAfterPopupWaitMs, ct);
            await RevealHandReloadSlotsSequentially(work, ct);
        }
        finally
        {
            sortSuppress.Dispose();
        }

        await BattleUIManager.I?.SortPlayerHandAfterRevealAsync(waitForAnimation: true, ct);

        BattleUIManager.I?.SetHandClickable(true);
        BattleUIManager.I?.RefreshMagicCardInteractivity(playerHand);
        BattleManager.I?.UpdateTotalATKDEFDisplay();
    }

    /// <summary>
    /// Enemy hand discard-restart: swap CardData only (no hand UI). Used card slot may stay excluded.
    /// </summary>
    public async Task RunEnemyHandDiscardRestartAsync(
        List<CardData> enemyHand,
        PlayerStatus popupTarget,
        CardData excludeCard,
        CancellationToken ct)
    {
        if (enemyHand == null || enemyHand.Count == 0) return;

        int excludeId = excludeCard != null ? excludeCard.GetInstanceID() : 0;
        int replaced = 0;
        for (int i = 0; i < enemyHand.Count; i++)
        {
            var old = enemyHand[i];
            if (old == null) continue;
            if (excludeCard != null && (old == excludeCard || old.GetInstanceID() == excludeId)) continue;

            var neu = DrawRandomCard(PlayerType.Enemy);
            if (neu == null)
            {
                Debug.LogWarning("[HandRefillService] DiscardRestart: enemy draw failed");
                continue;
            }

            int oldId = old.GetInstanceID();
            enemyHand[i] = neu;
            _enemyUsedCardsThisTurn.RemoveAll(c => c != null && c.GetInstanceID() == oldId);
            _enemyPendingRevealInstanceIds.Remove(oldId);
            DestroyCardDataInstance(old);
            replaced++;
        }

        if (replaced == 0) return;

        float fade = BattleUIManager.I != null
            ? BattleUIManager.I.ShowHandDiscardRestartPopup(popupTarget)
            : 0f;
        await DamagePopup.WaitAfterPopupLifetimeAsync(fade, ct);
        await Task.Delay(HandReloadAfterPopupWaitMs, ct);

        var bm = BattleManager.I;
        if (bm != null)
            BattleUIManager.I?.UpdateStatus(bm.GetPlayerStatus(), bm.GetEnemyStatus());
    }

    /// <summary>
    /// Antigravity Skateblade: face down all, resize hand to <paramref name="targetCount"/>,
    /// replace every slot with a new random draw, then reveal left-to-right (player UI only).
    /// </summary>
    public async Task RunDefenseIncludedHandRenewalToCountAsync(
        List<CardData> hand,
        PlayerStatus popupTarget,
        bool isPlayerHand,
        int targetCount,
        PlayerType drawSide,
        CancellationToken ct)
    {
        if (hand == null || targetCount <= 0 || cardDealer == null) return;

        HandSortCoordinator.HandSortBatchScope sortSuppress = null;
        if (isPlayerHand)
            sortSuppress = HandSortCoordinator.PushBatchSuppress();

        if (isPlayerHand)
            _playerBackSlotsThisTurn.Clear();
        else
        {
            _enemyUsedCardsThisTurn.Clear();
            _enemyPendingRevealInstanceIds.Clear();
        }

        BattleUIManager.I?.SetHandClickable(false);

        if (isPlayerHand)
        {
            for (int i = 0; i < hand.Count; i++)
            {
                var card = hand[i];
                if (card?.cardUI != null && !card.cardUI.IsFaceDown())
                    card.cardUI.HideToBack();
            }
        }

        while (hand.Count > targetCount)
        {
            int last = hand.Count - 1;
            var removed = hand[last];
            hand.RemoveAt(last);
            if (isPlayerHand && removed?.cardUI != null)
            {
                Object.Destroy(removed.cardUI.gameObject);
                removed.cardUI = null;
            }

            DestroyCardDataInstance(removed);
        }

        while (hand.Count < targetCount)
        {
            var added = DrawRandomCard(drawSide);
            if (added == null)
            {
                Debug.LogWarning("[HandRefillService] Hand renewal: draw failed while expanding hand");
                break;
            }

            hand.Add(added);
            if (isPlayerHand)
            {
                var ui = cardDealer.CreateCardUIForHand(added);
                if (ui != null && !ui.IsFaceDown())
                    ui.HideToBack();
            }
        }

        if (!isPlayerHand)
        {
            for (int i = 0; i < hand.Count; i++)
            {
                if (ct.IsCancellationRequested) return;
                var old = hand[i];
                var neu = DrawRandomCard(drawSide);
                if (neu == null) continue;
                hand[i] = neu;
                DestroyCardDataInstance(old);
            }

            BattleUIManager.I?.SetHandClickable(true);
            BattleManager.I?.UpdateTotalATKDEFDisplay();
            return;
        }

        var work = new List<HandReloadSlotWork>(targetCount);
        for (int i = 0; i < hand.Count; i++)
        {
            var old = hand[i];
            var neu = DrawRandomCard(drawSide);
            if (neu == null)
            {
                Debug.LogWarning("[HandRefillService] Hand renewal: draw failed at replace");
                continue;
            }

            var ui = old?.cardUI;
            hand[i] = neu;
            neu.cardUI = ui;
            if (old != null && old != neu)
                DestroyCardDataInstance(old);

            if (ui != null)
            {
                ui.Setup(neu, cardBackSprite, playerHandRareBackPresentation: true);
                if (ui.button != null) ui.button.interactable = false;
                if (!ui.IsFaceDown())
                    ui.HideToBack();
            }
            else
            {
                ui = cardDealer.CreateCardUIForHand(neu);
                if (ui != null && !ui.IsFaceDown())
                    ui.HideToBack();
            }

            work.Add(new HandReloadSlotWork { HandIndex = i, NewCard = neu, Ui = ui });
        }

        await Task.Delay(HandReloadAfterPopupWaitMs, ct);
        await RevealHandReloadSlotsSequentially(work, ct);

        sortSuppress?.Dispose();
        await BattleUIManager.I?.SortPlayerHandAfterRevealAsync(waitForAnimation: false, ct);

        BattleUIManager.I?.SetHandClickable(true);
        BattleUIManager.I?.RefreshMagicCardInteractivity(hand);
        BattleManager.I?.UpdateTotalATKDEFDisplay();
    }
}