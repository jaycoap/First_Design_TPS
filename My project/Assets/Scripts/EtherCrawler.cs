using BossFX;
using UnityEngine;

/// <summary>
/// 둥지를 지키는 결정 짐승. 빠르게 기어와 <b>몸을 낮춰 웅크린 뒤(예고) 덮친다</b>.
/// 덮칠 자리는 웅크린 순간에 정해지고 바닥에 고리로 보이므로, 고리 밖으로 구르면 피한다. 덮친 뒤에는 잠시 멈춘다.
/// 모델은 다리가 따로 떨어져 있어(Leg_*) 걸음을 코드로 만든다.
/// </summary>
public class EtherCrawler : EtherEnemy
{
    private const float Speed = 3.4f, LeapRange = 3.6f, HitRadius = 1.25f, Reach = 1.25f, Stop = 2.2f;   // m
    private const float Windup = 0.65f, Leap = 0.32f, Rest = 1.6f;
    private const float Damage = 12f, AttackGap = 1f;

    private enum State { Chase, Windup, Leap, Rest }

    protected override float MaxHealth => 105f;
    protected override float DeathBurst => 1.3f;

    private EnemyModel _model;
    private Transform[] _legs;
    private GroundRing _ring;
    private State _state;
    private float _stateStart, _walk, _side;
    private Vector3 _from, _strike, _landing;   // _strike = 맞는 자리(고리), _landing = 몸이 내려앉는 자리
    private float _groundY;

    protected override Collider BuildModel()
    {
        _groundY = transform.position.y;
        _side = Random.value < 0.5f ? -1f : 1f;
        _model = EnemyModel.Load("Chapter3/ether_crawler", Body, K);
        _legs = _model.Parts("Leg_L0", "Leg_R1", "Leg_L2", "Leg_R0", "Leg_L1", "Leg_R2");   // 앞 셋과 뒤 셋이 번갈아 딛는다
        _ring = new GroundRing(transform, Unit, new Color(1f, 0.45f, 0.2f));

        var box = gameObject.AddComponent<BoxCollider>();
        box.center = Vector3.up * 0.55f * K;
        box.size = new Vector3(1.1f, 1.1f, 1.7f) * K;
        return box;
    }

    protected override void ShowHit(bool on) => _model.Flash(on);

    protected override void CancelAttack()
    {
        _ring.Hide();
        if (_state == State.Chase) return;
        // 뛰어오르다 끊겨도 공중에 남지 않게 바닥으로 돌려놓는다
        transform.position = new Vector3(transform.position.x, _groundY, transform.position.z);
        Enter(State.Chase);
    }

    private void Enter(State s)
    {
        _state = s;
        _stateStart = Time.time;
    }

