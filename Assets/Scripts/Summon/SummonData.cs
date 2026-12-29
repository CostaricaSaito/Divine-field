using UnityEngine;
using UnityEngine.Serialization;
using TMPro;

[System.Serializable]
public sealed class UltimateCutInStyle
{
    public enum TitleLayout { Horizontal, Vertical }
    public TitleLayout titleLayout;
    public string[] chant = new string[4];
    public string upperTitle, lowerTitle, upperEnglish, lowerEnglish;
    public Color accent = Color.red;
    public Color shadow = new Color(0.3f, 0, 0);
    [Tooltip("Face coordinates in the front sprite, measured from bottom left.")]
    public Vector2 face = new Vector2(0.5f, 0.5f);
    public float faceScale = 1.82f;
    public Vector2 portraitPivot = new Vector2(0.5f, 0.5f);
    public bool entersFromLeft;
    [Range(0, 1)] public float chantBlurBoost;

    public bool IsConfigured => chant != null && chant.Length == 4
        && System.Array.TrueForAll(chant, line => !string.IsNullOrWhiteSpace(line))
        && !string.IsNullOrEmpty(upperTitle) && !string.IsNullOrEmpty(lowerTitle)
        && !string.IsNullOrEmpty(upperEnglish) && !string.IsNullOrEmpty(lowerEnglish);
}

[System.Serializable]
public class SummonTextStyle
{
    public Color fontColor = Color.white;
    public bool useGradient = false;
    public Color topColor = Color.white;
    public Color bottomColor = Color.white;
    public Color outlineColor = Color.black;
    [Range(0, 1)] public float outlineThickness = 0.0f;
    [Range(-1, 1)] public float faceDilate = 0.0f;
}

[CreateAssetMenu(fileName = "NewSummonData", menuName = "DivineField/SummonData")]
public class SummonData : ScriptableObject
{
    [TextArea(2, 4)]
    public string summonName;

    [Tooltip("NewSummon subtitle (e.g. Flame Beast).")]
    public string summonNameSubtitle;

    [Tooltip("NewSummon English name.")]
    public string summonNameEng;

    [Tooltip("Stable id for stats/network (e.g. garuda). Empty uses asset name.")]
    [SerializeField]
    private string summonId;

    /// <summary>Stable summon id for stats/network.</summary>
    public string StableSummonId =>
        string.IsNullOrWhiteSpace(summonId) ? name : summonId.Trim();

    [TextArea(2, 4)]
    public string description;

    [Header("Passive Skill (加護スキル)")]
    public string passiveSkillName;

    [TextArea(2, 4)]
    public string passiveSkillDescription;

    public Sprite characterSprite;
    public Sprite backgroundSprite;
    public Sprite foregroundSprite;

    [Tooltip("Battle status icon. Falls back to characterSprite.")]
    public Sprite summonIcon;
    public AudioClip summonSE;

    /// <summary>
    /// Battle status icon sprite. Uses summonIcon if set, otherwise characterSprite.
    /// </summary>
    public Sprite GetBattleStatusIconSprite()
    {
        return summonIcon != null ? summonIcon : characterSprite;
    }

    [Header("Text Style")]
    [Tooltip("Shared by NewSummon name/subtitle/skill names and battle popup skill name.")]
    public SummonTextStyle textStyle;

    [Header("Ultimate Skill (アルティメットスキル)")]
    [FormerlySerializedAs("specialSkillName")]
    public string ultimateSkillName;

    [TextArea(2, 4)]
    [FormerlySerializedAs("specialSkillDescription")]
    public string ultimateSkillDescription;

    [Tooltip("Description style for battle ultimate skill popup.")]
    [FormerlySerializedAs("popupSkillDescStyle")]
    public SummonTextStyle ultimateSkillPopupDescStyle;

    [FormerlySerializedAs("specialSkillCutInSprite")]
    public Sprite ultimateSkillCutInSprite;

    [FormerlySerializedAs("specialSkillSE")]
    public AudioClip ultimateSkillSE;

