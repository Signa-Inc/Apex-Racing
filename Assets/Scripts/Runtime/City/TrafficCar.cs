using System.Collections.Generic;
using UnityEngine;

namespace ApexRacing
{
    // Машина потока. Едет по полосам сама, а после удара становится обычным физическим телом.
    [RequireComponent(typeof(Rigidbody))]
    public class TrafficCar : MonoBehaviour
    {
        public Transform[] hubs, rims;             // порядок как в Vehicle.Wheels
        // Задний фонарь: в каком месте модели он стоит и как выглядит погашенным, с габаритом и на торможении.
        [System.Serializable]
        public class RearLight
        {
            public Renderer renderer;
            public int slot;
            public Material[] states;
        }

        public RearLight[] rearLights;
        public Light headlight;
        public AudioSource roll, horn;
        public float wheelRadius = 0.33f, axle = 1.35f, length = 4.6f;

        // Отрезок пути: прямая по полосе или дуга через перекрёсток.
        private struct Leg
        {
            public Vector3 from, middle, to;
            public float length;
            public int i, j, way, lane;             // к какому перекрёстку ведёт и как едем после него
            public bool crossing, turns;

            public Vector3 At(float s)
            {
                float t = s / length;
                if (!crossing) return Vector3.LerpUnclamped(from, to, t);
                if (t < 0f) return from + (middle - from).normalized * s;
                if (t > 1f) return to + (to - middle).normalized * (s - length);
                return Vector3.Lerp(Vector3.Lerp(from, middle, t), Vector3.Lerp(middle, to, t), t);
            }
        }

        public Rigidbody Body { get; private set; }
        public bool Loose { get; private set; }     // сбили: дальше только физика
        public float Speed => speed;
        public float LooseTime { get; private set; }
        public Vector3 Velocity => Loose ? Body.linearVelocity : transform.forward * speed;

        private const float Ground = 0.01f;
        private Traffic traffic;
        private Leg before, leg, next, after;
        private float s, speed, hurry, gap, gapSpeed, scan, spin, steer, waiting, honk;
        private int shownRear = -1;
        private float entered;                      // когда въехали на перекрёсток: кто раньше, тот и едет
        private bool braking;
        private Vector3 slip;                       // насколько сбитая машина стоит в стороне от своего пути
        private float slipTurn, slipLeft, pushed;

        private SphereCollider[] balls;             // колёса: нужны только сбитой машине, на ходу они тёрлись бы о дорогу

        private void Awake()
        {
            Body = GetComponent<Rigidbody>();
            balls = GetComponents<SphereCollider>();
            SetBalls(false);
        }

        private void SetBalls(bool on)
        {
            foreach (SphereCollider ball in balls) ball.enabled = on;
        }

        // --- Путь ---

        public void Begin(Traffic owner, int i, int j, int way, int lane, float part)
        {
            traffic = owner;
            Join(Straight(i, j, way, lane));
            s = leg.length * part;
            slipLeft = 0f;
            hurry = Random.Range(0.85f, 1.08f);
            speed = 0f;
            Loose = false;
            SetBalls(false);
            LooseTime = waiting = honk = 0f;
            gap = 99f;
            scan = Random.value * 0.1f;
            Body.useGravity = false;
            Body.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            Pose(out Vector3 place, out Quaternion turn);
            transform.SetPositionAndRotation(place, turn);
            Body.position = place;
            Body.rotation = turn;
            Body.linearVelocity = Body.angularVelocity = Vector3.zero;
            speed = Mathf.Min(8f, Limit(0.02f));
        }

        private void Join(Leg straight)
        {
            leg = before = straight;
            before.from -= City.Ways[leg.way] * 20f;
            before.to = leg.from;
            before.length = 20f;
            Plan();
        }

        // Полоса от перекрёстка (i, j) в сторону way.
        private Leg Straight(int i, int j, int way, int lane)
        {
            City city = traffic.city;
            Vector3 along = City.Ways[way], side = City.Right(way) * City.LaneOffset(lane), from = city.Node(i, j);
            City.Step(ref i, ref j, way);
            var made = new Leg { from = from + along * City.StopLine + side, to = city.Node(i, j) - along * City.StopLine + side, i = i, j = j, way = way, lane = lane };
            made.middle = (made.from + made.to) * 0.5f;
            made.length = Vector3.Distance(made.from, made.to);
            return made;
        }

