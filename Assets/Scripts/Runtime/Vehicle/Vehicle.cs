using UnityEngine;

namespace ApexRacing
{
    // Физика машины. Подвеска, шины и трансмиссия считаются подшагами по 1 мс,
    // а в Rigidbody уходит средняя сила за шаг: так машина не дрожит ни на месте, ни на 250 км/ч.
    [RequireComponent(typeof(Rigidbody))]
    public partial class Vehicle : MonoBehaviour
    {
        private const int Substeps = 10;
        private const float RayStart = 0.35f;            // м запаса над колесом, чтобы луч не начался под дорогой
        private const float BumpStopRate = 180000f;      // Н/м
        private const float AirDensity = 1.2f;
        private const float AmbientTemperature = 25f;
        private const float AntiPitchHeight = 0.10f;     // м, часть переноса веса идёт через рычаги, а не пружины

        [SerializeField] private LayerMask roadLayers = ~0;

        // Управление. Его задаёт водитель: клавиатура, автопилот или тест.
        [System.NonSerialized] public float throttle;    // 0..1
        [System.NonSerialized] public float brake;       // 0..1
        [System.NonSerialized] public float handbrake;   // 0..1
        [System.NonSerialized] public float steer;       // градусы, плюс — вправо
        [System.NonSerialized] public bool nitro;
        [System.NonSerialized] public float helpTorque;  // Н·м вокруг вертикали: помощь водителю с клавиатурой
        [System.NonSerialized] public Vector3 helpForce; // Н, она же возвращает часть скорости, потерянной в повороте
        [System.NonSerialized] public float slipstream;  // 0..1: едем за чужой машиной, воздух уже разогнан

        public CarSpec Spec { get; private set; }
        public Powertrain Powertrain { get; private set; }
        public DriverAssists Assists { get; } = new DriverAssists();
        public AutoGearbox AutoGearbox { get; } = new AutoGearbox();
        public Wheel[] Wheels { get; private set; }
        public Rigidbody Body { get; private set; }

        public float ForwardSpeed { get; private set; }  // м/с
        public float SideSpeed { get; private set; }     // м/с, плюс — вправо
        public float SpeedKmh => Body.linearVelocity.magnitude * 3.6f;
        private const float ToeFlex = 0.28f; // доля угла увода на градус схождения
        public float SlipAngle => Mathf.Abs(ForwardSpeed) + Mathf.Abs(SideSpeed) < 1f
            ? 0f : Mathf.Atan2(SideSpeed, Mathf.Abs(ForwardSpeed)) * Mathf.Rad2Deg; // градусы, угол заноса
        public float YawRate { get; private set; }       // рад/с
        public Vector3 GForce { get; private set; }      // в координатах кузова, единицы g
        public int GroundedWheels { get; private set; }

        private readonly float[] wheelTorque = new float[4];
        private readonly float[] pitchMoment = new float[4];
        private readonly float[] rollMoment = new float[4];
        private readonly RaycastHit[] hits = new RaycastHit[8];
        private readonly Vector3[] forwardDirections = new Vector3[4];
        private readonly Vector3[] sideDirections = new Vector3[4];

        private void Awake()
        {
            if (Spec == null) Setup(CarLibrary.All[0].Stock);
        }

