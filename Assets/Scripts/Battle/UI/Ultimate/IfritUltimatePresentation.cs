using System.Threading;
using System.Threading.Tasks;
using ChocDino.UIFX;
using Coffee.UIEffects;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Megiddo Flame chant, between the attack sheet and combat resolution.</summary>
public sealed class IfritUltimatePresentation
{
    private const float Entrance = 0.30f;
    private const float Drift = 2.50f;
    private const float ExitAt = Entrance + Drift;
    private const float Exit = 0.20f;
    private const float FadeBack = 0.42f;
    private const float LineInterval = 0.50f;
    private static readonly string[] Chant = { "灼熱の業火よ", "世界を包み", "物皆一切を", "灰燼へ帰せ" };
    private static readonly float[] LineHeights = { 0.895f, 0.655f, 0.402f, 0.126f };

    private Material _chantMaterial;
    private readonly RectTransform[] _lines = new RectTransform[Chant.Length];
    private readonly UIEffect[] _shifts = new UIEffect[Chant.Length];
    private readonly MotionBlurSimpleTMP[] _textBlurs = new MotionBlurSimpleTMP[Chant.Length];
    private RectTransform _root, _portrait;
    private CanvasGroup _content;
    private Image _light;
    private float _aspect;
    private int _flashedLines;

    public static async Task PlayAsync(SummonData summon, CancellationToken ct, bool preview = false)
    {
        ct.ThrowIfCancellationRequested();
        var ui = BattleUIManager.I;
        var canvas = ui != null ? ui.GetMainUICanvas() : null;
        if (canvas == null || summon.ultimatePortrait == null) return;

        var bgm = BattleBgmController.Instance;
        bool pausedHere = false;
        var view = new IfritUltimatePresentation();
        try
        {
            view.Build(canvas, summon.ultimatePortrait, TMP_Settings.defaultFontAsset);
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
                audio.volume = bgm != null && bgm.BgmSource != null ? bgm.BgmSource.volume : 0f;
                audio.timeSamples = 72 * audio.clip.frequency;
                audio.Play();
            }
            else if (bgm != null)
            {
                bgm.PlayUltimateTheme(summon.ultimateTheme, 72f);
            }

            if (summon.ultimateEntranceSE != null) SoundEffectPlayer.I?.Play(summon.ultimateEntranceSE);
            float start = Time.unscaledTime;
            while (view._root != null)
            {
                ct.ThrowIfCancellationRequested();
                float t = Time.unscaledTime - start;
                if (t >= ExitAt + Exit + FadeBack) break;
                view.Draw(t, ui);
                await Task.Yield();
            }
        }
        finally
        {
            if (view._root != null)
            {
                view._root.gameObject.SetActive(false);
                Object.Destroy(view._root.gameObject);
            }
            if (view._chantMaterial != null) Object.Destroy(view._chantMaterial);
            if (pausedHere && bgm != null) bgm.ResumeBgmInstantFromPresentation();
        }
    }

    private void Build(Canvas canvas, Sprite sprite, TMP_FontAsset font)
    {
        _root = Layer(canvas.transform, "IfritUltimate");
        var content = Layer(_root, "Chant");
        _content = content.gameObject.AddComponent<CanvasGroup>();
        content.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.76f);
        _portrait = Layer(content, "Ifrit");
        _portrait.anchorMin = _portrait.anchorMax = Vector2.zero;
        _portrait.pivot = new Vector2(0.454f, 0.536f); // eye in the left-facing sprite
        _portrait.gameObject.AddComponent<Image>().sprite = sprite;
        var portraitBlur = _portrait.gameObject.AddComponent<MotionBlurSimple>();
        // Track both anchoredPosition and the sizeDelta change during the zoom.
        portraitBlur.UpdateMode = VertexModifierSource.TranformAndVertex;
        portraitBlur.SampleCount = 10;
        portraitBlur.Strength = 1.5f;
        portraitBlur.BlendStrength = 3.5f;
        portraitBlur.FrameRateIndependent = true;
        _aspect = sprite.rect.height / sprite.rect.width;

        font.TryAddCharacters(string.Concat(Chant), out _);
        var preset = Resources.Load<Material>("UI/NotoSansJP-ExtraBold SDF - Ifrit Chant");
        _chantMaterial = Object.Instantiate(font.material);
        if (preset != null)
            _chantMaterial.CopyPropertiesFromMaterial(preset);
        else
            Debug.LogWarning("[IfritUltimatePresentation] Chant material preset is missing.");
        float width = _root.rect.width;
        for (int i = 0; i < Chant.Length; i++)
        {
            var line = _lines[i] = Layer(content, "Line" + (i + 1));
            line.anchorMin = line.anchorMax = new Vector2(0.5f, LineHeights[i]);
            line.sizeDelta = new Vector2(width * 1.2f, width * 0.25f);
            var tmp = line.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.raycastTarget = false;
            tmp.font = font;
            tmp.fontSharedMaterial = _chantMaterial;
            tmp.fontSize = width * 0.156f;
            tmp.enableWordWrapping = false;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.text = Chant[i];
            tmp.enableVertexGradient = true;
            var top = new Color32(255, 12, 0, 255);
            var bottom = new Color32(83, 0, 0, 255);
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

    private static RectTransform Layer(Transform parent, string name)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
        return rect;
    }

    private static float EaseOut(float progress) => 1f - Mathf.Pow(1f - Mathf.Clamp01(progress), 3);

    private void Draw(float t, BattleUIManager ui)
    {
        Vector2 size = _root.rect.size;
        float enter = EaseOut(t / Entrance);
        float drift = Mathf.SmoothStep(0, 1, (t - Entrance) / Drift);
        float exit = Mathf.Clamp01((t - ExitAt) / Exit);
        float width = size.y * Mathf.Lerp(2.48f, 1.58f, enter);
        float x = Mathf.Lerp(1.22f, 0.19f, enter) + 0.09f * drift;
        float y = Mathf.Lerp(0.59f, 0.49f, enter) - 0.03f * drift + 0.09f * exit;
        float exitDistance = 0.28f * size.x + width * (1 - _portrait.pivot.x);
        _portrait.sizeDelta = new Vector2(width, width * _aspect);
        _portrait.anchoredPosition = new Vector2(x * size.x - exitDistance * exit, y * size.y);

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
            float rest = i == 0 ? 0 : 0.086f;
            float slide = 1 - EaseOut(age / 0.31f);
            float offset = rest + slide + 0.023f * (1 - EaseOut(age / 1.25f));
            _lines[i].anchoredPosition = Vector2.right * (side * size.x * offset);
            _shifts[i].samplingIntensity = 0.35f * (1 - EaseOut(age / 0.27f));
            if (age >= 0.27f && _shifts[i].enabled) _shifts[i].enabled = false;
            if (age >= 0.31f && _textBlurs[i].enabled) _textBlurs[i].enabled = false;
        }

        float wash = exit * exit;
        _content.alpha = 1 - wash;
        if (t < 0.06f)
            _light.color = Color.Lerp(Color.black, Color.white, t / 0.06f);
        else
        {
            float alpha = t < ExitAt
                ? 1 - EaseOut((t - 0.06f) / (LineInterval - 0.06f))
                : wash * (1 - Mathf.SmoothStep(0, 1, (t - ExitAt - Exit) / FadeBack));
            _light.color = new Color(1, 1, 1, alpha);
        }
    }
}