        // Выбирает, куда ехать на следующем перекрёстке: направо из правого ряда, налево из левого.
        private void Plan()
        {
            City city = traffic.city;
            int left = (leg.way + 3) % 4, right = (leg.way + 1) % 4, way = leg.way;
            bool canGo = city.HasStreet(leg.i, leg.j, leg.way), canTurn = city.HasStreet(leg.i, leg.j, leg.lane == 1 ? right : left);
            if (!canGo && !canTurn) way = leg.lane == 1 ? left : right;      // тупик Т-образного перекрёстка: поворачиваем куда можно
            else if (canTurn && (!canGo || Random.value < 0.3f)) way = leg.lane == 1 ? right : left;
            after = Straight(leg.i, leg.j, way, leg.lane);
            next = new Leg { crossing = true, turns = way != leg.way, from = leg.to, to = after.from, i = leg.i, j = leg.j, way = way, lane = leg.lane };
            next.middle = way == leg.way ? (next.from + next.to) * 0.5f
                : City.Ways[leg.way].x != 0f ? new Vector3(next.to.x, 0f, next.from.z) : new Vector3(next.from.x, 0f, next.to.z);
            next.length = way == leg.way ? Vector3.Distance(next.from, next.to)
                : (Vector3.Distance(next.from, next.middle) + Vector3.Distance(next.middle, next.to)) * 0.81f;
        }

        private Vector3 PathAt(float place)
        {
            if (place < 0f) return before.At(before.length + place);
            if (place <= leg.length) return leg.At(place);
            place -= leg.length;
            return place <= next.length || leg.crossing ? next.At(place) : after.At(place - next.length);
        }

        private void Pose(out Vector3 place, out Quaternion turn)
        {
            Vector3 front = PathAt(s + axle), rear = PathAt(s - axle);
            place = (front + rear) * 0.5f;
            place.y = Ground;
            turn = Quaternion.LookRotation(front - rear, Vector3.up);
        }

        // --- Движение ---

        private void FixedUpdate()
        {
            if (traffic.Puppet) return;
            float dt = Time.fixedDeltaTime;
            if (Loose)
            {
                LooseTime += dt;
                speed = Vector3.Dot(Body.linearVelocity, transform.forward);
                return;
            }
            scan -= dt;
            if (scan <= 0f)
            {
                scan = 0.1f;
                LookAhead();
            }
            float target = Limit(dt);
            speed = Mathf.MoveTowards(speed, target, (target > speed ? 2.4f : gap < 6f ? 9f : 5.5f) * dt);
            s += speed * dt;
            if (s > leg.length) Advance();

            Pose(out Vector3 place, out Quaternion turn);
            if (slipLeft > 0f) // после удара плавно возвращаемся на полосу
            {
                float part = Mathf.SmoothStep(0f, 1f, slipLeft);
                place += slip * part;
                turn *= Quaternion.Euler(0f, slipTurn * part, 0f);
                slipLeft = Mathf.MoveTowards(slipLeft, 0f, speed * dt / Mathf.Max(7f, slip.magnitude * 3f));
            }
            // Ведём тело скоростью, а не перестановкой: тогда столкновения считает обычная физика.
            Vector3 way = place - Body.position;
            if (way.sqrMagnitude > 9f) { Body.position = place; Body.rotation = turn; way = Vector3.zero; }
            Body.linearVelocity = Vector3.ClampMagnitude(way / dt, speed + 4f);
            float yaw = Body.rotation.eulerAngles.y;
            // В поворотах физика понемногу накапливает наклон, и машина задирала бы нос: возвращаем её на ровную дорогу.
            if ((Body.rotation * Vector3.up).y < 0.99999f) Body.rotation = Quaternion.Euler(0f, yaw, 0f);
            float off = Mathf.DeltaAngle(yaw, turn.eulerAngles.y);
            Body.angularVelocity = new Vector3(0f, Mathf.Clamp(off * Mathf.Deg2Rad / dt, -4f, 4f), 0f);
            Vector3 aim = Quaternion.Inverse(turn) * (PathAt(s + axle + 1.2f) - PathAt(s + axle));
            steer = Mathf.Lerp(steer, Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg, 8f * dt);

            // Стоим за игроком на зелёный — сигналим.
            waiting = speed < 0.5f && gap < 8f && traffic.PlayerBlocks(this) ? waiting + dt : 0f;
            honk -= dt;
            if (waiting > 2.5f && honk < 0f)
            {
                honk = Random.Range(3f, 7f);
                horn.pitch = Random.Range(0.92f, 1.08f);
                horn.Play();
            }
        }

