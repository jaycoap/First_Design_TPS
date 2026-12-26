using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>몸의 자세 하나. 관절마다 쉬는 자세에서 돌린 각도(도)를 적는다. 적지 않은 관절은 곧게 편다.</summary>
public class Pose
{
    public readonly Vector3[] r = new Vector3[HumanRig.Count];
    /// <summary>false면 다리는 걸음걸이에 맡긴다(걸으며 휘두르기).</summary>
    public bool legs = true;

    public Pose Hips(float x, float y = 0f, float z = 0f) => Set(HumanRig.Hips, x, y, z);
    /// <summary>등을 굽힌다. 허리와 가슴이 나눠 갖는다.</summary>
    public Pose Back(float x, float y = 0f, float z = 0f) { Set(HumanRig.Spine, x * 0.5f, y * 0.4f, z * 0.5f); return Set(HumanRig.Chest, x * 0.5f, y * 0.6f, z * 0.5f); }
    public Pose Head(float x, float y = 0f, float z = 0f) { Set(HumanRig.Neck, x * 0.35f, y * 0.35f, z * 0.35f); return Set(HumanRig.Head, x * 0.65f, y * 0.65f, z * 0.65f); }
    /// <summary>x: 뒤(+)·앞(−), out: 옆으로 벌리기, elbow: 팔꿈치 굽히기, twist: 안쪽으로 비틀기</summary>
    public Pose ArmL(float x, float outward = 0f, float elbow = 0f, float twist = 0f) { Set(HumanRig.ArmL, x, twist, -outward); return Set(HumanRig.ElbowL, -elbow, 0f, 0f); }
    public Pose ArmR(float x, float outward = 0f, float elbow = 0f, float twist = 0f) { Set(HumanRig.ArmR, x, -twist, outward); return Set(HumanRig.ElbowR, -elbow, 0f, 0f); }
    public Pose Arms(float x, float outward = 0f, float elbow = 0f, float twist = 0f) => ArmL(x, outward, elbow, twist).ArmR(x, outward, elbow, twist);
    public Pose LegL(float x, float knee = 0f, float outward = 0f) { Set(HumanRig.LegL, x, 0f, -outward); return Set(HumanRig.KneeL, knee, 0f, 0f); }
    public Pose LegR(float x, float knee = 0f, float outward = 0f) { Set(HumanRig.LegR, x, 0f, outward); return Set(HumanRig.KneeR, knee, 0f, 0f); }
    public Pose Walking() { legs = false; return this; }

    private Pose Set(int joint, float x, float y, float z) { r[joint] = new Vector3(x, y, z); return this; }

    /// <summary>좌우를 뒤집은 자세.</summary>
    public Pose Mirror()
    {
        var m = new Pose { legs = legs };
        for (int i = 0; i < r.Length; i++)
        {
            int to = i < HumanRig.ArmL ? i : i % 2 == 1 ? i + 1 : i - 1;   // 왼쪽은 홀수, 오른쪽은 그다음
            m.r[to] = new Vector3(r[i].x, -r[i].y, -r[i].z);
        }
        return m;
    }
}

/// <summary>
/// 사람꼴 하수인의 뼈대. 걸음걸이는 실제 이동 속도에서 바로 만들고, 공격 자세는 그 위에 겹쳐 섞는다.
/// 발이 바닥에서 뜨거나 파고들지 않도록 골반 높이를 매 프레임 맞춘다 — 자세만 적으면 웅크림과 무릎 꿇기가 저절로 나온다.
/// </summary>
public class HumanRig
{
    public const int Hips = 0, Spine = 1, Chest = 2, Neck = 3, Head = 4,
        ArmL = 5, ArmR = 6, ElbowL = 7, ElbowR = 8, LegL = 9, LegR = 10, KneeL = 11, KneeR = 12, Count = 13;

    private static readonly string[] Names =
        { "Hips", "Spine", "Chest", "Neck", "Head", "UpperArm_L", "UpperArm_R", "LowerArm_L", "LowerArm_R", "UpperLeg_L", "UpperLeg_R", "LowerLeg_L", "LowerLeg_R" };

    /// <summary>뛰기 시작하는 빠르기(m/s), 상체 숙임, 좌우 흔들림의 크기.</summary>
    public float runSpeed = 5f, lean = 1f, heavy = 0f;
    /// <summary>떠 있으면 발을 바닥에 맞추지 않고 다리를 늘어뜨린다.</summary>
    public bool floating;
    public Pose stance = new Pose();
    /// <summary>발을 디딘 순간.</summary>
    public Action onStep;
    /// <summary>힘을 모으는 떨림(0~1).</summary>
    public float tremble;
    /// <summary>몸 전체를 세로축으로 더 돌리는 각도 — 회전 베기.</summary>
    public float spin;