        // Собирает машину по параметрам. Можно вызывать повторно после изменения настроек.
        public void Setup(CarSpec spec)
        {
            Wheel[] oldWheels = Wheels;
            float raised = Spec == null ? 0f : MeanRideHeight(spec) - MeanRideHeight(Spec);
            Spec = spec;
            Body = GetComponent<Rigidbody>();
            BodySpec body = spec.body;

            Body.mass = body.mass;
            Body.linearDamping = 0f;
            Body.angularDamping = 0f;
            Body.maxAngularVelocity = 20f;
            Body.automaticCenterOfMass = false;
            Body.automaticInertiaTensor = false;
            Body.centerOfMass = new Vector3(0f, body.centerOfMassHeight, (body.frontWeight - 0.5f) * body.wheelbase);
            Body.inertiaTensorRotation = Quaternion.identity;
            Body.inertiaTensor = body.inertia;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Body.sleepThreshold = 0f;

            Powertrain oldPowertrain = Powertrain;
            Powertrain = new Powertrain(spec);
            if (oldPowertrain != null) Powertrain.ContinueFrom(oldPowertrain);
            Wheels = new[]
            {
                CreateWheel(spec.front, true, true), CreateWheel(spec.front, true, false),
                CreateWheel(spec.rear, false, true), CreateWheel(spec.rear, false, false)
            };
            AutoGearbox.Reset();
            Assists.Reset();
            Assists.Use(spec.assists);
            GForce = Vector3.zero;

            // Клиренс изменился: кузов поднимается, а колёса остаются на дороге.
            if (raised != 0f)
            {
                transform.position += transform.up * raised;
                Body.position = transform.position;
            }

            // Настройки поменяли на ходу: колёса продолжают катиться с той же скоростью.
            for (int i = 0; oldWheels != null && i < 4; i++)
            {
                Wheels[i].spinSpeed = oldWheels[i].spinSpeed * oldWheels[i].Radius / Wheels[i].Radius;
                Wheels[i].spinAngle = oldWheels[i].spinAngle;
                Wheels[i].steerAngle = oldWheels[i].steerAngle;
                TireSpec oldTire = oldWheels[i].axle.tire, newTire = Wheels[i].axle.tire;
                if (oldTire.compound != newTire.compound || oldTire.width != newTire.width) continue; // новая резина
                Wheels[i].temperature = oldWheels[i].temperature;
                Wheels[i].wear = oldWheels[i].wear;
            }
        }

        // Нагрев и износ шин: если в настройке всё вернули как было, шины остаются теми же.
        public Vector2[] TireState() => System.Array.ConvertAll(Wheels, w => new Vector2(w.temperature, w.wear));

        public void SetTireState(Vector2[] state)
        {
            for (int i = 0; i < Wheels.Length; i++) (Wheels[i].temperature, Wheels[i].wear) = (state[i].x, state[i].y);
        }

        private static float MeanRideHeight(CarSpec spec) => 0.5f * (spec.front.rideHeightOffset + spec.rear.rideHeightOffset);

        // Сколько g машина может держать в повороте на этой скорости, с учётом прижима воздуха.
        public float CorneringGrip(float speed) => gripBoost * CorneringGrip(Spec, speed);

        public static float CorneringGrip(CarSpec spec, float speed)
        {
            float downforce = 0.5f * AirDensity * speed * speed * (spec.aero.frontDownforceArea + spec.aero.rearDownforceArea);
            return Mathf.Min(spec.front.tire.gripLat, spec.rear.tire.gripLat) * (1f + downforce / (spec.body.mass * 9.81f));
        }

        // Ставит машину сразу едущей с нужной скоростью.
        public void PlaceRolling(Vector3 position, Quaternion rotation, float speed)
        {
            Place(position, rotation);
            Body.linearVelocity = rotation * Vector3.forward * speed;
            foreach (Wheel wheel in Wheels) wheel.spinSpeed = speed / wheel.Radius;
            Powertrain.StartRolling(speed);
        }

        // Призрачный заезд: машины проезжают друг сквозь друга, и колёса чужих крыш тоже не замечают.
        public static bool GhostRace { get; private set; }

        public static void MakeGhosts(System.Collections.Generic.IReadOnlyList<Vehicle> cars, bool on)
        {
            GhostRace = on;
            for (int i = 0; i < cars.Count; i++)
                for (int k = i + 1; k < cars.Count; k++)
                    foreach (Collider mine in cars[i].GetComponentsInChildren<Collider>(true))
                        foreach (Collider other in cars[k].GetComponentsInChildren<Collider>(true))
                            Physics.IgnoreCollision(mine, other, on);
        }

        private Wheel CreateWheel(AxleSpec axle, bool isFront, bool isLeft)
        {
            BodySpec body = Spec.body;
            float axleWeight = isFront ? body.frontWeight : 1f - body.frontWeight;
            float cornerLoad = body.mass * 9.81f * axleWeight * 0.5f;
            float staticCompression = cornerLoad / axle.springRate;
            float hubHeight = axle.tire.radius - axle.rideHeightOffset;
            return new Wheel
            {
                isFront = isFront,
                isLeft = isLeft,
                axle = axle,
                staticCompression = staticCompression,
                compression = staticCompression,
                travel = staticCompression + axle.bumpTravel,
                topLocal = new Vector3((isLeft ? -0.5f : 0.5f) * axle.track, hubHeight + axle.bumpTravel,
                    (isFront ? 0.5f : -0.5f) * body.wheelbase)
            };
        }

