using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Buy confirm follow-through: buyer BuyPopup, then seller BuyOkaiagePopup reel and settlement.
/// </summary>
public static class BuyPurchasePresentation
{
    private const string BuyerPrefabPath = "Prefab/BuyPopup";
    private const string SellerPrefabPath = "Prefab/BuyOkaiagePopup";

    private const float BuyerPopupFadeSeconds = 0.4f;
    private const float BuyerChromeDelayAfterOpenSeconds = 0.5f;
    private const float BuyerChromeFadeSeconds = 0.35f;
    private const float AfterDefenseWaitSeconds = 1f;
    private const float BeforeReelWaitSeconds = 0.5f;
    private const float ReelImageFadeSeconds = 0.35f;
    private const float ReelSeconds = 2f;
    private const float TextPopSeconds = 0.2f;
    private const float AfterNameWaitBeforeGpSeconds = 0.5f;
    private const float BeforeGoldCountSeconds = 0.5f;
    private const float GoldCountSeconds = 0.45f;
    private const float BeforeSlotHandoffWaitSeconds = 1.5f;
    private const float SlotHandoffSeconds = 1f;
    private const float ProgressSeconds = 2f;
    private const float BeforeSliderWaitSeconds = 0.5f;
    private const float PopupDismissFadeSeconds = 0.5f;
    private const float PopStartScale = 1.65f;

    private const float DefaultBuyerPopupSlideSeconds = 0.5f;

    public static async Task<GameObject> ShowBuyerPopupAsync(
        bool buyerIsPlayer,
        int buyerCurrentGp,
        CancellationToken cancellationToken = default)
    {
        GameObject prefab = Resources.Load<GameObject>(BuyerPrefabPath);
        if (prefab == null)
        {
            Debug.LogWarning("[BuyPurchasePresentation] BuyPopup prefab is missing");
            return null;
        }

        Transform parent = ResolvePanel(buyerIsPlayer ? Side.Player : Side.Enemy);
        if (parent == null)
        {
            Debug.LogWarning("[BuyPurchasePresentation] Buyer CardDisplayPanel is missing");
            return null;
        }

        var go = Object.Instantiate(prefab, parent, false);
        ApplyPanelCenterLayout(go.transform as RectTransform);
        PrepareBuyerPopup(go, buyerCurrentGp);

        SoundEffectCatalogSO.Get()?.PlayBuyStart();
        await FadeInPopupAsync(go, BuyerPopupFadeSeconds, cancellationToken);
        await DelaySecondsAsync(BuyerChromeDelayAfterOpenSeconds, cancellationToken);

        SoundEffectCatalogSO.Get()?.PlayBuyPopupReveal();
        await FadeInBuyerChromeAsync(go, BuyerChromeFadeSeconds, cancellationToken);
        return go;
    }

