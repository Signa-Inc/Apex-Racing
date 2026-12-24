using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ApexRacing.EditorTools
{
    // Районы без высоток: старый город, пригород и промзона.
    public static partial class CityBuilder
    {
        // --- Старый город: два-три этажа, цветная штукатурка, черепица ---

        private static readonly Facade[] Aged = new[]
        {
            ("Cream", new Color(1.12f, 1.02f, 0.82f)), ("Rose", new Color(1.10f, 0.76f, 0.66f)), ("Ochre", new Color(1.14f, 0.82f, 0.46f)), ("Sky", new Color(0.74f, 0.90f, 1.0f)), ("Mint", new Color(0.80f, 0.98f, 0.80f))
        }.Select(c => new Facade { name = "stone", columns = 6, rows = 6, column = 3.2f, floor = 3.3f, shift = 0.5f, variety = c.Item1, paint = c.Item2 })
            .Append(new Facade { name = "brick", columns = 6, rows = 6, column = 3.1f, floor = 3.3f, shift = 0.5f }).ToArray();

        private static void OldTown(Pile pile, Rect area)
        {
            const float depth = 12f;
            Facade last = null;
            void Row(bool alongX, float from, float to, float near, float far)
            {
                float place = from;
                while (to - place > 1f)
                {
                    float width = Roll(9f, 15f);
                    if (to - place - width < 9f) width = to - place;
                    Rect foot = alongX ? UnityEngine.Rect.MinMaxRect(place, near, place + width, far) : UnityEngine.Rect.MinMaxRect(near, place, far, place + width);
                    Facade facade = Pick(Aged.Where(f => f != last).ToList());
                    last = facade;
                    House(pile, foot, facade, dice.Next(1, 4), 0f, true, dice.Next(4) == 0 ? HouseKit.Shingles(dice.Next(3)) : HouseKit.Tiles, alongX);
                    place += width;
                }
            }
            Row(true, area.xMin, area.xMax, area.yMin, area.yMin + depth);
            Row(true, area.xMin, area.xMax, area.yMax - depth, area.yMax);
            Row(false, area.yMin + depth, area.yMax - depth, area.xMin, area.xMin + depth);
            Row(false, area.yMin + depth, area.yMax - depth, area.xMax - depth, area.xMax);
            Ground(pile, area);
            for (int n = 0; n < 9; n++) yardTrees.Add(new Vector3(Roll(area.xMin + 18f, area.xMax - 18f), Curb, Roll(area.yMin + 18f, area.yMax - 18f)));
        }

        // Черепичная крыша с фронтонами. Конёк идёт вдоль улицы.
        private static void Gable(Pile pile, Rect foot, float top, Material roof, Material plaster, bool alongX)
        {
            float rise = (alongX ? foot.height : foot.width) * 0.42f, over = 0.5f;
            Vector3 center = new Vector3(foot.center.x, top, foot.center.y);
            Quaternion turn = Quaternion.Euler(0f, alongX ? 0f : 90f, 0f);
            float x = (alongX ? foot.width : foot.height) * 0.5f, z = (alongX ? foot.height : foot.width) * 0.5f, drop = over * rise / z, run = Mathf.Sqrt((z + over) * (z + over) + (rise + drop) * (rise + drop));
            Vector3 P(float a, float b, float c) => center + turn * new Vector3(a, b, c);
            int tiles = pile.Part(roof), wall = pile.Part(plaster), wood = pile.Part(HouseKit.Door(4));
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 e0 = P(-side * x, -drop, side * (z + over)), e1 = P(side * x, -drop, side * (z + over)), t0 = P(-side * x, rise, 0f), t1 = P(side * x, rise, 0f);
                if (side > 0f) (e0, e1, t0, t1) = (e1, e0, t1, t0);
                else (e0, e1, t0, t1) = (e1, e0, t1, t0);
                pile.mesh.Quad(e0, t0, t1, e1, Vector2.zero, new Vector2(0f, run), new Vector2(x * 2f, run), new Vector2(x * 2f, 0f), tiles);
                pile.mesh.Quad(e1, t1, t0, e0, Vector2.zero, new Vector2(0f, run), new Vector2(x * 2f, run), new Vector2(x * 2f, 0f), wood);
                Vector3 a = P(side * x, 0f, -z), b = P(side * x, 0f, z), c = P(side * x, rise, 0f);
                if (side < 0f) pile.mesh.Quad(b, c, c, a, Vector2.zero, Vector2.up, Vector2.up, Vector2.right, wall);
                else pile.mesh.Quad(a, c, c, b, Vector2.zero, Vector2.up, Vector2.up, Vector2.right, wall);
            }
            // Мансардное окно и труба.
            if (x > 4.5f)
            {
                Vector3 dormer = P(Roll(-0.4f, 0.4f) * x, rise * 0.42f, -z * 0.55f);
                Box(pile.mesh, dormer, new Vector3(1.6f, 1.7f, z * 0.7f), turn, wall);
                Box(pile.mesh, dormer + turn * new Vector3(0f, 0.95f, -0.1f), new Vector3(1.9f, 0.16f, z * 0.8f), turn, tiles);
                Box(pile.mesh, dormer + turn * new Vector3(0f, 0.1f, -z * 0.35f), new Vector3(0.9f, 1.1f, 0.08f), turn, pile.Part(HouseKit.Glass(dice.Next(2) == 0)));
            }
            Box(pile.mesh, P(Roll(-0.7f, 0.7f) * x, rise + 0.3f, z * 0.2f), new Vector3(0.9f, 1.9f, 0.7f), turn, pile.Part(ProvingGroundBuilder.Paint("Chimney", new Color(0.35f, 0.13f, 0.09f), 0.1f)));
        }

        // --- Пригород: дома с участками ---

        private static readonly List<Vector3> yardTrees = new List<Vector3>();       // отдельные деревья во дворах
        private static readonly List<(Vector3 place, Quaternion turn)> fences = new List<(Vector3, Quaternion)>();
        private static readonly List<Vector3> mailboxes = new List<Vector3>();

        private static Material Lawn => ProvingGroundBuilder.Textured("ParkGrass", "aerial_grass_rock", new Color(0.5f, 0.66f, 0.38f), 0.12f, 0.7f);

        private static void Suburb(Pile pile, Rect area, string name)
        {
            var grass = new MeshTools();
            Plate(grass, area.xMin, area.yMin, area.xMax, area.yMax, Curb + 0.01f);
            MakeGround(Add("Lawn", grass.Save("CityLawn" + name), Lawn), 0.55f, 6f);
            const int plots = 4;
            float wide = area.width / plots, middle = area.center.y;
            int drive = pile.Part(Concrete), water = pile.Part(ProvingGroundBuilder.Paint("PoolWater", new Color(0.03f, 0.42f, 0.55f), 0.95f)), rim = pile.Part(HouseKit.Trim);
            for (int row = 0; row < 2; row++)
                for (int n = 0; n < plots; n++)
                {
                    float way = row == 0 ? 1f : -1f, x = area.xMin + (n + 0.5f) * wide, edge = row == 0 ? area.yMin : area.yMax;
                    Quaternion turn = Quaternion.Euler(0f, row == 0 ? 0f : 180f, 0f);
                    Vector3 place = new Vector3(x, Curb, edge + way * Roll(11f, 14f));
                    Vector2 size = new HouseKit(pile, place, turn).Suburban(dice);
                    AddHouse(place, size, 8f);
                    // Дорожка к дому и подъезд к гаражу: где именно гараж, видно по дому, поэтому мостим всю ширину крыльца и ворот двумя полосами.
                    float front = Mathf.Abs(place.z - edge) - size.y * 0.5f;
                    foreach (float s in new[] { -1f, 1f })
                    {
                        float at = x + s * (size.x * 0.5f - 2.8f), half = 1.7f;
                        Plate(pile.mesh, at - half, Mathf.Min(edge, edge + way * front), at + half, Mathf.Max(edge, edge + way * front), Curb + 0.03f, drive);
                    }
                    // Задний двор: бассейн, сарай или просто деревья.
                    Vector3 yard = new Vector3(x, Curb, Mathf.Lerp(edge, middle, 0.74f));
                    int what = dice.Next(4);
                    if (what == 0)
                    {
                        Box(pile.mesh, yard + Vector3.up * 0.05f, new Vector3(9f, 0.12f, 5.6f), Quaternion.identity, rim);
                        Box(pile.mesh, yard + Vector3.up * 0.09f, new Vector3(8f, 0.08f, 4.6f), Quaternion.identity, water);
                    }
                    else if (what == 1) AddHouse(yard, new HouseKit(pile, yard + Vector3.right * 4f, turn).Shed(dice), 3f, Vector3.right * 4f);
                    for (int k = what == 0 ? 1 : 3; k > 0; k--) yardTrees.Add(new Vector3(x + Roll(-0.42f, 0.42f) * wide, Curb, Mathf.Lerp(edge, middle, Roll(0.86f, 0.96f))));
                    if (dice.Next(2) == 0) yardTrees.Add(new Vector3(x + (dice.Next(2) == 0 ? -1f : 1f) * wide * 0.44f, Curb, edge + way * Roll(3f, 5f)));
                    // Забор вдоль границы участка и сзади.
                    for (float d = 14f; d < Mathf.Abs(middle - edge) - 2f; d += 4f) fences.Add((new Vector3(area.xMin + n * wide, Curb, edge + way * (d + 2f)), Quaternion.Euler(0f, 90f, 0f)));
                    if (row == 0) for (float d = 2f; d < wide; d += 4f) fences.Add((new Vector3(area.xMin + n * wide + d, Curb, middle), Quaternion.identity));
                    mailboxes.Add(new Vector3(x + wide * 0.3f, Curb, edge + way * 0.7f));
                }
        }

        private static void AddHouse(Vector3 place, Vector2 size, float tall, Vector3 shift = default)
        {
            var box = new GameObject("House").AddComponent<BoxCollider>();
            box.transform.SetParent(root, false);
            box.center = place + shift + Vector3.up * tall * 0.5f;
            box.size = new Vector3(size.x, tall, size.y);
            prints.Add((box.center, size, 0f, tall));
        }

        // --- Промзона ---

        private static Material Sheet(string name, Color tint) => ProvingGroundBuilder.Textured("Sheet" + name, "corrugated_iron", tint, 0.35f, 1.2f);

        private static void Industry(Pile pile, Rect area, int kind)
        {
            Plate(pile.mesh, area.xMin, area.yMin, area.xMax, area.yMax, Curb + 0.01f, pile.Part(Surface("YardConcrete", "concrete", new Color(0.46f, 0.45f, 0.43f), 0.16f, 0.12f)));
            Material grey = Sheet("Grey", new Color(0.72f, 0.76f, 0.8f)), sand = Sheet("Sand", new Color(1f, 0.86f, 0.62f)), blue = Sheet("Blue", new Color(0.32f, 0.5f, 0.74f)), rust = Sheet("Rust", new Color(0.82f, 0.45f, 0.3f));
            Material trim = ProvingGroundBuilder.Paint("CityTrimDark", new Color(0.16f, 0.165f, 0.175f), 0.4f), white = HouseKit.Trim;
            Material glass = HouseKit.Glass(true);
            Vector3 center = new Vector3(area.center.x, Curb, area.center.y);

            // Склад: низкая двускатная крыша, ворота с козырьками.
            void Warehouse(Vector3 place, float wide, float deep, float tall, Material wall, float turn)
            {
                Quaternion spin = Quaternion.Euler(0f, turn, 0f);
                var kit = new HouseKit(pile, place, spin);
                kit.Body(Vector3.zero, wide, deep, tall, deep * 0.12f, wall, grey, trim, false, 0.3f);
                kit.Box(new Vector3(0f, 0.6f, 0f), new Vector3(wide + 0.1f, 1.2f, deep + 0.1f), Concrete);
                int gates = Mathf.FloorToInt(wide / 9f);
                for (int n = 0; n < gates; n++)
                {
                    float x = (n + 0.5f) / gates * wide - wide * 0.5f;
                    kit.Box(new Vector3(x, 2.4f, -deep * 0.5f - 0.06f), new Vector3(4.2f, 4.6f, 0.12f), n % 3 == 1 ? white : ProvingGroundBuilder.Paint("DockDoor", new Color(0.62f, 0.64f, 0.66f), 0.3f));
                    kit.Box(new Vector3(x, 5f, -deep * 0.5f - 0.8f), new Vector3(4.8f, 0.14f, 1.7f), trim, Quaternion.Euler(-9f, 0f, 0f));
                    foreach (float s in new[] { -2.4f, 2.4f }) kit.Box(new Vector3(x + s, 0.5f, -deep * 0.5f - 0.35f), new Vector3(0.3f, 1f, 0.5f), PropMaker.Yellow);
                    kit.Box(new Vector3(x, tall - 1.1f, -deep * 0.5f - 0.03f), new Vector3(6f, 0.9f, 0.08f), glass);
                    kit.Box(new Vector3(x, tall - 1.1f, deep * 0.5f + 0.03f), new Vector3(6f, 0.9f, 0.08f), glass);
                }
                Vector2 size = Mathf.Abs(turn % 180f) > 1f ? new Vector2(deep, wide) : new Vector2(wide, deep);
                AddHouse(place, size, tall + deep * 0.1f);
            }

            // Контейнеры друг на друге.
            Color[] tones = { new Color(0.75f, 0.13f, 0.08f), new Color(0.08f, 0.28f, 0.62f), new Color(0.1f, 0.42f, 0.24f), new Color(0.9f, 0.5f, 0.06f), new Color(0.6f, 0.62f, 0.64f), new Color(0.32f, 0.2f, 0.42f) };
            void Containers(Vector3 place, int across, int along, int high, float turn)
            {
                Quaternion spin = Quaternion.Euler(0f, turn, 0f);
                for (int a = 0; a < across; a++)
                    for (int b = 0; b < along; b++)
                    {
                        int stack = dice.Next(1, high + 1);
                        Vector3 foot = place + spin * new Vector3((a - (across - 1) * 0.5f) * 2.7f, 0f, (b - (along - 1) * 0.5f) * 12.7f);
                        for (int k = 0; k < stack; k++)
                        {
                            int tone = dice.Next(tones.Length);
                            Box(pile.mesh, foot + Vector3.up * (1.3f + k * 2.6f), new Vector3(2.44f, 2.56f, 12.2f), spin, pile.Part(Sheet("Box" + tone, tones[tone] * 1.7f)));
                            foreach (float end in new[] { -6.06f, 6.06f }) Box(pile.mesh, foot + spin * new Vector3(0f, 1.3f + k * 2.6f, end), new Vector3(2.5f, 2.6f, 0.16f), spin, pile.Part(trim));
                        }
                        AddHouse(foot, Mathf.Abs(turn % 180f) > 1f ? new Vector2(12.2f, 2.5f) : new Vector2(2.5f, 12.2f), stack * 2.6f);
                    }
            }

            void Round(Vector3 place, float radius, float tall, Material body, bool dome)
            {
                var part = new[] { pile.Part(body), pile.Part(trim), pile.Part(white) };
                PropMaker.Lathe(pile.mesh, place, new[] { radius + 0.25f, radius + 0.25f, radius, radius, radius + 0.12f, radius + 0.12f, radius * 0.6f, 0.05f },
                    new[] { 0f, 0.5f, 0.5f, tall - 0.4f, tall - 0.4f, tall, tall + (dome ? radius * 0.3f : 0.4f), tall + (dome ? radius * 0.42f : 0.6f) }, new[] { part[1], part[1], part[0], part[1], part[1], part[2], part[2] }, 28);
                var can = new GameObject("Tank").AddComponent<CapsuleCollider>();
                can.transform.SetParent(root, false);
                can.center = place + Vector3.up * tall * 0.5f;
                can.radius = radius;
                can.height = tall + radius * 2f;
                prints.Add((place, Vector2.one * radius * 1.7f, 45f, tall));
            }

            // Труба в красно-белую полоску.
            void Chimney(Vector3 place, float tall)
            {
                int red = pile.Part(PropMaker.Red), pale = pile.Part(white), stone = pile.Part(Concrete);
                const int rings = 9;
                float[] radii = Enumerable.Range(0, rings + 1).Select(k => Mathf.Lerp(2.6f, 1.5f, k / (float)rings)).Append(1.1f).ToArray();
                float[] heights = Enumerable.Range(0, rings + 1).Select(k => tall * k / rings).Append(tall).ToArray();
                PropMaker.Lathe(pile.mesh, place, radii, heights, Enumerable.Range(0, rings + 1).Select(k => k < 4 ? stone : k % 2 == 0 ? red : pale).ToArray(), 20);
                var can = new GameObject("Chimney").AddComponent<CapsuleCollider>();
                can.transform.SetParent(root, false);
                can.center = place + Vector3.up * tall * 0.5f;
                can.radius = 2.4f;
                can.height = tall;
                prints.Add((place, Vector2.one * 5f, 45f, tall));
            }

            void Pipe(Vector3 a, Vector3 b, float size, Material look) =>
                Box(pile.mesh, (a + b) * 0.5f, new Vector3(size, size, Vector3.Distance(a, b)), Quaternion.LookRotation(b - a), pile.Part(look));

            switch (kind)
            {
                case 0:                 // склады
                    Warehouse(center + new Vector3(0f, 0f, -22f), 74f, 34f, 9.5f, blue, 0f);
                    Warehouse(center + new Vector3(0f, 0f, 24f), 74f, 30f, 8f, sand, 180f);
                    break;
                case 1:                 // контейнерный двор с козловым краном
                {
                    Containers(center + new Vector3(-8f, 0f, 16f), 9, 3, 4, 0f);
                    Containers(center + new Vector3(10f, 0f, -32f), 7, 2, 3, 0f);
                    int yellow = pile.Part(PropMaker.Yellow);
                    foreach (float z in new[] { -4f, 6f })
                    {
                        foreach (float x in new[] { -34f, 34f })
                        {
                            Box(pile.mesh, center + new Vector3(x, 8.5f, z + 10f), new Vector3(0.9f, 17f, 0.9f), Quaternion.identity, yellow);
                            AddHouse(center + new Vector3(x, 0f, z + 10f), Vector2.one * 1.1f, 17f);
                        }
                        Box(pile.mesh, center + new Vector3(0f, 17.4f, z + 10f), new Vector3(74f, 1.6f, 1f), Quaternion.identity, yellow);
                    }
                    foreach (float x in new[] { -34f, 34f }) Box(pile.mesh, center + new Vector3(x, 1f, 11f), new Vector3(1.2f, 1f, 13f), Quaternion.identity, pile.Part(trim));
                    Box(pile.mesh, center + new Vector3(12f, 17.2f, 11f), new Vector3(4f, 2.2f, 11f), Quaternion.identity, pile.Part(trim));
                    foreach (float s in new[] { -1f, 1f }) Pipe(center + new Vector3(12f + s, 16f, 11f), center + new Vector3(12f + s, 11f, 11f), 0.1f, trim);
                    Box(pile.mesh, center + new Vector3(12f, 10.6f, 11f), new Vector3(2.6f, 0.5f, 8f), Quaternion.identity, yellow);
                    break;
                }
                case 2:                 // нефтебаза
                    for (int n = 0; n < 6; n++)
                    {
                        Vector3 place = center + new Vector3((n % 3 - 1) * 27f, 0f, n < 3 ? -24f : 14f);
                        Round(place, n % 2 == 0 ? 10.5f : 8f, n % 2 == 0 ? 11f : 14f, n == 4 ? rust : white, true);
                    }
                    foreach (float x in new[] { -13.5f, 13.5f }) for (int k = 0; k < 3; k++) Pipe(center + new Vector3(x + k * 0.8f - 0.8f, 2.6f, -40f), center + new Vector3(x + k * 0.8f - 0.8f, 2.6f, 38f), 0.45f, k == 1 ? PropMaker.Yellow : Steel);
                    foreach (float x in new[] { -13.5f, 13.5f }) for (float z = -38f; z < 38f; z += 9f) Box(pile.mesh, center + new Vector3(x, 1.2f, z), new Vector3(3f, 2.4f, 0.3f), Quaternion.identity, pile.Part(trim));
                    Warehouse(center + new Vector3(0f, 0f, 40f), 40f, 9f, 5f, grey, 180f);
                    break;
                default:                // завод: цех с пилообразной крышей, трубы, эстакада
                {
                    Vector3 hall = center + new Vector3(-10f, 0f, 6f);
                    Rect foot = new Rect(hall.x - 30f, hall.z - 27f, 60f, 54f);
                    int brick = pile.Part(Wall("brick", 0.8f)), roof = pile.Part(grey), light = pile.Part(glass);
                    const float tall = 11f;
                    var corners = new[] { new Vector3(foot.xMin, 0f, foot.yMin), new Vector3(foot.xMin, 0f, foot.yMax), new Vector3(foot.xMax, 0f, foot.yMax), new Vector3(foot.xMax, 0f, foot.yMin) };
                    for (int n = 0; n < 4; n++) Side(pile.mesh, corners[n], corners[(n + 1) % 4], 0f, tall, 1f / 12f, 1f / 12f + (n % 2 == 0 ? 54f : 60f) / 3.1f / 6f, 1f / 12f, 1f / 12f + tall / 3.3f / 6f, brick);
                    for (int n = 0; n < 6; n++)
                    {
                        float x0 = foot.xMin + n * 10f, x1 = x0 + 10f, up = tall + 4f;
                        Vector3 a = new Vector3(x0, tall, foot.yMin), b = new Vector3(x0, tall, foot.yMax), c = new Vector3(x1, up, foot.yMax), d = new Vector3(x1, up, foot.yMin), e = new Vector3(x1, tall, foot.yMin), f = new Vector3(x1, tall, foot.yMax);
                        pile.mesh.Quad(a, b, c, d, new Vector2(0, 0), new Vector2(54f, 0f), new Vector2(54f, 10.8f), new Vector2(0f, 10.8f), roof);
                        pile.mesh.Quad(e, d, c, f, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, light);
                        pile.mesh.Quad(a, d, d, e, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, roof);
                        pile.mesh.Quad(f, c, c, b, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, roof);
                    }
                    AddHouse(hall, new Vector2(60f, 54f), tall + 3f);
                    Chimney(center + new Vector3(30f, 0f, 24f), 52f);
                    Chimney(center + new Vector3(30f, 0f, 8f), 44f);
                    Round(center + new Vector3(31f, 0f, -14f), 6f, 9f, rust, false);
                    Pipe(center + new Vector3(20f, 8f, 24f), center + new Vector3(30f, 8f, 24f), 1.2f, Steel);
                    Pipe(center + new Vector3(20f, 7f, 8f), center + new Vector3(30f, 7f, 8f), 1.2f, Steel);
                    Pipe(center + new Vector3(20f, 5f, -14f), center + new Vector3(28f, 5f, -14f), 0.8f, PropMaker.Yellow);
                    Containers(center + new Vector3(0f, 0f, -38f), 2, 4, 2, 90f);
                    break;
                }
            }
        }

        // --- Мелочь у дорог: в пригороде и промзоне своя ---

        private static Kind Beside(Vector3 place, Vector3 toRoad)
        {
            Vector3 spot = place - toRoad * 9f;
            int i = System.Array.FindLastIndex(Xs, x => x < spot.x), j = System.Array.FindLastIndex(Zs, z => z < spot.z);
            if (j < 0 || j < South && (i < 0 || i >= Xs.Length - 1)) return Kind.Edge;
            if (i < 0 || i >= Xs.Length - 1 || j >= Zs.Length - 1) return Kind.Quarter;
            return KindOf(i, j);
        }

        private static void YardThings(Transform parent)
        {
            foreach ((Vector3 place, Quaternion turn) in fences) PropMaker.Fence(parent, place, turn);
            Mesh box = PropMaker.Get("Mailbox", m =>
            {
                PropMaker.Box(m, new Vector3(0f, 0.5f, 0f), new Vector3(0.09f, 1f, 0.09f), Quaternion.identity);
                PropMaker.Box(m, new Vector3(0f, 1.12f, 0f), new Vector3(0.24f, 0.26f, 0.48f), Quaternion.identity, 1);
                PropMaker.Box(m, new Vector3(0.14f, 1.22f, 0.05f), new Vector3(0.03f, 0.2f, 0.12f), Quaternion.identity, 2);
            });
            foreach (Vector3 place in mailboxes) PropMaker.Make(parent, "Mailbox", box, place, Quaternion.identity, Matter.Tin, 7f, 0.5f, PropMaker.Planks, HouseKit.Trim, PropMaker.Red);
        }

        // Что стоит у бордюра в районах без магазинов.
        private static void QuietThing(Transform parent, Kind kind, Vector3 place, Vector3 toRoad, Vector3 along, float turn, int number)
        {
            int what = (number * 7 + number / 9) % 14;
            if (what == 0) PropMaker.Model(parent, "fire_hydrant", place + toRoad * 0.3f, turn, Matter.Metal, 70f, 3f);
            else if (what == 5) PropMaker.RoadSign(parent, place + toRoad * 0.3f, Quaternion.LookRotation(-along), dice.Next(PropMaker.SignCount));
            else if (kind == Kind.Industry && what % 3 == 1)
            {
                for (int n = 0; n < 3; n++) PropMaker.Model(parent, n == 1 ? "Barrel_01" : "barrel_03", place - toRoad * 2f + along * (n * 0.75f), n * 50f, Matter.Tin, 20f, 0.5f);
                if (what == 7) for (int n = 0; n < 3; n++) PropMaker.Model(parent, "wooden_crate_01", place - toRoad * 2.2f + along * (n * 0.9f + 3f), turn + n * 5f, Matter.Wood, 9f, 0f);
            }
            else if (kind == Kind.Suburb && what == 1) PropMaker.Model(parent, "metal_trash_can", place - toRoad * 0.3f, turn, Matter.Tin, 12f, 0f);
            else if (kind == Kind.Suburb && what == 9) PropMaker.Model(parent, "painted_wooden_bench", place - toRoad * 1.8f, turn, Matter.Wood, 45f, 1.5f);
        }

        // --- Что записываем для карты: пятна домов ---

        private static readonly List<(Vector3 center, Vector2 size, float angle, float tall)> prints = new List<(Vector3, Vector2, float, float)>();

        public static void SavePrints(IEnumerable<(Vector3 center, Vector2 size, float angle, float tall)> more)
        {
            float[] numbers = prints.Concat(more).SelectMany(p => new[] { p.center.x, p.center.z, p.size.x, p.size.y, p.angle, p.tall }).ToArray();
            var bytes = new byte[numbers.Length * 4];
            System.Buffer.BlockCopy(numbers, 0, bytes, 0, bytes.Length);
            System.IO.File.WriteAllBytes("Assets/Art/World/blocks.bytes", bytes);
        }
    }
}
