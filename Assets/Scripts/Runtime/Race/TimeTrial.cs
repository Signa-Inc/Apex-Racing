using System;
using UnityEngine;

namespace ApexRacing
{
    // Круги на время: сектора, рекорд и призрак лучшего круга.
    public class TimeTrial
    {
        private const float SampleStep = 0.05f;

        public readonly LapCounter laps;
        public TrackRecord Record { get; private set; }
        public float Difference { get; private set; }     // с, минус — быстрее рекорда
        public bool HasDifference => Record != null && laps.Lap > 0;
        public bool Saved { get; private set; } = true;   // последний рекорд записался на диск
        public event Action<float, bool, bool> LapDone;   // время, засчитан, рекорд

        private readonly Vehicle car;
        private readonly GhostCar ghost;
        private readonly string recordName;
        private readonly Func<string> setupName;
        private TrackRecord draft = new TrackRecord();
        private float nextSample, offRoadTime;
        private int lap;

        public TimeTrial(TrackPath path, Vector3 line, Vehicle car, GhostCar ghost, string recordName, Func<string> setupName)
        {
            this.car = car;
            this.ghost = ghost;
            this.recordName = recordName;
            this.setupName = setupName;
            laps = new LapCounter(path, line) { gates = new Checkpoints(path, line) };
            laps.Reset(car.transform.position);
            laps.LapDone += Finish;
            Record = TrackRecords.Load(recordName);
            ghost.Hide();
        }

        public void Update(float dt)
        {
            laps.Step(dt, car.transform.position, CircuitRace.OffRoad(car));
            if (laps.Lap == 0) return;
            if (laps.Lap != lap)
            {
                lap = laps.Lap;
                draft = new TrackRecord();
                nextSample = 0f;
            }
            if (laps.LapTime >= nextSample)
            {
                nextSample = laps.LapTime + SampleStep;
                float distance = laps.InLap;
                // Точки идут строго вперёд: иначе по расстоянию не найти время.
                if (draft.points.Count == 0 || distance > draft.points[draft.points.Count - 1].distance)
                    draft.points.Add(new GhostPoint { time = laps.LapTime, distance = distance, position = car.transform.position, rotation = car.transform.rotation });
            }
            if (Record != null) Difference = laps.LapTime - Record.TimeAt(laps.InLap);
        }

        // Призрака двигаем каждый кадр, иначе он дёргается.
        public void Draw(float sinceStep)
        {
            if (Record == null || laps.Lap == 0) ghost.Hide();
            else ghost.Show(Record, laps.LapTime + sinceStep);
        }

        private void Finish(float time, bool clean)
        {
            bool best = clean && draft.points.Count > 10 && (Record == null || time < Record.time);
            if (best)
            {
                draft.time = time;
                draft.setup = setupName();
                Array.Copy(laps.sectorTimes, draft.sectors, LapCounter.Sectors);
                draft.points.Add(new GhostPoint { time = time, distance = laps.length, position = car.transform.position, rotation = car.transform.rotation });
                Record = draft;
                Saved = TrackRecords.Save(recordName, Record);
            }
            LapDone?.Invoke(time, clean, best);
        }
    }
}
