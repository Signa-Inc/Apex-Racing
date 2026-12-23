using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ApexRacing.Tests
{
    // Настройки: значения доходят до физики, крайние положения не ломают машину.
    public class TuningTests
    {
        private static readonly CarSpec Stock = CarLibrary.SilviaS15();

        [Test]
        public void EveryItemReachesTheCar()
        {
            foreach (TuneItem item in TuningCatalog.Items)
            {
                float before = item.get(Stock);
                Assert.That(before, Is.InRange(item.min - 0.001f, item.max + 0.001f), item.id + ": заводское значение вне ползунка");
                // Передачи ограничены соседними, поэтому шаг небольшой.
                float target = item.Snap(before + (before + item.step * 2f <= item.max ? item.step * 2f : -item.step * 2f));
                CarSpec spec = new CarSetup().With(item.id, target).Build(Stock);
                Assert.That(item.get(spec), Is.EqualTo(target).Within(item.step * 0.02f), item.id);
                Assert.That(item.hint, Is.Not.Empty);
            }
        }

        [Test]
        public void BrokenFileValuesAreIgnored()
        {
            CarSpec spec = new CarSetup().With("mass", float.NaN).With("нет такого", 5f).With("boost", 900f).Build(Stock);
            Assert.That(spec.body.mass, Is.EqualTo(Stock.body.mass));
            Assert.That(spec.engine.boostBar, Is.EqualTo(TuningCatalog.Find("boost").max));
        }

        // Случайные и крайние настройки: машина едет, тормозит и поворачивает без взрывов физики.
        [Test]
        public void ExtremeSetupsStayStable([Values(1, 2, 3, 4, 5, 6, 7, 8)] int seed)
        {
            var random = new System.Random(seed);
            var setup = new CarSetup();
            foreach (TuneItem item in TuningCatalog.Items)
            {
                float t = seed == 1 ? 0f : seed == 2 ? 1f : random.Next(3) == 0 ? random.Next(2) : (float)random.NextDouble();
                setup.Set(item.id, item.Snap(Mathf.Lerp(item.min, item.max, t)));
            }
            CarSpec spec = setup.Build(Stock);
            using var lab = new CarLab(spec);
            float highest = 0f, fastest = 0f;
            lab.Run(20f, () =>
            {
                Vehicle car = lab.car;
                car.throttle = lab.time < 9f || lab.time > 15f ? 1f : 0f;
                car.nitro = true;
                car.brake = lab.time > 12f && lab.time < 15f ? 1f : 0f;
                car.steer = lab.time > 6f ? 25f * Mathf.Sin(lab.time * 2f) : 0f;
                highest = Mathf.Max(highest, Mathf.Abs(car.transform.position.y));
                fastest = Mathf.Max(fastest, car.SpeedKmh);
                Vector3 p = car.transform.position;
                Assert.That(float.IsNaN(p.x + p.y + p.z), Is.False);
            });
            Debug.Log($"[PASSPORT] extreme {seed}: height {highest:0.00} m, fastest {fastest:0} km/h");
            Assert.That(highest, Is.LessThan(0.6f));
            Assert.That(fastest, Is.InRange(30f, 420f));
            Assert.That(Vector3.Dot(lab.car.transform.up, Vector3.up), Is.GreaterThan(0.8f), "перевернулась");
        }

        [Test]
        public void NitroAddsPowerAndRunsOut()
        {
            CarSpec spec = new CarSetup().With("nitro", 100).With("nitroTime", 3).With("traction", 0).Build(Stock);
            float Speed(bool nitro)
            {
                using var lab = new CarLab(spec);
                lab.Run(5f, () => lab.HoldSpeed(20f));
                lab.Run(5f, () => { lab.car.brake = 0f; lab.car.throttle = 1f; lab.car.nitro = nitro; });
                Assert.That(lab.car.Powertrain.NitroLeft, nitro ? Is.LessThan(0.2f) : Is.EqualTo(1f));
                return lab.car.SpeedKmh;
            }
            Assert.That(Speed(true), Is.GreaterThan(Speed(false) + 8f));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void LaunchControlHoldsRevs(bool withHandbrake)
        {
            using var lab = new CarLab(CarLibrary.SilviaS15());
            void Hold() { lab.car.throttle = 1f; if (withHandbrake) lab.car.handbrake = 1f; else lab.car.brake = 1f; }
            lab.Run(1.5f, Hold);
            float low = float.MaxValue, high = 0f;
            lab.Run(1f, () => { Hold(); low = Mathf.Min(low, lab.car.Powertrain.Rpm); high = Mathf.Max(high, lab.car.Powertrain.Rpm); });
            Debug.Log($"[PASSPORT] launch rpm {low:0}..{high:0}, boost {lab.car.Powertrain.Boost:0.00}, speed {lab.car.SpeedKmh:0.00}");
            Assert.That(low, Is.GreaterThan(3700f));
            Assert.That(high, Is.LessThan(4500f));
            Assert.That(lab.car.SpeedKmh, Is.LessThan(0.5f));
        }

        // Формула максималки на экране настройки должна совпадать с настоящим заездом.
        [TestCase("Заводская")]
        [TestCase("Трек")]
        [TestCase("Драг")]
        public void TopSpeedEstimateMatchesRun(string name)
        {
            CarSpec spec = System.Array.Find(SetupLibrary.Presets, p => p.name == name).Build(Stock);
            float estimate = TestBench.TopSpeed(spec) * 3.6f;
            using var lab = new CarLab(spec);
            lab.car.PlaceRolling(new Vector3(0f, 0.02f, -5500f), Quaternion.identity, estimate * 0.85f / 3.6f);
            lab.Run(70f, () => lab.car.throttle = 1f);
            Debug.Log($"[PASSPORT] top {name}: estimate {estimate:0}, run {lab.car.SpeedKmh:0}");
            Assert.That(lab.car.SpeedKmh, Is.EqualTo(estimate).Within(estimate * 0.04f));
        }

        [Test]
        public void NitroWaitsForClutch()
        {
            CarSpec spec = new CarSetup().With("nitro", 100).With("launchControl", 0).Build(Stock);
            using var lab = new CarLab(spec);
            lab.Run(3f, () => { lab.car.handbrake = 1f; lab.car.throttle = 1f; lab.car.nitro = true; });
            Assert.That(lab.car.Powertrain.NitroLeft, Is.EqualTo(1f));
        }

        // Короткий ряд не даёт ехать 162 км/ч, значит и замера на этой скорости быть не должно.
        [Test]
        public void UnreachableSpeedIsNotMeasured()
        {
            CarSpec spec = new CarSetup().With("final", 5.2f).With("limiter", 6500).With("gear5", 1.4f).With("gear6", 1.15f).Build(Stock);
            var report = new CarReport();
            var scene = EditorSceneManager.NewPreviewScene();
            using (var bench = new TestBench(scene))
            {
                IEnumerator run = bench.Run(spec, report);
                while (run.MoveNext()) { }
            }
            EditorSceneManager.ClosePreviewScene(scene);
            Assert.That(report.topSpeed, Is.LessThan(150f));
            Assert.That(report.gripFast, Is.EqualTo(0f));
            Assert.That(report.gripSlow, Is.GreaterThan(0.8f));
        }

        // Стенд в игре должен показывать то же, что обычные заезды.
        [Test]
        public void BenchAgreesWithPassport()
        {
            var report = new CarReport();
            var scene = EditorSceneManager.NewPreviewScene();
            using (var bench = new TestBench(scene))
            {
                IEnumerator run = bench.Run(CarLibrary.SilviaS15(), report);
                int ticks = 0;
                while (run.MoveNext()) ticks++;
                Debug.Log($"[PASSPORT] bench ticks {ticks}");
            }
            EditorSceneManager.ClosePreviewScene(scene);
            Assert.That(report.to100, Is.InRange(5.9f, 6.7f));
            Assert.That(report.brakeDistance, Is.InRange(35f, 41f));
            Assert.That(report.gripSlow, Is.InRange(0.82f, 0.93f));
            Assert.That(report.topSpeed, Is.InRange(245f, 262f));
        }
    }
}
