using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Sell confirm follow-through: seller SoldPopup, then buyer SoldOkaiagePopup and card handoff.
/// Timings and SE follow <see cref="BuyPurchasePresentation"/>.
/// </summary>
public static class SellPresentation
{
    private const string SellerPrefabPath = "Prefab/SoldPopup";
    private const string BuyerPrefabPath = "Prefab/SoldOkaiagePopup";

    private const float SellerFrameFadeSeconds = 0.35f;
    private const float SellerCardRevealDelaySeconds = 0.5f;
    private const float SellerGpRevealDelaySeconds = 0.2f;
    private const float SellerChromeFadeSeconds = 0.35f;
    private const float AfterDefenseWaitSeconds = 1f;
    private const float TextPopSeconds = 0.2f;
    private const float MessageAfterSoldFadeSeconds = 0.9f;
    private const float BeforePriceWaitSeconds = 0.5f;
    private const float SlotHandoffSeconds = 1f;
    private const float ChromeFadeInSeconds = 0.35f;
    private const float AfterChromeRevealWaitSeconds = 0.2f;
    private const float BeforeCountdownWaitSeconds = 0.3f;
    private const float ProgressSeconds = 2f;
    private const float BeforeSliderWaitSeconds = 0.5f;
    private const float PopupDismissFadeSeconds = 0.5f;
    private const float ResourceLabelCrossfadeSeconds = 0.35f;
    private const float PaymentCountdownSeconds = 0.45f;
    private const float GoldBounceDownPixels = 10f;
    private const float GoldBounceOvershootPixels = 14f;
    private const float GoldBounceDownSeconds = 0.09f;
    private const float GoldBounceOvershootSeconds = 0.13f;
    private const float GoldBounceSettleSeconds = 0.16f;
    private const float PopStartScale = 1.65f;
    private const float DefaultSellerPopupSlideSeconds = 0.5f;

    private static readonly Color GpStatusLabelColor = new Color(0.9960785f, 1f, 0f, 1f);
    private static readonly Color MpStatusLabelColor = new Color(0f, 1f, 1f, 1f);
    private static readonly Color HpStatusLabelColor = new Color(1f, 0f, 0f, 1f);
    private static readonly Color GoldHpDepletedColor = new Color(1f, 0f, 0f, 1f);

    public static async Task<GameObject> ShowSellerPopupAsync(
        bool sellerIsPlayer,
        CardData soldCard,
        CancellationToken cancellationToken = default)
    {
        GameObject prefab = Resources.Load<GameObject>(SellerPrefabPath);
        if (prefab == null)
        {
            Debug.LogWarning("[SellPresentation] SoldPopup prefab is missing");
            return null;
        }

        Transform parent = ResolvePanel(sellerIsPlayer ? Side.Player : Side.Enemy);
        if (parent == null)
        {
            Debug.LogWarning("[SellPresentation] Seller CardDisplayPanel is missing");
            return null;
        }

        var go = Object.Instantiate(prefab, parent, false);
        ApplyPanelCenterLayout(go.transform as RectTransform);
        PrepareSellerPopup(go, soldCard);

        SoundEffectCatalogSO.Get()?.PlayBuyStart();

        var confirmPopup = FindDeep(go.transform, "ConfirmPopup");
        if (confirmPopup != null)
        {
            await FadeCanvasGroupAsync(
                GetOrAddCanvasGroup(confirmPopup.gameObject),
                1f,
                SellerFrameFadeSeconds,
                cancellationToken);
        }

        await DelaySecondsAsync(SellerCardRevealDelaySeconds, cancellationToken);

        SoundEffectCatalogSO.Get()?.PlayDecisionButton3();
        await FadeInChromeByNames(go, SellerChromeFadeSeconds, cancellationToken, "SoldCardImage");

        await DelaySecondsAsync(SellerGpRevealDelaySeconds, cancellationToken);
        await FadeInChromeByNames(
            go,
            SellerChromeFadeSeconds,
            cancellationToken,
            "GPtext",
            "GP",
            "GP_value");

        return go;
    }

    public static void RefreshSellerPopup(GameObject popup, CardData soldCard)
    {
        if (popup == null || soldCard == null) return;

        var image = ImageOf(FindDeep(popup.transform, "SoldCardImage"));
        if (image != null)
        {
            image.sprite = soldCard.cardImage;
            image.preserveAspect = true;
            image.enabled = true;
            image.color = Color.white;
        }

        var value = TextOf(FindDeep(popup.transform, "GP_value"));
        if (value != null)
            value.text = Mathf.Max(0, soldCard.cardValue).ToString();
    }

    public static async Task SlideSellerPopupToSideAsync(
        GameObject popup,
        Side targetSide,
        float durationSeconds,
        CancellationToken ct)
    {
        if (popup == null) return;
        var rt = popup.transform as RectTransform;
        var targetParent = ResolvePanel(targetSide);
        if (rt == null || targetParent == null) return;

        Vector3 startWorld = rt.position;
        rt.SetParent(targetParent, worldPositionStays: true);
        ApplyPanelCenterLayout(rt);
        Vector3 endWorld = rt.position;
        rt.position = startWorld;

        float dur = Mathf.Max(0.01f, durationSeconds > 0f ? durationSeconds : DefaultSellerPopupSlideSeconds);
        float elapsed = 0f;
        while (elapsed < dur)
        {
            ct.ThrowIfCancellationRequested();
            elapsed += Time.unscaledDeltaTime;
            float t = EaseInOutCubic(Mathf.Clamp01(elapsed / dur));
            rt.position = Vector3.Lerp(startWorld, endWorld, t);
            await Task.Yield();
        }

        ApplyPanelCenterLayout(rt);
    }

