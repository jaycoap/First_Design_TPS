using BossFX;
using UnityEngine;

/// <summary>
/// 2장의 일반 적 — 디스트로이어가 흘린 에테르에 물든 기지 정비 드론.
///
/// 플레이어 주위를 떠다니다가, 멈춰 서서 기를 모으고(예고) 느린 에테르 구체를 쏜다. 보스와 같은 규칙이다:
/// 공격은 반드시 예고가 보이고, 구르기로 피할 수 있다. 여러 기가 동시에 쏘지 않도록 발사 간격을 나눠 갖는다.
///
/// 되감기로 되살아나는 처리는 <see cref="EtherEnemy"/>가 맡는다. 크기·속도는 플레이어 키 기준(Unit)이다.
/// </summary>
public class EtherDrone : EtherEnemy
{
    private const float ShotDamage = 9f;
    private const float ChargeTime = 1f;
    private const float ShotGap = 0.8f;   // 적끼리 나눠 갖는 최소 발사 간격(초)

    protected override float MaxHealth => 120f;
    protected override float DeathBurst => 1.5f;
    protected override Vector3 BodyCenter => transform.position + (Body != null ? Body.localPosition : Vector3.zero);
    protected override float DyingTime => 0.62f;   // DroneDeath 소리에서 바닥에 부딪히는 때와 같다
    protected override Sfx HitSound => Sfx.HitMetal;
    protected override Sfx DeathSound => Sfx.DroneDeath;
    protected override void Flinch(Vector3 push, float power) => _wobble.Kick(new Vector3(push.z, Random.Range(-0.6f, 0.6f), -push.x) * 700f * power);
    protected override void Revived() { _wobble.Reset(); _vel = Vector3.zero; Body.localRotation = Quaternion.identity; _drop = 0f; }

    private Vector3 _vel;         // 떠다니는 속도(m/s) — 서서히 붙고 서서히 준다
    private Spring3 _wobble, _bank, _recoil;
    private float _drop, _floor;

    /// <summary>추진기가 꺼져 빙글빙글 돌며 떨어진다.</summary>
    protected override void Dying(float u)
    {
        if (_drop <= 0f) _floor = Physics.Raycast(transform.position, Vector3.down, out RaycastHit h, 6f * K, ShotMask(), QueryTriggerInteraction.Ignore) ? h.distance - 0.25f * K : 1.6f * K;
        _drop = Mathf.Max(1e-4f, u);
        _vel = Vector3.MoveTowards(_vel, Vector3.zero, 2f * Time.deltaTime);
        Body.localPosition = transform.InverseTransformVector(Vector3.down * Mathf.Max(0f, _floor) * u * u + _vel * K * u * DyingTime * 0.5f);
        Body.localRotation *= Quaternion.Euler(new Vector3(190f, 420f, 260f * _side) * (0.3f + u) * Time.deltaTime);
        if (Random.value < 14f * Time.deltaTime) Effect(BossRadialMode.Burst, BodyCenter, 0.22f, 0.12f, flat: false);
    }

    private Vector3 _goal;
    private float _nextGoal, _nextShot, _chargeStart = -1f, _seed;
    private int _side = 1;

    private EnemyModel _model;
    private Transform _ring;
    private Transform[] _claws;
    private Quaternion[] _clawRest;
    private LineRenderer _aim;
    private float _open;
    private BossFx.ChargeOrb _orb;

