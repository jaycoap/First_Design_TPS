using System.Collections;
using UnityEngine;

/// <summary>
/// 2장 엔딩. 디스트로이어의 잔향을 쓰러뜨린 뒤 관측 기록을 재생해, 디스트로이어가 여러 행성의 에테르를
/// 한곳에 모으고 있다는 사실을 보여 주고 타이틀로 돌아간다. 보스가 달아난 뒤의 흐름은 1장과 같으므로
/// <see cref="BossController"/>가 부르는 자리에 이 컴포넌트를 대신 붙여 쓴다.
/// </summary>
public class EchoEndingCutscene : BossEndingCutscene
{
    [SerializeField] private string titleScene = "TitleScene";

    public override IEnumerator Run(Vector3 escapePoint)
    {
        FacePlayerTo(escapePoint);
        yield return Me("사라졌어… 이것도 진짜가 아니었나.",
                        "It's gone... So this one wasn't real either.");
        yield return Arcana("디스트로이어가 에테르로 남겨 둔 잔향으로 판단됩니다.\n본체의 반응은 이곳에 없습니다.",
                            "I believe it was an echo the Destroyer left behind in ether.\nThe original is not here.");
        yield return Arcana("흩어진 ALPHAZIA-1의 에테르 일부를 회수했습니다.\n전체의 0.8%입니다.",
                            "Part of ALPHAZIA-1's scattered ether has been recovered.\n0.8 percent of the total.");
        yield return Me("겨우 그 정도라도… 아직 사라진 건 아니라는 거지.",
                        "It's not much... but it means the planet isn't gone yet.");
        yield return Arcana("관측 기록 복구가 끝났습니다. 재생합니다.",
                            "The observation records are restored. Playing them now.");

        StorySlides.Show("Chapter2/ch2_absorb");
        yield return new WaitForSeconds(1f);
        yield return Say("", "", "기록 속의 그것은 행성을 부수고 있지 않았다.\n마시고 있었다.",
                         "In the recording, it wasn't destroying the planet.\nIt was drinking it.");
        yield return Arcana("흡수된 행성은 ALPHAZIA-1만이 아닙니다.\n기록에서 확인된 행성은 모두 여섯입니다.",
                            "ALPHAZIA-1 was not the only one.\nThe records show six planets in all.");

        StorySlides.Show("Chapter2/ch2_nest");
        yield return new WaitForSeconds(1f);
        yield return Me("여섯 행성의 에테르를 한곳에 모으고 있어…\n도대체 뭘 하려는 거지?",
                        "It's gathering the ether of six planets in one place...\nWhat is it trying to do?");
        yield return Arcana("여섯 에테르를 합쳤을 때 되돌릴 수 있는 시간은…\n계산 범위를 벗어났습니다.",
                            "The span of time that six ethers combined could turn back...\nis beyond what I can calculate.");
        yield return Me("에테르가 클수록 더 먼 과거로 갈 수 있다.\n…저건, 과거로 돌아가려는 거야.",
                        "The greater the ether, the further back it can reach.\n...It's trying to go back.");
        CutsceneDialogue.Hide();

        ScreenFader.FadeToScene(titleScene,
            "남은 시간, 석 달.\n\n현재 플레이가 가능한 부분은 2장까지입니다.\n플레이 해주셔서 감사합니다.",
            "Three months remain.\n\nThis build is playable up to Chapter 2.\nThank you for playing.",
            4.5f, fadeOut: 1.8f, hold: 0.4f, fadeIn: 1.4f);
    }
}
