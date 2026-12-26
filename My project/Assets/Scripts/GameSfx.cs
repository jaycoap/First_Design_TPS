using UnityEngine;

/// <summary>
/// 게임 효과음 종류. 이름이 곧 Resources/Sounds/Sfx 의 파일 이름이다(이름_1, 이름_2 … 는 번갈아 나는 변주).
/// 추가할 때는 맨 뒤에 붙이고(씬에 번호로 저장된 것이 있다) Tools/make_sfx.py 에 같은 이름의 소리를 만든다.
/// </summary>
public enum Sfx
{
    PlayerFire,     // 플레이어 레이저 발사
    Impact,         // 탄착
    CritImpact,     // 약점(머리) 탄착
    Reload,         // 재장전
    GhostFire,      // 과거의 나(협공) 발사
    TimeSupport,    // 협공 발동
    PlayerHurt,     // 플레이어 피격
    BossCharge,     // 보스 레이저 충전
    BossLaser,      // 보스 레이저 발사
    BossSwing,      // 보스 할퀴기
    BossRush,       // 보스 돌진(할퀴기와 다른 소리 — 달려드는 바람)
    BossTeleport,   // 보스 텔레포트
    MeteorImpact,   // 운석 착탄
    BossRoar,       // 보스 등장(인트로 컷신)
    BossDeath,      // 보스 사망
    TextTick,       // 대사가 한 글자씩 나올 때

    // 플레이어의 몸과 총
    StepMetal, StepGrass, StepRock, StepIce, Roll, Dodge, Jump, Land, ReloadPerfect, ReloadFail,
    // 맞은 것의 재질
    HitMetal, HitFlesh, HitCrystal, HitStone,
    // 화면과 안내
    CueIn, CueDone, Danger, UiMove, UpgradeOpen, UpgradePick, ScreenOn, LogPlay, Beacon, Heal,
    // 문과 장치
    DoorOpen, DoorClose, Alarm, Unlock, PuzzleTone, PuzzleGood, PuzzleWrong, PuzzleSolved,
    PrismTurn, Switch, PickUp, Socket, Crumble, FallBack, LaserHazard,
    // 일반 적
    EnemySpawn, DroneCharge, DroneShot, DroneDeath, LurkerGrowl, LurkerSwing, LurkerDeath,
    CrawlerHiss, CrawlerLeap, CrawlerLand, CrawlerDeath, Skitter, WardenRaise, WardenSlam, WardenShot, WardenDeath,
    // 하수인
    HeavyStep, HeavyStepMetal, BossStagger, BlastGround, Explosion,
    DrillRev, DrillBurst, DrillThrust, RockCrash, RockLift, BeastRoar, ClawRip,
    ForgeWind, ForgePunch, LavaErupt, LavaLob, ForgeRoar,
    IceCharge, IceBeam, IceBlink, IceShatter, IceSing, Frost,
    PsyLift, PsyThrow, SpearHum, SpearThrow, PsyGrip, GripBreak,
    ThornHiss, VineSlash, VineCrack, ThornGrow, MatriarchCry,
    // 디스트로이어와 시간
    BossBullets, BossVanish, BossAppear, BossPain, OrbBurst, ShardVolley, ShardHit, CrystalBreak, CrystalGrow,
    // 항해
    EngineBoost, DriveCharge, JumpDrive,
}

/// <summary>
/// 효과음 세트. 종류마다 다음 순서로 소리를 정한다.
///  1) <see cref="GameSfxOverrides"/>로 씬에서 직접 지정한 클립
///  2) 구해 둔 음원(<see cref="ResourceName"/>)
///  3) <c>Resources/Sounds/Sfx/</c> 에 구워 둔 효과음(Tools/make_sfx.py). 변주가 여럿이면 번갈아 쓴다
/// 전체 음량은 <see cref="MasterVolume"/>으로 한 번에 조절한다.
///
/// 재생은 32개짜리 보이스 풀을 돌려쓴다(연사해도 GameObject를 새로 만들지 않는다).
/// </summary>
public static class GameSfx
{
    /// <summary>전체 음량 배수(0~1).</summary>
    public static float MasterVolume { get; set; } = 0.8f;

    /// <summary>1m가 월드에서 얼마인가. 플레이어가 자기 키로 알려 준다 — 멀어질 때 작아지는 정도가 여기서 나온다.</summary>
    public static float Meter { get; set; } = 0.1f;