    [Header("Ultimate skill after card reveal")]
    public UnityEngine.Video.VideoClip ultimateIntroVideo;
    public Sprite ultimatePortrait;
    public AudioClip ultimateTheme;
    public UltimateCutInStyle ultimateCutIn;
    public bool HasUltimateCutIn => ultimateCutIn != null && ultimateCutIn.IsConfigured
        && ultimateSkillCutInSprite != null && ultimatePortrait != null;

    [Tooltip("Optional CardType.Ultimate card resolved when the ultimate skill uses card combat.")]
    [FormerlySerializedAs("manifestationCard")]
    public CardData ultimateSkillCard;

    [Header("Passive blessing (runtime)")]
    [SerializeField]
    [Tooltip("Auto: resolve by asset name. None disables. Explicit modes available.")]
    private SummonPassiveBlessingMode passiveBlessingMode = SummonPassiveBlessingMode.AutoByAssetName;

    /// <summary>
    /// Returns blessing instance for the configured mode.
    /// </summary>
    public SummonPassiveBlessing GetEffectivePassiveBlessing()
    {
        return SummonPassiveBlessingFallback.ResolveMode(passiveBlessingMode, name);
    }

    /// <summary>
    /// Whether Garuda lifecycle rules apply.
    /// </summary>
    public bool IsGarudaLifecycle()
    {
        if (passiveBlessingMode == SummonPassiveBlessingMode.Garuda) return true;
        return name == "Garuda";
    }

    /// <summary>
    /// Whether Diabolos Dark Preparation opening applies.
    /// </summary>
    public bool IsDiabolosDarkPreparation()
    {
        if (passiveBlessingMode == SummonPassiveBlessingMode.Diabolos) return true;
        return name == "Diabolos";
    }

    /// <summary>
    /// Whether Indra turn-end hand destroy lifecycle applies.
    /// </summary>
    public bool IsIndraLifecycle()
    {
        if (passiveBlessingMode == SummonPassiveBlessingMode.Indra) return true;
        return name == "Indra" || StableSummonId == "indra";
    }

    /// <summary>
    /// Whether Shiva ice barrier (opponent draw → FROZEN) passive applies.
    /// </summary>
    public bool IsShivaIceBarrier()
    {
        if (passiveBlessingMode == SummonPassiveBlessingMode.Shiva) return true;
        return name == "Siva" || StableSummonId == "siva";
    }

    /// <summary>
    /// Whether Arcadias always-hit passive applies (attack phase primary, counters, reflect/parry).
    /// </summary>
    public bool IsArcadiasAlwaysHit()
    {
        if (passiveBlessingMode == SummonPassiveBlessingMode.Arcadias) return true;
        return name == "Arcadias" || StableSummonId == "arcadias";
    }

    /// <summary>Whether Odin slash reflect passive (切り払い) applies on qualifying incoming attacks.</summary>
    public bool IsOrdinSlashReflect()
    {
        if (passiveBlessingMode == SummonPassiveBlessingMode.Ordin) return true;
        return name == "Ordin" || StableSummonId == "ordin";
    }

    /// <summary>Whether Bahamut Maelstrom passive lifecycle applies.</summary>
    public bool IsBahamut() => BahamutRules.IsBahamut(this);

    public void ApplyStyleTo(TMPro.TMP_Text text, SummonTextStyle style)
    {
        if (text == null || style == null) return;

        text.color = style.fontColor;

        text.enableVertexGradient = style.useGradient;
        if (style.useGradient)
        {
            text.colorGradient = new TMPro.VertexGradient(
                style.topColor, style.topColor,
                style.bottomColor, style.bottomColor
            );
        }

        var mat = text.fontMaterial;
        if (mat != null)
        {
            mat.SetFloat(TMPro.ShaderUtilities.ID_OutlineWidth, style.outlineThickness);
            mat.SetColor(TMPro.ShaderUtilities.ID_OutlineColor, style.outlineColor);
            mat.SetFloat(TMPro.ShaderUtilities.ID_FaceDilate, style.faceDilate);
        }
    }
}