    public readonly Transform root;
    private readonly Transform[] _j = new Transform[Count];
    private readonly Quaternion[] _rest = new Quaternion[Count], _from = new Quaternion[Count], _now = new Quaternion[Count], _live = new Quaternion[Count];
    private readonly Transform _footL, _footR;
    private readonly Quaternion _footRestL, _footRestR;
    private readonly Vector3 _hipsRest;
    private readonly float _ankle, _leg;
    private Pose _act;
    private float _t = 1f, _dur = 1f, _phase, _fwd, _side;
    private bool _snap;

    // ---------- 관성과 시선 ----------

    /// <summary>맞았을 때 움찔하는 정도. 덩치가 클수록 작게 둔다.</summary>
    public float give = 1f;
    /// <summary>눈길을 줄 곳(월드). 매 프레임 지정하지 않으면 정면으로 돌아간다.</summary>
    public Vector3? gaze;
    private Spring3 _jolt, _tilt;
    private Vector3 _vel, _headAim = Vector3.forward;
    private float _yaw, _turn, _gazing;
    private readonly float _seed = UnityEngine.Random.value * 50f;
    private readonly Quaternion _headRest;
    /// <summary>자세를 바꿀 때 관절마다 늦게 따라오는 몫. 골반이 먼저 가고 손끝이 마지막에 닿는다.</summary>
    private static readonly float[] Lag = { 0f, 0.05f, 0.1f, 0.14f, 0.2f, 0.12f, 0.12f, 0.26f, 0.26f, 0f, 0f, 0.05f, 0.05f };

    /// <summary>힘을 받아 상체가 밀렸다가 돌아온다. push는 몸 기준 방향.</summary>
    public void Kick(Vector3 push, float power)
        => _jolt.Kick(new Vector3(push.z, UnityEngine.Random.Range(-0.5f, 0.5f), -push.x) * (power * give * 420f));

    /// <summary>되살아났을 때처럼 모든 출렁임을 지운다.</summary>
    public void Settle()
    {
        _jolt.Reset();
        _tilt.Reset();
        _vel = Vector3.zero;
        _fwd = _side = _turn = 0f;
        _yaw = root.eulerAngles.y;
    }

    private float Sway(float speed, float at) => (Mathf.PerlinNoise(Time.time * speed + _seed, at) - 0.5f) * 2f;

    public HumanRig(Transform modelRoot)
    {
        root = modelRoot;
        var all = new Dictionary<string, Transform>();
        foreach (var t in modelRoot.GetComponentsInChildren<Transform>()) all[t.name] = t;
        for (int i = 0; i < Count; i++)
        {
            all.TryGetValue(Names[i], out _j[i]);
            _rest[i] = _j[i] != null ? _j[i].localRotation : Quaternion.identity;
            _now[i] = _from[i] = Quaternion.identity;
        }
        all.TryGetValue("Foot_L", out _footL);
        all.TryGetValue("Foot_R", out _footR);
        if (!Ready) return;
        _footRestL = _footL.localRotation;
        _footRestR = _footR.localRotation;
        _hipsRest = _j[Hips].localPosition;
        _ankle = Height(_footL);
        _leg = _hipsRest.y - _ankle;
        _yaw = root.eulerAngles.y;
        _headRest = _j[Head] != null ? Quaternion.Inverse(root.rotation) * _j[Head].rotation : Quaternion.identity;
        // 몸을 크게 숙이거나 뛰어오르면 처음 잰 상자를 벗어나므로, 화면 밖 판정을 매번 다시 하게 한다
        foreach (var s in modelRoot.GetComponentsInChildren<SkinnedMeshRenderer>()) s.updateWhenOffscreen = true;
    }

    public bool Ready => _j[Hips] != null && _footL != null && _footR != null;
    public Transform Joint(int i) => _j[i] != null ? _j[i] : root;
    public Transform FootL => _footL;
    public Transform FootR => _footR;
    public Pose Acting => _act;

