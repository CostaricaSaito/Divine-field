using UnityEngine;

/// <summary>Player-facing how-to-play copy for the 9 active topics.</summary>
public static class HowToPlayPages
{
    const string FlameSword = "Cards/01_ATTACK/01_Flame/FlameSword";
    const string Gun = "Cards/07_ATTACK(Additional)/Gun";
    const string FireProminence = "Cards/02_MAGIC/FireProminence";
    const string GodRage = "Cards/02_MAGIC/GodRage";
    const string SicknessMagic = "Cards/02_MAGIC/SicknessMagic";
    const string IronClad = "Cards/02_MAGIC/IronClad";
    const string AquaShield = "Cards/03_DEFENCE/02_Water/Aqua Shield";
    const string HeavenFlower = "Cards/08_SPECIAL/HeavenFlower";
    const string OmegaGalaxy = "Cards/04_ARCHMAGIC/OmegaGalaxy";
    const string UltimateMirror = "Cards/08_SPECIAL/UltimateMirror";
    const string MirrorSword = "Cards/01_ATTACK/00_None/MirrorSword";
    const string MirrorArmor = "Cards/03_DEFENCE/00_None/MirrorArmor";
    const string WalkureShield = "Cards/03_DEFENCE/00_None/WalkureShield";
    const string CuteMonster = "Cards/08_SPECIAL/Cute Monster Statue";

    public static bool TryGet(HowToPlayRuleKind kind, out HowToPlayPage page)
    {
        page = kind switch
        {
            HowToPlayRuleKind.Basic => BuildBasic(),
            HowToPlayRuleKind.Turn => BuildTurn(),
            HowToPlayRuleKind.CardRule => BuildCardRule(),
            HowToPlayRuleKind.Element => BuildElement(),
            HowToPlayRuleKind.Magic => BuildMagic(),
            HowToPlayRuleKind.EconomicAction => BuildEconomy(),
            HowToPlayRuleKind.Reactive => BuildReactive(),
            HowToPlayRuleKind.StatusEffect => BuildStatus(),
            HowToPlayRuleKind.Summons => BuildSummons(),
            _ => null,
        };
        return page != null;
    }

    static HowToPlayPage Page(string title, params HowToPlayBlock[] blocks)
    {
        return new HowToPlayPage { Title = title, Blocks = blocks };
    }

    static HowToPlayPage BuildBasic()
    {
        return Page(
            "ゲームの基本と勝利条件",
            HowToPlayBlocks.Heading("はじまりのステータス"),
            HowToPlayBlocks.Body(
                $"お互い {HowToPlayRichText.Hp}50、{HowToPlayRichText.Mp}20、{HowToPlayRichText.Gp}10 からスタートします。\n" +
                $"3つのステータスの{HowToPlayRichText.Gold("上限はすべて 99")}、下限は 0 です。"),
            HowToPlayBlocks.Table(
                new[] { "ステータス", "意味", "初期値 / 上限" },
                new[] { HowToPlayRichText.Hp, "体力。0 になると敗北", "50 / 99" },
                new[] { HowToPlayRichText.Mp, "魔力。魔法カードの使用に必要", "20 / 99" },
                new[] { HowToPlayRichText.Gp, "所持金。購入などに使用", "10 / 99" }),
            HowToPlayBlocks.Heading("手札"),
            HowToPlayBlocks.Body(
                "初期手札は 10 枚、上限は 18 枚です。\n" +
                "18 枚を超えて手札が増えた場合は、ランダムに手札が消滅します。\n" +
                "デッキ構築はなく、すべてのカードからランダムに配られます。\n" +
                "手札を使うと、使った枚数分のカードが新しく補充されます。"),
            HowToPlayBlocks.Heading("勝利条件"),
            HowToPlayBlocks.Gold(
                "勝ち方",
                $"{HowToPlayRichText.Red("相手の HP を 0 にする")}か、{HowToPlayRichText.Gold("特殊勝利条件")}を満たせば勝利です。"),
            HowToPlayBlocks.Body(
                "同時に HP が 0 になった場合は引き分けです。\n" +
                "勝利条件を満たしても、そのターンのダメージ計算は最後まで行われます（反撃・同時ダメージ・死亡時発動など）。"),
            HowToPlayBlocks.Warn(
                "天変地異",
                "100 ターン以上続くと天変地異が発生し、ゲームの終了を促します。"));
    }

