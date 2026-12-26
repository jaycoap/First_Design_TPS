using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 염력을 쓰는 하수인. 손을 대지 않고 방을 무기로 삼는다 — 바닥을 뜯어 띄우고, 던지고, 맞부딪치고, 사람까지 붙잡는다.
///  투척       : 뜯어 올린 덩어리들을 등 뒤에 띄웠다가 하나씩 내 자리로 던진다
///  맞부딪치기 : 내 양옆에서 판 두 장이 일어서 서로를 향해 닫힌다 — 판과 나란한 쪽으로 빠져나온다
///  창 감옥    : 창들이 나를 에워싸고 떠서 따라다니다가, 하나씩 차례로 꿰뚫고 지나간다
///  붙잡기     : 보이지 않는 손이 나를 끌어당긴다. 구르면 끊어지고, 끊으면 큰 빈틈이 생긴다
///
/// 들린 것에는 모두 보스의 손에서 나온 힘줄이 이어진다. 무엇이 언제 날아올지는 그 줄과 바닥의 예고로 읽는다.
/// </summary>
public abstract class PsychicBoss : HumanBoss
{
    /// <summary>뜯어 올린 바닥의 재질(Floor_*).</summary>
    protected abstract string Ground { get; }
    protected abstract Pose Lift { get; }
    protected abstract Pose Throw { get; }
    protected abstract Pose Clutch { get; }

    protected class Held
    {
        public Transform t;
        public LineRenderer tether;
        public Vector3 spin;      // 떠 있는 동안 도는 빠르기(도/초)
        public float size;
        public bool right;
    }

    private readonly List<Held> _held = new List<Held>();
    private Transform[] _hands;
    private LineRenderer[] _grip;
    /// <summary>염력에 붙잡혀 끌려가는 중.</summary>
    protected bool Gripping { get; private set; }

    public override string Hint(bool ko) => Gripping ? (ko ? "염력에 붙잡혔다 — 움직이며 Shift로 굴러서 끊어라!" : "Caught in its grip — move and roll with Shift to break free!") : null;

    protected Vector3 Hand(bool right)
    {
        _hands ??= Model.Parts("Hand_L", "Hand_R");
        var h = _hands[right ? 1 : 0];
        return h != null ? h.position : BodyCenter;
    }

    protected override void Animate()
    {
        base.Animate();
        foreach (var h in _held)
        {
            if (h.t == null) continue;
            h.t.Rotate(h.spin * Time.deltaTime, Space.World);
            PatternFx.Motes(h.t.position - Vector3.up * h.size * 0.5f * K, h.size * 0.6f, h.size, Fx, K, 16f);
            Cord(h.tether, Hand(h.right), h.t.position, 0.5f, h.size * 5f);
        }
    }

    /// <summary>손과 물건을 잇는 힘줄: 가운데가 부풀어 떨린다.</summary>
    private void Cord(LineRenderer lr, Vector3 a, Vector3 b, float alpha, float phase)
    {
        if (lr == null) return;
        lr.enabled = true;
        Vector3 side = Vector3.Cross(b - a, Vector3.up).normalized;
        int n = lr.positionCount;
        for (int i = 0; i < n; i++)
        {
            float f = i / (n - 1f), bow = Mathf.Sin(f * Mathf.PI);
            lr.SetPosition(i, Vector3.Lerp(a, b, f) + (side * Mathf.Sin(Time.time * 9f + phase + f * 8f) + Vector3.up * 1.6f) * bow * 0.18f * K);
        }
        Color c = Tint;
        c.a = alpha * (0.7f + 0.3f * Mathf.Sin(Time.time * 17f + phase));
        lr.startColor = lr.endColor = c;
    }

    private Held Take(Transform t, float size, bool right)
    {
        var h = new Held { t = t, size = size, right = right, tether = Kit.Line(transform, "Tether", 0.07f * K, Tint, 14) };
        h.tether.enabled = false;
        _held.Add(h);
        return h;
    }

