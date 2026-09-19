using UnityEngine;

/// <summary>
/// 타이틀 화면의 '설정'에서 바꾸는 값들. PlayerPrefs에 저장해 다음 실행에도 유지된다.
///
/// 볼륨은 AudioListener.volume(전체 음량)로 건다 — 효과음·배경음이 각자 따로 소리를 내도
/// 한 곳에서 같이 줄어든다. 마우스 감도는 카메라의 기본 감도에 곱하는 배율이다
/// (씬마다 카메라 기본값이 튜닝돼 있어서, 그 값을 덮어쓰지 않고 배율로만 조정한다).
/// </summary>
public static class GameSettings
{
    private const string VolumeKey = "settings.volume";
    private const string SensitivityKey = "settings.mouseSensitivity";
    private const string FullscreenKey = "settings.fullscreen";

    public const float MinSensitivity = 0.3f;
    public const float MaxSensitivity = 2.5f;

    /// <summary>전체 음량 0~1.</summary>
    public static float Volume
    {
        get => PlayerPrefs.GetFloat(VolumeKey, 1f);
        set
        {
            float v = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(VolumeKey, v);
            AudioListener.volume = v;
        }
    }

    /// <summary>마우스 감도 배율(1 = 기본).</summary>
    public static float MouseSensitivity
    {
        get => PlayerPrefs.GetFloat(SensitivityKey, 1f);
        set => PlayerPrefs.SetFloat(SensitivityKey, Mathf.Clamp(value, MinSensitivity, MaxSensitivity));
    }

    /// <summary>전체 화면 여부.</summary>
    public static bool Fullscreen
    {
        get => PlayerPrefs.GetInt(FullscreenKey, Screen.fullScreen ? 1 : 0) == 1;
        set
        {
            PlayerPrefs.SetInt(FullscreenKey, value ? 1 : 0);
            Screen.fullScreen = value;
        }
    }

    /// <summary>저장된 값을 게임 시작 때 적용한다(타이틀을 거치지 않고 다른 씬부터 시작해도).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ApplySaved()
    {
        AudioListener.volume = Volume;
        if (PlayerPrefs.HasKey(FullscreenKey)) Screen.fullScreen = Fullscreen;
    }

    public static void Save() => PlayerPrefs.Save();
}
