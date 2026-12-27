using UnityEngine;
using UnityEngine.Rendering;

namespace ApexRacing
{
    // Следы шин на дороге. Все следы лежат в одной сетке: когда место заканчивается, новые отрезки пишутся поверх самых старых.
    [RequireComponent(typeof(Vehicle))]
    public class TireMarks : MonoBehaviour
    {
        public Material material;

        private const int Capacity = 6000;      // отрезков
        private const float MinStep = 0.22f;    // м
        private const float Lift = 0.017f;      // м над дорогой, выше разметки
        private static readonly Color32 Rubber = new Color32(8, 8, 9, 255);
        private static readonly Color32 Dirt = new Color32(40, 31, 21, 255);

        private struct Vertex
        {
            public Vector3 position;
            public Color32 color;
            public Vector2 uv;
        }

        // Последняя точка следа каждого колеса.
        private struct Trail
        {
            public bool active;
            public Vector3 center, left, right;
            public float strength, length;
        }

        public int SegmentCount { get; private set; }

        private readonly Vertex[] vertices = new Vertex[Capacity * 4];
        private readonly Trail[] trails = new Trail[4];
        private Vehicle vehicle;
        private Mesh mesh;
        private int next;
        private GameObject holder;

        private void Awake()
        {
            vehicle = GetComponent<Vehicle>();
            mesh = new Mesh { name = "Tire Marks" };
            mesh.SetVertexBufferParams(vertices.Length,
                new VertexAttributeDescriptor(VertexAttribute.Position),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
            mesh.SetVertexBufferData(vertices, 0, 0, vertices.Length);
            var indices = new int[Capacity * 6];
            for (int i = 0; i < Capacity; i++)
            {
                int v = i * 4, t = i * 6;
                indices[t] = v; indices[t + 1] = v + 2; indices[t + 2] = v + 1;
                indices[t + 3] = v + 1; indices[t + 4] = v + 2; indices[t + 5] = v + 3;
            }
            mesh.indexFormat = IndexFormat.UInt16;
            mesh.SetIndices(indices, MeshTopology.Triangles, 0, false);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 5000f);

            holder = new GameObject("Tire Marks", typeof(MeshFilter), typeof(MeshRenderer));
            holder.GetComponent<MeshFilter>().sharedMesh = mesh;
            var look = holder.GetComponent<MeshRenderer>();
            look.sharedMaterial = material;
            look.shadowCastingMode = ShadowCastingMode.Off;
            look.enabled = false;
        }

        private void FixedUpdate()
        {
            int before = SegmentCount;
            for (int i = 0; i < 4; i++) Follow(vehicle.Wheels[i], ref trails[i]);
            if (before == SegmentCount || before >= Capacity) return;
            var range = mesh.GetSubMesh(0);
            range.indexCount = Mathf.Min(Capacity, SegmentCount) * 6;
            mesh.SetSubMesh(0, range, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            if (before == 0) holder.GetComponent<MeshRenderer>().enabled = true;
        }

        private void Follow(Wheel wheel, ref Trail trail)
        {
            bool dirt = wheel.surfaceGrip < Rally.DirtBelow;
            float strength = 0f;
            if (wheel.grounded)
                strength = dirt
                    ? 0.35f * Mathf.InverseLerp(1f, 6f, vehicle.Body.linearVelocity.magnitude)
                    : Mathf.InverseLerp(0.95f, 1.9f, wheel.slip) * Mathf.InverseLerp(0.7f, 4f, wheel.slideSpeed) * Mathf.Clamp01(wheel.load / 2500f) * 0.8f;
            if (strength < 0.03f) { trail.active = false; return; }

            Vector3 center = wheel.contactPoint + wheel.contactNormal * Lift;
            Vector3 moved = center - trail.center;
            if (trail.active && moved.sqrMagnitude < MinStep * MinStep) return;

            // След идёт туда, куда едет колесо, а его ширина зависит от того, насколько колесо повёрнуто к движению.
            Vector3 roll = vehicle.RollDirection(wheel);
            Vector3 way = trail.active ? moved.normalized : vehicle.ContactSpeed(wheel) < 0f ? -roll : roll;
            Vector3 side = Vector3.Cross(wheel.contactNormal, way).normalized;
            float across = Mathf.Abs(Vector3.Dot(way, roll));
            float half = Mathf.Lerp(0.13f, wheel.axle.tire.width * 0.5f, across);
            Vector3 left = center - side * half, right = center + side * half;

            if (trail.active && moved.sqrMagnitude < 9f) // колесо не перескочило после возврата на трассу
            {
                float length = trail.length + moved.magnitude;
                Color32 from = Shade(dirt, trail.strength), to = Shade(dirt, strength);
                int v = next * 4;
                vertices[v] = new Vertex { position = trail.left, color = from, uv = new Vector2(0f, trail.length) };
                vertices[v + 1] = new Vertex { position = trail.right, color = from, uv = new Vector2(1f, trail.length) };
                vertices[v + 2] = new Vertex { position = left, color = to, uv = new Vector2(0f, length) };
                vertices[v + 3] = new Vertex { position = right, color = to, uv = new Vector2(1f, length) };
                mesh.SetVertexBufferData(vertices, v, v, 4, 0, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
                next = (next + 1) % Capacity;
                SegmentCount++;
                trail.length = length;
            }
            trail.active = true;
            trail.center = center;
            trail.left = left;
            trail.right = right;
            trail.strength = strength;
        }

        private static Color32 Shade(bool dirt, float strength)
        {
            // Следы сами не освещаются, поэтому темнеют вместе с небом.
            Color32 color = dirt ? (Color32)((Color)Dirt * DayTime.SmokeLight) : Rubber;
            color.a = (byte)(255f * strength);
            return color;
        }

        private void OnDestroy()
        {
            Destroy(mesh);
            Destroy(holder);
        }
    }
}
