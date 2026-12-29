using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

public static class UltimateSkillCutInPresentation
{
    private const float Strike = 0.16f;
    private const float Open = 0.23f;
    private const float Slide = 0.46f;
    private const float CloseAt = 1.14f;
    private const float Close = 0.16f;
    private const float Fade = 0.12f;
    private const float Duration = CloseAt + Close + Fade;

    public static async Task PlayAsync(SummonData summon, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (summon == null || !summon.HasUltimateCutIn)
            return;

        var canvas = BattleUIManager.I != null ? BattleUIManager.I.GetPopupCanvas() : null;
        if (canvas == null) return;
        var shader = Resources.Load<Shader>("UI/UltimateSkillCutIn");
        if (shader == null || !shader.isSupported)
        {
            Debug.LogWarning("UltimateSkillCutIn shader unavailable");
            return;
        }

        var sprite = summon.ultimateSkillCutInSprite;
        var material = new Material(shader);
        GameObject overlay = null;
        try
        {
            overlay = new GameObject("UltimateSkillCutIn", typeof(RectTransform), typeof(RawImage));
            var image = overlay.GetComponent<RawImage>();
            var rect = image.rectTransform;
            rect.SetParent(canvas.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            image.raycastTarget = true;
            image.texture = sprite.texture;
            image.material = material;
            material.SetVector("_SpriteUV", UnityEngine.Sprites.DataUtility.GetOuterUV(sprite));
            material.SetFloat("_SpriteAspect", sprite.rect.width / sprite.rect.height);
            var style = summon.ultimateCutIn;
            material.SetVector("_Accent", style.accent);
            material.SetVector("_Shadow", style.shadow);
            material.SetVector("_Focus", new Vector4(style.face.x, style.face.y, style.faceScale * 0.91f, 0));

            if (summon.ultimateSkillSE != null)
                SoundEffectPlayer.I?.Play(summon.ultimateSkillSE);

            float start = Time.unscaledTime;
            while (rect != null)
            {
                ct.ThrowIfCancellationRequested();
                float time = Time.unscaledTime - start;
                if (time >= Duration) break;
                SetFrame(material, rect.rect.size, time);
                await Task.Yield();
            }
            ct.ThrowIfCancellationRequested();
        }
        finally
        {
            if (overlay != null)
            {
                overlay.SetActive(false);
                Object.Destroy(overlay);
            }
            Object.Destroy(material);
        }
    }

    private static void SetFrame(Material material, Vector2 size, float time)
    {
        float sweep = Mathf.Clamp01(time / Strike);
        float reveal = Mathf.Clamp01((time - Strike) / Open);
        float enter = Mathf.Clamp01((time - Strike) / Slide);
        float exit = Mathf.Clamp01((time - CloseAt) / Close);
        float opening = (1f - Mathf.Pow(1f - reveal, 3f)) * (1f - exit * exit);
        float x = 1.35f * Mathf.Pow(1f - enter, 3f) - 0.065f * (time - 0.65f);
        float opacity = Mathf.Clamp01((Duration - time) / Fade);
        material.SetVector("_Frame", new Vector4(sweep, opening, x, opacity));
        material.SetVector("_View", new Vector4(size.y / Mathf.Max(1f, size.x), time, 0, 0));
    }
}
