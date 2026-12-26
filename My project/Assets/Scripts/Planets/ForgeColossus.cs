using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// IGNIS-4의 하수인 — 용광로의 거신. 네 미터가 넘는 거한. 느리지만 한 방 한 방이 바닥까지 부순다.
///  용암 연타   : 좌우 주먹을 번갈아 내리꽂으며 다가오고, 마지막은 두 손을 모아 내려쳐 충격파를 낸다
///  발 구르기   : 발을 구를 때마다 바닥 타일이 엇갈려 달아올랐다 터진다. 식은 칸으로 옮겨 디뎌야 한다
///  쇳물 투척   : 내가 갈 자리로 쇳덩이를 던지고, 떨어진 자리는 한동안 끓는다
///  대도약      : 몸을 웅크렸다가 내 머리 위로 뛰어내린다. 충격파가 두 겹으로 퍼진다
///  고비 — 장갑 : 쇳물 장갑이 피해 대부분을 막는다. 냉각 탱크 곁으로 끌어들여 탱크를 쏘면 장갑이 깨진다
/// </summary>
public class ForgeColossus : HumanBoss
{
    private const float TankReach = 4.2f, ArmorScale = 0.45f, BreakTime = 7f;

    public override string Title => "FORGE COLOSSUS";
    protected override float MaxHealth => 2200f;
    protected override Color Tint => new Color(1f, 0.5f, 0.12f);
    protected override PatternFx.Theme Fx => PatternFx.Forge;
    protected override int PatternCount => 4;
    protected override string ModelPath => "Planets/boss_ignis";
    protected override float Radius => 0.95f;
    protected override float Height => 4f;
    protected override float Range => 2.8f;
    protected override float WalkSpeed => 2.1f;
    protected override float TurnRate => 100f;

    // 탱크 곁으로 끌려 나올 수 있어야 하므로 다른 하수인보다 멀리 나선다
    protected override float Leash => 0.4f * Mathf.Min(Room.Size.x, Room.Size.z) / K;
    protected override BodyPart.Build Build => new BodyPart.Build { belly = 0.45f, chest = 0.58f, arm = 0.32f, foreArm = 0.33f, leg = 0.30f, head = 0.29f, headAt = new Vector3(0f, 0.26f, 0.04f) };
    protected override bool Suits(int index) => index != 0 || Dist < 10f;

    private Transform _handR, _handL;
    private readonly List<BossProp> _tanks = new List<BossProp>();
    private Renderer[][] _tileGlow;
    private bool[] _tileOdd;
    private int _heat = -1;          // 달아오르는 쪽(0/1), 없으면 -1
    private float _heatLevel;
    private readonly List<GameObject> _slag = new List<GameObject>();

    private static readonly Pose
        CockR = new Pose().Hips(4f, 20f).Back(-6f, 34f).Head(4f, -40f).ArmR(-128f, 34f, 88f).ArmL(-42f, 16f, 60f).LegL(-26f, 22f, 8f).LegR(22f, 16f, 8f),
        PunchR = new Pose().Hips(22f, -18f).Back(38f, -30f).Head(-34f, 32f).ArmR(-64f, 2f, 4f, 10f).ArmL(34f, 24f, 50f).LegL(-52f, 48f, 8f).LegR(30f, 20f, 8f),
        CockL = CockR.Mirror(), PunchL = PunchR.Mirror(),
        HammerUp = new Pose().Hips(-10f).Back(-22f).Head(14f).Arms(-172f, 10f, 34f, 16f).LegL(-22f, 26f, 10f).LegR(14f, 18f, 10f),
        HammerDown = new Pose().Hips(34f).Back(52f).Head(-38f).Arms(-62f, -2f, 6f, 14f).LegL(-70f, 72f, 12f).LegR(-26f, 60f, 12f),
        StompUp = new Pose().Hips(-6f).Back(-10f).Head(10f).Arms(-24f, 46f, 70f).LegR(-82f, 84f, 10f).LegL(4f, 6f, 6f),
        StompDown = new Pose().Hips(12f).Back(24f).Head(-14f).Arms(10f, 40f, 40f).LegR(-36f, 40f, 14f).LegL(-10f, 32f, 8f),
        Windup = new Pose().Hips(0f, 22f).Back(-8f, 38f).Head(4f, -46f).ArmR(-100f, 46f, 96f).ArmL(-62f, 10f, 20f).Walking(),
        Throw = new Pose().Hips(10f, -16f).Back(26f, -30f).Head(-20f, 34f).ArmR(-70f, 4f, 10f).ArmL(30f, 20f, 40f).Walking(),
        Coil = new Pose().Hips(30f).Back(34f).Head(-40f).Arms(46f, 20f, 30f).LegL(-98f, 112f, 12f).LegR(-88f, 108f, 12f),
        Soar = new Pose().Hips(-4f).Back(-14f).Head(20f).Arms(-160f, 22f, 40f).LegL(-60f, 86f, 8f).LegR(-20f, 60f, 8f);

