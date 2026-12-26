using System;
using UnityEngine;

namespace ApexRacing
{
    // Мощная машина на драге иногда задирает нос на старте. Отрыв от земли на полном ходу игрокам не выпадает (после версии 13.1):
    // машина кувыркалась и теряла заезд, пользователь счёл это поломкой. Он остался только для съёмки и проверок (Forced).
    public class DragStunt
    {
        public enum Kind { None, Wheelie, Flight }
        public enum Phase { Waiting, Rising, Falling, Flying }

        // Проверкам и съёмке: что будет на левой и правой дорожке. Пусто — по жребию.
        public static readonly Kind?[] Forced = new Kind?[2];

        private const float LiftOff = 14f;           // градусы: дальше нос уже не удержать
        private const float LiftTime = 0.55f;        // с: сколько воздух толкает машину вверх
        private const float TailGuard = 2f;          // градусы: глубже нос не опускается

        public Kind Plan { get; private set; }
        public Phase State { get; private set; }
        public float FlownFor { get; private set; }  // с после отрыва
        public bool Flown => State == Phase.Flying;
        public float Nose { get; private set; }      // градусы, насколько поднят нос
        public event Action<Phase> Changed;

        private readonly Vehicle car;
        private readonly float side, height, hold, flySpeed;
        private float target, held;

        public DragStunt(Vehicle car, int lane, bool flights)
        {
            this.car = car;
            side = lane == 0 ? -1f : 1f;
            Chances(car.Spec, out float wheelie, out float flight);
            float luck = UnityEngine.Random.value;
            Plan = Forced[lane] ?? (flights && luck < flight ? Kind.Flight : luck > 1f - wheelie ? Kind.Wheelie : Kind.None);
            float might = Might(car.Spec);
            height = Mathf.Lerp(5f, 11f, might) * UnityEngine.Random.Range(0.85f, 1.1f) ;
            hold = Mathf.Lerp(0.5f, 1.5f, might) * UnityEngine.Random.Range(0.8f, 1.2f);
            flySpeed = UnityEngine.Random.Range(40f, 50f);
        }

        // 0 — обычная дорожная машина, 1 — около 650 л.с. на тонну.
        private static float Might(CarSpec spec) => Mathf.InverseLerp(220f, 650f, spec.engine.PeakPower(out _) / (spec.body.mass * 0.001f));

        public static void Chances(CarSpec spec, out float wheelie, out float flight)
        {
            float might = Might(spec);
            wheelie = might <= 0f || spec.driveline.frontShare > 0.05f ? 0f : Mathf.Lerp(0.1f, 0.35f, might);     // полный привод нос не задирает: тянут и передние колёса
            flight = 0f;
        }

        // going — гонщик уже ушёл со старта и ещё не финишировал.
        public void Step(float dt, bool going)
        {
            Nose = Mathf.Asin(Mathf.Clamp(car.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            if (State == Phase.Flying)
            {
                Fly(dt);
                return;
            }
            KeepTailDown();
            float speed = car.ForwardSpeed;
            if (State == Phase.Waiting)
            {
                bool now = Plan == Kind.Wheelie ? speed > 2.5f && speed < 25f : Plan == Kind.Flight && speed > flySpeed;
                if (!going || !now || car.throttle < 0.6f) return;
                target = Mathf.Max(0f, Nose);
                held = 0f;
                Go(Phase.Rising);
            }
            if (State == Phase.Rising)
            {
                bool eased = car.throttle < 0.4f || !going;
                if (Plan == Kind.Wheelie)
                {
                    target = Mathf.MoveTowards(target, height, 24f * dt);
                    if (target >= height) held += dt;
                    if (eased || held > hold) Go(Phase.Falling);
                }
                else
                {
                    target += Mathf.Lerp(9f, 22f, target / LiftOff) * dt;
                    if (eased) Go(Phase.Falling);
                    else if (target >= LiftOff)
                    {
                        TakeOff();
                        return;
                    }
                }
            }
            else
            {
                target = Mathf.MoveTowards(target, 0f, 15f * dt);
                if (target <= 0f)
                {
                    Plan = Kind.None;
                    Go(Phase.Waiting);
                    return;
                }
            }
            HoldNose(dt);
        }

        // Защита: корма не должна подниматься, что бы ни толкнуло машину (стык, удар, торможение).
        private void KeepTailDown()
        {
            float dive = -Nose - TailGuard;                 // градусы сверх обычного клевка при торможении
            if (dive <= 0f) return;
            Rigidbody body = car.Body;
            Vector3 right = car.transform.right;
            float rising = -Vector3.Dot(body.angularVelocity, right);       // плюс — нос идёт вверх, корма вниз
            float wanted = Mathf.Min(dive * Mathf.Deg2Rad * 6f, 1.5f);
            if (rising < wanted) body.AddTorque(-right * ((wanted - rising) * 0.5f), ForceMode.VelocityChange);
        }

        private void Go(Phase phase)
        {
            State = phase;
            Changed?.Invoke(phase);
        }

        // Машина стоит на задних колёсах: держим её нос под нужным углом.
        private void HoldNose(float dt)
        {
            Rigidbody body = car.Body;
            Vector3 right = car.transform.right;
            float rate = -Vector3.Dot(body.angularVelocity, right);
            float wanted = Mathf.Clamp((target - Nose) * Mathf.Deg2Rad * 9f, -1.2f, 1.2f);
            float arm = car.Spec.body.wheelbase * 0.5f + body.centerOfMass.z;
            float weight = body.mass * 9.81f * arm / car.Spec.body.inertia.x * Mathf.Clamp01(target / 2f);
            body.AddTorque(-right * ((wanted - rate) * 0.4f + weight * dt), ForceMode.VelocityChange);
        }

        private void TakeOff()
        {
            Rigidbody body = car.Body;
            Transform my = car.transform;
            float Any(float from, float to) => UnityEngine.Random.Range(from, to) * (UnityEngine.Random.value < 0.5f ? -1f : 1f);
            Vector3 spin = -my.right * UnityEngine.Random.Range(2.6f, 3.4f) + my.forward * Any(0.3f, 0.9f) + my.up * Any(0.15f, 0.5f);
            body.AddTorque(spin - body.angularVelocity, ForceMode.VelocityChange);
            body.AddForce(Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(my.forward, Vector3.up).normalized) * (side * UnityEngine.Random.Range(1f, 3f)), ForceMode.VelocityChange);
            Go(Phase.Flying);
        }

        // Воздух под днищем подбрасывает машину, дальше она летит и кувыркается сама.
        private void Fly(float dt)
        {
            FlownFor += dt;
            car.arcade = car.nitro = false;
            car.throttle = car.steer = car.helpTorque = car.handbrake = 0f;
            car.helpForce = Vector3.zero;
            car.brake = FlownFor > 1f ? 1f : 0f;
            if (FlownFor < LiftTime) car.Body.AddForce(Vector3.up * (9.81f + 15f), ForceMode.Acceleration);
            if (car.GroundedWheels == 0) car.Body.AddForce(car.Body.linearVelocity * -0.1f, ForceMode.Acceleration);
        }
    }
}
