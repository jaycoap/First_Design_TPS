using System.Collections;
using UnityEngine;

/// <summary>
/// VERDIA-3의 하수인 — 가시 여왕. 사람의 모습을 본떠 자란 날렵한 여전사. 온실의 흙과 가시를 염력으로 부리며 싸운다.
///  가시 질주   : 몸을 낮췄다가 띠를 따라 순식간에 베고 지나간다. 연달아 방향을 바꾸며 들어온다
///  급강하      : 뛰어올라 내 자리를 짚은 뒤 내리꽂힌다. 떨어진 곳에서 뿌리가 사방으로 솟는다
///  채찍 춤     : 두 갈래 채찍을 펼쳐 돌며 다가온다 — 굴러서 통과하거나 닿지 않는 거리로 물러난다
///  창 감옥 · 투척 · 맞부딪치기 : 염력(<see cref="PsychicBoss"/>)
///  고비 — 심장 보호막 : 쌍둥이 꽃봉오리가 여왕을 지킨다. 협공(G)으로 둘을 함께 쳐야 걷힌다
/// </summary>
public class ThornMatriarch : PsychicBoss
{
    public override string Title => "THORN MATRIARCH";
    protected override float MaxHealth => 2700f;
    protected override Color Tint => new Color(0.5f, 1f, 0.3f);
    protected override PatternFx.Theme Fx => PatternFx.Thorn;
    public override Sfx Cry => Sfx.MatriarchCry;
    protected override Sfx HitSound => Sfx.HitFlesh;
    protected override Sfx GroundSound => Sfx.ThornGrow;
    protected override int PatternCount => 6;
    protected override string ModelPath => "Planets/boss_verdia";
    protected override float Radius => 0.5f;
    protected override float Height => 2.6f;
    protected override float Range => 6f;
    protected override float WalkSpeed => 3.4f;
    protected override float TurnRate => 320f;
    protected override BodyPart.Build Build => new BodyPart.Build { belly = 0.23f, chest = 0.25f, arm = 0.13f, foreArm = 0.13f, leg = 0.15f, head = 0.21f, headAt = new Vector3(0f, 0.2f, 0f) };
    protected override bool Suits(int index) => index != 2 || Dist < 11f;
    protected override string Ground => "Floor_verdia";
    protected override Pose Lift => Bloom;
    protected override Pose Throw => Command;
    protected override Pose Clutch => Shut;

    private const float WhipReach = 8.5f;

    private Transform[] _hair;
    private Quaternion[] _hairRest;
    private LineRenderer[] _whips;
    private TwinCrystal _bulbs;
    private int _shieldsUsed;

    private static readonly Pose
        Crouch = new Pose().Hips(34f).Back(22f, -28f).Head(-38f, 22f).ArmR(48f, 24f, 62f).ArmL(-46f, 6f, 78f).LegL(-88f, 92f, 8f).LegR(6f, 66f, 6f),
        Slash = new Pose().Hips(40f).Back(12f, 34f).Head(-40f, -26f).ArmR(-88f, 6f, 6f, 48f).ArmL(58f, 26f, 16f).LegL(-52f, 34f).LegR(46f, 22f),
        Rise = new Pose().Hips(-14f).Back(-24f).Head(26f).Arms(-168f, 14f, 24f).LegL(-58f, 96f).LegR(-8f, 58f),
        Plunge = new Pose().Hips(58f).Back(18f).Head(-34f).Arms(-150f, 6f, 8f).LegL(18f, 34f).LegR(34f, 62f),
        Landing = new Pose().Hips(30f).Back(26f, 10f).Head(-26f).ArmR(-62f, 10f, 4f).ArmL(44f, 46f, 20f).LegL(-104f, 118f, 14f).LegR(-34f, 104f, 16f),
        Spread = new Pose().Back(-8f).Head(-6f).Arms(-6f, 84f, 10f).Walking(),
        Command = new Pose().Hips(6f, -14f).Back(10f, -24f).Head(-6f, 28f).ArmR(-84f, -4f, 6f).ArmL(18f, 30f, 40f).LegL(-26f, 22f, 6f).LegR(18f, 16f, 6f),
        Shut = new Pose().Hips(8f).Back(16f).Head(-14f).Arms(-84f, 2f, 16f).LegL(-28f, 34f, 8f).LegR(16f, 24f, 8f),
        Bloom = new Pose().Back(-20f).Head(-22f).Arms(-74f, 58f, 34f),
        Prayer = new Pose().Hips(10f).Back(18f).Head(22f).ArmR(-52f, 4f, 30f).ArmL(-40f, 10f, 72f, 30f).LegL(-94f, 94f, 6f).LegR(-2f, 88f, 6f);

