using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

/// <summary>
/// 빌드 정보(제품 이름·회사 이름·버전·아이콘)를 한곳에서 정한다.
///
/// ProjectSettings.asset을 에디터 밖에서 고치면 열려 있는 Unity가 다시 저장하며 덮어쓸 수 있어서,
/// 에디터 안에서 PlayerSettings API로 적용한다. 스크립트를 불러올 때 값이 아직 기본값(My project 등)이면
/// 한 번 자동으로 적용하고, 이후엔 메뉴 <c>Tools/TPS/빌드 정보 적용</c>으로 다시 맞출 수 있다.
/// (자동 적용은 기본값일 때만 — Player Settings에서 직접 바꾼 값을 매번 되돌리지 않는다)
/// </summary>
[InitializeOnLoad]
public static class BuildInfoSetup
{
    public const string ProductName = "Chrono Break";
    public const string CompanyName = "Jaycoap";
    public const string Version = "1.1.7";
    public const string IconPath = "Assets/Icon/ChronoBreak_Icon.png";

    static BuildInfoSetup()
    {
        // 에디터가 완전히 뜬 뒤에(에셋 DB가 준비된 뒤) 한 번
        EditorApplication.delayCall += () =>
        {
            bool defaults = PlayerSettings.productName == "My project" || PlayerSettings.companyName == "DefaultCompany";
            bool noIcon = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any) is var icons
                          && (icons.Length == 0 || icons[0] == null);
            if (defaults || noIcon) Apply();
        };
    }

    [MenuItem("Tools/TPS/빌드 정보 적용 (이름·버전·아이콘)")]
    public static void Apply()
    {
        PlayerSettings.productName = ProductName;
        PlayerSettings.companyName = CompanyName;
        PlayerSettings.bundleVersion = Version;

        var icon = LoadIcon();
        if (icon != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);

        AssetDatabase.SaveAssets();
        Debug.Log($"<color=lime>[빌드 정보]</color> {ProductName} / {CompanyName} / v{Version}" +
                  (icon != null ? " / 아이콘 적용" : $" — 아이콘을 찾지 못했습니다({IconPath})"));
    }

    /// <summary>아이콘 텍스처를 불러오되, 아이콘용 가져오기 설정(무압축·투명도)을 먼저 맞춘다.</summary>
    private static Texture2D LoadIcon()
    {
        if (AssetImporter.GetAtPath(IconPath) is TextureImporter ti)
        {
            bool dirty = ti.textureCompression != TextureImporterCompression.Uncompressed
                         || !ti.alphaIsTransparency || ti.mipmapEnabled
                         || ti.npotScale != TextureImporterNPOTScale.None;
            if (dirty)
            {
                ti.textureType = TextureImporterType.Default;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.maxTextureSize = 1024;
                ti.SaveAndReimport();
            }
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
    }
}
