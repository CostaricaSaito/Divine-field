using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Summon icon popup, player ultimate skill flow, and enemy ultimate skill handoff.
/// </summary>
public sealed class SummonSkillCoordinator
{
    private readonly ISummonSkillHost _host;
    private GameObject _popupRoot;
    private bool _ultimateSkillFlowRunning;

    public SummonSkillCoordinator(ISummonSkillHost host)
    {
        _host = host;
    }

    public bool IsPopupOpen => _popupRoot != null;

    public bool IsUltimateSkillFlowRunning => _ultimateSkillFlowRunning;

    public bool IsAnySummonFlowRunning => _ultimateSkillFlowRunning;

    public static SummonData ResolveRandomEnemySummon()
    {
        var list = SummonSelectionManager.I?.GetAllSummonData();
        if (list == null || list.Length == 0) return null;

        var enemyCandidates = new List<SummonData>(list);
        if (SummonSelectionManager.I != null)
            enemyCandidates.RemoveAt(SummonSelectionManager.I.SelectedIndex);

        return enemyCandidates[Random.Range(0, enemyCandidates.Count)];
    }

    public void RefreshButtonInteractables()
    {
        _host.PlayerSummonButton?.RefreshInteractable();
        _host.EnemySummonButton?.RefreshInteractable();
    }

    public bool TryOpenPopup(PlayerStatus summoner, PlayerStatus opponent)
    {
        if (_ultimateSkillFlowRunning || _popupRoot != null || summoner == null || opponent == null)
            return false;
        if (_host.IsEconomicActionInProgress()) return false;

        return TryOpenUltimateSkillPopup(summoner, opponent);
    }

    public void DismissPopupIfOpen()
    {
        if (_popupRoot != null)
            OnPopupCancelClicked();
    }

    internal void BeginUltimateSkillActivation(PlayerStatus summoner, PlayerStatus opponent)
    {
        if (_ultimateSkillFlowRunning) return;
        _ultimateSkillFlowRunning = true;
        summoner.MarkUltimateSkillUsed();
        RefreshButtonInteractables();
        _host.StatusUI?.UpdateStatus(_host.PlayerStatus, _host.EnemyStatus);
        _ = RunUltimateSkillFlowAsync(summoner, opponent, _host.GetPhaseToken());
    }

    public async Task PresentEnemyUltimateSkillAttackToPlayerDefenseAsync(
        List<CardData> atkList,
        CancellationToken cancellationToken)
    {
        if (atkList == null || atkList.Count == 0
            || _host.EnemyStatus == null || _host.PlayerStatus == null)
            return;

        if (_host.EnemyStatus.HasConfusionEffect())
        {
            bool confusionTargetSelf = BattleRandom.Range(0, 2) == 0;
            _host.SetConfusionAttackTargetResolvedForDisplay(confusionTargetSelf);
            if (confusionTargetSelf)
            {
                _host.UpdateCardStatsDisplay();
                await Task.Delay(500, cancellationToken);
                if (!await _host.ResolveConfusionSelfAttackAsync(atkList, cancellationToken))
                    return;
                await _host.RunAfterCombatSharedCleanupAsync(cancellationToken);
                return;
            }
        }

        var primary = HitRateRules.GetPrimaryForHitRate(atkList);
        int finalPct = HitRateRules.ComputeFinalHitPercent(primary, _host.EnemyStatus, _host.PlayerStatus);
        bool rolledHit = HitRateRules.RollHit(finalPct);
        if (!rolledHit)
        {
            SoundEffectPlayer.I?.Play("Assets/SE/ニュッ1.mp3");
            BattleUIManager.I?.ShowMissPopup(_host.PlayerStatus);
            await DamagePopup.WaitAfterPopupLifetimeAsync(DamagePopup.DefaultFadeDurationIfUnknown, cancellationToken);
            BattleUIManager.I?.HideAllCardDetails();
            _host.SetCurrentAttackCard(null);
            _host.ClearCardStatsSequence();
            _host.UpdateCardStatsDisplay();
            _host.SetGameState(GameState.CombatResolvePhase);
            return;
        }

        if (finalPct < 100)
        {
            SoundEffectPlayer.I?.Play("Assets/SE/小パンチ.mp3");
            float popupSec = BattleUIManager.I != null
                ? BattleUIManager.I.ShowCombatHitConfirmedPopup(_host.PlayerStatus)
                : DamagePopup.DefaultFadeDurationIfUnknown;
            await DamagePopup.WaitAfterPopupLifetimeAsync(popupSec, cancellationToken);
        }

        _host.SetGameState(GameState.DefensePhase);
    }

