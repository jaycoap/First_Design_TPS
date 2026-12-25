using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 오프닝 스토리. 전투 튜토리얼(<see cref="TutorialController"/>)보다 앞선, 별도의 전용 맵에서
/// 진행한다 — 순서는 <b>스토리 → 튜토리얼 → 보스</b>.
///
/// 이 컴포넌트는 씬에 미리 놓여 있다 — <c>Tools/TPS/게임 흐름/…</c> 에디터 도구가
/// 스토리 맵 위에 Player·카메라와 함께 배치해 둔다.
///
/// 진행 방식은 단순하다: 대사(<see cref="Beats"/>)를 순서대로 띄우고, 플레이어가 입력하면
/// 다음으로 넘어간다. 조작(이동·사격·시간 능력)은 대사가 끝날 때까지 잠근다 — 보스 등장
/// 컷신이 <see cref="BossController.CutsceneActive"/>로 잠그는 것과 같은 이유다. 전개를
/// 보고 있는 동안 캐릭터가 화면 밖으로 걸어 나가거나 허공에 총을 쏘면 몰입이 깨진다.
/// </summary>
public class StoryController : MonoBehaviour
{
    /// <summary>한 마디의 대사. 화자 이름이 비어 있으면 표시하지 않는다(내레이션).</summary>
    private readonly struct Beat
    {
        public readonly string speakerKorean, speakerEnglish, textKorean, textEnglish;

        public Beat(string speakerKorean, string speakerEnglish, string textKorean, string textEnglish)
        {
            this.speakerKorean = speakerKorean;
            this.speakerEnglish = speakerEnglish;
            this.textKorean = textKorean;
            this.textEnglish = textEnglish;
        }
    }

    /// <summary>지금 살아 있는 스토리(없으면 null). HudUI가 이걸 보고 대사창을 그린다.</summary>
    public static StoryController Active { get; private set; }

    /// <summary>
    /// 대사가 진행 중이라 조작이 잠겨 있는가. BossController.CutsceneActive와 같은 자리에서
    /// OR로 묶여 쓰인다(PlayerController/PlayerShooter/ThirdPersonCamera/TimeShiftController).
    /// </summary>
    public static bool StoryActive => (Active != null && Active._locked) || Chapter2Controller.Locked;

    [Tooltip("이 대사들이 끝나면 넘어갈 씬 이름 — 전투 튜토리얼 맵")]
    [SerializeField] private string nextScene = "TutorialScene";

    [Tooltip("대사가 뜬 직후 이 시간(초) 동안은 입력을 받지 않는다 — 이전 화면의 클릭이 그대로 씹혀 " +
             "한 번에 두 마디가 넘어가는 것을 막는다.")]
    [SerializeField] private float beatGuardTime = 0.35f;

    [Tooltip("마지막 대사 다음, 씬을 넘기기 전의 여백(초)")]
    [SerializeField] private float finishDelay = 0.8f;

