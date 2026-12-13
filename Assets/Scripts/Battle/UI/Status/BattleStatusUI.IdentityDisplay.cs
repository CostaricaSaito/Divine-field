using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Player / opponent names and rank icons (header + bottom status rows).
/// </summary>
public partial class BattleStatusUI
{
    [Header("画面上部 名前バー（未割当時はシーンルート以下を名前検索）")]
    [SerializeField] private Transform headerSearchRoot;
    [SerializeField] private TMP_Text headerPlayerNameText;
    [SerializeField] private TMP_Text headerOpponentNameText;
    [SerializeField] private Image headerPlayerRankIcon;
    [SerializeField] private Image headerOpponentRankIcon;

    /// <summary>
    /// Sets player and opponent names on all bound name labels; rank icons only for online matches.
    /// </summary>
    public void RefreshIdentityDisplay(PlayerStatus player, PlayerStatus enemy)
    {
        ResolveIdentityReferences();

        string playerName = player != null ? player.DisplayName : ResolvePlayerNameFromProfile();
        string opponentName = enemy != null ? enemy.DisplayName : ResolveOpponentNameFromProfile();

        ApplyNameText(playerNameText, playerName);
        ApplyNameText(enemyNameText, opponentName);
        ApplyNameText(headerPlayerNameText, playerName);
        ApplyNameText(headerOpponentNameText, opponentName);

        if (!OnlineMatchContext.IsOnline)
        {
            SetRankIconVisible(headerPlayerRankIcon, false);
            SetRankIconVisible(headerOpponentRankIcon, false);
            RestoreDefaultNameColor(playerNameText);
            RestoreDefaultNameColor(enemyNameText);
            RestoreDefaultNameColor(headerPlayerNameText);
            RestoreDefaultNameColor(headerOpponentNameText);
            return;
        }

        EnsureHeaderOpponentRankIconFromTemplate();

        var settings = RankIconSettings.Resolve();
        if (settings == null)
        {
            SetRankIconVisible(headerPlayerRankIcon, false);
            SetRankIconVisible(headerOpponentRankIcon, false);
            return;
        }

        int playerRp = ResolvePlayerRpFromProfile();
        int opponentRp = Mathf.Max(0, OnlineMatchContext.RemoteRankPoints);
        var playerAccent = settings.GetAccentColorForRp(playerRp);
        var opponentAccent = settings.GetAccentColorForRp(opponentRp);

        ApplyNameAccent(playerNameText, playerAccent);
        ApplyNameAccent(enemyNameText, playerAccent);
        ApplyNameAccent(headerPlayerNameText, playerAccent);
        ApplyNameAccent(headerOpponentNameText, opponentAccent);

        SetRankIcon(headerPlayerRankIcon, settings.GetIconForRp(playerRp));
        SetRankIcon(headerOpponentRankIcon, settings.GetIconForRp(opponentRp));
    }

    void ResolveIdentityReferences()
    {
        if (headerSearchRoot == null)
            headerSearchRoot = transform.root;

        if (headerPlayerNameText == null)
            headerPlayerNameText = FindIdentityTmp("PlayerNameText") ?? FindIdentityTmpUnderNameBar("PlayerName");
        if (headerOpponentNameText == null)
            headerOpponentNameText = FindIdentityTmp("OpponentNameText") ?? FindIdentityTmpUnderNameBar("OpponentName");

        if (headerPlayerRankIcon == null)
            headerPlayerRankIcon = FindIdentityImage("PlayerRankIcon") ?? FindIdentityRankIconUnderNameBar("PlayerName");
        if (headerOpponentRankIcon == null)
            headerOpponentRankIcon = FindIdentityImage("OpponentRankIcon") ?? FindIdentityRankIconUnderNameBar("OpponentName");
    }

