using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ApexRacing.EditorTools
{
    // Помещение гаража: стены, лампы и мебель с Poly Haven. Центр — место машины, машина смотрит по +Z.
    public static class GarageBuilder
    {
        private const string PropFolder = "Assets/Art/Props";
        private const float HalfWidth = 8.5f, HalfLength = 8.5f, Height = 4.6f;

        public static GarageRoom Build(Camera view)
        {
            var root = new GameObject("Garage Room");
            var room = root.AddComponent<GarageRoom>();
            room.view = view;
            room.garageLayer = ProvingGroundBuilder.GarageLayer;
            room.carLayer = ProvingGroundBuilder.CarLayer;

            Material floor = Surface("GarageFloor", "garage_floor", new Color(0.62f, 0.62f, 0.63f), 1f, 0.22f);
            Material wall = Surface("GarageWall", "painted_concrete", new Color(0.44f, 0.46f, 0.49f), 1f, 0.2f);
            wall.SetTexture("_BaseMap", null); // сам цвет текстуры тёмно-зелёный, берём только рельеф
            Material iron = Surface("GarageCeiling", "corrugated_iron", new Color(0.34f, 0.35f, 0.37f), 1f, 0.3f);
            Material dark = ProvingGroundBuilder.Paint("GarageDark", new Color(0.035f, 0.037f, 0.042f), 0.4f);
            Material orange = ProvingGroundBuilder.Paint("BuildingOrange", new Color(0.85f, 0.3f, 0.05f));

            var ground = new MeshTools();
            // Пол шире стен: на высоком экране камера отъезжает за стену и видит, что под ней.
            ground.Flat(Vector3.zero, HalfWidth * 2f + 24f, HalfLength * 2f + 24f);
            Part(root.transform, "Floor", ground.Save("GarageFloor"), floor);

            Transform back = Group(root.transform, "Back"), front = Group(root.transform, "Front"), left = Group(root.transform, "Left"),
                right = Group(root.transform, "Right"), top = Group(root.transform, "Ceiling");
            Wall(back, new Vector3(0f, 0f, -HalfLength), Vector3.forward, HalfWidth, wall, dark, orange);
            Wall(front, new Vector3(0f, 0f, HalfLength), Vector3.back, HalfWidth, wall, dark, orange);
            Wall(left, new Vector3(-HalfWidth, 0f, 0f), Vector3.right, HalfLength, wall, dark, orange);
            Wall(right, new Vector3(HalfWidth, 0f, 0f), Vector3.left, HalfLength, wall, dark, orange);
            var ceiling = new MeshTools();
            Vector3 a = new Vector3(-HalfWidth, Height, -HalfLength), b = new Vector3(HalfWidth, Height, -HalfLength);
            Vector3 c = new Vector3(HalfWidth, Height, HalfLength), d = new Vector3(-HalfWidth, Height, HalfLength);
            ceiling.Quad(a, b, c, d, Vector2.zero, new Vector2(6f, 0f), new Vector2(6f, 6f), new Vector2(0f, 6f));
            Part(top, "Ceiling", ceiling.Save("GarageCeiling"), iron);

            // Мебель стоит вдоль стен, центр свободен.
            for (int i = -1; i <= 1; i += 2) Prop(back, "rollershutter_door", new Vector3(i * 3.9f, 0f, -HalfLength + 0.12f), 0f);
            Prop(left, "steel_frame_shelves_01", new Vector3(-HalfWidth + 0.55f, 0f, -4.6f), 90f);
            Prop(left, "steel_frame_shelves_01", new Vector3(-HalfWidth + 0.55f, 0f, -2.0f), 90f);
            Prop(left, "plastic_crate_01", new Vector3(-HalfWidth + 0.7f, 0f, 0.2f), 80f);
            Prop(left, "plastic_crate_01", new Vector3(-HalfWidth + 0.75f, 0f, 1.0f), 97f);
            Shelf(left, new Vector3(-HalfWidth + 0.55f, 0f, -4.6f), true, "plastic_crate_01", "metal_toolbox", "old_tyre", "plastic_crate_01");
            Shelf(left, new Vector3(-HalfWidth + 0.55f, 0f, -2.0f), true, "old_tyre", "plastic_crate_01", "metal_toolbox", "old_tyre");
            Shelf(front, new Vector3(-4.8f, 0f, HalfLength - 0.55f), false, "old_tyre", "metal_toolbox", "plastic_crate_01", "metal_toolbox");
            for (int stack = 0; stack < 2; stack++)
                for (int i = 0; i < 4 - stack; i++)
                    Tyre(left, new Vector3(-HalfWidth + 0.65f, 0f, 3.2f + stack * 0.95f), i, 25f * i + stack * 40f);
            Prop(right, "metal_tool_chest", new Vector3(HalfWidth - 0.5f, 0f, -3.4f), -90f);
            Prop(right, "tool_cart", new Vector3(HalfWidth - 0.7f, 0f, -1.6f), -80f);
            Prop(right, "small_lpg_tank", new Vector3(HalfWidth - 0.45f, 0f, 2.6f), 200f);
            Prop(right, "small_lpg_tank", new Vector3(HalfWidth - 0.5f, 0f, 3.1f), 120f);
            Prop(right, "korean_fire_extinguisher_01", new Vector3(HalfWidth - 0.35f, 0f, 0.4f), -90f);
            Prop(right, "metal_toolbox", new Vector3(HalfWidth - 0.6f, 0f, 1.3f), -70f);
            Prop(front, "steel_frame_shelves_01", new Vector3(-4.8f, 0f, HalfLength - 0.55f), 180f);
            Prop(front, "metal_tool_chest", new Vector3(4.6f, 0f, HalfLength - 0.5f), 180f);

            Sign(left);

            // Разметка места на полу.
            var lines = new MeshTools();
            foreach (float x in new[] { -1.7f, 1.7f }) lines.Flat(new Vector3(x, 0.004f, 0f), 0.09f, 6f);
            foreach (float z in new[] { -3f, 3f }) lines.Flat(new Vector3(0f, 0.004f, z), 3.49f, 0.09f);
            Part(root.transform, "Bay Lines", lines.Save("GarageBayLines"), orange);

            // Свет: ряды длинных ламп.
            var lights = new GameObject("Garage Lights").transform;
            lights.SetParent(root.transform, false);
            room.lights = lights.gameObject;
            Material tube = ProvingGroundBuilder.Paint("GarageTube", Color.white, 0.4f);
            tube.EnableKeyword("_EMISSION");
            tube.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            tube.SetColor("_EmissionColor", new Color(1.7f, 1.8f, 1.9f));
            foreach (float x in new[] { -4.4f, 0f, 4.4f })
                foreach (float z in new[] { -3.4f, 3.4f })
                {
                    Box(top, "Lamp Case", dark, new Vector3(x, Height - 0.28f, z), new Vector3(0.34f, 0.08f, 2.6f));
                    Box(top, "Lamp Tube", tube, new Vector3(x, Height - 0.34f, z), new Vector3(0.2f, 0.05f, 2.45f));
                    var lamp = new GameObject("Garage Lamp", typeof(Light)).GetComponent<Light>();
                    lamp.transform.SetParent(lights, false);
                    lamp.transform.localPosition = new Vector3(x, Height - 0.45f, z);
                    lamp.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
                    lamp.type = LightType.Spot;
                    lamp.color = new Color(0.93f, 0.97f, 1f);
                    lamp.intensity = x == 0f ? 58f : 44f;
                    lamp.range = 13f;
                    lamp.spotAngle = 160f;
                    lamp.innerSpotAngle = 60f;
                    lamp.shadows = LightShadows.Soft;
                    lamp.shadowNearPlane = 0.2f;
                    lamp.shadowStrength = 0.8f;
                    lamp.cullingMask = 1 << room.garageLayer | 1 << room.carLayer;
                }

            GarageRoom.Wall Side(Transform group, Vector3 inward, float distance, float margin) =>
                new GarageRoom.Wall { group = group.gameObject, inward = inward, distance = distance, margin = margin };
            room.walls = new[]
            {
                Side(back, Vector3.forward, HalfLength, 0.3f), Side(front, Vector3.back, HalfLength, 1.3f),
                Side(left, Vector3.right, HalfWidth, 1.3f), Side(right, Vector3.left, HalfWidth, 1.3f), Side(top, Vector3.down, Height, 0f)
            };
            foreach (Transform part in root.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = room.garageLayer;
            return room;
        }

        private static Transform Group(Transform parent, string name)
        {
            Transform group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        // Бетон, тёмный низ и оранжевая полоса.
        private static void Wall(Transform group, Vector3 middle, Vector3 inward, float half, Material wall, Material dark, Material stripe)
        {
            Vector3 along = Vector3.Cross(Vector3.up, inward);
            void Panel(string name, Material material, float from, float to, float lift)
            {
                var mesh = new MeshTools();
                Vector3 a = middle - along * half + inward * lift, b = middle + along * half + inward * lift;
                float u = half * 2f / 3f;
                mesh.Quad(b + Vector3.up * from, b + Vector3.up * to, a + Vector3.up * to, a + Vector3.up * from,
                    new Vector2(u, from / 3f), new Vector2(u, to / 3f), new Vector2(0f, to / 3f), new Vector2(0f, from / 3f));
                Part(group, name, mesh.Save("Garage" + group.name + name), material);
            }
            Panel("Wall", wall, 0f, Height, 0f);
            Panel("Base", dark, 0f, 1.05f, 0.01f);
            Panel("Stripe", stripe, 1.05f, 1.13f, 0.012f);
        }

        private static void Part(Transform parent, string name, Mesh mesh, Material material)
        {
            var item = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            item.transform.SetParent(parent, false);
            item.GetComponent<MeshFilter>().sharedMesh = mesh;
            item.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static void Box(Transform parent, string name, Material material, Vector3 position, Vector3 size)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(box.GetComponent<Collider>());
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = size;
            var renderer = box.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // Модель на полу: серединой в указанной точке, как бы ни был сдвинут её центр.
        public static Transform Prop(Transform parent, string name, Vector3 place, float turn, string version = "")
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropFolder}/{name}/{name}{version}.fbx");
            GameObject item = Object.Instantiate(model, parent);
            item.name = name;
            item.transform.localPosition = Vector3.zero;
            item.transform.localRotation = Quaternion.Euler(0f, turn, 0f) * item.transform.localRotation;
            foreach (MeshRenderer renderer in item.GetComponentsInChildren<MeshRenderer>())
                renderer.sharedMaterials = renderer.sharedMaterials.Select(slot => PropMaterial(name, slot != null ? slot.name : name)).ToArray();
            Bounds box = Bounds(item);
            item.transform.position += place - new Vector3(box.center.x, box.min.y, box.center.z);
            if (version == "") Debug.Log($"[PROP] {name} size {box.size} materials {string.Join(", ", item.GetComponentInChildren<MeshRenderer>().sharedMaterials.Select(m => m.name))}");
            return item.transform;
        }

        private static readonly float[] Boards = { 0.13f, 0.64f, 1.145f, 1.65f }; // высота полок стеллажа

        private static void Shelf(Transform parent, Vector3 foot, bool alongZ, params string[] things)
        {
            for (int i = 0; i < things.Length; i++)
                for (int side = -1; side <= 1; side += 2)
                {
                    if ((i + (side > 0 ? 1 : 0)) % 3 == 2) continue; // местами пусто
                    Vector3 place = foot + (alongZ ? Vector3.forward : Vector3.right) * (side * 0.27f) + Vector3.up * Boards[i];
                    if (things[i] == "old_tyre") place = foot + Vector3.up * Boards[i];
                    if (things[i] == "old_tyre" && side > 0) continue;
                    if (things[i] == "old_tyre") Tyre(parent, place, 0, i * 40f);
                    else Prop(parent, things[i], place, (alongZ ? 90f : 0f) + side * 6f + i * 3f);
                }
        }

        // Светящаяся вывеска над стеллажами. Картинку рисует Tools/Textures/make_sign.py
        private static void Sign(Transform group)
        {
            Material material = ProvingGroundBuilder.Paint("GarageSign", Color.black, 0.3f);
            var picture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/garage_sign.png");
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            material.SetTexture("_EmissionMap", picture);
            material.SetColor("_EmissionColor", Color.white * 1.3f);
            const float width = 6.4f, height = 1.6f, bottom = 2.55f;
            float x = -HalfWidth + 0.03f;
            var mesh = new MeshTools();
            // Стена слева от машины, смотрим на неё со стороны +X.
            mesh.Quad(new Vector3(x, bottom, -width / 2f), new Vector3(x, bottom + height, -width / 2f), new Vector3(x, bottom + height, width / 2f), new Vector3(x, bottom, width / 2f),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f));
            Part(group, "Sign", mesh.Save("GarageSign"), material);
        }

        // Шины лежат стопкой.
        private static void Tyre(Transform parent, Vector3 place, int level, float turn)
        {
            Transform tyre = Prop(parent, "old_tyre", place, 0f);
            Bounds box = Bounds(tyre.gameObject);
            if (box.size.y > Mathf.Min(box.size.x, box.size.z) * 1.2f) // модель стоит — кладём
            {
                tyre.rotation = Quaternion.AngleAxis(90f, box.size.x < box.size.z ? Vector3.forward : Vector3.right) * tyre.rotation;
                box = Bounds(tyre.gameObject);
            }
            float thick = box.size.y;                  // толщину меряем до поворота: повёрнутая коробка больше шины
            tyre.rotation = Quaternion.AngleAxis(turn, Vector3.up) * tyre.rotation;
            box = Bounds(tyre.gameObject);
            tyre.position += place + Vector3.up * (level * thick * 0.97f) - new Vector3(box.center.x, box.min.y, box.center.z);
        }

        public static Bounds Bounds(GameObject item)
        {
            MeshRenderer[] parts = item.GetComponentsInChildren<MeshRenderer>();
            Bounds box = parts[0].bounds;
            foreach (MeshRenderer part in parts) box.Encapsulate(part.bounds);
            return box;
        }

        private static readonly Dictionary<string, Material> propMaterials = new Dictionary<string, Material>();

        private static Material PropMaterial(string prop, string slot)
        {
            string key = prop + "/" + slot;
            if (!propMaterials.TryGetValue(key, out Material ready) || ready == null) propMaterials[key] = ready = MakePropMaterial(prop, slot);
            return ready;
        }

        private static Material MakePropMaterial(string prop, string slot)
        {
            string folder = $"{PropFolder}/{prop}";
            string part = File.Exists($"{folder}/{slot}_diff.jpg") ? slot
                : Path.GetFileNameWithoutExtension(Directory.GetFiles(folder, "*_diff.jpg").OrderBy(f => f.Length).First()).Replace("_diff", "");
            Material material = ProvingGroundBuilder.Paint("Prop_" + part, Color.white, 1f);
            Texture2D Map(string kind) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/{part}_{kind}");
            material.SetTexture("_BaseMap", Map("diff.jpg"));
            material.SetTexture("_BumpMap", Map("nor_gl.jpg"));
            material.EnableKeyword("_NORMALMAP");
            material.SetTexture("_MetallicGlossMap", Map("mask.png"));
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            return material;
        }

        private static Material Surface(string name, string texture, Color tint, float tiling, float smoothness)
        {
            Material material = ProvingGroundBuilder.Paint(name, tint, smoothness);
            string prefix = $"Assets/Art/Textures/{texture}_";
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "diff_2k.jpg"));
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "nor_gl_2k.jpg"));
            material.EnableKeyword("_NORMALMAP");
            material.SetTextureScale("_BaseMap", Vector2.one * tiling);
            return material;
        }

        public static void ConfigureProps()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { PropFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                bool isNormal = path.Contains("_nor_"), isMask = path.Contains("_mask");
                TextureImporterType type = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (importer.textureType == type && (isNormal || importer.sRGBTexture != isMask)) continue;
                importer.textureType = type;
                if (!isNormal) importer.sRGBTexture = !isMask;
                importer.SaveAndReimport();
            }
        }
    }
}
