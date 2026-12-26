using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 점프 구간 — 바닥이 꺼진 방에 발판을 띄운다. 떨어지면 조금 다치고 마지막으로 디딘 고정 발판에서 다시 한다.
/// 떨어지는 도중에 T로 되감아 되돌아가는 것도 된다(되감기는 원래 나의 자리를 옮긴다).
///  고정 / 움직이는(두 점 사이를 오간다) / 무너지는(밟으면 잠시 뒤 떨어졌다가 되돌아온다) 발판이 있다.
/// </summary>
public class JumpMap : MonoBehaviour
{
    private enum Kind { Fixed, Moving, Crumbling }

    private class Pad
    {
        public Kind kind;
        public Transform t;
        public Vector3 home, to, half;
        public float period, touched = -99f;
        public Collider box;
        public Renderer[] glow;
        public Vector3 last;
    }

    private const float FallDamage = 12f, CrumbleDelay = 0.75f, CrumbleGone = 2.4f;

    private readonly List<Pad> _pads = new List<Pad>();
    private float _k;
    private LevelRoom _room;
    private Transform _player;
    private CharacterController _cc;
    private PlayerStats _stats;
    private Material _trim;
    private Color _accent;
    private Vector3 _safe;
    private bool _hasSafe;

    public static JumpMap Create(PlanetLevel level, LevelRoom room, Transform player)
    {
        var m = new GameObject("JumpMap").AddComponent<JumpMap>();
        m.transform.SetParent(room.root, false);
        m._k = level.K;
        m._room = room;
        m._player = player;
        m._cc = player.GetComponent<CharacterController>();
        m._stats = player.GetComponent<PlayerStats>();
        m._trim = Resources.Load<Material>("Planets/Materials/Trim_" + level.info.key);
        m._accent = level.info.accent;
        // 바닥에서 올라오는 빛
        for (int i = 0; i < 2; i++)
        {
            var at = Kit.Anchor("PitGlow", m.transform, room.At(0.28f + 0.44f * i, 0.5f) + Vector3.down * (PlanetLevel.PitDepth - 1f) * level.K);
            Kit.Lamp(at, Vector3.zero, level.info.accent, 13f, 46f, level.K);
        }
        return m;
    }

    /// <summary>방의 남서쪽 귀퉁이에서 잰 자리(m)와 크기.</summary>
    public JumpMap Ledge(float x, float z, float w, float d, float y = 0f) { Add(Kind.Fixed, x, z, y, w, d); return this; }
    public JumpMap Crumbling(float x, float z, float w, float d, float y = 0f) { Add(Kind.Crumbling, x, z, y, w, d); return this; }
    public JumpMap Moving(float x, float z, float x2, float z2, float w, float d, float period, float y = 0f)
    {
        var p = Add(Kind.Moving, x, z, y, w, d);
        p.to = Spot(x2, z2, y);
        p.period = period;
        return this;
    }

    private Vector3 Spot(float x, float z, float y) => _room.min + new Vector3(x, y - 0.2f, z) * _k;

    private Pad Add(Kind kind, float x, float z, float y, float w, float d)
    {
        var p = new Pad { kind = kind, home = Spot(x, z, y), half = new Vector3(w, 0.4f, d) * 0.5f * _k };
        p.t = Kit.Anchor("Pad", transform, p.home);
        var body = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
        DestroyImmediate(body.GetComponent<Collider>());
        body.SetParent(p.t, false);
        body.localScale = new Vector3(w, 0.4f, d) * _k;
        body.GetComponent<Renderer>().sharedMaterial = _trim;
        var edge = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
        DestroyImmediate(edge.GetComponent<Collider>());
        edge.SetParent(p.t, false);
        edge.localPosition = Vector3.up * 0.13f * _k;
        edge.localScale = new Vector3(w + 0.05f, 0.05f, d + 0.05f) * _k;
        p.glow = Kit.MakeGlow(edge);
        p.box = Kit.Box(p.t, _k, Vector3.zero, new Vector3(w, 0.4f, d));
        p.last = p.home;
        _pads.Add(p);
        return p;
    }

    private int _crumbleTold;

