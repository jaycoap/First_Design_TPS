using BossFX;
using UnityEngine;

/// <summary>
/// 쌍둥이 결정 — 중계기를 막고 있는 에테르 결정 한 쌍. <b>둘이 함께 맞는 동안에만</b> 피해가 들어간다.
/// 하나만 부수고 멈추면 남은 하나의 에테르로 되살아나고, 공격을 멈추면 스스로 아문다.
///
/// 협공(G)의 쓰임을 가르치는 장치다. 과거의 나는 발동할 때 겨눈 대상을 계속 쏘므로, 하나를 과거의 나에게
/// 맡기고 그동안 다른 하나를 직접 쳐야 한다. 막힌 공격도 타임포스는 쌓이므로 협공이 모자라 막히는 일은 없다.
///
/// 최종장의 여섯 봉인도 같은 규칙이다. 모양만 결정 대신 행성을 가둔 고치(ether_pod)로 바뀐다.
/// </summary>
public class TwinCrystal : MonoBehaviour, IDamageable
{
    private const float MaxHealth = 120f;
    /// <summary>짝이 이 시간(초) 안에 맞았어야 피해가 들어간다.</summary>
    private const float LinkTime = 0.7f;
    /// <summary>과거의 나는 약하고 빗나가기도 하므로, 협공 한 번으로 충분히 부서지게 키운다.</summary>
    private const float GhostDamageScale = 3f;
    private const float RegenDelay = 1.4f, RegenPerSecond = 120f;

    private static readonly Color Ether = new Color(0.62f, 0.3f, 1f);

    private Vector3 _shapeScale = Vector3.one;
    private static Material _planetMaterial;
    private float _health = MaxHealth, _unit, _lastHit = -99f, _open = -99f, _brokenAt;
    private TwinCrystal _twin;
    private Transform _shape;
    private Renderer[] _renderers;
    private Collider _collider;
    private LineRenderer _link;
    private MaterialPropertyBlock _mpb;
    private Color _color = Ether;
    private bool _pod;

    /// <summary>한쪽이 부서진 뒤 다른 쪽도 부숴야 하는 시간(초).</summary>
    public const float Window = 3f;

    public bool Broken => _health <= 0f;
    public bool PairSolved => Broken && _twin != null && _twin.Broken;
    public float Health01 => _health / MaxHealth;

    /// <summary>바닥 두 지점에 한 쌍을 세우고 첫 번째 것을 돌려준다.</summary>
    public static TwinCrystal SpawnPair(Vector3 a, Vector3 b, float unit)
    {
        return Link(Create(a, unit, null), Create(b, unit, null));
    }

    /// <summary>행성을 가둔 봉인 한 쌍(최종장). 색은 각 행성의 색이다.</summary>
    public static TwinCrystal SpawnPair(Vector3 a, Vector3 b, float unit, Color planetA, Color planetB)
        => Link(Create(a, unit, planetA), Create(b, unit, planetB));

    private static TwinCrystal Link(TwinCrystal first, TwinCrystal second)
    {
        first._twin = second;
        second._twin = first;
        first.BuildLink();
        return first;
    }

    public void DestroyPair()
    {
        if (_twin != null) Destroy(_twin.gameObject);
        Destroy(gameObject);
    }

    private static TwinCrystal Create(Vector3 ground, float unit, Color? planet)
    {
        var go = new GameObject("TwinCrystal");
        go.transform.position = ground;
        var c = go.AddComponent<TwinCrystal>();
        c._unit = unit;
        c._mpb = new MaterialPropertyBlock();
        if (planet.HasValue) c.BuildPod(planet.Value);
        else c.BuildCrystal();
        c.AddHitBox();
        c.Pop();
        return c;
    }