    public static async Task<SellPresentationOutcome> PlayAfterDefenseAsync(
        GameObject sellerPopup,
        bool sellerIsPlayer,
        CardData soldCard,
        int buyerCurrentGp,
        int buyerCurrentMp,
        int buyerCurrentHp,
        CancellationToken cancellationToken = default)
    {
        if (soldCard == null) return SellPresentationOutcome.None;

        await DelaySecondsAsync(AfterDefenseWaitSeconds, cancellationToken);

        GameObject buyerPopup = ShowBuyerPopup(sellerIsPlayer);
        if (buyerPopup == null) return SellPresentationOutcome.None;

        try
        {
            SoundEffectCatalogSO.Get()?.PlayBuyOkaiageOpen();

            var message = FindDeep(buyerPopup.transform, "Message");
            var bar = FindDeep(buyerPopup.transform, "Bar");
            var gpLabel = FindDeep(buyerPopup.transform, "GP");
            var currentLabel = FindDeep(buyerPopup.transform, "Current");
            var goldT = FindDeep(buyerPopup.transform, "SoldCardGold");
            var soldImageT = FindDeep(buyerPopup.transform, "SoldCardImage");

            if (message != null) message.gameObject.SetActive(true);
            if (bar != null) bar.gameObject.SetActive(true);
            if (gpLabel != null) gpLabel.gameObject.SetActive(false);
            if (currentLabel != null) currentLabel.gameObject.SetActive(false);
            if (goldT != null) goldT.gameObject.SetActive(false);
            PrepareBuyerCardSlot(soldImageT);

            await PlayPopInTextAsync(TextOf(message), TextPopSeconds, cancellationToken);
            await DelaySecondsAsync(BeforePriceWaitSeconds, cancellationToken);

            var paymentPlan = SellSettlement.Plan(
                Mathf.Max(0, soldCard.cardValue),
                buyerCurrentGp,
                buyerCurrentMp,
                buyerCurrentHp);

            var sellerSlot = sellerPopup != null
                ? ImageOf(FindDeep(sellerPopup.transform, "SoldCardImage"))
                : null;
            var sellerImageRoot = sellerPopup != null
                ? FindDeep(sellerPopup.transform, "SoldCardImage")
                : null;
            var buyerSlot = ImageOf(soldImageT);

            var sellerGpFadeTargets = new List<Transform>();
            if (sellerPopup != null)
            {
                sellerGpFadeTargets.Add(FindDeep(sellerPopup.transform, "GPtext"));
                sellerGpFadeTargets.Add(FindDeep(sellerPopup.transform, "GP"));
                sellerGpFadeTargets.Add(FindDeep(sellerPopup.transform, "GP_value"));
            }

            Task buyerPaymentTask = PlayOkaiageBuyerPaymentAsync(
                gpLabel,
                currentLabel,
                goldT,
                paymentPlan,
                PaymentCountdownSeconds,
                cancellationToken);

            Task sellerGpFadeTask = FadeOutTransformsAsync(
                sellerGpFadeTargets, SlotHandoffSeconds, cancellationToken);

            await Task.WhenAll(
                buyerPaymentTask,
                sellerGpFadeTask,
                PlaySellerSlotFadeOutAsync(sellerSlot, sellerImageRoot, soldCard.cardImage, cancellationToken),
                PlayBuyerSlotSlideInAsync(buyerSlot, soldCard.cardImage, cancellationToken));

            HideTransforms(sellerGpFadeTargets);

            if (sellerPopup != null)
            {
                var messageAfterSoldT = FindDeep(sellerPopup.transform, "MessageAfterSold");
                if (messageAfterSoldT != null)
                {
                    messageAfterSoldT.gameObject.SetActive(true);
                    await PlayCharacterFadeInTextAsync(
                        TextOf(messageAfterSoldT), MessageAfterSoldFadeSeconds, cancellationToken);
                }
            }

            SoundEffectCatalogSO.Get()?.PlaySellConvenienceStore();

            if (paymentPlan.BuyerHpDepleted)
            {
                await FadeOutPopupRootsAsync(
                    PopupDismissFadeSeconds,
                    cancellationToken,
                    sellerPopup,
                    buyerPopup);
                return new SellPresentationOutcome(buyerHpDepleted: true);
            }

            await DelaySecondsAsync(BeforeSliderWaitSeconds, cancellationToken);

            var sliderRoot = sellerPopup != null ? FindDeep(sellerPopup.transform, "Slider") : null;
            var slider = sliderRoot != null ? sliderRoot.GetComponent<Slider>() : null;
            if (sliderRoot != null)
                sliderRoot.gameObject.SetActive(true);
            await AnimateSliderAsync(slider, ProgressSeconds, cancellationToken);

            await FadeOutPopupRootsAsync(
                PopupDismissFadeSeconds,
                cancellationToken,
                sellerPopup,
                buyerPopup);

            return new SellPresentationOutcome(buyerHpDepleted: false);
        }
        finally
        {
            SoundEffectPlayer.I?.StopLooping();
            if (buyerPopup != null)
                UnityEngine.Object.Destroy(buyerPopup);
        }
    }

