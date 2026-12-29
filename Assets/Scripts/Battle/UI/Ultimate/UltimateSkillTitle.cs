using Coffee.UIEffects;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static UltimateChantPresentation;

/// <summary>Ultimate skill title. The first frame coincides with the chant's white-out.</summary>
internal sealed class UltimateSkillTitle : System.IDisposable
{
    private const float FlashStart = 2.54f;
    private const float WhiteOut = FlashStart + 0.90f;
    public const float Duration = WhiteOut + 0.46f;
    private RectTransform _stage, _top, _bottom;
    private Material _portrait, _japanese, _english;
    private Row[] _rows;
    private float _aspect, _faceScale;
    private bool _vertical;

    public bool Build(RectTransform parent, Sprite sprite, Material chant, UltimateCutInStyle style)
    {
        if (sprite == null) return false;
        var shader = Resources.Load<Shader>("UI/UltimateSkillTitle");
        if (shader == null || !shader.isSupported) return false;

        _stage = Layer(parent, "Ultimate skill");
        var image = _stage.gameObject.AddComponent<RawImage>();
        image.texture = sprite.texture;
        _portrait = new Material(shader);
        _portrait.SetVector("_SpriteUV", UnityEngine.Sprites.DataUtility.GetOuterUV(sprite));
        _aspect = sprite.rect.width / sprite.rect.height;
        image.material = _portrait;
        _faceScale = style.faceScale;
        _portrait.SetVector("_Eyes", style.face);
        _portrait.SetColor("_Shadow", style.shadow);

        var font = TMP_Settings.defaultFontAsset;
        font.TryAddCharacters(style.upperTitle + style.lowerTitle, out _);
        var ferrum = Resources.Load<TMP_FontAsset>("UI/Ferrum Ifrit SDF");
        var preset = Resources.Load<Material>("UI/Ferrum Ifrit SDF - Scarlet");
        if (ferrum == null) ferrum = font;
        _japanese = Object.Instantiate(font.material);
        _japanese.CopyPropertiesFromMaterial(chant);
        _japanese.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.105f);
        _english = Object.Instantiate(ferrum.material);
        if (preset != null && preset.mainTexture == ferrum.atlasTexture)
            _english.CopyPropertiesFromMaterial(preset);

        _english.SetColor("_FaceColor", style.accent * new Color(0.86f, 0.86f, 0.86f, 1));
        _english.SetColor("_UnderlayColor", style.shadow * new Color(0.34f, 0.34f, 0.34f, 1));
        var glow = style.accent;
        glow.a = 0.24f;
        _english.SetColor("_GlowColor", glow);

