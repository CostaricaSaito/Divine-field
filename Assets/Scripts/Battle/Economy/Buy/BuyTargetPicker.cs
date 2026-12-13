using System.Collections.Generic;

/// <summary>購入対象カードの抽選（Disaster / Ultimate は除外）。</summary>
public static class BuyTargetPicker
{
    public static CardData PickRandomFromHand(List<CardData> hand)
    {
        if (hand == null || hand.Count == 0) return null;

        var candidates = new List<CardData>();
        for (int i = 0; i < hand.Count; i++)
        {
            var c = hand[i];
            if (c == null || c.cardType == CardType.Disaster || c.cardType == CardType.Ultimate)
                continue;
            candidates.Add(c);
        }

        if (candidates.Count == 0) return null;
        return candidates[BattleRandom.Range(0, candidates.Count)];
    }
}