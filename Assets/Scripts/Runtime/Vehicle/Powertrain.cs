using UnityEngine;

namespace ApexRacing
{
    // Двигатель, турбина, сцепление, коробка и дифференциалы.
    // Колёса идут в порядке: переднее левое, переднее правое, заднее левое, заднее правое.
    public class Powertrain
    {
        private const float RpmToRad = Mathf.PI / 30f;
        private const float LimiterCutTime = 0.05f;
        private const float NitroMinRpm = 2500f;
        private const float NitroFullRpm = 3500f;   // ниже момент закиси больше не растёт, иначе порвёт мотор

        public float EngineSpeed { get; private set; }       // рад/с
        public float Rpm => EngineSpeed / RpmToRad;
        public float Boost { get; private set; }             // 0..1
        public float EngineTorque { get; private set; }      // Н·м
        public int Gear { get; private set; } = 1;           // −1 задняя, 0 нейтраль, 1.. вперёд
        public bool IsShifting => shiftTimer > 0f;
        public float ClutchEngagement { get; private set; }
        public float NitroLeft { get; private set; } = 1f;   // 0..1
        public bool NitroActive { get; private set; }

        public bool nitroPressed;
        public bool holdLaunchRpm;                           // launch control держит стартовые обороты

        private readonly CarSpec spec;
        private readonly float peakTorque;
        private float shiftTimer;
        private float engageTimer;
        private float limiterTimer;
        private float drivelineTorque;   // Н·м на входе в дифференциалы

        public Powertrain(CarSpec spec)
        {
            this.spec = spec;
            peakTorque = spec.engine.PeakTorque() + spec.nitro.power * 735.5f / (NitroFullRpm * RpmToRad);
            Reset();
        }

        public void Reset()
        {
            EngineSpeed = spec.engine.idleRpm * RpmToRad;
            NitroLeft = 1f;
            NitroActive = holdLaunchRpm = false;
            Boost = 0f;
            Gear = 1;
            shiftTimer = engageTimer = limiterTimer = 0f;
            drivelineTorque = 0f;
        }

        // Возврат на трассу посреди гонки баллон не заправляет.
        public void SetNitro(float left) => NitroLeft = Mathf.Clamp01(left);

        // Переносит обороты, наддув и передачу со старых настроек, если их поменяли на ходу.
        public void ContinueFrom(Powertrain old)
        {
            EngineSpeed = old.EngineSpeed;
            Boost = old.Boost;
            NitroLeft = old.NitroLeft;
            Gear = Mathf.Clamp(old.Gear, -1, spec.gearbox.forwardRatios.Length);
            engageTimer = 1f;
        }

        // Повтор: показываем записанное, ничего не считая.
        public void Show(float rpm, float boost, float torque, int gear, bool nitro)
        {
            EngineSpeed = rpm * RpmToRad;
            Boost = boost;
            EngineTorque = torque;
            Gear = gear;
            NitroActive = nitro;
        }

        // Машина уже едет: сразу ставит подходящую передачу и обороты. Нужно испытательному стенду.
        public void StartRolling(float speed)
        {
            float share = spec.driveline.frontShare;
            float wheelSpeed = speed * (share / spec.front.tire.radius + (1f - share) / spec.rear.tire.radius);
            int gear = 1;
            while (gear < spec.gearbox.forwardRatios.Length
                   && wheelSpeed * TotalRatio(gear) > spec.engine.limiterRpm * 0.75f * RpmToRad) gear++;
            Gear = gear;
            EngineSpeed = Mathf.Max(wheelSpeed * TotalRatio(gear), spec.engine.idleRpm * RpmToRad);
            shiftTimer = 0f;
            engageTimer = 1f;
        }

        public float TotalRatio(int gear)
        {
            if (gear == 0) return 0f;
            float ratio = gear < 0 ? -spec.gearbox.reverseRatio : spec.gearbox.forwardRatios[gear - 1];
            return ratio * spec.gearbox.finalDrive;
        }

        public float arcadePower = 1f;                               // в аркаде мотор тянет чуть сильнее настоящего

        private const int NoGear = int.MinValue;
        private int waiting = NoGear;
        public int Target => waiting == NoGear ? Gear : waiting;     // передача, которая будет включена в итоге

        public void ShiftTo(int gear)
        {
            gear = Mathf.Clamp(gear, -1, spec.gearbox.forwardRatios.Length);
            waiting = IsShifting && gear != Gear ? gear : NoGear;      // нажали во время переключения: выполним сразу после него
            if (gear == Gear || IsShifting) return;
            Gear = gear;
            shiftTimer = spec.gearbox.shiftTime;
            engageTimer = 0f;
        }

