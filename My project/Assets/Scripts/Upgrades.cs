using System;
using UnityEngine;

/// <summary>행성을 정화할 때마다 하나씩 고르는 강화.</summary>
public enum Upgrade { GhostDamage, Damage, Volley, Health, Mobility, TimeForce }

/// <summary>
/// 강화 단계와 그 효과. 수치는 전부 여기에 모아 둔다 — 적의 체력·피해(<see cref="Balance"/>)와 함께 맞춘다.
/// 고르는 화면은 <see cref="UpgradeMenu"/>, 저장은 <see cref="SaveGame"/>가 맡는다.
/// </summary>
public static class Upgrades
{
    public const int MaxLevel = 3;
    /// <summary>이만큼 쏠 때마다 추가 공격이 나간다.</summary>
    public const int VolleyInterval = 20;

    public static readonly int Count = Enum.GetValues(typeof(Upgrade)).Length;

    private static int[] _levels = new int[Count];
    private static int _shots;

    public static int Level(Upgrade u) => _levels[(int)u];

    public static int Total
    {
        get
        {
            int sum = 0;
            foreach (int l in _levels) sum += l;
            return sum;
        }
    }

    public static bool CanTake(Upgrade u) => Level(u) < MaxLevel;

    public static void Take(Upgrade u)
    {
        if (CanTake(u)) _levels[(int)u]++;
    }

    // ---------- 효과 ----------

    public static float GhostDamageScale => 1f + 0.4f * Level(Upgrade.GhostDamage);
    public static float DamageScale => 1f + 0.15f * Level(Upgrade.Damage);
    public static float BonusHealth => 25f * Level(Upgrade.Health);
    public static float BonusStamina => 20f * Level(Upgrade.Mobility);
    public static float StaminaRegenScale => 1f + 0.2f * Level(Upgrade.Mobility);
    public static float ReloadScale => 1f - 0.12f * Level(Upgrade.Mobility);
    public static float TimeForceScale => 1f + 0.3f * Level(Upgrade.TimeForce);
    public static float CooldownScale => 1f - 0.1f * Level(Upgrade.TimeForce);
    /// <summary>추가 공격의 파편 한 개가 주는 피해.</summary>
    public static float ShardDamage => Level(Upgrade.Volley) == 0 ? 0f : (8f + 10f * Level(Upgrade.Volley)) * DamageScale;

    /// <summary>추가 공격까지 채운 발 수(HUD 표시용).</summary>
    public static int ShotsCharged => _shots;

    /// <summary>한 발 쏘았다. 추가 공격이 나갈 차례면 true.</summary>
    public static bool CountShot()
    {
        if (Level(Upgrade.Volley) == 0) return false;
        if (++_shots < VolleyInterval) return false;
        _shots = 0;
        return true;
    }

    // ---------- 설명 ----------

    public static string Name(Upgrade u, bool ko)
    {
        switch (u)
        {
            case Upgrade.GhostDamage: return ko ? "타임 어소리티 강화" : "TIME AUTHORITY";
            case Upgrade.Damage: return ko ? "화력 강화" : "FIREPOWER";
            case Upgrade.Volley: return ko ? "시간 파편" : "TIME SHARDS";
            case Upgrade.Health: return ko ? "생명 유지 장치" : "LIFE SUPPORT";
            case Upgrade.Mobility: return ko ? "기동 장비" : "MOBILITY";
            default: return ko ? "에테르 순환" : "ETHER FLOW";
        }
    }

    /// <summary>이 단계의 효과를 한두 줄로. level 0이면 아직 없는 상태다.</summary>
    public static string Describe(Upgrade u, int level, bool ko)
    {
        switch (u)
        {
            case Upgrade.GhostDamage:
                return ko ? $"타임 어소리티(G) 피해 +{40 * level}%" : $"Time Authority (G) damage +{40 * level}%";
            case Upgrade.Damage:
                return ko ? $"기본 사격 피해 +{15 * level}%" : $"Weapon damage +{15 * level}%";
            case Upgrade.Volley:
                return ko ? $"{VolleyInterval}발마다 파편 3개 추가 공격\n파편 피해 {8 + 10 * level}"
                          : $"3 shards every {VolleyInterval} shots\nShard damage {8 + 10 * level}";
            case Upgrade.Health:
                return ko ? $"최대 체력 +{25 * level}" : $"Max health +{25 * level}";
            case Upgrade.Mobility:
                return ko ? $"최대 기력 +{20 * level}, 회복 +{20 * level}%\n재장전 시간 -{12 * level}%"
                          : $"Stamina +{20 * level}, regen +{20 * level}%\nReload time -{12 * level}%";
            default:
                return ko ? $"타임포스 획득 +{30 * level}%\n시간 능력 대기 시간 -{10 * level}%"
                          : $"Time Force gain +{30 * level}%\nTime power cooldown -{10 * level}%";
        }
    }

    // ---------- 저장 ----------

    public static int[] ToArray() => (int[])_levels.Clone();

    public static void Restore(int[] levels)
    {
        _levels = new int[Count];
        _shots = 0;
        if (levels == null) return;   // 강화가 생기기 전의 저장 파일
        for (int i = 0; i < Mathf.Min(Count, levels.Length); i++) _levels[i] = Mathf.Clamp(levels[i], 0, MaxLevel);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Restore(null);
}
