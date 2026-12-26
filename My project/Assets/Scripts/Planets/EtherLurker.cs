using BossFX;
using UnityEngine;

/// <summary>
/// 에테르에 잠식된 작업자. 환기구에서 기어 나와 비틀거리며 달려들고, 두 팔을 치켜든 뒤(예고) 앞을 부채꼴로 베어 넘긴다.
/// 행성마다 그곳에서 일하던 사람의 차림이다 — 정비사, 재배사, 용접공, 광부, 관측사.
/// 다리를 쏘면 피해는 적어도 휘청여 한동안 느려진다. 여럿이 몰려올 때는 다리로 떼어 놓고 머리를 노린다.
/// </summary>
public class EtherLurker : EtherEnemy
{
    private const float Speed = 3.9f, Strike = 2f, Reach = 1.9f, Lunge = 1.5f, Arc = 62f;   // m, 도
    private const float Rise = 0.8f, Windup = 0.62f, Swing = 0.22f, Rest = 1f, Damage = 13f;

    private enum State { Rise, Chase, Windup, Swing, Rest }

    protected override float MaxHealth => 135f;
    protected override float DeathBurst => 1.3f;

    protected override float DyingTime => 0.95f;
    protected override Sfx HitSound => Sfx.HitFlesh;
    protected override Sfx DeathSound => Sfx.LurkerDeath;
    protected override void Flinch(Vector3 push, float power) => _rig.Kick(push, power);
    protected override void Revived() { _rig.Settle(); _rig.Relax(0.01f); Body.localRotation = Quaternion.identity; Body.localPosition = Vector3.zero; _falling = false; }

    /// <summary>무릎이 먼저 꺾이고, 그대로 앞으로 고꾸라진다.</summary>
    protected override void Dying(float u)
    {
        if (!_falling) { _falling = true; _rig.Act(Buckle, 0.3f); }
        if (u > 0.36f && _rig.Acting == Buckle) _rig.Act(Prone, 0.34f);
        float tip = Mathf.Clamp01((u - 0.34f) / 0.4f);
        tip *= tip;
        Body.localRotation = Quaternion.Euler(62f * tip, 0f, 14f * _side * tip);
        Body.localPosition = Vector3.up * 0.12f * tip * K;
        _rig.tremble = 0.5f * (1f - u);
        _rig.Update(Time.deltaTime, Vector3.zero);
    }

    private bool _falling;
    private static readonly Pose
        Buckle = new Pose().Hips(10f).Back(22f, 14f).Head(30f, 10f).ArmL(-20f, 26f, 40f).ArmR(-46f, 18f, 70f).LegL(-70f, 118f, 10f).LegR(-52f, 112f, 14f),
        Prone = new Pose().Hips(12f).Back(8f, 10f).Head(-10f, 34f).ArmL(-120f, 40f, 40f).ArmR(-30f, 50f, 50f).LegL(-14f, 26f, 12f).LegR(6f, 14f, 10f);

    private EnemyModel _model;
    private HumanRig _rig;
    private GroundRing _ring;
    private State _state;
    private float _start, _slowUntil, _seed, _side;
    private bool _struck, _left;
    private Vector3 _last, _pace;   // _pace: 지금 걸음(m/s) — 곧바로 최고 속도가 되지 않는다

    private static readonly Pose
        Crawl = new Pose().Hips(48f).Back(34f).Head(-58f).ArmL(-104f, 26f, 42f).ArmR(-136f, 30f, 18f).LegL(-86f, 104f, 16f).LegR(-30f, 96f, 14f),
        Raise = new Pose().Hips(-6f, -16f).Back(-20f, -26f).Head(4f, 30f).ArmR(-164f, 24f, 46f).ArmL(-128f, 34f, 62f).Walking(),
        Slash = new Pose().Hips(24f, 22f).Back(38f, 34f).Head(-40f, -34f).ArmR(-46f, -16f, 8f, 22f).ArmL(-22f, 28f, 22f).LegR(-54f, 46f, 6f).LegL(34f, 22f, 6f),
        RaiseLeft = Raise.Mirror(), SlashLeft = Slash.Mirror(),
        Spent = new Pose().Hips(16f).Back(38f, 8f).Head(26f).ArmL(-34f, 6f, 10f).ArmR(-28f, 10f, 14f).LegL(-22f, 36f, 8f).LegR(-6f, 30f, 8f);

