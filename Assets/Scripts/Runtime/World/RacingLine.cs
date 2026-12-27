using UnityEngine;

namespace ApexRacing
{
    // Гоночная траектория: где ехать поперёк дороги, чтобы повороты были как можно шире.
    // Способ Реми Кулома: кривизну в каждой точке делаем средней между соседними, от крупных отрезков к мелким.
    public class RacingLine
    {
        public readonly TrackPath path;
        public readonly float[] offset;       // м от осевой, плюс — вправо
        public readonly Vector3[] points;
        public readonly float[] curvature;    // 1/м, плюс — вправо
        private readonly Vector3[] sides;
        private readonly float margin;

        public int Count => points.Length;

        public RacingLine(TrackPath path, float fromEdge = 1.7f)
        {
            this.path = path;
            int count = path.points.Length;
            offset = new float[count];
            points = new Vector3[count];
            curvature = new float[count];
            sides = new Vector3[count];
            margin = path.width * 0.5f - fromEdge;
            for (int i = 0; i < count; i++)
            {
                sides[i] = path.Side(i);
                points[i] = path.points[i];
            }
            for (int step = 64; step > 0; step /= 2)
            {
                for (int k = Mathf.RoundToInt(60f * Mathf.Sqrt(step)); k > 0; k--) Smooth(step);
                FillBetween(step);
            }
            for (int i = 0; i < count; i++) curvature[i] = Bend(points[Wrap(i - 2)], points[i], points[Wrap(i + 2)]);
        }

        public int Wrap(int index) => ((index % points.Length) + points.Length) % points.Length;
        public Vector3 Side(int index) => sides[Wrap(index)];

        private void Move(int i, float value)
        {
            offset[i] = Mathf.Clamp(value, -margin, margin);
            points[i] = path.points[i] + sides[i] * offset[i];
        }

        private void Smooth(int step)
        {
            int count = points.Length, last = (count - step) / step * step;
            for (int i = 0; i <= count - step; i += step)
            {
                int before = i == 0 ? last : i - step, before2 = before == 0 ? last : before - step;
                int after = i + step > count - step ? 0 : i + step, after2 = after + step > count - step ? 0 : after + step;
                Vector3 a = points[before], b = points[after];
                float bendBefore = Bend(points[before2], a, points[i]), bendAfter = Bend(points[i], b, points[after2]);
                float toBefore = Vector3.Distance(points[i], a), toAfter = Vector3.Distance(points[i], b);
                float wanted = (toAfter * bendBefore + toBefore * bendAfter) / (toAfter + toBefore);
                Bow(a, i, b, wanted);
            }
        }

        // Сначала ставит точку на прямую между соседями, потом выгибает на нужную кривизну.
        private void Bow(Vector3 a, int i, Vector3 b, float wanted)
        {
            Vector3 along = b - a, across = sides[i];
            float cross = along.x * across.z - along.z * across.x;
            if (Mathf.Abs(cross) < 1e-4f) return;
            Vector3 from = a - path.points[i];
            float straight = (along.x * from.z - along.z * from.x) / cross;
            const float probe = 0.01f;
            float perMeter = Bend(a, path.points[i] + across * (straight + probe), b) / probe;
            if (Mathf.Abs(perMeter) < 1e-9f) return;
            Move(i, straight + wanted / perMeter);
        }

        private void FillBetween(int step)
        {
            if (step == 1) return;
            int count = points.Length;
            for (int i = 0; i <= count - step; i += step)
            {
                int next = i + step > count - step ? 0 : i + step;
                int gap = next == 0 ? count - i : step;
                for (int k = 1; k < gap; k++) Move(i + k, Mathf.Lerp(offset[i], offset[next], k / (float)gap));
            }
        }