    static HowToPlayPage BuildTurn()
    {
        return Page(
            "ターンの流れ",
            HowToPlayBlocks.Heading("先攻・後攻"),
            HowToPlayBlocks.Body("先行と後攻はランダムに決まります。1 ターンは「攻撃 → 防御 → ダメージ計算 → エンドフェイズ」の順で進みます。"),
            HowToPlayBlocks.Heading("攻撃フェイズでできること"),
            HowToPlayBlocks.Table(
                new[] { "行動", "内容" },
                new[]
                {
                    HowToPlayRichText.Red("攻撃・アイテム"),
                    "攻撃・魔法・アイテムで相手を攻撃する。自分に有利な効果や回復も行える。",
                },
                new[]
                {
                    HowToPlayRichText.Gold("経済アクション"),
                    "「購入」「売却」「両替」の 3 つ。実行したターンは他の行動ができない。",
                },
                new[]
                {
                    HowToPlayRichText.Cyan("祈る"),
                    "手札に攻撃カードがないときだけ可能。カードを 1 枚ドローする。",
                },
                new[]
                {
                    HowToPlayRichText.Violet("リロード"),
                    "同じカードが 3 枚以上あるとき可能。選んだ 3 枚以上を別のカードに入れ替える。",
                }),
            HowToPlayBlocks.Cards(FlameSword, HeavenFlower),
            HowToPlayBlocks.Sprites(
                110f,
                new[] { "UI/買", "UI/売", "UI/両替" },
                new[] { "購入", "売却", "両替" }),
            HowToPlayBlocks.Subheading("祈る"),
            HowToPlayBlocks.Body(
                "手札に攻撃カードが 1 枚もない場合のみ、「祈る」が表示されます。\n" +
                "祈るとカードを 1 枚ドローし、そのターンの攻撃は終了します。"),
            HowToPlayBlocks.Popup(new HowToPlayPopupSample
            {
                Title = "祈る",
                Caption = "攻撃カードがないとき、1 枚ドローする",
                PanelColor = new Color(0.22f, 0.16f, 0.08f, 0.94f),
                TitleColor = new Color(1f, 0.95f, 0.75f, 1f),
            }),
            HowToPlayBlocks.Subheading("リロード"),
            HowToPlayBlocks.Body(
                "同じカードが手札に 3 枚以上あると、攻撃フェイズでリロードできます。\n" +
                $"{HowToPlayRichText.Gold("リロードは行動扱いではありません")}。入れ替えたあと、攻撃や経済アクションなど別の行動が行えます。"),
            HowToPlayBlocks.Popup(new HowToPlayPopupSample
            {
                Title = "リロード",
                English = "RELOAD",
                Caption = "3枚も重なると困るだろ",
                Hint = "やめとく ／ 入れ替える",
                PanelColor = new Color(0.42f, 0.08f, 0.28f, 0.94f),
                TitleColor = new Color(1f, 0.45f, 0.85f, 1f),
            }),
            HowToPlayBlocks.Heading("防御〜次のターン"),
            HowToPlayBlocks.Body(
                "後攻プレイヤーは防御フェイズでカードを選びます。\n" +
                "攻撃力から防御力を差し引いてダメージを計算し、その後エンドフェイズになります。\n" +
                "エンドフェイズでは、状態異常の進行や召喚獣の効果が適用されます。\n" +
                "終了後、先攻と後攻を入れ替え、今度は後攻だった側の攻撃フェイズが始まります。"),
            HowToPlayBlocks.Tip(
                "ダメージは最後まで",
                "勝利条件を満たしても、反撃・同時ダメージ・死亡時発動などの処理は行われます。"));
    }