    private static readonly BodyPart.Build Build = new BodyPart.Build
    {
        belly = 0.17f, chest = 0.21f, arm = 0.10f, foreArm = 0.10f, leg = 0.115f, head = 0.155f, headAt = new Vector3(0f, 0.14f, 0.05f),
    };

    protected override Collider BuildModel()
    {
        _seed = Random.value * 10f;
        _side = Random.value < 0.5f ? -1f : 1f;
        _left = Random.value < 0.5f;
        string key = PlanetLevel.Current != null ? PlanetLevel.Current.info.key : "echo";
        _model = EnemyModel.Load("Planets/ether_lurker_" + key, Body, K);
        _rig = new HumanRig(Body.GetChild(0))
        {
            runSpeed = 3.6f, lean = 1.6f, heavy = 1.4f,
            // 저마다 조금씩 다르게 뒤틀려 있다
            stance = new Pose().Hips(6f).Back(20f, Random.Range(-14f, 14f), Random.Range(-9f, 9f)).Head(-14f, Random.Range(-16f, 16f), Random.Range(-18f, 18f))
                .ArmL(-Random.Range(18f, 58f), 12f, Random.Range(18f, 60f)).ArmR(-Random.Range(18f, 58f), 12f, Random.Range(18f, 60f)).LegL(-12f, 22f, 6f).LegR(-6f, 20f, 7f),
        };
        _rig.onStep = () => GameSfx.PlayAt(Footsteps.Ground, transform.position, volume: 0.7f, pitch: Random.Range(0.8f, 0.92f));
        _rig.Act(Crawl, 0.01f, true);
        _ring = new GroundRing(transform, Unit, Glow);
        _start = Time.time;
        _last = transform.position;

        var hands = _model.Parts("Hand_L", "Hand_R");
        BodyPart.Human(this, _rig, hands[0], hands[1], Build, () => _slowUntil = Time.time + 1.6f);

        var cap = gameObject.AddComponent<CapsuleCollider>();
        cap.center = Vector3.up * 0.95f * K;
        cap.radius = 0.32f * K;
        cap.height = 1.9f * K;
        return cap;
    }

    protected override Vector3 BodyCenter => transform.position + Vector3.up * 1.1f * K;

    protected override void ShowHit(bool on) => _model.Flash(on);

    protected override void CancelAttack()
    {
        _ring.Hide();
        if (_state == State.Windup || _state == State.Swing) Enter(State.Chase);
    }

    private void Enter(State s)
    {
        _state = s;
        _start = Time.time;
        _struck = false;
        switch (s)
        {
            case State.Chase: _rig.Relax(0.3f); _pace = Vector3.zero; break;
            case State.Windup: _left = !_left; _rig.Act(_left ? RaiseLeft : Raise, Windup * 0.55f); break;
            case State.Swing: _rig.Act(_left ? SlashLeft : Slash, Swing * 0.6f, true); break;
            case State.Rest: _rig.Act(Spent, 0.35f); break;
        }
    }