        private void Advance()
        {
            s -= leg.length;
            before = leg;
            if (leg.crossing)
            {
                leg = after;
                Plan();
                return;
            }
            entered = Time.fixedTime;
            leg = next;          // въехали на перекрёсток, дальше — уже выбранная улица
            next = after;
        }

        // Сколько можно ехать прямо сейчас.
        private float Limit(float dt)
        {
            float limit = traffic.speedLimit * hurry;
            float toLine = leg.length - s - axle - 0.8f;      // передний бампер до стоп-линии
            float turnSpeed = TurnSpeed(leg.crossing ? leg : next);
            if (leg.crossing) limit = Mathf.Min(limit, turnSpeed);
            else
            {
                limit = Mathf.Min(limit, Mathf.Sqrt(turnSpeed * turnSpeed + 2f * 2.2f * Mathf.Max(0f, leg.length - s)));
                TrafficLights.Signal signal = traffic.lights.For(leg.way);
                float brakeWay = speed * speed / (2f * 4f);
                bool stop = signal == TrafficLights.Signal.Red || signal == TrafficLights.Signal.Yellow && toLine > brakeWay
                    || toLine < Mathf.Max(14f, brakeWay + 3f) && traffic.CrossingBusy(this, leg.i, leg.j, leg.way, next.way, after.from);
                if (stop && toLine > -1.2f) limit = Mathf.Min(limit, Mathf.Sqrt(2f * 3.4f * Mathf.Max(0f, toLine)));
            }
            float free = gap - 2.2f;
            return Mathf.Min(limit, free <= 0f ? 0f : Mathf.Sqrt(gapSpeed * gapSpeed + 2f * 3.6f * free));
        }

        private static float TurnSpeed(Leg turn) => turn.turns ? Mathf.Sqrt(2.6f * turn.length / 1.57f) : 30f;

        // Ближайшая машина на нашем пути: точки пути впереди сверяем со всеми.
        private void LookAhead()
        {
            gap = 99f;
            gapSpeed = 0f;
            float reach = 7f + speed * speed / 6f, nose = length * 0.5f;
            Vector3 position = transform.position, forward = transform.forward;
            foreach (Traffic.Body other in traffic.bodies)
            {
                if (other.owner == this || (other.position - position).sqrMagnitude > (reach + 14f) * (reach + 14f)) continue;
                Quaternion inverse = Quaternion.Inverse(other.rotation);
                float behind = other.owner == null && Vector3.Dot(other.rotation * Vector3.forward, forward) > 0.5f ? 2.8f : 0f;
                for (float d = nose; d < reach + nose; d += 1.4f)
                {
                    Vector3 local = inverse * (PathAt(s + d) - other.position);
                    if (Mathf.Abs(local.x) > other.half.x + 1.05f || local.z > other.half.y + 0.3f || local.z < -other.half.y - 0.3f - behind) continue;
                    if (d - nose >= gap) break;
                    gap = d - nose;
                    gapSpeed = Mathf.Max(0f, Vector3.Dot(other.velocity, forward));
                    break;
                }
            }
            if (!leg.crossing && leg.length - s > axle + 0.8f) return;
            foreach (TrafficCar other in traffic.cars)
                if (other != this && other.gameObject.activeSelf && GoesBefore(other)) GiveWay(other, nose);
        }

        // Другая машина въехала на тот же перекрёсток с другой улицы раньше нас.
        private bool GoesBefore(TrafficCar other)
        {
            if (!other.Crosses(leg.i, leg.j) || other.before.way == (leg.crossing ? before.way : leg.way)) return false;
            if (!leg.crossing || other.entered < entered) return true;
            return other.entered == entered && other.GetInstanceID() < GetInstanceID();
        }

        // Останавливаемся перед местом, где наши пути сходятся. Если уже стоим на нём, проезжаем: иначе встанут оба.
        private void GiveWay(TrafficCar other, float nose)
        {
            const float wide = 2.5f;
            for (float d = 0f; d < nose + 16f; d += 1.2f)
            {
                Vector3 mine = PathAt(s + d);
                bool meet = false;
                for (float e = -other.length * 0.5f; e < 20f && !meet; e += 1.2f) meet = (other.PathAt(other.s + e) - mine).sqrMagnitude < wide * wide;
                if (!meet) continue;
                if (d < nose) return;
                if (d - nose >= gap) return;
                gap = d - nose;
                gapSpeed = 0f;
                return;
            }
        }

