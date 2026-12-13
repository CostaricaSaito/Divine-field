using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// ExchangeConfirmPopUP on a CardDisplayPanel (player or enemy).
/// </summary>
public static class ExchangeConfirmPresentation
{
    private const string PrefabResourcePath = "Prefab/ExchangeConfirmPopUP";

    public static async Task PlayAsync(
        Side side,
        int beforeHp,
        int beforeMp,
        int beforeGp,
        int afterHp,
        int afterMp,
        int afterGp,
        PlayerStatus applyToStatus,
        CancellationToken cancellationToken = default)
    {
        // Commit after-stats as soon as the presentation starts so online peers stay in sync
        // even if the popup is still counting.
        ApplyStatsIfNeeded(applyToStatus, afterHp, afterMp, afterGp);

        GameObject prefab = ResolvePrefab();
        if (prefab == null)
        {
            Debug.LogWarning("[ExchangeConfirmPresentation] ExchangeConfirmPopUP prefab is missing");
            return;
        }

        Transform parent = ResolveParent(side);
        if (parent == null)
        {
            Debug.LogWarning($"[ExchangeConfirmPresentation] CardDisplayPanel missing for {side}");
            return;
        }

        var go = Object.Instantiate(prefab, parent, false);
        ApplyPanelCenterLayout(go.transform as RectTransform);

        var confirmUI = go.GetComponent<ExchangeConfirmPopupUI>();
        if (confirmUI == null)
        {
            Debug.LogWarning("[ExchangeConfirmPresentation] ExchangeConfirmPopupUI is missing");
            Object.Destroy(go);
            return;
        }

        try
        {
            await confirmUI.PlayConfirmSequenceAsync(
                beforeHp, beforeMp, beforeGp,
                afterHp, afterMp, afterGp,
                cancellationToken);
        }
        finally
        {
            if (go != null)
                Object.Destroy(go);
        }
    }

    private static void ApplyStatsIfNeeded(PlayerStatus status, int afterHp, int afterMp, int afterGp)
    {
        if (status == null) return;
        status.currentHP = Mathf.Max(afterHp, 0);
        status.currentMP = Mathf.Clamp(afterMp, 0, status.maxMP);
        status.currentGP = Mathf.Clamp(afterGp, 0, status.maxGP);
    }

    private static GameObject ResolvePrefab()
    {
        if (BattleUIManager.I != null)
        {
            var fromUi = BattleUIManager.I.GetExchangeConfirmPopupPrefab();
            if (fromUi != null) return fromUi;
        }

        return Resources.Load<GameObject>(PrefabResourcePath);
    }

    private static Transform ResolveParent(Side side)
    {
        if (BattleUIManager.I == null) return null;
        return side == Side.Player
            ? BattleUIManager.I.GetPlayerCardDisplayPanel()
            : BattleUIManager.I.GetEnemyCardDisplayPanel();
    }

    private static void ApplyPanelCenterLayout(RectTransform rt)
    {
        if (rt == null) return;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.localScale = Vector3.one;
        rt.SetAsLastSibling();
    }
}