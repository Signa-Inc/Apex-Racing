using UnityEngine;

namespace ApexRacing
{
    // Проходит дрифт-трассу в заносе. Нужен, чтобы проверить, что трасса и конфиг подходят для дрифта, и показать это в кадре.
    // Рулём держит нужный угол, а траекторией управляет через угол и скорость.
    [RequireComponent(typeof(Vehicle))]
    public class DriftPilot : MonoBehaviour
    {
        public TrackPath path;
        public float cornerAngle = 38f;
        public float gripShare = 0.6f;      // запас по скорости в повороте
        public float pathGain = 1.1f;       // насколько угол меняется, если машина едет мимо цели
        public float lineGain = 2f;         // градусов на метр ухода от середины
        public float mistakes;              // 0..1: как часто гонщик теряет занос и едет поворот просто так
        public float slowing = 2.6f;        // м/с², на сколько рассчитывает сбросить скорость боком
        public bool showy;                  // едет на том же управлении, что и игрок: не отпускает занос даже на прямых
        private float calmLeft, thinkIn;

        // Со старта едет ровно, на обычном сцеплении, и разгоняется до сотни. Боком — только с ходу.
        // Если за RollPatience секунд сотню набрать негде, хватает и того хода, который даёт поворот, но не меньше SlowCorner.
        public const float DriftFrom = 100f / 3.6f, DriftUntil = 7f, SlowCorner = 19.5f, RollPatience = 14f;     // м/с, м/с, м/с, с
        private const float RollGrip = 0.85f;                      // запас по скорости в повороте, пока едет ровно
        public bool Rolling { get; private set; }                  // ход уже набран, можно в занос
        private bool slid, opened;                                 // первый занос начался, закончился
        private float rollTime;

        private void WatchSpeed(float speed, float target, float dt)
        {
            rollTime = Rolling || speed < 3f ? 0f : rollTime + dt;
            if (speed > DriftFrom || rollTime > RollPatience && speed > Mathf.Max(SlowCorner, target * 0.95f)) Rolling = true;
            else if (speed < DriftUntil) Rolling = false;
        }

        // Стоит на старте или только что вернули на трассу: сначала снова разгоняется.
        public void Settle()
        {
            Rolling = slid = opened = false;
            rollTime = 0f;
        }

        private void OnEnable() => Settle();

        private Vehicle vehicle;
        private float lastAngle, rate;

        private void Awake() => vehicle = GetComponent<Vehicle>();

        private void OnDisable() => vehicle.arcade = false;

        private void FixedUpdate() => Step(Time.fixedDeltaTime);