        // Ставит машину неподвижно в точку на дороге.
        public void Place(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
            Body.position = position;
            Body.rotation = rotation;
            Body.linearVelocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
            if (!Puppet && Visual != null) Visual.DiscHeat = 0f;      // на новом месте тормоза холодные
            Powertrain.Reset();
            AutoGearbox.Reset();
            Assists.Reset();
            slipstream = helpTorque = 0f;
            helpForce = Vector3.zero;
            ResetArcade();
            foreach (Wheel wheel in Wheels)
            {
                wheel.spinSpeed = wheel.slipLong = wheel.slipLat = 0f;
                wheel.compression = wheel.staticCompression;
                wheel.compressionSpeed = wheel.terrainSpeed = 0f;
                wheel.forceLong = wheel.forceLat = wheel.load = 0f;
                wheel.absFactor = 1f;
            }
        }

        // На старт заезда все выходят на одинаковой резине: тёплой и не изношенной.
        public void FreshTires()
        {
            foreach (Wheel wheel in Wheels)
            {
                wheel.temperature = 60f;
                wheel.wear = 0f;
            }
        }

        private void FixedUpdate()
        {
            if (!Puppet) Simulate(Time.fixedDeltaTime);
        }

        public void Simulate(float dt)
        {
            Vector3 right = transform.right;
            Vector3 up = transform.up;
            Vector3 forward = transform.forward;
            Vector3 center = Body.worldCenterOfMass;
            Vector3 velocity = Body.linearVelocity;
            Vector3 angular = Body.angularVelocity;
            Quaternion rotation = Body.rotation;
            Quaternion toLocal = Quaternion.Inverse(rotation);

            ForwardSpeed = Vector3.Dot(velocity, forward);
            SideSpeed = Vector3.Dot(velocity, right);
            YawRate = Vector3.Dot(angular, up);

            FindRoad(dt, up, right);
            StepArcade(dt);
            UpdateSteering();
            AutoGearbox.Step(dt, this);
            Assists.Step(dt, this);

            Powertrain.holdLaunchRpm = Assists.LaunchActive;
            Powertrain.nitroPressed = nitro;
            bool clutchPressed = handbrake > 0.3f || Assists.LaunchActive;

            Vector3 totalForce = Vector3.zero;
            Vector3 totalTorque = Vector3.zero;
            Vector3 gravity = Physics.gravity;
            float step = dt / Substeps;
            float inverseMass = 1f / Spec.body.mass;
            Vector3 inertia = Spec.body.inertia;

            for (int i = 0; i < 4; i++)
            {
                Wheel wheel = Wheels[i];
                if (!wheel.grounded) continue;
                Vector3 heading = Quaternion.AngleAxis(wheel.steerAngle, up) * forward;
                forwardDirections[i] = Vector3.ProjectOnPlane(heading, wheel.contactNormal).normalized;
                sideDirections[i] = Vector3.Cross(wheel.contactNormal, forwardDirections[i]);
            }

            for (int s = 0; s < Substeps; s++)
            {
                Vector3 force = Vector3.zero;
                Vector3 torque = Vector3.zero;

                AddAero(velocity, forward, up, center, ref force, ref torque);
                UpdateSuspension(step, up, velocity, angular, center);
                Powertrain.arcadePower = ArcadePower;
                Powertrain.Step(step, throttle, Assists.ThrottleFactor, clutchPressed, Wheels, wheelTorque);

                UpdateArmMoments(forward, right);
                for (int i = 0; i < 4; i++)
                    StepWheel(step, i, up, velocity, angular, center, ref force, ref torque);

                Powertrain.ApplyDifferentials(step, Wheels);
                foreach (Wheel wheel in Wheels) ApplyBrake(step, wheel);
                Powertrain.EnforceWelds(Wheels);

                totalForce += force;
                totalTorque += torque;

                // Копия движения кузова внутри шага: силы шин сразу реагируют на изменение скорости.
                velocity += (force * inverseMass + gravity) * step;
                Vector3 localTorque = toLocal * torque;
                angular += rotation * new Vector3(localTorque.x / inertia.x, localTorque.y / inertia.y, localTorque.z / inertia.z) * step;
            }

            totalForce /= Substeps;
            totalTorque /= Substeps;
            Body.AddForce(totalForce);
            Body.AddTorque(totalTorque);
            if (GroundedWheels > 1)
            {
                Body.AddForce(helpForce);
                Body.AddTorque(up * helpTorque);
            }
            GForce = Vector3.Lerp(GForce, toLocal * (totalForce + arcadeForceTotal) * (inverseMass / 9.81f), 1f - Mathf.Exp(-dt * 12f));

            foreach (Wheel wheel in Wheels)
            {
                wheel.spinAngle = Mathf.Repeat(wheel.spinAngle + wheel.spinSpeed * Mathf.Rad2Deg * dt, 360f);
                UpdateTireCondition(dt, wheel);
            }
        }

