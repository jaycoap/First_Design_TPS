using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>행성 맵의 퍼즐 틀. 풀리면 <see cref="Solved"/>가 켜지고 그대로 남는다.</summary>
public abstract class Puzzle : MonoBehaviour
{
    public bool Solved { get; private set; }
    public float Progress01 { get; protected set; }

    protected float K { get; private set; }
    protected Color Accent { get; private set; }
    protected Transform Player { get; private set; }

    protected static T Create<T>(PlanetLevel level, Transform player) where T : Puzzle
    {
        var go = new GameObject(typeof(T).Name);
        go.transform.SetParent(level.root, false);
        var p = go.AddComponent<T>();
        p.K = level.K;
        p.Accent = level.info.accent;
        p.Player = player;
        return p;
    }

    protected void Solve()
    {
        if (Solved) return;
        Solved = true;
        Progress01 = 1f;
        GameSfx.Play(Sfx.TimeSupport, volume: 0.8f, pitch: 1.2f);
    }

    /// <summary>플레이어와 spot이 같은 방에 있는가 — 안내가 벽 너머로 비치지 않게.</summary>
    protected bool SameRoom(Vector3 spot)
        => PlanetLevel.Current == null || PlanetLevel.Current.RoomAt(Player.position) == PlanetLevel.Current.RoomAt(spot);

    protected float Flat(Vector3 a, Vector3 b)
    {
        a.y = b.y;
        return Vector3.Distance(a, b) / K;
    }
}

/// <summary>쏘아 맞힐 수 있는 퍼즐 조각.</summary>
public class ShootTarget : MonoBehaviour, IDamageable
{
    public Action OnShot;
    public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal) => OnShot?.Invoke();
}

/// <summary>
/// 두 발판 — 둘을 동시에 밟고 있어야 한다. 과거의 나는 5초 전의 나를 그대로 따라 걷는다.
/// 첫 발판에 잠시 서 있다가 5초 안에 다른 발판으로 가면, 뒤따라온 과거의 내가 첫 발판을 밟아 준다.
/// </summary>
public class PlatePuzzle : Puzzle
{
    private const float Radius = 1.05f, HoldTime = 0.7f;
    private Vector3[] _spots;
    private Renderer[][] _glow;
    private LineRenderer _link;
    private PlayerTimeGhost _ghost;
    private float _held;
    private readonly float[] _since = { -1f, -1f }, _left = { -1f, -1f };   // 마지막으로 발판에 선 때와 내려온 때

    public static PlatePuzzle Spawn(PlanetLevel level, Transform player, Vector3 a, Vector3 b)
    {
        var p = Create<PlatePuzzle>(level, player);
        p._ghost = player.GetComponent<PlayerTimeGhost>();
        p._spots = new[] { a, b };
        p._glow = new Renderer[2][];
        for (int i = 0; i < 2; i++)
        {
            var at = Kit.Anchor("Plate" + i, p.transform, p._spots[i]);
            Kit.Spawn("Plate", at, p.K, new Vector3(1.9f, 0.06f, 1.9f));
            p._glow[i] = Kit.MakeGlow(Kit.Spawn("PlateGlow", at, p.K, new Vector3(1.3f, 0.09f, 1.3f)));
        }
        p._link = Kit.Line(p.transform, "Link", 0.05f * p.K, level.info.accent);
        p._link.SetPosition(0, a + Vector3.up * 0.05f * p.K);
        p._link.SetPosition(1, b + Vector3.up * 0.05f * p.K);
        return p;
    }

    private void Update()
    {
        Vector3 ghost = default;
        bool hasGhost = _ghost != null && _ghost.TryGetGhostState(out ghost, out _);
        if (!Solved) Guide(hasGhost, ghost);
        int on = 0;
        for (int i = 0; i < 2; i++)
        {
            bool me = Flat(Player.position, _spots[i]) < Radius, past = hasGhost && Flat(ghost, _spots[i]) < Radius;
            bool pressed = Solved || me || past;
            if (pressed) on++;
            Kit.Tint(_glow[i], past && !me && !Solved ? new Color(0.5f, 0.85f, 1f) : pressed ? Color.Lerp(Accent, Color.white, 0.4f) : Accent,
                     pressed ? 3.5f : 0.7f + 0.3f * Mathf.Sin(Time.time * 3f));
        }
        _held = on == 2 ? _held + Time.deltaTime : 0f;
        if (!Solved) Progress01 = Mathf.Max(on * 0.5f, 0f);
        float a = Solved ? 0.8f : on == 1 ? 0.35f : 0.12f;
        _link.startColor = _link.endColor = new Color(Accent.r, Accent.g, Accent.b, a);
        if (_held > HoldTime) Solve();
    }

