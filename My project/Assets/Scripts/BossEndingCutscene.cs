using System.Collections;
using UnityEngine;

/// <summary>
/// 보스(디스트로이어) 격퇴 뒤 엔딩. 보스는 쓰러지지 않고 텔레포트로 달아나며(<see cref="BossController"/>),
/// 그 다음 이 컴포넌트가 아르카나와의 대화를 보여 준 뒤 인사 문구와 함께 타이틀로 돌아간다.
///
/// 현재 빌드는 보스 스테이지까지만 플레이할 수 있다 — 이야기는 "디스트로이어를 쫓아간다"에서 끊는다.
/// 조작 잠금은 BossController.CutsceneActive가 걸고 있다(씬이 바뀌면 함께 풀린다).
/// </summary>
public class BossEndingCutscene : MonoBehaviour
{
    [Tooltip("엔딩 대사가 끝나면 돌아갈 씬")]
    [SerializeField] private string titleScene = "TitleScene";

    [Tooltip("대사를 넘기지 않아도 이 시간(초)이 지나면 다음으로 넘어간다 — 긴 대사가 있어 넉넉히")]
    [SerializeField] private float lineAutoAdvance = 8f;

    [Tooltip("검은 화면에 인사 문구를 띄워 두는 시간(초)")]
    [SerializeField] private float thanksTime = 3.5f;

    private readonly struct Line
    {
        public readonly bool arcana;
        public readonly string ko, en;
        public Line(bool arcana, string ko, string en) { this.arcana = arcana; this.ko = ko; this.en = en; }
    }

    private static readonly Line[] Lines =
    {
        new Line(false,
            "아르카나! ALPHAZIA-1의 남아 있는 에테르는?\n조금이라도 있으면 회수해야해!",
            "Arcana! What's left of ALPHAZIA-1's ether?\nIf there's even a trace, we have to recover it!"),
        new Line(true,
            "방금까지 만난 디스트로이어가 모두 흡수한것으로 보여집니다.\n전투 간 사용한 공격에서 ALPHAZIA-1 에테르가 감지되었습니다.",
            "It appears the Destroyer you just faced absorbed all of it.\nALPHAZIA-1 ether was detected in the attacks it used during the fight."),
        new Line(false,
            "하... 회수는 어려울라나...",
            "Hah... So recovering it might be impossible..."),
        new Line(true,
            "ALPHAZIA-1의 에테르는 초대형이라\n완전히 흡수 및 소멸되기까지 약 3달정도 소요될것으로 보여집니다.",
            "ALPHAZIA-1's ether is colossal.\nFull absorption and dissolution should take roughly three months."),
        new Line(false,
            "아직 시간이 있군...\n디스트로이어의 좌표 보내줘 바로 출발한다.",
            "Then there's still time...\nSend me the Destroyer's coordinates. I'm leaving now."),
    };

    /// <param name="escapePoint">보스가 달아난 자리 — 대화 동안 플레이어가 그쪽을 바라본다</param>
    public IEnumerator Run(Vector3 escapePoint)
    {
        var player = FindFirstObjectByType<PlayerController>();
        if (player != null) player.ScriptedFace(escapePoint);

        foreach (var line in Lines)
        {
            yield return CutsceneDialogue.Say(
                line.arcana ? "아르카나" : "나", line.arcana ? "ARCANA" : "ME",
                line.ko, line.en, lineAutoAdvance);
        }
        CutsceneDialogue.Hide();

        ScreenFader.FadeToScene(titleScene,
            "현재 플레이가 가능한 부분은 보스 스테이지까지입니다.\n플레이 해주셔서 감사합니다.",
            "This build is playable up to the boss stage.\nThank you for playing.",
            thanksTime, fadeOut: 1.8f, hold: 0.4f, fadeIn: 1.4f);
    }

    private void OnDisable() => CutsceneDialogue.Hide();
}