    private static void PrepareSellerPopup(GameObject popup, CardData soldCard)
    {
        var rootGroup = GetOrAddCanvasGroup(popup);
        rootGroup.alpha = 1f;

        var confirmPopup = FindDeep(popup.transform, "ConfirmPopup");
        if (confirmPopup != null)
            GetOrAddCanvasGroup(confirmPopup.gameObject).alpha = 0f;

        SetActiveDeep(popup.transform, "SoldCardImage", true);
        SetActiveDeep(popup.transform, "GP", true);
        SetActiveDeep(popup.transform, "GP_value", true);
        SetActiveDeep(popup.transform, "GPtext", true);

        int price = soldCard != null ? Mathf.Max(0, soldCard.cardValue) : 0;
        var value = TextOf(FindDeep(popup.transform, "GP_value"));
        if (value != null)
            value.text = price.ToString();

        var image = ImageOf(FindDeep(popup.transform, "SoldCardImage"));
        if (image != null)
        {
            image.sprite = soldCard != null ? soldCard.cardImage : null;
            image.preserveAspect = true;
            image.color = Color.white;
            image.raycastTarget = false;
        }

        SetChromeCanvasGroupAlpha(popup.transform, "SoldCardImage", 0f);
        SetChromeCanvasGroupAlpha(popup.transform, "GP", 0f);
        SetChromeCanvasGroupAlpha(popup.transform, "GP_value", 0f);
        SetChromeCanvasGroupAlpha(popup.transform, "GPtext", 0f);

        SetActiveDeep(popup.transform, "MessageAfterSold", false);

        var sliderRoot = FindDeep(popup.transform, "Slider");
        if (sliderRoot != null)
        {
            sliderRoot.gameObject.SetActive(false);
            var slider = sliderRoot.GetComponent<Slider>();
            if (slider != null)
            {
                slider.minValue = 0f;
                slider.maxValue = 1f;
                slider.value = 0f;
            }
        }
    }

    private static void PrepareBuyerCardSlot(Transform soldImageRoot)
    {
        if (soldImageRoot == null) return;
        soldImageRoot.gameObject.SetActive(true);

        var button = soldImageRoot.GetComponent<Button>();
        if (button != null)
            button.interactable = false;

        var image = soldImageRoot.GetComponent<Image>();
        if (image != null)
        {
            image.sprite = null;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.color = new Color(1f, 1f, 1f, 0f);
            image.enabled = false;
        }
    }

    private static GameObject ShowBuyerPopup(bool sellerIsPlayer)
    {
        GameObject prefab = Resources.Load<GameObject>(BuyerPrefabPath);
        if (prefab == null)
        {
            Debug.LogWarning("[SellPresentation] SoldOkaiagePopup prefab is missing");
            return null;
        }

        Side buyerPanel = sellerIsPlayer ? Side.Enemy : Side.Player;
        Transform parent = ResolvePanel(buyerPanel);
        if (parent == null)
        {
            Debug.LogWarning("[SellPresentation] Buyer CardDisplayPanel is missing");
            return null;
        }

        var go = Object.Instantiate(prefab, parent, false);
        ApplyPanelCenterLayout(go.transform as RectTransform);

        var group = GetOrAddCanvasGroup(go);
        group.blocksRaycasts = false;
        return go;
    }

    private static async Task FadeInChromeByNames(
        GameObject popup,
        float seconds,
        CancellationToken ct,
        params string[] childNames)
    {
        if (popup == null || childNames == null || childNames.Length == 0) return;

        var groups = new List<CanvasGroup>();
        for (int i = 0; i < childNames.Length; i++)
        {
            var group = GetChromeCanvasGroup(popup.transform, childNames[i]);
            if (group != null)
                groups.Add(group);
        }

        if (groups.Count == 0) return;

        float dur = Mathf.Max(0.01f, seconds);
        float elapsed = 0f;
        while (elapsed < dur)
        {
            ct.ThrowIfCancellationRequested();
            elapsed += Time.unscaledDeltaTime;
            float a = Mathf.Clamp01(elapsed / dur);
            for (int i = 0; i < groups.Count; i++)
                groups[i].alpha = a;
            await Task.Yield();
        }

        for (int i = 0; i < groups.Count; i++)
            groups[i].alpha = 1f;
    }

    /// <summary>SoldPopup SoldCardImage: scroll up + fade out, then hide the slot.</summary>
    private static async Task PlaySellerSlotFadeOutAsync(
        Image sellerSlot,
        Transform soldImageRoot,
        Sprite soldSprite,
        CancellationToken ct)
    {
        if (soldSprite == null && (sellerSlot == null || sellerSlot.sprite == null))
            return;

        Image sellerStrip = null;

        try
        {
            if (sellerSlot != null)
            {
                Sprite sprite = sellerSlot.sprite != null ? sellerSlot.sprite : soldSprite;
                EnsureRectMask2D(sellerSlot);
                float sellerH = GetSlotHeight(sellerSlot.rectTransform);
                sellerStrip = CreateSlotStripImage(sellerSlot.rectTransform, sprite, sellerH);
                sellerSlot.sprite = null;
                sellerSlot.enabled = false;
                var group = sellerSlot.GetComponent<CanvasGroup>();
                if (group != null)
                    group.alpha = 1f;
            }

            float elapsed = 0f;
            float dur = Mathf.Max(0.01f, SlotHandoffSeconds);
            float sellerHAnim = sellerSlot != null ? GetSlotHeight(sellerSlot.rectTransform) : 0f;

            while (elapsed < dur)
            {
                ct.ThrowIfCancellationRequested();
                elapsed += Time.unscaledDeltaTime;
                float t = EaseInOutQuad(Mathf.Clamp01(elapsed / dur));

                if (sellerStrip != null)
                {
                    sellerStrip.rectTransform.anchoredPosition = new Vector2(0f, sellerHAnim * t);
                    sellerStrip.color = new Color(1f, 1f, 1f, 1f - t);
                }

                await Task.Yield();
            }
        }
        finally
        {
            if (sellerStrip != null)
                Object.Destroy(sellerStrip.gameObject);
            if (sellerSlot != null)
            {
                sellerSlot.sprite = null;
                sellerSlot.enabled = false;
            }

            if (soldImageRoot != null)
                soldImageRoot.gameObject.SetActive(false);
        }
    }