    /// <summary>발판 위에 지금 할 일을 띄운다 — 어디에 설지, 과거의 내가 언제 도착하는지.</summary>
    private void Guide(bool hasGhost, Vector3 ghost)
    {
        if (_ghost == null || !SameRoom(_spots[0]) || Mathf.Min(Flat(Player.position, _spots[0]), Flat(Player.position, _spots[1])) > 9f) return;
        if (TimeShiftController.RewindActive) { _since[0] = _since[1] = _left[0] = _left[1] = -1f; return; }
        float now = Time.time, delay = _ghost.Delay;
        int stood = -1;   // 과거의 내가 곧 밟아 줄(또는 밟고 있는) 발판
        for (int i = 0; i < 2; i++)
        {
            bool me = Flat(Player.position, _spots[i]) < Radius;
            if (me && _since[i] <= _left[i]) _since[i] = now;
            if (me) _left[i] = now - 0.001f;
            if (_since[i] > 0f && now < _left[i] + delay && _left[i] - _since[i] > 0.5f && (stood < 0 || _since[i] > _since[stood])) stood = i;
        }
        for (int i = 0; i < 2; i++)
        {
            Vector3 at = _spots[i] + Vector3.up * 1.2f * K;
            bool past = hasGhost && Flat(ghost, _spots[i]) < Radius;
            if (i == stood)
            {
                int wait = Mathf.CeilToInt(_since[i] + delay - now);
                Coach.Tag(_glow[i], at, wait > 0 && !past ? $"과거의 나  {wait}" : "과거의 나", wait > 0 && !past ? $"PAST SELF  {wait}" : "PAST SELF", new Color(0.6f, 0.9f, 1f), 22);
            }
            else if (stood >= 0) Coach.Tag(_glow[i], at, "이제 이쪽으로", "NOW STAND HERE", new Color(1f, 0.88f, 0.45f), 22);
            else if (Flat(Player.position, _spots[i]) <= Flat(Player.position, _spots[1 - i])) Coach.Tag(_glow[i], at, "먼저 여기에", "STAND HERE FIRST", new Color(1f, 0.88f, 0.45f), 22);
        }
    }
}

/// <summary>
/// 기억 신호 — 기둥들이 차례로 빛난 뒤, 같은 차례로 쏘아야 한다. 틀리면 처음부터 다시 보여 준다.
/// 맞은 기둥은 켜진 채 남으므로 연사가 한 기둥에 여러 발 꽂혀도 틀린 것으로 치지 않는다.
/// </summary>
public class SequencePuzzle : Puzzle
{
    private Renderer[][] _glow;
    private int[] _order;
    private int _next, _lit = -1;
    private bool _showing;
    private float _lastShot, _wrongUntil;
    public Action OnWrong;

    public static SequencePuzzle Spawn(PlanetLevel level, Transform player, int length, params Vector3[] spots)
    {
        var p = Create<SequencePuzzle>(level, player);
        p._glow = new Renderer[spots.Length][];
        for (int i = 0; i < spots.Length; i++)
        {
            int index = i;
            var at = Kit.Anchor("Node" + i, p.transform, spots[i]);
            Kit.Spawn("Beacon", at, p.K, new Vector3(0.5f, 1.3f, 0.5f));
            var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
            DestroyImmediate(orb.GetComponent<Collider>());
            orb.SetParent(at, false);
            orb.localPosition = Vector3.up * 1.95f * p.K;
            orb.localScale = Vector3.one * 0.5f * p.K;
            p._glow[i] = Kit.MakeGlow(orb);
            Kit.Box(at, p.K, new Vector3(0f, 1.2f, 0f), new Vector3(0.8f, 2.4f, 0.8f));
            at.gameObject.AddComponent<ShootTarget>().OnShot = () => p.Hit(index);
        }
        // 같은 기둥을 두 번 쓰지 않는 무작위 순서
        var pool = new List<int>();
        for (int i = 0; i < spots.Length; i++) pool.Add(i);
        p._order = new int[Mathf.Min(length, spots.Length)];
        for (int i = 0; i < p._order.Length; i++)
        {
            int j = UnityEngine.Random.Range(0, pool.Count);
            p._order[i] = pool[j];
            pool.RemoveAt(j);
        }
        p.StartCoroutine(p.Show());
        return p;
    }

