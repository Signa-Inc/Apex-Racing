using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using Unity.Collections;
using UnityEngine.Rendering;
using UnityEngine;

namespace ApexRacing.EditorTools
{
    // Настройки проекта и сборка игры под Windows.
    // Из командной строки:
    //   Unity.exe -batchmode -quit -projectPath <путь> -executeMethod ApexRacing.EditorTools.BuildTool.BuildFromCommandLine
    public static partial class BuildTool
    {
        // -out <путь к exe> — собрать в другую папку: например, пока игра из Builds/Windows запущена.
        private static string OutputPath = "Builds/Windows/FullLock.exe";

        [MenuItem("Tools/Apex Racing/Apply Project Settings")]
        public static void ApplyProjectSettings()
        {
            PlayerSettings.companyName = "SignaInc";
            PlayerSettings.productName = "Full Lock";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.signainc.apexracing");
            SetIcon();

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
            string[] args = Environment.GetCommandLineArgs();
            int place = Array.IndexOf(args, "-out");
            if (place >= 0) OutputPath = args[place + 1];
            bool release = args.Contains("-release");
            bool succeeded = Build(release ? ScriptingImplementation.IL2CPP : ScriptingImplementation.Mono2x);
            EditorApplication.Exit(succeeded ? 0 : 1);
        }

        private static bool Build(ScriptingImplementation backend)
        {
            ApplyProjectSettings();
            SlimAssets.Apply();
            // -plain: сборка для съёмки и проверок со штатным запуском Unity, без своей заставки.
            bool launcher = !Environment.GetCommandLineArgs().Contains("-plain");
            if (launcher) LoadingExport.Run();              // машины и обочина для гонки на экране загрузки
            else UnityEditor.AssetDatabase.DeleteAsset(LoadingExport.Folder);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, backend);

            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                locationPathName = OutputPath,
                target = BuildTarget.StandaloneWindows64,
                options = backend == ScriptingImplementation.IL2CPP ? BuildOptions.CompressWithLz4HC : BuildOptions.CompressWithLz4
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[BUILD] {report.summary.result}, errors: {report.summary.totalErrors}, size: {report.summary.totalSize / 1048576} MB");
            if (report.summary.result != BuildResult.Succeeded) return false;
            if (launcher) UseLauncher();
            // Замер FPS двойным щелчком, без командной строки.
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(OutputPath), "Benchmark FPS.bat"),
                "@echo off\r\ncd /d \"%~dp0\"\r\nstart \"\" /wait FullLock.exe -benchmark\r\ntype benchmark.txt\r\npause\r\n");
            return true;
        }
    }

    public static partial class BuildTool
    {
        private const string LauncherPath = "Tools/Launcher/Launcher.exe";      // собирается Tools/Launcher/build.bat

        // Значок игры (сделан в Gemini). Без сжатия и уменьшенных копий: мелкие размеры Unity считает из него сама.
        private static void SetIcon()
        {
            const string path = "Assets/Art/UI/Icon.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType != TextureImporterType.GUI || importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.textureType = TextureImporterType.GUI;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { AssetDatabase.LoadAssetAtPath<Texture2D>(path) }, IconKind.Any);
        }

        // Вместо запускающего файла Unity ставим свой: он открывает экран загрузки сразу. Значок, манифест и версия уже внутри него
        // (Launcher.rc): дописывать их в готовый exe нельзя, Защитник Windows принимает это за вирус.
        private static void UseLauncher()
        {
            var built = System.Diagnostics.FileVersionInfo.GetVersionInfo(LauncherPath);
            if (built.ProductVersion != PlayerSettings.bundleVersion)
                throw new BuildFailedException($"Launcher.exe версии {built.ProductVersion}, а игра {PlayerSettings.bundleVersion}: запусти Tools/Launcher/build.bat");
            System.IO.File.Copy(LauncherPath, OutputPath, true);
        }
    }

    public sealed class CityShadowBuild : IProcessSceneWithReport
    {
        public int callbackOrder => 0;

        public void OnProcessScene(UnityEngine.SceneManagement.Scene scene, BuildReport report)
        {
            if (report == null || scene.path != "Assets/Scenes/ProvingGround.unity") return;
            int blocks = 0, parts = 0;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.name.StartsWith("CityBlock", StringComparison.Ordinal) ||
                    r.shadowCastingMode != ShadowCastingMode.On || !r.enabled ||
                    !r.TryGetComponent(out MeshFilter filter)) continue;
                Mesh mesh = filter.sharedMesh;
                if (mesh == null || mesh.name != r.name || mesh.subMeshCount < 2 ||
                    mesh.indexFormat != IndexFormat.UInt16 || !mesh.HasVertexAttribute(VertexAttribute.Normal)) continue;
                var slots = r.sharedMaterials;
                if (slots.Length != mesh.subMeshCount || !slots.All(Compatible)) continue;
                Material caster = slots.FirstOrDefault(m => m.shader.name == "Universal Render Pipeline/Lit");
                if (caster == null) continue;
                Mesh shadow = Combine(mesh);
                if (shadow == null) continue;
                var child = new GameObject("Block shadow") { layer = r.gameObject.layer };
                child.transform.SetParent(r.transform, false);
                child.AddComponent<MeshFilter>().sharedMesh = shadow;
                var proxy = child.AddComponent<MeshRenderer>();
                proxy.sharedMaterial = caster;
                proxy.renderingLayerMask = r.renderingLayerMask;
                proxy.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                r.shadowCastingMode = ShadowCastingMode.Off;
                blocks++;
                parts += slots.Length;
            }
            Debug.Log($"[BUILD] City shadow slots {parts} -> {blocks}");
        }

        private static bool Compatible(Material m) =>
            m != null && (m.shader.name == "Universal Render Pipeline/Lit" || m.shader.name == "ApexRacing/RoomWindows") &&
            m.renderQueue <= 2500 && m.GetFloat("_Surface") == 0f && m.GetFloat("_Cull") == 2f &&
            !m.IsKeywordEnabled("_ALPHATEST_ON") && m.GetShaderPassEnabled("ShadowCaster");      // FindPass без окна врёт: всегда -1

        private static Mesh Combine(Mesh source)
        {
            using var data = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(source);
            var input = data[0];
            int count = 0;
            for (int i = 0; i < source.subMeshCount; i++)
            {
                var part = input.GetSubMesh(i);
                if (part.topology != MeshTopology.Triangles || part.baseVertex != 0 || part.indexStart != count) return null;
                count += part.indexCount;
            }
            if (count == 0) return null;
            var indices = input.GetIndexData<ushort>();
            if (indices.Length != count) return null;
            using var buffer = new NativeArray<Vector3>(input.vertexCount, Allocator.Temp);
            var result = new Mesh { name = source.name + " Shadow" };
            input.GetVertices(buffer);
            result.SetVertices(buffer);
            input.GetNormals(buffer);
            result.SetNormals(buffer);
            result.SetIndices(indices, MeshTopology.Triangles, 0, false);
            result.bounds = source.bounds;
            var serialized = new SerializedObject(result);
            serialized.FindProperty("m_IsReadable").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return result;
        }
    }
}
