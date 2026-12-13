using System.Collections.Generic;

/// <summary>「買う」経済アクションの防御・反射に関する判定。</summary>
public static class BuyRules
{
    public static bool IsBuyAttack(IReadOnlyList<CardData> attackCards)
    {
        return attackCards != null && attackCards.Count > 0 && attackCards[0] != null
            && attackCards[0].cardName == EconomicActionNames.Buy;
    }

    /// <summary>購入防御で完全反射カードのみが選ばれているか。</summary>
    public static bool IsFullReflectionOnlySelection(IReadOnlyList<CardData> defenseCards)
    {
        if (defenseCards == null || defenseCards.Count == 0) return false;

        bool any = false;
        for (int i = 0; i < defenseCards.Count; i++)
        {
            var c = defenseCards[i];
            if (c == null) continue;
            any = true;
            if (!ReflectionRules.IsFullReflectionCard(c)) return false;
        }

        return any;
    }

    public static bool IsFullReflectionBuyDefense(EnemyAI enemyAi, CardData selectedDefenseCard)
    {
        if (enemyAi != null && IsFullReflectionOnlySelection(enemyAi.LastDefenseSelection))
            return true;

        return selectedDefenseCard != null
            && ReflectionRules.IsFullReflectionCard(selectedDefenseCard);
    }
}