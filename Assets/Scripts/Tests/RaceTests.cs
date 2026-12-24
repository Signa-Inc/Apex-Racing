using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace ApexRacing.Tests
{
    public class RaceTests
    {
        private readonly List<GameObject> made = new List<GameObject>();

        [TearDown]
        public void Clean()
        {
            foreach (GameObject item in made) Object.DestroyImmediate(item);
            made.Clear();
        }

        // Против любой машины, даже Chiron, в драге найдётся ровня: соперника готовят, пока он не поедет за нужное время.
        [TestCase("vaz2107"), TestCase("s15"), TestCase("f40"), TestCase("chiron"), TestCase("gemera")]
        public void DragAlwaysHasAWorthyRival(string id)
        {
            CarInfo mine = CarLibrary.Find(id);
            foreach (int preset in new[] { 0, 1 })
            {
                float time = DragEstimate.Time(mine.Presets[preset].Build(mine.Stock), GameSession.GripBoost);
                foreach (float pace in new[] { 1.06f, 1.02f, 0.985f, 0.955f })
                {
                    int equal = 0;
                    foreach (CarInfo info in CarLibrary.All)
                        if (info != mine && Mathf.Abs(DragEstimate.Time(DragEstimate.Match(info, time * pace, GameSession.GripBoost), GameSession.GripBoost) - time * pace) < 0.06f) equal++;
                    Assert.GreaterOrEqual(equal, 4, $"{id}, настройка {preset}: за {time * pace:0.00} с проезжают слишком мало машин");
                }
            }
        }

        private static readonly string[] Everyone = System.Array.ConvertAll(CarLibrary.All, car => car.id);

        // Прикидка подбирает сопернику силы, поэтому она обязана совпадать с настоящим заездом.
        [Test]
        public void DragEstimateIsHonest([ValueSource(nameof(Everyone))] string id)
        {
            CarInfo info = CarLibrary.Find(id);
            var said = new System.Text.StringBuilder();
            float worst = 0f;
            foreach (float stage in new[] { -0.5f, 0f, 0.35f, 0.7f, 1f })
            {
                CarSpec spec = DragEstimate.Prepare(info.Presets[0].Build(info.Stock), stage);
                float guess = DragEstimate.Time(spec, 1f), real = -1f;
                using (var lab = new CarLab(spec))
                {
                    Vehicle car = lab.car;
                    car.Assists.launchControl = true;
                    lab.Run(1.5f, () => { car.throttle = 1f; car.brake = 1f; car.handbrake = 1f; });
                    car.brake = car.handbrake = 0f;
                    float from = car.transform.position.z, left = -1f;
                    lab.RunUntil(() =>
                    {
                        float way = car.transform.position.z - from;
                        if (left < 0f && way >= 0.3f) left = lab.time;
                        if (way < 402.64f) return false;
                        real = lab.time - left;
                        return true;
                    }, 30f, () =>
                    {
                        car.nitro = car.ForwardSpeed > 14f;
                        car.steer = Mathf.Clamp(-car.transform.position.x * 1.6f - Vector3.SignedAngle(Vector3.forward, car.transform.forward, Vector3.up) * 1.1f, -12f, 12f) / (1f + car.ForwardSpeed * 0.05f);
                    });
                }
                said.Append($" {stage:0.00}:{guess:0.00}/{real:0.00}");
                worst = Mathf.Max(worst, Mathf.Abs(real / guess - 1f));
            }
            Debug.Log($"[INFO] драг {id}:{said}");
            Assert.Less(worst, 0.06f, said.ToString());
        }

        // Улицы на круглой карте обрезаются по кругу: снаружи не рисуется ничего.
        [Test]
        public void MiniMapNeverDrawsOutsideItsCircle()
        {
            var random = new System.Random(5);
            Vector2 Any() => new Vector2((float)random.NextDouble() * 900f - 330f, (float)random.NextDouble() * 900f - 330f);
            var middle = new Vector2(115f, 115f);
            int seen = 0;
            for (int i = 0; i < 2000; i++)
            {
                Vector2 a = Any(), b = Any(), from = a, to = b;
                if (!MiniMap.CutToFace(ref a, ref b, 4f)) continue;
                seen++;
                Assert.Less(Vector2.Distance(a, middle), 111.1f);
                Assert.Less(Vector2.Distance(b, middle), 111.1f);
                Assert.Less(Mathf.Abs((a.x - from.x) * (to.y - from.y) - (a.y - from.y) * (to.x - from.x)) / Vector2.Distance(from, to), 0.05f, "отрезок сдвинулся");
            }
            Assert.Greater(seen, 100);
        }

        // Овал: две прямые по 400 м и два разворота радиусом 60 м.
        private TrackPath Oval()
        {
            var points = new List<Vector3>();
            for (int i = 0; i < 100; i++) points.Add(new Vector3(-60f, 0f, -200f + i * 4f));
            int steps = Mathf.RoundToInt(Mathf.PI * 60f / 4f);
            for (int i = 0; i < steps; i++) { float a = Mathf.PI * i / steps; points.Add(new Vector3(-60f * Mathf.Cos(a), 0f, 200f + 60f * Mathf.Sin(a))); }
            for (int i = 0; i < 100; i++) points.Add(new Vector3(60f, 0f, 200f - i * 4f));
            for (int i = 0; i < steps; i++) { float a = Mathf.PI * i / steps; points.Add(new Vector3(60f * Mathf.Cos(a), 0f, -200f - 60f * Mathf.Sin(a))); }
            var item = new GameObject("Oval");
            made.Add(item);
            var path = item.AddComponent<TrackPath>();
            path.points = points.ToArray();
            path.spacing = 4f;
            return path;
        }

        // Квадрат со скруглёнными углами радиусом 40 м.
        private TrackPath Square()
        {
            var points = new List<Vector3>();
            Vector3 place = Vector3.zero;
            float heading = 0f;
            void Go(float turn)
            {
                heading += turn * 0.5f;
                place += Quaternion.Euler(0f, heading, 0f) * Vector3.forward * 4f;
                heading += turn * 0.5f;
                points.Add(place);
            }
            for (int side = 0; side < 4; side++)
            {
                for (int i = 0; i < 60; i++) Go(0f);
                for (int i = 0; i < 16; i++) Go(90f / 16f);
            }
            var item = new GameObject("Square");
            made.Add(item);
            var path = item.AddComponent<TrackPath>();
            path.points = points.ToArray();
            path.spacing = 4f;
            return path;
        }

        [Test]
        public void RacingLineIsWiderThanTheRoadCenter()
        {
            TrackPath path = Square();
            var line = new RacingLine(path);
            float worst = 0f, widest = 0f;
            for (int i = 0; i < line.Count; i++)
            {
                worst = Mathf.Max(worst, Mathf.Abs(line.curvature[i]));
                widest = Mathf.Max(widest, Mathf.Abs(line.offset[i]));
            }
            Assert.Less(widest, path.width * 0.5f - 1.6f, "траектория вылезла за край");
            Assert.Greater(1f / worst, 48f, "повороты не стали шире");
            Assert.Greater(widest, 3f, "ширина дороги не используется");
        }

        [Test]
        public void LapIsTimedToTheThousandth()
        {
            TrackPath path = Oval();
            var laps = new LapCounter(path, new Vector3(-60f, 0f, 0f));
            float length = path.points.Length * 4f, speed = 50f, place = 30f * 4f; // едем от точки 30, линия на точке 50
            laps.Reset(At(path, place));
            var done = new List<float>();
            laps.LapDone += time => done.Add(time);
            for (int i = 0; i < 6000 && done.Count < 2; i++)
            {
                place += speed * 0.01f;
                laps.Step(0.01f, At(path, place));
            }
            Assert.AreEqual(2, done.Count);
            Assert.AreEqual(length / speed, done[1], 0.02f);
            Assert.AreEqual(done[1], laps.sectorTimes[0] + laps.sectorTimes[1] + laps.sectorTimes[2], 0.001f, "сектора складываются в круг");
        }

        [Test]
        public void CuttingAndTurningBackDoNotGiveALap()
        {
            TrackPath path = Oval();
            var laps = new LapCounter(path, new Vector3(-60f, 0f, 0f));
            laps.Reset(At(path, 190f));
            int counted = 0;
            laps.LapDone += _ => counted++;
            float place = 190f;
            for (int i = 0; i < 100; i++) laps.Step(0.01f, At(path, place += 0.5f));  // пересекли линию
            Assert.AreEqual(1, laps.Lap);
            for (int i = 0; i < 200; i++) laps.Step(0.01f, At(path, place -= 0.5f));  // вернулись за неё
            Assert.IsTrue(laps.WrongWay);
            for (int i = 0; i < 200; i++) laps.Step(0.01f, At(path, place += 0.5f));  // и снова пересекли
            Assert.AreEqual(1, laps.Lap, "туда-обратно через линию — не круг");
            Assert.AreEqual(0, counted);
        }

        [Test]
        public void ReturnAcrossTheLineStillCountsTheLap()
        {
            TrackPath path = Oval();
            var laps = new LapCounter(path, new Vector3(-60f, 0f, 0f));
            float length = path.points.Length * 4f, place = 190f;
            laps.Reset(At(path, place));
            for (int i = 0; i < 100; i++) laps.Step(0.01f, At(path, place += 0.5f));
            Assert.AreEqual(1, laps.Lap);
            Assert.AreEqual(place - 200f, laps.InLap, 0.1f);
            // Сдали назад за линию: это всё ещё самое начало круга, а не его конец.
            for (int i = 0; i < 100; i++) laps.Step(0.01f, At(path, place -= 0.5f));
            Assert.AreEqual(0f, laps.InLap);
            while (place < 200f + length - 1f) laps.Step(0.01f, At(path, place += 0.5f));
            Assert.AreEqual(1, laps.Lap);
            laps.Moved(At(path, place += 2f));       // клавиша R поставила машину сразу за линией
            Assert.AreEqual(2, laps.Lap, "гонка не закончилась бы никогда");
        }

        [Test]
        public void MissedGateHoldsTheLapUntilTheCarReturns()
        {
            TrackPath path = Oval();
            var laps = new LapCounter(path, new Vector3(-60f, 0f, 0f)) { gates = new Checkpoints(path, new Vector3(-60f, 0f, 0f)) };
            float length = path.points.Length * 4f, place = 190f, aside = 0f;
            Vector3 Here() { int i = Mathf.RoundToInt(place / 4f); return At(path, place) + path.Side(i) * aside; }
            laps.Reset(Here());
            int done = 0;
            laps.LapDone += _ => done++;
            void Go(float to) { float step = Mathf.Sign(to - place) * 0.5f; while (Mathf.Abs(to - place) > 0.3f) { place += step; laps.Step(0.01f, Here()); } }

            // Чистый круг засчитан, ворота взяты все.
            Go(200f + length + 5f);
            Assert.AreEqual(1, done);
            Assert.AreEqual(2, laps.Lap);
            Assert.IsFalse(laps.gates.Missed);

            // Вторые ворота объехали по траве.
            float gate = 200f + length + laps.gates.gates[1].distance;
            Go(gate - 20f);
            Assert.AreEqual(1, laps.gates.Next);
            aside = laps.gates.gates[1].half + 6f;
            Go(gate + 20f);
            aside = 0f;
            Assert.IsTrue(laps.gates.Missed);
            Go(200f + 2f * length + 30f);
            Assert.AreEqual(1, done, "без пропущенных ворот круг не считается");
            Assert.AreEqual(gate - 200f, laps.Counted, 1f, "и место в гонке не растёт");

            // Вернулись, проехали между флагами и доехали круг.
            Go(gate - 20f);
            Assert.IsFalse(laps.gates.Missed);
            Assert.IsFalse(laps.WrongWay && laps.gates.Missed);
            Go(200f + 2f * length + 5f);
            Assert.AreEqual(2, done);
            Assert.AreEqual(3, laps.Lap);
        }

        // Уехал на траву, пропустил ворота, вернулся клавишей: плашки нет, круг засчитан и может стать лучшим.
        [Test]
        public void ReturnKeyHidesTheMissAndTheLapStillCounts()
        {
            TrackPath path = Oval();
            var laps = new LapCounter(path, new Vector3(-60f, 0f, 0f)) { gates = new Checkpoints(path, new Vector3(-60f, 0f, 0f)) };
            float length = path.points.Length * 4f, place = 190f, aside = 0f;
            Vector3 Here() => At(path, place) + path.Side(Mathf.RoundToInt(place / 4f)) * aside;
            void Go(float to) { while (place < to) { place += 0.5f; laps.Step(0.01f, Here()); } }
            laps.Reset(Here());
            float gate = 200f + laps.gates.gates[1].distance;
            Go(gate - 20f);
            aside = laps.gates.gates[1].half + 12f;
            Go(gate + 20f);
            Assert.IsTrue(laps.gates.Missed);
            aside = 0f;
            place = gate - 25f;
            laps.Moved(Here());
            Assert.IsFalse(laps.gates.Missed, "после возврата плашки нет");
            Go(gate - 5f);
            Assert.IsFalse(laps.gates.Missed);
            Assert.AreEqual(1, laps.gates.Next, "сами ворота ещё надо проехать");
            Go(200f + length + 5f);
            Assert.AreEqual(2, laps.Lap);
            Assert.Greater(laps.BestLap, 0f, "круг в счёт, хотя машина уезжала с дороги");
        }

        // Задеть флаг краем машины достаточно, объехать его в стороне — нет.
        [TestCase(2.8f, true), TestCase(-2.8f, true), TestCase(0f, true), TestCase(4.5f, false), TestCase(-4.5f, false)]
        public void TouchingTheFlagIsEnough(float beyond, bool taken)
        {
            TrackPath path = Oval();
            var gates = new Checkpoints(path, new Vector3(-60f, 0f, 0f));
            Checkpoints.Gate gate = gates.gates[0];
            Vector3 aside = gate.side * (beyond == 0f ? 0f : beyond + Mathf.Sign(beyond) * gate.half);
            for (float at = -30f; at < 30f; at += 0.7f)
                gates.Step(gate.place + aside + gate.along * at, gate.place + aside + gate.along * (at + 0.7f), gate.distance + at + 0.7f);
            Assert.AreEqual(taken ? 1 : 0, gates.Next);
            Assert.AreEqual(!taken, gates.Missed);
        }

        [Test]
        public void SkillMakesTheLapFaster()
        {
            TrackPath path = null;
            var times = new List<float>();
            foreach (float skill in new[] { 0.78f, 0.86f, 0.94f })
            {
                using var lab = new CarLab(CarLibrary.SilviaS15());
                path = Square();
                lab.car.Place(path.Point(10) + Vector3.up * 0.05f, Quaternion.LookRotation(path.Direction(10)));
                Physics.SyncTransforms();
                var brain = lab.car.gameObject.AddComponent<RivalDriver>();
                brain.others = new Vehicle[0];
                brain.Begin(new RacingLine(path), skill);
                brain.Go = true;
                var laps = new LapCounter(path, path.Point(20));
                laps.Reset(lab.car.transform.position);
                for (int tick = 0; tick < 12000 && laps.Lap < 3; tick++)
                {
                    brain.Drive(CarLab.Dt);
                    lab.Tick();
                    laps.Step(CarLab.Dt, lab.car.transform.position);
                }
                times.Add(laps.LastLap);
                Debug.Log($"[INFO] мастерство {skill:0.00}: круг {laps.LastLap:0.00} с");
            }
            Assert.Less(times[1], times[0] - 0.4f);
            Assert.Less(times[2], times[1] - 0.3f);
        }

        // Быстрый гонщик стартует последним и должен обогнать медленных, никого не толкая.
        // Настроение соперников случайное, поэтому судим по восьми заездам, а не по одному везению.
        [Test]
        public void FasterDriverOvertakes([Values(1, 4)] int slow)
        {
            int overtakes = 0;
            float contact = 0f;
            for (int seed = 1; seed <= 8; seed++)
            {
                Random.InitState(seed);
                (int passed, float touching) = Chase(slow);
                overtakes += passed;
                contact += touching / 8f;
            }
            Debug.Log($"[INFO] против {slow}: обгонов {overtakes}, касания в среднем {contact:0.00} с");
            Assert.GreaterOrEqual(overtakes, slow == 1 ? 7 : 3);
            Assert.Less(contact, 0.6f, "толкается");
        }

        private (int passed, float touching) Chase(int slow)
        {
            using var lab = new CarLab(CarLibrary.SilviaS15());
            TrackPath path = Square();
            var line = new RacingLine(path);
            var cars = new List<Vehicle> { lab.car };
            for (int i = 0; i < slow; i++)
            {
                var item = new GameObject("Rival", typeof(Rigidbody));
                cars.Add(item.AddComponent<Vehicle>());
                cars[^1].Setup(CarLibrary.SilviaS15());
            }
            var brains = new List<RivalDriver>();
            for (int i = 0; i < cars.Count; i++)
            {
                int index = 50 - (i == 0 ? slow : i - 1) * 2;
                float side = i % 2 == 0 ? 2.8f : -2.8f;
                cars[i].Place(path.Point(index) + path.Side(index) * side + Vector3.up * 0.05f, Quaternion.LookRotation(path.Direction(index)));
                var brain = cars[i].gameObject.AddComponent<RivalDriver>();
                brain.others = cars.ToArray();
                brain.Begin(line, i == 0 ? 0.93f : 0.78f, side);
                brain.Go = true;
                brains.Add(brain);
            }
            Physics.SyncTransforms();
            var counters = cars.ConvertAll(c => { var l = new LapCounter(path, path.Point(52)); l.Reset(c.transform.position); return l; });
            float touching = 0f;
            int passed = 0;
            float Lead() { float best = float.MinValue; for (int i = 1; i < cars.Count; i++) best = Mathf.Max(best, counters[i].Progress); return counters[0].Progress - best; }
            float done = 0f;
            for (int tick = 0; tick < 15000 && done == 0f; tick++)
            {
                foreach (Vehicle one in cars)
                {
                    float best = 0f;
                    foreach (Vehicle other in cars) if (other != one) best = Mathf.Max(best, RaceControl.Slipstream(one, other));
                    one.slipstream = best;
                }
                foreach (RivalDriver brain in brains) brain.Drive(CarLab.Dt);
                for (int i = 1; i < cars.Count; i++) cars[i].Simulate(CarLab.Dt);
                lab.Tick();
                for (int i = 0; i < cars.Count; i++) counters[i].Step(CarLab.Dt, cars[i].transform.position);
                for (int i = 0; i < cars.Count; i++)
                    for (int k = 0; k < i; k++)
                    {
                        Vector3 local = cars[i].transform.InverseTransformPoint(cars[k].transform.position);
                        if (Mathf.Abs(local.x) < 1.75f && Mathf.Abs(local.z) < 4.4f) touching += CarLab.Dt;
                    }
                passed = 0;
                for (int i = 1; i < cars.Count; i++) if (counters[0].Progress > counters[i].Progress + 5f) passed++;
                if (Lead() > 15f) done = lab.time;
                if (tick % 1000 == 0) Debug.Log($"[INFO] {slow}: t {lab.time:0} впереди {Lead():0.0} м, обошёл {passed}, касания {touching:0.0} с");
            }
            foreach (Vehicle car in cars) if (car != lab.car) made.Add(car.gameObject);
            Debug.Log($"[INFO] обошёл {passed} из {slow} за {(done > 0f ? done : lab.time):0.0} с, касания {touching:0.00} с");
            return (passed, touching);      // повороты одинаковые, прямые короткие: пройти всю четвёрку сразу и человеку трудно
        }

        private static Vector3 At(TrackPath path, float place)
        {
            float index = place / path.spacing;
            int whole = Mathf.FloorToInt(index);
            return Vector3.Lerp(path.Point(whole), path.Point(whole + 1), index - whole);
        }

        [Test]
        public void RecordKeepsTheGhost()
        {
            string old = SetupStore.Folder;
            SetupStore.Folder = Path.Combine(Path.GetTempPath(), "ApexRacingTests", System.Guid.NewGuid().ToString("N"));
            try
            {
                var record = new TrackRecord { time = 10f, setup = "Трек" };
                for (int i = 0; i <= 100; i++)
                    record.points.Add(new GhostPoint { time = i * 0.1f, distance = i * 5f, position = new Vector3(0f, 0f, i * 5f), rotation = Quaternion.identity });
                TrackRecords.Save("check", record);
                TrackRecord loaded = TrackRecords.Load("check");
                Assert.AreEqual("Трек", loaded.setup);
                Assert.AreEqual(101, loaded.points.Count);
                Assert.AreEqual(4.55f, loaded.TimeAt(227.5f), 0.001f);
                loaded.PoseAt(4.55f, out Vector3 position, out _);
                Assert.AreEqual(227.5f, position.z, 0.01f);
                Assert.IsNull(TrackRecords.Load("нет такого"));
                Assert.IsNull(TrackRecords.Load("check2"));
            }
            finally
            {
                if (Directory.Exists(SetupStore.Folder)) Directory.Delete(SetupStore.Folder, true);
                SetupStore.Folder = old;
            }
        }
    }
}
