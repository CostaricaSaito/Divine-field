using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Bakes HowToPlayPages into editable detail prefabs under Resources/HowToPlay/Details.
/// Menu: DivineField / How To Play / Bake Detail Prefabs From Current Pages
/// </summary>
public static class HowToPlayPrefabBaker
{
    const string SourcePrefabPath = "Assets/Resources/Prefab/RuleDetail Variant.prefab";
    const string CatalogPath = "Assets/Resources/HowToPlay/HowToPlayCatalog.asset";
    const string OutputDir = "Assets/Resources/HowToPlay/Details";
    const string RequestPath = "Assets/Resources/HowToPlay/BAKE_REQUEST.txt"; // auto-bake once when this request file exists

    static readonly HowToPlayRuleKind[] Kinds =
    {
        HowToPlayRuleKind.Basic,
        HowToPlayRuleKind.Turn,
        HowToPlayRuleKind.CardRule,
        HowToPlayRuleKind.Magic,
        HowToPlayRuleKind.EconomicAction,
        HowToPlayRuleKind.Element,
        HowToPlayRuleKind.Reactive,
        HowToPlayRuleKind.StatusEffect,
        HowToPlayRuleKind.Summons,
    };

    [InitializeOnLoadMethod]
    static void QueueBakeIfRequested()
    {
        EditorApplication.delayCall += TryBakeRequested;
    }

    static void TryBakeRequested()
    {
        if (!File.Exists(RequestPath))
            return;

        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += TryBakeRequested;
            return;
        }