    /// <summary>
    /// 오프닝 대사. 이야기는 여기(코드)에만 둔다 — 인스펙터 배열로 두면 씬에 저장된 옛 대사가
    /// 코드를 고쳐도 계속 남아서, 어느 쪽이 진짜 대본인지 알 수 없게 된다.
    ///
    /// 세계관
    ///  - 에테르: 모든 물질의 기원. 모든 행성은 중심에 자신의 에테르를 품고 있다.
    ///  - 행성 관리자: 행성에 문제가 생기면 에테르를 과거로 되돌리고, 되돌릴 수 없으면
    ///    특정 시점의 복제 상태로 롤백한다. 관리자 자신도 자기 에테르로 과거로 돌아가거나
    ///    스스로를 복제할 수 있다(= 크로노 브레이크 T / 타임 어소리티 G).
    ///  - 에테르는 클수록 더 먼 과거로 간다. 플레이어의 에테르는 작아서 5초 전까지만 돌아간다.
    ///  - 흐름: 관제실 모니터로 ALPHAZIA-1 이상 감지 → 출동 준비 중 행성 붕괴 → 너무 빠른 붕괴에
    ///    의문 → 행성 관리 거점 Plant Space로 이동(튜토리얼) → 이미 망가진 행성들 → 디스트로이어(보스) 등장
    /// </summary>
    private static readonly Beat[] Beats =
    {
        new Beat("", "",
            "에테르 — 모든 물질의 기원.\n모든 행성은 그 중심에 자신만의 에테르를 품고 있다.",
            "Ether — the origin of all matter.\nEvery planet holds its own ether at its core."),
        new Beat("", "",
            "행성에 이상이 생기면 관리자는 그 에테르를 과거로 되돌린다.\n" +
            "되돌릴 수 없다면, 기록해 둔 시점의 복제 상태로 롤백시킨다.",
            "When a planet falters, its manager turns that ether back into the past.\n" +
            "If it cannot be turned back, it is rolled back to a recorded clone state."),
        new Beat("", "",
            "나는 행성 관리자다.\n오늘도 이 관제실에서 담당 구역 행성들의 에테르를 지켜보고 있었다.",
            "I am a planet manager.\nFrom this control room, I watch over the ether of the planets in my sector."),
        new Beat("아르카나", "ARCANA",
            "경고. ALPHAZIA-1 에테르 수치 급락.\n행성 구조 안정도 41%… 38%… 계속 하락 중.",
            "Warning. ALPHAZIA-1 ether levels plunging.\nStructural stability 41%... 38%... still falling."),
        new Beat("나", "ME",
            "ALPHAZIA-1? 지난 점검 때만 해도 멀쩡했는데.\n에테르 복원 준비해. 바로 출동한다.",
            "ALPHAZIA-1? It was fine at the last inspection.\nPrep an ether restore. I'm heading out now."),
        new Beat("아르카나", "ARCANA",
            "ALPHAZIA-1 에테르 반응… 소실.\n행성 붕괴가 확인되었습니다.",
            "ALPHAZIA-1 ether signature... lost.\nPlanetary collapse confirmed."),
        new Beat("나", "ME",
            "…벌써? 경보가 뜬 지 몇 분도 안 됐어.\n행성이 이렇게 빨리 무너질 리가 없다.",
            "...Already? The alert went up minutes ago.\nA planet does not collapse this fast."),
        new Beat("나", "ME",
            "되돌릴 틈조차 주지 않았다.\n이건 사고가 아니야. 누군가 일부러 부순 거다.",
            "It didn't even leave time to turn it back.\nThis was no accident. Someone destroyed it."),
        new Beat("아르카나", "ARCANA",
            "Plant Space 관측 링크 응답 없음.\n행성 관리 거점과의 연결이 끊겼습니다.",
            "No response from the Plant Space observation link.\nConnection to the planet management hub has been lost."),
        new Beat("나", "ME",
            "Plant Space로 간다.\n거기라면 무슨 일이 벌어지고 있는지 직접 볼 수 있어.",
            "I'm going to Plant Space.\nFrom there I can see for myself what is happening."),
        new Beat("", "",
            "관리자도 자신의 에테르로 과거로 돌아가고, 스스로를 복제할 수 있다.\n" +
            "다만 내 에테르는 너무 작다 — 돌아갈 수 있는 건 고작 5초 전까지.",
            "A manager can also turn back their own ether, or clone themselves.\n" +
            "But my ether is small — it only reaches five seconds into the past."),
        new Beat("", "",
            "에테르가 클수록 더 먼 과거로 갈 수 있다.\n" +
            "그렇다면… 행성 하나를 순식간에 지워 버린 그것의 에테르는, 얼마나 거대한 걸까.",
            "The greater the ether, the further back it can reach.\n" +
            "Then how vast is the ether of the thing that erased a planet in an instant?"),
        new Beat("아르카나", "ARCANA",
            "출동 전 장비 정비가 필요합니다.\n정비 구역으로 이동해 무기와 에테르 장비를 점검하십시오.",
            "Equipment maintenance is required before deployment.\nProceed to the maintenance bay and check your weapon and ether gear."),
    };

    private int _index = -1;
    private float _shownAt;
    private bool _locked;

    private void Awake()
    {
        Active = this;
        _locked = true;
    }

    private void OnDestroy()
    {
        if (Active == this) Active = null;
    }

    private void Start() => NextBeat();

    private void Update()
    {
        if (ScreenFader.Busy) return;   // 이미 넘어가는 중

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Debug.Log("[Story] 건너뛰고 튜토리얼로 넘어갑니다.");
            Finish();
            return;
        }

        if (_index >= Beats.Length) return;   // Finish() 대기 중(마지막 대사 이후 여백)
        if (Time.time - _shownAt < beatGuardTime) return;

        bool advance = (Keyboard.current != null &&
                        (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.eKey.wasPressedThisFrame))
                    || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
        if (advance) NextBeat();
    }

    private void NextBeat()
    {
        _index++;
        _shownAt = Time.time;

        if (_index >= Beats.Length) Invoke(nameof(Finish), finishDelay);
    }

    /// <summary>
    /// 화면을 서서히 어둡게 한 뒤 튜토리얼 맵을 부르고, 거기서 다시 밝힌다.
    /// 조작 잠금은 풀지 않는다 — 어두워지는 동안 캐릭터가 움직이면 안 되고,
    /// 씬이 바뀌면 이 컴포넌트와 함께 잠금도 사라진다.
    /// </summary>
    private void Finish()
    {
        CancelInvoke(nameof(Finish));
        Time.timeScale = 1f;
        ScreenFader.FadeToScene(nextScene);
    }

    // ---------- HUD가 읽는 값 ----------

    /// <summary>지금 보여 줄 대사가 있는가(마지막 대사를 넘긴 뒤의 여백 동안은 false).</summary>
    public bool HasBeat => _index >= 0 && _index < Beats.Length;

    public int BeatNumber => _index + 1;
    public int BeatTotal => Beats.Length;

    /// <summary>현재 대사. 화자가 없으면 빈 문자열을 돌려준다.</summary>
    public void GetBeatText(bool korean, out string speaker, out string body)
    {
        if (!HasBeat) { speaker = ""; body = ""; return; }
        var b = Beats[_index];
        speaker = korean ? b.speakerKorean : b.speakerEnglish;
        body = korean ? b.textKorean : b.textEnglish;
    }
}
