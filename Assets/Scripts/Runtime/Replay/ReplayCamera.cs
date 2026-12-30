using UnityEngine;
using UnityEngine.InputSystem;

namespace ApexRacing
{
    // Камеры повтора. «Кино» само меняет планы, «Мышка» крутится мышью; в погоне, с капота и из салона мышью можно осмотреться.
    public class ReplayCamera
    {
        public static readonly string[] Names = { "Кино", "Погоня", "Облёт", "У колеса", "Капот", "Салон", "Мышка" };
        private const int MouseView = 6;

        public bool Held { get; private set; }          // мышью тянут кадр
        private bool pressed;

        public int Index { get; private set; }
        public string Name => Names[Index];

        private readonly Replay replay;
        private Vector3 spot;                 // где стоит оператор
        private float started, blocked, orbit, reach = 6.4f;
        private bool looking;                 // место уже выбрано

        private Vehicle Car => replay.Watched;
        private ChaseCamera Chase => replay.session.chaseCamera;

        public ReplayCamera(Replay replay) => this.replay = replay;

        public void Choose(int index)
        {
            int step = index < Index ? -1 : 1;
            Index = (index + Names.Length) % Names.Length;
            CarInfo info = replay.session.race.InfoOf(Car);
            if (Index == 5 && !info.HasCockpit) Index += step;               // салона нет: перешагиваем его в ту же сторону
            bool inside = Index == 4 || Index == 5;
            bool own = Index == 1 || inside;              // эти виды уже умеет обычная камера
            Chase.Free = false;
            Chase.Watch(Car, info, inside ? Index - 2 : 0);
            Chase.Free = !own;
            Cut();
        }

        public void Stop() => Chase.Free = false;

        public void Cut()
        {
            looking = false;
            if (Chase.Free) Chase.Cut();
            else Chase.Snap();
        }

        public void Follow(float dt)
        {
            Grab();
            if (!Chase.Free) return;
            var view = Chase.GetComponent<Camera>();
            view.nearClipPlane = 0.15f;
            if (Held && Index != MouseView && Mouse.current.delta.ReadValue().sqrMagnitude > 4f) Grabbed(view);
            if (Index == 0) Director(view, dt);
            else if (Index == 2) Orbit(view, dt);
            else if (Index == 3) Wheel(view);
            else Free(view);
        }

        // --- Кино: сам монтирует короткие планы с разных сторон, один и тот же два раза подряд не берёт ---

        private enum Plan { Roadside, Beside, Ahead, Drone, Low, Arc }
        private static readonly float[] Fields = { 46f, 48f, 42f, 50f, 68f, 44f };
        private Plan plan = Plan.Arc;
        private float side = 1f, length = 3f;
        private Vector3 heading = Vector3.forward;          // куда машина едет: по нему ставятся камеры
        private int order;

        private void Director(Camera view, float dt)
        {
            Vector3 target = Car.transform.position + Vector3.up * 0.55f;
            Vector3 velocity = Car.Body.linearVelocity;
            velocity.y = 0f;
            Vector3 way = velocity.magnitude > 3f ? velocity.normalized : Flat(Car.transform.forward);
            float passed = replay.At - started;
            blocked = looking && !Sees(view.transform.position, target) ? blocked + dt : 0f;
            bool gone = plan == Plan.Roadside && Vector3.Distance(spot, target) > 34f && Vector3.Dot(velocity, target - spot) > 0f;
            bool cut = !looking || passed < 0f || passed > length || passed > 1f && (gone || blocked > 0.3f);
            if (cut)
            {
                NextPlan(velocity.magnitude);
                heading = way;
                passed = 0f;
                Chase.Cut();
            }
            heading = Vector3.Slerp(heading, way, 1f - Mathf.Exp(-dt * 4f)).normalized;
            float part = Mathf.Clamp01(passed / length);
            Vector3 right = Vector3.Cross(Vector3.up, heading) * side, car = Car.transform.position, eye, look = target;
            switch (plan)
            {
                case Plan.Roadside: eye = spot; break;
                case Plan.Beside:                           // едем рядом и понемногу обгоняем
                    eye = car + right * 4.4f + heading * Mathf.Lerp(-3f, 2.5f, part) + Vector3.up * 0.75f;
                    break;
                case Plan.Ahead:                            // камера впереди, машина идёт прямо на неё
                    eye = car + heading * Mathf.Lerp(8f, 5.5f, part) + right * Mathf.Lerp(2.8f, -0.8f, part) + Vector3.up * 0.85f;
                    break;
                case Plan.Drone:
                    eye = car - heading * Mathf.Lerp(9f, 5f, part) + right * Mathf.Lerp(5f, 1f, part) + Vector3.up * Mathf.Lerp(8f, 6f, part);
                    break;
                case Plan.Low:                              // у самого асфальта за задним колесом
                    eye = car - heading * 3.9f + right * Mathf.Lerp(1.7f, 1.1f, part) + Vector3.up * 0.42f;
                    look = target + heading * 3f;
                    break;
                default:                                    // дуга от задней четверти к передней
                    float angle = Mathf.Lerp(150f, 40f, Mathf.SmoothStep(0f, 1f, part)) * Mathf.Deg2Rad;
                    eye = car + (heading * Mathf.Cos(angle) + right * Mathf.Sin(angle)) * 5.6f + Vector3.up * 1.25f;
                    break;
            }
            if (plan != Plan.Roadside) eye = Clear(target, eye);
            view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
            view.fieldOfView = Fields[(int)plan];
        }

