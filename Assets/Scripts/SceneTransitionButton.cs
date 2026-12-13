using UnityEngine;
using UnityEngine.UI;

public class SceneTransitionButton : MonoBehaviour
{
    private enum ClickSoundSource
    {
        None = 0,
        AssetAddress = 1,
        TitleEnterCatalog = 2,
    }

    public string targetSceneName;
    [SerializeField] private ClickSoundSource clickSoundSource = ClickSoundSource.AssetAddress;
    [SerializeField] private string clickSeAddress;
    private Button button;

    void Awake()
    {
        Debug.Log("Awake called on SceneTransitionButton!");

        button = GetComponent<Button>();
        if (button != null)
            button.onClick.AddListener(OnClickTransition);
    }

    void OnClickTransition()
    {
        if (button == null) return;
        PlayClickSound();
        if (SceneFadeNavigation.TryFadeToScene(targetSceneName))
            button.interactable = false;
    }

    private void PlayClickSound()
    {
        switch (clickSoundSource)
        {
            case ClickSoundSource.TitleEnterCatalog:
                SoundEffectCatalogSO.Get()?.PlayTitleEnter();
                break;
            case ClickSoundSource.AssetAddress:
                if (!string.IsNullOrEmpty(clickSeAddress))
                    SoundEffectPlayer.I?.Play(clickSeAddress);
                break;
        }
    }
}