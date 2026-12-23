using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace ApexRacing.Tests
{
    // Каждый ползунок обязан делать то, что обещает подсказка. Ставим его в два положения и сравниваем настоящий заезд.
    public class SliderTests
    {
        public class Check
        {
            public string id, what;
            public float low, high;
            public int sign;                 // +1: больше ползунок — больше величина; −1: меньше
            public float least;              // насколько минимум должна измениться величина (доля)
            public Func<CarSpec, float> measure;
            public (string, float)[] with;   // что ещё настроить, чтобы ползунок имел смысл
            public override string ToString() => $"{id} {what}";
        }

        private static readonly CarSpec Stock = CarLibrary.SilviaS15();
        private static readonly List<Check> Checks = new List<Check>();

        private static void Add(string id, string what, float low, float high, int sign, Func<CarSpec, float> measure, float least = 0.03f, params (string, float)[] with) =>
            Checks.Add(new Check { id = id, what = what, low = low, high = high, sign = sign, measure = measure, least = least, with = with });

        static SliderTests()
        {
            (string, float) noTraction = ("traction", 0f), noStability = ("stability", 0f), noAbs = ("abs", 0f);

            Add("power", "время 60-120", 70, 200, -1, s => Sprint(s, 60f, 120f));
            Add("boost", "время 60-120", 0.4f, 2f, -1, s => Sprint(s, 60f, 120f));
            Add("boost", "раскрутка турбины, с", 0.4f, 2f, 1, SpoolTime);
            Add("band", "обороты пика мощности", 85, 115, 1, s => { s.engine.PeakPower(out float rpm); return rpm; });
            Add("band", "момент на 2500", 85, 120, -1, s => s.engine.TorqueAt(2500f));
            Add("limiter", "наибольшие обороты", 6500, 9500, 1, s => Neutral(s, out _));
            Add("flywheel", "время до 6000 на нейтрали", 0.06f, 0.2f, 1, s => { Neutral(s, out float time); return time; });
            Add("nitro", "время 60-120 с азотом", 0, 200, -1, s => Sprint(s, 60f, 120f, true));
            Add("nitroTime", "на сколько хватает, с", 3, 12, 1, NitroSeconds, 0.5f, ("nitro", 60));

            Add("final", "максималка", 2.6f, 5.2f, -1, s => TestBench.TopSpeed(s));
            Add("final", "время 40-70 на второй", 2.8f, 4.8f, -1, s => Sprint(s, 40f, 70f, false, 2), 0.03f, noTraction);
            for (int i = 1; i <= 6; i++)
            {
                int gear = i;
                float stock = Stock.gearbox.forwardRatios[i - 1];
                Add("gear" + i, "обороты на 50 км/ч", stock * 0.93f, stock * 1.04f, 1, s => RpmAt(s, 50f / 3.6f, gear), 0.05f);
            }
            Add("shift", "время 60-160", 0.05f, 0.5f, 1, s => Sprint(s, 60f, 160f));
            Add("clutch", "пробуксовка сцепления, с", 1.1f, 4f, -1, ClutchSlip, 0.1f, noTraction, ("rearCompound", 4), ("power", 150));
            Add("launch", "обороты на старте", 2500, 6000, 1, s => LaunchRpm(s));

            Add("frontShare", "доля тяги спереди", 0, 60, 1, s => Drive(s, false).frontForce, 0.5f);
            Add("center", "разница скоростей осей", 0, 1000, -1, s => Drive(s, false).axleGap, 0.1f, noTraction, noStability, ("frontShare", 20), ("power", 200));
            Add("rearWelded", "разница задних колёс", 0, 1, -1, s => Drive(s, true, 0.15f).rearGap, 0.5f, noStability);
            Add("rearAccel", "разница задних под газом", 0, 100, -1, s => Drive(s, true).rearGap, 0.1f, noTraction, noStability, ("rearPreload", 0));
            Add("rearDecel", "разница задних на сбросе", 0, 100, -1, s => Drive(s, true, 0f).rearGap, 0.02f, noStability, ("rearPreload", 0));
            Add("rearPreload", "разница задних на ровном газе", 0, 300, -1, s => Drive(s, true, 0.15f).rearGap, 0.05f, noStability, ("rearAccel", 0), ("rearDecel", 0));
            Add("frontAccel", "разница передних под газом", 0, 100, -1, s => Drive(s, true).frontGap, 0.1f, noTraction, noStability, ("frontShare", 100));

            foreach (string axle in new[] { "front", "rear" })
            {
                bool front = axle == "front";
                Add(axle + "Spring", "крен в повороте", 20, 100, -1, s => Corner(s, 0.7f).roll);
                Add(axle + "Spring", "скачки прижима на неровностях", 20, 120, 1, s => Rough(s, front));
                Add(axle + "Bump", "сжатие при ударе, мм", 800, 8000, -1, s => Drop(s, front).deepest);
                Add(axle + "Rebound", "время распрямления, с", 1000, 12000, 1, s => Drop(s, front).rise);
                Add(axle + "Bar", "крен в повороте", 0, 60, -1, s => Corner(s, 0.7f).roll);
                Add(axle + "Bar", "недостаточная поворачиваемость", 0, 60, front ? 1 : -1, s => Corner(s, 0.75f).balance, 0.1f);
                Add(axle + "Height", "высота кузова, мм", -60, 50, 1, s => BodyHeight(s, front) * 1000f, 0.1f);
                // Берём узкую шину: наклон важен там, где сцепление на исходе.
                Add(axle + "Camber", "увод оси в повороте", -2f, 1f, 1, s => front ? Corner(s, 0.8f).frontSlip : Corner(s, 0.8f).rearSlip, front ? 0.02f : 0.01f, (axle + "Width", 185)); // сзади увод вдали от предела и так мал
                Add(axle + "Camber", "тормозной путь", -7f, 0f, -1, BrakeDistance, 0.01f, noAbs, ("brakes", 5000));
                Add(axle + "Track", "крен в повороте", 1440, 1560, -1, s => Corner(s, 0.7f).roll, 0.02f);
                Add(axle + "Track", "увод оси в повороте", 1440, 1560, front ? 1 : -1, s => front ? Corner(s, 0.8f).frontSlip : Corner(s, 0.8f).rearSlip, 0.003f);
                Add(axle + "Compound", "увод оси в повороте", 0, 3, -1, s => front ? Corner(s, 0.7f).frontSlip : Corner(s, 0.7f).rearSlip);
                Add(axle + "Compound", "износ за торможение", 1, 3, 1, s => WearIn(s, front), 0.1f);
                Add(axle + "Width", "увод оси в повороте", 185, 295, -1, s => front ? Corner(s, 0.8f).frontSlip : Corner(s, 0.8f).rearSlip, 0.02f);
                Add(axle + "Width", "потеря скорости накатом", 165, 315, 1, Coast, 0.01f);
                Add(axle + "Pressure", "увод оси: 1,0 против 2,2", 1f, 2.2f, -1, s => front ? Corner(s, 0.7f).frontSlip : Corner(s, 0.7f).rearSlip, 0.02f);
                Add(axle + "Pressure", "увод оси: 2,2 против 3,4", 2.2f, 3.4f, 1, s => front ? Corner(s, 0.7f).frontSlip : Corner(s, 0.7f).rearSlip, 0.005f);
            }
            Add("frontToe", "устойчивость на прямой", -1f, 1f, 1, Straightness, 0.02f);
            Add("frontToe", "отклик на руль", -1f, 1f, -1, TurnIn, 0.01f);
            Add("rearToe", "отклик на руль", -1f, 1f, -1, TurnIn, 0.01f);
            Add("rearToe", "увод задней оси", -1f, 1f, -1, s => Mathf.Abs(Corner(s, 0.7f).slide), 0.02f);

            Add("steer", "угол колёс", 30, 60, 1, s => SteerAngles(s, 90f).x, 0.5f);
            Add("ackermann", "разница углов колёс", 0, 100, 1, s => SteerAngles(s, 25f).y, 0.5f);
            Add("caster", "наклон колеса в повороте", 0, 12, 1, s => SteerAngles(s, 25f).z, 0.5f);

            Add("brakes", "тормозной путь", 3000, 8000, -1, BrakeDistance);
            Add("bias", "доля тормоза спереди", 45, 80, 1, s => BrakeShare(s));
            Add("bias", "зад блокируется раньше", 45, 80, -1, s => LockLead(s), 0.05f, noAbs, ("brakes", 9000));
            Add("handbrake", "время до блокировки", 1500, 6000, -1, HandbrakeTime, 0.1f);

            Add("aeroFront", "прижим спереди, кг", 0, 100, 1, s => AxleWeight(s, true, 200f / 3.6f), 0.05f);
            Add("aeroRear", "прижим сзади, кг", 0, 100, 1, s => AxleWeight(s, false, 200f / 3.6f), 0.05f);
            Add("aeroFront", "максималка", 0, 150, -1, s => TestBench.TopSpeed(s), 0.01f);
            Add("aeroRear", "максималка", 0, 250, -1, s => TestBench.TopSpeed(s), 0.01f);
            Add("mass", "время 60-120", 1000, 1500, 1, s => Sprint(s, 60f, 120f));
            Add("mass", "тормозной путь", 1000, 1500, 1, BrakeDistance, 0.01f);
            Add("weightFront", "вес на передней оси, кг", 45, 62, 1, s => AxleWeight(s, true, 0f));
            Add("weightFront", "время 0-60", 45, 62, 1, s => Sprint(s, 0f, 60f), 0.01f);

            Add("simpleStiffness", "крен в повороте", 20, 90, -1, s => Corner(s, 0.7f).roll, 0.2f);
            Add("simpleHeight", "высота кузова, мм", -50, 40, 1, s => BodyHeight(s, true) * 1000f, 0.1f);
            Add("simpleBalance", "недостаточная поворачиваемость", 10, 90, -1, s => Corner(s, 0.75f).balance, 0.1f);
            Add("simpleAero", "прижим на 200 км/ч, кг", 0, 200, 1, s => AxleWeight(s, true, 55.6f) + AxleWeight(s, false, 55.6f), 0.08f);
            Add("simpleTires", "тормозной путь", 0, 3, -1, BrakeDistance, 0.1f);
            Add("simpleWidth", "тормозной путь", 185, 285, -1, BrakeDistance, 0.01f);

            Add("abs", "доля времени с блокировкой", 0, 1, -1, LockedShare, 0.5f, ("brakes", 9000));
            Add("traction", "пробуксовка на старте", 0, 1, -1, s => WheelSpin(s), 0.3f);
            Add("stability", "угол после рывка рулём", 0, 1, -1, s => Kick(s), 0.1f, noTraction);
            Add("launchControl", "обороты на старте", 0, 1, -1, s => LaunchRpm(s), 0.1f);
            Add("counter", "угол в заносе", 0, 100, -1, SlideWithKeys, 0.1f, noTraction, noStability);
        }

        private static IEnumerable<TestCaseData> Cases() => Checks.Select(c => new TestCaseData(c).SetName("Slider " + c));

        [TestCaseSource(nameof(Cases))]
        public void DoesWhatItSays(Check check)
        {
            CarSetup Setup(float value)
            {
                var setup = new CarSetup();
                foreach ((string id, float amount) in check.with) setup.Set(id, amount);
                TuneItem simple = SimpleTuning.Find(check.id);
                if (simple != null) simple.Apply(setup, setup.Build(Stock), value);
                else setup.Set(check.id, value);
                return setup;
            }
            float low = check.measure(Setup(check.low).Build(Stock)), high = check.measure(Setup(check.high).Build(Stock));
            float change = (high - low) / Mathf.Max(0.0001f, Mathf.Max(Mathf.Abs(low), Mathf.Abs(high)));
            Debug.Log($"[INFO] {(change * check.sign >= check.least ? "ok " : "BAD")} {check.id}, {check.what}: {check.low} -> {low:0.###}, {check.high} -> {high:0.###} ({change * 100f:+0;-0}%)");
            Assert.That(change * check.sign, Is.GreaterThanOrEqualTo(check.least));
        }

        [Test]
        public void EverySliderIsChecked()
        {
            string[] missing = TuningCatalog.Items.Concat(SimpleTuning.Items).Select(i => i.id).Where(id => Checks.All(c => c.id != id)).ToArray();
            Assert.That(missing, Is.Empty, string.Join(", ", missing));
        }

        // Режим «Новичок» не портит чужой конфиг: значение встаёт куда просили, а перёд и зад сохраняют соотношение.
        [Test]
        public void SimpleSlidersKeepBalance()
        {
            foreach (CarSetup preset in SetupLibrary.Presets)
                foreach (TuneItem item in SimpleTuning.Items)
                {
                    CarSetup setup = preset.Copy("проба");
                    CarSpec before = setup.Build(Stock);
                    float target = item.Snap(Mathf.Lerp(item.min, item.max, 0.4f));
                    item.Apply(setup, before, target);
                    CarSpec after = setup.Build(Stock);
                    Assert.That(item.get(after), Is.EqualTo(target).Within(item.step * 1.01f), $"{preset.name}: {item.name}");
                    if (item.id == "simpleStiffness")
                        Assert.That(after.front.springRate / after.rear.springRate, Is.EqualTo(before.front.springRate / before.rear.springRate).Within(0.02f));
                    item.Forget(setup);
                    Assert.That(item.get(setup.Build(Stock)), Is.EqualTo(item.get(Stock)).Within(item.step), $"сброс {item.name}");
                }
        }

        // --- Измерения ---

        private static CarLab Rolling(CarSpec spec, float speed, int gear = 0)
        {
            var lab = new CarLab(spec);
            if (speed > 0f) lab.car.PlaceRolling(lab.car.transform.position, Quaternion.identity, speed);
            if (gear > 0)
            {
                lab.car.AutoGearbox.enabled = false;
                lab.car.Powertrain.ShiftTo(gear);
                lab.Run(0.6f, () => lab.HoldSpeed(speed));
            }
            lab.car.brake = lab.car.throttle = 0f;
            return lab;
        }

        private static float Sprint(CarSpec spec, float from, float to, bool nitro = false, int gear = 0)
        {
            using CarLab lab = Rolling(spec, from / 3.6f, gear);
            float start = lab.time;
            lab.car.nitro = nitro;
            lab.RunUntil(() => lab.car.SpeedKmh >= to, 40f, () => lab.car.throttle = 1f);
            return lab.time - start;
        }

        private static float SpoolTime(CarSpec spec)
        {
            using CarLab lab = Rolling(spec, 22f, 4);
            lab.Run(1.5f, () => lab.car.throttle = 0f);
            float start = lab.time;
            lab.RunUntil(() => lab.car.Powertrain.Boost > 0.8f, 10f, () => lab.car.throttle = 1f);
            return lab.time - start;
        }

        private static float Neutral(CarSpec spec, out float to6000)
        {
            using var lab = new CarLab(spec);
            lab.car.AutoGearbox.enabled = false;
            lab.car.Powertrain.ShiftTo(0);
            lab.Run(1f, () => lab.car.brake = 1f);
            float start = lab.time, highest = 0f, time = 0f;
            lab.Run(4f, () =>
            {
                lab.car.throttle = 1f;
                highest = Mathf.Max(highest, lab.car.Powertrain.Rpm);
                if (time == 0f && lab.car.Powertrain.Rpm > 6000f) time = lab.time - start;
            });
            to6000 = time;
            return highest;
        }

        private static float NitroSeconds(CarSpec spec)
        {
            using CarLab lab = Rolling(spec, 25f);
            float start = lab.time;
            lab.car.nitro = true;
            lab.RunUntil(() => lab.car.Powertrain.NitroLeft <= 0f, 30f, () => lab.car.throttle = 1f);
            return lab.time - start;
        }

        private static float RpmAt(CarSpec spec, float speed, int gear)
        {
            using CarLab lab = Rolling(spec, speed, gear);
            lab.Run(1f, () => lab.HoldSpeed(speed));
            return lab.car.Powertrain.Rpm / Mathf.Max(1f, lab.car.ForwardSpeed) * speed;
        }

        private static float ClutchSlip(CarSpec spec)
        {
            using var lab = new CarLab(spec);
            lab.Run(1.5f, () => { lab.car.throttle = 1f; lab.car.handbrake = 1f; });
            lab.car.handbrake = 0f;
            float slipping = 0f;
            lab.Run(4f, () =>
            {
                Wheel left = lab.car.Wheels[2], right = lab.car.Wheels[3];
                Powertrain power = lab.car.Powertrain;
                if (power.IsShifting) return;
                float wheels = (left.spinSpeed + right.spinSpeed) * 0.5f * power.TotalRatio(power.Gear) * 30f / Mathf.PI;
                if (power.Rpm - wheels > 250f) slipping += CarLab.Dt;
            });
            return slipping;
        }

        private static float LaunchRpm(CarSpec spec)
        {
            using var lab = new CarLab(spec);
            lab.Run(2f, () => { lab.car.throttle = 1f; lab.car.handbrake = 1f; });
            float sum = 0f;
            lab.Run(1f, () => sum += lab.car.Powertrain.Rpm * CarLab.Dt);
            return sum;
        }

        private struct DriveResult { public float frontForce, axleGap, rearGap, frontGap; }

        // Вторая передача, прямо или в повороте. Газ меньше единицы держит скорость.
        private static DriveResult Drive(CarSpec spec, bool turning, float gas = 1f)
        {
            using CarLab lab = Rolling(spec, 11f, 2);
            var result = new DriveResult();
            float front = 0f, all = 0f;
            int count = 0;
            lab.Run(turning ? 1.2f : 1.5f, () => { lab.HoldSpeed(11f); lab.car.steer = turning ? 9f : 0f; });
            lab.car.brake = 0f;
            lab.Run(0.8f, () =>
            {
                lab.car.throttle = gas;
                Wheel[] w = lab.car.Wheels;
                front += w[0].forceLong + w[1].forceLong;
                all += w[0].forceLong + w[1].forceLong + w[2].forceLong + w[3].forceLong;
                result.rearGap += Mathf.Abs(w[2].spinSpeed - w[3].spinSpeed);
                result.frontGap += Mathf.Abs(w[0].spinSpeed - w[1].spinSpeed);
                result.axleGap += Mathf.Abs(w[0].spinSpeed + w[1].spinSpeed - w[2].spinSpeed - w[3].spinSpeed) * 0.5f;
                count++;
            });
            result.frontForce = front / all;
            result.rearGap /= count; result.frontGap /= count; result.axleGap /= count;
            return result;
        }

        private struct CornerResult { public float roll, balance, frontSlip, rearSlip, frontTransfer, rearTransfer, slide; }

        // Ровный поворот вправо с заданной перегрузкой на 72 км/ч.
        private static CornerResult Corner(CarSpec spec, float g)
        {
            using CarLab lab = Rolling(spec, 20f);
            float steer = 0f;
            var sum = new CornerResult();
            int count = 0;
            lab.Run(8f, () =>
            {
                lab.HoldSpeed(20f);
                steer = Mathf.Clamp(steer + (g - lab.car.GForce.x) * 6f * CarLab.Dt, 0f, 20f);
                lab.car.steer = steer;
                if (lab.time < 7f) return;
                Wheel[] w = lab.car.Wheels;
                float front = (Mathf.Abs(w[0].slipLat) + Mathf.Abs(w[1].slipLat)) * 0.5f, rear = (Mathf.Abs(w[2].slipLat) + Mathf.Abs(w[3].slipLat)) * 0.5f;
                sum.roll += Mathf.Abs(Mathf.DeltaAngle(0f, lab.car.transform.eulerAngles.z));
                sum.frontSlip += front; sum.rearSlip += rear;
                sum.balance += 1f + (front - rear) * 10f;
                sum.frontTransfer += Mathf.Abs(w[0].load - w[1].load); sum.rearTransfer += Mathf.Abs(w[2].load - w[3].load);
                sum.slide += lab.car.SlipAngle;
                count++;
            });
            Assert.That(Mathf.Abs(lab.car.GForce.x), Is.EqualTo(g).Within(0.06f), "машина не держит эту перегрузку");
            sum.roll /= count; sum.balance /= count; sum.frontSlip /= count; sum.rearSlip /= count;
            sum.frontTransfer /= count; sum.rearTransfer /= count; sum.slide /= count;
            return sum;
        }

        // Поперечные валики 2 см через каждые 2,5 м: насколько пляшет прижим колёс.
        private static float Rough(CarSpec spec, bool front)
        {
            using CarLab lab = Rolling(spec, 15f);
            float from = lab.car.transform.position.z + 12f;
            for (int i = 0; i < 24; i++)
            {
                var bump = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                bump.transform.SetPositionAndRotation(new Vector3(0f, -0.98f, from + i * 2.5f), Quaternion.Euler(0f, 0f, 90f));
                bump.transform.localScale = new Vector3(2f, 6f, 2f);
                UnityEngine.Object.DestroyImmediate(bump.GetComponent<Collider>());
                bump.AddComponent<MeshCollider>();
            }
            Physics.SyncTransforms();
            int first = front ? 0 : 2, count = 0;
            float sum = 0f, squares = 0f;
            lab.Run(4.2f, () =>
            {
                lab.HoldSpeed(15f);
                float load = lab.car.Wheels[first].load + lab.car.Wheels[first + 1].load;
                sum += load; squares += load * load; count++;
            });
            float mean = sum / count;
            return Mathf.Sqrt(squares / count - mean * mean) / mean;
        }

        // Машину приподняли и отпустили: сколько просела ось и как быстро поднялась.
        private static (float deepest, float rise) Drop(CarSpec spec, bool front)
        {
            using var lab = new CarLab(spec);
            Wheel wheel = lab.car.Wheels[front ? 0 : 2];
            Vector3 place = lab.car.transform.position;
            lab.car.Body.position = lab.car.transform.position = place + Vector3.up * 0.07f;
            Physics.SyncTransforms();
            float deepest = 0f, at = 0f, risen = 0f;
            lab.time = 0f;
            lab.Run(3f, () =>
            {
                lab.car.brake = 1f;
                float over = wheel.compression - wheel.staticCompression;
                if (over > deepest && risen == 0f) { deepest = over; at = lab.time; }
                if (risen == 0f && at > 0f && over < deepest * 0.35f) risen = lab.time - at;
            });
            return (deepest * 1000f, risen);
        }

        private static float BodyHeight(CarSpec spec, bool front)
        {
            using var lab = new CarLab(spec);
            lab.Run(2f, () => lab.car.brake = 1f);
            return lab.car.transform.TransformPoint(new Vector3(0f, 0.2f, front ? 1.26f : -1.26f)).y;
        }

        private static float BrakeDistance(CarSpec spec)
        {
            using CarLab lab = Rolling(spec, 30f);
            lab.Run(0.3f, null);
            float start = lab.car.transform.position.z, speed = lab.car.ForwardSpeed;
            lab.RunUntil(() => lab.car.SpeedKmh < 1f, 15f, () => lab.car.brake = 1f);
            return (lab.car.transform.position.z - start) * 900f / (speed * speed);
        }

        private static float WearIn(CarSpec spec, bool front)
        {
            using CarLab lab = Rolling(spec, 40f);
            lab.RunUntil(() => lab.car.SpeedKmh < 5f, 15f, () => { lab.car.brake = 1f; lab.car.steer = 2f * Mathf.Sin(lab.time * 6f); });
            return lab.car.Wheels[front ? 0 : 2].wear * 1000f;
        }

        private static float Coast(CarSpec spec)
        {
            using CarLab lab = Rolling(spec, 15f);
            lab.car.AutoGearbox.enabled = false;
            lab.car.Powertrain.ShiftTo(0);
            lab.Run(8f, null);
            return 15f - lab.car.ForwardSpeed;
        }

        // Толкнули нос в сторону на прямой. Чем меньше увело, тем устойчивее.
        private static float Straightness(CarSpec spec)
        {
            using CarLab lab = Rolling(spec, 33f);
            lab.Run(0.5f, () => lab.HoldSpeed(33f));
            lab.car.Body.angularVelocity += Vector3.up * 0.25f;
            lab.Run(1.5f, () => lab.HoldSpeed(33f));
            return 1f / Mathf.Max(0.01f, Mathf.Abs(Mathf.DeltaAngle(0f, lab.car.transform.eulerAngles.y)));
        }

        // Резко повернули колёса на 3°: как быстро машина начала вращаться.
        private static float TurnIn(CarSpec spec)
        {
            using CarLab lab = Rolling(spec, 25f);
            lab.Run(0.5f, () => lab.HoldSpeed(25f));
            lab.Run(0.25f, () => lab.car.steer = 3f);
            return lab.car.YawRate * Mathf.Rad2Deg;
        }

        // Угол, разница между колёсами, наклон внешнего колеса.
        private static Vector3 SteerAngles(CarSpec spec, float steer)
        {
            using var lab = new CarLab(spec);
            float straight = lab.car.Wheels[0].camber;
            lab.Run(0.2f, () => lab.car.steer = steer);
            Wheel left = lab.car.Wheels[0], right = lab.car.Wheels[1];
            return new Vector3((left.steerAngle + right.steerAngle) * 0.5f, right.steerAngle - left.steerAngle, straight - left.camber);
        }

        private static float BrakeShare(CarSpec spec)
        {
            using CarLab lab = Rolling(spec, 25f);
            lab.Run(0.1f, () => lab.car.brake = 0.2f);
            Wheel[] w = lab.car.Wheels;
            return (w[0].brakeTorque + w[1].brakeTorque) / (w[0].brakeTorque + w[1].brakeTorque + w[2].brakeTorque + w[3].brakeTorque);
        }

        private static float LockTime(CarLab lab, int index, Action control)
        {
            float time = 3f;
            lab.time = 0f;
            lab.Run(3f, () =>
            {
                control();
                if (time == 3f && Mathf.Abs(lab.car.Wheels[index].spinSpeed) < 0.5f && lab.car.ForwardSpeed > 5f) time = lab.time;
            });
            return time;
        }

        private static float LockLead(CarSpec spec)
        {
            float Time(int index) { using CarLab lab = Rolling(spec, 30f); return LockTime(lab, index, () => lab.car.brake = Mathf.Min(1f, lab.time)); }
            return 3f + Time(0) - Time(2);
        }

        private static float HandbrakeTime(CarSpec spec)
        {
            using CarLab lab = Rolling(spec, 15f);
            return LockTime(lab, 2, () => lab.car.handbrake = Mathf.Min(1f, lab.time * 8f));
        }

        private static float AxleWeight(CarSpec spec, bool front, float speed)
        {
            using CarLab lab = Rolling(spec, speed);
            float sum = 0f;
            int first = front ? 0 : 2;
            lab.Run(1.5f, () => { if (speed > 0f) lab.HoldSpeed(speed); else lab.car.brake = 1f; });
            lab.Run(0.5f, () =>
            {
                if (speed > 0f) lab.HoldSpeed(speed);
                sum += (lab.car.Wheels[first].load + lab.car.Wheels[first + 1].load) / 9.81f * CarLab.Dt / 0.5f;
            });
            return sum;
        }

        private static float LockedShare(CarSpec spec)
        {
            using CarLab lab = Rolling(spec, 30f);
            float locked = 0f, all = 0f;
            lab.RunUntil(() => lab.car.SpeedKmh < 15f, 10f, () =>
            {
                lab.car.brake = 1f;
                foreach (Wheel wheel in lab.car.Wheels) { all++; if (Mathf.Abs(wheel.spinSpeed * wheel.Radius) < lab.car.ForwardSpeed * 0.3f) locked++; }
            });
            return locked / all;
        }

        private static float WheelSpin(CarSpec spec)
        {
            using var lab = new CarLab(spec);
            float worst = 0f;
            lab.Run(3f, () =>
            {
                lab.car.throttle = 1f;
                worst = Mathf.Max(worst, lab.car.Wheels[2].spinSpeed * lab.car.Wheels[2].Radius - lab.car.ForwardSpeed);
            });
            return worst;
        }

        private static float Kick(CarSpec spec)
        {
            using CarLab lab = Rolling(spec, 26f);
            float worst = 0f;
            lab.time = 0f;
            lab.Run(3f, () =>
            {
                lab.car.throttle = 0.5f;
                lab.car.steer = lab.time < 0.5f ? -9f : lab.time < 1.3f ? 11f : 0f;
                worst = Mathf.Max(worst, Mathf.Abs(lab.car.SlipAngle));
            });
            return worst;
        }

        private static float SlideWithKeys(CarSpec spec)
        {
            using CarLab lab = Rolling(spec, 18f);
            var driver = lab.car.gameObject.AddComponent<KeyboardDriver>();
            driver.Attach(lab.car);
            float worst = 0f;
            lab.time = 0f;
            lab.Run(3.5f, () =>
            {
                driver.Drive(CarLab.Dt, true, false, lab.time < 0.6f ? 1f : 0f, lab.time < 0.4f);
                worst = Mathf.Max(worst, Mathf.Abs(lab.car.SlipAngle));
            });
            return worst;
        }
    }
}
