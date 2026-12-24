using System.IO;
using UnityEditor;
using UnityEngine;

namespace ApexRacing.EditorTools
{
    // Вес сборки: где мелочь занимает место и память, а на экране разницы нет.
    public static class SlimAssets
    {
        // Наибольшая сторона картинки. 0 — не трогаем.
        private static int Limit(string path)
        {
            string file = Path.GetFileNameWithoutExtension(path);
            bool relief = file.Contains("_nor"), mask = file.EndsWith("_mask") || file.Contains("_arm");
            // Утварь и мебель: предмет редко занимает на экране больше пятисот точек, цвет оставляем в полном размере.
            if (path.Contains("/Art/Props/")) return relief || mask ? 512 : 0;
            if (path.Contains("/Textures/City/")) return mask ? 512 : 0;
            if (path.Contains("/Textures/World/")) return relief && file.EndsWith("_2k") ? 1024 : 0;
            if (path.Contains("/Art/Textures/")) return file.StartsWith("bark_") || file.StartsWith("corrugated_") || file.StartsWith("garage_floor") && relief ? 1024 : 0;
            // Мелкие детали салона и фонарей.
            foreach (string part in new[] { "AE86/Textures/TexTrim2", "AE86/Textures/TexInteriorPlastic", "VAZ/Textures/TexMaterial039", "VAZ/Textures/TexLogo_Lock", "VAZ/Textures/TexDoor_Plating", "VAZ/Textures/TAILTEX" })
                if (path.Contains(part)) return 1024;
            return 0;
        }

        [MenuItem("Tools/Apex Racing/Slim Assets")]
        public static void Apply()
        {
            // Касательные и лишние слои вершин не едут в сборку, если материал их не читает. Развёртку не округляем: у дорог она длинная.
            PlayerSettings.stripUnusedMeshComponents = true;
            var player = new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings"));
            player.FindProperty("VertexChannelCompressionMask").intValue = 4038;
            player.ApplyModifiedPropertiesWithoutUndo();

            int changed = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art/Props", "Assets/Art/Textures", "Assets/Art/Cars" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                int limit = Limit(path);
                if (limit == 0 || AssetImporter.GetAtPath(path) is not TextureImporter importer || importer.maxTextureSize == limit) continue;
                importer.maxTextureSize = limit;
                importer.SaveAndReimport();
                changed++;
            }
            // Построенная геометрия нужна только видеокарте: копию в памяти не держим.
            foreach (string guid in AssetDatabase.FindAssets("t:Mesh", new[] { "Assets/Art/Meshes" }))
            {
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(AssetDatabase.GUIDToAssetPath(guid));
                if (mesh == null || !mesh.isReadable) continue;
                var data = new SerializedObject(mesh);
                data.FindProperty("m_IsReadable").boolValue = false;
                data.ApplyModifiedPropertiesWithoutUndo();
                changed++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[SETUP] Облегчено ассетов: {changed}");
        }
    }
}
