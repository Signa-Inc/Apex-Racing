using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ApexRacing.EditorTools
{
    // Настройки проекта и сборка игры под Windows.
    // Из командной строки:
    //   Unity.exe -batchmode -quit -projectPath <путь> -executeMethod ApexRacing.EditorTools.BuildTool.BuildFromCommandLine
    public static class BuildTool
    {
        private const string OutputPath = "Builds/Windows/ApexRacing.exe";

        [MenuItem("Tools/Apex Racing/Apply Project Settings")]
        public static void ApplyProjectSettings()
        {
            PlayerSettings.companyName = "SignaInc";
            PlayerSettings.productName = "Apex Racing";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.signainc.apexracing");

            // Без заставки "Made with Unity".
            PlayerSettings.SplashScreen.show = false;
            Physics.simulationMode = SimulationMode.FixedUpdate;      // проверки шагают физикой сами и могли оставить свой режим
            PlayerSettings.SplashScreen.showUnityLogo = false;

            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.gcIncremental = true;

            // DirectX 11 первым: на встроенных Radeon DirectX 12 падает.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64,
                new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11, UnityEngine.Rendering.GraphicsDeviceType.Direct3D12 });

            // Физика машин считается 100 раз в секунду.
            Time.fixedDeltaTime = 0.01f;
            Time.maximumDeltaTime = 0.1f;

            AssetDatabase.SaveAssets();
            Debug.Log("[SETUP] Project settings applied");
        }

        [MenuItem("Tools/Apex Racing/Build Windows (fast, Mono)")]
        public static void BuildFast() => Build(ScriptingImplementation.Mono2x);

        [MenuItem("Tools/Apex Racing/Build Windows (release, IL2CPP)")]
        public static void BuildRelease() => Build(ScriptingImplementation.IL2CPP);

        public static void BuildFromCommandLine()
        {
            if (Environment.GetCommandLineArgs().Contains("-rebuildScene")) ProvingGroundBuilder.Build();
            bool release = Environment.GetCommandLineArgs().Contains("-release");
            bool succeeded = Build(release ? ScriptingImplementation.IL2CPP : ScriptingImplementation.Mono2x);
            EditorApplication.Exit(succeeded ? 0 : 1);
        }

        private static bool Build(ScriptingImplementation backend)
        {
            ApplyProjectSettings();
            SlimAssets.Apply();
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, backend);

            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                locationPathName = OutputPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[BUILD] {report.summary.result}, errors: {report.summary.totalErrors}, size: {report.summary.totalSize / 1048576} MB");
            if (report.summary.result != BuildResult.Succeeded) return false;
            // Замер FPS двойным щелчком, без командной строки.
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(OutputPath), "Benchmark FPS.bat"),
                "@echo off\r\ncd /d \"%~dp0\"\r\nstart \"\" /wait ApexRacing.exe -benchmark\r\ntype benchmark.txt\r\npause\r\n");
            return true;
        }
    }
}