        public bool Crosses(int i, int j) => !Loose && leg.crossing && leg.i == i && leg.j == j;
        // Едет через перекрёсток поперёк нашего пути: с боковой улицы или навстречу, но уже поворачивает налево перед нами.
        public bool ComesAcross(int way) => leg.crossing && (before.way % 2 != way % 2 || before.way == (way + 2) % 4 && leg.way == (before.way + 3) % 4);
        // Едет навстречу к этому перекрёстку и собирается прямо или уже на нём.
        public bool Oncoming(int i, int j, int way)
        {
            if (Loose || leg.i != i || leg.j != j) return false;
            if (leg.crossing) return before.way == way;
            // Стоит первой у линии и ей загорелся зелёный — сейчас тронется.
            bool starting = traffic.lights.For(way) == TrafficLights.Signal.Green && gap > 4f && leg.length - s < 8f;
            return leg.way == way && next.way == way && leg.length - s < 34f && (speed > 1.5f || starting);
        }

        // Для проверок: где машина и чего ждёт.
        public string Describe() => $"{(leg.crossing ? "перекрёсток" : "улица")} {leg.i},{leg.j} путь {leg.way}→{next.way} ряд {leg.lane}, до линии {leg.length - s - axle:0.0}, " +
            $"впереди {gap:0.0} м, сигнал {traffic.lights.For(leg.way)}, занят {traffic.CrossingBusy(this, leg.i, leg.j, leg.way, next.way, after.from)}, скорость {speed:0.0}";

        // --- Удар ---

        private void OnCollisionEnter(Collision hit)
        {
            if (Loose || hit.rigidbody == null) return;
            if (hit.impulse.magnitude < 900f) return;      // лёгкое касание машина переживёт
            if (DemoRun.Active) Debug.Log($"[CITY] удар: {name} {transform.position} {transform.eulerAngles.y:0}° и {hit.rigidbody.name}: {Describe()}");
            BreakLoose();
            if (hit.rigidbody.TryGetComponent(out Vehicle _)) Shove(hit.rigidbody, hit.impulse.magnitude);
        }

        // Аркада: встречная машина не должна останавливать игрока как стена. Её отбрасывает с дороги, а игроку остаётся большая часть скорости.
        private void Shove(Rigidbody player, float impulse)
        {
            if (!GameOptions.Arcade) return;
            Vector3 way = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up).normalized, side = Vector3.Cross(Vector3.up, way);
            float hard = Mathf.Clamp(impulse / player.mass, 2f, 22f), aside = Vector3.Dot(Body.position - player.position, side) >= 0f ? 1f : -1f;
            Body.AddForce(side * (aside * (2.5f + hard * 0.35f)) + way * (hard * 0.55f) + Vector3.up * (hard * 0.1f), ForceMode.VelocityChange);
            Body.AddTorque(Vector3.up * (aside * hard * 0.12f), ForceMode.VelocityChange);
            if (impulse > 900f) player.AddForce(way * (hard * 0.55f), ForceMode.VelocityChange);
        }

        // Игрок упёрся и давит газ: стоящую машину можно столкнуть с места.
        private void OnCollisionStay(Collision hit)
        {
            if (Loose || hit.rigidbody == null || !hit.rigidbody.TryGetComponent(out Vehicle _)) return;
            pushed = hit.impulse.magnitude / Time.fixedDeltaTime > 2500f ? pushed + Time.fixedDeltaTime : 0f;
            if (pushed <= (GameOptions.Arcade ? 0.15f : 0.5f)) return;
            BreakLoose();
            Shove(hit.rigidbody, 0f);
        }

        private void BreakLoose()
        {
            pushed = 0f;
            Loose = true;
            LooseTime = 0f;
            SetBalls(true);
            Body.constraints = RigidbodyConstraints.None;
            Body.useGravity = true;
        }

