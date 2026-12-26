using UnityEngine;

/// <summary>
/// 난이도 곡선. 행성을 하나 정화할 때마다 플레이어가 강해지므로(<see cref="Upgrades"/>), 적도 그만큼 단단하고 아프게 만든다.
/// 기준은 '지금 씬에 올 때까지 받았어야 할 강화 수'(<see cref="SaveGame.ExpectedUpgrades"/>)다 —
/// 실제로 무엇을 골랐는지와 무관하게 정해지므로, 화력에 몰면 빨리 잡고 생존에 몰면 오래 버티는 차이가 그대로 남는다.
///
/// 보스(BossController)의 체력은 씬마다 따로 적혀 있으므로 여기서 곱하지 않는다.
/// </summary>
public static class Balance
{
    /// <summary>일반 적과 하수인의 체력 배율.</summary>
    public static float EnemyHealth => 1f + 0.12f * SaveGame.ExpectedUpgrades();
    /// <summary>일반 적과 하수인이 주는 피해 배율.</summary>
    public static float EnemyDamage => 1f + 0.07f * SaveGame.ExpectedUpgrades();
}