    /// <summary>자세를 잡는다. snap이면 처음에 확 나가고(때리기), 아니면 부드럽게 옮긴다(모으기).</summary>
    public void Act(Pose pose, float seconds, bool snap = false)
    {
        Array.Copy(_now, _from, Count);
        _act = pose;
        _t = 0f;
        _dur = Mathf.Max(0.01f, seconds);
        _snap = snap;
    }

    /// <summary>자세를 풀고 걸음걸이로 돌아간다.</summary>
    public void Relax(float seconds = 0.35f)
    {
        if (_act == null) return;
        Act(null, seconds);
    }

    private float Height(Transform t) => root.InverseTransformPoint(t.position).y;

    /// <param name="local">몸 기준 이동 속도(m/s). x: 오른쪽, z: 앞</param>
    public void Update(float dt, Vector3 local)
    {
        if (!Ready || dt < 1e-5f) return;
        Feel(dt, local);
        _fwd = Mathf.Lerp(_fwd, local.z, 1f - Mathf.Exp(-9f * dt));
        _side = Mathf.Lerp(_side, local.x, 1f - Mathf.Exp(-9f * dt));
        Live(dt);

        _t = Mathf.Min(1f, _t + dt / _dur);
        float breath = Mathf.Sin(Time.time * 1.7f);
        for (int i = 0; i < Count; i++)
        {
            float p = Mathf.Clamp01((_t - Lag[i]) / (1f - 0.26f));
            // 때리는 동작은 살짝 지나쳤다가 제자리에 멎는다
            float e = _snap ? 1f + 2.1f * Mathf.Pow(p - 1f, 3f) + 1.1f * (p - 1f) * (p - 1f) : Mathf.SmoothStep(0f, 1f, p);
            bool own = _act != null && (_act.legs || i < LegL);
            Quaternion to = own ? Quaternion.Euler(_act.r[i]) : _live[i];
            if (own && i == Chest) to *= Quaternion.Euler(breath * 1.5f, 0f, 0f);
            _now[i] = Quaternion.SlerpUnclamped(_from[i], to, e);
            Quaternion q = _now[i] * Weight(i);
            if (tremble > 0f && i <= ElbowR) q *= Quaternion.Euler(UnityEngine.Random.insideUnitSphere * tremble * 2.2f);
            if (i == Hips) q = Quaternion.Euler(0f, spin, 0f) * q;
            _j[i].localRotation = _rest[i] * q;
        }
        Look(dt);
        PlantFeet();
    }

    /// <summary>움직임의 변화를 몸이 느낀다 — 출발하면 앞으로 쏠리고, 멈추면 젖혀지고, 돌면 안쪽으로 기운다.</summary>
    private void Feel(float dt, Vector3 local)
    {
        float yaw = root.eulerAngles.y, spun = Mathf.Clamp(Mathf.DeltaAngle(_yaw, yaw) / dt, -400f, 400f);
        _yaw = yaw;
        _turn = Mathf.Lerp(_turn, spun, 1f - Mathf.Exp(-7f * dt));
        Vector3 acc = Vector3.ClampMagnitude((local - _vel) / dt, 60f);
        _vel = local;
        float amount = floating ? 0.55f : 0.34f;
        var goal = new Vector3(Mathf.Clamp(acc.z * amount, -13f, 16f), 0f,
                               Mathf.Clamp(-acc.x * amount - _turn * 0.012f * Mathf.Min(6f, Mathf.Abs(_fwd)), -13f, 13f));
        _tilt.Step(dt, floating ? 0.9f : 1.7f, 0.75f, goal);
        _jolt.Step(dt, 3.2f, 0.42f);
    }

    /// <summary>관절마다 나눠 갖는 쏠림·움찔·숨결.</summary>
    private Quaternion Weight(int i)
    {
        Vector3 t = _tilt.x, j = Vector3.ClampMagnitude(_jolt.x, 34f);
        switch (i)
        {
            case Hips: return Quaternion.Euler(t * 0.45f + j * 0.12f);
            case Spine: return Quaternion.Euler(t * 0.25f + j * 0.35f + new Vector3(Sway(0.35f, 1f) * 1.6f, _turn * 0.02f, Sway(0.27f, 2f) * 1.8f));
            case Chest: return Quaternion.Euler(t * 0.2f + j * 0.45f + new Vector3(0f, _turn * 0.035f, Sway(0.31f, 3f) * 1.4f));
            case Neck: return Quaternion.Euler(-j * 0.25f);
            case Head: return Quaternion.Euler(-t * 0.5f - j * 0.35f + new Vector3(Sway(0.4f, 4f) * 2.2f, Sway(0.33f, 5f) * 3f, 0f));
            // 팔은 몸보다 늦게 따라온다
            case ArmL: return Quaternion.Euler(t.x * 0.8f + j.x * 0.7f + Sway(0.4f, 6f) * 2.5f, 0f, t.z * 0.5f - Mathf.Abs(j.x) * 0.35f);
            case ArmR: return Quaternion.Euler(t.x * 0.8f + j.x * 0.7f + Sway(0.4f, 7f) * 2.5f, 0f, t.z * 0.5f + Mathf.Abs(j.x) * 0.35f);
            case ElbowL: case ElbowR: return Quaternion.Euler(-Mathf.Abs(j.x) * 0.5f - Mathf.Abs(t.x) * 0.5f, 0f, 0f);
            default: return Quaternion.identity;
        }
    }

