using UnityEngine;

namespace ApexRacing
{
    // Электронные помощники. Каждый можно выключить на ходу.
    public class DriverAssists
    {
        public bool abs = true;
        public bool tractionControl = true;
        public bool stability = true;
        public bool launchControl = true;

        public bool driverHolds;     // машину держит помощь с клавиатурой, тормозить колесо не нужно
        public bool startHelp = true; // не даём буксовать с места. Выключили — с места жжём резину даже с контролем тяги
        public bool guardLaunch;     // аркада: беречь колёса, хотя контроль тяги выключен конфигом
        public bool drifting;        // едем боком нарочно: буксовать можно

        public float ThrottleFactor { get; private set; } = 1f;
        public bool AbsActive { get; private set; }
        public bool TractionActive { get; private set; }
        public bool StabilityActive { get; private set; }
        public bool LaunchActive { get; private set; }

        // То, что выбирает игрок. Остальное меняется на ходу само.
        public (bool, bool, bool, bool) Choice
        {
            get => (abs, tractionControl, stability, startHelp);
            set => (abs, tractionControl, stability, startHelp) = value;
        }

        private const float AbsForesight = 0.02f; // с, насколько вперёд смотрит ABS
        private const float AbsRate = 18f;
        private float tractionLevel = 1f, tractionFactor = 1f;
        private float stabilityFactor = 1f;
        private float stabilityBrake;          // Н·м
        private bool brakeLeftSide;

        public void Reset()
        {
            ThrottleFactor = tractionFactor = tractionLevel = stabilityFactor = 1f;
            stabilityBrake = 0f;
            driverHolds = drifting = false;
            AbsActive = TractionActive = StabilityActive = LaunchActive = false;
        }

        public void Use(AssistSpec spec)
        {
            abs = spec.abs;
            tractionControl = spec.tractionControl;
            stability = spec.stability;
            launchControl = spec.launchControl;
        }

        public void Step(float dt, Vehicle vehicle)
        {
            StepAbs(dt, vehicle);
            StepTraction(dt, vehicle);
            StepStability(dt, vehicle);
            StepLaunch(vehicle);
            ThrottleFactor = Mathf.Min(tractionFactor, stabilityFactor);
        }

        // Газ и тормоз (или ручник) вместе на месте: мотор держит стартовые обороты. Отпустил тормоз — поехал.
        private void StepLaunch(Vehicle vehicle)
        {
            bool held = vehicle.handbrake > 0.3f || vehicle.brake > 0.3f;
            LaunchActive = launchControl && held && vehicle.throttle > 0.5f
                           && Mathf.Abs(vehicle.ForwardSpeed) < 1f && vehicle.Powertrain.Gear == 1;
        }

        public float WheelBrake(Wheel wheel) =>
            wheel.isFront && wheel.isLeft == brakeLeftSide ? stabilityBrake : 0f;

        // Отпускает тормоз на колесе, которое вот-вот заблокируется.
        private void StepAbs(float dt, Vehicle vehicle)
        {
            AbsActive = false;
            bool working = abs && vehicle.brake > 0.05f;
            foreach (Wheel wheel in vehicle.Wheels)
            {
                float speed = working && wheel.grounded ? vehicle.ContactSpeed(wheel) : 0f;
                if (Mathf.Abs(speed) < 1.5f) { wheel.absFactor = 1f; wheel.lastLocking = 0f; continue; }
                float locking = -Mathf.Sign(speed) * wheel.slipLong / wheel.axle.tire.peakSlipRatio;
                // Смотрим и на то, куда скольжение движется: иначе лёгкая машина успевает заблокировать колёса между шагами.
                float growing = (locking - wheel.lastLocking) / dt;
                wheel.lastLocking = locking;
                // Чем дальше от пика сцепления, тем быстрее меняем давление.
                float rate = Mathf.Clamp((0.95f - locking - growing * AbsForesight) * AbsRate, -AbsRate, AbsRate * 0.5f);
                wheel.absFactor = Mathf.Clamp(wheel.absFactor + rate * dt, 0.05f, 1f);
                AbsActive |= working && wheel.absFactor < 0.95f;
            }
        }

