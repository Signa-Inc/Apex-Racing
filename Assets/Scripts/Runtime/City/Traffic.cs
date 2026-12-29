using System.Collections.Generic;
using UnityEngine;

namespace ApexRacing
{
    // Поток машин в городе: держит их вокруг игрока, следит, чтобы никто не стоял на пути, и убирает разбитые.
    public class Traffic : MonoBehaviour
    {
        // Любая машина, которую видят остальные.
        public struct Body
        {
            public TrafficCar owner;                // у игрока — null
            public Vector3 position, velocity;
            public Quaternion rotation;
            public Vector2 half;                    // половина ширины и длины
        }

        public City city;
        public GameSession session;
        public TrafficLights lights;
        public TrafficCar[] cars;
        public Material headlight;
        public float speedLimit = 13.5f;            // м/с, около 50 км/ч

        [System.NonSerialized] public readonly List<Body> bodies = new List<Body>();
        public bool Night { get; private set; }
        public int Count { get; private set; }

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private const float Near = 70f, Behind = 95f;       // м: отставшие дальше этого переезжают вперёд
        private static float Far => GameOptions.TrafficReach;
        private static float Lost => Far + 55f;
        private float timer;
        private int nextCheck;

        private void Awake()
        {
            foreach (TrafficCar car in cars) car.gameObject.SetActive(false);
        }

        private int Wanted() => session.race.Kind == RaceKind.None && !session.menu.IsOpen && city.Contains(session.car.transform.position, Count > 0 ? 330f : 130f)   // уезжаем — убираем, когда машины уже не разглядеть
            ? Mathf.Min(GameOptions.TrafficCount, cars.Length) : 0;

        public bool Puppet { get; set; }            // идёт повтор: машинами управляет запись

        private void FixedUpdate()
        {
            if (Count == 0 || Puppet) return;
            Collect();
            timer -= Time.fixedDeltaTime;
            if (timer > 0f) return;
            timer = 0.06f;
            nextCheck = (nextCheck + 1) % Count;
            Look(cars[nextCheck]);
        }

        private void Fill(int wanted)
        {
            Count = wanted;
            Collect();
            // Въезжаем своим ходом: машины появляются там, где их не видно. Перенеслись сразу в город — ставим вокруг.
            bool driving = !city.Contains(session.car.transform.position, 30f);
            for (int i = 0; i < cars.Length; i++)
            {
                bool on = i < wanted;
                if (on == cars[i].gameObject.activeSelf) continue;
                cars[i].gameObject.SetActive(on);
                if (on && !Place(cars[i], driving ? Near : 22f, driving)) cars[i].gameObject.SetActive(false);
                Collect();
            }
        }

        private void Collect()
        {
            bodies.Clear();
            Vehicle player = session.car;
            bodies.Add(new Body { position = player.transform.position, rotation = player.transform.rotation, velocity = player.Body.linearVelocity, half = new Vector2(0.9f, 2.25f) });
            foreach (TrafficCar car in cars)
                if (car.gameObject.activeSelf)
                    bodies.Add(new Body { owner = car, position = car.transform.position, rotation = car.transform.rotation, velocity = car.Velocity, half = new Vector2(0.95f, car.length * 0.5f) });
        }

        // Свободно ли место: для возврата машины клавишей.
        public bool IsFree(Vector3 place, Vector3 along)
        {
            Vector3 side = Vector3.Cross(Vector3.up, along);
            foreach (TrafficCar car in cars)
            {
                if (!car.gameObject.activeSelf) continue;
                Vector3 apart = car.transform.position - place;
                if (Mathf.Abs(Vector3.Dot(apart, along)) < 7f && Mathf.Abs(Vector3.Dot(apart, side)) < 2.6f) return false;
            }
            return true;
        }