        // Внутреннее колесо поворачивает сильнее внешнего (геометрия Аккермана), плюс схождение.
        private void UpdateSteering()
        {
            float most = arcade ? MostTurn : Spec.steering.maxAngle, angle = Mathf.Clamp(steer, -most, most);
            // Рулевые тяги чуть упругие. При схождении шины доворачивают колёса туда, куда едет машина: спокойнее на прямой.
            // При расхождении — наоборот: нос острее отвечает на руль, но и сам рыскает.
            if (ForwardSpeed > 4f)
            {
                float travel = Mathf.Atan2(SideSpeed + YawRate * Spec.body.wheelbase * 0.5f, ForwardSpeed) * Mathf.Rad2Deg;
                float slip = Mathf.Clamp(travel - angle, -Spec.front.tire.peakSlipAngle, Spec.front.tire.peakSlipAngle);
                angle += slip * ToeFlex * Spec.front.toe;
            }
            float left = angle, right = angle;
            if (Mathf.Abs(angle) > 0.1f)
            {
                float turnRadius = Spec.body.wheelbase / Mathf.Tan(angle * Mathf.Deg2Rad);
                float halfTrack = Spec.front.track * 0.5f;
                float idealLeft = Mathf.Atan(Spec.body.wheelbase / (turnRadius + halfTrack)) * Mathf.Rad2Deg;
                float idealRight = Mathf.Atan(Spec.body.wheelbase / (turnRadius - halfTrack)) * Mathf.Rad2Deg;
                left = Mathf.Lerp(angle, idealLeft, Spec.steering.ackermann);
                right = Mathf.Lerp(angle, idealRight, Spec.steering.ackermann);
            }
            Wheels[0].steerAngle = left + Spec.front.toe;
            Wheels[1].steerAngle = right - Spec.front.toe;
            Wheels[2].steerAngle = Spec.rear.toe;
            Wheels[3].steerAngle = -Spec.rear.toe;
        }

        private void FindRoad(float dt, Vector3 up, Vector3 right)
        {
            PhysicsScene scene = gameObject.scene.GetPhysicsScene();
            GroundedWheels = 0;
            foreach (Wheel wheel in Wheels)
            {
                bool wasGrounded = wheel.grounded;
                Vector3 top = transform.TransformPoint(wheel.topLocal);
                float length = RayStart + wheel.travel + wheel.Radius;
                wheel.grounded = RaycastRoad(scene, top + up * RayStart, -up, length, out RaycastHit hit);

                if (!wheel.grounded)
                {
                    wheel.compression = Mathf.Max(0f, wheel.compression - 3f * dt); // пружина выпрямляется в воздухе
                    wheel.springForce = wheel.load = 0f;
                    continue;
                }

                GroundedWheels++;
                float compression = wheel.travel - (hit.distance - RayStart - wheel.Radius);
                // Разница с тем, что насчитали подшаги, — это неровность дороги.
                wheel.terrainSpeed = wasGrounded ? Mathf.Clamp((compression - wheel.compression) / dt, -3f, 3f) : 0f;
                wheel.compression = compression;
                wheel.contactPoint = hit.point;
                wheel.contactNormal = hit.normal;

                bool hasSurface = hit.collider.TryGetComponent(out Surface surface);
                wheel.surfaceGrip = hasSurface ? surface.grip : 1f;
                wheel.surfaceDrag = hasSurface ? surface.rollingDrag : 1f;

                UpdateCamber(wheel, up, right);
            }
        }

