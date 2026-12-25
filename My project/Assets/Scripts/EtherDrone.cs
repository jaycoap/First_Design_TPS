using BossFX;
using UnityEngine;

/// <summary>
/// 2장의 일반 적 — 디스트로이어가 흘린 에테르에 물든 기지 정비 드론.
///
/// 플레이어 주위를 떠다니다가, 멈춰 서서 기를 모으고(예고) 느린 에테르 구체를 쏜다. 보스와 같은 규칙이다:
/// 공격은 반드시 예고가 보이고, 구르기로 피할 수 있다. 여러 기가 동시에 쏘지 않도록 발사 간격을 나눠 갖는다.
///
/// 시간역행: <see cref="TimeRewindable"/>로 함께 되감긴다. 부서져도 바로 지우지 않고 숨겨 두므로,
/// 부서지기 전으로 되감으면 되살아난다. 크기·속도는 플레이어 키 기준(unit)이다.
/// </summary>
public class EtherDrone : MonoBehaviour, IDamageable, IRewindableExtra
{
    private const float MaxHealth = 120f;
    private const float ShotDamage = 9f;
    private const float ChargeTime = 1f;
    private const float ShotGap = 0.8f;   // 드론끼리 나눠 갖는 최소 발사 간격(초)

    private static readonly Color Ether = new Color(0.62f, 0.3f, 1f);
    private static float _nextSharedShot;

    private Transform _player;
    private ArenaWall _arena;
    private float _unit, _k;
    private float _health = MaxHealth;
    private Vector3 _goal;
    private float _nextGoal, _nextShot, _chargeStart = -1f, _hitUntil, _seed;
    private int _side = 1;

    private Transform _body, _ring;
    private Collider _collider;
    private Renderer _core;
    private MaterialPropertyBlock _mpb;
    private BossFx.ChargeOrb _orb;

    public bool IsDead => _health <= 0f;

    public static EtherDrone Spawn(Vector3 position, Transform player, ArenaWall arena, float unit)
    {
        var go = new GameObject("EtherDrone");
        go.transform.position = position;
        var drone = go.AddComponent<EtherDrone>();
        drone.Init(player, arena, unit);
        go.AddComponent<TimeRewindable>();   // Awake에서 IRewindableExtra를 찾으므로 드론보다 뒤에 붙인다
        return drone;
    }

    private void Init(Transform player, ArenaWall arena, float unit)
    {
        _player = player;
        _arena = arena;
        _unit = unit;
        _k = unit / 1.8f;
        _seed = Random.value * 100f;
        _side = Random.value < 0.5f ? -1 : 1;
        _goal = transform.position;
        _nextShot = Time.time + Random.Range(1.5f, 3.5f);
        _mpb = new MaterialPropertyBlock();
        BuildModel();
        Burst(0.8f);
        GameSfx.PlayAt(Sfx.BossTeleport, transform.position, volume: 0.5f, pitch: 1.5f);
    }

    /// <summary>빛나는 심을 장갑판 네 장과 고리가 감싼 모양. 재질은 Resources/Chapter2의 것을 쓴다.</summary>
    private void BuildModel()
    {
        var hull = Resources.Load<Material>("Chapter2/DroneHull");
        var glow = Resources.Load<Material>("Chapter2/DroneCore");
        float r = _unit * 0.26f;

        _body = new GameObject("Body").transform;
        _body.SetParent(transform, false);

        _core = Part(PrimitiveType.Sphere, "Core", _body, Vector3.zero, Vector3.one * r * 1.15f, glow);
        for (int i = 0; i < 4; i++)
        {
            var arm = new GameObject("Arm" + i).transform;
            arm.SetParent(_body, false);
            arm.localRotation = Quaternion.Euler(0f, 0f, 45f + 90f * i);
            Part(PrimitiveType.Cube, "Plate", arm, new Vector3(0f, r * 0.82f, 0f), new Vector3(r * 0.85f, r * 0.24f, r * 1.3f), hull)
                .transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            Part(PrimitiveType.Cube, "Fin", arm, new Vector3(0f, r * 1.2f, -r * 0.45f), new Vector3(r * 0.14f, r * 0.75f, r * 0.6f), hull);
            Part(PrimitiveType.Cube, "Strip", arm, new Vector3(0f, r * 0.96f, r * 0.2f), new Vector3(r * 0.5f, r * 0.05f, r * 0.12f), glow);
        }
        _ring = new GameObject("Ring").transform;
        _ring.SetParent(_body, false);
        for (int i = 0; i < 10; i++)
        {
            var seg = new GameObject("Seg").transform;
            seg.SetParent(_ring, false);
            seg.localRotation = Quaternion.Euler(0f, 36f * i, 0f);
            Part(PrimitiveType.Cube, "Bar", seg, new Vector3(0f, 0f, r * 1.75f), new Vector3(r * 0.7f, r * 0.08f, r * 0.12f), i % 5 == 0 ? glow : hull);
        }

        var col = gameObject.AddComponent<SphereCollider>();
        col.radius = r * 1.8f;   // 고리까지 — 작고 움직이는 표적이라 후하게 잡는다
        _collider = col;

        var tip = new GameObject("Muzzle").transform;
        tip.SetParent(_body, false);
        tip.localPosition = new Vector3(0f, 0f, r * 1.1f);
        _orb = BossFx.BuildChargeOrb(tip, _k, Ether, withLight: false);
    }

