using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ApexRacing
{
    // Результаты испытаний одной настройки. Ноль — ещё не измерено.
    public class CarReport
    {
        public float power, powerRpm, torque, mass, topSpeed;
        public float to100, quarterTime, quarterSpeed, brakeDistance, gripSlow, gripFast;
        public bool done;
    }

    // Невидимый полигон в отдельной физической сцене. Гоняет настоящую физику машины быстрее реального времени,
    // поэтому цифры на экране настройки те же, что получатся за рулём.
    public sealed class TestBench : IDisposable
    {
        private const float Dt = 0.01f;
        public readonly Vehicle car;
        private readonly PhysicsScene physics;
        private readonly GameObject road, body;
        private readonly PerformanceMeter meter;
        private static readonly Vector3 Start = new Vector3(0f, 0f, -5500f);

        public TestBench(Scene scene)
        {
            physics = scene.GetPhysicsScene();
            road = new GameObject("Bench road", typeof(BoxCollider));
            road.transform.position = new Vector3(0f, -0.5f, 0f);
            road.transform.localScale = new Vector3(3000f, 1f, 12000f);
            body = new GameObject("Bench car", typeof(Rigidbody));
            SceneManager.MoveGameObjectToScene(road, scene);
            SceneManager.MoveGameObjectToScene(body, scene);
            car = body.AddComponent<Vehicle>();
            car.enabled = false; // шагаем сами
            meter = body.AddComponent<PerformanceMeter>();
            meter.enabled = false;
        }

        public void Dispose()
        {
            if (Application.isPlaying) { Object.Destroy(road); Object.Destroy(body); }
            else { Object.DestroyImmediate(road); Object.DestroyImmediate(body); }
        }

        // Каждый yield — один шаг физики. Вызывающий сам решает, сколько шагов сделать за кадр.
        public IEnumerator Run(CarSpec spec, CarReport report)
        {
            report.power = spec.engine.PeakPower(out report.powerRpm);
            report.torque = spec.engine.PeakTorque();
            report.mass = spec.body.mass;
            report.topSpeed = TopSpeed(spec) * 3.6f;
            yield return null;

            IEnumerator[] tests = { Acceleration(spec, report), Braking(spec, report),
                Cornering(spec, 20f, g => report.gripSlow = g), Cornering(spec, 45f, g => report.gripFast = g) };
            foreach (IEnumerator test in tests)
                while (test.MoveNext()) yield return null;
            report.done = true;
        }

        public void Tick()
        {
            car.Simulate(Dt);
            physics.Simulate(Dt);
        }

        public void Prepare(CarSpec spec, float speed)
        {
            car.Setup(spec);
            car.Body.interpolation = RigidbodyInterpolation.None;
            car.throttle = car.brake = car.handbrake = car.steer = 0f;
            car.nitro = false;
            car.AutoGearbox.enabled = true;
            Vector3 position = Start + Vector3.up * 0.5f * (spec.front.rideHeightOffset + spec.rear.rideHeightOffset);
            if (speed > 0f) car.PlaceRolling(position, Quaternion.identity, speed);
            else car.Place(position, Quaternion.identity);
            foreach (Wheel wheel in car.Wheels) { wheel.temperature = 60f; wheel.wear = 0f; }
            Physics.SyncTransforms();
        }

        private IEnumerator Acceleration(CarSpec spec, CarReport report)
        {
            Prepare(spec, 0f);
            for (float t = 0f; t < 1.8f; t += Dt) // раскрутить турбину перед стартом
            {
                car.throttle = t > 0.4f ? 1f : 0f;
                car.handbrake = car.brake = 1f;
                Tick();
                // Мощная машина на полном газу ползёт сквозь тормоз. Держим её на линии, иначе замер начнётся с хода и не засчитается.
                Vector3 drift = car.Body.linearVelocity;
                car.Body.linearVelocity = new Vector3(0f, drift.y, 0f);
                yield return null;
            }
            car.handbrake = car.brake = 0f;
            car.throttle = 1f;
            car.nitro = true;
            meter.ClearResults();
            for (float t = 0f; t < 30f; t += Dt)
            {
                HoldStraight(spec);
                Tick();
                meter.Sample(Dt);
                report.to100 = meter.TimeTo100;
                report.quarterTime = meter.QuarterTime;
                report.quarterSpeed = meter.QuarterSpeed;
                if (meter.QuarterTime > 0f) break;
                yield return null;
            }
        }

        // Водитель на прямой: колёса смотрят туда, куда едет передняя ось, плюс поправка к курсу. Без него дрифтовый конфиг на скорости разворачивает.
        private void HoldStraight(CarSpec spec)
        {
            if (car.ForwardSpeed < 3f) { car.steer = 0f; return; }
            float heading = Mathf.DeltaAngle(0f, car.transform.eulerAngles.y);
            float travel = Mathf.Atan2(car.SideSpeed + car.YawRate * spec.body.wheelbase * 0.5f, car.ForwardSpeed) * Mathf.Rad2Deg;
            car.steer = Mathf.Clamp(travel - heading * 0.6f, -spec.steering.maxAngle, spec.steering.maxAngle);
        }

        private IEnumerator Braking(CarSpec spec, CarReport report)
        {
            Prepare(spec, 104f / 3.6f);
            for (float t = 0f; t < 0.4f; t += Dt) { Tick(); yield return null; }
            float start = 0f;
            for (float t = 0f; t < 10f; t += Dt)
            {
                car.brake = 1f;
                Tick();
                if (start == 0f && car.SpeedKmh <= 100f) start = car.transform.position.z;
                if (car.SpeedKmh < 0.5f)
                {
                    report.brakeDistance = car.transform.position.z - start;
                    break;
                }
                yield return null;
            }
        }

        // Плавно добавляем руль на постоянной скорости и запоминаем лучшую перегрузку, пока машина не сорвалась.
        private IEnumerator Cornering(CarSpec spec, float speed, Action<float> save)
        {
            // Коробка или мотор не дают ехать так быстро — мерить нечего.
            if (TopSpeed(spec) < speed + 1f) yield break;
            Prepare(spec, speed);
            car.Assists.stability = false;
            float best = 0f, sum = 0f;
            float needed = Mathf.Atan(spec.body.wheelbase * 9.81f * car.CorneringGrip(speed) / (speed * speed)) * Mathf.Rad2Deg;
            float lastAngle = needed + spec.front.tire.peakSlipAngle * 1.6f;
            const float duration = 9f;
            for (float t = 0f; t < duration + 1f; t += Dt)
            {
                car.steer = Mathf.Max(0f, t - 1f) / duration * lastAngle;
                float error = speed - car.ForwardSpeed;
                car.throttle = Mathf.Clamp01(0.2f + error * 0.5f);
                car.brake = Mathf.Clamp01(-error * 0.2f - 0.2f);
                Tick();
                if (t > 1f && Mathf.Abs(car.ForwardSpeed - speed) > 2f) break; // скорость уже не та
                sum = Mathf.Lerp(sum, Mathf.Abs(car.GForce.x), Dt * 5f); // короткие всплески не считаем
                best = Mathf.Max(best, sum);
                if (Mathf.Abs(car.SlipAngle) > 14f) break;
                yield return null;
            }
            save(best);
        }

        // Скорость, на которой тяга лучшей передачи сравнивается с сопротивлением.
        public static float TopSpeed(CarSpec spec)
        {
            float share = spec.driveline.frontShare;
            float radius = 1f / (share / spec.front.tire.radius + (1f - share) / spec.rear.tire.radius);
            float best = 0f;
            for (float v = 5f; v < 130f; v += 0.25f)
            {
                float air = 0.5f * 1.2f * v * v;
                float weight = spec.body.mass * 9.81f + air * (spec.aero.frontDownforceArea + spec.aero.rearDownforceArea);
                float rolling = 0.5f * (spec.front.tire.rollingResistance + spec.rear.tire.rollingResistance);
                float resistance = air * spec.aero.dragArea + weight * rolling;
                foreach (float ratio in spec.gearbox.forwardRatios)
                {
                    float total = ratio * spec.gearbox.finalDrive;
                    float rpm = v / radius * total * 30f / Mathf.PI;
                    if (rpm > spec.engine.limiterRpm || rpm < spec.engine.idleRpm) continue;
                    if (spec.engine.TorqueAt(rpm) * total * spec.gearbox.efficiency / radius >= resistance) best = v;
                }
            }
            return best;
        }
    }
}
