using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// 탐험하는 행성 장의 진행. 씬 이름으로 행성을 정해(<see cref="PlanetInfo"/>) 맵을 짓고,
/// 단계(정거장)마다 전투·퍼즐·함정을 차례로 이어 간다. 행성마다의 이야기와 순서는 PlanetController.*.cs에 나눠 둔다.
///
/// 죽으면 마지막 단계의 시작 방에서 다시 한다. 지나온 문은 열린 채다.
/// 길을 잃으면 V — 바닥에 다음 목표까지의 길이 잠시 그려진다.
/// </summary>
[DefaultExecutionOrder(-200)]
public partial class PlanetController : ChapterController
{
    private static string _scene;
    private static int _checkpoint;
    private static bool _arrived;

    public static void Restore(string scene, int step)
    {
        _scene = scene;
        _checkpoint = step;
        _arrived = step > 0;
        Solved.Clear();
    }

    public static void ResetCheckpoint()
    {
        _scene = null;
        _checkpoint = 0;
        _arrived = false;
        Solved.Clear();
    }

    /// <summary>이번 도전에서 이미 푼 퍼즐 — 뒤이은 전투에서 쓰러져도 다시 풀게 하지 않는다.</summary>
    private static readonly HashSet<string> Solved = new HashSet<string>();

    private PlanetInfo _info;
    private PlanetLevel _level;
    private float K;
    private int _step;
    private Transform _dressing;
    private MinionBoss _boss;

    // 안내판
    private string _titleKo = "", _titleEn = "", _bodyKo = "", _bodyEn = "";
    private System.Func<Vector3> _goal;
    private System.Func<bool, string> _extra;   // 본문 끝에 덧붙이는 변하는 정보(남은 시간)

    public override int StepNumber => _step + 1;
    public override int StepTotal => _info.scene == PlanetInfo.EchoDeck ? 3 : 4;
    public override bool ShowObjective => !Talking && _boss == null && !StorySlides.Showing;
    public override string BossName => _boss != null ? _boss.Title : "";
    public string PlanetName => _info.title;
    public PlanetLevel Level => _level;
    /// <summary>지금 가야 할 곳(점검·길 안내).</summary>
    public Vector3? Goal => _goal?.Invoke();
    public MinionBoss Boss => _boss;

    public override void GetStepText(bool korean, out string title, out string body)
    {
        title = korean ? _titleKo : _titleEn;
        body = korean ? _bodyKo : _bodyEn;
        string extra = LiveText(korean);
        if (!string.IsNullOrEmpty(extra)) body += "\n" + extra;
    }

    public override string LiveText(bool korean) => _extra?.Invoke(korean);

    // ---------- 준비 ----------

    protected override void Awake()
    {
        base.Awake();
        FindActors();
        K = Unit / 1.8f;
        string scene = SceneManager.GetActiveScene().name;
        if (_scene != scene)
        {
            _scene = scene;
            _checkpoint = 0;
            _arrived = false;
            Solved.Clear();
        }
        _step = _checkpoint;
        _info = PlanetInfo.All[Mathf.Max(0, PlanetInfo.IndexOf(scene))];
        _level = new PlanetLevel(_info, K);
        SetUpAir();
        Dress();
        MinionBoss.Active = null;

        var (room, x, z, yaw) = StartSpot(_step);
        // 시작하자마자 등 뒤의 소품에 카메라가 막히지 않게 비운다
        for (float back = 0f; back < 4.5f; back += 1.5f)
            Clear(_level[room].At(x, z) - Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * back * K);
        Player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        JumpMap.Teleport(Player.transform, _level[room].At(x, z) + Vector3.up * 0.08f * K);
    }

    /// <summary>공기의 색과 안개, 그리고 플레이어의 손전등.</summary>
    private void SetUpAir()
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = _info.ambient * 1.9f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = _info.fog;
        RenderSettings.fogDensity = 1.35f / (_info.fogMeters * K);
        RenderSettings.reflectionIntensity = 0.35f;

