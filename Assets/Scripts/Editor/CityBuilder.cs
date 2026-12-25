using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ApexRacing.EditorTools
{
    // Собирает город: улицы, дома, деревья, фонари, светофоры, гоночный круг и машины потока.
    public static partial class CityBuilder
    {
        private const string Textures = "Assets/Art/Textures/City/";
        private const float Road = City.RoadHalf, Walk = City.Walk, Curb = 0.12f, Corner = 6f; // Corner — радиус скругления тротуара
        private static readonly float[] Xs = { 680f, 790f, 900f, 1010f, 1120f, 1230f, 1340f, 1450f, 1560f, 1670f, 1780f };
        private static readonly float[] Zs = { -510f, -390f, -270f, -150f, -30f, 90f, 210f, 330f, 450f, 570f };
        private const int South = 3;                          // столько южных улиц занимают пригород и промзона, дальше на север старая часть
        public const float GateX = 1450f;                     // по этой улице город сквозной: на север к ралли, на юг к полям
        public static readonly Rect Link = new Rect(480f, 443f, 196f, 14f); // дорога от полигона до города
        private static readonly Vector3 StartLine = new Vector3(680f, 0f, 215f), RingStart = new Vector3(790f, 0f, 40f);

        // Углы гоночных кругов: номера улиц. Короткий круг и большое кольцо через весь город.
        private static readonly Vector2Int[] Turns = Corners(0, 5, 0, 7, 2, 7, 2, 9, 5, 9, 5, 6, 3, 6, 3, 5);
        private static readonly Vector2Int[] RingTurns = Corners(1, 3, 1, 6, 3, 6, 3, 9, 6, 9, 6, 7, 8, 7, 8, 9, 10, 9, 10, 5, 7, 5, 7, 3, 5, 3, 5, 4, 3, 4, 3, 3);
        private static Vector2Int[] Corners(params int[] n) => Enumerable.Range(0, n.Length / 2).Select(k => new Vector2Int(n[k * 2], n[k * 2 + 1])).ToArray();

        // Чем занят квартал. К середине города дома выше.
        private enum Kind { Quarter, Towers, Landmark, Park, Plaza, OldTown, Suburb, Industry, Edge }
        private static Kind KindOf(int i, int j)
        {
            if (j < South) return i == 2 && j == 1 ? Kind.Park : i < 5 ? Kind.Suburb : Kind.Industry;
            j -= South;
            if (i <= 2 && j <= 2) return Kind.OldTown;
            if (i == 1 && j == 4 || i == 8 && j == 1) return Kind.Park;
            if (i == 4 && j == 3 || i == 7 && j == 4) return Kind.Plaza;
            if (i == 5 && j == 2 || i == 5 && j == 4 || i == 6 && j == 3 || i == 3 && j == 2) return Kind.Landmark;
            return i >= 1 && i <= 8 && j >= 1 && j <= 4 && (i >= 3 || j >= 3) ? Kind.Towers : Kind.Quarter;
        }
        private static float Middle(int i, int j) => 1f - Mathf.Clamp01(new Vector2((i - 5.3f) / 5.5f, (j - South - 2.7f) / 3.6f).magnitude);

        // Фасад: сколько окон и этажей помещается на картинке и какого они размера.
        private class Facade
        {
            public string name;
            public int columns, rows;
            public float column, floor, shift;     // ширина окна со стеной, высота этажа, сдвиг картинки в долях окна
            public bool modern;                    // какие витрины внизу
            public string variety = "";            // краска стен: своё имя и цвет
            public Color paint = Color.white;
        }

        private static readonly Facade[] Old =
        {
            new Facade { name = "brick", columns = 6, rows = 6, column = 3.1f, floor = 3.3f, shift = 0.5f },
            new Facade { name = "stone", columns = 6, rows = 6, column = 3.2f, floor = 3.3f, shift = 0.5f },
            new Facade { name = "loft", columns = 6, rows = 6, column = 3.3f, floor = 3.4f, shift = 0.5f },
            new Facade { name = "office", columns = 12, rows = 12, column = 3f, floor = 3.3f }
        };
        private static readonly Facade[] Tall =
        {
            new Facade { name = "glass", columns = 8, rows = 8, column = 3.4f, floor = 3.8f, modern = true },
            new Facade { name = "tower", columns = 8, rows = 12, column = 3.4f, floor = 3.5f, modern = true },
            new Facade { name = "ribs", columns = 16, rows = 12, column = 1.8f, floor = 3.6f, modern = true },
            new Facade { name = "grid", columns = 12, rows = 12, column = 3f, floor = 3.5f, modern = true },
            new Facade { name = "bands", columns = 14, rows = 8, column = 1.7f, floor = 3.7f, modern = true }
        };

        private static Transform root;
        private static System.Random dice;
        private static readonly List<Material> windows = new List<Material>();
        private static float Roll(float from, float to) => from + (float)dice.NextDouble() * (to - from);
        private static T Pick<T>(IList<T> list) => list[dice.Next(list.Count)];

        public static City Build(DayTime dayTime, List<Light> lamps, GameSession session)
        {
            dice = new System.Random(20);
            windows.Clear();
            bushes.Clear();
            yardTrees.Clear();
            fences.Clear();
            mailboxes.Clear();
            prints.Clear();
            root = new GameObject("City").transform;
            var city = root.gameObject.AddComponent<City>();
            city.xs = Xs;
            city.zs = Zs;
            city.startLine = StartLine;

            BuildStreets();
            BuildSidewalks();
            BuildBlocks();
            BuildOutskirts();
            BuildSkytrain(dayTime);
            BuildLamps(lamps);
            BuildTrees();
            BuildThings();
            TrafficLights lights = BuildSignals(city);
            city.circuit = BuildCircuit("City", Turns);
            city.barriers = BuildBarriers(city, "City", Turns, StartLine);
            city.ring = BuildCircuit("CityRing", RingTurns);
            city.ringStart = RingStart;
            city.ringBarriers = BuildBarriers(city, "CityRing", RingTurns, RingStart);
            city.traffic = BuildTraffic(city, lights, session);
            dayTime.windowMaterials = windows.Concat(HouseKit.Windows).Distinct().ToArray();
            Debug.Log($"[SETUP] City: {root.GetComponentsInChildren<MeshRenderer>(true).Length} parts, {lamps.Count} lamps in all");
            return city;
        }

        // --- Материалы ---

        public static void ConfigureTextures()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Textures.TrimEnd('/') }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                if (path == RoomSheet) { SliceRooms(importer); continue; }
                bool isNormal = path.Contains("_nor."), isMask = path.Contains("_mask."), isLeaf = path.Contains("leaves") || path.Contains("signs");
                TextureImporterType type = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (importer.textureType == type && importer.anisoLevel == 8 && (isNormal || importer.sRGBTexture != isMask)) continue;
                importer.textureType = type;
                if (!isNormal) importer.sRGBTexture = !isMask;
                importer.anisoLevel = 8;
                importer.alphaIsTransparency = isLeaf;
                importer.mipMapsPreserveCoverage = isLeaf;
                importer.alphaTestReferenceValue = 0.45f;
                importer.SaveAndReimport();
            }
        }

        private const string RoomSheet = Textures + "rooms_sheet.png";

        // Лист 3×6 комнат превращается в стопку из 18 картинок: у каждой свои края, поэтому соседние не просвечивают.
        private static void SliceRooms(TextureImporter importer)
        {
            if (importer.textureShape == TextureImporterShape.Texture2DArray) return;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.textureShape = TextureImporterShape.Texture2DArray;
            settings.flipbookColumns = 3;
            settings.flipbookRows = 6;
            settings.wrapMode = TextureWrapMode.Clamp;
            settings.aniso = 4;
            importer.SetTextureSettings(settings);
            importer.maxTextureSize = 4096;
            importer.SaveAndReimport();
        }

        private static Texture2D Picture(string name) =>
            AssetDatabase.LoadAssetAtPath<Texture2D>(Textures + name + ".jpg") ?? AssetDatabase.LoadAssetAtPath<Texture2D>(Textures + name + ".png");

        internal static Material Surface(string name, string texture, Color tint, float tiling, float smoothness)
        {
            Material material = ProvingGroundBuilder.Paint(name, tint, smoothness);
            material.SetTexture("_BaseMap", Picture(texture + "_diff"));
            material.SetTexture("_BumpMap", Picture(texture + "_nor"));
            material.EnableKeyword("_NORMALMAP");
            material.SetTextureScale("_BaseMap", Vector2.one * tiling);
            return material;
        }

        // Стена с окнами: днём отражает небо, ночью светится. Яркость окон задаёт DayTime.
        // За стёклами видны комнаты: их рисует шейдер RoomWindows, в модели домов их нет.
        private static Material Wall(string name, float tint = 1f, string variety = "", Color? paint = null)
        {
            Material material = ProvingGroundBuilder.Paint("City_" + name + variety, (paint ?? Color.white) * tint, 1f);
            material.shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Art/Shaders/RoomWindows.shader");
            material.SetTexture("_Rooms", AssetDatabase.LoadAssetAtPath<Texture2DArray>(RoomSheet));
            Facade facade = Old.Concat(Tall).FirstOrDefault(f => f.name == name);
            if (facade != null)
            {
                // В новых домах одно помещение занимает несколько узких окон.
                int joined = facade.column < 2f ? 3 : name == "glass" ? 2 : 1;
                float shift = 1f - facade.shift;
                material.SetVector("_DetailAlbedoMap_ST", new Vector4(facade.columns / (float)joined, facade.rows, facade.shift > 0f ? shift : 0f, facade.shift > 0f ? shift : 0f));
                material.SetVector("_SpecColor", new Vector4(facade.column * joined, facade.floor, facade.modern ? 6f : 4.2f, facade.modern ? 0.28f : 0.13f));
                material.SetFloat("_Parallax", facade.modern || name == "office" ? 1f : 0f);
            }
            else
            {
                bool fresh = name == "shops_new";
                material.SetVector("_DetailAlbedoMap_ST", fresh ? new Vector4(6f, 2f, 0f, 0f) : new Vector4(6f, 1.75f, 0f, -0.14f));
                material.SetVector("_SpecColor", fresh ? new Vector4(4.6f, 4.4f, 6.5f, 0.1f) : new Vector4(3.5f, 3.4f, 5f, 0.1f));
                material.SetFloat("_Parallax", fresh ? 3f : 2f);
            }
            material.SetTexture("_BaseMap", Picture(name + "_diff"));
            Texture2D normal = Picture(name + "_nor"), glow = Picture(name + "_glow") ?? Texture2D.blackTexture;
            material.SetTexture("_BumpMap", normal);
            if (normal != null) material.EnableKeyword("_NORMALMAP");
            material.SetTexture("_MetallicGlossMap", Picture(name + "_mask"));
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            material.SetTexture("_EmissionMap", glow);
            material.SetColor("_EmissionColor", Color.black);
            windows.Add(material);
            return material;
        }

        private static Material White => ProvingGroundBuilder.Paint("LinePaint", new Color(0.82f, 0.82f, 0.8f));
        private static Material Concrete => Surface("CityConcrete", "concrete", new Color(0.72f, 0.72f, 0.72f), 0.25f, 0.2f);
        private static Material Dark => ProvingGroundBuilder.Paint("CityRoof", new Color(0.09f, 0.09f, 0.095f), 0.15f);
        private static Material Steel => ProvingGroundBuilder.Metal("MastSteel", new Color(0.4f, 0.42f, 0.45f), 0.45f);

        private static GameObject Add(string name, Mesh mesh, params Material[] materials)
        {
            var item = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)) { isStatic = true };
            item.transform.SetParent(root, false);
            item.GetComponent<MeshFilter>().sharedMesh = mesh;
            item.GetComponent<MeshRenderer>().sharedMaterials = materials;
            return item;
        }

        private static void MakeGround(GameObject item, float grip, float drag)
        {
            item.AddComponent<MeshCollider>().sharedMesh = item.GetComponent<MeshFilter>().sharedMesh;
            var surface = item.AddComponent<Surface>();
            surface.grip = grip;
            surface.rollingDrag = drag;
        }

        // Длинные полосы режем на куски: по треугольнику в километр физика считает столкновения неточно.
        private static void Plate(MeshTools mesh, float x0, float z0, float x1, float z1, float y, int part = 0)
        {
            int cuts = Mathf.CeilToInt((x1 - x0) / 120f);
            float step = (x1 - x0) / cuts;
            for (int i = 0; i < cuts; i++) mesh.Flat(new Vector3(x0 + step * (i + 0.5f), y, (z0 + z1) * 0.5f), step, z1 - z0, 0f, part);
        }

        // --- Улицы ---

        private static void BuildStreets()
        {
            float left = Xs[0], right = Xs[Xs.Length - 1], low = Zs[0], high = Zs[Zs.Length - 1];
            var road = new MeshTools();
            // Вдоль X целиком, вдоль Z — кусками между ними: слои не накладываются.
            foreach (float z in Zs) Plate(road, left - Road, z - Road, right + Road, z + Road, 0.01f);
            foreach (float x in Xs)
                for (int j = 0; j < Zs.Length - 1; j++) Plate(road, x - Road, Zs[j] + Road, x + Road, Zs[j + 1] - Road, 0.01f);
            Plate(road, Link.xMin, Link.yMin + 2f, left - Road, Link.yMax - 2f, 0.01f);
            // Скруглённые углы: асфальт заходит под срезанный тротуар.
            for (int i = 0; i < Xs.Length; i++)
                for (int j = 0; j < Zs.Length; j++)
                    foreach (int sx in new[] { -1, 1 })
                        foreach (int sz in new[] { -1, 1 })
                            Plate(road, Mathf.Min(Xs[i] + sx * Road, Xs[i] + sx * (Road + Corner)), Mathf.Min(Zs[j] + sz * Road, Zs[j] + sz * (Road + Corner)),
                                Mathf.Max(Xs[i] + sx * Road, Xs[i] + sx * (Road + Corner)), Mathf.Max(Zs[j] + sz * Road, Zs[j] + sz * (Road + Corner)), 0.004f);
            Material asphalt = ProvingGroundBuilder.Textured("CityAsphalt", "asphalt_track", new Color(1.38f, 1.40f, 1.44f), 0.12f, 1f);
            GameObject streets = Add("Streets", road.Save("CityStreets"), asphalt);
            MakeGround(streets, 0.98f, 1f);
            ProvingGroundBuilder.wetRoads.Add(ProvingGroundBuilder.Wet(streets, "WetCity", 1f, 0.35f));

            var paint = new MeshTools();
            foreach (float x in Xs)
                for (int j = 0; j < Zs.Length - 1; j++) Markings(paint, new Vector3(x, 0.022f, Zs[j]), Vector3.forward, Zs[j + 1] - Zs[j]);
            foreach (float z in Zs)
                for (int i = 0; i < Xs.Length - 1; i++) Markings(paint, new Vector3(Xs[i], 0.022f, z), Vector3.right, Xs[i + 1] - Xs[i]);
            for (float x = Link.xMin + 20f; x < left - 14f; x += 9f) Plate(paint, x, Link.center.y - 0.08f, x + 3f, Link.center.y + 0.08f, 0.022f);
            foreach (float z in new[] { Link.yMin + 2.4f, Link.yMax - 2.4f }) Plate(paint, Link.xMin + 17f, z - 0.08f, left - Road - 1f, z + 0.08f, 0.022f);
            Add("Street Paint", paint.Save("CityPaint"), White);

            // Люки.
            var lids = new MeshTools();
            for (int n = 0; n < 260; n++)
            {
                bool alongZ = n % 2 == 0;
                Vector3 spot = alongZ ? new Vector3(Pick(Xs) + Pick(new[] { -5.2f, -1.8f, 1.8f, 5.2f }), 0.018f, Roll(low + 20f, high - 20f))
                    : new Vector3(Roll(left + 20f, right - 20f), 0.018f, Pick(Zs) + Pick(new[] { -5.2f, -1.8f, 1.8f, 5.2f }));
                const int sides = 14;
                for (int k = 0; k < sides; k += 2)
                {
                    Vector3 At(int q) => spot + Quaternion.Euler(0f, q * 360f / sides, 0f) * Vector3.forward * 0.38f;
                    lids.Quad(spot, At(k), At(k + 1), At(k + 2), Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                }
            }
            Add("Manholes", lids.Save("CityManholes"), ProvingGroundBuilder.Metal("Manhole", new Color(0.13f, 0.13f, 0.135f), 0.4f));
        }

        // Разметка одного квартала улицы: сплошная посередине, пунктир между полосами, стоп-линии и «зебры».
        private static void Markings(MeshTools paint, Vector3 from, Vector3 along, float length)
        {
            Vector3 side = Vector3.Cross(Vector3.up, along);
            void Line(float a, float b, float across, float width)
            {
                Vector3 center = from + along * ((a + b) * 0.5f) + side * across;
                bool alongZ = along.z > 0.5f;
                paint.Flat(center, alongZ ? width : b - a, alongZ ? b - a : width);
            }
            const float edge = City.StopLine;
            foreach (float across in new[] { -0.14f, 0.14f }) Line(edge, length - edge, across, 0.12f);
            foreach (float across in new[] { -3.5f, 3.5f })
            {
                Line(edge, edge + 12f, across, 0.12f);
                Line(length - edge - 12f, length - edge, across, 0.12f);
                for (float d = edge + 16f; d < length - edge - 15f; d += 9f) Line(d, d + 3f, across, 0.12f);
            }
            Line(length - edge - 0.4f, length - edge, 3.5f, 6.7f);      // попутная половина — справа
            Line(edge, edge + 0.4f, -3.5f, 6.7f);
            foreach (float start in new[] { Road + 0.7f, length - Road - 0.7f - 3.6f })
                for (float across = -6.3f; across < 6.6f; across += 1.05f) Line(start, start + 3.6f, across, 0.5f);
        }

        // Плитка вокруг кварталов. Углы скруглены, бордюр пологий: колесо на него взбирается.
        private static void BuildSidewalks()
        {
            var walk = new MeshTools();
            for (int i = 0; i < Xs.Length - 1; i++)
                for (int j = 0; j < Zs.Length - 1; j++)
                    Slab(walk, Xs[i] + Road, Zs[j] + Road, Xs[i + 1] - Road, Zs[j + 1] - Road, Corner);
            // Сплошные полосы за крайними улицами. На западе — проезд к полигону.
            float left = Xs[0] - Road, right = Xs[Xs.Length - 1] + Road, low = Zs[0] - Road, high = Zs[Zs.Length - 1] + Road;
            const float edge = 0.5f, far = 54f, west = 30f;
            // На юге город кончается обычным тротуаром: дальше трава и поля. На север и на юг выходит по дороге.
            const float strip = 5f, gate = Road + 0.6f;
            float old = Zs[South] - Road;
            Slab(walk, left - strip, low - strip, GateX - gate, low, edge);
            Slab(walk, GateX + gate, low - strip, right + strip, low, edge);
            Slab(walk, left - west, high, GateX - gate, high + far, edge);
            Slab(walk, GateX + gate, high, right + far, high + far, edge);
            Slab(walk, right, old, right + far, high, edge);
            Slab(walk, right, low, right + strip, old, edge);
            Slab(walk, left - west, old, left, Link.yMin, edge);
            Slab(walk, left - strip, low, left, old, edge);
            Slab(walk, left - west, Link.yMax, left, high, edge);
            Material tiles = Surface("Sidewalk", "sidewalk", new Color(0.62f, 0.61f, 0.59f), 0.4f, 0.22f);
            Material curb = Surface("CityConcrete", "concrete", new Color(0.72f, 0.72f, 0.72f), 0.25f, 0.2f);
            MakeGround(Add("Sidewalks", walk.Save("CitySidewalks"), tiles, curb), 0.69f, 1.6f);
        }

        private static void Slab(MeshTools mesh, float x0, float z0, float x1, float z1, float round)
        {
            var outline = new List<Vector3>();
            void Round(float cx, float cz, float fromAngle)
            {
                for (int k = 0; k <= 6; k++)
                {
                    float a = (fromAngle + k * 15f) * Mathf.Deg2Rad;
                    outline.Add(new Vector3(cx + Mathf.Sin(a) * round, 0f, cz + Mathf.Cos(a) * round));
                }
            }
            Round(x1 - round, z1 - round, 0f);
            Round(x1 - round, z0 + round, 90f);
            Round(x0 + round, z0 + round, 180f);
            Round(x0 + round, z1 - round, 270f);
            Vector3 middle = new Vector3((x0 + x1) * 0.5f, Curb, (z0 + z1) * 0.5f);
            for (int k = 0; k < outline.Count; k++)
            {
                Vector3 a = outline[k], b = outline[(k + 1) % outline.Count];
                Vector3 inA = Inside(a, x0, z0, x1, z1, round), inB = Inside(b, x0, z0, x1, z1, round);
                Vector3 topA = a + inA * 0.16f + Vector3.up * Curb, topB = b + inB * 0.16f + Vector3.up * Curb;
                Vector3 edgeA = a + inA * 0.4f + Vector3.up * Curb, edgeB = b + inB * 0.4f + Vector3.up * Curb;
                mesh.Quad(a, b, topB, topA, MeshTools.Ground(a), MeshTools.Ground(b), MeshTools.Ground(topB) + Vector2.one * 0.1f, MeshTools.Ground(topA) + Vector2.one * 0.1f, 1);
                mesh.Quad(topA, topB, edgeB, edgeA, MeshTools.Ground(topA), MeshTools.Ground(topB), MeshTools.Ground(edgeB), MeshTools.Ground(edgeA), 1);
                mesh.Quad(edgeA, edgeB, middle, middle, MeshTools.Ground(edgeA), MeshTools.Ground(edgeB), MeshTools.Ground(middle), MeshTools.Ground(middle));
            }
        }

        // Направление от края внутрь плиты с учётом скруглённых углов.
        private static Vector3 Inside(Vector3 p, float x0, float z0, float x1, float z1, float round)
        {
            var core = new Vector3(Mathf.Clamp(p.x, x0 + round, x1 - round), 0f, Mathf.Clamp(p.z, z0 + round, z1 - round));
            return (core - p).normalized;
        }

        // --- Дома ---

        private static readonly List<Rect> gardens = new List<Rect>();     // где сажать деревья внутри кварталов

        private static void BuildBlocks()
        {
            gardens.Clear();
            squares.Clear();
            for (int i = 0; i < Xs.Length - 1; i++)
                for (int j = 0; j < Zs.Length - 1; j++)
                {
                    var area = UnityEngine.Rect.MinMaxRect(Xs[i] + Road + Walk, Zs[j] + Road + Walk, Xs[i + 1] - Road - Walk, Zs[j + 1] - Road - Walk);
                    Kind kind = KindOf(i, j);
                    if (kind == Kind.Park) { Park(area, $"{i}{j}"); continue; }
                    if (kind == Kind.Plaza) { Plaza(area, $"{i}{j}"); continue; }
                    var pile = new Pile();
                    float middle = Middle(i, j);
                    if (kind == Kind.Towers) Downtown(pile, area, middle);
                    else if (kind == Kind.Landmark) Landmark(pile, area, i + j - South);
                    else if (kind == Kind.OldTown) OldTown(pile, area);
                    else if (kind == Kind.Suburb) Suburb(pile, area, $"{i}{j}");
                    else if (kind == Kind.Industry) Industry(pile, area, (i * 3 + j) % 4);
                    else Quarter(pile, area, middle);
                    Finish(pile, $"CityBlock{i}{j}");
                }
        }

        private static void Finish(Pile pile, string name)
        {
            Add(name, pile.mesh.Save(name), pile.materials.ToArray());
        }

        // Четыре башни с проходами между ними.
        private static void Downtown(Pile pile, Rect area, float middle)
        {
            float w = (area.width - 8f) * 0.5f, d = (area.height - 8f) * 0.5f;
            Facade last = null;
            for (int n = 0; n < 4; n++)
            {
                float x = n % 2 == 0 ? area.xMin : area.xMax - w, z = n < 2 ? area.yMin : area.yMax - d;
                Facade facade = Pick(Tall.Where(f => f != last).ToList());
                last = facade;
                int floors = Mathf.RoundToInt(Mathf.Lerp(12f, 31f, middle) * Roll(0.7f, 1.35f));
                Tower(pile, new Rect(x, z, w, d), facade, floors);
            }
            Ground(pile, area);
        }

        // Башня: нижняя часть шире, верхняя с отступом.
        private static void Tower(Pile pile, Rect foot, Facade facade, int floors)
        {
            float shops = ShopHeight(facade);
            House(pile, foot, facade, floors > 14 ? floors / 3 : floors, 0f, true);
            if (floors <= 14) return;
            float inset = Roll(3f, 6f), y = shops + floors / 3 * facade.floor;
            var upper = new Rect(foot.x + inset, foot.y + inset, foot.width - inset * 2f, foot.height - inset * 2f);
            House(pile, upper, facade, floors - floors / 3, y, false);
            if (dice.Next(2) == 0) return;
            // Мачта на крыше.
            float top = y + (floors - floors / 3) * facade.floor;
            Box(pile, new Vector3(upper.center.x, top + 7f, upper.center.y), new Vector3(0.5f, 14f, 0.5f), Steel);
        }

        // Дома по краям квартала, внутри двор.
        private static void Quarter(Pile pile, Rect area, float middle)
        {
            const float depth = 17f;
            void Row(bool alongX, float from, float to, float near, float far)
            {
                float place = from;
                while (to - place > 1f)
                {
                    float width = Roll(15f, 25f);
                    if (to - place - width < 14f) width = to - place;
                    Rect foot = alongX ? UnityEngine.Rect.MinMaxRect(place, near, place + width, far) : UnityEngine.Rect.MinMaxRect(near, place, far, place + width);
                    House(pile, foot, Pick(Old), Mathf.RoundToInt(Mathf.Lerp(5f, 12f, middle * 1.6f) * Roll(0.75f, 1.3f)), 0f, true);
                    place += width;
                }
            }
            Row(true, area.xMin, area.xMax, area.yMin, area.yMin + depth);
            Row(true, area.xMin, area.xMax, area.yMax - depth, area.yMax);
            Row(false, area.yMin + depth, area.yMax - depth, area.xMin, area.xMin + depth);
            Row(false, area.yMin + depth, area.yMax - depth, area.xMax - depth, area.xMax);
            Ground(pile, area);
        }

        private static float ShopHeight(Facade facade) => facade.modern ? 9.2f : 6.1f;

        private static void Ground(Pile pile, Rect area) =>
            Plate(pile.mesh, area.xMin, area.yMin, area.xMax, area.yMax, Curb + 0.01f, pile.Part(Surface("CityPlaza", "plaza", new Color(0.6f, 0.6f, 0.6f), 0.3f, 0.2f)));

        // Дом: витрины внизу, окна выше, карниз, крыша с бортиком и вентиляцией.
        private static void House(Pile pile, Rect foot, Facade facade, int floors, float bottom, bool shops, Material tiles = null, bool alongX = true)
        {
            float shopTop = shops ? bottom + ShopHeight(facade) : bottom, top = shopTop + floors * facade.floor;
            int wall = pile.Part(Wall(facade.name, facade.name == "glass" ? 1.25f : 1f, facade.variety, facade.paint));
            var corners = new[]
            {
                new Vector3(foot.xMin, 0f, foot.yMin), new Vector3(foot.xMin, 0f, foot.yMax),
                new Vector3(foot.xMax, 0f, foot.yMax), new Vector3(foot.xMax, 0f, foot.yMin)
            };
            for (int n = 0; n < 4; n++)
            {
                Vector3 a = corners[n], b = corners[(n + 1) % 4];         // снаружи: a справа, b слева
                float width = Vector3.Distance(a, b);
                int columns = Mathf.Max(1, Mathf.RoundToInt(width / facade.column));
                float u0 = (dice.Next(facade.columns) + facade.shift) / facade.columns, v0 = (dice.Next(facade.rows) + facade.shift) / facade.rows;
                float u1 = u0 + columns / (float)facade.columns, v1 = v0 + floors / (float)facade.rows;
                Side(pile.mesh, a, b, shopTop, top, u0, u1, v0, v1, wall);
                if (!shops) continue;
                // На картинке шесть магазинов подряд.
                float shop = facade.modern ? 4.6f : 3.5f;
                int count = Mathf.Max(1, Mathf.RoundToInt(width / shop)), first = dice.Next(6);
                Side(pile.mesh, a, b, bottom + Curb, shopTop, first / 6f, (first + count) / 6f, 0f, 1f, pile.Part(Wall(facade.modern ? "shops_new" : "shops_old")));
                Dress(pile, a, b, foot, shopTop, top, facade.modern);
            }
            Material trim = facade.modern ? ProvingGroundBuilder.Paint("CityTrimDark", new Color(0.16f, 0.165f, 0.175f), 0.4f) : Concrete;
            if (shops) Ring(pile, foot, shopTop, 0.35f, 0.22f, trim);
            if (tiles != null)
            {
                Ring(pile, foot, top - 0.3f, 0.3f, 0.16f, trim);
                Gable(pile, foot, top, tiles, ProvingGroundBuilder.Paint("Plaster" + facade.variety, facade.paint * 0.62f, 0.1f), alongX);
                AddHouse(new Vector3(foot.center.x, 0f, foot.center.y), foot.size, top);
                return;
            }
            Ring(pile, foot, top - 0.1f, 1.1f, 0.18f, trim);
            Plate(pile.mesh, foot.xMin, foot.yMin, foot.xMax, foot.yMax, top + 0.05f, pile.Part(Dark));
            if (!shops && floors < 3) return;
            for (int n = dice.Next(2, 6); n > 0; n--)
            {
                float w = Roll(1.4f, 3.6f), d = Roll(1.4f, 3f), h = Roll(0.9f, 2.2f);
                Box(pile, new Vector3(Roll(foot.xMin + 3f, foot.xMax - 3f), top + h * 0.5f, Roll(foot.yMin + 3f, foot.yMax - 3f)), new Vector3(w, h, d), ProvingGroundBuilder.Metal("RoofUnit", new Color(0.42f, 0.43f, 0.44f), 0.35f));
            }
            prints.Add((new Vector3(foot.center.x, 0f, foot.center.y), foot.size, 0f, top));
            // Стены домов — препятствие, крыши и мелочь на них никто не заденет.
            var item = new GameObject("House");
            item.transform.SetParent(root, false);
            var box = item.AddComponent<BoxCollider>();
            box.center = new Vector3(foot.center.x, (bottom + top) * 0.5f, foot.center.y);
            box.size = new Vector3(foot.width, top - bottom, foot.height);
        }

        private static void Side(MeshTools mesh, Vector3 a, Vector3 b, float low, float high, float u0, float u1, float v0, float v1, int part)
        {
            Vector3 up = Vector3.up;
            mesh.Quad(b + up * low, b + up * high, a + up * high, a + up * low,
                new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0), part);
        }

        // Пояс вокруг дома: карниз или бортик крыши.
        private static void Ring(Pile pile, Rect foot, float y, float height, float lip, Material material)
        {
            void Bar(float x0, float z0, float x1, float z1) =>
                Box(pile, new Vector3((x0 + x1) * 0.5f, y + height * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, height, z1 - z0), material);
            const float inner = 0.3f;
            Bar(foot.xMin - lip, foot.yMin - lip, foot.xMax + lip, foot.yMin + inner);
            Bar(foot.xMin - lip, foot.yMax - inner, foot.xMax + lip, foot.yMax + lip);
            Bar(foot.xMin - lip, foot.yMin + inner, foot.xMin + inner, foot.yMax - inner);
            Bar(foot.xMax - inner, foot.yMin + inner, foot.xMax + lip, foot.yMax - inner);
        }

        private static void Box(Pile pile, Vector3 center, Vector3 size, Material material) => Box(pile.mesh, center, size, Quaternion.identity, pile.Part(material));

        private static void Box(MeshTools mesh, Vector3 center, Vector3 size, Quaternion turn, int part)
        {
            Vector3 h = size * 0.5f;
            void Face(Vector3 normal, Vector3 up, float reach, float halfWidth, float halfHeight)
            {
                Vector3 right = Vector3.Cross(up, normal);           // если смотреть на грань снаружи — это влево
                Vector3 c = normal * reach;
                Vector3 P(float x, float y) => center + turn * (c + right * (x * halfWidth) + up * (y * halfHeight));
                Vector2 T(float x, float y) => new Vector2(-x * halfWidth, y * halfHeight);
                mesh.Quad(P(1, -1), P(1, 1), P(-1, 1), P(-1, -1), T(1, -1), T(1, 1), T(-1, 1), T(-1, -1), part);
            }
            Face(Vector3.forward, Vector3.up, h.z, h.x, h.y);
            Face(Vector3.back, Vector3.up, h.z, h.x, h.y);
            Face(Vector3.right, Vector3.up, h.x, h.z, h.y);
            Face(Vector3.left, Vector3.up, h.x, h.z, h.y);
            Face(Vector3.up, Vector3.forward, h.y, h.x, h.z);
            Face(Vector3.down, Vector3.forward, h.y, h.x, h.z);
        }

        private static void Park(Rect area, string name)
        {
            var grass = new MeshTools();
            Plate(grass, area.xMin, area.yMin, area.xMax, area.yMax, Curb + 0.01f);
            Material lawn = ProvingGroundBuilder.Textured("ParkGrass", "aerial_grass_rock", new Color(0.5f, 0.66f, 0.38f), 0.12f, 0.7f);
            MakeGround(Add("Park Lawn", grass.Save("CityParkLawn" + name), lawn), 0.55f, 6f);
            // Дорожки крестом и круглая площадка.
            var paths = new MeshTools();
            Plate(paths, area.xMin, area.center.y - 2f, area.xMax, area.center.y + 2f, Curb + 0.03f);
            Plate(paths, area.center.x - 2f, area.yMin, area.center.x + 2f, area.yMax, Curb + 0.035f);
            for (int k = 0; k < 24; k += 2)
            {
                var c = new Vector3(area.center.x, Curb + 0.04f, area.center.y);
                Vector3 At(int q) => c + Quaternion.Euler(0f, q * 15f, 0f) * Vector3.forward * 9f;
                paths.Quad(c, At(k), At(k + 1), At(k + 2), MeshTools.Ground(c), MeshTools.Ground(At(k)), MeshTools.Ground(At(k + 1)), MeshTools.Ground(At(k + 2)));
            }
            Add("Park Paths", paths.Save("CityParkPaths" + name), Surface("CityPlaza", "plaza", new Color(0.6f, 0.6f, 0.6f), 0.3f, 0.2f));
            gardens.Add(area);
        }

        // За крайними улицами с трёх сторон — ещё ряд домов: город не обрывается полем.
        private static void BuildOutskirts()
        {
            float left = Xs[0] - Road, right = Xs[Xs.Length - 1] + Road, low = Zs[South] - Road, high = Zs[Zs.Length - 1] + Road;
            const float gap = Road + 5f;              // проезд на север
            var pile = new Pile();
            void Row(bool alongX, float from, float to, float near, float far)
            {
                float place = from;
                while (to - place > 1f)
                {
                    float width = Roll(16f, 26f);
                    if (to - place - width < 14f) width = to - place;
                    Rect foot = alongX ? UnityEngine.Rect.MinMaxRect(place, near, place + width, far) : UnityEngine.Rect.MinMaxRect(near, place, far, place + width);
                    House(pile, foot, far - near > 19f ? Pick(Tall) : Pick(Old), far - near > 19f ? dice.Next(10, 24) : dice.Next(5, 10), 0f, far - near < 19f);
                    place += width;
                }
            }
            // За первым рядом стоит второй, повыше: просветов до поля не остаётся.
            void Sides(System.Action<string> done)
            {
                const float near = Walk, deep = Walk + 18f, back = Walk + 24f, end = Walk + 45f;
                foreach ((float from, float to) in new[] { (left, GateX - gap), (GateX + gap, right + deep) }) Row(true, from, to, high + near, high + deep);
                foreach ((float from, float to) in new[] { (left + 40f, GateX - gap), (GateX + gap, right + end) }) Row(true, from, to, high + back, high + end);
                done("North");
                Row(false, low - near, high + near, right + near, right + deep); Row(false, low - near, high + near, right + back, right + end); done("East");
                Row(false, low - near, Link.yMin - 9f, left - deep, left - near); Row(false, Link.yMax + 9f, high + near, left - deep, left - near); done("West");
            }
            Sides(name => { Finish(pile, "CityOutskirts" + name); pile = new Pile(); });
        }

        // --- Фонари, деревья, мелочь ---

        // Вызывает action для точек вдоль каждой улицы: место у бордюра и направление к дороге.
        private static void AlongStreets(float[] places, System.Action<Vector3, Vector3, int> action)
        {
            int number = 0;
            void Street(Vector3 from, Vector3 along)
            {
                Vector3 side = Vector3.Cross(Vector3.up, along);
                foreach (float d in places)
                {
                    int s = number++ % 2 == 0 ? 1 : -1;
                    action(from + along * d + side * (s * (Road + 0.9f)), side * -s, number);
                }
            }
            foreach (float x in Xs) for (int j = 0; j < Zs.Length - 1; j++) Street(new Vector3(x, Curb, Zs[j]), Vector3.forward);
            foreach (float z in Zs) for (int i = 0; i < Xs.Length - 1; i++) Street(new Vector3(Xs[i], Curb, z), Vector3.right);
        }

        private static void BuildLamps(List<Light> lamps)
        {
            var mesh = new MeshTools();
            Box(mesh, new Vector3(0f, 0.35f, 0f), new Vector3(0.3f, 0.7f, 0.3f), Quaternion.identity, 0);
            Box(mesh, new Vector3(0f, 4.1f, 0f), new Vector3(0.14f, 8.2f, 0.14f), Quaternion.identity, 0);
            Box(mesh, new Vector3(0f, 8.35f, 1.05f), new Vector3(0.09f, 0.09f, 2.3f), Quaternion.Euler(-8f, 0f, 0f), 0);
            Box(mesh, new Vector3(0f, 8.5f, 2.3f), new Vector3(0.3f, 0.1f, 0.85f), Quaternion.identity, 0);
            Box(mesh, new Vector3(0f, 8.44f, 2.3f), new Vector3(0.24f, 0.03f, 0.75f), Quaternion.identity, 1);
            Mesh pole = mesh.Save("CityLamp");
            Material dark = ProvingGroundBuilder.Metal("CityLampPole", new Color(0.1f, 0.105f, 0.11f), 0.45f);
            AlongStreets(new[] { 21f, 54f, 88f }, (place, toRoad, number) =>
            {
                GameObject item = Add("Street Lamp", pole, dark, ProvingGroundBuilder.LampMaterial());
                item.transform.SetPositionAndRotation(place, Quaternion.LookRotation(toRoad));
                AddPost(item, 8f, 0.12f);
                LooseProp post = PropMaker.Breakable(item, Matter.Metal, 130f, 6f, true);
                post.dead = PropMaker.Dark;
                var lamp = new GameObject("Street Light", typeof(Light)).GetComponent<Light>();
                lamp.transform.SetParent(item.transform, false);
                lamp.transform.localPosition = new Vector3(0f, 8.35f, 2.3f);
                lamp.transform.localRotation = Quaternion.LookRotation(Vector3.down + Vector3.forward * 0.12f, Vector3.right);
                lamp.type = LightType.Spot;
                lamp.color = new Color(1f, 0.85f, 0.63f);
                lamp.intensity = 420f;
                lamp.range = 30f;
                lamp.spotAngle = 150f;
                lamp.innerSpotAngle = 60f;
                lamp.shadows = LightShadows.None;
                lamp.cullingMask = ~(1 << ProvingGroundBuilder.GarageLayer);
                lamp.enabled = false;
                lamps.Add(lamp);
                post.lamp = lamp;
            });
        }

        private static void AddPost(GameObject item, float height, float radius)
        {
            var post = item.AddComponent<CapsuleCollider>();
            post.center = new Vector3(0f, height * 0.5f, 0f);
            post.height = height;
            post.radius = radius;
        }

        private static void BuildTrees()
        {
            GameObject[] trees = TreeMaker.Build();
            Transform parent = new GameObject("Trees").transform;
            parent.SetParent(root, false);
            void Plant(Vector3 place, float size, bool street = false)
            {
                var tree = (GameObject)PrefabUtility.InstantiatePrefab(Pick(trees), parent);
                tree.transform.SetPositionAndRotation(place, Quaternion.Euler(0f, Roll(0f, 360f), 0f));
                tree.transform.localScale = Vector3.one * size;
                // Молодое дерево у дороги можно сломать на большой скорости, толстое в парке — нет.
                if (street) PropMaker.Breakable(tree, Matter.Wood, 240f, 15f, true);
                else tree.AddComponent<Solid>().matter = Matter.Wood;
            }
            // На улицах без башен, между фонарями. Напротив старта и на въезде места нет.
            AlongStreets(new[] { 30f, 38f, 46f, 63f, 71f, 79f }, (place, toRoad, number) =>
            {
                bool core = place.x > Xs[3] - 5f && place.x < Xs[9] + 5f && place.z > Zs[South + 1] - 5f && place.z < Zs[South + 5] + 5f;
                Kind beside = Beside(place, toRoad);
                bool green = gardens.Any(g => g.Overlaps(new Rect(place.x - 14f, place.z - 14f, 28f, 28f)));
                if (dice.Next(100) < (beside == Kind.Industry ? 88 : beside == Kind.Suburb ? 18 : green ? 28 : core ? 66 : 36)) return;
                if (UnderTrain(place)) return;
                Plant(place - toRoad * 0.35f, Roll(0.75f, 1f), true);
            });
            foreach (Rect area in gardens)
                for (int n = 0; n < 60 && !squares.Contains(area); n++)
                {
                    var spot = new Vector3(Roll(area.xMin + 2f, area.xMax - 2f), Curb, Roll(area.yMin + 2f, area.yMax - 2f));
                    if (Mathf.Abs(spot.x - area.center.x) < 4f || Mathf.Abs(spot.z - area.center.y) < 4f || Vector2.Distance(new Vector2(spot.x, spot.z), area.center) < 11f) continue;
                    Plant(spot, Roll(0.85f, 1.35f));
                }
            foreach (Vector3 spot in yardTrees) Plant(spot, Roll(0.6f, 1.05f));
            // Полоса деревьев между городом и полигоном.
            for (int n = 0; n < 46; n++)
            {
                var spot = new Vector3(Roll(Xs[0] - 66f, Xs[0] - 40f), -0.05f, Roll(Zs[South] - 20f, Zs[Zs.Length - 1] + 20f));
                if (Mathf.Abs(spot.z - Link.center.y) > 12f) Plant(spot, Roll(0.9f, 1.4f));
            }
        }

        // Всё, что стоит на тротуарах: скамейки, гидранты, урны, кафе, знаки, паркоматы, клумбы. Всё это можно снести.
        private static void BuildThings()
        {
            Transform parent = new GameObject("Street Things").transform;
            parent.SetParent(root, false);
            Material ads = PropMaker.Ads(), jetLook = ProvingGroundBuilder.Transparent("TireSmoke", ProvingGroundBuilder.SmokePath, true);
            Color[] cloths = { new Color(0.62f, 0.05f, 0.05f), new Color(0.03f, 0.22f, 0.42f), new Color(0.75f, 0.68f, 0.5f), new Color(0.03f, 0.28f, 0.16f), new Color(0.85f, 0.45f, 0.05f) };
            Material Cloth(int n) => ProvingGroundBuilder.Paint("Cloth" + n % cloths.Length, cloths[n % cloths.Length], 0.12f);
            Quaternion Face(Vector3 way) => Quaternion.LookRotation(way);
            Vector3 Along(Vector3 toRoad) => Vector3.Cross(Vector3.up, toRoad);

            AlongStreets(new[] { 17f, 26f, 34f, 50f, 58f, 67f, 75f, 84f, 93f }, (place, toRoad, number) =>
            {
                float turn = Face(toRoad).eulerAngles.y;
                Vector3 along = Along(toRoad), wall = place - toRoad * 2.6f;          // у стены дома
                Kind beside = Beside(place, toRoad);
                if (beside == Kind.Suburb || beside == Kind.Industry || beside == Kind.Edge)
                {
                    QuietThing(parent, beside, place, toRoad, along, turn, number);
                    return;
                }
                switch ((number * 7 + number / 9) % 14)
                {
                    case 0:
                        LooseProp hydrant = PropMaker.Model(parent, "fire_hydrant", place + toRoad * 0.3f, turn, Matter.Metal, 70f, 3f);
                        hydrant.jet = Fountain(hydrant.transform, jetLook);
                        break;
                    case 1:
                        PropMaker.Model(parent, "metal_trash_can", place - toRoad * 0.2f, turn, Matter.Tin, 12f, 0f);
                        PropMaker.Model(parent, "trashbag", place - toRoad * 0.25f + along * 0.75f, Roll(0f, 360f), Matter.Soft, 7f, 0f);
                        if (dice.Next(2) == 0) PropMaker.Model(parent, "trashbag", place - toRoad * 0.5f + along * 1.3f, Roll(0f, 360f), Matter.Soft, 7f, 0f);
                        break;
                    case 2: PropMaker.Model(parent, "painted_wooden_bench", place - toRoad * 2.4f, turn, Matter.Wood, 45f, 1.5f); break;
                    case 3: PropMaker.Model(parent, dice.Next(2) == 0 ? "utility_box_01" : "utility_box_02", wall, turn, Matter.Metal, 85f, 4f); break;
                    case 4:
                    case 9:
                        // Летнее кафе: зонты, столики и доска с меню.
                        for (int n = 0; n < 3; n++)
                        {
                            Vector3 spot = place - toRoad * 2.1f + along * (n * 2.5f - 2.5f);
                            PropMaker.Model(parent, "outdoor_table_chair_set_01", spot, turn + 90f, Matter.Metal, 22f, 0f);
                            if (n != 1) PropMaker.Umbrella(parent, spot + along * 1.25f, Cloth(number));
                        }
                        PropMaker.Model(parent, "standing_chalkboard_01", place - toRoad * 0.9f + along * 4.1f, turn, Matter.Wood, 9f, 0f, 0.8f);
                        break;
                    case 5:
                        PropMaker.RoadSign(parent, place + toRoad * 0.3f, Quaternion.LookRotation(-along), dice.Next(PropMaker.SignCount));     // лицом к тем, кто едет по этой стороне
                        break;
                    case 6:
                        for (int n = -2; n <= 2; n++) PropMaker.Bollard(parent, place + toRoad * 0.35f + along * (n * 1.5f));
                        break;
                    case 7:
                        for (int n = 0; n < 2; n++) PropMaker.ParkingMeter(parent, place + toRoad * 0.3f + along * (n * 4.5f), Face(-toRoad));
                        break;
                    case 8:
                    case 12:
                        for (int n = -1; n <= 1; n++) Planter(parent, place - toRoad * 0.1f + along * (n * 2.1f), turn, number + n);
                        break;
                    case 10:
                        for (int n = 0; n < 3; n++) PropMaker.NewsBox(parent, place + toRoad * 0.05f + along * (n * 0.62f), Face(-toRoad), Cloth(number + n));
                        break;
                    case 11:
                        for (int n = 0; n < 4; n++) PropMaker.Model(parent, "wooden_crate_01", wall + along * (n % 3 * 0.9f - 0.9f) + Vector3.up * (n / 3 * 0.33f) + toRoad * 0.2f, turn + n * 4f, Matter.Wood, 9f, 0f);
                        PropMaker.Model(parent, "Barrel_01", wall + along * 2.2f, 0f, Matter.Tin, 20f, 0.5f);
                        break;
                    case 13:
                        PropMaker.Model(parent, "CoffeeCart_01", place - toRoad * 1.5f, turn, Matter.Wood, 80f, 2f);
                        PropMaker.Model(parent, "WetFloorSign_01", place - toRoad * 0.4f + along * 1.8f, turn, Matter.Plastic, 2f, 0f);
                        PropMaker.Umbrella(parent, place - toRoad * 1.5f - along * 1.7f, Cloth(number + 2));
                        break;
                }
            });

            // Столы для пикника, клумбы и скамейки в парке.
            foreach (Rect area in gardens.Where(g => !squares.Contains(g)))
            {
                for (int n = 0; n < 8; n++)
                {
                    float angle = n * 45f + 22f;
                    Vector3 spot = new Vector3(area.center.x, Curb + 0.04f, area.center.y) + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * 8.2f;
                    if (n % 2 == 0) PropMaker.Model(parent, "painted_wooden_bench", spot, angle + 180f, Matter.Wood, 45f, 1.5f);
                    else Planter(parent, spot, angle, n);
                }
                for (int n = 0; n < 7; n++)
                    PropMaker.Model(parent, "wooden_picnic_table", new Vector3(Roll(area.xMin + 6f, area.center.x - 6f), Curb + 0.01f, Roll(area.yMin + 6f, area.yMax - 6f)) + Vector3.right * (n % 2 * area.width * 0.5f), Roll(0f, 360f), Matter.Wood, 60f, 2f);
            }

            YardThings(parent);
            BuildAds(parent);
        }

        // Клумба с зеленью.
        private static void Planter(Transform parent, Vector3 place, float turn, int number)
        {
            LooseProp prop = PropMaker.Model(parent, number % 2 == 0 ? "planter_box_01" : "planter_box_02", place, turn, Matter.Wood, 40f, 1.2f, 1.25f);
            GameObject green = PropMaker.Shape(prop.transform, "Green", Bush(number % 3), place + Vector3.up * 0.38f, prop.transform.rotation, LeafMaterial(number));
            green.layer = GameOptions.DetailLayer;
        }

        private static readonly Color[] LeafTints = { new Color(0.72f, 1f, 0.5f), new Color(1.5f, 0.5f, 0.75f), new Color(0.9f, 1.05f, 0.45f), new Color(1.6f, 0.95f, 0.35f) };

        private static Material LeafMaterial(int number)
        {
            int kind = (number % LeafTints.Length + LeafTints.Length) % LeafTints.Length;
            Material leaves = ProvingGroundBuilder.Paint("Bush" + kind, LeafTints[kind], 0.12f);
            leaves.SetTexture("_BaseMap", Picture("leaves_diff"));
            leaves.SetFloat("_AlphaClip", 1f);
            leaves.SetFloat("_Cutoff", 0.4f);
            leaves.EnableKeyword("_ALPHATEST_ON");
            leaves.SetFloat("_Cull", 0f);
            leaves.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            return leaves;
        }

        private static readonly Dictionary<int, Mesh> bushes = new Dictionary<int, Mesh>();

        // Куст из карточек с листьями, около метра в длину.
        private static Mesh Bush(int kind)
        {
            if (bushes.TryGetValue(kind, out Mesh ready) && ready != null) return ready;
            var mesh = new MeshTools();
            var random = new System.Random(50 + kind);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            for (int n = 0; n < 26; n++)
            {
                Vector3 c = new Vector3(R(-0.5f, 0.5f), R(0.02f, 0.3f), R(-0.16f, 0.16f));
                Quaternion turn = Quaternion.Euler(R(-50f, 50f), R(0f, 360f), R(-40f, 40f));
                Vector3 x = turn * Vector3.right * R(0.14f, 0.24f), y = turn * Vector3.up * R(0.14f, 0.24f);
                mesh.Quad(c - x - y, c - x + y, c + x + y, c + x - y, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            }
            return bushes[kind] = mesh.Save("PlanterBush" + kind);
        }

        // Струя из сбитого гидранта.
        private static ParticleSystem Fountain(Transform parent, Material look)
        {
            var item = new GameObject("Water");
            item.transform.SetParent(parent, false);
            item.transform.localPosition = Vector3.up * 0.1f;
            var water = item.AddComponent<ParticleSystem>();
            water.Stop();
            var main = water.main;
            main.playOnAwake = false;
            main.duration = 14f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 1.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(8f, 11f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
            main.startColor = new Color(0.75f, 0.84f, 0.9f, 0.55f);
            main.gravityModifier = 1.1f;
            main.maxParticles = 420;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = water.emission;
            emission.rateOverTime = 220f;
            var shape = water.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 5f;
            shape.radius = 0.06f;
            var grow = water.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 2.6f));
            item.GetComponent<ParticleSystemRenderer>().sharedMaterial = look;
            return water;
        }

        // Рекламные щиты у окраин и светящиеся вывески на домах.
        private static void BuildAds(Transform parent)
        {
            Material plain = PropMaker.Ads(), lit = PropMaker.Ads("BannersLit", 0f);
            lit.EnableKeyword("_EMISSION");
            lit.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            lit.SetTexture("_EmissionMap", lit.GetTexture("_BaseMap"));
            lit.SetColor("_EmissionColor", Color.black);
            windows.Add(lit);                                  // ночью загораются вместе с окнами
            int number = 0;
            // Щиты по обе стороны дороги к городу.
            for (int n = 0; n < 5; n++)
                PropMaker.Billboard(parent, new Vector3(Link.xMin + 40f + n * 26f, 0f, Link.center.y + (n % 2 == 0 ? 15f : -15f)), Quaternion.Euler(0f, n % 2 == 0 ? 245f : 295f, 0f), number++, lit, true);
            // Экраны на стенах над витринами: по одному на сторону квартала.
            var screens = new MeshTools();
            for (int i = 0; i < Xs.Length - 1; i++)
                for (int j = 0; j < Zs.Length - 1; j++)
                {
                    Kind kind = KindOf(i, j);
                    if (kind == Kind.Park || kind == Kind.Plaza || kind == Kind.Suburb || kind == Kind.Industry) continue;
                    var area = UnityEngine.Rect.MinMaxRect(Xs[i] + Road + Walk, Zs[j] + Road + Walk, Xs[i + 1] - Road - Walk, Zs[j + 1] - Road - Walk);
                    bool core = kind != Kind.Quarter && kind != Kind.OldTown;
                    for (int side = 0; side < 4; side++)
                    {
                        if (!core && (i + j + side) % 2 == 0) continue;
                        float size = core ? 11f : 7f, up = core ? 14.2f : 9f, shift = Roll(0.24f, 0.36f) * (dice.Next(2) == 0 ? 1f : -1f);
                        Vector3 normal = side == 0 ? Vector3.forward : side == 1 ? Vector3.right : side == 2 ? Vector3.back : Vector3.left, right = Vector3.Cross(Vector3.up, normal);
                        Vector3 c = new Vector3(area.center.x, up, area.center.y) + Vector3.Scale(normal, new Vector3(area.width * 0.5f + 0.25f, 0f, area.height * 0.5f + 0.25f)) + right * (shift * (side % 2 == 0 ? area.width : area.height));
                        PropMaker.Box(screens, c, new Vector3(size, size * 0.42f, 0.3f), Quaternion.LookRotation(normal), 0, PropMaker.Banner(number++), 1);
                    }
                }
            Add("City Screens", screens.Save("CityScreens"), PropMaker.Dark, lit);
        }

        private static TrafficLights BuildSignals(City city)
        {
            Material[] Lamps(string axis) => new[] { "Red", "Yellow", "Green" }.Select(color =>
            {
                Material material = ProvingGroundBuilder.Paint($"Signal{axis}{color}", color == "Red" ? new Color(0.12f, 0.02f, 0.02f) : color == "Yellow" ? new Color(0.12f, 0.08f, 0.02f) : new Color(0.02f, 0.1f, 0.06f), 0.6f);
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                material.SetColor("_EmissionColor", Color.black);
                return material;
            }).ToArray();
            var lights = root.gameObject.AddComponent<TrafficLights>();
            lights.alongZ = Lamps("Z");
            lights.alongX = Lamps("X");

            // Столб у тротуара, над дорогой балка со светофором. Смотрит навстречу едущим (по −Z модели).
            var mesh = new MeshTools();
            Box(mesh, new Vector3(0f, 3f, 0f), new Vector3(0.16f, 6f, 0.16f), Quaternion.identity, 0);
            Box(mesh, new Vector3(-2.4f, 5.9f, 0f), new Vector3(4.9f, 0.1f, 0.1f), Quaternion.identity, 0);
            foreach (Vector3 head in new[] { new Vector3(-4.5f, 5.9f, -0.12f), new Vector3(0f, 3.1f, -0.2f) })
            {
                Box(mesh, head, new Vector3(0.36f, 1.05f, 0.22f), Quaternion.identity, 0);
                for (int n = 0; n < 3; n++)
                {
                    Vector3 c = head + new Vector3(0f, 0.33f - n * 0.33f, -0.125f);
                    for (int k = 0; k < 12; k += 2)
                    {
                        Vector3 At(int q) => c + Quaternion.Euler(0f, 0f, -q * 30f) * Vector3.up * 0.125f;
                        mesh.Quad(c, At(k), At(k + 1), At(k + 2), Vector2.zero, Vector2.up, Vector2.one, Vector2.right, n + 1);
                    }
                }
            }
            Mesh pole = mesh.Save("CitySignal");
            Material dark = ProvingGroundBuilder.Metal("CityLampPole", new Color(0.1f, 0.105f, 0.11f), 0.45f);
            for (int i = 0; i < Xs.Length; i++)
                for (int j = 0; j < Zs.Length; j++)
                    for (int way = 0; way < 4; way++)
                    {
                        // Светофор нужен там, откуда к перекрёстку подъезжают; стоит за перекрёстком справа.
                        int fromI = i, fromJ = j;
                        City.Step(ref fromI, ref fromJ, (way + 2) % 4);
                        if (fromI < 0 || fromJ < 0 || fromI >= Xs.Length || fromJ >= Zs.Length) continue;
                        Vector3 along = City.Ways[way], place = new Vector3(Xs[i], Curb, Zs[j]) + along * (city.HasStreet(i, j, way) ? Road + Corner - 1f : Road + 1f) + City.Right(way) * (Road + 1f);
                        Material[] lamp = way % 2 == 0 ? lights.alongZ : lights.alongX;
                        GameObject item = Add("Signal", pole, dark, lamp[0], lamp[1], lamp[2]);
                        item.transform.SetPositionAndRotation(place, Quaternion.LookRotation(along));
                        AddPost(item, 6f, 0.12f);
                        PropMaker.Breakable(item, Matter.Metal, 150f, 7f, true).dead = PropMaker.Dark;
                    }
            return lights;
        }

        // --- Гоночный круг ---

        private static TrackPath BuildCircuit(string name, Vector2Int[] Turns)
        {
            const float radius = 14f, spacing = 4f;
            var dense = new List<Vector3>();
            for (int n = 0; n < Turns.Length; n++)
            {
                Vector3 Spot(int k) { Vector2Int t = Turns[(k + Turns.Length) % Turns.Length]; return new Vector3(Xs[t.x], 0.02f, Zs[t.y]); }
                Vector3 corner = Spot(n), back = (Spot(n - 1) - corner).normalized, on = (Spot(n + 1) - corner).normalized;
                Vector3 center = corner + (back + on) * radius;
                for (int k = 0; k <= 24; k++)
                    dense.Add(center + Vector3.Slerp(-on, -back, k / 24f) * radius);
            }
            var path = new GameObject(name + " Path").AddComponent<TrackPath>();
            path.transform.SetParent(root, false);
            path.points = ProvingGroundBuilder.Resample(dense, spacing);
            path.spacing = spacing;
            path.width = 13.4f;
            return path;
        }

        // Бетонные блоки поперёк боковых улиц и стрелки в поворотах. Видны только во время заезда.
        private static GameObject BuildBarriers(City city, string name, Vector2Int[] Turns, Vector3 StartLine)
        {
            Transform parent = new GameObject(name + " Race Barriers").transform;
            parent.SetParent(root, false);
            Material red = ProvingGroundBuilder.Paint("KerbRed", new Color(0.62f, 0.05f, 0.04f)), white = ProvingGroundBuilder.Paint("KerbWhite", new Color(0.8f, 0.8f, 0.78f));
            var boards = new MeshTools();

            // Какие стороны перекрёстка занимает круг.
            var used = new Dictionary<Vector2Int, HashSet<int>>();
            for (int n = 0; n < Turns.Length; n++)
            {
                Vector2Int a = Turns[n], b = Turns[(n + 1) % Turns.Length];
                int way = b.y > a.y ? 0 : b.x > a.x ? 1 : b.y < a.y ? 2 : 3;
                for (Vector2Int at = a; ;)
                {
                    if (!used.ContainsKey(at)) used[at] = new HashSet<int>();
                    if (at != a) used[at].Add((way + 2) % 4);
                    if (at == b) break;
                    used[at].Add(way);
                    int i = at.x, j = at.y;
                    City.Step(ref i, ref j, way);
                    at = new Vector2Int(i, j);
                }
            }
            foreach (KeyValuePair<Vector2Int, HashSet<int>> pair in used)
                for (int way = 0; way < 4; way++)
                {
                    if (pair.Value.Contains(way)) continue;
                    Vector3 along = City.Ways[way], side = City.Right(way), node = city.Node(pair.Key.x, pair.Key.y), middle = node + along * (Road + 1.4f);
                    bool street = city.HasStreet(pair.Key.x, pair.Key.y, way) || pair.Key.x == 0 && way == 3 && Mathf.Abs(node.z - Link.center.y) < 1f
                        || Mathf.Abs(node.x - GateX) < 1f && (pair.Key.y == 0 && way == 2 || pair.Key.y == Zs.Length - 1 && way == 0);
                    for (float across = -Road - 0.6f; street && across <= Road + 0.7f; across += 1.66f)
                        GarageBuilder.Prop(parent, "concrete_road_barrier", middle + side * across + Vector3.up * 0.01f, Quaternion.LookRotation(along).eulerAngles.y, "_lite");
                    // Одна сплошная стенка вместо отдельных блоков: машину не ловит на стыках.
                    var wall = new GameObject("Barrier").AddComponent<BoxCollider>();
                    wall.transform.SetParent(parent, false);
                    wall.transform.SetPositionAndRotation(middle, Quaternion.LookRotation(along));
                    wall.center = new Vector3(0f, 0.9f, 0f);
                    wall.size = new Vector3(Road * 2f + 4f, 1.8f, 0.6f);

                    // Щит со стрелками там, куда машина смотрит перед поворотом.
                    int turn = System.Array.IndexOf(Turns, pair.Key);
                    if (turn < 0) continue;
                    Vector2Int before = Turns[(turn + Turns.Length - 1) % Turns.Length], after = Turns[(turn + 1) % Turns.Length];
                    Vector3 came = (node - city.Node(before.x, before.y)).normalized, goes = (city.Node(after.x, after.y) - node).normalized;
                    if (Vector3.Dot(came, along) < 0.9f) continue;
                    float hand = Vector3.Dot(goes, side) > 0f ? 1f : -1f;
                    Vector3 board = middle + along * 0.5f + Vector3.up * 1.55f;
                    const float half = 0.55f;
                    for (int k = -5; k < 5; k++)
                    {
                        // Шеврон из двух косых полос.
                        Vector3 At(float x, float y) => board + side * (x * hand) + Vector3.up * y;
                        float x0 = k * 1.2f, tip = 0.55f;
                        int part = (k & 1) == 0 ? 0 : 1;
                        Vector3[] low = { At(x0, -half), At(x0 + tip, 0f), At(x0 + tip + 1.2f, 0f), At(x0 + 1.2f, -half) };
                        Vector3[] high = { At(x0 + tip, 0f), At(x0, half), At(x0 + 1.2f, half), At(x0 + tip + 1.2f, 0f) };
                        foreach (Vector3[] q in new[] { low, high })
                            if (hand > 0f) boards.Quad(q[0], q[1], q[2], q[3], Vector2.zero, Vector2.up, Vector2.one, Vector2.right, part);
                            else boards.Quad(q[3], q[2], q[1], q[0], Vector2.zero, Vector2.up, Vector2.one, Vector2.right, part);
                    }
                }
            // Линия старта и арка над ней.
            var line = new MeshTools();
            for (int x = 0; x < 12; x++)
                for (int z = 0; z < 2; z++)
                    if ((x + z) % 2 == 0) line.Flat(StartLine + new Vector3(-6.05f + x * 1.1f, 0.026f, -1.1f + z * 1.1f), 1.1f, 1.1f);
            Add("City Start Line", line.Save(name + "StartLine"), White).transform.SetParent(parent, true);
            Add("City Arrows", boards.Save(name + "Arrows"), red, white).transform.SetParent(parent, true);
            Material dark = ProvingGroundBuilder.Paint("GantryDark", new Color(0.06f, 0.07f, 0.08f)), orange = ProvingGroundBuilder.Paint("BuildingOrange", new Color(0.85f, 0.3f, 0.05f));
            foreach (float x in new[] { -9f, 9f }) ProvingGroundBuilder.Block(parent, "City Gantry", Steel, StartLine + new Vector3(x, 3.6f, 1f), new Vector3(0.4f, 7.2f, 0.4f));
            ProvingGroundBuilder.Block(parent, "City Gantry Top", dark, StartLine + new Vector3(0f, 6.7f, 1f), new Vector3(18.4f, 1.2f, 0.6f));
            ProvingGroundBuilder.Block(parent, "City Gantry Stripe", orange, StartLine + new Vector3(0f, 6f, 1f), new Vector3(18.4f, 0.16f, 0.64f));
            PropMaker.FinishSign(parent, StartLine + new Vector3(0f, 6.7f, 1f), 1.15f, true);
            parent.gameObject.SetActive(false);
            return parent.gameObject;
        }

        // --- Поток ---

        private static Traffic BuildTraffic(City city, TrafficLights lights, GameSession session)
        {
            var traffic = root.gameObject.AddComponent<Traffic>();
            traffic.city = city;
            traffic.lights = lights;
            traffic.session = session;
            traffic.headlight = CarBuilder.Lamp("TrafficHeadlight", new Color(0.72f, 0.74f, 0.77f));
            Transform parent = new GameObject("Traffic").transform;
            parent.SetParent(root, false);
            string[] models = { "M2", "G63", "M5E34", "M5E34", "G63", "M2", "R34", "M5E34", "P911", "G63", "M2", "Supra" };
            Color[] paints =
            {
                new Color(0.75f, 0.75f, 0.74f), new Color(0.015f, 0.015f, 0.017f), new Color(0.3f, 0.31f, 0.33f), new Color(0.1f, 0.105f, 0.115f), new Color(0.025f, 0.06f, 0.16f),
                new Color(0.33f, 0.02f, 0.02f), new Color(0.03f, 0.09f, 0.06f), new Color(0.42f, 0.38f, 0.31f)
            };
            var cars = new List<TrafficCar>();
            for (int n = 0; n < 72; n++)
            {
                bool taxi = models[n % models.Length] == "M5E34" && n % 2 == 1;
                int paint = (n * 5 + n / 8) % paints.Length;
                Material body = taxi ? CarBuilder.TrafficPaint("Taxi", new Color(0.85f, 0.5f, 0.02f)) : CarBuilder.TrafficPaint(paint.ToString(), paints[paint]);
                cars.Add(CarBuilder.BuildTraffic(parent, models[n % models.Length], body, taxi, traffic.headlight));
            }
            traffic.cars = cars.ToArray();
            return traffic;
        }
    }
}
