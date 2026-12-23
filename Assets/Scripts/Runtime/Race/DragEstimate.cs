using UnityEngine;

namespace ApexRacing
{
    // Прикидка времени на четверти мили без настоящего заезда. Нужна, чтобы подобрать сопернику мощность под машину игрока.
    public static class DragEstimate
    {
        public static float Time(CarSpec car, float gripBoost)
        {
            const float dt = 0.02f;
            float mass = car.body.mass, weight = mass * 9.81f, speed = 0f, way = 0f, time = 0f, nitro = car.nitro.seconds, shift = 0f;
            float peak = car.engine.PeakPower(out _) * 735.5f * car.gearbox.efficiency;
            int gear = 0;
            float radius = car.rear.tire.radius, share = car.driveline.frontShare, pull = 0f;
            float Top(int index) => car.engine.limiterRpm * Mathf.PI / 30f / (car.gearbox.forwardRatios[index] * car.gearbox.finalDrive) * radius;
            while (way < 402.34f && time < 40f)
            {
                // Под разгоном вес уходит назад: заднему приводу это помогает.
                float moved = mass * pull * car.body.centerOfMassHeight / car.body.wheelbase;
                float frontLoad = Mathf.Max(0f, weight * car.body.frontWeight - moved), rearLoad = weight - frontLoad;
                float rearLimit = rearLoad * car.rear.tire.gripLong * gripBoost, frontLimit = frontLoad * car.front.tire.gripLong * gripBoost;
                float grip = share <= 0f ? rearLimit : share >= 1f ? frontLimit : rearLimit + frontLimit;
                // Передача не даёт больше, чем момент мотора через неё.
                float rpm = Mathf.Max(car.gearbox.launchRpm, speed / radius * car.gearbox.forwardRatios[gear] * car.gearbox.finalDrive * 30f / Mathf.PI);
                float force = car.engine.TorqueAt(rpm) * car.gearbox.efficiency * car.gearbox.forwardRatios[gear] * car.gearbox.finalDrive / radius;
                if (speed > 14f && nitro > 0f && car.nitro.power > 0f)
                {
                    force += Mathf.Min(peak, car.nitro.power * 735.5f) / Mathf.Max(speed, 14f);
                    nitro -= dt;
                }
                if (shift > 0f)
                {
                    shift -= dt;
                    force = 0f;
                }
                force = Mathf.Min(force, grip * 0.95f) - 0.6f * car.aero.dragArea * speed * speed - weight * 0.013f;
                pull = force / mass;
                speed = Mathf.Max(0f, speed + pull * dt);
                way += speed * dt;
                time += dt;
                if (gear < car.gearbox.forwardRatios.Length - 1 && speed > Top(gear) * 0.97f)
                {
                    gear++;
                    shift = car.gearbox.shiftTime;
                }
            }
            return time;
        }

        // Настройка соперника, с которой он проезжает четверть за нужное время.
        public static CarSpec Match(CarInfo info, float target, float gripBoost)
        {
            CarSetup best = null;
            float closest = float.MaxValue;
            foreach (int preset in new[] { 0, 1 })
            {
                float off = Mathf.Abs(Time(info.Presets[preset].Build(info.Stock), gripBoost) - target);
                if (off >= closest) continue;
                closest = off;
                best = info.Presets[preset];
            }
            float low = 40f, high = 220f;                 // %, мощность: больше — быстрее
            CarSpec Build(float power)
            {
                CarSpec car = best.Build(info.Stock);
                car.engine.powerScale = power / 100f;
                return car;
            }
            for (int i = 0; i < 10; i++)
            {
                float middle = (low + high) * 0.5f;
                if (Time(Build(middle), gripBoost) > target) low = middle;
                else high = middle;
            }
            return Build((low + high) * 0.5f);
        }
    }
}
