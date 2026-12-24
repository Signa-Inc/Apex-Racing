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
        private float calmLeft, thinkIn;

        private Vehicle vehicle;
        private float lastAngle, rate;

        private void Awake() => vehicle = GetComponent<Vehicle>();

        private void FixedUpdate()
        {
            CarSpec spec = vehicle.Spec;
            Vector3 velocity = vehicle.Body.linearVelocity;
            velocity.y = 0f;
            float speed = Mathf.Max(1f, velocity.magnitude);
            int nearest = path.NearestIndex(transform.position);

            // Куда надо ехать и куда едем на самом деле.
            Vector3 aim = path.PointAhead(nearest, 9f + speed * 0.55f) - transform.position;
            float offLine = Vector3.Dot(transform.position - path.Point(nearest), Vector3.Cross(Vector3.up, path.Direction(nearest))); // плюс — правее середины
            float courseError = Vector3.SignedAngle(speed > 3f ? velocity : transform.forward, aim, Vector3.up);

            // Поворот, который скоро начнётся: в занос входим заранее.
            float ahead = 0f;
            for (int i = 0; i < 5; i++) ahead += path.Curvature(nearest + Mathf.RoundToInt((4f + i * speed * 0.17f) / path.spacing)) / 5f;
            float share = Mathf.Clamp(ahead * 45f, -1f, 1f);
            float wanted = share * cornerAngle;
            // Ошибка: на пару секунд выравнивает машину, и связка заканчивается.
            thinkIn -= Time.fixedDeltaTime;
            calmLeft -= Time.fixedDeltaTime;
            if (thinkIn <= 0f)
            {
                thinkIn = 2.5f;
                if (Random.value < mistakes) calmLeft = Random.Range(1.6f, 2.6f);
            }
            if (calmLeft > 0f) wanted = share = 0f;
            if (Mathf.Abs(share) > 0.3f) wanted += Mathf.Clamp(courseError * pathGain - offLine * lineGain, -18f, 18f);

            float now = -vehicle.SlipAngle;
            rate = Mathf.Lerp(rate, (now - lastAngle) / Time.fixedDeltaTime, 0.2f);
            lastAngle = now;

            float side = vehicle.SideSpeed + vehicle.YawRate * spec.body.wheelbase * 0.5f;
            float travel = Mathf.Atan2(side, Mathf.Max(2f, vehicle.ForwardSpeed)) * Mathf.Rad2Deg;
            bool drifting = Mathf.Abs(wanted) > 12f;
            vehicle.steer = drifting || Mathf.Abs(now) > 12f
                ? travel + (wanted - now) * 0.55f - rate * 0.17f
                : Mathf.Clamp(courseError * 0.6f, -20f, 20f) + travel * 0.6f;

            // Скорость, при которой шины как раз держат этот радиус.
            float target = 40f;
            for (float d = 0f; d < 130f; d += 6f)
            {
                float radius = path.RadiusAhead(nearest, d);
                float corner = Mathf.Sqrt(gripShare * 9.81f * vehicle.CorneringGrip(speed) * radius);
                target = Mathf.Min(target, Mathf.Sqrt(corner * corner + 2f * 4.5f * d));
            }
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
    }
}
