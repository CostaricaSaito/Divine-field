using UnityEngine;

/// <summary>
/// Ultimate Skill availability for the player summon button and Ultimate Ready presentation.
/// </summary>
public static class UltimateReadyRules
{
    public static bool HasUltimateSkill(SummonData summon)
    {
        if (summon == null) return false;
        if (summon.ultimateSkillCard != null) return true;
        if (BahamutRules.IsBahamut(summon)) return true;
        return !string.IsNullOrWhiteSpace(summon.ultimateSkillName);
    }

    public static bool IsAvailable(PlayerStatus ps)
    {
        if (ps == null || ps.hasUsedUltimateSkill) return false;
        if (!HasUltimateSkill(ps.summonData)) return false;
        return DisadvantageRules.IsDisadvantaged(ps);
    }
}

/// <summary>
/// Tracks when the ultimate-ready presentation should play on the next player StandBy.
/// </summary>
public sealed class UltimateReadyStateTracker
{
    private bool _wasAvailable;
    private bool _pendingPresentation;
    private bool _waitingForEnemyTurnBeforeShow;
    private bool _deferPlayerSummonGlow;
    private bool _pendingEnemyUltimateReadyBanner;

    public bool ShouldDeferPlayerSummonGlow(PlayerStatus player)
    {
        if (player == null || !UltimateReadyRules.IsAvailable(player))
            return false;
        return _deferPlayerSummonGlow || _pendingPresentation;
    }

    public void Reset()
    {
        _wasAvailable = false;
        _pendingPresentation = false;
        _waitingForEnemyTurnBeforeShow = false;
        _deferPlayerSummonGlow = false;
        _pendingEnemyUltimateReadyBanner = false;
    }

    /// <summary>Enemy latched disadvantage with an ultimate; show banner on this StandBy's turn-start notifications.</summary>
    public void NotifyEnemyUltimateReadyAtStandBy()
    {
        _pendingEnemyUltimateReadyBanner = true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log("[UltimateReady] Enemy ultimate ready; banner queued for turn-start notifications.");
#endif
    }

    public bool TryConsumeEnemyUltimateReadyBanner(PlayerStatus enemy)
    {
        if (!_pendingEnemyUltimateReadyBanner) return false;
        if (!UltimateReadyRules.IsAvailable(enemy))
        {
            _pendingEnemyUltimateReadyBanner = false;
            return false;
        }

        _pendingEnemyUltimateReadyBanner = false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log("[UltimateReady] Showing enemy Ultimate Ready banner with turn-start notifications.");
#endif
        return true;
    }

    /// <summary>Called when the player latched disadvantage at StandBy (after a successful roll).</summary>
    public void NotifyLatchedAtStandBy()
    {
        _wasAvailable = true;
        _pendingPresentation = true;
        _waitingForEnemyTurnBeforeShow = false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log("[UltimateReady] Player disadvantage latched at StandBy; presentation queued.");
#endif
    }

    public void Sync(PlayerStatus player, PlayerType currentTurnOwner, GameState currentState)
    {
        bool available = UltimateReadyRules.IsAvailable(player);

        if (currentTurnOwner == PlayerType.Enemy)
            _waitingForEnemyTurnBeforeShow = false;

        if (!available)
        {
            _pendingPresentation = false;
            _waitingForEnemyTurnBeforeShow = false;
            _deferPlayerSummonGlow = false;
        }

        _wasAvailable = available;
    }

    public bool TryConsumePendingPresentation(PlayerStatus player)
    {
        if (!_pendingPresentation) return false;
        if (_waitingForEnemyTurnBeforeShow) return false;
        if (!UltimateReadyRules.IsAvailable(player)) return false;

        _pendingPresentation = false;
        _deferPlayerSummonGlow = true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log("[UltimateReady] Playing presentation on player StandBy.");
#endif
        return true;
    }

    public void ReleasePlayerSummonGlow()
    {
        _deferPlayerSummonGlow = false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log("[UltimateReady] Player summon glow released.");
#endif
    }
}
