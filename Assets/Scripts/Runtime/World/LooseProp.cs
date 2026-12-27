using System.Collections.Generic;
using UnityEngine;

namespace ApexRacing
{
    // Предмет, который можно сбить: конус, веха, урна, скамейка, фонарь, светофор.
    // Стоит неподвижно, пока его не ударят сильнее, чем он держится. Возвращается на место, когда машину переставили или начался новый заезд.
    // Помнит, где побывал: в повторе он падает там же и тогда же.
    public class LooseProp : MonoBehaviour
    {
        public Matter matter = Matter.Plastic;
        public float mass = 2f;                      // кг
        public float strength;                       // м/с: медленнее этого машина упрётся, а не снесёт
        public bool tall;                            // столб: подламывается у основания и падает, машина проходит под ним
        public Light lamp;                           // гаснет вместе с упавшим фонарём
        public Material dead;                        // чем заменить светящиеся части (все материалы, кроме первого)
        public ParticleSystem jet;                   // вода из сбитого гидранта

        public bool Standing { get; private set; } = true;
        public Collider[] Shapes { get; private set; }
        public Color Tint { get; private set; } = Color.gray;
        public static int Fallen { get; private set; }

        private struct Moment
        {
            public int frame;                        // номер записи повтора
            public Vector3 position;
            public Quaternion rotation;
        }

        private static readonly List<LooseProp> all = new List<LooseProp>();
        private static readonly HashSet<LooseProp> tracked = new HashSet<LooseProp>();
        private List<Moment> track;
        private Vector3 place;
        private Quaternion turn;
        private Rigidbody body;
        private MeshRenderer shine;
        private Material[] alive;
        private float lampPower;
        private bool dark;
        private Moment live;
        private Vector3 liveVelocity, liveAngular;

        private void Awake()
        {
            place = transform.position;
            turn = transform.rotation;
            Shapes = GetComponentsInChildren<Collider>();
            shine = GetComponentInChildren<MeshRenderer>();
            if (shine != null)
            {
                alive = shine.sharedMaterials;
                if (alive[0].HasProperty("_BaseColor")) Tint = alive[0].GetColor("_BaseColor");
            }
            if (lamp != null) lampPower = lamp.intensity;
            all.Add(this);
        }

        private void OnDestroy()
        {
            tracked.Remove(this);
            all.Remove(this);
        }

        // Снесли. velocity — скорость машины, push — какую часть её предмет получает.
        public void Break(Vector3 velocity, Vector3 hit)
        {
            if (!Standing) return;
            Standing = false;
            track ??= new List<Moment>();
            tracked.Add(this);
            Fallen++;
            if (body == null)
            {
                body = gameObject.AddComponent<Rigidbody>();
                body.mass = mass;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.linearDamping = 0.05f;
                body.angularDamping = tall ? 0.4f : 0.15f;
                body.maxAngularVelocity = 25f;
            }
            body.isKinematic = false;
            float speed = velocity.magnitude;
            Vector3 way = speed > 0.1f ? velocity / speed : Vector3.forward, side = Vector3.Cross(Vector3.up, way);
            if (tall)
            {
                // Основание выбивает вперёд, верхушка отстаёт: столб ложится за машиной.
                body.linearVelocity = velocity * 0.35f + Vector3.up * Mathf.Min(2.2f, 0.5f + speed * 0.06f) + side * Random.Range(-0.6f, 0.6f);
                body.angularVelocity = side * -Mathf.Clamp(speed * 0.13f, 0.9f, 4.2f) + Vector3.up * Random.Range(-0.8f, 0.8f);
            }
            else
            {
                float aside = Mathf.Clamp(Vector3.Dot(transform.position - hit, side), -1f, 1f);
                float light = Mathf.InverseLerp(180f, 3f, mass);          // лёгкое улетает дальше и выше
                body.linearVelocity = velocity * Mathf.Lerp(0.85f, 1.15f, light) + side * (aside * speed * 0.25f) + Vector3.up * (speed * Mathf.Lerp(0.06f, 0.16f, light) + 0.4f);
                body.angularVelocity = side * (speed * Mathf.Lerp(0.15f, 0.55f, light) * Random.Range(0.6f, 1.2f)) + Random.insideUnitSphere * (speed * 0.2f);
            }
            Darken(true);
            if (jet != null)
            {
                jet.transform.SetParent(null, true);
                jet.transform.rotation = Quaternion.LookRotation(Vector3.up);
                jet.Play();
            }
        }

