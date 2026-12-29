using UnityEngine;
using UnityEngine.InputSystem;

namespace ApexRacing
{
    // Клавиатура знает только «нажато» и «не нажато». Поэтому клавиши просят не угол колёс, а то, что должна сделать машина:
    // в обычной езде — как круто поворачивать, в заносе — насколько боком ехать. Угол колёс для этого считается по шинам.
    // Приём взят из NitroRush, а физика под ним настоящая: если сцепления не хватило, машина всё равно уедет наружу.
    [RequireComponent(typeof(Vehicle))]
    public class KeyboardDriver : MonoBehaviour
    {
        // Обычная езда
        public float attackSlow = 0.13f, attackFast = 0.24f;   // с, за сколько руль набирает полный угол в городе и на 200 км/ч
        public float releaseTime = 0.1f;
        public float yawGain = 9f, yawLimit = 11f;               // насколько резко машина догоняет то, о чём просят
        public float nudge = 3.2f, nudgeSlide = 7f;           // рад/с², невидимая помощь повороту
        public float tailLead = 1.6f, follow = 0.5f;
        public float tail = 3f;                                 // градусы: корма слегка выезжает под газом
        public float keepSpeed = 0.55f, keepSpeedSlide = 0.6f;  // какую часть потерянной в повороте скорости возвращаем
        // Занос
        public float restAngle = 34f, deeper = 16f;             // градусы: без клавиш и сколько добавляет клавиша
        public float angleGain = 3.4f, slideYawGain = 9f;
        public float arcRest = 0.72f, arcKey = 0.5f, arcOther = 0.95f;           // g: как круто едем боком без клавиш и сколько добавляет клавиша
        public float arcHelp = 6f;                              // м/с², наибольшая помощь дуге
        public float targetSpeed = 150f;                         // градусов в секунду меняется желаемый угол
        public float wheelSpin = 7f;                            // м/с, пробуксовка, которую держит помощь в заносе

        private Vehicle vehicle;
        private float stick, course, courseRate, gasFeel, gasLimit = 1f, wantedAngle, calmTime, pushTime, otherTime;
        private bool reversing;
        private float driftSide;

        private CarVisual visual;
        private CarAudio horn;

        private void Awake()
        {
            vehicle = GetComponent<Vehicle>();
            visual = GetComponent<CarVisual>();
            horn = GetComponent<CarAudio>();
        }

        // Стоим на старте: машина на ручнике, газ можно держать заранее.
        public bool Held { get; set; }
        public bool NoSteer { get; set; }            // драг: машина едет только прямо
        public bool Pushing { get; private set; }    // газ нажат, а ручник и тормоз отпущены: водитель трогается
        public bool Drifting { get; private set; }

        // Заезд закончен: машина едет сама, клавиши её не трогают.
        private bool handsOff;
        public bool HandsOff
        {
            get => handsOff;
            set
            {
                if (handsOff == value) return;
                handsOff = value;
                ResetInput();
                if (value) vehicle.AutoGearbox.enabled = true;
                if (value && horn != null) horn.Hold(false);
            }
        }

        // Проверкам нужен тот же водитель без клавиатуры и без кадров игры.
        public void Attach(Vehicle car) => vehicle = car;

        private float Help => Mathf.Clamp01(vehicle.Spec.assists.counterSteer * GameOptions.SteeringHelp);

        public void Drive(float dt, bool gas, bool stop, float turn, bool pullHandbrake)
        {
            Pushing = gas && !stop && !pullHandbrake && !Held;
            UpdatePedals(dt, gas, stop && !Held, pullHandbrake || Held);
            vehicle.arcade = Arcade;
            if (FollowOptions) UseAssists(vehicle.Spec.assists, vehicle.Assists);
            vehicle.Assists.burnout = !vehicle.Assists.tractionControl;
            if (Arcade)
            {
                DriveArcade(dt, turn);
                return;
            }
            UpdateStick(dt, turn);
            float help = Held ? 0f : Help;
            WatchDrift(dt, gas, stop, pullHandbrake && !Held, help);
            Steer(dt, help);
            LimitGas(dt, help);
        }

        // Помощники: выбор в параметрах важнее того, что записано в настройке машины. Проверкам без игры это не нужно.
        public bool FollowOptions { get; set; }

        // Стенд может считать другую машину, пока игрок ещё в гараже.
        public static DriverAssists AssistsFor(CarSpec spec)
        {
            var assists = new DriverAssists();
            UseAssists(spec.assists, assists);
            return assists;
        }