        private static float Bend(Vector3 a, Vector3 b, Vector3 c)
        {
            float x1 = b.x - a.x, z1 = b.z - a.z, x2 = c.x - b.x, z2 = c.z - b.z, x3 = c.x - a.x, z3 = c.z - a.z;
            float size = Mathf.Sqrt((x1 * x1 + z1 * z1) * (x2 * x2 + z2 * z2) * (x3 * x3 + z3 * z3));
            return size < 1e-6f ? 0f : 2f * (z1 * x2 - x1 * z2) / size;
        }

        // Скорость в каждой точке: сначала предел поворота, потом с конца — чтобы хватило места затормозить.
        public float[] PlanSpeed(Vehicle car, float skill, float[] plan = null) => PlanSpeed(car.Spec, car.gripBoost, skill, plan);

        public float[] PlanSpeed(CarSpec car, float boost, float skill, float[] plan = null)
        {
            int count = points.Length;
            if (plan == null || plan.Length != count) plan = new float[count];
            for (int i = 0; i < count; i++)
            {
                float speed = 40f, bend = Mathf.Max(0.0004f, Mathf.Abs(curvature[i]));
                for (int k = 0; k < 5; k++) speed = Mathf.Min(95f, Mathf.Sqrt(Grip(car, boost, skill, speed) / bend));
                // На гребне машина становится легче и хуже держит: чуть подпрыгнуть можно, улететь — нет.
                float crest = Crest(i), grip = Grip(car, boost, skill, speed);
                if (crest > 0.001f) speed = Mathf.Min(speed, Mathf.Sqrt(grip / (bend + 0.75f * crest * grip / 9.81f)));
                plan[i] = speed;
            }
            for (int round = 0; round < 2; round++)
                for (int i = count - 1; i >= 0; i--)
                {
                    float next = plan[(i + 1) % count];
                    float grip = Grip(car, boost, skill, next) * 0.92f, side = next * next * Mathf.Abs(curvature[i]);
                    float left = Mathf.Sqrt(Mathf.Max(0.04f * grip * grip, grip * grip - side * side)) * Mathf.Clamp(1f - Crest(i) * next * next / 9.81f, 0.15f, 1f); // запас шины делится между поворотом и торможением
                    float length = Vector3.Distance(points[i], points[(i + 1) % count]);
                    // Под гору тормозить труднее, в гору легче.
                    left = Mathf.Max(0.5f, left + 9.81f * Mathf.Clamp((path.Point(i + 2).y - path.Point(i - 1).y) / (3f * path.spacing), -0.3f, 0.3f));
                    plan[i] = Mathf.Min(plan[i], Mathf.Sqrt(next * next + 2f * left * length));
                }
            return plan;
        }

        // Насколько выпукла дорога: 1/м, больше нуля — гребень.
        private float Crest(int i)
        {
            float reach = 3f * path.spacing;
            return -(path.Point(i - 3).y - 2f * path.Point(i).y + path.Point(i + 3).y) / (reach * reach);
        }

        // Примерное время круга на пределе. Нужно только для сравнения машин между собой.
        public const float Usual = 0.85f;
        public float LapEstimate(Vehicle car) => LapEstimate(car.Spec, car.gripBoost, Usual);

        public float LapEstimate(CarSpec car, float boost, float skill)
        {
            float[] plan = PlanSpeed(car, boost, skill);
            float power = car.engine.PeakPower(out _) * 735.5f * 0.8f / car.body.mass, time = 0f, speed = plan[0];
            // Дорога из одного места в другое: едем один раз, с места и только от старта до финиша.
            int from = path.Run ? path.begin : 0, to = path.Run ? path.finish : Count;
            if (path.Run) speed = 5f;
            for (int round = path.Run ? 1 : 0; round < 2; round++)
            {
                time = 0f;
                for (int i = from; i < to; i++)
                {
                    float length = Vector3.Distance(points[i], points[(i + 1) % Count]);
                    float push = Mathf.Min(power / Mathf.Max(8f, speed), 0.5f * Grip(car, boost, skill, speed));
                    speed = Mathf.Min(plan[(i + 1) % Count], Mathf.Sqrt(speed * speed + 2f * push * length));
                    time += length / Mathf.Max(5f, speed);
                }
            }
            return time;
        }

