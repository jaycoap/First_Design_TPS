using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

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