        private void NextPlan(float speed)
        {
            looking = true;
            blocked = 0f;
            started = replay.At;
            int next = (int)plan;
            // Стоящую машину от дороги снимать незачем.
            while (next == (int)plan || speed < 8f && next == (int)Plan.Roadside) next = Random.Range(0, Fields.Length);
            if (order++ == 0) next = (int)(speed < 8f ? Plan.Arc : Plan.Roadside);
            plan = (Plan)next;
            side = Random.value < 0.5f ? -1f : 1f;
            length = plan == Plan.Roadside ? 4.5f : Random.Range(2.6f, 4f);
            if (plan == Plan.Roadside) FindSpot();
        }

        // Стена между машиной и камерой — придвигаемся к машине; под землю не уходим.
        private static Vector3 Clear(Vector3 target, Vector3 eye)
        {
            Vector3 to = eye - target;
            float far = to.magnitude;
            if (Physics.SphereCast(target, 0.3f, to / far, out RaycastHit wall, far, 1, QueryTriggerInteraction.Ignore)) eye = target + to / far * Mathf.Max(2.2f, wall.distance);
            if (Physics.Raycast(eye + Vector3.up * 2.5f, Vector3.down, out RaycastHit ground, 2.9f, 1, QueryTriggerInteraction.Ignore))
                eye.y = Mathf.Max(eye.y, ground.point.y + 0.35f);
            return eye;
        }

        private static Vector3 Flat(Vector3 way)
        {
            way.y = 0f;
            return way.normalized;
        }

        private void FindSpot()
        {
            Vector3 now = Car.transform.position;
            float best = float.MinValue;
            spot = now + Car.transform.TransformDirection(new Vector3(4f, 1.6f, 6f));
            // Перебираем места вдоль будущего пути и берём то, откуда машину видно дольше всего.
            for (int attempt = 0; attempt < 24; attempt++)
            {
                // Не дальше семидесяти метров вперёд: машина должна пронестись мимо камеры, а не маячить вдали.
                float ahead = Mathf.Min(Random.Range(0.8f, 1.8f), 70f / Mathf.Max(1f, Car.Body.linearVelocity.magnitude));
                Vector3 there = replay.PositionAt(replay.At + ahead, out Vector3 velocity);
                velocity.y = 0f;
                Vector3 way = velocity.magnitude > 1.5f ? velocity.normalized : Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                Vector3 beside = Vector3.Cross(Vector3.up, way) * (Random.value < 0.5f ? -1f : 1f);
                Vector3 place = there + beside * Random.Range(3.8f, 7f) + Vector3.up * Random.Range(0.35f, 1.5f);
                if (Physics.CheckSphere(place, 0.3f, 1, QueryTriggerInteraction.Ignore)) continue;
                float score = Random.value;
                for (float t = 0f; t < ahead + 1.6f; t += 0.4f)
                {
                    Vector3 point = replay.PositionAt(replay.At + t, out _) + Vector3.up * 0.55f;
                    if (Vector3.Distance(point, place) < 3f) score -= 6f;                       // проедет прямо по камере
                    score += Sees(place, point) ? 1f : t < 0.3f ? -5f : -0.6f;
                }
                if (score <= best) continue;
                best = score;
                spot = place;
            }
        }

