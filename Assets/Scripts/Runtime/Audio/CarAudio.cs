using System.Collections.Generic;
using UnityEngine;

namespace ApexRacing
{
    // Голос машины. Мотор записан слоями на разных оборотах, под газом и без: соседние слои плавно перетекают друг в друга.
    [RequireComponent(typeof(Vehicle))]
    public class CarAudio : MonoBehaviour
    {
        // Набор записей одного мотора. У каждой машины свой.
        [System.Serializable]
        public class Voice
        {
            public string id;
            public float[] rpm;                  // обороты каждого слоя, по возрастанию
            public AudioClip[] on, off;          // под нагрузкой и на сбросе газа
        }

        public Voice[] voices;
        public AudioClip squeal, scrub, grass, roll, wind, turbo, nitro, scrape;
        public AudioClip blowoff, shift;
        public AudioClip[] cracks, bangs;           // треск и громкие отстрелы

        // Нрав выхлопа: сколько тресков в секунду на сбросе, как часто среди них громкий отстрел и какой он силы.
        private struct Temper
        {
            public float crackle, bangShare, power, pitch, whistle;
            public Temper(float crackle, float bangShare, float power, float pitch, float whistle)
            {
                this.crackle = crackle; this.bangShare = bangShare; this.power = power; this.pitch = pitch; this.whistle = whistle;
            }
        }

        private static readonly Dictionary<string, Temper> Tempers = new Dictionary<string, Temper>
        {
            // Моторы без турбин и обычные машины почти не стреляют: отстрел — редкая приправа, а не пулемёт.
            ["s15"] = new Temper(5f, 0.18f, 0.8f, 1.08f, 0.13f),
            ["r34"] = new Temper(4f, 0.22f, 0.85f, 0.95f, 0.15f),
            ["supra"] = new Temper(3.2f, 0.3f, 0.95f, 0.82f, 0.19f),
            ["m5e34"] = new Temper(1.5f, 0f, 0.6f, 1.12f, 0f),
            ["p911"] = new Temper(4.5f, 0.06f, 0.65f, 1.2f, 0f),
            ["s1"] = new Temper(8f, 0.4f, 1f, 1f, 0.22f),              // раллийная группа B: ей положено
            ["ae86"] = new Temper(5f, 0.05f, 0.75f, 1.3f, 0f),
            ["rx7"] = new Temper(9f, 0.45f, 0.95f, 1.15f, 0.2f),       // роторный мотор стреляет чаще всех
            ["r35"] = new Temper(4.5f, 0.3f, 0.95f, 0.9f, 0.2f),
            ["m5f90"] = new Temper(4f, 0.25f, 0.9f, 0.78f, 0.12f),
            ["vaz2107"] = new Temper(6f, 0.4f, 0.8f, 1.05f, 0.22f),
            ["gt500"] = new Temper(3f, 0.2f, 1f, 0.72f, 0.06f),
            ["gt3"] = new Temper(5f, 0.06f, 0.75f, 1.32f, 0f),
            ["turbos"] = new Temper(4.5f, 0.25f, 0.9f, 1f, 0.22f),
            ["f40"] = new Temper(6.5f, 0.45f, 0.95f, 1.02f, 0.24f),
            ["chiron"] = new Temper(1.4f, 0.1f, 0.75f, 0.7f, 0.2f),
            ["laferrari"] = new Temper(4f, 0.08f, 0.7f, 1.25f, 0f),
            ["revuelto"] = new Temper(5f, 0.2f, 0.9f, 1.05f, 0f),
            ["gemera"] = new Temper(1.5f, 0.12f, 0.8f, 0.85f, 0.18f),
            ["p1"] = new Temper(4.5f, 0.2f, 0.85f, 1f, 0.2f),
            ["zonda"] = new Temper(4.5f, 0.18f, 0.9f, 1.1f, 0f)
        };