    /// <summary>다음에 쏘아야 할 기둥의 자리(점검용).</summary>
    public Vector3 NextSpot => transform.GetChild(_order[Mathf.Min(_next, _order.Length - 1)]).position + Vector3.up * 1.9f * K;
    public bool Showing => _showing;

    private IEnumerator Show()
    {
        _showing = true;
        _next = 0;
        yield return new WaitForSeconds(1f);
        int number = 0;
        foreach (int i in _order)
        {
            _lit = i;
            number++;
            if (SameRoom(transform.GetChild(i).position)) Coach.Pop(transform.GetChild(i).position + Vector3.up * 2.3f * K, number.ToString(), number.ToString(), Color.white, 44, 1.1f);
            GameSfx.PlayAt(Sfx.Impact, transform.GetChild(i).position, volume: 0.9f, pitch: 0.7f + 0.2f * i);
            yield return new WaitForSeconds(0.6f);
            _lit = -1;
            yield return new WaitForSeconds(0.2f);
        }
        _showing = false;
        _lastShot = Time.time;
    }

    private void Hit(int i)
    {
        if (Solved || _showing || Time.time < _wrongUntil) return;
        _lastShot = Time.time;
        for (int j = 0; j < _next; j++) if (_order[j] == i) return;   // 이미 켠 기둥
        if (_order[_next] == i)
        {
            _next++;
            Progress01 = (float)_next / _order.Length;
            Coach.Pop(transform.GetChild(i).position + Vector3.up * 2.3f * K, _next.ToString(), _next.ToString(), new Color(0.6f, 1f, 0.7f), 44, 1.1f);
            GameSfx.PlayAt(Sfx.CritImpact, transform.GetChild(i).position, pitch: 0.8f + 0.15f * _next);
            if (_next == _order.Length) Solve();
            return;
        }
        _next = 0;
        Progress01 = 0f;
        _wrongUntil = Time.time + 0.8f;
        GameSfx.Play(Sfx.BossTeleport, volume: 0.5f, pitch: 0.6f);
        OnWrong?.Invoke();
        StartCoroutine(Show());
    }

    private void Update()
    {
        if (!Solved && !_showing && SameRoom(transform.GetChild(_order[0]).position))
            Coach.Show("shoot_order", "RMB LMB", "빛난 차례대로 쏘기", "Shoot in the same order", null, () => _next > 0 || Solved);
        // 헷갈려 멈춰 있으면 다시 보여 준다
        if (!Solved && !_showing && _next == 0 && Time.time - _lastShot > 6f) StartCoroutine(Show());
        for (int i = 0; i < _glow.Length; i++)
        {
            bool done = Solved || Array.IndexOf(_order, i, 0, _next) >= 0;
            if (Time.time < _wrongUntil) Kit.Tint(_glow[i], new Color(1f, 0.1f, 0.08f), 3f);
            else if (_lit == i || done) Kit.Tint(_glow[i], Color.Lerp(Accent, Color.white, 0.12f), 2f);
            else Kit.Tint(_glow[i], Accent, 0.18f);
        }
    }
}

/// <summary>빛을 프리즘으로 꺾어 수신기까지 잇는다. 프리즘은 쏠 때마다 45도씩 돈다.</summary>
public class PrismPuzzle : Puzzle
{
    private const float BeamHeight = 1.1f, HoldTime = 0.8f;
    private class Prism { public Transform t; public int facing; public float turned, yaw; }

    private Vector3 _from, _receiver;
    private Vector3 _dir;
    private readonly List<Prism> _prisms = new List<Prism>();
    private int[] _answer;
    private LineRenderer _beam;
    private Renderer[] _receiverGlow;
    private float _held;
    private int _turns;
    private LevelRoom _room;

