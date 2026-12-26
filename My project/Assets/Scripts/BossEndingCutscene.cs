using System.Collections;
using UnityEngine;

/// <summary>
/// 보스(디스트로이어) 격퇴 뒤 엔딩. 보스는 쓰러지지 않고 텔레포트로 달아나며(<see cref="BossController"/>),
/// 그 다음 이 컴포넌트가 아르카나와의 대화를 보여 준 뒤 2장(추격)으로 넘어간다.
///
/// 조작 잠금은 BossController.CutsceneActive가 걸고 있다(씬이 바뀌면 함께 풀린다).
/// 다른 보스전의 엔딩은 이 클래스를 상속해 보스에 붙여 두면 그쪽이 쓰인다(<see cref="EchoEndingCutscene"/>).
/// </summary>
public class BossEndingCutscene : MonoBehaviour
{
    [Tooltip("엔딩 대사가 끝나면 넘어갈 씬 — 2장 도입")]
    [SerializeField] private string nextScene = "Chapter2StoryScene";

    [Tooltip("대사를 넘기지 않아도 이 시간(초)이 지나면 다음으로 넘어간다 — 긴 대사가 있어 넉넉히")]
    [SerializeField] private float lineAutoAdvance = 8f;

    [Tooltip("검은 화면에 장 제목을 띄워 두는 시간(초)")]
    [SerializeField] private float chapterTitleTime = 2.2f;

    /// <param name="escapePoint">보스가 달아난 자리 — 대화 동안 플레이어가 그쪽을 바라본다</param>
    public virtual IEnumerator Run(Vector3 escapePoint)
    {
        FacePlayerTo(escapePoint);

        yield return Me("아르카나! ALPHAZIA-1의 남아 있는 에테르는?\n조금이라도 있으면 회수해야해!",
            "Arcana! What's left of ALPHAZIA-1's ether?\nIf there's even a trace, we have to recover it!");
        yield return Arcana("방금까지 만난 디스트로이어가 모두 흡수한것으로 보여집니다.\n전투 간 사용한 공격에서 ALPHAZIA-1 에테르가 감지되었습니다.",
            "It appears the Destroyer you just faced absorbed all of it.\nALPHAZIA-1 ether was detected in the attacks it used during the fight.");
        yield return Me("하... 회수는 어려울라나...",
            "Hah... So recovering it might be impossible...");
        yield return Arcana("ALPHAZIA-1의 에테르는 초대형이라\n완전히 흡수 및 소멸되기까지 약 3달정도 소요될것으로 보여집니다.",
            "ALPHAZIA-1's ether is colossal.\nFull absorption and dissolution should take roughly three months.");
        yield return Me("아직 시간이 있군...\n디스트로이어의 좌표 보내줘 바로 출발한다.",
            "Then there's still time...\nSend me the Destroyer's coordinates. I'm leaving now.");
        CutsceneDialogue.Hide();
        yield return UpgradeMenu.Offer(SaveGame.ExpectedUpgrades() + 1);

        ScreenFader.FadeToScene(nextScene, "2장\n\n잔 향", "CHAPTER 2\n\nECHO",
            chapterTitleTime, fadeOut: 1.8f, hold: 0.4f, fadeIn: 1.4f);
    }

    protected static void FacePlayerTo(Vector3 point)
    {
        var player = FindFirstObjectByType<PlayerController>();
        if (player != null) player.ScriptedFace(point);
    }

    protected IEnumerator Me(string ko, string en) => Say("나", "ME", ko, en);
    protected IEnumerator Arcana(string ko, string en) => Say("아르카나", "ARCANA", ko, en);
    protected IEnumerator Say(string whoKo, string whoEn, string ko, string en)
        => CutsceneDialogue.Say(whoKo, whoEn, ko, en, lineAutoAdvance);

    private void OnDisable() => CutsceneDialogue.Hide();
}
