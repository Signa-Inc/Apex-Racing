using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace ApexRacing.Tests
{
    // «Аркада»: машина не срывается сама, занос начинается по желанию, держится ровно и колёса в нём не дёргаются.
    public class ArcadeTests
    {
        private static readonly string[] Cars = System.Array.ConvertAll(CarLibrary.All, c => c.id);

        private sealed class Run
        {
            public CarLab lab;
            public KeyboardDriver driver;
            public float worst, turns, wheelRate, roll;       // худший угол, сколько раз колёса дёрнулись туда-сюда, наибольшая скорость поворота колёс
            private float lastSteer, lastRate;
            public readonly List<float> trace = new List<float>();
            private float next;

            public Run(string car, int preset, float grip = 1f)
            {
                CarInfo info = CarLibrary.Find(car);
                lab = new CarLab(info.Presets[preset].Build(info.Stock));
                lab.car.gripBoost = 1.3f;
                if (grip < 1f) GameObject.Find("Cube").AddComponent<Surface>().grip = grip;
                driver = lab.car.gameObject.AddComponent<KeyboardDriver>();
                driver.Attach(lab.car);
                driver.Arcade = true;
            }

            public void Speed(float kmh)
            {
                lab.car.PlaceRolling(lab.car.transform.position, Quaternion.identity, kmh / 3.6f);
                Keys(0.5f, true, false, 0f, false);
                Clear();
            }

            public void Clear() { worst = turns = wheelRate = roll = 0f; trace.Clear(); next = 0f; lab.time = 0f; }

            public void Keys(float seconds, bool gas, bool stop, float turn, bool hand) => lab.Run(seconds, () =>
            {
                driver.Drive(CarLab.Dt, gas, stop, turn, hand);
                float angle = -lab.car.SlipAngle, rate = (lab.car.steer - lastSteer) / CarLab.Dt;
                lastSteer = lab.car.steer;
                if (Mathf.Abs(rate) > 90f)
                {
                    if (rate * lastRate < 0f) turns++;
                    lastRate = rate;
                }
                wheelRate = Mathf.Max(wheelRate, Mathf.Abs(rate));
                worst = Mathf.Max(worst, Mathf.Abs(angle));
                roll = Mathf.Max(roll, Vector3.Angle(lab.car.transform.up, Vector3.up));
                if (lab.time >= next) { trace.Add(angle); next += 0.25f; }
            });

            public string Trace => string.Join(" ", trace.ConvertAll(a => a.ToString("0")));
            public float Angle => -lab.car.SlipAngle;
        }

        // Полный руль на газу: машина поворачивает, но боком сама не уходит.
        [Test]
        public void TurnsWithoutSliding([ValueSource(nameof(Cars))] string car, [Values(60f, 120f, 200f)] float kmh)
        {
            var run = new Run(car, 0);
            using CarLab lab = run.lab;
            run.Speed(kmh);
            float side = 0f, yaw = 0f, early = 0f;
            Vector3 before = lab.car.Body.linearVelocity;
            for (int i = 0; i < 25; i++)
            {
                run.Keys(0.1f, true, false, 1f, false);
                Vector3 now = lab.car.Body.linearVelocity;
                float pull = Vector3.Angle(before, now) * Mathf.Deg2Rad / 0.1f * now.magnitude / 9.81f;
                before = now;
                side = Mathf.Max(side, pull);
                yaw = Mathf.Max(yaw, lab.car.YawRate * Mathf.Rad2Deg);
                if (i == 3) early = pull;
            }
            float worst = run.worst;
            run.Keys(0.8f, true, false, 0f, false);
            Debug.Log($"[INFO] {car} {kmh:0}: {side:0.00} g (за 0,4 с {early:0.00}), {yaw:0} °/с, угол {worst:0.0}, крен {run.roll:0.0}, рывков {run.turns}, после отпускания {lab.car.YawRate * Mathf.Rad2Deg:0.0} °/с | {run.Trace}");
            Assert.That(worst, Is.LessThan(11f), "сама ушла в занос");
            Assert.That(side, Is.GreaterThan(kmh < 100f ? 0.7f : 1f), "почти не поворачивает");
            Assert.That(run.roll, Is.LessThan(9f));
            Assert.That(Mathf.Abs(lab.car.YawRate * Mathf.Rad2Deg), Is.LessThan(6f), "после отпускания крутится дальше");
        }

        // Конфиг «Дрифт»: ручник, потом газ и клавиша в поворот. Угол держится ровно, колёса не дёргаются.
        [Test]
        public void DriftIsSteady([ValueSource(nameof(Cars))] string car)
        {
            var run = new Run(car, 2);
            using CarLab lab = run.lab;
            run.Speed(80f);
            run.Keys(0.4f, true, false, 1f, true);
            run.Keys(1.6f, true, false, 1f, false);
            string start = run.Trace;
            float entry = lab.car.SpeedKmh;
            run.Clear();
            run.Keys(3f, true, false, 0f, false);
            float least = 99f, most = 0f;
            for (int i = 4; i < run.trace.Count; i++) { least = Mathf.Min(least, run.trace[i]); most = Mathf.Max(most, run.trace[i]); }
            string hold = run.Trace;
            float turns = run.turns, speed = lab.car.SpeedKmh;
            run.Clear();
            run.Keys(1.6f, true, false, -1f, false);
            string other = run.Trace;
            float after = run.Angle;
            run.Clear();
            run.Keys(1.5f, false, false, 0f, false);
            Debug.Log($"[INFO] дрифт {car}: вход {start} | держит {hold}, рывков {turns}, {speed:0} км/ч, скорость после входа {entry:0} | другая клавиша {other} | без газа {run.Trace}, скорость колёс {run.wheelRate:0}");
            Assert.That(least, Is.GreaterThan(18f), "занос сам кончился");
            Assert.That(most, Is.LessThan(60f));
            Assert.That(most - least, Is.LessThan(12f), "угол гуляет");
            Assert.That(turns, Is.LessThan(3f), "колёса дёргаются");
            Assert.That(after, Is.LessThan(12f), "другая клавиша не выводит");
            Assert.That(Mathf.Abs(run.Angle), Is.LessThan(12f), "без газа не выпрямляется");
        }

        // Вход кормой вперёд: держим ручник и клавишу в поворот. Машина летит дальше, а газ возвращает её в обычный занос.
        [Test]
        public void BackwardEntryKeepsMoving([ValueSource(nameof(Cars))] string car)
        {
            var run = new Run(car, 2);
            using CarLab lab = run.lab;
            run.Speed(110f);
            run.Keys(0.4f, true, false, 1f, true);
            float entry = lab.car.SpeedKmh, most = 0f;
            for (float t = 0f; t < 2.2f; t += 0.1f) { run.Keys(0.1f, true, false, 1f, true); most = Mathf.Max(most, lab.car.TrueAngle); }
            float flying = lab.car.SpeedKmh;
            run.Keys(1.2f, true, false, 0f, false);
            float angle = lab.car.TrueAngle, after = lab.car.SpeedKmh;
            run.Keys(1f, true, false, 0f, false);
            Debug.Log($"[INFO] backward {car}: вход {entry:0} км/ч, угол до {most:0}°, в конце {flying:0} км/ч, после газа {after:0} км/ч и {angle:0}°, ещё через секунду {lab.car.SpeedKmh:0} км/ч и {lab.car.TrueAngle:0}°");
            Assert.That(most, Is.InRange(95f, 150f));
            Assert.That(flying, Is.GreaterThan(entry * 0.7f), "встала кормой вперёд");
            Assert.That(angle, Is.LessThan(70f), "газ не возвращает нос");
            Assert.That(lab.car.SpeedKmh, Is.GreaterThan(entry * 0.65f), "после входа машина еле едет");
            Assert.That(lab.car.TrueAngle, Is.InRange(10f, 66f), "после входа занос пропал");
        }

        // Обычный конфиг: ручник ставит боком, но стоит отпустить клавиши — машина едет прямо.
        [Test]
        public void StockSlideEndsByItself([ValueSource(nameof(Cars))] string car)
        {
            var run = new Run(car, 0);
            using CarLab lab = run.lab;
            run.Speed(80f);
            run.Keys(0.5f, true, false, 1f, true);
            run.Keys(1.2f, true, false, 1f, false);
            float held = run.Angle;
            string start = run.Trace;
            run.Clear();
            run.Keys(1.5f, true, false, 0f, false);
            Debug.Log($"[INFO] ручник {car}: {start} | отпустил {run.Trace}, рывков {run.turns}");
            Assert.That(held, Is.InRange(14f, 60f));
            Assert.That(Mathf.Abs(run.Angle), Is.LessThan(6f));
            Assert.That(run.turns, Is.LessThan(3f));
        }

        // Ручная коробка: врезались на высокой передаче — сама встаёт на первую, одно нажатие вниз даёт заднюю. На ходу всё по порядку.
        [Test]
        public void CrashDropsToFirstGear([Values(2, 4, 6)] int gear)
        {
            var run = new Run("s15", 0);
            using CarLab lab = run.lab;
            var driver = lab.car.GetComponent<KeyboardDriver>();
            run.Speed(110f);
            lab.car.AutoGearbox.enabled = false;
            lab.car.Powertrain.ShiftTo(gear);
            lab.Run(0.6f, () => driver.Drive(CarLab.Dt, false, false, 0f, false));
            Assert.That(lab.car.Powertrain.Gear, Is.EqualTo(gear), "на ходу коробку не трогаем");
            lab.car.Body.linearVelocity = Vector3.zero;         // стена
            lab.Run(0.6f, () => driver.Drive(CarLab.Dt, false, true, 0f, false));
            Assert.That(lab.car.Powertrain.Gear, Is.EqualTo(1), "после удара — первая");
            driver.ShiftManually(-1);
            lab.Run(0.4f, () => driver.Drive(CarLab.Dt, false, true, 0f, false));
            Assert.That(lab.car.Powertrain.Gear, Is.EqualTo(-1), "одно нажатие — задняя");
            lab.Run(1.5f, () => driver.Drive(CarLab.Dt, true, false, 0f, false));
            Assert.That(lab.car.ForwardSpeed, Is.LessThan(-1.5f), "поехали назад");
            lab.Run(3f, () => driver.Drive(CarLab.Dt, false, true, 0f, false));
            driver.ShiftManually(1);
            lab.Run(0.6f, () => driver.Drive(CarLab.Dt, false, true, 0f, false));
            Assert.That(lab.car.Powertrain.Gear, Is.EqualTo(1), "вверх — сразу первая");

            run.Speed(90f);
            lab.car.AutoGearbox.enabled = false;
            lab.car.Powertrain.ShiftTo(4);
            lab.Run(0.6f, null);
            driver.ShiftManually(-1);
            lab.Run(0.6f, null);
            Assert.That(lab.car.Powertrain.Gear, Is.EqualTo(3), "на ходу — на одну вниз");
        }

        // Старт с места: едем прямо, колёса почти не буксуют, разгон бодрый. Клавиша поворота на старте машину не срывает.
        [Test]
        public void LaunchIsClean([ValueSource(nameof(Cars))] string car, [Values(0, 1)] int preset, [Values(0f, 1f)] float turn)
        {
            var run = new Run(car, preset);
            using CarLab lab = run.lab;
            run.Keys(0.5f, false, false, 0f, false);
            run.Clear();
            float to60 = 99f, to100 = 99f, tail = 0f, spin = 0f, spinTime = 0f, swing = 0f;
            Vector3 from = lab.car.Body.position;
            for (int i = 0; i < 90; i++)
            {
                run.Keys(0.1f, true, false, i > 2 && i < 12 ? turn : 0f, false);
                float slide = 0f;
                foreach (Wheel wheel in lab.car.Wheels) slide = Mathf.Max(slide, wheel.spinSpeed * wheel.Radius - lab.car.ContactSpeed(wheel));
                spin = Mathf.Max(spin, slide);
                if (slide > 2.5f) spinTime += 0.1f;
                // Смотрим на заднюю ось: на малой скорости с вывернутым рулём середина машины и так движется вбок.
                Vector3 back = lab.car.transform.InverseTransformDirection(lab.car.Body.GetPointVelocity(lab.car.Wheels[2].contactPoint * 0.5f + lab.car.Wheels[3].contactPoint * 0.5f));
                if (back.z > 3f) tail = Mathf.Max(tail, Mathf.Abs(Mathf.Atan2(back.x, back.z)) * Mathf.Rad2Deg);
                if (turn == 0f) swing = Mathf.Max(swing, Mathf.Abs(lab.car.Body.position.x - from.x));
                if (to60 > 90f && lab.car.SpeedKmh > 60f) to60 = lab.time;
                if (to100 > 90f && lab.car.SpeedKmh > 100f) to100 = lab.time;
            }
            Debug.Log($"[INFO] старт {car} {preset} руль {turn}: 60 за {to60:0.00}, 100 за {to100:0.00}, пробуксовка {spin:0.0} м/с, дольше 2,5 м/с {spinTime:0.0} с, угол {run.worst:0.0}, зад {tail:0.0}, увело {swing:0.00} м");
            Assert.That(tail, Is.LessThan(11f), "зад уходит вбок");
            Assert.That(swing, Is.LessThan(0.3f), "едет не прямо");
            Assert.That(to100, Is.LessThan(turn > 0f ? 7f : 5.8f), "вяло разгоняется");
        }

        // Боком в поворот на обычном конфиге: ручник, руль, газ. Скорость почти не теряется, и машина слушается клавиш.
        [Test]
        public void SlideKeepsSpeed([ValueSource(nameof(Cars))] string car, [Values(100f, 160f)] float kmh)
        {
            var run = new Run(car, 0);
            using CarLab lab = run.lab;
            run.Speed(kmh);
            float start = lab.car.SpeedKmh;
            run.Keys(0.3f, true, false, 1f, true);
            run.Keys(1.7f, true, false, 1f, false);
            float held = lab.car.SpeedKmh, angle = run.Angle;
            string into = run.Trace;
            float yawBefore = lab.car.transform.eulerAngles.y;
            run.Keys(1f, true, false, 0f, false);
            float straight = run.Angle, afterSlide = lab.car.SpeedKmh;
            run.Keys(1.5f, true, false, 0f, false);
            Debug.Log($"[INFO] боком {car} {kmh:0}: было {start:0}, через 2 с {held:0}, выпрямил {afterSlide:0}, ещё 1,5 с {lab.car.SpeedKmh:0} | угол {angle:0}, после отпускания {straight:0}, повернула на {yawBefore:0}° | {into}");
            Assert.That(angle, Is.InRange(18f, 45f), "не держит занос");
            Assert.That(held, Is.GreaterThan(start * 0.97f), "теряет скорость боком");
            Assert.That(Mathf.Abs(straight), Is.LessThan(16f), "не выпрямляется");
        }

        // Кузов, как у машины в игре: без него на стенде перевёрнутой машине не на чем лежать.
        private static void AddBody(CarLab lab)
        {
            var slick = new PhysicsMaterial { dynamicFriction = 0.25f, staticFriction = 0.25f, bounciness = 0.05f, frictionCombine = PhysicsMaterialCombine.Minimum };
            foreach ((Vector3 center, Vector3 size) in new[] { (new Vector3(0f, 0.55f, 0f), new Vector3(1.66f, 0.6f, 4.38f)), (new Vector3(0f, 1.02f, -0.4f), new Vector3(1.2f, 0.44f, 1.7f)) })
            {
                var box = lab.car.gameObject.AddComponent<BoxCollider>();
                box.center = center;
                box.size = size;
                box.sharedMaterial = slick;
            }
        }

        // Перевернулась — сама встаёт на колёса и больше не висит.
        [Test]
        public void StandsUpAfterRoll([ValueSource(nameof(Cars))] string car, [Values(90f, -90f, 100f, 180f)] float roll)
        {
            var run = new Run(car, 0);
            using CarLab lab = run.lab;
            AddBody(lab);
            run.Keys(0.3f, false, false, 0f, false);
            float height = lab.car.Body.position.y;
            lab.car.Body.position += Vector3.up * 1.1f;
            lab.car.Body.rotation = Quaternion.Euler(0f, 0f, roll);
            lab.car.Body.linearVelocity = lab.car.Body.angularVelocity = Vector3.zero;
            float up = 99f;
            for (int i = 0; i < 40; i++)
            {
                run.Keys(0.1f, false, false, 0f, false);
                if (up > 90f && lab.car.GroundedWheels == 4) up = i * 0.1f;
            }
            float tilt = Vector3.Angle(lab.car.transform.up, Vector3.up);
            Debug.Log($"[INFO] переворот {car} {roll:0}: на колёсах через {up:0.0} с, наклон {tilt:0}°");
            Assert.That(tilt, Is.LessThan(5f));
            Assert.That(up, Is.LessThan(3f));
            Assert.That(lab.car.Body.position.y, Is.InRange(height - 0.1f, height + 0.1f));
        }

        // В прыжке игра машину не крутит: наклон остаётся таким, с каким она взлетела.
        [Test]
        public void DoesNotRightItselfInTheAir([ValueSource(nameof(Cars))] string car)
        {
            var run = new Run(car, 0);
            using CarLab lab = run.lab;
            AddBody(lab);
            run.Keys(0.3f, false, false, 0f, false);
            lab.car.Body.position += Vector3.up * 40f;
            lab.car.Body.rotation = Quaternion.Euler(0f, 0f, 140f);
            lab.car.Body.linearVelocity = lab.car.transform.forward * 25f;
            lab.car.Body.angularVelocity = Vector3.zero;
            run.Keys(1.2f, false, false, 0f, false);
            Assert.That(Vector3.Angle(lab.car.Body.rotation * Vector3.up, Vector3.up), Is.GreaterThan(90f), "в воздухе машина сама выровнялась");
        }

        // Кувырок на скорости: машина гаснет и ложится, а не скачет дальше.
        [Test]
        public void TumblingCarSettles([ValueSource(nameof(Cars))] string car)
        {
            var run = new Run(car, 0);
            using CarLab lab = run.lab;
            AddBody(lab);
            run.Keys(0.3f, false, false, 0f, false);
            float height = lab.car.Body.position.y;
            lab.car.Body.position += Vector3.up * 2f;
            lab.car.Body.rotation = Quaternion.Euler(0f, 0f, 70f);
            lab.car.Body.linearVelocity = lab.car.transform.forward * 25f + Vector3.up * 3f;
            lab.car.Body.angularVelocity = lab.car.transform.forward * 4f;
            float high = 0f;
            for (int i = 0; i < 160; i++)
            {
                run.Keys(0.1f, false, false, 0f, false);
                if (i > 30) high = Mathf.Max(high, lab.car.Body.position.y - height);
            }
            Debug.Log($"[INFO] кувырок {car}: выше старта на {high:0.00} м, скорость {lab.car.Body.linearVelocity}, где {lab.car.Body.position}, земля {GameObject.Find("Cube").transform.position}");
            Assert.That(high, Is.LessThan(1.2f), "после третьей секунды снова подлетает");
            Assert.That(Mathf.Abs(lab.car.Body.linearVelocity.y), Is.LessThan(1f), "всё ещё скачет");   // катиться дальше на колёсах можно
        }

        // Грунт: на газу и с полным рулём машина слегка выезжает кормой, но не разворачивается.
        [Test]
        public void GravelIsFriendly([ValueSource(nameof(Cars))] string car, [Values(70f, 120f)] float kmh)
        {
            var run = new Run(car, 5, 0.62f);
            using CarLab lab = run.lab;
            run.Speed(kmh);
            // Считаем, как загибается путь, а не как крутится кузов: в скольжении это разное.
            run.Keys(1f, true, false, 1f, false);
            Vector3 before = lab.car.Body.linearVelocity;
            run.Keys(1f, true, false, 1f, false);
            Vector3 after = lab.car.Body.linearVelocity;
            float side = Vector3.Angle(before, after) * Mathf.Deg2Rad * (before.magnitude + after.magnitude) * 0.5f / 9.81f;
            run.Keys(1.2f, true, false, -1f, false);
            run.Keys(1f, true, false, 0f, false);
            Debug.Log($"[INFO] грунт {car} {kmh:0}: {side:0.00} g, {run.Trace}, рывков {run.turns}");
            Assert.That(run.worst, Is.LessThan(28f));
            Assert.That(side, Is.GreaterThan(0.6f));
            Assert.That(Mathf.Abs(run.Angle), Is.LessThan(6f));
        }
    }
}