        // Новое постоянное место: сюда предмет и вернётся.
        public void MoveTo(Vector3 position)
        {
            place = position;
            Put(position, turn);
        }

        private void Darken(bool on)
        {
            if (dark == on) return;
            dark = on;
            if (lamp != null) lamp.intensity = on ? 0f : lampPower;
            if (dead == null || shine == null) return;
            if (!on) { shine.sharedMaterials = alive; return; }
            var off = (Material[])alive.Clone();
            for (int i = 1; i < off.Length; i++) off[i] = dead;
            shine.sharedMaterials = off;
        }

        public static void PutAllBack()
        {
            foreach (LooseProp prop in all)
            {
                if (prop.Standing) continue;
                prop.body.isKinematic = true;
                prop.Put(prop.place, prop.turn);
                prop.Standing = true;
                prop.Darken(false);
                if (prop.jet == null) continue;
                prop.jet.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                prop.jet.transform.SetParent(prop.transform, true);
            }
            Fallen = 0;
        }

        private void Put(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
            if (body == null) return;
            body.position = position;
            body.rotation = rotation;
        }

        // --- Повтор ---

        public static void ForgetAll()
        {
            foreach (LooseProp prop in tracked) prop.track.Clear();
            tracked.RemoveWhere(prop => prop.Standing);
        }

        public static void RecordAll(int frame, int keep)
        {
            foreach (LooseProp prop in tracked)
            {
                List<Moment> track = prop.track;
                if (prop.Standing && track.Count == 0) continue;           // его ещё не трогали
                Vector3 position = prop.body.position;
                Quaternion rotation = prop.body.rotation;
                var now = new Moment { frame = frame, position = position, rotation = rotation };
                if (track.Count == 0) track.Add(new Moment { frame = Mathf.Max(0, frame - 1), position = prop.place, rotation = prop.turn });
                Moment last = track[track.Count - 1];
                if ((last.position - now.position).sqrMagnitude < 0.00001f && Quaternion.Angle(last.rotation, now.rotation) < 0.3f) continue;
                // Стоял и сдвинулся: отмечаем, до какого мгновения стоял.
                if (last.frame < frame - 1) track.Add(new Moment { frame = frame - 1, position = last.position, rotation = last.rotation });
                track.Add(now);
                if (track.Count > keep) track.RemoveRange(0, track.Count - keep);
            }
        }

        public static void Freeze()
        {
            foreach (LooseProp prop in all)
            {
                if (prop.body == null) continue;
                prop.live = new Moment { position = prop.body.position, rotation = prop.body.rotation };
                if (prop.Standing) continue;
                prop.liveVelocity = prop.body.linearVelocity;
                prop.liveAngular = prop.body.angularVelocity;
                prop.body.isKinematic = true;
            }
        }

        public static void ShowAll(int frame, float part)
        {
            foreach (LooseProp prop in tracked)
            {
                List<Moment> track = prop.track;
                if (track.Count == 0) continue;
                int low = 0, high = track.Count - 1;
                while (low < high)
                {
                    int middle = (low + high + 1) / 2;
                    if (track[middle].frame <= frame) low = middle;
                    else high = middle - 1;
                }
                Moment a = track[low];
                bool moving = low + 1 < track.Count && a.frame == frame && track[low + 1].frame == frame + 1 && (track[low + 1].position - a.position).sqrMagnitude < 4f;
                Moment b = moving ? track[low + 1] : a;
                prop.transform.SetPositionAndRotation(Vector3.Lerp(a.position, b.position, part), Quaternion.Slerp(a.rotation, b.rotation, part));
                prop.Darken((prop.transform.position - prop.place).sqrMagnitude > 0.01f || Quaternion.Angle(prop.transform.rotation, prop.turn) > 3f);
            }
        }

        public static void Unfreeze()
        {
            foreach (LooseProp prop in all)
            {
                if (prop.body == null) continue;
                prop.body.isKinematic = prop.Standing;
                prop.Put(prop.live.position, prop.live.rotation);
                prop.Darken(!prop.Standing);
                if (prop.Standing) continue;
                prop.body.linearVelocity = prop.liveVelocity;
                prop.body.angularVelocity = prop.liveAngular;
            }
        }
    }
}
