using UnityEngine;

namespace ApexRacing
{
    // Дым из-под шин и пыль с обочины.
    [RequireComponent(typeof(Vehicle))]
    public class TireEffects : MonoBehaviour
    {
        public Material smokeMaterial;

        private const float FullRate = 50f;     // клубов в секунду на колесо
        public static float Thick { get; set; } = 1f;      // для съёмки: дым гуще обычного
        private static readonly Color Smoke = new Color(0.86f, 0.87f, 0.9f);
        private static readonly Color Dust = new Color(0.60f, 0.52f, 0.41f);

        public int ParticleCount => particles.particleCount;

        private Vehicle vehicle;
        private ParticleSystem particles;
        private readonly float[] waiting = new float[4], air = new float[4];   // недовыпущенные клубы и время в воздухе

        private void Awake()
        {
            vehicle = GetComponent<Vehicle>();
            particles = Create();
        }

        // Насколько сильно колесо дымит: 0..1. Нужна и скорость скольжения, и вес на колесе.
        public static float SmokeAmount(Wheel wheel)
        {
            if (!wheel.grounded || wheel.slip < 1f) return 0f;
            return Mathf.InverseLerp(2.5f, 11f, wheel.slideSpeed) * Mathf.Clamp01(wheel.load / 2200f);
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector3 carSpeed = vehicle.Body.linearVelocity;
            for (int i = 0; i < 4; i++)
            {
                Wheel wheel = vehicle.Wheels[i];
                bool dirt = wheel.surfaceGrip < Rally.DirtBelow;
                float amount = dirt
                    ? wheel.grounded ? Mathf.InverseLerp(4f, 25f, carSpeed.magnitude + wheel.slideSpeed) * 0.6f : 0f
                    : SmokeAmount(wheel);
                if (!wheel.grounded) air[i] += dt;
                else
                {
                    if (air[i] > 0.25f && dirt) waiting[i] += 14f;      // приземлились: пыль столбом
                    air[i] = 0f;
                }
                if (amount <= 0.02f) { waiting[i] = 0f; continue; }

                waiting[i] += FullRate * Mathf.Lerp(0.35f, 1f, amount) * GameOptions.SmokeRate * Thick * dt;
                Vector3 tread = vehicle.RollDirection(wheel) * (-wheel.spinSpeed * wheel.Radius * 0.12f); // шина отбрасывает дым назад
                for (; waiting[i] >= 1f; waiting[i] -= 1f)
                {
                    Vector3 spread = Random.insideUnitSphere;
                    spread.y = Mathf.Abs(spread.y);
                    Color color = (dirt ? Dust : Smoke) * DayTime.SmokeLight;
                    // На месте весь дым копится в одной точке, поэтому там каждый клуб прозрачнее.
                    color.a = (dirt ? Mathf.Lerp(0.14f, 0.42f, amount / 0.6f) : Mathf.Lerp(0.08f, 0.55f, amount) * Mathf.Lerp(0.4f, 1f, carSpeed.magnitude / 12f)) * Random.Range(0.8f, 1.1f);
                    // Точка сдвигается вдоль пути за кадр, иначе на скорости дым шёл бы отдельными пучками.
                    var emit = new ParticleSystem.EmitParams
                    {
                        position = wheel.contactPoint - carSpeed * (Random.value * dt) + spread * 0.18f + Vector3.up * 0.1f,
                        velocity = tread + carSpeed * 0.18f + spread * 0.9f + Vector3.up * 0.35f,
                        startSize = Random.Range(0.55f, 0.95f) * Mathf.Lerp(0.8f, 1.25f, amount),
                        startLifetime = Random.Range(1.6f, 3.4f) * (dirt ? 1.3f : 1f) * Mathf.Lerp(0.7f, 1.15f, amount),
                        rotation = Random.Range(0f, 360f),
                        angularVelocity = Random.Range(-28f, 28f),
                        startColor = new Color(color.r, color.g, color.b, Mathf.Min(0.8f, color.a * Thick))
                    };
                    particles.Emit(emit, 1);
                }
            }
        }

        // Перемотали: старый дым сюда не относится.
        public void Clear() => particles.Clear();

        private void OnDestroy()
        {
            if (particles != null) Destroy(particles.gameObject);
        }

        private ParticleSystem Create()
        {
            var item = new GameObject("Tire Smoke");
            item.SetActive(false); // настройки задаём до запуска
            var system = item.AddComponent<ParticleSystem>();
            var main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.maxParticles = 1400;
            main.playOnAwake = true;
            main.loop = true;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;

            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(6f, new AnimationCurve(
                new Keyframe(0f, 0.17f, 0f, 2.2f), new Keyframe(0.35f, 0.62f), new Keyframe(1f, 1f)));

            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.07f), new GradientAlphaKey(0.55f, 0.4f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            var slow = system.limitVelocityOverLifetime; // воздух быстро тормозит дым
            slow.enabled = true;
            slow.limit = 0.8f;
            slow.dampen = 0.09f;

            var frames = system.textureSheetAnimation; // четыре разных клуба на одной картинке
            frames.enabled = true;
            frames.numTilesX = frames.numTilesY = 2;
            frames.animation = ParticleSystemAnimationType.WholeSheet;
            frames.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
            frames.frameOverTime = new ParticleSystem.MinMaxCurve(0f);

            var look = item.GetComponent<ParticleSystemRenderer>();
            look.sharedMaterial = smokeMaterial;
            look.sortMode = ParticleSystemSortMode.Distance;
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            look.receiveShadows = false;
            look.maxParticleSize = 3f;
            item.SetActive(true);
            return system;
        }
    }
}
