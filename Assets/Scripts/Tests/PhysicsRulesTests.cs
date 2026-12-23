using NUnit.Framework;
using UnityEngine;

namespace ApexRacing.Tests
{
    // Ошибки, найденные при независимой проверке физики. Тесты не дают им вернуться.
    public class PhysicsRulesTests
    {
        [Test]
        public void EngineNeverStallsForGood()
        {
            using var lab = new CarLab(CarLibrary.SilviaS15());
            lab.RunUntil(() => lab.car.SpeedKmh > 40f, 10f, () => lab.car.throttle = 1f);
            // Задняя передача на ходу вперёд с ручником.
            lab.car.AutoGearbox.enabled = false;
            lab.car.throttle = 0f;
            lab.Run(3f, () => { lab.car.Powertrain.ShiftTo(-1); lab.car.handbrake = 1f; });
            lab.car.handbrake = 0f;
            lab.Run(4f, () => lab.car.throttle = 1f);
            Assert.That(lab.car.Powertrain.Rpm, Is.GreaterThan(800f));
            Assert.That(lab.car.ForwardSpeed, Is.LessThan(-3f), "машина должна поехать назад");
        }

        [Test]
        public void AbsWorksInReverse()
        {
            using var lab = new CarLab(CarLibrary.SilviaS15());
            lab.car.AutoGearbox.enabled = false;
            lab.Run(5f, () => { lab.car.Powertrain.ShiftTo(-1); lab.car.throttle = 1f; });
            Assert.That(lab.car.ForwardSpeed, Is.LessThan(-8f));
            lab.car.throttle = 0f;
            int locked = 0;
            lab.RunUntil(() =>
            {
                foreach (Wheel wheel in lab.car.Wheels)
                    if (Mathf.Abs(lab.car.ForwardSpeed) > 3f && Mathf.Abs(wheel.spinSpeed) < 0.5f) locked++;
                return Mathf.Abs(lab.car.ForwardSpeed) < 0.5f;
            }, 6f, () => lab.car.brake = 1f);
            Assert.That(locked, Is.LessThan(10));
        }

        [Test]
        public void WeldedDiffKeepsWheelsTogether()
        {
            CarSpec spec = CarLibrary.SilviaS15();
            spec.driveline.rearDiff.welded = true;
            using var lab = new CarLab(spec);
            float worst = 0f;
            lab.Run(8f, () =>
            {
                lab.HoldSpeed(12f);
                lab.car.steer = lab.time > 4f ? 10f : 0f;
                worst = Mathf.Max(worst, Mathf.Abs(lab.car.Wheels[2].spinSpeed - lab.car.Wheels[3].spinSpeed));
            });
            Assert.That(worst, Is.LessThan(0.01f));
        }

        [Test]
        public void ChangingSetupOnTheMoveIsSmooth()
        {
            using var lab = new CarLab(CarLibrary.SilviaS15());
            lab.Run(10f, () => lab.HoldSpeed(25f));
            float before = lab.car.ForwardSpeed;
            lab.car.Setup(CarLibrary.SilviaS15());
            lab.Run(0.3f, () => lab.car.throttle = 0.2f);
            Assert.That(lab.car.ForwardSpeed, Is.EqualTo(before).Within(0.6f));
        }

        [TestCase(1f)]
        [TestCase(0.4f)]
        public void OtherDrivetrainsWork(float frontShare)
        {
            CarSpec spec = CarLibrary.SilviaS15();
            spec.driveline.frontShare = frontShare;
            spec.driveline.centerLock = frontShare < 1f ? 200f : 0f;
            using var lab = new CarLab(spec);
            bool reached = lab.RunUntil(() => lab.car.SpeedKmh > 100f, 14f, () => lab.car.throttle = 1f);
            Debug.Log($"[PASSPORT] 0-100, front share {frontShare}: {lab.time:0.00} s");
            Assert.That(reached);
            Assert.That(Mathf.Abs(lab.car.transform.position.x), Is.LessThan(2f));
        }

        // Машина симметрична: левый и правый повороты должны совпадать.
        [Test]
        public void LeftAndRightTurnsMatch()
        {
            float Turn(float side)
            {
                using var lab = new CarLab(CarLibrary.SilviaS15());
                lab.Run(6f, () => lab.HoldSpeed(18f));
                lab.Run(3f, () => { lab.HoldSpeed(18f); lab.car.steer = 6f * side; });
                return lab.car.YawRate * side;
            }
            Assert.That(Turn(1f), Is.EqualTo(Turn(-1f)).Within(0.004f));
        }
    }
}
