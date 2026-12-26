using UnityEngine;

/// <summary>
/// 애니메이션 위에 얹는 플레이어의 몸놀림. 클립은 앞으로 걷고 뛰는 것뿐이라, 그 사이를 여기서 메운다.
///
///  다리 방향 : 조준한 채 옆·뒤로 걸을 때 골반을 나아가는 쪽으로 돌리고 상체는 표적을 본다(뒤로는 걸음을 거꾸로 돌린다)
///  쏠림     : 출발·정지·방향 전환에 몸이 기운다
///  발 고정   : 서 있는 동안 발은 그 자리에 붙어 있고, 몸이 많이 돌면 한 발씩 옮겨 디딘다
///  점프·착지 : 뜬 동안 다리를 접고, 떨어진 높이만큼 무릎이 눌렸다 펴진다
///  충격     : 맞으면 상체가 밀리고, 쏠 때마다 어깨가 받는다
///  소리     : 발이 실제로 닿는 순간에 발소리를 낸다
///
/// PlayerController의 LateUpdate(접지·조준 보정)보다 먼저 돌아야 총구가 다시 맞춰진다. PlayerController가 붙인다.
/// </summary>
[DefaultExecutionOrder(-10)]
public class PlayerMotion : MonoBehaviour
{
    private const float MaxLegYaw = 72f;
    private const float StepAngle = 34f, StepReach = 0.15f, StepTime = 0.24f;

    private Animator _anim;
    private PlayerController _player;
    private PlayerStats _stats;
    private Transform _hips, _spine, _chest;
    private readonly Transform[] _thigh = new Transform[2], _shin = new Transform[2], _foot = new Transform[2];
    private float _m, _leg;   // 1m의 월드 크기, 다리 길이

    private Spring3 _tilt, _hit, _dip;
    private Vector3 _lastVel, _side;
    private float _legYaw, _air, _fall, _airTime, _still, _reach, _yaw, _turn;
    private bool _wasGrounded = true, _wasRolling, _opening;

    private struct Plant { public Vector3 at, from; public float yaw, fromYaw, t; public bool stepping; }
    private readonly Plant[] _plant = new Plant[2];

    /// <summary>걸음 재생 방향. 뒤로 걸으면 -1.</summary>
    public float Backward { get; private set; } = 1f;
    /// <summary>공중에 떠 있는 정도(0~1). 떠 있는 동안에는 걸음을 멈춘다.</summary>
    public float Air => _air;

