using System.Collections;
using UnityEngine;

/// <summary>
/// 2장 도입 — 폐쇄된 중계 기지 ECHO-7 앞에서. 여기까지 오는 길은 <see cref="Voyage"/>가 보여 준다.
/// 그림(<see cref="StorySlides"/>)과 대사만으로 진행하는 전용 씬이다. ESC로 건너뛴다.
/// </summary>
public class Chapter2Opening : ChapterOpening
{
    private void Awake() => Chapter2Controller.ResetCheckpoint();   // 도입부터 보면 처음부터 시작한다

    protected override IEnumerator Play()
    {
        StorySlides.Show("Chapter2/ch2_station", 0f);
        yield return new WaitForSeconds(2f);
        yield return Me(
            "불이 켜져 있어. …누가 먼저 와 있었군.",
            "The lights are on. ...Someone got here first.");
        yield return Arcana(
            "기지 내부에서 ALPHAZIA-1의 에테르가 감지되었습니다. 미량입니다.",
            "ALPHAZIA-1 ether detected inside the station. Trace amounts.");
        yield return Me(
            "조금이라도 남아 있다면 회수한다. 들어가자.",
            "If there's any left at all, I'm recovering it. Let's go in.");
    }
}
