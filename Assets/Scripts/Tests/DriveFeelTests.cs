using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace ApexRacing.Tests
{
    // Дрифт с клавиатуры. За рулём «человек»: видит угол с опозданием и умеет только нажимать и отпускать клавиши.
    public class DriveFeelTests
    {
        private static CarSpec DriftSpec() => SetupLibrary.Presets[2].Build(CarLibrary.SilviaS15());

        private static KeyboardDriver Enter(CarLab lab)
        {
            var driver = lab.car.gameObject.AddComponent<KeyboardDriver>();
            driver.Attach(lab.car);
            lab.RunUntil(() => lab.car.SpeedKmh > 60f, 12f, () => driver.Drive(CarLab.Dt, true, false, 0f, false));
            lab.Run(0.35f, () => driver.Drive(CarLab.Dt, true, false, 1f, true));
            return driver;
        }

        // Опоздание 0,25 с и никакого предвидения — так ездит новичок. Раньше такой водитель разворачивался всегда.
        [TestCase(30f)]
        [TestCase(35f)]
        [TestCase(45f)]
        public void BeginnerHoldsDrift(float target)
        {
            using var lab = new CarLab(DriftSpec());
            KeyboardDriver driver = Enter(lab);
            var seen = new List<float>();
            float squares = 0f, worst = 0f, fastest = 0f, lastSteer = lab.car.steer;
            int count = 0;
            lab.Run(14f, () =>
            {
                float angle = -lab.car.SlipAngle;
                seen.Add(angle);
                float late = seen[Mathf.Max(0, seen.Count - 26)];
                driver.Drive(CarLab.Dt, late < target + 14f, false, late < target - 5f ? 1f : late > target + 5f ? -1f : 0f, false);
                fastest = Mathf.Max(fastest, Mathf.Abs(lab.car.steer - lastSteer) / CarLab.Dt);
                lastSteer = lab.car.steer;
                if (seen.Count < 200) return;
                count++;
                squares += (angle - target) * (angle - target);
                worst = Mathf.Max(worst, Mathf.Abs(angle - target));
            });
            Debug.Log($"[INFO] beginner {target}: off {Mathf.Sqrt(squares / count):0.0}, worst {worst:0}, wheel {fastest:0} deg/s, {lab.car.SpeedKmh:0} km/h");
            Assert.That(Mathf.Sqrt(squares / count), Is.LessThan(9f));
            Assert.That(worst, Is.LessThan(20f));
        }

        // Ровный занос, клавиша нажата seconds секунд. Угол должен меняться заметно, но без рывка.
        [TestCase(1f, 0.3f, 2f, 12f)]
        [TestCase(1f, 0.8f, 6f, 24f)]
        [TestCase(-1f, 0.3f, -18f, -4f)]
        [TestCase(-1f, 0.8f, -85f, -14f)]
        [TestCase(0f, 0f, -5f, 5f)]
        public void KeyPressChangesAngleSmoothly(float turn, float seconds, float least, float most)
        {
            using var lab = new CarLab(DriftSpec());
            KeyboardDriver driver = Enter(lab);
            lab.Run(1.6f, () => driver.Drive(CarLab.Dt, true, false, 0f, false));
            float before = -lab.car.SlipAngle, last = before, rate = 0f, fastest = 0f, change = 0f;
            lab.time = 0f;
            lab.Run(seconds + 0.5f, () =>
            {
                driver.Drive(CarLab.Dt, true, false, lab.time < seconds ? turn : 0f, false);
                float now = -lab.car.SlipAngle;
                rate = Mathf.Lerp(rate, (now - last) / CarLab.Dt, 0.1f);
                last = now;
                fastest = Mathf.Max(fastest, Mathf.Abs(rate));
                if (Mathf.Abs(now - before) > Mathf.Abs(change)) change = now - before;
            });
            Debug.Log($"[INFO] press {turn} for {seconds}: {before:0} deg, change {change:0}, fastest {fastest:0} deg/s");
            Assert.That(change, Is.InRange(least, most));
            Assert.That(fastest, Is.LessThan(120f));
        }

        // Перекладка: держим противоположную клавишу — машина переходит в занос на другую сторону и не разворачивается.
        [Test]
        public void HoldingOtherKeySwitchesSide()
        {
            using var lab = new CarLab(DriftSpec());
            KeyboardDriver driver = Enter(lab);
            lab.Run(1.6f, () => driver.Drive(CarLab.Dt, true, false, 0f, false));
            string trace = "";
            float next = 0f, crossed = 0f, worst = 0f;
            lab.time = 0f;
            lab.Run(5f, () =>
            {
                driver.Drive(CarLab.Dt, true, false, lab.time < 3f ? -1f : 0f, false);
                float angle = -lab.car.SlipAngle;
                if (crossed == 0f && angle < -15f) crossed = lab.time;
                worst = Mathf.Min(worst, angle);
                if (lab.time >= next) { trace += $"{angle:0} "; next += 0.33f; }
            });
            Debug.Log($"[INFO] switch: {trace}, other side after {crossed:0.0} s, {lab.car.SpeedKmh:0} km/h");
            Assert.That(crossed, Is.InRange(0.5f, 2.6f));
            Assert.That(worst, Is.GreaterThan(-62f));
        }

        // Обычная езда не должна стать ленивой: руль на полный угол за доли секунды.
        [Test]
        public void NormalSteeringStaysQuick()
        {
            using var lab = new CarLab(CarLibrary.SilviaS15());
            var driver = lab.car.gameObject.AddComponent<KeyboardDriver>();
            driver.Attach(lab.car);
            lab.Run(6f, () => lab.HoldSpeed(16f));
            lab.time = 0f;
            float needed = 0f;
            lab.Run(1f, () =>
            {
                driver.Drive(CarLab.Dt, true, false, 1f, false);
                if (needed == 0f && Mathf.Abs(lab.car.GForce.x) > 0.7f) needed = lab.time;
            });
            Debug.Log($"[INFO] 0.7 g after {needed:0.00} s, angle {lab.car.SlipAngle:0}");
            Assert.That(needed, Is.InRange(0.05f, 0.55f));
        }
    }
}
