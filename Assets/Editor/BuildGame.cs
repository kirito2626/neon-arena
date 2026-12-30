using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Редакторные утилиты: сборка сцены, настройки игрока и Windows-билд.
/// Запуск: Unity.exe -batchmode -quit -projectPath E:\game -executeMethod BuildGame.SetupAndBuild
/// </summary>
public static class BuildGame
{
    const string ScenePath = "Assets/Scenes/Main.unity";

    [MenuItem("Неоновая Арена/Собрать сцену")]
    public static void SetupScene()
    {
        Directory.CreateDirectory("Assets/Scenes");
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Камера
        GameObject camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        Camera cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.015f, 0.02f, 0.05f);
        camGo.transform.position = new Vector3(0f, 26f, -18f);
        camGo.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0f, 0.2f) - camGo.transform.position, Vector3.up);
        cam.fieldOfView = 46f;
        camGo.AddComponent<AudioListener>();

        // Загрузчик игры
        GameObject boot = new GameObject("GameBootstrap");
        boot.AddComponent<GameBootstrap>();

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.Refresh();
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        SetupPlayerSettings();
        AssetDatabase.SaveAssets();
        Debug.Log("[NEON] Scene saved to " + ScenePath);
    }

    public static void SetupPlayerSettings()
    {
        PlayerSettings.productName = "Neon Arena";
        PlayerSettings.companyName = "Kaz Games";
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "com.kazgames.neonarena");
        PlayerSettings.bundleVersion = "1.2.0";
        PlayerSettings.defaultScreenWidth = 1600;
        PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
    }

    [MenuItem("Неоновая Арена/Собрать Windows-сборку")]
    public static void SetupAndBuild()
    {
        SetupScene();
        SetupPlayerSettings();
        BuildWindows();
    }

    public static void BuildWindows()
    {
        string outDir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Build");
        Directory.CreateDirectory(outDir);
        BuildPlayerOptions opt = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = Path.Combine(outDir, "NeonArena.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        var report = BuildPipeline.BuildPlayer(opt);
        Debug.Log("[NEON] BUILD result=" + report.summary.result + " size=" + report.summary.totalSize + " errors=" + report.summary.totalErrors + " path=" + opt.locationPathName);
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }

    [MenuItem("Неоновая Арена/Открыть сцену")]
    public static void OpenScene()
    {
        EditorSceneManager.OpenScene(ScenePath);
    }

    public static void SetupOnly()
    {
        SetupScene();
    }
}
