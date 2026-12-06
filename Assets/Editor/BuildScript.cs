using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 자동 빌드(GitHub Actions)에서 호출하는 빌드 스크립트.
// 빈 씬을 만들고 WebGL로 빌드한다. 게임 내용은 Bootstrap.cs가 실행 중에 만든다.
public static class BuildScript
{
    const string ScenePath = "Assets/Scenes/Main.unity";

    [MenuItem("Build/Ensure Scene")]
    public static void EnsureScene()
    {
        if (!File.Exists(ScenePath))
        {
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
        }
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
    }

    [MenuItem("Build/WebGL")]
    public static void BuildWebGL()
    {
        EnsureScene();

        PlayerSettings.companyName = "Haengun Studio";
        PlayerSettings.productName = "행운의 성벽";
        PlayerSettings.WebGL.template = "PROJECT:Portrait"; // 세로 화면용 페이지
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled; // GitHub Pages에서 바로 열리도록
        PlayerSettings.SplashScreen.show = false;

        string outDir = GetArg("-customBuildPath") ?? "build/WebGL";
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = outDir,
            target = BuildTarget.WebGL,
            options = BuildOptions.None,
        });
        Debug.Log("Build result: " + report.summary.result);
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }

    static string GetArg(string name)
    {
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == name) return args[i + 1];
        return null;
    }
}
