using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ApexRacing
{
    // Время суток: небо, солнце, туман, отражения, фонари и фары. Гараж — ещё один набор света, внутри помещения.
    public class DayTime : MonoBehaviour
    {
        [Serializable]
        public class Look
        {
            public string name;
            public Texture sky;
            public Cubemap reflection;
            public float skyPower = 1f, reflectionPower = 1f;
            public Color ambientSky, ambientEquator, ambientGround;
            public Color fog;
            public float fogDensity;
            public Color sunColor;
            public float sunPower;
            public Vector3 sunAngles;
            public float exposure = 0.25f;
            public Color smoke = Color.white;   // дым сам не освещается, поэтому темнеет вместе с небом
            public bool lamps;
            public float windows;               // яркость окон в городе
            public float lampGlow;              // фонари уже светятся, хотя дорогу ещё не освещают
            public float wet;                   // влажный асфальт: огни отражаются в дороге
            public Color shadowTint = Color.gray, lightTint = Color.gray;   // оттенок теней и света, как при цветокоррекции кино
            public float saturation = 16f, contrast = 4f;
        }

        public Look[] looks;
        public Look garageLook;
        public Light sun;
        public Material skybox;
        public Material lampMaterial;
        public Volume volume;
        public CarVisual car;
        public CarVisual[] otherCars = new CarVisual[0];
        public Transform view;
        public Light[] trackLamps;
        public Material[] windowMaterials = new Material[0];
        public Renderer[] wetRoads = new Renderer[0];

        public static Color SmokeLight { get; private set; } = Color.white;
        public int Current { get; private set; } = 1;
        public bool Night => looks[Current].lamps;
        // Темнеет уже на закате: фонари зажглись, пора включать и фары.
        public bool Dusk => Dark(looks[Current]);
        private static bool Dark(Look look) => look.lamps || look.lampGlow > 0f;
        public string CurrentName => looks[Current].name;

        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int ExposureId = Shader.PropertyToID("_Exposure");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private static readonly int WetId = Shader.PropertyToID("_RoadWet"), WetStepsId = Shader.PropertyToID("_RoadWetSteps");

        private Material sky;
        private Color lampEmission;
        private Color[] windowEmission;
        private bool inGarage;
        private float lampTimer;

        private void Awake()
        {
            lampEmission = lampMaterial.GetColor(EmissionId);
            windowEmission = Array.ConvertAll(windowMaterials, wall => wall.GetColor(EmissionId));
            sky = new Material(skybox);
            RenderSettings.skybox = sky;
            Current = asked = GameOptions.DayPart;
            Apply();
            GameOptions.Changed += Follow;
        }

        // keep = false — на время, без записи в настройки: для фоторежима.
        public void Choose(int index, bool keep = true)
        {
            Current = (index + looks.Length) % looks.Length;
            if (keep) GameOptions.Set(GameOptions.Find("time"), Current);
            else Apply();
        }

        // Время сменили в настройках. Временный выбор фоторежима другие параметры не сбивают.
        private int asked;
        private void Follow()
        {
            if (asked != GameOptions.DayPart) Current = GameOptions.DayPart;
            asked = GameOptions.DayPart;
            Apply();
        }

        private bool street;

        // Среди домов: дорога уже не отражает всё небо, зато светлые стены подсвечивают тень.
        public void SetStreet(bool on)
        {
            street = on;
            ApplyAmbient(inGarage ? garageLook : looks[Current]);
        }

        private void ApplyAmbient(Look look)
        {
            float bounce = !street || inGarage ? 1f : Night ? 1.7f : 2.1f;
            RenderSettings.ambientSkyColor = look.ambientSky * bounce;
            RenderSettings.ambientEquatorColor = look.ambientEquator * bounce;
            RenderSettings.ambientGroundColor = look.ambientGround * bounce;
        }

        public Texture Reflection => (inGarage ? garageLook : looks[Current]).reflection;

        public void SetGarage(bool on)
        {
            inGarage = on;
            Apply();
        }

        private Look litFor;

        // Фары по освещению. После ролика в гараже их надо зажечь заново: он гасит их за собой.
        public void LightCars()
        {
            bool on = !inGarage && Dusk;
            car.LightsOn = on;
            foreach (CarVisual other in otherCars) other.LightsOn = on;
        }

        private void Apply()
        {
            Look look = inGarage ? garageLook : looks[Current];
            sky.SetTexture(MainTexId, looks[Current].sky);
            sky.SetFloat(ExposureId, looks[Current].skyPower);
            ApplyAmbient(look);
            RenderSettings.customReflectionTexture = look.reflection;
            RenderSettings.reflectionIntensity = look.reflectionPower;
            RenderSettings.fog = look.fogDensity > 0f;
            RenderSettings.fogColor = look.fog;
            RenderSettings.fogDensity = look.fogDensity;
            sun.enabled = look.sunPower > 0f;
            sun.color = look.sunColor;
            sun.intensity = look.sunPower;
            sun.transform.rotation = Quaternion.Euler(look.sunAngles);
            if (volume.profile.TryGet(out ColorAdjustments color))
            {
                color.postExposure.Override(look.exposure + GameOptions.Brightness);
                color.saturation.Override(look.saturation);
                color.contrast.Override(look.contrast);
            }
            if (volume.profile.TryGet(out SplitToning tint))
            {
                tint.shadows.Override(look.shadowTint);
                tint.highlights.Override(look.lightTint);
            }
            float wet = inGarage || GameOptions.RoadMirror == 0 ? 0f : look.wet;
            if (view != null && view.TryGetComponent(out UniversalAdditionalCameraData camera))
                camera.requiresColorOption = wet > 0f ? CameraOverrideOption.On : CameraOverrideOption.Off;
            Shader.SetGlobalFloat(WetId, wet);
            Shader.SetGlobalFloat(WetStepsId, new[] { 1f, 16f, 28f, 44f }[GameOptions.RoadMirror]);
            foreach (Renderer road in wetRoads) road.enabled = wet > 0f;
            SmokeLight = look.smoke;
            // Игрок мог переключить фары сам: трогаем их, только когда сменилось само освещение.
            if (litFor != look)
            {
                litFor = look;
                LightCars();
            }
            lampMaterial.SetColor(EmissionId, new Color(9f, 7.6f, 5.6f) * (looks[Current].lamps ? 1f : looks[Current].lampGlow));
            foreach (Material wall in windowMaterials) wall.SetColor(EmissionId, Color.white * looks[Current].windows);
            lampTimer = 0f;
        }

        // Горят только ближние фонари: дальних всё равно не видно, а видеокарте легче.
        private void Update()
        {
            lampTimer -= Time.unscaledDeltaTime;
            if (lampTimer > 0f) return;
            bool on = !inGarage && looks[Current].lamps;
            // Apply сбросит таймер при смене освещения или выходе из гаража.
            lampTimer = on ? 0.2f : float.PositiveInfinity;
            float reach = GameOptions.LampReach;
            Vector3 center = view.position + view.forward * (reach * 0.4f);
            foreach (Light lamp in trackLamps)
            {
                bool lightOn = on && (lamp.transform.position - center).sqrMagnitude < reach * reach;
                if (lamp.enabled != lightOn) lamp.enabled = lightOn;
            }
        }

        private void OnDestroy()
        {
            GameOptions.Changed -= Follow;
            if (lampMaterial != null) lampMaterial.SetColor(EmissionId, lampEmission);
            for (int i = 0; i < windowEmission.Length; i++)
                if (windowMaterials[i] != null) windowMaterials[i].SetColor(EmissionId, windowEmission[i]);
            if (RenderSettings.skybox == sky) RenderSettings.skybox = skybox;
            if (sky != null) Destroy(sky);
        }
    }
}