    /// <summary>외눈을 집게 네 개와 추진 고리가 감싼 모양. 눈이 약점이고, 쏘기 직전 집게가 벌어지며 드러난다.</summary>
    protected override Collider BuildModel()
    {
        transform.position += Vector3.up * Unit * 1.4f;
        _seed = Random.value * 100f;
        _side = Random.value < 0.5f ? -1 : 1;
        _goal = transform.position;
        _nextShot = Time.time + Random.Range(1.5f, 3.5f);
        _model = EnemyModel.Load("Chapter2/ether_drone", Body, K).Glow(Glow * 1.4f);
        var p = _model.Parts("Hips", "Ring", "Claw0", "Claw1", "Claw2", "Claw3");
        _ring = p[1];
        _claws = new[] { p[2], p[3], p[4], p[5] };
        _clawRest = System.Array.ConvertAll(_claws, t => t != null ? t.localRotation : Quaternion.identity);
        BodyPart.Attach(this, "Eye", p[0], null, 0.19f, BodyPart.Head, new Vector3(0f, 0f, 0.14f));
        BodyPart.Attach(this, "Hull", p[0], null, 0.29f, BodyPart.Torso, new Vector3(0f, 0f, -0.12f));
        foreach (var c in _claws) BodyPart.Attach(this, "Claw", c, null, 0.16f, BodyPart.Limb, new Vector3(0f, 0f, 0.14f));
        float r = 0.26f * 1.8f * K;

        var col = gameObject.AddComponent<SphereCollider>();
        col.radius = r;

        var tip = new GameObject("Muzzle").transform;
        tip.SetParent(Body, false);
        tip.localPosition = new Vector3(0f, 0f, 0.42f * K);
        _orb = BossFx.BuildChargeOrb(tip, K, Ether, withLight: false);
        _aim = Kit.Line(transform, "Aim", 0.05f * K, Danger.Red);
        _aim.enabled = false;
        return col;
    }

    protected override void ShowHit(bool on) => _model.Flash(on);

    protected override void Tick(bool attack)
    {
        if (_ring != null) _ring.localRotation *= Quaternion.Euler(0f, 0f, (120f + 420f * _open) * Time.deltaTime);
        _open = Mathf.MoveTowards(_open, _chargeStart >= 0f ? 1f : 0f, Time.deltaTime * 3f);
        for (int i = 0; i < 4; i++)
        {
            if (_claws[i] == null) continue;
            // 집게는 제 자리의 바깥쪽으로 벌어진다
            Vector3 o = _claws[i].localPosition;
            Vector3 axis = Vector3.Cross(Vector3.forward, new Vector3(o.x, o.y, 0f)).normalized;
            _claws[i].localRotation = Quaternion.AngleAxis(32f * _open + 3f * Mathf.Sin(Time.time * 3f + _seed + i), axis) * _clawRest[i];
        }
        // 나아가는 쪽으로 기울고, 맞으면 휘청이고, 쏘면 뒤로 밀린다
        float dt = Time.deltaTime;
        Vector3 v = transform.InverseTransformDirection(_vel);
        _bank.Step(dt, 1.6f, 0.6f, new Vector3(Mathf.Clamp(v.z * 9f, -22f, 22f), 0f, Mathf.Clamp(-v.x * 10f, -26f, 26f)));
        _wobble.Step(dt, 2.6f, 0.28f);
        _recoil.Step(dt, 3f, 0.55f);
        float still = _chargeStart >= 0f ? 0.25f : 1f;   // 겨눌 때는 숨을 죽인다
        Body.localRotation = Quaternion.Euler(_bank.x + Vector3.ClampMagnitude(_wobble.x, 40f)
            + new Vector3(Mathf.PerlinNoise(Time.time * 0.6f, _seed) - 0.5f, 0f, Mathf.PerlinNoise(_seed, Time.time * 0.6f) - 0.5f) * 14f * still);
        Body.localPosition = _recoil.x * K + new Vector3((Mathf.PerlinNoise(Time.time * 0.5f, _seed + 9f) - 0.5f) * 0.16f, Mathf.Sin(Time.time * 2f + _seed) * 0.09f, 0f) * K * still;

        Vector3 eye = Target.position + Vector3.up * Unit * 0.6f;
        Vector3 look = eye - transform.position;
        if (look.sqrMagnitude > 1e-8f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), 1f - Mathf.Exp(-6f * dt));

        bool charging = _chargeStart >= 0f;
        if (!charging) Drift();
        else _vel = Vector3.MoveTowards(_vel, Vector3.zero, 8f * dt);
        if (!attack) { _nextShot = Mathf.Max(_nextShot, Time.time + 1f); return; }