        // Один короткий подшаг. Возвращает момент на каждом колесе.
        public void Step(float dt, float throttle, float assistFactor, bool clutchPressed, Wheel[] wheels, float[] wheelTorque)
        {
            float ratio = TotalRatio(Gear);
            float frontShare = spec.driveline.frontShare;
            float rearShare = 1f - frontShare;
            float frontSpeed = 0.5f * (wheels[0].spinSpeed + wheels[1].spinSpeed);
            float rearSpeed = 0.5f * (wheels[2].spinSpeed + wheels[3].spinSpeed);
            float gearboxSpeed = ratio * (frontShare * frontSpeed + rearShare * rearSpeed);

            // Назад быстрее 60 км/ч не едем: у гиперкара первая передача длинная, и задняя вышла бы такой же.
            if (Gear < 0) throttle *= Mathf.InverseLerp(62f, 52f, Mathf.Abs(rearSpeed) * spec.rear.tire.radius * 3.6f);

            if (!IsShifting && waiting != NoGear) ShiftTo(waiting);
            bool shifting = IsShifting;
            if (shifting)
            {
                shiftTimer -= dt;
                // На переключении вниз водитель подгазовывает, вверх — сбрасывает газ.
                throttle = EngineSpeed < gearboxSpeed ? 0.7f : 0f;
            }
            else
            {
                engageTimer += dt;
                throttle *= Mathf.Clamp01(0.3f + engageTimer / 0.18f); // газ возвращается вместе со сцеплением
            }

            StepEngineTorque(dt, throttle, shifting ? 1f : assistFactor, !shifting && !clutchPressed && Gear > 0);

            EngineSpeed += EngineTorque / spec.engine.inertia * dt;

            // Сцепление старается уравнять обороты двигателя и коробки, но не сильнее своего предела.
            // Потери в трансмиссии уменьшают момент, который идёт от двигателя к колёсам.
            float difference = EngineSpeed - gearboxSpeed;
            float efficiency = difference * gearboxSpeed >= 0f ? spec.gearbox.efficiency : 1f;
            float clutchTorque = 0f;
            float fullCapacity = spec.gearbox.clutchCapacity * peakTorque;
            float capacity = shifting || clutchPressed || Gear == 0 ? 0f : ClutchCapacity(throttle, gearboxSpeed / RpmToRad, fullCapacity);
            ClutchEngagement = fullCapacity > 0f ? capacity / fullCapacity : 0f;
            if (capacity > 0f)
            {
                float inverseWheels = ratio * ratio * (
                    frontShare * frontShare / (2f * spec.front.tire.inertia) +
                    rearShare * rearShare / (2f * spec.rear.tire.inertia));
                float needed = difference / (dt * (1f / spec.engine.inertia + efficiency * inverseWheels));
                clutchTorque = Mathf.Clamp(needed, -capacity, capacity);
                EngineSpeed -= clutchTorque / spec.engine.inertia * dt;
            }
            // Автоматическое сцепление не даёт мотору заглохнуть.
            EngineSpeed = Mathf.Max(EngineSpeed, spec.engine.idleRpm * RpmToRad * 0.5f);

            float output = clutchTorque * ratio * efficiency;
            if (Gear > 0 && output > 0f) output *= arcadePower;
            drivelineTorque = output;
            wheelTorque[0] = wheelTorque[1] = output * frontShare * 0.5f;
            wheelTorque[2] = wheelTorque[3] = output * rearShare * 0.5f;
        }

        // Автоматическое сцепление. На трогании пробуксовывает ровно настолько, чтобы мотор держал рабочие обороты,
        // а когда коробка их догнала — замыкается полностью.
        private float ClutchCapacity(float throttle, float gearboxRpm, float fullCapacity)
        {
            float engage = Mathf.Clamp01(engageTimer / 0.18f);
            engage *= engage;
            // Высокие обороты держим только на первой и задней: остальные передачи включаются уже на ходу.
            bool launching = Mathf.Abs(Gear) == 1;
            float idleHold = spec.engine.idleRpm * 1.25f;
            float holdRpm = launching ? Mathf.Lerp(idleHold, spec.gearbox.launchRpm, throttle) : idleHold;
            float slipping = Mathf.Clamp(EngineTorque + (Rpm - holdRpm) * 0.35f, 0f, fullCapacity);
            float locked = Mathf.InverseLerp(holdRpm * 0.6f, holdRpm, gearboxRpm);
            return Mathf.Lerp(slipping, fullCapacity, locked * locked) * engage;
        }

