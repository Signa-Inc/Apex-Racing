using UnityEngine;

namespace ApexRacing
{
    // Соперник. Едет по гоночной траектории на той же физике, что и игрок, объезжает машины и тормозит за ними.
    [RequireComponent(typeof(Vehicle))]
    public class RivalDriver : MonoBehaviour
    {
        public Vehicle[] others;
        [Range(0.5f, 1f)] public float skill = 0.85f;      // какую долю сцепления решается использовать

        public bool Go { get; set; }                       // до старта стоит на тормозе
        public bool Calm { get; set; }                     // после финиша едет спокойно

        public float Allowed { get; private set; }         // м/с, сколько даёт машина впереди
        public float Planned { get; private set; }         // м/с по траектории
        public Vehicle Passing => passing;

        public int Returns { get; private set; }           // сколько раз пришлось вернуть на трассу

        private Vehicle vehicle;
        private RacingLine line;
        private float[] plan;
        private int index;
        private float shift;                               // м от траектории: объезд
        private float stuck, seed, settle;                 // settle — секунды до полного газа после прыжка
        private Vehicle passing;                           // кого обгоняем и с какой стороны
        private float passSide;

        private void Awake() => vehicle = GetComponent<Vehicle>();

        public void Begin(RacingLine racingLine, float level, float startShift = 0f)
        {
            if (vehicle == null) vehicle = GetComponent<Vehicle>();
            line = racingLine;
            skill = level;
            plan = line.PlanSpeed(vehicle, level, plan);
            index = line.path.NearestIndex(transform.position);
            shift = startShift - line.offset[index];
            passing = null;
            stuck = 0f;
            Returns = 0;
            seed = Random.value * 100f;
            Go = Calm = false;
            enabled = true;
        }

        private void FixedUpdate() => Drive(Time.fixedDeltaTime);

        public void Drive(float dt)
        {
            vehicle.arcade = false;                    // соперник рулит углом колёс, по честной модели шин
            if (line == null) return;
            if (!Go)
            {
                vehicle.steer = 0f;
                vehicle.throttle = 1f; // launch control держит обороты
                vehicle.brake = vehicle.handbrake = 1f;
                return;
            }

            Vector3 position = transform.position;
            index = line.path.NearestIndex(position, index);
            float speed = Mathf.Max(0f, vehicle.ForwardSpeed);
            float limit = LookAround(dt, position, speed);

            int lead = Lead(speed);
            // Смещение держим внутри дороги и в той точке, куда целимся: траектория там уже другая.
            float edge = line.path.width * 0.5f - 1.1f, middle = line.offset[line.Wrap(index + lead)];
            float across = Mathf.Clamp(middle + shift, -edge, edge) - middle;
            Vector3 aim = line.points[line.Wrap(index + lead)] + line.Side(index + lead) * across;
            Vector3 local = transform.InverseTransformPoint(aim);
            float distance = Mathf.Max(2f, new Vector2(local.x, local.z).magnitude);
            float curve = 2f * local.x / (distance * distance);
            // Угол растёт со скоростью: шинам нужен увод. В заносе руль сам уходит в сторону движения.
            float steer = Mathf.Atan(vehicle.Spec.body.wheelbase * curve * (1f + 0.002f * speed * speed)) * Mathf.Rad2Deg;
            float slide = vehicle.SlipAngle;
            if (Mathf.Abs(slide) > 7f && speed > 6f) steer += (slide - Mathf.Sign(slide) * 7f) * 0.8f;
            // На грунте машину раскачивает: лишнее вращение гасим рулём заранее, пока занос не вырос.
            if (line.path.grip < 0.9f) steer -= Mathf.Clamp((vehicle.Body.angularVelocity.y - speed * curve) * Mathf.Rad2Deg * 0.12f, -12f, 12f);
            // В воздухе руль ничего не меняет: колёса держим по ходу, чтобы после приземления не дёрнуло.
            bool flying = vehicle.GroundedWheels < 2;
            settle = flying ? 0.8f : settle - dt;
            if (flying) steer = slide;
            vehicle.steer = Mathf.MoveTowards(vehicle.steer, Mathf.Clamp(steer, -vehicle.Spec.steering.maxAngle, vehicle.Spec.steering.maxAngle), (settle > 0f ? 90f : 220f) * dt);

            // Живой водитель не повторяет круг в точности: уверенность чуть плавает.
            float mood = 1f + (Mathf.PerlinNoise(Time.time * 0.13f, seed) - 0.5f) * 0.035f;
            int now = line.Wrap(index + Mathf.RoundToInt(speed * 0.12f / line.path.spacing));
            float target = Mathf.Min(plan[now] * mood, limit);
            // Внутри поворота радиус меньше, снаружи больше: предел скорости меняется как корень из него.
            float bend = line.path.Curvature(now);
            target = Mathf.Min(target, plan[now] * mood * Mathf.Sqrt(Mathf.Clamp(1f - bend * shift, 0.75f, 1f)));
            // Несёт наружу: через полсекунды будем за краем дороги, поэтому сбрасываем заранее.
            float place = line.path.Across(position, index);
            float drift = Vector3.Dot(vehicle.Body.linearVelocity, line.path.Side(index));
            float over = Mathf.Abs(place + drift * 0.5f) - (line.path.width * 0.5f - 0.7f);
            if (over > 0f && (place + drift * 0.5f) * place > 0f) target = Mathf.Min(target, Mathf.Max(8f, speed * (1f - Mathf.Min(0.25f, over * 0.12f))));
            if (Calm) target = Mathf.Min(target * 0.75f, 28f);
            float error = target - speed;
            Allowed = limit;
            Planned = plan[now];
            vehicle.throttle = Mathf.Clamp01(error * 0.6f + 0.1f) * Mathf.Clamp01(1.4f - Mathf.Abs(slide) / 14f);
            // Сразу после прыжка газ открываем плавно: колёса только что поймали землю.
            if (settle > 0f) vehicle.throttle = Mathf.Min(vehicle.throttle, flying ? 0.2f : 0.7f - settle * 0.6f);
            vehicle.brake = error < -0.4f && !flying ? Mathf.Clamp01(-error * 0.45f) : 0f;
            if (line.path.grip < 0.9f)
            {
                // Грунт не держит и поворот, и полный тормоз сразу: на торможение оставляем то, что не занято поворотом.
                float used = Mathf.Min(1f, speed * speed * Mathf.Abs(bend) / (vehicle.Firmness(line.path.grip) * 9.81f));
                vehicle.brake = Mathf.Min(vehicle.brake, Mathf.Max(0.25f, Mathf.Sqrt(1f - used * used)));
            }
            vehicle.handbrake = 0f;
            vehicle.nitro = !Calm && error > 6f && speed > 25f && (line.path.grip > 0.9f || !BendSoon(speed));
            Unstick(dt, speed);
        }

