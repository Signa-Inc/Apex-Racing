using System.Collections.Generic;
using UnityEngine;

namespace ApexRacing
{
    // Удары машины: сносит столбы и урны, а звук и осколки зависят от того, во что попали.
    [RequireComponent(typeof(Vehicle), typeof(CarAudio))]
    public class CarImpacts : MonoBehaviour
    {
        [System.Serializable]
        public class Hits
        {
            public Matter matter;
            public AudioClip[] small, big;           // несколько записей: одна и та же не звучит дважды подряд
        }

        public Hits[] hits;

        public int Broken { get; private set; }
        public Matter LastMatter { get; private set; }
        public event System.Action<Vector3, Vector3, Matter, Color, float> Struck;   // место, скорость, материал, цвет, сила 0..1

        private Vehicle vehicle;
        private CarAudio sound;
        private Collider[] shapes;
        private readonly Collider[] found = new Collider[24];
        private readonly List<(LooseProp prop, float until)> passing = new List<(LooseProp, float)>();
        private readonly Dictionary<LooseProp, (float since, float seen)> pushed = new Dictionary<LooseProp, (float, float)>();
        public static bool DropsPushed = true;       // выключает только проверка, чтобы сравнить
        private readonly float[] lastTime = new float[8];
        private readonly int[] lastTake = new int[16];

        private void Awake()
        {
            vehicle = GetComponent<Vehicle>();
            sound = GetComponent<CarAudio>();
            shapes = GetComponentsInChildren<Collider>();
        }

        private void FixedUpdate()
        {
            LetGo();
            Vector3 velocity = vehicle.Body.linearVelocity;
            float speed = velocity.magnitude;
            if (speed < 0.8f) return;
            foreach (Collider shape in shapes)
            {
                // Смотрим на шаг вперёд: предмет падает раньше, чем машина в него упрётся.
                var box = shape as BoxCollider;
                if (box == null || !box.enabled) continue;
                Vector3 half = Vector3.Scale(box.size, box.transform.lossyScale) * 0.5f + new Vector3(0.05f, 0.1f, 0.05f);
                Vector3 center = box.transform.TransformPoint(box.center) + velocity * (Time.fixedDeltaTime * 1.6f);
                int count = Physics.OverlapBoxNonAlloc(center, half, found, box.transform.rotation, GameOptions.PropMask, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    LooseProp prop = found[i].GetComponentInParent<LooseProp>();
                    if (prop == null) continue;
                    if (prop.Standing) Hit(prop, velocity, speed, center);
                    else if (prop.tall) Pass(prop, 1e9f);
                    else if (DropsPushed && speed > 5f) Push(prop);
                }
            }
        }

        private void Hit(LooseProp prop, Vector3 velocity, float speed, Vector3 center)
        {
            Vector3 toward = prop.transform.position - transform.position;
            toward.y = 0f;
            float into = Vector3.Dot(velocity, toward.normalized);
            if (into < 0.3f || speed < prop.strength) return;
            Vector3 point = Vector3.Lerp(prop.transform.position + Vector3.up * 0.5f, center, 0.3f);
            prop.Break(velocity, transform.position);
            Pass(prop, prop.tall ? 1e9f : Time.time + 0.45f);
            // Предмет забирает часть хода машины: конус — ничего, столб — заметно.
            float mass = vehicle.Spec.body.mass, share = Mathf.Min(0.2f, prop.mass * 0.45f / (mass + prop.mass)), lost = Mathf.Min(speed * 0.5f, speed * share + prop.strength * 0.06f);
            vehicle.Body.linearVelocity -= velocity / speed * lost;
            Broken++;
            float power = Mathf.Clamp01(Mathf.InverseLerp(1f, 22f, speed) * Mathf.Lerp(0.45f, 1f, Mathf.InverseLerp(1f, 60f, prop.mass)) + 0.1f);
            Play(prop.matter, power);
            Struck?.Invoke(point, velocity, prop.matter, prop.Tint, power);
        }

        // Лежачую мелочь машина толкает недолго: иначе конус застревает перед бампером и едет с ней весь круг.
        private void Push(LooseProp prop)
        {
            float now = Time.time;
            if (!pushed.TryGetValue(prop, out (float since, float seen) touch) || now - touch.seen > 0.25f) touch.since = now;
            touch.seen = now;
            pushed[prop] = touch;
            if (now - touch.since < 0.3f) return;
            pushed.Remove(prop);
            Pass(prop, now + 0.45f);
        }

        // Пока сбитое отлетает, машина его не цепляет.
        private void Pass(LooseProp prop, float until)
        {
            foreach ((LooseProp known, float _) in passing) if (known == prop) return;
            passing.Add((prop, until));
            Ignore(prop, true);
        }

        private void Ignore(LooseProp prop, bool on)
        {
            foreach (Collider mine in shapes)
                foreach (Collider other in prop.Shapes)
                    if (mine != null && other != null && mine.enabled && mine.gameObject.activeInHierarchy && other.gameObject.activeInHierarchy) Physics.IgnoreCollision(mine, other, on);
        }

        private void LetGo()
        {
            for (int i = passing.Count - 1; i >= 0; i--)
            {
                (LooseProp prop, float until) = passing[i];
                bool clear = prop == null || prop.Standing || Time.time > until && (prop.transform.position - transform.position).sqrMagnitude > 16f;
                if (!clear) continue;
                if (prop != null) Ignore(prop, false);
                passing.RemoveAt(i);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision.contactCount == 0) return;
            float hit = collision.impulse.magnitude / vehicle.Spec.body.mass;       // м/с, на сколько удар изменил скорость
            ContactPoint contact = collision.GetContact(0);
            LooseProp prop = contact.otherCollider.GetComponentInParent<LooseProp>();
            if (prop != null && !prop.Standing) hit = Mathf.Max(hit, Mathf.Min(2.5f, collision.relativeVelocity.magnitude * 0.12f));   // лёгкая урна тоже гремит
            if (hit < 0.25f) return;
            Matter matter = Solid.Of(contact.otherCollider, contact.point);
            if (contact.normal.y > 0.7f && prop == null) matter = Matter.Metal;     // днищем о землю
            float power = Mathf.InverseLerp(0.1f, 6f, hit);
            Play(matter, power);
            if (hit > 0.8f) Struck?.Invoke(contact.point, vehicle.Body.linearVelocity, matter, Color.gray, power);
        }

        private void Play(Matter matter, float power)
        {
            LastMatter = matter;
            int index = (int)matter;
            if (Time.time - lastTime[index] < 0.09f) return;
            lastTime[index] = Time.time;
            Hits set = System.Array.Find(hits, h => h.matter == matter);
            if (set == null) return;
            bool big = power > 0.42f;
            AudioClip[] takes = big ? set.big : set.small;
            int slot = index * 2 + (big ? 1 : 0), take = Random.Range(0, takes.Length - 1);
            if (take >= lastTake[slot]) take++;
            lastTake[slot] = take;
            sound.PlayHit(takes[take], Mathf.Lerp(0.3f, 1f, power));
        }

        public void ResetHits()
        {
            foreach ((LooseProp prop, float _) in passing) if (prop != null) Ignore(prop, false);
            passing.Clear();
            pushed.Clear();
        }
    }
}
