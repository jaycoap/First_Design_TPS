using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 게임 전체 배경음악. 게임이 시작될 때 하나 만들어져 씬이 바뀌어도 살아 있고,
/// 지금 어떤 장면인지를 보고 곡을 고른다 — 곡이 바뀔 때는 서로 겹치며 넘어간다(크로스페이드).
///
///  타이틀(MainMenu)        → Vast Space Looming
///  스토리(StoryController)  → Calm Hum
///  튜토리얼(TutorialController) → Mechanical Readiness
///  보스전                  → Time-Warp Assault — 도착 연출·등장 컷신 동안은 조용하다가 포효와 함께 시작
///  보스 체력 30% 이하       → Everything at Once (한 번 넘어가면 그 전투가 끝날 때까지 유지)
///  보스 격파               → 서서히 잦아든다
///  2장부터의 모든 장         → Echoes of the Void — 보스·하수인과 싸우는 동안은 보스전 곡
///
/// 음원은 전부 Suno AI로 만들었고 <c>Assets/Resources/Sounds/</c>에서 이름으로 불러온다.
/// 시간역행 재생 중에는 음정을 늘어뜨려 시간이 되감기는 감각에 붙인다.
/// 페이드는 Time.timeScale과 무관하게 unscaled 시간으로 처리한다.
/// </summary>
[DefaultExecutionOrder(-50)]
public class GameMusic : MonoBehaviour
{
    public enum Track { None, Title, Story, Tutorial, Boss, BossFinal, Chapter }

    /// <summary>Resources/Sounds 안의 파일 이름(확장자 제외).</summary>
    public static string ResourceName(Track t)
    {
        switch (t)
        {
            case Track.Title: return "Vast Space Looming";
            case Track.Story: return "Calm Hum";
            case Track.Tutorial: return "Mechanical Readiness";
            case Track.Boss: return "Time-Warp Assault";
            case Track.BossFinal: return "Everything at Once";
            case Track.Chapter: return "Echoes of the Void";
            default: return null;
        }
    }

    /// <summary>곡마다 볼륨 — 잔잔한 곡은 낮게, 전투곡은 조금 높게.</summary>
    private static float TrackVolume(Track t)
    {
        switch (t)
        {
            case Track.Title: return 0.45f;
            case Track.Story: return 0.32f;      // 대사를 읽는 장면이라 뒤에 깔리는 정도
            case Track.Tutorial: return 0.35f;
            case Track.Boss: return 0.42f;
            case Track.BossFinal: return 0.46f;
            case Track.Chapter: return 0.35f;
            default: return 0f;
        }
    }

    [Tooltip("전체 음악 볼륨 배율(곡별 볼륨에 곱한다)")]
    [SerializeField, Range(0f, 1f)] private float masterVolume = 1f;
    [Tooltip("장면이 바뀔 때 앞 곡이 잦아드는 시간(초)")]
    [SerializeField] private float fadeOutTime = 1.6f;
    [Tooltip("새 곡이 차오르는 시간(초)")]
    [SerializeField] private float fadeInTime = 2f;
    [Tooltip("2페이즈로 넘어갈 때 두 곡이 겹치는 시간(초) — 짧아야 '판이 바뀌었다'가 확 느껴진다")]
    [SerializeField] private float phaseCrossfade = 1f;
    [Tooltip("보스를 놓친 뒤에도 전투곡을 유지하는 시간(초).\n" +
             "시간역행이 보스 컴포넌트를 잠깐 끄는 동안 음악이 움푹 꺼지는 것을 막는다.")]
    [SerializeField] private float battleHoldTime = 1.5f;
    [Tooltip("시간역행 재생 중 음정 배율")]
    [SerializeField, Range(0.3f, 1f)] private float rewindPitch = 0.75f;

    private static GameMusic _instance;

    /// <summary>곡 하나를 재생하는 자리. 두 개를 번갈아 써서 겹치며 넘어간다.</summary>
    private class Voice
    {
        public AudioSource source;
        public Track track;
        public float level, target, rate;   // 페이드 상태 0~1
    }

    private readonly Voice[] _voices = new Voice[2];
    private int _active;
    private Track _current = Track.None;

    // 장면 판별(씬이 바뀔 때만 다시 찾는다)
    private bool _titleScene, _tutorialScene, _chapterScene;
    private BossController _finalLatchedFor;    // 이 보스 전투에서 2페이즈에 들어갔는가
    private float _lastBattleTime = -99f;