    /// <param name="emitterFacing">0=북, 시계 방향으로 45도 단위</param>
    /// <param name="answer">각 프리즘이 향해야 할 방향(같은 단위). 처음에는 일부러 어긋나게 둔다</param>
    public static PrismPuzzle Spawn(PlanetLevel level, LevelRoom room, Transform player, Vector3 emitter, int emitterFacing,
                                    Vector3[] prisms, int[] answer, Vector3 receiver)
    {
        var p = Create<PrismPuzzle>(level, player);
        p._room = room;
        p._from = emitter;
        p._dir = Facing(emitterFacing);
        p._receiver = receiver;
        p._answer = answer;
        var e = Kit.Anchor("Emitter", p.transform, emitter, emitterFacing * 45f);
        Kit.Spawn("Emitter", e, p.K, new Vector3(0.7f, 1.4f, 0.7f));
        Kit.Box(e, p.K, new Vector3(0f, 0.7f, 0f), new Vector3(0.7f, 1.4f, 0.7f));
        var r = Kit.Anchor("Receiver", p.transform, receiver);
        Kit.Spawn("Receiver", r, p.K, new Vector3(0.8f, 1.5f, 0.8f));
        Kit.Box(r, p.K, new Vector3(0f, 0.75f, 0f), new Vector3(0.8f, 1.5f, 0.8f));
        var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
        DestroyImmediate(orb.GetComponent<Collider>());
        orb.SetParent(r, false);
        orb.localPosition = Vector3.up * 1.85f * p.K;
        orb.localScale = Vector3.one * 0.4f * p.K;
        p._receiverGlow = Kit.MakeGlow(orb);

        for (int i = 0; i < prisms.Length; i++)
        {
            var q = new Prism { t = Kit.Anchor("Prism" + i, p.transform, prisms[i]), facing = (answer[i] + 3 + i * 2) % 8 };
            if (q.facing == answer[i]) q.facing = (q.facing + 1) % 8;
            q.yaw = q.facing * 45f;
            Kit.Spawn("Prism", q.t, p.K, new Vector3(0.45f, 1.6f, 0.9f));
            Kit.Box(q.t, p.K, new Vector3(0f, 0.9f, 0f), new Vector3(0.9f, 1.8f, 0.9f));
            // 나가는 방향을 알려 주는 짧은 화살
            var tip = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            DestroyImmediate(tip.GetComponent<Collider>());
            tip.SetParent(q.t, false);
            tip.localPosition = new Vector3(0f, 0.07f, 0.85f) * p.K;
            tip.localScale = new Vector3(0.12f, 0.03f, 0.7f) * p.K;
            Kit.Tint(Kit.MakeGlow(tip), p.Accent, 2f);
            q.t.gameObject.AddComponent<ShootTarget>().OnShot = () => p.Turn(q);
            p._prisms.Add(q);
        }
        p._beam = Kit.Line(p.transform, "Beam", 0.16f * p.K, level.info.accent);
        return p;
    }

    private static Vector3 Facing(int f) => Quaternion.Euler(0f, f * 45f, 0f) * Vector3.forward;

    private void Turn(Prism q)
    {
        if (Solved || Time.time - q.turned < 0.28f) return;   // 연사 한 번에 여러 칸 돌지 않게
        q.turned = Time.time;
        q.facing = (q.facing + 1) % 8;
        _turns++;
        GameSfx.PlayAt(Sfx.Reload, q.t.position, volume: 0.6f, pitch: 1.4f);
    }

    /// <summary>아직 답과 다른 첫 프리즘(점검용). 모두 맞으면 null.</summary>
    public Transform FirstWrong
    {
        get
        {
            for (int i = 0; i < _prisms.Count; i++) if (_prisms[i].facing != _answer[i]) return _prisms[i].t;
            return null;
        }
    }

