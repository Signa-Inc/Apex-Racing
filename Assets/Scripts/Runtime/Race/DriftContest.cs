using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ApexRacing
{
    // Соревнование по дрифту: машины уходят на трассу одна за другой, побеждает тот, у кого больше очков за все заезды.
    public class DriftContest
    {
        public enum Phase { Countdown, Running, Finished }

        public class Racer
        {
            public Vehicle car;
            public DriftScore score;
            public DriftPilot pilot;                 // у игрока — null
            public string name;
            public int place, runs;                  // сколько заездов уже закончил
            public float banked, best;               // очки за них и лучший заезд
            public bool estimated;                   // не доехал до конца, когда закончил игрок: счёт прикинут
            public float Points { get; internal set; }
            public bool IsPlayer => pilot == null;
            internal float leaveAt, stuck, kept;     // kept — спасённое из потерянных связок этого заезда
            public int lost;                         // сколько связок потерял
            internal Action<DriftEvent, int> listener;
        }

        // Опытный гонщик сюжета, чуть вылетев, спасает эту долю связки. В обычном соревновании — ноль.
        private readonly float steady;

        private const float Wait = 3.5f;             // с до первой машины
        private const float Between = 2.6f;          // с между машинами

        public Phase State { get; private set; }
        public readonly List<Racer> racers = new List<Racer>();
        public Racer Player { get; private set; }
        public int Runs { get; private set; }
        public float Clock { get; private set; }     // с, минус — до старта игрока
        public event Action<int> Tick;               // 3, 2, 1, 0 — старт игрока
        public event Action Finished;

        private readonly DriftCourse course;
        private int lastTick = 4;

        // Насколько уверенно едет соперник: угол, запас по скорости и как часто он теряет занос.
        private static readonly float[] Angles = { 25f, 31f, 36f, 40f }, Speeds = { 0.5f, 0.55f, 0.6f, 0.62f }, Slips = { 0.5f, 0.28f, 0.12f, 0.03f };

        public static void Teach(DriftPilot pilot, float level)
        {
            pilot.cornerAngle = Blend(Angles, level);
            pilot.gripShare = Blend(Speeds, level);
            pilot.mistakes = Blend(Slips, level);
        }

        // Мастерство в сюжете бывает и между двумя уровнями сложности.
        private static float Blend(float[] values, float level)
        {
            int low = Mathf.Clamp((int)level, 0, values.Length - 2);
            return Mathf.Lerp(values[low], values[low + 1], level - low);
        }

        public DriftContest(DriftCourse course, Vehicle player, IReadOnlyList<Vehicle> rivals, IReadOnlyList<string> names, int runs, float level, float steady = 0f)
        {
            this.course = course;
            this.steady = steady;
            Runs = runs;
            int count = rivals.Count + 1;
            Clock = -Wait - Between * rivals.Count;
            TrackPath path = course.Path;
            for (int i = 0; i < count; i++)
            {
                bool isPlayer = i == count - 1;
                Vehicle car = isPlayer ? player : rivals[i];
                // Колонна перед линией старта, игрок последний.
                float back = 8f + i * 7.5f;
                int index = -Mathf.CeilToInt(back / path.spacing);
                Vector3 spot = path.Point(index) + path.Side(index) * ((i % 2 == 0 ? -1f : 1f) * 1.6f) + Vector3.up * 0.05f;
                car.Place(spot, Quaternion.LookRotation(path.Direction(index), Vector3.up));

                var racer = new Racer { car = car, name = isPlayer ? "Ты" : names[i], place = i + 1, leaveAt = -Between * (rivals.Count - i) };
                racer.score = car.GetComponent<DriftScore>();
                if (racer.score == null) racer.score = car.gameObject.AddComponent<DriftScore>();
                racer.score.course = course;
                racer.score.enabled = true;
                racer.score.BeginContest(isPlayer);
                racer.listener = (what, points) => Count(racer, what, points);
                racer.score.Happened += racer.listener;
                if (isPlayer) Player = racer;
                else
                {
                    racer.pilot = car.GetComponent<DriftPilot>();
                    if (racer.pilot == null) racer.pilot = car.gameObject.AddComponent<DriftPilot>();
                    racer.pilot.path = path;
                    Teach(racer.pilot, level);
                    racer.pilot.cornerAngle -= i;
                    racer.pilot.enabled = false;
                    car.throttle = 0f;
                    car.brake = 0f;
                    car.handbrake = 1f;
                }
                racers.Add(racer);
            }
        }

        // Заезд закончился — машину больше не судят.
        public void Leave()
        {
            foreach (Racer racer in racers)
            {
                racer.score.Happened -= racer.listener;
                racer.score.EndContest();
                if (racer.IsPlayer) continue;
                racer.score.enabled = false;
                racer.pilot.enabled = false;
            }
        }

        private void Count(Racer racer, DriftEvent what, int points)
        {
            if (what == DriftEvent.Lost)
            {
                racer.lost++;
                if (racer.IsPlayer || racer.runs >= Runs || !racer.score.RunActive) return;
                racer.kept += points * steady;
                return;
            }
            if (what != DriftEvent.RunFinished && what != DriftEvent.NewRecord || racer.runs >= Runs) return;
            racer.runs++;
            float total = points + racer.kept;
            racer.kept = 0f;
            racer.banked += total;
            racer.best = Mathf.Max(racer.best, total);
        }

        public void Update(float dt)
        {
            Clock += dt;
            int tick = Mathf.Max(0, Mathf.CeilToInt(-Clock));
            if (tick < lastTick)
            {
                lastTick = tick;
                Tick?.Invoke(tick);
                if (tick == 0) State = Phase.Running;
            }
            foreach (Racer racer in racers)
            {
                if (racer.pilot != null && !racer.pilot.enabled && Clock >= racer.leaveAt)
                {
                    racer.pilot.enabled = true;
                    racer.car.handbrake = 0f;
                }
                if (racer.pilot != null && racer.pilot.enabled) Help(racer, dt);
                if (State != Phase.Finished) racer.Points = racer.banked + (racer.runs < Runs && racer.score.RunActive ? racer.score.RunPoints + racer.kept : 0f);
            }
            if (State != Phase.Finished) Sort();
            if (State != Phase.Running || Player.runs < Runs) return;

            // Игрок закончил. Кто ещё едет, тому досчитываем оставшийся путь по тому, как он ехал до сих пор.
            State = Phase.Finished;
            foreach (Racer racer in racers)
            {
                if (racer.runs >= Runs) continue;
                float done = racer.runs + (racer.score.RunActive ? racer.score.RunShare : 0f);
                racer.Points = done > 0.15f ? racer.Points / done * Runs : racer.Points;
                racer.estimated = true;
            }
            Sort();
            Finished?.Invoke();
        }

        // Соперника развернуло или вынесло: возвращаем на трассу, связку он при этом теряет.
        private void Help(Racer racer, float dt)
        {
            TrackPath path = course.Path;
            int nearest = path.NearestIndex(racer.car.transform.position);
            bool lost = racer.car.Body.linearVelocity.magnitude < 2f || !course.IsOnCourse(racer.car.transform.position, nearest)
                        || Vector3.Dot(racer.car.transform.up, Vector3.up) < 0.4f;
            racer.stuck = lost ? racer.stuck + dt : 0f;
            if (racer.stuck < 2.5f) return;
            Vector3 place = path.Point(nearest);
            if (racers.Any(other => other != racer && Vector3.Distance(other.car.transform.position, place) < 7f)) return;
            racer.stuck = 0f;
            racer.score.LoseChain();
            racer.car.PlaceRolling(place + Vector3.up * 0.1f, Quaternion.LookRotation(path.Direction(nearest), Vector3.up), 9f);
        }

        private void Sort()
        {
            racers.Sort((a, b) => b.Points.CompareTo(a.Points));
            for (int i = 0; i < racers.Count; i++) racers[i].place = i + 1;
        }
    }
}