    public static async Task PlayAfterDefenseAsync(
        GameObject buyerPopup,
        bool buyerIsPlayer,
        IReadOnlyList<CardData> sellerHand,
        CardData soldCard,
        int buyerCurrentGp,
        CancellationToken cancellationToken = default)
    {
        if (soldCard == null) return;

        await DelaySecondsAsync(AfterDefenseWaitSeconds, cancellationToken);

        GameObject sellerPopup = ShowSellerPopup(buyerIsPlayer);
        if (sellerPopup == null) return;

        try
        {
            SoundEffectCatalogSO.Get()?.PlayBuyOkaiageOpen();

            var before = FindDeep(sellerPopup.transform, "MessageBeforeBuy");
            var bar = FindDeep(sellerPopup.transform, "Bar");
            var soldImageT = FindDeep(sellerPopup.transform, "SoldCardImage");
            var nameT = FindDeep(sellerPopup.transform, "SoldCardName");
            var gpLabel = FindDeep(sellerPopup.transform, "GP");
            var goldT = FindDeep(sellerPopup.transform, "SoldCardGold");
            var after = FindDeep(sellerPopup.transform, "MessageAfterBuy");
            if (after != null)
                after.gameObject.SetActive(false);

            SetActiveExceptKeep(sellerPopup.transform, "MessageBeforeBuy", "Bar", "SoldCardImage");
            if (before != null) before.gameObject.SetActive(true);
            if (bar != null) bar.gameObject.SetActive(true);
            if (soldImageT != null) soldImageT.gameObject.SetActive(true);

            var soldImage = soldImageT != null ? soldImageT.GetComponent<Image>() : null;
            PrepareSellerReelViewport(soldImage);

            await PlayPopInTextAsync(TextOf(before), TextPopSeconds, cancellationToken);
            await DelaySecondsAsync(BeforeReelWaitSeconds, cancellationToken);

            await PlayReelAsync(soldImage, sellerHand, soldCard, cancellationToken);

            if (nameT != null)
            {
                nameT.gameObject.SetActive(true);
                var nameText = TextOf(nameT);
                if (nameText != null)
                    nameText.text = soldCard.cardName ?? "";
                await PlayPopInTextAsync(nameText, TextPopSeconds, cancellationToken);
            }

            await DelaySecondsAsync(AfterNameWaitBeforeGpSeconds, cancellationToken);

            if (gpLabel != null)
                gpLabel.gameObject.SetActive(true);

            await DelaySecondsAsync(BeforeGoldCountSeconds, cancellationToken);

            int price = Mathf.Max(0, soldCard.cardValue);
            if (goldT != null)
            {
                goldT.gameObject.SetActive(true);
                var goldText = TextOf(goldT);
                await CountUpTextAsync(goldText, 0, price, GoldCountSeconds, cancellationToken);
                SoundEffectCatalogSO.Get()?.PlayBuyAmountDisplay();
            }

            await DelaySecondsAsync(BeforeSlotHandoffWaitSeconds, cancellationToken);

            var buyerSlot = buyerPopup != null
                ? ImageOf(FindDeep(buyerPopup.transform, "SoldCardImage"))
                : null;
            var buyerValue = buyerPopup != null
                ? TextOf(FindDeep(buyerPopup.transform, "GP_value"))
                : null;

            var fadeTargets = new List<Transform>
            {
                before,
                nameT,
                goldT,
                gpLabel,
                bar,
            };

            int gpDisplayFrom = Mathf.Max(0, buyerCurrentGp);
            int gpDisplayTo = Mathf.Max(0, buyerCurrentGp - Mathf.Min(price, gpDisplayFrom));

            await Task.WhenAll(
                PlaySellerSlotFadeOutAsync(soldImage, soldImageT, soldCard.cardImage, cancellationToken),
                PlayBuyerSlotSlideInAsync(buyerSlot, soldCard.cardImage, cancellationToken),
                FadeOutTransformsAsync(fadeTargets, SlotHandoffSeconds, cancellationToken),
                CountUpTextAsync(buyerValue, gpDisplayFrom, gpDisplayTo, SlotHandoffSeconds, cancellationToken));

            SoundEffectCatalogSO.Get()?.PlayBuyRegister();

            HideTransforms(fadeTargets);
            if (after != null)
                after.gameObject.SetActive(true);
            await PlayPopInTextAsync(TextOf(after), TextPopSeconds, cancellationToken);

            await DelaySecondsAsync(BeforeSliderWaitSeconds, cancellationToken);

            var sliderRoot = buyerPopup != null ? FindDeep(buyerPopup.transform, "Slider") : null;
            var slider = sliderRoot != null ? sliderRoot.GetComponent<Slider>() : null;
            if (sliderRoot != null)
                sliderRoot.gameObject.SetActive(true);
            await AnimateSliderAsync(slider, ProgressSeconds, cancellationToken);

            await FadeOutPopupRootsAsync(
                PopupDismissFadeSeconds,
                cancellationToken,
                buyerPopup,
                sellerPopup);
        }
        finally
        {
            SoundEffectPlayer.I?.StopLooping();
            if (sellerPopup != null)
                Object.Destroy(sellerPopup);
        }
    }

