using UnityEngine;

namespace ApexRacing
{
    // Аркадный режим. Боковые силы считаются не по каждой шине, а по осям, как в NitroRush: руль отзывается сразу,
    // занос начинается, когда зад отпускает ручник, газ или бросок тормозом, и держится на газу.
    // Мотор, коробка, подвеска и тормоза остаются настоящими.
    public partial class Vehicle
    {
        [System.NonSerialized] public bool arcade;           // включает водитель каждый шаг
        [System.NonSerialized] public float arcadeStick;     // −1..1, что просит игрок
        [System.NonSerialized] public bool arcadeLoose;      // конфиг для заноса: газ сам срывает зад и держит угол
        [System.NonSerialized] public float gripBoost = 1f;  // в аркаде цепче все, и соперники тоже

        public bool ArcadeDrifting { get; private set; }
        public bool SlideWanted => asked || arcadeLoose;     // боком поехали нарочно, а не сорвались на старте
        public float RearLoose { get; private set; }         // 0..1, насколько отпустила задняя ось
        public bool Backward { get; private set; }           // боком дальше 80°: машина летит почти кормой вперёд
        // Угол между носом и движением без знака, 0..180. SlipAngle кормой вперёд снова уменьшается, а этот — нет.
        public float TrueAngle => Mathf.Abs(ForwardSpeed) + Mathf.Abs(SideSpeed) < 1f ? 0f : Mathf.Atan2(Mathf.Abs(SideSpeed), ForwardSpeed) * Mathf.Rad2Deg;

        public const float ArcadeSideGrip = 1.5f;            // во сколько раз ось держит лучше настоящей
        private float alphaFront, alphaRear, wheelTurn, lastCourse, courseTurn, longAccel;
        private float handbrakeTime, flickTime, flickSide, driftCalm;
        private bool handbrakeWas, asked;                    // asked — игрок сам попросил занос
        private Vector3 arcadeForceTotal;
        private float backSide, backTime, backPart;          // куда развёрнут нос, сколько летим кормой вперёд, 0..1 вместо сил шин
        private Vector3 lastVelocity, driftVelocity;
        private float driftPush, driftHelp;                  // м/с²: сколько машина набирает сама и сколько добавляем
        private float arcadePart;                            // 0 на малой скорости: там честная модель держит машину на месте

        // Насколько покрытие слабее асфальта. В аркаде грунт скользкий, но послушный.
        public float Firmness(float surface) => Firmness(surface, gripBoost);
        public static float Firmness(float surface, float boost) => boost > 1f ? boost * Mathf.Lerp(1f, surface, 0.55f) : surface;

        // С места в аркаде шины держат лучше, а мотор тянет сильнее: старт бодрый и без пробуксовки. Соперникам то же самое.
        // Помощь на старте выключили — колёса срываются с места, и газ приходится дозировать.
        public float LaunchGrip => !Assists.startHelp || Assists.burnout ? Mathf.Lerp(0.82f, 1f, Mathf.Abs(ForwardSpeed) / 24f) : gripBoost > 1f ? Mathf.Lerp(1.4f, 1f, Mathf.Abs(ForwardSpeed) / 28f) : 1f;
        public float ArcadePower => gripBoost > 1f ? Mathf.Lerp(1.3f, 1.12f, Mathf.Abs(ForwardSpeed) / 35f) : 1f;

        // Наибольший угол колёс в аркаде: в заносе они выворачиваются дальше обычного, как на настоящей дрифт-машине.
        // Если машину боком не ставили (рывок с места, снос), прибавка меньше: лишний угол только раскачивает корму.
        private float MostTurn => asked || arcadeLoose ? Mathf.Min(78f, Spec.steering.maxAngle + 16f) : Mathf.Min(70f, Spec.steering.maxAngle + 10f);

