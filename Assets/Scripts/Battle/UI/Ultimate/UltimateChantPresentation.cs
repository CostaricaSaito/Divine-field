using System.Threading;
using System.Threading.Tasks;
using ChocDino.UIFX;
using Coffee.UIEffects;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Summon chant and skill title, between the attack sheet and combat resolution.</summary>
public sealed class UltimateChantPresentation
{
    private const float Entrance = 0.30f;
    private const float ExitAt = 3.30f;
    private const float ChantEnd = 3.50f;
    private const float Drift = ExitAt - Entrance;
    private const float Exit = ChantEnd - ExitAt;
    private const float TitleStart = ExitAt + Exit * 0.6f;
    private const float LineInterval = 0.50f;
    private const float RevealDuration = 0.5f;
    private const float ThemePitch = 1.1f;
    private UltimateCutInStyle _style;
    private static readonly float[] LineHeights = { 0.895f, 0.655f, 0.402f, 0.126f };

    private Material _chantMaterial;
    private Material _radialBlur;
    private RawImage _aura;
    private RenderTexture _auraTexture;
    private MotionBlurSimple _portraitBlur;
    private readonly RectTransform[] _lines = new RectTransform[4];
    private readonly UIEffect[] _shifts = new UIEffect[4];
    private readonly MotionBlurSimpleTMP[] _textBlurs = new MotionBlurSimpleTMP[4];
    private RectTransform _root, _portrait;
    private RectTransform _curtain, _upper, _lower;
    private CanvasGroup _content;
    private Image _light;
    private float _aspect;
    private int _flashedLines;

    public static async Task PlayAsync(SummonData summon, CancellationToken ct, bool preview = false)
    {
        ct.ThrowIfCancellationRequested();
        var ui = BattleUIManager.I;
        var canvas = ui != null ? ui.GetMainUICanvas() : null;
        if (canvas == null || summon == null || !summon.HasUltimateCutIn) return;

        var bgm = BattleBgmController.Instance;
        bool pausedHere = false;
        var view = new UltimateChantPresentation { _style = summon.ultimateCutIn };
        var title = new UltimateSkillTitle();
        try
        {
            view.Build(canvas, summon.ultimatePortrait, TMP_Settings.defaultFontAsset);
            bool showTitle = title.Build(view._root, summon.ultimateSkillCutInSprite,
                view._chantMaterial, view._style);
            view._light.transform.SetAsLastSibling();
            if (bgm != null && bgm.BgmSource != null && bgm.BgmSource.isPlaying)
            {
                bgm.PauseBgmInstantForPresentation();
                pausedHere = true;
            }
            if (summon.ultimateIntroVideo != null)
                await HandRevealPresentation.PlayRevealVideoAsync(summon.ultimateIntroVideo, ct);
            ct.ThrowIfCancellationRequested();
            if (view._root == null) return;
            if (preview && summon.ultimateTheme != null)
            {
                // Keep the battle playlist and its playback position intact.
                var audio = view._root.gameObject.AddComponent<AudioSource>();
                audio.clip = summon.ultimateTheme;
                audio.pitch = ThemePitch;
                audio.volume = bgm != null && bgm.BgmSource != null ? bgm.BgmSource.volume : 0f;
                audio.timeSamples = 72 * audio.clip.frequency;
                audio.Play();
            }
            else if (bgm != null)
            {
                bgm.PlayUltimateTheme(summon.ultimateTheme, 72f, ThemePitch);
            }

            view.BuildCurtain(canvas);
            SoundEffectCatalogSO.Get()?.PlayUltimateChant();
            float start = Time.unscaledTime;
            while (view._root != null)
            {
                ct.ThrowIfCancellationRequested();
                float t = Time.unscaledTime - start;
                if (showTitle && t >= TitleStart)
                {
                    if (t >= TitleStart + UltimateSkillTitle.Duration) break;
                    if (view._content.gameObject.activeSelf)
                    {
                        if (view._curtain != null) view._curtain.gameObject.SetActive(false);
                        view._content.gameObject.SetActive(false);
                        SoundEffectCatalogSO.Get()?.PlayUltimateSkillTitle();
                    }
                    title.Draw(t - TitleStart, view._light);
                }
                else
                {
                    if (t >= ChantEnd) break;
                    view.Draw(t, ui);
                }
                await Task.Yield();
            }
        }
        finally
        {
            title.Dispose();
            if (view._curtain != null) Object.Destroy(view._curtain.gameObject);
            if (view._root != null)
            {
                view._root.gameObject.SetActive(false);
                Object.Destroy(view._root.gameObject);
            }
            if (view._chantMaterial != null) Object.Destroy(view._chantMaterial);
            if (view._radialBlur != null) Object.Destroy(view._radialBlur);
            if (view._auraTexture != null) RenderTexture.ReleaseTemporary(view._auraTexture);
            if (pausedHere && bgm != null) bgm.ResumeBgmInstantFromPresentation();
        }
    }