        _vertical = style.titleLayout == UltimateCutInStyle.TitleLayout.Vertical;
        if (_vertical)
        {
            _english.SetColor("_FaceColor", Color.white);
            _english.SetColor("_OutlineColor", Color.Lerp(style.shadow, style.accent, 0.55f));
            _english.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.12f);
            _top = Band("Vertical band");
            _top.localRotation = Quaternion.identity;
            var tint = Color.Lerp(Color.black, style.shadow, 0.48f);
            tint.a = 0.78f;
            _top.GetComponent<Image>().color = tint;
            string japanese = style.upperTitle + style.lowerTitle;
            string english = style.upperEnglish + " " + style.lowerEnglish;
            float span = _stage.rect.height / _stage.rect.width * 0.62f;
            float step = Mathf.Min(0.244f, span / japanese.Length);
            float latinStep = Mathf.Min(0.062f, span / english.Length);
            _rows = new[]
            {
                new Row(_stage, japanese, font, _japanese, 0.37f, step, 0.615f, step * 1.04f, 0.80f, style),
                new Row(_stage, english, ferrum, _english, 0.51f, latinStep, 0.615f, latinStep * 1.42f, 0.598f, style)
            };
            _stage.gameObject.SetActive(false);
            return true;
        }

        _top = Band("Top band");
        _bottom = Band("Bottom band");
        float upperScale = Mathf.Min(1f, 0.82f / (0.18f + 0.156f * (style.upperTitle.Length - 1)));
        _rows = new[]
        {
            new Row(_stage, style.upperTitle, font, _japanese, 0.35f, 0.156f * upperScale, 0.907f, 0.18f * upperScale, 0.145f, style),
            new Row(_stage, style.upperEnglish, ferrum, _english, 0.42f, 0.082f, 0.805f, 0.078f, 0.079f, style),
            new Row(_stage, style.lowerTitle, font, _japanese, 0.73f, 0.185f, 0.10f, 0.18f, 0.873f - 0.185f * (style.lowerTitle.Length - 1), style),
            new Row(_stage, style.lowerEnglish, ferrum, _english, 0.78f, 0.079f, 0.198f, 0.078f, 0.766f - 0.079f * (style.lowerEnglish.Length - 1), style)
        };
        _stage.gameObject.SetActive(false);
        return true;
    }

    private RectTransform Band(string name)
    {
        var band = Layer(_stage, name);
        band.anchorMin = band.anchorMax = Vector2.one * 0.5f;
        band.localRotation = Quaternion.Euler(0, 0, 11);
        var image = band.gameObject.AddComponent<Image>();
        image.color = new Color(0, 0, 0, 0.62f);
        image.raycastTarget = false;
        return band;
    }

    private static float Ramp(float t, float start, float end) => Mathf.InverseLerp(start, end, t);
    private static float Out(float u) => 1 - Mathf.Pow(1 - u, 3);

    public void Draw(float t, Image light)
    {
        if (t >= WhiteOut)
        {
            if (_stage.gameObject.activeSelf) _stage.gameObject.SetActive(false);
            light.color = new Color(1, 1, 1, 1 - Mathf.SmoothStep(0, 1, Ramp(t, WhiteOut, Duration)));
            return;
        }
        if (!_stage.gameObject.activeSelf) _stage.gameObject.SetActive(true);
        Vector2 size = _stage.rect.size;
        float settle = 1 - Out(Ramp(t, 0, 0.43f));
        float drift = Mathf.SmoothStep(0, 1, Ramp(t, 0.38f, 2.5f));
        float rush = Mathf.Pow(Ramp(t, 2.43f, 3f), 3);
        float shake = 0.027f * (1 - Ramp(t, 0, 0.4f));
        float x = 0.463f + drift * 0.022f + shake * Mathf.Sin(t * 159);
        if (_vertical) x -= 0.145f * (1 - rush);
        float y = 0.555f - drift * 0.035f - settle * 0.10f + shake * Mathf.Cos(t * 117);
        _portrait.SetVector("_Face", new Vector4(x, y, _faceScale * (1 + settle * 0.74f + rush * 3.08f), _aspect));
        _portrait.SetVector("_Lens", new Vector4(size.y / size.x, rush * 0.39f,
            0.042f + settle * 0.09f + rush * 0.38f, 0.006f + shake * 0.25f + rush * 0.018f));

        if (_vertical)
        {
            float slide = Out(Ramp(t, 0.28f, 0.46f));
            float open = Out(Ramp(t, 0.36f, 0.75f));
            _top.sizeDelta = new Vector2(size.x * (0.008f + open * 0.295f), size.y);
            _top.anchoredPosition = new Vector2(0.30f * size.x, size.y * (1 - slide));
        }
        else
        {
            DrawBand(_top, size, t - 0.31f, 1);
            DrawBand(_bottom, size, t - 0.69f, -1);
        }
        foreach (var row in _rows) row.Draw(t, size.x);

        float white = 1 - Out(Ramp(t, 0, 0.17f));
        if ((t >= 0.18f && t < 0.22f) || (t >= 0.295f && t < 0.345f)) white = 1;
        white += Mathf.Pow(Ramp(t, FlashStart, WhiteOut), 2.2f);
        light.color = new Color(1, 1, 1, white);
    }

    private static void DrawBand(RectTransform band, Vector2 size, float age, int direction)
    {
        float slide = Out(Ramp(age, 0, 0.13f));
        float open = Out(Ramp(age, 0.045f, 0.42f));
        band.sizeDelta = new Vector2(size.x * 1.45f, size.x * (0.008f + open * 0.21f));
        band.anchoredPosition = Vector2.up * (direction * size.y * Mathf.Lerp(0.66f, 0.41f, slide));
    }

    // Keep one TMP mesh per word. Animate its glyphs without toggling individual
    // TextMeshProUGUI / UIEffect components during the canvas rebuild.
    private sealed class Row
    {
        private readonly TextMeshProUGUI _text;
        private readonly float _start, _spacing, _first, _step, _settledAt;
        private readonly bool _latin, _lower, _vertical;
        private float _age = -1, _width;

        public Row(RectTransform parent, string word, TMP_FontAsset font, Material material,
            float start, float spacing, float height, float fontSize, float first, UltimateCutInStyle style)
        {
            _start = start;
            _spacing = spacing;
            _first = first;
            _latin = word[0] < 128;
            _vertical = style.titleLayout == UltimateCutInStyle.TitleLayout.Vertical;
            _lower = height < 0.5f;
            _step = _latin ? 0.052f : 0.13f;
            _settledAt = Mathf.Max(0.63f, (word.Length - 1) * _step + 0.26f);

            var row = Layer(parent, word);
            row.anchorMin = new Vector2(0, height);
            row.anchorMax = new Vector2(1, height);
            row.sizeDelta = new Vector2(0, parent.rect.width * 0.4f);
            _text = row.gameObject.AddComponent<TextMeshProUGUI>();
            _text.font = font;
            _text.fontSharedMaterial = material;
            _text.text = word;
            _text.fontSize = parent.rect.width * fontSize;
            _text.fontStyle = _vertical && !_latin ? FontStyles.Normal : FontStyles.Italic;
            _text.fontWeight = FontWeight.Regular;
            _text.enableWordWrapping = false;
            _text.alignment = TextAlignmentOptions.Center;
            _text.raycastTarget = false;
            if (!_latin)
            {
                _text.enableVertexGradient = true;
                var bottom = Color.Lerp(style.shadow, style.accent, 0.30f);
                _text.colorGradient = new VertexGradient(style.accent, style.accent, bottom, bottom);
            }
            var rgb = row.gameObject.AddComponent<UIEffect>();
            rgb.samplingFilter = SamplingFilter.RgbShift;
            rgb.samplingIntensity = _latin ? 0.025f : 0.12f;
            _text.OnPreRenderText += PositionGlyphs;
        }

        public void Draw(float t, float width)
        {
            float age = t - _start;
            if (age < 0 || (_age >= _settledAt && _width == width)) return;
            _age = age;
            _width = width;
            _text.ForceMeshUpdate();
        }

        private void PositionGlyphs(TMP_TextInfo info)
        {
            float tracking = 1 - Out(Ramp(_age, 0, 0.63f));
            for (int i = 0; i < info.characterCount; i++)
            {
                var glyph = info.characterInfo[i];
                if (!glyph.isVisible) continue;
                var mesh = info.meshInfo[glyph.materialReferenceIndex];
                int first = glyph.vertexIndex;
                float local = _age - i * _step;
                if (local < 0)
                {
                    for (int v = first; v < first + 4; v++) mesh.colors32[v].a = 0;
                    continue;
                }

                float zoom = 1 - Out(Ramp(local, 0, 0.26f));
                float x = _first + i * _spacing * (1 + tracking * 0.55f);
                if (_lower) x -= 0.18f * tracking;
                float center = (glyph.origin + glyph.xAdvance) * 0.5f;
                float target = _width * (x - 0.055f * zoom - 0.5f);
                float scale = (1 + 1.45f * zoom) * (_latin && i == 0 ? 1.32f : 1);
                if (_vertical)
                {
                    // Stack upright Japanese glyphs. Turn the full English line clockwise.
                    float column = _width * (_first - 0.5f);
                    float along = _width * ((i - (info.characterCount - 1) * 0.5f)
                        * _spacing * (1 + tracking * 0.55f) - 0.055f * zoom);
                    for (int v = first; v < first + 4; v++)
                    {
                        var p = mesh.vertices[v];
                        float dx = (p.x - center) * scale;
                        float dy = p.y * scale;
                        p.x = column + (_latin ? dy : dx);
                        p.y = -along + (_latin ? -dx * 1.18f : dy);
                        mesh.vertices[v] = p;
                    }
                    continue;
                }
                for (int v = first; v < first + 4; v++)
                {
                    var p = mesh.vertices[v];
                    p.x = target + (p.x - center) * scale * (_latin ? 0.93f : 1);
                    p.y *= scale;
                    mesh.vertices[v] = p;
                }
            }
        }
    }
    public void Dispose()
    {
        if (_portrait != null) Object.Destroy(_portrait);
        if (_japanese != null) Object.Destroy(_japanese);
        if (_english != null) Object.Destroy(_english);
    }
}
