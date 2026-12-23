using UnityEngine;

namespace ApexRacing
{
    // Светофоры всего города переключаются вместе: сначала едут вдоль Z, потом вдоль X.
    public class TrafficLights : MonoBehaviour
    {
        public enum Signal { Red, Yellow, Green }

        public Material[] alongZ, alongX;       // красный, жёлтый, зелёный

        private const float Go = 14f, Slow = 3f, Clear = 2f, Half = Go + Slow + Clear;
        private static readonly Color[] Glow = { new Color(6f, 0.25f, 0.12f), new Color(5f, 2.6f, 0.2f), new Color(0.3f, 5f, 1.9f) };
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private float clock;
        private Signal shownZ, shownX;

        private void Start() => Show(true);

        // В повторе часы ставит запись.
        public bool Puppet { get; set; }
        public float Clock
        {
            get => clock;
            set { clock = value; Show(false); }
        }

        private void FixedUpdate()
        {
            if (Puppet) return;
            clock = Mathf.Repeat(clock + Time.fixedDeltaTime, Half * 2f);
            Show(false);
        }

        // Сигнал для машины, которая едет в эту сторону. Пути 0 и 2 — вдоль Z.
        public Signal For(int way) => At(way % 2 == 0 ? clock : Mathf.Repeat(clock - Half, Half * 2f));

        public const float Cycle = Half * 2f;
        public static Signal At(float time) => time < Go ? Signal.Green : time < Go + Slow ? Signal.Yellow : Signal.Red;

        private void Show(bool force)
        {
            Signal z = For(0), x = For(1);
            if (!force && z == shownZ && x == shownX) return;
            shownZ = z;
            shownX = x;
            for (int i = 0; i < 3; i++)
            {
                alongZ[i].SetColor(EmissionId, (int)z == i ? Glow[i] : Color.black);
                alongX[i].SetColor(EmissionId, (int)x == i ? Glow[i] : Color.black);
            }
        }
    }
}