        // На сколько точек вперёд смотрим, когда рулим.
        private int Lead(float speed) => Mathf.RoundToInt((6f + speed * 0.42f) / line.path.spacing);

        // Куда сместиться, чтобы обойти, и не пора ли тормозить за тем, кто впереди.
        private float LookAround(float dt, Vector3 position, float speed)
        {
            float limit = 200f, half = line.path.width * 0.5f - 1.1f;
            float ownLine = line.offset[index], ownPlace = line.path.Across(position, index);
            // Траектория сама гуляет от края к краю, и все едут вдоль неё. Поэтому считаем для точки, куда целимся.
            float later = line.offset[line.Wrap(index + Lead(speed))];
            float Then(float place) => Mathf.Clamp(place + later - ownLine, -half, half);
            float lane = later;                                // где хотим ехать, м от середины дороги
            Vector3 along = line.path.Direction(index);
            Vehicle front = null;
            float frontAhead = float.MaxValue, frontPlace = 0f, frontSpeed = 0f;
            bool beside = false, bendSoon = BendSoon(speed);
            foreach (Vehicle other in others)
            {
                if (other == null || other == vehicle || !other.gameObject.activeSelf) continue;
                Vector3 apart = other.transform.position - position;
                float ahead = Vector3.Dot(apart, along);
                float otherSpeed = Vector3.Dot(other.Body.linearVelocity, along);
                // В зеркале видно, что сзади быстро догоняют: место оставляем заранее, а не захлопываем калитку.
                float mirror = 6.5f + Mathf.Clamp((otherSpeed - speed) * 1.6f, 0f, 11f);
                if (ahead < -mirror || ahead > 14f + speed * 0.9f || apart.sqrMagnitude > 90f * 90f) continue;
                float place = line.path.Across(other.transform.position, line.path.NearestIndex(other.transform.position, index));
                float side = place - ownPlace;
                if (ahead < -5.5f && Mathf.Abs(side) < 1.6f) continue;   // едет точно следом

                if (ahead < 5.2f) // едем рядом: держим зазор
                {
                    // Нос ещё у чужой кормы: уступает тот, кто сзади, иначе въедем в неё на входе в поворот.
                    if (ahead > (bendSoon ? 1.2f : 1.8f) && Mathf.Abs(side) < 2.1f) limit = Mathf.Min(limit, Mathf.Max(0f, otherSpeed - (ahead < 4.6f ? 2.5f : 0.5f)));
                    float free = Then(place) - Mathf.Sign(side == 0f ? 1f : side) * 3.1f;
                    if (Mathf.Abs(side) > 5f || (free - lane) * Mathf.Sign(side) > 0f) continue; // и так не мешаем
                    lane = free;
                    beside = true;
                    continue;
                }
                // Ещё не разъехались по сторонам — не догоняем. Перед поворотом ряды сходятся, там держимся следом и из соседнего.
                if (Mathf.Abs(side) < (bendSoon && passing != other ? 2.5f : 2.1f)) limit = Mathf.Min(limit, Mathf.Sqrt(Mathf.Max(0f, Mathf.Max(0f, otherSpeed) * otherSpeed + 2f * 7f * (ahead - 5.7f) * (otherSpeed < 0f ? 0.5f : 1f))));   // встречный съедает половину места
                if (ahead >= frontAhead || Mathf.Abs(place - ownLine) > 2.8f && Mathf.Abs(side) > 2.4f) continue; // стоит в стороне от пути
                front = other;
                frontAhead = ahead;
                frontPlace = place;
                frontSpeed = otherSpeed;
            }

            if (front != null && !beside && WorthPassing(speed, frontAhead, frontSpeed))
            {
                // Начали обходить одну машину — сторону не меняем. Лучшая сторона — внутренняя в следующем повороте.
                bool turning = Mathf.Abs(line.path.Curvature(index)) > 0.004f;
                if (passing != front)
                {
                    // На узкой дороге перед поворотом рядом не поместиться: обгон начинаем только на прямой.
                    if (half < 4f && bendSoon) return Settle();
                    passSide = NextTurn();
                    if (passSide == 0f || !Room(frontPlace, half) && !turning) passSide = frontPlace > 0f ? -1f : 1f;
                }
                // В повороте места нет — едем следом и ждём следующей прямой, а не мечемся поперёк дороги.
                passing = Room(frontPlace, half) ? front : null;
                if (passing != null) lane = Then(frontPlace) + passSide * 2.8f;
            }
            else if (!beside) passing = null;

            return Settle();

            float Settle()
            {
                float wanted = Mathf.Clamp(lane, -half, half) - later;
                shift = Mathf.MoveTowards(shift, wanted, (beside ? 3f + speed * 0.12f : 1.5f + speed * 0.08f) * (Mathf.Abs(line.path.Curvature(index)) > 0.006f ? 0.6f : 1f) * dt);
            return limit;
            }
        }