    public override string Hint(bool ko) => Staggered ? (ko ? "장갑이 깨졌습니다. 지금입니다!" : "Armor broken. Hit it now")
        : ko ? "장갑이 공격을 막아 냅니다. 푸른 냉각 탱크 곁으로 끌어들인 뒤 탱크를 쏘십시오." : "Its armor holds. Lure it next to a blue coolant tank, then shoot the tank";

    protected override void SetUpRig(HumanRig rig)
    {
        rig.runSpeed = 7f;
        rig.heavy = 1f;
        rig.stance = new Pose().Back(8f).Head(-6f).ArmL(-6f, 14f, 22f).ArmR(-6f, 16f, 22f).LegL(-6f, 10f, 5f).LegR(4f, 8f, 5f);
        // 한 걸음마다 바닥이 울린다
        rig.onStep = () =>
        {
            if (Air > 0f || !Room.Contains(transform.position)) return;
            PatternFx.Puff(transform.position + transform.forward * 0.6f * K, Fx, K, 3, 1.3f);
            GameSfx.PlayAt(Sfx.MeteorImpact, transform.position, volume: 0.16f, pitch: 0.6f);
            if (Dist < 9f) Shake(0.08f);
        };
        var h = Model.Parts("Hand_L", "Hand_R");
        _handL = h[0];
        _handR = h[1];
        foreach (var t in h) if (t != null) AddTrail(t, Vector3.down * 0.3f, 0.7f, 0.24f);
    }

    protected override float FilterDamage(float amount) => Staggered ? base.FilterDamage(amount) : amount * ArmorScale;

    protected override void SetUpRoom()
    {
        var level = PlanetLevel.Current;
        foreach (var (x, z) in new[] { (0.27f, 0.27f), (0.73f, 0.27f), (0.27f, 0.73f), (0.73f, 0.73f) })
        {
            var tank = BossProp.Spawn(level, Room.At(x, z), new Color(0.3f, 0.75f, 1f), 1.6f);
            tank.OnShot = ShotTank;
            _tanks.Add(tank);
        }

        int nx = Room.cells.width, nz = Room.cells.height;
        _tileGlow = new Renderer[nx * nz][];
        _tileOdd = new bool[nx * nz];
        for (int x = 0; x < nx; x++)
            for (int z = 0; z < nz; z++)
            {
                var t = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
                Destroy(t.GetComponent<Collider>());
                t.name = "HeatTile";
                t.SetParent(level.root, false);
                t.position = Room.At((x + 0.5f) / nx, (z + 0.5f) / nz) + Vector3.up * 0.01f * K;
                t.localScale = new Vector3(3.85f, 0.03f, 3.85f) * K;
                int i = x * nz + z;
                _tileGlow[i] = Kit.MakeGlow(t);
                _tileOdd[i] = (x + z) % 2 == 1;
                _tileGlow[i][0].enabled = false;
            }
    }

    private void ShotTank(BossProp tank)
    {
        // 곁에 없을 때 맞은 탱크는 버티게 둔다 — 빗나간 총알로 기회를 날리지 않게
        Vector3 d = tank.transform.position - transform.position;
        d.y = 0f;
        if (IsDead || Staggered || d.magnitude > TankReach * K) return;
        tank.Consume();
        // 냉각수가 쏟아져 장갑이 하얗게 얼어 터진다
        PatternFx.Slam(tank.transform.position, 2.6f, PatternFx.Ice, K);
        PatternFx.Debris(BodyCenter, Fx, K, 26, 7f);
        PatternFx.Sparks(BodyCenter, Vector3.up, 90f, 40, 9f, PatternFx.Ice, K);
        Stagger(BreakTime, 1.25f);
    }

