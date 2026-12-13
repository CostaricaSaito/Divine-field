using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Makes how-to-play detail ScrollRect content visible in Play Mode and Prefab isolation.
/// Viewport is otherwise saved at 0x0 because ScrollRect driven properties do not apply in Prefab Mode.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public sealed class HowToPlayDetailLayoutFixer : MonoBehaviour
{
    const float CanvasWidth = 1080f;
    const float CanvasHeight = 1920f;
    const int MaxAutoFrames = 8;

    int _framesApplied;

    void OnEnable()
    {
        _framesApplied = 0;
        Apply();
    }

    void Start() => Apply();

    void LateUpdate()
    {
        if (_framesApplied >= MaxAutoFrames) return;
        _framesApplied++;
        Apply();
    }

    public void Apply()
    {
        ApplyOn(gameObject);
    }

    public static void ApplyOn(GameObject root)
    {
        if (root == null) return;

        var canvas = root.GetComponentInChildren<Canvas>(true);
        if (canvas != null)
        {
            canvas.overrideSorting = true;
            canvas.sortingOrder = 200;
            var canvasRt = canvas.transform as RectTransform;
            if (canvasRt != null)
            {
                if (canvasRt.localScale.x == 0f || canvasRt.localScale.y == 0f)
                    canvasRt.localScale = Vector3.one;
                if (canvasRt.rect.width < 8f || canvasRt.rect.height < 8f)
                {
                    canvasRt.anchorMin = new Vector2(0.5f, 0.5f);
                    canvasRt.anchorMax = new Vector2(0.5f, 0.5f);
                    canvasRt.pivot = new Vector2(0.5f, 0.5f);
                    canvasRt.sizeDelta = new Vector2(CanvasWidth, CanvasHeight);
                    canvasRt.anchoredPosition = Vector2.zero;
                }
            }
        }

        var scroll = root.GetComponentInChildren<ScrollRect>(true);
        if (scroll == null) return;

        scroll.horizontal = false;
        scroll.scrollSensitivity = 40f;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

        var viewport = scroll.viewport;
        if (viewport != null)
        {
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.pivot = new Vector2(0.5f, 1f);
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = Vector2.zero;
        }

        var content = scroll.content;
        if (content == null) return;

        Canvas.ForceUpdateCanvases();
        if (viewport != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(viewport);
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);

        if (content.rect.height < 8f)
        {
            float height = EstimateContentHeight(content);
            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        }

        scroll.verticalNormalizedPosition = 1f;
    }

    static float EstimateContentHeight(RectTransform content)
    {
        var vlg = content.GetComponent<VerticalLayoutGroup>();
        float height = vlg != null
            ? vlg.padding.top + vlg.padding.bottom + Mathf.Max(0, content.childCount - 1) * vlg.spacing
            : 40f;

        for (int i = 0; i < content.childCount; i++)
        {
            var child = content.GetChild(i) as RectTransform;
            if (child == null || !child.gameObject.activeSelf) continue;

            var le = child.GetComponent<LayoutElement>();
            float childH = child.rect.height;
            if (le != null)
                childH = Mathf.Max(childH, le.minHeight, le.preferredHeight);
            if (childH < 8f)
                childH = 48f;
            height += childH;
        }

        return Mathf.Max(height, 800f);
    }
}
