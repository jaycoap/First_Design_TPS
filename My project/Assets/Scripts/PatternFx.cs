using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 보스 패턴의 특수효과. 파편·먼지·불티 같은 입자와, 바닥의 금·빛기둥·베기 궤적 같은 선을 맡는다.
/// 재질 감(<see cref="Theme"/>)만 바꾸면 같은 '내려찍기'도 가시밭·쇳물·암반·얼음·에테르로 달라 보인다.
///
/// 입자는 종류마다 파티클 시스템 하나를 월드 공간에 띄워 두고 거기에 쏟아 넣는다 — 때릴 때마다 오브젝트를 새로 만들지 않는다.
/// 판정에는 관여하지 않는다. 탄과 예고를 가리지 않도록 빛은 바닥과 몸 가까이에만 둔다.
/// </summary>
public class PatternFx : MonoBehaviour
{
    public class Theme
    {
        public Color main, hot, dust, chunk;
        public float chunkGlow;      // 파편이 스스로 빛나는 정도
        public Vector3 chunkShape;   // 파편의 비율(길쭉하면 가시·얼음)
        public float float_;         // 불티가 떠오르는(+) 가라앉는(−) 빠르기
    }

    public static readonly Theme
        Thorn = new Theme { main = new Color(0.5f, 1f, 0.3f), hot = new Color(0.85f, 1f, 0.55f), dust = new Color(0.16f, 0.24f, 0.12f), chunk = new Color(0.12f, 0.3f, 0.1f), chunkGlow = 0.35f, chunkShape = new Vector3(0.35f, 0.35f, 1.9f), float_ = 0.35f },
        Forge = new Theme { main = new Color(1f, 0.45f, 0.1f), hot = new Color(1f, 0.8f, 0.4f), dust = new Color(0.17f, 0.13f, 0.12f), chunk = new Color(1f, 0.4f, 0.08f), chunkGlow = 1.3f, chunkShape = new Vector3(1f, 0.8f, 1.2f), float_ = 1.1f },
        Rock = new Theme { main = new Color(1f, 0.25f, 0.18f), hot = new Color(1f, 0.6f, 0.45f), dust = new Color(0.36f, 0.22f, 0.17f), chunk = new Color(0.3f, 0.12f, 0.09f), chunkGlow = 0.12f, chunkShape = new Vector3(1f, 0.75f, 1.35f), float_ = -0.2f },
        Ice = new Theme { main = new Color(0.45f, 0.75f, 1f), hot = new Color(0.85f, 0.95f, 1f), dust = new Color(0.5f, 0.62f, 0.75f), chunk = new Color(0.5f, 0.78f, 1f), chunkGlow = 0.7f, chunkShape = new Vector3(0.4f, 0.4f, 1.8f), float_ = -0.25f },
        Ether = new Theme { main = new Color(0.62f, 0.3f, 1f), hot = new Color(0.9f, 0.7f, 1f), dust = new Color(0.16f, 0.1f, 0.24f), chunk = new Color(0.45f, 0.2f, 0.9f), chunkGlow = 0.8f, chunkShape = new Vector3(0.6f, 0.6f, 1.4f), float_ = 0.5f };

    private struct Stroke
    {
        public LineRenderer line;
        public Color color;
        public float born, life, width;
        public bool grow;      // 태어날 때 굵기가 자란다(빛기둥)
    }

    private static PatternFx _i;
    private ParticleSystem _spark, _glow, _dust;
    private readonly Dictionary<Theme, ParticleSystem> _chunks = new Dictionary<Theme, ParticleSystem>();
    private readonly List<Stroke> _strokes = new List<Stroke>();
    private readonly Stack<LineRenderer> _flat = new Stack<LineRenderer>(), _facing = new Stack<LineRenderer>();
    private Light[] _lights;
    private float[] _lightPeak, _lightBorn;
    private int _nextLight;
    private Material _floorMat;
    private float _lift = 0.045f;

    private static PatternFx I
    {
        get
        {
            if (_i == null) _i = new GameObject("PatternFx").AddComponent<PatternFx>();
            return _i;
        }
    }