        public void Step(float dt)
        {
            if (vehicle == null) vehicle = GetComponent<Vehicle>();
            // Пока разгоняется, едет на том же цепком управлении, что и игрок: газ не срывает зад.
            // И первый занос срывает так же, с полного хода: иначе новичок сначала тормозил до шестидесяти.
            float lean = Mathf.Abs(vehicle.SlipAngle);
            if (Rolling && lean > 15f) slid = true;
            if (slid && lean < 6f) opened = true;
            if (showy || !Rolling || !opened) { Perform(dt); return; }
            vehicle.arcade = false;
            CarSpec spec = vehicle.Spec;
            Vector3 velocity = vehicle.Body.linearVelocity;
            velocity.y = 0f;
            float speed = Mathf.Max(1f, velocity.magnitude);
            int nearest = path.NearestIndex(transform.position);

            // Куда надо ехать и куда едем на самом деле.
            Vector3 aim = path.PointAhead(nearest, 9f + speed * 0.55f) - transform.position;
            float offLine = Vector3.Dot(transform.position - path.Point(nearest), Vector3.Cross(Vector3.up, path.Direction(nearest))); // плюс — правее середины
            float courseError = Vector3.SignedAngle(speed > 3f ? velocity : transform.forward, aim, Vector3.up);

            // Скорость, при которой шины как раз держат этот радиус.
            float target = 40f;
            for (float d = 0f; d < 130f; d += 6f)
            {
                float radius = path.RadiusAhead(nearest, d);
                float corner = Mathf.Sqrt(gripShare * 9.81f * vehicle.CorneringGrip(speed) * radius);
                target = Mathf.Min(target, Mathf.Sqrt(corner * corner + 2f * 4.5f * d));
            }
            WatchSpeed(speed, target, dt);

            // Поворот, который скоро начнётся: в занос входим заранее.
            float ahead = 0f;
            for (int i = 0; i < 5; i++) ahead += path.Curvature(nearest + Mathf.RoundToInt((4f + i * speed * 0.17f) / path.spacing)) / 5f;
            float share = Mathf.Clamp(ahead * 45f, -1f, 1f);
            float wanted = share * cornerAngle;
            // Ошибка: на пару секунд выравнивает машину, и связка заканчивается.
            Slip(dt);
            if (calmLeft > 0f || !Rolling) wanted = share = 0f;
            if (Mathf.Abs(share) > 0.3f) wanted += Mathf.Clamp(courseError * pathGain - offLine * lineGain, -18f, 18f);

            float now = -vehicle.SlipAngle;
            rate = Mathf.Lerp(rate, (now - lastAngle) / dt, 0.2f);
            lastAngle = now;

            float side = vehicle.SideSpeed + vehicle.YawRate * spec.body.wheelbase * 0.5f;
            float travel = Mathf.Atan2(side, Mathf.Max(2f, vehicle.ForwardSpeed)) * Mathf.Rad2Deg;
            bool drifting = Mathf.Abs(wanted) > 12f;
            vehicle.steer = drifting || Mathf.Abs(now) > 12f
                ? travel + (wanted - now) * 0.55f - rate * 0.17f
                : Mathf.Clamp(courseError * 0.6f, -20f, 20f) + travel * 0.6f;

            float error = target - speed;
            bool deep = Mathf.Abs(now) > 12f;
            vehicle.throttle = drifting
                ? Mathf.Clamp(0.6f + error * 0.12f + (Mathf.Abs(wanted) - Mathf.Abs(now)) * 0.012f, 0.25f, 1f)
                : Mathf.Clamp01(error * 0.4f);
            vehicle.brake = deep ? Mathf.Clamp01(-error * 0.08f - 0.15f) : Mathf.Clamp01(-error * 0.3f);
            // Срываем заднюю ось ручником, если угла ещё нет.
            bool start = drifting && speed > 9f && now * Mathf.Sign(wanted) < Mathf.Abs(wanted) * 0.45f && rate * Mathf.Sign(wanted) < 60f;
            vehicle.handbrake = start ? 1f : 0f;
        }

        private void Slip(float dt)
        {
            thinkIn -= dt;
            calmLeft -= dt;
            if (thinkIn > 0f) return;
            thinkIn = 2.5f;
            if (Random.value < mistakes) calmLeft = Random.Range(1.6f, 2.6f);
        }

        // --- Сильный дрифтер ---

        private float side, sideTime, pullTime, stick;      // куда смотрит нос, сколько в эту сторону, сколько держим ручник