    protected override void SetUpRig(HumanRig rig)
    {
        rig.runSpeed = 5f;
        rig.stance = new Pose().Hips(0f, 14f).Back(3f, -6f).Head(-2f, -8f).ArmL(-10f, 16f, 34f).ArmR(12f, 18f, 26f).LegL(-10f, 10f, 3f).LegR(8f, 8f, 4f);
        _hair = Model.Parts("Vine_0", "Vine_1", "Vine_2", "Vine_3", "Vine_4", "Vine_5");
        _hairRest = new Quaternion[6];
        for (int i = 0; i < 6; i++) if (_hair[i] != null) _hairRest[i] = _hair[i].localRotation;
        _whips = new LineRenderer[2];
        for (int i = 0; i < 2; i++)
        {
            _whips[i] = Kit.Line(transform, "Whip" + i, 0.4f * K, Tint, 18);
            _whips[i].enabled = false;
        }
        foreach (var hand in Model.Parts("Hand_L", "Hand_R")) if (hand != null) AddTrail(hand, Vector3.down * 0.12f, 0.26f);
    }

    public override string Hint(bool ko) => !Shielded ? base.Hint(ko)
        : ko ? "이어진 두 꽃봉오리가 보호막을 만들고 있습니다. 과거의 관리자님과 함께 부수십시오." : "Two linked bulbs feed that shield. Break them together with your past self.";

    protected override void Dying(float u)
    {
        base.Dying(u);
        SwayHair();
    }

    /// <summary>덩굴 머리카락: 숨 쉬듯 흔들리고, 고개를 숙여도 등 뒤로 늘어진다.</summary>
    private void SwayHair()
    {
        Vector3 face = Quaternion.Inverse(transform.rotation) * (Rig.Joint(HumanRig.Head).rotation * Vector3.forward);
        float bow = Mathf.Atan2(-face.y, face.z) * Mathf.Rad2Deg;
        for (int i = 0; i < 6; i++)
            if (_hair[i] != null)
                _hair[i].localRotation = _hairRest[i] * Quaternion.Euler(-bow * 0.7f + 5f * Mathf.Sin(Time.time * 1.6f + i * 1.1f), 0f, 6f * Mathf.Sin(Time.time * 1.2f + i * 0.9f));
    }

    protected override void Animate()
    {
        base.Animate();
        PatternFx.Motes(transform.position, 1.3f, 2.8f, Fx, K, Shielded ? 26f : 9f);
        SwayHair();

        // 고비: 체력이 2/3, 1/3이 되면 한 번씩 몸을 감싼다
        if (_bulbs == null && !Staggered && _shieldsUsed < 2 && Health01 < (_shieldsUsed == 0 ? 0.68f : 0.34f)) RaiseShield();
        if (Shielded && _bulbs != null && _bulbs.PairSolved)
        {
            Shielded = false;
            _bulbs.DestroyPair();
            _bulbs = null;
            Stagger(5f, 1.5f);
        }
    }

    protected override void Roam()
    {
        if (!Shielded) base.Roam();
    }

    protected override float ShieldRadius => 1.9f;

    private void RaiseShield()
    {
        Interrupt();
        _shieldsUsed++;
        Shielded = true;
        Rig.Act(Prayer, 0.6f);
        // 방 가장자리에서 웅크리면 꽃봉오리를 벌려 놓을 자리가 없다
        StartCoroutine(Leap(Vector3.Lerp(transform.position, Room.Center, 0.6f), 1.5f, 0.6f));
        // 플레이어가 선 자리에서 좌우로 벌려, 둘이 한눈에 들어오게 한다
        Vector3 to = Vector3.Lerp(transform.position, Room.Center, 0.6f) - PlayerFlat;
        Vector3 dir = to.sqrMagnitude > 1e-6f ? to.normalized : Vector3.forward, side = Vector3.Cross(Vector3.up, dir);
        Vector3 mid = Room.ClampedInside(Vector3.Lerp(transform.position, Room.Center, 0.6f) - dir * 3.2f * K, 5f * K);
        Vector3 a = Room.ClampedInside(mid + side * 4.4f * K, 1.4f * K), b = Room.ClampedInside(mid - side * 4.4f * K, 1.4f * K);
        a.y = b.y = Room.min.y;
        _bulbs = TwinCrystal.SpawnPair(a, b, Unit);
        var stats = Target.GetComponent<PlayerStats>();
        if (stats.TimeForce < 60f) stats.AddTimeForce(60f - stats.TimeForce);
        GameSfx.PlayAt(Sfx.MatriarchCry, BodyCenter);
    }