    protected override void Animate()
    {
        base.Animate();
        PatternFx.Motes(transform.position, 1.2f, 3.6f, Staggered ? PatternFx.Ice : Fx, K, Staggered ? 14f : 20f);

        BossProp near = null;
        foreach (var t in _tanks)
            if (t.Ready && (near == null || (t.transform.position - transform.position).sqrMagnitude < (near.transform.position - transform.position).sqrMagnitude)) near = t;
        if (near != null)
        {
            bool reach = Vector3.Distance(near.transform.position, transform.position) < TankReach * K;
            Point(new[] { near.transform }, transform.position, 2.1f, reach ? "지금 쏘기!" : "이쪽으로 유인", reach ? "SHOOT IT NOW!" : "LURE IT HERE");
        }

        if (_tileGlow == null) return;
        for (int i = 0; i < _tileGlow.Length; i++)
        {
            bool hot = _heat >= 0 && _tileOdd[i] == (_heat == 1);
            _tileGlow[i][0].enabled = hot;
            if (hot) Kit.Tint(_tileGlow[i], _heatLevel >= 1f ? new Color(1f, 0.7f, 0.25f) : new Color(1f, 0.25f, 0.05f),
                              _heatLevel >= 1f ? 3f : (0.55f + 0.9f * _heatLevel) * (0.8f + 0.2f * Mathf.Sin(Time.time * 18f)));
        }
    }

    protected override IEnumerator Pattern(int index)
    {
        switch (index)
        {
            case 0: yield return Combo(); break;
            case 1: yield return HeatGrid(); break;
            case 2: yield return Slag(); break;
            default: yield return GreatLeap(); break;
        }
        // 걸어 다닐 틈을 준다 — 이때 탱크 곁으로 끌어들인다
        Rig.Relax(0.5f);
        yield return Wait(Enraged ? 0.7f : 1.2f);
    }

    // ---------- 용암 연타 ----------

    private IEnumerator Combo()
    {
        int punches = Enraged ? 4 : 2;
        for (int i = 0; i < punches; i++)
        {
            bool right = i % 2 == 0;
            float wind = i == 0 ? 0.8f : 0.5f;
            Rig.Act(right ? CockR : CockL, wind * 0.6f);
            GameSfx.PlayAt(Sfx.BossCharge, BodyCenter, volume: 0.5f, pitch: 0.75f);
            // 두 걸음 안으로 파고들며 겨눈다
            Vector3 dir = ToPlayer, from = transform.position;
            Vector3 stand = Room.ClampedInside(from + dir * Mathf.Clamp(Dist - 2.2f, 0f, i == 0 ? 6.5f : 3.6f) * K, (Radius + 0.4f) * K);
            Vector3 at = Room.ClampedInside(stand + dir * 2.3f * K, 0.5f * K);
            Coroutine blow = StartCoroutine(Strike(at, 2.2f, wind, 20f, () => Shake(0.55f)));
            var fist = right ? _handR : _handL;
            float near = wind - 0.14f;
            for (float t = 0f; t < near; t += Time.deltaTime)
            {
                Locked = t > near * 0.5f;
                transform.position = Vector3.Lerp(from, stand, Mathf.SmoothStep(0f, 1f, t / near));
                if (fist != null) PatternFx.Gather(fist.position, 1.1f, Fx, K, 70f);
                yield return null;
            }
            Rig.Act(right ? PunchR : PunchL, 0.14f, true);
            Trails(true);
            GameSfx.PlayAt(Sfx.BossSwing, BodyCenter, volume: 0.7f, pitch: 0.6f);
            yield return blow;
            Trails(false);
            yield return Wait(0.16f);
            Locked = false;
        }
        yield return Hammer(Enraged ? 2 : 1);
    }

    private IEnumerator Hammer(int blows)
    {
        for (int i = 0; i < blows; i++)
        {
            const float Wind = 0.85f;
            Rig.Act(HammerUp, 0.45f);
            GameSfx.PlayAt(Sfx.BossCharge, BodyCenter, volume: 0.7f, pitch: 0.6f);
            Face(PlayerFlat, 60f);
            Vector3 at = transform.position + transform.forward * 2.2f * K;
            Locked = true;
            Coroutine blow = StartCoroutine(Strike(at, 2.8f, Wind, 26f, () => Shake(0.9f)));
            for (float t = 0f; t < Wind - 0.13f; t += Time.deltaTime)
            {
                Rig.tremble = 0.5f * t / Wind;
                if (_handR != null) PatternFx.Gather(_handR.position, 1.8f, Fx, K, 120f);
                yield return null;
            }
            Rig.tremble = 0f;
            Trails(true);
            Rig.Act(HammerDown, 0.13f, true);
            yield return blow;
            Trails(false);
            PatternFx.Column(at, 5f, 1.4f, Tint, 0.5f, K);
            StartCoroutine(ShockWave(at, 8f, 15f, 24f));
            yield return Wait(0.5f);
            Locked = false;
        }
        yield return Wait(0.8f);
    }

    // ---------- 발 구르기 ----------

