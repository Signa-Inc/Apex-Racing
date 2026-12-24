using System;
using System.Linq;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace ApexRacing
{
    // Сколько стоит каждая часть кадра: -perf cityrace|cityracenight|rally|drift [уровень].
    // Время замораживаем, чтобы картинка была одна и та же, и выключаем части по одной.
    //   «всё»      — кадр 1920x1080 вместе с видеокартой
    //   «процессор» — тот же кадр в крошечном размере: видеокарта почти свободна, остаётся работа процессора
    //   «игра»     — без картинки вообще: физика, соперники, поток
    public partial class DemoRun
    {
        private RenderTexture perfBig, perfSmall;
        private Texture2D perfPixel;
        private float perfTime;

        private IEnumerator PerfSample(RenderTexture target, int frames)
        {
            var request = new RenderPipeline.StandardRequest { destination = target };
            float start = 0f;
            for (int frame = -8; frame < frames; frame++)
            {
                if (frame == 0) start = Time.realtimeSinceStartup;
                if (target != null)
                {
                    RenderPipeline.SubmitRenderRequest(view, request);
                    RenderTexture.active = target;
                    perfPixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                    RenderTexture.active = null;
                }
                yield return null;
            }
            perfTime = (Time.realtimeSinceStartup - start) / frames * 1000f;
        }

        private IEnumerator Perf(string place, int level)
        {
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            perfBig = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            perfSmall = new RenderTexture(96, 54, 24, RenderTextureFormat.ARGB32);
            perfPixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            GameOptions.SetLevel(level);
            GameOptions.Set(GameOptions.Find("vsync"), 0);
            yield return new WaitForSeconds(1f);
            bool city = place.StartsWith("city"), race = place.Contains("race");
            if (race)
            {
                RaceControl control = session.race;
                control.Place.Value = city ? 1 : place.StartsWith("rally") ? 2 : 0;
                control.RivalCount.Value = control.RivalCount.names.Length - 1;
                control.StartCircuit();
            }
            else session.GoTo(city ? Area.City : place.StartsWith("rally") ? Area.Rally : place.StartsWith("drift") ? Area.Drift : place.StartsWith("pass") ? Area.Pass : place.StartsWith("forest") ? Area.Forest : Area.Ground);
            session.dayTime.Choose(place.EndsWith("night") ? 2 : 0, false);
            yield return new WaitForSeconds(race ? 7.5f : 1.5f);

            // Во что обходится поток: по очереди обычный, плотный и пустой город на ходу.
            if (city && !race)
                foreach (int amount in new[] { 0, 2, 3, 0, 2, 3 })
                {
                    GameOptions.Set(GameOptions.Find("traffic"), amount);
                    yield return new WaitForSeconds(4f);
                    Time.captureDeltaTime = 1f / 60f;
                    yield return PerfSample(perfBig, 120);
                    Time.captureDeltaTime = 0f;
                    Debug.Log($"[PERF] поток {amount}: машин {session.city.traffic.cars.Count(c => c.gameObject.activeSelf)}, кадр вместе с игрой {perfTime:0.0} мс");
                }
            Time.captureDeltaTime = 1f / 60f;
            yield return PerfSample(null, 90);
            float game = perfTime;
            Time.captureDeltaTime = 0f;
            Time.timeScale = 0f;

            var draws = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count");
            var triangles = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Triangles Count");
            yield return PerfSample(perfBig, 40);
            float all = perfTime;
            yield return PerfSample(perfSmall, 40);
            float cpu = perfTime;
            Debug.Log($"[PERF] {place} {GameOptions.LevelNames[level]}: всё {all:0.0} мс, процессор на картинку {cpu:0.0}, игра {game:0.0}, вызовов {draws.LastValue}, треугольников {triangles.LastValue / 1000} тыс.");

            // Одинаковый кадр «как есть» замеряем снова перед каждой частью: ноутбук греется, и цифры плывут.
            IEnumerator Cost(string name, Action off, Action on)
            {
                yield return PerfSample(perfBig, 24);
                float bigBefore = perfTime;
                yield return PerfSample(perfSmall, 24);
                float smallBefore = perfTime;
                off();
                yield return PerfSample(perfBig, 24);
                float big = perfTime;
                yield return PerfSample(perfSmall, 24);
                Debug.Log($"[PERF]   {name}: весь кадр −{bigBefore - big:0.0} мс, из них процессор −{smallBefore - perfTime:0.0}, вызовов {draws.LastValue}");
                on();
            }
            foreach (string id in new[] { "mirror", "wet", "msaa", "edges", "occlusion", "shadows", "bloom", "blur" })
            {
                GameOption option = GameOptions.Find(id);
                int was = option.Value;
                if (was == 0) continue;
                yield return Cost(option.title, () => GameOptions.Set(option, 0), () => GameOptions.Set(option, was));
            }
            // Отсечение того, что закрыто домами и холмами: без него кадр должен стать дольше, поэтому здесь выигрыш показан со знаком минус.
            var pipeline = (UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            yield return Cost("без отсечения закрытого", () => pipeline.gpuResidentDrawerEnableOcclusionCullingInCameras = false, () => pipeline.gpuResidentDrawerEnableOcclusionCullingInCameras = true);
            IEnumerator Hide(string name, Predicate<Renderer> which)
            {
                Renderer[] parts = Array.FindAll(FindObjectsByType<Renderer>(FindObjectsSortMode.None), r => r.enabled && which(r));
                yield return Cost($"{name} ({parts.Length})", () => Array.ForEach(parts, r => r.enabled = false), () => Array.ForEach(parts, r => r.enabled = true));
            }
            yield return Hide("Соперники и поток", r => r.transform.root != session.car.transform.root && r.GetComponentInParent<Rigidbody>() is { isKinematic: false } body && body.mass > 500f);
            yield return Hide("Своя машина", r => r.transform.IsChildOf(session.car.transform));
            yield return Hide("Окна с комнатами", r => Array.Exists(r.sharedMaterials, m => m != null && m.shader.name.Contains("RoomWindows")));
            yield return Hide("Мелочь на улицах", r => r.gameObject.layer == GameOptions.DetailLayer || r.gameObject.layer == GameOptions.PoleLayer);
            foreach (Terrain land in Terrain.activeTerrains)
            {
                GameObject wood = land.GetComponent<Forest>().gameObject;
                Renderer[] trees = wood.GetComponentsInChildren<Renderer>();
                yield return Cost($"Лес ({trees.Length})", () => Array.ForEach(trees, r => r.enabled = false), () => Array.ForEach(trees, r => r.enabled = true));
                yield return Cost("Земля целиком", () => land.enabled = false, () => land.enabled = true);
                yield return Cost("Трава", () => land.drawTreesAndFoliage = false, () => land.drawTreesAndFoliage = true);
            }
            if (hasUi) yield return Cost("Интерфейс", () => document.rootVisualElement.style.display = UnityEngine.UIElements.DisplayStyle.None, () => document.rootVisualElement.style.display = UnityEngine.UIElements.DisplayStyle.Flex);
            Application.Quit();
        }

        private bool hasUi => document != null && document.rootVisualElement != null;
    }
}
