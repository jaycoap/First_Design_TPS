using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>장 도입 씬의 틀 — 그림(<see cref="StorySlides"/>)과 대사만으로 진행하고, ESC로 건너뛴다.</summary>
public abstract class ChapterOpening : MonoBehaviour
{
    [SerializeField] private string nextScene;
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

    protected virtual void Finish()
    {
        CutsceneDialogue.Hide();
        ScreenFader.FadeToScene(nextScene);
    }

    private void OnDisable() => CutsceneDialogue.Hide();

    protected IEnumerator Me(string ko, string en) => Say("나", "ME", ko, en);
    protected IEnumerator Arcana(string ko, string en) => Say("아르카나", "ARCANA", ko, en);
    protected IEnumerator Say(string whoKo, string whoEn, string ko, string en)
        => CutsceneDialogue.Say(whoKo, whoEn, ko, en);
}
