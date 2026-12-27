using UnityEngine;

namespace ApexRacing
{
    // Прикидка времени в драге без настоящего заезда. Нужна, чтобы подобрать сопернику мощность под машину игрока.
    public static class DragEstimate
    {
        private const float Honest = 0.985f;             // настолько настоящий заезд быстрее прикидки: проверено на всех машинах

        public static float Time(CarSpec car, float gripBoost, float distance = 402.34f)
        {
            const float dt = 0.02f;
            float mass = car.body.mass, weight = mass * 9.81f, speed = 0f, way = 0f, time = 0f, nitro = car.nitro.seconds, shift = 0f;
            float peak = car.engine.PeakPower(out _) * 735.5f * car.gearbox.efficiency;
            int gear = 0;
            float radius = car.rear.tire.radius, share = car.driveline.frontShare, pull = 0f;
            float wheels = 2f * (car.front.tire.inertia / (car.front.tire.radius * car.front.tire.radius) + car.rear.tire.inertia / (radius * radius));
            float Top(int index) => car.engine.limiterRpm * Mathf.PI / 30f / (car.gearbox.forwardRatios[index] * car.gearbox.finalDrive) * radius;
            while (way < distance && time < 70f)
            {
                // Под разгоном вес уходит назад: заднему приводу это помогает.
                float moved = mass * pull * car.body.centerOfMassHeight / car.body.wheelbase;
                float air = 0.6f * speed * speed;
                float frontLoad = Mathf.Max(0f, weight * car.body.frontWeight - moved), rearLoad = weight - frontLoad;
                frontLoad += air * car.aero.frontDownforceArea;
                rearLoad += air * car.aero.rearDownforceArea;
                float rearLimit = Hold(car.rear.tire, rearLoad) * gripBoost, frontLimit = Hold(car.front.tire, frontLoad) * gripBoost;
                // Полный привод делит силу в заданной доле: одна ось срывается раньше другой.
                float grip = share <= 0f ? rearLimit : share >= 1f ? frontLimit
                    : Mathf.Min(rearLimit / (1f - share), frontLimit / share);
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
                bool last = gear == car.gearbox.forwardRatios.Length - 1;
                if (last && speed >= Top(gear)) force = 0f;          // выше оборотов не прыгнешь
                force = Mathf.Min(force, grip) - air * car.aero.dragArea - weight * 0.013f;
                // Колёса и маховик тоже надо раскрутить: на первой передаче это как лишняя сотня килограммов.
                float turn = car.gearbox.forwardRatios[gear] * car.gearbox.finalDrive / radius;
                pull = force / (mass + wheels + car.engine.inertia * turn * turn);
                speed = Mathf.Max(0f, speed + pull * dt);
                way += speed * dt;
                time += dt;
                if (gear < car.gearbox.forwardRatios.Length - 1 && speed > Top(gear) * 0.97f)
                {
                    gear++;
                    shift = car.gearbox.shiftTime;
                }
            }
            return (time - (way - distance) / Mathf.Max(speed, 1f)) * Honest;      // без остатка последнего шага: иначе время идёт ступеньками по 0,02 с
        }

        // Шина держит тем хуже, чем сильнее её придавили.
        private static float Hold(TireSpec tire, float load) =>
            load * tire.gripLong * Mathf.Clamp(1f - tire.loadSensitivity * (load * 0.5f / (tire.nominalLoad * tire.width / 0.205f) - 1f), 0.55f, 1.12f);

        // Настройка соперника, с которой он проезжает четверть за нужное время.
        public static CarSpec Match(CarInfo info, float target, float gripBoost, float distance = 402.34f)
        {
            CarSetup best = null;
            float closest = float.MaxValue;
            foreach (int preset in new[] { 0, 1 })
            {
                float off = Mathf.Abs(Time(info.Presets[preset].Build(info.Stock), gripBoost, distance) - target);
                if (off >= closest) continue;
                closest = off;
                best = info.Presets[preset];
            }
            float low = -1f, high = 1f;                   // минус — мотор придушен, плюс — машина подготовлена
            for (int i = 0; i < 11; i++)
            {
                float middle = (low + high) * 0.5f;
                if (Time(Prepare(best.Build(info.Stock), middle), gripBoost, distance) > target) low = middle;
                else high = middle;
            }
            return Prepare(best.Build(info.Stock), (low + high) * 0.5f);
        }

        // Подготовка к драгу. 0 — как есть, 1 — всё, что можно поставить: мотор втрое мощнее, слики, лёгкий кузов, быстрая коробка.
        public static CarSpec Prepare(CarSpec car, float stage)
        {
            if (stage <= 0f)
            {
                car.engine.powerScale *= Mathf.Lerp(1f, 0.35f, -stage);
                return car;
            }
            car.engine.powerScale *= Mathf.Lerp(1f, 3f, stage);
            foreach (TireSpec tire in new[] { car.front.tire, car.rear.tire }) tire.gripLong = Mathf.Max(tire.gripLong, Mathf.Lerp(tire.gripLong, 2.1f, stage));
            float lighter = Mathf.Lerp(1f, 0.8f, stage);
            car.body.mass *= lighter;
            car.body.inertia *= lighter;
            car.aero.dragArea *= Mathf.Lerp(1f, 0.8f, stage);
            car.gearbox.shiftTime = Mathf.Lerp(car.gearbox.shiftTime, Mathf.Min(car.gearbox.shiftTime, 0.06f), stage);
            // С такой мощностью короткие передачи кончаются раньше финиша: главную пару ставят длиннее.
            float top = car.engine.limiterRpm * Mathf.PI / 30f / (car.gearbox.forwardRatios[car.gearbox.forwardRatios.Length - 1] * car.gearbox.finalDrive) * car.rear.tire.radius;
            car.gearbox.finalDrive *= Mathf.Lerp(1f, Mathf.Min(1f, top / 105f), stage);
            return car;
        }
    }
}
