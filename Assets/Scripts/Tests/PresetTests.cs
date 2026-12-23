using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ApexRacing.Tests
{
    // Готовые конфиги должны ощутимо отличаться, каждый — в своём деле лучший.
    public class PresetTests
    {
        private static readonly Dictionary<string, CarReport> Reports = new Dictionary<string, CarReport>();
        private static CarSetup Find(string name) => System.Array.Find(SetupLibrary.Presets, p => p.name == name);
        private static CarSpec Spec(string name) => Find(name).Build(CarLibrary.SilviaS15());

        private static CarReport Measure(string name)
        {
            if (Reports.TryGetValue(name, out CarReport known)) return known;
            CarReport report = Measure(Spec(name));
            Debug.Log($"[PASSPORT] {name}: {report.power:0} hp @{report.powerRpm:0}, {report.torque:0} Nm, {report.mass:0} kg, " +
                      $"0-100 {report.to100:0.00}, 402 m {report.quarterTime:0.00} @{report.quarterSpeed:0}, brake {report.brakeDistance:0.0}, " +
                      $"grip {report.gripSlow:0.00}/{report.gripFast:0.00} g, top {report.topSpeed:0}");
            return Reports[name] = report;
        }

        private static CarReport Measure(CarSpec spec)
        {
            var report = new CarReport();
            var scene = EditorSceneManager.NewPreviewScene();
            using (var bench = new TestBench(scene))
            {
                IEnumerator run = bench.Run(spec, report);
                while (run.MoveNext()) { }
            }
            EditorSceneManager.ClosePreviewScene(scene);
            return report;
        }

        [Test]
        public void StockSetupChangesNothing()
        {
            CarSpec stock = CarLibrary.SilviaS15();
            Assert.That(JsonUtility.ToJson(new CarSetup().Build(stock)), Is.EqualTo(JsonUtility.ToJson(stock)));
        }

        [Test]
        public void DragIsQuickestOnTheStrip()
        {
            CarReport drag = Measure("Драг");
            foreach (string other in new[] { "Заводская", "Дрифт", "Трек", "Город" })
                Assert.That(drag.quarterTime, Is.LessThan(Measure(other).quarterTime - 0.8f), other);
            Assert.That(drag.to100, Is.LessThan(Measure("Заводская").to100 - 2f));
        }

        [Test]
        public void TrackHasMostGripAndBestBrakes()
        {
            CarReport track = Measure("Трек");
            foreach (string other in new[] { "Заводская", "Драг", "Дрифт", "Город" })
            {
                Assert.That(track.gripSlow, Is.GreaterThan(Measure(other).gripSlow + 0.08f), other);
                // Драг-слики тоже тормозят отлично, поэтому с ними сравниваем без запаса.
                Assert.That(track.brakeDistance, Is.LessThan(Measure(other).brakeDistance - (other == "Драг" ? 0f : 1f)), other);
            }
            Assert.That(track.gripFast, Is.GreaterThan(track.gripSlow), "прижим должен помогать на скорости");
        }

        // Лежачий полицейский на 50 км/ч: какой вертикальный толчок получает водитель.
        [Test]
        public void CityIsSoftestOverBumps()
        {
            float Bump(string name)
            {
                using var lab = new CarLab(Spec(name));
                var bump = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                bump.transform.SetPositionAndRotation(new Vector3(0f, -0.95f, lab.car.transform.position.z + 60f), Quaternion.Euler(0f, 0f, 90f));
                bump.transform.localScale = new Vector3(2f, 6f, 2f); // выступ 5 см
                Object.DestroyImmediate(bump.GetComponent<Collider>());
                bump.AddComponent<MeshCollider>();
                Physics.SyncTransforms();
                float worst = 0f, speed = 0f;
                lab.Run(9f, () =>
                {
                    lab.HoldSpeed(50f / 3.6f);
                    float now = lab.car.Body.linearVelocity.y;
                    if (lab.time > 0.5f) worst = Mathf.Max(worst, Mathf.Abs(now - speed) / CarLab.Dt / 9.81f);
                    speed = now;
                });
                Debug.Log($"[PASSPORT] bump {name}: {worst:0.00} g");
                return worst;
            }
            float city = Bump("Город");
            Assert.That(city, Is.LessThan(Bump("Трек") * 0.7f));
            Assert.That(city, Is.LessThan(Bump("Дрифт") * 0.8f));
        }

        // Просим у водителя глубокий занос. Выворот теперь большой у всех, поэтому держат его все, но дрифт-конфиг — глубже и ровнее.
        [Test]
        public void DriftSetupHoldsDeepSlide()
        {
            SteadyDrift("Дрифт", 55f, out float angle, out float shake);
            Assert.That(angle, Is.InRange(44f, 60f));
            Assert.That(shake, Is.LessThan(3f), "занос должен быть ровным");
            foreach (string other in new[] { "Заводская", "Трек", "Город" })
            {
                SteadyDrift(other, 55f, out float less, out float rough);
                Assert.That(angle, Is.GreaterThan(less + 3f), other);
                Assert.That(shake, Is.LessThan(rough), other);
            }
        }

        // Держит занос 12 секунд и возвращает скорость, на которой он установился.
        private static float SteadyDrift(string name, float wanted, out float angle, out float shake)
        {
            CarSpec spec = Spec(name);
            spec.assists.tractionControl = spec.assists.stability = false;
            using var lab = new CarLab(spec);
            Vehicle car = lab.car;
            lab.RunUntil(() => car.SpeedKmh > 55f, 10f, () => car.throttle = 1f);
            lab.Run(0.5f, () => { car.steer = 20f; car.handbrake = 1f; });
            car.handbrake = 0f;
            car.AutoGearbox.enabled = false;
            car.Powertrain.ShiftTo(2);
            float last = 0f, rate = 0f, now = 0f, worst = 0f;
            float start = lab.time;
            lab.Run(12f, () =>
            {
                now = -car.SlipAngle; // поворот вправо: нос правее движения
                rate = Mathf.Lerp(rate, (now - last) / CarLab.Dt, 0.2f);
                last = now;
                // Колёса смотрят туда, куда едет передняя ось, плюс поправка к нужному углу. Rate гасит раскачку.
                float side = car.SideSpeed + car.YawRate * spec.body.wheelbase * 0.5f;
                float travel = Mathf.Atan2(side, Mathf.Max(2f, car.ForwardSpeed)) * Mathf.Rad2Deg;
                car.steer = travel + (wanted - now) * 0.5f - rate * 0.2f;
                car.throttle = Mathf.Clamp(0.7f + (wanted - now) * 0.02f - rate * 0.004f, 0.3f, 1f);
                if (lab.time - start > 8f) worst = Mathf.Max(worst, Mathf.Abs(rate));
            });
            angle = now;
            shake = worst;
            Debug.Log($"[PASSPORT] steady drift {name}, asked {wanted:0}: {angle:0} deg at {car.SpeedKmh:0} km/h, shake {worst:0.0} deg/s");
            return car.SpeedKmh;
        }
    }
}