        // Уехавших далеко переносим поближе, разбитых убираем, когда игрок не видит.
        private void Look(TrafficCar car)
        {
            Transform view = session.chaseCamera.transform;
            Vector3 apart = car.transform.position - session.car.transform.position;
            float distance = apart.magnitude;
            bool seen = distance < 40f || distance < 220f && Vector3.Dot(view.forward, (car.transform.position - view.position).normalized) > 0.45f;
            if (!car.gameObject.activeSelf)
            {
                car.gameObject.SetActive(true);
                if (!Place(car, Near, true)) car.gameObject.SetActive(false);
                return;
            }
            if (car.Loose)
            {
                if (car.LooseTime > 2.5f && car.Recover()) return;
                if (car.transform.position.y > -5f && (car.LooseTime < 8f || seen)) return;
            }
            else if (distance < Lost + 100f && (seen || distance < Behind || !Left(apart) && (distance < Lost || OnMyStreet(car.transform.position)) && !Needed(car))) return;
            Place(car, Near, true);
        }

        // Игрок уезжает от этого места: там поток уже никому не нужен.
        private bool Left(Vector3 apart)
        {
            Vector3 velocity = session.car.Body.linearVelocity;
            return velocity.sqrMagnitude > 64f && Vector3.Dot(velocity.normalized, apart.normalized) < -0.2f;
        }

        // Три четверти потока держатся на улице игрока: на боковых машин всё равно не видно, а своя иначе кажется пустой.
        private bool alongX;
        private int street;
        private void FindMyStreet()
        {
            Vector3 p = session.car.transform.position;
            int i = Nearest(city.xs, p.x), j = Nearest(city.zs, p.z);
            alongX = Mathf.Abs(city.zs[j] - p.z) < Mathf.Abs(city.xs[i] - p.x);
            street = alongX ? j : i;

            static int Nearest(float[] lines, float at)
            {
                int best = 0;
                for (int n = 1; n < lines.Length; n++) if (Mathf.Abs(lines[n] - at) < Mathf.Abs(lines[best] - at)) best = n;
                return best;
            }
        }
        private bool OnMyStreet(Vector3 p) => Mathf.Abs(alongX ? p.z - city.zs[street] : p.x - city.xs[street]) < 9f;
        private bool Ahead(Vector3 p) => Vector3.Dot(p - session.car.transform.position, session.car.transform.forward) > 0f;
        private bool Needed(TrafficCar car)
        {
            FindMyStreet();
            bool mine = OnMyStreet(car.transform.position);
            if (mine && Ahead(car.transform.position)) return false;
            int here = 0, front = 0;
            for (int i = 0; i < Count; i++)
            {
                Vector3 p = cars[i].transform.position;
                if (!cars[i].gameObject.activeSelf || !OnMyStreet(p)) continue;
                here++;
                if (Ahead(p)) front++;
            }
            // Позади машин нужно меньше, чем впереди: там их не видно.
            return mine ? front * 5 < Count * 3 : here * 4 < Count * 3;
        }

        private bool Place(TrafficCar car, float nearest, bool hidden)
        {
            FindMyStreet();
            Transform view = session.chaseCamera.transform;
            bool front = hidden || Random.value < 0.65f;
            for (int attempt = 0; attempt < 150; attempt++)
            {
                int i = Random.Range(0, city.xs.Length), j = Random.Range(0, city.zs.Length), way = Random.Range(0, 4), lane = Random.Range(0, 2);
                bool mine = attempt < 125;
                if (mine)
                {
                    if (alongX) { j = street; way = Random.value < 0.5f ? 1 : 3; }
                    else { i = street; way = Random.value < 0.5f ? 0 : 2; }
                }
                if (!city.HasStreet(i, j, way)) continue;
                float part = Random.Range(0.05f, 0.85f);
                int toI = i, toJ = j;
                City.Step(ref toI, ref toJ, way);
                Vector3 inset = City.Ways[way] * City.StopLine;      // полоса начинается и кончается у стоп-линий
                Vector3 spot = Vector3.Lerp(city.Node(i, j) + inset, city.Node(toI, toJ) - inset, part) + City.Right(way) * City.LaneOffset(lane);
                float distance = Vector3.Distance(spot, session.car.transform.position);
                if (distance < nearest || distance > (mine ? Mathf.Max(Far, 270f) : Far)) continue;
                if (mine && front && !Ahead(spot)) continue;
                if (attempt < 130 && Left(spot - session.car.transform.position)) continue;      // сначала ищем место по ходу движения
                if (hidden && distance < 165f && Vector3.Dot(view.forward, (spot - view.position).normalized) > 0.45f && !Covered(view.position, spot)) continue;
                bool free = true;
                foreach (Body other in bodies)
                    if (other.owner != car && (other.position - spot).sqrMagnitude < 10f * 10f) { free = false; break; }
                if (!free) continue;
                car.Begin(this, i, j, way, lane, part);
                return true;
            }
            return false;
        }