    private IEnumerator HeatGrid()
    {
        int side = Random.Range(0, 2), waves = Enraged ? 5 : 3;
        float warn = Enraged ? 0.95f : 1.2f;
        GameSfx.PlayAt(Sfx.BossRoar, BodyCenter, volume: 0.5f, pitch: 0.8f);
        for (int w = 0; w < waves; w++)
        {
            _heat = side;
            bool foot = w % 2 == 0;
            Rig.Act(foot ? StompUp : StompUpL, warn * 0.55f);
            bool down = false;
            for (float t = 0f; t < warn; t += Time.deltaTime)
            {
                _heatLevel = 0.95f * t / warn;
                if (!down && t > warn - 0.12f) { down = true; Rig.Act(foot ? StompDown : StompDownL, 0.12f, true); }
                yield return null;
            }
            _heatLevel = 1f;
            Shake(0.45f);
            PatternFx.Slam(transform.position + transform.forward * 0.8f * K, 2f, Fx, K);
            Erupt();
            GameSfx.PlayAt(Sfx.MeteorImpact, PlayerFlat, volume: 0.45f, pitch: 0.7f);
            bool hit = false;
            for (float t = 0f; t < 0.45f; t += Time.deltaTime)
            {
                if (!hit && OnHotTile()) { hit = true; HitPlayer(18f, PlayerFlat); }
                yield return null;
            }
            _heat = -1;
            side = 1 - side;
            yield return Wait(0.15f);
        }
    }

    private static readonly Pose StompUpL = StompUp.Mirror(), StompDownL = StompDown.Mirror();

    /// <summary>달아오른 칸마다 불길이 솟는다. 플레이어 가까운 칸만 그린다.</summary>
    private void Erupt()
    {
        int left = 14;
        for (int i = 0; i < _tileGlow.Length && left > 0; i++)
        {
            if (_tileOdd[i] != (_heat == 1) || _tileGlow[i][0] == null) continue;
            Vector3 at = _tileGlow[i][0].transform.position;
            if (FlatDistance(at) > 11f * K) continue;
            left--;
            PatternFx.Sparks(at, Vector3.up, 22f, 7, 7f, Fx, K);
            PatternFx.Column(at + Random.insideUnitSphere * 0.6f * K, 2.4f, 0.8f, Tint, 0.45f, K);
        }
    }

    private bool OnHotTile()
    {
        if (Target.position.y - Room.min.y > 0.5f * K) return false;
        int x = Mathf.FloorToInt((Target.position.x - Room.min.x) / Room.Size.x * Room.cells.width);
        int z = Mathf.FloorToInt((Target.position.z - Room.min.z) / Room.Size.z * Room.cells.height);
        return ((x + z) % 2 + 2) % 2 == _heat;
    }

    // ---------- 쇳물 투척 ----------

    private IEnumerator Slag()
    {
        int n = Enraged ? 8 : 5;
        Vector3 last = PlayerFlat;
        for (int i = 0; i < n; i++)
        {
            Rig.Act(Windup, 0.26f);
            for (float t = 0f; t < 0.28f; t += Time.deltaTime)
            {
                if (_handR != null) PatternFx.Gather(_handR.position, 1f, Fx, K, 80f);
                yield return null;
            }
            Rig.Act(Throw, 0.12f, true);
            // 가던 방향을 짚어 앞을 끊는다. 두 발에 한 발은 지금 자리로
            Vector3 v = (PlayerFlat - last) / 0.28f;
            last = PlayerFlat;
            Vector3 aim = Room.ClampedInside(PlayerFlat + (i % 2 == 0 ? v * 0.9f : Vector3.zero), 0.8f * K);
            StartCoroutine(Lob(aim));
            GameSfx.PlayAt(Sfx.BossSwing, BodyCenter, volume: 0.5f, pitch: 0.7f);
            yield return Wait(0.22f);
        }
        Rig.Relax();
        yield return Wait(1.1f);
    }

    // ---------- 대도약 ----------