    /// <summary>SoldOkaiage SoldCardImage: card drops from above and fades in.</summary>
    private static async Task PlayBuyerSlotSlideInAsync(
        Image buyerSlot,
        Sprite soldSprite,
        CancellationToken ct)
    {
        if (soldSprite == null || buyerSlot == null)
            return;

        Image buyerStrip = null;

        try
        {
            buyerSlot.enabled = false;
            buyerSlot.sprite = null;
            buyerSlot.color = new Color(1f, 1f, 1f, 0f);
            EnsureRectMask2D(buyerSlot);
            float buyerH = GetSlotHeight(buyerSlot.rectTransform);
            buyerStrip = CreateSlotStripImage(buyerSlot.rectTransform, soldSprite, buyerH);
            buyerStrip.rectTransform.SetAsLastSibling();
            buyerStrip.rectTransform.anchoredPosition = new Vector2(0f, buyerH);
            buyerStrip.color = new Color(1f, 1f, 1f, 0f);

            float elapsed = 0f;
            float dur = Mathf.Max(0.01f, SlotHandoffSeconds);

            while (elapsed < dur)
            {
                ct.ThrowIfCancellationRequested();
                elapsed += Time.unscaledDeltaTime;
                float t = EaseInOutQuad(Mathf.Clamp01(elapsed / dur));

                buyerStrip.rectTransform.anchoredPosition = new Vector2(0f, buyerH * (1f - t));
                buyerStrip.color = new Color(1f, 1f, 1f, t);

                await Task.Yield();
            }

            buyerStrip.rectTransform.anchoredPosition = Vector2.zero;
            buyerStrip.color = Color.white;
        }
        catch
        {
            if (buyerStrip != null)
                Object.Destroy(buyerStrip.gameObject);
            throw;
        }
    }

    private static async Task FadeOutTransformsAsync(
        IReadOnlyList<Transform> targets,
        float seconds,
        CancellationToken ct)
    {
        if (targets == null || targets.Count == 0) return;

        var groups = new List<CanvasGroup>();
        for (int i = 0; i < targets.Count; i++)
        {
            var t = targets[i];
            if (t == null) continue;
            var g = t.GetComponent<CanvasGroup>();
            if (g == null)
                g = t.gameObject.AddComponent<CanvasGroup>();
            groups.Add(g);
        }

        if (groups.Count == 0) return;

        float dur = Mathf.Max(0.01f, seconds);
        float elapsed = 0f;
        var startAlphas = new float[groups.Count];
        for (int i = 0; i < groups.Count; i++)
            startAlphas[i] = groups[i].alpha;

        while (elapsed < dur)
        {
            ct.ThrowIfCancellationRequested();
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            for (int i = 0; i < groups.Count; i++)
                groups[i].alpha = Mathf.Lerp(startAlphas[i], 0f, t);
            await Task.Yield();
        }

        for (int i = 0; i < groups.Count; i++)
            groups[i].alpha = 0f;
    }

    private static void HideTransforms(IReadOnlyList<Transform> targets)
    {
        if (targets == null) return;
        for (int i = 0; i < targets.Count; i++)
        {
            if (targets[i] != null)
                targets[i].gameObject.SetActive(false);
        }
    }

    private static async Task PlayCharacterFadeInTextAsync(TMP_Text text, float duration, CancellationToken ct)
    {
        if (text == null) return;

        float progress = 0f;
        System.Action<TMP_TextInfo> handler = info => ApplyCharacterFadeAlphas(info, progress);
        text.OnPreRenderText += handler;
        try
        {
            float dur = Mathf.Max(0.01f, duration);
            float elapsed = 0f;
            while (elapsed < dur)
            {
                ct.ThrowIfCancellationRequested();
                elapsed += Time.unscaledDeltaTime;
                progress = Mathf.Clamp01(elapsed / dur);
                text.ForceMeshUpdate();
                await Task.Yield();
            }

            progress = 1f;
            text.ForceMeshUpdate();
        }
        finally
        {
            text.OnPreRenderText -= handler;
            text.ForceMeshUpdate();
        }
    }

    private static void ApplyCharacterFadeAlphas(TMP_TextInfo info, float t)
    {
        if (info == null) return;
        int visibleCount = 0;
        for (int i = 0; i < info.characterCount; i++)
        {
            if (info.characterInfo[i].isVisible) visibleCount++;
        }
        if (visibleCount <= 0) return;

        int visibleIndex = 0;
        for (int i = 0; i < info.characterCount; i++)
        {
            var ch = info.characterInfo[i];
            if (!ch.isVisible) continue;

            float start = (float)visibleIndex / visibleCount;
            float end = (float)(visibleIndex + 1) / visibleCount;
            float local = Mathf.InverseLerp(start, end, t);
            float alpha = local <= 0f ? 0f : Mathf.Clamp01(local);
            SetCharacterVertexAlpha(info, ch, alpha);
            visibleIndex++;
        }
    }