        // Идеальный проезд: с какой скоростью и за какое время машина пройдёт каждую точку трассы, если водитель нигде не ошибётся.
        // Поворотам верим плану, на прямых считаем мотор, передачи, закись, воздух и уклон. from — откуда едем, standing — с места.
        public void Perfect(CarSpec car, float boost, float side, float skill, int from, bool standing, float[] times, float[] speeds)
        {
            const float dt = 0.02f, air = 0.6f;
            float[] plan = PlanSpeed(car, side, skill);
            float mass = car.body.mass, radius = car.rear.tire.radius, nitro = car.nitro.seconds, shift = 0f, time = 0f;
            float peak = car.engine.PeakPower(out _) * 735.5f * car.gearbox.efficiency, speed = standing ? 0f : plan[Wrap(from)];
            float wheels = 2f * (car.front.tire.inertia / (car.front.tire.radius * car.front.tire.radius) + car.rear.tire.inertia / (radius * radius));
            float[] gears = car.gearbox.forwardRatios;
            float Turn(int index) => gears[index] * car.gearbox.finalDrive / radius;
            float Top(int index) => car.engine.limiterRpm * Mathf.PI / 30f / Turn(index);
            int gear = 0;
            while (gear < gears.Length - 1 && speed > Top(gear) * 0.97f) gear++;
            for (int k = 0; k < Count; k++)
            {
                int a = Wrap(from + k), b = Wrap(from + k + 1);
                times[k] = time;
                speeds[k] = speed;
                float length = Vector3.Distance(points[a], points[b]), hill = (path.points[b].y - path.points[a].y) / Mathf.Max(0.5f, length), way = 0f;
                while (way < length)
                {
                    float grip = Grip(car, boost, 1f, speed), bend = speed * speed * Mathf.Abs(curvature[a]);
                    float hold = Mathf.Sqrt(Mathf.Max(0.05f, 1f - bend * bend / Mathf.Max(1f, Mathf.Pow(Grip(car, side, 1f, speed), 2f)))) * grip * 0.75f;
                    float rpm = Mathf.Max(car.gearbox.launchRpm, speed * Turn(gear) * 30f / Mathf.PI);
                    float force = car.engine.TorqueAt(rpm) * car.gearbox.efficiency * Turn(gear);
                    if (speed > 25f && nitro > 0f && car.nitro.power > 0f && plan[a] > speed + 6f)
                    {
                        force += Mathf.Min(peak, car.nitro.power * 735.5f) / speed;
                        nitro -= dt;
                    }
                    if (shift > 0f) { shift -= dt; force = 0f; }
                    if (gear == gears.Length - 1 && speed >= Top(gear)) force = 0f;
                    force = Mathf.Min(force, hold * mass) - air * speed * speed * car.aero.dragArea - mass * 9.81f * (0.013f + hill);
                    speed += force / (mass + wheels + car.engine.inertia * Turn(gear) * Turn(gear)) * dt;
                    speed = Mathf.Clamp(speed, 1f, Mathf.Lerp(plan[a], plan[b], way / length));
                    way += speed * dt;
                    time += dt;
                    while (gear < gears.Length - 1 && speed > Top(gear) * 0.97f) { gear++; shift = car.gearbox.shiftTime; }
                    while (gear > 0 && speed < Top(gear - 1) * 0.8f) gear--;
                }
                time -= (way - length) / Mathf.Max(1f, speed);
            }
            times[Count] = time;
            speeds[Count] = speed;
        }

        // На грунте машина скользит дольше, поэтому берём запас.
        private float Grip(CarSpec car, float boost, float skill, float speed) => Vehicle.Firmness(path.grip, boost) * (path.grip < 0.9f ? 0.8f : 1f) * skill * 0.88f * 9.81f * Vehicle.CorneringGrip(car, speed);
    }
}
