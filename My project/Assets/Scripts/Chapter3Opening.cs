using System.Collections;
using UnityEngine;

/// <summary>최종장 도입 — 기록에 남은 좌표를 따라 디스트로이어의 둥지에 닿기까지.</summary>
public class Chapter3Opening : ChapterOpening
{
    private void Awake() => Chapter3Controller.ResetCheckpoint();   // 도입부터 보면 처음부터 시작한다

    protected override IEnumerator Play()
    {
        StorySlides.Show("Chapter3/ch3_approach", 0f);
        yield return new WaitForSeconds(1.2f);
        yield return Say("", "",
            "네 개의 닻이 가리킨 곳.\n별빛마저 희미한 곳에, 그것이 떠 있었다.",
            "The place all four anchors pointed to.\nThere it was, where even starlight grows faint.");
        yield return Arcana(
            "에테르 반응 여섯. 닻이 뽑히기 전에 빨려 온 양이 아직 남아 있습니다.\n이곳이 디스트로이어의 둥지입니다.",
            "Six ether readings. What was drained before we pulled the anchors is still here.\nThis is the Destroyer's nest.");
        yield return Me(
            "여섯 번째 빛… 저게 그 녀석이 잃은 행성인가.\n저걸 다 풀어 주면 어떻게 되지?",
            "That sixth light... Is that the planet it lost?\nWhat happens if we set them all free?");
        yield return Arcana(
            "에테르는 원래의 행성으로 돌아가려는 성질이 있습니다.\n봉인을 부수면 스스로 제자리를 찾아갈 것입니다.",
            "Ether always tries to return to the planet it came from.\nBreak the seals, and it will find its own way home.");
        yield return Me(
            "좋아. 전부 돌려보낸다.\n그리고… 그 녀석과도 끝을 내자.",
            "Good. Then I'm sending all of it back.\nAnd... it's time to finish this.");
    }
}