    static HowToPlayPage BuildCardRule()
    {
        return Page(
            "カードの種類と使用ルール",
            HowToPlayBlocks.Heading("カードの種類"),
            HowToPlayBlocks.Table(
                new[] { "種類", "細分", "役割" },
                new[] { HowToPlayRichText.Red("攻撃"), "通常攻撃", "攻撃の軸。同じ通常攻撃同士は組み合わせ不可。" },
                new[] { HowToPlayRichText.Red("攻撃"), "追加攻撃", "通常攻撃に重ねられる。単独でも通常攻撃扱い。" },
                new[] { HowToPlayRichText.Cyan("魔法"), "通常攻撃魔法", "MP を使って攻撃。通常攻撃魔法同士は組み合わせ不可。" },
                new[] { HowToPlayRichText.Cyan("魔法"), "追加攻撃魔法", "通常攻撃に重ねられる。単独でも使える。" },
                new[] { HowToPlayRichText.Violet("魔法"), "状態異常付与", "相手に状態異常を付ける魔法。" },
                new[] { HowToPlayRichText.Orange("魔法"), "防御魔法", "防御フェイズで使う魔法。" },
                new[] { HowToPlayRichText.Gold("防御"), "通常防御", "相手の攻撃を防ぐ。" }),
            HowToPlayBlocks.Subheading("代表カード"),
            HowToPlayBlocks.Cards(
                FlameSword,
                Gun,
                FireProminence,
                GodRage,
                SicknessMagic,
                IronClad,
                AquaShield),
            HowToPlayBlocks.Heading("組み合わせルール"),
            HowToPlayBlocks.Body(
                $"{HowToPlayRichText.Red("通常攻撃")}や{HowToPlayRichText.Cyan("通常攻撃魔法")}は、同じ枠同士を複数枚組み合わせられません。\n" +
                $"{HowToPlayRichText.Gold("追加攻撃")}や{HowToPlayRichText.Gold("追加攻撃魔法")}は、通常攻撃と組み合わせられます。単独で通常攻撃扱いにもできます。\n" +
                "アイテム系カードと大魔法カードは、他のカードと組み合わせられません。\n" +
                "組み合わせ枚数に上限はありません。一部の特殊カードはこの限りではありません。"),
            HowToPlayBlocks.Tip(
                "アイテム・大魔法は単独",
                "アイテムと大魔法は 1 枚で完結します。他のカードを重ねられません。"));
    }

    static HowToPlayPage BuildElement()
    {
        return Page(
            "属性相性",
            HowToPlayBlocks.Heading("8 つの属性"),
            HowToPlayBlocks.Body("カードには炎・水・風・雷・鋼・氷・闇・光の 8 属性があります（無属性のカードもあります）。"),
            HowToPlayBlocks.Elements(
                ElementType.Fire, ElementType.Water, ElementType.Wind, ElementType.Thunder,
                ElementType.Steel, ElementType.Ice, ElementType.Dark, ElementType.Light),
            HowToPlayBlocks.Heading("防ぎ方"),
            HowToPlayBlocks.Table(
                new[] { "攻撃属性", "防げる防御" },
                new[] { "炎・水・風・雷・鋼・氷", "同じ属性の防御だけ" },
                new[] { HowToPlayRichText.Gold("光"), "組み合わせると元の属性を残す。光の防御は幅広い属性に対応する" },
                new[] { HowToPlayRichText.Violet("闇"), "どの属性の防御でも防げる。ただし 1 でも通ると即死" },
                new[] { "無属性", "属性の制限なく防げる" }),
            HowToPlayBlocks.Heading("組み合わせるとどうなるか"),
            HowToPlayBlocks.Body(
                "攻撃も防御も、違う属性を混ぜると" + HowToPlayRichText.Gold("無属性") + "になります。\n" +
                HowToPlayRichText.Gold("光だけは例外") + "です。光を重ねても、組み合わせ元の属性が残ります（例：炎＋光＝炎）。"),
            HowToPlayBlocks.Warn(
                "闇属性は特別",
                "闇攻撃はすべての属性防御で軽減できます。しかし守りきれず 1 でもダメージを受けると即死します。"));
    }

