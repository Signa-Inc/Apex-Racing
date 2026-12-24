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
            if (open) path.spacing = Enumerable.Range(0, count - 1).Average(i => Vector3.Distance(path.points[i], path.points[i + 1]));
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
            const int cut = 2, piece = 60;                                    // шаг 2 м, кусок 240 м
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
                        mesh.Quad(A + sa * x0 + Vector3.up * y0, B + sb * x0 + Vector3.up * y0, B + sb * x1 + Vector3.up * y1, A + sa * x1 + Vector3.up * y1,
                            new Vector2(x0, v0) * scale, new Vector2(x0, v1) * scale, new Vector2(x1, v1) * scale, new Vector2(x1, v0) * scale, part);
                    }
                    Strip(road, -half, 0f, 0f, 0f);
                    Strip(road, 0f, 0f, half, 0f);
                    int index = from + s / cut;
                    float bend = Mathf.Max(Mathf.Abs(path.Curvature(index)), Mathf.Abs(path.Curvature(index + 2)), Mathf.Abs(path.Curvature(index - 2)));
                    bool striped = kerbs && bend > 1f / 130f;
                    float edge = striped ? half + 0.9f : half;
                    Strip(side, edge, striped ? 0.05f : 0f, edge + 1.5f, -0.05f, 0.22f); Strip(side, edge + 1.5f, -0.05f, edge + 3f, -0.7f, 0.22f);
                    Strip(side, -edge - 1.5f, -0.05f, -edge, striped ? 0.05f : 0f, 0.22f); Strip(side, -edge - 3f, -0.7f, -edge - 1.5f, -0.05f, 0.22f);
                    if (striped)
                        for (int k = 0; k < 2; k++)
                        {
                            Strip(kerb, half, 0.004f, half + 0.9f, 0.055f, 1f, (s + k) % 2, k * 0.5f, k * 0.5f + 0.5f);
                            Strip(kerb, -half - 0.9f, 0.055f, -half, 0.004f, 1f, (s + k) % 2, k * 0.5f, k * 0.5f + 0.5f);
                        }
                    bool gate = AtGate(a, path.open ? half + 5f : half + 4f);
                    foreach (float x in new[] { -half + 0.3f, half - 0.42f }) if (!gate) Strip(paint, x, 0.014f, x + 0.12f, 0.014f);
                    // Посередине пунктир, в поворотах перевала — сплошная.
                    if (!kerbs && !(gate && path.open) && (bend > 1f / 90f || s % 5 < 2)) Strip(paint, -0.06f, 0.014f, 0.06f, 0.014f);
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
                    all[k][i] = wide[i] && to.magnitude > offset - 1.2f && !AtGate(p, offset + 9f);            // внутри шпильки рядом уже другой виток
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
                return to.magnitude > half + reach && !AtGate(p, half + reach + 5f);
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
