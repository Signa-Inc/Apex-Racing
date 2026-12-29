using System.Collections.Generic;
using UnityEngine;

namespace ApexRacing
{
    // Двигает колёса и руль, управляет фарами и стоп-сигналами, красит машину.
    [RequireComponent(typeof(Vehicle))]
    public class CarVisual : MonoBehaviour
    {
        private const float SteeringRatio = 11f;               // на сколько градусов поворачивается руль за градус колеса

        public CarModel[] models;      // первая — та, что видна сразу
        public bool simpleLights;      // у соперников фары без теней: каждая тень — ещё один проход видеокарты
        public Color brakeGlow = new Color(5f, 0.09f, 0.05f);

        public CarModel Model { get; private set; }

        // Фары и габариты: включает время суток, а игрок может переключить сам.
        public bool LightsOn { get; set; }
        public void ToggleLights() => LightsOn = !LightsOn;
        // Из салона тонировку не показываем: иначе ночью ничего не видно.
        public static bool Frozen { get; set; }                // время стоит ради снимка или повтора: стоп-сигналы должны гореть
        public bool InsideView { get; set; }
        public float DiscHeat { get; set; }                    // 0..1, раскалённость передних дисков

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int CoatId = Shader.PropertyToID("_ClearCoatMask");
        private static readonly float[] TintAlpha = { 0.3f, 0.66f, 0.93f, 1f };     // последняя — для моделей без салона

        private readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        private readonly Dictionary<string, List<Material>> variants = new Dictionary<string, List<Material>>();
        private readonly List<Light> neon = new List<Light>();
        private Vehicle vehicle;
        private Material coatedPaint, basicPaint;
        private Light brakeLamp;
        private Texture2D livery;
        private Color32[] mask, painted;
        private Texture2D maskOf;
        private string liveryKey;
        private int tint;