        if (charging) UpdateCharge(eye);
        else if (Time.time >= _nextShot && CanSee(transform.position, eye) && TakeAttackTurn(ShotGap))
        {
            _chargeStart = Time.time;
            GameSfx.PlayAt(Sfx.DroneCharge, transform.position);
        }
    }

    private void UpdateCharge(Vector3 eye)
    {
        float c = (Time.time - _chargeStart) / ChargeTime;
        _orb.Visible = true;
        _orb.Charge = Mathf.Clamp01(c);
        // 겨눈 줄이 굵어지다가, 쏘기 직전에 하얗게 번쩍인다
        float near = Mathf.Clamp01(c);
        _aim.enabled = true;
        _aim.SetPosition(0, _orb.transform.position);
        _aim.SetPosition(1, eye);
        _aim.startWidth = _aim.endWidth = Mathf.Lerp(0.02f, 0.07f, near) * K;
        Color line = near > 0.82f && Mathf.Sin(Time.time * 50f) > 0f ? Color.white : Danger.Hot;
        line.a = 0.35f + 0.65f * near;
        _aim.startColor = _aim.endColor = line;
        if (c < 1f) return;

        Vector3 from = _orb.transform.position;
        _orb.Burst();
        _recoil.Kick(new Vector3(0f, 0.6f, -5.5f));
        _wobble.Kick(new Vector3(-260f, 0f, 0f));
        CancelAttack();
        _nextShot = Time.time + Random.Range(2.6f, 4.2f);
        GameSfx.PlayAt(Sfx.DroneShot, from);

        BossOrb.Launch(from, eye - from, K, Ether, Scaled(ShotDamage), 0.8f * K, 7.5f * K, 4f, Target, transform, ShotMask());
    }

    protected override void CancelAttack()
    {
        _chargeStart = -1f;
        _orb.Visible = false;
        _orb.Charge = 0f;
        _aim.enabled = false;
    }

    /// <summary>플레이어 둘레의 다음 자리로 떠간다. 막히면 반대로 돈다.</summary>
    private void Drift()
    {
        if (Time.time >= _nextGoal)
        {
            _nextGoal = Time.time + Random.Range(1.8f, 3.2f);
            Vector3 from = transform.position - Target.position;
            from.y = 0f;
            if (from.sqrMagnitude < 1e-6f) from = Vector3.forward;
            Vector3 dir = Quaternion.Euler(0f, _side * Random.Range(20f, 60f), 0f) * from.normalized;
            _goal = Target.position + dir * Unit * Random.Range(4f, 6.5f);
            Vector3 next = NextStep();
            if (Crossing)
            {
                // 문을 지날 때는 문 높이 아래로 내려와 곧장 간다
                _goal = next;
                _nextGoal = Time.time + 0.4f;
            }
            else if (Arena is LevelRoom && PlanetLevel.Current.RoomAt(Target.position) is LevelRoom room) _goal = room.ClampedInside(_goal, Unit * 0.6f);
            else if (Arena != null) _goal = Arena.ClampedInside(_goal, Unit * 0.6f);
            _goal.y = Target.position.y + Unit * (Crossing ? 0.85f : Random.Range(1f, 1.7f));
        }

        Vector3 to = _goal - transform.position;
        // 가까워지면 미리 늦춘다
        _vel = Vector3.MoveTowards(_vel, Vector3.ClampMagnitude(to / K * 2.2f, 3f), 6.5f * Time.deltaTime);
        to = _vel;
        float step = _vel.magnitude * K * Time.deltaTime;
        if (step < 1e-5f) return;
        // 문을 지나는 동안에는 소품에 걸리지 않고 곧장 간다(벽은 Keep이 막는다)
        if (!Crossing && Physics.SphereCast(transform.position, Unit * 0.3f, to.normalized, out RaycastHit h, step + Unit * 0.1f,
                               ~0, QueryTriggerInteraction.Ignore) && !IsMine(h.collider))
        {
            _side = -_side;
            _nextGoal = 0f;
            _vel *= -0.3f;
            return;
        }
        transform.position = Arena is LevelRoom ? Keep(transform.position + to.normalized * step, 0.5f) : transform.position + to.normalized * step;
    }
}