        // Блокировки дифференциалов: притормаживают быстрое колесо и подкручивают медленное.
        public void ApplyDifferentials(float dt, Wheel[] wheels)
        {
            DrivelineSpec driveline = spec.driveline;
            if (driveline.frontShare > 0f)
                LockAxle(dt, wheels[0], wheels[1], driveline.frontDiff, drivelineTorque * driveline.frontShare);
            if (driveline.frontShare < 1f)
                LockAxle(dt, wheels[2], wheels[3], driveline.rearDiff, drivelineTorque * (1f - driveline.frontShare));

            if (driveline.frontShare > 0f && driveline.frontShare < 1f && driveline.centerLock > 0f)
            {
                float frontSpeed = 0.5f * (wheels[0].spinSpeed + wheels[1].spinSpeed);
                float rearSpeed = 0.5f * (wheels[2].spinSpeed + wheels[3].spinSpeed);
                float frontInertia = 2f * spec.front.tire.inertia;
                float rearInertia = 2f * spec.rear.tire.inertia;
                float limit = driveline.centerLock * dt;
                float impulse = Mathf.Clamp((frontSpeed - rearSpeed) / (1f / frontInertia + 1f / rearInertia), -limit, limit);
                wheels[0].spinSpeed -= impulse / frontInertia;
                wheels[1].spinSpeed -= impulse / frontInertia;
                wheels[2].spinSpeed += impulse / rearInertia;
                wheels[3].spinSpeed += impulse / rearInertia;
            }
        }

        // Независимые тормоза разводят скорости колёс, а заваренный дифференциал этого не позволяет.
        public void EnforceWelds(Wheel[] wheels)
        {
            DrivelineSpec driveline = spec.driveline;
            if (driveline.frontShare > 0f && driveline.frontDiff.welded) Equalize(wheels[0], wheels[1]);
            if (driveline.frontShare < 1f && driveline.rearDiff.welded) Equalize(wheels[2], wheels[3]);
        }

        private static void Equalize(Wheel left, Wheel right) =>
            left.spinSpeed = right.spinSpeed = 0.5f * (left.spinSpeed + right.spinSpeed);

        private void StepEngineTorque(float dt, float throttle, float assistFactor, bool inGear)
        {
            EngineSpec engine = spec.engine;
            float rpm = Rpm;

            if (rpm > engine.limiterRpm) limiterTimer = LimiterCutTime;
            // Launch control режет искру раньше отсечки, турбина при этом раскручивается.
            if (holdLaunchRpm) assistFactor *= Mathf.Clamp01((spec.gearbox.launchRpm - rpm) / 250f);
            limiterTimer -= dt;
            if (limiterTimer > 0f) throttle = 0f;

            // Холостой ход поддерживается сам.
            float idleThrottle = Mathf.Clamp((engine.idleRpm - rpm) / 250f, 0f, 0.5f);
            throttle = Mathf.Max(throttle, idleThrottle);

            float lag = Mathf.Lerp(engine.turboLagLow, engine.turboLagHigh, rpm / 4500f);
            if (throttle < Boost) lag = 0.8f; // турбина тормозит медленнее, чем раскручивается
            Boost += (throttle - Boost) * Mathf.Clamp01(dt / lag);

            float friction = engine.frictionBase + engine.frictionPerRpm * rpm;
            float full = engine.TorqueAt(rpm) * (1f - engine.TurboPart * (1f - Boost));
            // Помощники срезают момент зажиганием, наддув при этом не теряется. Холостой ход они не трогают.
            EngineTorque = Mathf.Max(throttle * assistFactor, idleThrottle) * (full + friction) - friction;

            NitroActive = nitroPressed && inGear && !holdLaunchRpm && spec.nitro.power > 0f && NitroLeft > 0f
                          && throttle > 0.9f && rpm > NitroMinRpm;
            if (!NitroActive) return;
            EngineTorque += spec.nitro.power * 735.5f / (Mathf.Max(rpm, NitroFullRpm) * RpmToRad) * assistFactor;
            NitroLeft = Mathf.Max(0f, NitroLeft - dt / spec.nitro.seconds);
        }

        private void LockAxle(float dt, Wheel left, Wheel right, DifferentialSpec diff, float inputTorque)
        {
            // Момент того же знака, что и вращение колёс, — это разгон.
            float direction = inputTorque * (left.spinSpeed + right.spinSpeed);
            float ramp = direction >= 0f ? diff.accelLock : diff.decelLock;
            // В аркаде вывешенное колесо не раскручивается вхолостую: разницу скоростей гасит вязкая муфта.
            float sticky = arcadePower > 1f ? 140f * Mathf.Max(0f, Mathf.Abs(left.spinSpeed - right.spinSpeed) - 6f) : 0f;
            float limit = diff.welded ? float.MaxValue : (diff.preload + sticky + ramp * Mathf.Abs(inputTorque)) * dt;

            float inertia = left.axle.tire.inertia;
            float impulse = Mathf.Clamp((left.spinSpeed - right.spinSpeed) * inertia * 0.5f, -limit, limit);
            left.spinSpeed -= impulse / inertia;
            right.spinSpeed += impulse / inertia;
        }
    }
}