    private const int PoolSize = 32;
    private const float SameSoundGap = 0.04f;   // 같은 소리가 한순간에 겹치면 하나만 낸다
    private const string SoundFolder = "Sounds/";

    private static readonly int Count = System.Enum.GetValues(typeof(Sfx)).Length;
    private static readonly AudioClip[][] _clips = new AudioClip[Count][];
    private static readonly int[] _turn = new int[Count];
    private static readonly float[] _lastAt = new float[Count];
    private static GameObject _root;
    private static AudioSource[] _sources;
    private static VoiceLimiter[] _limiters;
    private static int _next;

    /// <summary>이 종류에 쓸 클립을 직접 지정한다(null이면 원래 소리로 되돌아간다).</summary>
    public static void Override(Sfx id, AudioClip clip) => _clips[(int)id] = clip != null ? new[] { clip } : null;

    /// <summary>화면(플레이어) 기준 2D 재생 — 총소리·재장전·시간 능력처럼 '내 소리'에 쓴다.</summary>
    public static void Play(Sfx id, float volume = 1f, float pitch = 1f)
        => PlayInternal(id, Vector3.zero, false, volume, pitch);

    /// <summary>월드 위치에서 나는 3D 재생 — 탄착·보스 공격처럼 '저기서 나는 소리'에 쓴다.</summary>
    public static void PlayAt(Sfx id, Vector3 position, float volume = 1f, float pitch = 1f)
        => PlayInternal(id, position, true, volume, pitch);

    private static void PlayInternal(Sfx id, Vector3 position, bool spatial, float volume, float pitch)
    {
        float since = Time.unscaledTime - _lastAt[(int)id];
        if (since >= 0f && since < SameSoundGap) return;
        AudioClip clip = Clip(id);
        if (clip == null) return;
        _lastAt[(int)id] = Time.unscaledTime;

        AudioSource src = NextSource(out VoiceLimiter limiter);
        if (src == null) return;

        src.transform.position = position;
        src.spatialBlend = spatial ? 1f : 0f;
        src.minDistance = 5f * Meter;
        src.maxDistance = 65f * Meter;
        src.clip = clip;
        src.pitch = pitch;
        src.volume = Mathf.Clamp01(volume * DefaultVolume(id) * MasterVolume);

        // 쓸 구간이 지정돼 있으면 그 지점부터 재생하고, 끝나는 지점에서 끊는다
        PlayWindow(id, out float start, out float end);
        src.time = start > 0f ? Mathf.Clamp(start, 0f, Mathf.Max(0f, clip.length - 0.02f)) : 0f;
        src.Play();

        if (limiter != null) limiter.Limit(end > start ? end - start : 0f, src.volume);
    }

    private static AudioClip Clip(Sfx id)
    {
        int i = (int)id;
        if (_clips[i] == null) _clips[i] = Load(id);
        var set = _clips[i];
        if (set.Length == 0) return null;
        // 같은 변주가 잇달아 나오지 않게 한 칸 이상 건너뛴다
        if (set.Length > 1) _turn[i] = (_turn[i] + Random.Range(1, set.Length)) % set.Length;
        return set[_turn[i] % set.Length];
    }

    /// <summary>
    /// Resources/Sounds 에 넣어둔 진짜 음원 파일 이름(확장자 제외). null이면 Sfx 폴더의 구운 소리를 쓴다.
    /// 음원을 새로 구하면 파일을 그 폴더에 넣고 여기에 이름만 추가하면 된다.
    /// </summary>
    private static string ResourceName(Sfx id)
    {
        switch (id)
        {
            case Sfx.PlayerFire: return "sound-work-futuristic-gun-shot-sci-fi-217154";
            case Sfx.Impact: return "47313572-sci-fi-sfx-8-350836";
            case Sfx.CritImpact: return "daviddumaisaudio-sci-fi-whoosh-impact-9-variations-204491";
            case Sfx.BossLaser: return "rescopicsound-sci-fi-elements-impact-hit-small-extended-230524";
            case Sfx.BossTeleport: return "freesound_community-swoosh-19-100109";
            case Sfx.BossRush: return "freesound_community-swoosh-11-46749";
            case Sfx.BossRoar: return "dragon-studio-alien-sounds-463202";
            default: return null;
        }
    }

