using System;
using UnityEngine;

namespace ApexRacing
{
    // Считает круги и сектора одной машины. Игроку круг засчитан, если собраны все контрольные точки. Как он их собрал, неважно.
    public class LapCounter
    {
        public const int Sectors = 3;

        public readonly TrackPath path;
        public readonly float length;
        private readonly float lineAt;            // м от начала пути до линии старта

        public float Progress { get; private set; }       // м от линии; до первого пересечения меньше нуля
        public int Lap { get; private set; }              // 0 — линию ещё не пересекли
        public float LapTime { get; private set; }
        public float LastLap { get; private set; }
        public float BestLap { get; private set; }
        public bool WrongWay { get; private set; }
        public int Sector { get; private set; }
        public readonly float[] sectorTimes = new float[Sectors];
        public readonly float[] bestSectors = new float[Sectors];
        public int Index => index;
        // Сдал назад за линию — это ещё начало круга, а не его конец.
        public float InLap => Lap > 0 ? Mathf.Max(0f, Progress - (Lap - 1) * length) : Mathf.Repeat(Progress, length);

        // Ворота, которые обязан проехать игрок. У соперников их нет: они с дороги не сходят.
        public Checkpoints gates;
        // Пропустил ворота — дальше них путь не считается.
        public float Counted => gates != null && gates.Missed ? Mathf.Min(Progress, Mathf.Max(0, Lap - 1) * length + gates.Target.distance) : Progress;

        public event Action<float> LapDone;               // время
        public event Action<int, float> SectorDone;

        private int index;
        private float place, sectorStart, backwards;
        private Vector3 last;

        public LapCounter(TrackPath path, Vector3 line)
        {
            this.path = path;
            lineAt = Place(line, path.NearestIndex(line));
            length = LengthOf(path);
        }

        // У круга — весь круг, у заезда из одного места в другое — от старта до финиша.
        public static float LengthOf(TrackPath path) => (path.Run ? path.finish - path.begin : path.points.Length) * path.spacing;

        private float Place(Vector3 position, int near) =>
            near * path.spacing + Mathf.Clamp(Vector3.Dot(position - path.Point(near), path.Direction(near)), -path.spacing, path.spacing);

        private float Shortest(float distance) => path.open ? distance : Mathf.Repeat(distance + length * 0.5f, length) - length * 0.5f;

        public void Reset(Vector3 position)
        {
            index = path.NearestIndex(position);
            place = Place(position, index);
            Progress = Shortest(place - lineAt);
            Lap = Sector = 0;
            LapTime = LastLap = BestLap = sectorStart = backwards = 0f;
            WrongWay = false;
            last = position;
            gates?.NewLap();
            Array.Clear(sectorTimes, 0, Sectors);
            Array.Clear(bestSectors, 0, Sectors);
        }

        // Машину переставили на трассу клавишей. Перед пропущенными воротами её ставят так, что их снова можно проехать.
        public void Moved(Vector3 position)
        {
            float before = Progress;
            Follow(position);
            gates?.Forgive();
            // Поставили сразу за линией: пересечение засчитываем здесь, иначе Step его уже не увидит.
            if (Progress >= Lap * length && before < Lap * length && gates == null) Cross(0f);
            last = position;
        }

        private float Follow(Vector3 position)
        {
            index = path.NearestIndex(position, index);
            float next = Place(position, index), step = Shortest(next - place);
            place = next;
            Progress += step;
            return step;
        }

        public void Step(float dt, Vector3 position)
        {
            float before = Progress, step = Follow(position);
            backwards = step < -0.02f ? backwards + dt : 0f;
            // За пропущенными воротами возвращаются: это не «не туда».
            WrongWay = backwards > 0.8f && !(gates != null && gates.Missed);
            if (Lap > 0) LapTime += dt;
            if (Lap > 0) gates?.Step(last, position, Progress - (Lap - 1) * length);
            last = position;

            float edge = Lap * length;                            // следующая линия
            bool open = gates == null ? before < edge : Lap == 0 || gates.Complete;
            if (Progress >= edge && open && step > 0f)
            {
                Cross(Mathf.Min(dt, dt * (Progress - edge) / step));             // линию пересекли чуть раньше конца шага
                return;
            }
            if (Lap > 0 && Sector < Sectors - 1 && Progress - (Lap - 1) * length >= length * (Sector + 1) / Sectors) FinishSector(LapTime);
        }

        private void Cross(float over)
        {
            if (Lap > 0)
            {
                float time = LapTime - over;
                FinishSector(time);
                LastLap = time;
                if (BestLap == 0f || time < BestLap) BestLap = time;
                LapDone?.Invoke(time);
            }
            Lap++;
            gates?.NewLap();
            LapTime = over;
            sectorStart = 0f;
            Sector = 0;
        }

        private void FinishSector(float time)
        {
            if (Sector >= Sectors) return;
            float took = time - sectorStart;
            sectorTimes[Sector] = took;
            sectorStart = time;
            SectorDone?.Invoke(Sector, took);
            if (bestSectors[Sector] == 0f || took < bestSectors[Sector]) bestSectors[Sector] = took;
            Sector++;
        }
    }
}