    /// <summary>고치는 그대로 두고 안의 행성만 빛나고 줄어든다.</summary>
    private void BuildPod(Color planet)
    {
        _pod = true;
        _color = planet;
        var model = EnemyModel.Load("Chapter3/ether_pod", transform, _unit / 1.8f);
        Vector3 look = Camera.main != null ? Camera.main.transform.position - transform.position : Vector3.back;
        look.y = 0f;
        if (look.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(look);
        _shape = model.Parts("planet_ball")[0];
        if (_shape == null) _shape = new GameObject("MissingPlanet").transform;
        _shape.SetParent(transform, true);
        _shapeScale = _shape.localScale;
        _renderers = _shape.GetComponentsInChildren<Renderer>();
        foreach (var r in _renderers) r.sharedMaterial = PlanetMaterial();
    }

    private static Material PlanetMaterial()
    {
        if (_planetMaterial != null) return _planetMaterial;
        _planetMaterial = new Material(Resources.Load<Material>("Chapter2/DroneCore"));
        _planetMaterial.SetTexture("_BaseMap", null);
        _planetMaterial.SetTexture("_EmissionMap", null);
        return _planetMaterial;
    }

    private void BuildCrystal()
    {
        float unit = _unit;
        var glow = Resources.Load<Material>("Chapter2/DroneCore");
        var hull = Resources.Load<Material>("Chapter2/DroneHull");

        var foot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        foot.name = "Base";
        foot.transform.SetParent(transform, false);
        foot.transform.localPosition = Vector3.up * unit * 0.05f;
        foot.transform.localScale = new Vector3(unit * 0.7f, unit * 0.05f, unit * 0.7f);
        if (hull != null) foot.GetComponent<Renderer>().sharedMaterial = hull;
        DropCollider(foot);

        _shape = new GameObject("Shape").transform;
        _shape.SetParent(transform, false);
        _shape.localPosition = Vector3.up * unit * 0.85f;
        // 길쭉한 조각들이 한데 뭉친 모양
        var shards = new[]
        {
            (new Vector3(0f, 0f, 0f), new Vector3(0.30f, 1.15f, 0.30f), new Vector3(0f, 20f, 0f)),
            (new Vector3(0.16f, -0.2f, 0.05f), new Vector3(0.18f, 0.7f, 0.18f), new Vector3(0f, 50f, -18f)),
            (new Vector3(-0.17f, -0.22f, -0.04f), new Vector3(0.17f, 0.62f, 0.17f), new Vector3(8f, 10f, 20f)),
            (new Vector3(0.02f, -0.25f, -0.17f), new Vector3(0.15f, 0.55f, 0.15f), new Vector3(-20f, 35f, 0f)),
        };
        foreach (var (pos, size, rot) in shards)
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Cube);
            s.name = "Shard";
            s.transform.SetParent(_shape, false);
            s.transform.localPosition = pos * unit;
            s.transform.localRotation = Quaternion.Euler(rot);
            s.transform.localScale = size * unit;
            if (glow != null) s.GetComponent<Renderer>().sharedMaterial = glow;
            DropCollider(s);
        }
        _renderers = _shape.GetComponentsInChildren<Renderer>();
    }

    private void AddHitBox()
    {
        var box = gameObject.AddComponent<BoxCollider>();
        box.center = Vector3.up * _unit * (_pod ? 0.6f : 0.85f);
        box.size = new Vector3(0.6f, _pod ? 1.05f : 1.3f, 0.6f) * _unit;
        _collider = box;
    }

    private static void DropCollider(GameObject go)
    {
        var c = go.GetComponent<Collider>();
        c.enabled = false;
        Destroy(c);
    }

    private void BuildLink()
    {
        _link = gameObject.AddComponent<LineRenderer>();
        _link.sharedMaterial = GunFx.MakeTracerMaterial();
        _link.positionCount = 2;
        _link.SetPosition(0, _shape.position);
        _link.SetPosition(1, _twin._shape.position);
        _link.startWidth = _link.endWidth = _unit * 0.05f;
        _link.startColor = _color;
        _link.endColor = _twin._color;
        _link.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private void Update()
    {
        // 협공 한 번 값(둘이서 나눠 채우므로 합쳐 초당 5). 되감는 동안에는 쉰다
        if (!PairSolved && !TimeShiftController.RewindActive && !TimeShiftController.SupportActive) PlayerStats.TrickleTimeForce(2.5f, 30f);
        if (!PairSolved)
        {
            if (_twin.Broken && !Broken)
            {
                float left = Mathf.Max(0f, Window - (Time.time - _twin._brokenAt));
                Coach.Tag(this, transform.position + Vector3.up * _unit * 1.6f, $"지금 이것도!  {left:0.0}", $"NOW THIS ONE!  {left:0.0}", new Color(1f, 0.85f, 0.35f), 22);
            }
            else if (!Broken)
                Coach.Show("twin", "RMB G", "하나를 맡기고 다른 하나 쏘기", "Leave this to your past self, shoot the other",
                           () => this != null ? transform.position + Vector3.up * _unit * 1.55f : (Vector3?)null, () => TimeShiftController.SupportActive);
        }
        if (PairSolved)
        {
            if (_link != null) _link.enabled = false;
        }
        else if (Broken)
        {
            // 짝이 남아 있으면 그 에테르로 되살아난다
            if (Time.time - _brokenAt > Window)
            {
                _health = MaxHealth;
                _collider.enabled = true;
                Pop();
                GameSfx.PlayAt(Sfx.BossCharge, transform.position, volume: 0.5f, pitch: 0.8f);
            }
        }
        else if (Time.time - _lastHit > RegenDelay)
            _health = Mathf.Min(MaxHealth, _health + RegenPerSecond * Time.deltaTime);

        // 약해질수록 흐려지고 작아진다. 맞는 순간에는 붉게, 막히면 푸르게 번쩍인다.
        float h = Health01;
        _shape.localScale = _shapeScale * (Broken ? 0.25f : Mathf.Lerp(0.75f, 1f, h));
        _shape.Rotate(0f, 25f * Time.deltaTime, 0f, Space.World);
        bool hit = Time.time - _lastHit < 0.07f && !Broken;
        _mpb.SetColor("_EmissionColor", hit ? (Time.time - _open < 0.07f ? new Color(4f, 1.2f, 1f) : new Color(0.5f, 1.6f, 4f))
                                        : _pod ? _color * Mathf.Lerp(0.15f, 1.3f, h) : Color.white * Mathf.Lerp(0.4f, 2.4f, h));
        if (_pod) _mpb.SetColor("_BaseColor", _color * 0.6f);
        foreach (var r in _renderers) r.SetPropertyBlock(_mpb);
        if (_link != null)
        {
            float a = 0.35f + 0.25f * Mathf.Sin(Time.time * 4f);
            _link.startColor = new Color(_color.r, _color.g, _color.b, a);
            _link.endColor = new Color(_twin._color.r, _twin._color.g, _twin._color.b, a);
        }
    }

    public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal)
    {
        if (Broken || PlayerStats.Down) return;
        _lastHit = Time.time;
        if (_twin != null && !_twin.Broken && Time.time - _twin._lastHit > LinkTime) return;   // 짝이 막아 준다
        _open = Time.time;
        if (TimeShiftController.GhostDamageActive) amount *= GhostDamageScale;
        _health = Mathf.Max(0f, _health - amount);
        if (!Broken) return;
        _brokenAt = Time.time;
        // 부서진 동안엔 겨눌 수 없다. 콜라이더만 끄고 오브젝트는 살려 둔다(되살아나야 한다).
        _collider.enabled = false;
        Pop();
        GameSfx.PlayAt(Sfx.CritImpact, transform.position);
    }

    private void Pop()
        => BossImpactFX.Spawn(new BossImpactSettings
        {
            mode = BossRadialMode.Ring, radius = _unit * 1.4f, duration = 0.45f, thickness = 0.1f, falloff = 2.4f,
            coreColor = Color.Lerp(_color, Color.white, 0.4f), edgeColor = _color, intensity = 3f, flatOnGround = false,
        }, transform.position + Vector3.up * _unit * 0.85f);
}
