using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ApexRacing.EditorTools
{
    // Предметы, которые можно сбить, на всех картах: столбики, щиты, урны, заборы, покрышки, тюки. У каждого свой вес, прочность и материал.
    public static class PropMaker
    {
        // Вешает на готовый предмет всё нужное для падения. size.y — высота препятствия.
        public static LooseProp Breakable(GameObject item, Matter matter, float mass, float strength, bool tall = false)
        {
            foreach (Transform part in item.GetComponentsInChildren<Transform>())
            {
                part.gameObject.isStatic = false;
                part.gameObject.layer = tall ? GameOptions.PoleLayer : GameOptions.DetailLayer;
            }
            var prop = item.AddComponent<LooseProp>();
            prop.matter = matter;
            prop.mass = mass;
            prop.strength = strength;
            prop.tall = tall;
            return prop;
        }

        public static GameObject Shape(Transform parent, string name, Mesh mesh, Vector3 place, Quaternion turn, params Material[] materials)
        {
            var item = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            item.transform.SetParent(parent, false);
            item.transform.SetPositionAndRotation(place, turn);
            item.GetComponent<MeshFilter>().sharedMesh = mesh;
            item.GetComponent<MeshRenderer>().sharedMaterials = materials;
            return item;
        }

        // Предмет из своей сетки с коробкой-столкновением по размерам сетки.
        public static LooseProp Make(Transform parent, string name, Mesh mesh, Vector3 place, Quaternion turn, Matter matter, float mass, float strength, params Material[] materials)
        {
            GameObject item = Shape(parent, name, mesh, place, turn, materials);
            var box = item.AddComponent<BoxCollider>();
            box.center = mesh.bounds.center;
            box.size = Vector3.Max(mesh.bounds.size, Vector3.one * 0.08f);
            return Breakable(item, matter, mass, strength);
        }

        // Модель Poly Haven. Обёртка нужна, чтобы предмет падал вокруг своей середины, как бы ни была сдвинута модель.
        public static LooseProp Model(Transform parent, string name, Vector3 place, float turn, Matter matter, float mass, float strength, float scale = 1f)
        {
            var item = new GameObject(name);
            item.transform.SetParent(parent, false);
            item.transform.SetPositionAndRotation(place, Quaternion.identity);
            Transform model = GarageBuilder.Prop(item.transform, name, place, 0f, "_lite");
            if (scale != 1f)
            {
                model.localScale *= scale;
                Bounds grown = GarageBuilder.Bounds(item);
                model.position += place - new Vector3(grown.center.x, grown.min.y, grown.center.z);
            }
            Bounds bounds = GarageBuilder.Bounds(item);
            var box = item.AddComponent<BoxCollider>();
            box.center = item.transform.InverseTransformPoint(bounds.center);
            box.size = Vector3.Max(bounds.size * 0.96f, Vector3.one * 0.08f);
            item.transform.rotation = Quaternion.Euler(0f, turn, 0f);
            return Breakable(item, matter, mass, strength);
        }

        // --- Сетки ---

        private static readonly Dictionary<string, Mesh> made = new Dictionary<string, Mesh>();
        public static void Forget() => made.Clear();

        public static Mesh Get(string name, System.Action<MeshTools> build)
        {
            if (made.TryGetValue(name, out Mesh ready) && ready != null) return ready;
            var mesh = new MeshTools();
            build(mesh);
            return made[name] = mesh.Save(name);
        }

        // Коробка. Лицо (+Z) получает картинку picture (доли атласа), остальные грани — просто цвет.
        public static void Box(MeshTools mesh, Vector3 center, Vector3 size, Quaternion turn, int part = 0, Rect? picture = null, int picturePart = 0)
        {
            Vector3 h = size * 0.5f;
            void Face(Vector3 normal, Vector3 up, float reach, float halfWidth, float halfHeight, bool front)
            {
                Vector3 right = Vector3.Cross(up, normal), c = normal * reach;
                Vector3 P(float x, float y) => center + turn * (c + right * (x * halfWidth) + up * (y * halfHeight));
                if (front && picture.HasValue)
                {
                    Rect r = picture.Value;
                    mesh.Quad(P(1, -1), P(1, 1), P(-1, 1), P(-1, -1), new Vector2(r.xMin, r.yMin), new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax), new Vector2(r.xMax, r.yMin), picturePart);
                    return;
                }
                Vector2 T(float x, float y) => new Vector2(-x * halfWidth, y * halfHeight);
                mesh.Quad(P(1, -1), P(1, 1), P(-1, 1), P(-1, -1), T(1, -1), T(1, 1), T(-1, 1), T(-1, -1), part);
            }
            Face(Vector3.forward, Vector3.up, h.z, h.x, h.y, true);
            Face(Vector3.back, Vector3.up, h.z, h.x, h.y, true);
            Face(Vector3.right, Vector3.up, h.x, h.z, h.y, false);
            Face(Vector3.left, Vector3.up, h.x, h.z, h.y, false);
            Face(Vector3.up, Vector3.forward, h.y, h.x, h.z, false);
            Face(Vector3.down, Vector3.forward, h.y, h.x, h.z, false);
        }

        // Тело вращения: радиусы и высоты по ярусам, part — чей материал у яруса.
        public static void Lathe(MeshTools mesh, Vector3 foot, float[] radii, float[] heights, int[] parts, int steps = 12, bool lying = false)
        {
            Vector3 At(int k, int l)
            {
                float a = k / (float)steps * Mathf.PI * 2f;
                var p = new Vector3(Mathf.Cos(a) * radii[l], heights[l], Mathf.Sin(a) * radii[l]);
                return foot + (lying ? new Vector3(p.y, p.x, p.z) : p);
            }
            for (int l = 0; l + 1 < radii.Length; l++)
                for (int k = 0; k < steps; k++)
                {
                    float u0 = k / (float)steps * 3f, u1 = (k + 1) / (float)steps * 3f;
                    if (lying) mesh.Quad(At(k + 1, l), At(k + 1, l + 1), At(k, l + 1), At(k, l), new Vector2(u1, heights[l]), new Vector2(u1, heights[l + 1]), new Vector2(u0, heights[l + 1]), new Vector2(u0, heights[l]), parts[l]);
                    else mesh.Quad(At(k, l), At(k, l + 1), At(k + 1, l + 1), At(k + 1, l), new Vector2(u0, heights[l]), new Vector2(u0, heights[l + 1]), new Vector2(u1, heights[l + 1]), new Vector2(u1, heights[l]), parts[l]);
                }
        }

        // --- Краски ---

        public static Material White => ProvingGroundBuilder.Paint("LinePaint", new Color(0.82f, 0.82f, 0.8f));
        public static Material Red => ProvingGroundBuilder.Paint("KerbRed", new Color(0.62f, 0.05f, 0.04f));
        public static Material Orange => ProvingGroundBuilder.Paint("ConeOrange", new Color(0.9f, 0.22f, 0.03f));
        public static Material Dark => ProvingGroundBuilder.Paint("GantryDark", new Color(0.06f, 0.07f, 0.08f));
        public static Material Rubber => ProvingGroundBuilder.Paint("TyreRubber", new Color(0.022f, 0.022f, 0.024f), 0.25f);
        public static Material Steel => ProvingGroundBuilder.Metal("MastSteel", new Color(0.4f, 0.42f, 0.45f), 0.45f);
        public static Material Yellow => ProvingGroundBuilder.Paint("SignYellow", new Color(0.95f, 0.62f, 0.02f), 0.5f);
        public static Material Blue => ProvingGroundBuilder.Paint("SignBlue", new Color(0.02f, 0.14f, 0.55f), 0.5f);

        public static Material Planks
        {
            get
            {
                Material wood = ProvingGroundBuilder.Textured("FenceWood", "bark_brown_02", new Color(1.5f, 1.2f, 0.95f), 0.6f, 0.6f);
                return wood;
            }
        }

        public static Material Straw
        {
            get
            {
                Material hay = ProvingGroundBuilder.Paint("Straw", new Color(1.5f, 1.12f, 0.42f), 0.05f);
                hay.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/World/forrest_ground_01_diff_2k.jpg"));
                hay.SetTextureScale("_BaseMap", Vector2.one * 0.8f);
                return hay;
            }
        }

        // Атлас рекламы нарисован в Gemini: 2 колонки по 4 щита.
        public const int BannerCount = 8;
        public static Rect Banner(int index)
        {
            index = (index % BannerCount + BannerCount) % BannerCount;
            const float edge = 0.004f;
            return new Rect(index % 2 * 0.5f + edge, 1f - (index / 2 + 1) * 0.25f + edge, 0.5f - edge * 2f, 0.25f - edge * 2f);
        }

        public static Material Ads(string name = "Banners", float glow = 0f, string file = "banners_diff_2k.jpg")
        {
            Material material = ProvingGroundBuilder.Paint(name, Color.white, 0.3f);
            var picture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/" + file);
            material.SetTexture("_BaseMap", picture);
            if (glow <= 0f) return material;
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            material.SetTexture("_EmissionMap", picture);
            material.SetColor("_EmissionColor", Color.white * glow);
            return material;
        }

        // Вывеска над дорогой: «Финиш» или «Старт / Финиш», читается с обеих сторон. Ночью немного светится.
        public static GameObject FinishSign(Transform parent, Vector3 center, float height, bool lap)
        {
            Material board = Ads("FinishSign", 0.35f, "finish_sign_diff_2k.png");
            Mesh mesh = Get("FinishSign" + (lap ? "Lap" : "") + Mathf.RoundToInt(height * 100f), m =>
                Box(m, Vector3.zero, new Vector3(height * 8f, height, 0.96f), Quaternion.identity, 0, new Rect(0f, lap ? 0f : 0.5f, 1f, 0.5f), 1));
            GameObject sign = Shape(parent, "Finish Sign", mesh, center, Quaternion.identity, Dark, board);
            return sign;
        }

        // --- Готовые предметы ---

        // Веха: белый столбик с красной головкой и светоотражателем.
        public static void Post(Transform parent, Vector3 place, Quaternion turn)
        {
            Mesh mesh = Get("RallyPost", m =>
            {
                Lathe(m, Vector3.zero, new[] { 0.055f, 0.055f, 0.06f, 0.06f, 0.045f, 0f }, new[] { 0f, 0.8f, 0.8f, 1.0f, 1.03f, 1.03f }, new[] { 0, 1, 1, 1, 1 }, 10);
                Box(m, new Vector3(0f, 0.68f, 0f), new Vector3(0.05f, 0.1f, 0.124f), Quaternion.identity, 1);
            });
            Make(parent, "Post", mesh, place, turn, Matter.Plastic, 3f, 0f, White, Red);
        }

        // Щит со стрелками на двух ножках.
        public static void ArrowBoard(Transform parent, Vector3 foot, Quaternion turn, bool right)
        {
            Mesh mesh = Get(right ? "ArrowRight" : "ArrowLeft", m =>
            {
                Box(m, new Vector3(0f, 1.15f, 0f), new Vector3(1.9f, 0.84f, 0.05f), Quaternion.identity, 0);
                foreach (float x in new[] { -0.7f, 0.7f }) Box(m, new Vector3(x, 0.5f, -0.05f), new Vector3(0.09f, 1.2f, 0.07f), Quaternion.identity, 2);
                float way = right ? 1f : -1f;
                foreach (float z in new[] { 0.028f, -0.028f })
                    for (int k = -1; k <= 1; k++)
                        for (int half = -1; half <= 1; half += 2)
                        {
                            Vector3 tip = new Vector3(way * (k * 0.55f + 0.16f), 1.15f, z), tail = tip + new Vector3(-way * 0.3f, half * 0.36f, 0f), thick = new Vector3(-way * 0.2f, 0f, 0f);
                            Vector3 a = tip, b = tail, c = tail + thick, d = tip + thick;
                            if (Vector3.Dot(Vector3.Cross(b - a, c - a), new Vector3(0f, 0f, z)) < 0f) (b, d) = (d, b);
                            m.Quad(a, b, c, d, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, 1);
                        }
            });
            Make(parent, "Arrow Board", mesh, foot, turn, Matter.Wood, 24f, 1.5f, White, Red, Planks);
        }

        // Звено деревянного забора длиной 4 м, вдоль X.
        public static void Fence(Transform parent, Vector3 place, Quaternion turn)
        {
            Mesh mesh = Get("FencePart", m =>
            {
                foreach (float x in new[] { -1.95f, 0f }) Box(m, new Vector3(x, 0.55f, 0f), new Vector3(0.12f, 1.3f, 0.12f), Quaternion.identity);
                foreach (float y in new[] { 0.45f, 0.95f }) Box(m, new Vector3(0f, y, 0.07f), new Vector3(4.02f, 0.13f, 0.045f), Quaternion.Euler(0f, 0f, y > 0.6f ? 0.8f : -0.6f));
            });
            Make(parent, "Fence", mesh, place, turn, Matter.Wood, 26f, 0.8f, Planks);
        }

        // Тюк соломы, лежит на боку. Один круглый, другой — брикет.
        public static void Hay(Transform parent, Vector3 place, float turn, bool round)
        {
            Mesh mesh = round
                ? Get("HayRound", m => Lathe(m, new Vector3(-0.6f, 0.62f, 0f), new[] { 0f, 0.6f, 0.63f, 0.63f, 0.6f, 0f }, new[] { 0f, 0f, 0.08f, 1.12f, 1.2f, 1.2f }, new int[5], 18, true))
                : Get("HayBrick", m => Box(m, new Vector3(0f, 0.24f, 0f), new Vector3(1.1f, 0.48f, 0.55f), Quaternion.identity));
            Make(parent, "Hay", mesh, place, Quaternion.Euler(0f, turn, 0f), Matter.Soft, round ? 90f : 20f, round ? 2.5f : 0.5f, Straw);
        }

        // Стопка покрышек: чёрная или крашеная.
        public static void Tyres(Transform parent, Vector3 place, Quaternion turn, Material paint)
        {
            Mesh mesh = Get("TyreStack", m =>
            {
                for (int n = 0; n < 4; n++)
                    Lathe(m, Vector3.up * (n * 0.225f), new[] { 0.17f, 0.27f, 0.325f, 0.325f, 0.27f, 0.17f, 0.17f }, new[] { 0.02f, 0f, 0.05f, 0.17f, 0.22f, 0.2f, 0.02f }, new int[6], 14);
            });
            Make(parent, "Tyres", mesh, place, turn, Matter.Soft, 34f, 0.8f, paint);
        }

        // Рекламный щит у трассы: лёгкая рама и баннер 3×0,9 м.
        public static void AdBoard(Transform parent, Vector3 place, Quaternion turn, int index, Material ads)
        {
            index = (index % BannerCount + BannerCount) % BannerCount;
            Mesh mesh = Get("AdBoard" + index, m =>
            {
                Box(m, new Vector3(0f, 0.55f, 0f), new Vector3(3f, 0.95f, 0.06f), Quaternion.identity, 0, Banner(index), 1);
                foreach (float x in new[] { -1.2f, 1.2f }) Box(m, new Vector3(x, 0.3f, -0.22f), new Vector3(0.05f, 0.75f, 0.05f), Quaternion.Euler(28f, 0f, 0f));
            });
            Make(parent, "Ad Board", mesh, place, turn, Matter.Plastic, 14f, 0.6f, Dark, ads);
        }

        // Высокий рекламный щит на столбе.
        public static void Billboard(Transform parent, Vector3 foot, Quaternion turn, int index, Material ads, bool breakable)
        {
            index = (index % BannerCount + BannerCount) % BannerCount;
            Mesh mesh = Get("Billboard" + index, m =>
            {
                Box(m, new Vector3(0f, 2.6f, 0f), new Vector3(0.3f, 5.2f, 0.3f), Quaternion.identity);
                Box(m, new Vector3(0f, 6.6f, 0f), new Vector3(8.4f, 3.1f, 0.3f), Quaternion.identity);
                foreach (float z in new[] { 1f, -1f }) Box(m, new Vector3(0f, 6.6f, z * 0.17f), new Vector3(8f, 2.7f, 0.02f), Quaternion.identity, 0, Banner(index), 1);
                Box(m, new Vector3(0f, 4.85f, 0.6f), new Vector3(8f, 0.06f, 0.8f), Quaternion.identity);
            });
            GameObject item = Shape(parent, "Billboard", mesh, foot, turn, Steel, ads);
            var post = item.AddComponent<CapsuleCollider>();
            post.center = Vector3.up * 3f;
            post.height = 6f;
            post.radius = 0.2f;
            if (breakable) Breakable(item, Matter.Metal, 260f, 11f, true);
            else item.AddComponent<Solid>().matter = Matter.Metal;
        }

        // Флаг-парус у дороги.
        public static void Flag(Transform parent, Vector3 foot, Quaternion turn, Material cloth)
        {
            Mesh mesh = Get("SailFlag", m =>
            {
                Lathe(m, Vector3.zero, new[] { 0.16f, 0.16f, 0.022f, 0.018f }, new[] { 0f, 0.05f, 0.06f, 3.6f }, new int[3], 8);
                Vector3 last = Vector3.zero;
                const int steps = 9;
                for (int k = 0; k < steps; k++)
                {
                    float Wide(float t) => 0.62f * Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Pow(Mathf.Max(0f, t - 0.35f) / 0.65f, 2.4f)));
                    float t0 = k / (float)steps, t1 = (k + 1) / (float)steps, y0 = 0.75f + t0 * 2.85f, y1 = 0.75f + t1 * 2.85f;
                    Vector3 a = new Vector3(0.02f, y0, 0f), b = new Vector3(0.02f, y1, 0f), c = new Vector3(0.02f + Wide(t1), y1, 0.05f * Mathf.Sin(t1 * 9f)), d = new Vector3(0.02f + Wide(t0), y0, 0.05f * Mathf.Sin(t0 * 9f));
                    m.Quad(a, b, c, d, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, 1);
                    m.Quad(d, c, b, a, Vector2.right, Vector2.one, Vector2.up, Vector2.zero, 1);
                }
            });
            GameObject item = Shape(parent, "Flag", mesh, foot, turn, Dark, cloth);
            var box = item.AddComponent<BoxCollider>();
            box.center = Vector3.up * 0.9f;
            box.size = new Vector3(0.3f, 1.8f, 0.3f);
            Breakable(item, Matter.Plastic, 6f, 0f);
        }

        // Столбик на тротуаре, паркомат, дорожный знак.
        public static void Bollard(Transform parent, Vector3 place)
        {
            Mesh mesh = Get("Bollard", m => Lathe(m, Vector3.zero, new[] { 0.09f, 0.09f, 0.095f, 0.095f, 0.09f, 0.09f, 0.05f, 0f }, new[] { 0f, 0.62f, 0.62f, 0.72f, 0.72f, 0.88f, 0.94f, 0.94f }, new[] { 0, 0, 1, 1, 0, 0, 0 }, 12));
            Make(parent, "Bollard", mesh, place, Quaternion.identity, Matter.Metal, 28f, 3.5f, ProvingGroundBuilder.Metal("CityLampPole", new Color(0.1f, 0.105f, 0.11f), 0.45f), White);
        }

        public static void ParkingMeter(Transform parent, Vector3 place, Quaternion turn)
        {
            Mesh mesh = Get("ParkingMeter", m =>
            {
                Lathe(m, Vector3.zero, new[] { 0.035f, 0.035f }, new[] { 0f, 1.1f }, new[] { 0 }, 8);
                Box(m, new Vector3(0f, 1.24f, 0f), new Vector3(0.18f, 0.32f, 0.14f), Quaternion.identity, 0);
                Box(m, new Vector3(0f, 1.3f, 0.072f), new Vector3(0.12f, 0.1f, 0.01f), Quaternion.identity, 1);
            });
            Make(parent, "Parking Meter", mesh, place, turn, Matter.Metal, 16f, 2f, Steel, ProvingGroundBuilder.Metal("BuildingGlass", new Color(0.05f, 0.07f, 0.09f), 0.8f));
        }

        // kind: 0 — «стоянка», 1 — «осторожно», 2 — «въезд запрещён».
        public const int SignCount = 6;
        private static readonly int[] SignCorners = { 4, 28, 4, 4, 28, 4 };        // форма щитка: квадрат, круг, ромб

        // Знак 70 см на столбе. Рисунки лежат в signs_diff.png, их рисует Tools/World/make_signs.py. Лицо смотрит по +Z.
        public static void RoadSign(Transform parent, Vector3 foot, Quaternion turn, int kind)
        {
            Material face = ProvingGroundBuilder.Paint("RoadSigns", Color.white, 0.45f);
            face.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/City/signs_diff.png"));
            face.SetFloat("_AlphaClip", 1f);
            face.SetFloat("_Cutoff", 0.45f);
            face.EnableKeyword("_ALPHATEST_ON");
            face.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            Mesh mesh = Get("RoadSign" + kind, m =>
            {
                const float half = 0.35f, high = 2.55f;
                Lathe(m, Vector3.zero, new[] { 0.032f, 0.032f, 0f }, new[] { 0f, high + 0.3f, high + 0.305f }, new[] { 0, 0 }, 10);
                // Лицо с рисунком.
                var c = new Vector3(0f, high, 0.052f);
                float u = kind % 4 * 0.25f, v = kind < 4 ? 0.5f : 0f;
                Vector3 x = Vector3.right * half, y = Vector3.up * half;
                m.Quad(c + x - y, c + x + y, c - x + y, c - x - y, new Vector2(u, v), new Vector2(u, v + 0.5f), new Vector2(u + 0.25f, v + 0.5f), new Vector2(u + 0.25f, v), 1);
                // Щиток с толщиной: сзади серый металл, как у настоящего.
                int corners = SignCorners[kind];
                float radius = corners == 28 ? half * 0.9f : kind == 3 ? half * 0.92f : half * 0.93f * 1.32f, start = corners == 28 || kind == 3 ? 0f : 45f;
                Vector3 At(int k, float z) => new Vector3(0f, high, z) + Quaternion.Euler(0f, 0f, start + k * 360f / corners) * Vector3.right * radius;
                for (int k = 0; k < corners; k++)
                {
                    m.Quad(At(k, 0.034f), At(k + 1, 0.034f), new Vector3(0f, high, 0.034f), At(k, 0.034f), Vector2.zero, Vector2.up, Vector2.one, Vector2.zero, 0);
                    m.Quad(At(k, 0.05f), At(k + 1, 0.05f), At(k + 1, 0.034f), At(k, 0.034f), Vector2.zero, Vector2.up, Vector2.one, Vector2.right, 0);
                }
                foreach (float at in new[] { -0.16f, 0.16f }) Box(m, new Vector3(0f, high + at, 0.02f), new Vector3(0.12f, 0.035f, 0.05f), Quaternion.identity, 0);
            });
            GameObject item = Shape(parent, "Road Sign", mesh, foot, turn, Steel, face);
            var post = item.AddComponent<CapsuleCollider>();
            post.center = Vector3.up * 1.4f;
            post.height = 2.8f;
            post.radius = 0.06f;
            Breakable(item, Matter.Metal, 22f, 2f, true);
        }

        // Стойка с газетами.
        public static void NewsBox(Transform parent, Vector3 place, Quaternion turn, Material paint)
        {
            Mesh mesh = Get("NewsBox", m =>
            {
                Box(m, new Vector3(0f, 0.72f, 0f), new Vector3(0.5f, 0.75f, 0.42f), Quaternion.identity, 0);
                Box(m, new Vector3(0f, 0.86f, 0.213f), new Vector3(0.4f, 0.32f, 0.01f), Quaternion.identity, 1);
                foreach (float x in new[] { -0.2f, 0.2f }) foreach (float z in new[] { -0.16f, 0.16f }) Box(m, new Vector3(x, 0.17f, z), new Vector3(0.05f, 0.35f, 0.05f), Quaternion.identity, 2);
            });
            Make(parent, "News Box", mesh, place, turn, Matter.Tin, 26f, 1.5f, paint, White, Dark);
        }

        // Зонт у кафе.
        public static void Umbrella(Transform parent, Vector3 place, Material cloth)
        {
            Mesh mesh = Get("CafeUmbrella", m =>
            {
                Lathe(m, Vector3.zero, new[] { 0.24f, 0.24f, 0.028f, 0.028f }, new[] { 0f, 0.07f, 0.08f, 2.45f }, new int[3], 8);
                Lathe(m, Vector3.zero, new[] { 1.25f, 1.28f, 0.04f }, new[] { 1.92f, 2.02f, 2.5f }, new[] { 1, 1 }, 8);
                Lathe(m, Vector3.zero, new[] { 0.04f, 1.26f }, new[] { 2.48f, 2.0f }, new[] { 1 }, 8);
            });
            GameObject item = Shape(parent, "Umbrella", mesh, place, Quaternion.identity, Steel, cloth);
            var box = item.AddComponent<BoxCollider>();
            box.center = Vector3.up * 1.1f;
            box.size = new Vector3(0.35f, 2.2f, 0.35f);
            Breakable(item, Matter.Soft, 14f, 0.5f);
        }

        // Рядом с ограждением: барьер «зебра» на ножках.
        public static void Sawhorse(Transform parent, Vector3 place, Quaternion turn)
        {
            Mesh mesh = Get("Sawhorse", m =>
            {
                for (int k = 0; k < 8; k++) Box(m, new Vector3(-0.875f + k * 0.25f, 0.95f, 0f), new Vector3(0.25f, 0.22f, 0.03f), Quaternion.identity, k % 2);
                foreach (float x in new[] { -0.8f, 0.8f }) foreach (float lean in new[] { -16f, 16f }) Box(m, new Vector3(x, 0.52f, lean * 0.009f), new Vector3(0.05f, 1.08f, 0.04f), Quaternion.Euler(lean, 0f, 0f), 2);
            });
            Make(parent, "Sawhorse", mesh, place, turn, Matter.Wood, 12f, 0.4f, Red, White, Planks);
        }
    }
}
