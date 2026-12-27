using UnityEngine;

namespace ApexRacing
{
    // Осевая линия дороги: точки через равные промежутки. Трасса замкнута, у соединительной дороги (open) есть начало и конец.
    public class TrackPath : MonoBehaviour
    {
        public Vector3[] points;
        public float spacing = 4f;
        public float width = 13f;
        public float grip = 1f;          // сцепление полотна: у грунта меньше
        public bool open;
        public int begin, finish;        // заезд из одного места в другое: точки старта и финиша. Ноль на финише — обычная дорога или круг
        public bool Run => finish > 0;

        public Vector3 Point(int index) => points[Wrap(index)];
        public Vector3 Direction(int index) => (Point(index + 1) - Point(index - 1)).normalized;

        public int NearestIndex(Vector3 position)
        {
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < points.Length; i++)
            {
                float distance = (points[i] - position).sqrMagnitude;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                best = i;
            }
            return best;
        }

        // Быстрый поиск, когда примерно известно, где машина была только что.
        public int NearestIndex(Vector3 position, int hint)
        {
            const int reach = 12;
            int best = Wrap(hint);
            float bestDistance = float.MaxValue;
            for (int i = hint - reach; i <= hint + reach; i++)
            {
                float distance = (Point(i) - position).sqrMagnitude;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                best = Wrap(i);
            }
            return bestDistance > 40f * 40f ? NearestIndex(position) : best;
        }

        public Vector3 Side(int index) => Vector3.Cross(Vector3.up, Direction(index)).normalized;

        // На сколько метров точка правее осевой линии.
        public float Across(Vector3 position, int index) => Vector3.Dot(position - Point(index), Side(index));

        public Vector3 PointAhead(int index, float distance) => Point(index + Mathf.RoundToInt(distance / spacing));

        public float RadiusAhead(int index, float distance) =>
            Mathf.Min(2000f, 1f / Mathf.Max(0.0005f, Mathf.Abs(Curvature(index + Mathf.RoundToInt(distance / spacing)))));

        // Плюс — поворот вправо.
        public float Curvature(int index)
        {
            const int step = 3;
            // Только вид сверху: гребень холма — не поворот.
            Vector3 before = Point(index) - Point(index - step), after = Point(index + step) - Point(index);
            before.y = after.y = 0f;
            return Vector3.SignedAngle(before, after, Vector3.up) * Mathf.Deg2Rad / (step * spacing);
        }

        private int Wrap(int index) => open ? Mathf.Clamp(index, 0, points.Length - 1) : ((index % points.Length) + points.Length) % points.Length;
    }
}
