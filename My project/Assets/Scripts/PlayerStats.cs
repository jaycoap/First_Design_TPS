using UnityEngine;

/// <summary>
/// 플레이어 스탯: 체력 / 기력(구르기 에너지) / 타임포스.
/// - 체력: IDamageable로 피격 시 감소(사망 처리는 추후 확장 지점)
/// - 기력: 구르기에 소모, 잠시 후 자동 회복
/// - 타임포스: 과거의 나에게 지원 요청/과거 회귀용 자원.
///   기본은 획득형(자동 회복 0) — AddTimeForce로 채우고 TryUseTimeForce로 소모한다.
/// HudUI가 이 컴포넌트를 읽어 바를 표시한다.
/// </summary>
public class PlayerStats : MonoBehaviour, IDamageable
{
    [Header("체력")]
    [SerializeField] private float maxHealth = 100f;

    [Header("기력(구르기)")]
    [SerializeField] private float maxStamina = 100f;
    [Tooltip("구르기 1회 기력 소모량")]
    [SerializeField] private float rollStaminaCost = 30f;
    [Tooltip("초당 기력 회복량")]
    [SerializeField] private float staminaRegenRate = 25f;
    [Tooltip("기력 사용 후 회복이 시작되기까지의 대기 시간(초)")]
    [SerializeField] private float staminaRegenDelay = 0.8f;

    [Header("타임포스")]
    [SerializeField] private float maxTimeForce = 100f;
    [Tooltip("시작 타임포스")]
    [SerializeField] private float startTimeForce = 0f;
    [Tooltip("초당 자동 충전량(0이면 획득형 자원)")]
    [SerializeField] private float timeForceRegenRate = 0f;
    [Tooltip("구르기로 적 공격을 회피했을 때 획득량")]
    [SerializeField] private float timeForceOnDodge = 1f;
    [Tooltip("공격을 적에게 명중시켰을 때 획득량")]
    [SerializeField] private float timeForceOnHit = 1f;
    [Tooltip("약점(머리 등 배율 1 초과 부위)에 명중시켰을 때 획득량.\n" +
             "정확히 쏠수록 시간 능력을 빨리 쓸 수 있게 하는 보상.")]
    [SerializeField] private float timeForceOnWeakPointHit = 3f;

    private float _health, _stamina, _timeForce;
    private float _lastStaminaUseTime;
    private PlayerController _controller; // 구르기(회피) 상태 확인용

    public float Health => _health;
    public float MaxHealth => maxHealth + Upgrades.BonusHealth;
    public float Stamina => _stamina;
    public float MaxStamina => maxStamina + Upgrades.BonusStamina;
    public float TimeForce => _timeForce;
    public float MaxTimeForce => maxTimeForce;
    public bool IsDead => _health <= 0f;

    private static PlayerStats _current;

    /// <summary>
    /// 플레이어가 쓰러져 있는가. 적·보스·퍼즐은 이 동안 피해를 받지 않는다 —
    /// 같은 순간에 서로 쓰러져도 클리어로 넘어가지 않고, 다시 시작하게 하기 위해서다.
    /// </summary>
    public static bool Down => _current != null && _current.IsDead;

    // 시간 분신의 복제본도 잠깐 이 컴포넌트를 갖고 깨어나므로(Awake), 등록은 진짜만 도달하는 Start에서 한다
    private void Start() => _current = this;

    /// <summary>강화로 최대치가 늘어난 만큼 바로 채운다.</summary>
    public void RefillAll()
    {
        _health = MaxHealth;
        _stamina = MaxStamina;
    }

    private void Awake()
    {
        RefillAll();
        _timeForce = Mathf.Clamp(startTimeForce, 0f, maxTimeForce);
        _controller = GetComponent<PlayerController>();
    }

    private void Update()
    {
        // 기력: 마지막 사용 후 딜레이가 지나면 자동 회복
        if (_stamina < MaxStamina && Time.time - _lastStaminaUseTime >= staminaRegenDelay)
            _stamina = Mathf.Min(MaxStamina, _stamina + staminaRegenRate * Upgrades.StaminaRegenScale * Time.deltaTime);

        // 타임포스: 자동 충전형으로 쓰고 싶으면 timeForceRegenRate > 0
        if (timeForceRegenRate > 0f && _timeForce < maxTimeForce)
            _timeForce = Mathf.Min(maxTimeForce, _timeForce + timeForceRegenRate * Time.deltaTime);
    }

    // ---------- 기력 ----------

    /// <summary>구르기에 필요한 기력이 남아 있는가(소모하지 않고 확인만).</summary>
    public bool CanRoll => _stamina >= rollStaminaCost;

    /// <summary>구르기용 기력 소모. 부족하면 false(구르기 불가).</summary>
    public bool TryUseRollStamina() => TryUseStamina(rollStaminaCost);