    private static void SetCharacterVertexAlpha(TMP_TextInfo info, TMP_CharacterInfo ch, float alpha)
    {
        int mat = ch.materialReferenceIndex;
        int vi = ch.vertexIndex;
        if (mat < 0 || mat >= info.meshInfo.Length) return;

        var colors32 = info.meshInfo[mat].colors32;
        if (colors32 == null || vi + 3 >= colors32.Length) return;

        byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f);
        for (int j = 0; j < 4; j++)
        {
            var c = colors32[vi + j];
            c.a = a;
            colors32[vi + j] = c;
        }
    }

    private static async Task PlayPopInTextAsync(TMP_Text text, float duration, CancellationToken ct)
    {
        if (text == null) return;
        float progress = 0f;
        System.Action<TMP_TextInfo> handler = info => ApplyPopScales(info, progress);
        text.OnPreRenderText += handler;
        try
        {
            float dur = Mathf.Max(0.01f, duration);
            float elapsed = 0f;
            while (elapsed < dur)
            {
                ct.ThrowIfCancellationRequested();
                elapsed += Time.unscaledDeltaTime;
                progress = Mathf.Clamp01(elapsed / dur);
                text.ForceMeshUpdate();
                await Task.Yield();
            }

            progress = 1f;
            text.ForceMeshUpdate();
        }
        finally
        {
            text.OnPreRenderText -= handler;
            text.ForceMeshUpdate();
        }
    }

    private static void ApplyPopScales(TMP_TextInfo info, float t)
    {
        if (info == null) return;
        int visibleCount = 0;
        for (int i = 0; i < info.characterCount; i++)
        {
            if (info.characterInfo[i].isVisible) visibleCount++;
        }
        if (visibleCount <= 0) return;

        int visibleIndex = 0;
        for (int i = 0; i < info.characterCount; i++)
        {
            var ch = info.characterInfo[i];
            if (!ch.isVisible) continue;

            float start = (float)visibleIndex / visibleCount;
            float end = (float)(visibleIndex + 1) / visibleCount;
            float local = Mathf.InverseLerp(start, end, t);
            float scale = local <= 0f ? 0f : Mathf.Lerp(PopStartScale, 1f, local);
            ScaleCharacter(info, ch, scale);
            visibleIndex++;
        }
    }

    private static void ScaleCharacter(TMP_TextInfo info, TMP_CharacterInfo ch, float scale)
    {
        int mat = ch.materialReferenceIndex;
        int vi = ch.vertexIndex;
        var verts = info.meshInfo[mat].vertices;
        Vector3 center = (verts[vi] + verts[vi + 2]) * 0.5f;
        for (int j = 0; j < 4; j++)
            verts[vi + j] = center + (verts[vi + j] - center) * scale;
    }

    private static async Task<bool> PlayOkaiageBuyerPaymentAsync(
        Transform gpLabel,
        Transform currentLabel,
        Transform goldTransform,
        SellSettlement.PaymentPlan plan,
        float countdownSeconds,
        CancellationToken ct)
    {
        if (goldTransform == null) return plan.BuyerHpDepleted;

        var goldText = TextOf(goldTransform);
        if (goldText == null) return plan.BuyerHpDepleted;

        var resourceLabelText = TextOf(gpLabel);
        var currentLabelText = TextOf(currentLabel);
        PrepareHiddenPaymentChrome(gpLabel, currentLabel, goldTransform);

        bool isFirstChromePhase = true;

        if (plan.GpTaken > 0)
        {
            await PlayBuyerPaymentResourcePhaseAsync(
                isFirstChrome: isFirstChromePhase,
                resourceLabelText,
                currentLabelText,
                goldText,
                goldTransform,
                "GP",
                GpStatusLabelColor,
                plan.GpStart,
                plan.GpEnd,
                countdownSeconds,
                ct);
            isFirstChromePhase = false;
        }

        if (plan.MpTaken > 0)
        {
            if (plan.GpTaken == 0)
            {
                await PlayBuyerPaymentResourcePhaseAsync(
                    isFirstChrome: isFirstChromePhase,
                    resourceLabelText,
                    currentLabelText,
                    goldText,
                    goldTransform,
                    "MP",
                    MpStatusLabelColor,
                    plan.MpStart,
                    plan.MpEnd,
                    countdownSeconds,
                    ct);
            }
            else
            {
                await CrossfadeBuyerResourceChromeAsync(
                    resourceLabelText,
                    currentLabelText,
                    "MP",
                    MpStatusLabelColor,
                    ResourceLabelCrossfadeSeconds,
                    ct);
                await RevealGoldValueAfterChromeChangeAsync(goldText, goldTransform, plan.MpStart, ct);
                await CountDownWithBounceAsync(
                    goldText, goldTransform, plan.MpStart, plan.MpEnd, countdownSeconds, ct);
            }

            isFirstChromePhase = false;
        }

        if (plan.HpTaken > 0)
        {
            if (plan.GpTaken == 0 && plan.MpTaken == 0)
            {
                await PlayBuyerPaymentResourcePhaseAsync(
                    isFirstChrome: isFirstChromePhase,
                    resourceLabelText,
                    currentLabelText,
                    goldText,
                    goldTransform,
                    "HP",
                    HpStatusLabelColor,
                    plan.HpStart,
                    plan.HpEnd,
                    countdownSeconds,
                    ct);
            }
            else
            {
                await CrossfadeBuyerResourceChromeAsync(
                    resourceLabelText,
                    currentLabelText,
                    "HP",
                    HpStatusLabelColor,
                    ResourceLabelCrossfadeSeconds,
                    ct);
                await RevealGoldValueAfterChromeChangeAsync(goldText, goldTransform, plan.HpStart, ct);
                await CountDownWithBounceAsync(
                    goldText, goldTransform, plan.HpStart, plan.HpEnd, countdownSeconds, ct);
            }

            if (plan.HpEnd <= 0)
                goldText.color = GoldHpDepletedColor;
        }

        if (plan.Price > 0 && plan.GpTaken == 0 && plan.MpTaken == 0 && plan.HpTaken == 0)
        {
            await PlayBuyerPaymentResourcePhaseAsync(
                isFirstChrome: true,
                resourceLabelText,
                currentLabelText,
                goldText,
                goldTransform,
                "GP",
                GpStatusLabelColor,
                0,
                0,
                countdownSeconds,
                ct);
        }

        return plan.BuyerHpDepleted;
    }

    private static void PrepareHiddenPaymentChrome(
        Transform gpLabel,
        Transform currentLabel,
        Transform goldTransform)
    {
        if (gpLabel != null)
        {
            gpLabel.gameObject.SetActive(false);
            GetOrAddCanvasGroup(gpLabel.gameObject).alpha = 0f;
        }

        if (currentLabel != null)
        {
            currentLabel.gameObject.SetActive(false);
            GetOrAddCanvasGroup(currentLabel.gameObject).alpha = 0f;
        }

        if (goldTransform != null)
        {
            goldTransform.gameObject.SetActive(false);
            GetOrAddCanvasGroup(goldTransform.gameObject).alpha = 0f;
        }
    }

    private static async Task PlayBuyerPaymentResourcePhaseAsync(
        bool isFirstChrome,
        TMP_Text resourceLabel,
        TMP_Text currentLabel,
        TMP_Text goldText,
        Transform goldTransform,
        string resourceText,
        Color resourceColor,
        int countFrom,
        int countTo,
        float countdownSeconds,
        CancellationToken ct)
    {
        if (isFirstChrome)
        {
            await FadeInBuyerResourceChromeAsync(
                resourceLabel, currentLabel, resourceText, resourceColor, ChromeFadeInSeconds, ct);
        }
        else
        {
            await CrossfadeBuyerResourceChromeAsync(
                resourceLabel, currentLabel, resourceText, resourceColor, ResourceLabelCrossfadeSeconds, ct);
        }

        await DelaySecondsAsync(AfterChromeRevealWaitSeconds, ct);
        await FadeInGoldValueAsync(goldText, goldTransform, countFrom, ChromeFadeInSeconds, ct);
        await DelaySecondsAsync(BeforeCountdownWaitSeconds, ct);
        await CountDownWithBounceAsync(goldText, goldTransform, countFrom, countTo, countdownSeconds, ct);
    }

    private static async Task RevealGoldValueAfterChromeChangeAsync(
        TMP_Text goldText,
        Transform goldTransform,
        int value,
        CancellationToken ct)
    {
        await DelaySecondsAsync(AfterChromeRevealWaitSeconds, ct);
        await FadeInGoldValueAsync(goldText, goldTransform, value, ChromeFadeInSeconds, ct);
        await DelaySecondsAsync(BeforeCountdownWaitSeconds, ct);
    }

    private static async Task FadeInBuyerResourceChromeAsync(
        TMP_Text resourceLabel,
        TMP_Text currentLabel,
        string resourceText,
        Color resourceColor,
        float seconds,
        CancellationToken ct)
    {
        SetBuyerResourceChrome(resourceLabel, currentLabel, resourceText, resourceColor);
        await Task.WhenAll(
            FadeInTmpChromeAsync(resourceLabel, seconds, ct),
            FadeInTmpChromeAsync(currentLabel, seconds, ct));
    }

    private static async Task FadeInTmpChromeAsync(TMP_Text text, float seconds, CancellationToken ct)
    {
        if (text == null) return;
        text.gameObject.SetActive(true);
        var group = GetOrAddCanvasGroup(text.gameObject);
        group.alpha = 0f;
        await FadeCanvasGroupAsync(group, 1f, seconds, ct);
    }

    private static async Task FadeInGoldValueAsync(
        TMP_Text goldText,
        Transform goldTransform,
        int value,
        float seconds,
        CancellationToken ct)
    {
        if (goldText == null || goldTransform == null) return;

        goldTransform.gameObject.SetActive(true);
        goldText.text = value.ToString();
        goldText.color = Color.white;
        var group = GetOrAddCanvasGroup(goldTransform.gameObject);
        group.alpha = 0f;
        await FadeCanvasGroupAsync(group, 1f, seconds, ct);
    }

    private static void SetBuyerResourceChrome(
        TMP_Text resourceLabel,
        TMP_Text currentLabel,
        string resourceText,
        Color resourceColor)
    {
        SetResourceLabel(resourceLabel, resourceText, resourceColor);
        SetCurrentLabel(currentLabel, resourceColor);
    }

    private static void SetCurrentLabel(TMP_Text label, Color color)
    {
        if (label == null) return;
        label.text = "Current";
        label.color = color;
        var group = label.GetComponent<CanvasGroup>();
        if (group != null)
            group.alpha = 1f;
    }

    private static async Task CrossfadeBuyerResourceChromeAsync(
        TMP_Text resourceLabel,
        TMP_Text currentLabel,
        string nextResourceText,
        Color nextColor,
        float seconds,
        CancellationToken ct)
    {
        await Task.WhenAll(
            CrossfadeResourceLabelAsync(resourceLabel, nextResourceText, nextColor, seconds, ct),
            CrossfadeCurrentLabelAsync(currentLabel, nextColor, seconds, ct));
    }

    private static async Task CrossfadeCurrentLabelAsync(
        TMP_Text label,
        Color nextColor,
        float seconds,
        CancellationToken ct)
    {
        if (label == null) return;

        var group = GetOrAddCanvasGroup(label.gameObject);
        float half = Mathf.Max(0.01f, seconds * 0.5f);
        await FadeCanvasGroupAsync(group, 0f, half, ct);
        SetCurrentLabel(label, nextColor);
        await FadeCanvasGroupAsync(group, 1f, half, ct);
    }

    private static async Task CountDownWithBounceAsync(
        TMP_Text goldText,
        Transform goldTransform,
        int from,
        int to,
        float seconds,
        CancellationToken ct)
    {
        await CountUpTextWithRouletteLoopAsync(goldText, from, to, seconds, ct);
        if (from == to) return;
        await PlaySoldCardGoldBounceAsync(goldTransform, ct);
    }

    private static async Task CountUpTextWithRouletteLoopAsync(
        TMP_Text target,
        int from,
        int to,
        float seconds,
        CancellationToken ct)
    {
        if (target == null) return;
        if (from == to || seconds <= 0f)
        {
            target.text = to.ToString();
            return;
        }

        try
        {
            SoundEffectCatalogSO.Get()?.StartBuyRouletteLoop();
            await CountUpTextAsync(target, from, to, seconds, ct);
        }
        finally
        {
            SoundEffectPlayer.I?.StopLooping();
            SoundEffectCatalogSO.Get()?.PlayBuyRouletteStop();
        }
    }

    private static async Task PlaySoldCardGoldBounceAsync(Transform goldTransform, CancellationToken ct)
    {
        var rt = goldTransform as RectTransform;
        if (rt == null) return;

        SoundEffectCatalogSO.Get()?.PlayBuyRegister();

        Vector2 rest = rt.anchoredPosition;
        try
        {
            var down = rest + new Vector2(0f, -GoldBounceDownPixels);
            var overshoot = rest + new Vector2(0f, GoldBounceOvershootPixels);

            await AnimateRectAnchoredPositionAsync(
                rt, rest, down, GoldBounceDownSeconds, EaseOutCubic, ct);
            await AnimateRectAnchoredPositionAsync(
                rt, down, overshoot, GoldBounceOvershootSeconds, EaseOutCubic, ct);
            await AnimateRectAnchoredPositionAsync(
                rt, overshoot, rest, GoldBounceSettleSeconds, EaseInOutCubic, ct);
        }
        finally
        {
            rt.anchoredPosition = rest;
        }
    }

    private static async Task AnimateRectAnchoredPositionAsync(
        RectTransform rt,
        Vector2 from,
        Vector2 to,
        float seconds,
        System.Func<float, float> ease,
        CancellationToken ct)
    {
        if (rt == null) return;
        float dur = Mathf.Max(0.01f, seconds);
        float elapsed = 0f;
        rt.anchoredPosition = from;
        while (elapsed < dur)
        {
            ct.ThrowIfCancellationRequested();
            elapsed += Time.unscaledDeltaTime;
            float t = ease != null ? ease(Mathf.Clamp01(elapsed / dur)) : Mathf.Clamp01(elapsed / dur);
            rt.anchoredPosition = Vector2.Lerp(from, to, t);
            await Task.Yield();
        }

        rt.anchoredPosition = to;
    }

    private static void SetResourceLabel(TMP_Text label, string text, Color color)
    {
        if (label == null) return;
        label.text = text;
        label.color = color;
        var group = label.GetComponent<CanvasGroup>();
        if (group != null)
            group.alpha = 1f;
    }

    private static async Task CrossfadeResourceLabelAsync(
        TMP_Text label,
        string nextText,
        Color nextColor,
        float seconds,
        CancellationToken ct)
    {
        if (label == null) return;

        var group = GetOrAddCanvasGroup(label.gameObject);
        float half = Mathf.Max(0.01f, seconds * 0.5f);
        await FadeCanvasGroupAsync(group, 0f, half, ct);
        SetResourceLabel(label, nextText, nextColor);
        await FadeCanvasGroupAsync(group, 1f, half, ct);
    }

    private static async Task CrossfadeGoldValueAsync(
        TMP_Text goldText,
        int nextValue,
        float seconds,
        CancellationToken ct)
    {
        if (goldText == null) return;

        var group = GetOrAddCanvasGroup(goldText.gameObject);
        float half = Mathf.Max(0.01f, seconds * 0.5f);
        await FadeCanvasGroupAsync(group, 0f, half, ct);
        goldText.text = nextValue.ToString();
        goldText.color = Color.white;
        await FadeCanvasGroupAsync(group, 1f, half, ct);
    }

    private static async Task CountUpTextAsync(TMP_Text target, int from, int to, float seconds, CancellationToken ct)
    {
        if (target == null) return;
        if (from == to || seconds <= 0f)
        {
            target.text = to.ToString();
            return;
        }

        float dur = Mathf.Max(0.01f, seconds);
        float elapsed = 0f;
        target.text = from.ToString();
        while (elapsed < dur)
        {
            ct.ThrowIfCancellationRequested();
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            target.text = Mathf.RoundToInt(Mathf.Lerp(from, to, t)).ToString();
            await Task.Yield();
        }
        target.text = to.ToString();
    }

    private static async Task AnimateSliderAsync(Slider slider, float seconds, CancellationToken ct)
    {
        float dur = Mathf.Max(0.01f, seconds);
        float elapsed = 0f;
        if (slider != null)
        {
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 0f;
        }

        while (elapsed < dur)
        {
            ct.ThrowIfCancellationRequested();
            elapsed += Time.unscaledDeltaTime;
            if (slider != null)
                slider.value = Mathf.Clamp01(elapsed / dur);
            await Task.Yield();
        }

        if (slider != null)
            slider.value = 1f;
    }

    private static float GetSlotHeight(RectTransform rt)
    {
        if (rt == null) return 150f;
        float h = rt.rect.height;
        if (h < 1f)
            h = rt.sizeDelta.y;
        return Mathf.Max(1f, h);
    }

    private static void EnsureRectMask2D(Image slot)
    {
        if (slot == null) return;
        if (slot.GetComponent<RectMask2D>() == null)
            slot.gameObject.AddComponent<RectMask2D>();
    }

    private static Image CreateSlotStripImage(RectTransform parent, Sprite sprite, float height)
    {
        var go = new GameObject("SlotStrip", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(parent.rect.width, height);
        rt.anchoredPosition = Vector2.zero;
        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        image.color = Color.white;
        return image;
    }

    private static CanvasGroup GetChromeCanvasGroup(Transform root, string childName)
    {
        var t = FindDeep(root, childName);
        if (t == null) return null;
        return GetOrAddCanvasGroup(t.gameObject);
    }

    private static void SetChromeCanvasGroupAlpha(Transform root, string childName, float alpha)
    {
        var group = GetChromeCanvasGroup(root, childName);
        if (group != null)
            group.alpha = alpha;
    }

    private static CanvasGroup GetOrAddCanvasGroup(GameObject go)
    {
        var group = go.GetComponent<CanvasGroup>();
        if (group == null)
            group = go.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        return group;
    }

    private static async Task FadeOutPopupRootsAsync(
        float seconds,
        CancellationToken ct,
        params GameObject[] popups)
    {
        if (popups == null || popups.Length == 0) return;

        var groups = new List<CanvasGroup>();
        var startAlphas = new List<float>();
        for (int i = 0; i < popups.Length; i++)
        {
            var popup = popups[i];
            if (popup == null) continue;
            var group = popup.GetComponent<CanvasGroup>();
            if (group == null)
                group = popup.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            groups.Add(group);
            startAlphas.Add(group.alpha);
        }

        if (groups.Count == 0) return;

        float dur = Mathf.Max(0.01f, seconds);
        float elapsed = 0f;
        while (elapsed < dur)
        {
            ct.ThrowIfCancellationRequested();
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            for (int i = 0; i < groups.Count; i++)
                groups[i].alpha = Mathf.Lerp(startAlphas[i], 0f, t);
            await Task.Yield();
        }

        for (int i = 0; i < groups.Count; i++)
            groups[i].alpha = 0f;
    }

    private static async Task FadeInPopupAsync(GameObject popup, float seconds, CancellationToken ct)
    {
        if (popup == null) return;

        var group = GetOrAddCanvasGroup(popup);
        group.alpha = 0f;
        group.blocksRaycasts = false;
        await FadeCanvasGroupAsync(group, 1f, seconds, ct);
        group.blocksRaycasts = false;
    }

    private static async Task FadeCanvasGroupAsync(
        CanvasGroup group,
        float targetAlpha,
        float seconds,
        CancellationToken ct)
    {
        if (group == null) return;
        float start = group.alpha;
        float dur = Mathf.Max(0.01f, seconds);
        float elapsed = 0f;
        while (elapsed < dur)
        {
            ct.ThrowIfCancellationRequested();
            elapsed += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(start, targetAlpha, Mathf.Clamp01(elapsed / dur));
            await Task.Yield();
        }
        group.alpha = targetAlpha;
    }

    private static async Task DelaySecondsAsync(float seconds, CancellationToken ct)
    {
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            ct.ThrowIfCancellationRequested();
            elapsed += Time.unscaledDeltaTime;
            await Task.Yield();
        }
    }

    private static float EaseOutCubic(float t)
    {
        return 1f - Mathf.Pow(1f - t, 3f);
    }

    private static float EaseInOutCubic(float t)
    {
        return t < 0.5f
            ? 4f * t * t * t
            : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
    }

    private static float EaseInOutQuad(float t)
    {
        return t < 0.5f
            ? 2f * t * t
            : 1f - Mathf.Pow(-2f * t + 2f, 2f) * 0.5f;
    }

    private static void SetActiveDeep(Transform root, string childName, bool active)
    {
        var t = FindDeep(root, childName);
        if (t != null)
            t.gameObject.SetActive(active);
    }

    private static TMP_Text TextOf(Transform t)
    {
        if (t == null) return null;
        var text = t.GetComponent<TMP_Text>();
        return text != null ? text : t.GetComponentInChildren<TMP_Text>(true);
    }

    private static Image ImageOf(Transform t)
    {
        if (t == null) return null;
        return t.GetComponent<Image>();
    }

    private static Transform ResolvePanel(Side side)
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

    private static Transform FindDeep(Transform root, string childName)
    {
        if (root == null) return null;
        if (root.name == childName) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            var nested = FindDeep(root.GetChild(i), childName);
            if (nested != null) return nested;
        }
        return null;
    }
}
