using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace ApexRacing.EditorTools
{
    // Сцена экрана загрузки: в сборке она идёт первой, мир загружается за ней.
    public static class LoadingBuilder
    {
        private const string ScenePath = "Assets/Scenes/Loading.unity", WorldPath = "Assets/Scenes/ProvingGround.unity", PicturePath = "Assets/Art/UI/Loading.jpg";

        [MenuItem("Tools/Apex Racing/Build Loading Screen")]
        public static void Build()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(PicturePath);
            importer.sRGBTexture = true;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var view = new GameObject("Camera", typeof(Camera)).GetComponent<Camera>();
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = UiKit.Ink;
            view.cullingMask = 0;

            var gameObject = new GameObject("Loading Screen", typeof(UIDocument));
            gameObject.GetComponent<UIDocument>().panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/GamePanel.asset");
            var loading = gameObject.AddComponent<LoadingScreen>();
            loading.picture = AssetDatabase.LoadAssetAtPath<Texture2D>(PicturePath);
            loading.numberFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Fonts/SofiaSansExtraCondensed-ExtraBoldItalic.ttf");
            loading.textFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Fonts/SofiaSansSemiCondensed-Medium.ttf");
            EditorSceneManager.SaveScene(scene, ScenePath);
            UseScenes();
            Debug.Log("[SETUP] Loading screen built");
        }

        public static void UseScenes() => EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true), new EditorBuildSettingsScene(WorldPath, true) };
    }
}
