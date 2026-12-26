using System.Collections.Generic;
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

    /// <summary>지금 씬에 나와 있는 적. 문이 본다.</summary>
    public static readonly List<EtherEnemy> All = new List<EtherEnemy>();

    protected Transform Target { get; private set; }
    protected IArea Arena { get; private set; }
    /// <summary>플레이어 키(월드 단위).</summary>
    protected float Unit { get; private set; }
    /// <summary>1m가 월드에서 얼마인가.</summary>
    protected float K { get; private set; }
    protected Transform Body { get; private set; }

    private float _health, _maxHealth, _damageScale = 1f, _hitUntil;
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

    /// <summary>맞을 때와 부서질 때의 소리 — 몸의 재질을 따른다.</summary>
    protected virtual Sfx HitSound => Sfx.HitCrystal;
    protected virtual Sfx DeathSound => Sfx.CrawlerDeath;
    /// <summary>쓰러지는 데 걸리는 시간(초). 이만큼 몸이 남아 있다가 흩어진다. 판정은 곧바로 끝난다.</summary>
    protected virtual float DyingTime => 0f;
    /// <summary>쓰러지는 동안 매 프레임. u는 0→1.</summary>
    protected virtual void Dying(float u) { }
    /// <summary>맞아서 움찔한다. push는 몸 기준으로 밀리는 방향(x 오른쪽, z 앞), power는 0~1.</summary>
    protected virtual void Flinch(Vector3 push, float power) { }
    /// <summary>되감기로 되살아났다. 쓰러지며 흐트러진 몸을 되돌린다.</summary>
    protected virtual void Revived() { }

    public bool IsDead => _health <= 0f;
    public float Health => _health;
    /// <summary>난이도 배율까지 곱한 실제 최대 체력.</summary>
    public float FullHealth => _maxHealth;
    public float Health01 => _health / _maxHealth;

    public static T Spawn<T>(Vector3 ground, Transform target, IArea arena, float unit) where T : EtherEnemy
    {
        var go = new GameObject(typeof(T).Name);
        go.transform.position = ground;
        var e = go.AddComponent<T>();
        e.Target = target;
        e.Arena = arena;
        e.Unit = unit;
        e.K = unit / 1.8f;
        e._maxHealth = e.MaxHealth * Balance.EnemyHealth;
        e._health = e._maxHealth;
        e._damageScale = Balance.EnemyDamage;
        Vector3 look = target.position - ground;
        look.y = 0f;
        if (look.sqrMagnitude > 1e-6f) go.transform.rotation = Quaternion.LookRotation(look);
        e.Body = new GameObject("Body").transform;
        e.Body.SetParent(go.transform, false);
        e._collider = e.BuildModel();
        // 부위(BodyPart)가 총알을 받고, 본체 캡슐은 몸싸움만 맡는다
        int layer = LayerMask.NameToLayer(BossHitbox.BodyLayer);
        if (layer >= 0) go.layer = layer;
        All.Add(e);
        e._born = Time.time;
        go.AddComponent<TimeRewindable>();   // Awake에서 IRewindableExtra를 찾으므로 뒤에 붙인다
        e.Burst(0.8f);
        GameSfx.PlayAt(Sfx.EnemySpawn, go.transform.position);
        return e;
    }

    private float _fellAt = -1f;

    private void Update()
    {
        if (IsDead && _fellAt >= 0f)
        {
            float u = (Time.time - _fellAt) / DyingTime;
            if (u < 1f) { Dying(u); return; }
            _fellAt = -1f;
            Burst(DeathBurst);
            Body.gameObject.SetActive(false);
        }
        if (IsDead || Target == null) return;

        bool hit = Time.time < _hitUntil;
        if (hit != _hitShown) { _hitShown = hit; ShowHit(hit); }

        bool attack = !BossController.CutsceneActive && !StoryController.StoryActive && !TimeShiftController.RewindActive;
        if (!attack) CancelAttack();
        Tick(attack);
        // 처음 마주친 적 — 머리를 짚어 준다
        if (attack && !(this is MinionBoss) && Time.time - _born > 1.2f && FlatDistance(transform.position) < 9f * K && CanSee(BodyCenter, Target.position + Vector3.up * Unit * 0.5f)) Coach.Weak(this, WeakSpot);
    }

    private float _born;
    private Collider _weakSpot;

    /// <summary>약점 부위의 콜라이더(없으면 몸통).</summary>
    private Collider WeakSpot
    {
        get
        {
            if (_weakSpot == null)
                foreach (var p in GetComponentsInChildren<BodyPart>()) if (p.IsWeakPoint) { _weakSpot = p.GetComponent<Collider>(); break; }
            return _weakSpot != null ? _weakSpot : _collider;
        }
    }

    /// <summary>지금 공격을 시작해도 되는가. 되면 다른 적의 차례를 gap초 뒤로 미룬다.</summary>
    protected static bool TakeAttackTurn(float gap)
    {
        if (Time.time < _nextSharedAttack) return false;
        _nextSharedAttack = Time.time + gap;
        return true;
    }

    protected bool IsMine(Collider c) => c.transform.IsChildOf(transform);

    protected virtual void OnDestroy() => All.Remove(this);

    protected bool CanSee(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        foreach (var h in Physics.RaycastAll(from, d.normalized, d.magnitude, ~0, QueryTriggerInteraction.Ignore))
            if (!h.collider.transform.IsChildOf(Target) && h.collider.GetComponentInParent<EtherEnemy>() == null &&
                h.collider.GetComponentInParent<ArenaWall>() == null) return false;
        return true;
    }

    /// <summary>몸속에서 새어 나오는 빛의 색. 행성에서는 그 행성의 색, 다른 곳에서는 디스트로이어의 보라색이다.</summary>
    protected static Color Glow => PlanetLevel.Current != null ? Color.Lerp(PlanetLevel.Current.info.accent, Color.white, 0.1f) : Ether;

    // ---------- 방과 방 사이 ----------

    /// <summary>다른 방에 있는 플레이어를 쫓아 문을 지나는 중.</summary>
    public bool Crossing { get; private set; }

    /// <summary>플레이어에게 가려면 이번에 향해야 할 자리. 길이 막혔으면 제자리다.</summary>
    protected Vector3 NextStep()
    {
        Crossing = false;
        if (!(Arena is LevelRoom) || PlanetLevel.Current == null) return Target.position;
        Vector3 at = PlanetLevel.Current.NextStep(transform.position, Target.position, K, out bool crossing);
        Crossing = crossing;
        return at;
    }

    /// <summary>벽 너머가 아니라 정말로 닿는 거리인가.</summary>
    protected bool Reachable => !Crossing || CanSee(BodyCenter, Target.position + Vector3.up * Unit * 0.5f);

    /// <summary>벽 안쪽으로 당긴 자리. 열린 문은 지나갈 수 있다.</summary>
    protected Vector3 Keep(Vector3 next, float margin)
        => Arena is LevelRoom && PlanetLevel.Current != null ? PlanetLevel.Current.Walkable(transform.position, next, margin * K)
         : Arena != null ? Arena.ClampedInside(next, margin * K) : next;

    /// <summary>가까운 동료에게서 떨어지려는 방향(0~1). 여럿이 한 몸처럼 겹치지 않게 한다.</summary>
    protected Vector3 Apart(float meters)
    {
        Vector3 sum = Vector3.zero;
        foreach (var e in All)
        {
            if (e == this || e.IsDead) continue;
            Vector3 d = transform.position - e.transform.position;
            d.y = 0f;
            float m = d.magnitude / K;
            if (m < meters && m > 1e-3f) sum += d.normalized * (1f - m / meters);
        }
        return Vector3.ClampMagnitude(sum, 1f);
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
        victim?.TakeDamage(Scaled(damage), at, (from - at).normalized);
    }

    /// <summary>난이도 배율을 곱한 피해. 구체처럼 HitPlayer를 거치지 않는 공격에 쓴다.</summary>
    protected float Scaled(float damage) => damage * _damageScale;

    /// <summary>받는 피해를 바꾼다(보호막·장갑·기절). 0 이하를 돌려주면 맞지 않은 것으로 친다.</summary>
    protected virtual float FilterDamage(float amount) => amount;

    /// <summary>아레나 전용 벽을 뺀 충돌 마스크(구체가 벽에서 허공에 터지지 않게).</summary>
    protected static int ShotMask()
    {
        int wall = LayerMask.NameToLayer("ArenaWall");
        return wall >= 0 ? ~(1 << wall) : ~0;
    }

    public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal)
    {
        if (IsDead || PlayerStats.Down) return;
        amount = FilterDamage(amount);
        if (amount <= 0f) return;
        _health = Mathf.Max(0f, _health - amount);
        _hitUntil = Time.time + 0.08f;
        GameSfx.PlayAt(HitSound, hitPoint, pitch: Random.Range(0.94f, 1.06f));

        Vector3 push = transform.InverseTransformDirection(transform.position - Target.position);
        push.y = 0f;
        Flinch(push.normalized, IsDead ? 1f : Mathf.Clamp(amount / 45f, 0.15f, 1f));
        if (!IsDead) return;

        GameSfx.PlayAt(DeathSound, BodyCenter);
        if (DyingTime > 0f) _fellAt = Time.time;
        else Burst(DeathBurst);
        SetAlive(false);
    }

    /// <summary>점수와 상관없이 스스로 흩어진다(단계가 끝났을 때).</summary>
    public void Dissolve()
    {
        if (IsDead) return;
        _health = 0f;
        _fellAt = -1f;
        Burst(DeathBurst);
        SetAlive(false);
    }

    private void SetAlive(bool alive)
    {
        CancelAttack();
        _hitShown = false;
        ShowHit(false);
        if (alive) _fellAt = -1f;
        Body.gameObject.SetActive(alive || _fellAt >= 0f);
        _collider.enabled = alive;
        foreach (var p in GetComponentsInChildren<BodyPart>(true)) p.GetComponent<Collider>().enabled = alive;
        if (alive) Revived();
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
    private static void ResetStatics()
    {
        _nextSharedAttack = 0f;
        All.Clear();
    }
}