    private void Update()
    {
        foreach (var q in _prisms)
        {
            q.yaw = Mathf.MoveTowardsAngle(q.yaw, q.facing * 45f, 420f * Time.deltaTime);
            q.t.rotation = Quaternion.Euler(0f, q.yaw, 0f);
        }

        if (!Solved && _turns == 0 && _room.Contains(Player.position))
        {
            Transform near = _prisms[0].t;
            foreach (var q in _prisms) if (Flat(Player.position, q.t.position) < Flat(Player.position, near.position)) near = q.t;
            Coach.Show("shoot_prism", "RMB LMB", "쏘면 돌아간다", "Shoot to turn it", () => near != null ? near.position + Vector3.up * 1.9f * K : (Vector3?)null, () => _turns > 0);
        }

        var points = new List<Vector3> { _from };
        Vector3 at = _from, dir = _dir;
        var used = new HashSet<Prism>();
        bool reached = false;
        while (true)
        {
            float best = float.MaxValue;
            Prism hit = null;
            bool end = false;
            foreach (var q in _prisms)
                if (!used.Contains(q) && Along(at, dir, q.t.position, out float d) && d < best) { best = d; hit = q; }
            if (Along(at, dir, _receiver, out float rd) && rd < best) { best = rd; hit = null; end = true; }
            if (end) { points.Add(_receiver); reached = true; break; }
            if (hit == null) { points.Add(ToWall(at, dir)); break; }
            used.Add(hit);
            points.Add(hit.t.position);
            at = hit.t.position;
            dir = Facing(hit.facing);
        }
        _beam.positionCount = points.Count;
        for (int i = 0; i < points.Count; i++) _beam.SetPosition(i, points[i] + Vector3.up * BeamHeight * K);
        float a = reached ? 1f : 0.55f + 0.1f * Mathf.Sin(Time.time * 9f);
        _beam.startColor = _beam.endColor = Color.Lerp(Accent, Color.white, reached ? 0.5f : 0.15f) * new Color(1f, 1f, 1f, a);
        Kit.Tint(_receiverGlow, reached ? Color.Lerp(Accent, Color.white, 0.4f) : Accent, reached ? 4f : 0.25f);

        if (!Solved) Progress01 = (float)used.Count / (_prisms.Count + 1);
        _held = reached ? _held + Time.deltaTime : 0f;
        if (_held > HoldTime) Solve();
    }

    private bool Along(Vector3 from, Vector3 dir, Vector3 target, out float dist)
    {
        Vector3 d = target - from;
        d.y = 0f;
        dist = Vector3.Dot(d, dir);
        return dist > 0.3f * K && (d - dir * dist).magnitude < 0.4f * K;
    }

    private Vector3 ToWall(Vector3 p, Vector3 dir)
    {
        float step = 0.25f * K;
        for (int i = 0; i < 200 && _room.Contains(p + dir * step, 0.15f * K); i++) p += dir * step;
        return p;
    }
}

/// <summary>
/// 시간의 균열 — 무너져 내린 잔해가 길을 막고 있다. 곁에서 크로노 브레이크(T)를 쓰면 잔해의 시간도 함께 되감겨
/// 무너지기 전의 자리로 돌아간다.
/// </summary>
public class TimeRift : Puzzle
{
    private const float Range = 9f;
    private readonly List<(Transform t, Vector3 fallen, Quaternion fallenRot, Vector3 whole)> _pieces = new List<(Transform, Vector3, Quaternion, Vector3)>();
    private BoxCollider _block;
    private Renderer[] _glow;
    private LineRenderer _ring;
    private bool _rewinding;
    private float _w;

