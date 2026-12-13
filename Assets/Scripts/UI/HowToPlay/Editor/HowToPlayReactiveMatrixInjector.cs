using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Injects the physical/magic reactive matrix into the hand-edited Reactive detail prefab.</summary>
public static class HowToPlayReactiveMatrixInjector
{
    const string ReactivePrefabPath = "Assets/Resources/HowToPlay/Details/Reactive.prefab";
    const string Table1Name = "Table1";
    const string RequestPath = "Assets/Resources/HowToPlay/REACTIVE_MATRIX_INJECT_REQUEST.txt";

    [InitializeOnLoadMethod]
    static void QueueInjectIfRequested()
    {
        EditorApplication.delayCall += TryInjectRequested;
    }

    static void TryInjectRequested()
    {
        if (!File.Exists(RequestPath))
            return;

        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += TryInjectRequested;
            return;
        }

        try
        {
            Inject();
        }
        catch (Exception ex)
        {
            Debug.LogError("[HowToPlayReactiveMatrixInjector] inject failed: " + ex);
        }
        finally
        {
            if (File.Exists(RequestPath))
                File.Delete(RequestPath);
            var meta = RequestPath + ".meta";
            if (File.Exists(meta))
                File.Delete(meta);
        }
    }

    [MenuItem("DivineField/How To Play/Inject Reactive Attack-Kind Matrix Into Reactive Prefab")]
    public static void InjectFromMenu() => Inject();

    /// <summary>Unity batchmode: -executeMethod HowToPlayReactiveMatrixInjector.Inject</summary>
    public static void Inject()
    {
        var root = PrefabUtility.LoadPrefabContents(ReactivePrefabPath);
        try
        {
            var scroll = root.GetComponentInChildren<ScrollRect>(true);
            if (scroll == null || scroll.content == null)
                throw new InvalidOperationException("ScrollRect/content missing on " + ReactivePrefabPath);

            var content = scroll.content;
            RemoveExistingMatrix(content);

            var font = FindBodyFont(root);
            int insertIndex = FindInsertIndex(content);

            var table = HowToPlayPageBuilder.BuildReactiveAttackKindMatrix(content, font);
            if (table != null)
                table.SetSiblingIndex(insertIndex);

            bool scrollWasEnabled = scroll.enabled;
            scroll.enabled = false;
            HowToPlayDetailLayoutFixer.ApplyOn(root);
            scroll.enabled = scrollWasEnabled;

            PrefabUtility.SaveAsPrefabAsset(root, ReactivePrefabPath);
            Debug.Log("[HowToPlayReactiveMatrixInjector] injected matrix into " + ReactivePrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static void RemoveExistingMatrix(RectTransform content)
    {
        var existing = content.Find(HowToPlayPageBuilder.ReactiveAttackKindMatrixName);
        if (existing != null)
            UnityEngine.Object.DestroyImmediate(existing.gameObject);
    }

    static int FindInsertIndex(RectTransform content)
    {
        int table1Index = -1;
        for (int i = 0; i < content.childCount; i++)
        {
            if (content.GetChild(i).name == Table1Name)
            {
                table1Index = i;
                break;
            }
        }

        return table1Index >= 0 ? table1Index + 1 : content.childCount;
    }

    static TMP_FontAsset FindBodyFont(GameObject root)
    {
        var tmps = root.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < tmps.Length; i++)
        {
            if (tmps[i].name == "SelectedRuleText" && tmps[i].font != null)
                return tmps[i].font;
        }

        for (int i = 0; i < tmps.Length; i++)
        {
            if (tmps[i].font != null)
                return tmps[i].font;
        }

        return null;
    }
}