    protected void Drop(Held h, bool shatter)
    {
        _held.Remove(h);
        if (h.tether != null) Destroy(h.tether.gameObject);
        if (h.t == null) return;
        if (shatter) PatternFx.Debris(h.t.position, Fx, K, Mathf.RoundToInt(6f + 5f * h.size), 4.5f);
        Destroy(h.t.gameObject);
    }

    private Transform Chunk(Vector3 at, float size, Vector3 shape)
    {
        var t = Kit.Anchor("Lifted", transform.parent, at, Random.value * 360f);
        PatternFx.Boulder(t, size, shape, Resources.Load<Material>("Planets/Materials/" + Ground), Tint, K);
        return t;
    }

    /// <summary>바닥에서 덩어리 하나를 뜯어낸다.</summary>
    private Held Rip(Vector3 at, float size, Vector3 shape, bool right)
    {
        at.y = Room.min.y;
        PatternFx.Crack(at, size * 0.9f, Fx, K, 1.6f);
        PatternFx.Debris(at, Fx, K, 5, 3.5f);
        PatternFx.DustRing(at, size * 0.8f, Fx, K, 5);
        GameSfx.PlayAt(Sfx.Impact, at, volume: 0.5f, pitch: 0.6f);
        return Take(Chunk(at + Vector3.down * size * 0.4f * K, size, shape), size, right);
    }

    /// <summary>h를 spot()이 가리키는 자리까지 띄우고, until이 참이 될 때까지 거기서 맴돌게 한다.</summary>
    private IEnumerator Float(Held h, System.Func<Vector3> spot, System.Func<bool> until, float rise = 0.7f)
    {
        Vector3 from = h.t.position;
        for (float t = 0f; !until() && h.t != null; t += Time.deltaTime)
        {
            float f = Mathf.SmoothStep(0f, 1f, t / rise);
            h.t.position = Vector3.Lerp(from, spot() + Vector3.up * Mathf.Sin(Time.time * 2.4f + h.size * 9f) * 0.12f * K, f);
            yield return null;
        }
    }

    // ---------- 투척 ----------

    protected IEnumerator Hurl(int count, float gap, int splinters)
    {
        Rig.Act(Lift, 0.45f);
        GameSfx.PlayAt(Sfx.BossCharge, BodyCenter, volume: 0.7f, pitch: 0.8f);
        Shake(0.25f);
        var go = new bool[count];
        var load = new List<Held>();
        float ceiling = Mathf.Min(4.4f, Room.height / K - 1f);
        for (int i = 0; i < count; i++)
        {
            float a = Mathf.Lerp(-75f, 75f, count == 1 ? 0.5f : i / (count - 1f));
            Vector3 dir = Quaternion.Euler(0f, a, 0f) * -transform.forward;
            var h = Rip(Room.ClampedInside(transform.position + dir * 2.6f * K, 0.7f * K), Random.Range(0.85f, 1.2f), new Vector3(1f, 0.85f, 1.1f), a < 0f);
            h.spin = Random.onUnitSphere * 50f;
            load.Add(h);
            int me = i;
            StartCoroutine(Float(h, () =>
            {
                Vector3 p = transform.position + Quaternion.Euler(0f, a, 0f) * -transform.forward * 1.7f * K + transform.right * Mathf.Sin(a * Mathf.Deg2Rad) * -1.2f * K;
                p = Room.ClampedInside(p, 0.6f * K);
                p.y = Room.min.y + (ceiling - Mathf.Abs(a) * 0.016f) * K;
                return p;
            }, () => go[me]));
            yield return Wait(0.09f);
        }
        yield return Wait(0.6f);
        for (int i = 0; i < count; i++)
        {
            int pick = i % 2 == 0 ? i / 2 : count - 1 - i / 2;   // 양 끝에서 번갈아
            Rig.Act(load[pick].right ? Throw : ThrowLeft, 0.12f, true);
            go[pick] = true;
            StartCoroutine(Toss(load[pick], splinters));
            yield return Wait(gap);
        }
        Rig.Relax(0.5f);
        yield return Wait(1.6f);
    }

    private Pose _throwLeft;
    protected Pose ThrowLeft => _throwLeft ??= Throw.Mirror();

