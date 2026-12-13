using System.Collections.Generic;

/// <summary>「売る」経済アクションの防御・反射に関する判定。</summary>
public static class SellRules
{
    public static bool IsSellAttack(IReadOnlyList<CardData> attackCards)
    {
        return attackCards != null && attackCards.Count > 0 && attackCards[0] != null
            && attackCards[0].cardName == EconomicActionNames.Sell;
    }

    public static bool IsFullReflectionSellDefense(EnemyAI enemyAi, CardData selectedDefenseCard)
    {
        if (enemyAi != null && BuyRules.IsFullReflectionOnlySelection(enemyAi.LastDefenseSelection))
            return true;

        return selectedDefenseCard != null
            && ReflectionRules.IsFullReflectionCard(selectedDefenseCard);
    }
}
