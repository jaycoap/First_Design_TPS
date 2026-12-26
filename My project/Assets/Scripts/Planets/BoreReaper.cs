using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// RUBRA-5의 하수인 — 갱도의 포식자. 한쪽 팔이 드릴로 변한, 등이 굽은 네 눈의 거한.
///  잠행 돌출   : 드릴로 땅을 파고들어 흙먼지로 나를 쫓다가, 발밑에서 드릴을 치켜들고 솟구친다
///  어깨 돌진   : 방 끝까지 들이받는다. 예고된 길에 폭발통이 있으면 제 힘에 터져 기절한다
///  발톱과 드릴 : 발톱으로 두 번 긁고, 드릴을 길게 내지른다. 끝에 땅을 뒤집어 돌조각을 부채꼴로 날린다
///  낙반        : 드릴을 바닥에 박아 갱도를 흔든다. 천장이 무너지는 동안 계속 움직여야 한다
///  고비 — 갑각 : 껍질이 단단해 피해가 잘 들어가지 않는다. 돌진을 폭발통으로 유인해 기절시킨다
/// </summary>
public class BoreReaper : HumanBoss
{
    private const float ShellScale = 0.6f;

    public override string Title => "BORE REAPER";
    protected override float MaxHealth => 2300f;
    protected override Color Tint => new Color(1f, 0.25f, 0.18f);
    protected override PatternFx.Theme Fx => PatternFx.Rock;
    protected override int PatternCount => 4;
    protected override string ModelPath => "Planets/boss_rubra";
    protected override float Radius => 0.9f;
    protected override float Height => 3.5f;
    protected override float Range => 4f;
    protected override float WalkSpeed => 2.8f;
    protected override float TurnRate => 150f;

    protected override float Leash => 0.36f * Mathf.Min(Room.Size.x, Room.Size.z) / K;
    // 드릴 팔은 총알을 튕겨 낸다
    protected override BodyPart.Build Build => new BodyPart.Build { belly = 0.44f, chest = 0.56f, arm = 0.27f, foreArm = 0.30f, leg = 0.29f, head = 0.27f, headAt = new Vector3(0f, 0.27f, 0.2f), rightForeArm = 0.3f };
    protected override bool Suits(int index) => index != 2 || Dist < 10f;

    private Transform _drill, _claw;
    private Quaternion _drillRest;
    private float _drillTurn, _drillSpeed, _drillWant;
    private readonly List<BossProp> _barrels = new List<BossProp>();
    private readonly List<GameObject> _rocks = new List<GameObject>();
    private LineRenderer _dust;

    private static readonly Pose
        DrillDown = new Pose().Hips(26f).Back(48f, -10f).Head(-22f).ArmR(-52f, -4f, 4f).ArmL(-40f, 14f, 30f).LegL(-78f, 84f, 14f).LegR(-34f, 78f, 14f),
        Uppercut = new Pose().Hips(-12f, 16f).Back(-20f, 24f).Head(24f).ArmR(-176f, 6f, 2f).ArmL(38f, 34f, 30f).LegL(-14f, 34f).LegR(22f, 40f),
        Brace = new Pose().Hips(34f, 14f).Back(34f, 16f).Head(-48f, -20f).ArmR(44f, 26f, 40f).ArmL(-58f, 4f, 96f, 30f).LegL(-84f, 86f, 6f).LegR(14f, 46f, 8f),
        ClawUp = new Pose().Hips(2f, -18f).Back(-4f, -34f).Head(0f, 36f).ArmL(-138f, 40f, 40f).ArmR(20f, 30f, 40f).LegL(18f, 18f, 8f).LegR(-34f, 30f, 8f),
        ClawDown = new Pose().Hips(26f, 16f).Back(34f, 30f).Head(-32f, -30f).ArmL(-44f, -14f, 8f, 20f).ArmR(34f, 34f, 50f).LegL(-54f, 50f, 8f).LegR(26f, 26f, 8f),
        DrillBack = new Pose().Hips(8f, 34f).Back(4f, 36f).Head(-6f, -50f).ArmR(38f, 16f, 104f).ArmL(-58f, 10f, 20f).LegL(-46f, 42f, 8f).LegR(24f, 22f, 8f),
        DrillThrust = new Pose().Hips(26f, -22f).Back(20f, -34f).Head(-36f, 40f).ArmR(-122f, 4f, 0f, 8f).ArmL(42f, 26f, 30f).LegL(28f, 18f, 6f).LegR(-60f, 56f, 6f),
        Stun = new Pose().Hips(26f).Back(34f, -10f).Head(34f).ArmR(-46f, 10f, 8f).ArmL(-54f, 14f, 6f).LegL(-86f, 108f, 12f).LegR(-50f, 112f, 12f);