    private IEnumerator Toss(Held h, int splinters)
    {
        const float Wind = 0.5f, Fly = 0.24f;
        Vector3 aim = Room.ClampedInside(PlayerFlat, 0.5f * K), from = h.t.position, back = (from - aim).normalized * 0.6f * K;
        Coroutine ring = StartCoroutine(Strike(aim, 1.45f, Wind + Fly, 16f, () => Shake(0.35f)));
        h.spin *= 5f;
        for (float t = 0f; t < Wind; t += Time.deltaTime)
        {
            h.t.position = from + back * Mathf.SmoothStep(0f, 1f, t / Wind) + Random.insideUnitSphere * 0.04f * K;
            yield return null;
        }
        GameSfx.PlayAt(Sfx.BossSwing, h.t.position, volume: 0.7f, pitch: 0.7f);
        Vector3 start = h.t.position;
        PatternFx.Sparks(start, aim - start, 20f, 10, 9f, Fx, K);
        for (float t = 0f; t < 1f; t += Time.deltaTime / Fly) { h.t.position = Vector3.Lerp(start, aim + Vector3.up * 0.3f * K, t * t); yield return null; }
        Drop(h, true);
        if (splinters > 0) Bullets.Ring(aim, splinters, Random.value * 360f, 5f, Scaled(8f), Tint);
        yield return ring;
    }

    // ---------- 맞부딪치기 ----------

    protected IEnumerator Clap(int count)
    {
        for (int i = 0; i < count; i++)
        {
            Rig.Act(Lift, 0.25f);
            StartCoroutine(Slabs(i));
            yield return Wait(0.85f);
            Rig.Act(Clutch, 0.14f, true);
            yield return Wait(Enraged ? 0.15f : 0.4f);
        }
        yield return Wait(0.5f);
        Rig.Relax(0.5f);
        yield return Wait(1.1f);
    }

    private IEnumerator Slabs(int turn)
    {
        // 언제나 화면의 좌우에서 닫힌다 — 앞뒤로 세우면 판이 시야를 통째로 덮는다
        var cam = Camera.main;
        float yaw = (cam != null ? cam.transform.eulerAngles.y : YawTo(transform.position, PlayerFlat)) + 90f + (turn % 2 == 0 ? 1f : -1f) * Random.Range(8f, 30f);
        const float Warn = 1.05f, Shut = 0.13f;
        Vector3 axis = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, mid = Room.ClampedInside(PlayerFlat, 1.6f * K);
        var pair = new Held[2];
        var at = new Vector3[2];
        for (int s = 0; s < 2; s++)
        {
            Vector3 dir = axis * (s == 0 ? 1f : -1f);
            at[s] = Clip(mid, dir, 3.4f, 0.4f);
            pair[s] = Rip(at[s], 1.3f, new Vector3(1.55f, 1.6f, 0.42f), s == 0);
            pair[s].t.rotation = Quaternion.LookRotation(dir);
        }
        Coroutine lane = StartCoroutine(LaneStrike(at[0], at[1], 1.15f, Warn, 20f));
        Vector3 up = Vector3.up * 1.3f * K;
        for (float t = 0f; t < Warn - Shut; t += Time.deltaTime)
        {
            float f = Mathf.SmoothStep(0f, 1f, t / 0.45f), pull = Mathf.SmoothStep(0f, 1f, (t - 0.5f) / 0.35f) * 0.5f;
            for (int s = 0; s < 2; s++)
                pair[s].t.position = at[s] + up * Mathf.Lerp(-0.8f, 1f, f) + axis * (s == 0 ? pull : -pull) * K + Random.insideUnitSphere * 0.03f * K;
            yield return null;
        }
        Vector3 a = pair[0].t.position, b = pair[1].t.position;
        Vector3 centre = (at[0] + at[1]) * 0.5f + up;
        for (float t = 0f; t < 1f; t += Time.deltaTime / Shut)
        {
            pair[0].t.position = Vector3.Lerp(a, centre + axis * 0.3f * K, t * t);
            pair[1].t.position = Vector3.Lerp(b, centre - axis * 0.3f * K, t * t);
            yield return null;
        }
        yield return lane;
        Shake(0.5f);
        GameSfx.PlayAt(Sfx.MeteorImpact, centre, volume: 0.7f, pitch: 0.75f);
        PatternFx.Sparks(centre, Vector3.up, 180f, 34, 9f, Fx, K);
        PatternFx.Slam(centre - up, 1.5f, Fx, K);
        Drop(pair[0], true);
        Drop(pair[1], true);
    }