        // Точка закрыта домом.
        private static bool Covered(Vector3 from, Vector3 to) => Physics.Linecast(from, to + Vector3.up * 1.5f, 1, QueryTriggerInteraction.Ignore);

        // Перед нами стоит игрок, а не хвост потока.
        public bool PlayerBlocks(TrafficCar car)
        {
            Vector3 local = car.transform.InverseTransformPoint(session.car.transform.position);
            return local.z > 0f && local.z < 13f && Mathf.Abs(local.x) < 2.4f;
        }

        // Можно ли въезжать на перекрёсток: он пуст поперёк, встречных нет, и за ним есть место.
        public bool CrossingBusy(TrafficCar me, int i, int j, int way, int newWay, Vector3 exit)
        {
            bool turningLeft = newWay == (way + 3) % 4;
            foreach (TrafficCar other in cars)
            {
                if (other == me || !other.gameObject.activeSelf || other.Loose) continue;
                if (other.Crosses(i, j) && other.ComesAcross(way)) return true;
                if (turningLeft && other.Oncoming(i, j, (way + 2) % 4)) return true;
            }
            Vector3 along = City.Ways[newWay], side = City.Right(newWay);
            foreach (Body body in bodies)
            {
                Vector3 apart = body.position - exit;     // смотрим только свою полосу: рядом ждут встречные
                if (body.owner != me && body.velocity.sqrMagnitude < 4f && Mathf.Abs(Vector3.Dot(apart, side)) < 1.9f && Mathf.Abs(Vector3.Dot(apart, along)) < 5.5f) return true;
            }
            return false;
        }

        private void Start()
        {
            foreach (TrafficCar car in cars) CarLights.MarkCar(car.gameObject);
            CarLights.SortAll();
        }

        private bool lampReady;
        private Color originalEmission;

        private void OnDestroy()
        {
            if (lampReady && headlight != null) headlight.SetColor(EmissionId, originalEmission);
        }

        private void Update()
        {
            // Здесь, а не вместе с физикой: в меню время стоит, а машины должны исчезнуть.
            int wanted = Wanted();
            if (wanted != Count && !Puppet) Fill(wanted);
            bool night = session.dayTime.Dusk;
            if (!lampReady || Night != night)
            {
                if (!lampReady) originalEmission = headlight.GetColor(EmissionId);
                lampReady = true;
                Night = night;
                headlight.SetColor(EmissionId, Night ? CarVisual.LampGlow : Color.black);
            }
            if (Count == 0 && !Puppet) return;
            Vector3 center = session.chaseCamera.transform.position;
            float reach = GameOptions.TrafficLightReach;
            foreach (TrafficCar car in cars)
            {
                if (!car.gameObject.activeSelf) continue;
                bool lightOn = Night && (car.transform.position - center).sqrMagnitude < reach * reach;
                if (car.headlight.enabled != lightOn) car.headlight.enabled = lightOn;
            }
        }
    }
}
