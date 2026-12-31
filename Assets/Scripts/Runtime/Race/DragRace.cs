using System;
using UnityEngine;

namespace ApexRacing
{
    // Заезд по прямой на четверть, половину или целую милю: светофор, реакция, фальстарт и отсечки, как на настоящем драг-стрипе.
    public class DragRace
    {
        public enum Phase { Staging, Countdown, Running, Finished }

        public static readonly float[] Lengths = { 402.34f, 804.67f, 1609.34f };
        public static readonly string[] LengthNames = { "1/4 мили", "1/2 мили", "1 миля" };
        public static readonly string[] LengthIds = { "quarter", "half", "mile" };       // имена в книге рекордов
        // Отсечки: у каждой дистанции свои пять, последняя — финиш, третья — середина.
        private static readonly float[][] AllMarks =
        {
            new[] { 18.29f, 100.58f, 201.17f, 304.8f, 402.34f },
            new[] { 18.29f, 201.17f, 402.34f, 603.5f, 804.67f },
            new[] { 18.29f, 402.34f, 804.67f, 1207f, 1609.34f }
        };
        private static readonly string[][] AllMarkNames =
        {
            new[] { "60 футов (18 м)", "330 футов (101 м)", "1/8 мили (201 м)", "1000 футов (305 м)", "1/4 мили (402 м)" },
            new[] { "60 футов (18 м)", "1/8 мили (201 м)", "1/4 мили (402 м)", "3/8 мили (604 м)", "1/2 мили (805 м)" },
            new[] { "60 футов (18 м)", "1/4 мили (402 м)", "1/2 мили (805 м)", "3/4 мили (1207 м)", "1 миля (1609 м)" }
        };
        public const int Splits = 5;
        public readonly int length;                 // номер дистанции
        public float[] Marks => AllMarks[length];
        public string[] MarkNames => AllMarkNames[length];
        public const float LaneOffset = 3.1f;       // м от середины дороги
        public const float RollOut = 0.3f;          // м: сдвинулся дальше — часы пошли
        private const float Step = 0.5f;            // с между лампами

        public class Runner
        {
            public Vehicle car;
            public int lane;                         // 0 — слева, 1 — справа
            public string name;
            public float reaction = -1f;             // с от зелёного до ухода со старта, минус у фальстарта
            public bool foul;
            public float elapsed = -1f;              // с от ухода со старта
            public readonly float[] splits = new float[Splits];
            public float halfSpeed, finishSpeed;
            public bool Finished => splits[Splits - 1] > 0f;
            public DragStunt stunt;
            internal bool stopping;                  // за финишем уже тормозит
            public bool Crashed => stunt.Flown;      // оторвало от земли, до финиша уже не доедет
            public float penalty;                    // с, за повторные фальстарты
            public float Total => reaction + splits[Splits - 1] + penalty;  // у кого меньше, тот и победил
            internal Vector3 start;
            internal int next;
            internal float travelled, finishOver;
        }

        public Phase State { get; private set; }
        public Runner Player { get; private set; }
        public Runner Rival { get; private set; }
        public float Clock { get; private set; }     // с, минус — до зелёного
        public Runner Solo { get; set; }             // на стенде едет только он
        // «Профи»: при такой реакции игрока на табло машины пересекают черту вровень. Меньше нуля — соперник едет сам по себе.
        public float Neck { get; set; } = -1f;
        public bool PlayerWon { get; private set; }
        public bool Jumped => Player.foul || Rival.foul && Solo == null;     // старт сорван кем-то из двоих: его объявят заново
        public event Action<int> LampOn;             // 1..3 — жёлтые, 4 — зелёный, 5 — красный
        public event Action NoseUp;                  // машину игрока вот-вот оторвёт: пора отпускать газ
        public event Action<Runner> Flew;
        public event Action Finished;

        private readonly DragTree tree;
        private readonly float rivalRelease, rivalLaunch;   // когда соперник отпускает тормоз, с после зелёного
        private readonly KeyboardDriver pedals;              // клавиши игрока: по ним виден фальстарт
        private readonly float runoff;               // м за финишем, на которых надо остановиться
        private readonly Vector3 forward;
        private const float CrashTime = 3.4f;        // с от отрыва до итогов: досматриваем полёт
        private float greenAt, time, waitEnd;
        private int lamps;