    /// <summary>
    /// 음원에서 실제로 쓸 구간(초). start=0, end=0이면 클립 전체를 그대로 쓴다.
    ///
    /// 여러 변형이 한 파일에 이어 붙은 팩은 앞의 한 발만 잘라 써야 하고(안 그러면 한 번
    /// 맞을 때마다 변형이 줄줄이 다 울린다), 파일 맨 앞의 무음/도입부를 건너뛰어야
    /// 타격 순간과 소리가 어긋나지 않는다.
    /// </summary>
    private static void PlayWindow(Sfx id, out float start, out float end)
    {
        switch (id)
        {
            // '9 variations' 팩 — 앞의 도입부를 건너뛰고 첫 한 발만 쓴다
            case Sfx.CritImpact: start = 0.25f; end = 1f; return;
            default: start = 0f; end = 0f; return;
        }
    }

    private static AudioClip[] Load(Sfx id)
    {
        string name = ResourceName(id);
        var list = new System.Collections.Generic.List<AudioClip>();
        if (name != null)
        {
            var clip = Resources.Load<AudioClip>(SoundFolder + name);
            if (clip != null) list.Add(clip);
        }
        for (int n = 1; name == null || list.Count == 0; n++)
        {
            var clip = Resources.Load<AudioClip>($"{SoundFolder}Sfx/{id}_{n}");
            if (clip == null) break;
            list.Add(clip);
        }
        if (list.Count == 0) Debug.LogWarning($"[GameSfx] {id}에 쓸 소리가 없습니다. Tools/make_sfx.py 로 구워 주세요.");
        return list.ToArray();
    }

    private static AudioSource NextSource(out VoiceLimiter limiter)
    {
        EnsureRoot();
        int i = _next;
        _next = (_next + 1) % _sources.Length;
        limiter = _limiters[i];
        return _sources[i];
    }

    /// <summary>
    /// 보이스 하나를 정해진 시간 뒤에 멈춘다(긴 음원에서 앞부분만 쓸 때).
    /// 뚝 끊기면 '딱' 소리가 나므로 마지막 짧은 구간을 페이드해서 내린다.
    /// 보이스가 다음 소리에 재사용되면 Limit이 다시 불려 상태가 덮어써진다.
    /// </summary>
    private class VoiceLimiter : MonoBehaviour
    {
        private const float Fade = 0.08f;

        private AudioSource _src;
        private float _stopAt, _volume;

        internal void Bind(AudioSource src) => _src = src;

        /// <summary>seconds 뒤에 정지. 0 이하면 제한 없음(클립 끝까지 재생).</summary>
        internal void Limit(float seconds, float volume)
        {
            _volume = volume;
            _stopAt = seconds > 0f ? Time.unscaledTime + seconds : 0f;
        }

        private void Update()
        {
            if (_stopAt <= 0f || _src == null) return;

            float remain = _stopAt - Time.unscaledTime;
            if (remain > Fade) return;

            if (remain <= 0f)
            {
                _stopAt = 0f;
                _src.Stop();
                _src.volume = _volume;
                return;
            }
            _src.volume = _volume * (remain / Fade);
        }
    }

    private static void EnsureRoot()
    {
        if (_root != null) return;

        _root = new GameObject("GameSfx");
        Object.DontDestroyOnLoad(_root);

        _sources = new AudioSource[PoolSize];
        _limiters = new VoiceLimiter[PoolSize];
        for (int i = 0; i < PoolSize; i++)
        {
            var go = new GameObject($"Voice{i:00}");
            go.transform.SetParent(_root.transform, false);

            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.rolloffMode = AudioRolloffMode.Linear;
            _sources[i] = src;

            var limiter = go.AddComponent<VoiceLimiter>();
            limiter.Bind(src);
            _limiters[i] = limiter;
        }
    }

    /// <summary>구해 둔 음원의 음량. 구운 소리는 만들 때 이미 서로의 크기를 맞춰 두었다.</summary>
    private static float DefaultVolume(Sfx id)
    {
        switch (id)
        {
            case Sfx.PlayerFire: return 0.32f;   // 초당 10발이라 작게 — 겹쳐 울려도 뭉치지 않을 만큼만
            case Sfx.Impact: return 0.30f;
            case Sfx.CritImpact: return 0.55f;
            case Sfx.BossLaser: return 0.75f;
            case Sfx.BossRush: return 0.75f;   // 달려드는 소리라 크게 — 등 뒤에서도 알아채야 한다
            case Sfx.BossTeleport: return 0.60f;
            case Sfx.BossRoar: return 0.9f;   // 등장 연출 — 가장 크게
            default: return 1f;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => System.Array.Clear(_lastAt, 0, _lastAt.Length);
}
