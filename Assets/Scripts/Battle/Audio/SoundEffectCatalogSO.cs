using System;
using UnityEngine;

/// <summary>
/// 新規追加 SE の参照先（<see cref="AudioClip"/> と個別音量）。<c>Resources/SoundEffectCatalog</c> でロード。
/// </summary>
[CreateAssetMenu(fileName = "SoundEffectCatalog", menuName = "DivineField/Sound Effect Catalog")]
public sealed class SoundEffectCatalogSO : ScriptableObject
{
    public const string DefaultResourcesPath = "SoundEffectCatalog";

    [Serializable]
    public struct Entry
    {
        public AudioClip clip;
        [Min(0f)] public float volumeScale;
    }

    [Header("Prayer")]
    [SerializeField] private Entry prayer;

    [Header("Yurusu (defense with no cards)")]
    [SerializeField] private Entry yurusu;

    [Header("Paradise disease")]
    [SerializeField] private Entry paradiseEcstasy;
    [SerializeField] private Entry paradiseHeavenState;

    [Header("Battle damage (companion to damage popup)")]
    [SerializeField] private Entry battleDamageZero;
    [SerializeField] private Entry battleDamageLow;
    [SerializeField] private Entry battleDamageMid;
    [SerializeField] private Entry battleDamageHigh;

    [Header("Battle notification banner")]
    [SerializeField] private Entry battleNotification;

    [Header("Summon ultimate")]
    [SerializeField] private Entry ultimateChant;
    [SerializeField] private Entry ultimateSkillTitle;

    [Header("Title")]
    [SerializeField] private Entry titleEnter;

    [Header("Main menu")]
    [SerializeField] private Entry howToPlayUiConfirm;
    [SerializeField] private Entry mainSettingsButton;

    [Header("Buy / economy presentation")]
    [SerializeField] private Entry buyStart;
    [SerializeField] private Entry buyPopupReveal;
    [SerializeField] private Entry buyOkaiageOpen;
    [SerializeField] private Entry buyRouletteLoop;
    [SerializeField] private Entry buyRouletteStop;
    [SerializeField] private Entry buyAmountDisplay;
    [SerializeField] private Entry buyRegister;
    [SerializeField] private Entry buyReflect;
    [SerializeField] private Entry sellConvenienceStore;

    private static SoundEffectCatalogSO _cached;

    public static SoundEffectCatalogSO Get()
    {
        if (_cached != null) return _cached;
        _cached = Resources.Load<SoundEffectCatalogSO>(DefaultResourcesPath);
        if (_cached == null)
            Debug.LogWarning($"[SoundEffectCatalogSO] Resources/{DefaultResourcesPath} が見つかりません。");
        return _cached;
    }

    public void PlayPrayer() => PlayEntry(prayer, nameof(prayer));
    public void PlayUltimateChant() => PlayEntry(ultimateChant, nameof(ultimateChant));
    public void PlayUltimateSkillTitle() => PlayEntry(ultimateSkillTitle, nameof(ultimateSkillTitle));
    public void PlayYurusu() => PlayEntry(yurusu, nameof(yurusu));
    public void PlayParadiseEcstasy() => PlayEntry(paradiseEcstasy, nameof(paradiseEcstasy));
    public void PlayParadiseHeavenState() => PlayEntry(paradiseHeavenState, nameof(paradiseHeavenState));

    /// <summary>
    /// 命中後の同伴 SE。0 は「ピコッ」、1 以上は段階別。
    /// <see cref="DamagePopupSfx.LowDamageMax"/> 以下 / 6〜(<see cref="DamagePopupSfx.HighDamageMin"/>-1) / 以上で段階切替。
    /// </summary>
    public void PlayBattleDamage(int finalDamage)
    {
        if (finalDamage <= 0)
        {
            PlayEntry(battleDamageZero, nameof(battleDamageZero));
            return;
        }

        if (finalDamage <= DamagePopupSfx.LowDamageMax)
            PlayEntry(battleDamageLow, nameof(battleDamageLow));
        else if (finalDamage >= DamagePopupSfx.HighDamageMin)
            PlayEntry(battleDamageHigh, nameof(battleDamageHigh));
        else
            PlayEntry(battleDamageMid, nameof(battleDamageMid));
    }

    public void PlayTitleEnter() => PlayEntry(titleEnter, nameof(titleEnter));
    public void PlayHowToPlayUiConfirm() => PlayEntry(howToPlayUiConfirm, nameof(howToPlayUiConfirm));

    /// <summary>決定ボタンを押す3.mp3（howToPlayUiConfirm と同一クリップ）</summary>
    public void PlayDecisionButton3() => PlayEntry(howToPlayUiConfirm, nameof(howToPlayUiConfirm));
    public void PlayMainSettingsButton() => PlayEntry(mainSettingsButton, nameof(mainSettingsButton));

    public void PlayBuyStart() => PlayEntry(buyStart, nameof(buyStart));
    public void PlayBuyPopupReveal() => PlayEntry(buyPopupReveal, nameof(buyPopupReveal));
    public void PlayBuyOkaiageOpen() => PlayEntry(buyOkaiageOpen, nameof(buyOkaiageOpen));
    public void PlayBuyRouletteStop() => PlayEntry(buyRouletteStop, nameof(buyRouletteStop));
    public void PlayBuyAmountDisplay() => PlayEntry(buyAmountDisplay, nameof(buyAmountDisplay));
    public void PlayBuyRegister() => PlayEntry(buyRegister, nameof(buyRegister));

    public void PlaySellConvenienceStore()
    {
        if (sellConvenienceStore.clip != null)
        {
            PlayEntry(sellConvenienceStore, nameof(sellConvenienceStore));
            return;
        }

        SoundEffectPlayer.I?.Play("Assets/SE/コンビニ.mp3");
    }

    public void PlayBuyReflect()
    {
        if (buyReflect.clip != null)
        {
            PlayEntry(buyReflect, nameof(buyReflect));
            return;
        }

        SoundEffectPlayer.I?.Play("Assets/SE/買うを跳ね返す.mp3");
    }

    public void StartBuyRouletteLoop()
    {
        if (buyRouletteLoop.clip == null)
        {
            Debug.LogWarning($"[SoundEffectCatalogSO] {nameof(buyRouletteLoop)}.clip が未設定です。");
            return;
        }

        SoundEffectPlayer.I?.StartLoopingClip(buyRouletteLoop.clip);
    }

    public void PlayBattleNotification(AudioClip overrideClip = null, float overrideVolumeScale = 0f)
    {
        if (overrideClip != null)
        {
            float scale = overrideVolumeScale > 0f ? overrideVolumeScale : 1f;
            SoundEffectPlayer.I?.Play(overrideClip, scale);
            return;
        }

        PlayEntry(battleNotification, nameof(battleNotification));
    }

    private static void PlayEntry(Entry entry, string fieldName)
    {
        if (entry.clip == null)
        {
            Debug.LogWarning($"[SoundEffectCatalogSO] {fieldName}.clip が未設定です。");
            return;
        }

        float scale = entry.volumeScale > 0f ? entry.volumeScale : 1f;
        SoundEffectPlayer.I?.Play(entry.clip, scale);
    }
}
