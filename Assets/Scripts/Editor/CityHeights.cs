using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ApexRacing.EditorTools
{
    // Вторая часть города: небоскрёбы, площади с фонтанами, козырьки и вывески, надземная дорога с поездом.
    public static partial class CityBuilder
    {
        private static readonly List<Rect> squares = new List<Rect>();       // площади: деревья там стоят рядами, а не как в парке
        private static readonly Color[] Awnings = { new Color(0.45f, 0.05f, 0.05f), new Color(0.03f, 0.16f, 0.30f), new Color(0.04f, 0.2f, 0.12f), new Color(0.6f, 0.42f, 0.14f), new Color(0.14f, 0.14f, 0.15f) };

        // Один небоскрёб на весь квартал: широкий низ, выше два отступа, на крыше венец и мачта.
        private static void Landmark(Pile pile, Rect area, int number)
        {
            Facade facade = Tall[number % Tall.Length], low = Tall[(number + 2) % Tall.Length];
            var foot = new Rect(area.x, area.y, area.width, area.height);
            House(pile, foot, low, 3, 0f, true);
            float y = ShopHeight(low) + 3 * low.floor;
            int floors = 46 + number * 7 % 19;
            float cut = Mathf.Min(area.width, area.height) * 0.2f;
            foreach (float part in new[] { 0.5f, 0.32f, 0.18f })
            {
                var body = new Rect(foot.x + cut, foot.y + cut, foot.width - cut * 2f, foot.height - cut * 2f);
                int count = Mathf.RoundToInt(floors * part);
                House(pile, body, facade, count, y, false);
                y += count * facade.floor;
                foot = body;
                cut = Roll(4f, 6.5f);
            }
            Vector3 top = new Vector3(foot.center.x, y, foot.center.y);
            Material dark = ProvingGroundBuilder.Paint("CityTrimDark", new Color(0.16f, 0.165f, 0.175f), 0.4f);
            for (int k = 0; k < 4; k++)
            {
                Vector3 way = Quaternion.Euler(0f, k * 90f, 0f) * Vector3.forward;
                float reach = (k % 2 == 0 ? foot.height : foot.width) * 0.5f - 0.6f, wide = (k % 2 == 0 ? foot.width : foot.height) - 1.2f;
                Box(pile, top + way * reach + Vector3.up * 3f, k % 2 == 0 ? new Vector3(wide, 6f, 0.4f) : new Vector3(0.4f, 6f, wide), dark);
            }
            Box(pile, top + Vector3.up * 14f, new Vector3(1.4f, 28f, 1.4f), Steel);
            Box(pile, top + Vector3.up * 36f, new Vector3(0.5f, 18f, 0.5f), Steel);
            Box(pile, top + Vector3.up * 45.4f, Vector3.one * 1.1f, ProvingGroundBuilder.LampMaterial());
            Ground(pile, area);
        }

        // Козырьки над витринами и светящиеся вывески поперёк стены: улица с земли выглядит обжитой.
        private static void Dress(Pile pile, Vector3 a, Vector3 b, Rect foot, float shopTop, float top, bool modern)
        {
            Vector3 middle = (a + b) * 0.5f, out_ = middle - new Vector3(foot.center.x, 0f, foot.center.y);
            out_ = Mathf.Abs(Vector3.Dot(out_, Vector3.right)) > 0.01f ? Vector3.right * Mathf.Sign(out_.x) : Vector3.forward * Mathf.Sign(out_.z);
            Vector3 along = (b - a).normalized;
            float width = Vector3.Distance(a, b);
            Quaternion face = Quaternion.LookRotation(out_);
            if (dice.Next(100) < (modern ? 45 : 70))
            {
                Color tone = Awnings[dice.Next(Awnings.Length)];
                Material cloth = ProvingGroundBuilder.Paint("Awning" + System.Array.IndexOf(Awnings, tone), tone, 0.15f);
                int parts = Mathf.Max(1, Mathf.FloorToInt(width / 6.5f));
                float step = width / parts, y = modern ? 4.4f : 3.35f;
                for (int k = 0; k < parts; k++)
                {
                    if (dice.Next(100) < 25) continue;
                    Vector3 c = a + along * ((k + 0.5f) * step) + out_ * 0.8f + Vector3.up * y;
                    Box(pile.mesh, c, new Vector3(step * 0.8f, 0.08f, 1.7f), face * Quaternion.Euler(modern ? 0f : 14f, 0f, 0f), pile.Part(cloth));
                    if (!modern) Box(pile.mesh, c + out_ * 0.82f + Vector3.down * 0.34f, new Vector3(step * 0.8f, 0.3f, 0.04f), face, pile.Part(cloth));
                }
            }
            if (top - shopTop < 9f || dice.Next(100) >= 62) return;
            float tall = Mathf.Min(modern ? 9f : 6.4f, top - shopTop - 2f), deep = tall * 256f / 939f;
            Vector3 sign = a + along * (width * (dice.Next(2) == 0 ? 0.12f : 0.88f)) + out_ * (deep * 0.5f + 0.35f) + Vector3.up * (shopTop + 1.2f + tall * 0.5f);
            Blade(pile, sign, out_, tall, deep, dice.Next(8));
        }

        // Вертикальная вывеска: картинка с обеих сторон, по краям тёмный короб.
        private static void Blade(Pile pile, Vector3 c, Vector3 out_, float tall, float deep, int number)
        {
            Material neon = ProvingGroundBuilder.Paint("Neon", Color.white, 0.4f);
            neon.SetTexture("_BaseMap", Picture("neon_diff"));
            neon.EnableKeyword("_EMISSION");
            neon.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            neon.SetTexture("_EmissionMap", Picture("neon_glow"));
            neon.SetColor("_EmissionColor", Color.black);
            windows.Add(neon);
            int part = pile.Part(neon);
            Vector3 side = Vector3.Cross(Vector3.up, out_), y = Vector3.up * (tall * 0.5f);
            float u0 = number / 8f, u1 = u0 + 0.125f, v1 = 939f / 1024f;
            foreach (float s in new[] { 1f, -1f })
            {
                // left — левый край картинки, если смотреть на эту сторону.
                Vector3 normal = side * s, left = Vector3.Cross(Vector3.up, normal) * (deep * 0.5f), at = c + normal * 0.16f;
                pile.mesh.Quad(at + left - y, at + left + y, at - left + y, at - left - y, new Vector2(u0, 0f), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, 0f), part);
            }
            Material frame = ProvingGroundBuilder.Paint("GantryDark", new Color(0.06f, 0.07f, 0.08f));
            Box(pile.mesh, c, new Vector3(0.3f, tall + 0.1f, deep + 0.1f), Quaternion.LookRotation(out_), pile.Part(frame));
            foreach (float h in new[] { -0.36f, 0.36f }) Box(pile.mesh, c - out_ * (deep * 0.5f + 0.18f) + Vector3.up * (tall * h), new Vector3(0.1f, 0.1f, 0.4f), Quaternion.LookRotation(out_), pile.Part(frame));
        }

        // Открытая площадь: фонтан посередине, деревья рядами, скамейки и клумбы.
        private static void Plaza(Rect area, string name)
        {
            var pile = new Pile();
            Ground(pile, area);
            Vector3 c = new Vector3(area.center.x, Curb, area.center.y);
            int stone = pile.Part(Concrete), water = pile.Part(ProvingGroundBuilder.Metal("FountainWater", new Color(0.05f, 0.13f, 0.16f), 0.9f));
            PropMaker.Lathe(pile.mesh, c, new[] { 9f, 9f, 8.3f, 8.3f }, new[] { 0f, 0.6f, 0.6f, 0.3f }, new[] { stone, stone, stone }, 36);
            PropMaker.Lathe(pile.mesh, c, new[] { 8.3f, 0f }, new[] { 0.42f, 0.42f }, new[] { water }, 36);
            PropMaker.Lathe(pile.mesh, c, new[] { 0.9f, 0.5f, 0.5f, 3.2f, 3.3f, 0f }, new[] { 0f, 0.5f, 2.2f, 2.7f, 2.95f, 2.8f }, new[] { stone, stone, stone, stone, water }, 28);
            PropMaker.Lathe(pile.mesh, c, new[] { 0.35f, 0.3f, 1.5f, 1.55f, 0f }, new[] { 2.8f, 4.1f, 4.4f, 4.6f, 4.5f }, new[] { stone, stone, stone, water }, 24);
            // Светлые полосы плитки расходятся от фонтана.
            Material pale = Surface("PlazaPale", "plaza", new Color(0.95f, 0.93f, 0.88f), 0.3f, 0.25f);
            foreach (float at in new[] { -26f, -13f, 13f, 26f })
            {
                Plate(pile.mesh, c.x + at - 0.5f, area.yMin + 1f, c.x + at + 0.5f, area.yMax - 1f, Curb + 0.02f, pile.Part(pale));
                Plate(pile.mesh, area.xMin + 1f, c.z + at - 0.5f, area.xMax - 1f, c.z + at + 0.5f, Curb + 0.024f, pile.Part(pale));
            }
            Finish(pile, "CityPlaza" + name);
            var basin = new GameObject("Fountain", typeof(CapsuleCollider));
            basin.transform.SetParent(root, false);
            basin.transform.position = c;
            var shape = basin.GetComponent<CapsuleCollider>();
            shape.radius = 8.9f;
            shape.height = 20f;
            shape.center = Vector3.up * 1f;
            basin.AddComponent<Solid>().matter = Matter.Stone;
            ParticleSystem jet = Fountain(basin.transform, ProvingGroundBuilder.Transparent("TireSmoke", ProvingGroundBuilder.SmokePath, true));
            jet.transform.localPosition = Vector3.up * 4.5f;
            jet.transform.localRotation = Quaternion.LookRotation(Vector3.up);
            var main = jet.main;
            main.playOnAwake = main.loop = true;
            main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 7f);
            main.maxParticles = 260;
            var emission = jet.emission;
            emission.rateOverTime = 130f;
            gardens.Add(area);
            squares.Add(area);
        }

        // --- Надземная дорога ---

        private const float DeckLow = 7.6f, DeckTop = 9f;
        private static TrackPath skyway;

        private static bool UnderTrain(Vector3 place)
        {
            Vector3 near = skyway.Point(skyway.NearestIndex(place)) - place;
            near.y = 0f;
            return near.magnitude < 9f;
        }

        // Кольцо над улицами середины города. Опоры стоят у бордюров, под ними можно ездить.
        private static void BuildSkytrain(DayTime dayTime)
        {
            skyway = BuildCircuit("Skytrain", Corners(3, South + 2, 3, South + 5, 8, South + 5, 8, South + 2));
            for (int k = 0; k < skyway.points.Length; k++) skyway.points[k].y = DeckTop;
            int count = skyway.points.Length;
            const int piece = 40;
            for (int from = 0; from < count; from += piece)
            {
                var mesh = new MeshTools();
                for (int k = from; k < Mathf.Min(count, from + piece); k++)
                {
                    Vector3 a = skyway.Point(k), b = skyway.Point(k + 1), sa = skyway.Side(k), sb = skyway.Side(k + 1);
                    void Skin(float x0, float y0, float x1, float y1, int part)
                    {
                        Vector3 a0 = a + sa * x0 + Vector3.up * y0, a1 = a + sa * x1 + Vector3.up * y1, b0 = b + sb * x0 + Vector3.up * y0, b1 = b + sb * x1 + Vector3.up * y1;
                        float along = k % piece * 4f;
                        mesh.Quad(a0, b0, b1, a1, new Vector2(x0 + y0, along), new Vector2(x0 + y0, along + 4f), new Vector2(x1 + y1, along + 4f), new Vector2(x1 + y1, along), part);
                    }
                    // Сечение по часовой стрелке: верх, борта, скошенный низ.
                    float low = DeckLow - DeckTop;
                    Skin(-3.6f, 0f, 3.6f, 0f, 0); Skin(3.6f, 0f, 3.6f, 0.9f, 0); Skin(3.6f, 0.9f, 3.9f, 0.9f, 0); Skin(3.9f, 0.9f, 3.9f, -0.5f, 0); Skin(3.9f, -0.5f, 2.2f, low, 0);
                    Skin(2.2f, low, -2.2f, low, 0); Skin(-2.2f, low, -3.9f, -0.5f, 0); Skin(-3.9f, -0.5f, -3.9f, 0.9f, 0); Skin(-3.9f, 0.9f, -3.6f, 0.9f, 0); Skin(-3.6f, 0.9f, -3.6f, 0f, 0);
                    foreach (float rail in new[] { -0.75f, 0.75f }) { Skin(rail - 0.05f, 0.18f, rail + 0.05f, 0.18f, 1); Skin(rail + 0.05f, 0.18f, rail + 0.05f, 0f, 1); Skin(rail - 0.05f, 0f, rail - 0.05f, 0.18f, 1); }
                }
                Add("Skyway", mesh.Save("Skyway" + from / piece), Concrete, Steel);
            }

            // Рамы опор: две ноги у бордюров и балка поперёк улицы.
            var frame = new MeshTools();
            foreach (float x in new[] { -7.55f, 7.55f }) Box(frame, new Vector3(x, 3.5f, 0f), new Vector3(0.8f, 7.2f, 1.1f), Quaternion.identity, 0);
            Box(frame, new Vector3(0f, 7.1f, 0f), new Vector3(16.4f, 1f, 1.3f), Quaternion.identity, 0);
            Mesh gate = frame.Save("SkywayFrame");
            void Frames(Vector3 from, Vector3 to)
            {
                Vector3 along = (to - from).normalized;
                float length = Vector3.Distance(from, to);
                for (float d = 24f; d < length - 13f; d += 1f)
                {
                    float inBlock = d % (Mathf.Abs(along.x) > 0.5f ? 110f : 120f);
                    if (inBlock != 24f && inBlock != 61f && inBlock != 97f) continue;
                    GameObject item = Add("Skyway Frame", gate, Concrete);
                    item.transform.SetPositionAndRotation(from + along * d, Quaternion.LookRotation(along));
                    foreach (float x in new[] { -7.55f, 7.55f })
                    {
                        var leg = item.AddComponent<BoxCollider>();
                        leg.center = new Vector3(x, 3.5f, 0f);
                        leg.size = new Vector3(0.8f, 7.2f, 1.1f);
                    }
                    item.AddComponent<Solid>().matter = Matter.Stone;
                }
            }
            Vector3 Spot(int i, int j) => new Vector3(Xs[i], 0f, Zs[South + j]);
            Frames(Spot(3, 2), Spot(3, 5)); Frames(Spot(3, 5), Spot(8, 5)); Frames(Spot(8, 2), Spot(8, 5)); Frames(Spot(3, 2), Spot(8, 2));

            // Поезд: четыре вагона, ночью светятся окна.
            var car = new MeshTools();
            Box(car, new Vector3(0f, 1.75f, 0f), new Vector3(2.7f, 2.7f, 13.4f), Quaternion.identity, 0);
            Box(car, new Vector3(0f, 0.35f, 0f), new Vector3(2.2f, 0.35f, 12.6f), Quaternion.identity, 1);
            Box(car, new Vector3(0f, 3.2f, 0f), new Vector3(2.1f, 0.25f, 12f), Quaternion.identity, 1);
            Box(car, new Vector3(0f, 0.75f, 0f), new Vector3(2.74f, 0.3f, 13.42f), Quaternion.identity, 3);
            for (int k = 0; k < 7; k++) Box(car, new Vector3(0f, 2.15f, -5.4f + k * 1.8f), new Vector3(2.74f, 1f, 1.4f), Quaternion.identity, 2);
            foreach (float z in new[] { -6.71f, 6.71f }) Box(car, new Vector3(0f, 2.2f, z), new Vector3(2.1f, 1.1f, 0.03f), Quaternion.identity, 2);
            Mesh wagon = car.Save("SkytrainCar");
            Material glass = ProvingGroundBuilder.Metal("SkytrainGlass", new Color(0.05f, 0.07f, 0.09f), 0.92f);
            glass.EnableKeyword("_EMISSION");
            glass.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            glass.SetTexture("_EmissionMap", null);
            glass.SetColor("_EmissionColor", Color.black);
            windows.Add(glass);
            var train = new GameObject("Skytrain").AddComponent<Skytrain>();
            train.transform.SetParent(root, false);
            train.path = skyway;
            train.cars = Enumerable.Range(0, 4).Select(k =>
            {
                GameObject item = PropMaker.Shape(train.transform, "Car", wagon, Vector3.up * DeckTop, Quaternion.identity, ProvingGroundBuilder.Paint("SkytrainBody", new Color(0.78f, 0.79f, 0.8f), 0.7f), PropMaker.Dark, glass, PropMaker.Orange);
                return item.transform;
            }).ToArray();
        }
    }
}