    private static Renderer Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.GetComponent<Collider>().enabled = false;   // 판정은 루트의 구 하나로 받는다
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        var r = go.GetComponent<Renderer>();
        if (mat != null) r.sharedMaterial = mat;
        return r;
    }

    private void Update()
    {
        if (IsDead || _player == null) return;

        _ring.Rotate(0f, 120f * Time.deltaTime, 0f, Space.Self);
        _body.localPosition = new Vector3(0f, Mathf.Sin(Time.time * 2f + _seed) * _unit * 0.05f, 0f);
        bool hit = Time.time < _hitUntil;
        _mpb.SetColor("_EmissionColor", hit ? new Color(4f, 1.2f, 1f) : Color.white * (2.2f + 0.5f * Mathf.Sin(Time.time * 5f + _seed)));
        _core.SetPropertyBlock(_mpb);

        Vector3 eye = _player.position + Vector3.up * _unit * 0.6f;
        Vector3 look = eye - transform.position;
        if (look.sqrMagnitude > 1e-8f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), 6f * Time.deltaTime);

        bool charging = _chargeStart >= 0f;
        if (!charging) Drift();

        if (BossController.CutsceneActive || StoryController.StoryActive || TimeShiftController.RewindActive)
        {
            CancelCharge();
            _nextShot = Mathf.Max(_nextShot, Time.time + 1f);
            return;
        }
        if (charging) UpdateCharge(eye);
        else if (Time.time >= _nextShot && Time.time >= _nextSharedShot && CanSee(eye))
        {
            _chargeStart = Time.time;
            _nextSharedShot = Time.time + ShotGap;
            GameSfx.PlayAt(Sfx.BossCharge, transform.position, volume: 0.35f, pitch: 1.6f);
        }
    }

    private void UpdateCharge(Vector3 eye)
    {
        float c = (Time.time - _chargeStart) / ChargeTime;
        _orb.Visible = true;
        _orb.Charge = Mathf.Clamp01(c);
        if (c < 1f) return;

        Vector3 from = _orb.transform.position;
        _orb.Burst();
        CancelCharge();
        _nextShot = Time.time + Random.Range(2.6f, 4.2f);
        GameSfx.PlayAt(Sfx.BossLaser, from, volume: 0.5f, pitch: 1.6f);

        int mask = ~0;
        int wall = LayerMask.NameToLayer("ArenaWall");
        if (wall >= 0) mask &= ~(1 << wall);
        BossOrb.Launch(from, eye - from, _k, Ether, ShotDamage, 0.8f * _k, 7.5f * _k, 4f, _player, transform, mask);
    }

    private void CancelCharge()
    {
        _chargeStart = -1f;
        _orb.Visible = false;
        _orb.Charge = 0f;
    }

    /// <summary>플레이어 둘레의 다음 자리로 떠간다. 막히면 반대로 돈다.</summary>
    private void Drift()
    {
        if (Time.time >= _nextGoal)
        {
            _nextGoal = Time.time + Random.Range(1.8f, 3.2f);
            Vector3 from = transform.position - _player.position;
            from.y = 0f;
            if (from.sqrMagnitude < 1e-6f) from = Vector3.forward;
            Vector3 dir = Quaternion.Euler(0f, _side * Random.Range(20f, 60f), 0f) * from.normalized;
            _goal = _player.position + dir * _unit * Random.Range(4f, 6.5f);
            if (_arena != null) _goal = _arena.ClampedInside(_goal, _unit * 0.6f);
            _goal.y = _player.position.y + _unit * Random.Range(1f, 1.7f);
        }

        Vector3 to = _goal - transform.position;
        float step = Mathf.Min(to.magnitude, 2.6f * _k * Time.deltaTime);
        if (step < 1e-5f) return;
        if (Physics.SphereCast(transform.position, _unit * 0.3f, to.normalized, out RaycastHit h, step + _unit * 0.1f,
                               ~0, QueryTriggerInteraction.Ignore) && h.collider != _collider)
        {
            _side = -_side;
            _nextGoal = 0f;
            return;
        }
        transform.position += to.normalized * step;
    }

    private bool CanSee(Vector3 eye)
    {
        Vector3 to = eye - transform.position;
        foreach (var h in Physics.RaycastAll(transform.position, to.normalized, to.magnitude, ~0, QueryTriggerInteraction.Ignore))
            if (h.collider != _collider && !h.collider.transform.IsChildOf(_player) &&
                h.collider.GetComponentInParent<ArenaWall>() == null) return false;
        return true;
    }

    public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal)
    {
        if (IsDead) return;
        _health = Mathf.Max(0f, _health - amount);
        _hitUntil = Time.time + 0.08f;
        if (!IsDead) return;

        Burst(1.5f);
        GameSfx.PlayAt(Sfx.MeteorImpact, transform.position, volume: 0.7f, pitch: 1.3f);
        SetAlive(false);
    }

    private void SetAlive(bool alive)
    {
        CancelCharge();
        _body.gameObject.SetActive(alive);
        _collider.enabled = alive;
    }

    private void Burst(float size)
        => BossImpactFX.Spawn(new BossImpactSettings
        {
            mode = BossRadialMode.Burst, radius = _unit * size, duration = 0.35f, falloff = 2f,
            coreColor = Color.Lerp(Ether, Color.white, 0.4f), edgeColor = Ether, intensity = 4f, flatOnGround = false,
        }, transform.position);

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
    private static void ResetStatics() => _nextSharedShot = 0f;
}
