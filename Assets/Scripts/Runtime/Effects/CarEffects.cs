using UnityEngine;

namespace ApexRacing
{
    // Огонь из выхлопа при сбросе газа и на азоте, искры при касании ограждения.
    [RequireComponent(typeof(Vehicle), typeof(CarAudio), typeof(CarVisual))]
    public class CarEffects : MonoBehaviour
    {
        public Material glowMaterial, chipMaterial;

        public void Set(Material glow, Material chip)
        {
            glowMaterial = glow;
            chipMaterial = chip;
        }

        public int Flames { get; private set; }
        public int Sparks { get; private set; }

        private static readonly Color Fire = new Color(1f, 0.42f, 0.1f), Nitro = new Color(0.25f, 0.5f, 1f);

        private Vehicle vehicle;
        private CarVisual visual;
        private CarAudio sound;
        private ParticleSystem fire, sparks, chips;
        private CarImpacts impacts;
        private Light flash;
        private float flashPower, nitroWaiting;

        private void Awake()
        {
            vehicle = GetComponent<Vehicle>();
            visual = GetComponent<CarVisual>();
            sound = GetComponent<CarAudio>();
            sound.Popped += Pop;
            fire = Create("Exhaust Fire", 240, 0f, 0f);
            fire.transform.SetParent(transform, false);
            sparks = Create("Sparks", 300, 1.1f, 0.055f);
            chips = Create("Chips", 260, 1f, 0f, true);
            impacts = GetComponent<CarImpacts>();
            if (impacts != null) impacts.Struck += Shatter;
            flash = new GameObject("Exhaust Flash", typeof(Light)).GetComponent<Light>();
            flash.transform.SetParent(transform, false);
            flash.type = LightType.Point;
            flash.range = 5f;
            flash.shadows = LightShadows.None;
            flash.enabled = false;
        }

        private void OnDestroy()
        {
            if (sound != null) sound.Popped -= Pop;
            if (sparks != null) Destroy(sparks.gameObject);
            if (chips != null) Destroy(chips.gameObject);
            if (impacts != null) impacts.Struck -= Shatter;
        }

        // Время остановилось, а пламя осталось бы гореть: гасим.
        public void Extinguish()
        {
            fire.Clear();
            flashPower = 0f;
            flash.enabled = false;
        }

        // Отстрел в выхлопе: язык пламени. power 0..1, у громкого удара он длинный.
        public void Pop(float power)
        {
            Flames++;
            int count = 5 + Mathf.RoundToInt(power * 9f);
            for (int i = 0; i < count; i++) Flame(Fire, Mathf.Lerp(1.5f, 6.5f, power), Mathf.Lerp(0.1f, 0.4f, power), i / (float)count);
            flash.color = Fire;
            flashPower = Mathf.Lerp(3f, 14f, power);
        }

        private void Flame(Color color, float speed, float size, float along)
        {
            Vector3 pipe = visual.Model.exhaust;
            FlameAt(pipe, color, speed, size, along);
            if (visual.Model.twinExhaust) FlameAt(new Vector3(-pipe.x, pipe.y, pipe.z), color, speed, size, along);
        }

        private void FlameAt(Vector3 pipe, Color color, float speed, float size, float along)
        {
            fire.Emit(new ParticleSystem.EmitParams
            {
                position = pipe + Vector3.back * (along * size * 1.4f) + Random.insideUnitSphere * 0.02f,
                velocity = Vector3.back * (speed * Random.Range(0.6f, 1f)) + Random.insideUnitSphere * 0.3f,
                startSize = size * Mathf.Lerp(1f, 0.45f, along) * Random.Range(0.8f, 1.2f),
                startLifetime = Random.Range(0.05f, 0.12f),
                rotation = Random.Range(0f, 360f),
                startColor = color
            }, 1);
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (vehicle.Powertrain.NitroActive)
            {
                nitroWaiting += dt * 90f;
                for (; nitroWaiting >= 1f; nitroWaiting -= 1f) Flame(Nitro, 5f, 0.15f, Random.value);
                flash.color = Nitro;
                flashPower = Mathf.Max(flashPower, 4f);
            }
            flashPower = Mathf.MoveTowards(flashPower, 0f, dt * 70f);
            if (flashPower <= 0.05f)
            {
                if (flash.enabled) flash.enabled = false;
                return;
            }
            // Вспышка без теней прошла бы сквозь кузов в салон, поэтому из салона её света не видно.
            Camera view = Camera.main;
            Vector3 eye = view != null ? transform.InverseTransformPoint(view.transform.position) : Vector3.back * 5f;
            bool inside = Mathf.Abs(eye.x) < 1f && eye.z > -1.5f && eye.z < 2f && eye.y < 1.6f;
            flash.enabled = !inside;
            flash.intensity = flashPower;
            flash.transform.localPosition = Vector3.Scale(visual.Model.exhaust, new Vector3(visual.Model.twinExhaust ? 0f : 1f, 1f, 1f)) + new Vector3(0f, 0.05f, -0.25f);
        }

