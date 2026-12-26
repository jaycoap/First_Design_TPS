using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// GLACIA-6의 하수인 — 얼어붙은 관측자. 이마에 세 번째 눈을 가진, 바닥에 발을 딛지 않는 염력의 여사제. 손가락 하나 대지 않고 싸운다.
///  응시       : 방 전체를 노려본다. 빛이 닿는 곳에 서 있으면 얼어붙으므로 기둥 그늘에 숨어야 한다
///  얼음 칼날  : 등 뒤에 떠 있던 여섯 결정이 하나씩 날아와 박히고, 박힌 자리에서 산산이 터진다
///  투척 · 맞부딪치기 · 붙잡기 : 염력(<see cref="PsychicBoss"/>). 던지기 전에는 모습을 감췄다 다른 자리에서 나타난다
///  고비 — 기억의 장막 : 네 기둥이 빛난 차례를 기억해 그대로 쏘아야 장막이 걷힌다. 그동안 내 발자국마다 얼음이 솟는다
/// </summary>
public class FrozenObserver : PsychicBoss
{
    private const int Rays = 72, Blades = 6;

    public override string Title => "FROZEN OBSERVER";
    protected override float MaxHealth => 2100f;
    protected override Color Tint => new Color(0.45f, 0.75f, 1f);
    protected override PatternFx.Theme Fx => PatternFx.Ice;
    protected override int PatternCount => 5;
    protected override float ShieldRadius => 1.9f;
    protected override string ModelPath => "Planets/boss_glacia";
    protected override float Radius => 0.55f;
    protected override float Height => 2.7f;
    protected override float Range => 7f;
    protected override float WalkSpeed => 1.9f;
    protected override float TurnRate => 260f;
    protected override float Hover => 0.45f;
    protected override BodyPart.Build Build => new BodyPart.Build { belly = 0.23f, chest = 0.24f, arm = 0.12f, foreArm = 0.12f, leg = 0.15f, head = 0.19f, headAt = new Vector3(0f, 0.17f, 0.02f) };
    protected override string Ground => "Floor_glacia";
    protected override Pose Lift => Conduct;
    protected override Pose Throw => Fling;
    protected override Pose Clutch => Seize;

    private Transform[] _shards;
    private Vector3[] _shardHome;
    private bool[] _loose;           // 지금 날아가 있는 결정
    private readonly List<Transform> _pillars = new List<Transform>();
    private readonly List<Transform> _ice = new List<Transform>();
    private LineRenderer[] _rays;
    private Transform _hand;
    private SequencePuzzle _puzzle;
    private int _shields;
    private float _spin = 1f, _orbit;
    private bool _gazing;

    private static readonly Pose
        Behold = new Pose().Back(-16f).Head(-4f).Arms(-22f, 74f, 22f).LegL(6f, 14f, 2f).LegR(12f, 22f, 2f),
        Seize = new Pose().Hips(8f, -10f).Back(10f, -14f).Head(-10f, 16f).ArmR(-86f, 4f, 10f).ArmL(-72f, 16f, 22f).LegL(-14f, 30f).LegR(16f, 28f),
        Conduct = new Pose().Back(-6f, 8f).Head(6f, -8f).ArmR(-104f, 30f, 28f).ArmL(-18f, 40f, 36f).LegL(4f, 16f).LegR(12f, 26f),
        Fling = new Pose().Hips(10f, -16f).Back(14f, -22f).Head(-10f, 26f).ArmR(-78f, -6f, 4f).ArmL(24f, 34f, 20f).LegL(-10f, 26f).LegR(20f, 24f),
        Trance = new Pose().Hips(-4f).Back(4f).Head(20f).Arms(-46f, 2f, 104f, 46f).LegL(-58f, 96f, 14f).LegR(-58f, 96f, 14f);

    public override string Hint(bool ko) => Shielded ? (ko ? "기둥이 빛난 차례대로 쏘면 장막이 걷힙니다." : "Shoot the beacons in the order they lit up")
        : _gazing ? (ko ? "기둥 뒤로 숨으십시오!" : "Get behind a pillar!") : base.Hint(ko);

    /// <summary>이마의 세 번째 눈.</summary>
    private Vector3 ThirdEye
    {
        get
        {
            var h = Rig.Joint(HumanRig.Head);
            return h.position + (h.up * 0.2f + h.forward * 0.16f) * K;
        }
    }