    // ---------- 창 감옥 ----------

    protected IEnumerator SpearCage(int count, float gap)
    {
        Rig.Act(Lift, 0.4f);
        GameSfx.PlayAt(Sfx.BossTeleport, BodyCenter, volume: 0.7f, pitch: 0.8f);
        var spears = new Held[count];
        var go = new bool[count];
        float turn = Random.value * 360f, born = Time.time;
        for (int i = 0; i < count; i++)
        {
            float a = turn + 360f * i / count;
            var t = Kit.Anchor("Spear", transform.parent, Room.ClampedInside(PlayerFlat + Quaternion.Euler(0f, a, 0f) * Vector3.forward * 4.4f * K, 0.3f * K));
            PatternFx.Spike(t, 1.9f, 0.3f, Tint, K);
            PatternFx.Sparks(t.position, Vector3.up, 40f, 5, 4f, Fx, K);
            var h = spears[i] = Take(t, 0.5f, i % 2 == 0);
            int me = i;
            StartCoroutine(Float(h, () =>
            {
                // 나를 따라다니며 천천히 돈다
                Vector3 p = Room.ClampedInside(PlayerFlat + Quaternion.Euler(0f, a + (Time.time - born) * 14f, 0f) * Vector3.forward * 4.4f * K, 0.3f * K) + Vector3.up * 1.3f * K;
                Vector3 to = Target.position + Vector3.up * K - h.t.position;
                if (to.sqrMagnitude > 1e-6f) h.t.rotation = Quaternion.Slerp(h.t.rotation, Quaternion.LookRotation(to), 10f * Time.deltaTime);
                return p;
            }, () => go[me], 0.5f));
        }
        yield return Wait(1f);
        int step = count % 3 == 0 ? count / 2 + 1 : 3;   // 이웃한 창이 잇달아 오지 않게 건너뛴다
        while (Gcd(step, count) != 1) step++;
        for (int i = 0; i < count; i++)
        {
            int pick = i * step % count;
            Rig.Act(spears[pick].right ? Throw : ThrowLeft, 0.12f, true);
            go[pick] = true;
            StartCoroutine(Pierce(spears[pick]));
            yield return Wait(gap);
        }
        yield return Wait(0.9f);
        Rig.Relax(0.5f);
        yield return Wait(1f);
    }

    private static int Gcd(int a, int b) => b == 0 ? a : Gcd(b, a % b);

    private IEnumerator Pierce(Held h)
    {
        const float Warn = 0.55f, Fly = 0.14f;
        Vector3 from = h.t.position;
        Vector3 floor = new Vector3(from.x, Room.min.y, from.z), dir = PlayerFlat - floor;
        dir.y = 0f;
        dir = dir.sqrMagnitude > 1e-7f ? dir.normalized : Vector3.forward;
        Vector3 end = Clip(floor, dir, Vector3.Distance(floor, PlayerFlat) / K + 3.2f);
        Coroutine lane = StartCoroutine(LaneStrike(floor, end, 0.5f, Warn, 13f));
        Quaternion q = Quaternion.LookRotation(dir);
        for (float t = 0f; t < Warn; t += Time.deltaTime)
        {
            h.t.SetPositionAndRotation(from + Vector3.down * 0.3f * K * (t / Warn) - dir * 0.7f * K * Mathf.SmoothStep(0f, 1f, t / Warn), Quaternion.Slerp(h.t.rotation, q, 14f * Time.deltaTime));
            yield return null;
        }
        yield return lane;
        GameSfx.PlayAt(Sfx.BossSwing, h.t.position, volume: 0.5f, pitch: 1.6f);
        Vector3 a = h.t.position, b = end + Vector3.up * 0.9f * K;
        PatternFx.Scar(floor, end, Tint, 0.35f, 0.7f, K);
        for (float t = 0f; t < 1f; t += Time.deltaTime / Fly) { h.t.position = Vector3.Lerp(a, b, t); yield return null; }
        PatternFx.Sparks(b, -dir, 60f, 12, 6f, Fx, K);
        Drop(h, true);
    }