        public DragRace(DragTree tree, Vehicle player, Vehicle rival, string rivalName, Vector3 line, Vector3 forward, float wait, float rivalRelease, float rivalLaunch = 1f, bool flights = false, int length = 0, float runoff = 600f)
        {
            this.length = length;
            this.runoff = runoff;
            this.tree = tree;
            this.rivalRelease = rivalRelease;               // в игре не меньше нуля; стенд нарочно отпускает раньше
            pedals = player.GetComponent<KeyboardDriver>();
            this.rivalLaunch = rivalLaunch;
            this.forward = forward;
            Player = Line(player, 0, "Ты", line, flights);
            Rival = Line(rival, 1, rivalName, line, flights);
            Player.stunt.Changed += phase => { if (phase == DragStunt.Phase.Rising && Player.stunt.Plan == DragStunt.Kind.Flight) NoseUp?.Invoke(); };
            greenAt = wait + Step * 3f;
            tree.gameObject.SetActive(true);
            tree.Clear();
            tree.Set(0, DragTree.Stage, true);
            tree.Set(1, DragTree.Stage, true);
        }

        private Runner Line(Vehicle car, int lane, string name, Vector3 line, bool flights)
        {
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 place = line + right * (lane == 0 ? -LaneOffset : LaneOffset) - forward * (car.Spec.body.wheelbase * 0.5f + 0.35f) + Vector3.up * 0.05f;
            car.Place(place, Quaternion.LookRotation(forward, Vector3.up));
            var runner = new Runner { car = car, lane = lane, name = name, start = place, stunt = new DragStunt(car, lane, flights) };
            runner.stunt.Changed += phase => { if (phase == DragStunt.Phase.Flying) Flew?.Invoke(runner); };
            return runner;
        }

        public void Update(float dt)
        {
            if (Jumped)
            {
                StopRival();
                return;
            }
            time += dt;
            Clock = time - greenAt;
            if (!Rival.Crashed && Solo != Player) DriveRival();
            if (Neck >= 0f && Solo == null) StayClose();
            foreach (Runner runner in new[] { Player, Rival })
            {
                if (Solo != null && Solo != runner) continue;
                KeepLane(runner);
                if (runner.Finished) Brake(runner, dt);
            }
            Player.stunt.Step(dt, Player.elapsed > 0f && !Player.Finished);
            Rival.stunt.Step(dt, Rival.elapsed > 0f && !Rival.Finished);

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

            // Трогаться можно только с зелёного: отпустил тормоз под газом на жёлтых — фальстарт, даже если машина ещё не сдвинулась.
            if (Solo == null && lamps > 0 && Clock < 0f && pedals != null && pedals.Pushing)
            {
                Player.reaction = Clock;
                Jump(Player);
                return;
            }

            Measure(Player, dt);
            Measure(Rival, dt);
            if (State == Phase.Finished || State == Phase.Staging) return;

            // Итог, когда финишировали оба. Кто застрял — ждём недолго.
            bool playerDone = Player.Finished, rivalDone = Rival.Finished;
            if (playerDone != rivalDone) waitEnd += dt;
            bool seen = Player.Crashed && Player.stunt.FlownFor > CrashTime || Rival.Crashed && playerDone && Rival.stunt.FlownFor > CrashTime;
            if (playerDone && rivalDone || seen || waitEnd > 9f || Clock > 75f)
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
                if (runner.reaction < 0f && Solo == null && !runner.foul) Jump(runner);      // на стенде нарочно уходят до зелёного
                return;
            }
            runner.elapsed += dt;
            while (runner.next < Marks.Length && runner.travelled - RollOut >= Marks[runner.next])
            {
                float over = (runner.travelled - RollOut - Marks[runner.next]) / Mathf.Max(0.1f, (runner.travelled - before) / dt);
                runner.splits[runner.next] = runner.elapsed - over;
                float speed = runner.car.SpeedKmh;
                if (runner.next == 2) runner.halfSpeed = speed;
                if (runner.next == Splits - 1)
                {
                    runner.finishSpeed = speed;
                    runner.finishOver = over;
                }
                runner.next++;
            }
        }

