using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>장 도입 씬의 틀 — 그림(<see cref="StorySlides"/>)과 대사만으로 진행하고, ESC로 건너뛴다.</summary>
public abstract class ChapterOpening : MonoBehaviour
{
    [SerializeField] private string nextScene;
    [Tooltip("대사를 넘기지 않아도 이 시간(초)이 지나면 다음으로 넘어간다")]
    [SerializeField] private float lineAutoAdvance = 9f;

    protected abstract IEnumerator Play();

    private IEnumerator Start()
    {
        yield return Play();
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

    protected IEnumerator Me(string ko, string en) => Say("나", "ME", ko, en);
    protected IEnumerator Arcana(string ko, string en) => Say("아르카나", "ARCANA", ko, en);
    protected IEnumerator Say(string whoKo, string whoEn, string ko, string en)
        => CutsceneDialogue.Say(whoKo, whoEn, ko, en, lineAutoAdvance);
}