    protected override void SetUpRig(HumanRig rig)
    {
        rig.floating = true;
        rig.runSpeed = 4f;
        rig.stance = new Pose().Back(-4f).Head(6f).ArmL(6f, 26f, 26f).ArmR(6f, 26f, 26f).LegL(4f, 10f, 1f).LegR(10f, 22f, 1f);
        _shards = Model.Parts("Shard_0", "Shard_1", "Shard_2", "Shard_3", "Shard_4", "Shard_5");
        _shardHome = new Vector3[Blades];
        _loose = new bool[Blades];
        for (int i = 0; i < Blades; i++)
            if (_shards[i] != null) _shardHome[i] = _shards[i].localPosition;
        _hand = Model.Parts("Hand_R")[0];
        if (_hand != null) AddTrail(_hand, Vector3.down * 0.15f, 0.3f);
    }

    protected override void SetUpRoom()
    {
        var level = PlanetLevel.Current;
        foreach (var (x, z) in new[] { (0.27f, 0.26f), (0.73f, 0.26f), (0.27f, 0.74f), (0.73f, 0.74f), (0.5f, 0.15f), (0.5f, 0.85f), (0.19f, 0.5f), (0.81f, 0.5f) })
        {
            var t = Kit.Anchor("Pillar", level.root, Room.At(x, z));
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            box.SetParent(t, false);
            box.localPosition = Vector3.up * 1.9f * K;
            box.localScale = new Vector3(1.7f, 3.8f, 1.7f) * K;
            box.GetComponent<Renderer>().sharedMaterial = Resources.Load<Material>("Planets/Materials/Trim_glacia");
            if (Kit.Has("Column", "arch_glacia"))
            {
                // 겉모습은 보관소의 기둥, 판정은 상자 그대로
                box.GetComponent<Renderer>().enabled = false;
                var look = Kit.Anchor("Look", t, t.position);
                Kit.Spawn("Column", look, K, Vector3.one, "arch_glacia");
                look.localScale = new Vector3(1.75f, 3.8f / 3.4f, 1.75f);
            }
            var band = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            Destroy(band.GetComponent<Collider>());
            band.SetParent(t, false);
            band.localPosition = Vector3.up * 3.8f * K;
            band.localScale = new Vector3(1.7f, 0.06f, 1.7f) * K;
            Kit.Tint(Kit.MakeGlow(band), Tint, 1.6f);
            _pillars.Add(t);
        }
        _rays = new LineRenderer[Rays];
        for (int i = 0; i < Rays; i++)
        {
            _rays[i] = Kit.Line(transform, "Ray", 0.1f * K, Tint);
            _rays[i].enabled = false;
        }
    }

    protected override void Animate()
    {
        base.Animate();
        PatternFx.Motes(transform.position, 1.3f, 2.8f, Fx, K, Shielded ? 26f : 12f);
        if (_gazing) Point(_pillars, Target.position, 2f, "뒤에 숨기", "HIDE BEHIND");

        _spin = Mathf.MoveTowards(_spin, Staggered ? 0.1f : Busy ? 2.2f : 1f, 2f * Time.deltaTime);
        _orbit += 26f * _spin * Time.deltaTime;
        Vector3 hub = new Vector3(0f, 1.6f, -0.35f);
        for (int i = 0; i < Blades; i++)
        {
            if (_shards[i] == null || _loose[i]) continue;
            Vector3 want = hub + Quaternion.Euler(0f, 0f, _orbit) * (_shardHome[i] - hub) * (1f + 0.06f * Mathf.Sin(Time.time * 2f + i));
            _shards[i].localPosition = Vector3.MoveTowards(_shards[i].localPosition, want, 9f * Time.deltaTime);
            // 결정은 긴 쪽이 앞(z)이다 — 바큇살처럼 바깥을 가리키게 세운다
            Vector3 spoke = _shards[i].localPosition - hub;
            if (spoke.sqrMagnitude > 0.01f) _shards[i].localRotation = Quaternion.Slerp(_shards[i].localRotation, Quaternion.LookRotation(spoke, Vector3.back), 8f * Time.deltaTime);
        }
        if (_puzzle == null && !Staggered && _shields < 2 && Health01 < (_shields == 0 ? 0.7f : 0.38f)) RaiseVeil();
        if (Shielded && _puzzle != null && _puzzle.Solved)
        {
            Shielded = false;
            Destroy(_puzzle.gameObject);
            _puzzle = null;
            Stagger(5.5f, 1.5f);
        }
    }