    private bool TryOpenUltimateSkillPopup(PlayerStatus summoner, PlayerStatus opponent)
    {
        if (summoner.hasUsedUltimateSkill) return false;
        if (summoner.HasFreezeEffect()) return false;
        if (_host.CurrentState != GameState.AttackPhase) return false;

        bool summonerIsPlayer = ReferenceEquals(summoner, _host.PlayerStatus);
        if (_host.CurrentTurnOwner != (summonerIsPlayer ? PlayerType.Player : PlayerType.Enemy))
            return false;

        var summon = summoner.summonData;
        if (summon == null || !UltimateReadyRules.HasUltimateSkill(summon)) return false;
        if (CardSelectionManager.I != null && CardSelectionManager.I.SelectedCardCount > 0) return false;

        var prefab = Resources.Load<GameObject>("Prefab/SummonSkillPopup");
        if (prefab == null)
        {
            Debug.LogError("[SummonSkillCoordinator] Resources/Prefab/SummonSkillPopup not found");
            return false;
        }

        var canvas = BattleUIManager.I != null ? BattleUIManager.I.GetPopupCanvas() : null;
        if (canvas == null) return false;

        _popupRoot = Object.Instantiate(prefab, canvas.transform, false);

        var view = _popupRoot.GetComponent<SummonSkillPopupView>();
        if (view == null)
            view = _popupRoot.AddComponent<SummonSkillPopupView>();

        view.Bind(
            summon,
            () => OnUltimateSkillConfirmClicked(summoner, opponent),
            OnPopupCancelClicked);

        BattleUIManager.I?.SetHandClickable(false);
        BattleUIManager.I?.SetUseButtonInteractable(false);
        BattleUIManager.I?.DisableEconomicActionButtonsTemporarily();
        RefreshButtonInteractables();
        return true;
    }

    private void OnPopupCancelClicked()
    {
        DestroyPopup();
        RefreshButtonInteractables();
        if (_host.CurrentState == GameState.AttackPhase && _host.CurrentTurnOwner == PlayerType.Player)
            _host.EnterAttackPhase();
        else if (_host.CurrentState == GameState.AttackPhase && _host.CurrentTurnOwner == PlayerType.Enemy)
        {
            BattleUIManager.I?.SetHandClickable(false);
            BattleUIManager.I?.SetIntroModeUI(_host.PlayerHand);
        }
    }

    private void OnUltimateSkillConfirmClicked(PlayerStatus summoner, PlayerStatus opponent)
    {
        if (_ultimateSkillFlowRunning) return;
        DestroyPopup();
        BeginUltimateSkillActivation(summoner, opponent);
    }

    private void DestroyPopup()
    {
        if (_popupRoot == null) return;
        Object.Destroy(_popupRoot);
        _popupRoot = null;
    }

    private async Task RunUltimateSkillFlowAsync(PlayerStatus summoner, PlayerStatus opponent, CancellationToken ct)
    {
        try
        {
            BattleUIManager.I?.SetHandClickable(false);
            BattleUIManager.I?.SetUseButtonInteractable(false);

            if (ReferenceEquals(summoner, _host.PlayerStatus))
            {
                try
                {
                    await UltimateSkillCutInPresentation.PlayAsync(summoner.summonData, ct);
                }
                catch (System.OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    return;
                }
                catch (System.Exception ex)
                {
                    // A presentation failure must not consume the skill without resolving it.
                    Debug.LogException(ex);
                }
            }

            if (ct.IsCancellationRequested) return;
            if (_host.Sequences != null)
                await _host.Sequences.RunUltimateSkillSequenceAsync(summoner, opponent, ct);
        }
        catch (System.OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The phase ended while the presentation was running.
        }
        finally
        {
            _ultimateSkillFlowRunning = false;
            if (_host.HostBehaviour != null) RestoreUltimateSkillUI();
        }
    }

    private void RestoreUltimateSkillUI()
    {
        RefreshButtonInteractables();
        if (_host.CurrentState == GameState.AttackPhase && _host.CurrentTurnOwner == PlayerType.Player)
            _host.EnterAttackPhase();
        else if (_host.CurrentState == GameState.DefensePhase && _host.Defender == PlayerType.Player)
        {
            BattleUIManager.I?.SetHandClickable(true);
            _host.RefreshPlayerDefensePhaseInteractivity();
            BattleUIManager.I?.RefreshMagicCardInteractivity(_host.PlayerHand);
        }
    }

    /// <summary>Local CPU: run ultimate without summon popup.</summary>
    public async Task RunCpuUltimateSkillAsync(
        PlayerStatus summoner,
        PlayerStatus opponent,
        CancellationToken cancellationToken = default)
    {
        if (summoner == null || opponent == null) return;
        if (!UltimateReadyRules.IsAvailable(summoner)) return;
        if (_ultimateSkillFlowRunning) return;

        _ultimateSkillFlowRunning = true;
        summoner.MarkUltimateSkillUsed();
        _host.StatusUI?.UpdateStatus(_host.PlayerStatus, _host.EnemyStatus);
        try
        {
            if (_host.Sequences != null)
                await _host.Sequences.RunUltimateSkillSequenceAsync(summoner, opponent);
        }
        finally
        {
            _ultimateSkillFlowRunning = false;
            RefreshButtonInteractables();
        }
    }
}
