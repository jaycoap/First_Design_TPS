using UnityEngine;

/// <summary>
/// 조작을 막지 않는 짧은 대사(무전). 싸우거나 걷는 동안 화면 아래쪽 작은 판에 잠시 떴다 사라진다.
/// 조작을 잠그는 대사는 <see cref="CutsceneDialogue"/>가 맡는다.
/// </summary>
public static class RadioLine
{
    private static string _whoKo, _whoEn, _ko, _en;
    private static float _until = -1f;

    public static bool Showing => Time.time < _until;
    public static float Until => _until;

    public static void Show(string whoKo, string whoEn, string ko, string en)
    {
        _whoKo = whoKo; _whoEn = whoEn; _ko = ko; _en = en;
        _until = Time.time + 2.6f + ko.Length * 0.07f;
    }

    public static void Get(bool korean, out string who, out string text)
    {
        who = korean ? _whoKo : _whoEn;
        text = korean ? _ko : _en;
    }

    public static void Hide() => _until = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Hide();
}
