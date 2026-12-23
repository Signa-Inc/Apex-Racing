using UnityEngine;

namespace ApexRacing
{
    // Сам выбирает передачу. Ориентируется и на обороты, и на скорость машины,
    // поэтому не щёлкает передачами, когда колёса буксуют в дрифте.
    public class AutoGearbox
    {
        public bool enabled = true;
        private float waitTimer;

        public void Reset() => waitTimer = 0f;

        public void Step(float dt, Vehicle vehicle)
        {
            waitTimer -= dt;
            Powertrain powertrain = vehicle.Powertrain;
            int gear = powertrain.Gear;
            if (!enabled || gear < 1 || powertrain.IsShifting || waitTimer > 0f) return;

            CarSpec spec = vehicle.Spec;
            float share = spec.driveline.frontShare;
            // Боком машина едет почти с той же скоростью, хотя «вперёд» движется медленно. Судим по полной скорости.
            bool sideways = Mathf.Abs(vehicle.SlipAngle) > 12f;
            float speed = sideways ? new Vector2(vehicle.ForwardSpeed, vehicle.SideSpeed).magnitude : Mathf.Abs(vehicle.ForwardSpeed);
            float wheelSpeed = speed
                               * (share / spec.front.tire.radius + (1f - share) / spec.rear.tire.radius);
            float RoadRpm(int g) => wheelSpeed * powertrain.TotalRatio(g) * 30f / Mathf.PI;

            float limiter = spec.engine.limiterRpm;
            float idle = spec.engine.idleRpm;
            float upRpm = Mathf.Lerp(limiter * 0.42f, limiter * 0.965f, vehicle.throttle);
            // На торможении передачи идут вниз раньше: мотор помогает тормозить и готов к выходу из поворота.
            float effort = Mathf.Max(vehicle.throttle, vehicle.brake * 0.85f);
            float downRpm = Mathf.Lerp(idle * 1.5f, limiter * 0.5f, effort);
            // В крутом повороте на закрытом газе передачу не меняем, чтобы не сорвать машину.
            bool cornering = Mathf.Abs(vehicle.GForce.x) > 0.35f && vehicle.throttle < 0.6f;

            bool canGoUp = gear < spec.gearbox.forwardRatios.Length;
            if (canGoUp && !cornering && powertrain.Rpm > upRpm && RoadRpm(gear) > upRpm * 0.85f && vehicle.brake < 0.1f)
            {
                Shift(powertrain, gear + 1);
            }
            else if (gear > 1 && !(sideways && powertrain.Rpm > limiter * 0.45f) && RoadRpm(gear) < downRpm && RoadRpm(gear - 1) < limiter * 0.88f)
            {
                Shift(powertrain, gear - 1);
            }
        }

        private void Shift(Powertrain powertrain, int gear)
        {
            powertrain.ShiftTo(gear);
            waitTimer = 0.45f;
        }
    }
}
