using System.Collections;
using UnityEngine;

/// <summary>
/// 최종 엔딩. 디스트로이어가 모은 시간을 놓치고 흩어진 뒤, 그것이 왜 과거로 가려 했는지가 밝혀지고
/// 여섯 에테르가 제자리로 돌아간다. 끝나면 타이틀로 간다.
/// </summary>
public class FinalEndingCutscene : BossEndingCutscene
{
    [SerializeField] private string titleScene = "TitleScene";

    public override IEnumerator Run(Vector3 escapePoint)
    {
        FacePlayerTo(escapePoint);
        yield return Arcana("디스트로이어의 에테르 반응이 흩어지고 있습니다.\n…기록 하나가 남았습니다.",
                            "The Destroyer's ether is scattering.\n...It left one record behind.");

        StorySlides.Show("Chapter3/ch3_origin");
        yield return new WaitForSeconds(2f);
        yield return Say("", "", "기록 속에서 그것은, 무너지는 행성 앞에 무릎을 꿇고 있었다.",
                         "In the record, it was kneeling before a crumbling planet.");
        yield return Arcana("관리자 식별 부호를 확인했습니다.\n디스트로이어는… 가장 처음의 관리자였습니다.",
                            "I have confirmed a manager's identification code.\nThe Destroyer was... the very first manager.");
        yield return Me("자기 행성을 잃은 날로 돌아가려고…\n다른 행성들을 연료로 쓴 거야.",
                        "It wanted to go back to the day it lost its planet...\nso it burned other planets as fuel.");
        yield return Arcana("관리자님도 여섯 에테르를 쓰면 같은 일을 할 수 있습니다.\nALPHAZIA-1이 부서지기 전으로 돌아가는 것도 가능합니다.",
                            "With the six ethers, you could do the same.\nYou could return to before ALPHAZIA-1 was destroyed.");
        yield return Me("…아니. 되감는 건 내 5초로 충분해.\n이건 원래 있던 곳으로 돌려보낸다.",
                        "...No. My five seconds are enough.\nThese are going back where they belong.");

        StorySlides.Show("Chapter3/ch3_release");
        yield return new WaitForSeconds(2f);
        yield return Say("", "", "여섯 줄기의 빛이 둥지를 뚫고, 저마다의 하늘로 흩어졌다.",
                         "Six lights broke through the nest,\neach flying home to its own sky.");

        StorySlides.Show("Chapter3/ch3_restored");
        yield return new WaitForSeconds(2f);
        yield return Arcana("ALPHAZIA-1의 에테르 농도가 회복되고 있습니다.\n예상 복구 기간은… 석 달입니다.",
                            "ALPHAZIA-1's ether is recovering.\nEstimated time to full recovery... three months.");
        yield return Me("석 달이라. 이번엔 기다릴 만하네.\n…관리 일지, 이어서 쓰자. 아르카나.",
                        "Three months. This time, that's worth the wait.\n...Let's pick up the log where we left off, Arcana.");
        CutsceneDialogue.Hide();
        SaveGame.MarkCleared();

        ScreenFader.FadeToScene(titleScene,
            "CHRONO BREAK\n\n플레이해 주셔서 감사합니다.",
            "CHRONO BREAK\n\nThank you for playing.",
            5f, fadeOut: 1.8f, hold: 0.4f, fadeIn: 1.4f);
    }
}