        // Кроны деревьев — невидимые шары на слое, которого не замечают машины.
        private static bool Sees(Vector3 from, Vector3 to) =>
            !Physics.Linecast(from, to, 1, QueryTriggerInteraction.Ignore) && !Physics.Linecast(from, to, 4, QueryTriggerInteraction.Collide) && !Physics.CheckSphere(from, 0.3f, 4, QueryTriggerInteraction.Collide);

        // --- Мышка: тянешь кадр мышью, колесо приближает; камера остаётся, где оставили ---

        private float yaw = 35f, pitch = 14f, radius = 6.4f;

        private void Free(Camera view)
        {
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 move = Held ? mouse.delta.ReadValue() * 0.18f : Vector2.zero;
                yaw += move.x;
                pitch = Mathf.Clamp(pitch - move.y, -4f, 85f);
                float wheel = replay.OnPanel(mouse.position.ReadValue()) ? 0f : mouse.scroll.ReadValue().y;
                if (wheel != 0f) radius = Mathf.Clamp(radius * (wheel > 0f ? 0.9f : 1.11f), 3f, 25f);
            }
            Vector3 target = Car.transform.position + Vector3.up * 0.6f;
            Vector3 eye = Clear(target, target + Quaternion.Euler(pitch, Car.transform.eulerAngles.y + yaw, 0f) * Vector3.back * radius);
            view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
            view.fieldOfView = 48f;
        }

        // Потянули мышью в кино, облёте или у колеса — переходим в «Мышку» с того же ракурса.
        private void Grabbed(Camera view)
        {
            Vector3 from = view.transform.position - (Car.transform.position + Vector3.up * 0.6f);
            radius = Mathf.Clamp(from.magnitude, 3f, 25f);
            Vector3 angles = Quaternion.LookRotation(-from).eulerAngles;
            pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, angles.x), -4f, 85f);
            yaw = Mathf.DeltaAngle(Car.transform.eulerAngles.y, angles.y);
            Index = MouseView;
        }

        private void Grab()
        {
            Mouse mouse = Mouse.current;
            bool down = mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed);
            if (!down) Held = false;
            else if (!pressed) Held = !replay.OnPanel(mouse.position.ReadValue());      // нажали на кнопку или полосу — кадр не трогаем
            pressed = down;
        }

        // --- Облёт и колесо ---

        private void Orbit(Camera view, float dt)
        {
            orbit += dt * 14f;
            Vector3 middle = Car.transform.position + Vector3.up * 0.6f;
            float height = 9f + 5f * Mathf.Sin(orbit * 0.021f);
            Vector3 back = Quaternion.Euler(height, Car.transform.eulerAngles.y + orbit, 0f) * Vector3.back;
            float distance = 6.4f;
            if (Physics.SphereCast(middle, 0.3f, back, out RaycastHit hit, distance, 1, QueryTriggerInteraction.Ignore)) distance = Mathf.Max(2.6f, hit.distance);
            // К препятствию камера подходит быстро, а отходит плавно: мимо столбов не скачет.
            reach = Mathf.Lerp(reach, distance, 1f - Mathf.Exp(-dt * (distance < reach ? 20f : 3f)));
            distance = reach;
            view.transform.SetPositionAndRotation(middle + back * distance, Quaternion.LookRotation(-back));
            view.fieldOfView = 44f;
        }

        private void Wheel(Camera view)
        {
            // Смотрим вдоль борта на переднее колесо: видно, как работают руль и подвеска.
            Vector3 hub = Car.Wheels[1].topLocal;
            Vector3 place = Car.transform.TransformPoint(new Vector3(hub.x + 0.75f, 0.62f, hub.z - 2.5f));
            Vector3 look = Car.transform.TransformPoint(new Vector3(hub.x + 0.1f, 0.42f, hub.z + 0.6f));
            view.transform.SetPositionAndRotation(place, Quaternion.LookRotation(look - place, Vector3.Lerp(Vector3.up, Car.transform.up, 0.6f)));
            view.fieldOfView = 58f;
        }
    }
}
