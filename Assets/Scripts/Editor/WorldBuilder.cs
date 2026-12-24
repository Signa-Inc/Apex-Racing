using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ApexRacing.EditorTools
{
    // Холмы, лес, трава и раллийная дорога вокруг полигона. Сам рельеф считает Tools/World/make_world.py, здесь он собирается в сцену.
    public static class WorldBuilder
    {
        private const string Data = "Assets/Art/World/", Textures = "Assets/Art/Textures/World/", Rocks = "Assets/Art/Rocks/";
        private const float Size = 4096f, Height = 420f, Ground = -0.03f, HalfRoad = 4.6f;
        private const int Points = 2049, Level = 4096, Steps = 32766;
        private static readonly Vector3 Corner = new Vector3(290f - 2048f, Ground - Height * Level / Steps, 320f - 2048f);

        public static Rally Build()
        {
            ConfigureTextures();
            Terrain terrain = BuildTerrain();
            float[] numbers = Read<float>("rally");
            int jumps = (int)numbers[numbers.Length - 1];     // в конце файла номера трамплинов и их число
            var rally = new GameObject("Rally").AddComponent<Rally>();
            rally.terrain = terrain;
            rally.jumps = numbers.Skip(numbers.Length - 1 - jumps).Take(jumps).Select(n => (int)n).ToArray();
            rally.path = BuildRoad(rally.transform, numbers.Take(numbers.Length - 1 - jumps).ToArray());
            BuildSigns(rally);
            RallyScenery.Build(rally);
            Debug.Log($"[SETUP] World: {terrain.terrainData.treeInstanceCount} trees and rocks, rally {rally.path.points.Length * rally.path.spacing:0} m, {jumps} jumps");
            return rally;
        }

        public static T[] Read<T>(string name) where T : struct
        {
            byte[] bytes = File.ReadAllBytes(Data + name + ".bytes");
            var values = new T[bytes.Length / System.Runtime.InteropServices.Marshal.SizeOf<T>()];
            Buffer.BlockCopy(bytes, 0, values, 0, bytes.Length);
            return values;
        }

        private static void ConfigureTextures()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Textures.TrimEnd('/'), Rocks.TrimEnd('/') }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                bool isNormal = path.Contains("_nor_"), isPlant = path.EndsWith(".png");
                TextureImporterType type = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (importer.textureType == type && importer.anisoLevel == 8) continue;
                importer.textureType = type;
                importer.anisoLevel = 8;
                importer.alphaIsTransparency = isPlant;
                importer.mipMapsPreserveCoverage = isPlant;
                importer.alphaTestReferenceValue = 0.4f;
                importer.SaveAndReimport();
            }
        }

        private static Texture2D Picture(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);

        // --- Земля ---

        private static Terrain BuildTerrain()
        {
            const string path = Data + "Terrain.asset";
            AssetDatabase.DeleteAsset(path);
            var data = new TerrainData { heightmapResolution = Points, alphamapResolution = 1024, baseMapResolution = 1024 };
            data.size = new Vector3(Size, Height, Size);
            data.SetDetailResolution(2048, 32);
            AssetDatabase.CreateAsset(data, path);

            ushort[] levels = Read<ushort>("height");
            var heights = new float[Points, Points];
            for (int z = 0; z < Points; z++) for (int x = 0; x < Points; x++) heights[z, x] = levels[z * Points + x] / (float)Steps;
            data.SetHeights(0, 0, heights);

            data.terrainLayers = new[]
            {
                Layer("Grass", "leafy_grass", 7f, new Color(0.52f, 0.80f, 0.46f), 0.8f), Layer("Forest", "forrest_ground_01", 6f, new Color(0.46f, 0.60f, 0.46f), 1f),
                Layer("Rock", "aerial_rocks_02", 62f, new Color(0.74f, 0.82f, 0.92f), 1.2f), Layer("Dirt", "rocky_trail_02", 5f, new Color(0.76f, 0.94f, 1f), 1f)
            };
            byte[] parts = Read<byte>("layers");
            var maps = new float[1024, 1024, 4];
            for (int z = 0; z < 1024; z++)
                for (int x = 0; x < 1024; x++)
                {
                    int at = (z * 1024 + x) * 4;
                    float sum = Mathf.Max(1, parts[at] + parts[at + 1] + parts[at + 2] + parts[at + 3]);
                    for (int k = 0; k < 4; k++) maps[z, x, k] = parts[at + k] / sum;
                }
            data.SetAlphamaps(0, 0, maps);

            PlantGrass(data);
            PlantTrees(data);

            GameObject item = Terrain.CreateTerrainGameObject(data);
            item.name = "Land";
            item.transform.position = Corner;
            var surface = item.AddComponent<Surface>();
            surface.grip = 0.55f;
            surface.rollingDrag = 6f;
            var terrain = item.GetComponent<Terrain>();
            var shader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
            Material material = ProvingGroundBuilder.GetMaterial("Land", "Universal Render Pipeline/Terrain/Lit");
            material.shader = shader;
            material.EnableKeyword("_TERRAIN_INSTANCED_PERPIXEL_NORMAL");
            material.SetFloat("_EnableInstancedPerPixelNormal", 1f);
            material.enableInstancing = true;
            terrain.materialTemplate = material;
            terrain.drawInstanced = true;
            terrain.treeBillboardDistance = 5000f;             // рисованных вместо деревьев картинок нет
            terrain.treeCrossFadeLength = 0f;
            terrain.shadowCastingMode = ShadowCastingMode.On;
            var forest = item.AddComponent<Forest>();
            forest.terrain = terrain;
            forest.palettes = TreeMaker.Autumn();
            terrain.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return terrain;
        }

        private static TerrainLayer Layer(string name, string texture, float tile, Color tint, float bump)
        {
            string path = $"{Data}{name}.terrainlayer";
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (layer == null) AssetDatabase.CreateAsset(layer = new TerrainLayer(), path);
            layer.diffuseTexture = Picture(Textures + texture + "_diff_2k.jpg");
            layer.normalMapTexture = Picture(Textures + texture + "_nor_gl_2k.jpg");
            layer.normalScale = bump;
            layer.tileSize = Vector2.one * tile;
            layer.diffuseRemapMax = tint;
            layer.smoothness = 0f;
            layer.metallic = 0f;
            EditorUtility.SetDirty(layer);
            return layer;
        }

        // --- Трава ---

        private static void PlantGrass(TerrainData data)
        {
            Material material = ProvingGroundBuilder.GetMaterial("GrassTufts", "ApexRacing/Grass");
            material.shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Art/Shaders/Grass.shader");
            material.SetTexture("_BaseMap", Picture(Textures + "grass_tufts.png"));
            material.SetColor("_BaseColor", new Color(0.74f, 0.84f, 0.72f));
            material.SetColor("_DryColor", new Color(0.98f, 0.90f, 0.70f));
            material.enableInstancing = true;
            // Цветы — те же карточки с другой картинкой: растут полянами, у каждой поляны свой цвет.
            Material bloom = ProvingGroundBuilder.GetMaterial("Flowers", "ApexRacing/Grass");
            bloom.shader = material.shader;
            bloom.SetTexture("_BaseMap", Picture(Textures + "flowers.png"));
            bloom.SetColor("_BaseColor", new Color(1.05f, 1.02f, 1.02f));
            bloom.SetColor("_DryColor", new Color(1.05f, 1.02f, 1.02f));
            bloom.enableInstancing = true;
            DetailPrototype Tuft(int kind, float low, float high) => new DetailPrototype
            {
                prototype = kind < 2 ? Prefab("Tuft" + kind, TuftMesh(kind), material) : Prefab("Flower" + (kind - 2), FlowerMesh(kind - 2), bloom),
                usePrototypeMesh = true, useInstancing = true, renderMode = DetailRenderMode.VertexLit,
                minHeight = low, maxHeight = high, minWidth = 0.9f, maxWidth = 1.5f, noiseSpread = 0.3f, alignToGround = 0.6f,
                healthyColor = Color.white, dryColor = Color.white
            };
            data.detailPrototypes = new[] { Tuft(0, 0.7f, 1.3f), Tuft(1, 0.6f, 1.1f), Tuft(2, 0.8f, 1.3f), Tuft(3, 0.7f, 1.2f), Tuft(4, 0.7f, 1.2f), Tuft(5, 0.8f, 1.3f) }.Concat(Crops()).ToArray();
            data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
            byte[] amount = Read<byte>("grass");
            for (int kind = 0; kind < 2; kind++)
            {
                var map = new int[2048, 2048];
                for (int z = 0; z < 2048; z++) for (int x = 0; x < 2048; x++) map[z, x] = (amount[z * 2048 + x] + 1 - kind) / 2;
                data.SetDetailLayer(0, 0, kind, map);
            }
            var random = new System.Random(8);
            for (int kind = 0; kind < 4; kind++)
            {
                var map = new int[2048, 2048];
                for (int z = 0; z < 2048; z++)
                    for (int x = 0; x < 2048; x++)
                    {
                        if (amount[z * 2048 + x] < 2) continue;
                        float field = Mathf.PerlinNoise(x * 0.021f + kind * 71f + 9f, z * 0.021f + kind * 37f + 5f);
                        if (field > 0.58f && random.NextDouble() < (field - 0.55f) * 4.5f) map[z, x] = 1 + random.Next(2);
                    }
                data.SetDetailLayer(0, 0, kind + 2, map);
            }
            Sow(data);
        }

        // --- Поля ---

        public class Field
        {
            public Vector2 center, size;
            public float angle;
            public int kind;                 // 0 пшеница, 1 пашня, 2 подсолнухи, 3 капуста, 4 кукуруза
            public Vector2 Local(float x, float z)
            {
                float c = Mathf.Cos(angle * Mathf.Deg2Rad), s = Mathf.Sin(angle * Mathf.Deg2Rad);
                x -= center.x; z -= center.y;
                return new Vector2(x * c - z * s, x * s + z * c);
            }
            public Vector3 World(float u, float v)
            {
                float c = Mathf.Cos(angle * Mathf.Deg2Rad), s = Mathf.Sin(angle * Mathf.Deg2Rad);
                return new Vector3(center.x + u * c + v * s, 0f, center.y - u * s + v * c);
            }
        }

        public static List<Field> Fields()
        {
            float[] n = Read<float>("fields");
            var list = new List<Field>();
            for (int i = 0; i + 5 < n.Length; i += 6)
            {
                int kind = (int)n[i + 5];
                if (kind == 1 && list.Count(f => f.kind == 1) > list.Count(f => f.kind == 4)) kind = 4;        // каждая вторая пашня засеяна кукурузой
                list.Add(new Field { center = new Vector2(n[i], n[i + 1]), size = new Vector2(n[i + 2], n[i + 3]), angle = n[i + 4], kind = kind });
            }
            return list;
        }

        // Растения на полях: пшеница, подсолнухи, капуста, кукуруза.
        private static IEnumerable<DetailPrototype> Crops()
        {
            Material look = ProvingGroundBuilder.GetMaterial("Crops", "ApexRacing/Grass");
            look.shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Art/Shaders/Grass.shader");
            look.SetTexture("_BaseMap", Picture(Textures + "crops.png"));
            look.SetColor("_BaseColor", new Color(1f, 0.98f, 0.95f));
            look.SetColor("_DryColor", new Color(1f, 0.98f, 0.95f));
            look.enableInstancing = true;
            (string name, int column, float wide, float tall, int cards)[] kinds = { ("Wheat", 0, 0.95f, 0.95f, 3), ("Sunflower", 1, 1.5f, 1.65f, 2), ("Cabbage", 3, 0.62f, 0.62f, 2), ("Corn", 2, 1.9f, 2.1f, 2) };
            foreach (var kind in kinds)
            {
                var mesh = new MeshTools();
                for (int i = 0; i < kind.cards; i++)
                {
                    float angle = i * 180f / kind.cards + 15f, u = kind.column / 4f;
                    Vector3 along = Quaternion.Euler(0f, angle, 0f) * Vector3.right * (kind.wide * 0.5f), up = Vector3.up * kind.tall, down = Vector3.down * 0.03f;
                    mesh.Quad(-along + down, -along + up, along + up, along + down, new Vector2(u + 0.002f, 0f), new Vector2(u + 0.002f, 1f), new Vector2(u + 0.248f, 1f), new Vector2(u + 0.248f, 0f));
                }
                yield return new DetailPrototype
                {
                    prototype = Prefab("Crop" + kind.name, mesh.Save("Crop" + kind.name), look), usePrototypeMesh = true, useInstancing = true, renderMode = DetailRenderMode.VertexLit,
                    minHeight = 0.85f, maxHeight = 1.12f, minWidth = 0.9f, maxWidth = 1.15f, noiseSpread = 0.3f, alignToGround = 0.3f, healthyColor = Color.white, dryColor = Color.white
                };
            }
        }

        private static void Sow(TerrainData data)
        {
            List<Field> fields = Fields();
            (int kind, int amount)[] crops = { (0, 9), (2, 4), (3, 6), (4, 4) };
            for (int n = 0; n < crops.Length; n++)
            {
                var map = new int[2048, 2048];
                foreach (Field field in fields.Where(f => f.kind == crops[n].kind))
                {
                    float reach = field.size.magnitude * 0.5f;
                    for (int z = Mathf.FloorToInt((field.center.y - reach - Corner.z) / 2f); z < (field.center.y + reach - Corner.z) / 2f; z++)
                        for (int x = Mathf.FloorToInt((field.center.x - reach - Corner.x) / 2f); x < (field.center.x + reach - Corner.x) / 2f; x++)
                        {
                            Vector2 p = field.Local(Corner.x + x * 2f + 1f, Corner.z + z * 2f + 1f);
                            if (Mathf.Abs(p.x) < field.size.x * 0.5f - 2f && Mathf.Abs(p.y) < field.size.y * 0.5f - 2f) map[z, x] = crops[n].amount;
                        }
                }
                data.SetDetailLayer(0, 0, 6 + n, map);
            }
        }

        private static Mesh FlowerMesh(int kind)
        {
            var mesh = new MeshTools();
            for (int i = 0; i < 2; i++)
            {
                const float half = 0.34f, tall = 0.62f;
                Vector3 along = Quaternion.Euler(0f, i * 90f + kind * 20f, 0f) * Vector3.right, a = -along * half, b = along * half, up = Vector3.up * tall, down = Vector3.down * 0.03f;
                float u = kind / 4f;
                mesh.Quad(a + down, a + up, b + up, b + down, new Vector2(u + 0.002f, 0f), new Vector2(u + 0.002f, 1f), new Vector2(u + 0.248f, 1f), new Vector2(u + 0.248f, 0f));
            }
            return mesh.Save("Flower" + kind);
        }

        // Три карточки крест-накрест, высота около полуметра.
        private static Mesh TuftMesh(int kind)
        {
            var mesh = new MeshTools();
            for (int i = 0; i < 3; i++)
            {
                float angle = i * 60f + kind * 25f, half = 0.55f, tall = 0.42f, u = ((i + kind) % 4) / 4f;
                Vector3 along = Quaternion.Euler(0f, angle, 0f) * Vector3.right, shift = Quaternion.Euler(0f, angle + 90f, 0f) * Vector3.right * 0.12f;
                Vector3 a = shift - along * half, b = shift + along * half, up = Vector3.up * tall, down = Vector3.down * 0.04f;
                mesh.Quad(a + down, a + up, b + up, b + down, new Vector2(u + 0.004f, 0f), new Vector2(u + 0.004f, 1f), new Vector2(u + 0.246f, 1f), new Vector2(u + 0.246f, 0f));
            }
            return mesh.Save("Tuft" + kind);
        }

        private static GameObject Prefab(string name, Mesh mesh, Material material)
        {
            var item = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            item.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = item.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(item, $"{Data}{name}.prefab");
            Object.DestroyImmediate(item);
            return prefab;
        }

        // --- Деревья и камни ---

        private static void PlantTrees(TerrainData data)
        {
            Material fir = ProvingGroundBuilder.Paint("FirTwigs", new Color(0.54f, 0.64f, 0.56f), 0.12f);
            fir.shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Art/Shaders/Leaves.shader");
            fir.SetFloat("_Through", 0.35f);
            fir.SetTexture("_BaseMap", Picture(Textures + "fir_twig.png"));
            fir.SetFloat("_AlphaClip", 1f);
            fir.SetFloat("_Cutoff", 0.35f);
            fir.EnableKeyword("_ALPHATEST_ON");
            fir.SetFloat("_Cull", 0f);
            fir.renderQueue = (int)RenderQueue.AlphaTest;
            // Копирование на видеокарте не включаем: URP и так рисует деревья пачкой, а лишний ключ удваивает сборку шейдеров.
            fir.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
            fir.enableInstancing = false;

            var prefabs = new List<GameObject>();
            for (int kind = 0; kind < 3; kind++) prefabs.Add(Fir(kind, fir));
            prefabs.AddRange(TreeMaker.Build());
            prefabs.AddRange(RockPrefabs());
            data.treePrototypes = prefabs.Select(p => new TreePrototype { prefab = p, bendFactor = 0f }).ToArray();
            data.RefreshPrototypes();

            float[] items = Read<float>("items");
            var dice = new System.Random(4);
            float Roll(float a, float b) => a + (float)dice.NextDouble() * (b - a);
            var trees = new TreeInstance[items.Length / 3];
            for (int i = 0; i < trees.Length; i++)
            {
                int kind = Mathf.Min((int)items[i * 3 + 2], prefabs.Count - 1);
                float x = (items[i * 3] - Corner.x) / Size, z = (items[i * 3 + 1] - Corner.z) / Size;
                float size = kind < 3 ? Roll(0.75f, 1.35f) : kind < 6 ? Roll(0.9f, 1.6f) : Mathf.Pow(Roll(0.55f, 1.25f), 2f);
                byte shade = (byte)Roll(205f, 255f);
                trees[i] = new TreeInstance
                {
                    position = new Vector3(x, data.GetInterpolatedHeight(x, z) / Height - (kind < 6 ? 0.1f : 0.25f * size) / Height, z), prototypeIndex = kind,
                    heightScale = size, widthScale = size * Roll(0.9f, 1.1f), rotation = Roll(0f, Mathf.PI * 2f), color = new Color32(shade, shade, shade, 255), lightmapColor = Color.white
                };
            }
            data.SetTreeInstances(trees, false);
        }

        // Ель: ствол и ярусы веток. Ветка — карточка с настоящей хвоей, согнутая вниз.
        private static GameObject Fir(int kind, Material material)
        {
            var tree = new GameObject("Fir" + kind);
            float tall = new[] { 13f, 10f, 16f }[kind], wide = new[] { 2.7f, 2.3f, 2.9f }[kind];
            var lods = new List<LOD>();
            var details = new[] { (levels: 30, around: 8, swell: 1f, until: 0.16f), (levels: 17, around: 7, swell: 1.5f, until: 0.05f), (levels: 10, around: 5, swell: 2.4f, until: 0.006f) };
            for (int k = 0; k < details.Length; k++)
            {
                var part = new GameObject("Level" + k, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(tree.transform, false);
                part.GetComponent<MeshFilter>().sharedMesh = FirMesh($"Fir{kind}_{k}", kind * 31 + 5, tall, wide, details[k].levels, details[k].around, details[k].swell);
                var renderer = part.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                if (k == 2) renderer.shadowCastingMode = ShadowCastingMode.Off;
                lods.Add(new LOD(details[k].until, new Renderer[] { renderer }));
            }
            var group = tree.AddComponent<LODGroup>();
            group.SetLODs(lods.ToArray());
            group.RecalculateBounds();
            var trunk = tree.AddComponent<CapsuleCollider>();
            trunk.center = new Vector3(0f, 2f, 0f);
            trunk.height = 4.6f;
            trunk.radius = 0.2f;
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(tree, $"Assets/Art/Trees/Fir{kind}.prefab");
            Object.DestroyImmediate(tree);
            return prefab;
        }

        private static Mesh FirMesh(string name, int seed, float tall, float wide, int levels, int around, float swell)
        {
            var dice = new System.Random(seed);
            float Roll(float a, float b) => a + (float)dice.NextDouble() * (b - a);
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 low, Vector2 high, Func<Vector3, Vector3> normal)
            {
                int first = points.Count;
                foreach (Vector3 p in new[] { a, b, c, d }) { points.Add(p); normals.Add(normal(p)); }
                uvs.AddRange(new[] { low, new Vector2(low.x, high.y), high, new Vector2(high.x, low.y) });
                triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
            // Ствол: полоса коры слева на той же картинке.
            const int sides = 5;
            for (int i = 0; i < sides; i++)
            {
                Vector3 At(int k, float r) { float a = k * Mathf.PI * 2f / sides; return new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r); }
                Quad(At(i + 1, 0.2f), At(i + 1, 0.02f) + Vector3.up * tall * 0.97f, At(i, 0.02f) + Vector3.up * tall * 0.97f, At(i, 0.2f),
                    new Vector2(0.01f + i * 0.02f, 0.3f), new Vector2(0.03f + i * 0.02f, 0.99f), p => new Vector3(p.x, 0f, p.z).normalized);
            }
            // Ветки: чем выше ярус, тем короче. Нормали смотрят наружу и вверх — крона освещается как целое.
            Vector3 Soft(Vector3 p) => (new Vector3(p.x, 0f, p.z).normalized + Vector3.up * 0.75f).normalized;
            for (int level = 0; level < levels; level++)
            {
                float part = (level + 0.5f) / levels, y = Mathf.Lerp(tall * 0.10f, tall * 0.97f, part);
                float reach = wide * Mathf.Pow(1f - part, 0.8f) * Roll(0.88f, 1.1f) + 0.35f, spin = Roll(0f, 360f);
                for (int i = 0; i < around; i++)
                {
                    Quaternion turn = Quaternion.Euler(0f, spin + (i + Roll(-0.25f, 0.25f)) * 360f / around, 0f);
                    float length = reach * Roll(0.85f, 1.12f), half = Mathf.Min(length * 0.55f, 1.25f) * Mathf.Lerp(1f, swell, 0.7f), roll = Roll(-0.75f, 0.75f), lift = Mathf.Lerp(-0.30f, 0.45f, part);
                    Vector3 P(float along, float across, float drop) => turn * new Vector3(across * half * Mathf.Cos(roll), y + along * length * lift - drop * length + across * half * Mathf.Sin(roll), along * length);   // ветки чуть повёрнуты вокруг себя, поэтому крона густая и сбоку
                    // Крупная веточка на картинке: кончик вверху.
                    var root = new Vector2(0.325f, 0.225f); var tip = new Vector2(0.645f, 0.605f);
                    float middle = Mathf.Lerp(root.y, tip.y, 0.5f);
                    Quad(P(0f, -1f, 0.06f), P(0.5f, -1f, 0.07f), P(0.5f, 1f, 0.07f), P(0f, 1f, 0.06f), root, new Vector2(tip.x, middle), Soft);
                    Quad(P(0.5f, -1f, 0.07f), P(1f, -1f, 0.22f), P(1f, 1f, 0.22f), P(0.5f, 1f, 0.07f), new Vector2(root.x, middle), tip, Soft);
                }
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, $"Assets/Art/Meshes/{name}.asset");
            return mesh;
        }

        private static IEnumerable<GameObject> RockPrefabs()
        {
            var found = new List<(Mesh mesh, string texture)>();
            foreach (string name in new[] { "rock_moss_set_01", "boulder_01" })
                found.AddRange(AssetDatabase.LoadAllAssetsAtPath(Rocks + name + ".fbx").OfType<Mesh>().OrderBy(m => m.name).Take(name[0] == 'r' ? 2 : 1).Select(m => (m, name)));
            int number = 0;
            foreach ((Mesh mesh, string texture) in found)
            {
                Material material = ProvingGroundBuilder.Paint("Rock_" + texture, Color.white * 0.95f, 0.15f);
                material.SetTexture("_BaseMap", Picture(Rocks + texture + "_diff.jpg"));
                material.SetTexture("_BumpMap", Picture(Rocks + texture + "_nor_gl.jpg"));
                material.EnableKeyword("_NORMALMAP");
                material.enableInstancing = false;
                var rock = new GameObject("Rock" + number);
                var body = new GameObject("Body", typeof(MeshFilter), typeof(MeshRenderer));
                body.transform.SetParent(rock.transform, false);
                Bounds box = mesh.bounds;
                float scale = (texture == "boulder_01" ? 3.4f : 1.5f) / Mathf.Max(box.size.x, box.size.y, box.size.z);
                // У моделей из Blender вверх смотрит Z.
                body.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                body.transform.localScale = Vector3.one * scale;
                body.transform.localPosition = -(body.transform.localRotation * box.center) * scale + Vector3.up * box.extents.z * scale;
                body.GetComponent<MeshFilter>().sharedMesh = mesh;
                body.GetComponent<MeshRenderer>().sharedMaterial = material;
                var group = rock.AddComponent<LODGroup>();
                group.SetLODs(new[] { new LOD(0.008f, new Renderer[] { body.GetComponent<MeshRenderer>() }) });
                group.RecalculateBounds();
                var shape = rock.AddComponent<CapsuleCollider>();
                shape.radius = Mathf.Max(box.extents.x, box.extents.y) * scale * 0.7f;
                shape.height = box.size.z * scale;
                shape.center = Vector3.up * box.extents.z * scale * 0.8f;
                yield return PrefabUtility.SaveAsPrefabAsset(rock, $"{Data}Rock{number++}.prefab");
                Object.DestroyImmediate(rock);
            }
        }

        // --- Дорога ---

        private static TrackPath BuildRoad(Transform parent, float[] numbers)
        {
            var path = new GameObject("Rally Path").AddComponent<TrackPath>();
            path.transform.SetParent(parent);
            int count = numbers.Length / 3;
            path.points = Enumerable.Range(0, count).Select(i => new Vector3(numbers[i * 3], numbers[i * 3 + 1], numbers[i * 3 + 2])).ToArray();
            path.spacing = Enumerable.Range(0, count).Average(i => Vector3.Distance(path.Point(i), path.Point(i + 1)));
            path.width = HalfRoad * 2f;
            path.grip = Rally.Gravel;

            Material gravel = ProvingGroundBuilder.Paint("RallyGravel", new Color(0.90f, 1.02f, 1.18f), 0.12f);
            gravel.SetTexture("_BaseMap", Picture(Textures + "gravelly_sand_diff_2k.jpg"));
            gravel.SetTexture("_BumpMap", Picture(Textures + "gravelly_sand_nor_gl_2k.jpg"));
            gravel.SetFloat("_BumpScale", 1.3f);
            gravel.EnableKeyword("_NORMALMAP");

            // Поперёк: откос, край, две накатанные колеи.
            float[] across = { -6.6f, -HalfRoad, -2.2f, -1.1f, 0f, 1.1f, 2.2f, HalfRoad, 6.6f };
            float[] lift = { -0.5f, 0f, 0.035f, -0.005f, 0.045f, -0.005f, 0.035f, 0f, -0.5f };
            const int cut = 2, piece = 60;                // шаг вдоль дороги — 2 м, кусок — 240 м
            for (int from = 0; from < count; from += piece)
            {
                int length = Mathf.Min(piece, count - from) * cut;
                var points = new List<Vector3>();
                var uvs = new List<Vector2>();
                var triangles = new List<int>();
                // Координаты картинки держим около нуля: сборка хранит их с половинной точностью, и большие числа дают полосы.
                float shift = Mathf.Round((from + piece * 0.5f) * path.spacing / 4.6f);
                for (int s = 0; s <= length; s++)
                {
                    int i = from + s / cut;
                    float t = s % cut / (float)cut;
                    Vector3 center = Spline(path.Point(i - 1), path.Point(i), path.Point(i + 1), path.Point(i + 2), t);
                    Vector3 side = Vector3.Slerp(path.Side(i), path.Side(i + 1), t);
                    for (int k = 0; k < across.Length; k++)
                    {
                        Vector3 p = center + side * across[k] + Vector3.up * lift[k];
                        // Мелкие неровности: подвеска живёт, но машину не бросает.
                        p.y += (Mathf.PerlinNoise(p.x * 0.21f + 500f, p.z * 0.21f + 500f) - 0.5f) * 0.035f + (Mathf.PerlinNoise(p.x * 0.05f + 90f, p.z * 0.05f + 900f) - 0.5f) * 0.10f;
                        points.Add(p);
                        uvs.Add(new Vector2(across[k] / 4.6f, (from + s / (float)cut) * path.spacing / 4.6f - shift));
                    }
                }
                int row = across.Length;
                for (int s = 0; s < length; s++)
                    for (int k = 0; k < row - 1; k++)
                    {
                        int a = s * row + k;
                        triangles.AddRange(new[] { a, a + row, a + row + 1, a, a + row + 1, a + 1 });
                    }
                var mesh = new Mesh { name = "RallyRoad" + from / piece };
                mesh.SetVertices(points);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                AssetDatabase.CreateAsset(mesh, $"Assets/Art/Meshes/{mesh.name}.asset");
                var road = new GameObject("Rally Road", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider), typeof(Surface)) { isStatic = true };
                road.transform.SetParent(parent);
                road.GetComponent<MeshFilter>().sharedMesh = mesh;
                road.GetComponent<MeshRenderer>().sharedMaterial = gravel;
                road.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                road.GetComponent<MeshCollider>().sharedMesh = mesh;
                road.GetComponent<Surface>().grip = Rally.Gravel;
                road.GetComponent<Surface>().rollingDrag = 1.8f;
            }
            return path;
        }

        private static Vector3 Spline(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t) =>
            0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));

        // Стартовая арка и всё, что стоит вдоль дороги. Кроме арки, всё можно снести.
        private static void BuildSigns(Rally rally)
        {
            TrackPath path = rally.path;
            Material white = ProvingGroundBuilder.Paint("LinePaint", new Color(0.82f, 0.82f, 0.8f)), red = ProvingGroundBuilder.Paint("KerbRed", new Color(0.62f, 0.05f, 0.04f));
            Material dark = ProvingGroundBuilder.Paint("GantryDark", new Color(0.06f, 0.07f, 0.08f)), orange = ProvingGroundBuilder.Paint("BuildingOrange", new Color(0.85f, 0.3f, 0.05f));
            Transform arch = new GameObject("Rally Start").transform;
            arch.SetParent(rally.transform);
            ProvingGroundBuilder.Block(arch, "Left", dark, new Vector3(-6.4f, 2.7f, 0f), new Vector3(0.7f, 6.4f, 0.7f));
            ProvingGroundBuilder.Block(arch, "Right", dark, new Vector3(6.4f, 2.7f, 0f), new Vector3(0.7f, 6.4f, 0.7f));
            ProvingGroundBuilder.Block(arch, "Top", orange, new Vector3(0f, 5.9f, 0f), new Vector3(13.5f, 1.1f, 0.8f));
            ProvingGroundBuilder.Block(arch, "Line", white, new Vector3(0f, 5.2f, 0f), new Vector3(13.5f, 0.14f, 0.84f));
            PropMaker.FinishSign(arch, new Vector3(0f, 5.9f, 0f), 1.05f, true);
            Vector3 along = path.Direction(3);
            arch.gameObject.AddComponent<Solid>().matter = Matter.Metal;
            arch.SetPositionAndRotation(path.Point(3), Quaternion.LookRotation(new Vector3(along.x, 0f, along.z)));

            Transform things = new GameObject("Rally Things").transform;
            things.SetParent(rally.transform);
            var dice = new System.Random(77);
            float Roll(float a, float b) => a + (float)dice.NextDouble() * (b - a);
            int count = path.points.Length;
            float Land(Vector3 p) => rally.terrain.SampleHeight(p) + rally.terrain.transform.position.y;
            // Точка сбоку от дороги, на земле.
            Vector3 Spot(int i, float side, float away)
            {
                Vector3 p = path.Point(i) + path.Side(i) * (side * (HalfRoad + away));
                if (away > 1.5f) p.y = Land(p);
                return p;
            }
            bool Clear(Vector3 p, float reach)               // рядом не проходит другой участок дороги
            {
                int near = path.NearestIndex(p);
                Vector3 to = path.Point(near) - p;
                to.y = 0f;
                return to.magnitude > HalfRoad + reach && !MountainRoads.AtGate(p, HalfRoad + reach + 5f) && !MountainRoads.NearLink(p, 6f);
            }

            // Вехи: стоят свободно, от удара отлетают.
            for (int i = 0; i < count; i += 9)
                foreach (float side in new[] { -1f, 1f })
                    if (!MountainRoads.AtGate(Spot(i, side, 1f), 12f) && !MountainRoads.NearLink(Spot(i, side, 1f), 6f)) PropMaker.Post(things, Spot(i, side, 1f) + Vector3.down * 0.12f, Quaternion.LookRotation(Vector3.ProjectOnPlane(path.Direction(i), Vector3.up)));

            // Щиты со стрелками снаружи крутых поворотов, перед ними тюки соломы.
            for (int i = 0; i < count; i += 5)
            {
                float bend = path.Curvature(i);
                if (Mathf.Abs(bend) < 1f / 105f) continue;
                float outside = -Mathf.Sign(bend);
                Vector3 side = path.Side(i) * outside, ahead = Vector3.Cross(path.Side(i), Vector3.up).normalized;
                Vector3 foot = Spot(i, outside, 3.4f), face = (-side * 0.8f - ahead * 0.6f).normalized;          // щит смотрит на того, кто едет
                face.y = 0f;
                Quaternion turn = Quaternion.LookRotation(face.normalized);
                bool right = Vector3.Dot(turn * Vector3.right, -side) > 0f;
                PropMaker.ArrowBoard(things, foot, turn, right);
                if (Mathf.Abs(bend) > 1f / 60f)
                    for (int k = -1; k <= 1; k++)
                    {
                        Vector3 hay = foot - side * 1.1f + ahead * (k * 1.25f);
                        hay.y = Land(hay);
                        PropMaker.Hay(things, hay, Quaternion.LookRotation(side).eulerAngles.y, false);
                    }
            }

            // Заборы вдоль лугов, круглые тюки на обочинах, пни и поваленные стволы.
            for (int i = 20; i < count; i += 34)
            {
                float side = dice.Next(2) == 0 ? 1f : -1f;
                int kind = dice.Next(5);
                if (kind <= 1)
                    for (int k = 0; k < 9; k++)
                    {
                        Vector3 a = Spot(i + k, side, 5.4f), line = Spot(i + k + 1, side, 5.4f) - a;
                        if (!Clear(a, 4.6f)) continue;
                        PropMaker.Fence(things, a, Quaternion.LookRotation(Vector3.Cross(line, Vector3.up), Vector3.up) * Quaternion.Euler(0f, 0f, Mathf.Asin(line.normalized.y) * Mathf.Rad2Deg));
                    }
                else if (kind == 2)
                    for (int k = 0; k < 4; k++)
                    {
                        Vector3 p = Spot(i + k * 2, side, Roll(5f, 12f));
                        if (Clear(p, 4f)) PropMaker.Hay(things, p, Roll(0f, 360f), true);
                    }
                else
                {
                    Vector3 p = Spot(i, side, Roll(4.5f, 8f)), q = Spot(i + 3, -side, Roll(4.5f, 8f));
                    if (Clear(p, 4f)) PropMaker.Model(things, "tree_stump_01", p + Vector3.down * 0.06f, Roll(0f, 360f), Matter.Wood, 160f, 9f);
                    if (Clear(q, 4f)) PropMaker.Model(things, "dead_tree_trunk", q, Roll(0f, 360f), Matter.Wood, 110f, 4f, 1.5f);
                }
            }

            // Старт и зрительские места: флаги, баннеры, барьеры, бочки, палатки сервиса.
            Material ads = PropMaker.Ads();
            Color[] cloths = { new Color(0.8f, 0.06f, 0.04f), new Color(0.95f, 0.62f, 0.03f), new Color(0.03f, 0.2f, 0.6f), new Color(0.85f, 0.85f, 0.83f) };
            Material Cloth(int n) => ProvingGroundBuilder.Paint("FlagCloth" + n % cloths.Length, cloths[n % cloths.Length], 0.15f);
            void Festival(int at, int length, bool tents)
            {
                for (int k = -length; k <= length; k++)
                    foreach (float side in new[] { -1f, 1f })
                    {
                        int i = (at + k + count) % count;
                        Quaternion inward = Quaternion.LookRotation(Vector3.ProjectOnPlane(path.Side(i) * -side, Vector3.up));
                        Vector3 p = Spot(i, side, 2.6f);
                        if (!Clear(p, 2f)) continue;
                        if (k % 2 == 0) PropMaker.AdBoard(things, p, inward, k + length + (side > 0f ? 3 : 0), ads);
                        else PropMaker.Flag(things, Spot(i, side, 3.2f), Quaternion.LookRotation(path.Direction(i)), Cloth(k + length));
                        if (k % 6 == 0) PropMaker.Model(things, "barrel_03", Spot(i, side, 4.4f), 0f, Matter.Tin, 18f, 0.4f);
                        if (tents && k % 5 == 0) Tent(things, Spot(i, side, 9.5f), inward, Cloth(k + length + 1));
                        if (tents && k % 5 == 2) for (int n = 0; n < 3; n++) PropMaker.Model(things, "wooden_crate_01", Spot(i, side, 6f + n * 0.5f) + path.Direction(i) * (n * 0.8f), Roll(0f, 360f), Matter.Wood, 9f, 0f);
                    }
            }
            Festival(3, 14, true);
            // Ещё пять мест вдоль трассы: у трамплинов и на разворотах, где красивее всего.
            foreach (int jump in rally.jumps.Take(3)) Festival(jump, 5, false);
            foreach (Rally.Note tight in rally.FindTight(3)) Festival(tight.index, 4, false);
            Debug.Log($"[SETUP] Rally things: {things.childCount}");
        }

        // Палатка механиков: четыре ноги и острая крыша. Ноги тонкие, сносится целиком.
        private static void Tent(Transform parent, Vector3 place, Quaternion turn, Material cloth)
        {
            Mesh mesh = tentMesh;
            if (mesh == null)
            {
                var m = new MeshTools();
                foreach (float x in new[] { -1.95f, 1.95f }) foreach (float z in new[] { -1.95f, 1.95f }) PropMaker.Box(m, new Vector3(x, 1.1f, z), new Vector3(0.06f, 2.3f, 0.06f), Quaternion.identity);
                Vector3 top = Vector3.up * 3.3f;
                for (int k = 0; k < 4; k++)
                {
                    Vector3 a = Quaternion.Euler(0f, k * 90f, 0f) * new Vector3(-2.05f, 2.2f, 2.05f), b = Quaternion.Euler(0f, k * 90f, 0f) * new Vector3(2.05f, 2.2f, 2.05f), drop = Vector3.down * 0.3f;
                    m.Quad(b, top, top, a, Vector2.right, Vector2.up, Vector2.up, Vector2.zero, 1);
                    m.Quad(a, top, top, b, Vector2.zero, Vector2.up, Vector2.up, Vector2.right, 1);
                    m.Quad(b + drop, b, a, a + drop, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, 1);
                    m.Quad(a + drop, a, b, b + drop, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, 1);
                }
                PropMaker.Box(m, new Vector3(0f, 0.75f, -1.5f), new Vector3(2.6f, 0.06f, 0.8f), Quaternion.identity);
                foreach (float x in new[] { -1.2f, 1.2f }) PropMaker.Box(m, new Vector3(x, 0.37f, -1.5f), new Vector3(0.05f, 0.74f, 0.7f), Quaternion.identity);
                mesh = tentMesh = m.Save("ServiceTent");
            }
            GameObject item = PropMaker.Shape(parent, "Tent", mesh, place, turn, PropMaker.Steel, cloth);
            var box = item.AddComponent<BoxCollider>();
            box.center = Vector3.up * 1.1f;
            box.size = new Vector3(4f, 2.2f, 4f);
            PropMaker.Breakable(item, Matter.Soft, 45f, 1.5f);
        }
        private static Mesh tentMesh;
    }
}