    protected override void Tick(bool attack)
    {
        float t = Time.time - _stateStart;
        float crouch = 0f, stride = 0f;
        switch (_state)
        {
            case State.Chase:
                float dist = FlatDistance(transform.position);
                Face(Target.position, 8f);
                if (attack && dist < LeapRange * K && TakeAttackTurn(AttackGap))
                {
                    // 몸은 표적 바로 앞에 내려앉는다 — 겹치게 덮치면 부딪쳐 밀어내, 정작 맞지 않는다
                    _strike = Target.position;
                    _strike.y = _groundY;
                    Vector3 back = transform.position - _strike;
                    back.y = 0f;
                    _landing = _strike + (back.sqrMagnitude > 1e-6f ? back.normalized : -transform.forward) * Reach * K;
                    if (Arena != null) _landing = Arena.ClampedInside(_landing, Unit * 0.5f);
                    _landing.y = _groundY;
                    Enter(State.Windup);
                    GameSfx.PlayAt(Sfx.BossCharge, transform.position, volume: 0.35f, pitch: 1.9f);
                }
                else if (Walk(dist)) stride = 1f;
                break;

            case State.Windup:
                crouch = Mathf.Clamp01(t / (Windup * 0.6f));
                Face(_strike, 12f);
                _ring.Show(_strike, HitRadius * K, Mathf.Clamp01(t / Windup));
                if (t >= Windup)
                {
                    _from = transform.position;
                    Enter(State.Leap);
                    GameSfx.PlayAt(Sfx.BossTeleport, transform.position, volume: 0.4f, pitch: 1.8f);
                }
                break;

            case State.Leap:
                float p = Mathf.Clamp01(t / Leap);
                transform.position = Vector3.Lerp(_from, _landing, p) + Vector3.up * Mathf.Sin(p * Mathf.PI) * 1.1f * K;
                if (p < 1f) break;
                _ring.Hide();
                Effect(BossRadialMode.Ring, _strike, HitRadius / 1.8f, 0.3f, flat: true);
                GameSfx.PlayAt(Sfx.MeteorImpact, _landing, volume: 0.45f, pitch: 1.5f);
                if (FlatDistance(_strike) < HitRadius * K) HitPlayer(Damage, transform.position);
                Enter(State.Rest);
                break;

            case State.Rest:
                crouch = 1f - Mathf.Clamp01(t / Rest);
                if (t >= Rest) Enter(State.Chase);
                break;
        }
        Pose(crouch, stride);
    }

    private void Face(Vector3 at, float speed)
    {
        Vector3 d = at - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude > 1e-6f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), speed * Time.deltaTime);
    }

    /// <summary>
    /// 플레이어에게 다가가고, 충분히 가까우면 그 거리를 지킨다. 동료와는 늘 간격을 벌리고, 막히면 옆으로 돌아간다.
    /// 움직였으면 true.
    /// </summary>
    private bool Walk(float dist)
    {
        Vector3 dir = Target.position - transform.position;
        dir.y = 0f;
        dir = dir.normalized * (dist > Stop * K ? 1f : dist < Stop * 0.7f * K ? -0.6f : 0f);
        foreach (var c in Physics.OverlapSphere(transform.position + Vector3.up * 0.5f * K, 1.5f * K))
        {
            if (IsMine(c) || c.GetComponentInParent<EtherCrawler>() == null) continue;
            Vector3 away = transform.position - c.transform.position;
            away.y = 0f;
            dir += away.normalized * 0.9f;
        }
        if (dir.sqrMagnitude < 0.05f) return false;
        Vector3 chest = transform.position + Vector3.up * 0.6f * K;
        if (Physics.SphereCast(chest, 0.4f * K, dir.normalized, out RaycastHit h, 1.2f * K, ~0, QueryTriggerInteraction.Ignore)
            && !h.collider.transform.IsChildOf(Target) && h.collider.GetComponentInParent<EtherEnemy>() == null)
            dir = Quaternion.Euler(0f, 80f * _side, 0f) * dir;

        Vector3 next = transform.position + dir.normalized * Speed * K * Time.deltaTime;
        if (Arena != null) next = Arena.ClampedInside(next, Unit * 0.5f);
        transform.position = new Vector3(next.x, _groundY, next.z);
        _walk += Time.deltaTime * 13f;
        return true;
    }

    private void Pose(float crouch, float stride)
    {
        Body.localPosition = Vector3.down * 0.16f * K * crouch + Vector3.up * Mathf.Sin(_walk * 2f) * 0.03f * K * stride;
        for (int i = 0; i < _legs.Length; i++)
        {
            if (_legs[i] == null) continue;
            float phase = _walk + (i < 3 ? 0f : Mathf.PI);
            float swing = Mathf.Sin(phase) * 24f * stride;
            float lift = Mathf.Max(0f, Mathf.Cos(phase)) * 20f * stride + 14f * crouch;
            float outward = _legs[i].name.Contains("_L") ? -1f : 1f;   // glTF 임포트가 좌우를 뒤집으므로 L은 -X
            _legs[i].localRotation = Quaternion.Euler(0f, swing, outward * -lift);
        }
    }
}
