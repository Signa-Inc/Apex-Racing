using NUnit.Framework;
using UnityEngine;

namespace ApexRacing.Tests
{
    // Сравнивает машину с реальной Silvia S15 Spec-R и проверяет, что физика устойчива.
    public class SilviaPassportTests
    {
        private static void Report(string name, float value, string unit) =>
            Debug.Log($"[PASSPORT] {name}: {value:0.00} {unit}");

        [Test]
        public void AccelerationMatchesRoadTests()
        {
            using var lab = new CarLab(CarLibrary.SilviaS15());
            // Старт как у тест-пилота: машина на ручнике, обороты подняты, потом сцепление отпускается.
            lab.Run(1.5f, () =>
            {
                lab.car.handbrake = 1f;
                lab.car.brake = 1f;
                lab.car.throttle = lab.car.Powertrain.Rpm < 5000f ? 1f : 0f;
            });
            lab.car.handbrake = lab.car.brake = 0f;
            lab.time = 0f;
            float start = lab.car.transform.position.z;
            float to100 = 0f, quarter = 0f, trap = 0f;
            lab.RunUntil(() =>
            {
                if (to100 == 0f && lab.car.SpeedKmh >= 100f) to100 = lab.time;
                if (lab.car.transform.position.z - start < 402.3f) return false;
                quarter = lab.time;
                trap = lab.car.SpeedKmh;
                return true;
            }, 30f, () => lab.car.throttle = 1f);
            Report("0-100", to100, "s");
            Report("402 m", quarter, "s");
            Report("402 m speed", trap, "km/h");
            Report("side drift", lab.car.transform.position.x, "m");
            Assert.That(to100, Is.InRange(5.4f, 6.6f));
            Assert.That(quarter, Is.InRange(13.6f, 14.8f));
        }

        [Test]
        public void TopSpeedMatchesCatalogue()
        {
            using var lab = new CarLab(CarLibrary.SilviaS15());
            lab.Run(110f, () => lab.car.throttle = 1f);
            Report("top speed", lab.car.SpeedKmh, "km/h");
            Report("top gear", lab.car.Powertrain.Gear, "");
            Assert.That(lab.car.SpeedKmh, Is.InRange(230f, 262f));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void BrakingFrom100(bool abs)
        {
            using var lab = new CarLab(CarLibrary.SilviaS15());
            lab.car.Assists.abs = abs;
            lab.RunUntil(() => lab.car.SpeedKmh >= 103f, 20f, () => lab.car.throttle = 1f);
            lab.car.throttle = 0f;
            float start = 0f;
            bool stopped = lab.RunUntil(() =>
            {
                if (start == 0f && lab.car.SpeedKmh <= 100f) start = lab.car.transform.position.z;
                return lab.car.SpeedKmh < 0.5f;
            }, 10f, () => lab.car.brake = 1f);
            float distance = lab.car.transform.position.z - start;
            Report(abs ? "brake 100-0 ABS" : "brake 100-0 locked", distance, "m");
            Assert.That(stopped);
            Assert.That(distance, abs ? Is.InRange(35f, 42f) : Is.InRange(38f, 52f));
        }

        [Test]
        public void SkidpadGrip()
        {
            using var lab = new CarLab(CarLibrary.SilviaS15());
            // Медленно добавляем руль на постоянной скорости и ищем лучшую боковую перегрузку.
            lab.car.Assists.stability = false;
            lab.Run(8f, () => lab.HoldSpeed(20f));
            float best = 0f, slipAtBest = 0f;
            lab.Run(16f, () =>
            {
                lab.car.steer += 0.9f * CarLab.Dt;
                lab.HoldSpeed(20f);
                float g = Mathf.Abs(lab.car.GForce.x);
                if (g > best) { best = g; slipAtBest = lab.car.SlipAngle; }
            });
            Report("skidpad", best, "g");
            Report("slip angle at limit", slipAtBest, "deg");
            Report("front slip", lab.car.Wheels[0].slip, "");
            Report("rear slip", lab.car.Wheels[2].slip, "");
            Assert.That(best, Is.InRange(0.82f, 0.98f));
        }

        [Test]
        public void StandsStillOnSlope()
        {
            using var lab = new CarLab(CarLibrary.SilviaS15(), 12f);
            Vector3 before = lab.car.transform.position;
            lab.Run(10f, () => { lab.car.brake = 1f; lab.car.throttle = 0f; });
            float moved = Vector3.Distance(before, lab.car.transform.position);
            Report("creep on 12 deg slope in 10 s", moved * 1000f, "mm");
            Assert.That(moved, Is.LessThan(0.03f));
        }

        [Test]
        public void StableAtFullSpeed()
        {
            using var lab = new CarLab(CarLibrary.SilviaS15());
            lab.Run(45f, () => lab.car.throttle = 1f);
            float maxYaw = 0f, maxBounce = 0f;
            lab.Run(5f, () =>
            {
                maxYaw = Mathf.Max(maxYaw, Mathf.Abs(lab.car.YawRate));
                maxBounce = Mathf.Max(maxBounce, Mathf.Abs(lab.car.Body.linearVelocity.y));
            });
            Report("yaw noise at speed", maxYaw * Mathf.Rad2Deg, "deg/s");
            Report("bounce at speed", maxBounce * 1000f, "mm/s");
            Assert.That(maxYaw, Is.LessThan(0.01f));
            Assert.That(maxBounce, Is.LessThan(0.03f));
        }

        // Без помощников газ в повороте срывает заднюю ось сам.
        [Test]
        public void PowerBreaksRearLoose()
        {
            using var lab = new CarLab(CarLibrary.SilviaS15());
            lab.car.Assists.tractionControl = false;
            lab.car.Assists.stability = false;
            lab.car.AutoGearbox.enabled = false;
            lab.Run(5f, () => lab.HoldSpeed(11f));
            lab.car.Powertrain.ShiftTo(2);
            lab.Run(1.5f, () => { lab.HoldSpeed(11f); lab.car.steer = 12f; });
            float maxSlip = 0f;
            lab.Run(2.5f, () =>
            {
                lab.car.throttle = 1f;
                lab.car.brake = 0f;
                maxSlip = Mathf.Max(maxSlip, Mathf.Abs(lab.car.SlipAngle));
            });
            Report("power oversteer angle", maxSlip, "deg");
            Assert.That(maxSlip, Is.GreaterThan(20f));
        }

        // Те же действия с помощниками: машина не разворачивается.
        [Test]
        public void AssistsKeepCarStraight()
        {
            using var lab = new CarLab(CarLibrary.SilviaS15());
            lab.Run(5f, () => lab.HoldSpeed(11f));
            lab.Run(1.5f, () => { lab.HoldSpeed(11f); lab.car.steer = 12f; });
            float maxSlip = 0f;
            lab.Run(2.5f, () =>
            {
                lab.car.throttle = 1f;
                lab.car.brake = 0f;
                maxSlip = Mathf.Max(maxSlip, Mathf.Abs(lab.car.SlipAngle));
            });
            Report("assisted angle", maxSlip, "deg");
            Assert.That(maxSlip, Is.LessThan(12f));
        }
    }
}
