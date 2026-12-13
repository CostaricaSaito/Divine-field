/// <summary>Example cards for the reactive-defence matrix on the Reactive how-to-play page.</summary>
public static class HowToPlayReactiveMatrix
{
    public static readonly string[] RowLabels =
    {
        HowToPlayRichText.Cyan("弾き返し"),
        HowToPlayRichText.Gold("打ち払い"),
        HowToPlayRichText.Violet("無効化"),
    };

    /// <summary>[physical, magic] per row.</summary>
    public static readonly string[][] ExampleCards =
    {
        new[]
        {
            "Cards/01_ATTACK/00_None/MirrorSword",
            "Cards/03_DEFENCE/00_None/MirrorArmor",
        },
        new[]
        {
            "Cards/01_ATTACK/00_None/HomerunBat",
            "Cards/03_DEFENCE/00_None/WalkureShield",
        },
        new[]
        {
            "Cards/03_DEFENCE/00_None/BlockingArmor",
            "Cards/02_MAGIC/IronClad",
        },
    };
}