    /// <summary>door 앞(플레이어가 오는 쪽 방 안)에 잔해를 쌓는다.</summary>
    public static TimeRift Spawn(PlanetLevel level, Transform player, LevelRoom room, LevelDoor door)
    {
        var p = Create<TimeRift>(level, player);
        Vector3 inward = room.Center - door.transform.position;
        Vector3 n = door.transform.forward;
        if (Vector3.Dot(inward, n) < 0f) n = -n;
        p.transform.SetPositionAndRotation(door.transform.position + n * 1.3f * p.K, Quaternion.LookRotation(n));
        p._block = Kit.Box(p.transform, p.K, new Vector3(0f, 1.6f, -0.2f), new Vector3(4.2f, 3.2f, 1.9f));

        var rng = new System.Random(door.name.GetHashCode());
        float R(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
        for (int i = 0; i < 16; i++)
        {
            var at = Kit.Anchor("Rubble", p.transform, p.transform.position);
            bool model = i % 4 == 0 && Kit.Has("Rubble");
            if (model) Kit.Spawn("Rubble", at, p.K, Vector3.one);
            else
            {
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
                DestroyImmediate(box.GetComponent<Collider>());
                box.SetParent(at, false);
                box.localScale = new Vector3(R(0.5f, 1.3f), R(0.25f, 0.6f), R(0.4f, 1f)) * p.K;
                box.GetComponent<Renderer>().sharedMaterial = Resources.Load<Material>("Planets/Materials/Trim_" + level.info.key);
            }
            Vector3 fallen = p.transform.TransformPoint(new Vector3(R(-1.7f, 1.7f), model ? 0f : R(0.1f, 2.4f) * (1f - i / 26f), R(-0.7f, 0.6f)) * p.K);
            Quaternion rot = Quaternion.Euler(model ? 0f : R(-40f, 40f), R(0f, 360f), model ? 0f : R(-40f, 40f));
            Vector3 whole = p.transform.TransformPoint(new Vector3(R(-1.9f, 1.9f), room.height / p.K - R(0.05f, 0.25f), R(-0.9f, 0.4f)) * p.K);
            at.SetPositionAndRotation(fallen, rot);
            p._pieces.Add((at, fallen, rot, whole));
        }
        // 흐릿하게 떨리는 균열 고리
        p._ring = Kit.Line(p.transform, "Rift", 0.05f * p.K, new Color(0.5f, 0.9f, 1f), 40);
        p._ring.loop = true;
        Kit.Lamp(p.transform, new Vector3(0f, 1.6f, 1f), new Color(0.45f, 0.85f, 1f), 6f, 3f, p.K);
        return p;
    }

    public bool InRange => Flat(Player.position, transform.position) < Range;

    private void Update()
    {
        for (int i = 0; i < 40; i++)
        {
            float a = i * Mathf.PI * 2f / 40f, r = 1.35f + 0.08f * Mathf.Sin(a * 5f + Time.time * 4f);
            _ring.SetPosition(i, transform.TransformPoint(new Vector3(Mathf.Cos(a) * r, 1.6f + Mathf.Sin(a) * r, 0.95f) * K));
        }
        if (Solved) return;
        if (TimeShiftController.RewindActive && (InRange || _rewinding)) _rewinding = true;
        if (!_rewinding)
        {
            if (Flat(Player.position, transform.position) < 6f)
                Coach.Show("rift", "T", "곁에서 되감기", "Rewind near it", () => InRange ? transform.position + Vector3.up * 1.7f * K : (Vector3?)null, () => _rewinding);
            return;
        }

        _w += Time.deltaTime / 2.2f;
        Progress01 = Mathf.Clamp01(_w);
        float e = Mathf.SmoothStep(0f, 1f, _w);
        foreach (var q in _pieces)
            q.t.SetPositionAndRotation(Vector3.Lerp(q.fallen, q.whole, e), Quaternion.Slerp(q.fallenRot, Quaternion.identity, e));
        if (_w < 1f) return;
        _block.enabled = false;
        _ring.enabled = false;
        Solve();
    }
}

/// <summary>전지를 찾아 습득하고 소켓에 장착한다. 습득한 전지는 몸에 달지 않고 챙긴 것으로만 친다.</summary>
public class CellPuzzle : Puzzle
{
    private Transform _cell;
    private Renderer[] _socketGlow;
    private bool _carried;

    public static CellPuzzle Spawn(PlanetLevel level, Transform player, Vector3 cell, Vector3 socket, float socketYaw)
    {
        var p = Create<CellPuzzle>(level, player);
        p._cell = Kit.Anchor("Cell", p.transform, cell);
        Kit.Spawn("Cell", p._cell, p.K, new Vector3(0.4f, 0.75f, 0.4f));
        Kit.Lamp(p._cell, new Vector3(0f, 0.8f, 0f), p.Accent, 4f, 2.5f, p.K);
        Interactable.Attach(p._cell.gameObject, 1.8f * p.K, "전지 습득", "TAKE CELL", p.Take, () => !p._carried && !p.Solved);

        var s = Kit.Anchor("Socket", p.transform, socket, socketYaw);
        Kit.Spawn("Socket", s, p.K, new Vector3(0.9f, 1.1f, 0.6f));
        Kit.Box(s, p.K, new Vector3(0f, 0.55f, 0f), new Vector3(0.9f, 1.1f, 0.6f));
        var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
        DestroyImmediate(orb.GetComponent<Collider>());
        orb.SetParent(s, false);
        orb.localPosition = Vector3.up * 1.5f * p.K;
        orb.localScale = Vector3.one * 0.25f * p.K;
        p._socketGlow = Kit.MakeGlow(orb);
        Interactable.Attach(s.gameObject, 2.2f * p.K, "전지 장착", "INSERT CELL", () => p.Insert(s), () => p._carried && !p.Solved);
        return p;
    }

    public bool Carried => _carried;
    public Vector3 CellPosition => _cell.position;
    /// <summary>지금 가야 할 곳 — 전지를 들기 전엔 전지, 든 뒤엔 소켓.</summary>
    public Vector3 Goal => _carried ? transform.Find("Socket").position : _cell.position;

