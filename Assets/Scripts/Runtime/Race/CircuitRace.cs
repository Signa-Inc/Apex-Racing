using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ApexRacing
{
    // Гонка по кругу: стартовая решётка, отсчёт, места и финиш.
    public class CircuitRace
    {
        public enum Phase { Countdown, Running, Finished }

        public class Racer
        {
            public Vehicle car;
            public RivalDriver brain;               // у игрока — null
            public string name;
            public LapCounter laps;
            public float finishTime;                // 0 — ещё едет
            public float bestLap;                   // лучший круг самой гонки: круги после финиша не в счёт
            public int place;
            public bool estimated;                  // финиш посчитан по отставанию, когда игрок уже закончил
            public bool IsPlayer => brain == null;
            public bool Out => outAt > 0;           // выбыл: проиграл круг или свернул к себе
            public bool left;                       // свернул сам
            public int outAt;                       // каким по счёту
            public float leaveAt = float.MaxValue;  // м от старта: здесь он сворачивает

            // Когда машина впервые проехала каждые десять метров пути: по этому считаем отставание.
            private const float Mark = 10f, Before = 200f;
            private readonly List<float> passed = new List<float>();

            internal float ahead;                   // м, на сколько стоял впереди игрока
            internal int order;

            internal void Note(float clock)
            {
                while ((passed.Count * Mark) - Before <= laps.Counted) passed.Add(clock);
            }

            internal float TimeAt(float progress)
            {
                float place = Mathf.Clamp((progress + Before) / Mark, 0f, passed.Count - 1);
                int k = Mathf.Min((int)place, Mathf.Max(0, passed.Count - 2));
                return passed.Count < 2 ? 0f : Mathf.Lerp(passed[k], passed[k + 1], place - k);
            }
        }

        public const float CountdownTime = 4f;

        public Vector3 Line { get; }                // черта старта и финиша

        public Phase State { get; private set; }
        public readonly List<Racer> racers = new List<Racer>();
        public Racer Player { get; private set; }
        public int Laps { get; private set; }
        public float Clock { get; private set; } = -CountdownTime;
        public event Action<int> Tick;              // 3, 2, 1, 0 — старт
        public event Action Finished;
        public event Action<Racer> Dropped;         // кто-то выбыл
        public event Action Chase;                  // фора кончилась, соперники поехали

        // Правила сюжета.
        public bool Knockout { get; set; }          // последний на каждом круге выбывает
        public float Delay { get; set; }            // с, столько соперники стоят после зелёного
        private int gone;                           // сколько уже выбыло
        private bool chasing;

        private int lastTick = 4;
        private PaceKeeper pace;

        // Для сюжета график строится на машине заезда, для свободной гонки на машине игрока.
        public void Keep(RacingLine line, string car, int level, bool sharp, bool jumps = false, RaceOrder order = null)
        {
            float back = -Player.laps.Progress;
            foreach (Racer racer in racers) racer.ahead = racer.laps.Progress + back;
            pace = new PaceKeeper(line, Player.car, car, Laps, back, level, sharp, jumps, order);
        }

        public CircuitRace(TrackPath path, RacingLine line, Vector3 start, Vehicle player, IReadOnlyList<Vehicle> rivals, IReadOnlyList<string> names, int laps, float skill, float temper = 0f, bool sharp = false, bool ghosts = false)
        {
            Laps = laps;
            Line = start;
            int count = rivals.Count + 1;
            int startIndex = path.NearestIndex(start);
            Vehicle[] all = ghosts ? rivals.ToArray() : rivals.Append(player).ToArray();   // сквозь призрака объезжать нечего
            for (int i = 0; i < count; i++)
            {
                bool isPlayer = i == count - 1;
                Vehicle car = isPlayer ? player : rivals[i];
                // Решётка в два ряда, игрок последний: обгонять интереснее.
                float back = 5f + i * 7.5f, side = (i % 2 == 0 ? -1f : 1f) * Mathf.Min(2.8f, path.width * 0.25f);
                int index = startIndex - Mathf.FloorToInt(back / path.spacing);
                Vector3 along = path.Direction(index);
                Vector3 spot = path.Point(index) - along * (back % path.spacing) + path.Side(index) * side + Vector3.up * 0.05f;
                car.Place(spot, Quaternion.LookRotation(along, Vector3.up));

                var racer = new Racer { car = car, name = isPlayer ? "Ты" : names[i], laps = new LapCounter(path, start), place = i + 1, order = i };
                if (isPlayer) racer.laps.gates = new Checkpoints(path, start);
                racer.laps.Reset(spot);
                if (isPlayer) Player = racer;
                else
                {
                    racer.brain = car.GetComponent<RivalDriver>();
                    racer.brain.others = all;
                    // Первые в решётке чуть сильнее: гонка не превращается в паровоз.
                    racer.brain.Begin(line, skill * (1f - i * 0.012f), side, sharp);
                    racer.brain.temper = ghosts ? 0f : temper;
                    racer.brain.prey = player;
                }
                racers.Add(racer);
            }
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
            if (State == Phase.Countdown)
            {
                if (Delay > 0f) foreach (Racer racer in racers) if (racer.brain != null) racer.brain.Idle = true;
                return;
            }
            if (!chasing && Clock >= Delay)
            {
                chasing = true;
                foreach (Racer racer in racers) if (racer.brain != null) racer.brain.Go = true;
                if (Delay > 0f) Chase?.Invoke();
            }

            foreach (Racer racer in racers)
            {
                if (racer.Out) continue;
                racer.laps.Step(dt, racer.car.transform.position);
                racer.Note(Clock);
                if (racer.finishTime <= 0f) racer.bestLap = racer.laps.BestLap;
                // После финиша никого не придерживаем: гонка на экране продолжается в полную силу.
                if (pace != null && racer.brain != null) racer.brain.Cap = State == Phase.Finished || racer.finishTime > 0f ? float.MaxValue : pace.Cap(racer.order, racer.laps.Progress, racer.ahead, Clock);
                if (racer.laps.Lap <= Laps) continue;
                if (racer.finishTime <= 0f) racer.finishTime = Clock - racer.laps.LapTime;
            }
            if (State == Phase.Running) DropOut();
            Sort();
            if (State != Phase.Running || Player.finishTime <= 0f) return;

            // Игрок финишировал: остальным время считаем по тому, сколько им осталось.
            State = Phase.Finished;
            foreach (Racer racer in racers)
            {
                if (racer.finishTime > 0f || racer.Out) continue;
                float whole = Laps * racer.laps.length, done = Mathf.Max(1f, racer.laps.Progress);
                racer.finishTime = Mathf.Max(Player.finishTime + 0.01f, Clock * whole / done);
                racer.estimated = true;
            }
            Sort();
            Finished?.Invoke();
        }

        // Кто выбывает прямо сейчас.
        private void DropOut()
        {
            Racer loser = null;
            foreach (Racer racer in racers)
            {
                if (racer.Out || racer.IsPlayer || racer.laps.Progress < racer.leaveAt) continue;
                racer.left = true;
                loser = racer;
            }
            // Все, кроме одного, закончили круг: этот один и выбывает. Последний круг решает обычный финиш.
            if (loser == null && Knockout && gone + 1 < Laps)
            {
                int behind = 0;
                foreach (Racer racer in racers)
                    if (!racer.Out && racer.laps.Lap <= gone + 1) { behind++; loser = racer; }
                if (behind != 1) loser = null;
            }
            if (loser == null) return;
            loser.outAt = ++gone;
            if (loser.brain != null) loser.brain.Calm = true;
            Dropped?.Invoke(loser);
            if (!loser.IsPlayer) return;
            State = Phase.Finished;
            Sort();
            Finished?.Invoke();
        }

        private void Sort()
        {
            racers.Sort((a, b) => a.Out || b.Out ? (a.Out ? a.outAt : int.MaxValue).CompareTo(b.Out ? b.outAt : int.MaxValue) * -1
                : a.finishTime > 0f && b.finishTime > 0f ? a.finishTime.CompareTo(b.finishTime)
                : a.finishTime > 0f ? -1 : b.finishTime > 0f ? 1 : b.laps.Counted.CompareTo(a.laps.Counted));
            for (int i = 0; i < racers.Count; i++) racers[i].place = i + 1;
        }

        // Отставание соперника от игрока в секундах: плюс — соперник впереди.
        // Это время, за которое отставший доехал или доедет до того же места, а не расстояние, делённое на скорость.
        public float Gap(Racer other) => other.Out ? 0f : other.laps.Counted > Player.laps.Counted
            ? Mathf.Max(0f, Clock - other.TimeAt(Player.laps.Counted)) : -Mathf.Max(0f, Clock - Player.TimeAt(other.laps.Counted));

        public static bool OffRoad(Vehicle car)
        {
            int outside = 0;
            foreach (Wheel wheel in car.Wheels) if (!wheel.grounded || wheel.surfaceGrip < 0.7f) outside++;
            return outside == 4 && car.GroundedWheels > 1;    // одно колесо в траве при прыжке ещё не срезка
        }
    }
}
