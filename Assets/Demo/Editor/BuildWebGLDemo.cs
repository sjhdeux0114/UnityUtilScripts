using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// GitHub Pages(docs/demo)에 바로 배포할 수 있도록 WebGL 데모 빌드를 1클릭으로 생성하는 에디터 도구.
/// 메뉴: Tools/Util/Build WebGL Demo (docs/demo)
/// </summary>
public static class BuildWebGLDemo
{
    private const string DemoScenePath = "Assets/Demo/UtilDemoScene.unity";
    private const string OutputFolder = "docs/demo";

    [MenuItem("Tools/Util/Build WebGL Demo (docs/demo)")]
    public static void Build()
    {
        if (!File.Exists(DemoScenePath))
        {
            EditorUtility.DisplayDialog("WebGL Demo Build", $"데모 씬을 찾을 수 없습니다:\n{DemoScenePath}", "확인");
            return;
        }

        // GitHub Pages는 Brotli/Gzip Content-Encoding 헤더를 자동 제공하지 않으므로 Decompression Fallback 활성화
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;

        Directory.CreateDirectory(OutputFolder);

        var options = new BuildPlayerOptions
        {
            scenes = new[] { DemoScenePath },
            locationPathName = OutputFolder,
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result == BuildResult.Succeeded)
        {
            Debug.Log($"[BuildWebGLDemo] WebGL 데모 빌드 성공: {Path.GetFullPath(OutputFolder)}");
            EditorUtility.DisplayDialog(
                "WebGL Demo Build 성공",
                "docs/demo 폴더에 WebGL 빌드가 완료되었습니다.\nGit에 커밋·푸시 후 GitHub Settings → Pages에서 main / docs 폴더를 활성화하면 웹에서 바로 실행됩니다!",
                "확인");
        }
        else
        {
            Debug.LogError($"[BuildWebGLDemo] WebGL 빌드 실패: {report.summary.result}");
        }
    }
}