        private bool RaycastRoad(PhysicsScene scene, Vector3 origin, Vector3 direction, float length, out RaycastHit nearest)
        {
            int count = scene.Raycast(origin, direction, hits, length, roadLayers & ~GameOptions.PropMask, QueryTriggerInteraction.Ignore);
            nearest = default;
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (hits[i].rigidbody == Body || hits[i].distance >= best || GhostRace && hits[i].rigidbody != null && hits[i].rigidbody.TryGetComponent<Vehicle>(out _)) continue;
                best = hits[i].distance;
                nearest = hits[i];
            }
            return best < float.MaxValue;
        }

        private void UpdateCamber(Wheel wheel, Vector3 up, Vector3 right)
        {
            float side = wheel.isLeft ? 1f : -1f;
            Vector3 wheelRight = Quaternion.AngleAxis(wheel.steerAngle, up) * right;
            float roll = Mathf.Asin(Mathf.Clamp(Vector3.Dot(wheelRight, wheel.contactNormal), -1f, 1f)) * Mathf.Rad2Deg;
            float fromCaster = -side * wheel.axle.caster * Mathf.Sin(wheel.steerAngle * Mathf.Deg2Rad);
            wheel.camber = wheel.axle.camber
                           + wheel.axle.camberGain * (wheel.compression - wheel.staticCompression)
                           + side * roll + fromCaster;
        }

        private void UpdateSuspension(float step, Vector3 up, Vector3 velocity, Vector3 angular, Vector3 center)
        {
            foreach (Wheel wheel in Wheels)
            {
                if (!wheel.grounded) continue;
                Vector3 pointVelocity = velocity + Vector3.Cross(angular, wheel.contactPoint - center);
                float alignment = Mathf.Max(0.3f, Vector3.Dot(up, wheel.contactNormal));
                float bodySpeed = -Vector3.Dot(pointVelocity, wheel.contactNormal) / alignment;
                wheel.compression += bodySpeed * step;
                wheel.compressionSpeed = bodySpeed + wheel.terrainSpeed;
            }

            for (int axle = 0; axle < 2; axle++)
            {
                Wheel left = Wheels[axle * 2];
                Wheel right = Wheels[axle * 2 + 1];
                float leftTravel = left.grounded ? left.compression : 0f;
                float rightTravel = right.grounded ? right.compression : 0f;
                float bar = left.axle.antiRollBar * (leftTravel - rightTravel);
                left.springForce = SpringForce(left, bar);
                right.springForce = SpringForce(right, -bar);
            }
        }

        private static float SpringForce(Wheel wheel, float antiRollForce)
        {
            if (!wheel.grounded || wheel.compression <= 0f) return 0f;
            AxleSpec axle = wheel.axle;
            float force = axle.springRate * wheel.compression + antiRollForce;

            // Амортизатор: на резких ударах усилие растёт медленнее, иначе машину подбрасывает.
            const float knee = 0.15f;
            float speed = wheel.compressionSpeed;
            float rate = speed > 0f ? axle.bumpDamping : axle.reboundDamping;
            float size = Mathf.Abs(speed);
            float damping = rate * (Mathf.Min(size, knee) + Mathf.Max(0f, size - knee) * 0.5f);
            force += Mathf.Sign(speed) * damping;

            float overTravel = wheel.compression - wheel.travel;
            if (overTravel > 0f) force += overTravel * BumpStopRate;
            return Mathf.Max(0f, force);
        }

        // Моменты сил шин на рычагах подвески. Считаем до цикла по колёсам, чтобы все видели одно и то же состояние.
        private void UpdateArmMoments(Vector3 forward, Vector3 right)
        {
            for (int i = 0; i < 4; i++)
            {
                Wheel wheel = Wheels[i];
                pitchMoment[i] = rollMoment[i] = 0f;
                if (!wheel.grounded) continue;
                Vector3 moment = forwardDirections[i] * (wheel.forceLong * AntiPitchHeight)
                                 + sideDirections[i] * (wheel.forceLat * wheel.axle.rollCenterHeight);
                pitchMoment[i] = Vector3.Dot(moment, forward);
                rollMoment[i] = Vector3.Dot(moment, right);
            }
        }

