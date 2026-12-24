using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ApexRacing
{
    // Соревнование по дрифту: машины уходят на трассу по очереди, каждая по своему сигналу светофора.
    // Друг друга они не задевают. Побеждает тот, у кого больше очков за все заезды.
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
            public bool estimated;                   // не доехал до конца, когда закончил игрок: счёт досчитан по его темпу
            public float Points { get; internal set; }
            public bool IsPlayer => pilot == null;
            internal float leaveAt, stuck;
            public int lost;                         // сколько связок потерял
            internal Action<DriftEvent, int> listener;
        }

        private const float Wait = 3.5f;             // с до первой машины
        private const float Between = 3.4f;          // с между машинами
        public const float Beat = 0.8f;              // с между лампами: три жёлтые и зелёная
        private const float GreenTime = 0.9f;

        public Phase State { get; private set; }
        public readonly List<Racer> racers = new List<Racer>();
        public Racer Player { get; private set; }
        public int Runs { get; private set; }
        public float Clock { get; private set; }     // с, минус — до старта игрока
        public event Action<int> Tick;               // 3, 2, 1, 0 — старт игрока
        public event Action Finished;
        public event Action<Racer, int> Lamp;        // чья очередь и какая лампа зажглась
        public Racer Turn { get; private set; }      // чей сигнал сейчас на светофоре
        public int LampNow { get; private set; }     // одна из DragTree: жёлтые, зелёная или красная

        private readonly DriftCourse course;
        private readonly float level;
        private int lastTick = 4;

        // Насколько уверенно едет соперник: угол, запас по скорости и как часто он теряет занос.
        private static readonly float[] Angles = { 25f, 31f, 36f, 40f }, Speeds = { 0.5f, 0.55f, 0.6f, 0.62f }, Slips = { 0.5f, 0.28f, 0.12f, 0.03f };

        private static readonly float[] ShowAngles = { 26f, 28f, 34f, 46f }, ShowSpeeds = { 0.4f, 0.48f, 0.6f, 0.74f }, ShowSlips = { 0.95f, 0.9f, 0.58f, 0.02f };

        // Дрифтеры настроены на обычное сцепление. С цепкими шинами аркады они плохо срываются в занос и вылетают.
        public const float PilotGrip = 1f;

        public static void Teach(DriftPilot pilot, float level)
        {
            pilot.cornerAngle = Blend(Angles, level);
            pilot.gripShare = Blend(Speeds, level);
            pilot.mistakes = Blend(Slips, level);
            pilot.gripShare -= 0.05f;      // новичок с запасом: тяжёлые машины на нём вылетали
            pilot.showy = false;
            // Со «Средней» соперники едут на управлении игрока и держат занос весь круг.
            if (level < 0.5f) return;
            pilot.showy = true;
            pilot.cornerAngle = Blend(ShowAngles, level);
            pilot.gripShare = Blend(ShowSpeeds, level);
            pilot.mistakes = Blend(ShowSlips, level);
        }

        // Мастерство в сюжете бывает и между двумя уровнями сложности.
        private static float Blend(float[] values, float level)
        {
            int low = Mathf.Clamp((int)level, 0, values.Length - 2);
            return Mathf.Lerp(values[low], values[low + 1], level - low);
        }

        public DriftContest(DriftCourse course, Vehicle player, IReadOnlyList<Vehicle> rivals, IReadOnlyList<string> names, int runs, float level)
        {
            this.course = course;
            this.level = level;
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
                    car.gripBoost = PilotGrip;
                    racer.pilot.cornerAngle -= i;
                    racer.pilot.enabled = false;
                    car.throttle = 0f;
                    car.brake = 0f;
                    car.handbrake = 1f;
                }
                racers.Add(racer);
            }
            queue = racers.ToArray();
            Turn = queue[0];
            LampNow = DragTree.Red;
            Vehicle.MakeGhosts(queue.Select(r => r.car).ToArray(), true);
        }

        private readonly Racer[] queue;              // в порядке старта

        // Красный — жди, три жёлтых — готовься, зелёный — твоя очередь ехать. Потом светофор переходит к следующему.
        private void WatchLights()
        {
            Racer turn = queue[queue.Length - 1];
            foreach (Racer racer in queue)
                if (Clock < racer.leaveAt + GreenTime) { turn = racer; break; }
            float left = turn.leaveAt - Clock;
            int lamp = left <= 0f ? DragTree.Green : left > Beat * 3f ? DragTree.Red : DragTree.Amber3 + 1 - Mathf.CeilToInt(left / Beat);
            if (turn == Turn && lamp == LampNow) return;
            Turn = turn;
            LampNow = lamp;
            Lamp?.Invoke(turn, lamp);
        }

        public bool LightsOn => Clock < GreenTime + 0.6f;

        // Заезд закончился — машину больше не судят.
        public void Leave()
        {
            Vehicle.MakeGhosts(queue.Select(r => r.car).ToArray(), false);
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
                return;
            }
            if (what != DriftEvent.RunFinished && what != DriftEvent.NewRecord || racer.runs >= Runs) return;
            racer.runs++;
            racer.banked += points;
            racer.best = Mathf.Max(racer.best, points);
        }

        public void Update(float dt)
        {
            Clock += dt;
            WatchLights();
            int tick = Mathf.Max(0, Mathf.CeilToInt(-Clock / Beat));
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
                if (State != Phase.Finished) racer.Points = racer.banked + (racer.runs < Runs && racer.score.RunActive ? racer.score.RunPoints + racer.score.Chain * racer.score.Multiplier : 0f);
            }
            if (State != Phase.Finished) Sort();
            if (State != Phase.Running || Player.runs < Runs) return;

            // Игрок закончил. Кто ещё едет, тому досчитываем оставшийся путь по тому, как он ехал до сих пор.
            State = Phase.Finished;
            foreach (Racer racer in racers)
            {
                if (racer.runs >= Runs) continue;
                float done = racer.runs + (racer.score.RunActive ? racer.score.RunShare : 0f);
                racer.Points = Expected(racer.Points, done, Runs, level);
                racer.estimated = true;
            }
            Sort();
            Finished?.Invoke();
        }

        // points вместе с текущей связкой, done — сколько заездов позади. Остаток пути едет не хуже, чем обычно ездит на своём уровне.
        public static float Expected(float points, float done, int runs, float level)
        {
            float usual = StoryOdds.DriftPoints(level) * 0.9f, sofar = done > 0.15f ? points / done : 0f;
            return points + Mathf.Max(0f, runs - done) * Mathf.Max(usual, sofar);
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