        // Убирает газ, когда ведущие колёса буксуют.
        private void StepTraction(float dt, Vehicle vehicle)
        {
            // В аркаде с места и на прямой колёса не жжём даже там, где конфиг просит скользить: боком едут по желанию, а не случайно.
            bool arcade = vehicle.arcade, guard = arcade && guardLaunch;
            bool starting = !startHelp && Mathf.Abs(vehicle.ForwardSpeed) < 14f;
            if (!tractionControl && !guard || drifting || starting)
            {
                tractionFactor = tractionLevel = 1f;
                TractionActive = false;
                return;
            }

            float spin = 0f, goal = arcade ? 0.82f : 1f;      // в аркаде чуть не доходим до визга
            float frontShare = vehicle.Spec.driveline.frontShare;
            float direction = vehicle.Powertrain.Gear < 0 ? -1f : 1f;
            foreach (Wheel wheel in vehicle.Wheels)
            {
                bool driven = wheel.isFront ? frontShare > 0f : frontShare < 1f;
                if (driven && wheel.grounded)
                {
                    // На малой скорости разрешаем небольшую пробуксовку в м/с, иначе с места не тронуться.
                    float roadSpeed = vehicle.ContactSpeed(wheel);
                    float allowed = Mathf.Max(0.9f, wheel.axle.tire.peakSlipRatio * Mathf.Abs(roadSpeed));
                    float slide = wheel.spinSpeed * wheel.Radius - roadSpeed;
                    float along = Mathf.Max(0f, direction * slide / allowed);
                    // В повороте шина уже занята удержанием, поэтому на разгон остаётся меньше.
                    float across = (arcade ? 0.25f : 0.9f) * wheel.slipLat / Mathf.Tan(wheel.axle.tire.peakSlipAngle * Mathf.Deg2Rad);
                    if (along > 0.1f) spin = Mathf.Max(spin, Mathf.Sqrt(along * along + across * across));
                }
            }

            // Держим лёгкую пробуксовку около пика сцепления: так разгон самый быстрый.
            // Запас мотора у всех разный, поэтому нужный уровень тяги находим на ходу.
            tractionLevel = Mathf.Clamp(tractionLevel + (goal - spin) * 7f * dt, 0.05f, 1f);
            float target = Mathf.Clamp(tractionLevel - (spin - goal + 0.05f) * 0.5f, 0.05f, 1f);
            tractionFactor = Mathf.Lerp(tractionFactor, target, 1f - Mathf.Exp(-dt * 30f));
            TractionActive = tractionFactor < 0.95f && vehicle.throttle > 0.05f;
        }

        // Сравнивает поворот машины с тем, что просит руль, и подтормаживает внешнее переднее колесо при заносе.
        private void StepStability(float dt, Vehicle vehicle)
        {
            float speed = vehicle.ForwardSpeed;
            float wantedBrake = 0f;
            float wantedThrottle = 1f;

            if (stability && !driverHolds && !drifting && speed > 6f && vehicle.handbrake < 0.1f && vehicle.GroundedWheels >= 3)
            {
                float maxAngle = vehicle.Spec.steering.maxAngle;
                float angle = Mathf.Clamp(vehicle.steer, -maxAngle, maxAngle) * Mathf.Deg2Rad;
                float wantedYaw = speed * Mathf.Tan(angle) / (vehicle.Spec.body.wheelbase * (1f + 0.0022f * speed * speed));
                float yawLimit = 0.95f * 9.81f * vehicle.CorneringGrip(speed) / speed;
                wantedYaw = Mathf.Clamp(wantedYaw, -yawLimit, yawLimit);

                float yaw = vehicle.YawRate;
                // Занос: машина крутится быстрее, чем просят, и уже едет боком.
                float excess = Mathf.Abs(yaw) - Mathf.Max(0f, wantedYaw * Mathf.Sign(yaw));
                bool sliding = Mathf.Abs(vehicle.SlipAngle) > 4f;
                if (sliding && excess > 0.12f)
                {
                    float strength = Mathf.Clamp01((excess - 0.12f) / 0.35f);
                    wantedBrake = strength * 1500f;
                    wantedThrottle = 1f - 0.8f * strength;
                    brakeLeftSide = yaw > 0f; // поворот вправо — внешнее колесо левое
                }
            }

            stabilityBrake = Mathf.MoveTowards(stabilityBrake, wantedBrake, 9000f * dt);
            if (stabilityBrake > 0f && !BrakeReducesSpin(vehicle)) stabilityBrake = 0f;
            stabilityFactor = Mathf.MoveTowards(stabilityFactor, wantedThrottle, 5f * dt);
            StabilityActive = stabilityBrake > 50f;
        }

        // При сильном контррулении тормоз на вывернутом колесе может закручивать машину ещё больше. Тогда он не нужен.
        private bool BrakeReducesSpin(Vehicle vehicle)
        {
            Wheel wheel = vehicle.Wheels[brakeLeftSide ? 0 : 1];
            if (!wheel.grounded) return false;
            Vector3 arm = wheel.contactPoint - vehicle.Body.worldCenterOfMass;
            Vector3 braking = -Mathf.Sign(vehicle.ContactSpeed(wheel)) * vehicle.RollDirection(wheel);
            return Vector3.Dot(Vector3.Cross(arm, braking), vehicle.transform.up) * vehicle.YawRate < 0f;
        }
    }
}