        private void ResetArcade()
        {
            alphaFront = alphaRear = wheelTurn = courseTurn = longAccel = handbrakeTime = flickTime = driftCalm = RearLoose = 0f;
            ArcadeDrifting = handbrakeWas = asked = Backward = false;
            backTime = backPart = 0f;
            lastVelocity = Vector3.zero;
            arcadePart = 0f;
        }

        // Кривая шины: растёт до пика, дальше немного падает.
        private static float Curve(float alpha, float peak, float shape) => Mathf.Sin(shape * Mathf.Atan(1.73f / peak * alpha));
        private static float CurveBack(float share, float peak, float shape) => Mathf.Tan(Mathf.Asin(Mathf.Clamp(share, -1f, 1f)) / shape) * peak / 1.73f;

        private static float Ease(float x, float from, float to)
        {
            float t = Mathf.Clamp01((x - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        private void StepArcade(float dt)
        {
            Vector3 velocity = Body.linearVelocity;
            float speed = velocity.magnitude, forward = ForwardSpeed, side = SideSpeed, yaw = YawRate;
            float run = Mathf.Abs(forward);
            arcadeForceTotal = Vector3.zero;
            arcadePart = Mathf.MoveTowards(arcadePart, arcade ? Ease(speed, 1.5f, 5f) * (forward > -2f || Backward ? 1f : 0f) : 0f, 8f * dt);

            // Куда поворачивает само движение машины.
            float course = Mathf.Atan2(velocity.x, velocity.z) * Mathf.Rad2Deg;
            float turning = speed > 3f ? Mathf.DeltaAngle(lastCourse, course) * Mathf.Deg2Rad / dt : 0f;
            courseTurn = Mathf.Lerp(courseTurn, Mathf.Clamp(turning, -3f, 3f), 1f - Mathf.Exp(-dt * 25f));
            lastCourse = course;
            float push = Vector3.Dot((velocity - lastVelocity) / dt, transform.forward);
            lastVelocity = velocity;
            longAccel = Mathf.Lerp(longAccel, Mathf.Clamp(push, -14f, 14f), 1f - Mathf.Exp(-dt / 0.12f));

            if (!arcade || GroundedWheels == 0)
            {
                if (!arcade) ArcadeDrifting = Backward = false;
                backPart = 0f;
                wheelTurn = Mathf.MoveTowards(wheelTurn, arcade ? arcadeStick * 0.2f : 0f, 3f * dt);
                if (arcade) steer = wheelTurn * Mathf.Rad2Deg;
                return;
            }

            float mass = Spec.body.mass, inertia = Spec.body.inertia.y, wheelbase = Spec.body.wheelbase;
            float toFront = wheelbase * 0.5f - Body.centerOfMass.z, toRear = wheelbase - toFront;
            float ground = GroundedWheels / 4f, firm = 0f, wet = 0f;
            foreach (Wheel wheel in Wheels)
            {
                if (!wheel.grounded) continue;
                firm += Firmness(wheel.surfaceGrip) / GroundedWheels;
                wet += wheel.surfaceGrip / GroundedWheels;
            }
            bool dirt = wet < 0.85f;
            bool loose = arcadeLoose && !dirt;
            float slip = SlipAngle, absSlip = Mathf.Abs(slip), stick = arcadeStick;
            bool gas = throttle > 0.25f, hand = handbrake > 0.3f, feint = brake > 0.3f && loose && Mathf.Abs(stick) > 0.4f && run > 16f;

            WatchBackward(dt, speed, stick, hand, loose);
            backPart = Mathf.MoveTowards(backPart, Backward ? 1f : 0f, 8f * dt);
            if (Backward)
            {
                SlideBackward(dt, velocity, speed, stick, hand, firm);
                return;
            }

            // --- Насколько отпустила задняя ось ---
            float letGo = 0f;
            if (hand && run > 6f) letGo = 1f;
            if (feint) letGo = Mathf.Max(letGo, 0.6f);
            if (loose && throttle > 0.6f && Mathf.Abs(stick) > 0.65f && run > 12f && absSlip > 6f) letGo = Mathf.Max(letGo, 0.55f);
            // Едем боком: газ держит занос. Без конфига для дрифта — только пока игрок держит клавишу в поворот.
            float into = slip == 0f ? 0f : -Mathf.Sign(slip) * stick;
            // Сама машина боком не уходит: занос начинает ручник, а в конфиге для дрифта ещё газ и бросок тормозом.
            if (letGo > 0f) asked = true;
            else if (absSlip < 6f && RearLoose < 0.2f) asked = false;
            if (asked && absSlip > 11f && gas && run > 9f && (loose || into > 0.3f)) letGo = Mathf.Max(letGo, 0.7f);
            RearLoose = Mathf.MoveTowards(RearLoose, letGo, (letGo > RearLoose ? 9f : loose ? 1.2f : 2.6f) * dt);

            // --- Вес на осях ---
            float shift = mass * longAccel * (longAccel > 0f ? 0.2f : 0.45f) / wheelbase;
            float loadFront = mass * 9.81f * toRear / wheelbase, loadRear = mass * 9.81f * toFront / wheelbase;
            loadFront = Mathf.Clamp(loadFront - shift, loadFront * 0.4f, loadFront * 1.6f);
            loadRear = Mathf.Clamp(loadRear + shift, loadRear * 0.4f, loadRear * 1.6f);

            float grip = CorneringGrip(speed) / gripBoost * ArcadeSideGrip * firm / gripBoost;
            float sideFront = side + toFront * yaw, sideRear = side - toRear * yaw;
            const float shape = 1.48f;
            float peakSlipFront = (dirt ? 13f : 10.5f) * Mathf.Deg2Rad, peakSlipRear = (dirt ? 14f : 12.5f) * Mathf.Deg2Rad;

            float rearShare = 1f - Spec.driveline.frontShare;
            float spare = Mathf.Clamp(1f - (loose ? 0.6f : 0.14f) * throttle * rearShare * Mathf.InverseLerp(55f, 12f, run), 0.3f, 1f);
            float brakeFront = Mathf.Sqrt(1f - Mathf.Min(0.6f, 0.4f * brake * brake));
            float slack = Mathf.Lerp(Mathf.Lerp(1f, loose ? 0.48f : 0.55f, RearLoose), 1f, Mathf.Clamp01((absSlip - 74f) / 14f));   // почти развернуло — зад снова цепляется
            float slide = Ease(absSlip, 9f, 16f);
            float maxFront = grip * loadFront * brakeFront * ground * (1f + 0.3f * slide);
            float maxRear = grip * loadRear * spare * slack * ground * (asked ? 1f : dirt ? 1.08f : 1.25f);

            // Шине нужно немного прокатиться, чтобы набрать силу.
            float relax = 1f - Mathf.Exp(-dt * Mathf.Max(run, 3f) / 0.5f);
            alphaRear += (Mathf.Atan2(sideRear, Mathf.Max(run, 4f)) - alphaRear) * relax;
            float forceRear = -maxRear * Curve(alphaRear, peakSlipRear, shape);
            float stopRear = Mathf.Abs(sideRear) / dt * 0.9f / (1f / mass + toRear * toRear / inertia);     // не больше, чем останавливает скольжение за шаг
            forceRear = Mathf.Clamp(forceRear, -stopRear, stopRear);

            // --- Руль: чем быстрее, тем меньше угол, а боком — больше ---
            // Ползунок «Выворот руля» действует и на ходу: на сколько выкрутили от заводского, на столько больше или меньше угол.
            float lockShare = Spec.steering.stockAngle > 1f ? Spec.steering.maxAngle / Spec.steering.stockAngle : 1f;
            float full = Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(Spec.steering.maxAngle, Mathf.Min(Spec.steering.maxAngle, 30f * lockShare), Ease(run, 1.5f, 6f) * throttle * (asked ? 0f : 1f)), 7.5f * lockShare, Ease(run, 2f, 46f)), MostTurn, Mathf.Clamp01((absSlip - 6f) / 28f)) * Mathf.Deg2Rad;
            float frontWay = Mathf.Atan2(sideFront, Mathf.Max(forward, 1f));
            float counter = Mathf.Clamp(frontWay, -1f, 1f) * Ease(absSlip, 2f, 6f) * 0.95f;
            float target = Mathf.Clamp(stick * full + counter, -full, full);
            // Больше, чем шина может взять, колёса не выворачиваем: лишний угол только тормозит и срывает нос.
            if (!asked && forward > 4f)
            {
                float room = peakSlipFront * (1f - (dirt ? 0.4f : 0.6f) * Ease(absSlip, dirt ? 8f : 3f, dirt ? 18f : 9f));
                target = Mathf.Clamp(target, frontWay - room, frontWay + room);
            }

            // --- Занос: клавиши просят угол машины, а поворот колёс для него считается сам ---
            handbrakeTime = hand ? handbrakeTime + dt : 0f;
            bool pressed = hand && !handbrakeWas;
            handbrakeWas = hand;
            float now = slip == 0f ? 1f : -Mathf.Sign(slip);
            if (pressed && absSlip > 8f && forward > 4f && stick * now < -0.3f) { flickTime = 0.9f; flickSide = now; }
            if (flickTime > 0f)
            {
                flickTime -= dt;
                if (handbrakeTime > 0.45f || forward < 4f || slip * flickSide > 12f) flickTime = 0f;
            }
            bool flick = flickTime > 0f;
            float control = forward > 4f && maxFront > 1000f ? flick ? 1f : slide : 0f;
            if (control > 0f)
            {
                float turn = stick * now, held = Ease(handbrakeTime, 0.45f, 0.9f);
                float wide = loose ? 1f : dirt ? 0.8f : 0.95f;
                // Без конфига для дрифта отпущенный руль выпрямляет машину, с ним — держит угол.
                float rest = loose ? Mathf.Lerp(6f, 34f, Mathf.Clamp01(throttle * 1.4f)) : 0f;
                float eager = flick ? 4.5f : !loose && !hand && Mathf.Abs(stick) < 0.1f ? 3.4f : 2.2f;    // отпустил клавиши — выпрямляемся живее
                float reach = loose ? turn > 0f ? 26f : 44f : asked ? 46f : dirt ? 17f : 9f;
                float angle = Mathf.Lerp(Mathf.Clamp((rest + (hand ? 6f : 0f) + reach * turn) * wide, loose ? 0f : -10f, 72f), Mathf.Clamp((46f + 20f * turn) * wide, 20f, 66f), held);
                float wanted = (flick ? flickSide * 36f * wide : -now * angle) * Mathf.Deg2Rad;
                float wantedYaw = courseTurn - eager * GameOptions.DriftSteering * (wanted - slip * Mathf.Deg2Rad);
                float most = flick ? 11f : 7f;
                float spin = Mathf.Clamp((flick ? 8f : 5f) * (wantedYaw - yaw), -most, most);
                float need = (inertia * spin + toRear * forceRear) / toFront;
                float alpha = CurveBack(Mathf.Clamp(-need / maxFront, -0.97f, 0.97f), peakSlipFront, shape);
                float open = flick ? Mathf.Max(full, MostTurn * Mathf.Deg2Rad) : full;
                target = Mathf.Lerp(target, Mathf.Clamp(Mathf.Atan2(sideFront, forward) - alpha, -open, open), control);
            }
            wheelTurn = Mathf.MoveTowards(wheelTurn, target, 5.5f * GameOptions.SteeringSpeed * dt);

            // --- Передняя ось ---
            float cos = Mathf.Cos(wheelTurn), sin = Mathf.Sin(wheelTurn);
            float acrossFront = sideFront * cos - forward * sin, alongFront = Mathf.Abs(forward * cos + sideFront * sin);
            alphaFront += (Mathf.Atan2(acrossFront, Mathf.Max(alongFront, 4f)) - alphaFront) * relax;
            float forceFront = -maxFront * Curve(alphaFront, peakSlipFront, shape);
            float stopFront = Mathf.Abs(acrossFront) / dt * 0.9f / (1f / mass + toFront * toFront / inertia);
            forceFront = Mathf.Clamp(forceFront, -stopFront, stopFront);

            Vector3 up = transform.up, ahead = transform.forward, right = transform.right;
            Vector3 pushFront = (right * cos - ahead * sin) * (forceFront * arcadePart), pushRear = right * (forceRear * arcadePart);
            // Силы прикладываем чуть ниже центра масс: кузов кренится, но не валится.
            Vector3 center = Body.worldCenterOfMass - up * 0.16f;
            Body.AddForceAtPosition(pushFront, center + ahead * toFront);
            Body.AddForceAtPosition(pushRear, center - ahead * toRear);

            arcadeForceTotal = pushFront + pushRear;

            // Возвращаем часть скорости, которую съедает скольжение, и не даём крутиться волчком.
            if (speed > 3f)
            {
                float bleed = -Vector3.Dot(pushFront + pushRear, velocity) / speed;
                float keep = Mathf.Max(0.35f, (loose ? 0.62f : 0.55f) * Ease(absSlip, 4f, 14f));
                if (bleed > 0f && throttle > 0.1f) Body.AddForce(velocity / speed * (bleed * keep));
            }
            // Боком: клавиша ведёт саму дугу, а газ разгоняет почти как на прямой. Одного угла машины для этого мало.
            if (control > 0f && speed > 6f && !flick)
            {
                Vector3 along = velocity / speed, across = Vector3.Cross(Vector3.up, along);
                float turn = stick * now, hold = slide * ground * arcadePart;
                float bend = (loose ? 0.62f + (turn > 0f ? 0.5f : 0.85f) * turn : (asked ? 0.3f : 0.15f) + 0.85f * turn) * CorneringGrip(speed) / gripBoost * firm * 9.81f;
                float bending = Vector3.Dot(arcadeForceTotal, across) * now / mass;
                Body.AddForce(across * (now * Mathf.Clamp(bend - bending, -6f, 6f) * hold * mass));
                float power = Spec.engine.PeakPower(out _) * 735.5f * 0.8f / (mass * speed);
                float wish = Mathf.Min(power, 7.5f * firm) * (loose ? 0.4f : 0.72f) * throttle - 0.4f * brake * 9.81f;
                if (throttle > 0.3f && brake < 0.2f) Body.AddForce(along * (Mathf.Clamp(wish - driftPush, 0f, 7f) * hold * mass));
                driftPush = Mathf.Lerp(driftPush, Mathf.Max(0f, Vector3.Dot(velocity - driftVelocity, along) / dt - driftHelp), 1f - Mathf.Exp(-dt * 8f));
                driftHelp = throttle > 0.3f && brake < 0.2f ? Mathf.Clamp(wish - driftPush, 0f, 7f) * hold : 0f;
            }
            else driftPush = driftHelp = 0f;
            driftVelocity = velocity;
            float excess = Mathf.Max(0f, Mathf.Abs(yaw) - 1.5f) * Ease(run, 8f, 20f);
            Body.AddTorque(up * (-Mathf.Sign(yaw) * excess * 5f * inertia * ground));

            // Колёса, звук, дым и следы берут то же скольжение, что и расчёт.
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2;
                arcadeSlip[i] = Mathf.Abs(front ? alphaFront / peakSlipFront : alphaRear / peakSlipRear) * (front ? 0.8f : Mathf.Lerp(0.8f, 1.3f, RearLoose));
                arcadeSlide[i] = Mathf.Abs(front ? acrossFront : sideRear) * Mathf.InverseLerp(0.8f, 1.3f, arcadeSlip[i]);
                arcadeForce[i] = (front ? forceFront : forceRear) * 0.5f * arcadePart;
            }
            steer = Mathf.Lerp(stick * full, wheelTurn, arcadePart) * Mathf.Rad2Deg;

            if (!ArcadeDrifting)
            {
                if (run > 8f && absSlip > 13f) { ArcadeDrifting = true; driftCalm = 0f; }
            }
            else
            {
                driftCalm = absSlip < 7f || speed < 5f ? driftCalm + dt : 0f;
                if (driftCalm > 0.15f) ArcadeDrifting = false;
            }
        }

