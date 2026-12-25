using BossFX;
using UnityEngine;

/// <summary>
/// 디스트로이어의 에테르에서 나온 일반 적의 틀(<see cref="EtherDrone"/>, <see cref="EtherCrawler"/>, <see cref="EtherWarden"/>).
/// 체력·피격 점멸·부서짐·시간역행을 맡고, 모양과 움직임은 각 적이 만든다.
///
/// 보스와 같은 규칙을 지킨다: 공격은 반드시 예고가 보이고, 구르기로 피할 수 있다.
/// 부서져도 바로 지우지 않고 숨겨 두므로, 부서지기 전으로 되감으면 되살아난다. 지우는 것은 장(ChapterController)이 한다.
/// </summary>
public abstract class EtherEnemy : MonoBehaviour, IDamageable, IRewindableExtra
{
    protected static readonly Color Ether = new Color(0.62f, 0.3f, 1f);
    private static float _nextSharedAttack;   // 여럿이 한꺼번에 공격하지 않게 나눠 갖는다

    protected Transform Target { get; private set; }
    protected ArenaWall Arena { get; private set; }
    /// <summary>플레이어 키(월드 단위).</summary>
    protected float Unit { get; private set; }
    /// <summary>1m가 월드에서 얼마인가.</summary>
    protected float K { get; private set; }
    protected Transform Body { get; private set; }

    private float _health, _hitUntil;
    private bool _hitShown;
    private Collider _collider;

    protected abstract float MaxHealth { get; }
    protected abstract float DeathBurst { get; }
    /// <summary>Body 아래에 모양을 만들고, 루트에 붙인 피격 콜라이더를 돌려준다.</summary>
    protected abstract Collider BuildModel();
    /// <summary>살아 있는 동안 매 프레임. attack이 false면 공격을 멈추고 숨을 고른다(대사·컷신·되감기 중).</summary>
    protected abstract void Tick(bool attack);
    /// <summary>진행 중이던 공격과 예고 표시를 모두 거둔다.</summary>
    protected abstract void CancelAttack();
    protected abstract void ShowHit(bool on);

    public bool IsDead => _health <= 0f;
    public float Health01 => _health / MaxHealth;

    public static T Spawn<T>(Vector3 ground, Transform target, ArenaWall arena, float unit) where T : EtherEnemy
    {
        var go = new GameObject(typeof(T).Name);
        go.transform.position = ground;
        var e = go.AddComponent<T>();
        e.Target = target;
        e.Arena = arena;
        e.Unit = unit;
        e.K = unit / 1.8f;
        e._health = e.MaxHealth;
        Vector3 look = target.position - ground;
        look.y = 0f;
        if (look.sqrMagnitude > 1e-6f) go.transform.rotation = Quaternion.LookRotation(look);
        e.Body = new GameObject("Body").transform;
        e.Body.SetParent(go.transform, false);
        e._collider = e.BuildModel();
        go.AddComponent<TimeRewindable>();   // Awake에서 IRewindableExtra를 찾으므로 뒤에 붙인다
        e.Burst(0.8f);
        GameSfx.PlayAt(Sfx.BossTeleport, go.transform.position, volume: 0.5f, pitch: 1.5f);
        return e;
    }

    private void Update()
    {
        if (IsDead || Target == null) return;

        bool hit = Time.time < _hitUntil;
        if (hit != _hitShown) { _hitShown = hit; ShowHit(hit); }

        bool attack = !BossController.CutsceneActive && !StoryController.StoryActive && !TimeShiftController.RewindActive;
        if (!attack) CancelAttack();
        Tick(attack);
    }

    /// <summary>지금 공격을 시작해도 되는가. 되면 다른 적의 차례를 gap초 뒤로 미룬다.</summary>
    protected static bool TakeAttackTurn(float gap)
    {
        if (Time.time < _nextSharedAttack) return false;
        _nextSharedAttack = Time.time + gap;
        return true;
    }

    protected bool IsMine(Collider c) => c == _collider;

    protected bool CanSee(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        foreach (var h in Physics.RaycastAll(from, d.normalized, d.magnitude, ~0, QueryTriggerInteraction.Ignore))
            if (!h.collider.transform.IsChildOf(Target) && h.collider.GetComponentInParent<EtherEnemy>() == null &&
                h.collider.GetComponentInParent<ArenaWall>() == null) return false;
        return true;
    }

    /// <summary>수평으로 본 플레이어와의 거리.</summary>
    protected float FlatDistance(Vector3 from)
    {
        Vector3 d = Target.position - from;
        d.y = 0f;
        return d.magnitude;
    }

    protected void HitPlayer(float damage, Vector3 from)
    {
        var victim = Target.GetComponent<IDamageable>();
        Vector3 at = Target.position + Vector3.up * Unit * 0.5f;
        victim?.TakeDamage(damage, at, (from - at).normalized);
    }

    /// <summary>아레나 전용 벽을 뺀 충돌 마스크(구체가 벽에서 허공에 터지지 않게).</summary>
    protected static int ShotMask()
    {
        int wall = LayerMask.NameToLayer("ArenaWall");
        return wall >= 0 ? ~(1 << wall) : ~0;
    }

    public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal)
    {
        if (IsDead) return;
        _health = Mathf.Max(0f, _health - amount);
        _hitUntil = Time.time + 0.08f;
        if (!IsDead) return;

        Burst(DeathBurst);
        GameSfx.PlayAt(Sfx.MeteorImpact, transform.position, volume: 0.7f, pitch: 1.3f);
        SetAlive(false);
    }

    /// <summary>점수와 상관없이 스스로 흩어진다(단계가 끝났을 때).</summary>
    public void Dissolve()
    {
        if (!IsDead) TakeDamage(MaxHealth, transform.position, Vector3.up);
    }

    private void SetAlive(bool alive)
    {
        CancelAttack();
        _hitShown = false;
        ShowHit(false);
        Body.gameObject.SetActive(alive);
        _collider.enabled = alive;
    }

    protected void Burst(float size) => Effect(BossRadialMode.Burst, BodyCenter, size, 0.35f, flat: false);

    protected virtual Vector3 BodyCenter => transform.position + Vector3.up * Unit * 0.5f;

    protected void Effect(BossRadialMode mode, Vector3 at, float radiusInUnits, float time, bool flat)
        => BossImpactFX.Spawn(new BossImpactSettings
        {
            mode = mode, radius = Unit * radiusInUnits, duration = time, falloff = 2f,
            coreColor = Color.Lerp(Ether, Color.white, 0.4f), edgeColor = Ether, intensity = 4f,
            flatOnGround = flat, groundOffset = Unit * 0.05f,
        }, at);

    // ---------- 시간역행 ----------

    public float CaptureRewindExtra() => _health;

    public void ApplyRewindExtra(float value)
    {
        bool wasDead = IsDead;
        _health = value;
        if (wasDead == IsDead) return;
        SetAlive(!IsDead);
        if (!IsDead) Burst(0.8f);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => _nextSharedAttack = 0f;
}
