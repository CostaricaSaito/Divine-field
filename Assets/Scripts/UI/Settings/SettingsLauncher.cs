using UnityEngine;
using UnityEngine.UI;

/// <summary>Opens Settings.prefab from Main or Battle scene SettingsButton.</summary>
[DisallowMultipleComponent]
public sealed class SettingsLauncher : MonoBehaviour
{
    const string DefaultSettingsPrefabResourcePath = "Prefab/Settings";

    [SerializeField] private string settingsPrefabResourcePath = DefaultSettingsPrefabResourcePath;
    [SerializeField] private Transform settingsParent;
    [SerializeField] private bool playMainSettingsButtonSe;
    [Tooltip("After open, keep Scope1/Scope2 above the settings panel (Main / Battle cinemascope).")]
    [SerializeField] private bool keepCinemascopeAboveOpenPanel = true;

    Button _button;
    GameObject _openInstance;
    Transform _layerCanvasRoot;
    int? _savedScope1SiblingIndex;
    int? _savedScope2SiblingIndex;

    void Awake()
    {
        _button = GetComponent<Button>();
        if (_button != null)
            _button.onClick.AddListener(ToggleSettings);
    }

    void OnDestroy()
    {
        if (_button != null)
            _button.onClick.RemoveListener(ToggleSettings);
    }

    void ToggleSettings()
    {
        if (playMainSettingsButtonSe)
            SoundEffectCatalogSO.Get()?.PlayMainSettingsButton();

        if (_openInstance != null)
        {
            CloseOpenSettings();
            return;
        }

        OpenSettings();
    }

    void OpenSettings()
    {
        var prefab = Resources.Load<GameObject>(settingsPrefabResourcePath);
        if (prefab == null)
        {
            Debug.LogWarning($"SettingsLauncher: prefab not found at Resources/{settingsPrefabResourcePath}");
            return;
        }

        var parent = ResolveSettingsParent();
        _openInstance = parent != null ? Instantiate(prefab, parent) : Instantiate(prefab);
        PlaceOpenInstanceInHierarchy(parent);

        var view = _openInstance.GetComponent<SettingsView>();
        if (view != null)
            view.BindWillClose(OnSettingsPanelWillClose);
        else
            Debug.LogWarning("SettingsLauncher: SettingsView is not attached to the Settings prefab.");
    }

    void CloseOpenSettings()
    {
        if (_openInstance == null) return;

        RestoreCinemascopeSiblingOrder();
        Destroy(_openInstance);
        _openInstance = null;
    }

    void OnSettingsPanelWillClose()
    {
        RestoreCinemascopeSiblingOrder();
        _openInstance = null;
    }

    void PlaceOpenInstanceInHierarchy(Transform parent)
    {
        var hierarchyParent = parent != null ? parent : _openInstance.transform.parent;
        _layerCanvasRoot = hierarchyParent;

        if (keepCinemascopeAboveOpenPanel && hierarchyParent != null)
            SaveCinemascopeSiblingOrder(hierarchyParent);

        _openInstance.transform.SetAsLastSibling();

        if (!keepCinemascopeAboveOpenPanel || hierarchyParent == null)
            return;

        BringNamedSiblingsToFront(hierarchyParent, "Scope1");
        BringNamedSiblingsToFront(hierarchyParent, "Scope2");
    }

    void SaveCinemascopeSiblingOrder(Transform canvasRoot)
    {
        _savedScope1SiblingIndex = FindScopeTransform(canvasRoot, "Scope1")?.GetSiblingIndex();
        _savedScope2SiblingIndex = FindScopeTransform(canvasRoot, "Scope2")?.GetSiblingIndex();
    }

    void RestoreCinemascopeSiblingOrder()
    {
        if (_layerCanvasRoot == null)
            return;

        if (_savedScope1SiblingIndex.HasValue)
        {
            var scope1 = FindScopeTransform(_layerCanvasRoot, "Scope1");
            if (scope1 != null)
                scope1.SetSiblingIndex(_savedScope1SiblingIndex.Value);
        }

        if (_savedScope2SiblingIndex.HasValue)
        {
            var scope2 = FindScopeTransform(_layerCanvasRoot, "Scope2");
            if (scope2 != null)
                scope2.SetSiblingIndex(_savedScope2SiblingIndex.Value);
        }

        ClearCinemascopeSiblingSnapshot();
    }

    void ClearCinemascopeSiblingSnapshot()
    {
        _savedScope1SiblingIndex = null;
        _savedScope2SiblingIndex = null;
        _layerCanvasRoot = null;
    }

    static void BringNamedSiblingsToFront(Transform canvasRoot, string childName)
    {
        var child = FindScopeTransform(canvasRoot, childName);
        if (child != null)
            child.SetAsLastSibling();
    }

    static Transform FindScopeTransform(Transform canvasRoot, string childName)
    {
        if (canvasRoot == null) return null;

        var child = canvasRoot.Find(childName);
        if (child != null)
            return child;

        var transforms = canvasRoot.GetComponentsInChildren<Transform>(true);
        for (var i = 0; i < transforms.Length; i++)
        {
            if (transforms[i].name == childName)
                return transforms[i];
        }

        return null;
    }

    Transform ResolveSettingsParent()
    {
        if (settingsParent != null)
            return settingsParent;

        if (_button != null)
        {
            var canvas = _button.GetComponentInParent<Canvas>();
            if (canvas != null)
                return canvas.transform;
        }

        return FindCanvasTransform();
    }

    static Transform FindCanvasTransform()
    {
        var canvas = Object.FindObjectOfType<Canvas>();
        return canvas != null ? canvas.transform : null;
    }
}