    /// <summary>고개가 먼저 상대를 좇는다. 목이 돌아가는 한도 안에서만.</summary>
    private void Look(float dt)
    {
        if (_j[Head] == null) return;
        Quaternion now = Quaternion.Inverse(root.rotation) * _j[Head].rotation * Quaternion.Inverse(_headRest);
        Vector3 face = now * Vector3.forward, want = face;
        if (gaze.HasValue)
        {
            want = root.InverseTransformDirection(gaze.Value - _j[Head].position).normalized;
            want = Vector3.RotateTowards(Vector3.forward, want, 62f * Mathf.Deg2Rad, 0f);
        }
        _gazing = Mathf.MoveTowards(_gazing, gaze.HasValue ? (_act == null ? 0.8f : 0.45f) : 0f, dt * 2.5f);
        _headAim = Vector3.Slerp(_headAim, want, 1f - Mathf.Exp(-9f * dt));
        gaze = null;
        if (_gazing < 0.01f || face.sqrMagnitude < 0.5f) return;
        Vector3 to = Vector3.RotateTowards(face, _headAim, 55f * Mathf.Deg2Rad, 0f);
        Quaternion turn = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(face, to), _gazing);
        _j[Head].rotation = root.rotation * turn * Quaternion.Inverse(root.rotation) * _j[Head].rotation;
    }

    private void Live(float dt)
    {
        float speed = Mathf.Sqrt(_fwd * _fwd + _side * _side), run = Mathf.Clamp01(speed / runSpeed), go = Mathf.Clamp01(speed / 0.4f);
        _air = 0f;
        var s = stance.r;
        for (int i = 0; i < Count; i++) _live[i] = Quaternion.Euler(s[i]);
        float breath = Mathf.Sin(Time.time * 1.7f);

        if (floating)
        {
            // 물속처럼: 나아가는 쪽으로 기울고 다리는 뒤에 남는다
            float f = Mathf.Clamp(_fwd * 5f, -16f, 24f), side = Mathf.Clamp(-_side * 5f, -16f, 16f);
            _live[Hips] *= Quaternion.Euler(f, 0f, side);
            _live[LegL] *= Quaternion.Euler(f * 0.6f + 4f * breath, 0f, 0f);
            _live[LegR] *= Quaternion.Euler(f * 0.8f + 4f * Mathf.Sin(Time.time * 1.7f + 0.8f), 0f, 0f);
            _live[ArmL] *= Quaternion.Euler(f * 0.7f, 0f, 3f * breath);
            _live[ArmR] *= Quaternion.Euler(f * 0.7f, 0f, -3f * breath);
            return;
        }

        // 제자리에서 돌 때는 발을 조금씩 옮겨 디딘다
        float pivot = Mathf.Clamp(Mathf.Abs(_turn) * 0.006f, 0f, 1f) * (1f - go);
        float swing = Mathf.Lerp(16f, 40f, run) * go;
        float before = _phase;
        // 발이 미끄러지지 않게, 한 걸음의 길이에서 걸음 빠르기를 구한다
        _phase += speed / Mathf.Max(0.3f, 4f * _leg * Mathf.Sin(Mathf.Max(12f, swing) * Mathf.Deg2Rad)) * Mathf.PI * 2f * dt + pivot * 7f * dt;
        if (go + pivot > 0.5f && Mathf.FloorToInt(before / Mathf.PI) != Mathf.FloorToInt(_phase / Mathf.PI)) onStep?.Invoke();
        float sin = Mathf.Sin(_phase), cos = Mathf.Cos(_phase), f01 = speed > 0.01f ? _fwd / speed : 1f, s01 = speed > 0.01f ? _side / speed : 0f;
        float knee = Mathf.Lerp(24f, 82f, run) * go + 30f * pivot;
        // 뒤에 남은 발은 발끝으로 밀고, 앞으로 뻗은 발은 뒤꿈치부터 닿는다
        _toeL = (40f * Mathf.Pow(Mathf.Max(0f, -sin), 2f) - 17f * Mathf.Pow(Mathf.Max(0f, sin), 3f)) * go * f01;
        _toeR = (40f * Mathf.Pow(Mathf.Max(0f, sin), 2f) - 17f * Mathf.Pow(Mathf.Max(0f, -sin), 3f)) * go * f01;
        // 달릴 때는 두 발이 다 뜨는 순간이 있다
        _air = 0.07f * Mathf.Clamp01((run - 0.45f) / 0.55f) * Mathf.Abs(cos) * _leg;
        float lift = 13f * pivot;
        _live[LegL] *= Quaternion.Euler(-swing * sin * f01 - lift * Mathf.Max(0f, cos), 0f, swing * 0.7f * sin * s01);
        _live[LegR] *= Quaternion.Euler(swing * sin * f01 - lift * Mathf.Max(0f, -cos), 0f, -swing * 0.7f * sin * s01);
        _live[KneeL] *= Quaternion.Euler(6f * go + knee * Mathf.Max(0f, cos), 0f, 0f);
        _live[KneeR] *= Quaternion.Euler(6f * go + knee * Mathf.Max(0f, -cos), 0f, 0f);
        // 팔은 다리보다 반 박자 늦게, 팔꿈치는 앞으로 나올 때 더 굽는다
        float arm = swing * Mathf.Lerp(0.8f, 1.15f, run), late = Mathf.Sin(_phase - 0.35f), later = Mathf.Sin(_phase - 0.8f);
        _live[ArmL] *= Quaternion.Euler(arm * late * f01, 0f, 0f);
        _live[ArmR] *= Quaternion.Euler(-arm * late * f01, 0f, 0f);
        _live[ElbowL] *= Quaternion.Euler(-55f * run - 0.4f * arm * (1f - later * f01), 0f, 0f);
        _live[ElbowR] *= Quaternion.Euler(-55f * run - 0.4f * arm * (1f + later * f01), 0f, 0f);
        _live[Hips] *= Quaternion.Euler(9f * run * lean * f01, 5f * sin * go, heavy * 3f * sin * go - 4f * s01 * run);
        _live[Chest] *= Quaternion.Euler(8f * run * lean * f01 + breath * 1.5f, -9f * sin * go, -heavy * 3f * sin * go);
        _live[Head] *= Quaternion.Euler(-9f * run * lean * f01, 5f * sin * go, 0f);
    }

    private float _toeL, _toeR, _air;

    private void PlantFeet()
    {
        // 자세를 잡고 선 동안에는 발목을 굴리지 않는다
        float roll = _act != null && _act.legs ? 0f : 1f;
        _footL.localRotation = _footRestL;
        _footR.localRotation = _footRestR;
        _j[Hips].localPosition = _hipsRest;
        if (floating)
        {
            _footL.localRotation = _footRestL * Quaternion.Euler(38f, 0f, 0f);
            _footR.localRotation = _footRestR * Quaternion.Euler(38f, 0f, 0f);
            return;
        }
        // 발바닥은 바닥과 나란히
        Level(_footL, _toeL * roll);
        Level(_footR, _toeR * roll);
        // 발목과 무릎 가운데 가장 낮은 것이 바닥에 닿을 때까지 골반을 내리거나 올린다
        float foot = _ankle - Mathf.Min(Height(_footL), Height(_footR));
        float knee = _leg * 0.14f - Mathf.Min(Height(_j[KneeL]), Height(_j[KneeR]));
        _j[Hips].localPosition = _hipsRest + Vector3.up * (Mathf.Max(foot, knee) + _air * roll);
    }

    private void Level(Transform foot, float toeDown)
    {
        Vector3 toe = root.InverseTransformDirection(foot.forward);
        toe.y = 0f;
        if (toe.sqrMagnitude < 1e-4f) return;
        foot.rotation = Quaternion.Slerp(foot.rotation, root.rotation * Quaternion.LookRotation(toe), 0.8f);
        if (Mathf.Abs(toeDown) > 0.1f) foot.rotation = Quaternion.AngleAxis(toeDown, root.right) * foot.rotation;
    }
}
