using System;
using UnityEngine;

namespace ApexRacing
{
    // Разметка дрифт-трассы: клиппинги (стойки у вершины поворота) и зоны у внешнего края.
    [RequireComponent(typeof(TrackPath))]
    public class DriftCourse : MonoBehaviour
    {
        [Serializable]
        public struct Zone
        {
            public int from, to;     // точки трассы
            public float side;       // −1 слева, 1 справа
        }

        public const float ZoneInner = 3.4f, ZoneOuter = 0.6f; // м от края дороги

        public Vector3[] clips;
        public Zone[] zones;

        public TrackPath Path => path != null ? path : path = GetComponent<TrackPath>();
        private TrackPath path;

        public bool IsOnCourse(Vector3 position, int nearest) =>
            Flat(position - Path.Point(nearest)).magnitude < Path.width * 0.5f + 7f;

        // Колесо стоит в зоне у внешнего края.
        public bool InZone(Vector3 wheel, int nearest)
        {
            foreach (Zone zone in zones)
            {
                if (nearest < zone.from || nearest > zone.to) continue;
                Vector3 side = Vector3.Cross(Vector3.up, Path.Direction(nearest));
                float offset = Vector3.Dot(wheel - Path.Point(nearest), side) * zone.side;
                if (offset > Path.width * 0.5f - ZoneInner && offset < Path.width * 0.5f + 0.5f) return true;
            }
            return false;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
