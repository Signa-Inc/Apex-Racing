using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ApexRacing.EditorTools
{
    // Асфальтовые дороги в холмах: горный перевал и лесное кольцо. Путь и рельеф под ними считает Tools/World/make_world.py.
    public static class MountainRoads
    {
        private static Terrain land;
        private static System.Random dice;
        private static float Roll(float a, float b) => a + (float)dice.NextDouble() * (b - a);
        private static float Land(Vector3 p) => land.SampleHeight(p) + land.transform.position.y;

        // Где одна дорога вливается в другую: здесь нет ни отбойников, ни щитов, ни краевой линии.
        public static readonly List<Vector3> Gates = new List<Vector3>();
        public static bool AtGate(Vector3 p, float reach) => Gates.Any(g => (g.x - p.x) * (g.x - p.x) + (g.z - p.z) * (g.z - p.z) < reach * reach);

        // --- Съезды ---
        // Соединительная дорога подходит к главной вровень и уходит под её полотно: край остаётся ровным, и ничто не лежит сверху.
        public static readonly List<TrackPath> Mains = new List<TrackPath>();
        public static readonly List<Vector3[]> Joining = new List<Vector3[]>();
        private const float LinkHalf = 4f, Flare = 4.5f, FlareLength = 6f, MeetReach = 14f;

        // Сколько метров до края ближайшей главной дороги (минус — уже на ней) и какой она здесь высоты.
        private static float ToMain(Vector3 p, out float height)
        {
            float best = 1e3f;
            height = 0f;
            foreach (TrackPath main in Mains)
            {
                if (main.open && !DragwayBuilder.AtWay(p)) continue;        // съезд идёт рядом с драг-полосой, но ниже: её высота важна только у проёма
                int i = main.NearestIndex(p);
                Vector3 off = p - main.Point(i);
                float along = Vector3.Dot(off, main.Direction(i)), across = Mathf.Abs(Vector3.Dot(off, main.Side(i)));
                if (Mathf.Abs(along) > main.spacing * 1.5f || across - main.width * 0.5f >= best) continue;
                best = across - main.width * 0.5f;
                height = Mathf.LerpUnclamped(main.Point(i).y, main.Point(along > 0f ? i + 1 : i - 1).y, Mathf.Abs(along) / main.spacing);
            }
            return best;
        }

        // Точки съезда. Если он не дотянул до главной дороги, продлеваем до её середины.
        public static float[] LinkPoints(string id)
        {
            var line = new List<Vector3>();
            float[] n = WorldBuilder.Read<float>(id);
            for (int i = 0; i + 2 < n.Length; i += 3) line.Add(new Vector3(n[i], n[i + 1], n[i + 2]));
            for (int end = 0; end < 2; end++)
            {
                Vector3 tip = line[line.Count - 1], best = tip;
                float closest = 25f;
                foreach (string main in new[] { "pass", "forest", "country" })
                {
                    float[] m = WorldBuilder.Read<float>(main);
                    for (int i = 0; i + 2 < m.Length; i += 3)
                    {
                        var q = new Vector3(m[i], m[i + 1], m[i + 2]);
                        float far = Vector2.Distance(new Vector2(q.x, q.z), new Vector2(tip.x, tip.z));
                        if (far >= closest) continue;
                        closest = far;
                        best = q;
                    }
                }
                if (closest < 25f && closest > 4.5f)
                {
                    int more = Mathf.Max(1, Mathf.RoundToInt(closest / 4f));
                    for (int i = 1; i <= more; i++) line.Add(Vector3.Lerp(tip, best, i / (float)more));
                }
                line.Reverse();
            }
            return line.SelectMany(p => new[] { p.x, p.y, p.z }).ToArray();
        }

        // Рядом ли полотно съезда: на нём ничего не ставим.
        public static bool NearLink(Vector3 p, float reach) => Joining.Any(line => Enumerable.Range(0, line.Length - 1).Any(i => ToSegment(p, line[i], line[i + 1]) < reach));

        private static float ToSegment(Vector3 p, Vector3 from, Vector3 to)
        {
            Vector2 a = new Vector2(from.x, from.z), b = new Vector2(to.x, to.z), q = new Vector2(p.x, p.z), way = b - a;
            return Vector2.Distance(q, a + way * Mathf.Clamp01(Vector2.Dot(q - a, way) / way.sqrMagnitude));
        }

        // Съезд не вылезает по ту сторону главной дороги: дальше её середины точек нет. from — точка на самом съезде.
        private static Vector3 Inside(Vector3 p, Vector3 from)
        {
            foreach (TrackPath main in Mains)
            {
                int i = main.NearestIndex(p);
                Vector3 middle = main.Point(i), side = main.Side(i);
                if ((middle - p).sqrMagnitude > 400f) continue;
                float here = Vector3.Dot(p - middle, side), there = Vector3.Dot(from - middle, side);
                if (here * there < 0f) return p - side * here;
            }
            return p;
        }

        // sunk — прятать ли под полотно главной дороги: сетку прячем, а путь остаётся вровень.
        private static Vector3 Meet(Vector3 p, bool sunk = true)
        {
            float away = ToMain(p, out float height);
            if (away < MeetReach) p.y = away < 0f ? height - (sunk ? 0.06f + 0.3f * Mathf.Clamp01(-away / 1.5f) : 0f) : Mathf.Lerp(height, p.y, Mathf.SmoothStep(0f, 1f, away / MeetReach));
            return p;
        }

        // У главной дороги съезд расширяется закруглениями.
        private static float Widen(float away) => away >= FlareLength ? 0f : Flare * (1f - Mathf.Sqrt(1f - Mathf.Pow(1f - Mathf.Clamp01(away / FlareLength), 2f)));

        // Обочина главной дороги не должна лежать на съезде: под ним она ныряет вниз.
        private static float UnderLink(Vector3 p, float away)
        {
            foreach (Vector3[] line in Joining)
            {
                if ((line[0] - p).sqrMagnitude > 900f && (line[line.Length - 1] - p).sqrMagnitude > 900f) continue;
                for (int i = 0; i + 1 < line.Length; i++)
                {
                    if (ToSegment(p, line[i], line[i + 1]) < LinkHalf + Widen(away) + 1.4f) return 0.45f;
                }
            }
            return 0f;
        }

        // Земля под последними метрами съезда и рядом: чуть ниже полотна, дальше плавно возвращается к склону.
        private static void Settle(TrackPath path)
        {
            TerrainData data = land.terrainData;
            int size = data.heightmapResolution;
            float cell = data.size.x / (size - 1), bottom = land.transform.position.y;
            Vector3 corner = land.transform.position;
            foreach (int end in new[] { 0, path.points.Length - 1 })
            {
                Vector3 middle = path.points[end];
                if (ToMain(middle, out _) > 5f) continue;       // этот конец в городе, там ровно
                const float reach = 60f;
                int x0 = Mathf.Max(0, Mathf.FloorToInt((middle.x - corner.x - reach) / cell)), z0 = Mathf.Max(0, Mathf.FloorToInt((middle.z - corner.z - reach) / cell));
                int n = Mathf.CeilToInt(reach * 2f / cell) + 1;
                float[,] heights = data.GetHeights(x0, z0, n, n);
                for (int z = 0; z < n; z++)
                    for (int x = 0; x < n; x++)
                    {
                        var p = new Vector3(corner.x + (x0 + x) * cell, 0f, corner.z + (z0 + z) * cell);
                        int i = path.NearestIndex(p);
                        Vector3 off = p - path.Point(i);
                        off.y = 0f;
                        float fromEnd = Vector3.Distance(path.Point(i), middle);
                        if (fromEnd > reach - 12f) continue;
                        float along = Vector3.Dot(off, path.Direction(i));
                        p.y = Mathf.LerpUnclamped(path.Point(i).y, path.Point(along > 0f ? i + 1 : i - 1).y, Mathf.Clamp01(Mathf.Abs(along) / path.spacing));
                        float side = off.magnitude, main = ToMain(p, out _), now = heights[z, x] * data.size.y + bottom;
                        float part = Mathf.SmoothStep(1f, 0f, (side - LinkHalf - 3.5f - Widen(main)) / 9f) * Mathf.SmoothStep(1f, 0f, (fromEnd - reach + 24f) / 12f);
                        if (part <= 0f) continue;
                        float wanted = Mathf.Lerp(now, Meet(p).y - 0.22f, part);
                        if (main < 4.5f + cell) wanted = Mathf.Min(now, wanted);        // под главной дорогой землю только опускаем
                        heights[z, x] = (wanted - bottom) / data.size.y;
                    }
                data.SetHeights(x0, z0, heights);
                // И трава на асфальте съезда не растёт.
                float tile = data.size.x / data.detailResolution;
                int gx = Mathf.Max(0, Mathf.FloorToInt((middle.x - corner.x - 30f) / tile)), gz = Mathf.Max(0, Mathf.FloorToInt((middle.z - corner.z - 30f) / tile)), wide = Mathf.CeilToInt(60f / tile);
                for (int layer = 0; layer < data.detailPrototypes.Length; layer++)
                {
                    int[,] grass = data.GetDetailLayer(gx, gz, wide, wide, layer);
                    for (int z = 0; z < wide; z++)
                        for (int x = 0; x < wide; x++)
                        {
                            var p = new Vector3(corner.x + (gx + x + 0.5f) * tile, 0f, corner.z + (gz + z + 0.5f) * tile);
                            Vector3 off = p - path.Point(path.NearestIndex(p));
                            off.y = 0f;
                            if (off.magnitude < LinkHalf + Widen(Mathf.Max(0f, ToMain(p, out _))) + 2.5f) grass[z, x] = 0;
                        }
                    data.SetDetailLayer(gx, gz, layer, grass);
                }
            }
        }

        // Земля нигде не торчит из асфальта: под полотном и рядом с ним она всегда чуть ниже.
        public static void TrimLand(Terrain terrain, IEnumerable<TrackPath> paths)
        {
            TerrainData data = terrain.terrainData;
            int size = data.heightmapResolution, lowered = 0;
            float cell = data.size.x / (size - 1);
            Vector3 corner = terrain.transform.position;
            float[,] heights = data.GetHeights(0, 0, size, size);
            foreach (TrackPath path in paths)
            {
                float near = path.width * 0.5f + cell * 1.45f;
                int reach = Mathf.CeilToInt((near + path.spacing) / cell);
                for (int i = 0; i < path.points.Length; i++)
                {
                    int cx = Mathf.RoundToInt((path.points[i].x - corner.x) / cell), cz = Mathf.RoundToInt((path.points[i].z - corner.z) / cell);
                    for (int z = Mathf.Max(0, cz - reach); z <= Mathf.Min(size - 1, cz + reach); z++)
                        for (int x = Mathf.Max(0, cx - reach); x <= Mathf.Min(size - 1, cx + reach); x++)
                        {
                            Vector3 off = new Vector3(corner.x + x * cell, 0f, corner.z + z * cell) - path.points[i];
                            float along = Vector3.Dot(off, path.Direction(i));
                            if (Mathf.Abs(along) > path.spacing * 0.75f || Mathf.Abs(Vector3.Dot(off, path.Side(i))) > near) continue;
                            float road = path.points[i].y + path.Direction(i).y * along;
                            float most = (road - 0.15f - corner.y) / data.size.y;
                            if (heights[z, x] <= most) continue;
                            heights[z, x] = most;
                            lowered++;
                        }
                }
            }
            data.SetHeights(0, 0, heights);
            EditorUtility.SetDirty(data);
            Debug.Log($"[SETUP] Points of land lowered under roads: {lowered}");
        }

        // kerbs — гоночное кольцо с бордюрами, иначе дорога с отбойниками. open — соединительная дорога от одного места к другому.
        public static TrackPath Build(string id, float width, bool kerbs, Terrain terrain, float[] numbers, bool open = false)
        {
            land = terrain;
            dice = new System.Random(id.Length * 7 + 3);
            string name = char.ToUpper(id[0]) + id.Substring(1);
            Transform parent = new GameObject(name).transform;
            var path = new GameObject(name + " Path").AddComponent<TrackPath>();
            path.transform.SetParent(parent);
            int count = numbers.Length / 3;
            path.points = Enumerable.Range(0, count).Select(i => new Vector3(numbers[i * 3], numbers[i * 3 + 1], numbers[i * 3 + 2])).ToArray();
            path.spacing = Enumerable.Range(0, count).Average(i => Vector3.Distance(path.Point(i), path.Point(i + 1)));
            path.width = width;
            path.open = open;
            if (open)
            {
                path.spacing = Enumerable.Range(0, count - 1).Average(i => Vector3.Distance(path.points[i], path.points[i + 1]));
                for (int i = 0; i < count; i++) path.points[i] = Meet(path.points[i], false);
                Settle(path);
            }
            else Mains.Add(path);
            Pave(parent, name, path, kerbs);
            Rails(parent, name, path, kerbs);
            if (!open) Dress(parent, path, kerbs);
            Debug.Log($"[SETUP] {name}: {count * path.spacing:0} m, height {path.points.Min(p => p.y):0}..{path.points.Max(p => p.y):0} m");
            return path;
        }

        private static Vector3 Spline(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t) =>
            0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));

        private static void Pave(Transform parent, string name, TrackPath path, bool kerbs)
        {
            Material asphalt = ProvingGroundBuilder.Textured("HillAsphalt", "asphalt_track", new Color(1.35f, 1.5f, 1.62f), 0.12f, 1f);
            Material gravel = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/RallyGravel.mat") ?? ProvingGroundBuilder.Paint("RallyGravel", new Color(0.90f, 1.02f, 1.18f), 0.12f);
            int count = path.points.Length - (path.open ? 1 : 0);
            const int piece = 60;                                    // кусок 240 м
            int cut = path.open ? 4 : 2;                             // шаг 2 м, у съездов метр
            float half = path.width * 0.5f;
            for (int from = 0; from < count; from += piece)
            {
                int length = Mathf.Min(piece, count - from) * cut;
                MeshTools road = new MeshTools(), side = new MeshTools(), paint = new MeshTools(), kerb = new MeshTools();
                void Row(int s, out Vector3 center, out Vector3 right)
                {
                    int i = from + s / cut;
                    float t = s % cut / (float)cut;
                    center = Spline(path.Point(i - 1), path.Point(i), path.Point(i + 1), path.Point(i + 2), t);
                    right = Vector3.Slerp(path.Side(i), path.Side(i + 1), t);
                }
                for (int s = 0; s < length; s++)
                {
                    Row(s, out Vector3 a, out Vector3 ra);
                    Row(s + 1, out Vector3 b, out Vector3 rb);
                    float v0 = s * path.spacing / cut, v1 = v0 + path.spacing / cut;
                    void Strip(MeshTools mesh, float x0, float y0, float x1, float y1, float scale = 1f, int part = 0, float from01 = 0f, float to01 = 1f)
                    {
                        Vector3 A = Vector3.Lerp(a, b, from01), B = Vector3.Lerp(a, b, to01), sa = Vector3.Slerp(ra, rb, from01), sb = Vector3.Slerp(ra, rb, to01);
                        mesh.Quad(Lay(A, sa, x0, y0), Lay(B, sb, x0, y0), Lay(B, sb, x1, y1), Lay(A, sa, x1, y1),
                            new Vector2(x0, Mathf.Lerp(v0, v1, from01)) * scale, new Vector2(x0, Mathf.Lerp(v0, v1, to01)) * scale, new Vector2(x1, Mathf.Lerp(v0, v1, to01)) * scale, new Vector2(x1, Mathf.Lerp(v0, v1, from01)) * scale, part);
                    }
                    // Точка полотна: x поперёк, y над ним.
                    Vector3 Lay(Vector3 middle, Vector3 right, float x, float y)
                    {
                        if (!path.open)
                        {
                            Vector3 spot = middle + right * x + Vector3.up * y;
                            return Mathf.Abs(x) < half + 0.95f && y > 0f || Mathf.Abs(x) <= half + 0.01f ? spot : spot + Vector3.down * UnderLink(spot, Mathf.Abs(x) - half);
                        }
                        float away = ToMain(middle, out _), wide = Widen(Mathf.Max(0f, away));
                        int mine = path.NearestIndex(middle);
                        Vector3 from = path.points[mine < path.points.Length / 2 ? Mathf.Min(mine + 6, path.points.Length - 1) : Mathf.Max(mine - 6, 0)];
                        return Meet(Inside(middle + right * (x * (Mathf.Abs(x) >= half ? 1f + wide / Mathf.Abs(x) : 1f + wide / half)), from)) + Vector3.up * y;
                    }
                    int lanes = path.open ? 4 : 1;
                    for (int k = -lanes; k < lanes; k++) Strip(road, half * k / lanes, 0f, half * (k + 1) / lanes, 0f);
                    int index = from + s / cut;
                    float bend = Mathf.Max(Mathf.Abs(path.Curvature(index)), Mathf.Abs(path.Curvature(index + 2)), Mathf.Abs(path.Curvature(index - 2)));
                    bool striped = kerbs && bend > 1f / 130f;
                    float edge = striped ? half + 0.9f : half;
                    // Возле съездов обочина мельче: она должна уйти под чужой асфальт ровно по его краю.
                    int fine = !path.open && NearLink(a, 24f) ? 4 : 1;
                    float top = striped ? 0.05f : 0f;
                    for (int n = 0; n < fine; n++)
                        for (int k = 0; k < fine; k++)
                        {
                            float t0 = n / (float)fine, t1 = (n + 1f) / fine, u0 = k / (float)fine, u1 = (k + 1f) / fine;
                            foreach ((float x0, float y0, float x1, float y1) in new[] { (edge, top, edge + 1.5f, -0.05f), (edge + 1.5f, -0.05f, edge + 3f, -0.7f) })
                            {
                                float xa = Mathf.Lerp(x0, x1, u0), xb = Mathf.Lerp(x0, x1, u1), ya = Mathf.Lerp(y0, y1, u0), yb = Mathf.Lerp(y0, y1, u1);
                                Strip(side, xa, ya, xb, yb, 0.22f, 0, t0, t1);
                                Strip(side, -xb, yb, -xa, ya, 0.22f, 0, t0, t1);
                            }
                        }
                    if (striped)
                        for (int k = 0; k < 2; k++)
                        {
                            Strip(kerb, half, 0.004f, half + 0.9f, 0.055f, 1f, (s + k) % 2, k * 0.5f, k * 0.5f + 0.5f);
                            Strip(kerb, -half - 0.9f, 0.055f, -half, 0.004f, 1f, (s + k) % 2, k * 0.5f, k * 0.5f + 0.5f);
                        }
                    bool gate = path.open ? ToMain(a, out _) < 3f || ToMain(b, out _) < 3f || AtGate(a, half + 5f) : AtGate(a, half + 4f);
                    foreach (float x in new[] { -half + 0.3f, half - 0.42f }) if (!gate) Strip(paint, x, 0.014f, x + 0.12f, 0.014f);
                    // Посередине пунктир, в поворотах перевала — сплошная.
                    if (!kerbs && !(gate && path.open) && (bend > 1f / 90f || s % (cut * 5 / 2) < cut)) Strip(paint, -0.06f, 0.014f, 0.06f, 0.014f);
                }
                string number = (from / piece).ToString();
                GameObject Make(string what, MeshTools mesh, float? grip, float drag, params Material[] looks)
                {
                    var item = new GameObject(name + " " + what, typeof(MeshFilter), typeof(MeshRenderer)) { isStatic = true };
                    item.transform.SetParent(parent);
                    Mesh made = mesh.Save(name + what + number);
                    item.GetComponent<MeshFilter>().sharedMesh = made;
                    item.GetComponent<MeshRenderer>().sharedMaterials = looks;
                    item.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                    if (!grip.HasValue) return item;
                    item.AddComponent<MeshCollider>().sharedMesh = made;
                    var surface = item.AddComponent<Surface>();
                    surface.grip = grip.Value;
                    surface.rollingDrag = drag;
                    return item;
                }
                Make("Road", road, 1f, 1f, asphalt);
                Make("Verge", side, 0.62f, 3f, gravel);
                Make("Paint", paint, null, 0f, PropMaker.White);
                if (kerb.VertexCount > 0) Make("Kerbs", kerb, 0.95f, 1.1f, PropMaker.Red, PropMaker.White);
            }
        }

        // Отбойники там, где за обочиной обрыв, и снаружи поворотов.
        private static void Rails(Transform parent, string name, TrackPath path, bool kerbs)
        {
            int count = path.points.Length;
            float offset = path.width * 0.5f + (kerbs ? 5.5f : 1.9f);
            Material steel = ProvingGroundBuilder.Metal("RailMetal", new Color(0.55f, 0.57f, 0.6f), 0.55f);
            float[] profileOut = { 0f, 0.05f, 0f, 0.05f, 0f }, profileUp = { 0.42f, 0.50f, 0.58f, 0.66f, 0.74f };
            var all = new[] { new bool[count], new bool[count] };
            for (int k = 0; k < 2; k++)
            {
                float side = k == 0 ? -1f : 1f;
                var need = new bool[count];
                for (int i = 0; i < count; i++)
                {
                    float drop = path.Point(i).y - Land(path.Point(i) + path.Side(i) * (side * (path.width * 0.5f + 9f)));
                    float outside = -Mathf.Sign(path.Curvature(i)) * side, bend = Mathf.Abs(path.Curvature(i));
                    need[i] = drop > (kerbs ? 2.4f : 1.3f) || outside > 0f && bend > 1f / (kerbs ? 70f : 110f);
                }
                // Короткие просветы закрываем, одиночные куски выбрасываем.
                for (int i = 0; i < count; i++) all[k][i] = Enumerable.Range(-4, 9).Any(d => need[path.open ? Mathf.Clamp(i + d, 0, count - 1) : (i + d + count) % count]);
                bool[] wide = all[k].ToArray();
                for (int i = 0; i < count; i++)
                {
                    Vector3 p = path.Point(i) + path.Side(i) * (side * offset);
                    Vector3 to = path.Point(path.NearestIndex(p)) - p;
                    to.y = 0f;
                    all[k][i] = wide[i] && to.magnitude > offset - 1.2f && !AtGate(p, offset + 9f) && (path.open || !NearLink(p, 6.5f));            // внутри шпильки рядом уже другой виток
                }
            }
            const int piece = 60;
            for (int from = 0; from < count; from += piece)
            {
                MeshTools rail = new MeshTools(), wall = new MeshTools();
                for (int i = from; i < Mathf.Min(count, from + piece); i++)
                    for (int k = 0; k < 2; k++)
                    {
                        if (path.open && i == count - 1 || !all[k][i] || !all[k][(i + 1) % count]) continue;
                        float side = k == 0 ? -1f : 1f, height = -0.08f;
                        for (int half = 0; half < 2; half++)
                        {
                            Vector3 P(float t) => Spline(path.Point(i - 1), path.Point(i), path.Point(i + 1), path.Point(i + 2), t) + Vector3.Slerp(path.Side(i), path.Side(i + 1), t) * (side * offset) + Vector3.up * height;
                            Vector3 a = P(half * 0.5f), b = P(half * 0.5f + 0.5f);
                            Vector3 inA = -Vector3.Slerp(path.Side(i), path.Side(i + 1), half * 0.5f) * side, inB = -Vector3.Slerp(path.Side(i), path.Side(i + 1), half * 0.5f + 0.5f) * side;
                            for (int n = 0; n < 4; n++)
                                Both(rail, a + inA * profileOut[n] + Vector3.up * profileUp[n], a + inA * profileOut[n + 1] + Vector3.up * profileUp[n + 1],
                                    b + inB * profileOut[n + 1] + Vector3.up * profileUp[n + 1], b + inB * profileOut[n] + Vector3.up * profileUp[n]);
                            Vector3 down = Vector3.down * 0.6f, up = Vector3.up * 1.3f, front = a + inA * 0.05f, next = b + inB * 0.05f;
                            if (Vector3.Dot(Vector3.Cross(up, next - front), inA) > 0f) wall.Quad(front + down, front + up, next + up, next + down, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                            else wall.Quad(next + down, next + up, front + up, front + down, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                            if (half == 0) PropMaker.Box(rail, a - inA * 0.07f + Vector3.up * 0.1f, new Vector3(0.12f, 1.3f, 0.08f), Quaternion.LookRotation(inA));
                        }
                    }
                if (rail.VertexCount == 0) continue;
                var item = new GameObject(name + " Rail", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider)) { isStatic = true };
                item.transform.SetParent(parent);
                item.GetComponent<MeshFilter>().sharedMesh = rail.Save(name + "Rail" + from / piece);
                item.GetComponent<MeshRenderer>().sharedMaterial = steel;
                item.GetComponent<MeshCollider>().sharedMesh = wall.Save(name + "RailWall" + from / piece);
                item.AddComponent<Solid>().matter = Matter.Metal;
            }
        }

        private static void Both(MeshTools mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            mesh.Quad(a, b, c, d, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            mesh.Quad(d, c, b, a, Vector2.right, Vector2.one, Vector2.up, Vector2.zero);
        }

        // Стрелки в поворотах, вехи, баннеры и флаги у старта, зрительские места у самых крутых поворотов.
        private static void Dress(Transform parent, TrackPath path, bool kerbs)
        {
            int count = path.points.Length;
            float half = path.width * 0.5f, back = kerbs ? 6.6f : 3f;
            Transform things = new GameObject(parent.name + " Things").transform;
            things.SetParent(parent);
            Vector3 Spot(int i, float side, float away)
            {
                Vector3 p = path.Point(i) + path.Side(i) * (side * (half + away));
                p.y = Land(p);
                return p;
            }
            bool Clear(Vector3 p, float reach)
            {
                Vector3 to = path.Point(path.NearestIndex(p)) - p;
                to.y = 0f;
                return to.magnitude > half + reach && !AtGate(p, half + reach + 5f) && !NearLink(p, 6f);
            }
            for (int i = 4; i < count; i += 9)
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 p = path.Point(i) + path.Side(i) * (side * (half + (kerbs ? 2.6f : 1.1f))) + Vector3.down * 0.15f;
                    if (Clear(p, kerbs ? 2f : 0.8f)) PropMaker.Post(things, p, Quaternion.LookRotation(Vector3.ProjectOnPlane(path.Direction(i), Vector3.up)));
                }
            for (int i = 0; i < count; i += 3)
            {
                float bend = path.Curvature(i);
                if (Mathf.Abs(bend) < 1f / 62f) continue;
                float outside = -Mathf.Sign(bend);
                Vector3 side = path.Side(i) * outside, ahead = Vector3.Cross(path.Side(i), Vector3.up).normalized, foot = Spot(i, outside, back);
                if (!Clear(foot, back - 0.8f)) continue;
                foot.y = Mathf.Max(foot.y, path.Point(i).y - 1.1f);                     // за обрывом щит не проваливается ниже дороги
                Vector3 face = -side * 0.8f - ahead * 0.6f;
                face.y = 0f;
                Quaternion turn = Quaternion.LookRotation(face.normalized);
                PropMaker.ArrowBoard(things, foot, turn, Vector3.Dot(turn * Vector3.right, -side) > 0f);
                if (kerbs && Mathf.Abs(bend) > 1f / 34f)
                    for (int k = -1; k <= 1; k++)
                    {
                        Vector3 p = path.Point(i) + side * (half + 4.4f) + ahead * (k * 1.3f);
                        p.y = Land(p);
                        PropMaker.Tyres(things, p, Quaternion.LookRotation(-side), k == 0 ? PropMaker.White : PropMaker.Red);
                    }
            }

            Material ads = PropMaker.Ads();
            Color[] cloths = { new Color(0.8f, 0.06f, 0.04f), new Color(0.95f, 0.62f, 0.03f), new Color(0.03f, 0.2f, 0.6f), new Color(0.85f, 0.85f, 0.83f) };
            Material Cloth(int n) => ProvingGroundBuilder.Paint("FlagCloth" + n % cloths.Length, cloths[n % cloths.Length], 0.15f);
            void Festival(int at, int length)
            {
                for (int k = -length; k <= length; k++)
                    foreach (float side in new[] { -1f, 1f })
                    {
                        int i = (at + k + count) % count;
                        Vector3 p = Spot(i, side, back + 0.6f);
                        if (!Clear(p, back - 0.4f) || Mathf.Abs(p.y - path.Point(i).y) > 1.6f) continue;
                        Quaternion inward = Quaternion.LookRotation(Vector3.ProjectOnPlane(path.Side(i) * -side, Vector3.up));
                        if (k % 2 == 0) PropMaker.AdBoard(things, p, inward, k + length + (side > 0f ? 3 : 0), ads);
                        else PropMaker.Flag(things, Spot(i, side, back + 1.4f), Quaternion.LookRotation(path.Direction(i)), Cloth(k + length));
                    }
            }
            Festival(StartIndex, 14);
            var tight = Enumerable.Range(0, count).OrderByDescending(i => Mathf.Abs(path.Curvature(i))).ToList();
            var shown = new List<int> { StartIndex };
            foreach (int i in tight)
            {
                if (shown.Count > 6) break;
                if (shown.Any(j => Mathf.Min(Mathf.Abs(i - j), count - Mathf.Abs(i - j)) * path.spacing < 380f)) continue;
                shown.Add(i);
                Festival(i, 5);
            }

            // Стартовая арка и клетчатая линия.
            Transform arch = new GameObject(parent.name + " Start").transform;
            arch.SetParent(parent);
            float leg = half + (kerbs ? 2.4f : 1.3f);
            ProvingGroundBuilder.Block(arch, "Left", PropMaker.Steel, new Vector3(-leg, 3f, 0f), new Vector3(0.45f, 7.4f, 0.45f));
            ProvingGroundBuilder.Block(arch, "Right", PropMaker.Steel, new Vector3(leg, 3f, 0f), new Vector3(0.45f, 7.4f, 0.45f));
            ProvingGroundBuilder.Block(arch, "Top", PropMaker.Dark, new Vector3(0f, 6.4f, 0f), new Vector3(leg * 2f + 0.8f, 1.2f, 0.7f));
            ProvingGroundBuilder.Block(arch, "Line", ProvingGroundBuilder.Paint("BuildingOrange", new Color(0.85f, 0.3f, 0.05f)), new Vector3(0f, 5.7f, 0f), new Vector3(leg * 2f + 0.8f, 0.16f, 0.74f));
            PropMaker.FinishSign(arch, new Vector3(0f, 6.4f, 0f), 1.15f, true);
            var line = new MeshTools();
            int cells = Mathf.RoundToInt((path.width - 1f) / 0.9f);
            for (int x = 0; x < cells; x++)
                for (int z = 0; z < 2; z++)
                    if ((x + z) % 2 == 0) line.Flat(new Vector3((x + 0.5f - cells * 0.5f) * 0.9f, 0.022f, -0.45f + z * 0.9f), 0.9f, 0.9f);
            PropMaker.Shape(arch, "Checkers", line.Save(parent.name + "StartLine"), Vector3.zero, Quaternion.identity, PropMaker.White);
            arch.gameObject.AddComponent<Solid>().matter = Matter.Metal;
            arch.SetPositionAndRotation(path.Point(StartIndex), Quaternion.LookRotation(path.Direction(StartIndex)));
        }

        public const int StartIndex = 6;
    }
}