        try
        {
            BakeAll();
        }
        catch (Exception ex)
        {
            Debug.LogError("[HowToPlayPrefabBaker] bake failed: " + ex);
        }
        finally
        {
            if (File.Exists(RequestPath))
                File.Delete(RequestPath);
            var meta = RequestPath + ".meta";
            if (File.Exists(meta))
                File.Delete(meta);
            AssetDatabase.Refresh();
        }
    }

    [MenuItem("DivineField/How To Play/Bake Detail Prefabs From Current Pages")]
    public static void BakeAll()
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(SourcePrefabPath);
        if (source == null)
            throw new InvalidOperationException("Missing source prefab: " + SourcePrefabPath);

        if (!Directory.Exists(OutputDir))
            Directory.CreateDirectory(OutputDir);

        int baked = 0;
        for (int i = 0; i < Kinds.Length; i++)
        {
            var kind = Kinds[i];
            if (!HowToPlayPages.TryGet(kind, out var page) || page == null)
            {
                Debug.LogWarning("[HowToPlayPrefabBaker] no page for " + kind);
                continue;
            }

            BakeOne(source, kind, page);
            baked++;
        }

        AssignCatalog();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[HowToPlayPrefabBaker] baked " + baked + " how-to-play detail prefabs into " + OutputDir);
    }

    static void BakeOne(GameObject source, HowToPlayRuleKind kind, HowToPlayPage page)
    {
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
        PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        instance.name = kind.ToString();

        var scroll = instance.GetComponentInChildren<ScrollRect>(true);
        if (scroll == null)
        {
            UnityEngine.Object.DestroyImmediate(instance);
            throw new InvalidOperationException("ScrollRect missing on " + SourcePrefabPath);
        }

        scroll.horizontal = false;
        scroll.scrollSensitivity = 40f;

        var content = scroll.content;
        if (content == null)
        {
            UnityEngine.Object.DestroyImmediate(instance);
            throw new InvalidOperationException("ScrollRect content missing on " + SourcePrefabPath);
        }

        StripViewportPrototypes(scroll, content);

        var title = FindTmp(instance, "SelectedRuleText");
        TMP_FontAsset font = title != null ? title.font : null;
        if (title != null)
        {
            title.enableAutoSizing = true;
            title.fontSizeMin = 32f;
            title.fontSizeMax = 60f;
            title.text = string.IsNullOrEmpty(page.Title) ? kind.ToString() : page.Title;
        }

        HowToPlayPageBuilder.Build(content, page, font);

        var canvas = instance.GetComponentInChildren<Canvas>(true);
        if (canvas != null)
        {
            canvas.overrideSorting = true;
            canvas.sortingOrder = 200;
            var canvasRt = canvas.transform as RectTransform;
            if (canvasRt != null)
            {
                canvasRt.localScale = Vector3.one;
                canvasRt.anchorMin = new Vector2(0.5f, 0.5f);
                canvasRt.anchorMax = new Vector2(0.5f, 0.5f);
                canvasRt.pivot = new Vector2(0.5f, 0.5f);
                canvasRt.sizeDelta = new Vector2(1080f, 1920f);
                canvasRt.anchoredPosition = Vector2.zero;
            }
            EnsureModalBlocker(canvas.transform);
        }

        if (instance.GetComponent<HowToPlayDetailLayoutFixer>() == null)
            instance.AddComponent<HowToPlayDetailLayoutFixer>();

        // Disable ScrollRect while writing rects so driven properties are not saved as 0x0.
        bool scrollWasEnabled = scroll.enabled;
        scroll.enabled = false;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        HowToPlayDetailLayoutFixer.ApplyOn(instance);

        string assetPath = OutputDir + "/" + kind + ".prefab";
        PrefabUtility.SaveAsPrefabAsset(instance, assetPath, out bool success);
        scroll.enabled = scrollWasEnabled;
        UnityEngine.Object.DestroyImmediate(instance);
        if (!success)
            throw new InvalidOperationException("SaveAsPrefabAsset failed: " + assetPath);

        PersistViewportOnDisk(assetPath);
    }

    static void PersistViewportOnDisk(string assetPath)
    {
        var root = PrefabUtility.LoadPrefabContents(assetPath);
        try
        {
            var scroll = root.GetComponentInChildren<ScrollRect>(true);
            if (scroll == null) return;

            bool wasEnabled = scroll.enabled;
            scroll.enabled = false;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            HowToPlayDetailLayoutFixer.ApplyOn(root);
            scroll.enabled = wasEnabled;
            PrefabUtility.SaveAsPrefabAsset(root, assetPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static void StripViewportPrototypes(ScrollRect scroll, RectTransform content)
    {
        var viewport = scroll.viewport;
        if (viewport == null) return;

        for (int i = viewport.childCount - 1; i >= 0; i--)
        {
            var child = viewport.GetChild(i);
            if (child == content) continue;
            UnityEngine.Object.DestroyImmediate(child.gameObject);
        }
    }

    static void EnsureModalBlocker(Transform canvasTransform)
    {
        if (canvasTransform.Find("ModalBlocker") != null) return;

        var go = new GameObject("ModalBlocker", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(canvasTransform, false);
        go.transform.SetAsFirstSibling();

        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        var img = go.GetComponent<Image>();
        img.color = new Color(0f, 0f, 0f, 0f);
        img.raycastTarget = true;
    }

    static TMP_Text FindTmp(GameObject root, string objectName)
    {
        var tmps = root.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < tmps.Length; i++)
        {
            if (tmps[i].name == objectName)
                return tmps[i];
        }
        return null;
    }

    static void AssignCatalog()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<HowToPlayCatalog>(CatalogPath);
        if (catalog == null)
        {
            Debug.LogWarning("[HowToPlayPrefabBaker] catalog not found: " + CatalogPath);
            return;
        }

        var so = new SerializedObject(catalog);
        var entries = so.FindProperty("entries");
        if (entries == null || !entries.isArray) return;

        for (int i = 0; i < entries.arraySize; i++)
        {
            var entry = entries.GetArrayElementAtIndex(i);
            var kindProp = entry.FindPropertyRelative("kind");
            if (kindProp == null) continue;

            var kind = (HowToPlayRuleKind)kindProp.intValue;
            if (Array.IndexOf(Kinds, kind) < 0) continue;

            string assetPath = OutputDir + "/" + kind + ".prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            var prefabProp = entry.FindPropertyRelative("detailPrefab");
            var pathProp = entry.FindPropertyRelative("detailPrefabResourcePath");
            if (prefabProp != null)
                prefabProp.objectReferenceValue = prefab;
            if (pathProp != null)
                pathProp.stringValue = "HowToPlay/Details/" + kind;
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(catalog);
    }
}