    private void Awake()
    {
        _spark = Make("Sparks", GunFx.MakeTracerMaterial(), 2048);
        var r = _spark.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.035f;
        r.lengthScale = 1.4f;
        _glow = Make("Motes", GunFx.MakeTracerMaterial(), 2048);
        _dust = Make("Dust", GunFx.MakeSmokeMaterial(), 1024);
        var size = _dust.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.35f, 1f, 1f));
        _lights = new Light[4];
        _lightPeak = new float[4];
        _lightBorn = new float[4];
        for (int i = 0; i < 4; i++)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(transform, false);
            _lights[i] = go.AddComponent<Light>();
            _lights[i].type = LightType.Point;
            _lights[i].shadows = LightShadows.None;
            _lights[i].enabled = false;
        }
    }

    private ParticleSystem Make(string name, Material mat, int max)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = max;
        main.startSpeed = 0f;
        var em = ps.emission;
        em.enabled = false;
        var sh = ps.shape;
        sh.enabled = false;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.maxParticleSize = 2f;
        ps.Play();
        return ps;
    }

    private ParticleSystem Chunks(Theme th)
    {
        if (_chunks.TryGetValue(th, out var ps)) return ps;
        ps = Make("Chunks", Kit.Glow, 256);
        var col = ps.colorOverLifetime;
        col.enabled = false;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.7f, 1f), new Keyframe(1f, 0f)));
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh;
        r.mesh = Shard;
        r.enableGPUInstancing = false;
        r.alignment = ParticleSystemRenderSpace.World;
        Kit.Tint(new Renderer[] { r }, th.chunk, th.chunkGlow);
        _chunks.Add(th, ps);
        return ps;
    }

    private static Mesh _plates, _core;

    /// <summary>
    /// 뜯겨 나온 바닥이나 굳은 쇳물 같은 울퉁불퉁한 덩어리. 겉은 조금씩 벌어진 돌판들이고,
    /// 같은 모양의 속(core)이 그 틈으로만 비쳐 갈라진 금처럼 빛난다.
    /// </summary>
    private static void BuildLump()
    {
        const int Lat = 5, Lon = 8;
        var rnd = new System.Random(7);
        var grid = new Vector3[Lat + 1, Lon];
        for (int i = 0; i <= Lat; i++)
        {
            float cap = 0.9f + 0.15f * (float)rnd.NextDouble();
            for (int j = 0; j < Lon; j++)
            {
                float r = i == 0 || i == Lat ? cap : 0.82f + 0.32f * (float)rnd.NextDouble();
                float th = Mathf.PI * i / Lat, ph = Mathf.PI * 2f * (j + 0.5f * (i % 2)) / Lon;
                grid[i, j] = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph)) * r * 0.5f;
            }
        }
        _plates = Quads(grid, Lat, Lon, 0.1f, 1.05f);
        _core = Quads(grid, Lat, Lon, 0f, 1f);
    }

    /// <summary>칸마다 한가운데로 inset만큼 오므린 판을 만든다.</summary>
    private static Mesh Quads(Vector3[,] grid, int lat, int lon, float inset, float lift)
    {
        var v = new List<Vector3>();
        void Tri(Vector3 a, Vector3 b, Vector3 d)
        {
            if (Vector3.Cross(b - a, d - a).sqrMagnitude < 1e-10f) return;
            bool outward = Vector3.Dot(Vector3.Cross(b - a, d - a), a + b + d) > 0f;
            v.Add(a); v.Add(outward ? b : d); v.Add(outward ? d : b);
        }
        for (int i = 0; i < lat; i++)
            for (int j = 0; j < lon; j++)
            {
                int n = (j + 1) % lon;
                Vector3 a = grid[i, j], b = grid[i, n], c = grid[i + 1, n], d = grid[i + 1, j], m = (a + b + c + d) * 0.25f;
                a = Vector3.Lerp(a, m, inset) * lift; b = Vector3.Lerp(b, m, inset) * lift; c = Vector3.Lerp(c, m, inset) * lift; d = Vector3.Lerp(d, m, inset) * lift;
                Tri(a, b, d);
                Tri(b, c, d);
            }
        var tris = new int[v.Count];
        var uv = new Vector2[v.Count];
        for (int i = 0; i < tris.Length; i++) { tris[i] = i; uv[i] = new Vector2(v[i].x + v[i].y * 0.5f, v[i].z + v[i].y * 0.5f); }
        var mesh = new Mesh { name = "FxLump", vertices = v.ToArray(), triangles = tris, uv = uv };
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        return mesh;
    }

    private static Renderer Piece(Transform parent, Mesh mesh, Vector3 scale, Material mat)
    {
        var go = new GameObject("Piece");
        go.transform.SetParent(parent, false);
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        return r;
    }

    /// <summary>틈새로 빛이 새는 바위. size는 m, shape는 비율.</summary>
    public static void Boulder(Transform parent, float size, Vector3 shape, Material skin, Color glow, float k, float power = 1f)
    {
        if (_plates == null) BuildLump();
        Piece(parent, _plates, shape * size * k, skin);
        var core = Piece(parent, _core, shape * size * k, Kit.Glow);
        Kit.Tint(new[] { core }, glow, power);
    }

    /// <summary>앞(z)이 뾰족한 가시. 밝은 심을 어두운 겉이 감싼다.</summary>
    public static void Spike(Transform parent, float length, float width, Color color, float k)
    {
        var shell = Piece(parent, Shard, new Vector3(width, width, length) * k, Kit.Glow);
        Kit.Tint(new[] { shell }, color, 0.32f);
        var core = Piece(parent, Shard, new Vector3(width * 0.45f, width * 0.45f, length * 1.12f) * k, Kit.Glow);
        Kit.Tint(new[] { core }, Color.Lerp(color, Color.white, 0.3f), 1.5f);
    }

    private static Mesh _shard;

    /// <summary>모난 파편 — 양 끝이 뾰족한 여덟 면체.</summary>
    private static Mesh Shard
    {
        get
        {
            if (_shard != null) return _shard;
            Vector3[] p = { new Vector3(0f, 0f, 0.62f), new Vector3(0f, 0f, -0.45f), new Vector3(0.42f, 0.1f, 0.05f), new Vector3(-0.05f, 0.45f, -0.05f), new Vector3(-0.4f, -0.05f, 0.1f), new Vector3(0.08f, -0.42f, 0f) };
            int[] f = { 0, 3, 2, 0, 4, 3, 0, 5, 4, 0, 2, 5, 1, 2, 3, 1, 3, 4, 1, 4, 5, 1, 5, 2 };
            var v = new Vector3[f.Length];
            var t = new int[f.Length];
            for (int i = 0; i < f.Length; i++) { v[i] = p[f[i]]; t[i] = i; }
            _shard = new Mesh { name = "FxShard", vertices = v, triangles = t };
            _shard.RecalculateNormals();
            if (Vector3.Dot(_shard.normals[0], v[0] + v[1] + v[2]) < 0f)
            {
                System.Array.Reverse(t);
                _shard.triangles = t;
                _shard.RecalculateNormals();
            }
            return _shard;
        }
    }

    private void Update()
    {
        for (int i = 0; i < _lights.Length; i++)
        {
            if (!_lights[i].enabled) continue;
            float left = 1f - (Time.time - _lightBorn[i]) / 0.35f;
            _lights[i].enabled = left > 0f;
            _lights[i].intensity = _lightPeak[i] * Mathf.Max(0f, left) * left;
        }
        for (int i = _strokes.Count - 1; i >= 0; i--)
        {
            var s = _strokes[i];
            float f = (Time.time - s.born) / s.life;
            if (f >= 1f || s.line == null)
            {
                if (s.line != null)
                {
                    s.line.enabled = false;
                    (s.line.alignment == LineAlignment.TransformZ ? _flat : _facing).Push(s.line);
                }
                _strokes.RemoveAt(i);
                continue;
            }
            float left = (1f - f) * (1f - f);
            s.line.startColor = s.line.endColor = new Color(s.color.r, s.color.g, s.color.b, s.color.a * left);
            s.line.widthMultiplier = s.width * (s.grow ? Mathf.Clamp01(f / 0.12f) * (0.4f + 0.6f * left) : 1f);
        }
    }

    private LineRenderer Take(bool flat, int points)
    {
        var pool = flat ? _flat : _facing;
        LineRenderer lr = null;
        while (pool.Count > 0 && lr == null) lr = pool.Pop();
        if (lr == null)
        {
            lr = Kit.Line(transform, flat ? "Crack" : "Streak", 1f, Color.white, points);
            if (flat)
            {
                lr.alignment = LineAlignment.TransformZ;
                // 바닥에 눕힌 띠는 한쪽 면뿐이라, 뒤집혀 보이지 않는 일이 없게 양면으로 그린다
                if (_floorMat == null) { _floorMat = new Material(lr.sharedMaterial); _floorMat.SetFloat("_Cull", 0f); }
                lr.sharedMaterial = _floorMat;
                lr.transform.rotation = Quaternion.LookRotation(Vector3.up);
            }
        }
        lr.positionCount = points;
        lr.loop = false;
        lr.enabled = true;
        lr.widthCurve = AnimationCurve.Constant(0f, 1f, 1f);
        return lr;
    }

    private void Add(LineRenderer lr, Color color, float width, float life, bool grow = false)
    {
        lr.widthMultiplier = grow ? 0f : width;
        lr.startColor = lr.endColor = color;
        _strokes.Add(new Stroke { line = lr, color = color, born = Time.time, life = life, width = width, grow = grow });
    }

    private void Flash(Vector3 at, Color color, float meters, float power, float k)
    {
        var l = _lights[_nextLight];
        l.transform.position = at;
        l.color = color;
        l.range = meters * k;
        _lightPeak[_nextLight] = power * k * k;
        _lightBorn[_nextLight] = Time.time;
        l.intensity = _lightPeak[_nextLight];
        l.enabled = true;
        _nextLight = (_nextLight + 1) % _lights.Length;
    }

    private static readonly AnimationCurve Taper = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
    private static readonly AnimationCurve Blade = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.35f, 1f), new Keyframe(0.75f, 0.7f), new Keyframe(1f, 0f));

    private static void Emit(ParticleSystem ps, Vector3 p, Vector3 v, float size, float life, Color c)
        => ps.Emit(new ParticleSystem.EmitParams { position = p, velocity = v, startSize = size, startLifetime = life, startColor = c }, 1);

    private static Vector3 Around(float upMin, float upMax)
    {
        float a = Random.value * Mathf.PI * 2f, u = Random.Range(upMin, upMax);
        return new Vector3(Mathf.Cos(a), u, Mathf.Sin(a)).normalized;
    }

    private void OnDestroy()
    {
        if (_floorMat != null) Destroy(_floorMat);
    }

    /// <summary>바닥 그림이 울퉁불퉁한 곳에서 금과 고리가 묻히지 않게 띄운다(m). 장면이 바뀌면 처음으로 돌아간다.</summary>
    public static void LiftFloor(float meters) => I._lift = meters;

    // ---------- 때리는 순간 ----------

    /// <summary>바닥을 내려친 자리: 갈라진 금, 튀는 파편, 퍼지는 먼지, 불티, 번쩍임. radius는 m.</summary>
    public static void Slam(Vector3 at, float radius, Theme th, float k, float power = 1f)
    {
        Crack(at, radius * 1.05f, th, k, 1.6f + 0.6f * power);
        Debris(at, th, k, Mathf.RoundToInt(5f + 4f * radius * power), 3.2f + 1.3f * radius);
        DustRing(at, radius, th, k, Mathf.RoundToInt(8f + 4f * radius));
        Sparks(at + Vector3.up * 0.1f * k, Vector3.up, 75f, Mathf.RoundToInt(10f + 6f * radius * power), 4f + 1.6f * radius, th, k);
        I.Flash(at + Vector3.up * 0.8f * k, th.main, radius * 2.6f + 2f, 9f * power, k);
    }

    /// <summary>바닥에 새겨지는 빛나는 금.</summary>
    public static void Crack(Vector3 at, float radius, Theme th, float k, float life)
    {
        int n = Mathf.Clamp(Mathf.RoundToInt(5f + radius), 5, 10);
        float turn = Random.value * 360f;
        for (int i = 0; i < n; i++)
        {
            const int P = 7;
            var lr = I.Take(true, P);
            lr.widthCurve = Taper;
            float yaw = turn + (i + Random.Range(-0.3f, 0.3f)) * 360f / n, reach = radius * Random.Range(0.65f, 1.1f);
            Vector3 p = at + Vector3.up * I._lift * k;
            for (int j = 0; j < P; j++)
            {
                lr.SetPosition(j, p);
                yaw += Random.Range(-26f, 26f);
                p += Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * (reach / (P - 1) * k);
            }
            I.Add(lr, new Color(th.main.r, th.main.g, th.main.b, 0.85f), 0.2f * k, life * Random.Range(0.75f, 1.1f));
        }
    }

    public static void Debris(Vector3 at, Theme th, float k, int count, float speed)
    {
        var ps = I.Chunks(th);
        var main = ps.main;
        main.gravityModifier = 9f * k / 9.81f;
        for (int i = 0; i < count; i++)
        {
            float s = Random.Range(0.09f, 0.26f) * k;
            ps.Emit(new ParticleSystem.EmitParams
            {
                position = at + new Vector3(Random.Range(-0.3f, 0.3f), 0.15f, Random.Range(-0.3f, 0.3f)) * k,
                velocity = Around(0.9f, 2.4f) * speed * Random.Range(0.5f, 1f) * k,
                startSize3D = th.chunkShape * s, startLifetime = Random.Range(0.7f, 1.25f),
                rotation3D = Random.insideUnitSphere * 180f, angularVelocity3D = Random.insideUnitSphere * 480f, startColor = Color.white,
            }, 1);
        }
    }

    public static void DustRing(Vector3 at, float radius, Theme th, float k, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 d = Around(0f, 0.18f);
            Color c = th.dust;
            c.a = Random.Range(0.25f, 0.45f);
            Emit(I._dust, at + (d * radius * 0.45f + Vector3.up * 0.25f) * k, d * radius * Random.Range(0.7f, 1.4f) * k, Random.Range(1f, 1.9f) * k, Random.Range(0.6f, 1.2f), c);
        }
    }

    public static void Sparks(Vector3 at, Vector3 dir, float spread, int count, float speed, Theme th, float k)
    {
        Quaternion q = Quaternion.LookRotation(dir.sqrMagnitude > 1e-6f ? dir : Vector3.up);
        for (int i = 0; i < count; i++)
        {
            Vector3 v = q * (Quaternion.Euler(Random.Range(-spread, spread), Random.Range(-spread, spread), 0f) * Vector3.forward);
            Emit(I._spark, at, v * speed * Random.Range(0.35f, 1f) * k, Random.Range(0.05f, 0.11f) * k, Random.Range(0.25f, 0.6f), Color.Lerp(th.main, th.hot, Random.value));
        }
    }

    // ---------- 모으기와 머무는 기운 ----------

    /// <summary>한 점으로 빨려 드는 빛. 힘을 모으는 동안 매 프레임 부른다.</summary>
    public static void Gather(Vector3 at, float radius, Theme th, float k, float perSecond = 60f)
    {
        const float Life = 0.45f;
        for (float n = perSecond * Time.deltaTime; n > 0f; n--)
        {
            if (n < 1f && Random.value > n) break;
            Vector3 d = Random.onUnitSphere;
            if (d.y < -0.2f) d.y = -d.y;
            Emit(I._spark, at + d * radius * k, -d * (radius / Life) * k, Random.Range(0.05f, 0.1f) * k, Life, Color.Lerp(th.main, th.hot, Random.value * 0.6f));
        }
    }

    /// <summary>몸 둘레에 떠도는 티끌(포자·불티·서리). 매 프레임 부른다.</summary>
    public static void Motes(Vector3 at, float radius, float height, Theme th, float k, float perSecond = 12f)
    {
        for (float n = perSecond * Time.deltaTime; n > 0f; n--)
        {
            if (n < 1f && Random.value > n) break;
            Vector3 p = at + new Vector3(Random.Range(-radius, radius), Random.Range(0f, height), Random.Range(-radius, radius)) * k;
            Vector3 v = (Random.insideUnitSphere * 0.35f + Vector3.up * th.float_) * k;
            Emit(I._glow, p, v, Random.Range(0.05f, 0.13f) * k, Random.Range(0.9f, 1.8f), Color.Lerp(th.main, th.hot, Random.value * 0.5f));
        }
    }

    /// <summary>발을 디디거나 미끄러질 때의 먼지 한 줌.</summary>
    public static void Puff(Vector3 at, Theme th, float k, int count = 3, float size = 1f)
    {
        for (int i = 0; i < count; i++)
        {
            Color c = th.dust;
            c.a = Random.Range(0.2f, 0.38f);
            Emit(I._dust, at + Vector3.up * 0.15f * k, (Around(0.1f, 0.5f) * 0.9f) * size * k, Random.Range(0.6f, 1.1f) * size * k, Random.Range(0.5f, 0.9f), c);
        }
    }

    // ---------- 선 ----------

    /// <summary>바닥에서 솟는 빛기둥.</summary>
    public static void Column(Vector3 at, float height, float width, Color color, float life, float k)
    {
        var lr = I.Take(false, 2);
        lr.SetPosition(0, at);
        lr.SetPosition(1, at + Vector3.up * height * k);
        lr.widthCurve = Taper;
        color.a = 0.8f;
        I.Add(lr, color, width * k, life, grow: true);
    }

    /// <summary>휘두른 무기의 궤적. from에서 to까지 center를 돌아가는 초승달.</summary>
    public static void Arc(Vector3 center, Vector3 fromDir, Vector3 toDir, float radius, Color color, float width, float life, float k)
    {
        const int P = 20;
        for (int layer = 0; layer < 2; layer++)
        {
            var lr = I.Take(false, P);
            lr.widthCurve = Blade;
            for (int i = 0; i < P; i++)
                lr.SetPosition(i, center + Vector3.SlerpUnclamped(fromDir, toDir, i / (P - 1f)) * radius * (1f - 0.12f * layer) * k);
            Color c = layer == 0 ? color : Color.Lerp(color, Color.white, 0.6f);
            c.a = 0.9f;
            I.Add(lr, c, width * (layer == 0 ? 1f : 0.35f) * k, life);
        }
    }

    /// <summary>바닥에 그은 선 하나(시계판의 눈금, 지나간 자리의 자국).</summary>
    public static void Scar(Vector3 from, Vector3 to, Color color, float width, float life, float k)
    {
        const int P = 8;
        var lr = I.Take(true, P);
        lr.widthCurve = Blade;
        for (int i = 0; i < P; i++) lr.SetPosition(i, Vector3.Lerp(from, to, i / (P - 1f)) + Vector3.up * I._lift * k);
        color.a = 0.85f;
        I.Add(lr, color, width * k, life);
    }

    /// <summary>바닥에 그은 고리.</summary>
    public static void Hoop(Vector3 at, float radius, Color color, float width, float life, float k)
    {
        const int P = 64;
        var lr = I.Take(true, P);
        lr.loop = true;
        for (int i = 0; i < P; i++)
        {
            float a = i * Mathf.PI * 2f / P;
            lr.SetPosition(i, at + new Vector3(Mathf.Cos(a) * radius, I._lift, Mathf.Sin(a) * radius) * k);
        }
        color.a = 0.8f;
        I.Add(lr, color, width * k, life);
    }

    /// <summary>색만 다른 테마(행성 여섯의 색으로 쏟아 내는 최종전용).</summary>
    public static Theme Colored(Theme like, Color c) => new Theme
    {
        main = c, hot = Color.Lerp(c, Color.white, 0.5f), dust = like.dust, chunk = like.chunk,
        chunkGlow = like.chunkGlow, chunkShape = like.chunkShape, float_ = like.float_,
    };
}