    static HowToPlayPage BuildMagic()
    {
        return Page(
            "魔法と大魔法",
            HowToPlayBlocks.Heading("魔法カード"),
            HowToPlayBlocks.Body(
                $"魔法は {HowToPlayRichText.Mp} を消費し、同じカードを複数回使えるカードです。\n" +
                "手札から使うと魔法パネルへ移動し、カードごとに決まった使用上限まで、パネルから手札のように再利用できます。"),
            HowToPlayBlocks.Cards(FireProminence, GodRage, IronClad),
            HowToPlayBlocks.Table(
                new[] { "ルール", "内容" },
                new[] { "パネル枠", "魔法パネルは 3 枚まで。3 枚埋まると新しい魔法は使えない。" },
                new[] { "再使用", "すでにパネルにある魔法を手札から使うと、使用回数が回復する。" },
                new[] { "登録時", "手札から使った時点で 1 回消費するため、パネルには（上限 − 1）で載る。" },
                new[] { "追加ドロー", "パネル上の魔法を使うと、手札が 1 枚追加で配られる。" },
                new[] { "MP 不足", $"{HowToPlayRichText.Mp} が足りないと発動できない。" },
                new[] { "使い切り", "使用上限を使い切ると、パネルから消滅する。" }),
            HowToPlayBlocks.Heading("物理と魔法"),
            HowToPlayBlocks.Body(
                "物理攻撃と組み合わせられる魔法もありますが、魔法同士は組み合わせられません。\n" +
                "攻撃には物理攻撃と魔法攻撃があり、弾き返しや防御ができるカードが異なることがあります。\n" +
                $"{HowToPlayRichText.Gold("物理と魔法を組み合わせた場合は、物理攻撃扱い")}になります。"),
            HowToPlayBlocks.Cards(CuteMonster),
            HowToPlayBlocks.Tip(
                "無料詠唱",
                "一部の「無料詠唱」カードを併用すると、その魔法の消費 MP を 0 にできます。"),
            HowToPlayBlocks.Divider(),
            HowToPlayBlocks.Heading("大魔法"),
            HowToPlayBlocks.Body(
                "大魔法は、複数ターンの詠唱を経て発動する強力な魔法です。\n" +
                "使うと魔法パネルには行かず、決められた詠唱ターンをスキップして詠唱に費やします。詠唱ターンが 0 になると発動します。\n" +
                $"{HowToPlayRichText.Gold("使ったターンも詠唱ターンに数えます。")}"),
            HowToPlayBlocks.Cards(OmegaGalaxy),
            HowToPlayBlocks.Table(
                new[] { "詠唱中", "内容" },
                new[] { "行動制限", "攻撃・回復などはできない。相手の攻撃への防御は可能。" },
                new[] { "バリア", "大魔法ごとに固有のバリア値があり、受けたダメージをその値で減らす。" },
                new[] { "中断", "バリアが割れると詠唱は中断される。" },
                new[] { "反射", "アルティメットミラー以外の魔法反射・魔法無効化・魔法打ち払いの対象にならない。" }),
            HowToPlayBlocks.Warn(
                "バリアが割れたら詠唱失敗",
                "詠唱中にバリアを守りきれないと、大魔法は発動せずに終わります。"));
    }

    static HowToPlayPage BuildEconomy()
    {
        return Page(
            "経済アクション",
            HowToPlayBlocks.Heading("3 つのアクション"),
            HowToPlayBlocks.Sprites(
                120f,
                new[] { "UI/買", "UI/売", "UI/両替" },
                new[] { "購入", "売却", "両替" }),
            HowToPlayBlocks.Body(
                "自分の攻撃フェイズで使えます。経済アクションを行ったターンは、他の行動はできません。\n" +
                $"使用後は、自分のターンで数えて {HowToPlayRichText.Gold("5 ターンのクールタイム")} が必要です。"),
            HowToPlayBlocks.Table(
                new[] { "アクション", "解禁", "効果" },
                new[]
                {
                    HowToPlayRichText.Gold("購入"),
                    "6 ターン目以降",
                    $"相手の手札からランダムに 1 枚を選び、カードごとの金額を払って奪う。",
                },
                new[]
                {
                    HowToPlayRichText.Orange("売却"),
                    "6 ターン目以降",
                    "自分の手札 1 枚を相手に渡し、その金額をもらう。相手は拒否できない。",
                },
                new[]
                {
                    HowToPlayRichText.Cyan("両替"),
                    "開始直後から",
                    $"{HowToPlayRichText.Gp} / {HowToPlayRichText.Mp} / {HowToPlayRichText.Hp} を 1 : 1 : 1 で換えられる。",
                }),
            HowToPlayBlocks.Warn(
                "金は命より重い",
                $"売却された側は拒否できません。{HowToPlayRichText.Gp} が足りない分は {HowToPlayRichText.Mp}、それでも足りなければ {HowToPlayRichText.Hp} から支払われます。これにより HP が 0 になると死亡します。"),
            HowToPlayBlocks.Tip(
                "購入・売却の解禁",
                "購入と売却は、後攻プレイヤーの 3 手目（表示ターン 6）から使えるようになります。両替だけは最初から使えます。"));
    }

