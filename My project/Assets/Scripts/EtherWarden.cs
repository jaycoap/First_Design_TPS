using BossFX;
using UnityEngine;

/// <summary>
/// 둥지의 수호자 — 최종전 앞을 막는 중간 보스급 적. 떠다니며 두 가지 공격을 번갈아 쓴다.
/// 둥지의 결정 갑옷을 두른 거인이다. 투구의 눈 틈(머리)이 약점이고, 팔다리의 결정은 단단하다.
///  내려찍기 : 두 팔을 들어 올리는 동안 바닥에 큰 고리가 차오르고, 다 차면 고리 안을 덮친다 → 밖으로 벗어난다
///  부채 사격 : 가슴의 심이 빛난 뒤 구체 다섯 발을 부채꼴로 쏜다 → 사이로 빠지거나 구른다
/// </summary>
public class EtherWarden : EtherEnemy
{
    private const float Speed = 1.7f, Near = 3.2f, SlamRadius = 4.2f;   // m
    private const float SlamWindup = 1.25f, FanWindup = 0.95f, Rest = 1.5f;
    private const float SlamDamage = 24f, OrbDamage = 10f;

    private enum State { Drift, Slam, Fan, Rest }

    private static readonly Pose
        SlamUp = new Pose().Hips(-8f).Back(-20f).Head(14f).Arms(-168f, 14f, 30f, 12f).LegL(-14f, 24f, 8f).LegR(10f, 22f, 8f),
        SlamDown = new Pose().Hips(30f).Back(48f).Head(-36f).Arms(-58f, 4f, 8f, 12f).LegL(-64f, 68f, 12f).LegR(-20f, 56f, 12f),
        Gather = new Pose().Back(-14f).Head(-6f).Arms(-52f, 30f, 96f, 34f).Walking(),
        Release = new Pose().Hips(6f).Back(16f).Head(-18f).Arms(-78f, 52f, 6f).Walking();

    private static readonly BodyPart.Build Build = new BodyPart.Build
    {
        belly = 0.32f, chest = 0.40f, arm = 0.19f, foreArm = 0.19f, leg = 0.22f, head = 0.25f, headAt = new Vector3(0f, 0.26f, 0f),
    };

    protected override float MaxHealth => 1100f;
    protected override float DeathBurst => 3f;
    protected override float DyingTime => 1.25f;
    protected override Sfx DeathSound => Sfx.WardenDeath;
    protected override void Flinch(Vector3 push, float power) => _rig.Kick(push, power);
    protected override void Revived() { _rig.Settle(); _rig.Relax(0.01f); _rig.floating = true; _fell = false; Body.localPosition = Vector3.zero; }

    /// <summary>떠 있던 힘을 잃고 떨어져 무릎을 꿇은 뒤, 결정이 갈라지며 흩어진다.</summary>
    protected override void Dying(float u)
    {
        if (!_fell) { _fell = true; _fallFrom = Body.localPosition.y; _rig.floating = false; _rig.Act(Broken, 0.5f); }
        Body.localPosition = Vector3.up * _fallFrom * (1f - Mathf.Clamp01(u / 0.3f) * Mathf.Clamp01(u / 0.3f));
        _rig.tremble = Mathf.Clamp01((u - 0.45f) * 2.5f);
        _rig.Update(Time.deltaTime, Vector3.zero);
    }

    private bool _fell;
    private float _fallFrom;
    private static readonly Pose Broken = new Pose().Hips(16f).Back(34f, 8f).Head(30f).ArmL(-44f, 10f, 30f).ArmR(-14f, 24f, 20f).LegL(-92f, 94f, 10f).LegR(-6f, 90f, 8f);
    protected override Vector3 BodyCenter => transform.position + Vector3.up * 1.6f * K;

    private EnemyModel _model;
    private HumanRig _rig;
    private Transform _halo;
    private Vector3 _last, _drift;
    private LineRenderer[] _aims;
    private Quaternion _haloRest;
    private GroundRing _ring;
    private BossFx.ChargeOrb _orb;
    private State _state;
    private float _stateStart, _nextAttack, _height = 0.28f;
    private int _count;

    protected override Collider BuildModel()
    {
        _model = EnemyModel.Load("Chapter3/ether_warden", Body, K).Glow(Glow * 1.3f);
        _rig = new HumanRig(Body.GetChild(0))
        {
            floating = true, give = 0.3f,
            stance = new Pose().Back(6f).Head(-6f).ArmL(-4f, 24f, 30f).ArmR(-4f, 24f, 30f).LegL(2f, 14f, 3f).LegR(12f, 24f, 3f),
        };
        var parts = _model.Parts("Hand_L", "Hand_R", "Halo");
        _halo = parts[2];
        if (_halo != null) _haloRest = _halo.localRotation;
        BodyPart.Human(this, _rig, parts[0], parts[1], Build);
        _ring = new GroundRing(transform, Unit, Glow);
        _aims = new LineRenderer[5];
        for (int i = 0; i < 5; i++)
        {
            _aims[i] = Kit.Line(transform, "Aim" + i, 0.09f * K, Danger.Hot);
            _aims[i].enabled = false;
        }
        _last = transform.position;

        var core = new GameObject("Muzzle").transform;
        core.SetParent(Body, false);
        core.localPosition = new Vector3(0f, 2.05f, 0.85f) * K;
        _orb = BossFx.BuildChargeOrb(core, K, Ether, withLight: false);
        _nextAttack = Time.time + 2f;

        var cap = gameObject.AddComponent<CapsuleCollider>();
        cap.center = Vector3.up * 1.6f * K;
        cap.radius = 0.6f * K;
        cap.height = 3f * K;
        return cap;
    }

    protected override void ShowHit(bool on) => _model.Flash(on);