        // Вход кормой вперёд: в заносе держат ручник и клавишу в поворот, пока нос не уйдёт за 90°.
        private void WatchBackward(float dt, float speed, float stick, bool hand, bool loose)
        {
            float angle = TrueAngle, side = -Mathf.Sign(SideSpeed);
            if (!Backward)
            {
                bool thrown = ArcadeDrifting && angle > 80f;
                bool wanted = loose && hand && handbrakeTime > 0.7f && stick * side > 0.5f && angle > 42f && speed > 13f;
                if (speed < 6f || !thrown && !wanted) return;
                Backward = ArcadeDrifting = asked = true;
                backSide = side;
                backTime = 0f;
                return;
            }
            backTime += dt;
            if (speed < 4f || backTime > 0.3f && angle < 62f) Backward = false;
        }

        // Шины здесь тормозили бы машину за секунду, поэтому полёт кормой вперёд считаем сами: скорость почти не падает,
        // клавиши ведут дугу, а газ возвращает нос в обычный занос.
        private void SlideBackward(float dt, Vector3 velocity, float speed, float stick, bool hand, float firm)
        {
            float mass = Spec.body.mass, inertia = Spec.body.inertia.y, turn = stick * backSide;
            Vector3 along = velocity / speed, across = Vector3.Cross(Vector3.up, along);
            float nose = Mathf.Atan2(-SideSpeed * backSide, ForwardSpeed) * Mathf.Rad2Deg;       // плюс — туда, куда заносило
            if (nose < -60f) nose += 360f;
            float goal = turn > 0.3f && backTime < (hand ? 4f : 2.4f) ? hand ? 128f : 106f : throttle > 0.25f || turn < -0.3f ? 46f : 70f;
            float wantedYaw = courseTurn + backSide * Mathf.Clamp((goal - nose) * Mathf.Deg2Rad * 3f, -2.6f, 2.6f);
            float ground = GroundedWheels / 4f;
            Body.AddTorque(transform.up * (Mathf.Clamp(9f * (wantedYaw - YawRate), -16f, 16f) * inertia * ground));

            float bend = (0.42f + (turn > 0f ? 0.3f : 0.75f) * turn) * CorneringGrip(speed) / gripBoost * firm * 9.81f * Ease(speed, 3f, 12f);
            float slow = Mathf.Lerp(throttle > 0.25f ? 0.5f : hand ? 1.2f : 2f, 8f, brake) * Mathf.Lerp(1.6f, 1f, firm);
            arcadeForceTotal = (across * (backSide * bend) - along * slow) * (mass * ground);
            Body.AddForce(arcadeForceTotal);

            RearLoose = 1f;
            driftPush = driftHelp = alphaFront = alphaRear = 0f;
            driftVelocity = velocity;
            driftCalm = 0f;
            handbrakeTime = hand ? handbrakeTime + dt : 0f;
            handbrakeWas = hand;
            wheelTurn = Mathf.MoveTowards(wheelTurn, stick * Spec.steering.maxAngle * Mathf.Deg2Rad, 4f * dt);
            steer = wheelTurn * Mathf.Rad2Deg;
            for (int i = 0; i < 4; i++)
            {
                arcadeSlip[i] = 1.4f;
                arcadeSlide[i] = Mathf.Abs(SideSpeed) + 1f;
                arcadeForce[i] = 0f;
            }
        }

        private readonly float[] arcadeSlip = new float[4], arcadeSlide = new float[4], arcadeForce = new float[4];
    }
}