    public void Bind(PlayerController player, Animator anim, float meter)
    {
        _player = player;
        _anim = anim;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // 화면 밖에서 자세가 새로 쓰이지 않으면 덧댄 몫이 쌓인다
        _m = meter;
        _stats = GetComponent<PlayerStats>();
        _hips = anim.GetBoneTransform(HumanBodyBones.Hips);
        _spine = anim.GetBoneTransform(HumanBodyBones.Spine);
        _chest = anim.GetBoneTransform(HumanBodyBones.Chest);
        if (_chest == null) _chest = _spine;
        for (int i = 0; i < 2; i++)
        {
            _thigh[i] = anim.GetBoneTransform(i == 0 ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
            _shin[i] = anim.GetBoneTransform(i == 0 ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
            _foot[i] = anim.GetBoneTransform(i == 0 ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
        }
        if (_hips == null || _spine == null || _foot[0] == null || _foot[1] == null) { enabled = false; return; }
        _leg = Vector3.Distance(_thigh[0].position, _shin[0].position) + Vector3.Distance(_shin[0].position, _foot[0].position);
        _yaw = transform.eulerAngles.y;
    }

    /// <summary>맞아서 상체가 밀린다. push는 월드 방향.</summary>
    public void Hurt(Vector3 push, float power)
    {
        Vector3 p = transform.InverseTransformDirection(push);
        p.y = 0f;
        p.Normalize();
        _hit.Kick(new Vector3(p.z, Random.Range(-0.4f, 0.4f), -p.x) * 480f * Mathf.Clamp(power, 0.35f, 1f));
        _dip.Kick(Vector3.up * 0.7f);
    }

    /// <summary>한 발 쏠 때마다 어깨가 받아 낸다.</summary>
    public void Recoil() => _hit.Kick(new Vector3(-34f, Random.Range(-14f, 14f), Random.Range(-8f, 8f)));

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (_player == null || dt < 1e-5f || !_anim.enabled || TimeShiftController.RewindActive) { _reach = 0f; return; }
        bool dead = _stats != null && _stats.IsDead, rolling = _player.IsRolling;
        if (dead) { _reach = 0f; return; }   // 쓰러지는 동작은 클립에 맡긴다

        Vector3 vel = transform.InverseTransformDirection(_player.PlanarVelocity) / _m;
        float speed = vel.magnitude;
        Ground(dt, rolling);
        Sounds(rolling);

        float yaw = transform.eulerAngles.y;
        _turn = Mathf.Lerp(_turn, Mathf.Clamp(Mathf.DeltaAngle(_yaw, yaw) / dt, -500f, 500f), 1f - Mathf.Exp(-9f * dt));
        _yaw = yaw;

        // 1) 쏠림
        Vector3 acc = Vector3.ClampMagnitude((vel - _lastVel) / dt, 70f);
        _lastVel = vel;
        float calm = _player.IsAiming ? 0.35f : 1f;
        Vector3 lean = rolling ? Vector3.zero : new Vector3(Mathf.Clamp(acc.z * 0.28f, -9f, 11f), 0f,
            Mathf.Clamp(-acc.x * 0.22f - _turn * 0.011f * Mathf.Min(speed, 6f), -10f, 10f)) * calm;
        _tilt.Step(dt, 2.1f, 0.7f, lean);
        _hit.Step(dt, 3.6f, 0.45f);
        _dip.Step(dt, 2.6f, 0.62f);

        // 2) 나아가는 쪽으로 다리를 돌린다. 달릴 때는 몸이 통째로 그쪽을 보므로 거의 0이 된다
        float want = 0f;
        if (speed > 0.25f && !rolling && _air < 0.5f)
        {
            float angle = Mathf.Atan2(vel.x, vel.z) * Mathf.Rad2Deg;
            // 옆걸음 언저리에서 앞뒤가 자꾸 바뀌지 않게 문턱을 달리한다
            Backward = Mathf.Abs(angle) > (Backward < 0f ? 84f : 100f) ? -1f : 1f;
            want = Backward < 0f ? Mathf.DeltaAngle(180f, angle) : angle;
            want = Mathf.Clamp(want, -MaxLegYaw, MaxLegYaw);
        }
        else if (speed <= 0.25f) Backward = 1f;
        _legYaw = Mathf.Lerp(_legYaw, want, 1f - Mathf.Exp(-12f * dt));

        if (rolling) return;

        Vector3[] at = _at;
        if (Mathf.Abs(_legYaw) > 0.2f)
        {
            _hips.rotation = Quaternion.AngleAxis(_legYaw, Vector3.up) * _hips.rotation;
            _spine.rotation = Quaternion.AngleAxis(-_legYaw * 0.86f, Vector3.up) * _spine.rotation;
            _chest.rotation = Quaternion.AngleAxis(-_legYaw * 0.14f, Vector3.up) * _chest.rotation;
        }

        for (int i = 0; i < 2; i++) { at[i] = _foot[i].position; _rot[i] = _foot[i].rotation; }

        // 3) 상체: 골반이 조금, 허리와 가슴이 나머지를 나눠 갖는다
        Vector3 hit = Vector3.ClampMagnitude(_hit.x, 26f), t = _tilt.x;
        float sink = Mathf.Clamp(_dip.x.y, -0.05f, 0.34f);
        Turn(_hips, t * 0.5f + hit * 0.1f);
        Turn(_spine, t * 0.3f + hit * 0.4f + new Vector3(sink * 46f, 0f, 0f));
        Turn(_chest, hit * 0.5f - new Vector3(sink * 18f, 0f, 0f));
        _hips.position += Vector3.down * sink * _m;

        // 4) 발
        if (_air > 0.01f) Tuck(at);
        Stand(dt, speed, at);
        for (int i = 0; i < 2; i++) Solve(i, at[i], _rot[i]);
    }

    private readonly Vector3[] _at = new Vector3[2];
    private readonly Quaternion[] _rot = new Quaternion[2];

    private void Turn(Transform bone, Vector3 euler)
        => bone.rotation = transform.rotation * Quaternion.Euler(euler) * Quaternion.Inverse(transform.rotation) * bone.rotation;

    private void Ground(float dt, bool rolling)
    {
        bool grounded = _player.Grounded;
        if (!grounded)
        {
            _airTime += dt;
            _fall = Mathf.Max(_fall, -_player.VerticalVelocity / _m);
        }
        else
        {
            if (!_wasGrounded && _airTime > 0.16f && !rolling)
            {
                float hard = Mathf.Clamp01(_fall / 9f);
                _dip.Kick(Vector3.up * Mathf.Lerp(1.6f, 5f, hard));
                GameSfx.Play(Sfx.Land, volume: Mathf.Lerp(0.45f, 1f, hard), pitch: Mathf.Lerp(1.1f, 0.92f, hard));
            }
            _airTime = 0f;
            _fall = 0f;
        }
        _wasGrounded = grounded;
        // 계단이나 턱을 스칠 때는 뜬 것으로 치지 않는다
        bool up = _player.VerticalVelocity > 0.5f * _m;
        _air = Mathf.MoveTowards(_air, !grounded && !rolling && (up || _airTime > 0.12f) ? 1f : 0f, dt * (grounded ? 9f : 6f));
    }

    /// <summary>뜬 동안의 다리: 솟을 때는 한 무릎을 끌어 올리고, 떨어질 때는 땅을 찾아 뻗는다.</summary>
    private void Tuck(Vector3[] at)
    {
        float fall = Mathf.Clamp01(-_player.VerticalVelocity / _m / 5f + 0.35f);
        Vector3 f = _player.PlanarVelocity.sqrMagnitude > 0.01f * _m * _m ? _player.PlanarVelocity.normalized : transform.forward;
        for (int i = 0; i < 2; i++)
        {
            float reach = i == 0 ? Mathf.Lerp(0.30f, 0.20f, fall) : Mathf.Lerp(-0.34f, -0.16f, fall);
            float down = i == 0 ? Mathf.Lerp(0.60f, 0.90f, fall) : Mathf.Lerp(0.78f, 0.86f, fall);
            Vector3 air = _thigh[i].position + (f * reach + Vector3.down * down) * _leg;
            at[i] = Vector3.Lerp(at[i], air, _air * 0.9f);
            _rot[i] = Quaternion.AngleAxis((i == 0 ? 8f : 34f) * _air, transform.right) * _rot[i];
        }
    }

    /// <summary>서 있는 동안 발을 땅에 붙여 둔다. 몸이 돌거나 밀려 자세가 틀어지면 한 발씩 옮긴다.</summary>
    private void Stand(float dt, float speed, Vector3[] at)
    {
        bool still = speed < 0.12f && _player.Grounded && _air < 0.05f;
        _still = still ? _still + dt : 0f;
        bool hold = _still > 0.22f;   // 멈추는 동작이 클립에서 끝난 뒤부터
        if (hold && _reach <= 0f)
            for (int i = 0; i < 2; i++) _plant[i] = new Plant { at = at[i], yaw = _yaw };
        _reach = Mathf.MoveTowards(_reach, hold ? 1f : 0f, dt * (hold ? 8f : 7f));
        if (_reach <= 0f) return;

        for (int i = 0; i < 2; i++)
        {
            ref Plant p = ref _plant[i];
            Vector3 off = at[i] - p.at;
            off.y = 0f;
            float twist = Mathf.Abs(Mathf.DeltaAngle(p.yaw, _yaw));
            if (!p.stepping && hold && !_plant[1 - i].stepping && (off.magnitude > StepReach * _m || twist > StepAngle))
            {
                p.stepping = true;
                p.t = 0f;
                p.from = p.at;
                p.fromYaw = p.yaw;
            }
            float lift = 0f;
            if (p.stepping)
            {
                p.t += dt / StepTime;
                float e = Mathf.SmoothStep(0f, 1f, p.t);
                p.at = Vector3.Lerp(p.from, at[i], e);
                p.yaw = Mathf.LerpAngle(p.fromYaw, _yaw, e);
                lift = Mathf.Sin(Mathf.Clamp01(p.t) * Mathf.PI) * 0.07f * _m;
                if (p.t >= 1f)
                {
                    p.stepping = false;
                    GameSfx.Play(Footsteps.Ground, volume: 0.35f, pitch: Random.Range(0.95f, 1.1f));
                }
            }
            Vector3 stay = new Vector3(p.at.x, at[i].y + lift, p.at.z);
            at[i] = Vector3.Lerp(at[i], stay, _reach);
            _rot[i] = Quaternion.AngleAxis(Mathf.DeltaAngle(_yaw, p.yaw) * _reach, Vector3.up) * _rot[i];
        }
    }

    /// <summary>두 관절 IK. 무릎은 지금 굽은 쪽을 그대로 지킨다.</summary>
    private void Solve(int i, Vector3 target, Quaternion rot)
    {
        Transform a = _thigh[i], b = _shin[i], c = _foot[i];
        Vector3 to = target - a.position;
        float ab = Vector3.Distance(a.position, b.position), bc = Vector3.Distance(b.position, c.position);
        float d = Mathf.Clamp(to.magnitude, Mathf.Abs(ab - bc) + 1e-4f * _m, (ab + bc) * 0.998f);
        if (d < 1e-6f) return;

        Vector3 axis = Vector3.Cross(b.position - a.position, c.position - b.position);
        if (axis.sqrMagnitude < 1e-3f * ab * bc * ab * bc) axis = transform.right;
        axis.Normalize();
        float now = Vector3.SignedAngle(b.position - a.position, c.position - b.position, axis);
        float bend = 180f - Mathf.Acos(Mathf.Clamp((ab * ab + bc * bc - d * d) / (2f * ab * bc), -1f, 1f)) * Mathf.Rad2Deg;
        b.rotation = Quaternion.AngleAxis(bend - now, axis) * b.rotation;
        a.rotation = Quaternion.FromToRotation(c.position - a.position, to) * a.rotation;
        c.rotation = rot;
    }

    /// <summary>두 발의 앞뒤 간격이 가장 벌어졌다 좁혀지기 시작하는 때가 앞발이 닿는 때다.</summary>
    private void Sounds(bool rolling)
    {
        if (rolling && !_wasRolling) GameSfx.Play(Sfx.Roll);
        _wasRolling = rolling;

        Vector3 v = _player.PlanarVelocity;
        if (rolling || !_player.Grounded || v.magnitude < 0.4f * _m) { _side = Vector3.zero; return; }
        float gap = Vector3.Dot(_foot[0].position - _foot[1].position, v.normalized) / _m;
        if (!_opening) gap = -gap;
        if (gap > _side.x) _side.x = gap;
        else if (gap < _side.x - 0.05f && _side.x > 0.08f)
        {
            _opening = !_opening;
            _side.x = -gap;
            bool run = _player.IsRunning;
            GameSfx.Play(Footsteps.Ground, volume: run ? 1f : 0.55f, pitch: Random.Range(0.94f, 1.06f) * (run ? 1f : 0.95f));
        }
    }
}