    protected override void CancelAttack()
    {
        _ring.Hide();
        HideAims();
        _orb.Visible = false;
        if (_state == State.Drift) return;
        Enter(State.Drift);
        _nextAttack = Time.time + 1.2f;
    }

    private void Enter(State s)
    {
        _state = s;
        _stateStart = Time.time;
        switch (s)
        {
            case State.Drift: _rig.Relax(0.5f); break;
            case State.Slam: _rig.Act(SlamUp, SlamWindup * 0.6f); break;
            case State.Fan: _rig.Act(Gather, FanWindup * 0.6f); break;
        }
    }

    private void HideAims()
    {
        foreach (var a in _aims) if (a != null) a.enabled = false;
    }

    protected override void Tick(bool attack)
    {
        float t = Time.time - _stateStart;
        Vector3 to = Target.position - transform.position;
        to.y = 0f;
        float dist = to.magnitude;
        if (_state != State.Rest && dist > 1e-4f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 1f - Mathf.Exp(-4f * Time.deltaTime));
        if (_state != State.Drift) _drift = Vector3.zero;

        switch (_state)
        {
            case State.Drift:
                Vector3 go = NextStep() - transform.position;
                go.y = 0f;
                _drift = Vector3.MoveTowards(_drift, dist > Near * K || Crossing ? go.normalized * Speed : Vector3.zero, 2.6f * Time.deltaTime);
                transform.position = Keep(transform.position + Vector3.ClampMagnitude(_drift * K * Time.deltaTime, go.magnitude), 0.7f);
                if (!attack || !Reachable || Time.time < _nextAttack) break;
                // 가까우면 내려찍고, 멀면 쏜다. 다만 같은 것만 되풀이하지 않게 세 번째마다 바꾼다
                bool slam = dist < SlamRadius * 1.1f * K;
                if (++_count % 3 == 0) slam = !slam;
                Enter(slam ? State.Slam : State.Fan);
                GameSfx.PlayAt(Sfx.WardenRaise, BodyCenter, pitch: slam ? 0.85f : 1.2f);
                break;

            case State.Slam:
                if (_rig.Acting != SlamDown && t > SlamWindup - 0.14f) _rig.Act(SlamDown, 0.14f, true);
                _rig.tremble = 0.4f * Mathf.Clamp01(t / SlamWindup);
                _ring.Show(transform.position, SlamRadius * K, Mathf.Clamp01(t / SlamWindup));
                if (t < SlamWindup) break;
                _ring.Hide();
                Effect(BossRadialMode.Burst, transform.position, SlamRadius / 1.8f, 0.45f, flat: true);
                GameSfx.PlayAt(Sfx.WardenSlam, transform.position);
                if (dist < SlamRadius * K) HitPlayer(SlamDamage, BodyCenter);
                Finish();
                break;

            case State.Fan:
                for (int i = 0; i < 5; i++)
                {
                    // 다섯 발이 지나갈 길을 바닥에 미리 긋는다
                    Vector3 lane = Quaternion.Euler(0f, 16f * (i - 2), 0f) * (dist > 1e-4f ? to / dist : transform.forward);
                    Vector3 foot = transform.position + Vector3.up * 0.09f * K;
                    _aims[i].enabled = true;
                    _aims[i].SetPosition(0, foot + lane * 0.8f * K);
                    _aims[i].SetPosition(1, foot + lane * Mathf.Lerp(1f, 11f, t / (FanWindup * 0.6f)) * K);
                    _aims[i].startColor = Danger.Edge;
                    _aims[i].endColor = new Color(Danger.Hot.r, Danger.Hot.g, Danger.Hot.b, 0.25f);
                }
                _orb.Visible = true;
                _orb.Charge = Mathf.Clamp01(t / FanWindup);
                if (t < FanWindup) break;
                HideAims();
                _rig.Act(Release, 0.12f, true);
                Vector3 from = _orb.transform.position;
                Vector3 aim = Target.position + Vector3.up * Unit * 0.5f - from;
                _orb.Burst();
                _orb.Visible = false;
                for (int i = -2; i <= 2; i++)
                    BossOrb.Launch(from, Quaternion.Euler(0f, 16f * i, 0f) * aim, K, Ether, Scaled(OrbDamage),
                                   0.8f * K, 8f * K, 4f, Target, transform, ShotMask());
                GameSfx.PlayAt(Sfx.WardenShot, from);
                Finish();
                break;

            case State.Rest:
                if (t >= Rest) Enter(State.Drift);
                break;
        }
        Animate();
    }

    private void Finish()
    {
        Enter(State.Rest);
        _nextAttack = Time.time + Rest + 0.8f;
    }

    private void Animate()
    {
        float dt = Time.deltaTime;
        if (_state != State.Slam) _rig.tremble = 0f;
        Vector3 v = dt > 1e-5f ? transform.InverseTransformDirection(transform.position - _last) / (dt * K) : Vector3.zero;
        _last = transform.position;
        if (_state != State.Rest) _rig.gaze = Target.position + Vector3.up * Unit * 0.6f;
        _rig.Update(dt, Vector3.ClampMagnitude(new Vector3(v.x, 0f, v.z), 4f));
        // 떠 있다가, 팔을 쳐들며 솟구치고, 내려찍는 순간 바닥을 디딘다
        float up = _rig.Acting == SlamDown ? 0f : _rig.Acting == SlamUp ? 0.62f : 0.28f + 0.09f * Mathf.Sin(Time.time * 1.6f);
        _height = Mathf.MoveTowards(_height, up, (up < 0.1f ? 7f : 0.9f) * dt);
        Body.localPosition = Vector3.up * _height * K;
        if (_halo != null) _halo.localRotation = _haloRest * Quaternion.Euler(0f, 0f, Time.time * 25f);
    }
}