    protected override Pose Down => Stun;

    public override string Hint(bool ko) => Staggered ? (ko ? "기절했습니다. 지금입니다!" : "It's stunned. Hit it now")
        : ko ? "껍질이 단단합니다. 돌진하는 길목에 폭발통이 오도록 유인하십시오." : "Its shell is hard. Bait its charge through an explosive barrel";

    protected override void SetUpRig(HumanRig rig)
    {
        rig.runSpeed = 7f;
        rig.heavy = 0.8f;
        rig.stance = new Pose().Hips(8f).Back(20f).Head(-24f).ArmL(-26f, 18f, 34f).ArmR(-14f, 20f, 26f).LegL(-26f, 36f, 8f).LegR(-14f, 34f, 8f);
        rig.onStep = () =>
        {
            PatternFx.Puff(transform.position, Fx, K, 2, 1.1f);
            GameSfx.PlayAt(Sfx.MeteorImpact, transform.position, volume: 0.12f, pitch: 0.75f);
        };
        var p = Model.Parts("Drill_R", "Hand_L");
        _drill = p[0];
        _claw = p[1];
        if (_drill != null) { _drillRest = _drill.localRotation; AddTrail(_drill, Vector3.down * 0.9f, 0.55f); }
        if (_claw != null) AddTrail(_claw, Vector3.down * 0.35f, 0.6f);
        _dust = Kit.Line(transform, "Dust", 0.12f * K, Tint, 40);
        _dust.loop = true;
        _dust.enabled = false;
    }

    protected override float FilterDamage(float amount) => Staggered ? base.FilterDamage(amount) : amount * ShellScale;

    protected override void SetUpRoom()
    {
        foreach (var (x, z) in new[] { (0.31f, 0.31f), (0.69f, 0.31f), (0.31f, 0.69f), (0.69f, 0.69f) })
            _barrels.Add(BossProp.Spawn(PlanetLevel.Current, Room.At(x, z), new Color(1f, 0.55f, 0.1f), 1.3f));
    }

    private Vector3 DrillTip => _drill != null ? _drill.TransformPoint(Vector3.down * 1.1f) : BodyCenter;

    protected override void Animate()
    {
        base.Animate();
        _drillSpeed = Mathf.MoveTowards(_drillSpeed, Staggered ? 0f : 90f + _drillWant * 1500f, 2600f * Time.deltaTime);
        _drillTurn = Mathf.Repeat(_drillTurn + _drillSpeed * Time.deltaTime, 360f);
        if (_drill != null) _drill.localRotation = _drillRest * Quaternion.Euler(0f, _drillTurn, 0f);
        if (_drillSpeed > 600f && Air > -1f && Random.value < 30f * Time.deltaTime) PatternFx.Sparks(DrillTip, transform.right, 80f, 2, 4f, Fx, K);
        if (Air > -1f) PatternFx.Motes(transform.position, 1.2f, 3f, Fx, K, 8f);
        var ready = new List<Transform>();
        foreach (var b in _barrels) if (b.Ready) ready.Add(b.transform);
        Point(ready, Target.position, 1.8f, "돌진을 이쪽으로", "BAIT THE CHARGE HERE");
    }

    protected override IEnumerator Pattern(int index)
    {
        switch (index)
        {
            case 0: yield return Burrow(); break;
            case 1: yield return Charge(); break;
            case 2: yield return ClawAndDrill(); break;
            default: yield return CaveIn(); break;
        }
        _drillWant = 0f;
        Rig.Relax(0.5f);
        yield return Wait(Enraged ? 0.5f : 1f);
    }

    // ---------- 잠행 돌출 ----------