        private void Awake()
        {
            vehicle = GetComponent<Vehicle>();
            CopyMaterials();
            if (materials.TryGetValue("CarPaint", out Material paint))
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit");
                if (lit != null && paint.shader != lit)
                {
                    coatedPaint = new Material(paint);
                    basicPaint = new Material(paint);
                    basicPaint.DisableKeyword("_CLEARCOAT");
                    basicPaint.shader = lit;
                    ApplyPaintQuality();
                    GameOptions.Changed += ApplyPaintQuality;
                }
            }
            foreach (CarModel model in models) model.gameObject.SetActive(false);
            UseModel(models[0].id);
            foreach (float along in new[] { 1.35f, 0f, -1.35f }) neon.Add(Lamp("Neon", new Vector3(0f, 0.16f, along), 2.4f));
            // Светит назад и вниз, на дорогу: точечная лампа заливала красным весь зад светлых машин.
            brakeLamp = Lamp("Brake Lamp", new Vector3(0f, 0.65f, -2.65f), 6f);
            brakeLamp.type = LightType.Spot;
            brakeLamp.spotAngle = 140f;
            brakeLamp.innerSpotAngle = 30f;
            brakeLamp.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, -0.7f, -1f), Vector3.up);
            brakeLamp.color = new Color(1f, 0.06f, 0.03f);
            CarLights.MarkCar(gameObject);
            CarLights.Aim(brakeLamp, CarLights.World | CarLights.Cars);
            foreach (Light lamp in neon) CarLights.Aim(lamp, CarLights.World | CarLights.Cars);
        }

        // Ссылку на краску хранят все модели и временно скрытые материалы призрака.
        // Меняем её содержимое на месте, включая исходные ключевые слова и параметры лака.
        private void ApplyPaintQuality()
        {
            Material paint = materials["CarPaint"];
            Material target = GameOptions.ClearCoat ? coatedPaint : basicPaint;
            if (paint.shader == target.shader) return;
            if (target == basicPaint) paint.DisableKeyword("_CLEARCOAT");
            paint.shader = target.shader;
            paint.CopyPropertiesFromMaterial(target);
        }

        private static readonly HashSet<string> Mutable = new HashSet<string>
        {
            "CarPaint", "CarRim", "CarCaliper", "CarHeadlight", "Taillight", "CarGlassRed", "CarGlass", "CarDisc"
        };
        private readonly Dictionary<(string, int), Color> tones = new Dictionary<(string, int), Color>();
        private void CopyMaterials()
        {
            foreach (Renderer part in GetComponentsInChildren<Renderer>(true))
            {
                Material[] slots = part.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    string key = slots[i].name;
                    int space = key.IndexOf(' ');
                    if (!Mutable.Contains(space < 0 ? key : key.Substring(0, space))) continue;
                    if (!materials.TryGetValue(key, out Material copy))
                        materials[key] = copy = new Material(slots[i]) { name = key };
                    slots[i] = copy;
                }
                part.sharedMaterials = slots;
            }
        }

        // Показать другую машину. Характеристики меняет тот, кто вызывает.
        public void UseModel(string id)
        {
            CarModel next = System.Array.Find(models, m => m.id == id) ?? models[0];
            if (next == Model) return;
            if (solid.Count > 0) ShowGhost(null);
            if (Model != null) Model.gameObject.SetActive(false);
            Model = next;
            Model.gameObject.SetActive(true);
        }

        // Призрак: сквозь машину можно проехать, и рядом с игроком она становится прозрачной.
        private readonly Dictionary<Renderer, Material[]> solid = new Dictionary<Renderer, Material[]>();

        public void ShowGhost(Material material)
        {
            if (material != null == solid.Count > 0) return;
            if (material == null)
            {
                foreach (KeyValuePair<Renderer, Material[]> part in solid) part.Key.sharedMaterials = part.Value;
                solid.Clear();
                return;
            }
            foreach (Renderer part in Model.GetComponentsInChildren<Renderer>(true))
            {
                Material[] own = part.sharedMaterials, clear = new Material[own.Length];
                System.Array.Fill(clear, material);
                solid[part] = own;
                part.sharedMaterials = clear;
            }
        }

        private Light Lamp(string title, Vector3 place, float range)
        {
            var lamp = new GameObject(title, typeof(Light)).GetComponent<Light>();
            lamp.transform.SetParent(transform, false);
            lamp.transform.localPosition = place;
            lamp.type = LightType.Point;
            lamp.range = range;
            lamp.shadows = LightShadows.None;
            lamp.enabled = false;
            return lamp;
        }

        public void Apply(CarLook look)
        {
            if (materials.TryGetValue("CarPaint", out Material paint))
            {
                bool matte = look.finish == 2, stickers = look.livery > 0 && Model.liveryMask != null;
                if (stickers) PaintLivery(look.paint, look.second);
                void Paint(Material target)
                {
                    target.SetTexture(BaseMapId, stickers ? livery : null);
                    target.SetColor(BaseColorId, stickers ? Color.white : look.paint);
                    target.SetFloat(MetallicId, look.finish == 1 ? 0.5f : 0f);
                    target.SetFloat(SmoothnessId, matte ? 0.25f : 0.5f);
                    if (target.HasProperty(CoatId)) target.SetFloat(CoatId, matte ? 0f : 0.45f);
                }
                Paint(paint);
                if (coatedPaint != null)
                {
                    Paint(coatedPaint);
                    Paint(basicPaint);
                }
            }
            Tone("CarRim", BaseColorId, look.rims);
            Tone("CarCaliper", BaseColorId, look.calipers);
            tint = CarLibrary.Find(Model.id).HasCockpit ? Mathf.Clamp(look.tint, 0, CarLook.Tints.Length - 1) : TintAlpha.Length - 1;
            if (Model.wing != null) Model.wing.SetActive(look.wing);
            foreach (Light lamp in neon)
            {
                lamp.enabled = look.neon;
                lamp.color = look.neonColor;
                lamp.intensity = 9f;
            }
        }

        // Наклейки остались от модели, а цвета под ними — игрока.
        private void PaintLivery(Color main, Color second)
        {
            string key = ColorUtility.ToHtmlStringRGB(main.gamma) + ColorUtility.ToHtmlStringRGB(second.gamma);
            Texture2D liveryMask = Model.liveryMask;
            if (key == liveryKey && maskOf == liveryMask) return;
            liveryKey = key;
            if (maskOf != liveryMask)
            {
                maskOf = liveryMask;
                if (livery != null) Destroy(livery);
                mask = liveryMask.GetPixels32();
                painted = new Color32[mask.Length];
                livery = new Texture2D(liveryMask.width, liveryMask.height, TextureFormat.RGBA32, true) { name = "Livery", anisoLevel = 8 };
            }
            Color a = main.gamma, b = second.gamma;
            for (int i = 0; i < mask.Length; i++)
            {
                Color32 m = mask[i];
                painted[i] = new Color32((byte)Mathf.Min(255f, m.r * a.r + m.g * b.r + m.b), (byte)Mathf.Min(255f, m.r * a.g + m.g * b.g + m.b),
                    (byte)Mathf.Min(255f, m.r * a.b + m.g * b.b + m.b), 255);
            }
            livery.SetPixels32(painted);
            livery.Apply(true);
        }

        // Красит материал и его варианты: у разных моделей они называются «Taillight», «Taillight Plain» и так далее.
        private void Tone(string material, int property, Color color)
        {
            var key = (material, property);
            if (tones.TryGetValue(key, out Color previous) && previous.Equals(color)) return;
            tones[key] = color;
            if (!variants.TryGetValue(material, out List<Material> found))
            {
                variants[material] = found = new List<Material>();
                foreach (KeyValuePair<string, Material> pair in materials)
                    if (pair.Key == material || pair.Key.StartsWith(material + " ")) found.Add(pair.Value);
            }
            foreach (Material one in found) one.SetColor(property, color);
        }

        public float ParkedTurn { get; set; }     // в гараже передние колёса можно красиво вывернуть
        public float ParkedSpeed { get; set; } = 5f;   // как быстро они к этому идут; для съёмки — мгновенно
        public bool ShowBrake { get; set; }       // зажечь стоп-сигналы для кадра
        private float shownTurn;
        public bool Parked { get; set; }          // стоит в гараже: подвеска в покое, колёса прямо

        private void LateUpdate()
        {
            // На паузе показываем посадку сразу, чтобы изменения клиренса и развала были видны.
            bool frozen = Time.timeScale == 0f;
            float follow = frozen ? 1f : 1f - Mathf.Exp(-Time.deltaTime * 60f);
            Transform[] hubs = Model.hubs, rims = Model.rims;
            shownTurn = Parked ? Mathf.Lerp(shownTurn, ParkedTurn, 1f - Mathf.Exp(-Time.unscaledDeltaTime * ParkedSpeed)) : 0f;
            for (int i = 0; i < 4; i++)
            {
                Wheel wheel = vehicle.Wheels[i];
                float size = wheel.Radius / Model.wheelRadius;
                Vector3 hub = wheel.topLocal;
                hub.y = Mathf.Lerp(hubs[i].localPosition.y, Parked ? wheel.RestHubLocal : wheel.HubHeightLocal, Parked ? 1f : follow);
                hubs[i].localPosition = hub;

                float lean = wheel.axle.camber + wheel.axle.camberGain * (Parked ? 0f : wheel.compression - wheel.staticCompression);
                float side = wheel.isLeft ? 1f : -1f;
                hubs[i].localRotation = Quaternion.Euler(0f, Parked ? (i < 2 ? shownTurn : 0f) : wheel.steerAngle, 0f) * Quaternion.Euler(0f, 0f, side * lean);

                // Левое колесо развёрнуто лицом наружу, поэтому крутится в обратную сторону.
                rims[i].localRotation = wheel.isLeft
                    ? Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(-wheel.spinAngle, 0f, 0f)
                    : Quaternion.Euler(wheel.spinAngle, 0f, 0f);
                hubs[i].localScale = Vector3.one * size;
                rims[i].localScale = new Vector3(wheel.axle.tire.width / Model.tireWidth / size, 1f, 1f);
            }
            if (!simpleLights) Shader.SetGlobalMatrix(PlayerCarId, transform.worldToLocalMatrix);   // трава внутри машины не растёт
            float turn = (vehicle.Wheels[0].steerAngle + vehicle.Wheels[1].steerAngle) * 0.5f;
            if (Model.steering != null) Model.steering.localRotation = Quaternion.AngleAxis(turn * SteeringRatio, Model.steeringAxis);

            UpdateLights();
            if (!frozen) UpdateDiscs(Time.deltaTime);
        }

        private static readonly int PlayerCarId = Shader.PropertyToID("_PlayerCar");

        // Тёплый свет: стекло светится, но не превращается в белое пятно.
        public static readonly Color LampGlow = new Color(1.1f, 0.8f, 0.42f);

        private float roadLamp;
        private float roadShare = 1f, carPower, ahead = 45f, wall = 45f, lookTimer;
        private Light carLamp;
        private CarModel lampOf;

        // Фары приглушаются перед стеной, а машину впереди освещает отдельная лампа.
        private void LookAhead()
        {
            if (lampOf != Model)
            {
                lampOf = Model;
                if (carLamp != null) Destroy(carLamp.gameObject);
                foreach (Light lamp in Model.headlights) CarLights.Aim(lamp, CarLights.World);
                carLamp = CarLights.Make(Model.headlights[0], transform);
                lookTimer = 0f;
            }
            lookTimer -= Time.deltaTime;
            if (lookTimer <= 0f)
            {
                lookTimer = 0.08f;
                CarLights.Measure(transform, carLamp.transform.position, out ahead, out wall);
            }
            float quick = Time.timeScale == 0f ? 1f : 1f - Mathf.Exp(-Time.deltaTime * 9f);
            roadShare = Mathf.Lerp(roadShare, CarLights.ForRoad(wall), quick);
            carPower = Mathf.Lerp(carPower, CarLights.ForCar(ahead), quick);
            carLamp.intensity = carPower;
        }

        private void UpdateLights()
        {
            bool braking = ShowBrake || vehicle.brake > 0.05f && (Time.timeScale > 0f || Frozen);
            Color rear = braking ? brakeGlow : LightsOn ? new Color(0.9f, 0.02f, 0.012f) : Color.black;
            Tone("Taillight", EmissionId, rear);
            Tone("CarGlassRed", EmissionId, rear * 0.22f);
            // В гараже до стены и пола пара метров: дорожная яркость там слепит, поэтому фары горят вполнакала.
            Tone("CarHeadlight", EmissionId, !LightsOn ? Color.black : Parked ? LampGlow * 0.6f : LampGlow);
            if (LightsOn && !Parked) LookAhead();
            LightShadows shadows = GameOptions.HeadlightShadows && !simpleLights ? LightShadows.Soft : LightShadows.None;
            foreach (Light lamp in Model.headlights)
            {
                if (lamp.enabled != LightsOn) lamp.enabled = LightsOn;
                if (!LightsOn) continue;
                if (roadLamp <= 0f) roadLamp = lamp.intensity;
                float power = Parked ? 16f : roadLamp * roadShare;
                if (lamp.intensity != power) lamp.intensity = power;
                if (lamp.shadows != shadows) lamp.shadows = shadows;
            }
            bool beam = LightsOn && !Parked;
            if (carLamp != null && carLamp.enabled != beam) carLamp.enabled = beam;
            bool tail = braking || LightsOn;
            if (brakeLamp.enabled != tail) brakeLamp.enabled = tail;
            float brakePower = braking ? 2.6f : 0.2f;
            if (tail && brakeLamp.intensity != brakePower) brakeLamp.intensity = brakePower;
            Tone("CarGlass", BaseColorId, new Color(0.004f, 0.005f, 0.006f, InsideView ? 0.12f : TintAlpha[tint]));
        }

        // Долгое торможение раскаляет диски: сквозь спицы видно красное свечение.
        private void UpdateDiscs(float dt)
        {
            // В повторе нагрев берётся из записи.
            float work = vehicle.brake * vehicle.Body.linearVelocity.magnitude / 55f;
            if (!vehicle.Puppet) DiscHeat = Mathf.Clamp01(DiscHeat + (work * 0.4f - DiscHeat * 0.22f) * dt);
            // Светятся только после долгого торможения с большой скорости.
            float glow = Mathf.InverseLerp(0.5f, 1f, DiscHeat);
            Tone("CarDisc", EmissionId, new Color(4.5f, 0.75f, 0.1f) * (glow * glow));
        }

        private void OnDestroy()
        {
            GameOptions.Changed -= ApplyPaintQuality;
            if (coatedPaint != null) Destroy(coatedPaint);
            if (basicPaint != null) Destroy(basicPaint);
            foreach (Material material in materials.Values) Destroy(material);
            if (livery != null) Destroy(livery);
        }
    }
}