        // Куда катится колесо с учётом руля.
        public Vector3 RollDirection(Wheel wheel)
        {
            Vector3 heading = Quaternion.AngleAxis(wheel.steerAngle, transform.up) * transform.forward;
            return Vector3.ProjectOnPlane(heading, wheel.contactNormal).normalized;
        }

        // С какой скоростью дорога бежит под колесом. В повороте у каждого колеса она своя.
        public float ContactSpeed(Wheel wheel)
        {
            Vector3 arm = wheel.contactPoint - Body.worldCenterOfMass;
            return Vector3.Dot(Body.linearVelocity + Vector3.Cross(Body.angularVelocity, arm), RollDirection(wheel));
        }

        private void StepWheel(float step, int index, Vector3 up, Vector3 velocity, Vector3 angular, Vector3 center,
            ref Vector3 force, ref Vector3 torque)
        {
            Wheel wheel = Wheels[index];
            TireSpec tire = wheel.axle.tire;
            float inertia = tire.inertia;

            if (!wheel.grounded)
            {
                wheel.spinSpeed += wheelTorque[index] / inertia * step;
                wheel.forceLong = wheel.forceLat = wheel.slip = wheel.slideSpeed = 0f;
                wheel.slipLong = wheel.slipLat = 0f;
                return;
            }

            // Часть веса в повороте и при разгоне передаётся через рычаги подвески, минуя пружины.
            float lateralTransfer = (rollMoment[index] + rollMoment[index ^ 1]) / wheel.axle.track;
            float longTransfer = (pitchMoment[0] + pitchMoment[1] + pitchMoment[2] + pitchMoment[3]) / (2f * Spec.body.wheelbase);
            wheel.load = Mathf.Max(0f, wheel.springForce
                                       + (wheel.isLeft ? lateralTransfer : -lateralTransfer)
                                       + (wheel.isFront ? -longTransfer : longTransfer));

            Vector3 forwardDirection = forwardDirections[index];
            Vector3 sideDirection = sideDirections[index];
            Vector3 pointVelocity = velocity + Vector3.Cross(angular, wheel.contactPoint - center);
            float speedLong = Vector3.Dot(pointVelocity, forwardDirection);
            float speedLat = Vector3.Dot(pointVelocity, sideDirection);
            float slideLong = wheel.spinSpeed * tire.radius - speedLong;

            // Шина набирает силу не сразу, а прокатившись на длину релаксации.
            // Та же формула работает и на месте: шина становится пружиной и держит машину на уклоне.
            float rolling = Mathf.Abs(speedLong);
            wheel.slipLong = (wheel.slipLong + step / tire.relaxLong * slideLong) / (1f + step / tire.relaxLong * rolling);
            wheel.slipLat = (wheel.slipLat - step / tire.relaxLat * speedLat) / (1f + step / tire.relaxLat * rolling);
            LimitSlip(wheel, tire, rolling);

            TireModel.Output result = TireModel.Evaluate(tire, new TireModel.Input
            {
                load = wheel.load,
                slipLong = wheel.slipLong,
                slipLat = wheel.slipLat * (1f - arcadePart),
                camber = wheel.camber,
                isLeft = wheel.isLeft,
                temperature = wheel.temperature,
                wear = wheel.wear,
                surfaceGrip = Firmness(wheel.surfaceGrip) * (wheelTorque[index] > 0f ? LaunchGrip : 1f)
            });

            // На малой скорости гасим раскачку шины-пружины.
            float calm = Mathf.Clamp01(1f - rolling / 3f);
            float forceLong = result.forceLong + slideLong * 1500f * calm;
            float forceLat = result.forceLat - speedLat * 4000f * calm;
            float usedLong = forceLong / Mathf.Max(1f, result.limitLong);
            float usedLat = forceLat / Mathf.Max(1f, result.limitLat);
            float used = Mathf.Sqrt(usedLong * usedLong + usedLat * usedLat);
            if (used > 1f)
            {
                forceLong /= used;
                forceLat /= used;
            }

            wheel.forceLong = forceLong;
            wheel.forceLat = forceLat;
            wheel.slip = result.slip;
            if (arcadePart > 0f)
            {
                wheel.forceLat = Mathf.Lerp(forceLat, arcadeForce[index], arcadePart);
                wheel.slip = Mathf.Sqrt(result.slip * result.slip + arcadeSlip[index] * arcadeSlip[index] * arcadePart);
                speedLat = Mathf.Lerp(speedLat, arcadeSlide[index], arcadePart);
            }
            wheel.slideSpeed = Mathf.Sqrt(slideLong * slideLong + speedLat * speedLat);

            wheel.spinSpeed += (wheelTorque[index] - forceLong * tire.radius) / inertia * step;

            // Сопротивление качению действует как слабый тормоз кузову.
            float rollingForce = -Mathf.Clamp(speedLong, -1f, 1f) * tire.rollingResistance * wheel.surfaceDrag * wheel.load;

            Vector3 groundForce = wheel.contactNormal * wheel.springForce;
            Vector3 longForce = forwardDirection * (forceLong * (1f - backPart) + rollingForce);
            Vector3 latForce = sideDirection * forceLat;
            Vector3 arm = wheel.contactPoint - center;
            force += groundForce + longForce + latForce;
            torque += Vector3.Cross(arm, groundForce)
                      + Vector3.Cross(arm + up * AntiPitchHeight, longForce)
                      + Vector3.Cross(arm + up * wheel.axle.rollCenterHeight, latForce);
        }