    private IEnumerator GreatLeap()
    {
        int n = Enraged ? 2 : 1;
        for (int i = 0; i < n; i++)
        {
            Rig.Act(Coil, 0.5f);
            GameSfx.PlayAt(Sfx.BossRoar, BodyCenter, volume: 0.55f, pitch: 0.75f);
            for (float t = 0f; t < 0.7f; t += Time.deltaTime)
            {
                Rig.tremble = 0.6f * t;
                PatternFx.Gather(transform.position + Vector3.up * K, 2.4f, Fx, K, 110f);
                yield return null;
            }
            Rig.tremble = 0f;
            PatternFx.Slam(transform.position, 1.8f, Fx, K);
            Shake(0.4f);
            Rig.Act(Soar, 0.25f, true);
            Trails(true);
            Vector3 aim = Room.ClampedInside(PlayerFlat, (Radius + 0.4f) * K);
            const float Flight = 1.05f;
            Coroutine land = StartCoroutine(Strike(aim, 3.4f, Flight, 28f, () => Shake(1f)));
            StartCoroutine(Leap(aim, 5f, Flight));
            yield return Wait(Flight - 0.16f);
            Rig.Act(HammerDown, 0.16f, true);
            yield return land;
            Trails(false);
            Vector3 at = new Vector3(transform.position.x, Room.min.y, transform.position.z);
            for (int c = 0; c < 6; c++) PatternFx.Column(at + Quaternion.Euler(0f, c * 60f, 0f) * Vector3.forward * 2.2f * K, 3f, 0.9f, Tint, 0.6f, K);
            StartCoroutine(ShockWave(at, 8f, 15f, 24f));
            yield return Wait(0.55f);
            StartCoroutine(ShockWave(at, 8f, 15f, 24f));
            yield return Wait(1f);
        }
    }

    private GameObject Ball(Vector3 at, Vector3 scale)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(go.GetComponent<Collider>());
        go.transform.position = at;
        go.transform.localScale = scale * K;
        Kit.Tint(Kit.MakeGlow(go.transform), Tint, 2.6f);
        _slag.Add(go);
        return go;
    }

    private IEnumerator Lob(Vector3 aim)
    {
        const float Flight = 1.05f, PoolTime = 6f, PoolRadius = 1.7f;
        Vector3 from = _handR != null ? _handR.position : BodyCenter;
        var ball = Kit.Anchor("Slag", transform.parent, from).gameObject;
        PatternFx.Boulder(ball.transform, 0.8f, Vector3.one, Resources.Load<Material>("Planets/Materials/Floor_ignis"), new Color(1f, 0.32f, 0.05f), K, 1.8f);
        _slag.Add(ball);
        StartCoroutine(Fly(ball, from, aim, Flight));
        yield return Strike(aim, PoolRadius, Flight, 18f);
        if (ball != null) { _slag.Remove(ball); Destroy(ball); }

        var pool = Ball(aim + Vector3.up * 0.02f * K, new Vector3(PoolRadius * 2f, 0.05f, PoolRadius * 2f));
        var glow = pool.GetComponentsInChildren<Renderer>();
        float next = Time.time + 0.5f;
        for (float t = 0f; t < PoolTime && pool != null; t += Time.deltaTime)
        {
            float left = 1f - t / PoolTime;
            if (Random.value < 5f * Time.deltaTime) PatternFx.Sparks(aim + Random.insideUnitSphere * PoolRadius * 0.6f * left * K, Vector3.up, 20f, 2, 3f, Fx, K);
            pool.transform.localScale = new Vector3(PoolRadius * 2f, 0.05f, PoolRadius * 2f) * K * Mathf.Sqrt(left);
            Kit.Tint(glow, Tint, 0.8f + 1.4f * left);
            if (Time.time >= next && FlatDistance(aim) < PoolRadius * 0.9f * Mathf.Sqrt(left) * K && Target.position.y - Room.min.y < 0.3f * K)
            {
                next = Time.time + 0.6f;
                HitPlayer(5f, aim);
            }
            yield return null;
        }
        _slag.Remove(pool);
        if (pool != null) Destroy(pool);
    }

    private IEnumerator Fly(GameObject ball, Vector3 from, Vector3 to, float time)
    {
        for (float t = 0f; t < time && ball != null; t += Time.deltaTime)
        {
            float f = t / time;
            ball.transform.position = Vector3.Lerp(from, to, f) + Vector3.up * Mathf.Sin(f * Mathf.PI) * 3f * K;
            PatternFx.Motes(ball.transform.position, 0.25f, 0.2f, Fx, K, 70f);
            yield return null;
        }
    }

    protected override void ClearPattern()
    {
        base.ClearPattern();
        _heat = -1;
        ClearShocks();
        foreach (var g in _slag) if (g != null) Destroy(g);
        _slag.Clear();
        // Animate가 멈춰 있는 동안(되감기·사망)에도 달아오른 타일이 남지 않게
        if (_tileGlow != null) foreach (var t in _tileGlow) if (t[0] != null) t[0].enabled = false;
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        foreach (var t in _tanks) if (t != null) Destroy(t.gameObject);
        if (_tileGlow != null) foreach (var t in _tileGlow) if (t[0] != null) Destroy(t[0].gameObject);
    }
}
