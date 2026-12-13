using UnityEngine;

/// <summary>
/// CPU emergency exchange: raise HP to 30 when HP&lt;=10 (GP→MP→HP priority, same transfer rules as <see cref="ExchangePopupUI"/>).
/// </summary>
public static class EnemyCpuExchangePlanner
{
    private const int TargetHp = 30;
    private const int TriggerHpMax = 10;

    public static bool CanEmergencyExchange(PlayerStatus status)
    {
        if (status == null) return false;
        if (status.currentHP > TriggerHpMax) return false;
        if (status.currentHP >= TargetHp) return false;
        return CanEventuallyRaiseHp(status);
    }

    public static (int hp, int mp, int gp) ComputeEmergencyExchange(PlayerStatus status)
    {
        if (status == null) return (0, 0, 0);
        int hp = status.currentHP;
        int mp = status.currentMP;
        int gp = status.currentGP;
        if (hp > TriggerHpMax)
            return (hp, mp, gp);

        int guard = 0;
        while (hp < TargetHp && guard++ < 500)
        {
            if (TryRaiseHpByOne(ref hp, ref mp, status.maxHP)) continue;
            if (TryConvertGpToMp(ref gp, ref mp, status.maxMP)) continue;
            break;
        }

        return (hp, mp, gp);
    }

    public static void ApplyEmergencyExchange(PlayerStatus status)
    {
        if (status == null) return;
        var (hp, mp, gp) = ComputeEmergencyExchange(status);
        status.currentHP = hp;
        status.currentMP = mp;
        status.currentGP = gp;
        Debug.Log($"[EnemyCpuExchange] Emergency exchange done HP={hp} MP={mp} GP={gp}");
    }

    private static bool CanEventuallyRaiseHp(PlayerStatus status)
    {
        if (status.currentMP > 0 && status.currentHP < status.maxHP) return true;
        if (status.currentGP > 0 && status.currentMP < status.maxMP) return true;
        if (status.currentGP > 0 && status.currentMP == 0 && status.currentHP > 0) return true;
        return false;
    }

    private static bool TryRaiseHpByOne(ref int hp, ref int mp, int maxHp)
    {
        if (hp >= TargetHp) return false;
        if (mp <= 0) return false;
        if (hp >= maxHp) return false;
        hp++;
        mp--;
        return true;
    }

    private static bool TryConvertGpToMp(ref int gp, ref int mp, int maxMp)
    {
        if (gp <= 0) return false;
        if (mp >= maxMp) return false;
        gp--;
        mp++;
        return true;
    }
}
