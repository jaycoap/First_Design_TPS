using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 행성과 행성 사이의 항해. 우주선이 떠나온 행성을 뒤로하고 날아가 도약한 뒤, 다음 행성에 다가가는 3D 컷신이다.
/// 다섯 장면으로 이어진다 — 이별(정화되는 행성) → 순항 → 조종석(닻 신호) → 도약 → 접근·강하.
///
/// 씬은 하나(VoyageScene)이고 <see cref="Route"/>가 어느 구간인지 정한다. 대사와 행성은 <see cref="VoyageRoute"/>에 있다.
/// 우주선은 원점에 두고 주변(별빛·암석·행성)을 움직인다. ESC로 건너뛴다.
/// </summary>
public class Voyage : ChapterOpening
{
    public const string Scene = "VoyageScene";

    /// <summary>항해 장면이 떠 있는가 — 전투 HUD를 숨기고 클릭으로 대사를 넘길 수 있게 한다.</summary>
    public static bool Playing { get; private set; }
    /// <summary>몇 번째 항해인가. 저장 파일의 단계로도 쓴다.</summary>
    public static int Route { get; private set; }

    public static void Restore(int route) => Route = Mathf.Clamp(route, 0, VoyageRoute.All.Length - 1);

    /// <summary>화면을 어둡게 하고 이 구간의 항해를 시작한다.</summary>
    public static void Depart(int route)
    {
        Restore(route);
        ScreenFader.FadeToScene(Scene, fadeOut: 1.6f, hold: 0.3f, fadeIn: 1.8f);
    }

    private VoyageRoute _route;
    private Camera _cam;
    private Light _sun;
    private Shader _glow;

    // ---------- 진행 ----------

    private void Awake()
    {
        Playing = true;
        _route = VoyageRoute.All[Route];
        _cam = Camera.main;
        _cam.nearClipPlane = 0.2f;
        _cam.farClipPlane = 30000f;
        _sun = FindFirstObjectByType<Light>();
        _glow = Resources.Load<Shader>("Voyage/VoyageGlow");
        BuildShip();
        BuildStreaks();
        BuildRocks();
        BuildOverlay();
        BuildHum();
    }

    private void OnDestroy() => Playing = false;

    protected override void Finish()
    {
        CutsceneDialogue.Hide();
        ScreenFader.FadeToScene(_route.scene, _route.titleKo, _route.titleEn, 3.4f, fadeOut: 1.4f, hold: 0.4f, fadeIn: 1.4f);
    }

    protected override IEnumerator Play()
    {
        // 1) 이별 — 앞에서 우주선을 돌아본다. 뒤로 떠나온 행성이 멀어진다
        var from = MakePlanet(_route.from, new Vector3(-1900f, -250f, -6800f), 2350f);
        Sun(new Vector3(0.95f, 0.45f, 0.35f));
        _speedTarget = 26f;
        Shot(new Vector3(17f, 0.5f, 25f), new Vector3(12f, 2.5f, 19f), new Vector3(-3f, -3.2f, 0f), new Vector3(-1.5f, -2.6f, 0f), 44f, 40f, 16f);
        if (_route.healing) StartCoroutine(Heal(from));
        yield return new WaitForSeconds(_route.healing ? 4.5f : 3f);
        yield return Talk(_route.leave);

        // 2) 순항 — 옆에서 나란히
        CutsceneDialogue.Hide();
        yield return Blink(() =>
        {
            // 떠나온 행성은 멀리 작게 남는다
            from.position = new Vector3(9000f, -550f, -2600f);
            from.localScale = Vector3.one * 780f;
            Sun(new Vector3(-0.7f, 0.5f, 0.35f));
            _speedTarget = 60f;
            Shot(new Vector3(-23f, 3.5f, 13f), new Vector3(-19f, 1.2f, 5f), new Vector3(0f, -3.4f, 2f), new Vector3(0f, -2.8f, 0f), 42f, 40f, 18f);
        });
        yield return new WaitForSeconds(1.6f);
        yield return Talk(_route.cruise, line =>
        {
            // 말이 바뀔 때마다 자리를 옮겨 보여 준다 — 조종석 앞, 그리고 뒤따라가는 먼 자리
            if (line == 1) Shot(new Vector3(9f, 3.4f, 14f), new Vector3(7.4f, 2.8f, 11.5f), new Vector3(-1.5f, -1.2f, 0f), new Vector3(-1f, -1f, 0f), 38f, 36f, 14f);
            if (line == 2) Shot(new Vector3(-16f, -5f, -30f), new Vector3(-13f, -4f, -25f), new Vector3(3f, -4.5f, 12f), new Vector3(3f, -4f, 12f), 46f, 42f, 14f);
        });

        // 3) 조종석 — 풀린 닻들의 신호가 한곳을 가리킨다
        CutsceneDialogue.Hide();
        GameObject signals = null;
        yield return Blink(() =>
        {
            Destroy(from.gameObject);
            signals = BuildSignals();
            _ship.gameObject.SetActive(false);
            SetCockpit(true);
            Shot(new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 6f), new Vector3(0f, -3f, 400f), new Vector3(4f, -4f, 400f), 58f, 54f, 18f);
        });
        yield return new WaitForSeconds(1.4f);
        yield return Talk(_route.cockpit);

