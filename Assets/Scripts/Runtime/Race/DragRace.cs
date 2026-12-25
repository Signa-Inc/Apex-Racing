using System;
using UnityEngine;

namespace ApexRacing
{
    // Заезд на четверть мили: светофор, реакция, фальстарт и отсечки, как на настоящем драг-стрипе.
    public class DragRace
    {
        public enum Phase { Staging, Countdown, Running, Finished }

        public static readonly float[] Marks = { 18.29f, 100.58f, 201.17f, 304.8f, 402.34f };
        public static readonly string[] MarkNames = { "60 футов (18 м)", "330 футов (101 м)", "1/8 мили (201 м)", "1000 футов (305 м)", "1/4 мили (402 м)" };
        public const float LaneOffset = 3.1f;       // м от середины дороги
        public const float RollOut = 0.3f;          // м: сдвинулся дальше — часы пошли
        private const float Step = 0.5f;            // с между лампами
        public const float Lead = 0.12f;            // с: на столько раньше своей реакции соперник отпускает тормоз

        public class Runner
        {
            public Vehicle car;
            public int lane;                         // 0 — слева, 1 — справа
            public string name;
            public float reaction = -1f;             // с от зелёного до ухода со старта, минус у фальстарта
            public bool foul;
            public float elapsed = -1f;              // с от ухода со старта
            public readonly float[] splits = new float[Marks.Length];
            public float halfSpeed, finishSpeed;
            public bool Finished => splits[Marks.Length - 1] > 0f;
            public float penalty;                    // с, за повторные фальстарты
            public float Total => reaction + splits[Marks.Length - 1] + penalty;  // у кого меньше, тот и победил
            internal Vector3 start;
            internal int next;
            internal float travelled;
        }

        public Phase State { get; private set; }
        public Runner Player { get; private set; }
        public Runner Rival { get; private set; }
        public float Clock { get; private set; }     // с, минус — до зелёного
        public bool PlayerWon { get; private set; }
        public bool HandedOver { get; set; }         // после финиша соперника ведёт автопилот
        public event Action<int> LampOn;             // 1..3 — жёлтые, 4 — зелёный, 5 — красный
        public event Action Finished;

        private readonly DragTree tree;
        private readonly float rivalReaction, rivalLaunch;
        private readonly Vector3 forward;
        private float greenAt, time, waitEnd;
        private int lamps;

        public DragRace(DragTree tree, Vehicle player, Vehicle rival, string rivalName, Vector3 line, Vector3 forward, float wait, float rivalReaction, float rivalLaunch = 1f)
        {
            this.tree = tree;
            this.rivalReaction = rivalReaction;
            this.rivalLaunch = rivalLaunch;
            this.forward = forward;
            Player = Line(player, 0, "Ты", line);
            Rival = Line(rival, 1, rivalName, line);
            greenAt = wait + Step * 3f;
            tree.gameObject.SetActive(true);
            tree.Clear();
            tree.Set(0, DragTree.Stage, true);
            tree.Set(1, DragTree.Stage, true);
        }

        private Runner Line(Vehicle car, int lane, string name, Vector3 line)
        {
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 place = line + right * (lane == 0 ? -LaneOffset : LaneOffset) - forward * (car.Spec.body.wheelbase * 0.5f + 0.35f) + Vector3.up * 0.05f;
            car.Place(place, Quaternion.LookRotation(forward, Vector3.up));
            return new Runner { car = car, lane = lane, name = name, start = place };
        }

        public void Update(float dt)
        {
            if (Player.foul)                         // старт сорван: его объявят заново
            {
                StopRival();
                return;
            }
            time += dt;
            Clock = time - greenAt;
            if (!HandedOver) DriveRival();

            int due = Mathf.Clamp(Mathf.FloorToInt((Clock + Step * 3f) / Step) + 1, 0, 4);
            if (State == Phase.Staging && due > 0) State = Phase.Countdown;
            while (lamps < due)
            {
                lamps++;
                foreach (Runner runner in new[] { Player, Rival })
                {
                    if (lamps > 1) tree.Set(runner.lane, lamps - 1, false);
                    if (!runner.foul) tree.Set(runner.lane, lamps, true);
                }
                LampOn?.Invoke(lamps);
                if (lamps == 4 && State == Phase.Countdown) State = Phase.Running;
            }

            Measure(Player, dt);
            Measure(Rival, dt);
            if (State == Phase.Finished || State == Phase.Staging) return;

            // Итог, когда финишировали оба. Кто застрял — ждём недолго.
            bool playerDone = Player.Finished, rivalDone = Rival.Finished;
            if (playerDone != rivalDone) waitEnd += dt;
            if (playerDone && rivalDone || waitEnd > 9f || Clock > 45f)
            {
                PlayerWon = !Player.foul && playerDone && (Rival.foul || !rivalDone || Player.Total < Rival.Total);
                State = Phase.Finished;
                Finished?.Invoke();
            }
        }

        private void Measure(Runner runner, float dt)
        {
            float before = runner.travelled;
            runner.travelled = Vector3.Dot(runner.car.transform.position - runner.start, forward);
            if (runner.elapsed < 0f)
            {
                if (runner.travelled < RollOut) return;
                // Метку пересекли чуть раньше конца шага: для фальстарта важны и тысячные.
                float late = dt * Mathf.Clamp01((runner.travelled - RollOut) / Mathf.Max(0.0001f, runner.travelled - before));
                runner.reaction = Clock - late;
                runner.elapsed = late;
                tree.Set(runner.lane, DragTree.Stage, false);
                if (runner.reaction < 0f)
                {
                    runner.foul = true;
                    for (int i = 1; i < DragTree.Bulbs; i++) tree.Set(runner.lane, i, i == DragTree.Red);
                    LampOn?.Invoke(DragTree.Red);
                }
                return;
            }
            runner.elapsed += dt;
            while (runner.next < Marks.Length && runner.travelled - RollOut >= Marks[runner.next])
            {
                float over = (runner.travelled - RollOut - Marks[runner.next]) / Mathf.Max(0.1f, (runner.travelled - before) / dt);
                runner.splits[runner.next] = runner.elapsed - over;
                float speed = runner.car.SpeedKmh;
                if (runner.next == 2) runner.halfSpeed = speed;
                if (runner.next == Marks.Length - 1) runner.finishSpeed = speed;
                runner.next++;
            }
        }

        private void StopRival()
        {
            Rival.car.throttle = 0f;
            Rival.car.brake = Rival.car.handbrake = 1f;
            Rival.car.nitro = false;
        }

        private void DriveRival()
        {
            Vehicle car = Rival.car;
            bool go = Clock > rivalReaction - Lead; // пока машина тронется, проходит ещё немного
            bool done = Rival.Finished;
            car.throttle = done ? 0f : go ? Mathf.Lerp(rivalLaunch, 1f, car.ForwardSpeed / 16f) : 1f;
            car.handbrake = go ? 0f : 1f;
            car.brake = !go ? 1f : done ? 0.55f : 0f;
            car.nitro = go && !done && car.ForwardSpeed > 14f;
            // Держится своей дорожки.
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            float off = Vector3.Dot(car.transform.position - Rival.start, right);
            float heading = Vector3.SignedAngle(forward, car.transform.forward, Vector3.up);
            float ease = 1f / (1f + car.ForwardSpeed * 0.05f);
            car.steer = go ? Mathf.Clamp((-off * 1.6f - heading * 1.1f) * ease, -12f, 12f) : 0f;
        }
    }
}
