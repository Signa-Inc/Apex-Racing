using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ApexRacing.Tests
{
    // Остальные машины: разгон, максималка и торможение рядом с настоящими, готовые конфиги делают то, что обещают.
    public class CarsTests
    {
        private static readonly Dictionary<string, CarReport> Reports = new Dictionary<string, CarReport>();

        private static CarReport Measure(string car, int preset)
        {
            string key = car + preset;
            if (Reports.TryGetValue(key, out CarReport known)) return known;
            CarInfo info = CarLibrary.Find(car);
            CarSpec spec = info.Presets[preset].Build(info.Stock);
            var report = new CarReport();
            var scene = EditorSceneManager.NewPreviewScene();
            using (var bench = new TestBench(scene))
            {
                IEnumerator run = bench.Run(spec, report);
                while (run.MoveNext()) { }
            }
            EditorSceneManager.ClosePreviewScene(scene);
            Debug.Log($"[PASSPORT] {car} {info.Presets[preset].name}: {report.power:0} hp @{report.powerRpm:0}, {report.torque:0} Nm, {report.mass:0} kg, " +
                      $"0-100 {report.to100:0.00}, 402 m {report.quarterTime:0.00} @{report.quarterSpeed:0}, brake {report.brakeDistance:0.0}, " +
                      $"grip {report.gripSlow:0.00}/{report.gripFast:0.00} g, top {report.topSpeed:0}");
            return Reports[key] = report;
        }

        // Числа из каталогов и журнальных тестов. Допуск — разброс между разными тестами.
        [TestCase("r34", 4.9f, 13.1f, 265f)]
        [TestCase("supra", 5.1f, 13.4f, 280f)]
        [TestCase("m5e34", 5.9f, 14.2f, 275f)]
        [TestCase("p911", 4.4f, 12.6f, 299f)]
        public void StockMatchesRoadTests(string car, float to100, float quarter, float top)
        {
            CarReport report = Measure(car, 0);
            Assert.That(report.to100, Is.InRange(to100 - 0.6f, to100 + 0.6f), "0–100");
            Assert.That(report.quarterTime, Is.InRange(quarter - 0.6f, quarter + 0.6f), "402 м");
            Assert.That(report.topSpeed, Is.InRange(top - 18f, top + 18f), "максималка");
            Assert.That(report.brakeDistance, Is.InRange(32f, 42f), "торможение");
        }

        private static readonly string[] Everyone = System.Array.ConvertAll(CarLibrary.All, car => car.id);
        private static readonly string[] Others = System.Array.FindAll(Everyone, id => id != "s15");
        private static readonly string[] Hypercars = { "chiron", "laferrari", "revuelto", "gemera", "p1", "zonda" };

        [TestCase("ae86", 6.2f, 14.3f, 235f)]
        [TestCase("rx7", 4.8f, 12.9f, 280f)]
        [TestCase("r35", 3.2f, 11.2f, 315f)]
        [TestCase("m5f90", 3.3f, 11.1f, 315f)]
        [TestCase("vaz2107", 6f, 14.2f, 235f)]
        [TestCase("gt500", 3.7f, 11.4f, 300f)]
        [TestCase("gt3", 3.5f, 11.4f, 318f)]
        [TestCase("f40", 4.1f, 11.9f, 320f)]
        [TestCase("vanta", 2.4f, 9.5f, 370f)]
        [TestCase("ronin", 3.8f, 11.3f, 310f)]
        public void NewCarsMatchRoadTests(string car, float to100, float quarter, float top)
        {
            CarReport report = Measure(car, 0);
            Assert.That(report.to100, Is.InRange(to100 - 0.8f, to100 + 0.8f), "0–100");
            Assert.That(report.quarterTime, Is.InRange(quarter - 0.9f, quarter + 0.9f), "402 м");
            Assert.That(report.topSpeed, Is.InRange(top - 28f, top + 28f), "максималка");
            Assert.That(report.brakeDistance, Is.InRange(24f, 42f), "торможение");
        }

        [TestCase("chiron", 2.5f, 9.7f, 420f)]
        [TestCase("laferrari", 2.9f, 9.9f, 350f)]
        [TestCase("revuelto", 2.6f, 9.9f, 350f)]
        [TestCase("gemera", 2.2f, 9.2f, 400f)]
        [TestCase("p1", 2.9f, 9.9f, 350f)]
        [TestCase("zonda", 2.9f, 10.3f, 350f)]
        public void HypercarsMatchRoadTests(string car, float to100, float quarter, float top)
        {
            CarReport report = Measure(car, 0);
            Assert.That(report.to100, Is.InRange(to100 - 0.6f, to100 + 0.7f), "0–100");
            Assert.That(report.quarterTime, Is.InRange(quarter - 0.8f, quarter + 0.8f), "402 м");
            Assert.That(report.topSpeed, Is.InRange(top - 25f, top + 25f), "максималка");
            Assert.That(report.brakeDistance, Is.InRange(24f, 36f), "торможение");
        }

        // Заводской гиперкар уже почти на пределе шин, поэтому разница между конфигами меньше.
        [Test]
        public void HypercarPresetsKeepPromises([ValueSource(nameof(Hypercars))] string car)
        {
            CarReport stock = Measure(car, 0), drag = Measure(car, 1), drift = Measure(car, 2), track = Measure(car, 3), city = Measure(car, 4);
            foreach (CarReport other in new[] { stock, drift, track, city })
                Assert.That(drag.quarterTime, Is.LessThan(other.quarterTime), "драг быстрее всех на 402 м");
            foreach (CarReport other in new[] { drag, drift, city })
                Assert.That(track.gripSlow, Is.GreaterThan(other.gripSlow + 0.03f), "трек цепче всех");
            Assert.That(track.gripFast, Is.GreaterThan(stock.gripFast), "прижим помогает на скорости");
        }

        [Test]
        public void PresetsKeepPromises([Values("r34", "supra", "m5e34", "p911")] string car)
        {
            CarReport stock = Measure(car, 0), drag = Measure(car, 1), drift = Measure(car, 2), track = Measure(car, 3), city = Measure(car, 4);
            foreach (CarReport other in new[] { stock, drift, track, city })
                Assert.That(drag.quarterTime, Is.LessThan(other.quarterTime - 0.7f), "драг быстрее всех на 402 м");
            foreach (CarReport other in new[] { stock, drag, drift, city })
                Assert.That(track.gripSlow, Is.GreaterThan(other.gripSlow + 0.05f), "трек цепче всех");
            Assert.That(track.gripFast, Is.GreaterThan(track.gripSlow), "прижим помогает на скорости");
        }

        // Тот же «новичок с клавиатурой», что и в DriveFeelTests: угол видит с опозданием, умеет только нажимать и отпускать.
        [Test]
        public void BeginnerDriftsEveryCar([ValueSource(nameof(Others))] string car, [Values(32f, 42f)] float target)
        {
            CarInfo info = CarLibrary.Find(car);
            using var lab = new CarLab(info.Presets[2].Build(info.Stock));
            var driver = lab.car.gameObject.AddComponent<KeyboardDriver>();
            driver.Attach(lab.car);
            lab.RunUntil(() => lab.car.SpeedKmh > 60f, 12f, () => driver.Drive(CarLab.Dt, true, false, 0f, false));
            lab.Run(0.35f, () => driver.Drive(CarLab.Dt, true, false, 1f, true));
            var seen = new List<float>();
            float squares = 0f, worst = 0f;
            int count = 0;
            lab.Run(12f, () =>
            {
                float angle = -lab.car.SlipAngle;
                seen.Add(angle);
                float late = seen[Mathf.Max(0, seen.Count - 26)];
                driver.Drive(CarLab.Dt, late < target + 14f, false, late < target - 5f ? 1f : late > target + 5f ? -1f : 0f, false);
                if (seen.Count < 200) return;
                count++;
                squares += (angle - target) * (angle - target);
                worst = Mathf.Max(worst, Mathf.Abs(angle - target));
            });
            float off = Mathf.Sqrt(squares / count);
            Debug.Log($"[PASSPORT] {car} занос {target:0}°: в среднем мимо на {off:0.0}, худшее {worst:0}, скорость {lab.car.SpeedKmh:0}");
            Assert.That(off, Is.LessThan(9f));
            Assert.That(worst, Is.LessThan(24f));
        }

        [Test]
        public void EveryCarStandsAndStaysStraight([ValueSource(nameof(Others))] string car)
        {
            using var lab = new CarLab(CarLibrary.Find(car).Stock.Copy());
            float height = lab.car.transform.position.y;
            float lift = CarLibrary.Find(car).Stock.front.rideHeightOffset;          // раллийная Audi с завода приподнята
            Assert.That(height, Is.InRange(lift - 0.02f, lift + 0.03f), "стоит на заводской высоте");
            lab.Run(25f, () => lab.car.throttle = 1f);
            Assert.That(Mathf.Abs(lab.car.transform.position.x), Is.LessThan(4f), "увело с прямой");
            Assert.That(lab.car.SpeedKmh, Is.GreaterThan(190f));
        }

        // В гараже не должно быть слова «нет» вместо замера.
        [Test]
        public void EveryPresetIsMeasured([ValueSource(nameof(Everyone))] string car, [Values(0, 1, 2, 3, 4, 5)] int preset)
        {
            CarReport report = Measure(car, preset);
            Assert.That(report.to100, Is.InRange(1.5f, 9f), "0–100");
            Assert.That(report.quarterTime, Is.InRange(7.5f, 17f), "402 м");
            Assert.That(report.brakeDistance, Is.InRange(18f, 60f), "торможение");
            Assert.That(report.gripSlow, Is.GreaterThan(0.6f), "поворот");
        }

        // Стенд поставили чуть косо: водитель обязан выровнять машину и доехать четверть мили.
        [Test]
        public void BenchDriverKeepsStraight([ValueSource(nameof(Everyone))] string car)
        {
            CarInfo info = CarLibrary.Find(car);
            var report = new CarReport();
            var scene = EditorSceneManager.NewPreviewScene();
            using (var bench = new TestBench(scene))
            {
                IEnumerator run = bench.Run(info.Presets[2].Build(info.Stock), report);
                for (int i = 0; run.MoveNext() && report.quarterTime <= 0f; i++)
                    if (i == 500 || i == 800) bench.car.Body.angularVelocity += Vector3.up * 0.15f;
            }
            EditorSceneManager.ClosePreviewScene(scene);
            Assert.That(report.quarterTime, Is.InRange(7.5f, 17f), "402 м");
        }

        [Test]
        public void SlidersFitEveryCar([ValueSource(nameof(Everyone))] string car)
        {
            CarInfo info = CarLibrary.Find(car);
            foreach (CarSetup preset in info.Presets)
            {
                CarSpec spec = preset.Build(info.Stock);
                foreach (TuneItem item in TuningCatalog.Items)
                    Assert.That(item.get(spec), Is.InRange(item.Low(info.Stock) - 0.001f, item.High(info.Stock) + 0.001f), $"{preset.name}: {item.id}");
            }
            Assert.That(JsonUtility.ToJson(new CarSetup().Build(info.Stock)), Is.EqualTo(JsonUtility.ToJson(info.Stock)), "пустая настройка ничего не меняет");
        }
    }
}