        public event System.Action<float> Popped;   // отстрел в выхлопе: до 0,5 — треск, около 1 — громкий удар с пламенем
        public bool distant;                        // чужая машина: звук идёт от неё и слабеет вдали
        public static bool Muted { get; set; }      // меню открыто поверх едущей физики

        // Громкость мотора и дороги по отдельности, 0..1.
        public static float EngineVolume { get => engineVolume; set => Save("volume-engine", engineVolume = Mathf.Clamp01(value)); }
        public static float RoadVolume { get => roadVolume; set => Save("volume-road", roadVolume = Mathf.Clamp01(value)); }
        private static float engineVolume = 1f, roadVolume = 1f;

        public static void LoadVolumes()
        {
            engineVolume = DemoRun.Active ? 1f : PlayerPrefs.GetFloat("volume-engine", 1f);
            roadVolume = DemoRun.Active ? 1f : PlayerPrefs.GetFloat("volume-road", 1f);
        }

        private static void Save(string key, float value)
        {
            if (!DemoRun.Active) PlayerPrefs.SetFloat(key, value);
        }

        // В повторе камера стоит у дороги: машина игрока вдали должна звучать тише.
        private float loudness = 1f;
        public float Loudness
        {
            get => loudness;
            set { loudness = value; shots.volume = blasts.volume = value; }
        }

        private readonly Dictionary<AudioSource, float> levels = new Dictionary<AudioSource, float>();
        private HashSet<AudioSource> roadLoops;
        private Vehicle vehicle;
        private Voice voice;
        private float[] engineRpm;
        private AudioSource[] on, off;
        private AudioSource squealLoop, scrubLoop, grassLoop, rollLoop, windLoop, turboLoop, nitroLoop, scrapeLoop, hornLoop, shots, blasts;
        public AudioClip hornSound;                 // только у машины игрока
        private Temper temper;
        private float load, lastThrottle, highestBoost, popsUntil, nextPop, bangAt, scrapeSpeed, wander, wanderTo, wanderTime;
        private int lastGear = 1, nextHit;
        private AudioSource[] hitSources;       // несколько, чтобы каждый удар держал свою высоту

        private void Awake()
        {
            vehicle = GetComponent<Vehicle>();
            voice = voices[0];
            temper = Tempers[voice.id];
            engineRpm = voice.rpm;
            on = new AudioSource[engineRpm.Length];
            off = new AudioSource[engineRpm.Length];
            for (int i = 0; i < engineRpm.Length; i++)
            {
                on[i] = Loop(voice.on[i]);
                off[i] = Loop(voice.off[i]);
            }
            squealLoop = Loop(squeal);
            scrubLoop = Loop(scrub);
            grassLoop = Loop(grass);
            rollLoop = Loop(roll);
            windLoop = Loop(wind);
            turboLoop = Loop(turbo);
            nitroLoop = Loop(nitro);
            scrapeLoop = Loop(scrape);
            roadLoops = new HashSet<AudioSource> { squealLoop, scrubLoop, grassLoop, rollLoop, windLoop, scrapeLoop };
            if (hornSound != null) hornLoop = Loop(hornSound);
            TuneHorn();
            shots = Single();
            blasts = Single();
            hitSources = new[] { Single(), Single(), Single() };
        }

        // Сигнал звучит, пока держат клавишу.
        private bool honking;
        public void Hold(bool on) => honking = on;
        // У каждой машины свой тон: у маленькой выше, у большой ниже.
        private void TuneHorn()
        {
            if (hornLoop == null) return;
            int seed = 0;
            foreach (char letter in voice.id) seed = seed * 31 + letter;
            hornLoop.pitch = 0.86f + Mathf.Abs(seed % 9) * 0.035f;
        }
        public float HornLevel => hornLoop == null ? 0f : hornLoop.volume;

        private AudioSource Single()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            Place(source);
            return source;
        }