    private void Take()
    {
        _carried = true;
        Progress01 = 0.5f;
        _cell.gameObject.SetActive(false);
        PatternFx.Hoop(_cell.position, 0.9f, Accent, 0.12f, 0.45f, K);
        GameSfx.Play(Sfx.Reload, pitch: 0.7f);
    }

    private void Insert(Transform socket)
    {
        _carried = false;
        _cell.gameObject.SetActive(true);
        _cell.SetPositionAndRotation(socket.position + Vector3.up * 1.1f * K, socket.rotation);
        Solve();
    }

    private void LateUpdate()
    {
        Kit.Tint(_socketGlow, Solved ? Color.Lerp(Accent, Color.white, 0.4f) : new Color(1f, 0.15f, 0.1f), Solved ? 4f : 1.5f + Mathf.Sin(Time.time * 4f));
    }
}

/// <summary>흩어진 스위치를 제한 시간 안에 모두 켠다. 늦으면 전부 꺼진다.</summary>
public class SwitchPuzzle : Puzzle
{
    private float _limit, _started = -1f;
    private bool[] _on;
    private Renderer[][] _glow;

    public static SwitchPuzzle Spawn(PlanetLevel level, Transform player, float seconds, string ko, string en, params Vector3[] spots)
    {
        var p = Create<SwitchPuzzle>(level, player);
        p._limit = seconds;
        p._on = new bool[spots.Length];
        p._glow = new Renderer[spots.Length][];
        for (int i = 0; i < spots.Length; i++)
        {
            int index = i;
            var room = level.RoomAt(spots[i]);
            // 가장 가까운 벽을 등지게 세운다
            Vector3 c = room.Center - spots[i];
            float yaw = Mathf.Abs(c.x) / room.Size.x > Mathf.Abs(c.z) / room.Size.z ? (c.x > 0f ? 90f : -90f) : (c.z > 0f ? 0f : 180f);
            var at = Kit.Anchor("Switch" + i, p.transform, spots[i], yaw);
            Kit.Spawn("Terminal", at, p.K, new Vector3(0.8f, 1.1f, 0.5f));
            p._glow[i] = Kit.MakeGlow(Kit.Spawn("TerminalScreen", at, p.K, new Vector3(0.6f, 1.2f, 0.3f)));
            Kit.Box(at, p.K, new Vector3(0f, 0.6f, 0f), new Vector3(0.8f, 1.2f, 0.6f));
            Interactable.Attach(at.gameObject, 2.1f * p.K, ko, en, () => p.Press(index), () => !p.Solved && !p._on[index]);
        }
        return p;
    }

    public float Remain => _started < 0f ? _limit : Mathf.Max(0f, _limit - (Time.time - _started));
    public bool Running => _started >= 0f && !Solved;

    /// <summary>아직 켜지 않은 스위치 가운데 가장 가까운 것.</summary>
    public Vector3 Nearest
    {
        get
        {
            Vector3 best = transform.GetChild(0).position;
            float dist = float.MaxValue;
            for (int i = 0; i < _on.Length; i++)
            {
                if (_on[i]) continue;
                float d = Flat(Player.position, transform.GetChild(i).position);
                if (d < dist) { dist = d; best = transform.GetChild(i).position; }
            }
            return best;
        }
    }

    private void Press(int i)
    {
        if (_started < 0f) _started = Time.time;
        _on[i] = true;
        GameSfx.PlayAt(Sfx.Reload, transform.GetChild(i).position, pitch: 0.9f);
        int n = 0;
        foreach (bool b in _on) if (b) n++;
        Progress01 = (float)n / _on.Length;
        if (n == _on.Length) Solve();
    }

    private void Update()
    {
        if (Running && Remain <= 0f)
        {
            _started = -1f;
            Array.Clear(_on, 0, _on.Length);
            Progress01 = 0f;
            GameSfx.Play(Sfx.BossTeleport, volume: 0.5f, pitch: 0.6f);
        }
        for (int i = 0; i < _on.Length; i++)
            Kit.Tint(_glow[i], _on[i] || Solved ? Accent : new Color(1f, 0.2f, 0.1f), _on[i] || Solved ? 3f : 1.2f + 0.6f * Mathf.Sin(Time.time * 5f));
    }
}

/// <summary>
/// 에테르 방전 장벽 — 복도를 가로지르는 광선이 켜졌다 꺼졌다 한다. 켜지기 전에 가는 선이 먼저 보인다.
/// sweep을 주면 켜진 채로 앞뒤로 훑는다(구르기의 무적으로 통과한다).
/// </summary>
public class HazardGate : MonoBehaviour
{
    private const int Beams = 4;
    private const float Damage = 15f, Warn = 0.55f;
    private float _k, _on, _off, _phase, _half, _sweep, _nextHit;
    private Vector3 _home;
    private Transform _player;
    private LineRenderer[] _lines;
    private Color _color;
    private bool _wasOn;

