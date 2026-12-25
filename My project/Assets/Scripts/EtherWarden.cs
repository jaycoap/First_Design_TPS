using BossFX;
using UnityEngine;

/// <summary>
/// 둥지의 수호자 — 최종전 앞을 막는 중간 보스급 적. 떠다니며 두 가지 공격을 번갈아 쓴다.
///  내려찍기 : 두 팔을 들어 올리는 동안 바닥에 큰 고리가 차오르고, 다 차면 고리 안을 덮친다 → 밖으로 벗어난다
///  부채 사격 : 가슴의 심이 빛난 뒤 구체 다섯 발을 부채꼴로 쏜다 → 사이로 빠지거나 구른다
/// </summary>
public class EtherWarden : EtherEnemy
{
    private const float Speed = 1.7f, Near = 3.2f, SlamRadius = 4.2f;   // m
    private const float SlamWindup = 1.25f, FanWindup = 0.95f, Rest = 1.5f;
    private const float SlamDamage = 24f, OrbDamage = 10f;

    private enum State { Drift, Slam, Fan, Rest }

    protected override float MaxHealth => 1100f;
    protected override float DeathBurst => 3f;
    protected override Vector3 BodyCenter => transform.position + Vector3.up * 1.6f * K;

    private EnemyModel _model;
    private Transform _armL, _armR, _halo;
    private Quaternion _haloRest;
    private GroundRing _ring;
    private BossFx.ChargeOrb _orb;
    private State _state;
    private float _stateStart, _nextAttack, _arms;
    private int _count;

    protected override Collider BuildModel()
    {
        _model = EnemyModel.Load("Chapter3/ether_warden", Body, K);
        var parts = _model.Parts("Arm_L", "Arm_R", "Halo");
        _armL = parts[0];
        _armR = parts[1];
        _halo = parts[2];
        if (_halo != null) _haloRest = _halo.localRotation;
        _ring = new GroundRing(transform, Unit, new Color(1f, 0.45f, 0.2f));

        var core = new GameObject("Muzzle").transform;
        core.SetParent(Body, false);
        core.localPosition = new Vector3(0f, 1.75f, 0.75f) * K;
        _orb = BossFx.BuildChargeOrb(core, K, Ether, withLight: false);
        _nextAttack = Time.time + 2f;

        var cap = gameObject.AddComponent<CapsuleCollider>();
        cap.center = Vector3.up * 1.6f * K;
        cap.radius = 0.6f * K;
        cap.height = 2.6f * K;
        return cap;
    }

    protected override void ShowHit(bool on) => _model.Flash(on);

    protected override void CancelAttack()
    {
        _ring.Hide();
        _orb.Visible = false;
        if (_state == State.Drift) return;
        Enter(State.Drift);
        _nextAttack = Time.time + 1.2f;
    }

    private void Enter(State s)
    {
        _state = s;
        _stateStart = Time.time;
    }

    protected override void Tick(bool attack)
    {
        float t = Time.time - _stateStart;
        float arms = 0f;
        Vector3 to = Target.position - transform.position;
        to.y = 0f;
        float dist = to.magnitude;
        if (_state != State.Rest && dist > 1e-4f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 4f * Time.deltaTime);

        switch (_state)
        {
            case State.Drift:
                if (dist > Near * K) transform.position += to.normalized * Mathf.Min(Speed * K * Time.deltaTime, dist);
                if (!attack || Time.time < _nextAttack) break;
                // 가까우면 내려찍고, 멀면 쏜다. 다만 같은 것만 되풀이하지 않게 세 번째마다 바꾼다
                bool slam = dist < SlamRadius * 1.1f * K;
                if (++_count % 3 == 0) slam = !slam;
                Enter(slam ? State.Slam : State.Fan);
                GameSfx.PlayAt(slam ? Sfx.BossRoar : Sfx.BossCharge, BodyCenter, volume: 0.45f, pitch: 1.35f);
                break;

            case State.Slam:
                arms = Mathf.Clamp01(t / (SlamWindup * 0.7f));
                _ring.Show(transform.position, SlamRadius * K, Mathf.Clamp01(t / SlamWindup));
                if (t < SlamWindup) break;
                _ring.Hide();
                Effect(BossRadialMode.Burst, transform.position, SlamRadius / 1.8f, 0.45f, flat: true);
                GameSfx.PlayAt(Sfx.MeteorImpact, transform.position, volume: 0.9f, pitch: 0.8f);
                if (dist < SlamRadius * K) HitPlayer(SlamDamage, BodyCenter);
                Finish();
                break;

            case State.Fan:
                arms = 0.35f * Mathf.Clamp01(t / FanWindup);
                _orb.Visible = true;
                _orb.Charge = Mathf.Clamp01(t / FanWindup);
                if (t < FanWindup) break;
                Vector3 from = _orb.transform.position;
                Vector3 aim = Target.position + Vector3.up * Unit * 0.5f - from;
                _orb.Burst();
                _orb.Visible = false;
                for (int i = -2; i <= 2; i++)
                    BossOrb.Launch(from, Quaternion.Euler(0f, 16f * i, 0f) * aim, K, Ether, OrbDamage,
                                   0.8f * K, 8f * K, 4f, Target, transform, ShotMask());
                GameSfx.PlayAt(Sfx.BossLaser, from, volume: 0.6f, pitch: 1.2f);
                Finish();
                break;

            case State.Rest:
                if (t >= Rest) Enter(State.Drift);
                break;
        }
        Pose(arms);
    }

    private void Finish()
    {
        Enter(State.Rest);
        _nextAttack = Time.time + Rest + 0.8f;
    }

    private void Pose(float arms)
    {
        // 들어 올릴 때는 부드럽게, 내려찍을 때는 단숨에
        _arms = arms > _arms ? Mathf.Lerp(_arms, arms, 8f * Time.deltaTime) : Mathf.MoveTowards(_arms, arms, 9f * Time.deltaTime);
        Body.localPosition = Vector3.up * Mathf.Sin(Time.time * 1.6f) * 0.08f * K;
        var raise = Quaternion.Euler(-150f * _arms + 5f * Mathf.Sin(Time.time * 1.6f), 0f, 0f);
        if (_armL != null) _armL.localRotation = raise;
        if (_armR != null) _armR.localRotation = raise;
        if (_halo != null) _halo.localRotation = _haloRest * Quaternion.Euler(0f, 0f, Time.time * 25f);
    }
}
