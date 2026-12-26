using UnityEngine;

/// <summary>
/// 방과 방 사이의 미닫이문. 잠겨 있지 않으면 플레이어나 그를 쫓는 적이 다가올 때 열리고, 멀어지면 닫힌다.
/// 문 위의 등이 상태를 알려 준다 — 붉은빛은 잠김, 행성의 색은 열 수 있음.
/// </summary>
public class LevelDoor : MonoBehaviour
{
    private const float OpenRange = 3.4f, SlideMeters = 1.45f, SlideTime = 0.45f, DoorScale = 1.06f;
    private static readonly Color LockedColor = new Color(1f, 0.12f, 0.08f);

    public LevelRoom a, b;

    private float _k, _open;
    private bool _wasOpening;
    private Color _accent;
    private Transform _left, _right, _player;
    private Vector3 _leftHome, _rightHome;
    private BoxCollider _block;
    private Renderer[] _lights;
    private Light _lamp;

    /// <summary>이야기가 아직 열어 주지 않은 문.</summary>
    public bool Locked { get; set; }
    /// <summary>전투가 끝날 때까지 잠깐 봉쇄한 문.</summary>
    public bool Sealed { get; set; }
    public bool IsOpen => _open > 0.5f;
    /// <summary>이야기 장면에서 열린 모습을 보여 주는 중.</summary>
    public bool Presented { get; set; }
    /// <summary>열 수 없는 문인가.</summary>
    public bool Shut => Locked || Sealed;

    public LevelRoom Other(LevelRoom r) => r == a ? b : a;

    /// <summary>dir은 a에서 b로 나가는 방향.</summary>
    public static LevelDoor Create(PlanetLevel level, LevelRoom a, LevelRoom b, Vector3 pos, Vector3 dir)
    {
        var go = new GameObject($"Door_{a.id}{b.id}");
        go.transform.SetParent(level.root, false);
        go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(dir));
        var d = go.AddComponent<LevelDoor>();
        d.a = a;
        d.b = b;
        d._k = level.K;
        d._accent = level.info.accent;
        d.Build();
        return d;
    }

    private void Build()
    {
        _left = Half("Door_L", -0.75f);
        _right = Half("Door_R", 0.75f);
        _leftHome = _left.localPosition;
        _rightHome = _right.localPosition;
        _block = Kit.Box(transform, _k, new Vector3(0f, 1.6f, 0f), new Vector3(3f, 3.2f, 0.36f));

        bool own = Kit.Has("Light", "kit_door");
        var lamp = Kit.Spawn("Light", transform, _k, new Vector3(0.9f, 0.09f, 0.52f), "kit_door");
        if (!own) lamp.localPosition = Vector3.up * 3.05f * _k;
        _lights = Kit.MakeGlow(lamp);
        _lamp = Kit.Lamp(transform, new Vector3(0f, 2.7f, 0f), _accent, 5f, 2.4f, _k);
        foreach (var c in GetComponentsInChildren<Collider>()) if (c != _block) Destroy(c);
    }

    private Transform Half(string part, float x)
    {
        bool own = Kit.Has(part, "kit_door");
        var t = Kit.Spawn(part, transform, _k, new Vector3(1.5f, 3.2f, 0.2f), "kit_door");
        if (!own) t.localPosition = Vector3.right * x * _k;
        else
        {
            // 받은 문짝은 폭이 0.5m라 플레이어가 지나갈 만큼(한 짝 1.5m) 늘려 세운다
            var bounds = t.GetComponentInChildren<MeshFilter>().sharedMesh.bounds;
            float stretch = 1.5f / Mathf.Max(0.1f, bounds.size.x);
            t.localScale = Vector3.Scale(t.localScale, new Vector3(stretch, DoorScale, 1f));
            t.localPosition = Vector3.right * (x - bounds.center.x * stretch) * _k;
        }
        return t;
    }

    /// <summary>플레이어를 쫓아 이 문을 지나려는 적이 가까이 있는가.</summary>
    private bool Chaser()
    {
        foreach (var e in EtherEnemy.All)
            if (e != null && !e.IsDead && e.Crossing && (e.transform.position - transform.position).sqrMagnitude < 2.6f * 2.6f * _k * _k) return true;
        return false;
    }

    private void Update()
    {
        if (_player == null)
        {
            var p = FindFirstObjectByType<PlayerController>();
            if (p == null) return;
            _player = p.transform;
        }
        bool shut = Shut;
        Vector3 to = _player.position - transform.position;
        to.y = 0f;
        // 문턱에 서 있는 동안에는 봉쇄돼도 끼지 않게 열어 둔다
        bool inside = to.sqrMagnitude < 1.1f * 1.1f * _k * _k;
        bool want = shut ? inside && _open > 0.5f : to.sqrMagnitude < OpenRange * OpenRange * _k * _k || Presented || Chaser();
        if (want != _wasOpening)
        {
            _wasOpening = want;
            GameSfx.PlayAt(Sfx.BossSwing, transform.position, volume: 0.35f, pitch: want ? 0.55f : 0.45f);
        }
        _open = Mathf.MoveTowards(_open, want ? 1f : 0f, Time.deltaTime / SlideTime);
        float slide = Mathf.SmoothStep(0f, SlideMeters, _open) * _k;
        _left.localPosition = _leftHome + Vector3.left * slide;
        _right.localPosition = _rightHome + Vector3.right * slide;
        _block.enabled = _open < 0.6f;

        Color c = shut ? LockedColor : _accent;
        float pulse = Sealed ? 0.6f + 0.4f * Mathf.Sin(Time.time * 6f) : 1f;
        Kit.Tint(_lights, c, 3.2f * pulse);
        _lamp.color = c;
    }
}