    static HowToPlayPage BuildReactive()
    {
        return Page(
            "「弾き返し」",
            HowToPlayBlocks.Heading("「弾き返し」「打ち払い」「無効化」"),
            HowToPlayBlocks.Body("相手の攻撃に対して、特殊な反撃ができるカードがあります。弾き返した攻撃を、さらに弾き返すこともできます。"),
            HowToPlayBlocks.Table(
                new[] { "種類", "効果" },
                new[] { HowToPlayRichText.Cyan("弾き返し"), "相手に攻撃を跳ね返す。" },
                new[] { HowToPlayRichText.Gold("打ち払い"), "相手か自分のどちらかに攻撃を跳ね返す。" },
                new[] { HowToPlayRichText.Violet("無効化"), "相手の攻撃を完全に無力化する。" }),
            HowToPlayBlocks.Subheading("代表カード"),
            HowToPlayBlocks.Cards(MirrorSword, MirrorArmor, WalkureShield, IronClad, UltimateMirror),
            HowToPlayBlocks.Gold(
                "アルティメットミラー",
                "いかなるカードも跳ね返します。「購入」「売却」さえ跳ね返せます。"),
            HowToPlayBlocks.Body(
                "物理攻撃と魔法攻撃では、弾き返し・無効化・打ち払いができるカードが異なることがあります。\n" +
                "大魔法は、アルティメットミラー以外の魔法反射・魔法無効化・魔法打ち払いの対象になりません。"));
    }

    static HowToPlayPage BuildStatus()
    {
        return Page(
            "状態異常",
            HowToPlayBlocks.Heading("15 種の状態異常"),
            HowToPlayBlocks.Body(
                "状態異常は自然には治りません。特定の回復カードでのみ治療できます。\n" +
                $"{HowToPlayRichText.Red("病")} と {HowToPlayRichText.Orange("眼精疲労")} は、同じ系統を重ねると一段階進行します。\n" +
                $"{HowToPlayRichText.Red("楽園病")} の状態で病系統を受けると即死します。"),
            HowToPlayBlocks.StatusList(
                HowToPlayBlocks.Status(StatusEffectType.Sickness,
                    $"自分の攻撃フェイズ終了後、{HowToPlayRichText.Hp} に 1 ダメージ。または 5% で重病へ進行。"),
                HowToPlayBlocks.Status(StatusEffectType.SevereSickness,
                    $"自分の攻撃フェイズ終了後、{HowToPlayRichText.Hp} に 3 ダメージ。または 5% で煉獄病へ進行。"),
                HowToPlayBlocks.Status(StatusEffectType.PurgatorySickness,
                    $"自分の攻撃フェイズ終了後、{HowToPlayRichText.Hp} に 5 ダメージ。または 5% で楽園病へ進行。"),
                HowToPlayBlocks.Status(StatusEffectType.ParadiseSickness,
                    $"自分の攻撃フェイズ終了後、{HowToPlayRichText.Hp} に 5 ダメージ。または 10% で残り HP 分のダメージを受け即死。"),
                HowToPlayBlocks.Status(StatusEffectType.Weaken,
                    "攻撃カードで与えるダメージが半減する。"),
                HowToPlayBlocks.Status(StatusEffectType.EyeStrain,
                    $"魔法の消費 {HowToPlayRichText.Mp} が 2 倍になる。同じ系統を重ねると一段階進行する。"),
                HowToPlayBlocks.Status(StatusEffectType.ClusterHeadache,
                    "魔法が詠唱できない。"),
                HowToPlayBlocks.Status(StatusEffectType.Smoke,
                    "攻撃カードの命中率が −25%。"),
                HowToPlayBlocks.Status(StatusEffectType.Misfortune,
                    "相手の攻撃の命中率が常に 100% になる。"),
                HowToPlayBlocks.Status(StatusEffectType.Freeze,
                    "攻撃フェイズでの攻撃不可となり、ターンをスキップする（相手の攻撃への防御は可能）。付与カードに持続ターンが記されている。"),
                HowToPlayBlocks.Status(StatusEffectType.Fog,
                    $"お互いの {HowToPlayRichText.Hp}/{HowToPlayRichText.Mp} と、相手の手札枚数がわからなくなる。"),
                HowToPlayBlocks.Status(StatusEffectType.Confusion,
                    "攻撃・回復などの対象が自分と相手のランダムになる。防御・反射・保護、顕現スキルは対象外。"),
                HowToPlayBlocks.Status(StatusEffectType.Intervention,
                    "自分の攻撃フェイズ終了後、25% の確率でランダムなカードが相手を対象に発動する。"),
                HowToPlayBlocks.Status(StatusEffectType.CurseBind,
                    "呪縛中、加護スキルは無効化される。"),
                HowToPlayBlocks.Status(StatusEffectType.Restraint,
                    "防御カードを 1 ターンに 1 枚しか使えない。")),
            HowToPlayBlocks.Tip(
                "凍結について",
                "公式名は「凍結」です。攻撃フェイズを飛ばしますが、防御はできます。"));
    }