        private void Jump(Runner runner)
        {
            runner.foul = true;
            tree.Set(runner.lane, DragTree.Stage, false);
            for (int i = 1; i < DragTree.Bulbs; i++) tree.Set(runner.lane, i, i == DragTree.Red);
            LampOn?.Invoke(DragTree.Red);
        }

        // Руля в драге нет: машину держит её дорожка.
        private void KeepLane(Runner runner)
        {
            Vehicle car = runner.car;
            if (runner.Crashed) return;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            float off = Vector3.Dot(car.transform.position - runner.start, right), slide = Vector3.Dot(car.Body.linearVelocity, right);
            float turned = Vector3.SignedAngle(forward, Vector3.ProjectOnPlane(car.transform.forward, Vector3.up), Vector3.up) * Mathf.Deg2Rad;
            car.steer = 0f;
            car.Body.AddForce(right * Mathf.Clamp((-off * 3f - slide) * 0.5f, -0.5f, 0.5f), ForceMode.VelocityChange);
            car.Body.AddTorque(Vector3.up * Mathf.Clamp((-turned * 6f - car.Body.angularVelocity.y) * 0.5f, -0.4f, 0.4f), ForceMode.VelocityChange);
        }

        // За финишем машина разгоняется дальше, пока полосы хватает на остановку, а потом тормозит сама. Быстрым помогает парашют, которого не видно.
        private void Brake(Runner runner, float dt)
        {
            Vehicle car = runner.car;
            float left = Marks[Splits - 1] + runoff - runner.travelled, speed = car.ForwardSpeed;
            if (!runner.stopping && !runner.Crashed && left > speed * speed / (2f * 6f) + 40f)
            {
                car.throttle = 1f;
                car.brake = car.handbrake = 0f;
                car.nitro = speed > 14f;
                return;
            }
            runner.stopping = true;                  // начали тормозить — больше не газуем
            car.throttle = 0f;
            car.nitro = false;
            car.brake = speed > 1f ? 0.55f : 1f;
            if (speed < 4f) return;
            float needed = speed * speed / (2f * Mathf.Max(8f, left));
            if (needed > 7f) car.Body.AddForce(-forward * ((needed - 7f) * 1.3f * dt), ForceMode.VelocityChange);
        }

        private void StopRival()
        {
            Rival.car.throttle = 0f;
            Rival.car.brake = Rival.car.handbrake = 1f;
            Rival.car.nitro = false;
        }

        // Соперник держится нос в нос: чуть прибавляет или придерживает. Кто впереди у черты, решает реакция игрока:
        // быстрее Neck — он, медленнее — соперник, но не больше чем на полторы-две сотых: это метр на финише. Отпустил газ или взлетел — ждать его никто не будет.
        private void StayClose()
        {
            Runner player = Player, rival = Rival;
            if (player.elapsed <= 0f || player.Finished || rival.Finished || rival.elapsed <= 0f
                || player.Crashed || rival.Crashed || player.car.throttle < 0.5f) return;
            float lead = Mathf.Clamp((Neck - player.reaction) * 0.2f, -0.015f, 0.015f) + 0.003f;     // с: на столько игрок должен опередить
            float behind = player.travelled - lead * player.car.ForwardSpeed - rival.travelled;   // м до нужного места
            float push = behind * 2f + (player.car.ForwardSpeed - rival.car.ForwardSpeed) * 2.8f;
            rival.car.Body.AddForce(forward * Mathf.Clamp(push, -2.5f, 3f), ForceMode.Acceleration);
        }

        private void DriveRival()
        {
            Vehicle car = Rival.car;
            bool go = Clock >= rivalRelease;
            car.throttle = go ? Mathf.Lerp(rivalLaunch, 1f, car.ForwardSpeed / 16f) : 1f;
            car.handbrake = go ? 0f : 1f;
            car.brake = go ? 0f : 1f;
            car.nitro = go && car.ForwardSpeed > 14f;
        }
    }
}