    private void Update()
    {
        bool rewinding = TimeShiftController.RewindActive;
        Vector3 feet = _player.position;
        foreach (var p in _pads)
        {
            Vector3 local = feet - p.t.position;
            bool on = !rewinding && Mathf.Abs(local.x) < p.half.x + 0.15f * _k && Mathf.Abs(local.z) < p.half.z + 0.15f * _k
                      && local.y > 0f && local.y < 0.45f * _k && _cc.isGrounded;
            switch (p.kind)
            {
                case Kind.Fixed:
                    if (on) { _safe = new Vector3(p.home.x, p.home.y + p.half.y + 0.08f * _k, p.home.z); _hasSafe = true; }
                    Kit.Tint(p.glow, _accent, 1.3f);
                    break;

                case Kind.Moving:
                    float w = 0.5f - 0.5f * Mathf.Cos(Time.time * Mathf.PI * 2f / p.period);
                    p.t.position = Vector3.Lerp(p.home, p.to, w);
                    Vector3 step = p.t.position - p.last;
                    p.last = p.t.position;
                    if (on && _cc.enabled)
                    {
                        Physics.SyncTransforms();
                        _cc.Move(step);   // 발판이 나를 태우고 간다
                    }
                    Kit.Tint(p.glow, Color.Lerp(_accent, Color.white, 0.4f), 2f);
                    break;

                case Kind.Crumbling:
                    float since = Time.time - p.touched;
                    if (on && since > CrumbleDelay + CrumbleGone + 0.5f) { p.touched = Time.time; if (_crumbleTold++ < 2) Coach.Pop(p.home + Vector3.up * 0.6f * _k, "무너진다!", "It's crumbling!", new Color(1f, 0.5f, 0.3f)); GameSfx.PlayAt(Sfx.Impact, p.home, volume: 0.6f, pitch: 0.5f); }
                    since = Time.time - p.touched;
                    bool gone = since > CrumbleDelay && since < CrumbleDelay + CrumbleGone;
                    p.box.enabled = !gone;
                    float drop = gone ? Mathf.Min(6f, 10f * (since - CrumbleDelay) * (since - CrumbleDelay)) : 0f;
                    Vector3 shake = since < CrumbleDelay ? new Vector3(Mathf.Sin(Time.time * 60f), 0f, Mathf.Cos(Time.time * 53f)) * 0.03f * _k : Vector3.zero;
                    p.t.position = p.home + shake + Vector3.down * drop * _k;
                    Kit.Tint(p.glow, since < CrumbleDelay ? new Color(1f, 0.15f, 0.08f) : new Color(1f, 0.75f, 0.3f), since < CrumbleDelay ? 3.5f : 1.1f);
                    break;
            }
        }

        if (!rewinding && _room.Contains(feet))
            Coach.Show("jump", "SPACE", "발판 건너뛰기", "Jump across",
                       () => _room.Contains(_player.position) ? _player.position + Vector3.up * 2.1f * _k : (Vector3?)null, () => !_cc.isGrounded && feet.y > _room.min.y + 0.3f * _k && UnityEngine.InputSystem.Keyboard.current?.spaceKey.isPressed == true, 7f);

        if (rewinding || _stats.IsDead || !_room.Contains(feet, -0.5f * _k) || feet.y > _room.min.y - 2.2f * _k) return;
        _stats.TakeDamage(FallDamage * Balance.EnemyDamage, feet, Vector3.up);
        if (_stats.IsDead) return;
        Teleport(_player, _hasSafe ? _safe : NearestLedge(feet));
        GameSfx.Play(Sfx.BossTeleport, volume: 0.6f, pitch: 1.3f);
    }

    /// <summary>아직 어떤 디딤판도 밟지 않고 떨어졌을 때 돌아갈 곳.</summary>
    private Vector3 NearestLedge(Vector3 from)
    {
        Pad best = null;
        float near = float.MaxValue;
        foreach (var p in _pads)
        {
            Vector3 d = p.home - from;
            d.y = 0f;
            if (p.kind != Kind.Fixed || d.sqrMagnitude >= near) continue;
            near = d.sqrMagnitude;
            best = p;
        }
        return best == null ? from : best.home + Vector3.up * (best.half.y + 0.05f * _k);
    }

    public static void Teleport(Transform player, Vector3 to)
    {
        var cc = player.GetComponent<CharacterController>();
        cc.enabled = false;
        player.position = to;
        cc.enabled = true;
        player.GetComponent<PlayerController>().OnTeleported();
        Physics.SyncTransforms();
    }

    /// <summary>발판의 지금 자리(점검용).</summary>
    public Vector3 PadTop(int i) => _pads[i].t.position + Vector3.up * _pads[i].half.y;
    public int PadCount => _pads.Count;
}

/// <summary>
/// 레이저 방의 장치 하나. 세 가지 모양이 있고, 어느 것이든 보고 피할 수 있는 빠르기로만 움직인다.
///  낮은 선 : 무릎 높이의 선이 방을 훑는다 — 뛰어넘는다
///  틈새 벽 : 천장까지 막힌 광선 벽에 틈이 하나 있고, 틈이 좌우로 오간다 — 틈으로 지나간다
///  회전 팔 : 기둥에서 뻗은 낮은 선이 돈다 — 뛰어넘는다
/// </summary>
public class LaserTrap : MonoBehaviour
{
    private enum Kind { Low, Gap, Arm }
    private const float Damage = 14f, Mercy = 0.9f;
    private static float _nextHit;

    private Kind _kind;
    private float _k, _half, _sweep, _speed, _phase, _gap;
    private Vector3 _home;
    private Transform _player;
    private LineRenderer[] _lines;
    private Color _color;

    public bool Off { get; set; }

