using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ApexRacing.EditorTools
{
    // Выращивает деревья: ствол, ветви и крона из карточек с веточками. Вдали дерево заменяется упрощённым.
    public static class TreeMaker
    {
        private const string Folder = "Assets/Art/Trees";

        public static GameObject[] Build()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Art", "Trees");
            Material bark = ProvingGroundBuilder.Textured("TreeBark", "bark_brown_02", new Color(0.75f, 0.72f, 0.7f), 1f, 1f);
            Material shade = Leaves("TreeLeavesShade", new Color(0.46f, 0.5f, 0.45f)), light = Leaves("TreeLeaves", new Color(0.98f, 0.96f, 0.82f));
            var trees = new GameObject[3];
            for (int kind = 0; kind < trees.Length; kind++)
            {
                var tree = new GameObject("Tree" + kind);
                Renderer near = Part(tree, "Near", Grow(kind, 1f).Save($"Tree{kind}Near"), bark, shade, light);
                Renderer far = Part(tree, "Far", Grow(kind, 0.3f).Save($"Tree{kind}Far"), bark, shade, light);
                Renderer distant = Part(tree, "Distant", Grow(kind, 0.16f, 1.6f).Save($"Tree{kind}Distant"), bark, shade, light);
                var levels = tree.AddComponent<LODGroup>();
                levels.SetLODs(new[] { new LOD(0.2f, new[] { near }), new LOD(0.085f, new[] { far }), new LOD(0.012f, new[] { distant }) });
                levels.RecalculateBounds();
                var trunk = tree.AddComponent<CapsuleCollider>();
                trunk.center = new Vector3(0f, 1.5f, 0f);
                trunk.height = 3.4f;
                trunk.radius = 0.16f;
                // Крона для камеры повтора: слой 2 не видят ни машины, ни лучи подвески.
                var crown = new GameObject("Crown", typeof(SphereCollider)) { layer = 2 };
                crown.transform.SetParent(tree.transform, false);
                Bounds leaves = near.GetComponent<MeshFilter>().sharedMesh.bounds;
                var ball = crown.GetComponent<SphereCollider>();
                ball.isTrigger = true;
                ball.radius = leaves.extents.x * 0.8f;
                ball.center = new Vector3(0f, leaves.max.y - ball.radius, 0f);
                trees[kind] = PrefabUtility.SaveAsPrefabAsset(tree, $"{Folder}/Tree{kind}.prefab");
                Object.DestroyImmediate(tree);
            }
            return trees;
        }

        // Осень в лесу: зелёный, золотой, оранжевый и красный. Цвет умножается на зелёную картинку, поэтому красного в нём много.
        public static Forest.Palette[] Autumn() => new[]
        {
            new Forest.Palette { light = Leaves("TreeLeaves", new Color(0.98f, 0.96f, 0.82f)), shade = Leaves("TreeLeavesShade", new Color(0.46f, 0.5f, 0.45f)) },
            new Forest.Palette { light = Leaves("LeavesGold", new Color(2.05f, 1.32f, 0.46f)), shade = Leaves("LeavesGoldShade", new Color(1.05f, 0.68f, 0.25f)) },
            new Forest.Palette { light = Leaves("LeavesOrange", new Color(2f, 0.86f, 0.36f)), shade = Leaves("LeavesOrangeShade", new Color(1.02f, 0.43f, 0.2f)) },
            new Forest.Palette { light = Leaves("LeavesRed", new Color(1.55f, 0.46f, 0.36f)), shade = Leaves("LeavesRedShade", new Color(0.8f, 0.22f, 0.17f)) }
        };

        private static Renderer Part(GameObject tree, string name, Mesh mesh, params Material[] materials)
        {
            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(tree.transform, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            return renderer;
        }

        private static Material Leaves(string name, Color tint)
        {
            Material material = ProvingGroundBuilder.Paint(name, tint, 0.12f);
            material.shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Art/Shaders/Leaves.shader");
            material.SetFloat("_Through", 0.6f);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/City/leaves_diff.png"));
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", 0.4f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = (int)RenderQueue.AlphaTest;
            return material;
        }

        // detail 1 — вблизи. Для дальней модели карточек меньше, но они крупнее: крона остаётся такой же густой.
        // drop — насколько опущена крона. Издалека тонкий ствол тоньше точки экрана, и без этого кроны висели бы в воздухе.
        private static TreeMesh Grow(int kind, float detail, float drop = 0f)
        {
            var dice = new System.Random(100 + kind);
            float Roll(float from, float to) => from + (float)dice.NextDouble() * (to - from);
            var mesh = new TreeMesh();
            float trunk = new[] { 2.6f, 2.9f, 2.4f }[kind], wide = new[] { 2.3f, 1.9f, 2.7f }[kind], tall = new[] { 2.4f, 3.1f, 2.1f }[kind];
            var middle = new Vector3(0f, trunk + tall * 0.8f, 0f);
            int sides = detail < 1f ? 5 : 9;
            var top = new Vector3(Roll(-0.2f, 0.2f), trunk + tall * 0.9f, Roll(-0.2f, 0.2f));
            mesh.Branch(Vector3.zero, new Vector3(top.x * 0.3f, trunk, top.z * 0.3f), drop > 0f ? 0.5f : 0.17f, drop > 0f ? 0.42f : 0.12f, sides);
            mesh.Branch(new Vector3(top.x * 0.3f, trunk, top.z * 0.3f), top, 0.12f, 0.03f, sides);
            int branches = detail < 1f ? 4 : 9;
            for (int i = 0; i < branches; i++)
            {
                float turn = i * 137.5f + Roll(-15f, 15f), start = Roll(0.72f, 1.25f) * trunk;
                Vector3 way = Quaternion.Euler(Roll(-62f, -30f), turn, 0f) * Vector3.forward;
                var from = new Vector3(top.x * 0.3f, start, top.z * 0.3f);
                mesh.Branch(from, from + way * Roll(1.2f, 1.9f), 0.06f, 0.015f, detail < 1f ? 3 : 5);
            }
            // Крона — несколько пышных шапок вокруг ствола разной величины и высоты.
            var lobes = new List<Vector4> { new Vector4(0f, trunk + tall * 1.05f, 0f, wide * 0.62f) };
            int count = new[] { 7, 6, 8 }[kind];
            for (int i = 0; i < count; i++)
            {
                float turn = i * 137.5f * Mathf.Deg2Rad, away = wide * Roll(0.45f, 0.72f);
                lobes.Add(new Vector4(Mathf.Cos(turn) * away, trunk + tall * Roll(0.12f, 1.05f) + 0.35f, Mathf.Sin(turn) * away, wide * Roll(0.36f, 0.55f)));
            }
            float size = Mathf.Lerp(1.7f, 1.05f, detail);
            foreach (Vector4 lobe in lobes)
            {
            var center = new Vector3(lobe.x, lobe.y - drop * Mathf.InverseLerp(trunk + tall * 1.2f, trunk, lobe.y), lobe.z);
            int cards = Mathf.RoundToInt(44 * detail * lobe.w * lobe.w / 1.1f) + 2;
            for (int i = 0; i < cards; i++)
            {
                // Точки ровно по шару: спираль с золотым углом. Глубже — тёмные веточки, снаружи — светлые.
                float y = 1f - (i + 0.5f) / cards * 1.85f, ring = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y)), turn = i * 2.39996f + lobe.x * 9f;
                var outward = new Vector3(Mathf.Cos(turn) * ring, y, Mathf.Sin(turn) * ring);
                bool inner = i % 4 == 0 || outward.y < -0.35f;
                float depth = inner ? Roll(0.45f, 0.75f) : Roll(0.72f, 1.05f);
                Vector3 place = center + outward * (lobe.w * depth);
                Quaternion facing = Quaternion.LookRotation(outward + new Vector3(Roll(-0.7f, 0.7f), Roll(-0.4f, 0.7f), Roll(-0.7f, 0.7f)), Vector3.up) * Quaternion.Euler(0f, 0f, Roll(-70f, 70f));
                mesh.Card(place, facing, size * Roll(0.8f, 1.2f), (place - middle).normalized * 0.8f + outward + Vector3.up * 0.35f, inner ? 1 : 2);
            }
            }
            return mesh;
        }

        // Сетка со своими нормалями: листва освещается как целый шар, а не отдельными карточками.
        private class TreeMesh
        {
            private readonly List<Vector3> vertices = new List<Vector3>(), normals = new List<Vector3>();
            private readonly List<Vector2> uvs = new List<Vector2>();
            private readonly List<int>[] parts = { new List<int>(), new List<int>(), new List<int>() };

            public void Branch(Vector3 from, Vector3 to, float thick, float thin, int sides)
            {
                Quaternion turn = Quaternion.FromToRotation(Vector3.up, (to - from).normalized);
                int first = vertices.Count;
                for (int i = 0; i <= sides; i++)
                {
                    float angle = i * Mathf.PI * 2f / sides;
                    Vector3 side = turn * new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    vertices.Add(from + side * thick);
                    vertices.Add(to + side * thin);
                    normals.Add(side);
                    normals.Add(side);
                    uvs.Add(new Vector2(i / (float)sides, from.y));
                    uvs.Add(new Vector2(i / (float)sides, from.y + (to - from).magnitude));
                    if (i == sides) break;
                    int a = first + i * 2;
                    parts[0].AddRange(new[] { a, a + 1, a + 3, a, a + 3, a + 2 });
                }
            }

            public void Card(Vector3 center, Quaternion turn, float size, Vector3 normal, int part)
            {
                int first = vertices.Count;
                foreach (Vector2 corner in new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) })
                {
                    vertices.Add(center + turn * new Vector3((corner.x - 0.5f) * size, (corner.y - 0.5f) * size, 0f));
                    normals.Add(normal.normalized);
                    uvs.Add(corner);
                }
                parts[part].AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }

            public Mesh Save(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.subMeshCount = parts.Length;
                for (int i = 0; i < parts.Length; i++) mesh.SetTriangles(parts[i], i);
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, $"{Folder}/{name}.asset");
                return mesh;
            }
        }
    }
}