        // Стоит на колёсах — находит ближайшую полосу в свою сторону и едет дальше.
        public bool Recover()
        {
            if (Body.linearVelocity.sqrMagnitude > 0.2f || transform.up.y < 0.99f) return false;
            City city = traffic.city;
            int way = 0;
            for (int i = 1; i < 4; i++) if (Vector3.Dot(City.Ways[i], transform.forward) > Vector3.Dot(City.Ways[way], transform.forward)) way = i;
            Vector3 along = City.Ways[way], side = City.Right(way), here = Body.position;
            // Ближайшая улица этого направления и перекрёсток, от которого едем.
            int a = City.Nearest(city.xs, here.x), b = City.Nearest(city.zs, here.z);
            if (Vector3.Dot(here - city.Node(a, b), along) < -City.StopLine) City.Step(ref a, ref b, (way + 2) % 4);
            if (a < 0 || b < 0 || a >= city.xs.Length || b >= city.zs.Length || !city.HasStreet(a, b, way)) return false;
            float across = Vector3.Dot(here - city.Node(a, b), side);
            if (Mathf.Abs(across) > 10f) return false;
            Join(Straight(a, b, way, across > 3.5f ? 1 : 0));
            s = Mathf.Clamp(Vector3.Dot(here - leg.from, along), 0f, leg.length - axle - 1f);
            Pose(out Vector3 place, out Quaternion turn);
            slip = here - place;
            slip.y = 0f;
            // Выравниваем по дороге: с наклоном машина тёрлась бы о неё кузовом и не могла повернуть.
            Body.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            Body.position = new Vector3(here.x, Ground, here.z);
            slipTurn = Mathf.DeltaAngle(turn.eulerAngles.y, transform.eulerAngles.y);
            slipLeft = 1f;
            gap = 99f;
            scan = waiting = 0f;
            Loose = false;
            SetBalls(false);
            speed = 0f;
            Body.useGravity = false;
            Body.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            return true;
        }

        // --- Повтор ---

        public TrafficFrame Record() => new TrafficFrame
        {
            on = gameObject.activeSelf, loose = Loose, braking = braking, position = transform.position, rotation = transform.rotation, speed = speed, steer = steer
        };

        public void SetPuppet(bool on)
        {
            Body.detectCollisions = !on;
            Body.interpolation = on ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
            if (on) Body.useGravity = false;
            else Body.useGravity = Loose;
        }

        public void Show(in TrafficFrame a, in TrafficFrame b, float part, float step)
        {
            if (gameObject.activeSelf != a.on) gameObject.SetActive(a.on);
            if (!a.on) return;
            bool smooth = b.on && !ReplayMath.Jumped(a.position, b.position, Mathf.Max(Mathf.Abs(a.speed), Mathf.Abs(b.speed)) + 6f, step);
            Vector3 place = smooth ? Vector3.Lerp(a.position, b.position, part) : a.position;
            Quaternion turn = smooth ? Quaternion.Slerp(a.rotation, b.rotation, part) : a.rotation;
            transform.SetPositionAndRotation(place, turn);
            Body.position = place;
            Body.rotation = turn;
            Body.linearVelocity = Body.angularVelocity = Vector3.zero;
            Loose = a.loose;
            braking = a.braking;
            speed = smooth ? Mathf.Lerp(a.speed, b.speed, part) : a.speed;
            steer = a.steer;
        }

        // Повтор закончился: сбитая машина продолжает лететь, куда летела.
        public void Resume(Vector3 velocity, Vector3 angular)
        {
            Body.linearVelocity = velocity;
            Body.angularVelocity = angular;
        }

        // --- Картинка и звук ---

        private void Update()
        {
            spin = Mathf.Repeat(spin + speed / wheelRadius * Mathf.Rad2Deg * Time.deltaTime, 360f);
            for (int i = 0; i < 4; i++)
            {
                hubs[i].localRotation = Quaternion.Euler(0f, i < 2 ? Mathf.Clamp(steer, -35f, 35f) : 0f, 0f);
                rims[i].localRotation = i % 2 == 0 ? Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(-spin, 0f, 0f) : Quaternion.Euler(spin, 0f, 0f);
            }
            if (!traffic.Puppet) braking = !Loose && (speed < 0.3f || gap < 5f + speed || Limit(0f) < speed - 0.4f);
            bool blink = Loose && Time.time % 0.9f < 0.45f;
            ShowRear(blink || braking ? 2 : traffic.Night ? 1 : 0);
            roll.volume = Mathf.Clamp01(Mathf.Abs(speed) / 14f) * 0.5f * CarAudio.RoadVolume;
            roll.pitch = 0.75f + Mathf.Abs(speed) / 40f;
        }

        private readonly List<Material> rearSlots = new List<Material>();

        private void ShowRear(int state)
        {
            if (state == shownRear) return;
            shownRear = state;
            foreach (RearLight light in rearLights)
            {
                light.renderer.GetSharedMaterials(rearSlots);
                rearSlots[light.slot] = light.states[state];
                light.renderer.SetSharedMaterials(rearSlots);
            }
        }
    }
}
