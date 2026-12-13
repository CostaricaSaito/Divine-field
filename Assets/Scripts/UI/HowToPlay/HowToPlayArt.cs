using UnityEngine;

/// <summary>How-to-play illustrations: card art, UI icons, status icons, summon portraits.</summary>
public static class HowToPlayArt
{
    const string StatusIconSettingsPath = "HowToPlay/StatusEffectIcons";

    static StatusEffectIconSettings _statusIcons;
    static bool _statusIconsTried;

    public static Sprite Card(string resourcesPath)
    {
        if (string.IsNullOrEmpty(resourcesPath)) return null;
        var data = Resources.Load<CardData>(resourcesPath);
        return data != null ? data.cardImage : null;
    }

    public static CardData LoadCard(string resourcesPath)
    {
        if (string.IsNullOrEmpty(resourcesPath)) return null;
        return Resources.Load<CardData>(resourcesPath);
    }

    public static Sprite Ui(string resourcesPath)
    {
        if (string.IsNullOrEmpty(resourcesPath)) return null;
        return Resources.Load<Sprite>(resourcesPath);
    }

    public static Sprite Element(ElementType element) => ElementHelper.LoadIcon(element);

    public static Sprite Status(StatusEffectType type)
    {
        var settings = StatusIcons();
        return settings != null ? settings.GetIcon(type) : null;
    }

    public static Sprite Summon(string resourcesPath)
    {
        if (string.IsNullOrEmpty(resourcesPath)) return null;
        var data = Resources.Load<SummonData>(resourcesPath);
        return data != null ? data.GetBattleStatusIconSprite() : null;
    }

    public static SummonData LoadSummon(string resourcesPath)
    {
        if (string.IsNullOrEmpty(resourcesPath)) return null;
        return Resources.Load<SummonData>(resourcesPath);
    }

    static StatusEffectIconSettings StatusIcons()
    {
        if (_statusIconsTried) return _statusIcons;
        _statusIconsTried = true;
        _statusIcons = Resources.Load<StatusEffectIconSettings>(StatusIconSettingsPath);
        return _statusIcons;
    }
}
