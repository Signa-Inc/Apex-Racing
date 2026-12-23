using UnityEngine;

namespace ApexRacing
{
    // Сам засекает разгон с места: 0–100 км/ч и четверть мили.
    [RequireComponent(typeof(Vehicle))]
    public class PerformanceMeter : MonoBehaviour
    {
        private const float QuarterMile = 402.3f;

        public float TimeTo100 { get; private set; }
        public float QuarterTime { get; private set; }
        public float QuarterSpeed { get; private set; }
        public bool Running { get; private set; }
        public float Elapsed { get; private set; }

        private Vehicle vehicle;
        private float distance;

        public void ResetRun()
        {
            Running = false;
            Elapsed = distance = 0f;
        }

        // Машину перенастроили: старые результаты к ней больше не относятся.
        public void ClearResults()
        {
            ResetRun();
            TimeTo100 = QuarterTime = QuarterSpeed = 0f;
        }

        private void FixedUpdate() => Sample(Time.fixedDeltaTime);

        // Отдельным методом, чтобы испытательный стенд мерил по тем же правилам.
        public void Sample(float dt)
        {
            if (vehicle == null) vehicle = GetComponent<Vehicle>();
            float speed = vehicle.Body.linearVelocity.magnitude;
            if (speed < 0.3f)
            {
                ResetRun();
                return;
            }

            if (!Running)
            {
                bool justStarted = Elapsed == 0f && speed < 2f && vehicle.throttle > 0.5f && vehicle.Powertrain.Gear > 0;
                if (!justStarted) { Elapsed = Mathf.Max(Elapsed, 0.001f); return; }
                Running = true;
                TimeTo100 = QuarterTime = QuarterSpeed = 0f;
            }

            Elapsed += dt;
            distance += speed * dt;
            if (TimeTo100 == 0f && speed * 3.6f >= 100f) TimeTo100 = Elapsed;
            if (distance >= QuarterMile)
            {
                QuarterTime = Elapsed;
                QuarterSpeed = speed * 3.6f;
                Running = false;
            }
            // Затормозил, не доехав, — попытка закончена.
            if (vehicle.brake > 0.3f) Running = false;
        }
    }
}
