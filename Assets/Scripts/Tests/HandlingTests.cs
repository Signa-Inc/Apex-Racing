using NUnit.Framework;
using UnityEngine;

namespace ApexRacing.Tests
{
    // Управление с клавиатуры на настоящих трассах игры.
    public class HandlingTests
    {
        private static KeyPlayer Play(string track, string carId, int preset, bool drift, float seconds)
        {
            Vector3[] points = KeyPlayer.LoadTrack(track, out float width, out float spacing);
            CarInfo info = CarLibrary.Find(carId);
            using var lab = new CarLab(info.Presets[preset].Build(info.Stock));
            var item = new GameObject(track);
            var path = item.AddComponent<TrackPath>();
            path.points = points;
            path.width = width;
            path.spacing = spacing;
            // Дорога лаборатории узкая, а трасса лежит в стороне: кладём под неё свою плиту.
            Object.DestroyImmediate(GameObject.Find("Cube"));
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.localScale = new Vector3(6000f, 1f, 6000f);
            floor.transform.position = new Vector3(0f, points[0].y - 0.5f, 0f);
            lab.car.Place(points[0], Quaternion.LookRotation(path.Direction(0)));
            Physics.SyncTransforms();
            var driver = lab.car.gameObject.AddComponent<KeyboardDriver>();
            driver.Attach(lab.car);
            var player = new KeyPlayer(lab.car, driver, path) { drift = drift };
            lab.Run(seconds, () => player.Tick(CarLab.Dt));
            Debug.Log($"[INFO] {track} {carId} конфиг {preset}: {player.Report()}");
            return player;
        }

        [TestCase("s15", 0)]
        [TestCase("s15", 3)]
        [TestCase("p911", 0)]
        [TestCase("supra", 0)]
        public void PersonDrivesTheTrack(string car, int preset)
        {
            KeyPlayer player = Play("Track", car, preset, false, 80f);
            Assert.That(player.spins, Is.LessThanOrEqualTo(0));
            Assert.That(player.outside, Is.LessThan(5f));
        }

        [TestCase("s15")]
        [TestCase("supra")]
        [TestCase("m5e34")]
        [TestCase("r34")]
        [TestCase("p911")]
        public void PersonDriftsTheDriftTrack(string car)
        {
            KeyPlayer player = Play("Drift Track", car, 2, true, 80f);
            Assert.That(player.spins, Is.LessThanOrEqualTo(1));
            Assert.That(player.sliding / player.driven, Is.GreaterThan(0.45f));
        }

        // Отклик: через сколько машина поворачивает после нажатия и насколько быстро успокаивается, когда клавишу отпустили.
        [TestCase(60f)]
        [TestCase(100f)]
        [TestCase(160f)]
        public void SteeringAnswersQuickly(float kmh)
        {
            using var lab = new CarLab(CarLibrary.SilviaS15());
            var driver = lab.car.gameObject.AddComponent<KeyboardDriver>();
            driver.Attach(lab.car);
            lab.Run(kmh / 8f + 3f, () => lab.HoldSpeed(kmh / 3.6f));
            float peak = 0f, half = 0f, calm = 0f, back = 0f;
            float limit = lab.car.CorneringGrip(kmh / 3.6f);
            lab.time = 0f;
            float hold = 0.7f;
            lab.Run(2.4f, () =>
            {
                driver.Drive(CarLab.Dt, lab.car.ForwardSpeed < kmh / 3.6f, false, lab.time < hold ? 1f : 0f, false);
                float g = lab.car.GForce.x;
                if (lab.time < hold)
                {
                    peak = Mathf.Max(peak, g);
                    if (half == 0f && g > limit * 0.6f) half = lab.time;
                }
                else
                {
                    back = Mathf.Min(back, g);
                    if (Mathf.Abs(g) > 0.1f || Mathf.Abs(lab.car.YawRate) > 0.04f) calm = lab.time - hold;
                }
            });
            Debug.Log($"[INFO] отклик {kmh:0} км/ч: 60% предела через {half:0.00} с, пик {peak:0.00} g из {limit:0.00}, после отпускания успокоилась за {calm:0.00} с, качнуло обратно на {-back:0.00} g");
            Assert.That(half, Is.InRange(0.05f, 0.3f));
            Assert.That(calm, Is.LessThan(0.75f));
        }

        // Что машина делает в ровном заносе: скорость, радиус, угол. По этим строкам видно, как настроена помощь.
        [TestCase("s15", 60f, 0f)]
        [TestCase("s15", 60f, 1f)]
        [TestCase("s15", 90f, 0f)]
        [TestCase("m5e34", 60f, 0f)]
        public void SteadyDrift(string car, float kmh, float key)
        {
            CarInfo info = CarLibrary.Find(car);
            using var lab = new CarLab(info.Presets[2].Build(info.Stock));
            var driver = lab.car.gameObject.AddComponent<KeyboardDriver>();
            driver.Attach(lab.car);
            lab.RunUntil(() => lab.car.SpeedKmh > kmh, 20f, () => driver.Drive(CarLab.Dt, true, false, 0f, false));
            string trace = "";
            float next = 0f, last = 0f, rate = 0f;
            lab.time = 0f;
            lab.Run(6f, () =>
            {
                driver.Drive(CarLab.Dt, true, false, lab.time < 0.4f ? 1f : key, lab.time < 0.3f);
                Vector3 v = lab.car.Body.linearVelocity;
                float heading = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
                rate = Mathf.Lerp(rate, Mathf.DeltaAngle(last, heading) / CarLab.Dt * Mathf.Deg2Rad, 0.05f);
                last = heading;
                if (lab.time < next) return;
                next += 0.4f;
                float spin = lab.car.Wheels[2].spinSpeed * lab.car.Wheels[2].Radius - lab.car.ContactSpeed(lab.car.Wheels[2]);
                trace += $"| {lab.car.SpeedKmh:0}км/ч {-lab.car.SlipAngle:0}° R{Mathf.Abs(v.magnitude / Mathf.Max(0.01f, Mathf.Abs(rate))):0} руль{lab.car.steer:0} газ{lab.car.throttle:0.0} букс{spin:0} ";
            });
            Debug.Log($"[INFO] ровный занос {car} {kmh:0} клавиша {key}: {trace}");
            Assert.That(-lab.car.SlipAngle, Is.InRange(20f, 62f));
            Assert.That(lab.car.SpeedKmh, Is.GreaterThan(35f));
        }
    }
}
