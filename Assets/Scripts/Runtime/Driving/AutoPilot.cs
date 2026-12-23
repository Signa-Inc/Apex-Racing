using UnityEngine;

namespace ApexRacing
{
    // Едет по трассе сам. Нужен для проверок и замера FPS, позже вырастет в соперников.
    [RequireComponent(typeof(Vehicle))]
    public class AutoPilot : MonoBehaviour
    {
        public TrackPath path;
        [Range(0.3f, 1f)] public float skill = 0.8f; // доля сцепления, которую использует

        private Vehicle vehicle;

        private void Awake() => vehicle = GetComponent<Vehicle>();

        private void FixedUpdate()
        {
            float speed = Mathf.Max(0f, vehicle.ForwardSpeed);
            int nearest = path.NearestIndex(transform.position);

            // Руль: целимся в точку впереди.
            Vector3 aim = path.PointAhead(nearest, 7f + speed * 0.45f);
            Vector3 local = transform.InverseTransformPoint(aim);
            float distance = Mathf.Max(2f, new Vector2(local.x, local.z).magnitude);
            float curvature = 2f * local.x / (distance * distance);
            vehicle.steer = Mathf.Atan(vehicle.Spec.body.wheelbase * curvature * (1f + 0.0022f * speed * speed)) * Mathf.Rad2Deg;

            // Скорость: смотрим вперёд и успеваем оттормозиться перед каждым поворотом.
            float target = 90f;
            for (float ahead = 0f; ahead < 260f; ahead += 6f)
            {
                float radius = path.RadiusAhead(nearest, ahead);
                float grip = skill * 9.81f * 0.85f * vehicle.CorneringGrip(speed);
                float corner = Mathf.Sqrt(grip * radius);
                target = Mathf.Min(target, Mathf.Sqrt(corner * corner + 2f * grip * 0.8f * ahead));
            }
            float error = target - speed;
            vehicle.throttle = Mathf.Clamp01(error * 0.4f);
            vehicle.brake = Mathf.Clamp01(-error * 0.35f);
            vehicle.handbrake = 0f;
        }
    }
}