    /// <summary>forward 쪽으로 ±sweep(m)만큼 오가는, 폭 2*half(m)의 낮은 선.</summary>
    public static LaserTrap Low(PlanetLevel level, Transform player, Vector3 at, Vector3 forward, float half, float sweep, float speed, float phase = 0f)
        => Make(level, player, Kind.Low, at, forward, half, sweep, speed, phase, 0f, 2);
    public static LaserTrap GapWall(PlanetLevel level, Transform player, Vector3 at, Vector3 forward, float half, float gap, float speed, float phase = 0f)
        => Make(level, player, Kind.Gap, at, forward, half, 0f, speed, phase, gap, 10);
    public static LaserTrap Arm(PlanetLevel level, Transform player, Vector3 at, float length, float degreesPerSecond)
        => Make(level, player, Kind.Arm, at, Vector3.forward, length, 0f, degreesPerSecond, 0f, 0f, 2);

    private static LaserTrap Make(PlanetLevel level, Transform player, Kind kind, Vector3 at, Vector3 forward, float half, float sweep, float speed, float phase, float gap, int lines)
    {
        var t = new GameObject("Laser_" + kind).AddComponent<LaserTrap>();
        t.transform.SetParent(level.root, false);
        t.transform.SetPositionAndRotation(at, Quaternion.LookRotation(forward));
        t._kind = kind; t._k = level.K; t._half = half; t._sweep = sweep; t._speed = speed; t._phase = phase; t._gap = gap;
        t._home = at;
        t._player = player;
        t._color = new Color(1f, 0.22f, 0.15f);
        t._lines = new LineRenderer[lines];
        for (int i = 0; i < lines; i++) t._lines[i] = Kit.Line(t.transform, "Beam" + i, 0.13f * level.K, t._color);
        if (kind == Kind.Arm)
        {
            Kit.Spawn("Emitter", t.transform, level.K, new Vector3(0.6f, 1f, 0.6f));
            Kit.Box(t.transform, level.K, new Vector3(0f, 0.7f, 0f), new Vector3(0.7f, 1.4f, 0.7f));
        }
        return t;
    }

    private void Update()
    {
        foreach (var l in _lines) l.enabled = !Off;
        if (Off) return;
        float t = Time.time * _speed + _phase;
        float gapX = 0f;
        switch (_kind)
        {
            case Kind.Low:
                transform.position = _home + transform.forward * Mathf.Sin(t) * _sweep * _k;
                for (int i = 0; i < 2; i++) Beam(i, new Vector3(-_half, 0.22f + 0.24f * i, 0f), new Vector3(_half, 0.22f + 0.24f * i, 0f));
                break;
            case Kind.Gap:
                gapX = Mathf.Sin(t) * (_half - _gap * 0.5f - 0.4f);
                for (int i = 0; i < 5; i++)
                {
                    float y = 0.25f + i * 0.5f;
                    Beam(i * 2, new Vector3(-_half, y, 0f), new Vector3(gapX - _gap * 0.5f, y, 0f));
                    Beam(i * 2 + 1, new Vector3(gapX + _gap * 0.5f, y, 0f), new Vector3(_half, y, 0f));
                }
                break;
            case Kind.Arm:
                transform.rotation = Quaternion.Euler(0f, Time.time * _speed, 0f);
                for (int i = 0; i < 2; i++) Beam(i, new Vector3(-_half, 0.22f + 0.24f * i, 0f), new Vector3(_half, 0.22f + 0.24f * i, 0f));
                break;
        }

        Vector3 away = _player.position - transform.position;
        away.y = 0f;
        if (_kind == Kind.Gap)
        {
            if (away.magnitude < 7f * _k) Coach.Tag(this, transform.TransformPoint(new Vector3(gapX, 1.6f, 0f) * _k), "▼ 틈", "▼ GAP", new Color(0.6f, 1f, 0.7f));
        }
        else if (away.magnitude < 5f * _k)
            Coach.Show("laser_jump", "SPACE", "뛰어넘기", "Jump over", () => this != null && !Off ? transform.position + Vector3.up * 1f * _k : (Vector3?)null,
                       () => UnityEngine.InputSystem.Keyboard.current?.spaceKey.isPressed == true);

        if (Time.time < _nextHit || TimeShiftController.RewindActive || StoryController.StoryActive || ScreenFader.Busy || ChapterController.Locked) return;
        Vector3 p = transform.InverseTransformPoint(_player.position) / _k;
        if (Mathf.Abs(p.z) > 0.3f || Mathf.Abs(p.x) > _half) return;
        if (_kind == Kind.Gap ? Mathf.Abs(p.x - gapX) < _gap * 0.5f - 0.12f : p.y > 0.42f) return;
        if (_player.GetComponent<PlayerController>().IsInvulnerable) return;
        _nextHit = Time.time + Mercy;
        _player.GetComponent<IDamageable>().TakeDamage(Damage * Balance.EnemyDamage, _player.position, -transform.forward);
    }

    private void Beam(int i, Vector3 a, Vector3 b)
    {
        _lines[i].SetPosition(0, transform.TransformPoint(a * _k));
        _lines[i].SetPosition(1, transform.TransformPoint(b * _k));
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => _nextHit = 0f;
}