    protected override void Roam()
    {
        if (!Shielded) base.Roam();
    }

    private void RaiseVeil()
    {
        _shields++;
        Interrupt();
        Shielded = true;
        Rig.Act(Trance, 0.6f);
        _puzzle = SequencePuzzle.Spawn(PlanetLevel.Current, Target, _shields == 1 ? 3 : 4,
            Room.At(0.38f, 0.2f), Room.At(0.2f, 0.37f), Room.At(0.62f, 0.8f), Room.At(0.8f, 0.63f));
        GameSfx.PlayAt(Sfx.BossRoar, BodyCenter, volume: 0.6f, pitch: 1.6f);
    }

    /// <summary>장막을 걷는 퍼즐(점검용).</summary>
    public SequencePuzzle Puzzle => _puzzle;

    protected override IEnumerator Pattern(int index)
    {
        if (Shielded)
        {
            Rig.Act(Trance, 0.5f);
            yield return Footprints(3.5f, 0.6f);
            yield return Wait(4f);
            yield break;
        }
        switch (index)
        {
            case 0: yield return Gaze(); break;
            case 1: yield return Blink(); yield return Hurl(Enraged ? 7 : 5, Enraged ? 0.38f : 0.5f, Enraged ? 6 : 0); break;
            case 2: yield return IceBlades(); break;
            case 3: yield return Clap(Enraged ? 5 : 3); break;
            default: yield return Grip(2.6f); break;
        }
    }

    // ---------- 응시 ----------

    private bool Sheltered(Vector3 eye)
    {
        // 허리와 머리 어느 쪽이든 기둥에 가리면 숨은 것으로 친다
        return Blocked(eye, Target.position + Vector3.up * 1f * K) || Blocked(eye, Target.position + Vector3.up * 1.6f * K);
    }

    private bool Blocked(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        return Physics.Raycast(from, d.normalized, out var hit, d.magnitude, ~0, QueryTriggerInteraction.Ignore) && hit.collider.transform.parent != null && _pillars.Contains(hit.collider.transform.parent)
            || BehindPillar(from, to);
    }

    /// <summary>눈 자신의 몸이나 플레이어 몸이 먼저 맞았을 때를 위해, 기둥만 따로 본다.</summary>
    private bool BehindPillar(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        foreach (var p in _pillars)
            if (p.GetComponentInChildren<Collider>().Raycast(new Ray(from, d.normalized), out _, d.magnitude)) return true;
        return false;
    }

