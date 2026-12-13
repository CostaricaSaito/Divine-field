/// <summary>
/// Opponent buy / sell / exchange cooldowns.
/// CPU exchange uses this today. Online buy, sell, and exchange set the same counters.
/// </summary>
public sealed class EnemyCpuEconomyTracker
{
    public const int ExchangeCooldownTurns = 5;

    private int _buyCooldown;
    private int _sellCooldown;
    private int _exchangeCooldown;

    public void Reset()
    {
        _buyCooldown = 0;
        _sellCooldown = 0;
        _exchangeCooldown = 0;
    }

    /// <summary>買う／売るの使用後クールダウンのみ 0 にする（デバッグ・検証用）。</summary>
    public void ResetBuySellCooldowns()
    {
        _buyCooldown = 0;
        _sellCooldown = 0;
    }

    /// <summary>Decrement on the opponent's turn start. True means that action just became ready.</summary>
    public BattleEconomyCooldownReady OnEnemyTurnStart()
    {
        bool buyReady = Tick(ref _buyCooldown);
        bool sellReady = Tick(ref _sellCooldown);
        bool exchangeReady = Tick(ref _exchangeCooldown);

        var counters = BattleManager.I != null ? BattleManager.I.SummonTurnCounters : null;
        EconomicActionRules.ApplyBuySellUnlockTurnReady(
            counters, _buyCooldown, _sellCooldown, ref buyReady, ref sellReady);

        return new BattleEconomyCooldownReady
        {
            Buy = buyReady,
            Sell = sellReady,
            Exchange = exchangeReady,
        };
    }

    public bool CanBuy => _buyCooldown <= 0;
    public bool CanSell => _sellCooldown <= 0;
    public bool CanExchange => _exchangeCooldown <= 0;

    public int GetBuyCooldown() => _buyCooldown;

    public int GetSellCooldown() => _sellCooldown;

    public void SetBuyCooldown() => _buyCooldown = ExchangeCooldownTurns;

    public void SetSellCooldown() => _sellCooldown = ExchangeCooldownTurns;

    public void SetExchangeCooldown() => _exchangeCooldown = ExchangeCooldownTurns;

    private static bool Tick(ref int cooldown)
    {
        if (cooldown <= 0) return false;
        cooldown--;
        return cooldown == 0;
    }
}