    private IEnumerator Burrow()
    {
        const float Deep = -4.6f;
        int n = Enraged ? 4 : 3;
        _drillWant = 1f;
        for (int i = 0; i < n; i++)
        {
            // 파고든다
            Locked = true;
            Rig.Act(DrillDown, 0.3f);
            GameSfx.PlayAt(Sfx.BossCharge, BodyCenter, volume: 0.6f, pitch: 0.55f);
            yield return Wait(i == 0 ? 0.55f : 0.35f);
            PatternFx.Slam(transform.position, 1.9f, Fx, K);
            Shake(0.35f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f)
            {
                Air = Deep * t * t;
                if (Random.value < 40f * Time.deltaTime) PatternFx.Debris(transform.position, Fx, K, 2, 4f);
                yield return null;
            }
            Air = Deep;

            // 흙먼지로 쫓는다
            _dust.enabled = true;
            float chase = i == 0 ? 1.5f : 1.1f, next = 0f;
            for (float t = 0f; t < chase; t += Time.deltaTime)
            {
                Vector3 to = Vector3.MoveTowards(transform.position, PlayerFlat, 7.4f * K * Time.deltaTime);
                transform.position = Room.ClampedInside(new Vector3(to.x, transform.position.y, to.z), (Radius + 0.3f) * K);
                for (int j = 0; j < 40; j++)
                {
                    float a = j * Mathf.PI * 2f / 40f, r = 0.9f + 0.25f * Mathf.PerlinNoise(j * 0.7f, Time.time * 14f);
                    _dust.SetPosition(j, transform.position + new Vector3(Mathf.Cos(a) * r, 0.05f, Mathf.Sin(a) * r) * K);
                }
                if (t > next)
                {
                    next += 0.09f;
                    PatternFx.Puff(transform.position, Fx, K, 2, 1.2f);
                    PatternFx.Crack(transform.position, 0.8f, Fx, K, 0.9f);
                }
                yield return null;
            }
            _dust.enabled = false;

            // 발밑에서 솟구친다
            Face(PlayerFlat);
            Vector3 at = transform.position;
            Rig.Act(Uppercut, 0.05f, true);
            yield return Strike(at, 2.4f, 0.62f, 26f, () => Shake(0.8f));
            PatternFx.Column(at, 5f, 1.6f, Tint, 0.5f, K);
            PatternFx.Debris(at, Fx, K, 16, 8f);
            GameSfx.PlayAt(Sfx.BossRush, at, volume: 0.8f, pitch: 0.7f);
            Trails(true);
            float top = Mathf.Min(2.6f, Headroom);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.18f) { Air = Mathf.Lerp(Deep * 0.7f, top, 1f - (1f - t) * (1f - t)); yield return null; }
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.42f) { Air = top * (1f - t * t); yield return null; }
            Air = 0f;
            Trails(false);
            PatternFx.DustRing(transform.position, 2.2f, Fx, K, 12);
            Shake(0.4f);
            Locked = false;
            if (i == n - 1) { Rig.Act(Kneel, 0.3f); _drillWant = 0f; }
            else Rig.Relax(0.2f);
            yield return Wait(i == n - 1 ? 1.4f : 0.45f);
        }
    }

    // ---------- 어깨 돌진 ----------

    private IEnumerator Charge()
    {
        int n = Enraged ? 4 : 3;
        for (int i = 0; i < n; i++)
        {
            Rig.Act(Brace, 0.35f);
            GameSfx.PlayAt(Sfx.BossRoar, BodyCenter, volume: 0.5f, pitch: 1.15f);
            float wind = i == 0 ? 1.1f : 0.8f;
            // 앞쪽은 나를 따라 돌고, 마지막 0.6초는 방향을 굳힌다
            for (float t = 0f; t < wind - 0.6f; t += Time.deltaTime) { Rig.tremble = 0.5f * t; yield return null; }
            Vector3 from = transform.position, dir = ToPlayer, to = Clip(from, dir, 60f, Radius + 0.3f);
            Locked = true;
            Face(to);
            Coroutine lane = StartCoroutine(LaneStrike(from, to, 1.25f, 0.6f, 0f));
            for (float t = 0f; t < 0.58f; t += Time.deltaTime)
            {
                Rig.tremble = 0.6f;
                PatternFx.Gather(BodyCenter, 2f, Fx, K, 70f);
                if (Random.value < 12f * Time.deltaTime) PatternFx.Puff(transform.position - transform.forward * 0.8f * K, Fx, K, 2);   // 땅을 긁는 발
                yield return null;
            }
            yield return lane;
            Rig.tremble = 0f;
            GameSfx.PlayAt(Sfx.BossRush, from, volume: 0.9f, pitch: 0.7f);
            PatternFx.Slam(from, 1.4f, Fx, K);
            Trails(true);
            bool hit = false;
            float nextFx = 0f, speed = 7f;
            while ((to - transform.position).sqrMagnitude > 0.03f * K * K)
            {
                speed = Mathf.MoveTowards(speed, 20f, 60f * Time.deltaTime);
                transform.position = Vector3.MoveTowards(transform.position, new Vector3(to.x, transform.position.y, to.z), speed * K * Time.deltaTime);
                if (Time.time > nextFx)
                {
                    nextFx = Time.time + 0.05f;
                    PatternFx.Puff(transform.position, Fx, K, 2, 1.4f);
                    PatternFx.Debris(transform.position, Fx, K, 1, 4f);
                    Echo(0.22f, 0.45f);
                }
                if (!hit && FlatDistance(transform.position) < 1.35f * K && Target.position.y - Room.min.y < 2.4f * K) { hit = true; HitPlayer(26f, transform.position); }
                foreach (var barrel in _barrels)
                {
                    if (!barrel.Ready) continue;
                    Vector3 d = barrel.transform.position - transform.position;
                    d.y = 0f;
                    if (d.magnitude > 1.6f * K) continue;
                    barrel.Consume();
                    Vector3 at = barrel.transform.position;
                    Blast(at, 3f);
                    PatternFx.Slam(at, 3f, PatternFx.Forge, K, 1.5f);
                    PatternFx.Column(at, 5f, 2f, new Color(1f, 0.6f, 0.2f), 0.6f, K);
                    if (FlatDistance(at) < 2.6f * K) HitPlayer(15f, at);
                    Stagger(5.5f, 1.6f);   // 이 코루틴도 여기서 끝난다
                    yield break;
                }
                yield return null;
            }
            Trails(false);
            // 벽을 들이받는다
            Shake(0.8f);
            GameSfx.PlayAt(Sfx.MeteorImpact, transform.position, volume: 0.8f, pitch: 0.7f);
            PatternFx.Slam(transform.position + dir * K, 1.8f, Fx, K);
            Rig.Act(Kneel, 0.2f, true);
            yield return Wait(i == n - 1 ? 1.4f : 0.5f);
            Locked = false;
        }
    }

    // ---------- 발톱과 드릴 ----------

    private IEnumerator ClawAndDrill()
    {
        int claws = Enraged ? 3 : 2;
        for (int i = 0; i < claws; i++)
        {
            float wind = i == 0 ? 0.65f : 0.45f;
            Vector3 dir = ToPlayer, from = transform.position;
            Vector3 stand = Room.ClampedInside(from + dir * Mathf.Clamp(Dist - 1.7f, 0f, i == 0 ? 7f : 3.8f) * K, (Radius + 0.4f) * K);
            Rig.Act(ClawUp, wind * 0.6f);
            Coroutine blow = StartCoroutine(Strike(stand + dir * 1.7f * K, 2.1f, wind, 17f, () => Shake(0.35f)));
            for (float t = 0f; t < wind - 0.12f; t += Time.deltaTime)
            {
                Locked = t > wind * 0.4f;
                transform.position = Vector3.Lerp(from, stand, Mathf.SmoothStep(0f, 1f, t / (wind - 0.12f)));
                yield return null;
            }
            Rig.Act(ClawDown, 0.13f, true);
            Trails(true);
            GameSfx.PlayAt(Sfx.BossSwing, BodyCenter, volume: 0.7f, pitch: 0.8f);
            Vector3 f = transform.forward, r = transform.right;
            for (int c = -1; c <= 1; c++)   // 발톱 세 갈래
                PatternFx.Arc(BodyCenter + Vector3.up * c * 0.28f * K, (-r + f * 0.3f + Vector3.up * 0.8f).normalized, (r + f * 0.4f - Vector3.up * 0.7f).normalized, 2.4f, Tint, 0.28f, 0.3f, K);
            yield return blow;
            Trails(false);
            Locked = false;
            yield return Wait(0.18f);
        }

        // 드릴 찌르기
        _drillWant = 1f;
        Rig.Act(DrillBack, 0.4f);
        GameSfx.PlayAt(Sfx.BossCharge, BodyCenter, volume: 0.8f, pitch: 0.7f);
        for (float t = 0f; t < 0.4f; t += Time.deltaTime) { PatternFx.Gather(DrillTip, 1.6f, Fx, K, 110f); yield return null; }
        {
            Vector3 dir = ToPlayer, from = transform.position, to = Clip(from, dir, 8f, Radius + 0.3f), end = Clip(from, dir, 10.5f);
            Locked = true;
            Face(to);
            yield return LaneStrike(from, end, 1.05f, 0.6f, 24f);
            Rig.Act(DrillThrust, 0.1f, true);
            Trails(true);
            PatternFx.Scar(from, end, Tint, 0.9f, 1.2f, K);
            GameSfx.PlayAt(Sfx.BossRush, from, volume: 0.9f, pitch: 0.9f);
            yield return Dash(to, 0.2f);
            Trails(false);
            Shake(0.5f);
        }
        yield return Wait(0.35f);

        // 땅을 뒤집어 돌조각을 날린다
        Rig.Act(DrillDown, 0.3f);
        Face(PlayerFlat, 70f);
        yield return Wait(0.45f);
        Vector3 rip = transform.position + transform.forward * 1.6f * K;
        PatternFx.Slam(rip, 2.2f, Fx, K);
        Shake(0.5f);
        GameSfx.PlayAt(Sfx.MeteorImpact, rip, volume: 0.7f, pitch: 0.8f);
        Rig.Act(Uppercut, 0.18f, true);
        float yaw = YawTo(rip, PlayerFlat);
        int waves = Enraged ? 3 : 2, n = 7;
        for (int w = 0; w < waves; w++)
        {
            for (int i = 0; i < n; i++) Bullets.Fire(rip, yaw + (i - (n - 1) * 0.5f + (w % 2) * 0.5f) * 13f, 8.5f - w, Scaled(10f), Tint, radius: 0.27f);
            yield return Wait(0.24f);
        }
        _drillWant = 0f;
        Locked = false;
        yield return Wait(0.9f);
    }

    // ---------- 낙반 ----------

    private IEnumerator CaveIn()
    {
        _drillWant = 1f;
        Locked = true;
        Rig.Act(DrillDown, 0.4f);
        yield return Wait(0.45f);
        PatternFx.Slam(DrillFoot, 1.6f, Fx, K);
        GameSfx.PlayAt(Sfx.BossRoar, BodyCenter, volume: 0.6f, pitch: 0.7f);
        float time = Enraged ? 5f : 4f, gap = Enraged ? 0.2f : 0.28f, next = 0f, nextFx = 0f;
        int count = 0;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            Rig.tremble = 0.55f;
            if (t > nextFx)
            {
                nextFx = t + 0.12f;
                PatternFx.Sparks(DrillFoot, Vector3.up, 60f, 6, 6f, Fx, K);
                PatternFx.Crack(DrillFoot, Random.Range(1.5f, 4f), Fx, K, 0.7f);
                Shake(0.14f);
            }
            if (t > next)
            {
                next += gap;
                // 세 번에 한 번은 내 자리, 나머지는 둘레를 메운다
                Vector2 o = count++ % 3 == 0 ? Vector2.zero : Random.insideUnitCircle.normalized * Random.Range(1.8f, 6f);
                StartCoroutine(Rock(Room.ClampedInside(PlayerFlat + new Vector3(o.x, 0f, o.y) * K, 0.8f * K)));
            }
            yield return null;
        }
        Rig.tremble = 0f;
        _drillWant = 0f;
        yield return Wait(1.5f);   // 드릴이 박혀 빠지지 않는다 — 쏠 틈
        Locked = false;
    }

    private Vector3 DrillFoot => new Vector3(DrillTip.x, Room.min.y, DrillTip.z);

    private IEnumerator Rock(Vector3 at)
    {
        const float Fall = 1.05f;
        var go = new GameObject("Rock");
        go.transform.position = at + Vector3.up * 20f * K;
        _rocks.Add(go);
        for (int i = 0; i < 3; i++)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            Destroy(c.GetComponent<Collider>());
            c.SetParent(go.transform, false);
            c.localRotation = Random.rotation;
            c.localScale = new Vector3(Random.Range(0.5f, 0.8f), Random.Range(0.5f, 0.8f), Random.Range(0.5f, 0.8f)) * K;
            c.localPosition = Random.insideUnitSphere * 0.2f * K;
            c.GetComponent<Renderer>().sharedMaterial = Resources.Load<Material>("Planets/Materials/Trim_rubra");
        }
        StartCoroutine(Strike(at, 1.35f, Fall, 15f));
        float from = Room.height / K - 0.6f;
        PatternFx.Puff(at + Vector3.up * from * K, Fx, K, 2);
        Vector3 spin = Random.insideUnitSphere * 300f;
        for (float t = 0f; t < Fall && go != null; t += Time.deltaTime)
        {
            float f = t / Fall;
            go.transform.position = at + Vector3.up * from * (1f - f * f * f) * K;
            go.transform.Rotate(spin * Time.deltaTime);
            yield return null;
        }
        _rocks.Remove(go);
        if (go != null) Destroy(go);
    }

    protected override void ClearPattern()
    {
        base.ClearPattern();
        _drillWant = 0f;
        if (_dust != null) _dust.enabled = false;
        foreach (var r in _rocks) if (r != null) Destroy(r);
        _rocks.Clear();
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        foreach (var b in _barrels) if (b != null) Destroy(b.gameObject);
    }
}