        // 4) 도약
        CutsceneDialogue.Hide();
        yield return Blink(() =>
        {
            Destroy(signals);
            SetCockpit(false);
            _ship.gameObject.SetActive(true);
            Shot(new Vector3(8f, 5.5f, -27f), new Vector3(3f, 3.5f, -21f), new Vector3(0f, 0f, 14f), new Vector3(0f, 0.5f, 30f), 46f, 84f, 3f);
        });
        yield return Jump();

        // 5) 접근
        var to = MakePlanet(_route.to, new Vector3(1200f, -150f, 8800f), 2350f);
        BuildArrival(to);
        Sun(new Vector3(-0.95f, 0.5f, -0.3f));
        _ship.localPosition = Vector3.zero;
        _thrust = 1f;
        _speedTarget = 18f;
        _speed = 200f;
        Shot(new Vector3(-13f, 5f, -31f), new Vector3(-9f, 3.6f, -24f), new Vector3(6f, -2.5f, 30f), new Vector3(7f, -2f, 30f), 50f, 44f, 14f);
        yield return Flash(1f, 0f, 1.4f);
        yield return new WaitForSeconds(1.8f);
        yield return Talk(_route.arrive);

        // 6) 강하 — 행성으로 날아 들어가 작아진다
        CutsceneDialogue.Hide();
        GameSfx.Play(Sfx.BossRush, 0.8f, 0.6f);
        Vector3 heading = (_route.to == "echo" ? new Vector3(70f, -4f, 300f) : to.position).normalized;
        for (float t = 0f; t < 3.2f; t += Time.deltaTime)
        {
            _thrust = 2.4f;
            _ship.localPosition = heading * (t * t * 34f);
            _heading = Quaternion.Slerp(Quaternion.identity, Quaternion.LookRotation(heading), t);
            yield return null;
        }
    }

    private IEnumerator Talk(VoyageLine[] lines, System.Action<int> onLine = null)
    {
        for (int i = 0; i < lines.Length; i++)
        {
            onLine?.Invoke(i);
            var l = lines[i];
            yield return l.who == 'M' ? Me(l.ko, l.en) : l.who == 'A' ? Arcana(l.ko, l.en) : Say("", "", l.ko, l.en);
        }
    }

    private IEnumerator Heal(Transform planet)
    {
        var mat = planet.GetComponent<Renderer>().material;
        yield return new WaitForSeconds(1.5f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 11f)
        {
            if (mat == null) yield break;
            mat.SetFloat("_Heal", Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        if (mat != null) mat.SetFloat("_Heal", 1f);
    }

    private IEnumerator Jump()
    {
        GameSfx.Play(Sfx.BossCharge, 0.7f, 0.7f);
        for (float t = 0f; t < 1.7f; t += Time.deltaTime)
        {
            float k = t / 1.7f;
            _thrust = 1f + k * 2f;
            _speed = _speedTarget = Mathf.Lerp(60f, 900f, k * k * k);
            _shake = k * 0.10f;
            yield return null;
        }
        GameSfx.Play(Sfx.BossTeleport, 1f, 0.55f);
        StartCoroutine(Flash(0f, 1f, 0.9f));
        for (float t = 0f; t < 0.95f; t += Time.deltaTime)
        {
            _speed = _speedTarget = 2600f;
            _ship.localPosition = new Vector3(0f, 0f, t * t * t * 900f);
            yield return null;
        }
        _shake = 0f;
    }

    // ---------- 카메라 ----------

    private Vector3 _pos0, _pos1, _look0, _look1;
    private float _fov0, _fov1, _shotTime, _shotLength = 1f, _shake;

    /// <summary>카메라가 0에서 1로 천천히 옮겨 간다. 다 간 뒤에도 대사가 남아 있으면 그 자리에서 조금씩 흔들린다.</summary>
    private void Shot(Vector3 pos0, Vector3 pos1, Vector3 look0, Vector3 look1, float fov0, float fov1, float length)
    {
        _pos0 = pos0; _pos1 = pos1; _look0 = look0; _look1 = look1;
        _fov0 = fov0; _fov1 = fov1; _shotLength = length; _shotTime = 0f;
    }

    private void Sun(Vector3 towardSun)
    {
        _sunDir = towardSun.normalized;
        if (_sun != null) _sun.transform.rotation = Quaternion.LookRotation(-_sunDir);
        foreach (var m in _sunlit) if (m != null) m.SetVector("_SunDir", _sunDir);
    }

    private Vector3 _sunDir = Vector3.up;
    private readonly System.Collections.Generic.List<Material> _sunlit = new System.Collections.Generic.List<Material>();

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        _shotTime += dt;
        float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(_shotTime / _shotLength), 2.2f);   // 빠르게 시작해 부드럽게 멎는다
        float n = Time.time;
        Vector3 sway = new Vector3(Mathf.PerlinNoise(n * 0.23f, 1f) - 0.5f, Mathf.PerlinNoise(2f, n * 0.19f) - 0.5f, 0f) * 0.7f;
        if (_shake > 0f) sway += Random.insideUnitSphere * _shake * 6f;
        _cam.transform.position = Vector3.Lerp(_pos0, _pos1, k) + sway * 0.6f;
        _cam.transform.rotation = Quaternion.LookRotation(Vector3.Lerp(_look0, _look1, k) + sway - _cam.transform.position);
        _cam.fieldOfView = Mathf.Lerp(_fov0, _fov1, k);

        _speed = Mathf.Lerp(_speed, _speedTarget, 1f - Mathf.Exp(-dt * 1.8f));
        _ship.localRotation = _heading * Quaternion.Euler(Mathf.Sin(n * 0.5f) * 1.2f, Mathf.Sin(n * 0.31f) * 1.5f, Mathf.Sin(n * 0.42f) * 3.2f);
        MoveStreaks(dt);
        MoveRocks(dt);
        MoveFlames();
        foreach (var (t, axis) in _spinning) if (t != null) t.Rotate(axis * dt, Space.Self);
        if (_hum != null)
        {
            _hum.volume = GameSfx.MasterVolume * (ScreenFader.Busy ? 0.05f : 0.16f);
            _hum.pitch = Mathf.Lerp(_hum.pitch, 0.8f + _thrust * 0.22f, dt * 3f);
        }
    }

    // ---------- 우주선 ----------

    private Transform _ship;
    private Quaternion _heading = Quaternion.identity;
    private float _thrust = 1f, _speed = 26f, _speedTarget = 26f;
    private Transform[] _flames;
    private readonly System.Collections.Generic.List<(Transform, Vector3)> _spinning = new System.Collections.Generic.List<(Transform, Vector3)>();

    private void BuildShip()
    {
        _ship = new GameObject("Ship").transform;
        var model = EnemyModel.Load("Voyage/ship", _ship, 1f);
        var engines = model.Parts("Engine_L", "Engine_R");
        _flames = new Transform[engines.Length];
        for (int i = 0; i < engines.Length; i++)
        {
            _flames[i] = new GameObject("Flame").transform;
            _flames[i].SetParent(engines[i] != null ? engines[i] : _ship, false);
            if (engines[i] == null) _flames[i].localPosition = new Vector3(i == 0 ? -1.4f : 1.4f, 0f, -5.5f);
            // 십자로 겹친 긴 판 — 어느 쪽에서 봐도 불꽃으로 보인다
            var c = new Color(0.62f, 0.36f, 1f);
            Quad(_flames[i], Vector3.back * 3.2f, Vector3.back * 4.6f, Vector3.right * 0.95f, c * 1.5f);
            Quad(_flames[i], Vector3.back * 3.2f, Vector3.back * 4.6f, Vector3.up * 0.95f, c * 1.5f);
            Quad(_flames[i], Vector3.back * 0.3f, Vector3.up * 1.5f, Vector3.right * 1.5f, new Color(0.85f, 0.7f, 1f) * 1.3f);
        }
    }

    private void MoveFlames()
    {
        float flicker = 1f + 0.06f * Mathf.Sin(Time.time * 41f) + 0.05f * Mathf.Sin(Time.time * 67f);
        foreach (var f in _flames) f.localScale = new Vector3(1f, 1f, Mathf.Max(0.3f, _thrust * flicker));
    }

    /// <summary>가운데가 밝은 판 하나. along·across는 가운데에서 끝까지.</summary>
    private GameObject Quad(Transform parent, Vector3 center, Vector3 along, Vector3 across, Color color)
    {
        var mesh = new Mesh
        {
            vertices = new[] { center - along - across, center + along - across, center + along + across, center - along + across },
            uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) },
            triangles = new[] { 0, 1, 2, 0, 2, 3 },
        };
        mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
        return Part(parent, "Glow", mesh, GlowMaterial(color));
    }

    private Material GlowMaterial(Color color)
    {
        var m = new Material(_glow);
        m.SetColor("_Color", new Color(color.r, color.g, color.b, 1f));
        return m;
    }

    private static GameObject Part(Transform parent, string name, Mesh mesh, Material material)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    // ---------- 별빛 줄기 ----------

    private const int Streaks = 420;
    private const float Depth = 420f;
    private readonly Vector3[] _star = new Vector3[Streaks];
    private readonly Vector3[] _corner = new Vector3[Streaks * 4];
    private Mesh _streakMesh;

    private void BuildStreaks()
    {
        var uv = new Vector2[Streaks * 4];
        var colors = new Color[Streaks * 4];
        var tris = new int[Streaks * 6];
        for (int i = 0; i < Streaks; i++)
        {
            float a = Random.value * Mathf.PI * 2f, r = Mathf.Lerp(16f, 130f, Mathf.Sqrt(Random.value));
            _star[i] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, Random.Range(-Depth, Depth) * 0.5f);
            var c = Color.Lerp(new Color(0.6f, 0.75f, 1f), new Color(0.75f, 0.5f, 1f), Random.value) * Random.Range(0.35f, 1f);
            for (int k = 0; k < 4; k++) colors[i * 4 + k] = new Color(c.r, c.g, c.b, 1f);
            uv[i * 4] = Vector2.zero; uv[i * 4 + 1] = Vector2.right; uv[i * 4 + 2] = Vector2.one; uv[i * 4 + 3] = Vector2.up;
            int[] q = { 0, 1, 2, 0, 2, 3 };
            for (int k = 0; k < 6; k++) tris[i * 6 + k] = i * 4 + q[k];
        }
        _streakMesh = new Mesh { vertices = _corner, uv = uv, colors = colors, triangles = tris, bounds = new Bounds(Vector3.zero, Vector3.one * 5000f) };
        Part(transform, "Streaks", _streakMesh, GlowMaterial(Color.white));
    }

    private void MoveStreaks(float dt)
    {
        Vector3 eye = _cam.transform.position;
        float half = Mathf.Clamp(_speed * 0.022f, 0.08f, 34f);
        float width = Mathf.Lerp(0.05f, 0.16f, _speed / 900f);
        for (int i = 0; i < Streaks; i++)
        {
            float z = _star[i].z - _speed * dt;
            if (z < -Depth * 0.5f) z += Depth * Mathf.Ceil((-Depth * 0.5f - z) / Depth);
            _star[i].z = z;
            Vector3 p = _star[i], along = Vector3.forward * half;
            Vector3 across = Vector3.Cross(Vector3.forward, p - eye).normalized * width;
            _corner[i * 4] = p - along - across;
            _corner[i * 4 + 1] = p + along - across;
            _corner[i * 4 + 2] = p + along + across;
            _corner[i * 4 + 3] = p - along + across;
        }
        _streakMesh.vertices = _corner;
    }

    // ---------- 암석 ----------

    private const float RockDepth = 900f;
    private Transform[] _rocks;

    private void BuildRocks()
    {
        var prefab = Resources.Load<GameObject>("Voyage/asteroids");
        _rocks = new Transform[prefab != null ? 46 : 0];
        for (int i = 0; i < _rocks.Length; i++)
        {
            // 넷 중 하나만 빛나는 틈이 있는 암석이다
            var source = FindDeep(prefab.transform, "Rock_" + (i % 7 == 0 ? 3 : i % 3));
            _rocks[i] = Instantiate(source.gameObject, transform).transform;
            float a = Random.value * Mathf.PI * 2f, r = Random.Range(45f, 260f);
            _rocks[i].localPosition = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.6f, Random.Range(-RockDepth, RockDepth) * 0.5f);
            _rocks[i].localRotation = Random.rotation;
            _rocks[i].localScale = Vector3.one * Mathf.Lerp(1.2f, 11f, Mathf.Pow(Random.value, 2.5f)) * Mathf.Lerp(0.6f, 1.6f, r / 260f);
            _spinning.Add((_rocks[i], Random.onUnitSphere * Random.Range(2f, 12f)));
        }
    }

    private void MoveRocks(float dt)
    {
        foreach (var r in _rocks)
        {
            Vector3 p = r.localPosition;
            p.z -= _speed * 0.35f * dt;
            if (p.z < -RockDepth * 0.5f) p.z += RockDepth * Mathf.Ceil((-RockDepth * 0.5f - p.z) / RockDepth);
            r.localPosition = p;
        }
    }

    private static Transform FindDeep(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
        return root;
    }

    // ---------- 행성 ----------

    private static Mesh _sphere;

    /// <summary>가까이서 봐도 가장자리가 각지지 않는 구.</summary>
    private static Mesh Sphere()
    {
        if (_sphere != null) return _sphere;
        const int around = 220, down = 110;
        var v = new Vector3[(around + 1) * (down + 1)];
        var t = new int[around * down * 6];
        for (int y = 0, i = 0; y <= down; y++)
            for (int x = 0; x <= around; x++, i++)
            {
                float a = x * Mathf.PI * 2f / around, b = y * Mathf.PI / down;
                v[i] = new Vector3(Mathf.Cos(a) * Mathf.Sin(b), Mathf.Cos(b), Mathf.Sin(a) * Mathf.Sin(b));
            }
        for (int y = 0, k = 0; y < down; y++)
            for (int x = 0; x < around; x++)
            {
                int a = y * (around + 1) + x, b = a + around + 1;
                t[k++] = a; t[k++] = a + 1; t[k++] = b;
                t[k++] = b; t[k++] = a + 1; t[k++] = b + 1;
            }
        _sphere = new Mesh { name = "VoyageSphere", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = v, normals = v, triangles = t };
        _sphere.RecalculateBounds();
        return _sphere;
    }

    private Transform MakePlanet(string key, Vector3 position, float radius)
    {
        var look = VoyagePlanetLook.Of(key);
        var mat = new Material(Resources.Load<Shader>("Voyage/VoyagePlanet"));
        var surf = Resources.Load<Texture2D>("Voyage/surf_" + look.surf);
        mat.SetTexture("_Surf", surf);
        mat.SetTexture("_Healed", look.healed != null ? Resources.Load<Texture2D>("Voyage/surf_" + look.healed) : surf);
        mat.SetColor("_Tint", look.tint);
        mat.SetColor("_CrackColor", look.crack);
        mat.SetFloat("_Crack", look.crackLevel);
        mat.SetFloat("_Clouds", look.clouds);
        mat.SetColor("_AtmoColor", look.air);
        mat.SetColor("_WaveColor", Color.Lerp(look.air, Color.white, 0.35f));
        var planet = Part(null, "Planet_" + key, Sphere(), mat).transform;
        planet.position = position;
        planet.localScale = Vector3.one * radius;
        planet.rotation = Quaternion.Euler(12f, 40f, 18f);
        _spinning.Add((planet, Vector3.up * 0.35f));

        const float air = 1.07f;
        var halo = new Material(Resources.Load<Shader>("Voyage/VoyageHalo"));
        halo.SetColor("_Color", look.air);
        halo.SetFloat("_Edge", Mathf.Sqrt(1f - 1f / (air * air)));
        Part(planet, "Halo", Sphere(), halo).transform.localScale = Vector3.one * air;
        _sunlit.Add(mat);
        _sunlit.Add(halo);
        mat.SetVector("_SunDir", _sunDir);
        halo.SetVector("_SunDir", _sunDir);

        if (key == "alphazia") Shatter(planet, radius);
        return planet;
    }

    /// <summary>부서진 행성 둘레를 떠도는 큰 조각들.</summary>
    private void Shatter(Transform planet, float radius)
    {
        var prefab = Resources.Load<GameObject>("Voyage/asteroids");
        if (prefab == null) return;
        for (int i = 0; i < 40; i++)
        {
            var rock = Instantiate(FindDeep(prefab.transform, "Rock_" + i % 3).gameObject, planet).transform;
            float a = Random.value * Mathf.PI * 2f, r = Random.Range(1.12f, 1.9f);
            rock.localPosition = new Vector3(Mathf.Cos(a) * r, Random.Range(-0.16f, 0.16f), Mathf.Sin(a) * r);
            rock.localRotation = Random.rotation;
            rock.localScale = Vector3.one * Mathf.Lerp(0.012f, 0.13f, Mathf.Pow(Random.value, 3f));
        }
    }

    /// <summary>목적지마다 다른 것 — ECHO-7은 고리와 기지, 네 행성은 빨려 나가는 에테르, 둥지는 발톱 우리.</summary>
    private void BuildArrival(Transform planet)
    {
        if (_route.to == "echo")
        {
            Ring(planet, 1.45f, 2.15f, new Color(0.22f, 0.34f, 0.5f));
            var station = Resources.Load<GameObject>("Voyage/relay_station");
            if (station == null) return;
            var s = Instantiate(station, new Vector3(78f, -6f, 330f), Quaternion.Euler(8f, 205f, 6f));
            _spinning.Add((s.transform, Vector3.up * 0.8f));
        }
        else if (_route.to == "nest") Claws(planet);
        else
        {
            // 닻이 박힌 자리에서 우주로 새어 나가는 에테르 — 가는 심지와 옅은 번짐
            var beam = new GameObject("Drain").transform;
            beam.position = planet.position;
            Vector3 up = new Vector3(0.8f, 0.5f, -0.35f).normalized, across = Vector3.Cross(up, planet.position).normalized;
            float r = planet.localScale.x;
            Quad(beam, up * r * 1.75f, up * r * 1.05f, across * r * 0.012f, new Color(0.75f, 0.4f, 1f) * 2.4f);
            Quad(beam, up * r * 1.75f, up * r * 1.05f, across * r * 0.07f, new Color(0.45f, 0.15f, 0.9f) * 0.7f);
            Quad(beam, up * r * 0.99f, up * r * 0.16f, across * r * 0.16f, new Color(0.6f, 0.3f, 1f) * 1.2f);
        }
    }

    private void Ring(Transform planet, float inner, float outer, Color color)
    {
        const int n = 160, bands = 24;
        var v = new Vector3[(n + 1) * (bands + 1)];
        var c = new Color[v.Length];
        var uv = new Vector2[v.Length];
        var t = new int[n * bands * 6];
        for (int b = 0, i = 0; b <= bands; b++)
        {
            float k = (float)b / bands, light = Mathf.Sin(k * Mathf.PI) * (0.35f + 0.65f * Mathf.PerlinNoise(k * 9f, 3f));
            for (int s = 0; s <= n; s++, i++)
            {
                float a = s * Mathf.PI * 2f / n, r = Mathf.Lerp(inner, outer, k);
                v[i] = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                c[i] = new Color(light, light, light, 1f);
                uv[i] = Vector2.one * 0.5f;
            }
        }
        for (int b = 0, k = 0; b < bands; b++)
            for (int s = 0; s < n; s++)
            {
                int a = b * (n + 1) + s, d = a + n + 1;
                t[k++] = a; t[k++] = a + 1; t[k++] = d;
                t[k++] = d; t[k++] = a + 1; t[k++] = d + 1;
            }
        var ring = Part(null, "Ring", new Mesh { vertices = v, colors = c, uv = uv, triangles = t }, GlowMaterial(color)).transform;
        ring.position = planet.position;
        ring.localScale = planet.localScale;
        ring.rotation = Quaternion.Euler(-14f, 0f, -16f);
    }

    /// <summary>둥지를 감싼 검은 발톱들. 안쪽 모서리가 보랏빛으로 빛난다.</summary>
    private void Claws(Transform planet)
    {
        const int count = 16, segments = 14;
        var cage = new GameObject("Claws").transform;
        cage.position = planet.position;
        cage.localScale = planet.localScale;
        cage.rotation = Quaternion.Euler(-9f, 0f, 7f);
        var hull = new Material(Resources.Load<Material>("Planets/Materials/Trim_echo"));
        hull.color = new Color(0.10f, 0.08f, 0.15f);
        for (int i = 0; i < count; i++)
        {
            bool tall = i % 2 == 0;
            var claw = new GameObject("Claw").transform;
            claw.SetParent(cage, false);
            claw.localRotation = Quaternion.Euler(0f, i * 360f / count + (i % 3) * 5f, 0f);
            var v = new System.Collections.Generic.List<Vector3>();
            var edge = new System.Collections.Generic.List<Vector3>();
            float reach = tall ? 118f : 62f;
            for (int s = 0; s <= segments; s++)
            {
                float k = (float)s / segments, a = Mathf.Lerp(-34f, -34f + reach, k) * Mathf.Deg2Rad;
                float r = Mathf.Lerp(1.42f, 1.24f, k), w = Mathf.Lerp(0.15f, 0.004f, Mathf.Pow(k, 1.3f)), d = w * 0.8f;
                Vector3 radial = new Vector3(0f, Mathf.Sin(a), -Mathf.Cos(a)), p = radial * r;
                v.Add(p - radial * d); v.Add(p + Vector3.right * w * 0.6f); v.Add(p + radial * d); v.Add(p - Vector3.right * w * 0.6f);
                edge.Add(p + Vector3.right * w * 0.62f);
            }
            var tris = new System.Collections.Generic.List<Vector3>();
            for (int s = 0; s < segments; s++)
                for (int e = 0; e < 4; e++)
                {
                    Vector3 a = v[s * 4 + e], b = v[s * 4 + (e + 1) % 4], c = v[s * 4 + 4 + e], g = v[s * 4 + 4 + (e + 1) % 4];
                    tris.AddRange(new[] { a, c, b, b, c, g });
                }
            var index = new int[tris.Count];
            for (int k = 0; k < index.Length; k++) index[k] = k;
            var mesh = new Mesh();
            mesh.SetVertices(tris);
            mesh.triangles = index;
            mesh.RecalculateNormals();
            Part(claw, "Hull", mesh, hull);

            var line = new GameObject("Edge").AddComponent<LineRenderer>();
            line.transform.SetParent(claw, false);
            line.useWorldSpace = false;
            line.sharedMaterial = GlowMaterial(new Color(0.55f, 0.2f, 1f) * 2.2f);
            line.positionCount = edge.Count;
            line.SetPositions(edge.ToArray());
            line.widthMultiplier = 75f;
            line.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0.15f);
        }
        _spinning.Add((cage, Vector3.up * 0.5f));
    }

    /// <summary>지금까지 풀어 낸 닻의 신호선. 네 개가 모이면 한 점에서 겹친다.</summary>
    private GameObject BuildSignals()
    {
        var root = new GameObject("Signals");
        Vector3 goal = new Vector3(60f, 40f, 2600f);
        Vector3[] start = { new Vector3(-420f, -150f, 420f), new Vector3(520f, -170f, 480f), new Vector3(-460f, 330f, 560f), new Vector3(470f, 360f, 520f) };
        string[] planets = { "verdia", "ignis", "rubra", "glacia" };
        for (int i = 0; i < Mathf.Clamp(Route - 1, 0, 4); i++)
        {
            Color c = VoyagePlanetLook.Of(planets[i]).signal;
            Vector3 mid = (start[i] + goal) * 0.5f, along = (goal - start[i]) * 0.5f, across = Vector3.Cross(along, mid).normalized;
            // 가운데가 밝은 판이라 끝까지 보이도록 길이를 넉넉히 잡는다
            Quad(root.transform, mid, along * 1.35f, across * 2.2f, c * 2f);
            Quad(root.transform, mid, along * 1.35f, across * 11f, c * 0.35f);
        }
        Color star = Route >= 5 ? new Color(0.75f, 0.45f, 1f) : VoyagePlanetLook.Of(_route.to).signal;
        Quad(root.transform, goal, Vector3.right * 120f, Vector3.up * 120f, star * 0.9f);
        Quad(root.transform, goal, Vector3.right * 34f, Vector3.up * 34f, Color.white * 2f);
        Quad(root.transform, goal, Vector3.right * 330f, Vector3.up * 5f, star);
        return root;
    }

    // ---------- 화면에 덮는 것 ----------

    private Image _flash;
    private RawImage _cockpit;

    private void BuildOverlay()
    {
        var canvas = new GameObject("VoyageOverlay").AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -10;   // HUD의 대사창보다 뒤
        var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        _cockpit = new GameObject("Cockpit").AddComponent<RawImage>();
        _cockpit.texture = Resources.Load<Texture2D>("Voyage/cockpit");
        _cockpit.raycastTarget = false;
        _cockpit.transform.SetParent(canvas.transform, false);
        HudUI.StretchFull(_cockpit.rectTransform, -26f);   // 흔들려도 가장자리가 드러나지 않게
        _cockpit.enabled = false;

        _flash = new GameObject("Flash").AddComponent<Image>();
        _flash.raycastTarget = false;
        _flash.transform.SetParent(canvas.transform, false);
        HudUI.StretchFull(_flash.rectTransform, 0f);
        _flash.color = Color.clear;

        var font = MenuParts.ResolveFont(out bool korean);
        var skip = new GameObject("Skip").AddComponent<Text>();
        skip.transform.SetParent(canvas.transform, false);
        skip.font = font;
        skip.fontSize = 18;
        skip.alignment = TextAnchor.UpperRight;
        skip.color = new Color(1f, 1f, 1f, 0.45f);
        skip.text = korean ? "ESC  건너뛰기" : "ESC  SKIP";
        skip.raycastTarget = false;
        var rt = skip.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.one;
        rt.anchoredPosition = new Vector2(-40f, -112f);   // 위쪽 띠 바로 아래
        rt.sizeDelta = new Vector2(240f, 26f);
    }

    private void SetCockpit(bool on) => _cockpit.enabled = on && _cockpit.texture != null;

    private IEnumerator Flash(float from, float to, float time)
    {
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            _flash.color = new Color(0.86f, 0.8f, 1f, Mathf.SmoothStep(from, to, t / time));
            yield return null;
        }
        _flash.color = new Color(0.86f, 0.8f, 1f, to);
    }

    /// <summary>눈을 감았다 뜨듯 짧게 어두워진 사이에 장면을 바꾼다.</summary>
    private IEnumerator Blink(System.Action change)
    {
        const float half = 0.35f;
        for (float t = 0f; t < half; t += Time.unscaledDeltaTime) { _flash.color = new Color(0f, 0f, 0f, t / half); yield return null; }
        _flash.color = Color.black;
        change();
        yield return null;
        for (float t = 0f; t < half; t += Time.unscaledDeltaTime) { _flash.color = new Color(0f, 0f, 0f, 1f - t / half); yield return null; }
        _flash.color = Color.clear;
    }

    // ---------- 엔진 소리 ----------

    private AudioSource _hum;

    private void BuildHum()
    {
        const int rate = 22050, length = rate * 4;
        var data = new float[length];
        var random = new System.Random(7);
        float low = 0f;
        for (int i = 0; i < length; i++)
        {
            float t = (float)i / rate;   // 정수 주파수만 써서 4초 고리의 이음매가 들리지 않는다
            low += ((float)random.NextDouble() * 2f - 1f - low) * 0.035f;
            float seam = Mathf.Min(1f, Mathf.Min(i, length - i) / (rate * 0.15f));
            data[i] = Mathf.Sin(t * Mathf.PI * 2f * 46f) * 0.32f + Mathf.Sin(t * Mathf.PI * 2f * 69f) * 0.18f + low * 1.6f * seam;
        }
        var clip = AudioClip.Create("ShipHum", length, 1, rate, false);
        clip.SetData(data, 0);
        _hum = gameObject.AddComponent<AudioSource>();
        _hum.clip = clip;
        _hum.loop = true;
        _hum.spatialBlend = 0f;
        _hum.volume = 0f;
        _hum.Play();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Playing = false; Route = 0; }
}