        // Перекладывает машину из заноса в занос: в поворот заранее, на прямой — по очереди в обе стороны.
        private void Perform(float dt)
        {
            Vector3 velocity = vehicle.Body.linearVelocity;
            velocity.y = 0f;
            float speed = Mathf.Max(1f, velocity.magnitude), angle = -vehicle.SlipAngle;
            int nearest = path.NearestIndex(transform.position);
            Slip(dt);

            float reach = 8f + speed * 0.55f;
            Vector3 aim = path.PointAhead(nearest, reach) - transform.position;
            aim.y = 0f;
            float error = Vector3.SignedAngle(speed > 3f ? velocity : transform.forward, aim, Vector3.up) * Mathf.Deg2Rad;
            float grip = vehicle.CorneringGrip(speed) / vehicle.gripBoost * 9.81f;
            float pull = 2f * Mathf.Sin(error) / Mathf.Max(6f, aim.magnitude) * speed * speed / grip;      // какой поворот нужен, в долях сцепления

            float bend = 0f;
            for (int i = 0; i < 5; i++) bend += path.Curvature(nearest + Mathf.RoundToInt(speed * (0.25f + i * 0.2f) / path.spacing)) / 5f;
            float corner = Mathf.Abs(bend) * speed * speed / grip > 0.3f ? Mathf.Sign(bend) : 0f;

            // Скорость, с которой машина боком впишется во все повороты впереди.
            float target = 42f;
            for (float d = 0f; d < 130f; d += 6f)
            {
                float limit = Mathf.Sqrt((Rolling ? gripShare : RollGrip) * grip * path.RadiusAhead(nearest, d));
                target = Mathf.Min(target, Mathf.Sqrt(limit * limit + 2f * slowing * d));
            }
            // Уносит наружу или к траве — сбрасываем скорость раньше, чем вылетим.
            float edge = Mathf.Abs(Vector3.Dot(transform.position - path.Point(nearest), Vector3.Cross(Vector3.up, path.Direction(nearest)))) / (path.width * 0.5f);
            target *= Mathf.Lerp(1f, 0.72f, Mathf.InverseLerp(0.45f, 1f, edge)) * Mathf.Lerp(1f, 0.8f, Mathf.InverseLerp(0.9f, 1.5f, Mathf.Abs(pull)));

            WatchSpeed(speed, target, dt);
            vehicle.arcade = true;
            vehicle.arcadeLoose = Rolling;                  // иначе газ на старте сам срывает зад
            vehicle.Assists.driverHolds = Rolling;
            vehicle.Assists.drifting = vehicle.ArcadeDrifting;
            sideTime += dt;
            pullTime -= dt;
            bool sliding = vehicle.ArcadeDrifting && Mathf.Abs(angle) > 9f, calm = calmLeft > 0f || !Rolling;
            float wanted;
            if (calm) wanted = Mathf.Clamp(pull * 0.9f - angle * 0.02f, -1f, 1f);
            else if (!sliding)
            {
                if (sideTime > 0.8f && speed > 8f)
                {
                    side = corner != 0f ? corner : pull == 0f ? 1f : Mathf.Sign(pull);
                    sideTime = 0f;
                    pullTime = 0.3f;
                }
                wanted = pullTime > 0f || sideTime < 0.7f ? side : Mathf.Clamp(pull, -1f, 1f);
            }
            else
            {
                if (sideTime > 0.6f) side = Mathf.Sign(angle);
                float lean = pull * side - 0.62f;
                float key = Mathf.Clamp(lean / (lean > 0f ? 0.5f : 0.85f), -1f, 1f);
                key = Mathf.Max(key, (cornerAngle - 60f) / 44f);                          // мельче своего угла без нужды не едет
                bool turnOver = corner != 0f && corner != side || corner == 0f && pull * side < -0.12f;
                if (turnOver && sideTime > 0.9f)
                {
                    side = -side;
                    sideTime = 0f;
                    pullTime = 0.12f;
                }
                wanted = sideTime < 0.35f ? side : key * side;
            }
            if (!Rolling) pullTime = 0f;
            stick = Mathf.MoveTowards(stick, wanted, 6f * dt);
            vehicle.arcadeStick = stick;
            vehicle.handbrake = pullTime > 0f ? 1f : 0f;
            float off = target - speed;
            vehicle.throttle = Mathf.Clamp(0.75f + off * 0.2f, sliding ? 0.35f : 0f, 1f);
            vehicle.brake = Mathf.Clamp01(-off * 0.12f - 0.1f);
        }
    }
}