    void EnsureHeaderOpponentRankIconFromTemplate()
    {
        if (headerOpponentRankIcon != null || headerPlayerRankIcon == null)
            return;

        Transform opponentBar = headerOpponentNameText != null
            ? headerOpponentNameText.transform.parent
            : FindIdentityNamedTransform("OpponentName");
        if (opponentBar == null)
            return;

        var cloneGo = Instantiate(headerPlayerRankIcon.gameObject, opponentBar);
        cloneGo.name = "OpponentRankIcon";

        var srcRt = headerPlayerRankIcon.rectTransform;
        var dstRt = cloneGo.GetComponent<RectTransform>();
        if (srcRt != null && dstRt != null)
        {
            dstRt.anchorMin = srcRt.anchorMin;
            dstRt.anchorMax = srcRt.anchorMax;
            dstRt.pivot = srcRt.pivot;
            dstRt.anchoredPosition = srcRt.anchoredPosition;
            dstRt.sizeDelta = srcRt.sizeDelta;
            dstRt.localScale = srcRt.localScale;
        }

        headerOpponentRankIcon = cloneGo.GetComponent<Image>();
    }

    TMP_Text FindIdentityTmp(string objectName) => FindIdentityComp<TMP_Text>(objectName);

    TMP_Text FindIdentityTmpUnderNameBar(string barObjectName)
    {
        var bar = FindIdentityNamedTransform(barObjectName);
        return bar != null ? bar.GetComponentInChildren<TMP_Text>(true) : null;
    }

    Image FindIdentityRankIconUnderNameBar(string barObjectName)
    {
        var bar = FindIdentityNamedTransform(barObjectName);
        if (bar == null)
            return null;

        foreach (var image in bar.GetComponentsInChildren<Image>(true))
        {
            if (image.gameObject == bar.gameObject)
                continue;
            return image;
        }

        return null;
    }

    Image FindIdentityImage(string objectName) => FindIdentityComp<Image>(objectName);

    Transform FindIdentityNamedTransform(string objectName)
    {
        if (headerSearchRoot == null || string.IsNullOrEmpty(objectName))
            return null;

        foreach (var t in headerSearchRoot.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == objectName)
                return t;
        }

        return null;
    }

    T FindIdentityComp<T>(string objectName) where T : Component
    {
        var t = FindIdentityNamedTransform(objectName);
        return t != null ? t.GetComponent<T>() : null;
    }

    static string ResolvePlayerNameFromProfile()
    {
        if (GameProfile.I != null)
            return GameProfile.I.PlayerName;

        PlayerProfileService.EnsureLoaded();
        return PlayerProfileService.Data.displayName;
    }

    static string ResolveOpponentNameFromProfile()
    {
        if (GameProfile.I != null)
            return GameProfile.I.EnemyName;

        if (OnlineMatchContext.IsOnline && !string.IsNullOrWhiteSpace(OnlineMatchContext.RemotePlayerName))
            return OnlineMatchContext.RemotePlayerName;

        return "対敵者";
    }

    static int ResolvePlayerRpFromProfile()
    {
        if (GameProfile.I != null)
            return GameProfile.I.CurrentRP;

        PlayerProfileService.EnsureLoaded();
        return Mathf.Max(0, PlayerProfileService.Data.currentRp);
    }

    static void ApplyNameText(TMP_Text target, string value)
    {
        if (target != null)
            target.text = value ?? string.Empty;
    }

    static void ApplyNameAccent(TMP_Text target, Color color)
    {
        if (target != null)
            target.color = color;
    }

    static void RestoreDefaultNameColor(TMP_Text target)
    {
        if (target != null)
            target.color = Color.white;
    }

    static void SetRankIcon(Image target, Sprite sprite)
    {
        if (target == null)
            return;

        target.sprite = sprite;
        SetRankIconVisible(target, sprite != null);
    }

    static void SetRankIconVisible(Image target, bool visible)
    {
        if (target == null)
            return;

        target.enabled = visible;
        target.gameObject.SetActive(visible);
    }
}