        // Другая машина — другой мотор. Слоёв в каждом наборе поровну.
        public void UseVoice(string id)
        {
            Voice next = System.Array.Find(voices, v => v.id == id) ?? voices[0];
            if (next == voice) return;
            voice = next;
            TuneHorn();
            temper = Tempers[voice.id];
            engineRpm = voice.rpm;
            for (int i = 0; i < engineRpm.Length; i++)
            {
                Swap(on[i], voice.on[i]);
                Swap(off[i], voice.off[i]);
            }

            static void Swap(AudioSource source, AudioClip clip)
            {
                source.clip = clip;
                source.time = 0f;
                if (source.isActiveAndEnabled) source.Play();
            }
        }

        private void Place(AudioSource source)
        {
            if (!distant) return;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0.6f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = 5f;
            source.maxDistance = 220f;
            source.priority = 200;
        }

        private void OnEnable()
        {
            // После возвращения соперника на трассу петли звучат снова.
            foreach (AudioSource source in GetComponents<AudioSource>())
                if (source.loop && !source.isPlaying) source.Play();
        }

        private AudioSource Loop(AudioClip clip)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.volume = 0f;
            source.playOnAwake = false;
            Place(source);
            source.Play();
            source.time = Random.value * clip.length * 0.9f; // чтобы слои не звучали в одну фазу
            return source;
        }

        private void Update()
        {
            bool paused = Time.timeScale == 0f || Muted;
            if (AudioListener.pause != paused) AudioListener.pause = paused;
            if (paused) return;
            float dt = Time.deltaTime;
            UpdateEngine(dt);
            UpdateTires(dt);
            if (hornLoop != null) hornLoop.volume = Mathf.MoveTowards(hornLoop.volume, honking ? 0.6f * loudness : 0f, dt * 14f);
        }

        private void UpdateEngine(float dt)
        {
            Powertrain powertrain = vehicle.Powertrain;
            EngineSpec engine = vehicle.Spec.engine;
            float rpm = powertrain.Rpm;
            float wanted = Mathf.InverseLerp(0f, 0.55f * engine.TorqueAt(rpm), powertrain.EngineTorque);
            load = Mathf.Lerp(load, wanted, 1f - Mathf.Exp(-dt * 28f));

            float place = LayerPlace(engineRpm, rpm);
            float volume = Mathf.Lerp(0.37f, 1f, rpm / engine.limiterRpm) * Mathf.Lerp(0.55f, 1f, load);
            // Живой мотор не держит обороты и громкость идеально ровно.
            if (Time.time > wanderTime)
            {
                wanderTime = Time.time + Random.Range(0.08f, 0.35f);
                wanderTo = Random.Range(-1f, 1f);
            }
            wander = Mathf.Lerp(wander, wanderTo, 1f - Mathf.Exp(-dt * 7f));
            volume *= 1f + wander * 0.05f;
            float power = Mathf.Sqrt(load), coast = Mathf.Sqrt(1f - load);
            for (int i = 0; i < engineRpm.Length; i++)
            {
                float near = Mathf.Clamp01(1f - Mathf.Abs(place - i));
                float weight = Mathf.Sin(near * Mathf.PI * 0.5f) * volume; // сумма мощностей соседних слоёв постоянна
                float pitch = rpm / engineRpm[i] * (1f + wander * 0.0035f);
                pitch = Mathf.Clamp(pitch, 0.2f, 3f);
                on[i].volume = weight * power * Loudness * EngineVolume;
                on[i].pitch = pitch;
                off[i].volume = weight * coast * 0.85f * Loudness * EngineVolume;
                off[i].pitch = pitch;
            }

            bool hasTurbo = engine.turboShare > 0f;
            float boost = hasTurbo ? powertrain.Boost : 0f;
            Set(turboLoop, boost * boost * temper.whistle, Mathf.Lerp(0.45f, 1.15f, boost));
            Set(nitroLoop, Mathf.MoveTowards(Level(nitroLoop), powertrain.NitroActive ? 0.28f : 0f, dt * 3f), 1f);

            // Сброс газа: клапан стравливает наддув, а смесь догорает в трубе — выхлоп стреляет.
            float throttle = vehicle.throttle;
            highestBoost = Mathf.Max(highestBoost * Mathf.Exp(-dt * 2f), boost);
            if (lastThrottle > 0.6f && throttle <= 0.6f)
            {
                if (highestBoost > 0.55f) Shot(blowoff, EngineVolume * 0.6f * highestBoost, 0.08f);
                float speed01 = rpm / engine.limiterRpm;
                if (speed01 > 0.6f && powertrain.Gear != 0)
                {
                    popsUntil = Time.time + Mathf.Lerp(0.3f, 1.1f, Mathf.InverseLerp(0.6f, 1f, speed01));
                    nextPop = Time.time + Random.Range(0.05f, 0.12f);
                    if (speed01 > 0.75f && Random.value < temper.bangShare * 2f) bangAt = nextPop;
                }
            }
            lastThrottle = throttle;
            if (Time.time < popsUntil && throttle < 0.2f && Time.time >= nextPop)
            {
                // Паузы неровные: «бух — тр-тах — бух».
                nextPop = Time.time + Random.Range(0.35f, 1.8f) / temper.crackle;
                Backfire(Random.value < temper.bangShare);
            }
            // Отсечка: зажигание пропадает, смесь догорает в трубе.
            if (throttle > 0.9f && rpm > engine.limiterRpm * 0.985f && Time.time >= nextPop)
            {
                nextPop = Time.time + Random.Range(0.6f, 1.6f) / Mathf.Max(1f, temper.crackle * 0.6f);
                Backfire(Random.value < temper.bangShare * 0.4f);
            }
            if (bangAt > 0f && Time.time >= bangAt)
            {
                bangAt = 0f;
                Backfire(true);
            }

            if (powertrain.Gear != lastGear && powertrain.Gear != 0)
            {
                Shot(shift, EngineVolume * 0.4f, 0.06f);
                // Передача вверх под газом: короткий разрыв тяги и удар в выхлопе.
                if (powertrain.Gear > lastGear && lastGear > 0 && throttle > 0.6f && Random.value < temper.bangShare) bangAt = Time.time + 0.03f;
            }
            lastGear = powertrain.Gear;
        }

        public void Bang() => Backfire(true);      // постановочные отстрел и треск для съёмки
        public void Pop() => Backfire(false);
        public float Screech { get; set; } = 1f;   // для съёмки: визг резины громче обычного

        private void Backfire(bool big)
        {
            float power = big ? Random.Range(0.8f, 1f) : Random.Range(0.15f, 0.5f);
            AudioClip[] set = big ? bangs : cracks;
            blasts.pitch = temper.pitch * Random.Range(0.9f, 1.1f);
            power *= Random.Range(0.75f, 1f);
            blasts.PlayOneShot(set[Random.Range(0, set.Length)], EngineVolume * temper.power * power * (big ? 0.95f : 1.05f));
            Popped?.Invoke(power);
        }

        // Между какими слоями сейчас обороты: 2,3 — это слой 2 и немного слоя 3.
        public static float LayerPlace(float[] layers, float rpm)
        {
            if (rpm <= layers[0]) return 0f;
            for (int i = 1; i < layers.Length; i++)
                if (rpm < layers[i]) return i - 1 + Mathf.Log(rpm / layers[i - 1]) / Mathf.Log(layers[i] / layers[i - 1]);
            return layers.Length - 1;
        }

        private void UpdateTires(float dt)
        {
            float speed = vehicle.Body.linearVelocity.magnitude;
            float slide = 0f, rough = 0f, dirt = 0f, fastest = 0f;
            foreach (Wheel wheel in vehicle.Wheels)
            {
                if (!wheel.grounded) continue;
                if (wheel.surfaceGrip < Rally.DirtBelow) { dirt += 0.25f; continue; }
                float weight = Mathf.Clamp01(wheel.load / 4500f);
                // Визг начинается чуть раньше предела: по нему слышно, сколько сцепления осталось.
                slide += weight * Mathf.InverseLerp(0.85f, 1.5f, wheel.slip) * Mathf.InverseLerp(0.6f, 3.5f, wheel.slideSpeed);
                rough += weight * Mathf.InverseLerp(5f, 16f, wheel.slideSpeed);
                fastest = Mathf.Max(fastest, wheel.slideSpeed);
            }
            slide = Mathf.Clamp01(slide * 0.75f);
            rough = Mathf.Clamp01(rough * 0.75f);
            float follow = 1f - Mathf.Exp(-dt * 14f);
            Set(squealLoop, Mathf.Lerp(Level(squealLoop), slide * Mathf.Lerp(0.34f, 0.2f, rough) * Screech, follow),
                Mathf.Lerp(squealLoop.pitch, Mathf.Lerp(1.12f, 0.88f, rough) + 0.05f * slide, follow));
            Set(scrubLoop, Mathf.Lerp(Level(scrubLoop), rough * 0.42f, follow), Mathf.Lerp(0.85f, 1.2f, fastest / 25f));
            Set(grassLoop, Mathf.Lerp(Level(grassLoop), dirt * Mathf.Clamp01(speed / 18f) * 0.7f, follow), Mathf.Lerp(0.7f, 1.3f, speed / 40f));
            Set(rollLoop, (1f - dirt) * Mathf.Clamp01(speed / 45f) * 0.3f, Mathf.Lerp(0.7f, 1.25f, speed / 60f));
            Set(windLoop, Mathf.Clamp01(speed * speed / 4200f) * 0.5f, Mathf.Lerp(0.8f, 1.3f, speed / 75f));

            scrapeSpeed = Mathf.MoveTowards(scrapeSpeed, 0f, dt * 40f);
            Set(scrapeLoop, Mathf.Clamp01(scrapeSpeed / 15f) * 0.4f, 1f);
        }

        private float Level(AudioSource source) => levels.TryGetValue(source, out float level) ? level : 0f;

        private void Set(AudioSource source, float volume, float pitch)
        {
            levels[source] = volume;
            source.volume = volume * Loudness * (roadLoops.Contains(source) ? RoadVolume : EngineVolume);
            source.pitch = Mathf.Clamp(pitch, 0.2f, 3f);
        }

        // Машину переставили: старые удары, хлопки и переключения сюда не относятся.
        public void ResetSound()
        {
            shots.Stop();
            blasts.Stop();
            foreach (AudioSource source in hitSources) source.Stop();
            load = lastThrottle = highestBoost = popsUntil = nextPop = bangAt = scrapeSpeed = 0f;
            lastGear = vehicle.Powertrain.Gear;
            foreach (AudioSource source in new[] { squealLoop, scrubLoop, grassLoop, rollLoop, windLoop, turboLoop, nitroLoop, scrapeLoop })
                Set(source, 0f, 1f);
        }

        // Одиночный звук каждый раз чуть другой: громкость и высота случайны.
        private void Shot(AudioClip clip, float volume, float spread)
        {
            shots.pitch = Random.Range(1f - spread, 1f + spread);
            shots.PlayOneShot(clip, volume * (1f - Random.value * 0.35f));
        }

        public void PlayHit(AudioClip clip, float volume)
        {
            AudioSource source = hitSources[nextHit++ % hitSources.Length];
            source.pitch = Random.Range(0.9f, 1.1f);
            source.volume = loudness;
            source.PlayOneShot(clip, RoadVolume * volume * (1f - Random.value * 0.3f));
        }

        private void OnCollisionStay(Collision collision)
        {
            if (collision.rigidbody == null && collision.collider.GetComponentInParent<LooseProp>() == null) scrapeSpeed = Mathf.Max(scrapeSpeed, collision.relativeVelocity.magnitude);
        }

        private void OnDisable() => AudioListener.pause = false;
    }
}