    // ---------- 붙잡기 ----------

    /// <summary>끌어당기는 힘은 달리면 겨우 이긴다. 끝까지 버티거나, 굴러서 끊는다.</summary>
    protected IEnumerator Grip(float time)
    {
        const float Reach = 3.4f, Pull = 3.6f;
        var cc = Target.GetComponent<CharacterController>();
        var player = Target.GetComponent<PlayerController>();
        Rig.Act(Clutch, 0.3f, true);
        GameSfx.PlayAt(Sfx.BossCharge, BodyCenter, volume: 0.9f, pitch: 0.6f);
        if (_grip == null)
        {
            _grip = new LineRenderer[3];
            for (int i = 0; i < 3; i++) _grip[i] = Kit.Line(transform, "Grip" + i, 0.1f * K, Tint, 18);
        }
        // 손이 뻗어 오는 동안은 아직 붙잡히지 않았다
        for (float t = 0f; t < 0.55f; t += Time.deltaTime)
        {
            Cords(Vector3.Lerp(Hand(true), Target.position + Vector3.up * K, t / 0.55f), 0.35f);
            PatternFx.Gather(Hand(true), 1.6f, Fx, K, 90f);
            yield return null;
        }
        Gripping = true;
        Rig.tremble = 0.35f;
        bool broken = false;
        Coroutine burst = StartCoroutine(Strike(transform.position, Reach, time, 26f, () => Shake(0.7f)));
        float next = 0f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            if (player.IsInvulnerable) { broken = true; break; }
            if (PlayerStats.Down) break;
            Vector3 to = transform.position - Target.position;
            to.y = 0f;
            if (cc.enabled && to.magnitude > 1.1f * K) cc.Move(to.normalized * Pull * Mathf.Clamp01(t / 0.3f) * K * Time.deltaTime);
            Cords(Target.position + Vector3.up * K, 0.9f);
            PatternFx.Motes(Target.position, 0.5f, 1.8f, Fx, K, 50f);
            PatternFx.Gather(BodyCenter, 3f, Fx, K, 90f);
            if (t >= next)
            {
                next += 0.4f;
                PatternFx.Hoop(PlayerFlat, 0.8f, Tint, 0.18f, 0.4f, K);
                PatternFx.Puff(PlayerFlat, Fx, K, 2, 0.8f);
            }
            yield return null;
        }
        HideGrip();
        if (!broken)
        {
            yield return burst;
            Rig.Relax(0.4f);
            yield return Wait(1.2f);
            yield break;
        }
        // 힘이 되튀어 비틀거린다
        PatternFx.Sparks(Target.position + Vector3.up * K, Vector3.up, 180f, 30, 8f, Fx, K);
        GameSfx.PlayAt(Sfx.CritImpact, Target.position, volume: 0.8f, pitch: 0.9f);
        Stagger(2.2f, 1.25f);
    }

    private void Cords(Vector3 to, float alpha)
    {
        for (int i = 0; i < 3; i++) Cord(_grip[i], i == 1 ? Hand(false) : Hand(true), to + Random.insideUnitSphere * 0.05f * K, alpha, i * 2.1f);
    }

    private void HideGrip()
    {
        Gripping = false;
        Rig.tremble = 0f;
        if (_grip != null) foreach (var g in _grip) if (g != null) g.enabled = false;
    }

    protected override void ClearPattern()
    {
        base.ClearPattern();
        if (Rig != null) HideGrip();
        while (_held.Count > 0) Drop(_held[_held.Count - 1], false);
    }
}