    /// <summary>재생기를 보장한다. 게임 시작 때 자동으로 불리고, 보스 씬도 한 번 더 확인한다.</summary>
    public static void Ensure()
    {
        if (_instance != null) return;
        _instance = FindFirstObjectByType<GameMusic>();
        if (_instance == null) new GameObject("GameMusic").AddComponent<GameMusic>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot() => Ensure();

    private void Awake()
    {
        if (_instance != null && _instance != this) { Destroy(gameObject); return; }
        _instance = this;
        DontDestroyOnLoad(gameObject);

        for (int i = 0; i < _voices.Length; i++)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
            src.volume = 0f;
            src.spatialBlend = 0f;     // 2D — 카메라 위치와 무관하게 일정하게 들린다
            src.dopplerLevel = 0f;
            src.ignoreListenerPause = true;
            _voices[i] = new Voice { source = src };
        }

        SceneManager.sceneLoaded += OnSceneLoaded;
        ScanScene();
    }

    private void OnDestroy()
    {
        if (_instance != this) return;
        _instance = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => ScanScene();

    private void ScanScene()
    {
        _titleScene = FindFirstObjectByType<MainMenu>() != null;
        _tutorialScene = FindFirstObjectByType<TutorialController>() != null;
        _chapterScene = FindFirstObjectByType<ChapterOpening>() != null || FindFirstObjectByType<ChapterController>() != null;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        Track want = WantedTrack();
        if (want != _current) SwitchTo(want);

        float pitch = TimeShiftController.RewindActive ? rewindPitch : 1f;
        foreach (var v in _voices)
        {
            v.level = Mathf.MoveTowards(v.level, v.target, v.rate * dt);
            if (v.level > 0.001f)
            {
                if (!v.source.isPlaying) v.source.Play();
                v.source.volume = TrackVolume(v.track) * masterVolume * v.level;
                v.source.pitch = Mathf.MoveTowards(v.source.pitch, pitch, 2f * dt);
            }
            else if (v.source.isPlaying && v.target <= 0f)
            {
                v.source.Stop();
                v.source.pitch = 1f;
            }
        }
    }

    /// <summary>지금 장면에 맞는 곡.</summary>
    private Track WantedTrack()
    {
        if (_titleScene) return Track.Title;
        if (StoryController.Active != null) return Track.Story;
        if (_tutorialScene) return Track.Tutorial;

        var minion = MinionBoss.Active;
        if (minion != null)
        {
            _lastBattleTime = Time.unscaledTime;
            return minion.IsDead ? _current : Track.Boss;
        }

        var boss = BossController.Active;
        if (boss != null && !boss.IsDead && boss.isActiveAndEnabled && !boss.IntroPlaying)
        {
            _lastBattleTime = Time.unscaledTime;
            if (boss.FinalPhase) _finalLatchedFor = boss;   // 되감기로 체력이 올라가도 곡은 되돌리지 않는다
            return _finalLatchedFor == boss ? Track.BossFinal : Track.Boss;
        }

        // 시간역행이 보스를 잠깐 끈 사이 — 전투곡을 그대로 둔다
        bool holding = (_current == Track.Boss || _current == Track.BossFinal) &&
                       Time.unscaledTime - _lastBattleTime <= battleHoldTime &&
                       (boss == null || !boss.IsDead);
        if (!holding && _chapterScene && (boss == null || boss.IsDead)) return Track.Chapter;
        return holding ? _current : Track.None;   // 도착 연출·등장 컷신 동안, 그리고 격파 뒤엔 조용히
    }

    private void SwitchTo(Track want)
    {
        bool phaseChange = _current == Track.Boss && want == Track.BossFinal;
        _current = want;

        // 지금 곡은 잦아들게
        var old = _voices[_active];
        old.target = 0f;
        old.rate = 1f / Mathf.Max(0.05f, phaseChange ? phaseCrossfade : fadeOutTime);

        if (want == Track.None) return;

        var clip = Resources.Load<AudioClip>("Sounds/" + ResourceName(want));
        if (clip == null)
        {
            Debug.LogWarning($"[GameMusic] 'Assets/Resources/Sounds/{ResourceName(want)}' 음원을 찾지 못했습니다.");
            return;
        }

        // 다른 자리에서 새 곡을 처음부터 올린다
        _active = 1 - _active;
        var v = _voices[_active];
        v.source.Stop();
        v.source.clip = clip;
        v.source.time = 0f;
        v.source.pitch = 1f;
        v.track = want;
        v.level = 0f;
        v.target = 1f;
        v.rate = 1f / Mathf.Max(0.05f, phaseChange ? phaseCrossfade : fadeInTime);
    }
}
