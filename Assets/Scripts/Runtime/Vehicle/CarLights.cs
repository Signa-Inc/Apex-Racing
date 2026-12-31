using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ApexRacing
{
    // Дальний свет рассчитан на дорогу: она лежит почти вдоль луча и отражает мало. Машина впереди стоит поперёк луча,
    // и та же яркость превращает её в белое пятно. Поэтому дорогу и машины освещают разные лампы:
    // дорожная машин не касается, а лампа для машин подстраивается под расстояние, как глаз водителя.
    public static class CarLights
    {
        public const uint World = 1, Cars = 2;
        private const float Glow = 0.8f;             // освещённость машины впереди: белая краска светлая, но не выжженная
        private const float Look = 45f;             // м вперёд
        private const float Wall = 12f;             // м: ближе к стене дорожный свет убавляем

        private static readonly RaycastHit[] hits = new RaycastHit[24];

        public static void MarkCar(GameObject car)
        {
            foreach (Renderer part in car.GetComponentsInChildren<Renderer>(true)) part.renderingLayerMask = Cars;
        }

        // Все лампы сцены освещают и дорогу, и машины. Фары — только дорогу.
        public static void SortAll()
        {
            foreach (Light lamp in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Aim(lamp, lamp.name == "Headlight" ? World : lamp.name == "Car Lamp" ? Cars : World | Cars);
        }

        public static void Aim(Light lamp, uint layers)
        {
            UniversalAdditionalLightData data = lamp.GetUniversalAdditionalLightData();
            data.renderingLayers = layers;
            data.customShadowLayers = true;         // тень от машины впереди остаётся
            data.shadowRenderingLayers = World | Cars;
        }

        // Лампа для машин: одна посередине, с тем же рисунком луча.
        public static Light Make(Light like, Transform car)
        {
            Light lamp = Object.Instantiate(like, car);
            lamp.name = "Car Lamp";
            Vector3 place = car.InverseTransformPoint(like.transform.position);
            // Середина бампера выступает дальше фар. Начинаем луч перед кузовом,
            // иначе лампа без теней освещает собственную решётку и капот.
            float front = place.z;
            foreach (MeshRenderer part in like.transform.parent.GetComponentsInChildren<MeshRenderer>(true))
            {
                Bounds box = part.localBounds;
                Matrix4x4 toCar = car.worldToLocalMatrix * part.localToWorldMatrix;
                Vector3 size = box.extents;
                float depth = Mathf.Abs(toCar.m20) * size.x + Mathf.Abs(toCar.m21) * size.y + Mathf.Abs(toCar.m22) * size.z;
                front = Mathf.Max(front, toCar.MultiplyPoint3x4(box.center).z + depth);
            }
            lamp.transform.localPosition = new Vector3(0f, place.y, front + 0.03f);
            lamp.transform.localRotation = Quaternion.Euler(0.6f, 0f, 0f);
            lamp.shadows = LightShadows.None;
            lamp.enabled = false;
            Aim(lamp, Cars);
            return lamp;
        }

        // Что впереди: car — ближайшая машина, wall — стена.
        public static void Measure(Transform me, Vector3 from, out float car, out float wall)
        {
            car = wall = Look;
            int count = Physics.BoxCastNonAlloc(from, new Vector3(1.3f, 0.35f, 0.1f), me.forward, hits, me.rotation, Look, ~GameOptions.PropMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Rigidbody body = hits[i].rigidbody;
                float away = hits[i].distance;
                if (body != null)
                {
                    if (body.transform != me) car = Mathf.Min(car, away);
                }
                else if (away > 0f && Mathf.Abs(hits[i].normal.y) < 0.5f) wall = Mathf.Min(wall, away);
            }
        }

        public static float ForCar(float away) => Glow * Mathf.Pow(Mathf.Clamp(away, 1.2f, 25f), 2f);
        public static float ForRoad(float wall) => Mathf.Lerp(0.1f, 1f, Mathf.Pow(Mathf.Clamp01(wall / Wall), 2f));
    }
}
