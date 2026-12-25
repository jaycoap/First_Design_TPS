using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 컷신 대사 창구. 스토리 씬(<see cref="StoryController"/>) 밖에서 대사를 띄울 때 쓴다 —
/// 보스 씬 도착 연출·엔딩처럼. HudUI의 스토리 대사창이 스토리가 없을 때 이걸 읽어 같은 모양으로 그린다.
///
/// 외계어(<see cref="Alien"/>)는 글자 대신 디지털 세그먼트를 뒤섞은 기호로 그리고, 본문은 그 아래
/// 작은 자막(해석 불가 표시)으로 쓴다.
/// </summary>
public static class CutsceneDialogue
{
    public static bool Showing { get; private set; }
    public static bool Alien { get; private set; }

    /// <summary>외계어 기호를 고르는 씨앗 — 같은 대사는 늘 같은 기호로 보인다.</summary>
    public static int AlienSeed { get; private set; }

    private static string _speakerKo, _speakerEn, _bodyKo, _bodyEn;

    public static void Show(string speakerKo, string speakerEn, string bodyKo, string bodyEn,
                            bool alien = false, int alienSeed = 0)
    {
        _speakerKo = speakerKo; _speakerEn = speakerEn;
        _bodyKo = bodyKo; _bodyEn = bodyEn;
        Alien = alien;
        AlienSeed = alienSeed;
        Showing = true;
    }

    public static void Hide() => Showing = false;

    public static void Get(bool korean, out string speaker, out string body)
    {
        speaker = korean ? _speakerKo : _speakerEn;
        body = korean ? _bodyKo : _bodyEn;
    }

    /// <summary>
    /// 한 마디를 띄우고 넘길 때까지 기다린다 — 클릭 / SPACE / E(스토리 대사창과 같은 조작).
    /// 넘기지 않아도 autoAdvance초 뒤 넘어간다. perFrame은 기다리는 동안 매 프레임 불린다(카메라 유도 등).
    /// </summary>
    public static IEnumerator Say(string speakerKo, string speakerEn, string bodyKo, string bodyEn,
                                  float autoAdvance, System.Action perFrame = null,
                                  bool alien = false, int alienSeed = 0)
    {
        Show(speakerKo, speakerEn, bodyKo, bodyEn, alien, alienSeed);

        const float guard = 0.35f;   // 앞 대사를 넘긴 입력이 그대로 다음 대사까지 넘기지 않게
        for (float t = 0f; t < autoAdvance; t += Time.deltaTime)
        {
            perFrame?.Invoke();
            if (t > guard && !PauseMenu.IsPaused)
            {
                var kb = Keyboard.current;
                var mouse = Mouse.current;
                if ((kb != null && (kb.spaceKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame)) ||
                    (mouse != null && mouse.leftButton.wasPressedThisFrame))
                    break;
            }
            yield return null;
        }
        yield return null;   // 같은 프레임의 클릭이 다음 단계로 새지 않게
    }

    // 도메인 리로드를 끈 채 Play를 반복해도 지난 판의 대사가 남지 않게
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Showing = false;
}
