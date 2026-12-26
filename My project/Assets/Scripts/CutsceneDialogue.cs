using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 대사 한 마디를 읽는 속도. 글자가 차례로 나타나고, 다 나온 뒤에 눌러야 다음으로 넘어간다.
/// 나오는 도중에 누르면 남은 글자가 한꺼번에 나온다. 저절로 넘어가지는 않는다 — 읽는 속도는 사람마다 다르다.
/// </summary>
public class LineReader
{
    private const float CharsPerSecond = 26f, Guard = 0.4f;   // Guard: 앞 대사를 넘긴 입력이 다음 대사까지 넘기지 않게

    /// <summary>지금까지 나타난 몫(0~1).</summary>
    public float Shown01 { get; private set; }

    private float _age, _doneAt;
    private int _length, _ticks;
    private string _speaker;

    public void Begin(string speaker, string body, bool atOnce = false)
    {
        _speaker = speaker;
        _length = Mathf.Max(6, body.Length);
        _age = _doneAt = 0f;
        _ticks = 0;
        Shown01 = atOnce ? 1f : 0f;
    }

    /// <summary>한 프레임 진행한다. 다음으로 넘겨야 하면 true. click이 false면 마우스로는 넘어가지 않는다(전투 직후의 연사).</summary>
    public bool Step(bool click)
    {
        if (PauseMenu.IsPaused || ScreenFader.Busy) return false;
        _age += Time.unscaledDeltaTime;
        bool pressed = _age > Guard * 0.6f && Pressed(click);
        if (Shown01 < 1f)
        {
            Shown01 = pressed ? 1f : Mathf.Min(1f, Shown01 + Time.unscaledDeltaTime * CharsPerSecond / _length);
            if (Shown01 >= 1f) _doneAt = _age;
            // 세 글자에 한 번씩 짧은 소리 — 누가 말하는지에 따라 높낮이가 다르다
            int tick = (int)(Shown01 * _length / 3f);
            if (tick > _ticks && !pressed) GameSfx.Play(Sfx.TextTick, volume: 1f, pitch: Portraits.Voice(_speaker));
            _ticks = tick;
            return false;
        }
        return pressed && _age - _doneAt > Guard;
    }

    private static bool Pressed(bool click)
    {
        var kb = Keyboard.current;
        if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) return true;
        return click && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
    }
}

/// <summary>대사창에 뜨는 얼굴과 목소리 높이. 화자의 한국어 이름으로 찾는다.</summary>
public static class Portraits
{
    public static Texture2D Find(string speakerKo)
    {
        string name = Name(speakerKo);
        return name == null ? null : Resources.Load<Texture2D>("Story/portrait_" + name);
    }

    private static string Name(string who)
    {
        switch (who)
        {
            case "나": return "me";
            case "아르카나": return "arcana";
            case "정비사": return "technician";
            case "재배 책임자": return "grower";
            case "교대 반장": return "foreman";
            case "광부": return "miner";
            case "관측사": return "observer";
            case "기록": return "record";
            case "???": return "destroyer";
            default: return null;
        }
    }

    public static float Voice(string who) => who == "아르카나" ? 1.5f : who == "???" ? 0.5f : string.IsNullOrEmpty(who) ? 0.8f : who == "나" ? 1f : 0.88f;
}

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

    /// <summary>글자가 나타난 몫(0~1).</summary>
    public static float Shown01 => Reader.Shown01;
    /// <summary>화자의 한국어 이름(얼굴을 찾는 열쇠).</summary>
    public static string Speaker => _speakerKo;
    /// <summary>마우스로도 넘길 수 있는가. 3D 화면에서는 쏘던 손이 대사를 넘기지 않도록 키로만 넘긴다.</summary>
    public static bool ClickAdvances => StorySlides.Showing;

    private static readonly LineReader Reader = new LineReader();
    private static string _speakerKo, _speakerEn, _bodyKo, _bodyEn;

    public static void Hide() => Showing = false;

    public static void Get(bool korean, out string speaker, out string body)
    {
        speaker = korean ? _speakerKo : _speakerEn;
        body = korean ? _bodyKo : _bodyEn;
    }

    /// <summary>
    /// 한 마디를 띄우고 넘길 때까지 기다린다 — SPACE / E, 그림 위에서는 클릭도 된다.
    /// perFrame은 기다리는 동안 매 프레임 불린다(카메라 유도 등).
    /// </summary>
    public static IEnumerator Say(string speakerKo, string speakerEn, string bodyKo, string bodyEn,
                                  System.Action perFrame = null, bool alien = false, int alienSeed = 0)
    {
        _speakerKo = speakerKo; _speakerEn = speakerEn;
        _bodyKo = bodyKo; _bodyEn = bodyEn;
        Alien = alien;
        AlienSeed = alienSeed;
        Showing = true;
        Reader.Begin(speakerKo, bodyKo, alien);
        StoryLog.Add(speakerKo, speakerEn, bodyKo, bodyEn);

        while (!Reader.Step(ClickAdvances))
        {
            perFrame?.Invoke();
            yield return null;
        }
        yield return null;   // 같은 프레임의 입력이 다음 단계로 새지 않게
    }

    // 도메인 리로드를 끈 채 Play를 반복해도 지난 판의 대사가 남지 않게
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Showing = false;
}
