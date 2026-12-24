using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace ApexRacing.EditorTools
{
    // Собирает сцену полигона целиком: дорогу, разметку, ограждения, свет, машину, камеру и приборы.
    // Запускать после правок здесь. Ручные изменения в сцене при этом пропадут.
    public static class ProvingGroundBuilder
    {
        private const string ScenePath = "Assets/Scenes/ProvingGround.unity";
        private const string SkyFolder = "Assets/Art/Sky/";
        public const int GarageLayer = 8, CarLayer = 9;
        public const string SmokePath = "Assets/Art/Effects/Smoke.png", MarkPath = "Assets/Art/Effects/TireMark.png";
        private const float RoadWidth = 13f;
        private const float Spacing = 4f;
        private static readonly Rect Pad = new Rect(-180f, -20f, 169f, 160f); // площадка для заносов: x, z, ширина, длина. До трассы остаётся полоса травы

        private static readonly Vector2[] Loop =
        {
            new Vector2(0, -300), new Vector2(0, -150), new Vector2(0, 50), new Vector2(0, 250), new Vector2(0, 450),
            new Vector2(0, 650), new Vector2(0, 820), new Vector2(18, 960), new Vector2(90, 1050), new Vector2(200, 1050),
            new Vector2(275, 960), new Vector2(262, 830), new Vector2(300, 700), new Vector2(410, 630), new Vector2(490, 540),
            new Vector2(465, 410), new Vector2(350, 340), new Vector2(262, 240), new Vector2(310, 115), new Vector2(410, 10),
            new Vector2(420, -120), new Vector2(320, -205), new Vector2(210, -190), new Vector2(135, -265), new Vector2(105, -375),
            new Vector2(50, -425), new Vector2(8, -385)
        };

        private static readonly Rect Link = new Rect(-314f, -7f, 135f, 14f); // проезд с площадки на дрифт-трассу
        private static readonly Vector2[] DriftLoop =
        {
            new Vector2(-320, -120), new Vector2(-320, -20), new Vector2(-322, 70), new Vector2(-345, 140), new Vector2(-400, 165),
            new Vector2(-455, 135), new Vector2(-482, 75), new Vector2(-528, 32), new Vector2(-584, 45), new Vector2(-612, 100),
            new Vector2(-658, 132), new Vector2(-706, 102), new Vector2(-710, 38), new Vector2(-664, -12), new Vector2(-604, -48),
            new Vector2(-584, -108), new Vector2(-540, -158), new Vector2(-478, -172), new Vector2(-410, -192), new Vector2(-352, -196),
            new Vector2(-324, -170)
        };

        private static readonly string[] LinkNames = { "south", "north", "valley", "field", "grove", "hills" };

        private static District Name(string title, float x, float z) => new District { title = title, place = new Vector3(x, 0f, z) };

        // Картинки карты и светящийся материал меток: игра берёт их из Resources.
        private static void ConfigureMap()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/Map" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                bool relief = path.EndsWith("relief.png");
                if (importer.wrapMode == TextureWrapMode.Clamp && importer.mipmapEnabled && importer.maxTextureSize == (relief ? 2048 : 256)) continue;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.alphaIsTransparency = !relief;
                importer.mipmapEnabled = true;
                importer.maxTextureSize = relief ? 2048 : 256;
                importer.textureCompression = relief ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            const string marker = "Assets/Resources/Map/Marker.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(marker) == null)
                AssetDatabase.CreateAsset(new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Art/Shaders/Marker.shader")), marker);
        }

        [MenuItem("Tools/Apex Racing/Rebuild Proving Ground")]
        public static void Build()
        {
            wetRoads.Clear();
            PropMaker.Forget();
            ConfigurePipeline();
            ConfigureTextures();
            ConfigureLayers();
            ConfigureMap();
            foreach (string cube in new[] { "SkyReflection", "SkyReflectionDay", "SkyReflectionNight", "GarageReflection" }) ConfigureReflection(cube);
            CarBuilder.ConfigureModel();
            CarBuilder.ConfigureSounds();
            GarageBuilder.ConfigureProps();
            CityBuilder.ConfigureTextures();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Соединительные дороги: сначала запоминаем, где они кончаются, чтобы там не вырос отбойник или щит.
            MountainRoads.Gates.Clear();
            MountainRoads.Mains.Clear();
            MountainRoads.Joining.Clear();
            RallyScenery.Ways.Clear();
            foreach (string link in LinkNames)
            {
                float[] n = MountainRoads.LinkPoints(link);
                for (int i = 0; i + 2 < n.Length; i += 3) RallyScenery.Ways.Add(new Vector3(n[i], n[i + 1], n[i + 2]));
                MountainRoads.Joining.Add(Enumerable.Range(0, n.Length / 3).Select(i => new Vector3(n[i * 3], n[i * 3 + 1], n[i * 3 + 2])).ToArray());
                MountainRoads.Gates.Add(new Vector3(n[0], n[1], n[2]));
                MountainRoads.Gates.Add(new Vector3(n[n.Length - 3], n[n.Length - 2], n[n.Length - 1]));
            }

            TrackPath path = BuildRoad();
            Rally rally = WorldBuilder.Build();
            BuildPad();
            DriftCourse course = BuildDriftTrack();
            BuildRails(path, "Rails");
            BuildRails(course.Path, "DriftRails");
            BuildScenery();
            BuildTrackside(path, course);
            var lamps = new List<Light>();
            BuildMasts(path, 15, lamps);
            BuildMasts(course.Path, 11, lamps);
            DayTime dayTime = BuildLight();
            Vehicle car = CarBuilder.Build(new Vector3(0f, 0.05f, -20f));
            GameSession session = BuildGame(car, path, course, dayTime);
            session.rally = rally;
            var notes = session.gameObject.AddComponent<RallyHud>();
            notes.session = session;
            session.city = CityBuilder.Build(dayTime, lamps, session);
            MountainRoads.Mains.AddRange(new[] { path, course.Path, rally.path });
            TrackPath pass = MountainRoads.Build("pass", 9.2f, false, rally.terrain, WorldBuilder.Read<float>("pass"));
            TrackPath forest = MountainRoads.Build("forest", 11.2f, true, rally.terrain, WorldBuilder.Read<float>("forest"));
            TrackPath country = MountainRoads.Build("country", 8.8f, false, rally.terrain, WorldBuilder.Read<float>("country"));
            session.links = LinkNames.Select(link => MountainRoads.Build(link, 8f, false, rally.terrain, MountainRoads.LinkPoints(link), true)).ToArray();
            MountainRoads.TrimLand(rally.terrain, new[] { pass, forest, country }.Concat(session.links));
            Countryside.Build(rally.terrain, country, session.links);
            City city = session.city;
            session.courses = new[]
            {
                new Course { id = "track", area = Area.Ground, title = "Полигон", about = "Скоростное кольцо с длинной прямой", path = path, startLine = new Vector3(0f, 0f, -15f) },
                new Course { id = "city", area = Area.City, title = "Город", about = "Короткий круг по западным кварталам", path = city.circuit, startLine = city.startLine, barriers = city.barriers },
                new Course { id = "rally", area = Area.Rally, title = "Ралли", about = "Грунт, холмы и трамплины", path = rally.path, startLine = rally.StartLine },
                new Course { id = "pass", area = Area.Pass, title = "Перевал", about = "Горная дорога: шпильки и подъём почти на 200 метров", path = pass, startLine = pass.Point(MountainRoads.StartIndex) },
                new Course { id = "forest", area = Area.Forest, title = "Лесное кольцо", about = "Узкий асфальт и крутые повороты один за другим", path = forest, startLine = forest.Point(MountainRoads.StartIndex) },
                new Course { id = "cityring", area = Area.City, title = "Большое кольцо", about = "Через весь город: 16 поворотов под прямым углом", path = city.ring, startLine = city.ringStart, barriers = city.ringBarriers },
                new Course { id = "country", area = Area.Country, title = "Сельское кольцо", about = "Между полями и через деревню: быстрые повороты и узкая улица", path = country, startLine = country.Point(MountainRoads.StartIndex) }
            };
            session.districts = new[]
            {
                Name("Полигон", 170f, 420f), Name("Дрифт-трасса", -520f, 230f), Name("Деловой центр", 1290f, 170f), Name("Старый город", 850f, -10f),
                Name("Пригород", 950f, -340f), Name("Промзона", 1510f, -340f), Name("Поля", 1540f, -960f), Name("Деревня", 1590f, -1400f),
                Name("Перевал", 160f, -960f), Name("Лес", -1230f, -60f), Name("Холмы", 620f, 1330f), Name("Озеро", -940f, 1520f)
            };
            dayTime.trackLamps = lamps.ToArray();
            dayTime.wetRoads = wetRoads.ToArray();

            EditorSceneManager.SaveScene(scene, ScenePath);
            LoadingBuilder.UseScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[SETUP] Proving ground built");
        }

        public static readonly List<Renderer> wetRoads = new List<Renderer>();

        private static TrackPath BuildRoad()
        {
            var paint = new MeshTools();
            // Отметки каждые 100 м и финиш четверти мили.
            for (int i = 1; i <= 7; i++) paint.Flat(new Vector3(0f, 0.013f, -15f + i * 100f), 2.2f, 0.25f);
            paint.Flat(new Vector3(0f, 0.014f, -15f + 402.3f), RoadWidth - 1.2f, 0.6f);
            StartLine(paint, new Vector3(0f, 0.014f, -15f));
            return BuildTrack("Track", "", Loop, paint);
        }

        // Шашечки. Линия идёт поперёк оси X.
        private static void StartLine(MeshTools paint, Vector3 center)
        {
            for (int x = 0; x < 12; x++)
                for (int z = 0; z < 2; z++)
                    if ((x + z) % 2 == 0)
                        paint.Flat(center + new Vector3(-5.5f + x, 0f, -1f + z), 1f, 1f);
        }

        // Дорога по замкнутой линии: асфальт, белые края, бордюры в поворотах.
        private static TrackPath BuildTrack(string title, string prefix, Vector2[] loop, MeshTools paint)
        {
            Vector3[] points = SamplePath(loop);
            var pathObject = new GameObject(title + " Path");
            var path = pathObject.AddComponent<TrackPath>();
            path.points = points;
            path.spacing = Spacing;
            path.width = RoadWidth;

            var road = new MeshTools();
            var kerb = new MeshTools();
            float half = RoadWidth * 0.5f;
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 a = points[i], b = path.Point(i + 1);
                Vector3 sideA = Side(path, i), sideB = Side(path, i + 1);
                Strip(road, a, b, sideA, sideB, -half, half, 0f, 0f);
                Strip(paint, a, b, sideA, sideB, -half + 0.35f, -half + 0.5f, 0.012f, 0.012f);
                Strip(paint, a, b, sideA, sideB, half - 0.5f, half - 0.35f, 0.012f, 0.012f);

                float curve = Mathf.Max(Mathf.Abs(path.Curvature(i)), Mathf.Abs(path.Curvature(i + 2)), Mathf.Abs(path.Curvature(i - 2)));
                if (curve < 1f / 160f) continue;
                for (int k = 0; k < 2; k++) // красно-белые бордюры в поворотах
                {
                    float from = k * 0.5f, to = from + 0.5f;
                    Vector3 pa = Vector3.Lerp(a, b, from), pb = Vector3.Lerp(a, b, to);
                    Vector3 sa = Vector3.Slerp(sideA, sideB, from), sb = Vector3.Slerp(sideA, sideB, to);
                    Strip(kerb, pa, pb, sa, sb, half, half + 1f, 0.004f, 0.055f, k);
                    Strip(kerb, pa, pb, sa, sb, -half - 1f, -half, 0.055f, 0.004f, k);
                }
            }

            wetRoads.Add(Wet(CreateMesh(title + " Road", road.Save(prefix + "Road"), 1f, 1f, Asphalt("Asphalt", 0.12f)), "WetTrack", 0.6f, 0.75f));
            CreateMesh(title + " Paint", paint.Save(prefix + "RoadPaint"), null, null, Paint("LinePaint", new Color(0.82f, 0.82f, 0.8f)));
            CreateMesh(title + " Kerbs", kerb.Save(prefix + "Kerbs"), 0.95f, 1.1f, Paint("KerbRed", new Color(0.62f, 0.05f, 0.04f)), Paint("KerbWhite", new Color(0.8f, 0.8f, 0.78f)));
            return path;
        }

        // Дрифт-трасса к западу от площадки: быстрый вход и связка поворотов с радиусом 27–55 м.
        private static DriftCourse BuildDriftTrack()
        {
            var paint = new MeshTools();
            StartLine(paint, new Vector3(DriftLoop[0].x, 0.034f, DriftLoop[0].y));
            TrackPath path = BuildTrack("Drift Track", "Drift", DriftLoop, paint);
            var course = path.gameObject.AddComponent<DriftCourse>();

            var link = new MeshTools(); // проезд от площадки
            link.Flat(new Vector3(Link.center.x, 0.004f, Link.center.y), Link.width, Link.height);
            CreateMesh("Drift Link", link.Save("DriftLink"), 1f, 1f, Asphalt("Asphalt", 0.12f));

            // Повороты находим сами: подряд идущие точки, где дорога заметно гнётся в одну сторону.
            var clips = new List<Vector3>();
            var zones = new List<DriftCourse.Zone>();
            int count = path.points.Length;
            for (int i = 0; i < count; i++)
            {
                if (Mathf.Abs(path.Curvature(i)) < 1f / 90f) continue;
                float turn = Mathf.Sign(path.Curvature(i));
                int end = i, apex = i;
                while (end < count && path.Curvature(end) * turn >= 1f / 90f)
                {
                    if (path.Curvature(end) * turn > path.Curvature(apex) * turn) apex = end;
                    end++;
                }
                if (end - i >= 5) clips.Add(path.Point(apex) + Side(path, apex) * (turn * (path.width * 0.5f + 0.5f)));
                // В длинных поворотах после вершины задняя ось должна пройти у внешнего края.
                if (end - i >= 15) zones.Add(new DriftCourse.Zone { from = apex + 3, to = Mathf.Min(count - 1, apex + 13), side = -turn });
                i = end;
            }
            course.clips = clips.ToArray();
            course.zones = zones.ToArray();
            Debug.Log($"[SETUP] Drift track: {clips.Count} clips, {zones.Count} zones");

            Material orange = Paint("ConeOrange", new Color(0.9f, 0.22f, 0.03f));
            var hatch = new MeshTools();
            foreach (DriftCourse.Zone zone in zones)
                for (int i = zone.from; i < zone.to; i++)
                    for (int k = 0; k < 2; k++)
                    {
                        Vector3 a = path.Point(i), b = path.Point(i + 1), sa = Side(path, i) * zone.side, sb = Side(path, i + 1) * zone.side;
                        float inner = path.width * 0.5f - DriftCourse.ZoneInner, outer = path.width * 0.5f - DriftCourse.ZoneOuter;
                        Hatch(hatch, a, b, sa, sb, k * 0.5f, k * 0.5f + 0.16f, inner, outer, 0.5f);
                        if (k == 0) Hatch(hatch, a, b, sa, sb, 0f, 1f, inner - 0.12f, inner, 0f);
                    }
            CreateMesh("Drift Zones", hatch.Save("DriftZones"), null, null, orange);

            var parent = new GameObject("Drift Scenery").transform;
            Mesh cone = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Art/Meshes/Cone.asset");
            foreach (Vector3 clip in clips)
            {
                Cone(parent, cone, orange, clip);
                parent.GetChild(parent.childCount - 1).localScale = new Vector3(1.7f, 2.4f, 1.7f);
            }

            Material wall = Paint("BuildingWall", new Color(0.5f, 0.52f, 0.54f));
            Material glass = Metal("BuildingGlass", new Color(0.05f, 0.07f, 0.09f), 0.8f);
            Material stripe = Paint("BuildingOrange", new Color(0.85f, 0.3f, 0.05f));
            // Судейская вышка в центре, откуда видны все повороты.
            var tower = new Vector3(-545f, 0f, -45f);
            Block(parent, "Judge Base", wall, tower + Vector3.up * 2.4f, new Vector3(9f, 4.8f, 7f));
            Block(parent, "Judge Room", glass, tower + Vector3.up * 6.1f, new Vector3(10f, 2.6f, 8f));
            Block(parent, "Judge Roof", stripe, tower + Vector3.up * 7.6f, new Vector3(11.5f, 0.35f, 9.5f));
            return course;
        }

        // Поперечная полоса внутри одного отрезка дороги, со скосом вдоль движения.
        private static void Hatch(MeshTools mesh, Vector3 a, Vector3 b, Vector3 sideA, Vector3 sideB, float from, float to, float inner, float outer, float lean)
        {
            Vector3 At(float along, float across) =>
                Vector3.LerpUnclamped(a, b, along) + Vector3.SlerpUnclamped(sideA, sideB, along) * across + Vector3.up * 0.011f;
            Vector3 p0 = At(from, inner), p1 = At(to, inner), p2 = At(to + lean, outer), p3 = At(from + lean, outer);
            // Лицевая сторона должна смотреть вверх с обеих сторон дороги.
            if (Vector3.Cross(p1 - p0, p2 - p0).y > 0f) mesh.Quad(p0, p1, p2, p3, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            else mesh.Quad(p3, p2, p1, p0, Vector2.right, Vector2.one, Vector2.up, Vector2.zero);
        }

        private static Vector3[] SamplePath(Vector2[] loop)
        {
            var dense = new List<Vector3>();
            int count = loop.Length;
            for (int i = 0; i < count; i++)
            {
                Vector2 p0 = loop[(i + count - 1) % count], p1 = loop[i], p2 = loop[(i + 1) % count], p3 = loop[(i + 2) % count];
                for (int s = 0; s < 60; s++)
                {
                    Vector2 point = CatmullRom(p0, p1, p2, p3, s / 60f);
                    dense.Add(new Vector3(point.x, 0.02f, point.y));
                }
            }
            return Resample(dense, Spacing);
        }

        // Точки замкнутой линии через равные промежутки.
        public static Vector3[] Resample(List<Vector3> dense, float spacing)
        {
            float length = 0f;
            for (int i = 0; i < dense.Count; i++) length += Vector3.Distance(dense[i], dense[(i + 1) % dense.Count]);
            int total = Mathf.RoundToInt(length / spacing);
            float step = length / total;

            var points = new List<Vector3>();
            float walked = 0f, next = 0f;
            for (int i = 0; i < dense.Count && points.Count < total; i++)
            {
                Vector3 a = dense[i], b = dense[(i + 1) % dense.Count];
                float part = Vector3.Distance(a, b);
                while (next <= walked + part && points.Count < total)
                {
                    points.Add(Vector3.Lerp(a, b, (next - walked) / part));
                    next += step;
                }
                walked += part;
            }
            Debug.Log($"[SETUP] Track length {length:0} m");
            return points.ToArray();
        }

        // Центростремительный сплайн: не делает петель на неравных отрезках.
        private static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float t0 = 0f, t1 = t0 + Mathf.Sqrt((p1 - p0).magnitude), t2 = t1 + Mathf.Sqrt((p2 - p1).magnitude), t3 = t2 + Mathf.Sqrt((p3 - p2).magnitude);
            float u = Mathf.Lerp(t1, t2, t);
            Vector2 a1 = (t1 - u) / (t1 - t0) * p0 + (u - t0) / (t1 - t0) * p1;
            Vector2 a2 = (t2 - u) / (t2 - t1) * p1 + (u - t1) / (t2 - t1) * p2;
            Vector2 a3 = (t3 - u) / (t3 - t2) * p2 + (u - t2) / (t3 - t2) * p3;
            Vector2 b1 = (t2 - u) / (t2 - t0) * a1 + (u - t0) / (t2 - t0) * a2;
            Vector2 b2 = (t3 - u) / (t3 - t1) * a2 + (u - t1) / (t3 - t1) * a3;
            return (t2 - u) / (t2 - t1) * b1 + (u - t1) / (t2 - t1) * b2;
        }

        private static Vector3 Side(TrackPath path, int index) => Vector3.Cross(Vector3.up, path.Direction(index)).normalized;

        private static void Strip(MeshTools mesh, Vector3 a, Vector3 b, Vector3 sideA, Vector3 sideB, float left, float right,
            float leftHeight, float rightHeight, int part = 0)
        {
            Vector3 al = a + sideA * left + Vector3.up * leftHeight, ar = a + sideA * right + Vector3.up * rightHeight;
            Vector3 bl = b + sideB * left + Vector3.up * leftHeight, br = b + sideB * right + Vector3.up * rightHeight;
            mesh.Quad(al, bl, br, ar, MeshTools.Ground(al), MeshTools.Ground(bl), MeshTools.Ground(br), MeshTools.Ground(ar), part);
        }

        private static void BuildPad()
        {
            var pad = new MeshTools();
            pad.Flat(new Vector3(Pad.center.x, 0.008f, Pad.center.y), Pad.width, Pad.height);
            CreateMesh("Drift Pad", pad.Save("Pad"), 1f, 1f, Asphalt("Asphalt", 0.12f));

            var lines = new MeshTools();
            var center = new Vector3(-120f, 0.016f, 60f);
            foreach (float radius in new[] { 18f, 34f }) Ring(lines, center, radius, 0.16f);
            for (int i = 0; i < 9; i++) lines.Flat(new Vector3(-45f, 0.016f, -5f + i * 16f), 1.4f, 0.14f);
            CreateMesh("Pad Lines", lines.Save("PadLines"), null, null, Paint("LinePaint", new Color(0.82f, 0.82f, 0.8f)));

            // Конусы: змейка и круг.
            Mesh cone = ConeMesh();
            Material orange = Paint("ConeOrange", new Color(0.9f, 0.22f, 0.03f));
            var parent = new GameObject("Cones").transform;
            for (int i = 0; i < 9; i++) Cone(parent, cone, orange, new Vector3(-45f, 0.01f, -5f + i * 16f));
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * Mathf.PI * 2f;
                Cone(parent, cone, orange, new Vector3(center.x + Mathf.Cos(a) * 16.5f, 0.01f, center.z + Mathf.Sin(a) * 16.5f));
            }
        }

        private static void Ring(MeshTools mesh, Vector3 center, float radius, float width)
        {
            const int steps = 96;
            for (int i = 0; i < steps; i++)
            {
                Vector3 At(int k, float r)
                {
                    float a = -k / (float)steps * Mathf.PI * 2f;
                    return center + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                }
                Vector3 a = At(i, radius), b = At(i, radius + width), c = At(i + 1, radius + width), d = At(i + 1, radius);
                mesh.Quad(a, b, c, d, MeshTools.Ground(a), MeshTools.Ground(b), MeshTools.Ground(c), MeshTools.Ground(d));
            }
        }

        private static Mesh ConeMesh()
        {
            var mesh = new MeshTools();
            const int steps = 20;
            float[] radii = { 0.19f, 0.19f, 0.135f, 0.03f, 0f };
            float[] heights = { 0f, 0.03f, 0.035f, 0.5f, 0.5f };
            for (int level = 0; level < 4; level++)
                for (int i = 0; i < steps; i++)
                {
                    Vector3 At(int k, int l)
                    {
                        float a = k / (float)steps * Mathf.PI * 2f;
                        return new Vector3(Mathf.Cos(a) * radii[l], heights[l], Mathf.Sin(a) * radii[l]);
                    }
                    mesh.Quad(At(i, level), At(i, level + 1), At(i + 1, level + 1), At(i + 1, level), Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                }
            return mesh.Save("Cone");
        }

        private static void Cone(Transform parent, Mesh mesh, Material material, Vector3 position)
        {
            var cone = new GameObject("Cone", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider), typeof(LooseProp));
            cone.transform.SetParent(parent);
            cone.layer = GameOptions.DetailLayer;
            cone.transform.position = position;
            cone.GetComponent<MeshFilter>().sharedMesh = mesh;
            cone.GetComponent<MeshRenderer>().sharedMaterial = material;
            var collider = cone.GetComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            collider.convex = true;
        }

        // Отбойники по обе стороны. Пропуски у площадки и там, где рядом проходит другая часть трассы.
        private static void BuildRails(TrackPath path, string meshName)
        {
            MeshTools rail = new MeshTools(), wall = new MeshTools();
            const float offset = RoadWidth * 0.5f + 7f;
            float[] profileOut = { 0f, 0.05f, 0f, 0.05f, 0f };       // волна отбойника
            float[] profileUp = { 0.42f, 0.50f, 0.58f, 0.66f, 0.74f };
            for (int i = 0; i < path.points.Length; i++)
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 a = path.Point(i) + Side(path, i) * (side * offset), b = path.Point(i + 1) + Side(path, i + 1) * (side * offset);
                    if (Blocked(path, i, a) || Blocked(path, i + 1, b)) continue;
                    Vector3 inA = -Side(path, i) * side, inB = -Side(path, i + 1) * side;
                    for (int k = 0; k < 4; k++)
                    {
                        Vector3 a0 = a + inA * profileOut[k] + Vector3.up * profileUp[k], a1 = a + inA * profileOut[k + 1] + Vector3.up * profileUp[k + 1];
                        Vector3 b0 = b + inB * profileOut[k] + Vector3.up * profileUp[k], b1 = b + inB * profileOut[k + 1] + Vector3.up * profileUp[k + 1];
                        TwoSided(rail, a0, a1, b1, b0);
                    }
                    // Машина скользит по гладкой стенке: о волну, стойки и стыки отрезков она бы цеплялась и разворачивалась.
                    Vector3 up = Vector3.up * 1.2f, front = a + inA * 0.05f, next = b + inB * 0.05f;
                    if (Vector3.Dot(Vector3.Cross(up, next - front), inA) > 0f) wall.Quad(front, front + up, next + up, next, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                    else wall.Quad(next, next + up, front + up, front, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                    Vector3 along = (b - a).normalized * 0.06f;
                    Vector3 back = -inA * 0.06f;
                    TwoSided(rail, a - along + back, a - along + back + Vector3.up * 0.72f, a + along + back + Vector3.up * 0.72f, a + along + back);
                }
            CreateMesh("Guard " + meshName, rail.Save(meshName), 0.4f, 1f, Metal("RailMetal", new Color(0.55f, 0.57f, 0.6f), 0.55f))
                .GetComponent<MeshCollider>().sharedMesh = wall.Save(meshName + "Wall");
            GameObject.Find("Guard " + meshName).AddComponent<Solid>().matter = Matter.Metal;
        }

        private static bool Blocked(TrackPath path, int index, Vector3 point)
        {
            if (point.x > Pad.xMin - 4f && point.x < Pad.xMax + 4f && point.z > Pad.yMin - 4f && point.z < Pad.yMax + 4f) return true;
            if (point.x > Link.xMin - 12f && point.x < Link.xMax && point.z > Link.yMin - 1f && point.z < Link.yMax + 1f) return true;
            Rect city = CityBuilder.Link;                // выезд в город
            if (point.x > city.xMin - 12f && point.x < city.xMax && point.z > city.yMin - 1f && point.z < city.yMax + 1f) return true;
            if (MountainRoads.AtGate(point, 13f) || MountainRoads.NearLink(point, 6.5f)) return true;
            int nearest = path.NearestIndex(point);
            return Vector3.Distance(path.Point(nearest), point) < RoadWidth * 0.5f + 5.5f;
        }

        private static void TwoSided(MeshTools mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            mesh.Quad(a, b, c, d, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            mesh.Quad(d, c, b, a, Vector2.right, Vector2.one, Vector2.up, Vector2.zero);
        }

        private static GameObject dragFinish;

        private static void BuildScenery()
        {
            var parent = new GameObject("Scenery").transform;
            Material steel = Metal("MastSteel", new Color(0.4f, 0.42f, 0.45f), 0.45f);
            Material dark = Paint("GantryDark", new Color(0.06f, 0.07f, 0.08f));
            Material wall = Paint("BuildingWall", new Color(0.5f, 0.52f, 0.54f));
            Material glass = Metal("BuildingGlass", new Color(0.05f, 0.07f, 0.09f), 0.8f);
            Material orange = Paint("BuildingOrange", new Color(0.85f, 0.3f, 0.05f));

            // Стартовая арка.
            Block(parent, "Gantry Left", steel, new Vector3(-8.6f, 3.6f, -14f), new Vector3(0.5f, 7.2f, 0.5f));
            Block(parent, "Gantry Right", steel, new Vector3(8.6f, 3.6f, -14f), new Vector3(0.5f, 7.2f, 0.5f));
            Block(parent, "Gantry Top", dark, new Vector3(0f, 6.7f, -14f), new Vector3(17.7f, 1.3f, 0.7f));
            Block(parent, "Gantry Stripe", orange, new Vector3(0f, 5.95f, -14f), new Vector3(17.7f, 0.16f, 0.74f));
            PropMaker.FinishSign(parent, new Vector3(0f, 6.7f, -14f), 1.2f, true);

            // Финиш четверти мили: арка стоит только на время драга, на круге она сбивала бы с толку.
            var end = new GameObject("Drag Finish").transform;
            const float line = -15f + 402.34f;
            foreach (float x in new[] { -8.6f, 8.6f }) Block(end, "Post", steel, new Vector3(x, 3.6f, line), new Vector3(0.5f, 7.2f, 0.5f));
            Block(end, "Top", dark, new Vector3(0f, 6.7f, line), new Vector3(17.7f, 1.7f, 0.7f));
            Block(end, "Stripe", orange, new Vector3(0f, 5.75f, line), new Vector3(17.7f, 0.2f, 0.74f));
            PropMaker.FinishSign(end, new Vector3(0f, 6.7f, line), 1.6f, false);
            // Клетка во всю ширину дороги видна издалека.
            var cells = new MeshTools();
            for (int x = 0; x < 12; x++)
                for (int z = 0; z < 4; z++)
                    if ((x + z) % 2 == 0) cells.Flat(new Vector3(-5.5f + x, 0.016f, line - 1.5f + z), 1f, 1f);
            PropMaker.Shape(end, "Checkers", cells.Save("DragFinishLine"), Vector3.zero, Quaternion.identity, PropMaker.White);
            end.gameObject.AddComponent<Solid>().matter = Matter.Metal;
            end.gameObject.SetActive(false);
            dragFinish = end.gameObject;

            // Боксы справа от старта.
            for (int i = 0; i < 6; i++)
            {
                float z = 30f + i * 14f;
                Block(parent, "Garage", wall, new Vector3(34f, 3f, z), new Vector3(14f, 6f, 13.6f));
                Block(parent, "Garage Door", dark, new Vector3(26.95f, 1.9f, z), new Vector3(0.12f, 3.8f, 9f));
                Block(parent, "Garage Window", glass, new Vector3(26.95f, 4.9f, z), new Vector3(0.12f, 1.1f, 11.5f));
            }
            Block(parent, "Garage Roof", orange, new Vector3(33.2f, 6.15f, 65f), new Vector3(16.5f, 0.3f, 84.5f));
            foreach (Transform part in parent)
                if (part.name.StartsWith("Gantry") || part.name == "Garage Door") part.gameObject.AddComponent<Solid>().matter = Matter.Metal;
        }

        // Жизнь вокруг трасс: реклама вдоль отбойников, покрышки и щиты на вылетах, флаги, трибуны, барьеры, бочки у боксов.
        private static void BuildTrackside(TrackPath track, DriftCourse drift)
        {
            var parent = new GameObject("Trackside").transform;
            Material ads = PropMaker.Ads(), black = PropMaker.Rubber, white = Paint("TyreWhite", new Color(0.75f, 0.75f, 0.73f), 0.25f), red = Paint("TyreRed", new Color(0.6f, 0.04f, 0.03f), 0.25f);
            Color[] cloths = { new Color(0.8f, 0.06f, 0.04f), new Color(0.95f, 0.62f, 0.03f), new Color(0.03f, 0.2f, 0.6f), new Color(0.85f, 0.85f, 0.83f) };
            Material Cloth(int n) => Paint("FlagCloth" + n % cloths.Length, cloths[n % cloths.Length], 0.15f);

            foreach (TrackPath path in new[] { track, drift.Path })
            {
                int count = path.points.Length, number = 0;
                float half = path.width * 0.5f;
                Vector3 Spot(int i, float side, float away) => path.Point(i) + Side(path, i) * (side * (half + away)) + Vector3.down * 0.02f;
                Quaternion Inward(int i, float side) => Quaternion.LookRotation(Side(path, i) * -side);

                for (int i = 0; i < count; i++)
                {
                    float bend = path.Curvature(i), outside = bend > 0f ? -1f : 1f;
                    bool corner = Mathf.Abs(bend) > 1f / 90f;
                    // Щиты вплотную к отбойнику: машина прижалась — щит отлетел.
                    if (i % 2 == 0)
                        foreach (float side in new[] { -1f, 1f })
                        {
                            if (corner && side == outside) continue;
                            if (i / 24 % 2 == (side > 0f ? 0 : 1)) continue;            // ряды по 24 точки чередуются с пустыми местами
                            Vector3 p = Spot(i, side, 6.35f);
                            if (!Blocked(path, i, Spot(i, side, 7f))) PropMaker.AdBoard(parent, p, Inward(i, side), number++ / 4, ads);
                        }
                    // На внешней стороне поворота — стена из покрышек: белые и красные через одну.
                    if (corner && !Blocked(path, i, Spot(i, outside, 7f)))
                        for (int k = 0; k < 4; k++)
                        {
                            Vector3 a = Vector3.Lerp(Spot(i, outside, 6.3f), Spot(i + 1, outside, 6.3f), k / 4f);
                            PropMaker.Tyres(parent, a, Quaternion.Euler(0f, k * 40f, 0f), (i + k) % 4 == 0 ? red : (i + k) % 4 == 2 ? white : black);
                        }
                    // Метры до поворота и щит со стрелкой на входе.
                    if (corner && Mathf.Abs(path.Curvature(i - 1)) <= 1f / 90f && !Blocked(path, i, Spot(i + 4, outside, 7f)))
                    {
                        Quaternion turn = Quaternion.LookRotation((-path.Direction(i) - Side(path, i) * (outside * 0.4f)).normalized);
                        PropMaker.ArrowBoard(parent, Spot(i + 4, outside, 5.2f), turn, Vector3.Dot(turn * Vector3.right, Side(path, i) * -outside) > 0f);
                    }
                    if (i % 30 == 0)
                        foreach (float side in new[] { -1f, 1f })
                            if (!Blocked(path, i, Spot(i, side, 9f))) PropMaker.Flag(parent, Spot(i, side, 8.4f), Quaternion.LookRotation(path.Direction(i)), Cloth(i / 30 + (side > 0f ? 1 : 0)));
                }
            }

            // Боксы: бочки, ящики, покрышки, барьеры.
            for (int i = 0; i < 6; i++)
            {
                float z = 30f + i * 14f;
                for (int k = 0; k < 3; k++) PropMaker.Tyres(parent, new Vector3(25.9f, 0f, z + 5.2f + k * 0.68f), Quaternion.identity, black);
                PropMaker.Model(parent, i % 2 == 0 ? "Barrel_01" : "barrel_03", new Vector3(25.7f, 0f, z - 5.3f), i * 40f, Matter.Tin, 20f, 0.4f);
                PropMaker.Model(parent, "wooden_crate_01", new Vector3(25.4f, 0f, z - 6.3f), i * 25f, Matter.Wood, 9f, 0f);
                PropMaker.Flag(parent, new Vector3(24f, 0f, z + 7f), Quaternion.identity, Cloth(i));
                PropMaker.Sawhorse(parent, new Vector3(21.5f, 0f, z), Quaternion.Euler(0f, 90f, 0f));
            }
            // Вывеска над стартом и рекламные щиты за ограждением.
            var top = new MeshTools();
            for (int k = 0; k < 3; k++)
                foreach (float face in new[] { 180f, 0f })
                    PropMaker.Box(top, new Vector3(-5.6f + k * 5.6f, 7.9f, -14f), new Vector3(5.4f, 1.5f, 0.3f), Quaternion.Euler(0f, face, 0f), 0, PropMaker.Banner(k * 3 + 1), 1);
            CreateMesh("Gantry Ads", top.Save("GantryAds"), null, null, PropMaker.Dark, PropMaker.Ads("BannersLit", 0f));

            Grandstand(parent, new Vector3(-20f, 0f, -75f), 90f, 1);
            Grandstand(parent, new Vector3(-20f, 0f, 175f), 90f, 2);
            Grandstand(parent, new Vector3(-20f, 0f, 215f), 90f, 3);
            Grandstand(parent, new Vector3(-545f, 0f, -72f), 180f, 4);
            Grandstand(parent, new Vector3(-300f, 0f, 60f), -90f, 5);
            for (int k = 0; k < 6; k++)
            {
                int i = track.points.Length * (k * 2 + 1) / 13;
                Vector3 p = track.Point(i) + Side(track, i) * (track.width * 0.5f + 13f);
                if (!Blocked(track, i, p)) PropMaker.Billboard(parent, p, Quaternion.LookRotation(-track.Direction(i) - Side(track, i) * 0.5f), k + 2, PropMaker.Ads("BannersLit", 0f), false);   // ночью светится вместе с городскими
            }
            Debug.Log($"[SETUP] Trackside things: {parent.childCount}");
        }

        // Трибуна со зрителями. Лицом смотрит по +Z своего поворота.
        private static void Grandstand(Transform parent, Vector3 place, float turn, int seed)
        {
            const int rows = 9, seats = 44;
            var random = new System.Random(seed);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var stand = new MeshTools();
            var people = new MeshTools();
            const float wide = 31f;
            for (int r = 0; r < rows; r++)
            {
                float y = 1.1f + r * 0.48f, z = -r * 0.85f;
                PropMaker.Box(stand, new Vector3(0f, y * 0.5f, z), new Vector3(wide, y, 0.85f), Quaternion.identity, 0);
                PropMaker.Box(stand, new Vector3(0f, y + 0.2f, z - 0.2f), new Vector3(wide - 0.4f, 0.4f, 0.36f), Quaternion.identity, r % 2 == 0 ? 1 : 2);
                for (int s = 0; s < seats; s++)
                {
                    if (random.NextDouble() < 0.22) continue;
                    float x = (s - (seats - 1) * 0.5f) * (wide - 1f) / seats + R(-0.08f, 0.08f);
                    bool up = random.NextDouble() < 0.3;
                    float seat = y + (up ? 0.75f : 0.4f), tall = R(0.52f, 0.62f);
                    Quaternion lean = Quaternion.Euler(R(-6f, 10f), R(-25f, 25f), R(-4f, 4f));
                    Vector3 at = new Vector3(x, seat, z - (up ? 0.05f : 0.15f));
                    int shirt = random.Next(6);
                    PropMaker.Box(people, at + Vector3.up * (tall * 0.5f), new Vector3(0.40f, tall, 0.24f), lean, shirt);
                    PropMaker.Box(people, at + Vector3.up * (tall + 0.16f), new Vector3(0.18f, 0.24f, 0.2f), lean, random.Next(3) == 0 ? 7 : 6);
                    PropMaker.Box(people, at + new Vector3(0f, tall + 0.27f, -0.03f), new Vector3(0.2f, 0.1f, 0.21f), lean, random.Next(3) == 0 ? shirt : 8);
                    if (up) PropMaker.Box(people, at + new Vector3(0f, -0.36f, 0f), new Vector3(0.32f, 0.76f, 0.2f), Quaternion.identity, 9);
                    else PropMaker.Box(people, at + new Vector3(0f, 0.06f, 0.25f), new Vector3(0.34f, 0.15f, 0.45f), Quaternion.identity, 9);
                    if (random.NextDouble() < 0.3)                // руки вверх
                        foreach (float side in new[] { -1f, 1f })
                            PropMaker.Box(people, at + new Vector3(side * 0.24f, tall + 0.12f, 0f), new Vector3(0.09f, 0.56f, 0.09f), Quaternion.Euler(0f, 0f, -side * R(5f, 35f)), shirt);
                }
            }
            float back = -rows * 0.85f - 0.1f;
            PropMaker.Box(stand, new Vector3(0f, 7.9f, back * 0.5f), new Vector3(wide + 1f, 0.16f, rows * 0.85f + 2.5f), Quaternion.Euler(-5f, 0f, 0f), 3);
            foreach (float x in new[] { -wide * 0.5f, -wide * 0.17f, wide * 0.17f, wide * 0.5f }) PropMaker.Box(stand, new Vector3(x, 3.9f, back), new Vector3(0.24f, 7.8f, 0.24f), Quaternion.identity, 3);
            for (int k = 0; k < 6; k++) PropMaker.Box(stand, new Vector3((k - 2.5f) * wide / 6f, 0.62f, 0.5f), new Vector3(wide / 6f - 0.06f, 1.2f, 0.08f), Quaternion.identity, 3, PropMaker.Banner(k + seed), 4);

            Material concrete = Textured("StandConcrete", "painted_concrete", new Color(0.62f, 0.62f, 0.62f), 0.4f, 1f);
            GameObject item = CreateMesh("Grandstand", stand.Save("Grandstand" + seed), null, null, concrete, Paint("SeatRed", new Color(0.55f, 0.05f, 0.04f), 0.4f), Paint("SeatWhite", new Color(0.7f, 0.7f, 0.68f), 0.4f), PropMaker.Dark, PropMaker.Ads());
            item.transform.SetPositionAndRotation(place, Quaternion.Euler(0f, turn, 0f));
            item.transform.SetParent(parent);
            var box = item.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 2f, back * 0.5f + 0.3f);
            box.size = new Vector3(wide, 4f, rows * 0.85f + 0.6f);
            Color[] shirts = { new Color(0.7f, 0.06f, 0.05f), new Color(0.05f, 0.16f, 0.5f), new Color(0.75f, 0.74f, 0.7f), new Color(0.85f, 0.5f, 0.04f), new Color(0.07f, 0.07f, 0.08f), new Color(0.06f, 0.35f, 0.2f) };
            var looks = new List<Material>();
            for (int k = 0; k < 6; k++) looks.Add(Paint("Shirt" + k, shirts[k], 0.05f));
            looks.Add(Paint("Skin0", new Color(0.62f, 0.4f, 0.29f), 0.15f));
            looks.Add(Paint("Skin1", new Color(0.3f, 0.17f, 0.11f), 0.15f));
            looks.Add(Paint("Hair", new Color(0.05f, 0.035f, 0.025f), 0.2f));
            looks.Add(Paint("Jeans", new Color(0.06f, 0.09f, 0.16f), 0.05f));
            GameObject crowd = CreateMesh("Crowd", people.Save("Crowd" + seed), null, null, looks.ToArray());
            crowd.transform.SetPositionAndRotation(place, Quaternion.Euler(0f, turn, 0f));
            crowd.transform.SetParent(parent);
        }

        // Мачты освещения за ограждением вдоль всей трассы. Ночью светят, а включает их DayTime.
        private static void BuildMasts(TrackPath path, int every, List<Light> lamps)
        {
            var parent = new GameObject("Masts").transform;
            Material steel = Metal("MastSteel", new Color(0.4f, 0.42f, 0.45f), 0.45f);
            Material dark = Paint("GantryDark", new Color(0.06f, 0.07f, 0.08f));
            Material glow = LampMaterial();
            for (int i = every / 2; i < path.points.Length; i += every)
            {
                // Снаружи поворота: оттуда свет не слепит водителя.
                float side = path.Curvature(i) > 0.002f ? -1f : 1f;
                Vector3 toRoad = Side(path, i) * -side;
                Vector3 foot = path.Point(i) - toRoad * (path.width * 0.5f + 9.6f);
                if (Blocked(path, i, foot)) continue;
                Vector3 head = foot + toRoad * 5f + Vector3.up * 11.8f;
                Quaternion turn = Quaternion.LookRotation(toRoad);
                Block(parent, "Mast", steel, foot + Vector3.up * 6f, new Vector3(0.22f, 12f, 0.22f));
                Block(parent, "Mast Arm", steel, foot + toRoad * 2.4f + Vector3.up * 11.95f, new Vector3(0.14f, 0.14f, 4.9f)).rotation = turn;
                Block(parent, "Lamp", dark, head, new Vector3(0.5f, 0.14f, 1.1f)).rotation = turn;
                Block(parent, "Lamp Glass", glow, head + Vector3.down * 0.08f, new Vector3(0.42f, 0.03f, 1f)).rotation = turn;

                var lamp = new GameObject("Lamp Light", typeof(Light)).GetComponent<Light>();
                lamp.transform.SetParent(parent);
                lamp.transform.position = head + Vector3.down * 0.2f;
                lamp.transform.rotation = Quaternion.LookRotation(Vector3.down + toRoad * 0.35f, path.Direction(i));
                lamp.type = LightType.Spot;
                lamp.color = new Color(1f, 0.86f, 0.66f);
                lamp.intensity = 1100f;
                lamp.range = 42f;
                lamp.spotAngle = 142f;
                lamp.innerSpotAngle = 70f;
                lamp.shadows = LightShadows.None;
                lamp.cullingMask = ~(1 << GarageLayer);
                lamp.enabled = false;
                lamps.Add(lamp);
            }
            Debug.Log($"[SETUP] Masts: {parent.childCount / 5}");
        }

        // Влажная плёнка поверх готовой дороги.
        public static Renderer Wet(GameObject road, string material, float power, float sky)
        {
            var film = new GameObject("Wet", typeof(MeshFilter), typeof(MeshRenderer)) { isStatic = true };
            film.transform.SetParent(road.transform, false);
            film.GetComponent<MeshFilter>().sharedMesh = road.GetComponent<MeshFilter>().sharedMesh;
            Material look = GetMaterial(material, "ApexRacing/WetRoad");
            look.shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Art/Shaders/WetRoad.shader");
            look.SetFloat("_Power", power);
            look.SetFloat("_SkyPart", sky);
            look.renderQueue = -1;
            var renderer = film.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = look;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return renderer;
        }

        public static Material LampMaterial()
        {
            Material material = Paint("LampGlow", new Color(0.7f, 0.7f, 0.68f), 0.6f);
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            material.SetColor("_EmissionColor", Color.black);
            return material;
        }

        public static Transform Block(Transform parent, string name, Material material, Vector3 position, Vector3 size)
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(parent);
            block.transform.position = position;
            block.transform.localScale = size;
            block.GetComponent<MeshRenderer>().sharedMaterial = material;
            block.isStatic = true;
            return block.transform;
        }

        private static Cubemap Reflection(string name) => AssetDatabase.LoadAssetAtPath<Cubemap>(SkyFolder + name + ".hdr");
        private static Texture2D SkyPicture(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(SkyFolder + name + ".hdr");

        // Без запекания: рассеянный свет задан цветами неба, отражения — кубической копией того же снимка.
        // Запекание на встроенной Radeon роняет видеодрайвер.
        private static DayTime BuildLight()
        {
            Material sky = GetMaterial("Sky", "Skybox/Panoramic");
            sky.SetTexture("_MainTex", SkyPicture("kloppenheim_06_puresky_4k"));
            sky.SetFloat("_Exposure", 0.62f);
            sky.SetFloat("_Rotation", 0f);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fog = true;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.lightmapBakeType = LightmapBakeType.Realtime;
            RenderSettings.sun = sun;

            var dayTime = new GameObject("Day Time").AddComponent<DayTime>();
            dayTime.sun = sun;
            dayTime.skybox = sky;
            dayTime.lampMaterial = LampMaterial();
            dayTime.looks = new[]
            {
                new DayTime.Look
                {
                    name = "День", sky = SkyPicture("kloofendal_48d_partly_cloudy_puresky_4k"), reflection = Reflection("SkyReflectionDay"),
                    skyPower = 1.05f, reflectionPower = 0.5f,
                    ambientSky = new Color(0.60f, 0.72f, 0.92f) * 0.95f, ambientEquator = new Color(0.62f, 0.66f, 0.72f) * 0.75f, ambientGround = new Color(0.24f, 0.24f, 0.22f),
                    fog = new Color(0.66f, 0.72f, 0.80f), fogDensity = 0.00038f,
                    sunColor = new Color(1f, 0.96f, 0.89f), sunPower = 3.4f, sunAngles = SunRotation(0.595f, 44f).eulerAngles, exposure = 0.22f,
                    shadowTint = new Color(0.48f, 0.495f, 0.525f), lightTint = new Color(0.52f, 0.505f, 0.48f), saturation = 20f, contrast = 8f
                },
                new DayTime.Look
                {
                    // Солнце на снимке — доля ширины 0.675. Свет поднят чуть выше диска, чтобы тени были длинными, но не бесконечными.
                    name = "Закат", sky = SkyPicture("sunset_fire_4k"), reflection = Reflection("SkyReflection"),
                    skyPower = 0.85f, reflectionPower = 0.5f,
                    ambientSky = new Color(0.56f, 0.60f, 0.80f) * 0.95f, ambientEquator = new Color(0.86f, 0.68f, 0.60f) * 0.72f, ambientGround = new Color(0.30f, 0.25f, 0.22f),
                    fog = new Color(0.90f, 0.66f, 0.50f), fogDensity = 0.00055f,
                    sunColor = new Color(1f, 0.70f, 0.40f), sunPower = 5f, sunAngles = SunRotation(0.675f, 10.5f).eulerAngles, exposure = 0.6f,
                    smoke = new Color(0.90f, 0.78f, 0.72f), windows = 0.85f, lampGlow = 0.5f,
                    shadowTint = new Color(0.47f, 0.48f, 0.54f), lightTint = new Color(0.54f, 0.50f, 0.46f), saturation = 10f, contrast = 6f
                },
                new DayTime.Look
                {
                    name = "Ночь", sky = SkyPicture("night_city_4k"), reflection = Reflection("SkyReflectionNight"),
                    skyPower = 1.05f, reflectionPower = 0.5f,
                    ambientSky = new Color(0.15f, 0.20f, 0.34f), ambientEquator = new Color(0.17f, 0.17f, 0.25f), ambientGround = new Color(0.075f, 0.07f, 0.085f),
                    fog = new Color(0.13f, 0.14f, 0.21f), fogDensity = 0.0011f,
                    sunColor = new Color(0.50f, 0.66f, 1f), sunPower = 1.1f, sunAngles = SunRotation(0.30f, 38f).eulerAngles, exposure = 1.12f,
                    smoke = new Color(0.17f, 0.175f, 0.21f), lamps = true, windows = 1.7f, wet = 0.14f,
                    shadowTint = new Color(0.45f, 0.48f, 0.56f), lightTint = new Color(0.53f, 0.51f, 0.47f), saturation = 16f, contrast = 6f
                }
            };
            dayTime.garageLook = new DayTime.Look
            {
                name = "Гараж", reflection = Reflection("GarageReflection"), reflectionPower = 0.32f,
                ambientSky = new Color(0.34f, 0.35f, 0.37f), ambientEquator = new Color(0.26f, 0.26f, 0.27f), ambientGround = new Color(0.15f, 0.145f, 0.14f),
                exposure = 0.55f
            };

            var volume = new GameObject("Post Processing").AddComponent<Volume>();
            volume.isGlobal = true;
            const string profilePath = "Assets/Settings/ProvingGroundProfile.asset";
            AssetDatabase.DeleteAsset(profilePath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, profilePath);
            var tone = Add<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.ACES); // плотные тени и мягкие света, как в кино
            var bloom = Add<Bloom>(profile);
            bloom.intensity.Override(0.5f);
            bloom.threshold.Override(1.1f);
            bloom.scatter.Override(0.72f);
            var color = Add<ColorAdjustments>(profile);
            color.postExposure.Override(0.25f);
            color.contrast.Override(0f);
            color.saturation.Override(14f);
            Add<WhiteBalance>(profile).temperature.Override(5f);
            Add<SplitToning>(profile).balance.Override(0f);
            var vignette = Add<Vignette>(profile);
            vignette.intensity.Override(0.22f);
            var blur = Add<MotionBlur>(profile);
            blur.mode.Override(MotionBlurMode.CameraAndObjects); // машина в кадре остаётся резкой
            blur.intensity.Override(0.22f);
            blur.clamp.Override(0.03f);       // иначе фон размазывается по краям кузова
            volume.sharedProfile = profile;
            dayTime.volume = volume;
            return dayTime;
        }

        // Направление света для точки панорамы. Центр картинки в Skybox/Panoramic смотрит по +X.
        private static Quaternion SunRotation(float horizontal, float height)
        {
            float azimuth = 90f + (horizontal - 0.5f) * 360f;
            Vector3 toSun = Quaternion.Euler(-height, azimuth, 0f) * Vector3.forward;
            return Quaternion.LookRotation(-toSun);
        }

        // Обработка снимков. Отдельный профиль нужен ещё и сборке: по нему она узнаёт, какие шейдеры понадобятся.
        private static Volume PhotoVolume()
        {
            var volume = new GameObject("Photo Processing").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.enabled = false;
            const string path = "Assets/Settings/PhotoProfile.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var blur = Add<DepthOfField>(profile);
            blur.mode.Override(DepthOfFieldMode.Bokeh);
            blur.bladeCount.Override(7);
            Add<ColorAdjustments>(profile);
            Add<WhiteBalance>(profile).temperature.Override(0f);
            Add<Vignette>(profile).intensity.Override(0.22f);
            var film = Add<FilmGrain>(profile);
            film.type.Override(FilmGrainLookup.Medium1);
            film.intensity.Override(0f);
            volume.sharedProfile = profile;
            return volume;
        }

        private static T Add<T>(VolumeProfile profile) where T : VolumeComponent
        {
            T component = profile.Add<T>();
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        private static GameSession BuildGame(Vehicle car, TrackPath path, DriftCourse course, DayTime dayTime)
        {
            var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            var view = cameraObject.GetComponent<Camera>();
            view.nearClipPlane = 0.15f;
            view.farClipPlane = 5200f;
            var data = view.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var chase = cameraObject.AddComponent<ChaseCamera>();
            chase.target = car;

            const string panelPath = "Assets/UI/GamePanel.asset";
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(panelPath);
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, panelPath);
            }
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/UI/GameTheme.tss");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0.5f;
            EditorUtility.SetDirty(panel);

            var gameObject = new GameObject("Game");
            var document = gameObject.AddComponent<UIDocument>();
            document.panelSettings = panel;
            var hud = gameObject.AddComponent<Hud>();
            hud.vehicle = car;
            hud.meter = car.GetComponent<PerformanceMeter>();
            hud.numberFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Fonts/SofiaSansExtraCondensed-ExtraBoldItalic.ttf");
            hud.textFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Fonts/SofiaSansSemiCondensed-Medium.ttf");

            var session = gameObject.AddComponent<GameSession>();
            session.car = car;
            session.driver = car.GetComponent<KeyboardDriver>();
            session.path = path;
            session.chaseCamera = chase;
            session.meter = hud.meter;
            session.hud = hud;
            var garage = gameObject.AddComponent<GarageScreen>();
            garage.session = session;
            garage.numberFont = hud.numberFont;
            session.garage = garage;

            session.driftCourse = course;
            session.drift = car.GetComponent<DriftScore>();
            session.drift.course = course;
            var driftHud = gameObject.AddComponent<DriftHud>();
            driftHud.score = session.drift;
            driftHud.numberFont = hud.numberFont;
            driftHud.clipSound = CarBuilder.Sound("Shots/clip");
            driftHud.bankSound = CarBuilder.Sound("Shots/bank");
            driftHud.lostSound = CarBuilder.Sound("Shots/lost");
            driftHud.startSound = CarBuilder.Sound("Shots/countdown");
            session.driftHud = driftHud;

            var visual = car.GetComponent<CarVisual>();
            chase.visual = visual;
            chase.room = GarageBuilder.Build(view);
            dayTime.car = visual;
            dayTime.view = cameraObject.transform;
            session.dayTime = dayTime;
            session.room = chase.room;
            session.numberFont = hud.numberFont;
            session.document = document;
            var menu = gameObject.AddComponent<MainMenu>();
            menu.session = session;
            menu.numberFont = hud.numberFont;
            session.menu = menu;

            var demo = gameObject.AddComponent<DemoRun>();
            demo.session = session;
            demo.document = document;
            demo.view = view;
            BuildRaces(gameObject, session, dayTime, hud.numberFont);

            session.replay = gameObject.AddComponent<Replay>();
            session.replay.session = session;
            session.photo = gameObject.AddComponent<PhotoMode>();
            session.photo.session = session;
            session.photo.volume = PhotoVolume();
            return session;
        }

        // Соперники, светофор для драга, призрак и правила заездов.
        private static void BuildRaces(GameObject game, GameSession session, DayTime dayTime, Font font)
        {
            var race = game.AddComponent<RaceControl>();
            race.session = session;
            session.race = race;
            race.rivals = new Vehicle[5];
            for (int i = 0; i < race.rivals.Length; i++)
            {
                race.rivals[i] = CarBuilder.Build(new Vector3(20f, 0.05f, -60f - i * 8f), true);
                race.rivals[i].name = "Rival " + (i + 1);
            }
            dayTime.otherCars = race.rivals.Select(rival => rival.GetComponent<CarVisual>()).ToArray();
            race.dragFinish = dragFinish;
            race.tree = BuildDragTree(new Vector3(0f, 0f, race.startLine.z + 9f));

            var flags = new GameObject("Checkpoint Flags").AddComponent<GateFlags>();
            flags.session = session;
            flags.material = GetMaterial("GateFlag", "Universal Render Pipeline/Unlit");
            race.ghost = new GameObject("Ghost").AddComponent<GhostCar>();
            Material ghost = Paint("Ghost", new Color(0.35f, 0.75f, 1f, 0.2f), 0.4f);
            SetBlend(ghost, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha);
            ghost.EnableKeyword("_EMISSION");
            ghost.SetColor("_EmissionColor", new Color(0.05f, 0.16f, 0.26f));
            race.ghost.material = ghost;

            var raceHud = game.AddComponent<RaceHud>();
            raceHud.session = session;
            raceHud.numberFont = font;
            raceHud.tickSound = CarBuilder.Sound("Shots/countdown");
            raceHud.goSound = CarBuilder.Sound("Shots/go");
            raceHud.foulSound = CarBuilder.Sound("Shots/lost");
        }

        // «Ёлка» стоит между дорожками лицом к машинам.
        private static DragTree BuildDragTree(Vector3 place)
        {
            var tree = new GameObject("Drag Tree").AddComponent<DragTree>();
            tree.transform.position = place;
            Material dark = Paint("GantryDark", new Color(0.06f, 0.07f, 0.08f));
            Block(tree.transform, "Post", dark, place + new Vector3(0f, 1.5f, 0f), new Vector3(0.12f, 3f, 0.12f)).gameObject.isStatic = false;
            Block(tree.transform, "Board", dark, place + new Vector3(0f, 1.95f, -0.05f), new Vector3(0.86f, 2.2f, 0.12f)).gameObject.isStatic = false;
            Material Bulb(string name, Color glow)
            {
                Material material = Paint("Bulb" + name, new Color(0.12f, 0.12f, 0.12f), 0.7f);
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", glow);
                return material;
            }
            tree.off = Bulb("Off", Color.black);
            tree.white = Bulb("White", new Color(1.6f, 1.6f, 1.5f));
            tree.amber = Bulb("Amber", new Color(2.6f, 1.1f, 0.03f));
            tree.green = Bulb("Green", new Color(0.03f, 2.2f, 0.25f));
            tree.red = Bulb("Red", new Color(2.8f, 0.05f, 0.03f));
            tree.bulbs = new Renderer[DragTree.Bulbs * 2];
            for (int i = 0; i < tree.bulbs.Length; i++)
            {
                GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(bulb.GetComponent<Collider>());
                bulb.name = "Bulb";
                bulb.transform.SetParent(tree.transform);
                bulb.transform.position = place + new Vector3(i < DragTree.Bulbs ? -0.22f : 0.22f, 2.85f - i % DragTree.Bulbs * 0.35f, -0.12f);
                bulb.transform.localScale = new Vector3(0.27f, 0.27f, 0.14f);
                bulb.GetComponent<MeshRenderer>().sharedMaterial = tree.off;
                tree.bulbs[i] = bulb.GetComponent<MeshRenderer>();
            }
            return tree;
        }

        // --- Материалы ---

        public static Material GetMaterial(string name, string shader)
        {
            string path = $"Assets/Art/Materials/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = Shader.Find(shader);
            EditorUtility.SetDirty(material);
            return material;
        }

        public static Material Paint(string name, Color color, float smoothness = 0.35f)
        {
            Material material = GetMaterial(name, "Universal Render Pipeline/Lit");
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", 0f);
            return material;
        }

        public static Material Metal(string name, Color color, float smoothness)
        {
            Material material = Paint(name, color, smoothness);
            material.SetFloat("_Metallic", 0.85f);
            return material;
        }

        // Полупрозрачный материал для дыма и следов: цвет и прозрачность задают вершины.
        public static Material Transparent(string name, string texturePath, bool soft)
        {
            Material material = GetMaterial(name, "Universal Render Pipeline/Particles/Unlit");
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            material.SetColor("_BaseColor", Color.white);
            SetBlend(material, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.renderQueue = (int)RenderQueue.Transparent + (soft ? 10 : 0); // дым рисуется поверх следов
            if (soft)
            {
                // Дым плавно исчезает у земли и кузова, а не обрывается линией.
                material.SetFloat("_SoftParticlesEnabled", 1f);
                material.SetVector("_SoftParticleFadeParams", new Vector4(0f, 1f / 0.8f, 0f, 0f));
                material.EnableKeyword("_SOFTPARTICLES_ON");
                // Прямо перед камерой дым тает: иначе на старте не видно ни машины, ни дороги.
                material.SetFloat("_CameraFadingEnabled", 1f);
                material.SetVector("_CameraFadeParams", new Vector4(1.2f, 1f / 4.8f, 0f, 0f));
                material.EnableKeyword("_FADING_ON");
            }
            return material;
        }

        // Светящийся материал: складывается с тем, что под ним. Для огня и искр.
        public static Material Additive(string name, string texturePath)
        {
            Material material = Transparent(name, texturePath, false);
            SetBlend(material, BlendMode.SrcAlpha, BlendMode.One);
            material.SetFloat("_Blend", 2f);
            material.SetColor("_BaseColor", new Color(6f, 6f, 6f, 1f));
            material.renderQueue = (int)RenderQueue.Transparent + 20;
            return material;
        }

        public static void SetBlend(Material material, BlendMode source, BlendMode target)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)source);
            material.SetFloat("_DstBlend", (float)target);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetShaderPassEnabled("ShadowCaster", false);
            material.SetShaderPassEnabled("DepthOnly", false);
            material.renderQueue = (int)RenderQueue.Transparent;
        }

        private static Material Asphalt(string name, float tiling) =>
            Textured(name, "asphalt_track", new Color(1.55f, 1.85f, 2.1f), tiling, 1f);

        public static Material Textured(string name, string texture, Color tint, float tiling, float normal)
        {
            Material material = GetMaterial(name, "Universal Render Pipeline/Lit");
            string prefix = $"Assets/Art/Textures/{texture}_";
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "diff_2k.jpg"));
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "nor_gl_2k.jpg"));
            material.EnableKeyword("_NORMALMAP");
            material.SetFloat("_BumpScale", normal);
            material.SetColor("_BaseColor", tint);
            material.SetFloat("_Smoothness", texture == "asphalt_track" ? 0.14f : 0.05f);
            material.SetFloat("_Metallic", 0f);
            material.SetTextureScale("_BaseMap", Vector2.one * tiling);
            return material;
        }

        private static GameObject CreateMesh(string name, Mesh mesh, float? grip, float? drag, params Material[] materials)
        {
            var item = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)) { isStatic = true };
            item.GetComponent<MeshFilter>().sharedMesh = mesh;
            item.GetComponent<MeshRenderer>().sharedMaterials = materials;
            if (!grip.HasValue) return item;
            item.AddComponent<MeshCollider>().sharedMesh = mesh;
            var surface = item.AddComponent<Surface>();
            surface.grip = grip.Value;
            surface.rollingDrag = drag ?? 1f;
            return item;
        }

        private static void ConfigureTextures()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art/Textures" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Contains("/City/")) continue;    // их настраивает CityBuilder
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                bool isNormal = path.Contains("_nor_");
                var type = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                bool isColor = path.Contains("_diff_");
                if (importer.textureType == type && importer.sRGBTexture == (isColor || isNormal && importer.sRGBTexture) && importer.anisoLevel == 8) continue;
                importer.textureType = type;
                if (!isNormal) importer.sRGBTexture = isColor;
                importer.anisoLevel = 8;
                importer.SaveAndReimport();
            }
            foreach (string path in new[] { SmokePath, MarkPath, "Assets/Art/Effects/Glow.png", "Assets/Art/Effects/Headlight.png" })
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                if (importer.alphaIsTransparency && importer.anisoLevel == 8) continue;
                importer.alphaIsTransparency = true;
                importer.anisoLevel = 8;
                importer.wrapMode = path == MarkPath ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }

            foreach (string name in new[] { "kloppenheim_06_puresky_4k", "kloofendal_48d_partly_cloudy_puresky_4k", "sunset_fire_4k", "night_city_4k" })
            {
                var sky = (TextureImporter)AssetImporter.GetAtPath(SkyFolder + name + ".hdr");
                if (sky.maxTextureSize == 4096 && !sky.mipmapEnabled) continue;
                sky.maxTextureSize = 4096;
                sky.mipmapEnabled = false;
                sky.wrapModeU = TextureWrapMode.Repeat;
                sky.wrapModeV = TextureWrapMode.Clamp;
                sky.SaveAndReimport();
            }
        }

        private static void ConfigureLayers()
        {
            var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layers = tags.FindProperty("layers");
            layers.GetArrayElementAtIndex(GarageLayer).stringValue = "Garage";
            layers.GetArrayElementAtIndex(CarLayer).stringValue = "Car";
            layers.GetArrayElementAtIndex(GameOptions.DetailLayer).stringValue = "Detail";
            layers.GetArrayElementAtIndex(GameOptions.PoleLayer).stringValue = "Pole";
            tags.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureReflection(string name)
        {
            // Файлы готовит Tools/Textures/make_reflections.py
            var importer = (TextureImporter)AssetImporter.GetAtPath(SkyFolder + name + ".hdr");
            if (importer.textureShape == TextureImporterShape.TextureCube) return;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.textureShape = TextureImporterShape.TextureCube;
            settings.generateCubemap = TextureImporterGenerateCubemap.Cylindrical;
            settings.cubemapConvolution = TextureImporterCubemapConvolution.Specular; // шершавые материалы отражают размыто
            settings.seamlessCubemap = true;
            settings.mipmapEnabled = true;
            importer.SetTextureSettings(settings);
            importer.maxTextureSize = 512;
            importer.SaveAndReimport();
        }

        private static void ConfigurePipeline()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            pipeline.shadowDistance = 140f;
            pipeline.shadowCascadeCount = 4;
            pipeline.msaaSampleCount = 4;
            pipeline.supportsHDR = true;
            pipeline.supportsCameraDepthTexture = true; // нужна мягкому дыму
            // Без этого сборка выбросит шейдеры STP, и выбор STP в параметрах сломает картинку. Настоящий режим ставит GameOptions.
            pipeline.upscalingFilter = UpscalingFilterSelection.STP;
            var data = new SerializedObject(pipeline);
            data.FindProperty("m_LightProbeSystem").intValue = 0;
            // Видеокарта сама отбирает видимые предметы и рисует одинаковые одной командой. Без этого в городе 15 тысяч команд на кадр.
            data.FindProperty("m_GPUResidentDrawerMode").intValue = 1;
            data.FindProperty("m_GPUResidentDrawerEnableOcclusionCullingInCameras").boolValue = true;
            data.FindProperty("m_SmallMeshScreenPercentage").floatValue = 0.4f;
            data.FindProperty("m_MainLightShadowmapResolution").intValue = 2048;
            data.FindProperty("m_SoftShadowsSupported").boolValue = true;
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);
            // В сборке должны остаться варианты шейдеров для такого рисования (2 — оставить все).
            var graphics = new SerializedObject(GraphicsSettings.GetGraphicsSettings());
            graphics.FindProperty("m_BrgStripping").intValue = 2;
            graphics.ApplyModifiedPropertiesWithoutUndo();

            // Затенение щелей считаем по готовой глубине: иначе вся сцена рисуется ещё раз только ради него.
            foreach (ScriptableRendererFeature feature in pipeline.rendererDataList[0].rendererFeatures)
            {
                var shade = new SerializedObject(feature);
                if (shade.FindProperty("m_Settings.AfterOpaque") == null) continue;
                shade.FindProperty("m_Settings.AfterOpaque").boolValue = true;
                shade.FindProperty("m_Settings.Source").intValue = 0;
                shade.FindProperty("m_Settings.NormalSamples").intValue = 1;
                shade.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(feature);
            }
            var player = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            SerializedProperty batching = player.FindProperty("m_BuildTargetBatching");
            for (int i = 0; i < batching.arraySize; i++) batching.GetArrayElementAtIndex(i).FindPropertyRelative("m_StaticBatching").boolValue = false;
            player.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
