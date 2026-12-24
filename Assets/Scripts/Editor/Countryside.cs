using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ApexRacing.EditorTools
{
    // Сельская долина к югу от города: поля, деревня вдоль дороги, церковь, ферма, водокачка, линия электропередачи.
    // Где лежат дорога и поля, решает Tools/World/make_world.py.
    public static class Countryside
    {
        private static Terrain land;
        private static TrackPath road;
        private static TrackPath[] links;
        private static Transform root;
        private static System.Random dice;
        private static readonly List<(Vector3 center, Vector2 size, float angle, float tall)> prints = new List<(Vector3, Vector2, float, float)>();

        private static float Roll(float a, float b) => a + (float)dice.NextDouble() * (b - a);
        private static Vector3 OnLand(Vector3 p) => new Vector3(p.x, land.SampleHeight(p) + land.transform.position.y, p.z);

        public static void Build(Terrain terrain, TrackPath country, TrackPath[] connections)
        {
            land = terrain;
            road = country;
            links = connections;
            dice = new System.Random(31);
            prints.Clear();
            root = new GameObject("Countryside").transform;
            List<WorldBuilder.Field> fields = WorldBuilder.Fields();
            Till(fields);
            int homes = BuildVillage();
            BuildFarm(fields);
            BuildWires();
            BuildHay(fields);
            CityBuilder.SavePrints(prints);
            Debug.Log($"[SETUP] Countryside: {fields.Count} fields, {homes} houses");
        }

        private static float FromRoad(Vector3 p)
        {
            float best = float.MaxValue;
            foreach (TrackPath path in links.Append(road))
            {
                Vector3 to = path.Point(path.NearestIndex(p)) - p;
                to.y = 0f;
                best = Mathf.Min(best, to.magnitude);
            }
            return best;
        }

        private static GameObject Thing(string name, Mesh mesh, Vector3 place, Quaternion turn, params Material[] looks)
        {
            var item = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)) { isStatic = true };
            item.transform.SetParent(root);
            item.transform.SetPositionAndRotation(place, turn);
            item.GetComponent<MeshFilter>().sharedMesh = mesh;
            item.GetComponent<MeshRenderer>().sharedMaterials = looks;
            return item;
        }

        private static void Fade(GameObject item, float until)
        {
            var group = item.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(until, new Renderer[] { item.GetComponent<MeshRenderer>() }) });
            group.RecalculateBounds();
        }

        // --- Поля ---

        // Земля под полем ровная, поэтому хватает сетки в 6 м, приподнятой на ширину ладони.
        private static void Till(List<WorldBuilder.Field> fields)
        {
            Color tint = new Color(0.86f, 0.88f, 0.84f);
            Material[] looks =
            {
                HouseKit.Skin("FieldWheat", "field_wheat", new Color(0.92f, 0.84f, 0.66f), 11f, 11f, 0.02f), HouseKit.Skin("FieldSoil", "field_soil", tint, 9f, 9f, 0.02f, 1.6f),
                HouseKit.Skin("FieldSunflower", "field_sunflower", tint * 0.85f, 15f, 15f, 0.02f), HouseKit.Skin("FieldCabbage", "field_cabbage", tint, 8.4f, 11f, 0.02f)
            };
            for (int n = 0; n < fields.Count; n++)
            {
                WorldBuilder.Field field = fields[n];
                var mesh = new MeshTools();
                int across = Mathf.CeilToInt(field.size.x / 6f), along = Mathf.CeilToInt(field.size.y / 6f);
                Vector3 P(int i, int j)
                {
                    Vector3 p = OnLand(field.World((i / (float)across - 0.5f) * field.size.x, (j / (float)along - 0.5f) * field.size.y));
                    bool rim = i == 0 || j == 0 || i == across || j == along;
                    return p + Vector3.up * (rim ? -0.05f : 0.08f);
                }
                Vector2 U(int i, int j) => new Vector2(i / (float)across * field.size.x, j / (float)along * field.size.y);
                for (int i = 0; i < across; i++)
                    for (int j = 0; j < along; j++)
                        mesh.Quad(P(i, j), P(i, j + 1), P(i + 1, j + 1), P(i + 1, j), U(i, j), U(i, j + 1), U(i + 1, j + 1), U(i + 1, j));
                GameObject item = Thing("Field", mesh.Save("Field" + n), Vector3.zero, Quaternion.identity, looks[field.kind == 4 ? 1 : field.kind]);
                item.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // --- Деревня ---

        private static int BuildVillage()
        {
            GameObject[] trees = TreeMaker.Build();
            int homes = 0;
            // Улица — самый южный прямой кусок кольца.
            int[] street = Enumerable.Range(0, road.points.Length).Where(i => road.Point(i).z < -1262f && road.Point(i).x > 1262f && road.Point(i).x < 1880f && Mathf.Abs(road.Curvature(i)) < 1f / 90f).ToArray();
            float half = road.width * 0.5f;
            var used = new List<Vector3>();
            int church = street.OrderBy(i => Mathf.Abs(road.Point(i).x - 1560f)).First();
            Church(road.Point(church) + Away(church, 1f) * 34f, Quaternion.LookRotation(Away(church, 1f)));
            used.Add(road.Point(church) + Away(church, 1f) * 30f);

            for (int n = 3; n < street.Length - 2; n += 6)
                foreach (float side in new[] { -1f, 1f })
                {
                    int i = street[n];
                    Vector3 way = Away(i, side), p = OnLand(road.Point(i) + way * (half + Roll(11f, 14f)));
                    if (FromRoad(p) < half + 9f || used.Any(u => Vector3.Distance(u, p) < 21f)) continue;
                    if (dice.Next(9) == 0) continue;                                     // пустырь
                    used.Add(p);
                    Quaternion turn = Quaternion.LookRotation(way) * Quaternion.Euler(0f, Roll(-5f, 5f), 0f);
                    float low = Lowest(p, turn, 4f, 5f);
                    var pile = new Pile();
                    var kit = new HouseKit(pile, Vector3.zero, Quaternion.identity);
                    Vector2 size = kit.Izba(dice);
                    Home("Izba" + homes, pile, new Vector3(p.x, low + 0.45f, p.z), turn, size, 6f);

                    // Двор: сарай, забор по фронту, яблони.
                    Vector3 back = p + turn * new Vector3(Roll(-4f, 4f), 0f, Roll(13f, 16f));
                    if (dice.Next(3) > 0)
                    {
                        var shed = new Pile();
                        Vector2 area = new HouseKit(shed, Vector3.zero, Quaternion.identity).Shed(dice);
                        Home("Shed" + homes, shed, new Vector3(back.x, Lowest(back, turn, 2f, 2f) + 0.3f, back.z), turn, area, 3f);
                    }
                    for (float x = -10f; x <= 10f; x += 4f)
                    {
                        if (Mathf.Abs(x - 6f) < 2f) continue;                          // калитка
                        Vector3 post = OnLand(road.Point(i) + way * (half + 5.2f) + Vector3.Cross(Vector3.up, way) * x);
                        if (FromRoad(post) > half + 4f) PropMaker.Fence(root, post, Quaternion.LookRotation(way));
                    }
                    for (int k = 0; k < 3; k++)
                    {
                        Vector3 spot = OnLand(p + turn * new Vector3((k % 2 == 0 ? -1f : 1f) * Roll(7f, 10f), 0f, Roll(-3f, 17f)));
                        if (FromRoad(spot) < half + 6f || used.Any(u => u != p && Vector3.Distance(u, spot) < 9f)) continue;
                        var tree = (GameObject)PrefabUtility.InstantiatePrefab(trees[dice.Next(trees.Length)], root);
                        tree.transform.SetPositionAndRotation(spot, Quaternion.Euler(0f, Roll(0f, 360f), 0f));
                        tree.transform.localScale = Vector3.one * Roll(0.5f, 0.85f);
                        tree.AddComponent<Solid>().matter = Matter.Wood;
                    }
                    if (homes % 4 == 1) Well(OnLand(p + turn * new Vector3(-7f, 0f, -4f)));
                    else if (homes % 4 == 3) PropMaker.Model(root, "painted_wooden_bench", OnLand(p + turn * new Vector3(-3f, 0f, -8f)), turn.eulerAngles.y + 180f, Matter.Wood, 45f, 1.5f);
                    homes++;
                }
            WaterTower(OnLand(road.Point(street[street.Length - 8]) + Away(street[street.Length - 8], -1f) * 46f));
            return homes;
        }

        // Наружу от дороги, без наклона.
        private static Vector3 Away(int i, float side) => Vector3.ProjectOnPlane(road.Side(i) * side, Vector3.up).normalized;

        private static float Lowest(Vector3 p, Quaternion turn, float x, float z) =>
            new[] { new Vector3(-x, 0f, -z), new Vector3(x, 0f, -z), new Vector3(-x, 0f, z), new Vector3(x, 0f, z), Vector3.zero }.Average(c => OnLand(p + turn * c).y);

        private static void Home(string name, Pile pile, Vector3 place, Quaternion turn, Vector2 size, float tall)
        {
            GameObject item = Thing(name, pile.mesh.Save(name), place, turn, pile.materials.ToArray());
            var box = item.AddComponent<BoxCollider>();
            box.center = Vector3.up * tall * 0.4f;
            box.size = new Vector3(size.x, tall, size.y);
            item.AddComponent<Solid>().matter = Matter.Wood;
            Fade(item, 0.01f);
            prints.Add((place, size, turn.eulerAngles.y, 12f));
        }

        // Белая церковь с шатровой колокольней и золотыми куполами. Вход смотрит на дорогу.
        private static void Church(Vector3 place, Quaternion turn)
        {
            place = OnLand(place);
            place.y = Lowest(place, turn, 7f, 12f) + 0.4f;
            Material white = ProvingGroundBuilder.Paint("ChurchWall", new Color(0.88f, 0.87f, 0.83f), 0.1f), green = ProvingGroundBuilder.Metal("ChurchRoof", new Color(0.09f, 0.30f, 0.22f), 0.5f);
            Material gold = ProvingGroundBuilder.Metal("ChurchGold", new Color(0.95f, 0.66f, 0.18f), 0.8f), stone = ProvingGroundBuilder.Paint("CottageBase", new Color(0.33f, 0.32f, 0.30f), 0.1f);
            var pile = new Pile();
            var kit = new HouseKit(pile, Vector3.zero, Quaternion.identity);
            void Onion(Vector3 foot, float size)
            {
                int wall = pile.Part(white), roof = pile.Part(green), dome = pile.Part(gold);
                PropMaker.Lathe(pile.mesh, foot, new[] { size * 0.72f, size * 0.72f, size * 0.86f, size * 0.62f, size * 0.98f, size * 1.08f, size * 0.95f, size * 0.6f, size * 0.25f, size * 0.07f, size * 0.04f },
                    new[] { 0f, size * 1.8f, size * 1.85f, size * 2f, size * 2.35f, size * 2.8f, size * 3.25f, size * 3.75f, size * 4.15f, size * 4.6f, size * 5.2f }, new[] { wall, roof, roof, dome, dome, dome, dome, dome, dome, dome }, 20);
                Vector3 cross = foot + Vector3.up * size * 5.4f;
                kit.Box(cross, new Vector3(0.1f, size * 1.1f, 0.1f), gold);
                kit.Box(cross + Vector3.up * size * 0.18f, new Vector3(size * 0.6f, 0.1f, 0.1f), gold);
                kit.Box(cross + Vector3.up * size * 0.38f, new Vector3(size * 0.32f, 0.08f, 0.08f), gold);
                kit.Box(cross + Vector3.down * size * 0.16f, new Vector3(size * 0.34f, 0.08f, 0.08f), gold, Quaternion.Euler(0f, 0f, 20f));
            }
            kit.Box(new Vector3(0f, 0.1f, 1f), new Vector3(11.4f, 0.8f, 25f), stone);
            kit.Body(new Vector3(0f, 0f, 5f), 10f, 11f, 8f, 2.6f, white, green, white, false, 0.4f);           // храм
            kit.Body(new Vector3(0f, 0f, -3.4f), 7f, 7f, 4.6f, 1.7f, white, green, white, true, 0.35f);        // трапезная
            kit.Body(new Vector3(0f, 0f, 11.6f), 5f, 3f, 4.6f, 1.4f, white, green, white, true, 0.3f);         // алтарь
            kit.Box(new Vector3(0f, 4.6f, -9f), new Vector3(5f, 9.4f, 5f), white);                            // колокольня
            kit.Box(new Vector3(0f, 9.4f, -9f), new Vector3(5.5f, 0.3f, 5.5f), green);
            foreach (float x in new[] { -1.9f, 1.9f }) foreach (float z in new[] { -1.9f, 1.9f }) kit.Box(new Vector3(x, 11.2f, -9f + z), new Vector3(0.9f, 3.4f, 0.9f), white);
            PropMaker.Lathe(pile.mesh, new Vector3(0f, 10.4f, -9f), new[] { 0.85f, 0.7f, 0.45f, 0.1f }, new[] { 0f, 0.35f, 1f, 1.4f }, new[] { pile.Part(gold), pile.Part(gold), pile.Part(gold) }, 14);
            PropMaker.Lathe(pile.mesh, new Vector3(0f, 12.9f, -9f), new[] { 3.4f, 3.4f, 0.7f }, new[] { 0f, 0.25f, 5.6f }, new[] { pile.Part(white), pile.Part(green) }, 8);
            Onion(new Vector3(0f, 18f, -9f), 0.75f);
            Onion(new Vector3(0f, 10f, 5f), 1.75f);
            foreach (float x in new[] { -3f, 3f }) foreach (float z in new[] { 1.6f, 8.4f }) Onion(new Vector3(x, 8.7f, z), 0.72f);
            kit.Box(new Vector3(0f, 1.8f, -11.52f), new Vector3(1.9f, 3.2f, 0.12f), HouseKit.Door(4));
            kit.Box(new Vector3(0f, 3.6f, -11.54f), new Vector3(2.4f, 0.3f, 0.2f), gold);
            foreach (float s in new[] { -1f, 1f })
            {
                float turned = s < 0f ? 90f : 270f;
                foreach (float z in new[] { 2f, 5f, 8f }) kit.Window(new Vector3(s * 5.02f, 4.6f, z), turned, 0.9f, 3f, white, true);
                foreach (float z in new[] { -5f, -2f }) kit.Window(new Vector3(s * 3.52f, 2.6f, z), turned, 0.8f, 1.8f, white, true);
                kit.Window(new Vector3(s * 2.52f, 6f, -9f), turned, 0.8f, 2f, white, false);
            }
            GameObject item = Thing("Church", pile.mesh.Save("Church"), place, turn, pile.materials.ToArray());
            var box = item.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 5f, 1f);
            box.size = new Vector3(10f, 11f, 25f);
            item.AddComponent<Solid>().matter = Matter.Stone;
            prints.Add((place, new Vector2(10f, 24f), turn.eulerAngles.y, 90f));
        }

        private static void Well(Vector3 place)
        {
            Mesh mesh = PropMaker.Get("Well", m =>
            {
                foreach (float s in new[] { -0.55f, 0.55f })
                {
                    PropMaker.Box(m, new Vector3(s, 0.4f, 0f), new Vector3(0.14f, 0.9f, 1.24f), Quaternion.identity);
                    PropMaker.Box(m, new Vector3(0f, 0.4f, s), new Vector3(1.24f, 0.9f, 0.14f), Quaternion.identity);
                    PropMaker.Box(m, new Vector3(s * 1.1f, 1.3f, 0f), new Vector3(0.12f, 1.9f, 0.12f), Quaternion.identity);
                    PropMaker.Box(m, new Vector3(0f, 2.42f, s * 0.75f), new Vector3(1.7f, 0.06f, 1.05f), Quaternion.Euler(s > 0f ? 35f : -35f, 0f, 0f), 1);
                }
                PropMaker.Box(m, new Vector3(0f, 1.6f, 0f), new Vector3(1.1f, 0.2f, 0.2f), Quaternion.identity);
            });
            PropMaker.Make(root, "Well", mesh, place, Quaternion.Euler(0f, Roll(0f, 360f), 0f), Matter.Wood, 160f, 5f, PropMaker.Planks, HouseKit.Door(4));
        }

        private static void WaterTower(Vector3 place)
        {
            var pile = new Pile();
            int steel = pile.Part(ProvingGroundBuilder.Metal("TowerSteel", new Color(0.50f, 0.52f, 0.54f), 0.4f)), rust = pile.Part(ProvingGroundBuilder.Paint("TowerRust", new Color(0.36f, 0.17f, 0.09f), 0.15f));
            PropMaker.Lathe(pile.mesh, Vector3.down, new[] { 0.9f, 0.9f, 2.2f, 2.2f, 1.4f, 0.1f }, new[] { 0f, 13f, 14.6f, 19.4f, 20.4f, 21f }, new[] { steel, rust, steel, steel, rust }, 20);
            for (int k = 0; k < 3; k++)
            {
                Vector3 foot = Quaternion.Euler(0f, k * 120f, 0f) * Vector3.forward * 5f;
                Vector3 top = Vector3.up * 11f;
                PropMaker.Box(pile.mesh, (foot + top) * 0.5f, new Vector3(0.05f, 0.05f, Vector3.Distance(foot, top)), Quaternion.LookRotation(top - foot), steel);
            }
            GameObject item = Thing("Water Tower", pile.mesh.Save("WaterTower"), place, Quaternion.identity, pile.materials.ToArray());
            var can = item.AddComponent<CapsuleCollider>();
            can.center = Vector3.up * 6f;
            can.height = 16f;
            can.radius = 0.9f;
            item.AddComponent<Solid>().matter = Matter.Metal;
            prints.Add((place, Vector2.one * 5f, 45f, 60f));
        }

        // --- Ферма ---

        private static void BuildFarm(List<WorldBuilder.Field> fields)
        {
            Mesh barn = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Art/Meshes/Barn.asset"), silo = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Art/Meshes/Silo.asset");
            Material red = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/BarnRed.mat");
            Material[] look = { red, HouseKit.Shingles(0), HouseKit.Trim, HouseKit.Glass(false) };
            // Дворы у дороги там, где рядом нет ни поля, ни деревни.
            int count = road.points.Length, built = 0;
            float half = road.width * 0.5f;
            for (int i = 20; i < count && built < 3; i += 6)
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 way = Away(i, side), p = OnLand(road.Point(i) + way * (half + 24f));
                    if (p.z < -1200f || built >= 3 || FromRoad(p) < half + 20f) continue;
                    if (fields.Any(f => { Vector2 l = f.Local(p.x, p.z); return Mathf.Abs(l.x) < f.size.x * 0.5f + 17f && Mathf.Abs(l.y) < f.size.y * 0.5f + 17f; })) continue;
                    if (prints.Any(q => q.tall == 25f && Vector3.Distance(q.center, p) < 420f)) continue;
                    Quaternion turn = Quaternion.LookRotation(way) * Quaternion.Euler(0f, 90f, 0f);
                    GameObject item = Thing("Farm Barn", barn, new Vector3(p.x, Lowest(p, turn, 5f, 8f) + 0.3f, p.z), turn, look);
                    var box = item.AddComponent<BoxCollider>();
                    box.center = Vector3.up * 3.6f;
                    box.size = new Vector3(12f, 9f, 18f);
                    item.AddComponent<Solid>().matter = Matter.Wood;
                    prints.Add((p, new Vector2(12f, 18f), turn.eulerAngles.y, 25f));
                    for (int k = 0; k < 3; k++)
                    {
                        Vector3 q = OnLand(p + turn * new Vector3(0f, 0f, 13f + k * 5f));
                        GameObject tower = Thing("Farm Silo", silo, q, Quaternion.identity, PropMaker.Steel, PropMaker.Steel);
                        var can = tower.AddComponent<CapsuleCollider>();
                        can.radius = 2.1f;
                        can.height = 14f;
                        can.center = Vector3.up * 6f;
                        prints.Add((q, Vector2.one * 3.6f, 45f, 25f));
                    }
                    for (int k = 0; k < 6; k++)
                    {
                        Vector3 hay = OnLand(p + turn * new Vector3(Roll(-12f, -8f), 0f, Roll(-12f, 12f)));
                        if (FromRoad(hay) > half + 5f) PropMaker.Hay(root, hay, Roll(0f, 360f), true);
                    }
                    built++;
                }
        }

        // Рулоны сена по краям пшеничных полей.
        private static void BuildHay(List<WorldBuilder.Field> fields)
        {
            foreach (WorldBuilder.Field field in fields.Where(f => f.kind == 0))
                for (int n = 0; n < 7; n++)
                {
                    float u = Roll(-0.48f, 0.48f) * field.size.x, v = (dice.Next(2) == 0 ? -1f : 1f) * (field.size.y * 0.5f + 3.5f);
                    Vector3 p = OnLand(field.World(u, v));
                    if (FromRoad(p) > 11f) PropMaker.Hay(root, p, Roll(0f, 360f), true);
                }
        }

        // --- Столбы с проводами вдоль дороги ---

        private static void BuildWires()
        {
            var pole = new MeshTools();
            PropMaker.Box(pole, new Vector3(0f, 3.8f, 0f), new Vector3(0.24f, 8.6f, 0.24f), Quaternion.identity);
            PropMaker.Box(pole, new Vector3(0f, 7.6f, 0f), new Vector3(2f, 0.16f, 0.16f), Quaternion.identity);
            foreach (float x in new[] { -0.85f, 0f, 0.85f }) PropMaker.Box(pole, new Vector3(x, 7.8f, 0f), new Vector3(0.1f, 0.24f, 0.1f), Quaternion.identity, 1);
            Mesh shape = pole.Save("WoodPole");
            Material wood = ProvingGroundBuilder.Paint("PoleWood", new Color(0.23f, 0.17f, 0.12f), 0.08f), dark = PropMaker.Dark;
            var wires = new MeshTools();
            int count = road.points.Length;
            const int step = 9;
            Vector3? before = null;
            Quaternion turned = Quaternion.identity;
            for (int i = 14; i < count - 6; i += step)
            {
                Vector3 p = OnLand(road.Point(i) + Away(i, 1f) * (road.width * 0.5f + 7.6f));
                bool clear = FromRoad(p) > road.width * 0.5f + 5.5f && !MountainRoads.AtGate(p, 16f) && prints.All(q => Vector3.Distance(q.center, p) > Mathf.Max(q.size.x, q.size.y) * 0.5f + 2f);
                if (!clear) { before = null; continue; }
                Quaternion turn = Quaternion.LookRotation(Vector3.ProjectOnPlane(road.Direction(i), Vector3.up));
                GameObject item = Thing("Power Pole", shape, p, turn, wood, PropMaker.White);
                var post = item.AddComponent<CapsuleCollider>();
                post.center = Vector3.up * 4f;
                post.height = 8f;
                post.radius = 0.14f;
                Fade(item, 0.01f);
                PropMaker.Breakable(item, Matter.Wood, 260f, 13f, true);
                if (before.HasValue)
                    foreach (float x in new[] { -0.85f, 0f, 0.85f })
                    {
                        Vector3 a = before.Value + turned * new Vector3(x, 7.95f, 0f), b = p + turn * new Vector3(x, 7.95f, 0f);
                        const int cuts = 6;
                        for (int k = 0; k < cuts; k++)
                        {
                            Vector3 At(float t) => Vector3.Lerp(a, b, t) + Vector3.down * (0.8f * 4f * t * (1f - t));
                            Vector3 m = At(k / (float)cuts), n = At((k + 1) / (float)cuts), up = Vector3.up * 0.022f;
                            wires.Quad(m - up, m + up, n + up, n - up, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                            wires.Quad(n - up, n + up, m + up, m - up, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                        }
                    }
                before = p;
                turned = turn;
            }
            Thing("Wires", wires.Save("PowerWires"), Vector3.zero, Quaternion.identity, dark).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
