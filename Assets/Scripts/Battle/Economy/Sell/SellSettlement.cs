using UnityEngine;

/// <summary>売却時の買い手からの GP / MP / HP 徴収（<see cref="SellFeature"/> と演出の共通ロジック）。</summary>
public static class SellSettlement
{
    public readonly struct PaymentPlan
    {
        public readonly int Price;
        public readonly int GpTaken;
        public readonly int MpTaken;
        public readonly int HpTaken;
        public readonly int GpStart;
        public readonly int GpEnd;
        public readonly int MpStart;
        public readonly int MpEnd;
        public readonly int HpStart;
        public readonly int HpEnd;

        public PaymentPlan(
            int price,
            int gpTaken,
            int mpTaken,
            int hpTaken,
            int gpStart,
            int gpEnd,
            int mpStart,
            int mpEnd,
            int hpStart,
            int hpEnd)
        {
            Price = price;
            GpTaken = gpTaken;
            MpTaken = mpTaken;
            HpTaken = hpTaken;
            GpStart = gpStart;
            GpEnd = gpEnd;
            MpStart = mpStart;
            MpEnd = mpEnd;
            HpStart = hpStart;
            HpEnd = hpEnd;
        }

        public bool BuyerHpDepleted => HpTaken > 0 && HpEnd <= 0;
    }

    public static PaymentPlan Plan(int price, int buyerGp, int buyerMp, int buyerHp)
    {
        int remaining = Mathf.Max(0, price);
        int gpStart = Mathf.Max(0, buyerGp);
        int mpStart = Mathf.Max(0, buyerMp);
        int hpStart = Mathf.Max(0, buyerHp);

        int gpTaken = 0;
        if (remaining > 0 && gpStart > 0)
        {
            gpTaken = Mathf.Min(remaining, gpStart);
            remaining -= gpTaken;
        }

        int mpTaken = 0;
        if (remaining > 0 && mpStart > 0)
        {
            mpTaken = Mathf.Min(remaining, mpStart);
            remaining -= mpTaken;
        }

        int hpTaken = 0;
        if (remaining > 0 && hpStart > 0)
        {
            hpTaken = Mathf.Min(remaining, hpStart);
            remaining -= hpTaken;
        }

        return new PaymentPlan(
            price,
            gpTaken,
            mpTaken,
            hpTaken,
            gpStart,
            gpStart - gpTaken,
            mpStart,
            mpStart - mpTaken,
            hpStart,
            hpStart - hpTaken);
    }

    public static void ApplyTheft(int price, PlayerStatus seller, PlayerStatus buyer)
    {
        if (seller == null || buyer == null) return;

        var plan = Plan(price, buyer.currentGP, buyer.currentMP, buyer.currentHP);

        if (plan.GpTaken > 0)
        {
            buyer.currentGP -= plan.GpTaken;
            seller.currentGP += plan.GpTaken;
        }

        if (plan.MpTaken > 0)
        {
            buyer.currentMP -= plan.MpTaken;
            seller.currentMP += plan.MpTaken;
        }

        if (plan.HpTaken > 0)
        {
            buyer.currentHP -= plan.HpTaken;
            seller.currentHP += plan.HpTaken;
        }
    }
}