        private static void UseAssists(AssistSpec own, DriverAssists now)
        {
            now.abs = Pick(GameOptions.AbsMode, own.abs);
            now.tractionControl = Pick(GameOptions.TractionMode, own.tractionControl);
            now.stability = Pick(GameOptions.StabilityMode, own.stability);
            now.startHelp = GameOptions.StartHelp;
            static bool Pick(int mode, bool own) => mode == 0 ? own : mode == 1;
        }

        // «Аркада»: клавиша просит поворот или угол заноса, остальное считает ArcadeTires.
        public bool Arcade { get; set; }

        // Аркада: завалилась набок или на крышу — сама переваливается на колёса.
        private float lying;
        private const float Wait = 0.5f;          // с покоя, прежде чем переворачивать
        private readonly RaycastHit[] under = new RaycastHit[8];

        // Лежит, а не летит: почти не движется и под ней в паре метров есть опора.
        private bool Lies(Rigidbody body)
        {
            if (body.linearVelocity.sqrMagnitude > 5f * 5f) return false;
            int count = gameObject.scene.GetPhysicsScene().Raycast(body.worldCenterOfMass, Vector3.down, under, 1.8f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (under[i].rigidbody != body) return true;
            return false;
        }

        private void StandUp(float dt)
        {
            Rigidbody body = vehicle.Body;
            Vector3 up = body.rotation * Vector3.up, ahead = body.rotation * Vector3.forward;
            float tilt = Vector3.Angle(up, Vector3.up);
            if (lying < 0f) { lying = Mathf.Min(0f, lying + dt); return; }
            // Начали поднимать — доводим почти до ровного, иначе она застывает на полпути.
            // Начать можно, только когда машина лежит спокойно: не летит, не катится и не крутится.
            bool calm = lying >= Wait || body.angularVelocity.sqrMagnitude < 1.5f * 1.5f;
            lying = tilt > (lying > Wait ? 12f : 38f) && vehicle.GroundedWheels < 3 && calm && Lies(body) ? lying + dt : 0f;
            if (lying < Wait) return;
            // Не вышло за три секунды — передышка, чтобы не дёргаться без конца.
            if (lying > Wait + 3f) { lying = -1.5f; return; }
            Vector3 axis = Vector3.Cross(up, Vector3.up);
            axis = axis.sqrMagnitude > 0.03f ? axis.normalized : ahead;
            // Ведём скоростью, а не силой: силу съедает трение кузова об асфальт, и машина застывает на ребре.
            Vector3 swing = Vector3.ProjectOnPlane(body.angularVelocity, Vector3.up);
            body.AddTorque(axis * Mathf.Min(tilt * Mathf.Deg2Rad * 4f, 2.8f) - swing, ForceMode.VelocityChange);
            if (tilt < 25f) return;
            // Чуть приподнимаем, чтобы было где повернуться, и отводим от стены, к которой прижало крышей.
            if (body.linearVelocity.y < 1f) body.AddForce(Vector3.up * (1f - body.linearVelocity.y), ForceMode.VelocityChange);
            Vector3 away = Vector3.ProjectOnPlane(-up, Vector3.up);
            if (tilt < 150f && Vector3.Dot(body.linearVelocity, away) < 2f) body.AddForce(away * 5f, ForceMode.Acceleration);
        }

        private void DriveArcade(float dt, float turn)
        {
            bool easing = Mathf.Abs(turn) < Mathf.Abs(stick) || turn * stick < 0f;
            stick = Mathf.MoveTowards(stick, turn, (easing ? 7f : 4.5f) * GameOptions.SteeringSpeed * dt);
            vehicle.arcadeStick = stick;
            // Конфиг для дрифта: дифференциал заварен. Или игрок сам выключил помощь в заносе.
            vehicle.arcadeLoose = !vehicle.Assists.stability && (vehicle.Spec.driveline.rearDiff.welded || vehicle.Spec.assists.stability);
            StandUp(dt);
            vehicle.helpTorque = 0f;
            vehicle.helpForce = Vector3.zero;
            Drifting = vehicle.ArcadeDrifting;
            wantedAngle = Angle;
            LimitGas(dt, 1f);
            vehicle.Assists.driverHolds = true;       // электронике подруливать не нужно
            vehicle.Assists.drifting = Drifting && vehicle.SlideWanted;
        }

        // Физика идёт 100 раз в секунду, водитель вместе с ней: управление не зависит от FPS.
        private void FixedUpdate()
        {
            if (Keyboard.current == null || handsOff) return;
            float turn = (Controls.Held(Act.Right) ? 1f : 0f) - (Controls.Held(Act.Left) ? 1f : 0f);
            if (NoSteer) turn = 0f;
            Drive(Time.fixedDeltaTime, Controls.Held(Act.Gas), Controls.Held(Act.Stop), turn, Controls.Held(Act.Handbrake));
            vehicle.nitro = Controls.Held(Act.Nitro);
        }

        private void Update()
        {
            if (Keyboard.current == null || handsOff || Time.timeScale == 0f) return;
            vehicle.AutoGearbox.enabled = !GameOptions.ManualGearbox;
            // Передачи с клавиш слушаем только на ручной коробке: её включают в настройках.
            if (GameOptions.ManualGearbox && Controls.Pressed(Act.ShiftUp)) ShiftManually(1);
            if (GameOptions.ManualGearbox && Controls.Pressed(Act.ShiftDown)) ShiftManually(-1);
            if (Controls.Pressed(Act.Headlights)) visual.ToggleLights();
            if (horn != null) horn.Hold(Controls.Held(Act.Horn));
        }

        // Ручная коробка: врезались или остановились на высокой передаче — сама возвращается на первую, как в Forza.
        private float recent;                        // м/с, быстрее всего за последние полсекунды
        private void DropToFirst(float dt)
        {
            float speed = vehicle.Body.linearVelocity.magnitude;
            recent = Mathf.Max(speed, recent - 12f * dt);
            bool stopped = speed < 1.5f, hit = speed < 5f && recent - speed > 4f;
            if (vehicle.Powertrain.Target > 1 && (stopped || hit)) vehicle.Powertrain.ShiftTo(1);
        }

        public void ShiftManually(int step)
        {
            vehicle.AutoGearbox.enabled = false;
            int gear = vehicle.Powertrain.Target + step;
            // Стоим: одно нажатие вниз — задняя, одно вверх — первая. Нейтраль и лишние передачи не перебираем.
            if (Mathf.Abs(vehicle.ForwardSpeed) < 2f) gear = step < 0 ? -1 : Mathf.Max(gear, 1);
            // Слишком низкая передача перекрутила бы мотор: коробка её не пускает.
            if (step < 0 && gear > 0)
            {
                CarSpec spec = vehicle.Spec;
                float share = spec.driveline.frontShare, wheels = vehicle.ForwardSpeed * (share / spec.front.tire.radius + (1f - share) / spec.rear.tire.radius);
                if (wheels * vehicle.Powertrain.TotalRatio(gear) * 30f / Mathf.PI > spec.engine.limiterRpm * 1.05f) return;
            }
            if (gear < 0 && vehicle.ForwardSpeed > 2f) return;     // заднюю на ходу не пускает блокировка, как в настоящей коробке
            vehicle.Powertrain.ShiftTo(gear);
        }

        private void UpdatePedals(float dt, bool gas, bool stop, bool pullHandbrake)
        {
            // С автоматом «назад» сначала тормозит, а после остановки включает заднюю.
            if (vehicle.AutoGearbox.enabled)
            {
                float speed = vehicle.ForwardSpeed;
                if (!reversing && stop && !gas && speed < 0.6f && !vehicle.Backward && Mathf.Abs(vehicle.SideSpeed) < 4f) reversing = true;
                else if (reversing && gas && speed > -0.6f) reversing = false;

                int gear = vehicle.Powertrain.Gear;
                if (reversing && gear != -1) vehicle.Powertrain.ShiftTo(-1);
                if (!reversing && gear < 1) vehicle.Powertrain.ShiftTo(1);
                if (reversing) (gas, stop) = (stop, gas);
            }
            else
            {
                reversing = false;
                DropToFirst(dt);
            }

            vehicle.throttle = Mathf.MoveTowards(vehicle.throttle, gas ? 1f : 0f, (gas ? 6f : 10f) * dt);
            vehicle.brake = Mathf.MoveTowards(vehicle.brake, stop ? 1f : 0f, (stop ? 6f : 12f) * dt);
            // Автомат держит машину на месте: на уклоне без клавиш она не катится.
            if (vehicle.AutoGearbox.enabled && !gas && !stop && vehicle.Body.linearVelocity.magnitude < 1.2f) pullHandbrake = true;
            vehicle.handbrake = Mathf.MoveTowards(vehicle.handbrake, pullHandbrake ? 1f : 0f, 10f * dt);
        }

        // Просьба игрока, −1..1. Набирается за десятую долю секунды: короткое нажатие — лёгкий доворот, долгое — полный.
        private void UpdateStick(float dt, float turn)
        {
            float fast = Mathf.Clamp01(vehicle.Body.linearVelocity.magnitude / 55f);
            float time = turn == 0f ? releaseTime : Mathf.Lerp(attackSlow, attackFast, fast);
            if (Drifting) time *= 1.5f / GameOptions.DriftSteering;
            if (turn * stick < 0f) time *= 0.6f;                   // перекладываем руль быстрее, чем набираем
            stick = Mathf.MoveTowards(stick, turn, dt * GameOptions.SteeringSpeed / time);
        }

        // Плюс — нос смотрит правее, чем едет машина.
        private float Angle => vehicle.ForwardSpeed > -1f ? -vehicle.SlipAngle : 0f;

        // Занос начинается ручником, а с выключенным контролем заноса — ещё и просто газом. Заканчивается, когда машина выпрямилась.
        private void WatchDrift(float dt, bool gas, bool stop, bool handbrake, float help)
        {
            float speed = vehicle.Body.linearVelocity.magnitude, angle = Angle;
            bool loose = !vehicle.Assists.stability;
            pushTime = loose && gas && Mathf.Abs(stick) > 0.9f && speed > 7f && speed < 40f ? pushTime + dt : 0f;
            gasFeel = Mathf.MoveTowards(gasFeel, gas ? 1f : stop ? 0.5f : handbrake ? 0.8f : 0f, dt * (gas ? 6f : 2.5f));

            if (!Drifting)
            {
                float side = 0f;
                if (handbrake && speed > 6f && Mathf.Abs(stick) > 0.25f) side = Mathf.Sign(stick);
                else if (loose && speed > 6f && gas && Mathf.Abs(angle) > 11f) side = Mathf.Sign(angle);
                else if (pushTime > 0.25f) side = Mathf.Sign(stick);
                if (side == 0f || help < 0.05f) return;
                Drifting = true;
                driftSide = side;
                wantedAngle = angle;
                calmTime = 0f;
            }

            if (angle * driftSide < -6f) driftSide = -driftSide;   // переложились на другую сторону
            float into = stick * driftSide;
            // На грунте боком едут только пока держат клавишу: отпустил — машина сама выпрямилась. На асфальте газ держит занос.
            float firm = 0f;
            foreach (Wheel wheel in vehicle.Wheels) firm += 0.25f * wheel.surfaceGrip;
            // То же и на асфальте, пока включён контроль заноса: боком долго едет только тот, кто его выключил или взял конфиг для дрифта.
            float hold = (firm < 0.8f || !loose) && Mathf.Abs(stick) < 0.15f ? 0.15f : 1f;
            float rest = restAngle * gasFeel * hold + (handbrake ? 6f : 0f);
            // Клавиша в поворот углубляет занос. Короткое нажатие в другую сторону лишь раскрывает дугу, а если держать — машина перекладывается.
            otherTime = into >= -0.4f ? 0f : Mathf.Abs(angle) < 25f || otherTime > 0f ? otherTime + dt : 0f;
            float swing = otherTime * GameOptions.DriftSteering > 0.18f ? rest + 32f : Mathf.Max(0f, rest - 14f);
            float goal = into >= 0f ? rest + into * deeper : rest + into * swing;
            float most = Mathf.Min(58f, vehicle.Spec.steering.maxAngle + 12f);
            wantedAngle = Mathf.MoveTowards(wantedAngle, driftSide * Mathf.Clamp(goal, -most, most), targetSpeed * (otherTime > 0f ? 1.5f : 1f) * GameOptions.DriftSteering * dt);

            bool straight = Mathf.Abs(angle) < 7f && Mathf.Abs(wantedAngle) < 10f;
            calmTime = straight ? calmTime + dt : 0f;
            if (calmTime > 0.15f || speed < 3f || vehicle.ForwardSpeed < -1f) Drifting = false;
        }

        private void Steer(float dt, float help)
        {
            CarSpec spec = vehicle.Spec;
            float forward = vehicle.ForwardSpeed, side = vehicle.SideSpeed, yaw = vehicle.YawRate;
            float speed = Mathf.Sqrt(forward * forward + side * side);
            float wheelbase = spec.body.wheelbase, most = spec.steering.maxAngle;
            float toFront = wheelbase * 0.5f - vehicle.Body.centerOfMass.z, toRear = wheelbase - toFront;
            float mass = spec.body.mass, inertia = spec.body.inertia.y;

            // Куда поворачивает само движение машины.
            Vector3 velocity = vehicle.Body.linearVelocity;
            float heading = Mathf.Atan2(velocity.x, velocity.z) * Mathf.Rad2Deg;
            float turning = speed > 3f ? Mathf.DeltaAngle(course, heading) * Mathf.Deg2Rad / dt : 0f;
            course = heading;
            courseRate = Mathf.Lerp(courseRate, Mathf.Clamp(turning, -3f, 3f), 1f - Mathf.Exp(-dt * 25f));

            // Самый крутой поворот на этой скорости: на месте его ограничивает выворот колёс, дальше — сцепление.
            float ground = 0f, frontLimit = 0f, rearForce = 0f, bleed = 0f, pull = 0f;
            foreach (Wheel wheel in vehicle.Wheels)
            {
                if (!wheel.grounded) continue;
                TireSpec tire = wheel.axle.tire;
                ground += 0.25f * wheel.surfaceGrip;
                if (wheel.isFront) frontLimit += wheel.load * tire.gripLat * wheel.surfaceGrip * TireModel.ConditionGrip(tire, wheel.load, wheel.temperature, wheel.wear);
                else rearForce += wheel.forceLat;
                Vector3 across = Vector3.Cross(wheel.contactNormal, vehicle.RollDirection(wheel));
                if (speed < 3f) continue;
                bleed -= Vector3.Dot(across * wheel.forceLat, velocity) / speed;
                pull += Vector3.Dot(across * wheel.forceLat + vehicle.RollDirection(wheel) * wheel.forceLong, Vector3.Cross(Vector3.up, velocity)) / speed;
            }
            float gripTurn = vehicle.CorneringGrip(speed) * Mathf.Max(0.2f, ground) * 9.81f / Mathf.Max(1f, speed);
            float lockTurn = Mathf.Max(1f, forward) * Mathf.Tan(most * Mathf.Deg2Rad) / wheelbase;
            float fullTurn = Mathf.Min(gripTurn, lockTurn);

            // Без помощи клавиша задаёт сам угол колёс.
            float plain = Mathf.Min(most, Mathf.Atan(wheelbase * fullTurn / Mathf.Max(1f, speed)) * Mathf.Rad2Deg + spec.front.tire.peakSlipAngle);
            float hands = stick * plain;
            vehicle.helpTorque = 0f;
            vehicle.helpForce = Vector3.zero;
            vehicle.Assists.driverHolds = false;
            float moving = Mathf.InverseLerp(3f, 8f, forward);
            if (help <= 0f || moving <= 0f || vehicle.GroundedWheels < 2)
            {
                vehicle.steer = Mathf.MoveTowards(vehicle.steer, hands, 400f * dt);
                return;
            }

            float angle = Angle, wantedYaw, gain;
            if (Drifting)
            {
                wantedYaw = courseRate + angleGain * Mathf.DeltaAngle(angle, wantedAngle) * Mathf.Deg2Rad;
                gain = slideYawGain;
            }
            else
            {
                // Чтобы задние шины держали поворот, корма должна чуть выйти наружу. Ставим её туда сразу, не дожидаясь,
                // пока она доедет сама: отсюда быстрый отклик. Под газом пускаем её ещё немного дальше.
                TireSpec rear = spec.rear.tire;
                float wantedTail = stick * (SlipFor(Mathf.Abs(stick) * 0.93f, rear) + tail * vehicle.throttle * Mathf.Abs(stick));
                float tailNow = angle + toRear * yaw / Mathf.Max(5f, speed) * Mathf.Rad2Deg;
                float lead = Mathf.Clamp(wantedTail - tailNow, -10f, 10f) * Mathf.Deg2Rad * angleGain * tailLead * Mathf.InverseLerp(6f, 16f, speed);
                wantedYaw = Mathf.Lerp(stick * fullTurn, courseRate, Mathf.InverseLerp(8f, 20f, speed) * follow) + lead;
                gain = yawGain;
            }
            float push = Mathf.Clamp(gain * (wantedYaw - yaw), -yawLimit, yawLimit);

            // Какую силу должны дать передние шины, чтобы машина повернулась так, и какой угол увода для этого нужен.
            float force = (inertia * push + toRear * rearForce) / toFront;
            TireSpec front = spec.front.tire;
            float share = Mathf.Clamp(force / Mathf.Max(500f, frontLimit), -0.985f, 0.985f);
            float travel = Mathf.Atan2(side + yaw * toFront, forward) * Mathf.Rad2Deg;
            float smart = travel + Mathf.Sign(share) * SlipFor(Mathf.Abs(share), front);

            float target = Mathf.Lerp(hands, smart, moving * help);
            vehicle.steer = Mathf.MoveTowards(vehicle.steer, Mathf.Clamp(target, -most, most), 420f * dt);

            // Невидимая рука: чуть доворачивает кузов и возвращает часть скорости, которую съели шины.
            float contact = moving * help * vehicle.GroundedWheels / 4f;
            float limit = (Drifting ? nudgeSlide : nudge) * contact;
            vehicle.helpTorque = Mathf.Clamp(push, -limit, limit) * inertia;
            if (vehicle.throttle > 0.3f && bleed > 0f && speed > 6f)
                vehicle.helpForce = velocity / speed * (Mathf.Min(bleed, mass * 6f) * (Drifting ? keepSpeedSlide : keepSpeed) * contact * vehicle.throttle);
            // Дуга заноса: клавиша в поворот затягивает её, обратная раскрывает. Одним углом траекторию почти не поменять.
            if (Drifting && speed > 5f)
            {
                float arc = (arcRest * Mathf.Clamp(angle / 18f, -1f, 1f) + (stick * angle < 0f ? arcOther : arcKey) * stick) * Mathf.Max(0.3f, ground) * 9.81f;
                float missing = Mathf.Clamp(arc - pull / mass, -arcHelp, arcHelp);
                vehicle.helpForce += Vector3.Cross(Vector3.up, velocity) / speed * (missing * mass * contact);
            }
            // Электроника не мешает, пока машину держит водитель.
            vehicle.Assists.driverHolds = help > 0.4f && (Drifting || Mathf.Abs(angle) < 14f);
            vehicle.Assists.drifting = Drifting;
        }

        // Угол увода, при котором шина даёт такую долю своей наибольшей силы.
        private static float SlipFor(float share, TireSpec tire)
        {
            float slip = Mathf.Tan(Mathf.Asin(share) / tire.slideShape) / Mathf.Tan(Mathf.PI / (2f * tire.slideShape));
            return Mathf.Atan(slip * Mathf.Tan(tire.peakSlipAngle * Mathf.Deg2Rad)) * Mathf.Rad2Deg;
        }

        // В заносе полный газ лишь жжёт резину: держим ровную пробуксовку, при которой машина тянет вперёд.
        private void LimitGas(float dt, float help)
        {
            if (!Drifting)
            {
                vehicle.Assists.drifting = false;
                gasLimit = Mathf.MoveTowards(gasLimit, 1f, dt * 4f);
            }
            else
            {
                float spin = 0f;
                int driven = 0;
                foreach (Wheel wheel in vehicle.Wheels)
                {
                    if (wheel.isFront || !wheel.grounded) continue;
                    spin += wheel.spinSpeed * wheel.Radius - vehicle.ContactSpeed(wheel);
                    driven++;
                }
                if (driven > 0) spin /= driven;
                float tooDeep = Mathf.Max(0f, Mathf.Abs(Angle) - Mathf.Abs(wantedAngle) - 6f);
                float change = (wheelSpin - spin) * 0.6f - tooDeep * 0.12f;
                gasLimit = Mathf.Clamp(gasLimit + change * dt, 1f - 0.75f * help, 1f);
            }
            vehicle.throttle = Mathf.Min(vehicle.throttle, gasLimit);
        }

        public void ResetInput()
        {
            gasLimit = 1f;
            stick = courseRate = gasFeel = wantedAngle = calmTime = pushTime = otherTime = 0f;
            Drifting = reversing = false;
            vehicle.nitro = false;
            vehicle.throttle = vehicle.brake = vehicle.handbrake = vehicle.steer = 0f;
            vehicle.helpTorque = 0f;
            vehicle.helpForce = Vector3.zero;
            vehicle.Assists.driverHolds = vehicle.Assists.drifting = false;
        }
    }
}
