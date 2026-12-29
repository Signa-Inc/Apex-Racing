using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ApexRacing.EditorTools
{
    // Простая сборка сеток: четырёхугольники, ленты вдоль трассы, тела вращения.
    public class MeshTools
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<List<int>> triangles = new List<List<int>> { new List<int>() };

        public int VertexCount => vertices.Count;

        // Точки по часовой стрелке, если смотреть на лицевую сторону.
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, int part = 0)
        {
            while (triangles.Count <= part) triangles.Add(new List<int>());
            int first = vertices.Count;
            vertices.AddRange(new[] { a, b, c, d });
            uvs.AddRange(new[] { ua, ub, uc, ud });
            triangles[part].AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }

        // Плоский прямоугольник на земле, UV в метрах.
        public void Flat(Vector3 center, float sizeX, float sizeZ, float angle = 0f, int part = 0)
        {
            Quaternion turn = Quaternion.Euler(0f, angle, 0f);
            Vector3 Corner(float x, float z) => center + turn * new Vector3(x * sizeX * 0.5f, 0f, z * sizeZ * 0.5f);
            Vector3 a = Corner(-1, -1), b = Corner(-1, 1), c = Corner(1, 1), d = Corner(1, -1);
            Quad(a, b, c, d, Ground(a), Ground(b), Ground(c), Ground(d), part);
        }

        public static Vector2 Ground(Vector3 point) => new Vector2(point.x, point.z);

        public Mesh Save(string name)
        {
            Mesh mesh = Build(name);
            AssetDatabase.CreateAsset(mesh, $"Assets/Art/Meshes/{name}.asset");
            return mesh;
        }

        // Сетка только в памяти, без файла в проекте.
        public Mesh Build(string name = "Mesh")
        {
            var mesh = new Mesh { name = name };
            if (vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = triangles.Count;
            for (int i = 0; i < triangles.Count; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