    private IEnumerator Gaze()
    {
        float warn = Enraged ? 1.9f : 2.4f, time = Enraged ? 3f : 2.4f;
        _gazing = true;
        GameSfx.PlayAt(Sfx.BossCharge, BodyCenter, volume: 0.9f, pitch: 0.55f);
        Rig.Act(Behold, 0.8f);
        for (float t = 0f; t < warn; t += Time.deltaTime)
        {
            DrawRays(0.05f + 0.2f * t / warn, 0.03f);
            PatternFx.Gather(ThirdEye, 3f, Fx, K, 140f);
            Rig.tremble = 0.3f * t / warn;
            yield return null;
        }
        GameSfx.PlayAt(Sfx.BossLaser, BodyCenter, volume: 0.9f, pitch: 0.7f);
        Shake(0.5f);
        PatternFx.Hoop(transform.position, 2f, Tint, 0.4f, 1f, K);
        PatternFx.Sparks(ThirdEye, Vector3.up, 180f, 50, 9f, Fx, K);
        float next = 0f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            DrawRays(0.75f, 0.13f);
            if (Random.value < 25f * Time.deltaTime) Frost();
            if (t >= next && !Sheltered(ThirdEye))
            {
                next = t + 0.45f;
                HitPlayer(14f, BodyCenter);
                Target.GetComponent<PlayerController>().ApplyMoveSlow(0.65f, 0.7f);
            }
            yield return null;
        }
        HideRays();
        _gazing = false;
        Rig.tremble = 0f;
        Rig.Relax(0.6f);
        yield return new WaitForSeconds(0.8f);
    }

    /// <summary>빛이 닿은 바닥 곳곳이 하얗게 언다.</summary>
    private void Frost()
    {
        Vector3 at = Room.At(Random.Range(0.05f, 0.95f), Random.Range(0.05f, 0.95f));
        if (Blocked(ThirdEye, at + Vector3.up * 0.3f * K)) return;
        PatternFx.Crack(at, 0.8f, Fx, K, 1f);
        PatternFx.Sparks(at, Vector3.up, 40f, 3, 3f, Fx, K);
    }

    /// <summary>빛줄기는 기둥에 막혀 끊긴다 — 그늘이 곧 숨을 자리다.</summary>
    private void DrawRays(float alpha, float width)
    {
        Vector3 eye = ThirdEye;
        float reach = Room.Size.x + Room.Size.z;
        for (int i = 0; i < Rays; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, 360f * i / Rays + Time.time * 4f, 0f) * Vector3.forward;
            Vector3 end = eye;
            float step = 0.4f * K;
            // 방 벽까지의 거리는 상자이므로 바로 나온다
            float tx = dir.x > 0f ? (Room.max.x - eye.x) / dir.x : dir.x < 0f ? (Room.min.x - eye.x) / dir.x : reach;
            float tz = dir.z > 0f ? (Room.max.z - eye.z) / dir.z : dir.z < 0f ? (Room.min.z - eye.z) / dir.z : reach;
            float len = Mathf.Min(tx, tz) - step * 0.5f;
            end = eye + dir * len;
            end.y = Room.min.y + 1f * K;
            Vector3 d = end - eye;
            float l = d.magnitude;
            foreach (var p in _pillars)
                if (p.GetComponentInChildren<Collider>().Raycast(new Ray(eye, d / l), out var hit, l)) { l = hit.distance; end = hit.point; }
            var r = _rays[i];
            r.enabled = true;
            r.SetPosition(0, eye);
            r.SetPosition(1, end);
            r.startWidth = width * 0.4f * K;
            r.endWidth = width * 2.2f * K;
            r.startColor = r.endColor = new Color(Tint.r, Tint.g, Tint.b, alpha);
        }
    }

    private void HideRays()
    {
        if (_rays != null) foreach (var r in _rays) if (r != null) r.enabled = false;
    }

    // ---------- 점멸 ----------

    /// <summary>서릿발 속으로 사라졌다가 나를 가운데 두고 건너편에서 나타난다.</summary>
    private IEnumerator Blink()
    {
        Echo(0.4f);
        PatternFx.Sparks(BodyCenter, Vector3.up, 120f, 18, 5f, Fx, K);
        GameSfx.PlayAt(Sfx.BossTeleport, BodyCenter, volume: 0.6f, pitch: 1.4f);
        Hidden = true;
        yield return Wait(0.3f);
        Vector3 at = Room.ClampedInside(PlayerFlat + Quaternion.Euler(0f, Random.Range(-60f, 60f), 0f) * ToPlayer * 7f * K, 1.4f * K);
        transform.position = new Vector3(at.x, transform.position.y, at.z);
        Face(PlayerFlat);
        Hidden = false;
        PatternFx.Hoop(transform.position, 1.2f, Tint, 0.22f, 0.5f, K);
        PatternFx.Debris(transform.position, Fx, K, 6, 3f);
        yield return Wait(0.2f);
    }

    // ---------- 얼음 칼날 ----------

    private IEnumerator IceBlades()
    {
        int rounds = Enraged ? 2 : 1;
        Rig.Act(Conduct, 0.4f);
        GameSfx.PlayAt(Sfx.BossCharge, BodyCenter, volume: 0.7f, pitch: 1.4f);
        yield return Wait(0.5f);
        for (int r = 0; r < rounds; r++)
        {
            for (int i = 0; i < Blades; i++)
            {
                if (_shards[i] == null) continue;
                Rig.Act(i % 2 == 0 ? Fling : FlingLeft, 0.12f, true);
                StartCoroutine(Blade(i));
                yield return Wait(Enraged ? 0.34f : 0.46f);
            }
            Rig.Act(Conduct, 0.4f);
            yield return Wait(1.7f);
        }
        Rig.Relax();
        yield return Wait(0.8f);
    }

    private static readonly Pose FlingLeft = Fling.Mirror();

    private IEnumerator Blade(int i)
    {
        const float Warn = 0.62f, Fly = 0.13f, Stay = 0.75f;
        _loose[i] = true;
        var s = _shards[i];
        // 내 둘레의 하늘로 옮겨 가 겨눈 뒤 내리꽂힌다
        Vector3 aim = Room.ClampedInside(PlayerFlat, 0.4f * K);
        Vector3 off = aim - transform.position;
        off.y = 0f;
        Vector3 perch = Room.ClampedInside(aim - Quaternion.Euler(0f, Random.Range(-70f, 70f), 0f) * off.normalized * 4.5f * K, 0.5f * K) + Vector3.up * 3.2f * K;
        Vector3 from = s.position;
        Quaternion was = s.rotation, point = Quaternion.LookRotation(aim - perch);
        Coroutine ring = StartCoroutine(Strike(aim, 1.3f, Warn + Fly, 15f));
        for (float t = 0f; t < Warn; t += Time.deltaTime)
        {
            float f = Mathf.SmoothStep(0f, 1f, t / (Warn * 0.7f));
            s.SetPositionAndRotation(Vector3.Lerp(from, perch, f), Quaternion.Slerp(was, point, f));
            PatternFx.Motes(s.position, 0.1f, 0.1f, Fx, K, 30f);
            yield return null;
        }
        PatternFx.Arc(aim, (perch - aim).normalized, ((perch - aim).normalized + Vector3.up * 0.1f).normalized, 5f, Tint, 0.2f, 0.2f, K);
        for (float t = 0f; t < 1f; t += Time.deltaTime / Fly) { s.position = Vector3.Lerp(perch, aim + Vector3.up * 0.4f * K, t); yield return null; }
        s.position = aim + Vector3.up * 0.4f * K;
        yield return ring;
        yield return Wait(Stay);
        // 박힌 자리에서 터진다
        Bullets.Ring(aim, Enraged ? 10 : 8, Random.value * 360f, 5f, Scaled(9f), Tint);
        PatternFx.Debris(aim, Fx, K, 8, 5f);
        PatternFx.Hoop(aim, 1f, Tint, 0.25f, 0.5f, K);
        GameSfx.PlayAt(Sfx.Impact, aim, volume: 0.6f, pitch: 1.3f);
        _loose[i] = false;
    }

    // ---------- 얼어붙는 발자국 ----------

    private IEnumerator Footprints(float time, float gap)
    {
        GameSfx.PlayAt(Sfx.BossTeleport, BodyCenter, volume: 0.7f, pitch: 0.6f);
        if (!Shielded) Rig.Act(Conduct, 0.5f);
        for (float t = 0f; t < time; t += gap)
        {
            Vector3 at = PlayerFlat;
            StartCoroutine(Strike(at, 1.25f, 0.8f, 15f, () => StartCoroutine(Spike(at))));
            yield return Wait(gap);
        }
        if (!Shielded) Rig.Relax();
        yield return new WaitForSeconds(1.4f);
    }

    private IEnumerator Spike(Vector3 at)
    {
        var root = Kit.Anchor("Ice", PlanetLevel.Current.root, at, Random.value * 360f);
        _ice.Add(root);
        for (int i = 0; i < 3; i++)
        {
            var c = new GameObject("Spike").transform;
            c.SetParent(root, false);
            c.localRotation = Quaternion.Euler(-90f + Random.Range(-22f, 22f), 0f, 0f) * Quaternion.Euler(0f, Random.Range(-22f, 22f), 0f);
            c.localPosition = Quaternion.Euler(0f, i * 120f, 0f) * Vector3.forward * 0.3f * K;
            PatternFx.Spike(c, 2f - i * 0.4f, 0.55f, Tint, K);
        }
        for (float t = 0f; t < 1.5f && root != null; t += Time.deltaTime)
        {
            float up = Mathf.Clamp01(t / 0.1f) * (1f - Mathf.Clamp01((t - 1f) / 0.5f));
            root.position = at + Vector3.up * Mathf.Lerp(-1.2f, 0.6f, up) * K;
            yield return null;
        }
        _ice.Remove(root);
        if (root != null) Destroy(root.gameObject);
    }

    protected override void ClearPattern()
    {
        base.ClearPattern();
        _gazing = false;
        HideRays();
        if (_loose != null) for (int i = 0; i < Blades; i++) _loose[i] = false;
        foreach (var t in _ice) if (t != null) Destroy(t.gameObject);
        _ice.Clear();
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        foreach (var p in _pillars) if (p != null) Destroy(p.gameObject);
        if (_puzzle != null) Destroy(_puzzle.gameObject);
    }
}
