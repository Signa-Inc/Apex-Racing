using UnityEngine;

namespace ApexRacing
{
    // Камеры повтора. Телевизионная сама ищет место у дороги, мимо которого машина скоро проедет.
    public class ReplayCamera
    {
        public static readonly string[] Names = { "ТВ", "Погоня", "Облёт", "У колеса", "Капот", "Салон" };

        public int Index { get; private set; }
        public string Name => Names[Index];

        private readonly Replay replay;
        private Vector3 spot;                 // где стоит оператор
        private float started, blocked, zoom = 40f, orbit, reach = 6.4f;
        private bool looking;                 // место уже выбрано
        private Quaternion aim;

        private Vehicle Car => replay.Watched;
        private ChaseCamera Chase => replay.session.chaseCamera;

        public ReplayCamera(Replay replay) => this.replay = replay;

        public void Choose(int index)
        {
            Index = (index + Names.Length) % Names.Length;
            CarInfo info = replay.session.race.InfoOf(Car);
            if (Index == 5 && !info.HasCockpit) Index = index < 0 ? 4 : 0;   // салона нет: перешагиваем его в ту же сторону
            bool own = Index == 1 || Index >= 4;          // эти виды уже умеет обычная камера
            Chase.Free = false;
            Chase.Watch(Car, info, Index >= 4 ? Index - 2 : 0);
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
            if (!Chase.Free) return;
            var view = Chase.GetComponent<Camera>();
            view.nearClipPlane = 0.15f;
            if (Index == 0) Television(view, dt);
            else if (Index == 2) Orbit(view, dt);
            else Wheel(view);
        }

        // --- ТВ ---

        private void Television(Camera view, float dt)
        {
            Vector3 target = Car.transform.position + Vector3.up * 0.55f;
            float distance = Vector3.Distance(spot, target);
            blocked = looking && !Sees(spot, target) ? blocked + Time.deltaTime : 0f;
            bool leaving = distance > 42f && Vector3.Dot(Car.Body.linearVelocity, target - spot) > 0f;
            // План держится хотя бы секунду: иначе на большой скорости камера металась бы каждый кадр.
            bool old = replay.At - started > 1f;
            bool cut = !looking || old && (blocked > 0.35f || replay.At - started > 9f || leaving || distance > 160f);
            if (cut)
            {
                FindSpot();
                Chase.Cut();
                distance = Vector3.Distance(spot, target);
            }
            Quaternion wanted = Quaternion.LookRotation(target - spot);
            // Объектив приближает далёкую машину: в кадре она всегда примерно одного размера.
            float wantedZoom = Mathf.Clamp(2f * Mathf.Atan(5.2f / Mathf.Max(1f, distance)) * Mathf.Rad2Deg, 11f, 58f);
            float follow = cut ? 1f : 1f - Mathf.Exp(-dt * 14f);
            aim = Quaternion.Slerp(aim, wanted, follow);
            zoom = Mathf.Lerp(zoom, wantedZoom, cut ? 1f : 1f - Mathf.Exp(-dt * 5f));
            // Живые руки оператора: чем сильнее приближение, тем заметнее дрожь.
            float shake = zoom * 0.0045f, time = replay.At * 0.9f;
            Quaternion hands = Quaternion.Euler((Mathf.PerlinNoise(time, 3f) - 0.5f) * shake * 2f, (Mathf.PerlinNoise(7f, time) - 0.5f) * shake * 2f, 0f);
            view.transform.SetPositionAndRotation(spot, aim * hands);
            view.fieldOfView = zoom;
        }

        private void FindSpot()
        {
            looking = true;
            blocked = 0f;
            started = replay.At;
            Vector3 now = Car.transform.position;
            float best = float.MinValue;
            spot = now + Car.transform.TransformDirection(new Vector3(4f, 1.6f, 6f));
            // Перебираем места вдоль будущего пути и берём то, откуда машину видно дольше всего.
            for (int attempt = 0; attempt < 24; attempt++)
            {
                // Не дальше ста метров вперёд: на скорости это меньше секунды пути.
                float ahead = Mathf.Min(Random.Range(1.2f, 3.2f), 100f / Mathf.Max(1f, Car.Body.linearVelocity.magnitude));
                Vector3 there = replay.PositionAt(replay.At + ahead, out Vector3 velocity);
                velocity.y = 0f;
                Vector3 way = velocity.magnitude > 1.5f ? velocity.normalized : Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                Vector3 side = Vector3.Cross(Vector3.up, way) * (Random.value < 0.5f ? -1f : 1f);
                bool low = Random.value < 0.5f;
                Vector3 place = there + side * Random.Range(low ? 4.5f : 7f, low ? 8f : 13f) + Vector3.up * (low ? Random.Range(0.5f, 1.4f) : Random.Range(2.2f, 5.5f));
                if (Physics.CheckSphere(place, 0.7f, 1, QueryTriggerInteraction.Ignore)) continue;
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