    static HowToPlayPage BuildSummons()
    {
        return Page(
            "召喚獣と窮地状態",
            HowToPlayBlocks.Heading("召喚獣"),
            HowToPlayBlocks.Body(
                "バトル前に召喚獣を 1 体選びます。召喚獣には加護スキル（パッシブ）とスペシャルスキル（アルティメット）があります。"),
            HowToPlayBlocks.Summons(
                "Summons/Ifrit",
                "Summons/Garuda",
                "Summons/Reviathan",
                "Summons/Indra",
                "Summons/Siva",
                "Summons/Bahamut",
                "Summons/Diabolos",
                "Summons/Arcadias",
                "Summons/Ordin",
                "Summons/Naga"),
            HowToPlayBlocks.Table(
                new[] { "スキル", "内容" },
                new[] { HowToPlayRichText.Gold("加護スキル"), "試合を通して発動する常在能力。" },
                new[]
                {
                    HowToPlayRichText.Red("スペシャルスキル"),
                    "窮地状態のときだけ使える一発逆転技。試合中 1 回のみ。使ったターンは他の行動ができない。",
                }),
            HowToPlayBlocks.Heading("窮地状態"),
            HowToPlayBlocks.Body(
                "窮地状態は、自分のターン開始時に抽選されます。一度窮地になると、その試合が終わるまで解除されません。\n" +
                "スペシャルスキルは、この状態になってはじめて発動できます。"),
            HowToPlayBlocks.Table(
                new[] { "条件の目安", "起きやすい状況" },
                new[] { "リソース不足", $"{HowToPlayRichText.Hp}+{HowToPlayRichText.Mp}+{HowToPlayRichText.Gp} の合計が少ない（10 以下なら確定）。" },
                new[] { "HP 差", "相手より HP が 20 以上低く、それが自分ターンで 3 回続く。" },
                new[] { "総合差", "相手の HP+MP+GP 合計が自分より大きく開いている。" },
                new[] { "手札差", "自分の手札が 10 枚未満で、相手より枚数が大きく少ない。" },
                new[] { "状態異常", "煉獄病・混乱・衰弱など、重い状態異常を受けている。" },
                new[] { "長期戦", "50 ターンを超えると、成立している条件ごとにさらに確率が上がる。" }),
            HowToPlayBlocks.Warn(
                "一度きりの逆転",
                "スペシャルスキルは試合中 1 回だけです。使ったターンは攻撃も経済アクションもできません。温存するか、勝負をかけるかは状況次第です。"));
    }
}
