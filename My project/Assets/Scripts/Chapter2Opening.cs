using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 2장 도입 — 디스트로이어가 달아난 뒤, 흔적을 쫓아 폐쇄된 중계 기지 ECHO-7에 닿기까지.
/// 그림(<see cref="StorySlides"/>)과 대사만으로 진행하는 전용 씬이다. ESC로 건너뛴다.
/// </summary>
public class Chapter2Opening : MonoBehaviour
{
    [SerializeField] private string nextScene = "Chapter2Scene";
    [Tooltip("대사를 넘기지 않아도 이 시간(초)이 지나면 다음으로 넘어간다")]
    [SerializeField] private float lineAutoAdvance = 9f;

    private void Awake() => Chapter2Controller.ResetCheckpoint();   // 도입부터 보면 처음부터 시작한다

    private IEnumerator Start()
    {
        StorySlides.Show("ch2_transit", 0f);
        yield return new WaitForSeconds(1.2f);
        yield return Say("", "",
            "디스트로이어가 남긴 에테르의 흔적은,\n관리 구역의 가장 바깥을 향하고 있었다.",
            "The ether trail the Destroyer left behind\npointed to the outermost edge of my sector.");
        yield return Arcana(
            "텔레포트 잔여 에테르를 추적했습니다.\n흔적은 중계 기지 ECHO-7에서 끊겼습니다.",
            "I have traced the residual ether of its teleport.\nThe trail ends at relay station ECHO-7.");
        yield return Me(
            "ECHO-7? 오래전에 폐쇄된 곳이잖아.",
            "ECHO-7? That place was shut down ages ago.");
        yield return Arcana(
            "관측 기록 보관소는 아직 작동 중일 가능성이 있습니다.\n기록을 복구하면 디스트로이어의 이동 경로를 확인할 수 있습니다.",
            "Its observation archive may still be running.\nIf we restore the records, we can see where the Destroyer has been.");

        StorySlides.Show("ch2_station");
        yield return new WaitForSeconds(1f);
        yield return Me(
            "불이 켜져 있어. …누가 먼저 와 있었군.",
            "The lights are on. ...Someone got here first.");
        yield return Arcana(
            "기지 내부에서 ALPHAZIA-1의 에테르가 감지되었습니다. 미량입니다.",
            "ALPHAZIA-1 ether detected inside the station. Trace amounts.");
        yield return Me(
            "조금이라도 남아 있다면 회수한다. 들어가자.",
            "If there's any left at all, I'm recovering it. Let's go in.");
        Finish();
    }

    private void Update()
    {
        if (ScreenFader.Busy || Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
        StopAllCoroutines();
        Finish();
    }

    private void Finish()
    {
        CutsceneDialogue.Hide();
        ScreenFader.FadeToScene(nextScene);
    }

    private void OnDisable() => CutsceneDialogue.Hide();

    private IEnumerator Me(string ko, string en) => Say("나", "ME", ko, en);
    private IEnumerator Arcana(string ko, string en) => Say("아르카나", "ARCANA", ko, en);
    private IEnumerator Say(string whoKo, string whoEn, string ko, string en)
        => CutsceneDialogue.Say(whoKo, whoEn, ko, en, lineAutoAdvance);
}
