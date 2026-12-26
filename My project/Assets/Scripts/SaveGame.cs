using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 진행 상황 저장/불러오기. 씬과 '도달한 단계'를 파일로 남긴다 — 죽었을 때 다시 시작하는 지점과 같은 단위다.
/// (체력·적의 위치까지 되살리지는 않는다. 불러오면 그 단계의 처음부터 이어 간다)
///
/// - 자동 저장(<see cref="Auto"/>칸): 씬에 들어가거나 다음 단계에 도달할 때마다 덮어쓴다. 타이틀의 '이어하기'가 읽는다.
/// - 수동 저장(1~<see cref="ManualSlots"/>칸): 일시정지 메뉴(<see cref="PauseMenu"/>)에서 고른 칸에 쓴다.
///
/// 파일은 persistentDataPath/Saves 아래 JSON. 에디터에서 시험 플레이한 기록이 빌드의 저장을 덮지 않게 폴더를 나눈다.
/// </summary>
public static class SaveGame
{
    [Serializable]
    public class Data
    {
        public int version = 1;
        public string scene;
        public int step;
        public double playSeconds;
        public string savedAt;   // 현지 시각 "yyyy-MM-dd HH:mm"
        public bool cleared;     // 최종 엔딩까지 봤는가
        public int[] upgrades;   // 강화 단계(없으면 강화가 생기기 전의 저장)
    }

    /// <summary>저장할 수 있는 씬과 단계 이름. 씬을 추가하면 여기에 한 줄 넣는다.</summary>
    private struct Stage
    {
        public string scene, ko, en;
        public string[] stepsKo, stepsEn;
        public int upgrades;   // 이 씬에 올 때까지 골랐어야 할 강화 수(= 정화한 행성 수)
    }

    private const string BossScene = "Chapter1Scene", Chapter2 = "Chapter2Scene", Chapter3 = "Chapter3Scene";
    private const string OldBossScene = "SampleScene";   // v1.6.3까지의 1장 보스 씬 이름. 그때의 저장도 읽는다

    private static readonly Stage[] Stages =
    {
        new Stage { scene = "StoryScene", ko = "1장 — 관제실", en = "CH.1 — CONTROL ROOM" },
        new Stage { scene = "TutorialScene", ko = "1장 — 장비 정비", en = "CH.1 — MAINTENANCE" },
        new Stage { scene = BossScene, ko = "1장 — Plant Space", en = "CH.1 — PLANT SPACE",
                    stepsKo = new[] { "도착", "디스트로이어" }, stepsEn = new[] { "ARRIVAL", "DESTROYER" } },
        // 항해는 단계가 곧 구간이고, 구간마다 고른 강화 수가 다르다(ExpectedUpgrades)
        new Stage { scene = Voyage.Scene, ko = "항해", en = "VOYAGE",
                    stepsKo = new[] { "ECHO-7로", "VERDIA-3으로", "IGNIS-4로", "RUBRA-5로", "GLACIA-6으로", "둥지로" },
                    stepsEn = new[] { "TO ECHO-7", "TO VERDIA-3", "TO IGNIS-4", "TO RUBRA-5", "TO GLACIA-6", "TO THE NEST" } },
        new Stage { scene = "Chapter2StoryScene", ko = "2장 — 잔향", en = "CH.2 — ECHO", upgrades = 1 },
        new Stage { scene = PlanetInfo.EchoDeck, ko = "2장 — ECHO-7 하역 갑판", en = "CH.2 — ECHO-7 DECK", upgrades = 1,
                    stepsKo = new[] { "어두운 갑판", "비상 전력", "과거의 발자국" },
                    stepsEn = new[] { "DARK DECK", "EMERGENCY POWER", "FOOTSTEPS OF THE PAST" } },
        new Stage { scene = Chapter2, ko = "2장 — ECHO-7 중계실", en = "CH.2 — ECHO-7 RELAY", upgrades = 1,
                    stepsKo = new[] { "오염된 드론", "쌍둥이 결정", "중계기 방어", "디스트로이어의 잔향" },
                    stepsEn = new[] { "TAINTED DRONES", "TWIN CRYSTALS", "RELAY DEFENSE", "DESTROYER - ECHO" } },
        new Stage { scene = PlanetInfo.Verdia, ko = "3장 — VERDIA-3", en = "CH.3 — VERDIA-3", upgrades = 2,
                    stepsKo = new[] { "버려진 온실", "종자 보관고", "양수장", "가시 여왕" },
                    stepsEn = new[] { "LOST GREENHOUSE", "SEED VAULT", "PUMP STATION", "THORN MATRIARCH" } },
        new Stage { scene = PlanetInfo.Ignis, ko = "4장 — IGNIS-4", en = "CH.4 — IGNIS-4", upgrades = 3,
                    stepsKo = new[] { "꺼지지 않는 제련소", "냉각로", "주조 라인", "용광로의 거신" },
                    stepsEn = new[] { "RESTLESS FOUNDRY", "COOLING PLANT", "CASTING LINE", "FORGE COLOSSUS" } },
        new Stage { scene = PlanetInfo.Rubra, ko = "5장 — RUBRA-5", en = "CH.5 — RUBRA-5", upgrades = 4,
                    stepsKo = new[] { "멈춘 채굴선", "무너진 갱도", "분쇄 구역", "갱도의 포식자" },
                    stepsEn = new[] { "SILENT MINE", "COLLAPSED TUNNEL", "CRUSHER YARD", "BORE REAPER" } },
        new Stage { scene = PlanetInfo.Glacia, ko = "6장 — GLACIA-6", en = "CH.6 — GLACIA-6", upgrades = 5,
                    stepsKo = new[] { "얼어붙은 기록 보관소", "봉인된 기록", "기억의 방", "얼어붙은 관측자" },
                    stepsEn = new[] { "FROZEN ARCHIVE", "SEALED RECORDS", "HALL OF MEMORY", "FROZEN OBSERVER" } },
        new Stage { scene = "Chapter3StoryScene", ko = "최종장 — 원점", en = "FINAL — ORIGIN", upgrades = 6 },
        new Stage { scene = Chapter3, ko = "최종장 — 둥지", en = "FINAL — THE NEST", upgrades = 6,
                    stepsKo = new[] { "둥지의 짐승", "여섯 봉인", "둥지의 수호자", "디스트로이어" },
                    stepsEn = new[] { "NEST BEASTS", "SIX SEALS", "NEST WARDEN", "DESTROYER" } },
    };

