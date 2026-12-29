using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ApexRacing.EditorTools
{
    // Выгружает машины, обочину и небо для гонки на экране загрузки: её рисует запускающий файл (Tools/Launcher/Race.cpp),
    // пока сама игра ещё грузится. Всё берётся из собранной сцены, поэтому своих моделей у загрузки нет.
    // Работает и без видеокарты: картинки читаются из исходных файлов.
    public static class LoadingExport
    {
        public const string Folder = "Assets/StreamingAssets/Loading";
        private const string Scene = "Assets/Scenes/ProvingGround.unity";

        [MenuItem("Tools/Apex/Export Loading Race")]
        public static void Run()
        {
            EditorSceneManager.OpenScene(Scene);
            Directory.CreateDirectory(Folder + "/cars");
            Cars();
            Scenery();
            Sky("Assets/Art/Sky/kloofendal_48d_partly_cloudy_puresky_4k.hdr", Folder + "/sky.jpg");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);      // в сцене ничего не меняли и не сохраняем
            AssetDatabase.Refresh();
            long size = Directory.GetFiles(Folder, "*", SearchOption.AllDirectories).Where(f => !f.EndsWith(".meta")).Sum(f => new FileInfo(f).Length);
            Debug.Log($"[LOADING] Exported {size / 1048576f:0.0} MB");
        }

        private static void Cars()
        {
            CarVisual visual = Find<CarVisual>().First(v => v.GetComponent<KeyboardDriver>() != null);
            Matrix4x4 toCar = visual.transform.worldToLocalMatrix;
            foreach (CarModel model in visual.models)
            {
                var pack = new Pack();
                var shown = model.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled).ToList();
                var taken = new HashSet<MeshRenderer>();
                if (model.wing != null)
                {
                    PackPart wing = pack.Add("wing");
                    foreach (MeshRenderer r in model.wing.GetComponentsInChildren<MeshRenderer>(true).Where(shown.Contains))
                        wing.Take(r, toCar, taken);
                }
                for (int i = 0; i < model.hubs.Length; i++)
                {
                    Transform hub = model.hubs[i], rim = model.rims[i];
                    PackPart wheel = pack.Add("wheel" + i);
                    wheel.origin = toCar.MultiplyPoint3x4(hub.position);
                    wheel.radius = model.wheelRadius;
                    // Как в игре (CarVisual): левое колесо развёрнуто лицом наружу, в сцене оно стоит изнанкой.
                    rim.localRotation = wheel.origin.x < 0f ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
                    Matrix4x4 toHub = Matrix4x4.Translate(-wheel.origin) * toCar;
                    foreach (MeshRenderer r in rim.GetComponentsInChildren<MeshRenderer>(true).Where(shown.Contains)) wheel.Take(r, toHub, taken);
                    PackPart caliper = pack.Add("caliper" + i);
                    foreach (MeshRenderer r in hub.GetComponentsInChildren<MeshRenderer>(true).Where(r => shown.Contains(r) && !taken.Contains(r)))
                        caliper.Take(r, toCar, taken);
                }
                PackPart body = pack.Add("body");
                foreach (MeshRenderer r in shown.Where(r => !taken.Contains(r))) body.Take(r, toCar, taken);
                pack.Add("exhaust").origin = model.exhaust;
                pack.look = CarLibrary.Find(model.id).look();      // краска у всех машин одна на материал: берём заводскую
                pack.Save($"{Folder}/cars/{model.id}.flp", model.liveryMask);
            }
        }

        private static void Scenery()
        {
            var pack = new Pack();
            Transform[] all = Find<Transform>().ToArray();
            Transform First(string name) => all.First(t => t.name == name);
            Material Asset(string name) => AssetDatabase.LoadAssetAtPath<Material>($"Assets/Art/Materials/{name}.mat");

            // Дорога и земля в гонке — плоскости, от выгрузки им нужны только картинка и цвет.
            foreach ((string part, string material) in new[] { ("asphalt", "DragAsphalt"), ("grass", "Grass") })
                pack.Add(part).Triangle(Asset(material));

            // Кусок стенки с рекламой, 6 м.
            var wall = new MeshTools();
            PropMaker.Box(wall, new Vector3(0f, 0.5f, 3f), new Vector3(0.36f, 1f, 5.97f), Quaternion.identity);
            PropMaker.Box(wall, new Vector3(0.19f, 0.52f, 3f), new Vector3(2.7f, 0.82f, 0.02f), Quaternion.Euler(0f, -90f, 0f), 1, PropMaker.Banner(1), 2);
            pack.Add("wall").Take(wall.Build(), First("Dragway Wall").GetComponent<MeshRenderer>().sharedMaterials, Matrix4x4.identity);

            // Мачта света: столб, кронштейн и фонарь, перекладиной к дороге.
            Transform masts = First("Masts");
            Transform pole = masts.GetChild(0), arm = masts.GetChild(1);
            Matrix4x4 toMast = Matrix4x4.Rotate(Quaternion.Euler(0f, 90f, 0f)) * Matrix4x4.TRS(pole.position - Vector3.up * 6f, arm.rotation, Vector3.one).inverse;
            PackPart mast = pack.Add("mast");
            for (int i = 0; i < 4; i++) mast.Take(masts.GetChild(i).GetComponent<MeshRenderer>(), toMast);

            // Трибуна лицом к дороге.
            Transform stand = First("Grandstand");
            pack.Add("stand").Take(stand.GetComponent<MeshRenderer>(), Matrix4x4.Rotate(Quaternion.Euler(0f, 90f, 0f)) * Matrix4x4.TRS(stand.position, stand.rotation, Vector3.one).inverse);
            foreach ((string part, string name) in new[] { ("billboard", "Billboard"), ("flag", "Flag"), ("tyres", "Tyres") })
            {
                Transform item = First(name);
                pack.Add(part).Take(item.GetComponent<MeshRenderer>(), Matrix4x4.TRS(item.position, item.rotation, Vector3.one).inverse);
            }

            // Деревья: средняя по подробности модель.
            for (int kind = 0; kind < 3; kind++)
            {
                var tree = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/Trees/Tree{kind}.prefab");
                Transform far = tree.transform.Find("Far");
                pack.Add("tree" + kind).Take(far.GetComponent<MeshRenderer>(), tree.transform.worldToLocalMatrix);
            }

            // Ворота финиша целиком: стойки, вывеска и клетки на асфальте.
            Transform finish = First("Drag Finish 0");
            Transform[] posts = finish.Cast<Transform>().Where(t => t.name == "Post").ToArray();
            Vector3 foot = (posts[0].position + posts[1].position) * 0.5f - Vector3.up * 3.8f;
            PackPart gate = pack.Add("finish");
            foreach (MeshRenderer r in finish.GetComponentsInChildren<MeshRenderer>(true)) gate.Take(r, Matrix4x4.Translate(-foot));

            pack.Save(Folder + "/scene.flp", null);
        }

        private static IEnumerable<T> Find<T>() where T : Component =>
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true));

        // --- Файл: картинки, материалы и части из кусков с одним материалом (см. Race.cpp) ---

        private class Piece
        {
            public readonly List<Vector3> positions = new List<Vector3>(), normals = new List<Vector3>();
            public readonly List<Vector2> uvs = new List<Vector2>();
            public readonly List<int> triangles = new List<int>();
        }

        private class PackPart
        {
            public string name;
            public Vector3 origin;
            public float radius;
            public readonly Dictionary<Material, Piece> pieces = new Dictionary<Material, Piece>();

            public void Take(MeshRenderer renderer, Matrix4x4 to, HashSet<MeshRenderer> taken = null)
            {
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null) Take(filter.sharedMesh, renderer.sharedMaterials, to * renderer.localToWorldMatrix);
                taken?.Add(renderer);
            }

            public void Take(Mesh mesh, Material[] materials, Matrix4x4 to)
            {
                Vector3[] positions = mesh.vertices, normals = mesh.normals;
                Vector2[] uvs = mesh.uv;
                Matrix4x4 turn = to.inverse.transpose;
                bool mirrored = to.determinant < 0f;
                for (int sub = 0; sub < mesh.subMeshCount && materials.Length > 0; sub++)
                {
                    Material material = materials[Mathf.Min(sub, materials.Length - 1)];
                    if (material == null) continue;
                    if (!pieces.TryGetValue(material, out Piece piece)) pieces[material] = piece = new Piece();
                    Vector2 scale = material.HasProperty("_BaseMap") ? material.GetTextureScale("_BaseMap") : Vector2.one;
                    Vector2 shift = material.HasProperty("_BaseMap") ? material.GetTextureOffset("_BaseMap") : Vector2.zero;
                    int[] indices = mesh.GetTriangles(sub);
                    var map = new Dictionary<int, int>();
                    for (int i = 0; i < indices.Length; i++)
                    {
                        // Зеркальная деталь: обход треугольника меняется, иначе свет ляжет с изнанки.
                        int from = indices[mirrored && i % 3 != 0 ? i - i % 3 + 3 - i % 3 : i];
                        if (!map.TryGetValue(from, out int at))
                        {
                            map[from] = at = piece.positions.Count;
                            piece.positions.Add(to.MultiplyPoint3x4(positions[from]));
                            piece.normals.Add(turn.MultiplyVector(normals.Length > from ? normals[from] : Vector3.up).normalized);
                            Vector2 uv = uvs.Length > from ? Vector2.Scale(uvs[from], scale) + shift : Vector2.zero;
                            piece.uvs.Add(new Vector2(uv.x, 1f - uv.y));      // в файле картинки верх — ноль
                        }
                        piece.triangles.Add(at);
                    }
                }
            }

            public void Triangle(Material material)
            {
                var piece = pieces[material] = new Piece();
                for (int i = 0; i < 3; i++)
                {
                    piece.positions.Add(Vector3.zero);
                    piece.normals.Add(Vector3.up);
                    piece.uvs.Add(Vector2.zero);
                    piece.triangles.Add(i);
                }
            }
        }

        private class Pack
        {
            private readonly List<PackPart> parts = new List<PackPart>();
            public CarLook look;

            public PackPart Add(string name)
            {
                var part = new PackPart { name = name };
                parts.Add(part);
                return part;
            }

            public void Save(string path, Texture2D livery)
            {
                var textures = new List<(byte[] bytes, bool linear)>();
                var known = new Dictionary<(Texture, bool), int>();
                int Picture(Texture texture, bool linear, bool alpha, int limit)
                {
                    if (texture == null) return -1;
                    if (known.TryGetValue((texture, linear), out int at)) return at;
                    byte[] bytes = Shrink(texture, linear, alpha, limit);
                    if (bytes == null) return known[(texture, linear)] = -1;
                    textures.Add((bytes, linear));
                    return known[(texture, linear)] = textures.Count - 1;
                }

                var materials = parts.SelectMany(p => p.pieces.Keys).Distinct().ToList();
                var records = new MemoryStream();
                var record = new BinaryWriter(records);
                foreach (Material m in materials)
                {
                    Color color = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.gray;
                    if (look != null) color = m.name == "CarPaint" ? look.paint : m.name == "CarRim" ? look.rims : m.name == "CarCaliper" ? look.calipers : color;
                    float Value(string name) => m.HasProperty(name) ? m.GetFloat(name) : 0f;
                    bool glass = Value("_Surface") > 0.5f, cut = Value("_AlphaClip") > 0.5f;
                    bool paint = m.name == "CarPaint";
                    var picture = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                    bool road = m.name == "DragAsphalt" || m.name.StartsWith("Banners");
                    int texture = Picture(picture, false, glass || cut, road ? 1024 : 512);
                    int mask = paint ? Picture(livery, true, false, 1024) : -1;
                    foreach (float v in new[] { color.r, color.g, color.b, glass ? color.a : 1f }) record.Write(v);
                    foreach (float v in new[] { Value("_Metallic"), Value("_Smoothness"), Value("_ClearCoat") > 0.5f ? Value("_ClearCoatMask") : 0f, 0f }) record.Write(v);
                    for (int i = 0; i < 4; i++) record.Write(0f);
                    record.Write(cut ? 1 : 0);
                    record.Write(texture);
                    record.Write(mask);
                    record.Write(paint ? 1 : m.name == "CarRim" ? 2 : glass ? 3 : 0);
                }

                using var file = new BinaryWriter(File.Create(path));
                file.Write(0x31504C46);                  // "FLP1"
                file.Write(textures.Count);
                foreach ((byte[] bytes, bool linear) in textures)
                {
                    file.Write(bytes.Length);
                    file.Write(linear ? 1 : 0);
                    file.Write(bytes);
                }
                file.Write(materials.Count);
                file.Write(records.ToArray());
                file.Write(parts.Count);
                foreach (PackPart part in parts)
                {
                    var name = new byte[24];
                    System.Text.Encoding.ASCII.GetBytes(part.name, 0, Math.Min(23, part.name.Length), name, 0);
                    file.Write(name);
                    Write(file, part.origin);
                    file.Write(part.radius);
                    file.Write(part.pieces.Count);
                    foreach (var pair in part.pieces)
                    {
                        Piece piece = pair.Value;
                        file.Write(materials.IndexOf(pair.Key));
                        file.Write(piece.positions.Count);
                        file.Write(piece.triangles.Count);
                        for (int i = 0; i < piece.positions.Count; i++)
                        {
                            Write(file, piece.positions[i]);
                            Write(file, piece.normals[i]);
                            file.Write(piece.uvs[i].x);
                            file.Write(piece.uvs[i].y);
                        }
                        foreach (int index in piece.triangles) file.Write(index);
                    }
                }
                Debug.Log($"[LOADING] {Path.GetFileName(path)}: {parts.Sum(p => p.pieces.Values.Sum(x => x.triangles.Count)) / 3} triangles, {textures.Count} textures");
            }

            private static void Write(BinaryWriter file, Vector3 v)
            {
                file.Write(v.x);
                file.Write(v.y);
                file.Write(v.z);
            }
        }

        // Картинка из исходного файла, не крупнее limit по большей стороне.
        private static byte[] Shrink(Texture texture, bool linear, bool alpha, int limit)
        {
            string path = AssetDatabase.GetAssetPath(texture);
            string kind = Path.GetExtension(path).ToLowerInvariant();
            if (kind != ".png" && kind != ".jpg" && kind != ".jpeg")
            {
                Debug.LogWarning($"[LOADING] Не читается картинка {texture.name} ({path})");
                return null;
            }
            var full = new Texture2D(2, 2, TextureFormat.RGBA32, false, linear);
            full.LoadImage(File.ReadAllBytes(path));
            int step = 1;
            while (Mathf.Max(full.width, full.height) / step > limit) step *= 2;
            int width = Mathf.Max(1, full.width / step), height = Mathf.Max(1, full.height / step);
            Color32[] from = full.GetPixels32(), to = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int r = 0, g = 0, b = 0, a = 0, count = 0;
                    for (int v = y * step; v < Mathf.Min(full.height, (y + 1) * step); v++)
                        for (int u = x * step; u < Mathf.Min(full.width, (x + 1) * step); u++)
                        {
                            Color32 c = from[v * full.width + u];
                            r += c.r; g += c.g; b += c.b; a += c.a; count++;
                        }
                    to[y * width + x] = new Color32((byte)(r / count), (byte)(g / count), (byte)(b / count), (byte)(a / count));
                }
            var small = new Texture2D(width, height, TextureFormat.RGBA32, false, linear);
            small.SetPixels32(to);
            byte[] bytes = alpha ? small.EncodeToPNG() : small.EncodeToJPG(88);
            UnityEngine.Object.DestroyImmediate(full);
            UnityEngine.Object.DestroyImmediate(small);
            return bytes;
        }

        // Небо из HDR в обычную картинку: солнце поворачивается туда же, откуда светит свет в шейдере гонки.
        private static void Sky(string from, string to)
        {
            const float SunAt = 0.362f;                 // доля круга, см. Race.cpp: солнце (-0.45, 0.72, 0.38)
            byte[] data = File.ReadAllBytes(from);
            int at = 0;
            string Line()
            {
                int start = at;
                while (data[at] != '\n') at++;
                return System.Text.Encoding.ASCII.GetString(data, start, at++ - start);
            }
            while (Line().Length > 0) { }
            string[] size = Line().Split(' ');           // -Y высота +X ширина
            int height = int.Parse(size[1]), width = int.Parse(size[3]);
            var row = new byte[width * 4];
            int outWidth = width / 2, outHeight = height / 2;
            var sum = new Vector3[outWidth * outHeight];
            float best = 0f;
            int sunColumn = 0;
            for (int y = 0; y < height; y++)
            {
                if (data[at] != 2 || data[at + 1] != 2) throw new InvalidDataException("Неожиданный формат HDR: " + from);
                at += 4;
                for (int channel = 0; channel < 4; channel++)
                    for (int x = 0; x < width;)
                    {
                        int code = data[at++];
                        if (code > 128)
                            for (byte value = data[at++]; code > 128; code--) row[x++ * 4 + channel] = value;
                        else
                            for (; code > 0; code--) row[x++ * 4 + channel] = data[at++];
                    }
                for (int x = 0; x < width; x++)
                {
                    if (row[x * 4 + 3] == 0) continue;
                    float scale = Mathf.Pow(2f, row[x * 4 + 3] - 136);
                    var c = new Vector3(row[x * 4], row[x * 4 + 1], row[x * 4 + 2]) * scale;
                    if (y < height / 2 && c.y > best) (best, sunColumn) = (c.y, x);
                    sum[Mathf.Min(outHeight - 1, y / 2) * outWidth + Mathf.Min(outWidth - 1, x / 2)] += c * 0.25f;
                }
            }
            int shift = Mathf.RoundToInt((sunColumn / (float)width - SunAt) * outWidth);
            var pixels = new Color32[outWidth * outHeight];
            for (int y = 0; y < outHeight; y++)
                for (int x = 0; x < outWidth; x++)
                {
                    Vector3 c = sum[y * outWidth + ((x + shift) % outWidth + outWidth) % outWidth];
                    byte Encode(float v) => (byte)Mathf.RoundToInt(Mathf.LinearToGammaSpace(Mathf.Clamp01(v)) * 255f);
                    pixels[(outHeight - 1 - y) * outWidth + x] = new Color32(Encode(c.x), Encode(c.y), Encode(c.z), 255);
                }
            var picture = new Texture2D(outWidth, outHeight, TextureFormat.RGBA32, false);
            picture.SetPixels32(pixels);
            File.WriteAllBytes(to, picture.EncodeToJPG(90));
            UnityEngine.Object.DestroyImmediate(picture);
        }
    }
}
