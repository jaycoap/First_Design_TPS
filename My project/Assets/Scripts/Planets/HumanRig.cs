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
        if (!Ready) return;
        _fwd = Mathf.Lerp(_fwd, local.z, 1f - Mathf.Exp(-9f * dt));
        _side = Mathf.Lerp(_side, local.x, 1f - Mathf.Exp(-9f * dt));
        Live(dt);

        _t = Mathf.Min(1f, _t + dt / _dur);
        float e = _snap ? 1f - Mathf.Pow(1f - _t, 3f) : Mathf.SmoothStep(0f, 1f, _t);
        float breath = Mathf.Sin(Time.time * 1.7f);
        for (int i = 0; i < Count; i++)
        {
            bool own = _act != null && (_act.legs || i < LegL);
            Quaternion to = own ? Quaternion.Euler(_act.r[i]) : _live[i];
            if (own && i == Chest) to *= Quaternion.Euler(breath * 1.5f, 0f, 0f);
            _now[i] = Quaternion.Slerp(_from[i], to, e);
            Quaternion q = _now[i];
            if (tremble > 0f && i <= ElbowR) q *= Quaternion.Euler(UnityEngine.Random.insideUnitSphere * tremble * 2.2f);
            if (i == Hips) q = Quaternion.Euler(0f, spin, 0f) * q;
            _j[i].localRotation = _rest[i] * q;
        }
        PlantFeet();
    }

    private void Live(float dt)
    {
        float speed = Mathf.Sqrt(_fwd * _fwd + _side * _side), run = Mathf.Clamp01(speed / runSpeed), go = Mathf.Clamp01(speed / 0.4f);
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

        float swing = Mathf.Lerp(16f, 40f, run) * go;
        float before = _phase;
        // 발이 미끄러지지 않게, 한 걸음의 길이에서 걸음 빠르기를 구한다
        _phase += speed / Mathf.Max(0.3f, 4f * _leg * Mathf.Sin(Mathf.Max(12f, swing) * Mathf.Deg2Rad)) * Mathf.PI * 2f * dt;
        if (go > 0.5f && Mathf.FloorToInt(before / Mathf.PI) != Mathf.FloorToInt(_phase / Mathf.PI)) onStep?.Invoke();
        float sin = Mathf.Sin(_phase), cos = Mathf.Cos(_phase), f01 = speed > 0.01f ? _fwd / speed : 1f, s01 = speed > 0.01f ? _side / speed : 0f;
        float knee = Mathf.Lerp(24f, 82f, run) * go;
        _live[LegL] *= Quaternion.Euler(-swing * sin * f01, 0f, swing * 0.7f * sin * s01);
        _live[LegR] *= Quaternion.Euler(swing * sin * f01, 0f, -swing * 0.7f * sin * s01);
        _live[KneeL] *= Quaternion.Euler(6f * go + knee * Mathf.Max(0f, cos), 0f, 0f);
        _live[KneeR] *= Quaternion.Euler(6f * go + knee * Mathf.Max(0f, -cos), 0f, 0f);
        float arm = swing * Mathf.Lerp(0.8f, 1.15f, run);
        _live[ArmL] *= Quaternion.Euler(arm * sin * f01, 0f, 0f);
        _live[ArmR] *= Quaternion.Euler(-arm * sin * f01, 0f, 0f);
        _live[ElbowL] *= Quaternion.Euler(-55f * run, 0f, 0f);
        _live[ElbowR] *= Quaternion.Euler(-55f * run, 0f, 0f);
        _live[Hips] *= Quaternion.Euler(9f * run * lean * f01, 5f * sin * go, heavy * 3f * sin * go - 4f * s01 * run);
        _live[Chest] *= Quaternion.Euler(8f * run * lean * f01 + breath * 1.5f, -9f * sin * go, -heavy * 3f * sin * go);
        _live[Head] *= Quaternion.Euler(-9f * run * lean * f01, 5f * sin * go, 0f);
    }

    private void PlantFeet()
    {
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
        Level(_footL);
        Level(_footR);
        // 발목과 무릎 가운데 가장 낮은 것이 바닥에 닿을 때까지 골반을 내리거나 올린다
        float foot = _ankle - Mathf.Min(Height(_footL), Height(_footR));
        float knee = _leg * 0.14f - Mathf.Min(Height(_j[KneeL]), Height(_j[KneeR]));
        _j[Hips].localPosition = _hipsRest + Vector3.up * Mathf.Max(foot, knee);
    }

    private void Level(Transform foot)
    {
        Vector3 toe = root.InverseTransformDirection(foot.forward);
        toe.y = 0f;
        if (toe.sqrMagnitude < 1e-4f) return;
        foot.rotation = Quaternion.Slerp(foot.rotation, root.rotation * Quaternion.LookRotation(toe), 0.8f);
    }
}
