using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ApexRacing.EditorTools
{
    // То, ради чего хочется смотреть по сторонам: озёра с лодками, деревни, амбары, цветочные поля, ветряки и воздушные шары.
    public static class RallyScenery
    {
        // Низины в рельефе, которые ниже раллийной дороги: середина, размеры и уровень воды.
        public static readonly (float x, float z, float wide, float tall, float level)[] Lakes =
        {
            (-928f, 1494f, 740f, 860f, 11f), (1468f, 1341f, 260f, 230f, 17f), (-478f, 1160f, 190f, 230f, 14.6f)
        };

        public static bool Wet(float x, float z, float y, float margin = 0f) =>
            Lakes.Any(l => Mathf.Abs(x - l.x) < l.wide * 0.5f && Mathf.Abs(z - l.z) < l.tall * 0.5f && y < l.level + margin);

        private static Rally rally;
        private static Transform root;
        private static System.Random dice;
        private static readonly List<Vector3> taken = new List<Vector3>();     // x, z и радиус: деревья отсюда убираем

        private static float Roll(float a, float b) => a + (float)dice.NextDouble() * (b - a);
        private static float Land(float x, float z) => rally.terrain.SampleHeight(new Vector3(x, 0f, z)) + rally.terrain.transform.position.y;
        private static Vector3 OnLand(Vector3 p) => new Vector3(p.x, Land(p.x, p.z), p.z);
        private static Material Paint(string name, float r, float g, float b, float smooth = 0.15f) => ProvingGroundBuilder.Paint(name, new Color(r, g, b), smooth);

        public static readonly List<Vector3> Ways = new List<Vector3>();     // соединительные дороги: на них тоже ничего не ставим

        private static float FromRoad(Vector3 p)
        {
            Vector3 to = rally.path.Point(rally.path.NearestIndex(p)) - p;
            to.y = 0f;
            float best = to.magnitude;
            foreach (Vector3 q in Ways) best = Mathf.Min(best, new Vector2(q.x - p.x, q.z - p.z).magnitude);
            return best;
        }

        public static void Build(Rally owner)
        {
            rally = owner;
            dice = new System.Random(2027);
            taken.Clear();
            root = new GameObject("Rally Scenery").transform;
            root.SetParent(owner.transform);
            BuildLakes();
            int homes = BuildVillages();
            int farms = BuildFarms(), fields = BuildFields(), mills = BuildTurbines();
            BuildBalloons();
            int cleared = ClearTrees();
            Debug.Log($"[SETUP] Scenery: {Lakes.Length} lakes, {homes} houses, {farms} farms, {fields} flower fields, {mills} turbines, {cleared} trees cleared");
        }

        private static GameObject Thing(string name, Mesh mesh, Vector3 place, Quaternion turn, params Material[] materials)
        {
            var item = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)) { isStatic = true };
            item.transform.SetParent(root);
            item.transform.SetPositionAndRotation(place, turn);
            item.GetComponent<MeshFilter>().sharedMesh = mesh;
            item.GetComponent<MeshRenderer>().sharedMaterials = materials;
            return item;
        }

        // --- Озёра ---

        private static void BuildLakes()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Art/Shaders/Water.shader");
            Material water = ProvingGroundBuilder.GetMaterial("LakeWater", "ApexRacing/Water");
            water.shader = shader;
            water.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/World/aerial_rocks_02_nor_gl_2k.jpg"));
            var hull = new MeshTools();
            BoatMesh(hull);
            Mesh boat = hull.Save("SailBoat");
            Material sail = Paint("SailCloth", 0.92f, 0.9f, 0.84f), wood = Paint("BoatWood", 0.33f, 0.15f, 0.06f, 0.45f);
            Color[] stripes = { new Color(0.75f, 0.05f, 0.04f), new Color(0.03f, 0.2f, 0.5f), new Color(0.95f, 0.6f, 0.05f) };
            for (int n = 0; n < Lakes.Length; n++)
            {
                var (x, z, wide, tall, level) = Lakes[n];
                var plane = new MeshTools();
                plane.Flat(Vector3.zero, wide, tall);
                GameObject lake = Thing("Lake", plane.Save("Lake" + n), new Vector3(x, level, z), Quaternion.identity, water);
                lake.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                lake.AddComponent<Lake>().half = new Vector2(wide, tall) * 0.5f;
                int boats = n == 0 ? 9 : 2;
                for (int i = 0, tries = 0; i < boats && tries < 200; tries++)
                {
                    var p = new Vector3(x + Roll(-0.45f, 0.45f) * wide, level, z + Roll(-0.45f, 0.45f) * tall);
                    if (Land(p.x, p.z) > level - 1.6f) continue;
                    GameObject item = Thing("Boat", boat, p, Quaternion.Euler(0f, Roll(0f, 360f), 0f), wood, sail, ProvingGroundBuilder.Paint("BoatStripe" + i % 3, stripes[i % 3], 0.4f));
                    item.isStatic = false;
                    var sway = item.AddComponent<SceneryMotion>();
                    sway.bob = 0.06f;
                    sway.tilt = 2.5f;
                    sway.pace = 0.16f;
                    i++;
                }
            }
        }

        private static void BoatMesh(MeshTools m)
        {
            // Корпус из трёх поперечных сечений, мачта и два паруса.
            Vector3[] Rib(float z, float half, float low) => new[] { new Vector3(-half, 0.5f, z), new Vector3(-half * 0.6f, low, z), new Vector3(half * 0.6f, low, z), new Vector3(half, 0.5f, z) };
            Vector3[][] ribs = { Rib(-2.2f, 0.75f, -0.25f), Rib(0f, 1f, -0.4f), Rib(1.7f, 0.65f, -0.3f), Rib(2.9f, 0.04f, 0.1f) };
            for (int k = 0; k < 3; k++)
                for (int i = 0; i < 3; i++)
                    m.Quad(ribs[k][i], ribs[k][i + 1], ribs[k + 1][i + 1], ribs[k + 1][i], Vector2.zero, Vector2.right, Vector2.one, Vector2.up, i == 1 ? 0 : 2);
            m.Quad(ribs[0][3], ribs[0][2], ribs[0][1], ribs[0][0], Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            for (int k = 0; k < 3; k++)
                m.Quad(ribs[k][0] + Vector3.down * 0.12f, ribs[k + 1][0] + Vector3.down * 0.12f, ribs[k + 1][3] + Vector3.down * 0.12f, ribs[k][3] + Vector3.down * 0.12f, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            PropMaker.Box(m, new Vector3(0f, 3.4f, 0.5f), new Vector3(0.09f, 6.2f, 0.09f), Quaternion.identity);
            void Sail(Vector3 a, Vector3 b, Vector3 c)
            {
                m.Quad(a, b, b, c, Vector2.zero, Vector2.up, Vector2.up, Vector2.right, 1);
                m.Quad(c, b, b, a, Vector2.zero, Vector2.up, Vector2.up, Vector2.right, 1);
            }
            Sail(new Vector3(0f, 1f, 0.4f), new Vector3(0f, 6.3f, 0.45f), new Vector3(0.45f, 1.05f, -2.3f));
            Sail(new Vector3(0f, 0.9f, 0.62f), new Vector3(0f, 5.4f, 0.55f), new Vector3(0.25f, 0.8f, 2.7f));
        }

        // --- Дома ---

        // Дом с двускатной крышей. Части: 0 стены, 1 крыша, 2 балки и рамы, 3 стёкла, 4 дверь и ставни.
        private static Mesh HouseMesh(int kind)
        {
            var m = new MeshTools();
            float wide = new[] { 8f, 10.5f, 7f }[kind], deep = new[] { 7f, 7.5f, 9f }[kind], wall = new[] { 3.2f, 5.6f, 5.2f }[kind], ridge = new[] { 3.4f, 3.3f, 3.9f }[kind];
            float x = wide * 0.5f, z = deep * 0.5f, top = wall + ridge;
            Vector2 U(float a, float b) => new Vector2(a * 0.33f, b * 0.33f);
            void Wall(Vector3 a, Vector3 b, float w) => m.Quad(a, a + Vector3.up * (wall + 1.2f), b + Vector3.up * (wall + 1.2f), b, U(0, 0), U(0, wall), U(w, wall), U(w, 0));
            Vector3 low = Vector3.down * 1.2f;                    // фундамент уходит в склон
            Wall(new Vector3(-x, 0f, -z) + low, new Vector3(-x, 0f, z) + low, deep);
            Wall(new Vector3(-x, 0f, z) + low, new Vector3(x, 0f, z) + low, wide);
            Wall(new Vector3(x, 0f, z) + low, new Vector3(x, 0f, -z) + low, deep);
            Wall(new Vector3(x, 0f, -z) + low, new Vector3(-x, 0f, -z) + low, wide);
            // Конёк идёт вдоль X, фронтоны слева и справа.
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 a = new Vector3(side * x, wall, -z), b = new Vector3(side * x, wall, z), c = new Vector3(side * x, top, 0f);
                if (side < 0f) m.Quad(a, c, c, b, U(0, 0), U(deep / 2, ridge), U(deep / 2, ridge), U(deep, 0));
                else m.Quad(b, c, c, a, U(0, 0), U(deep / 2, ridge), U(deep / 2, ridge), U(deep, 0));
            }
            float over = 0.6f, slope = ridge / z;
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 eaveA = new Vector3(-x - over, wall - over * slope, side * (z + over)), eaveB = new Vector3(x + over, wall - over * slope, side * (z + over));
                Vector3 topA = new Vector3(-x - over, top, 0f), topB = new Vector3(x + over, top, 0f), thick = Vector3.up * 0.22f;
                float run = Vector3.Distance(eaveA, topA);
                void Slab(Vector3 a, Vector3 b, Vector3 c, Vector3 d) => m.Quad(a, b, c, d, new Vector2(0, 0), new Vector2(0, run * 0.4f), new Vector2(wide * 0.4f, run * 0.4f), new Vector2(wide * 0.4f, 0), 1);
                if (side < 0f) { Slab(eaveA + thick, topA + thick, topB + thick, eaveB + thick); Slab(eaveB, topB, topA, eaveA); Slab(eaveA, eaveA + thick, eaveB + thick, eaveB); }
                else { Slab(eaveB + thick, topB + thick, topA + thick, eaveA + thick); Slab(eaveA, topA, topB, eaveB); Slab(eaveB, eaveB + thick, eaveA + thick, eaveA); }
                foreach (float end in new[] { -1f, 1f })
                    PropMaker.Box(m, new Vector3(end * (x + over), (wall - over * slope + top) * 0.5f + 0.08f, side * (z + over) * 0.5f), new Vector3(0.12f, 0.34f, run + 0.1f), Quaternion.Euler(side * Mathf.Atan(slope) * Mathf.Rad2Deg, 0f, 0f), 2);
            }
            PropMaker.Box(m, new Vector3(x * 0.45f, top - 0.2f, z * 0.3f), new Vector3(0.8f, 2.2f, 0.8f), Quaternion.identity, 2);
            // Углы и пояс между этажами.
            foreach (float a in new[] { -1f, 1f }) foreach (float b in new[] { -1f, 1f }) PropMaker.Box(m, new Vector3(a * x, wall * 0.5f, b * z), new Vector3(0.24f, wall, 0.24f), Quaternion.identity, 2);
            PropMaker.Box(m, new Vector3(0f, 0.15f, 0f), new Vector3(wide + 0.2f, 0.5f, deep + 0.2f), Quaternion.identity, 2);
            if (kind > 0)
            {
                PropMaker.Box(m, new Vector3(0f, 2.9f, 0f), new Vector3(wide + 0.1f, 0.2f, deep + 0.1f), Quaternion.identity, 2);
                // Балкон.
                PropMaker.Box(m, new Vector3(0f, 2.95f, -z - 0.7f), new Vector3(wide * 0.7f, 0.14f, 1.4f), Quaternion.identity, 2);
                PropMaker.Box(m, new Vector3(0f, 3.9f, -z - 1.35f), new Vector3(wide * 0.7f, 0.12f, 0.1f), Quaternion.identity, 2);
                for (int i = 0; i <= 10; i++) PropMaker.Box(m, new Vector3((i / 10f - 0.5f) * wide * 0.68f, 3.42f, -z - 1.35f), new Vector3(0.08f, 0.9f, 0.06f), Quaternion.identity, 2);
            }
            // Окна со ставнями и цветочными ящиками.
            void Window(Vector3 at, float turn)
            {
                Quaternion face = Quaternion.Euler(0f, turn, 0f);
                PropMaker.Box(m, at, Abs(face * new Vector3(1.24f, 1.44f, 0.1f)), Quaternion.identity, 2);
                PropMaker.Box(m, at + face * Vector3.back * 0.03f, Abs(face * new Vector3(1.02f, 1.22f, 0.1f)), Quaternion.identity, 3);
                PropMaker.Box(m, at + face * Vector3.back * 0.06f, Abs(face * new Vector3(0.07f, 1.22f, 0.1f)), Quaternion.identity, 2);
                foreach (float side in new[] { -0.92f, 0.92f }) PropMaker.Box(m, at + face * new Vector3(side, 0f, -0.04f), Abs(face * new Vector3(0.5f, 1.44f, 0.08f)), Quaternion.identity, 4);
                PropMaker.Box(m, at + face * new Vector3(0f, -0.86f, -0.16f), Abs(face * new Vector3(1.3f, 0.26f, 0.3f)), Quaternion.identity, 4);
            }
            int across = kind == 1 ? 3 : 2, floors = kind == 0 ? 1 : 2;
            for (int floor = 0; floor < floors; floor++)
            {
                float y = 1.65f + floor * 2.75f;
                for (int i = 0; i < across; i++)
                {
                    float at = ((i + 0.5f) / across - 0.5f) * wide * 0.92f;
                    if (!(floor == 0 && i == 0)) Window(new Vector3(at, y, -z - 0.02f), 0f);
                    Window(new Vector3(at, y, z + 0.02f), 180f);
                }
                foreach (float at in new[] { -0.24f, 0.24f }) { Window(new Vector3(-x - 0.02f, y, at * deep), 90f); Window(new Vector3(x + 0.02f, y, at * deep), 270f); }
            }
            float door = (0.5f / across - 0.5f) * wide * 0.92f;
            PropMaker.Box(m, new Vector3(door, 1.2f, -z - 0.03f), new Vector3(1.3f, 2.3f, 0.12f), Quaternion.identity, 2);
            PropMaker.Box(m, new Vector3(door, 1.15f, -z - 0.07f), new Vector3(1.05f, 2.1f, 0.12f), Quaternion.identity, 4);
            PropMaker.Box(m, new Vector3(door, 0.05f, -z - 0.6f), new Vector3(1.8f, 0.3f, 1.1f), Quaternion.identity, 2);
            return m.Save("House" + kind);
        }

        private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        private static Mesh[] houses;
        private static Material[][] houseLooks;

        private static void PrepareHouses()
        {
            houses = Enumerable.Range(0, 3).Select(HouseMesh).ToArray();
            Material Plaster(string name, float r, float g, float b)
            {
                Material wall = Paint(name, r, g, b, 0.1f);
                wall.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/painted_concrete_nor_gl_2k.jpg"));
                wall.EnableKeyword("_NORMALMAP");
                return wall;
            }
            Material Roof(string name, float r, float g, float b)
            {
                Material roof = Paint(name, r, g, b, 0.2f);
                roof.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/corrugated_iron_nor_gl_2k.jpg"));
                roof.SetFloat("_BumpScale", 1.4f);
                roof.EnableKeyword("_NORMALMAP");
                return roof;
            }
            Material white = Plaster("HouseWhite", 0.86f, 0.82f, 0.74f), ochre = Plaster("HouseOchre", 0.85f, 0.52f, 0.16f), red = Plaster("HouseRed", 0.5f, 0.09f, 0.05f), blue = Plaster("HouseBlue", 0.22f, 0.42f, 0.55f), rose = Plaster("HouseRose", 0.8f, 0.42f, 0.33f);
            Material tile = Roof("RoofTile", 0.55f, 0.14f, 0.06f), slate = Roof("RoofSlate", 0.10f, 0.12f, 0.15f), brown = Roof("RoofBrown", 0.26f, 0.12f, 0.06f);
            Material timber = Paint("HouseTimber", 0.17f, 0.085f, 0.04f), pale = Paint("HouseTrim", 0.8f, 0.78f, 0.72f), glass = Paint("HouseGlass", 0.03f, 0.05f, 0.07f, 0.92f);
            Material green = Paint("ShutterGreen", 0.04f, 0.24f, 0.12f, 0.3f), navy = Paint("ShutterBlue", 0.03f, 0.15f, 0.34f, 0.3f), wine = Paint("ShutterRed", 0.42f, 0.03f, 0.03f, 0.3f);
            houseLooks = new[]
            {
                new[] { white, tile, timber, glass, green }, new[] { ochre, tile, timber, glass, navy }, new[] { red, slate, pale, glass, navy }, new[] { blue, brown, pale, glass, wine },
                new[] { rose, slate, timber, glass, green }, new[] { white, brown, timber, glass, wine }
            };
        }

        // Ровное сухое место: на площадке нужного размера земля почти не меняется.
        private static bool Level(Vector3 p, float reach, float allowed, out float lowest)
        {
            float low = float.MaxValue, high = float.MinValue;
            for (int i = 0; i < 9; i++)
            {
                float y = Land(p.x + (i % 3 - 1) * reach, p.z + (i / 3 - 1) * reach);
                low = Mathf.Min(low, y);
                high = Mathf.Max(high, y);
            }
            lowest = low;
            return high - low < allowed && !Wet(p.x, p.z, low, 1.2f);
        }

        private static bool Free(Vector3 p, float reach) => taken.TrueForAll(t => new Vector2(t.x - p.x, t.y - p.z).magnitude > t.z + reach);

        private static void House(Vector3 p, Quaternion turn, float ground)
        {
            int kind = dice.Next(3);
            GameObject item = Thing("House", houses[kind], new Vector3(p.x, ground + 0.35f, p.z), turn, houseLooks[dice.Next(houseLooks.Length)]);
            var box = item.AddComponent<BoxCollider>();
            Bounds shape = houses[kind].bounds;
            box.center = new Vector3(0f, shape.center.y, 0f);
            box.size = new Vector3(shape.size.x - 1.2f, shape.size.y, shape.size.z - 2.4f);
            Fade(item, 0.012f);
            taken.Add(new Vector3(p.x, p.z, 7f));
        }

        // Вдали мелочь не рисуем.
        private static void Fade(GameObject item, float until)
        {
            var group = item.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(until, new Renderer[] { item.GetComponent<MeshRenderer>() }) });
            group.RecalculateBounds();
        }

        private static int BuildVillages()
        {
            PrepareHouses();
            TrackPath path = rally.path;
            int count = path.points.Length, built = 0;
            var spots = new List<(int i, Vector3 p, Quaternion turn, float ground)>();
            for (int i = 0; i < count; i += 3)
                foreach (float side in new[] { -1f, 1f })
                    foreach (float away in new[] { 19f, 38f, 58f })
                    {
                        Vector3 p = path.Point(i) + path.Side(i) * (side * away);
                        if (FromRoad(p) < 15f || !Level(p, 4.5f, 2.2f, out float ground)) continue;
                        spots.Add((i, p, Quaternion.LookRotation(Vector3.ProjectOnPlane(path.Side(i) * side, Vector3.up)), ground));   // дверь (−Z) смотрит на дорогу
                    }
            var centers = new List<int>();
            for (int n = 0; n < 4; n++)
            {
                int best = -1, most = 11;
                for (int c = 60; c < count - 30; c += 15)
                {
                    if (centers.Any(o => Mathf.Min(Mathf.Abs(o - c), count - Mathf.Abs(o - c)) < 250)) continue;
                    int here = spots.Count(s => Mathf.Abs(s.i - c) <= 26);
                    if (here > most) { most = here; best = c; }
                }
                if (best < 0) break;
                centers.Add(best);
                int homes = 0;
                foreach (var spot in spots.Where(s => Mathf.Abs(s.i - best) <= 26).OrderBy(s => dice.Next()))
                {
                    if (homes >= 11 || !Free(spot.p, 9f)) continue;
                    House(spot.p, spot.turn * Quaternion.Euler(0f, Roll(-12f, 12f), 0f), spot.ground);
                    homes++;
                }
                built += homes;
                foreach (int at in new[] { best - 22, best - 8, best + 8, best + 22 }) Bunting(at);
            }
            foreach (int at in new[] { 9, 15, 21 }) Bunting(at);     // за стартовой аркой: перед ней закрывали бы вывеску
            return built;
        }

        // Гирлянда флажков над дорогой между двумя столбами.
        private static Mesh bunting;
        private static void Bunting(int index)
        {
            if (bunting == null)
            {
                var m = new MeshTools();
                foreach (float x in new[] { -7.6f, 7.6f }) PropMaker.Box(m, new Vector3(x, 2.6f, 0f), new Vector3(0.12f, 6.4f, 0.12f), Quaternion.identity);
                const int flags = 26;
                Vector3 At(float t) => new Vector3(Mathf.Lerp(-7.6f, 7.6f, t), 5.7f - Mathf.Sin(t * Mathf.PI) * 0.7f, 0f);
                for (int i = 0; i < flags; i++)
                {
                    Vector3 a = At(i / (float)flags), b = At((i + 0.86f) / flags), tip = (a + b) * 0.5f + Vector3.down * 0.55f;
                    m.Quad(a, b, tip, tip, Vector2.zero, Vector2.right, Vector2.one, Vector2.one, 1 + i % 3);
                    m.Quad(tip, tip, b, a, Vector2.zero, Vector2.right, Vector2.one, Vector2.one, 1 + i % 3);
                }
                bunting = m.Save("Bunting");
            }
            TrackPath path = rally.path;
            int at = (index + path.points.Length) % path.points.Length;
            Vector3 along = Vector3.ProjectOnPlane(path.Direction(at), Vector3.up);
            GameObject item = Thing("Bunting", bunting, path.Point(at), Quaternion.LookRotation(along), PropMaker.Steel, Paint("PennantRed", 0.85f, 0.04f, 0.03f), Paint("PennantYellow", 1f, 0.66f, 0.03f), Paint("PennantBlue", 0.02f, 0.25f, 0.75f));
            item.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            Fade(item, 0.02f);
        }

        // --- Фермы ---

        private static int BuildFarms()
        {
            var m = new MeshTools();
            float x = 6f, z = 9f, wall = 4.2f, bend = 6.6f, top = 8.4f;
            // Амбар с ломаной крышей: сечение вытянуто вдоль Z.
            Vector2[] line = { new Vector2(-x, -1.2f), new Vector2(-x, wall), new Vector2(-x * 0.62f, bend), new Vector2(0f, top), new Vector2(x * 0.62f, bend), new Vector2(x, wall), new Vector2(x, -1.2f) };
            for (int i = 0; i < line.Length - 1; i++)
            {
                bool roof = i > 0 && i < 5;
                float grow = roof ? 0.5f : 0f, run = Vector2.Distance(line[i], line[i + 1]);
                Vector3 a = new Vector3(line[i].x, line[i].y, -z - grow), b = new Vector3(line[i].x, line[i].y, z + grow), c = new Vector3(line[i + 1].x, line[i + 1].y, z + grow), d = new Vector3(line[i + 1].x, line[i + 1].y, -z - grow);
                Vector2 ua = new Vector2(0, 0), ub = new Vector2(z * 0.8f, 0), uc = new Vector2(z * 0.8f, run * 0.4f), ud = new Vector2(0, run * 0.4f);
                m.Quad(b, c, d, a, ub, uc, ud, ua, roof ? 1 : 0);
                if (roof) m.Quad(a, d, c, b, ua, ud, uc, ub, 1);
            }
            foreach (float end in new[] { -1f, 1f })
            {
                Vector3 P(int i) => new Vector3(line[i].x, line[i].y, end * z);
                Vector2 V(int i) => new Vector2(line[i].x, line[i].y) * 0.4f;
                void Face(int a, int b, int c, int d) { if (end < 0f) m.Quad(P(a), P(b), P(c), P(d), V(a), V(b), V(c), V(d)); else m.Quad(P(d), P(c), P(b), P(a), V(d), V(c), V(b), V(a)); }
                Face(0, 1, 5, 6); Face(1, 2, 4, 5); Face(2, 3, 3, 4);
                float f = end * (z + 0.04f);
                foreach (float s in new[] { -1f, 1f }) PropMaker.Box(m, new Vector3(s * 2.1f, 1.7f, f), new Vector3(0.2f, 3.6f, 0.12f), Quaternion.identity, 2);
                PropMaker.Box(m, new Vector3(0f, 3.5f, f), new Vector3(4.4f, 0.2f, 0.12f), Quaternion.identity, 2);
                foreach (float s in new[] { -1f, 1f }) PropMaker.Box(m, new Vector3(0f, 1.7f, f), new Vector3(0.16f, 5.3f, 0.1f), Quaternion.Euler(0f, 0f, s * 50f), 2);
                PropMaker.Box(m, new Vector3(0f, 5.8f, f), new Vector3(1.5f, 1.5f, 0.1f), Quaternion.identity, 2);
                PropMaker.Box(m, new Vector3(0f, 5.8f, f + end * 0.03f), new Vector3(1.2f, 1.2f, 0.1f), Quaternion.identity, 3);
            }
            Mesh barn = m.Save("Barn");
            var s_ = new MeshTools();
            PropMaker.Lathe(s_, Vector3.down, new[] { 2.1f, 2.1f, 1.7f, 0.9f, 0.05f }, new[] { 0f, 11f, 12.2f, 13f, 13.3f }, new[] { 0, 1, 1, 1 }, 20);
            Mesh silo = s_.Save("Silo");
            Material planks = new Material(PropMaker.Planks);
            Material red = ProvingGroundBuilder.GetMaterial("BarnRed", "Universal Render Pipeline/Lit");
            red.CopyPropertiesFromMaterial(planks);
            red.SetColor("_BaseColor", new Color(0.95f, 0.13f, 0.07f));
            Object.DestroyImmediate(planks);
            Material[] look = { red, houseLooks[2][1], houseLooks[2][2], houseLooks[0][3] };
            TrackPath path = rally.path;
            int count = path.points.Length, built = 0;
            for (int i = 90; i < count - 40 && built < 8; i += 12)
            {
                float side = dice.Next(2) == 0 ? 1f : -1f;
                Vector3 p = path.Point(i) + path.Side(i) * (side * Roll(26f, 48f));
                if (FromRoad(p) < 22f || !Free(p, 45f) || !Level(p, 8f, 3f, out float ground)) continue;
                Quaternion turn = Quaternion.LookRotation(Vector3.ProjectOnPlane(path.Side(i), Vector3.up)) * Quaternion.Euler(0f, Roll(-25f, 25f), 0f);
                GameObject item = Thing("Barn", barn, new Vector3(p.x, ground + 0.3f, p.z), turn, look);
                var box = item.AddComponent<BoxCollider>();
                box.center = Vector3.up * 3.6f;
                box.size = new Vector3(x * 2f, 9f, z * 2f);
                Fade(item, 0.012f);
                Vector3 q = OnLand(p + turn * new Vector3(9.5f, 0f, 3f));
                if (FromRoad(q) > 12f)
                {
                    GameObject tower = Thing("Silo", silo, q, Quaternion.identity, PropMaker.Steel, PropMaker.Steel);
                    var can = tower.AddComponent<CapsuleCollider>();
                    can.radius = 2.1f;
                    can.height = 14f;
                    can.center = Vector3.up * 6f;
                    Fade(tower, 0.012f);
                }
                for (int k = 0; k < 7; k++)
                {
                    Vector3 hay = OnLand(p + turn * new Vector3(Roll(-14f, 14f), 0f, Roll(11f, 17f)));
                    if (FromRoad(hay) > 9f) PropMaker.Hay(root, hay, Roll(0f, 360f), true);
                }
                taken.Add(new Vector3(p.x, p.z, 14f));
                built++;
                i += 110;
            }
            return built;
        }

        // --- Цветочные поля: ровные ряды, каждое поле своего цвета ---

        private static int BuildFields()
        {
            var picture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/World/flowers.png");
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Art/Shaders/Grass.shader");
            // Какая четверть картинки и во что красим.
            var kinds = new[] { ("FieldLavender", new Color(0.85f, 0.42f, 1.35f)), ("FieldRape", new Color(1.35f, 1.1f, 0.18f)), ("FieldPoppy", new Color(1.4f, 0.22f, 0.14f)), ("FieldPink", new Color(1.3f, 0.5f, 0.85f)) };
            TrackPath path = rally.path;
            int count = path.points.Length, built = 0;
            for (int i = 40; i < count - 20 && built < 16; i += 9)
            {
                float side = dice.Next(2) == 0 ? 1f : -1f, wide = Roll(34f, 60f), deep = Roll(26f, 44f);
                Vector3 across = Vector3.ProjectOnPlane(path.Side(i) * side, Vector3.up).normalized, along = Vector3.Cross(Vector3.up, across);
                Vector3 p = path.Point(i) + across * (9f + deep * 0.5f);
                float reach = Mathf.Max(wide, deep) * 0.5f;
                if (!Free(p, reach * 0.85f) || !Level(p, reach * 0.75f, 11f, out float low) || Wet(p.x, p.z, low, 1.5f)) continue;
                var mesh = new MeshTools();
                int kind = built % kinds.Length, rows = Mathf.RoundToInt(deep / 1.3f), length = Mathf.RoundToInt(wide / 1.5f), cards = 0;
                Vector3 zero = OnLand(p);
                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < length; c++)
                    {
                        Vector3 At(float t) => OnLand(p + across * ((r + 0.5f) / rows - 0.5f) * deep + along * ((c + t) / length - 0.5f) * wide) - zero;
                        Vector3 a = At(0f), b = At(1.12f);
                        if (FromRoad(a + zero) < 7.4f || FromRoad(b + zero) < 7.4f) continue;
                        float u = (r * 7 + c) % 4 / 4f, tall = Roll(0.62f, 0.85f);
                        Vector3 up = Vector3.up * tall + across * Roll(-0.15f, 0.15f), down = Vector3.down * 0.05f;
                        mesh.Quad(a + down, a + up, b + up, b + down, new Vector2(u + 0.002f, 0f), new Vector2(u + 0.002f, 1f), new Vector2(u + 0.248f, 1f), new Vector2(u + 0.248f, 0f));
                        // Поперечная карточка: сбоку ряд не превращается в нитку.
                        Vector3 middle = (a + b) * 0.5f, half = across * 0.5f;
                        mesh.Quad(middle - half + down, middle - half + up, middle + half + up, middle + half + down, new Vector2(u + 0.002f, 0f), new Vector2(u + 0.002f, 1f), new Vector2(u + 0.248f, 1f), new Vector2(u + 0.248f, 0f));
                        cards += 2;
                    }
                if (cards < 300) continue;
                Material flowers = ProvingGroundBuilder.GetMaterial(kinds[kind].Item1, "ApexRacing/Grass");
                flowers.shader = shader;
                flowers.SetTexture("_BaseMap", picture);
                flowers.SetColor("_BaseColor", kinds[kind].Item2);
                flowers.SetColor("_DryColor", kinds[kind].Item2 * 0.9f);
                GameObject item = Thing("Flower Field", mesh.Save("FlowerField" + built), zero, Quaternion.identity, flowers);
                item.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                Fade(item, 0.05f);
                taken.Add(new Vector3(p.x, p.z, reach * 0.95f));
                built++;
                i += 45;
            }
            return built;
        }

        // --- Ветряки на холмах ---

        private static int BuildTurbines()
        {
            var m = new MeshTools();
            PropMaker.Lathe(m, Vector3.down * 2f, new[] { 1.9f, 1.5f, 1.05f }, new[] { 0f, 24f, 58f }, new[] { 0, 0 }, 16);
            PropMaker.Box(m, new Vector3(0f, 56.6f, 1.2f), new Vector3(2.5f, 2.5f, 7f), Quaternion.identity);
            Mesh tower = m.Save("TurbineTower");
            var b = new MeshTools();
            for (int k = 0; k < 3; k++)
            {
                Quaternion turn = Quaternion.Euler(0f, 0f, k * 120f);
                Vector3 P(float x, float y, float z) => turn * new Vector3(x, y, z);
                Vector2 o = Vector2.zero;
                // Лопасть: широкая у основания, сужается к концу, концы красные.
                (float y, float half)[] cut = { (0.6f, 0.45f), (5f, 1.35f), (25f, 0.55f), (29f, 0.25f) };
                for (int i = 0; i < 3; i++)
                    foreach (float face in new[] { -0.14f, 0.14f })
                    {
                        Vector3 a = P(-cut[i].half, cut[i].y, face), c = P(-cut[i + 1].half, cut[i + 1].y, face), d = P(cut[i + 1].half, cut[i + 1].y, face), e = P(cut[i].half, cut[i].y, face);
                        if (face < 0f) b.Quad(a, c, d, e, o, o, o, o, i == 2 ? 1 : 0);
                        else b.Quad(e, d, c, a, o, o, o, o, i == 2 ? 1 : 0);
                    }
            }
            PropMaker.Box(b, Vector3.zero, new Vector3(1.8f, 1.8f, 1.6f), Quaternion.identity);
            Mesh blades = b.Save("TurbineBlades");
            Material white = Paint("TurbineWhite", 0.85f, 0.86f, 0.87f, 0.45f), red = PropMaker.Red;
            var hills = new List<Vector3>();
            for (int tries = 0; tries < 2500; tries++)
            {
                Vector3 p = OnLand(new Vector3(Roll(-1250f, 1650f), 0f, Roll(600f, 2100f)));
                float away = FromRoad(p);
                if (away > 90f && away < 420f && !Wet(p.x, p.z, p.y, 3f)) hills.Add(p);
            }
            int built = 0;
            var chosen = new List<Vector3>();
            foreach (Vector3 p in hills.OrderByDescending(h => h.y))
            {
                if (built >= 8 || chosen.Any(c => (c - p).magnitude < 260f)) continue;
                chosen.Add(p);
                Quaternion turn = Quaternion.Euler(0f, 205f + Roll(-8f, 8f), 0f);
                GameObject pole = Thing("Turbine", tower, p, turn, white);
                var shape = pole.AddComponent<CapsuleCollider>();
                shape.radius = 1.9f;
                shape.height = 40f;
                shape.center = Vector3.up * 18f;
                GameObject rotor = Thing("Rotor", blades, p + turn * new Vector3(0f, 56.6f, -3.2f), turn, white, red);
                rotor.isStatic = false;
                var spin = rotor.AddComponent<SceneryMotion>();
                spin.axis = Vector3.forward;
                spin.turn = Roll(48f, 66f);
                taken.Add(new Vector3(p.x, p.z, 6f));
                built++;
            }
            return built;
        }

        // --- Воздушные шары ---

        private static void BuildBalloons()
        {
            const int gores = 16, rings = 14;
            var m = new MeshTools();
            Vector3 On(int g, int r)
            {
                float t = r / (float)rings, angle = g * Mathf.PI * 2f / gores;             // t: 0 — горловина, 1 — макушка
                float radius = 8.2f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.72f) * 0.985f + 0.03f), 0.82f);
                if (r == 0) radius = 1.5f;
                return new Vector3(Mathf.Cos(angle) * radius, 4.2f + t * 18.5f, Mathf.Sin(angle) * radius);
            }
            for (int g = 0; g < gores; g++)
                for (int r = 0; r < rings; r++)
                {
                    int part = r == 6 || r == 7 ? 2 : g % 2;                                  // полосы и пояс
                    m.Quad(On(g, r), On(g, r + 1), On(g + 1, r + 1), On(g + 1, r), Vector2.zero, Vector2.up, Vector2.one, Vector2.right, part);
                    if (r < 2) m.Quad(On(g + 1, r), On(g + 1, r + 1), On(g, r + 1), On(g, r), Vector2.zero, Vector2.up, Vector2.one, Vector2.right, part);
                }
            PropMaker.Box(m, new Vector3(0f, 0.6f, 0f), new Vector3(1.7f, 1.2f, 1.7f), Quaternion.identity, 3);
            foreach (float x in new[] { -0.8f, 0.8f }) foreach (float z in new[] { -0.8f, 0.8f }) PropMaker.Box(m, new Vector3(x * 1.1f, 2.7f, z * 1.1f), new Vector3(0.05f, 3.2f, 0.05f), Quaternion.identity, 3);
            Mesh mesh = m.Save("Balloon");
            Color[] tones = { new Color(0.85f, 0.05f, 0.04f), new Color(1f, 0.62f, 0.02f), new Color(0.02f, 0.2f, 0.72f), new Color(0.9f, 0.88f, 0.82f), new Color(0.03f, 0.5f, 0.3f), new Color(0.5f, 0.06f, 0.5f), new Color(1f, 0.32f, 0.05f), new Color(0.02f, 0.55f, 0.65f) };
            Material Cloth(int n) => ProvingGroundBuilder.Paint("BalloonCloth" + n, tones[n], 0.35f);
            int[][] mixes = { new[] { 0, 1, 3 }, new[] { 2, 3, 1 }, new[] { 4, 1, 3 }, new[] { 5, 6, 1 }, new[] { 7, 3, 6 }, new[] { 6, 1, 0 }, new[] { 0, 3, 2 }, new[] { 2, 7, 3 } };
            TrackPath path = rally.path;
            for (int i = 0; i < 14; i++)
            {
                int at = (int)((i + Roll(0.1f, 0.9f)) / 14f * path.points.Length);
                Vector3 p = path.Point(at) + path.Side(at) * (Roll(70f, 260f) * (i % 2 == 0 ? 1f : -1f));
                p.y = Mathf.Max(Land(p.x, p.z), path.Point(at).y) + Roll(38f, 120f);
                int[] mix = mixes[i % mixes.Length];
                GameObject item = Thing("Balloon", mesh, p, Quaternion.Euler(0f, Roll(0f, 360f), 0f), Cloth(mix[0]), Cloth(mix[1]), Cloth(mix[2]), Paint("Wicker", 0.3f, 0.17f, 0.07f));
                item.isStatic = false;
                var sway = item.AddComponent<SceneryMotion>();
                sway.bob = Roll(1.5f, 3f);
                sway.turn = Roll(-3f, 3f);
                sway.tilt = 1.2f;
                sway.pace = 0.04f;
            }
        }

        // Лес уступает место домам, полям и воде.
        private static int ClearTrees()
        {
            TerrainData data = rally.terrain.terrainData;
            Vector3 corner = rally.terrain.transform.position, size = data.size;
            TreeInstance[] all = data.treeInstances;
            TreeInstance[] left = all.Where(tree =>
            {
                Vector3 p = corner + Vector3.Scale(tree.position, size);
                return !Wet(p.x, p.z, p.y, 0.25f) && Free(p, 1.5f);
            }).ToArray();
            data.SetTreeInstances(left, false);

            // Трава на дне озера не нужна.
            int cells = data.detailResolution;
            for (int layer = 0; layer < data.detailPrototypes.Length; layer++)
            {
                int[,] map = data.GetDetailLayer(0, 0, cells, cells, layer);
                foreach (var (x, z, wide, tall, level) in Lakes)
                {
                    int x0 = (int)((x - wide / 2 - corner.x) / size.x * cells), x1 = (int)((x + wide / 2 - corner.x) / size.x * cells);
                    int z0 = (int)((z - tall / 2 - corner.z) / size.z * cells), z1 = (int)((z + tall / 2 - corner.z) / size.z * cells);
                    for (int c = Mathf.Max(0, z0); c <= Mathf.Min(cells - 1, z1); c++)
                        for (int r = Mathf.Max(0, x0); r <= Mathf.Min(cells - 1, x1); r++)
                            if (map[c, r] > 0 && data.GetInterpolatedHeight((r + 0.5f) / cells, (c + 0.5f) / cells) + corner.y < level + 0.1f) map[c, r] = 0;
                }
                data.SetDetailLayer(0, 0, layer, map);
            }
            return all.Length - left.Length;
        }
    }
}
