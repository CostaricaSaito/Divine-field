/// <summary>売却演出の完了結果（決済後の死亡フラグなど）。</summary>
public readonly struct SellPresentationOutcome
{
    public readonly bool BuyerHpDepleted;

    public SellPresentationOutcome(bool buyerHpDepleted)
    {
        BuyerHpDepleted = buyerHpDepleted;
    }

    public static SellPresentationOutcome None => new SellPresentationOutcome(false);
}