    public static void RefreshBuyerPopupGp(GameObject popup, int buyerCurrentGp)
    {
        if (popup == null) return;
        var value = TextOf(FindDeep(popup.transform, "GP_value"));
        if (value != null)
            value.text = Mathf.Max(0, buyerCurrentGp).ToString();
    }

    public static async Task SlideBuyerPopupToSideAsync(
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

        float dur = Mathf.Max(0.01f, durationSeconds > 0f ? durationSeconds : DefaultBuyerPopupSlideSeconds);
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

    private static void PrepareBuyerPopup(GameObject popup, int buyerCurrentGp)
    {
        SetActiveDeep(popup.transform, "SoldCardImage", true);
        SetActiveDeep(popup.transform, "GP", true);
        SetActiveDeep(popup.transform, "GP_value", true);

        var value = TextOf(FindDeep(popup.transform, "GP_value"));
        if (value != null)
            value.text = Mathf.Max(0, buyerCurrentGp).ToString();

        var image = ImageOf(FindDeep(popup.transform, "SoldCardImage"));
        if (image != null)
        {
            image.preserveAspect = true;
            image.color = Color.white;
        }

        SetChromeCanvasGroupAlpha(popup.transform, "SoldCardImage", 0f);
        SetChromeCanvasGroupAlpha(popup.transform, "GP", 0f);
        SetChromeCanvasGroupAlpha(popup.transform, "GP_value", 0f);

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

    private static void PrepareSellerReelViewport(Image viewport)
    {
        if (viewport == null) return;
        viewport.sprite = null;
        viewport.preserveAspect = true;
        viewport.color = Color.white;
        GetOrAddCanvasGroup(viewport.gameObject).alpha = 0f;
    }

    private static async Task FadeInBuyerChromeAsync(GameObject popup, float seconds, CancellationToken ct)
    {
        if (popup == null) return;
        var groups = new List<CanvasGroup>
        {
            GetChromeCanvasGroup(popup.transform, "SoldCardImage"),
            GetChromeCanvasGroup(popup.transform, "GP"),
            GetChromeCanvasGroup(popup.transform, "GP_value"),
        };
        groups.RemoveAll(g => g == null);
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
        return group;
    }

    private static GameObject ShowSellerPopup(bool buyerIsPlayer)
    {
        GameObject prefab = Resources.Load<GameObject>(SellerPrefabPath);
        if (prefab == null)
        {
            Debug.LogWarning("[BuyPurchasePresentation] BuyOkaiagePopup prefab is missing");
            return null;
        }

        // Local player bought: reel on opponent panel. Opponent bought: reel on local player panel.
        Side localSellerPanel = buyerIsPlayer ? Side.Enemy : Side.Player;
        Transform parent = ResolvePanel(localSellerPanel);
        if (parent == null)
        {
            Debug.LogWarning("[BuyPurchasePresentation] Seller CardDisplayPanel is missing");
            return null;
        }

        var go = Object.Instantiate(prefab, parent, false);
        ApplyPanelCenterLayout(go.transform as RectTransform);
        return go;
    }

    private static async Task PlayReelAsync(
        Image viewport,
        IReadOnlyList<CardData> sellerHand,
        CardData soldCard,
        CancellationToken ct)
    {
        if (viewport == null) return;

        var cards = CollectReelCards(sellerHand, soldCard);
        int count = cards.Count;
        int targetIndex = IndexOfCard(cards, soldCard);
        if (targetIndex < 0) targetIndex = 0;

        var sprites = new List<Sprite>(count);
        for (int i = 0; i < count; i++)
            sprites.Add(cards[i] != null ? cards[i].cardImage : null);

        var rt = viewport.rectTransform;
        float height = Mathf.Max(1f, rt.rect.height);
        var mask = viewport.gameObject.GetComponent<RectMask2D>();
        bool addedMask = false;
        if (mask == null)
        {
            mask = viewport.gameObject.AddComponent<RectMask2D>();
            addedMask = true;
        }

        viewport.sprite = null;
        var reelGroup = GetOrAddCanvasGroup(viewport.gameObject);
        reelGroup.alpha = 0f;

        var current = CreateReelImage("ReelCurrent", rt, height);
        var next = CreateReelImage("ReelNext", rt, height);
        var blurA = CreateReelImage("ReelBlurA", rt, height);
        var blurB = CreateReelImage("ReelBlurB", rt, height);
        var blurC = CreateReelImage("ReelBlurC", rt, height);
        blurA.transform.SetAsFirstSibling();
        blurB.transform.SetAsFirstSibling();
        blurC.transform.SetAsFirstSibling();
        current.transform.SetAsLastSibling();

        int loops = Mathf.Max(4, count);
        float startSlot = targetIndex;
        float endSlot = targetIndex + loops * count;

        float elapsed = 0f;
        try
        {
            await FadeCanvasGroupAsync(reelGroup, 1f, ReelImageFadeSeconds, ct);

            SoundEffectCatalogSO.Get()?.StartBuyRouletteLoop();

            while (elapsed < ReelSeconds)
            {
                ct.ThrowIfCancellationRequested();
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / ReelSeconds);
                float eased = EaseInOutCubic(t);
                float scroll = Mathf.Lerp(startSlot, endSlot, eased);
                ApplyReelFrame(current, next, sprites, scroll, height);

                float deriv = EaseInOutCubicDerivative(t);
                float pixelSpeed = Mathf.Abs(endSlot - startSlot) * deriv / ReelSeconds * height;
                float blur = Mathf.Clamp01(pixelSpeed / (height * 6f));
                ApplyBlur(blurA, current, 14f, blur * 0.45f);
                ApplyBlur(blurB, current, 28f, blur * 0.28f);
                ApplyBlur(blurC, current, 42f, blur * 0.14f);

                await Task.Yield();
            }

            ApplyReelFrame(current, next, sprites, endSlot, height);
        }
        finally
        {
            SoundEffectPlayer.I?.StopLooping();
            SoundEffectCatalogSO.Get()?.PlayBuyRouletteStop();

            if (current != null) Object.Destroy(current.gameObject);
            if (next != null) Object.Destroy(next.gameObject);
            if (blurA != null) Object.Destroy(blurA.gameObject);
            if (blurB != null) Object.Destroy(blurB.gameObject);
            if (blurC != null) Object.Destroy(blurC.gameObject);
            if (addedMask && mask != null)
                Object.Destroy(mask);

            viewport.sprite = soldCard.cardImage;
            viewport.preserveAspect = true;
            viewport.color = Color.white;
            reelGroup.alpha = 1f;
        }
    }

    private static void ApplyReelFrame(Image current, Image next, List<Sprite> sprites, float scroll, float height)
    {
        if (sprites == null || sprites.Count == 0 || current == null || next == null) return;
        int count = sprites.Count;
        int baseIndex = Mathf.FloorToInt(scroll);
        float frac = scroll - baseIndex;
        int i0 = Mod(baseIndex, count);
        int i1 = Mod(baseIndex + 1, count);
        current.sprite = sprites[i0];
        next.sprite = sprites[i1];
        current.rectTransform.anchoredPosition = new Vector2(0f, -frac * height);
        next.rectTransform.anchoredPosition = new Vector2(0f, (1f - frac) * height);
    }

    private static void ApplyBlur(Image blur, Image source, float offsetY, float alpha)
    {
        if (blur == null || source == null) return;
        blur.sprite = source.sprite;
        blur.color = new Color(1f, 1f, 1f, alpha);
        var pos = source.rectTransform.anchoredPosition;
        blur.rectTransform.anchoredPosition = new Vector2(pos.x, pos.y + offsetY);
    }

    private static Image CreateReelImage(string name, RectTransform parent, float height)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(parent.rect.width, height);
        rt.anchoredPosition = Vector2.zero;
        var image = go.GetComponent<Image>();
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    /// <summary>BuyOkaiage SoldCardImage: scroll up + fade out, then hide slot (no empty frame).</summary>
    private static async Task PlaySellerSlotFadeOutAsync(
        Image sellerSlot,
        Transform soldImageRoot,
        Sprite purchasedSprite,
        CancellationToken ct)
    {
        if (purchasedSprite == null && (sellerSlot == null || sellerSlot.sprite == null))
            return;

        Image sellerStrip = null;

        try
        {
            if (sellerSlot != null)
            {
                Sprite sellerSprite = sellerSlot.sprite;
                EnsureRectMask2D(sellerSlot);
                float sellerH = GetSlotHeight(sellerSlot.rectTransform);
                sellerStrip = CreateSlotStripImage(sellerSlot.rectTransform, sellerSprite ?? purchasedSprite, sellerH);
                sellerSlot.sprite = null;
                sellerSlot.enabled = false;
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

    /// <summary>BuyPopup SoldCardImage: purchased card drops from top + fades in above placeholder icon.</summary>
    private static async Task PlayBuyerSlotSlideInAsync(
        Image buyerSlot,
        Sprite purchasedSprite,
        CancellationToken ct)
    {
        if (purchasedSprite == null || buyerSlot == null)
            return;

        Image buyerStrip = null;

        try
        {
            buyerSlot.enabled = false;
            buyerSlot.sprite = null;
            buyerSlot.color = new Color(1f, 1f, 1f, 0f);
            EnsureRectMask2D(buyerSlot);
            float buyerH = GetSlotHeight(buyerSlot.rectTransform);
            buyerStrip = CreateSlotStripImage(buyerSlot.rectTransform, purchasedSprite, buyerH);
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
        var image = CreateReelImage("SlotStrip", parent, height);
        image.sprite = sprite;
        image.preserveAspect = true;
        image.color = Color.white;
        image.rectTransform.anchoredPosition = Vector2.zero;
        return image;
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

    private static List<CardData> CollectReelCards(IReadOnlyList<CardData> hand, CardData sold)
    {
        var list = new List<CardData>();
        if (hand != null)
        {
            for (int i = 0; i < hand.Count; i++)
            {
                var c = hand[i];
                if (c == null) continue;
                list.Add(c);
            }
        }

        if (sold != null && IndexOfCard(list, sold) < 0)
            list.Add(sold);
        if (list.Count == 0 && sold != null)
            list.Add(sold);
        return list;
    }

    private static int IndexOfCard(List<CardData> cards, CardData card)
    {
        if (cards == null || card == null) return -1;
        int id = card.GetInstanceID();
        for (int i = 0; i < cards.Count; i++)
        {
            var c = cards[i];
            if (c == null) continue;
            if (ReferenceEquals(c, card) || c.GetInstanceID() == id)
                return i;
        }
        return -1;
    }

    private static int Mod(int value, int modulo)
    {
        if (modulo <= 0) return 0;
        int r = value % modulo;
        return r < 0 ? r + modulo : r;
    }

    private static float EaseInOutCubic(float t)
    {
        return t < 0.5f
            ? 4f * t * t * t
            : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
    }

    private static float EaseInOutCubicDerivative(float t)
    {
        return t < 0.5f
            ? 12f * t * t
            : 12f * (1f - t) * (1f - t);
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

        var group = popup.GetComponent<CanvasGroup>();
        if (group == null)
            group = popup.AddComponent<CanvasGroup>();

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

    private static void SetActiveExceptKeep(Transform root, params string[] keepNames)
    {
        var all = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            var t = all[i];
            if (t == root) continue;
            if (IsKeepOrRelated(t, root, keepNames)) continue;
            t.gameObject.SetActive(false);
        }
    }

    private static bool IsKeepOrRelated(Transform t, Transform root, string[] keepNames)
    {
        for (int i = 0; i < keepNames.Length; i++)
        {
            var keep = FindDeep(root, keepNames[i]);
            if (keep == null) continue;
            if (t == keep) return true;
            if (t.IsChildOf(keep)) return true;
            if (keep.IsChildOf(t)) return true;
        }
        return false;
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