    public const int Auto = 0;
    public const int ManualSlots = 3;

    private static Data _current;       // 지금 플레이 중인 지점
    private static double _playSeconds;
    private static float _mark = -1f;   // 플레이 시간을 재기 시작한 시각(음수 = 재지 않는 중)

    /// <summary>마지막으로 자동 저장한 시각(Time.unscaledTime). HUD가 잠깐 알리는 데 쓴다.</summary>
    public static float LastAutoSaveTime { get; private set; } = -100f;

    /// <summary>수동으로 저장할 진행 상황이 있는가.</summary>
    public static bool CanSave => _current != null;

    // ---------- 기록 ----------

    /// <summary>지금 씬에서 이 단계에 도달했다 — 자동 저장한다.</summary>
    public static void Reached(int step) => Reached(SceneManager.GetActiveScene().name, step);

    private static void Reached(string scene, int step)
    {
        if (FindStage(scene) < 0) return;
        _current = new Data { scene = scene, step = step };
        if (Write(Auto)) LastAutoSaveTime = Time.unscaledTime;
    }

    /// <summary>지점은 그대로 두고 강화만 새로 남긴다.</summary>
    public static void SaveProgress()
    {
        if (_current != null && Write(Auto)) LastAutoSaveTime = Time.unscaledTime;
    }

    /// <summary>지금 씬에 올 때까지 골랐어야 할 강화 수. 난이도(<see cref="Balance"/>)의 기준이기도 하다.</summary>
    public static int ExpectedUpgrades()
    {
        int stage = FindStage(SceneManager.GetActiveScene().name);
        if (stage < 0) return 0;
        return Stages[stage].scene == Voyage.Scene ? Voyage.Route + 1 : Stages[stage].upgrades;
    }

    /// <summary>최종 엔딩을 봤다. '이어하기'가 끝난 이야기를 다시 가리키지 않게 표시해 둔다.</summary>
    public static void MarkCleared()
    {
        if (_current == null) return;
        _current.cleared = true;
        Write(Auto);
    }

