using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 배포용 Windows 실행 파일을 만든다. 메뉴 <c>Tools/TPS/Windows 빌드 만들기</c>, 또는 명령줄에서
/// <c>-batchmode -quit -executeMethod GameBuild.BuildWindows</c>.
/// 결과는 프로젝트 폴더의 Builds/ChronoBreak_v버전/ (gitignore 대상)에 나온다.
/// </summary>
public static class GameBuild
{
    [MenuItem("Tools/TPS/Windows 빌드 만들기")]
    public static void BuildWindows()
    {
        BuildInfoSetup.Apply();
        // DirectX 12로 돌리면 오래 싸운 뒤 끌 때 가끔 D3D12Core.dll에서 비정상 종료한다 — 11을 먼저 쓴다
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64,
            new[] { GraphicsDeviceType.Direct3D11, GraphicsDeviceType.Direct3D12 });
        Build(Path.Combine("Builds", $"ChronoBreak_v{BuildInfoSetup.Version}", BuildInfoSetup.ProductName + ".exe"));
    }

    public static void Build(string exePath)
    {
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = exePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        });
        var sum = report.summary;
        string message = $"[빌드] {sum.result} — {exePath} / {sum.totalSize / (1024 * 1024)} MB / 오류 {sum.totalErrors}";
        if (sum.result == BuildResult.Succeeded) { Debug.Log(message); return; }
        Debug.LogError(message);
        if (Application.isBatchMode) EditorApplication.Exit(1);
    }
}