    protected override IEnumerator Pattern(int index)
    {
        // 보호막 중에는 협공에 집중할 수 있게 뿌리만 느리게 낸다
        if (Shielded)
        {
            Rig.Act(Prayer, 0.5f);
            yield return Roots(transform.position, 2, 6, 1.5f);
            yield return Wait(2f);
            yield break;
        }
        switch (index)
        {
            case 0: yield return ThornRush(); break;
            case 1: yield return Dive(); break;
            case 2: yield return WhipDance(); break;
            case 3: yield return Hurl(Enraged ? 6 : 4, Enraged ? 0.42f : 0.55f, 0); break;
            case 4: yield return Clap(Enraged ? 4 : 3); break;
            default: yield return SpearCage(Enraged ? 11 : 8, Enraged ? 0.26f : 0.36f); break;
        }
    }

    // ---------- 가시 질주 ----------

    private IEnumerator ThornRush()
    {
        int n = Enraged ? 5 : 3;
        for (int i = 0; i < n; i++)
        {
            Rig.Act(i % 2 == 0 ? Crouch : CrouchLeft, i == 0 ? 0.45f : 0.22f);
            if (i == 0)
            {
                Rig.tremble = 0.4f;
                GameSfx.PlayAt(Sfx.ThornHiss, BodyCenter);
                for (float t = 0f; t < 0.35f; t += Time.deltaTime) { PatternFx.Gather(BodyCenter, 1.8f, Fx, K, 90f); yield return null; }
                Rig.tremble = 0f;
            }
            Vector3 from = transform.position, dir = ToPlayer;
            // 언제나 나를 지나쳐 등 뒤까지 간다
            Vector3 to = Clip(from, dir, Mathf.Max(6f, Dist + 3.5f), 0.9f);
            Locked = true;
            Face(to);
            yield return LaneStrike(from, to, 0.8f, i == 0 ? 0.62f : Enraged ? 0.42f : 0.5f, 17f, () => Echo(0.45f));
            Rig.Act(i % 2 == 0 ? Slash : SlashLeft, 0.09f, true);
            Trails(true);
            GameSfx.PlayAt(Sfx.VineSlash, BodyCenter);
            float len = Vector3.Distance(from, to) / K;
            // 벤 자리: 바닥에 긴 자국이 남고, 몸을 돌며 초승달이 따라간다
            PatternFx.Scar(from, to, Tint, 0.7f, 0.9f, K);
            PatternFx.Puff(from, Fx, K, 5, 1.2f);
            Vector3 across = Vector3.Cross(Vector3.up, dir) * (i % 2 == 0 ? 1f : -1f);
            Coroutine run = StartCoroutine(Dash(to, 0.17f));
            for (int e = 0; e < 3; e++) { yield return Wait(0.05f); Echo(0.3f, 0.7f); }
            yield return run;
            PatternFx.Arc(BodyCenter, (across + dir * 0.2f + Vector3.up * 0.35f).normalized, (-across + dir * 0.5f - Vector3.up * 0.3f).normalized, 2f, Tint, 0.5f, 0.28f, K);
            PatternFx.Sparks(to + Vector3.up * 0.5f * K, dir, 30f, 14, 9f, Fx, K);
            Trails(false);
            if (Enraged)
                for (float gone = 1.5f; gone < len; gone += 1.9f)
                    for (int side = -1; side <= 1; side += 2)   // 지나온 길에 남은 가시가 양옆으로 튄다
                        Bullets.Fire(new BulletField.Bullet
                        {
                            origin = from + dir * gone * K, dir = dir, speed = 0.01f, stopAt = 0.05f, hold = 0.45f,
                            dir2 = Vector3.Cross(Vector3.up, dir) * side, speed2 = 6f, life = 3f, damage = Scaled(9f), color = Tint, radius = 0.18f,
                        });
            Locked = false;
            yield return Wait(Enraged ? 0.1f : 0.18f);
        }
        Rig.Act(Landing, 0.25f);
        yield return Wait(0.9f);   // 마지막 베기 뒤가 가장 큰 빈틈
        Rig.Relax();
    }