        var cam = Camera.main;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = _info.fog;
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = 120f * K;
        var torch = new GameObject("Flashlight").AddComponent<Light>();
        _torch = torch.transform;
        torch.type = LightType.Spot;
        torch.spotAngle = 62f;
        torch.innerSpotAngle = 24f;
        torch.range = 26f * K;
        torch.color = new Color(0.92f, 0.96f, 1f);
        torch.intensity = 34f * K * K;
        torch.shadows = LightShadows.Soft;
        torch.shadowNearPlane = 0.02f;
    }

    /// <summary>벽을 따라 소품을 늘어놓는다. 문 앞은 비우고, 퍼즐이 들어설 때 겹치는 것은 치운다(<see cref="Clear"/>).</summary>
    private void Dress()
    {
        _dressing = new GameObject("Dressing").transform;
        _dressing.SetParent(_level.root, false);
        var rng = new System.Random(_info.key.GetHashCode());
        string dress = _info.key == "echo" ? "kit_props" : "dress_" + _info.key;   // ECHO는 공용 소품만 쓴다
        foreach (var r in _level.rooms.Values)
        {
            if (r.pit || Mathf.Min(r.cells.width, r.cells.height) < 2) continue;
            bool arena = r.height > 8.5f * K;   // 보스방은 구석만 채운다
            int n = arena ? 6 : (r.cells.width + r.cells.height) * 2;
            for (int i = 0; i < n; i++)
            {
                int side = rng.Next(4);
                float along = Mathf.Lerp(0.08f, 0.92f, (float)rng.NextDouble());
                if (arena) along = rng.Next(2) == 0 ? 0.05f : 0.95f;
                Vector3 inward = side == 0 ? Vector3.forward : side == 1 ? Vector3.back : side == 2 ? Vector3.right : Vector3.left;
                Vector3 at = side == 0 ? r.At(along, 0f) : side == 1 ? r.At(along, 1f) : side == 2 ? r.At(0f, along) : r.At(1f, along);

                int pick = rng.Next(10);
                string model = "kit_props", part;
                bool solid = true;
                if (pick < 5) { model = dress; part = "Dress_" + rng.Next(6); solid = part != "Dress_5"; }
                else if (pick == 5) { part = "PipeCluster"; solid = false; }
                else if (pick == 6) part = _info.key == "ignis" || _info.key == "rubra" ? "Barrel" : "CryoPod";
                else if (pick == 7) part = "CrateStack";
                else part = pick == 8 ? "Crate" : "Barrel";
                if (!Kit.Has(part, model)) { model = "kit_props"; part = "Crate"; solid = true; }

                Vector3 p = r.ClampedInside(at, (solid ? 0.95f : 0.2f) * K);
                p.y = r.min.y;
                if (r.doors.Exists(d => (d.transform.position - p).magnitude < 3.1f * K)) continue;
                bool crowded = false;
                foreach (Transform o in _dressing) if ((o.position - p).magnitude < 1.7f * K) { crowded = true; break; }
                if (crowded) continue;

                var t = Kit.Anchor(part, _dressing, p, Quaternion.LookRotation(inward).eulerAngles.y + (solid ? (float)rng.NextDouble() * 30f - 15f : 0f));
                var prop = Kit.Spawn(part, t, K, new Vector3(0.9f, 0.9f, 0.9f), model);
                if (!solid) continue;
                // 카메라가 소품 속으로 들어가지 않게 보이는 높이만큼 막는다
                float top = 0.9f * K;
                foreach (var mr in prop.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, mr.bounds.max.y - p.y);
                Kit.Box(t, K, new Vector3(0f, top * 0.5f / K, 0f), new Vector3(1f, top / K, 1f));
            }
        }
    }

    /// <summary>이 자리 둘레의 소품을 치운다.</summary>
    private void Clear(params Vector3[] spots)
    {
        for (int i = _dressing.childCount - 1; i >= 0; i--)
        {
            var t = _dressing.GetChild(i);
            foreach (var s in spots)
                if ((t.position - s).magnitude < 2.1f * K) { t.gameObject.SetActive(false); Destroy(t.gameObject); break; }
        }
    }

    // ---------- 진행 ----------

    private IEnumerator Start()
    {
        yield return null;   // 카메라·HUD가 자리 잡은 뒤에
        yield return UpgradeMenu.Offer(SaveGame.ExpectedUpgrades());
        if (!_arrived)
        {
            SaveGame.Reached(_step);
            yield return Arrival();
            _arrived = true;
        }
        Build(_step);
        for (; _step < StepTotal; _step++)
        {
            _checkpoint = _step;
            SaveGame.Reached(_step);
            Progress01 = 0f;
            _extra = null;
            Talking = false;
            GrantTimeForce(30f);
            Stats.Heal(Stats.MaxHealth);   // 정거장마다 숨을 돌린다(죽어서 다시 하는 것과 같은 조건)
            yield return Run(_step);
        }
        Talking = true;
        yield return Ending();
    }

    private IEnumerator Run(int step)
    {
        switch (_info.key)
        {
            case "echo": return EchoStep(step);
            case "verdia": return VerdiaStep(step);
            case "ignis": return IgnisStep(step);
            case "rubra": return RubraStep(step);
            default: return GlaciaStep(step);
        }
    }

    private IEnumerator Arrival()
    {
        switch (_info.key)
        {
            case "echo": return EchoArrival();
            case "verdia": return VerdiaArrival();
            case "ignis": return IgnisArrival();
            case "rubra": return RubraArrival();
            default: return GlaciaArrival();
        }
    }

    private IEnumerator Ending()
    {
        switch (_info.key)
        {
            case "echo": return EchoEnding();
            case "verdia": return VerdiaEnding();
            case "ignis": return IgnisEnding();
            case "rubra": return RubraEnding();
            default: return GlaciaEnding();
        }
    }

    /// <summary>처음부터 놓여 있는 장치(점프 구간·레이저)와, 이 단계에서 잠겨 있어야 할 문.</summary>
    private void Build(int step)
    {
        switch (_info.key)
        {
            case "echo": EchoBuild(step); break;
            case "verdia": VerdiaBuild(step); break;
            case "ignis": IgnisBuild(step); break;
            case "rubra": RubraBuild(step); break;
            default: GlaciaBuild(step); break;
        }
    }

    private (char room, float x, float z, float yaw) StartSpot(int step)
    {
        switch (_info.key)
        {
            case "echo": return EchoStart(step);
            case "verdia": return VerdiaStart(step);
            case "ignis": return IgnisStart(step);
            case "rubra": return RubraStart(step);
            default: return GlaciaStart(step);
        }
    }

    // ---------- 안내 ----------

    private void Objective(string titleKo, string titleEn, string bodyKo, string bodyEn, System.Func<Vector3> goal)
    {
        _titleKo = titleKo; _titleEn = titleEn;
        _bodyKo = bodyKo; _bodyEn = bodyEn;
        _goal = goal;
        _extra = null;
        Progress01 = 0f;
    }

    private System.Func<Vector3> To(char room) => () => _level[room].Center;

    private void Lock(string pairs, bool locked = true)
    {
        foreach (string p in pairs.Split(' ')) _level.Door(p[0], p[1]).Locked = locked;
    }

    private void Unlock(string pairs)
    {
        Lock(pairs, false);
        GameSfx.Play(Sfx.TimeSupport, volume: 0.5f, pitch: 1.4f);
    }

    private Vector3 At(char room, float x, float z) => _level[room].At(x, z);

    // ---------- 무전(조작을 막지 않는 대사) ----------

    private readonly Queue<(string, string, string, string)> _radio = new Queue<(string, string, string, string)>();
    private float _radioGap;

    private void Radio(string whoKo, string whoEn, string ko, string en) => _radio.Enqueue((whoKo, whoEn, ko, en));
    private void RadioArcana(string ko, string en) => Radio("아르카나", "ARCANA", ko, en);
    private void RadioMe(string ko, string en) => Radio("나", "ME", ko, en);

    /// <summary>쓰러뜨리지 않은 적이 있는가.</summary>
    private bool Fighting => CountDead() < Enemies.Count;

    private readonly Dictionary<string, float> _hintNext = new Dictionary<string, float>();

    /// <summary>하수인과 싸우는 동안 상황이 바뀌면 아르카나가 할 일을 말해 준다. 같은 말은 한동안 되풀이하지 않는다.</summary>
    private void SpeakHint()
    {
        if (_boss == null || _boss.IsDead || Talking || Stats.IsDead) return;
        string ko = _boss.Hint(true);
        if (string.IsNullOrEmpty(ko) || (_hintNext.TryGetValue(ko, out float next) && Time.time < next)) return;
        _hintNext[ko] = Time.time + 30f;
        RadioLine.Show("아르카나", "ARCANA", ko, _boss.Hint(false));
    }

    private void TickRadio()
    {
        // 싸우는 동안에는 읽을 겨를이 없다 — 무리를 모두 쓰러뜨린 뒤에 들려준다
        if (Talking || _boss != null || Time.time < _radioGap || _radio.Count == 0 || Fighting) return;
        var (whoKo, whoEn, ko, en) = _radio.Dequeue();
        RadioLine.Show(whoKo, whoEn, ko, en);
        _radioGap = RadioLine.Until + 0.35f;
    }

    /// <summary>잠긴 문을 열 때 — 카메라가 그 문을 비추는 동안 이야기를 나누고 돌아온다. 다음에 갈 곳을 눈으로 보여 준다.</summary>
    private IEnumerator Reveal(string pairs, params (string ko, string en)[] arcana)
    {
        while (_remembering || Stats.IsDead || TimeShiftController.RewindActive) yield return null;
        Talking = true;
        string first = pairs.Split(' ')[0];
        var door = _level.Door(first[0], first[1]);
        // 플레이어가 다가갈 쪽에서 바라본다
        var way = _level.Path(Player.transform.position, door.transform.position);
        Vector3 before = way.Count > 2 ? way[way.Count - 2] : Player.transform.position;
        Vector3 look = door.transform.forward;
        if (Vector3.Dot(door.transform.position - before, look) < 0f) look = -look;
        Player.ScriptedFace(door.transform.position);
        var cam = Camera.main.GetComponent<ThirdPersonCamera>();
        cam.SetCinematicFocus(door.transform, 2.4f * K, Quaternion.LookRotation(look).eulerAngles.y);
        yield return new WaitForSeconds(1.3f);
        Unlock(pairs);
        door.Presented = true;
        yield return new WaitForSeconds(1f);
        foreach (var (ko, en) in arcana) yield return Arcana(ko, en);
        cam.SetCinematicFocus(null);
        yield return new WaitForSeconds(0.7f);
        door.Presented = false;
        Talking = false;
    }

    private bool _remembering;

    /// <summary>
    /// 음성 기록. 들으면 그날의 장면이 화면에 펼쳐지고, 끝나면 '나'가 한마디를 남긴다.
    /// 진행과는 상관없는 이야기 조각이다. 싸우는 중에는 들을 수 없다.
    /// </summary>
    private void Log(Vector3 at, string whoKo, string whoEn, string memory, (string ko, string en) thought, params (string ko, string en)[] lines)
    {
        Clear(at);
        var t = Kit.Anchor("Log", _level.root, at);
        var stand = Kit.Spawn("Crate", t, K * 0.8f, new Vector3(0.9f, 0.8f, 0.8f));
        stand.localRotation = Quaternion.identity;
        var device = Kit.Spawn("LogDevice", t, K * 1.8f, new Vector3(0.18f, 0.1f, 0.3f));
        device.localPosition = Vector3.up * 0.63f * K;
        Kit.Box(t, K, new Vector3(0f, 0.35f, 0f), new Vector3(0.75f, 0.7f, 0.7f));
        var lamp = Kit.Lamp(t, new Vector3(0f, 1.1f, 0f), new Color(1f, 0.85f, 0.45f), 3f, 1.6f, K);
        bool heard = false;
        Interactable.Attach(t.gameObject, 1.9f * K, "기록 재생", "PLAY LOG", () =>
        {
            heard = true;
            lamp.enabled = false;
            GameSfx.Play(Sfx.Reload, volume: 0.6f, pitch: 1.6f);
            StartCoroutine(Remember(whoKo, whoEn, memory, thought, lines));
        }, () => !heard && !Fighting && _extra == null);   // 남은 시간을 재는 중에도 멈춰 세우지 않는다
    }

    private IEnumerator Remember(string whoKo, string whoEn, string memory, (string ko, string en) thought, (string ko, string en)[] lines)
    {
        _remembering = Talking = true;
        string path = "Story/memory_" + memory;
        bool picture = HasSlide(path);
        if (picture)
        {
            StorySlides.Show(path, 1.2f);
            yield return new WaitForSeconds(2f);
        }
        foreach (var (ko, en) in lines) { yield return Say(whoKo, whoEn, ko, en); Talking = true; }
        if (picture) yield return StorySlides.Hide(1f);
        yield return Me(thought.ko, thought.en);
        _remembering = Talking = false;
    }

    // ---------- 전투 ----------

    private LevelRoom PlayerRoom => _level.RoomAt(Player.transform.position);

    private IEnumerator Enter(char room, float inset = 1.6f)
    {
        var r = _level[room];
        // 좁은 통로에서는 여유를 줄인다 — 폭의 절반을 넘기면 어디에 서도 '들어왔다'가 되지 않는다
        float margin = Mathf.Min(inset * K, 0.25f * Mathf.Min(r.Size.x, r.Size.z));
        while (Stats.IsDead || !r.Contains(Player.transform.position, margin)) yield return null;
    }

    /// <summary>방 안, 플레이어에게서 최소 4m 떨어진 자리에 부른다.</summary>
    private void SpawnIn<T>(LevelRoom room, int count) where T : EtherEnemy
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 best = room.Center;
            float score = float.MinValue;
            for (int tries = 0; tries < 14; tries++)
            {
                Vector3 p = room.ClampedInside(room.At(Random.value, Random.value), 1.3f * K);
                float d = Vector3.Distance(p, Player.transform.position) / K;
                float s = d < 4f ? d - 50f : -Mathf.Abs(d - 7f);
                foreach (var e in Enemies) if (!e.IsDead) s -= Mathf.Max(0f, 2.5f - Vector3.Distance(e.transform.position, p) / K) * 6f;
                if (Physics.CheckSphere(p + Vector3.up * 0.8f * K, 0.45f * K, ~0, QueryTriggerInteraction.Ignore)) s -= 30f;
                if (s > score) { score = s; best = p; }
            }
            best.y = room.min.y;
            if (typeof(T) == typeof(EtherLurker))
            {
                var vent = Kit.Anchor("Vent", _level.root, best, Random.value * 360f);
                Kit.Spawn("Vent", vent, K, new Vector3(1.2f, 0.06f, 0.95f));
                Destroy(vent.gameObject, 14f);
            }
            Enemies.Add(EtherEnemy.Spawn<T>(best, Player.transform, room, Unit));
        }
    }

    /// <summary>방을 봉쇄하고 무리를 차례로 막아 낸다.</summary>
    private IEnumerator Lockdown(char id, params System.Action<LevelRoom>[] waves)
    {
        var room = _level[id];
        yield return Enter(id, 2f);
        Seal(room, true);
        GameSfx.Play(Sfx.BossCharge, volume: 0.6f, pitch: 0.7f);
        yield return new WaitForSeconds(0.7f);
        for (int w = 0; w < waves.Length; w++)
        {
            waves[w](room);
            for (float quiet = 0f; quiet < 1f; quiet += Time.deltaTime)
            {
                KeepIn(room);
                Progress01 = (w + (float)CountDead() / Mathf.Max(1, Enemies.Count)) / waves.Length;
                if (CountDead() < Enemies.Count || TimeShiftController.RewindActive || Stats.IsDead) quiet = 0f;
                yield return null;
            }
            RemoveEnemies();
        }
        Stats.Heal(Stats.MaxHealth * 0.4f);
        Seal(room, false);
        GameSfx.Play(Sfx.TimeSupport, volume: 0.5f, pitch: 1.3f);
    }

    /// <summary>봉쇄된 방에서 시간을 되감아 문밖으로 나가 버렸으면 안으로 들여놓는다 — 닫힌 문 앞에 갇히지 않게.</summary>
    private void KeepIn(LevelRoom room)
    {
        Vector3 at = Player.transform.position;
        if (TimeShiftController.RewindActive || Stats.IsDead || room.Contains(at, -0.4f * K)) return;
        Vector3 inside = room.ClampedInside(at, 1.3f * K);
        inside.y = room.min.y + 0.08f * K;
        JumpMap.Teleport(Player.transform, inside);
        GameSfx.Play(Sfx.BossTeleport, volume: 0.5f, pitch: 1.4f);
    }

    private void Seal(LevelRoom room, bool on)
    {
        foreach (var d in room.doors) d.Sealed = on;
        foreach (var l in room.lamps) l.GetComponent<LampFlicker>().Alarm = on;
    }

    /// <summary>기다리지 않는 습격. 뒤이은 전투나 단계 끝에서 정리된다.</summary>
    private IEnumerator Ambush<T>(char id, int count, float inset = 1.5f) where T : EtherEnemy
    {
        yield return Enter(id, inset);
        SpawnIn<T>(_level[id], count);
    }

    private IEnumerator Wait(Puzzle p)
    {
        while (!p.Solved || Stats.IsDead)
        {
            Progress01 = p.Progress01;
            yield return null;
        }
        Progress01 = 1f;
        yield return new WaitForSeconds(0.6f);
    }

    /// <summary>남아 있는 습격 적을 흩어 버린다.</summary>
    private void DissolveAll()
    {
        foreach (var e in Enemies) e.Dissolve();
        foreach (var e in Enemies) Destroy(e.gameObject, 1f);
        Enemies.Clear();
    }

    /// <summary>터미널에서 E로 하는 일 하나를 기다린다.</summary>
    private IEnumerator Use(Vector3 at, float yaw, string ko, string en)
    {
        Clear(at);
        var t = Kit.Anchor("Terminal", _level.root, at, yaw);
        Kit.Spawn("Terminal", t, K, new Vector3(0.8f, 1.1f, 0.5f));
        var screen = Kit.MakeGlow(Kit.Spawn("TerminalScreen", t, K, new Vector3(0.6f, 1.2f, 0.3f)));
        Kit.Box(t, K, new Vector3(0f, 0.6f, 0f), new Vector3(0.8f, 1.2f, 0.7f));
        Kit.Lamp(t, new Vector3(0f, 1.6f, 0.6f), _info.accent, 4f, 2f, K);
        bool used = false;
        var i = Interactable.Attach(t.gameObject, 2.2f * K, ko, en, () => used = true);
        while (!used || Stats.IsDead)
        {
            Kit.Tint(screen, _info.accent, 1.6f + 0.8f * Mathf.Sin(Time.time * 4f));
            yield return null;
        }
        Destroy(i);
        Kit.Tint(screen, Color.Lerp(_info.accent, Color.white, 0.4f), 3f);
        GameSfx.Play(Sfx.Reload, pitch: 0.8f);
    }

    // ---------- 하수인 ----------

    private IEnumerator BossFight<T>(char id, System.Func<IEnumerator> intro) where T : MinionBoss
    {
        var room = _level[id];
        bool retry = _bossSeen == _info.scene;
        yield return Enter(id, 2.2f);
        while (_remembering) yield return null;
        DissolveAll();
        Seal(room, true);
        Talking = true;
        yield return new WaitForSeconds(0.4f);
        _boss = EtherEnemy.Spawn<T>(room.Center, Player.transform, room, Unit);
        Player.ScriptedFace(room.Center);
        GameSfx.Play(Sfx.BossRoar);
        if (!retry)
        {
            var cam = Camera.main.GetComponent<ThirdPersonCamera>();
            cam.SetCinematicFocus(_boss.transform, 4.2f * K);
            yield return new WaitForSeconds(2.2f);
            yield return intro();
            cam.SetCinematicFocus(null);
            yield return new WaitForSeconds(0.7f);
            _bossSeen = _info.scene;
        }
        Stats.Heal(Stats.MaxHealth);
        GrantTimeForce(60f);
        foreach (var l in room.lamps) l.GetComponent<LampFlicker>().Alarm = false;
        MinionBoss.Active = _boss;
        Talking = false;
        _boss.Wake(2.4f);   // 하수인은 한가운데서 기다린다 — 첫 수를 읽을 틈

        for (float quiet = 0f; quiet < 1.4f; quiet += Time.deltaTime)
        {
            KeepIn(room);
            Progress01 = 1f - _boss.Health01;
            if (!_boss.IsDead || TimeShiftController.RewindActive || Stats.IsDead) quiet = 0f;
            yield return null;
        }
        // 여기서부터는 다치지도, 되감기지도 않는다
        Talking = true;
        MinionBoss.Active = null;
        Vector3 at = room.Center;
        Destroy(_boss.gameObject);
        _boss = null;
        Seal(room, false);
        yield return FreeAnchor(at);
    }

    private static string _bossSeen;

    /// <summary>하수인이 지키던 에테르 닻이 솟아올라 빛을 되찾는다.</summary>
    private IEnumerator FreeAnchor(Vector3 at)
    {
        var root = Kit.Anchor("EtherAnchor", _level.root, at);
        Kit.Spawn("Anchor", root, K, new Vector3(1f, 3f, 1f));
        var core = Kit.Spawn("AnchorCore", root, K, Vector3.one * 0.7f);
        if (Kit.Has("AnchorCore")) core.localPosition = Vector3.up * 1.7f * K;
        var glow = Kit.MakeGlow(core);
        var lamp = Kit.Lamp(root, new Vector3(0f, 1.8f, 0f), _info.accent, 14f, 20f, K);
        var cam = Camera.main.GetComponent<ThirdPersonCamera>();
        Player.ScriptedFace(at);
        cam.SetCinematicFocus(root, 3.2f * K);
        GameSfx.Play(Sfx.TimeSupport);
        for (float t = 0f; t < 2.4f; t += Time.deltaTime)
        {
            float e = Mathf.SmoothStep(0f, 1f, t / 1.6f);
            root.position = at + Vector3.up * (e - 1f) * 3.2f * K;
            Kit.Tint(glow, Color.Lerp(_info.accent, Color.white, 0.35f), 1f + 4f * e);
            lamp.intensity = 20f * K * K * e;
            yield return null;
        }
    }

    private static bool HasSlide(string path) => Resources.Load<Texture2D>(path) != null;

    private IEnumerator ShowSlide(string name)
    {
        string path = $"Planets/{_info.key}_{name}";
        if (!HasSlide(path)) yield break;
        StorySlides.Show(path, name == "arrive" ? 0f : 1f);
        yield return new WaitForSeconds(2f);   // 말이 나오기 전에 그림을 볼 틈
    }

    /// <summary>다음 장으로. 넘어가기 전에 강화를 하나 고른다.</summary>
    private IEnumerator SetSail(int route)
    {
        CutsceneDialogue.Hide();
        yield return UpgradeMenu.Offer(SaveGame.ExpectedUpgrades() + 1);
        Talking = true;
        Voyage.Depart(route);
    }

    // ---------- 매 프레임 ----------

    private Transform _torch;

    /// <summary>손전등은 카메라가 보는 쪽을 몸 앞에서 비춘다 — 카메라에서 비추면 플레이어 등이 하얗게 뜬다.</summary>
    private void LateUpdate()
    {
        if (_torch == null || Camera.main == null) return;
        var cam = Camera.main.transform;
        Vector3 ahead = cam.forward;
        ahead.y = 0f;
        _torch.SetPositionAndRotation(Player.transform.position + Vector3.up * 1.35f * K + ahead.normalized * 0.55f * K, cam.rotation);
    }

    private LineRenderer _path;
    private float _pathUntil;

    /// <summary>플레이어가 직접 움직이고 있는 때인가.</summary>
    private bool Playing => !Talking && !Stats.IsDead && !PauseMenu.IsPaused && !TimeShiftController.RewindActive && !ScreenFader.Busy;

    private void Update()
    {
        bool active = !Talking && !Stats.IsDead && !PauseMenu.IsPaused && !TimeShiftController.RewindActive;
        var kb = Keyboard.current;
        Interactable.Tick(Player.transform.position, active, kb != null && kb.eKey.wasPressedThisFrame);
        TickRadio();
        SpeakHint();
        if (Playing) ShowTheWay();
        if (active && kb != null && kb.vKey.wasPressedThisFrame && _goal != null && _boss == null)
        {
            _pathUntil = Time.time + 5f;
            GameSfx.Play(Sfx.Reload, volume: 0.4f, pitch: 1.8f);
        }
        DrawPath();
    }

    private Vector3 _lastGoal;
    private string _lastTitle;

    /// <summary>
    /// 목표가 새로 생기거나 옮겨 가면 길을 한 번 그려 보여 주고, 한참 헤매면 다시 그려 준다.
    /// 쓸 수 있는 물건이 가까이 있으면 멀리서도 보이게 이름을 띄운다.
    /// </summary>
    private void ShowTheWay()
    {
        var thing = Interactable.Current == null ? Interactable.Nearby(Player.transform.position, 3.6f) : null;
        if (thing != null && _level.RoomAt(thing.transform.position) == PlayerRoom)
            Coach.Tag(thing, thing.PromptAt, "◇ " + thing.Prompt(true), "◇ " + thing.Prompt(false), _info.accent, 17);

        if (_goal == null || _boss != null || Fighting) return;
        Vector3 goal = _goal();
        if (_lastTitle != _titleKo || (goal - _lastGoal).magnitude > 1.5f * K || Time.time > _pathUntil + 40f)
        {
            _lastTitle = _titleKo;
            _lastGoal = goal;
            _pathUntil = Mathf.Max(_pathUntil, Time.time + 6f);
        }
        else if (Time.time > _pathUntil + 1.5f && PlayerRoom != _level.RoomAt(goal))
            Coach.Show("path", "V", "길 다시 보기", "Show the way again", null, () => Keyboard.current != null && Keyboard.current.vKey.isPressed);
    }

    private LineRenderer _beacon;

    private void DrawPath()
    {
        if (_path == null)
        {
            _path = Kit.Line(_level.root, "Path", 0.24f * K, _info.accent);
            _path.enabled = false;
            _beacon = Kit.Line(_level.root, "Beacon", 0.16f * K, _info.accent);
        }
        bool on = Time.time < _pathUntil && _goal != null && _boss == null && !Talking && !Fighting;
        _path.enabled = _beacon.enabled = on;
        if (!on) return;
        var points = _level.Path(Player.transform.position, _goal());
        _path.positionCount = points.Count;
        for (int i = 0; i < points.Count; i++)
            _path.SetPosition(i, new Vector3(points[i].x, 0.12f * K, points[i].z));
        float a = Mathf.Clamp01(_pathUntil - Time.time) * (0.8f + 0.2f * Mathf.Sin(Time.time * 6f));
        _path.startColor = new Color(_info.accent.r, _info.accent.g, _info.accent.b, a * 0.7f);
        _path.endColor = new Color(_info.accent.r, _info.accent.g, _info.accent.b, a);
        // 목표 자리에 서는 빛기둥
        Vector3 end = points[points.Count - 1];
        _beacon.SetPosition(0, end + Vector3.up * 0.1f * K);
        _beacon.SetPosition(1, end + Vector3.up * 3f * K);
        _beacon.startColor = _path.endColor;
        _beacon.endColor = new Color(_info.accent.r, _info.accent.g, _info.accent.b, 0f);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        MinionBoss.Active = null;
        RadioLine.Hide();
        _level?.Close();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ResetCheckpoint();
        _bossSeen = null;
        RadioLine.Hide();
    }
}