    /// <summary>한동안 꺼 둔다(퍼즐로 전원을 내렸을 때).</summary>
    public bool Off { get; set; }

    public static HazardGate Spawn(PlanetLevel level, Transform player, Vector3 at, Vector3 forward, float halfWidth, float on, float off, float phase, float sweep = 0f)
    {
        var go = new GameObject("HazardGate");
        go.transform.SetParent(level.root, false);
        go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(forward));
        var g = go.AddComponent<HazardGate>();
        g._k = level.K;
        g._player = player;
        g._home = at;
        g._half = halfWidth;
        g._on = on;
        g._off = off;
        g._phase = phase;
        g._sweep = sweep;
        g._color = Color.Lerp(level.info.accent, new Color(1f, 0.25f, 0.1f), 0.45f);
        g._lines = new LineRenderer[Beams];
        for (int i = 0; i < Beams; i++) g._lines[i] = Kit.Line(go.transform, "Beam" + i, 0.12f * level.K, g._color);
        foreach (float side in new[] { -1f, 1f })
        {
            var post = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            DestroyImmediate(post.GetComponent<Collider>());
            post.SetParent(go.transform, false);
            post.localPosition = new Vector3(side * halfWidth, 1.1f, 0f) * level.K;
            post.localScale = new Vector3(0.16f, 2.2f, 0.3f) * level.K;
            post.GetComponent<Renderer>().sharedMaterial = Resources.Load<Material>("Planets/Materials/Trim_" + level.info.key);
        }
        return g;
    }

    private void Update()
    {
        float cycle = _on + _off, t = Mathf.Repeat(Time.time + _phase, cycle);
        bool on = !Off && (t < _on || _off <= 0f), warn = !Off && !on && t > cycle - Warn;
        if (_sweep > 0f)
            transform.position = _home + transform.forward * (Mathf.PingPong(Time.time * 0.32f + _phase, 1f) * 2f - 1f) * _sweep * _k;
        if (on && !_wasOn) GameSfx.PlayAt(Sfx.BossLaser, transform.position, volume: 0.18f, pitch: 1.7f);
        _wasOn = on;

        for (int i = 0; i < Beams; i++)
        {
            var l = _lines[i];
            l.enabled = on || warn;
            if (!l.enabled) continue;
            float y = 0.3f + i * 0.55f;
            l.SetPosition(0, transform.TransformPoint(new Vector3(-_half, y, 0f) * _k));
            l.SetPosition(1, transform.TransformPoint(new Vector3(_half, y, 0f) * _k));
            l.startWidth = l.endWidth = (on ? 0.17f + 0.03f * Mathf.Sin(Time.time * 40f + i) : 0.03f) * _k;
        }

        if (!Off && Flat(_player.position) < 3.5f)
            Coach.Show("hazard", "SHIFT", "구르는 동안은 맞지 않는다", "Rolling passes through", () => this != null && !Off ? transform.position + Vector3.up * 1.3f * _k : (Vector3?)null, () => _player.GetComponent<PlayerController>().IsRolling);

        if (!on || ChapterController.Locked || TimeShiftController.RewindActive || Time.time < _nextHit) return;
        Vector3 p = transform.InverseTransformPoint(_player.position) / _k;
        if (Mathf.Abs(p.z) > 0.34f || Mathf.Abs(p.x) > _half || p.y > 2.2f) return;
        var controller = _player.GetComponent<PlayerController>();
        if (controller.IsInvulnerable) return;
        _nextHit = Time.time + 0.8f;
        _player.GetComponent<IDamageable>().TakeDamage(Damage * Balance.EnemyDamage, _player.position, -transform.forward);
    }

    private float Flat(Vector3 p)
    {
        p.y = transform.position.y;
        return Vector3.Distance(p, transform.position) / _k;
    }
}
