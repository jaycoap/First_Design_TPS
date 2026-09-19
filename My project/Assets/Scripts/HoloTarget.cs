using BossFX;
using UnityEngine;

/// <summary>
/// 튜토리얼 사격 표적 — 바닥의 투사기에서 떠오른 홀로그램 과녁.
///
/// 보스 이펙트에 쓰는 발광 셰이더(BossFX/Radial)를 그대로 쓴다. 판 한 장에 원·링을 거리장으로
/// 그리므로 가까이서 봐도 테두리가 뭉개지지 않고, 가산 합성이라 어두운 복도에서 스스로 빛난다.
///
/// 홀로그램답게 보이도록
///  - 과녁 링은 늘 카메라를 향한다(어느 각도에서 봐도 동그랗게 읽힌다)
///  - 밝기가 미세하게 일렁이고, 몇 초에 한 번 옆으로 튀며 흐려진다(신호가 잠깐 끊기는 느낌)
///  - 맞으면 붉게 번쩍이고 살짝 부풀며, 부서지면 빛 조각으로 흩어진다
///
/// 판정·체력은 같은 오브젝트의 <see cref="TargetDummy"/>가 맡는다. 과녁 면을 덮는 상자 하나로 받는다.
/// </summary>
public class HoloTarget : MonoBehaviour
{
    private static readonly Color Holo = new Color(0.3f, 0.85f, 1f);
    private static readonly Color HoloHot = new Color(0.75f, 0.97f, 1f);
    private static readonly Color Bullseye = new Color(1f, 0.55f, 0.2f);
    private static readonly Color HitColor = new Color(1f, 0.3f, 0.22f);

    private static readonly float[] RingRadius = { 0.95f, 0.66f, 0.38f };

    private Transform _face;
    private BossFx.Surface[] _rings;
    private BossFx.Surface _dot, _padGlow, _padRing;
    private float _unit, _diameter, _seed;
    private float _hitUntil, _glitchUntil, _nextGlitch;
    private Vector3 _glitchOffset;

    /// <summary>바닥 지점에 홀로그램 과녁을 세운다(판정 상자 포함). 체력은 호출한 쪽이 TargetDummy로 붙인다.</summary>
    public static GameObject Create(Vector3 groundPoint, Quaternion facing, float unit)
    {
        var root = new GameObject("TutorialTarget");
        root.transform.SetPositionAndRotation(groundPoint, facing);
        root.AddComponent<HoloTarget>().Build(unit);
        return root;
    }