    private void Build(Canvas canvas, Sprite sprite, TMP_FontAsset font)
    {
        _root = Layer(canvas.transform, "UltimateChant");
        var content = Layer(_root, "Chant");
        _content = content.gameObject.AddComponent<CanvasGroup>();
        content.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.76f);
        _portrait = Layer(content, "SummonPortrait");
        _portrait.anchorMin = _portrait.anchorMax = Vector2.zero;
        _portrait.pivot = _style.portraitPivot;
        var image = _portrait.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        if (_style.chantBlurBoost > 0)
        {
            var shader = Resources.Load<Shader>("UI/ChantRadialBlur");
            if (shader != null && shader.isSupported)
            {
                _radialBlur = new Material(shader);
                var uv = UnityEngine.Sprites.DataUtility.GetOuterUV(sprite);
                var pivot = _portrait.pivot;
                _radialBlur.SetVector("_Focus", new Vector2(
                    Mathf.Lerp(uv.x, uv.z, pivot.x), Mathf.Lerp(uv.y, uv.w, pivot.y)));
                image.material = _radialBlur;
            }
        }
        var portraitBlur = _portraitBlur = _portrait.gameObject.AddComponent<MotionBlurSimple>();
        // Track both anchoredPosition and the sizeDelta change during the zoom.
        portraitBlur.UpdateMode = VertexModifierSource.TranformAndVertex;
        portraitBlur.SampleCount = 10;
        portraitBlur.Strength = 1.5f;
        portraitBlur.BlendStrength = 3.5f;
        portraitBlur.FrameRateIndependent = true;
        _aspect = sprite.rect.height / sprite.rect.width;
        BuildAura(content, sprite);