    public bool TryUseStamina(float amount)
    {
        if (_stamina < amount) return false;
        _stamina -= amount;
        _lastStaminaUseTime = Time.time;
        return true;
    }

    /// <summary>
    /// 시간역행 적용: 기력을 기록 시점 값으로 되돌린다.
    /// 회복 대기(staminaRegenDelay)도 함께 풀어 준다 — 과거의 기력으로 돌아온 순간부터는
    /// "방금 굴렀다"는 사실 자체가 없던 일이 되므로 대기 없이 곧바로 차오른다.
    /// </summary>
    public void RewindStamina(float stamina)
    {
        _stamina = Mathf.Clamp(stamina, 0f, MaxStamina);
        _lastStaminaUseTime = 0f;
    }

    // ---------- 타임포스 ----------

    public void AddTimeForce(float amount)
        => _timeForce = Mathf.Clamp(_timeForce + amount, 0f, maxTimeForce);

    /// <summary>
    /// 협공이 꼭 필요한 퍼즐 앞에서 upTo까지 천천히 채워 준다.
    /// 타임포스를 다 헛쓰면 얻을 적이 없어 진행이 막히기 때문이다.
    /// </summary>
    public static void TrickleTimeForce(float perSecond, float upTo)
    {
        if (_current == null || _current.IsDead || _current._timeForce >= upTo) return;
        _current._timeForce = Mathf.Min(upTo, _current._timeForce + perSecond * Time.deltaTime);
    }

    /// <summary>공격이 적에게 명중했을 때 호출(PlayerShooter). 타임포스 획득.</summary>
    /// <param name="weakPoint">머리 등 약점 부위였는가(획득량이 늘어난다).</param>
    public void GainTimeForceOnHit(bool weakPoint = false)
        => AddTimeForce((weakPoint ? timeForceOnWeakPointHit : timeForceOnHit) * Upgrades.TimeForceScale);

    /// <summary>타임포스 소모(과거 지원 요청/회귀 발동 시). 부족하면 false.</summary>
    public bool TryUseTimeForce(float amount)
    {
        if (_timeForce < amount) return false;
        _timeForce -= amount;
        return true;
    }

    // ---------- 체력 ----------

    public void Heal(float amount)
        => _health = Mathf.Clamp(_health + amount, 0f, MaxHealth);

    /// <summary>시간역행 적용: 체력을 기록 시점 값으로 되돌린다(회복·감소 모두 가능).</summary>
    public void RewindHealth(float health)
        => _health = Mathf.Clamp(health, 0f, MaxHealth);

    public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal)
    {
        if (IsDead) return;

        // 조작할 수 없는 동안(격파 연출·대사·되감기)에는 남아 있던 탄이나 함정에 맞지 않는다
        if (BossController.CutsceneActive || StoryController.StoryActive || TimeShiftController.RewindActive) return;

        // 구르기 무적 구간에 피격 = 회피 성공: 데미지 무효 + 타임포스 획득(구르기 전체가 아니라 무적 구간만)
        if (_controller != null && _controller.IsInvulnerable)
        {
            AddTimeForce(timeForceOnDodge);
            if (Time.time > _dodgedAt + 0.5f) GameSfx.Play(Sfx.Dodge);
            _dodgedAt = Time.time;
            return;
        }

        _health = Mathf.Max(0f, _health - amount);
        GameSfx.Play(Sfx.PlayerHurt); // 회피(구르기)로 흘렸을 때는 위에서 이미 빠져나갔다
        if (_controller != null && _controller.Motion != null) _controller.Motion.Hurt(-hitNormal, amount / 25f);
        if (IsDead) Die();
    }

    private float _dodgedAt = -1f;

    /// <summary>사망 처리: 쓰러지는 모션을 재생하고 게임 오버 화면 타이밍을 기록한다.</summary>
    private void Die()
    {
        DeathTime = Time.unscaledTime;

        var animator = GetComponentInChildren<Animator>();
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            // 남아 있던 다른 트리거가 사망 모션 직후에 튀지 않도록 먼저 비운다
            animator.ResetTrigger("Fire");
            animator.ResetTrigger("Reload");
            animator.ResetTrigger("Roll");
            animator.SetFloat("Speed", 0f);
            animator.SetBool("IsRunning", false);
            animator.SetBool("IsAiming", false);
            animator.speed = 1f; // 구르기 가속(rollSpeedUp)이 걸린 채로 죽었을 수 있다
            animator.SetTrigger("Die");
        }

        Debug.Log("[PlayerStats] 플레이어 사망 — 쓰러지는 모션 재생, HudUI가 게임 오버 화면을 띄운다(R로 재시작).");
    }

    /// <summary>사망한 시각(Time.unscaledTime). HudUI가 게임 오버 화면을 서서히 띄우는 데 쓴다.</summary>
    public float DeathTime { get; private set; }
}
