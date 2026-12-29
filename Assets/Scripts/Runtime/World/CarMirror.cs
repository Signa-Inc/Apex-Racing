using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ApexRacing
{
    // Живые отражения в городе: на кузове и в стёклах видны дома вокруг, а не чистое небо.
    // В движении камера снимает не больше одной стороны куба за кадр.
    public class CarMirror : MonoBehaviour
    {
        public GameSession session;

        private const int Size = 128, AllSides = 63;
        private Camera eye;
        private RenderTexture picture;
        private int side, remaining, look = -1;
        private float wait, sunlight = 1f;
        private bool shown;

        private void Awake()
        {
            picture = new RenderTexture(Size, Size, 16, RenderTextureFormat.ARGBHalf)
            {
                name = "Street Reflection", dimension = TextureDimension.Cube, useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear
            };
            picture.Create();

            eye = new GameObject("Eye").AddComponent<Camera>();
            eye.transform.SetParent(transform, false);
            eye.enabled = false;                    // снимает только по команде
            eye.nearClipPlane = 0.3f;
            eye.farClipPlane = 110f;
            eye.clearFlags = CameraClearFlags.Skybox;
            eye.cullingMask = ~(1 << session.room.carLayer | 1 << session.room.garageLayer | 1 << GameOptions.DetailLayer | 1 << GameOptions.PoleLayer | 1 << 5);
            UniversalAdditionalCameraData settings = eye.GetUniversalAdditionalCameraData();
            settings.renderShadows = false;
            settings.renderPostProcessing = false;
            settings.requiresColorOption = settings.requiresDepthOption = CameraOverrideOption.Off;
        }

        private void Hide()
        {
            if (!shown) return;
            shown = false;
            if (session != null && session.dayTime != null)
            {
                session.dayTime.SetStreet(false);
                RenderSettings.customReflectionTexture = session.dayTime.Reflection;
            }
            else if (RenderSettings.customReflectionTexture == picture) RenderSettings.customReflectionTexture = null;
        }

        private void OnDisable() => Hide();

        private void OnDestroy()
        {
            picture.Release();
            Destroy(picture);
        }

        private void LateUpdate()
        {
            Vector3 place = session.car.transform.position + Vector3.up * 1.3f;
            session.rally.HideGrass(session.city.Contains(place, -60f) && !session.room.Shown);
            bool on = GameOptions.Mirror > 0 && session.city.Contains(place, 40f) && !session.room.Shown;
            if (!on)
            {
                Hide();
                return;
            }
            // После въезда, переноса или смены света оставляем небо до готовности всех шести сторон.
            bool fresh = !shown || look != session.dayTime.Current || (place - transform.position).sqrMagnitude > 400f;
            if (!shown) session.dayTime.SetStreet(true);
            shown = true;
            if (fresh) remaining = 6;
            wait -= Time.unscaledDeltaTime;
            if (remaining > 0 || wait <= 0f)
            {
                wait = GameOptions.Mirror == 2 ? 0.033f : 0.2f;   // 30 снимков в секунду глазу хватает, а кадр выходит легче
                transform.position = place;
                look = session.dayTime.Current;
                RenderSettings.customReflectionTexture = session.dayTime.Reflection;    // сам снимок делаем с обычным небом
                // Теней на снимке нет. Стоим в тени домов — приглушаем солнце, иначе борта отразят ярко освещённую дорогу.
                Light sun = RenderSettings.sun;
                float power = sun.intensity;
                bool shade = Physics.Raycast(place, -sun.transform.forward, 300f, 1, QueryTriggerInteraction.Ignore);
                sunlight = fresh ? (shade ? 0.25f : 1f) : Mathf.MoveTowards(sunlight, shade ? 0.25f : 1f, 0.08f);
                float detail = QualitySettings.lodBias;
                // В фоторежиме новый свет нужен сразу, в том числе для снимка на паузе.
                bool instant = remaining > 0 && Time.timeScale == 0f;
                try
                {
                    sun.intensity = power * sunlight;
                    QualitySettings.lodBias = detail * 0.2f;
                    if (!eye.RenderToCubemap(picture, instant ? AllSides : 1 << side)) return;
                }
                finally
                {
                    QualitySettings.lodBias = detail;
                    sun.intensity = power;
                    if (remaining == 0) RenderSettings.customReflectionTexture = picture;
                }
                if (remaining > 0) remaining = instant ? 0 : remaining - 1;
                side = (side + 1) % 6;
            }
            if (remaining == 0 && RenderSettings.customReflectionTexture != picture) RenderSettings.customReflectionTexture = picture;
        }
    }
}