        font.TryAddCharacters(string.Concat(_style.chant), out _);
        var preset = Resources.Load<Material>("UI/NotoSansJP-ExtraBold SDF - Ifrit Chant");
        _chantMaterial = Object.Instantiate(font.material);
        if (preset != null)
            _chantMaterial.CopyPropertiesFromMaterial(preset);
        else
            Debug.LogWarning("[UltimateChantPresentation] Chant material preset is missing.");
        var glow = _style.accent;
        glow.a = 0.42f;
        _chantMaterial.SetColor("_GlowColor", glow);
        float width = _root.rect.width;
        for (int i = 0; i < _style.chant.Length; i++)
        {
            var line = _lines[i] = Layer(content, "Line" + (i + 1));
            line.anchorMin = line.anchorMax = new Vector2(0.5f, LineHeights[i]);
            line.sizeDelta = new Vector2(width * 1.2f, width * 0.25f);
            var tmp = line.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.raycastTarget = false;
            tmp.font = font;
            tmp.fontSharedMaterial = _chantMaterial;
            tmp.fontSize = width * Mathf.Min(0.156f, 0.93f / _style.chant[i].Length);
            tmp.enableWordWrapping = false;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.text = _style.chant[i];
            tmp.enableVertexGradient = true;
            var top = _style.accent;
            var bottom = _style.shadow;
            tmp.colorGradient = new VertexGradient(top, top, bottom, bottom);
            var shift = _shifts[i] = line.gameObject.AddComponent<UIEffect>();
            shift.samplingFilter = SamplingFilter.RgbShift;
            shift.samplingWidth = 1f;
            shift.samplingScale = 1f;
            line.gameObject.SetActive(false);
            var blur = _textBlurs[i] = line.gameObject.AddComponent<MotionBlurSimpleTMP>();
            blur.UpdateMode = VertexModifierSource.Transform;
            blur.SampleCount = 10;
            blur.Strength = 0.7f;
            blur.BlendStrength = 2.5f;
            blur.FrameRateIndependent = true;
        }
        _light = Layer(_root, "Transition").gameObject.AddComponent<Image>();
        _light.color = Color.black;
    }

    private void BuildAura(RectTransform content, Sprite sprite)
    {
        var shader = Resources.Load<Shader>("UI/ChantAura");
        if (shader == null || !shader.isSupported) return;

        // Bake the alpha contours once. UIFX only duplicates the portrait mesh.
        const int width = 768;
        int height = Mathf.RoundToInt(width * _aspect);
        var previous = RenderTexture.active;
        var bake = new Material(shader);
        var scratch = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        try
        {
            bake.SetVector("_SpriteUV", UnityEngine.Sprites.DataUtility.GetOuterUV(sprite));
            bake.SetColor("_Tint", _style.accent);
            bake.SetFloat("_Aspect", _aspect);
            scratch.wrapMode = TextureWrapMode.Clamp;
            scratch.filterMode = FilterMode.Bilinear;
            Graphics.Blit(sprite.texture, scratch, bake, 0);
            _auraTexture = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            _auraTexture.filterMode = FilterMode.Bilinear;
            _auraTexture.wrapMode = TextureWrapMode.Clamp;
            Graphics.Blit(scratch, _auraTexture, bake, 1);
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(scratch);
            Object.Destroy(bake);
        }

        var rect = Layer(content, "Portrait glow and shadow");
        rect.SetSiblingIndex(_portrait.GetSiblingIndex());
        rect.anchorMin = rect.anchorMax = Vector2.zero;
        rect.pivot = Vector2.one * 0.5f;
        _aura = rect.gameObject.AddComponent<RawImage>();
        _aura.texture = _auraTexture;
        _aura.raycastTarget = false;
    }

    internal static RectTransform Layer(Transform parent, string name)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
        return rect;
    }

    private static float EaseOut(float progress) => 1f - Mathf.Pow(1f - Mathf.Clamp01(progress), 3);

    private void BuildCurtain(Canvas canvas)
    {
        // A sibling of the fullscreen flash, so only the slit lights up.
        _curtain = Layer(canvas.transform, "SummonSlashReveal");
        _upper = BlackPanel(_curtain, "Upper", 0f);
        _lower = BlackPanel(_curtain, "Lower", 1f);
    }

    private static RectTransform BlackPanel(Transform parent, string name, float pivotY)
    {
        var panel = Layer(parent, name);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = new Vector2(0.5f, pivotY);
        var image = panel.gameObject.AddComponent<Image>();
        image.color = Color.black;
        image.raycastTarget = false;
        return panel;
    }

    private void DrawCurtain(float t, Vector2 size)
    {
        if (_curtain == null || !_curtain.gameObject.activeSelf) return;
        if (t >= RevealDuration)
        {
            _curtain.gameObject.SetActive(false);
            return;
        }

        _curtain.SetAsLastSibling();
        float diagonal = size.magnitude;
        float startAngle = Mathf.Atan2(size.y, size.x) * Mathf.Rad2Deg;
        float progress = t / RevealDuration;
        float turn = Mathf.SmoothStep(0f, 1f, (progress - 0.18f) / 0.82f);
        float angle = startAngle + 150f * (0.2f * EaseOut(turn) + 0.8f * turn);
        _curtain.localRotation = Quaternion.Euler(0, 0, angle);

        // The inside edges intersect at a travelling tip, then become parallel.
        float strike = Mathf.Clamp01(progress / 0.18f);
        float taper = 4f * (1f - Mathf.SmoothStep(0, 1, (progress - 0.18f) / 0.27f));
        float gap = (strike * 1.12f - 0.51f) * diagonal * Mathf.Tan(4f * Mathf.Deg2Rad);
        if (strike >= 1f)
        {
            float radians = angle * Mathf.Deg2Rad;
            float extent = 0.5f * (size.x * Mathf.Abs(Mathf.Sin(radians))
                + size.y * Mathf.Abs(Mathf.Cos(radians)));
            gap = Mathf.Lerp(gap, extent + 1f, turn);
        }
        _upper.sizeDelta = _lower.sizeDelta = new Vector2(diagonal * 2f, diagonal * 1.5f);
        _upper.anchoredPosition = Vector2.up * gap;
        _lower.anchoredPosition = Vector2.down * gap;
        _upper.localRotation = Quaternion.Euler(0, 0, -taper);
        _lower.localRotation = Quaternion.Euler(0, 0, taper);
    }

    private void Draw(float t, BattleUIManager ui)
    {
        Vector2 size = _root.rect.size;
        float enter = EaseOut(t / Entrance);
        float drift = Mathf.SmoothStep(0, 1, (t - Entrance) / Drift);
        float exit = Mathf.Clamp01((t - ExitAt) / Exit);
        float width = size.y * Mathf.Lerp(2.48f, 1.58f, enter);
        float x = Mathf.Lerp(1.22f, 0.19f, enter) + 0.09f * drift;
        float y = Mathf.Lerp(0.59f, 0.49f, enter) - 0.03f * drift + 0.09f * exit;
        bool fromLeft = _style.entersFromLeft;
        if (fromLeft)
        {
            x = 1 - x;
            y += 0.035f; // Keep the face between the second and third chant lines.
        }
        if (_style.chantBlurBoost > 0)
        {
            // The slash hides the first frames. Let the zoom trail out as it opens.
            float arrival = 1 - Mathf.SmoothStep(0, 1, (t - 0.16f) / 0.40f);
            float departure = Mathf.SmoothStep(0, 1, (t - ExitAt + 0.10f) / 0.15f);
            float burst = Mathf.Max(arrival, departure) * _style.chantBlurBoost;
            float strength = 1.5f + 1.2f * burst;
            if (_portraitBlur.Strength != strength) _portraitBlur.Strength = strength;
            if (_radialBlur != null) _radialBlur.SetFloat("_Blur", 0.16f * burst);
        }
        float trailingEdge = fromLeft ? _portrait.pivot.x : 1 - _portrait.pivot.x;
        float exitDistance = (0.28f * size.x + width * trailingEdge) * (fromLeft ? -1 : 1);
        _portrait.sizeDelta = new Vector2(width, width * _aspect);
        _portrait.anchoredPosition = new Vector2(x * size.x - exitDistance * exit, y * size.y);
        if (_aura != null)
        {
            var rect = _aura.rectTransform;
            rect.sizeDelta = _portrait.sizeDelta * 1.16f;
            rect.anchoredPosition = _portrait.anchoredPosition + _portrait.rect.center;
            int line = Mathf.Min(_lines.Length - 1, Mathf.FloorToInt(t / LineInterval));
            float pulse = 1 - EaseOut((t - line * LineInterval) / 0.36f);
            _aura.color = new Color(1, 1, 1, (0.86f + 0.14f * pulse) * (1 - exit));
        }

        for (int i = 0; i < _lines.Length; i++)
        {
            float age = t - i * LineInterval;
            if (age < 0) break;
            if (i >= _flashedLines)
            {
                _lines[i].gameObject.SetActive(true);
                // First flash peaks after the opening black frame.
                if (i > 0 || t >= 0.06f)
                {
                    ui?.PlayFullscreenWhiteFlashMs(34f);
                    _flashedLines = i + 1;
                }
            }
            float side = i % 2 == 0 ? -1 : 1;
            float rest = i == 0 ? 0 : Mathf.Min(0.086f, 0.48f - 0.5f * Mathf.Min(0.93f, 0.156f * _style.chant[i].Length));
            float slide = 1 - EaseOut(age / 0.31f);
            float offset = rest + slide + 0.023f * (1 - EaseOut(age / 1.25f));
            _lines[i].anchoredPosition = Vector2.right * (side * size.x * offset);
            _shifts[i].samplingIntensity = 0.35f * (1 - EaseOut(age / 0.27f));
            // UIEffect.OnDisable uploads TMP's original arrays. Restore the expanded
            // motion-blur mesh first, even if a frame skipped both end times.
            if (age >= 0.31f && _textBlurs[i].enabled)
            {
                _textBlurs[i].enabled = false;
                _shifts[i].enabled = false;
            }
        }

        DrawCurtain(t, size);

        // Peak at 3.42s, then clear the flash before handing off to combat.
        float wash = Mathf.Pow(Mathf.Clamp01(exit / 0.6f), 2f);
        _content.alpha = 1 - wash;
        if (t < 0.06f)
            _light.color = Color.Lerp(Color.black, Color.white, t / 0.06f);
        else
        {
            float alpha = t < ExitAt
                ? 1 - EaseOut((t - 0.06f) / (LineInterval - 0.06f))
                : wash * (1 - Mathf.SmoothStep(0, 1, (exit - 0.6f) / 0.4f));
            _light.color = new Color(1, 1, 1, alpha);
        }
    }
}