        private void OnCollisionStay(Collision collision)
        {
            if (collision.rigidbody != null || Solid.Of(collision.collider, collision.GetContact(0).point) is Matter.Wood or Matter.Soft or Matter.Plastic) return; // дерево и пластик не искрят
            float speed = collision.relativeVelocity.magnitude;
            if (speed < 5f || collision.contactCount == 0) return;
            ContactPoint contact = collision.GetContact(Random.Range(0, collision.contactCount));
            if (contact.normal.y > 0.7f) return;     // днище о землю
            int count = Mathf.Min(6, 1 + (int)(speed / 7f));
            Vector3 along = vehicle.Body.GetPointVelocity(contact.point);
            for (int i = 0; i < count; i++)
            {
                Sparks++;
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = contact.point + contact.normal * 0.04f,
                    velocity = along * Random.Range(0.25f, 0.8f) + contact.normal * Random.Range(0.5f, 2.5f) + Random.insideUnitSphere * 2f + Vector3.up * Random.Range(0.3f, 2f),
                    startSize = Random.Range(0.02f, 0.045f),
                    startLifetime = Random.Range(0.25f, 0.8f),
                    startColor = Color.Lerp(new Color(1f, 0.55f, 0.15f), new Color(1f, 0.9f, 0.6f), Random.value)
                }, 1);
            }
        }

        private static readonly Color[] Bits =
        {
            new Color(0.5f, 0.48f, 0.45f), new Color(0.35f, 0.36f, 0.38f), new Color(0.42f, 0.28f, 0.16f), new Color(0.75f, 0.74f, 0.72f),
            new Color(0.4f, 0.42f, 0.43f), new Color(0.7f, 0.85f, 0.9f), new Color(0.75f, 0.8f, 0.84f), new Color(0.12f, 0.11f, 0.1f)
        };

        // Осколки того, во что попали. Металл ещё и искрит.
        private void Shatter(Vector3 point, Vector3 velocity, Matter matter, Color tint, float power)
        {
            Color color = Color.Lerp(Bits[(int)matter], tint, matter is Matter.Plastic or Matter.Tin or Matter.Wood ? 0.6f : 0f);
            int count = Mathf.RoundToInt(Mathf.Lerp(3f, matter == Matter.Soft ? 14f : 26f, power));
            for (int i = 0; i < count; i++)
                chips.Emit(new ParticleSystem.EmitParams
                {
                    position = point + Random.insideUnitSphere * 0.25f,
                    velocity = velocity * Random.Range(0.2f, 0.9f) + Random.insideUnitSphere * (1.5f + power * 3.5f) + Vector3.up * Random.Range(0.6f, 3.5f),
                    startSize3D = matter == Matter.Wood ? new Vector3(0.02f, 0.02f, Random.Range(0.08f, 0.3f)) : new Vector3(Random.Range(0.02f, 0.09f), Random.Range(0.01f, 0.04f), Random.Range(0.02f, 0.08f)),
                    startLifetime = Random.Range(0.7f, 1.6f),
                    rotation3D = Random.insideUnitSphere * 180f,
                    angularVelocity3D = Random.insideUnitSphere * 700f,
                    startColor = color * Random.Range(0.7f, 1.15f) + new Color(0f, 0f, 0f, 1f)
                }, 1);
            if (matter is not (Matter.Metal or Matter.Tin or Matter.Car)) return;
            for (int i = 0; i < count / 2; i++)
            {
                Sparks++;
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = point, velocity = velocity * Random.Range(0.3f, 0.9f) + Random.insideUnitSphere * 4f + Vector3.up * 1.5f,
                    startSize = Random.Range(0.02f, 0.045f), startLifetime = Random.Range(0.25f, 0.7f), startColor = new Color(1f, 0.75f, 0.35f)
                }, 1);
            }
        }

        private static Mesh cube;
        private static Mesh Cube()
        {
            if (cube != null) return cube;
            GameObject sample = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube = sample.GetComponent<MeshFilter>().sharedMesh;
            Destroy(sample);
            return cube;
        }

        private ParticleSystem Create(string title, int limit, float gravity, float stretch, bool solid = false)
        {
            var item = new GameObject(title);
            item.SetActive(false);
            var system = item.AddComponent<ParticleSystem>();
            var main = system.main;
            main.simulationSpace = stretch > 0f || solid ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.maxParticles = limit;
            main.gravityModifier = gravity;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.5f, 0.3f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var look = item.GetComponent<ParticleSystemRenderer>();
            look.sharedMaterial = glowMaterial;
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (stretch > 0f)
            {
                look.renderMode = ParticleSystemRenderMode.Stretch;
                look.velocityScale = stretch;
                look.lengthScale = 1f;
            }
            if (solid)
            {
                fade.enabled = false;
                main.startSize3D = main.startRotation3D = true;
                look.sharedMaterial = chipMaterial;
                look.renderMode = ParticleSystemRenderMode.Mesh;
                look.mesh = Cube();
                look.alignment = ParticleSystemRenderSpace.World;
                var bounce = system.collision;             // осколки отскакивают от дороги, а не проваливаются
                bounce.enabled = true;
                bounce.type = ParticleSystemCollisionType.World;
                bounce.quality = ParticleSystemCollisionQuality.Medium;
                bounce.collidesWith = 1;
                bounce.bounce = 0.35f;
                bounce.dampen = 0.35f;
            }
            item.SetActive(true);
            return system;
        }
    }
}