    private static readonly Pose CrouchLeft = Crouch.Mirror(), SlashLeft = Slash.Mirror();

    // ---------- 급강하 ----------

    private IEnumerator Dive()
    {
        int n = Enraged ? 3 : 2;
        for (int i = 0; i < n; i++)
        {
            Rig.Act(Landing, 0.25f);
            yield return Wait(0.3f);
            Rig.Act(Rise, 0.2f, true);
            Trails(true);
            Echo(0.4f);
            PatternFx.DustRing(transform.position, 1.6f, Fx, K, 10);
            GameSfx.PlayAt(Sfx.VineCrack, BodyCenter);
            float top = Mathf.Min(4.2f, Headroom);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.32f) { Air = top * (1f - (1f - t) * (1f - t)); yield return null; }
            Air = top;
            Vector3 aim = PlayerFlat;
            Vector3 from = transform.position;
            Coroutine ring = StartCoroutine(Strike(aim, 2.1f, 0.78f, 22f, () => Shake(0.55f)));
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.6f)
            {
                transform.position = Vector3.Lerp(from, Room.ClampedInside(new Vector3(aim.x, from.y, aim.z), 0.9f * K), Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            Rig.Act(Plunge, 0.12f, true);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.18f) { Air = top * (1f - t * t); yield return null; }
            Air = 0f;
            yield return ring;
            Rig.Act(Landing, 0.1f, true);
            Trails(false);
            StartCoroutine(Roots(transform.position, 1, Enraged ? 9 : 7, 0.7f));
            if (Enraged) Bullets.Ring(transform.position, 14, Random.value * 360f, 5f, Scaled(9f), Tint);
            yield return Wait(i == n - 1 ? 1.2f : 0.85f);
        }
        Rig.Relax();
    }

    // ---------- 뿌리 ----------

    private IEnumerator Roots(Vector3 from, int waves, int lanes, float delay)
    {
        float yaw = YawTo(from, PlayerFlat);
        float reach = Mathf.Max(Room.Size.x, Room.Size.z) / K;
        for (int w = 0; w < waves; w++)
        {
            for (int i = 0; i < lanes; i++)
            {
                float a = yaw + (i + (w % 2) * 0.5f) * 360f / lanes;
                Vector3 dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                Vector3 end = Clip(from, dir, reach);
                StartCoroutine(LaneStrike(from + dir * 1.1f * K, end, 0.75f, delay, 18f, () => Thorns(from, dir, end)));
            }
            yield return new WaitForSeconds(delay * 0.55f);
            GameSfx.PlayAt(Sfx.ThornHiss, BodyCenter, volume: 0.7f, pitch: 0.8f);
            yield return new WaitForSeconds(delay * 0.45f + 0.15f);
            Shake(0.35f);
        }
        yield return new WaitForSeconds(0.4f);
    }

    /// <summary>띠를 따라 가시가 잠깐 솟았다 꺼진다.</summary>
    private void Thorns(Vector3 from, Vector3 dir, Vector3 end)
    {
        float len = Vector3.Distance(from, end) / K;
        PatternFx.Scar(from + dir * K, end, Tint, 0.45f, 1.1f, K);
        for (float d = 2f; d < len; d += 2.1f)
            StartCoroutine(Thorn(from + dir * d * K));
        GameSfx.PlayAt(Sfx.ThornGrow, end);
    }

    private IEnumerator Thorn(Vector3 at)
    {
        var t = Kit.Anchor("Thorn", transform.parent, at, Random.value * 360f);
        _thorns.Add(t);
        PatternFx.Debris(at, Fx, K, 2, 3.5f);
        PatternFx.Puff(at, Fx, K, 1);
        var box = new GameObject("Spike").transform;
        box.SetParent(t, false);
        box.localRotation = Quaternion.Euler(-90f + Random.Range(-18f, 18f), 0f, 0f);
        PatternFx.Spike(box, 2.2f, 0.62f, Tint, K);
        for (float a = 0f; a < 0.55f; a += Time.deltaTime)
        {
            float up = Mathf.Clamp01(a / 0.08f) * (1f - Mathf.Clamp01((a - 0.25f) / 0.3f));
            box.localPosition = Vector3.up * Mathf.Lerp(-1f, 0.8f, up) * K;
            yield return null;
        }
        _thorns.Remove(t);
        Destroy(t.gameObject);
    }

    private readonly System.Collections.Generic.List<Transform> _thorns = new System.Collections.Generic.List<Transform>();

    // ---------- 채찍 춤 ----------

    private IEnumerator WhipDance()
    {
        const float Warn = 0.9f;
        float sign = Random.value < 0.5f ? -1f : 1f, yaw = YawTo(transform.position, PlayerFlat) + 90f;
        float total = Enraged ? 900f : 660f, speed = 0f, turned = 0f, nextHit = 0f;
        GameSfx.PlayAt(Sfx.MatriarchCry, BodyCenter, volume: 0.7f, pitch: 1.15f);
        Rig.Act(Spread, 0.5f);
        Locked = true;
        float face = transform.eulerAngles.y;
        var hands = Model.Parts("Hand_R", "Hand_L");
        for (float t = 0f; turned < total; t += Time.deltaTime)
        {
            bool live = t > Warn;
            if (live) speed = Mathf.MoveTowards(speed, Enraged ? 190f : 155f, 150f * Time.deltaTime);
            float step = speed * Time.deltaTime;
            turned += step;
            yaw += step * sign;
            // 양팔이 채찍과 같은 방향을 가리키도록 몸이 함께 돈다
            Rig.spin = yaw - 90f - face;
            if (live) Step(ToPlayer * (Dist > 1.5f ? 1.9f : 0f) * Time.deltaTime);
            for (int v = 0; v < 2; v++)
            {
                Vector3 dir = Quaternion.Euler(0f, yaw + v * 180f, 0f) * Vector3.forward, side = Vector3.Cross(Vector3.up, dir);
                Vector3 end = Clip(transform.position, dir, WhipReach), hand = hands[v] != null ? hands[v].position : BodyCenter;
                var whip = _whips[v];
                whip.enabled = true;
                whip.startWidth = (live ? 0.24f : 0.08f) * K;
                whip.endWidth = (live ? 0.5f : 0.08f) * K;
                whip.startColor = whip.endColor = new Color(Tint.r, Tint.g, Tint.b, live ? 1f : 0.45f);
                for (int i = 0; i < 18; i++)
                {
                    float f = i / 17f;
                    // 손에서 나와 바닥을 쓸고, 끝으로 갈수록 뒤처지며 휜다
                    Vector3 p = Vector3.Lerp(transform.position + dir * 0.6f * K, end, f) - side * sign * f * f * 0.9f * K * (speed / 155f)
                                + Vector3.up * (0.35f + 0.14f * Mathf.Sin(f * 9f + Time.time * 14f)) * K;
                    whip.SetPosition(i, Vector3.Lerp(hand, p, Mathf.SmoothStep(0f, 1f, f * 4f)));
                }
                // 채찍 끝이 바닥을 긁으며 불꽃처럼 가시를 흩뿌린다
                if (live && Random.value < 20f * Time.deltaTime) PatternFx.Sparks(end + Vector3.up * 0.2f * K, side * sign + Vector3.up * 0.4f, 25f, 3, 6f, Fx, K);
                if (live && Time.time > nextHit && LaneDistance(transform.position + dir * 0.9f * K, end) < 0.42f * K && Target.position.y - Room.min.y < 0.6f * K)
                {
                    nextHit = Time.time + 0.9f;
                    HitPlayer(15f, transform.position);
                }
            }
            yield return null;
        }
        HideWhips();
        transform.rotation = Quaternion.Euler(0f, face + Rig.spin, 0f);
        Rig.spin = 0f;
        Locked = false;
        Rig.Act(Landing, 0.3f);
        yield return Wait(1.1f);   // 어지러운 틈
        Rig.Relax();
    }

    private void HideWhips()
    {
        if (_whips != null) foreach (var v in _whips) if (v != null) v.enabled = false;
    }

    protected override void ClearPattern()
    {
        base.ClearPattern();
        HideWhips();
        foreach (var t in _thorns) if (t != null) Destroy(t.gameObject);
        _thorns.Clear();
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (_bulbs != null) _bulbs.DestroyPair();
    }
}
