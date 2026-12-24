using UnityEngine;

namespace ApexRacing
{
    // Город: прямоугольная сетка улиц. Знает, где улицы и полосы, хранит гоночный круг и включает ограждения.
    public class City : MonoBehaviour
    {
        public const float RoadHalf = 7f;            // половина ширины улицы: две полосы в каждую сторону
        public const float Walk = 4f;                // ширина тротуара
        public const float LinkZ = 450f, LinkFrom = 480f; // дорога от полигона до западной улицы
        public const float StopLine = 12.2f;         // м от центра перекрёстка
        public static readonly Vector3[] Ways = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };

        public float[] xs, zs;                       // оси улиц
        public TrackPath circuit;
        public Vector3 startLine;
        public GameObject barriers;                  // перекрывают боковые улицы на время заезда
        public TrackPath ring;                       // большое кольцо через весь город
        public Vector3 ringStart;
        public GameObject ringBarriers;
        public Traffic traffic;

        public int WestGate => Nearest(zs, LinkZ);   // улица, в которую приходит дорога от полигона

        public Vector3 Node(int i, int j) => new Vector3(xs[i], 0f, zs[j]);

        // Есть ли улица от перекрёстка в эту сторону.
        public bool HasStreet(int i, int j, int way)
        {
            Step(ref i, ref j, way);
            return i >= 0 && i < xs.Length && j >= 0 && j < zs.Length;
        }

        public static void Step(ref int i, ref int j, int way)
        {
            i += Mathf.RoundToInt(Ways[way].x);
            j += Mathf.RoundToInt(Ways[way].z);
        }

        public static Vector3 Right(int way) => Ways[(way + 1) % 4];

        // Середина полосы: 0 — ближе к центру, 1 — у тротуара. Движение правостороннее.
        public static float LaneOffset(int lane) => 1.75f + lane * 3.5f;

        public bool Contains(Vector3 point, float margin = 30f) =>
            point.x > xs[0] - margin && point.x < xs[xs.Length - 1] + margin && point.z > zs[0] - margin && point.z < zs[zs.Length - 1] + margin;

        // Ближайшее место на своей полосе, лицом туда же, куда смотрела машина.
        public void NearestLane(Vector3 position, Vector3 facing, out Vector3 place, out Quaternion rotation)
        {
            int i = Nearest(xs, position.x), j = Nearest(zs, position.z);
            bool alongZ = Mathf.Abs(position.x - xs[i]) <= Mathf.Abs(position.z - zs[j]);
            Vector3 along = alongZ ? Vector3.forward : Vector3.right;
            if (Vector3.Dot(along, facing) < 0f) along = -along;
            place = alongZ ? new Vector3(xs[i], 0f, Mathf.Clamp(position.z, zs[0], zs[zs.Length - 1])) : new Vector3(Mathf.Clamp(position.x, xs[0], xs[xs.Length - 1]), 0f, zs[j]);
            // У края города дальше ехать некуда: разворачиваемся. С перекрёстка отъезжаем на улицу, там не собьёт поток.
            float[] lines = alongZ ? zs : xs;
            int cross = alongZ ? j : i, last = lines.Length - 1;
            float at = alongZ ? place.z : place.x, way = alongZ ? along.z : along.x;
            if (Mathf.Abs(at - lines[cross]) < 14f)
            {
                if (cross == last && way > 0f || cross == 0 && way < 0f) { way = -way; along = -along; }
                at = lines[cross] + way * 14f;
                if (alongZ) place.z = at; else place.x = at;
            }
            place += Vector3.Cross(Vector3.up, along) * LaneOffset(0);
            rotation = Quaternion.LookRotation(along, Vector3.up);
        }

        public static int Nearest(float[] lines, float value)
        {
            int best = 0;
            for (int i = 1; i < lines.Length; i++) if (Mathf.Abs(lines[i] - value) < Mathf.Abs(lines[best] - value)) best = i;
            return best;
        }
    }
}
