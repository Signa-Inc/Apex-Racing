using System;
using UnityEngine;

namespace ApexRacing
{
    // Контрольные ворота одного круга. Каждые нужно проехать по порядку: между флагами или хотя бы задев флаг краем машины.
    // Проскочил мимо — дальше ничего не засчитывается, пока не вернёшься и не проедешь через пропущенные.
    public class Checkpoints
    {
        private const float Spacing = 170f, Margin = 1.6f, Late = 8f, Height = 7f;
        private const float Brush = 3f, Nose = 2.3f;     // полотнище флага вместе с половиной машины вбок и половина её длины

        public struct Gate
        {
            public Vector3 place, along, side;
            public float half, distance;             // полуширина и сколько метров от линии старта
        }

        public readonly Gate[] gates;
        public int Next { get; private set; }        // какие ворота на очереди; gates.Length — круг пройден
        public bool Missed { get; private set; }     // машина уже дальше них
        public bool Complete => Next == gates.Length;
        public Gate Target => gates[Mathf.Min(Next, gates.Length - 1)];
        public event Action<int> Taken, Skipped;

        // На самой линии старта и финиша ворот нет: пересечение линии круг считает и без них.
        public Checkpoints(TrackPath path, Vector3 line)
        {
            float length = path.points.Length * path.spacing;
            int count = Mathf.Max(4, Mathf.RoundToInt(length / Spacing)), start = path.NearestIndex(line);
            float lineAt = Vector3.Dot(line - path.Point(start), path.Direction(start));
            gates = new Gate[count - 1];
            for (int i = 0; i < gates.Length; i++)
            {
                float ahead = (i + 1) * length / count + lineAt;
                int near = start + Mathf.RoundToInt(ahead / path.spacing);
                Vector3 along = path.Direction(near);
                gates[i] = new Gate
                {
                    place = path.Point(near) + along * (ahead - (near - start) * path.spacing), along = along, side = path.Side(near),
                    half = path.width * 0.5f + Margin, distance = (i + 1) * length / count
                };
            }
        }

        public void NewLap()
        {
            Next = 0;
            Missed = false;
        }

        // Машину вернули клавишей: плашка о пропуске больше не нужна. Проскочит мимо ещё раз — появится снова.
        public void Forgive() => Missed = false;

        // before и now — где машина была и где стала, inLap — сколько метров круга позади.
        public void Step(Vector3 before, Vector3 now, float inLap)
        {
            if (Complete) return;
            Gate gate = gates[Next];
            float a = Vector3.Dot(before - gate.place, gate.along), b = Vector3.Dot(now - gate.place, gate.along);
            if (Mathf.Min(a, b) <= Nose && Mathf.Max(a, b) >= -Nose && (now - before).sqrMagnitude < 400f)
            {
                Vector3 cross = (a < 0f != b < 0f ? Vector3.Lerp(before, now, a / (a - b)) : now) - gate.place;
                if (Mathf.Abs(Vector3.Dot(cross, gate.side)) <= gate.half + Brush && Mathf.Abs(cross.y) < Height)
                {
                    Missed = false;
                    Next++;                              // отдельно: без слушателей Invoke не вычислил бы и аргумент
                    Taken?.Invoke(Next - 1);
                    return;
                }
            }
            if (Missed || inLap < gate.distance + Late) return;
            Missed = true;
            Skipped?.Invoke(Next);
        }
    }
}