    protected override void Tick(bool attack)
    {
        float t = Time.time - _start;
        bool slow = Time.time < _slowUntil;
        Vector3 to = Target.position - transform.position;
        to.y = 0f;
        float dist = to.magnitude;
        Vector3 dir = dist > 1e-4f ? to / dist : transform.forward;

        switch (_state)
        {
            case State.Rise:
                Body.localPosition = Vector3.up * Mathf.Lerp(-1.6f, 0f, Mathf.SmoothStep(0f, 1f, t / (Rise * 0.7f))) * K;
                if (t >= Rise) { Body.localPosition = Vector3.zero; Enter(State.Chase); }
                break;

            case State.Chase:
                Vector3 goal = NextStep();
                Vector3 go = goal - transform.position;
                go.y = 0f;
                go = go.sqrMagnitude > 1e-8f ? go.normalized : dir;
                Turn(Crossing ? go : dir, 7f);
                if (attack && dist < Strike * K && Reachable && TakeAttackTurn(0.45f))
                {
                    Enter(State.Windup);
                    GameSfx.PlayAt(Sfx.LurkerGrowl, transform.position);
                    break;
                }
                if (dist < 1.2f * K && !Crossing) { _pace = Vector3.zero; break; }
                // 곧장 오지 않고 갈지자로 흔들리며 온다(문을 지날 때만 똑바로 걷는다)
                Vector3 weave = Crossing ? Vector3.zero : Vector3.Cross(Vector3.up, go) * Mathf.Sin(Time.time * 1.7f + _seed) * 0.45f * _side;
                if (goal != transform.position)
                {
                    // 비틀거리는 걸음 — 한 발마다 쏠렸다 처진다
                    float lurch = 1f + 0.16f * Mathf.Sin(Time.time * 6.3f + _seed);
                    _pace = Vector3.MoveTowards(_pace, (go + weave).normalized * Speed * lurch * (slow ? 0.4f : 1f), 13f * Time.deltaTime);
                    transform.position = Keep(transform.position + (_pace + Apart(1.1f) * 1.6f) * K * Time.deltaTime, 0.5f);
                }
                break;

            case State.Windup:
                if (t < Windup * 0.6f) Turn(dir, 9f);
                _ring.ShowCone(Floor(), transform.forward, (Reach + 0.7f) * K, Arc, t / Windup);
                if (t >= Windup)
                {
                    Enter(State.Swing);
                    GameSfx.PlayAt(Sfx.LurkerSwing, transform.position);
                    Vector3 r = transform.right * (_left ? -1f : 1f);
                    PatternFx.Arc(BodyCenter, (r + Vector3.up * 0.5f).normalized, (-r * 0.8f + transform.forward * 0.6f - Vector3.up * 0.4f).normalized, 1.7f, Danger.Hot, 0.26f, 0.22f, K);
                }
                break;

            case State.Swing:
                _ring.Hide();
                if (dist > 0.9f * K) transform.position = Keep(transform.position + transform.forward * Lunge / Swing * K * Time.deltaTime, 0.4f);
                if (!_struck && t > Swing * 0.4f)
                {
                    _struck = true;
                    if (dist < Reach * K && Vector3.Angle(transform.forward, dir) < Arc + 4f) HitPlayer(Damage, BodyCenter);
                }
                if (t >= Swing) Enter(State.Rest);
                break;

            case State.Rest:
                if (t >= Rest) Enter(State.Chase);
                break;
        }

        float dt = Time.deltaTime;
        Vector3 v = dt > 1e-5f ? transform.InverseTransformDirection(transform.position - _last) / (dt * K) : Vector3.zero;
        _last = transform.position;
        _rig.tremble = _state == State.Windup ? 0.5f : slow ? 0.35f : 0.12f;
        _rig.gaze = Target.position + Vector3.up * Unit * 0.7f;
        _rig.Update(dt, Vector3.ClampMagnitude(new Vector3(v.x, 0f, v.z), 6f));
        // 다리를 맞으면 절뚝인다
        Body.localRotation = Quaternion.Euler(0f, 0f, slow ? 7f * Mathf.Sin(Time.time * 9f) : 0f);
    }

    private Vector3 Floor() => transform.position;

    private void Turn(Vector3 dir, float speed)
        => transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 1f - Mathf.Exp(-speed * Time.deltaTime));
}