        // Не даёт шине «запомнить» огромное скольжение: иначе, остановившись после заноса, машина ползла бы назад.
        private static void LimitSlip(Wheel wheel, TireSpec tire, float rolling)
        {
            float normLong = wheel.slipLong / tire.peakSlipRatio;
            float normLat = wheel.slipLat / Mathf.Tan(tire.peakSlipAngle * Mathf.Deg2Rad);
            float slip = Mathf.Sqrt(normLong * normLong + normLat * normLat);
            float limit = Mathf.Lerp(1.2f, 12f, rolling / 5f);
            if (slip <= limit) return;
            wheel.slipLong *= limit / slip;
            wheel.slipLat *= limit / slip;
        }

        private void ApplyBrake(float step, Wheel wheel)
        {
            BrakeSpec brakes = Spec.brakes;
            float bias = wheel.isFront ? brakes.frontBias : 1f - brakes.frontBias;
            float torque = brake * brakes.maxTorque * bias * 0.5f * wheel.absFactor + Assists.WheelBrake(wheel);
            if (!wheel.isFront) torque += handbrake * brakes.handbrakeTorque * 0.5f;
            wheel.brakeTorque = torque;

            // Тормоз может остановить колесо, но не раскрутить его назад.
            wheel.spinSpeed = Mathf.MoveTowards(wheel.spinSpeed, 0f, torque / wheel.axle.tire.inertia * step);
        }

        private void AddAero(Vector3 velocity, Vector3 forward, Vector3 up, Vector3 center, ref Vector3 force, ref Vector3 torque)
        {
            AeroSpec aero = Spec.aero;
            float speed = velocity.magnitude;
            force -= velocity * (0.5f * AirDensity * aero.dragArea * (1f - 0.35f * slipstream) * speed);

            float along = Vector3.Dot(velocity, forward);
            float pressure = 0.5f * AirDensity * along * along;
            Vector3 frontForce = -up * (pressure * aero.frontDownforceArea);
            Vector3 rearForce = -up * (pressure * aero.rearDownforceArea);
            float half = Spec.body.wheelbase * 0.5f;
            Vector3 middle = center - forward * Body.centerOfMass.z;
            force += frontForce + rearForce;
            torque += Vector3.Cross(middle + forward * half - center, frontForce)
                      + Vector3.Cross(middle - forward * half - center, rearForce);
        }

        private static void UpdateTireCondition(float dt, Wheel wheel)
        {
            TireSpec tire = wheel.axle.tire;
            float force = Mathf.Sqrt(wheel.forceLong * wheel.forceLong + wheel.forceLat * wheel.forceLat);
            float slidePower = force * wheel.slideSpeed;
            float rolling = Mathf.Abs(wheel.spinSpeed * tire.radius);
            float rollPower = tire.rollingResistance * wheel.load * rolling;

            const float heatCapacity = 9000f; // Дж/°C, протектор
            float cooling = 0.008f + 0.0006f * rolling;
            wheel.temperature += ((0.5f * slidePower + rollPower) / heatCapacity
                                  - cooling * (wheel.temperature - AmbientTemperature)) * dt;
            wheel.wear = Mathf.Clamp01(wheel.wear + slidePower * dt / tire.wearEnergy);
        }
    }
}