    private void Build(float unit)
    {
        _unit = unit;
        _diameter = unit * 0.9f;                 // 사람 기준 약 1.6m
        float centerY = unit * 0.8f;             // 가슴 높이 — 선 채로 조준하기 편하다
        _seed = Random.value * 100f;
        _nextGlitch = Time.time + Random.Range(1f, 2.5f);

        _face = new GameObject("Face").transform;
        _face.SetParent(transform, false);
        _face.localPosition = new Vector3(0f, centerY, 0f);

        _rings = new BossFx.Surface[RingRadius.Length];
        for (int i = 0; i < _rings.Length; i++)
        {
            _rings[i] = Radial("Ring" + i, _face, BossRadialMode.Ring, 0.06f, 2.4f);
            _rings[i].T.localScale = new Vector3(_diameter, 1f, _diameter);
        }
        _dot = Radial("Bullseye", _face, BossRadialMode.Orb, 0.35f, 2.2f);
        _dot.T.localScale = new Vector3(_diameter * 0.2f, 1f, _diameter * 0.2f);

        // 바닥의 투사기 — 누운 판이라 카메라를 향해 세우지 않는다
        _padGlow = Radial("PadGlow", transform, BossRadialMode.Orb, 0.3f, 2.6f);
        _padGlow.T.localPosition = new Vector3(0f, unit * 0.01f, 0f);
        _padGlow.T.localScale = new Vector3(unit * 0.5f, 1f, unit * 0.5f);
        _padRing = Radial("PadRing", transform, BossRadialMode.Ring, 0.08f, 2.4f);
        _padRing.T.localPosition = new Vector3(0f, unit * 0.012f, 0f);
        _padRing.T.localScale = new Vector3(unit * 0.6f, 1f, unit * 0.6f);

        var box = gameObject.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, centerY, 0f);
        box.size = new Vector3(_diameter, _diameter, unit * 0.15f);
    }

    private static BossFx.Surface Radial(string name, Transform parent, BossRadialMode mode, float thickness, float falloff)
    {
        var s = new BossFx.Surface(name, parent, BossFXLibrary.QuadXZ, BossFx.RadialMat);
        s.Set(BossFXLibrary.PMode, (float)(int)mode)
         .Set(BossFXLibrary.PThickness, thickness)
         .Set(BossFXLibrary.PFalloff, falloff)
         .Apply();
        s.Shown = true;
        return s;
    }

    private void Start()
    {
        var dummy = GetComponent<TargetDummy>();
        if (dummy != null) dummy.Damaged += OnDamaged;
    }

    private void OnDamaged(bool destroyed)
    {
        _hitUntil = Time.time + 0.12f;
        if (!destroyed) return;

        // 부서질 때 — 빛 조각이 터지고, 과녁 크기만큼 링이 퍼진다
        Vector3 at = _face.position;
        BossImpactFX.Spawn(new BossImpactSettings
        {
            mode = BossRadialMode.Burst, radius = _diameter * 0.9f, duration = 0.3f, falloff = 2f,
            coreColor = HoloHot, edgeColor = Holo, intensity = 4f, flatOnGround = false,
        }, at);
        BossImpactFX.Spawn(new BossImpactSettings
        {
            mode = BossRadialMode.Ring, radius = _diameter * 1.1f, duration = 0.45f, thickness = 0.1f, falloff = 2.4f,
            coreColor = HoloHot, edgeColor = Holo, intensity = 3f, flatOnGround = false,
        }, at);
    }

    private void LateUpdate()
    {
        float t = Time.time;
        var cam = Camera.main;

        // 신호가 잠깐 끊기는 순간 — 옆으로 튀며 흐려진다
        if (t >= _nextGlitch)
        {
            _glitchUntil = t + 0.07f;
            _nextGlitch = t + Random.Range(1.5f, 3.5f);
            _glitchOffset = new Vector3(Random.Range(-1f, 1f), Random.Range(-0.3f, 0.3f), 0f) * (_unit * 0.05f);
        }
        bool glitch = t < _glitchUntil;
        bool hit = t < _hitUntil;

        float flicker = 0.82f + 0.18f * Mathf.PerlinNoise(t * 9f, _seed);
        if (glitch) flicker *= 0.45f;
        float pulse = hit ? 1.08f : 1f;

        Color edge = hit ? HitColor : Holo;
        Color core = hit ? Color.Lerp(HitColor, Color.white, 0.4f) : HoloHot;

        for (int i = 0; i < _rings.Length; i++)
        {
            var r = _rings[i];
            r.T.localPosition = glitch ? _glitchOffset : Vector3.zero;
            BossFx.FaceCamera(r.T, cam);
            r.T.localScale = new Vector3(_diameter * pulse, 1f, _diameter * pulse);
            float breathe = 0.012f * Mathf.Sin(t * 2.2f + i * 1.3f);   // 링이 아주 조금씩 숨 쉰다
            r.Set(BossFXLibrary.PRadius, RingRadius[i] + breathe)
             .Set(BossFXLibrary.PColorCore, core)
             .Set(BossFXLibrary.PColorEdge, edge)
             .Set(BossFXLibrary.PIntensity, 2.4f * flicker)
             .Set(BossFXLibrary.POpacity, 0.85f * flicker)
             .Apply();
        }

        _dot.T.localPosition = glitch ? _glitchOffset : Vector3.zero;
        BossFx.FaceCamera(_dot.T, cam);
        _dot.Set(BossFXLibrary.PColorCore, hit ? Color.white : Color.Lerp(Bullseye, Color.white, 0.3f))
            .Set(BossFXLibrary.PColorEdge, hit ? HitColor : Bullseye)
            .Set(BossFXLibrary.PIntensity, 2.6f * flicker)
            .Set(BossFXLibrary.POpacity, 0.9f * flicker)
            .Apply();

        // 투사기는 안정적으로 — 과녁만 흔들려야 '투사된 영상'으로 읽힌다
        _padGlow.Set(BossFXLibrary.PColorCore, HoloHot).Set(BossFXLibrary.PColorEdge, Holo)
                .Set(BossFXLibrary.PIntensity, 1.6f).Set(BossFXLibrary.POpacity, 0.6f).Apply();
        _padRing.Set(BossFXLibrary.PRadius, 0.9f).Set(BossFXLibrary.PColorCore, HoloHot)
                .Set(BossFXLibrary.PColorEdge, Holo).Set(BossFXLibrary.PIntensity, 2f)
                .Set(BossFXLibrary.POpacity, 0.7f * flicker).Apply();
    }
}