        private bool Room(float place, float half) => Mathf.Abs(place + passSide * 2.8f) < half + 0.4f;

        // Догоняем или могли бы проехать это место быстрее. На прямой в хвосте выгоднее: там меньше сопротивление.
        private bool WorthPassing(float speed, float ahead, float otherSpeed)
        {
            float closing = speed - otherSpeed;
            if (closing > 0.3f && (ahead - 5f) / closing < 2.2f) return true;
            // Издалека в поворот не лезем: только потеряли бы свою траекторию.
            if (ahead > (passing == null ? 5f + speed * 0.36f : 9f + speed * 0.5f) || passing == null && Mathf.Abs(line.path.Curvature(index)) > 0.004f) return false;
            float possible = plan[line.Wrap(index + Mathf.RoundToInt(ahead / line.path.spacing))];
            return passing != null || possible < speed + 15f && possible > otherSpeed + 0.4f;
        }

        // Крутой поворот уже идёт или начнётся через секунду.
        private bool BendSoon(float speed)
        {
            for (float time = 0f; time < 1.3f; time += 0.4f)
                if (Mathf.Abs(line.path.Curvature(index + Mathf.RoundToInt(speed * time / line.path.spacing))) > 0.01f) return true;
            return false;
        }

        // Куда следующий поворот: 1 — вправо, -1 — влево, 0 — впереди прямая.
        private float NextTurn()
        {
            for (int i = 4; i < 45; i++)
            {
                float bend = line.path.Curvature(index + i);
                if (Mathf.Abs(bend) > 0.004f) return Mathf.Sign(bend);
            }
            return 0f;
        }

        // Развернуло или упёрся в ограждение: через несколько секунд возвращаем на трассу.
        private void Unstick(float dt, float speed)
        {
            bool lost = speed < 4f && Mathf.Abs(line.path.Across(transform.position, index)) > line.path.width * 0.5f;     // ползёт по обочине
            stuck = speed < 1.5f || lost ? stuck + dt : Mathf.Max(0f, stuck - dt * 2f);
            if (stuck < 3.5f) return;
            foreach (Vehicle other in others)
                if (other != null && other != vehicle && other.gameObject.activeSelf && Vector3.Distance(other.transform.position, line.points[index]) < 9f) return;
            stuck = 0f;
            shift = 0f;
            Returns++;
            float nitro = vehicle.Powertrain.NitroLeft;
            vehicle.PlaceRolling(line.points[index] + Vector3.up * 0.05f, Quaternion.LookRotation(line.path.Direction(index), Vector3.up), 6f);
            vehicle.Powertrain.SetNitro(nitro);
        }
    }
}