    /// <summary>고른 칸에 현재 지점을 쓴다. 실패하면 false(디스크가 가득 찼거나 쓰기가 막힌 경우).</summary>
    public static bool Write(int slot)
    {
        if (_current == null) return false;
        Tick();
        _current.playSeconds = _playSeconds;
        _current.upgrades = Upgrades.ToArray();
        _current.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        try
        {
            Directory.CreateDirectory(Folder);
            // 쓰는 도중에 꺼져도 앞 저장이 깨지지 않게, 임시 파일에 다 쓴 뒤 바꿔치기한다
            string path = PathOf(slot), temp = path + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(_current, true));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
            return true;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            Debug.LogWarning($"[저장] {slot}번 칸에 쓰지 못했습니다: {e.Message}");
            return false;
        }
    }

    /// <summary>칸을 읽는다. 비었거나 읽을 수 없는 파일이면 null.</summary>
    public static Data Read(int slot)
    {
        try
        {
            string path = PathOf(slot);
            if (!File.Exists(path)) return null;
            var data = JsonUtility.FromJson<Data>(File.ReadAllText(path));
            if (data != null && data.scene == OldBossScene) data.scene = BossScene;
            int stage = data != null ? FindStage(data.scene) : -1;
            if (stage < 0) return null;
            data.step = Mathf.Clamp(data.step, 0, StepCount(stage) - 1);
            return data;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
        {
            Debug.LogWarning($"[저장] {slot}번 칸을 읽지 못했습니다: {e.Message}");
            return null;
        }
    }

    public static bool HasAny()
    {
        for (int i = 0; i <= ManualSlots; i++)
            if (Read(i) != null) return true;
        return false;
    }

    // ---------- 시작 / 불러오기 ----------

    /// <summary>처음부터 시작할 때 부른다 — 앞 판의 재시작 지점과 플레이 시간을 비운다.</summary>
    public static void BeginNew()
    {
        GuideBook.Forget();
        Clear();
    }

    private static void Clear()
    {
        ClearSceneState();
        Upgrades.Restore(null);
        _current = null;
        _playSeconds = 0;
        _mark = -1f;
    }

    /// <summary>저장된 지점으로 간다.</summary>
    public static void Load(Data data)
    {
        if (data == null || ScreenFader.Busy) return;
        Clear();   // 이미 본 안내는 이어하기에서 다시 띄우지 않는다
        _playSeconds = data.playSeconds;
        Upgrades.Restore(data.upgrades);
        if (data.scene == BossScene) BossArrivalCutscene.SkipOnRestart = data.step > 0;
        if (data.scene == Chapter2) Chapter2Controller.Restore(data.step);
        if (data.scene == Chapter3) Chapter3Controller.Restore(data.step);
        if (data.scene == Voyage.Scene) Voyage.Restore(data.step);
        if (PlanetInfo.IndexOf(data.scene) >= 0) PlanetController.Restore(data.scene, data.step);
        ScreenFader.FadeToScene(data.scene);
    }

    /// <summary>씬을 넘어 살아남는 전역 상태를 비운다(되감기 중에 나가도 다음 씬의 조작이 잠기지 않게).</summary>
    public static void ClearSceneState()
    {
        TimeShiftController.ResetGlobalState();
        CutsceneDialogue.Hide();
        BossArrivalCutscene.SkipOnRestart = false;
        Chapter2Controller.ResetCheckpoint();
        Chapter3Controller.ResetCheckpoint();
        PlanetController.ResetCheckpoint();
        Time.timeScale = 1f;
    }

    // ---------- 표시 ----------

    public static string Describe(Data data, bool korean)
    {
        int i = FindStage(data.scene);
        if (i < 0) return "";
        var s = Stages[i];
        string text = korean ? s.ko : s.en;
        if (s.stepsKo != null) text += "  /  " + (korean ? s.stepsKo : s.stepsEn)[data.step];
        return text;
    }

    public static string DescribeTime(Data data, bool korean)
    {
        var t = TimeSpan.FromSeconds(data.playSeconds);
        string text = $"{data.savedAt}   ·   {(korean ? "플레이" : "PLAYED")} {(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}";
        if (data.cleared) text += korean ? "   ·   엔딩 완료" : "   ·   CLEARED";
        return text;
    }

    // ---------- 내부 ----------

    private static string Folder => Path.Combine(Application.persistentDataPath, Application.isEditor ? "Saves_Editor" : "Saves");
    private static string PathOf(int slot) => Path.Combine(Folder, slot == Auto ? "auto.json" : $"slot{slot}.json");
    private static int FindStage(string scene) => Array.FindIndex(Stages, s => s.scene == scene);
    private static int StepCount(int stage) => Stages[stage].stepsKo?.Length ?? 1;

    private static void Tick()
    {
        if (_mark < 0f) return;
        _playSeconds += Time.realtimeSinceStartup - _mark;
        _mark = Time.realtimeSinceStartup;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Tick();
        bool playing = FindStage(scene.name) >= 0;
        _mark = playing ? Time.realtimeSinceStartup : -1f;
        if (!playing) return;

        // 2장·최종장은 단계를 스스로 알린다(ChapterController 쪽 Start). 나머지는 씬에 들어온 것이 곧 저장 지점이다.
        if (scene.name != Chapter2 && scene.name != Chapter3 && PlanetInfo.IndexOf(scene.name) < 0)
            Reached(scene.name, scene.name == Voyage.Scene ? Voyage.Route : scene.name == BossScene && BossArrivalCutscene.SkipOnRestart ? 1 : 0);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Init()
    {
        _current = null;
        _playSeconds = 0;
        _mark = -1f;
        LastAutoSaveTime = -100f;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }
}
