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
            bool precise = place.EndsWith("+");
            place = place.TrimEnd('+');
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

            // -perf cityrace+ : только то, что можно удешевить, зато точно. Кадры «было» и «стало» чередуются, берём медиану.
            if (precise)
            {
                yield return Cheaper();
                Application.Quit();
                yield break;
            }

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
            // Что можно удешевить, не выключая целиком.
            GameOption ssao = GameOptions.Find("occlusion"), depth = GameOptions.Find("shadows");
            int fullOcclusion = ssao.Value, fullShadows = depth.Value;
            yield return Cost("SSAO простое", () => GameOptions.Set(ssao, 1), () => GameOptions.Set(ssao, fullOcclusion));
            yield return Cost("тени высокие вместо ультра", () => GameOptions.Set(depth, 3), () => GameOptions.Set(depth, fullShadows));
            var urp = (UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            int cascades = urp.shadowCascadeCount;
            yield return Cost("три слоя теней", () => urp.shadowCascadeCount = 3, () => urp.shadowCascadeCount = cascades);
            foreach (Terrain ground in Terrain.activeTerrains)
            {
                ShadowCastingMode cast = ground.shadowCastingMode;
                float error = ground.heightmapPixelError, near = ground.basemapDistance;
                yield return Cost("тени от холмов", () => ground.shadowCastingMode = ShadowCastingMode.Off, () => ground.shadowCastingMode = cast);
                yield return Cost($"земля грубее ({error})", () => ground.heightmapPixelError = error * 2f, () => ground.heightmapPixelError = error);
                yield return Cost($"слои земли ближе ({near})", () => ground.basemapDistance = near * 0.4f, () => ground.basemapDistance = near);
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

        private IEnumerator Cheaper()
        {
            var urp = (UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            GameOption ssao = GameOptions.Find("occlusion"), depth = GameOptions.Find("shadows"), msaa = GameOptions.Find("msaa"), edges = GameOptions.Find("edges");
            int fullOcclusion = ssao.Value, fullShadows = depth.Value, fullMsaa = msaa.Value, fullEdges = edges.Value, cascades = urp.shadowCascadeCount;
            Terrain[] lands = Terrain.activeTerrains;
            Renderer[] rooms = Array.FindAll(FindObjectsByType<Renderer>(FindObjectsSortMode.None), r => r.enabled && Array.Exists(r.sharedMaterials, m => m != null && m.shader.name.Contains("RoomWindows")));
            float error = lands[0].heightmapPixelError, near = lands[0].basemapDistance;
            yield return Pair("ничего (насколько врёт замер)", () => { }, () => { });
            yield return Pair("SSAO простое", () => GameOptions.Set(ssao, 1), () => GameOptions.Set(ssao, fullOcclusion));
            yield return Pair("тени высокие вместо ультра", () => GameOptions.Set(depth, 3), () => GameOptions.Set(depth, fullShadows));
            yield return Pair("три слоя теней", () => urp.shadowCascadeCount = 3, () => urp.shadowCascadeCount = cascades);
            yield return Pair("MSAA 2", () => GameOptions.Set(msaa, 1), () => GameOptions.Set(msaa, fullMsaa));
            yield return Pair("FXAA", () => GameOptions.Set(edges, 1), () => GameOptions.Set(edges, fullEdges));
            yield return Pair("холмы без теней", () => Array.ForEach(lands, l => l.shadowCastingMode = ShadowCastingMode.Off), () => Array.ForEach(lands, l => l.shadowCastingMode = ShadowCastingMode.On));
            yield return Pair("земля грубее", () => Array.ForEach(lands, l => l.heightmapPixelError = error * 2f), () => Array.ForEach(lands, l => l.heightmapPixelError = error));
            yield return Pair("слои земли ближе", () => Array.ForEach(lands, l => l.basemapDistance = near * 0.4f), () => Array.ForEach(lands, l => l.basemapDistance = near));
            yield return Pair("окна без теней", () => Array.ForEach(rooms, r => r.shadowCastingMode = ShadowCastingMode.Off), () => Array.ForEach(rooms, r => r.shadowCastingMode = ShadowCastingMode.On));
        }

        private IEnumerator Pair(string name, Action cheap, Action full)
        {
            var times = new[] { new System.Collections.Generic.List<float>(), new System.Collections.Generic.List<float>() };
            var request = new RenderPipeline.StandardRequest { destination = perfBig };
            for (int round = 0; round < 10; round++)
                for (int side = 0; side < 2; side++)
                {
                    if (side == 0) full(); else cheap();
                    for (int frame = -2; frame < 4; frame++)
                    {
                        float start = Time.realtimeSinceStartup;
                        RenderPipeline.SubmitRenderRequest(view, request);
                        RenderTexture.active = perfBig;
                        perfPixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                        RenderTexture.active = null;
                        if (frame >= 0) times[side].Add(Time.realtimeSinceStartup - start);
                        yield return null;
                    }
                }
            full();
            float before = Median(times[0]), after = Median(times[1]);
            Debug.Log($"[PERF]   {name}: было {before * 1000f:0.0}, стало {after * 1000f:0.0} мс, выигрыш {(1f - after / before) * 100f:0}%");

            static float Median(System.Collections.Generic.List<float> list)
            {
                list.Sort();
                return list[list.Count / 2];
            }
        }

        private bool hasUi => document != null && document.rootVisualElement != null;
    }
}
